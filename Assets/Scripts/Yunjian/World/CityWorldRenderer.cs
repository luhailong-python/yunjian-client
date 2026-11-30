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
        PlaceZone,
        PlaceUndergroundPipe,
        EditTerrain,
        TriggerDisaster,
        DispatchEmergency,
        Bulldoze
    }

    /// <summary>
    /// Renders the full 2.5D isometric city:
    ///   - Terrain + flowing jade water animation (water-flow-00..05)
    ///   - Zone ground surfaces (zone-residential/commercial/industrial)
    ///   - Auto-tiled roads/power lines & multi-tile buildings
    ///   - Underground dual-view (xund-10..1e pipes + served-ground467 watered coverage)
    ///   - Pulsing unpowered-386 warning markers & animated fire/tornado disaster FX
    /// </summary>
    public class CityWorldRenderer : MonoBehaviour
    {
        public CityMapState MapState { get; private set; }
        public BuildToolMode CurrentMode { get; set; } = BuildToolMode.PlaceBuilding;
        public string SelectedAssetId { get; set; } = "xbld-70";
        public string SelectedSubAction { get; set; } = "";
        public bool IsUndergroundView { get; private set; }
        public bool IsBattleModeActive { get; set; }

        public event Action<string, int, int, int, int> OnRequestPlace;
        public event Action<string, int, int> OnRequestPlaceZone;
        public event Action<string, int, int> OnRequestPlaceUnderground;
        public event Action<string, int, int> OnRequestEditTerrain;
        public event Action<string, int, int> OnRequestTriggerDisaster;
        public event Action<int, int> OnRequestDispatchEmergency;
        public event Action<int, int, bool> OnRequestBulldoze;
        public event Action<Vector2Int, string> OnTileInspected;
        public event Action<bool> OnUndergroundViewChanged;
        public event Action<Vector2Int> OnLocalCursorChanged;
        public event Action<Vector2Int> OnBattleTileClicked;

        private Transform _terrainRoot;
        private Transform _zoneRoot;
        private Transform _servedWaterRoot;
        private Transform _undergroundRoot;
        private Transform _buildingsRoot;
        private Transform _vehiclesRoot;
        private Transform _markersRoot;
        private Transform _disastersRoot;
        private Transform _remoteCursorsRoot;
        private Transform _cursorRoot;
        private SpriteRenderer _cursorRenderer;
        private SpriteRenderer _rangeRingRenderer;

        private Sprite _cursorValidSprite;
        private Sprite _cursorInvalidSprite;
        private Sprite _cursorHoverSprite;
        private Sprite _rangeRingSprite;
        private Sprite _unpoweredSprite;
        private Sprite _servedWaterSprite;
        private Sprite _carSprite;
        private Sprite _dispatchSprite;
        private readonly List<Sprite> _waterFrames = new List<Sprite>();
        private readonly List<Sprite> _fireFrames = new List<Sprite>();
        private readonly List<Sprite> _tornadoFrames = new List<Sprite>();

        private readonly Dictionary<Vector2Int, SpriteRenderer> _terrainRenderers = new Dictionary<Vector2Int, SpriteRenderer>();
        private readonly List<SpriteRenderer> _waterTileRenderers = new List<SpriteRenderer>();
        private readonly Dictionary<Vector2Int, GameObject> _zoneObjects = new Dictionary<Vector2Int, GameObject>();
        private readonly Dictionary<string, SpriteRenderer> _buildingRenderers = new Dictionary<string, SpriteRenderer>();
        private readonly Dictionary<string, GameObject> _buildingObjects = new Dictionary<string, GameObject>();
        private readonly List<SpriteRenderer> _unpoweredMarkerRenderers = new List<SpriteRenderer>();
        private readonly List<(string kind, SpriteRenderer sr)> _disasterRenderers = new List<(string, SpriteRenderer)>();
        private readonly Dictionary<string, SpriteRenderer> _remoteCursors = new Dictionary<string, SpriteRenderer>();
        private readonly List<SpriteRenderer> _roadVehicles = new List<SpriteRenderer>();
        private readonly List<Vector2Int> _roadCoords = new List<Vector2Int>();

        private float _animTimer;
        private int _animFrame;
        private float _cursorSendTimer;
        private Vector2Int _lastSentCursor = new Vector2Int(-1, -1);
        private Vector3 _pointerDownPos;
        private bool _pointerDownOnWorld;

        public void Initialize(CityMapState state)
        {
            MapState = state;
            MapState.OnMapRebuilt += RebuildVisuals;
            MapState.OnBuildingAdded += SpawnBuildingVisual;
            MapState.OnBuildingUpdated += UpdateBuildingVisual;
            MapState.OnBuildingDeleted += DestroyBuildingVisual;
            MapState.OnZoneChanged += HandleZoneChanged;
            MapState.OnUndergroundChanged += RebuildUndergroundLayer;
            MapState.OnTerrainChanged += HandleTerrainChanged;
            MapState.OnDisastersChanged += RebuildDisasterLayer;
            MapState.OnStatsUpdated += _ => { RebuildUnpoweredMarkers(); RebuildServedWaterLayer(); };

            _terrainRoot = CreateLayer("TerrainLayer");
            _zoneRoot = CreateLayer("ZoneLayer");
            _servedWaterRoot = CreateLayer("ServedWaterLayer");
            _undergroundRoot = CreateLayer("UndergroundLayer");
            _buildingsRoot = CreateLayer("BuildingsLayer");
            _vehiclesRoot = CreateLayer("VehiclesLayer");
            _markersRoot = CreateLayer("UnpoweredMarkersLayer");
            _disastersRoot = CreateLayer("DisastersLayer");
            _remoteCursorsRoot = CreateLayer("RemoteCursorsLayer");
            _cursorRoot = CreateLayer("CursorLayer");

            var cursorGo = new GameObject("TileCursor");
            cursorGo.transform.SetParent(_cursorRoot, false);
            _cursorRenderer = cursorGo.AddComponent<SpriteRenderer>();
            _cursorRenderer.sortingOrder = 25000;

            var ringGo = new GameObject("RangeRing");
            ringGo.transform.SetParent(_cursorRoot, false);
            _rangeRingRenderer = ringGo.AddComponent<SpriteRenderer>();
            _rangeRingRenderer.sortingOrder = 24990;
            _rangeRingRenderer.enabled = false;

            LoadSharedSprites();
            SetUndergroundView(false);
        }

        private void LoadSharedSprites()
        {
            _cursorValidSprite = ArtCatalog.Instance.LoadUiSprite("footprint_valid");
            _cursorInvalidSprite = ArtCatalog.Instance.LoadUiSprite("footprint_invalid");
            _cursorHoverSprite = ArtCatalog.Instance.LoadUiSprite("footprint_hover");
            _rangeRingSprite = ArtCatalog.Instance.LoadUiSprite("range_ring");
            _unpoweredSprite = ArtCatalog.Instance.LoadWorldSprite("unpowered-386");
            _servedWaterSprite = ArtCatalog.Instance.LoadWorldSprite("served-ground467");
            _carSprite = ArtCatalog.Instance.LoadWorldSprite("vehicle-cars-00");
            _dispatchSprite = ArtCatalog.Instance.LoadWorldSprite("vehicle-dispatch-00");

            _waterFrames.Clear();
            for (int i = 0; i < 6; i++)
            {
                var sp = ArtCatalog.Instance.LoadWorldSprite($"water-flow-{i:D2}");
                if (sp != null) _waterFrames.Add(sp);
            }
            _fireFrames.Clear();
            for (int i = 0; i < 4; i++)
            {
                var sp = ArtCatalog.Instance.LoadWorldSprite($"fx-fire-{i:D2}");
                if (sp != null) _fireFrames.Add(sp);
            }
            _tornadoFrames.Clear();
            for (int i = 0; i < 3; i++)
            {
                var sp = ArtCatalog.Instance.LoadWorldSprite($"fx-tornado-{i:D2}");
                if (sp != null) _tornadoFrames.Add(sp);
            }
        }

        private Transform CreateLayer(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            return go.transform;
        }

        public void SetUndergroundView(bool underground)
        {
            IsUndergroundView = underground;
            if (_undergroundRoot != null) _undergroundRoot.gameObject.SetActive(underground);
            if (_servedWaterRoot != null) _servedWaterRoot.gameObject.SetActive(underground);

            Color bldTint = underground ? new Color(0.65f, 0.72f, 0.78f, 0.22f) : Color.white;
            foreach (var sr in _buildingRenderers.Values)
            {
                if (sr != null) sr.color = bldTint;
            }
            Color terTint = underground ? new Color(0.45f, 0.50f, 0.54f, 0.75f) : Color.white;
            foreach (var sr in _terrainRenderers.Values)
            {
                if (sr != null) sr.color = terTint;
            }
            OnUndergroundViewChanged?.Invoke(underground);
        }

        public void RebuildVisuals()
        {
            ClearChildren(_terrainRoot);
            ClearChildren(_zoneRoot);
            ClearChildren(_buildingsRoot);
            _terrainRenderers.Clear();
            _waterTileRenderers.Clear();
            _zoneObjects.Clear();
            _buildingRenderers.Clear();
            _buildingObjects.Clear();

            if (MapState == null) return;

            for (int x = 0; x < MapState.Width; x++)
            {
                for (int y = 0; y < MapState.Height; y++)
                {
                    SpawnTerrainTile(x, y, MapState.GetTerrain(x, y), MapState.GetElevation(x, y));
                }
            }
            foreach (var z in MapState.Zones.Values)
                SpawnZoneVisual(z);
            foreach (var b in MapState.Buildings)
                SpawnBuildingVisual(b);

            RebuildUndergroundLayer();
            RebuildServedWaterLayer();
            RebuildUnpoweredMarkers();
            RebuildDisasterLayer();
            SetUndergroundView(IsUndergroundView);
        }

        private void SpawnTerrainTile(int x, int y, string terrainId, int elev)
        {
            var go = new GameObject($"Tile_{x}_{y}");
            go.transform.SetParent(_terrainRoot, false);
            go.transform.position = IsometricGrid.GridToWorld(x, y, elev);

            var sr = go.AddComponent<SpriteRenderer>();
            bool isWater = terrainId == "xter-10" || terrainId.StartsWith("xter-3");
            Sprite sp = (isWater && _waterFrames.Count > 0)
                ? _waterFrames[0]
                : (ArtCatalog.Instance.LoadWorldSprite(terrainId) ?? ArtCatalog.Instance.LoadWorldSprite("xter-00"));
            sr.sprite = sp ?? CreateFallbackDiamondSprite(isWater ? new Color(0.28f, 0.56f, 0.68f, 1f) : new Color(0.55f, 0.72f, 0.52f, 1f));
            sr.sortingOrder = IsometricGrid.ComputeSortingOrder(x, y, 1, 1, 0);

            _terrainRenderers[new Vector2Int(x, y)] = sr;
            if (isWater) _waterTileRenderers.Add(sr);
        }

        private void HandleTerrainChanged(TileCellDto cell)
        {
            var key = new Vector2Int(cell.x, cell.y);
            if (_terrainRenderers.TryGetValue(key, out var sr) && sr != null)
            {
                _waterTileRenderers.Remove(sr);
                Destroy(sr.gameObject);
                _terrainRenderers.Remove(key);
            }
            SpawnTerrainTile(cell.x, cell.y, cell.terrainId, cell.elevation);
            SetUndergroundView(IsUndergroundView);
        }

        private void HandleZoneChanged(ZoneCellDto zone, bool removed)
        {
            var key = new Vector2Int(zone.x, zone.y);
            if (_zoneObjects.TryGetValue(key, out var old))
            {
                _zoneObjects.Remove(key);
                if (old != null) Destroy(old);
            }
            if (!removed) SpawnZoneVisual(zone);
        }

        private void SpawnZoneVisual(ZoneCellDto z)
        {
            var key = new Vector2Int(z.x, z.y);
            var go = new GameObject($"Zone_{z.x}_{z.y}");
            go.transform.SetParent(_zoneRoot, false);
            go.transform.position = IsometricGrid.GridToWorld(z.x, z.y, MapState.GetElevation(z.x, z.y));

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtCatalog.Instance.LoadWorldSprite(z.zoneId) ?? CreateFallbackDiamondSprite(new Color(0.45f, 0.85f, 0.50f, 0.5f));
            sr.sortingOrder = IsometricGrid.ComputeSortingOrder(z.x, z.y, 1, 1, 2);
            _zoneObjects[key] = go;
        }

        private void RebuildUndergroundLayer()
        {
            ClearChildren(_undergroundRoot);
            if (MapState == null) return;

            foreach (var u in MapState.Underground.Values)
            {
                var go = new GameObject($"Pipe_{u.x}_{u.y}");
                go.transform.SetParent(_undergroundRoot, false);
                go.transform.position = IsometricGrid.GridToWorld(u.x, u.y, MapState.GetElevation(u.x, u.y));

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = ArtCatalog.Instance.LoadWorldSprite(u.assetId) ?? ArtCatalog.Instance.LoadWorldSprite("xund-10");
                sr.color = u.watered ? new Color(0.55f, 0.92f, 1f, 1f) : new Color(0.85f, 0.75f, 0.65f, 0.92f);
                sr.sortingOrder = IsometricGrid.ComputeSortingOrder(u.x, u.y, 1, 1, 14);
            }
        }

        private void RebuildServedWaterLayer()
        {
            ClearChildren(_servedWaterRoot);
            if (MapState == null || _servedWaterSprite == null) return;

            foreach (var c in MapState.WateredCoords)
            {
                var go = new GameObject($"Watered_{c.x}_{c.y}");
                go.transform.SetParent(_servedWaterRoot, false);
                go.transform.position = IsometricGrid.GridToWorld(c.x, c.y, MapState.GetElevation(c.x, c.y));

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _servedWaterSprite;
                sr.color = new Color(0.5f, 0.9f, 1f, 0.45f);
                sr.sortingOrder = IsometricGrid.ComputeSortingOrder(c.x, c.y, 1, 1, 12);
            }
        }

        private void RebuildUnpoweredMarkers()
        {
            ClearChildren(_markersRoot);
            _unpoweredMarkerRenderers.Clear();
            if (MapState == null || _unpoweredSprite == null) return;

            foreach (var c in MapState.UnpoweredCoords)
            {
                var go = new GameObject($"Unpowered_{c.x}_{c.y}");
                go.transform.SetParent(_markersRoot, false);
                go.transform.position = IsometricGrid.GridToWorld(c.x, c.y, MapState.GetElevation(c.x, c.y)) + new Vector3(0f, 0.85f, 0f);
                go.transform.localScale = Vector3.one * 0.65f;

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = _unpoweredSprite;
                sr.sortingOrder = 22000;
                _unpoweredMarkerRenderers.Add(sr);
            }
        }

        private void RebuildDisasterLayer()
        {
            ClearChildren(_disastersRoot);
            _disasterRenderers.Clear();
            if (MapState == null) return;

            foreach (var d in MapState.Disasters)
            {
                var go = new GameObject($"Disaster_{d.kind}_{d.x}_{d.y}");
                go.transform.SetParent(_disastersRoot, false);
                go.transform.position = IsometricGrid.GridToWorld(d.x, d.y, MapState.GetElevation(d.x, d.y));

                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = d.kind == "tornado"
                    ? (_tornadoFrames.Count > 0 ? _tornadoFrames[0] : null)
                    : (_fireFrames.Count > 0 ? _fireFrames[0] : null);
                sr.sortingOrder = 23000;
                _disasterRenderers.Add((d.kind, sr));
            }
        }

        private void SpawnBuildingVisual(BuildingInstanceDto b)
        {
            if (b == null || string.IsNullOrEmpty(b.instanceId) || _buildingObjects.ContainsKey(b.instanceId)) return;

            var entry = ArtCatalog.Instance.GetWorldEntry(b.assetId);
            int fw = b.w > 0 ? b.w : (entry != null ? entry.footprintW : 1);
            int fh = b.h > 0 ? b.h : (entry != null ? entry.footprintH : 1);
            int elev = MapState.GetElevation(b.x, b.y);

            var go = new GameObject($"Bld_{b.assetId}_{b.x}_{b.y}");
            go.transform.SetParent(_buildingsRoot, false);
            go.transform.position = IsometricGrid.FootprintCenterToWorld(b.x, b.y, fw, fh, elev);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = ArtCatalog.Instance.LoadWorldSprite(b.assetId) ?? CreateFallbackDiamondSprite(new Color(0.84f, 0.77f, 0.60f, 1f));
            bool isSurfaceNetwork = entry != null && (entry.family.StartsWith("surface-") || b.assetId.StartsWith("xbld-1d") || b.assetId.StartsWith("xbld-1e"));
            sr.sortingOrder = IsometricGrid.ComputeSortingOrder(b.x, b.y, fw, fh, isSurfaceNetwork ? 4 : 10);
            sr.color = IsUndergroundView ? new Color(0.65f, 0.72f, 0.78f, 0.22f) : Color.white;

            _buildingObjects[b.instanceId] = go;
            _buildingRenderers[b.instanceId] = sr;
        }

        private void UpdateBuildingVisual(BuildingInstanceDto b)
        {
            if (b == null || string.IsNullOrEmpty(b.instanceId)) return;
            if (_buildingRenderers.TryGetValue(b.instanceId, out var sr) && sr != null)
            {
                var sp = ArtCatalog.Instance.LoadWorldSprite(b.assetId);
                if (sp != null) sr.sprite = sp;
            }
        }

        private void DestroyBuildingVisual(string instanceId)
        {
            _buildingRenderers.Remove(instanceId);
            if (_buildingObjects.TryGetValue(instanceId, out var go))
            {
                _buildingObjects.Remove(instanceId);
                if (go != null) Destroy(go);
            }
        }

        private void Update()
        {
            if (MapState == null || Camera.main == null) return;

            // 快捷键 U 切换地上 / 地下管网视图
            if (Input.GetKeyDown(KeyCode.U) && (EventSystem.current == null || EventSystem.current.currentSelectedGameObject == null))
            {
                SetUndergroundView(!IsUndergroundView);
            }

            UpdateAnimations();

            bool overUi = IsPointerOverUi();
            Vector3 screenPos = Input.touchCount == 1 ? (Vector3)Input.GetTouch(0).position : Input.mousePosition;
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
                    HandlePrimaryTileAction(cell);
            }
        }

        private void UpdateAnimations()
        {
            _animTimer += Time.deltaTime;
            if (_animTimer >= 0.22f)
            {
                _animTimer = 0f;
                _animFrame++;

                if (_waterFrames.Count > 0)
                {
                    Sprite wSp = _waterFrames[_animFrame % _waterFrames.Count];
                    for (int i = 0; i < _waterTileRenderers.Count; i++)
                    {
                        if (_waterTileRenderers[i] != null)
                            _waterTileRenderers[i].sprite = wSp;
                    }
                }
                for (int i = 0; i < _disasterRenderers.Count; i++)
                {
                    var (kind, sr) = _disasterRenderers[i];
                    if (sr == null) continue;
                    if (kind == "tornado" && _tornadoFrames.Count > 0)
                        sr.sprite = _tornadoFrames[_animFrame % _tornadoFrames.Count];
                    else if (_fireFrames.Count > 0)
                        sr.sprite = _fireFrames[_animFrame % _fireFrames.Count];
                }
            }

            // 断电告警轻微呼吸闪烁
            if (_unpoweredMarkerRenderers.Count > 0)
            {
                float pulse = 0.55f + 0.45f * Mathf.Sin(Time.time * 5.2f);
                Color c = new Color(1f, 1f, 1f, pulse);
                for (int i = 0; i < _unpoweredMarkerRenderers.Count; i++)
                {
                    if (_unpoweredMarkerRenderers[i] != null)
                        _unpoweredMarkerRenderers[i].color = c;
                }
            }

            UpdateRoadVehicles();
        }

        public void UpdateRemoteCursor(CursorMovePayload cur)
        {
            if (cur == null || string.IsNullOrEmpty(cur.playerId) || _remoteCursorsRoot == null || MapState == null) return;
            if (!MapState.InBounds(cur.x, cur.y)) return;
            if (!_remoteCursors.TryGetValue(cur.playerId, out var sr) || sr == null)
            {
                var go = new GameObject("RemoteCursor_" + cur.playerId);
                go.transform.SetParent(_remoteCursorsRoot, false);
                sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 24800;
                sr.transform.localScale = new Vector3(0.28f, 0.28f, 1f);
                _remoteCursors[cur.playerId] = sr;
            }
            var sp = ArtCatalog.Instance.LoadUiSprite(string.IsNullOrEmpty(cur.avatarId) ? "avatar_01" : cur.avatarId) ?? _cursorHoverSprite;
            if (sp != null) sr.sprite = sp;
            sr.transform.position = IsometricGrid.GridToWorld(cur.x, cur.y, MapState.GetElevation(cur.x, cur.y)) + new Vector3(0f, 0.65f, 0f);
            sr.color = new Color(1f, 1f, 1f, 0.9f);
        }

        private void UpdateRoadVehicles()
        {
            if (_vehiclesRoot == null || MapState == null || IsUndergroundView || (_carSprite == null && _dispatchSprite == null)) return;
            _roadCoords.Clear();
            foreach (var b in MapState.Buildings)
            {
                if (!string.IsNullOrEmpty(b.assetId) && (b.assetId.StartsWith("xbld-1d") || b.assetId.StartsWith("xbld-1e") || b.assetId.StartsWith("xbld-1f") || b.assetId.StartsWith("xbld-2")))
                    _roadCoords.Add(new Vector2Int(b.x, b.y));
            }
            int targetCount = _roadCoords.Count >= 3 ? Mathf.Min(4, _roadCoords.Count / 3) : 0;
            while (_roadVehicles.Count < targetCount)
            {
                var go = new GameObject("RoadVehicle_" + _roadVehicles.Count);
                go.transform.SetParent(_vehiclesRoot, false);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sortingOrder = 16500;
                sr.transform.localScale = new Vector3(0.55f, 0.55f, 1f);
                _roadVehicles.Add(sr);
            }
            for (int i = 0; i < _roadVehicles.Count; i++)
            {
                var sr = _roadVehicles[i];
                if (sr == null) continue;
                bool active = i < targetCount && _roadCoords.Count >= 2;
                sr.enabled = active;
                if (!active) continue;

                bool hasDisaster = MapState.Disasters.Count > 0;
                sr.sprite = (hasDisaster && i == 0 && _dispatchSprite != null) ? _dispatchSprite : (_carSprite ?? _dispatchSprite);
                float t = (Time.time * (hasDisaster && i == 0 ? 0.85f : 0.45f) + i * 0.37f) % _roadCoords.Count;
                int idx0 = Mathf.FloorToInt(t) % _roadCoords.Count;
                int idx1 = (idx0 + 1) % _roadCoords.Count;
                float frac = t - Mathf.Floor(t);
                Vector3 p0 = IsometricGrid.GridToWorld(_roadCoords[idx0].x, _roadCoords[idx0].y, MapState.GetElevation(_roadCoords[idx0].x, _roadCoords[idx0].y));
                Vector3 p1 = IsometricGrid.GridToWorld(_roadCoords[idx1].x, _roadCoords[idx1].y, MapState.GetElevation(_roadCoords[idx1].x, _roadCoords[idx1].y));
                sr.transform.position = Vector3.Lerp(p0, p1, frac) + new Vector3(0f, 0.14f, 0f);
            }
        }

        private void UpdateCursor(Vector2Int cell, bool visible)
        {
            if (_cursorRenderer == null) return;
            _cursorRenderer.enabled = visible;
            if (_rangeRingRenderer != null) _rangeRingRenderer.enabled = false;
            if (!visible) return;

            _cursorSendTimer += Time.deltaTime;
            if (_cursorSendTimer >= 0.28f && cell != _lastSentCursor)
            {
                _cursorSendTimer = 0f;
                _lastSentCursor = cell;
                OnLocalCursorChanged?.Invoke(cell);
            }

            int fw = 1, fh = 1;
            if (!IsBattleModeActive && CurrentMode == BuildToolMode.PlaceBuilding)
            {
                var entry = ArtCatalog.Instance.GetWorldEntry(SelectedAssetId);
                if (entry != null)
                {
                    fw = Mathf.Max(1, entry.footprintW);
                    fh = Mathf.Max(1, entry.footprintH);
                }
            }
            Vector3 pos = IsometricGrid.FootprintCenterToWorld(cell.x, cell.y, fw, fh, MapState.GetElevation(cell.x, cell.y));
            _cursorRenderer.transform.position = pos;
            _cursorRenderer.transform.localScale = new Vector3(fw * 0.78f, fh * 0.78f, 1f);

            bool showRange = IsBattleModeActive ||
                (CurrentMode == BuildToolMode.PlaceBuilding && (SelectedAssetId == "xbld-c8" || SelectedAssetId == "xbld-c9" || SelectedAssetId == "xbld-dc" || SelectedAssetId == "xbld-eb" || SelectedAssetId == "xbld-d0" || SelectedAssetId == "xbld-d1"));
            if (showRange && _rangeRingRenderer != null && _rangeRingSprite != null)
            {
                _rangeRingRenderer.enabled = true;
                _rangeRingRenderer.sprite = _rangeRingSprite;
                _rangeRingRenderer.transform.position = pos;
                _rangeRingRenderer.transform.localScale = new Vector3(IsBattleModeActive ? 2.6f : 3.2f, IsBattleModeActive ? 1.5f : 1.8f, 1f);
                _rangeRingRenderer.color = new Color(0.55f, 0.95f, 0.85f, 0.42f);
            }

            bool valid = true;
            if (!IsBattleModeActive)
            {
                if (CurrentMode == BuildToolMode.PlaceBuilding) valid = MapState.CanPlace(cell.x, cell.y, fw, fh);
                else if (CurrentMode == BuildToolMode.PlaceZone) valid = !MapState.IsWater(cell.x, cell.y);
                else if (CurrentMode == BuildToolMode.Bulldoze) valid = IsUndergroundView ? MapState.HasUnderground(cell.x, cell.y) : !string.IsNullOrEmpty(MapState.GetOccupantId(cell.x, cell.y));
            }

            _cursorRenderer.sprite = (!IsBattleModeActive && CurrentMode == BuildToolMode.Inspect) ? _cursorHoverSprite : (valid ? _cursorValidSprite : _cursorInvalidSprite);
            _cursorRenderer.color = Color.white;
        }

        private void HandlePrimaryTileAction(Vector2Int cell)
        {
            if (!MapState.InBounds(cell.x, cell.y)) return;
            if (IsBattleModeActive)
            {
                OnBattleTileClicked?.Invoke(cell);
                return;
            }

            switch (CurrentMode)
            {
                case BuildToolMode.PlaceBuilding:
                    var entry = ArtCatalog.Instance.GetWorldEntry(SelectedAssetId);
                    int fw = entry != null ? Mathf.Max(1, entry.footprintW) : 1;
                    int fh = entry != null ? Mathf.Max(1, entry.footprintH) : 1;
                    if (MapState.CanPlace(cell.x, cell.y, fw, fh))
                        OnRequestPlace?.Invoke(SelectedAssetId, cell.x, cell.y, fw, fh);
                    break;
                case BuildToolMode.PlaceZone:
                    if (!MapState.IsWater(cell.x, cell.y))
                        OnRequestPlaceZone?.Invoke(SelectedAssetId, cell.x, cell.y);
                    break;
                case BuildToolMode.PlaceUndergroundPipe:
                    OnRequestPlaceUnderground?.Invoke("pipe", cell.x, cell.y);
                    break;
                case BuildToolMode.EditTerrain:
                    OnRequestEditTerrain?.Invoke(SelectedSubAction, cell.x, cell.y);
                    break;
                case BuildToolMode.TriggerDisaster:
                    OnRequestTriggerDisaster?.Invoke(SelectedSubAction, cell.x, cell.y);
                    break;
                case BuildToolMode.DispatchEmergency:
                    OnRequestDispatchEmergency?.Invoke(cell.x, cell.y);
                    break;
                case BuildToolMode.Bulldoze:
                    OnRequestBulldoze?.Invoke(cell.x, cell.y, IsUndergroundView);
                    break;
                case BuildToolMode.Inspect:
                    OnTileInspected?.Invoke(cell, MapState.GetOccupantId(cell.x, cell.y));
                    break;
            }
        }

        private static bool IsPointerOverUi()
        {
            if (EventSystem.current == null) return false;
            if (EventSystem.current.IsPointerOverGameObject()) return true;
            if (Input.touchCount > 0 && EventSystem.current.IsPointerOverGameObject(Input.GetTouch(0).fingerId)) return true;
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
