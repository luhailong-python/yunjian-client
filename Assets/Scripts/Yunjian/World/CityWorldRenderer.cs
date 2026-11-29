using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Yunjian.Core;
using Yunjian.Network;

namespace Yunjian.World
{
    public enum BuildToolMode
    {
        Inspect,
        PlaceBuilding,
        Bulldoze
    }

    /// <summary>
    /// Renders the 2.5D isometric city terrain, buildings, and interactive footprint preview
    /// directly from the imported Yun Jian Cheng Ji art pack.
    /// </summary>
    public class CityWorldRenderer : MonoBehaviour
    {
        public CityMapState MapState { get; private set; }
        public BuildToolMode CurrentMode { get; set; } = BuildToolMode.PlaceBuilding;
        public string SelectedAssetId { get; set; } = "xbld-70";

        public event Action<string, int, int, int, int> OnRequestPlace;
        public event Action<int, int> OnRequestBulldoze;
        public event Action<Vector2Int, string> OnTileInspected;

        private Transform _terrainRoot;
        private Transform _buildingsRoot;
        private Transform _cursorRoot;
        private SpriteRenderer _cursorRenderer;
        private Sprite _cursorValidSprite;
        private Sprite _cursorInvalidSprite;
        private Sprite _cursorHoverSprite;

        private readonly Dictionary<string, GameObject> _buildingObjects = new Dictionary<string, GameObject>();
        private Vector2Int _lastHoverCell = new Vector2Int(-999, -999);
        private Vector3 _pointerDownPos;
        private bool _pointerDownOnWorld;

        public void Initialize(CityMapState state)
        {
            MapState = state;
            MapState.OnMapRebuilt += RebuildVisuals;
            MapState.OnBuildingAdded += SpawnBuildingVisual;
            MapState.OnBuildingDeleted += DestroyBuildingVisual;

            _terrainRoot = new GameObject("TerrainLayer").transform;
            _terrainRoot.SetParent(transform, false);

            _buildingsRoot = new GameObject("BuildingsLayer").transform;
            _buildingsRoot.SetParent(transform, false);

            _cursorRoot = new GameObject("CursorLayer").transform;
            _cursorRoot.SetParent(transform, false);

            var cursorGo = new GameObject("TileCursor");
            cursorGo.transform.SetParent(_cursorRoot, false);
            _cursorRenderer = cursorGo.AddComponent<SpriteRenderer>();
            _cursorRenderer.sortingOrder = 25000;

            _cursorValidSprite = ArtCatalog.Instance.LoadUiSprite("footprint_valid");
            _cursorInvalidSprite = ArtCatalog.Instance.LoadUiSprite("footprint_invalid");
            _cursorHoverSprite = ArtCatalog.Instance.LoadUiSprite("tile_hover");
        }

        private void OnDestroy()
        {
            if (MapState != null)
            {
                MapState.OnMapRebuilt -= RebuildVisuals;
                MapState.OnBuildingAdded -= SpawnBuildingVisual;
                MapState.OnBuildingDeleted -= DestroyBuildingVisual;
            }
        }

        public void RebuildVisuals()
        {
            ClearChildren(_terrainRoot);
            ClearChildren(_buildingsRoot);
            _buildingObjects.Clear();

            if (MapState == null) return;

            for (int x = 0; x < MapState.Width; x++)
            {
                for (int y = 0; y < MapState.Height; y++)
                {
                    string terrainId = MapState.GetTerrain(x, y);
                    int elev = MapState.GetElevation(x, y);
                    SpawnTerrainTile(x, y, terrainId, elev);
                }
            }

            foreach (var b in MapState.Buildings)
            {
                SpawnBuildingVisual(b);
            }
        }

        private void SpawnTerrainTile(int x, int y, string terrainId, int elev)
        {
            var go = new GameObject($"Tile_{x}_{y}");
            go.transform.SetParent(_terrainRoot, false);
            go.transform.position = IsometricGrid.GridToWorld(x, y, elev);

            var sr = go.AddComponent<SpriteRenderer>();
            Sprite sp = ArtCatalog.Instance.LoadWorldSprite(terrainId);
            if (sp == null) sp = ArtCatalog.Instance.LoadWorldSprite("xter-00");
            sr.sprite = sp;
            sr.sortingOrder = IsometricGrid.ComputeSortingOrder(x, y, 1, 1, 0);

            if (sp == null)
            {
                // Clean fallback diamond tint if art pack hasn't been synced yet
                sr.sprite = CreateFallbackDiamondSprite(terrainId == "xter-10"
                    ? new Color(0.28f, 0.56f, 0.68f, 1f)
                    : new Color(0.55f, 0.72f, 0.52f, 1f));
            }
        }

        private void SpawnBuildingVisual(BuildingInstanceDto b)
        {
            if (b == null || string.IsNullOrEmpty(b.instanceId)) return;
            if (_buildingObjects.ContainsKey(b.instanceId)) return;

            var entry = ArtCatalog.Instance.GetWorldEntry(b.assetId);
            int fw = b.w > 0 ? b.w : (entry != null ? entry.footprintW : 1);
            int fh = b.h > 0 ? b.h : (entry != null ? entry.footprintH : 1);
            int elev = MapState.GetElevation(b.x, b.y);

            var go = new GameObject($"Bld_{b.assetId}_{b.x}_{b.y}");
            go.transform.SetParent(_buildingsRoot, false);
            go.transform.position = IsometricGrid.FootprintCenterToWorld(b.x, b.y, fw, fh, elev);

            var sr = go.AddComponent<SpriteRenderer>();
            Sprite sp = ArtCatalog.Instance.LoadWorldSprite(b.assetId);
            if (sp == null)
            {
                sp = CreateFallbackDiamondSprite(new Color(0.84f, 0.77f, 0.60f, 1f));
            }
            sr.sprite = sp;

            bool isSurfaceNetwork = entry != null &&
                (entry.family.StartsWith("surface-") || entry.assetId.StartsWith("xbld-1d") || entry.assetId.StartsWith("xbld-1e"));
            int layerOffset = isSurfaceNetwork ? 4 : 10;
            sr.sortingOrder = IsometricGrid.ComputeSortingOrder(b.x, b.y, fw, fh, layerOffset);

            _buildingObjects[b.instanceId] = go;
        }

