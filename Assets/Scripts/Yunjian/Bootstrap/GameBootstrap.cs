using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using Yunjian.CameraControl;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.Platform;
using Yunjian.UI;
using Yunjian.World;

namespace Yunjian.Bootstrap
{
    /// <summary>
    /// Single runtime entry point for Yun Jian Cheng Ji V2 across PC, Android, iOS, WebGL, and WeChat MiniGame.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public string defaultServerUrl = "http://127.0.0.1:18080";
        public string defaultDefenseUrl = "http://127.0.0.1:18081";

        private YunjianNetClient _net;
        private DefenseNetClient _defenseNet;
        private CityMapState _mapState;
        private CityWorldRenderer _worldRenderer;
        private DefenseBattleRenderer _battleRenderer;
        private IsometricCameraController _cameraCtrl;
        private YunjianUiController _ui;
        private int _offlineSeq = 1;

        private void Start()
        {
            Application.targetFrameRate = 60;
            PlatformServiceLocator.Initialize();
            string savedTheme = PlatformServiceLocator.Current.LoadPreference("spring_theme", "1");
            TaoistUiFactory.SetSpringFestivalTheme(savedTheme != "0");

            EnsureEventSystem();
            if (GetComponent<GamepadNavigationController>() == null)
                gameObject.AddComponent<GamepadNavigationController>();
            if (GetComponent<YunjianAudioAndFeedback>() == null)
                gameObject.AddComponent<YunjianAudioAndFeedback>();
            ArtCatalog.Instance.Load();

            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            if (cam.GetComponent<AudioListener>() == null)
                cam.gameObject.AddComponent<AudioListener>();
            _cameraCtrl = cam.GetComponent<IsometricCameraController>() ?? cam.gameObject.AddComponent<IsometricCameraController>();

            var netGo = new GameObject("YunjianNetClient");
            netGo.transform.SetParent(transform, false);
            _net = netGo.AddComponent<YunjianNetClient>();
            _net.serverBaseUrl = defaultServerUrl;
            _net.defenseBaseUrl = defaultDefenseUrl;

            var defNetGo = new GameObject("DefenseNetClient");
            defNetGo.transform.SetParent(transform, false);
            _defenseNet = defNetGo.AddComponent<DefenseNetClient>();
            _defenseNet.defenseBaseUrl = defaultDefenseUrl;

            _mapState = new CityMapState();
            var worldGo = new GameObject("CityWorld");
            worldGo.transform.SetParent(transform, false);
            _worldRenderer = worldGo.AddComponent<CityWorldRenderer>();
            _worldRenderer.Initialize(_mapState);

            var battleWorldGo = new GameObject("DefenseBattleWorld");
            battleWorldGo.transform.SetParent(transform, false);
            _battleRenderer = battleWorldGo.AddComponent<DefenseBattleRenderer>();
            _battleRenderer.Initialize(_mapState);

            // Wire authoritative server V2/V3 broadcasts -> CityMapState & Renderer
            _net.OnCitySnapshot += snap =>
            {
                _mapState.ApplySnapshot(snap);
                _cameraCtrl.FocusOnGrid(_mapState.Width, _mapState.Height);
            };
            _net.OnBuildingPlaced += b => _mapState.ApplyBuildingPlaced(b);
            _net.OnBuildingsUpdated += u => _mapState.ApplyBuildingsUpdated(u);
            _net.OnBuildingRemoved += r => _mapState.ApplyBuildingRemoved(r.instanceId, r.x, r.y);
            _net.OnZoneUpdated += z => _mapState.ApplyZoneUpdated(z);
            _net.OnUndergroundUpdated += u => _mapState.ApplyUndergroundUpdated(u);
            _net.OnTerrainUpdated += t => _mapState.ApplyTerrainUpdated(t);
            _net.OnDisastersUpdated += d => _mapState.ApplyDisastersUpdated(d);
            _net.OnCityTick += st => _mapState.ApplyStats(st);
            _net.OnRosterUpdated += ros => _mapState.ApplyRosterUpdated(ros);
            _net.OnCursorMoved += cur =>
            {
                if (cur != null && cur.playerId != _net.PlayerId)
                    _worldRenderer.UpdateRemoteCursor(cur);
            };
            _worldRenderer.OnLocalCursorChanged += cell =>
            {
                if (_net.IsOnline) _net.SendCursorMove(cell.x, cell.y);
            };

            // Wire player build / zone / underground / terrain / disaster actions -> server (with offline fallback)
            _worldRenderer.OnRequestPlace += (assetId, x, y, w, h) =>
            {
                YunjianAudioAndFeedback.Instance?.PlayBuildClick();
                YunjianAudioAndFeedback.Instance?.SpawnWorldFloatText(IsometricGrid.GridToWorld(x, y, _mapState.GetElevation(x, y)), "兴建落成", new Color(0.95f, 0.85f, 0.35f, 1f), 0.7f, 0.10f);
                if (_net.IsOnline)
                    _net.SendPlaceBuilding(assetId, x, y, w, h);
                else
                    _mapState.ApplyBuildingPlaced(new BuildingInstanceDto
                    {
                        instanceId = "local-" + (_offlineSeq++),
                        assetId = assetId,
                        x = x,
                        y = y,
                        w = w,
                        h = h,
                        ownerId = "local",
                        ownerName = "本地城主",
                        builtAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds(),
                        powered = true,
                        watered = true
                    });
            };

            _worldRenderer.OnRequestPlaceZone += (zoneId, x, y) =>
            {
                if (_net.IsOnline) _net.SendPlaceZone(zoneId, x, y);
                else _mapState.ApplyZoneUpdated(new ZoneUpdatedPayload { zone = new ZoneCellDto { x = x, y = y, zoneId = zoneId }, removed = false });
            };

            _worldRenderer.OnRequestPlaceUnderground += (kind, x, y) =>
            {
                if (_net.IsOnline) _net.SendPlaceUnderground(kind, x, y);
                else _mapState.ApplyUndergroundUpdated(new UndergroundUpdatedPayload
                {
                    updated = new List<UndergroundCellDto> { new UndergroundCellDto { x = x, y = y, assetId = "xund-10", watered = true } }
                });
            };

            _worldRenderer.OnRequestEditTerrain += (action, x, y) =>
            {
                if (_net.IsOnline) _net.SendEditTerrain(action, x, y);
                else
                {
                    int elev = _mapState.GetElevation(x, y);
                    string tid = _mapState.GetTerrain(x, y);
                    if (action == "raise") { elev = Mathf.Min(3, elev + 1); tid = "xter-00"; }
                    else if (action == "lower") elev = Mathf.Max(0, elev - 1);
                    else if (action == "water") { elev = 0; tid = "xter-10"; }
                    else if (action == "land") tid = "xter-00";
                    _mapState.ApplyTerrainUpdated(new TerrainUpdatedPayload { tile = new TileCellDto { x = x, y = y, terrainId = tid, elevation = elev } });
                }
            };

            _worldRenderer.OnRequestTriggerDisaster += (kind, x, y) =>
            {
                if (_net.IsOnline) _net.SendTriggerDisaster(kind, x, y);
                else _mapState.ApplyDisastersUpdated(new DisastersUpdatedPayload
                {
                    disasters = new List<DisasterInstanceDto> { new DisasterInstanceDto { disasterId = "local-dis", kind = kind, x = x, y = y, ttlTicks = 10 } }
                });
            };

            _worldRenderer.OnRequestDispatchEmergency += (x, y) =>
            {
                if (_net.IsOnline) _net.SendDispatchEmergency(x, y);
                else _mapState.ApplyDisastersUpdated(new DisastersUpdatedPayload { disasters = new List<DisasterInstanceDto>() });
            };

            _worldRenderer.OnRequestBulldoze += (x, y, underground) =>
            {
                if (_net.IsOnline) _net.SendBulldoze(x, y, underground);
                else if (underground) _mapState.ApplyUndergroundUpdated(new UndergroundUpdatedPayload { removed = new List<CoordDto> { new CoordDto { x = x, y = y } } });
                else _mapState.ApplyBuildingRemoved(null, x, y);
            };

            var uiGo = new GameObject("YunjianUI");
            uiGo.transform.SetParent(transform, false);
            _ui = uiGo.AddComponent<YunjianUiController>();
            _ui.Initialize(_net, _defenseNet, _mapState, _worldRenderer, _battleRenderer, _cameraCtrl);

            _mapState.LoadOfflineDemoCity();
            _cameraCtrl.FocusOnGrid(_mapState.Width, _mapState.Height);
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
            DontDestroyOnLoad(es);
        }
    }
}
