using System;
using UnityEngine;
using UnityEngine.EventSystems;
using Yunjian.CameraControl;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.UI;
using Yunjian.World;

namespace Yunjian.Bootstrap
{
    /// <summary>
    /// Single runtime entry point for Yun Jian Cheng Ji across PC, Android, iOS, WebGL, and WeChat MiniGame.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        public string defaultServerUrl = "http://127.0.0.1:18080";

        private YunjianNetClient _net;
        private CityMapState _mapState;
        private CityWorldRenderer _worldRenderer;
        private IsometricCameraController _cameraCtrl;
        private YunjianUiController _ui;
        private int _offlineSeq = 1;

        private void Start()
        {
            Application.targetFrameRate = 60;
            EnsureEventSystem();

            // 1. Load imported art catalog
            ArtCatalog.Instance.Load();

            // 2. Setup camera
            Camera cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera", typeof(Camera));
                camGo.tag = "MainCamera";
                cam = camGo.GetComponent<Camera>();
            }
            _cameraCtrl = cam.GetComponent<IsometricCameraController>() ?? cam.gameObject.AddComponent<IsometricCameraController>();

            // 3. Setup network client
            var netGo = new GameObject("YunjianNetClient");
            netGo.transform.SetParent(transform, false);
            _net = netGo.AddComponent<YunjianNetClient>();
            _net.serverBaseUrl = defaultServerUrl;

            // 4. Setup city map state & isometric world renderer
            _mapState = new CityMapState();
            var worldGo = new GameObject("CityWorld");
            worldGo.transform.SetParent(transform, false);
            _worldRenderer = worldGo.AddComponent<CityWorldRenderer>();
            _worldRenderer.Initialize(_mapState);

            // Wire network events -> authoritative city state
            _net.OnCitySnapshot += snap =>
            {
                _mapState.ApplySnapshot(snap);
                _cameraCtrl.FocusOnGrid(_mapState.Width, _mapState.Height);
            };
            _net.OnBuildingPlaced += b => _mapState.ApplyBuildingPlaced(b);
            _net.OnBuildingRemoved += r => _mapState.ApplyBuildingRemoved(r.instanceId, r.x, r.y);
            _net.OnCityTick += st => _mapState.ApplyStats(st);

            // Wire player build/bulldoze actions -> server (or local sandbox when offline)
            _worldRenderer.OnRequestPlace += (assetId, x, y, w, h) =>
            {
                if (_net.IsOnline)
                {
                    _net.SendPlaceBuilding(assetId, x, y, w, h);
                }
                else
                {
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
                        builtAtUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds()
                    });
                }
            };

            _worldRenderer.OnRequestBulldoze += (x, y) =>
            {
                if (_net.IsOnline)
                    _net.SendBulldoze(x, y);
                else
                    _mapState.ApplyBuildingRemoved(null, x, y);
            };

            // 5. Setup Taoist UI shell
            var uiGo = new GameObject("YunjianUI");
            uiGo.transform.SetParent(transform, false);
            _ui = uiGo.AddComponent<YunjianUiController>();
            _ui.Initialize(_net, _mapState, _worldRenderer);

            // Preload demo background grid behind login screen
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