        private void DestroyBuildingVisual(string instanceId)
        {
            if (_buildingObjects.TryGetValue(instanceId, out var go))
            {
                _buildingObjects.Remove(instanceId);
                if (go != null) Destroy(go);
            }
        }

        private void Update()
        {
            if (MapState == null || Camera.main == null) return;

            bool overUi = IsPointerOverUi();
            Vector3 screenPos = Input.mousePosition;
            if (Input.touchCount == 1)
                screenPos = Input.GetTouch(0).position;

            Vector3 worldPos = Camera.main.ScreenToWorldPoint(screenPos);
            worldPos.z = 0f;
            Vector2Int cell = IsometricGrid.WorldToGrid(worldPos);
            UpdateCursor(cell, !overUi && MapState.InBounds(cell.x, cell.y));

            if (Input.touchCount > 1)
            {
                _pointerDownOnWorld = false;
                return;
            }

            if (Input.GetMouseButtonDown(0))
            {
                _pointerDownOnWorld = !overUi;
                _pointerDownPos = Input.mousePosition;
            }
            else if (Input.GetMouseButtonUp(0) && _pointerDownOnWorld)
            {
                _pointerDownOnWorld = false;
                if (!overUi && Vector3.Distance(_pointerDownPos, Input.mousePosition) < 14f)
                {
                    HandlePrimaryTileAction(cell);
                }
            }
        }

        private void UpdateCursor(Vector2Int cell, bool visible)
        {
            if (_cursorRenderer == null) return;
            _cursorRenderer.enabled = visible;
            if (!visible) return;

            _lastHoverCell = cell;
            int fw = 1, fh = 1;
            if (CurrentMode == BuildToolMode.PlaceBuilding)
            {
                var entry = ArtCatalog.Instance.GetWorldEntry(SelectedAssetId);
                if (entry != null)
                {
                    fw = Mathf.Max(1, entry.footprintW);
                    fh = Mathf.Max(1, entry.footprintH);
                }
            }

            _cursorRenderer.transform.position = IsometricGrid.FootprintCenterToWorld(cell.x, cell.y, fw, fh, MapState.GetElevation(cell.x, cell.y));
            _cursorRenderer.transform.localScale = new Vector3(fw * 0.78f, fh * 0.78f, 1f);

            if (CurrentMode == BuildToolMode.PlaceBuilding)
            {
                bool ok = MapState.CanPlace(cell.x, cell.y, fw, fh);
                _cursorRenderer.sprite = ok ? _cursorValidSprite : _cursorInvalidSprite;
                _cursorRenderer.color = _cursorRenderer.sprite != null ? Color.white : (ok ? new Color(0.2f, 0.9f, 0.4f, 0.45f) : new Color(0.95f, 0.25f, 0.25f, 0.45f));
            }
            else if (CurrentMode == BuildToolMode.Bulldoze)
            {
                bool hasTarget = !string.IsNullOrEmpty(MapState.GetOccupantId(cell.x, cell.y));
                _cursorRenderer.sprite = hasTarget ? _cursorInvalidSprite : _cursorHoverSprite;
                _cursorRenderer.color = Color.white;
            }
            else
            {
                _cursorRenderer.sprite = _cursorHoverSprite;
                _cursorRenderer.color = Color.white;
            }
        }

        private void HandlePrimaryTileAction(Vector2Int cell)
        {
            if (!MapState.InBounds(cell.x, cell.y)) return;

            if (CurrentMode == BuildToolMode.PlaceBuilding)
            {
                var entry = ArtCatalog.Instance.GetWorldEntry(SelectedAssetId);
                int fw = entry != null ? Mathf.Max(1, entry.footprintW) : 1;
                int fh = entry != null ? Mathf.Max(1, entry.footprintH) : 1;
                if (!MapState.CanPlace(cell.x, cell.y, fw, fh)) return;
                OnRequestPlace?.Invoke(SelectedAssetId, cell.x, cell.y, fw, fh);
            }
            else if (CurrentMode == BuildToolMode.Bulldoze)
            {
                if (!string.IsNullOrEmpty(MapState.GetOccupantId(cell.x, cell.y)))
                    OnRequestBulldoze?.Invoke(cell.x, cell.y);
            }
            else
            {
                string occ = MapState.GetOccupantId(cell.x, cell.y);
                OnTileInspected?.Invoke(cell, occ);
            }
        }

        private static bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            if (EventSystem.current.IsPointerOverGameObject()) return true;
            if (Input.touchCount > 0 && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId))
                return true;
            return false;
        }

        private static void ClearChildren(Transform root)
        {
            if (root == null) return;
            for (int i = root.childCount - 1; i >= 0; i--)
                Destroy(root.GetChild(i).gameObject);
        }

        private static Sprite CreateFallbackDiamondSprite(Color color)
        {
            const int w = 64, h = 32;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var pixels = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    float nx = Mathf.Abs((x - w * 0.5f) / (w * 0.5f));
                    float ny = Mathf.Abs((y - h * 0.5f) / (h * 0.5f));
                    pixels[y * w + x] = (nx + ny <= 0.98f) ? color : Color.clear;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 32f);
        }
    }
}
