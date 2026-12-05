using System;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.CameraControl;
using Yunjian.World;

namespace Yunjian.UI
{
    public enum MinimapLayerMode
    {
        Overview,
        PowerGrid,
        WaterCoverage,
        UndergroundPipes
    }

    /// <summary>
    /// Interactive minimap with 4 live heatmap modes (Overview / Power / Water / Underground Pipes).
    /// Clicking inside the minimap smoothly moves the isometric camera to that tile.
    /// </summary>
    public class MinimapPanel : MonoBehaviour
    {
        private CityMapState _state;
        private IsometricCameraController _cam;
        private RawImage _mapImage;
        private Texture2D _tex;
        private Text _modeLabel;
        private MinimapLayerMode _mode = MinimapLayerMode.Overview;

        public void Initialize(Transform parent, CityMapState state, IsometricCameraController cam)
        {
            _state = state;
            _cam = cam;

            var root = TaoistUiFactory.CreatePanel(parent, "MinimapPanel", "panel_content", TaoistUiFactory.PaperFallback);
            var rt = root.rectTransform;
            rt.anchorMin = new Vector2(1f, 0f);
            rt.anchorMax = new Vector2(1f, 0f);
            rt.pivot = new Vector2(1f, 0f);
            rt.anchoredPosition = new Vector2(-14, 154);
            rt.sizeDelta = new Vector2(270, 290);

            _modeLabel = TaoistUiFactory.CreateText(root.transform, "ModeLabel", "小地图 · 总览", 18, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var mlRt = _modeLabel.rectTransform;
            mlRt.anchorMin = new Vector2(0f, 1f);
            mlRt.anchorMax = new Vector2(1f, 1f);
            mlRt.pivot = new Vector2(0.5f, 1f);
            mlRt.anchoredPosition = new Vector2(0, -14);
            mlRt.sizeDelta = new Vector2(-24, 28);

            var imgGo = new GameObject("MapTex", typeof(RectTransform), typeof(RawImage), typeof(Button));
            imgGo.transform.SetParent(root.transform, false);
            _mapImage = imgGo.GetComponent<RawImage>();
            var iRt = _mapImage.rectTransform;
            iRt.anchorMin = new Vector2(0.5f, 0.5f);
            iRt.anchorMax = new Vector2(0.5f, 0.5f);
            iRt.anchoredPosition = new Vector2(0, 6);
            iRt.sizeDelta = new Vector2(190, 190);
            imgGo.GetComponent<Button>().onClick.AddListener(OnClickMinimap);

            // 4 heatmap mode tabs at bottom of minimap
            var row = new GameObject("HeatTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(root.transform, false);
            var rRt = row.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0f, 0f);
            rRt.anchorMax = new Vector2(1f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f);
            rRt.anchoredPosition = new Vector2(0, 14);
            rRt.sizeDelta = new Vector2(-30, 34);
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 4;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            AddModeBtn(row.transform, "总览", MinimapLayerMode.Overview);
            AddModeBtn(row.transform, "电网", MinimapLayerMode.PowerGrid);
            AddModeBtn(row.transform, "供水", MinimapLayerMode.WaterCoverage);
            AddModeBtn(row.transform, "管网", MinimapLayerMode.UndergroundPipes);

            _state.OnMapRebuilt += Redraw;
            _state.OnBuildingAdded += _ => Redraw();
            _state.OnBuildingDeleted += _ => Redraw();
            _state.OnZoneChanged += (_, __) => Redraw();
            _state.OnUndergroundChanged += Redraw;
            _state.OnTerrainChanged += _ => Redraw();
            _state.OnStatsUpdated += _ => Redraw();
            _state.OnDisastersChanged += Redraw;

            Redraw();
        }

        private void AddModeBtn(Transform parent, string label, MinimapLayerMode mode)
        {
            var btn = TaoistUiFactory.CreateButton(parent, "Mode_" + mode, label, "button_secondary", 14, () =>
            {
                _mode = mode;
                _modeLabel.text = "小地图 · " + label;
                Redraw();
            });
            var t = btn.GetComponentInChildren<Text>();
            if (t != null) t.color = TaoistUiFactory.InkDark;
        }

        public void Redraw()
        {
            if (_state == null || _mapImage == null) return;
            int w = Mathf.Max(8, _state.Width);
            int h = Mathf.Max(8, _state.Height);
            if (_tex == null || _tex.width != w || _tex.height != h)
            {
                _tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                _tex.filterMode = FilterMode.Point;
                _mapImage.texture = _tex;
            }

            var cols = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    cols[(h - 1 - y) * w + x] = SampleCellColor(x, y);
                }
            }

            // Highlight active disasters in bright crimson/orange
            foreach (var d in _state.Disasters)
            {
                if (_state.InBounds(d.x, d.y))
                    cols[(h - 1 - d.y) * w + d.x] = new Color(1f, 0.2f, 0.1f, 1f);
            }

            _tex.SetPixels(cols);
            _tex.Apply();
        }

        private Color SampleCellColor(int x, int y)
        {
            bool isWater = _state.IsWater(x, y);
            string occ = _state.GetOccupantId(x, y);

            switch (_mode)
            {
                case MinimapLayerMode.PowerGrid:
                    if (isWater) return new Color(0.16f, 0.25f, 0.32f, 1f);
                    if (_state.IsUnpowered(x, y)) return new Color(0.92f, 0.18f, 0.18f, 1f);
                    if (!string.IsNullOrEmpty(occ)) return new Color(0.98f, 0.84f, 0.22f, 1f);
                    return new Color(0.24f, 0.27f, 0.25f, 1f);

                case MinimapLayerMode.WaterCoverage:
                    if (isWater) return new Color(0.14f, 0.45f, 0.72f, 1f);
                    if (_state.IsWatered(x, y)) return new Color(0.32f, 0.80f, 0.92f, 1f);
                    return new Color(0.42f, 0.37f, 0.30f, 1f);

                case MinimapLayerMode.UndergroundPipes:
                    if (_state.HasUnderground(x, y))
                        return _state.IsWatered(x, y) ? new Color(0.18f, 0.88f, 1f, 1f) : new Color(0.82f, 0.62f, 0.35f, 1f);
                    return isWater ? new Color(0.12f, 0.26f, 0.38f, 1f) : new Color(0.22f, 0.20f, 0.19f, 1f);

                default:
                    if (isWater) return new Color(0.22f, 0.56f, 0.68f, 1f);
                    if (!string.IsNullOrEmpty(occ) && _state.TryGetBuilding(occ, out var b))
                    {
                        if (b.assetId.StartsWith("xbld-1d") || b.assetId.StartsWith("xbld-1e") || b.assetId.StartsWith("xbld-2"))
                            return new Color(0.45f, 0.44f, 0.41f, 1f);
                        if (b.assetId.StartsWith("xbld-c") || b.assetId.StartsWith("xbld-0e"))
                            return new Color(0.95f, 0.78f, 0.25f, 1f);
                        if (b.assetId.StartsWith("xbld-d0") || b.assetId.StartsWith("xbld-f3"))
                            return new Color(0.20f, 0.66f, 0.56f, 1f);
                        return new Color(0.84f, 0.68f, 0.42f, 1f);
                    }
                    if (_state.Zones.ContainsKey(new Vector2Int(x, y)))
                        return new Color(0.48f, 0.84f, 0.46f, 1f);
                    float elevBoost = _state.GetElevation(x, y) * 0.08f;
                    return new Color(0.55f + elevBoost, 0.72f + elevBoost, 0.52f + elevBoost, 1f);
            }
        }

        private void OnClickMinimap()
        {
            if (_cam == null || _state == null || _mapImage == null) return;
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_mapImage.rectTransform, Input.mousePosition, null, out Vector2 local))
            {
                Rect r = _mapImage.rectTransform.rect;
                float u = Mathf.InverseLerp(r.xMin, r.xMax, local.x);
                float v = Mathf.InverseLerp(r.yMax, r.yMin, local.y);
                int gx = Mathf.Clamp(Mathf.RoundToInt(u * (_state.Width - 1)), 0, _state.Width - 1);
                int gy = Mathf.Clamp(Mathf.RoundToInt(v * (_state.Height - 1)), 0, _state.Height - 1);
                _cam.FocusOnGrid(gx * 2, gy * 2);
            }
        }
    }
}
