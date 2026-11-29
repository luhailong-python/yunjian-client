using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// Complete cross-platform Taoist Q-version UI shell:
    ///   - Login / Server Endpoint / City Selection Menu (with real city-day bg + transparent logo)
    ///   - In-Game HUD (Treasury, Population, Power, Water, Online Mayors, Connection status)
    ///   - Bottom Construction Palette wired directly to real art pack icons & building assetIds
    ///   - Live Multiplayer Chat Drawer
    /// </summary>
    public class YunjianUiController : MonoBehaviour
    {
        private struct PaletteTool
        {
            public string label;
            public string iconId;
            public BuildToolMode mode;
            public string assetId;
            public PaletteTool(string l, string i, BuildToolMode m, string a)
            {
                label = l; iconId = i; mode = m; assetId = a;
            }
        }

        private static readonly PaletteTool[] DefaultTools = new[]
        {
            new PaletteTool("宅邸", "housing",   BuildToolMode.PlaceBuilding, "xbld-70"),
            new PaletteTool("雅居", "housing",   BuildToolMode.PlaceBuilding, "xbld-71"),
            new PaletteTool("商肆", "commerce",  BuildToolMode.PlaceBuilding, "xbld-7c"),
            new PaletteTool("客栈", "commerce",  BuildToolMode.PlaceBuilding, "xbld-7d"),
            new PaletteTool("工坊", "industry",  BuildToolMode.PlaceBuilding, "xbld-84"),
            new PaletteTool("青石路", "road",     BuildToolMode.PlaceBuilding, "xbld-1d"),
            new PaletteTool("灵风电", "power",    BuildToolMode.PlaceBuilding, "xbld-c8"),
            new PaletteTool("引水坊", "water",    BuildToolMode.PlaceBuilding, "xbld-dc"),
            new PaletteTool("府衙3x3", "police",  BuildToolMode.PlaceBuilding, "xbld-d0"),
            new PaletteTool("游园", "park",      BuildToolMode.PlaceBuilding, "xbld-0d"),
            new PaletteTool("青松", "trees",     BuildToolMode.PlaceBuilding, "xbld-06"),
            new PaletteTool("拆除", "bulldoze",  BuildToolMode.Bulldoze,      ""),
            new PaletteTool("巡查", "query",     BuildToolMode.Inspect,       ""),
        };

        private YunjianNetClient _net;
        private CityMapState _mapState;
        private CityWorldRenderer _renderer;

        private GameObject _loginRoot;
        private GameObject _hudRoot;

        private InputField _serverUrlInput;
        private InputField _accountInput;
        private InputField _nicknameInput;
        private InputField _cityNameInput;
        private Text _loginStatusText;
        private Transform _cityListContainer;

        private Text _topCityTitle;
        private Text _topStatsText;
        private Text _topNetStatus;
        private Text _toolHintText;
        private Text _chatLogText;
        private InputField _chatInput;
        private readonly List<string> _chatLines = new List<string>();
        private readonly List<Image> _toolHighlights = new List<Image>();

        public void Initialize(YunjianNetClient net, CityMapState mapState, CityWorldRenderer renderer)
        {
            _net = net;
            _mapState = mapState;
            _renderer = renderer;

            BuildCanvas();

            _mapState.OnStatsUpdated += RefreshHudStats;
            _mapState.OnMapRebuilt += () => RefreshHudStats(_mapState.Stats);
            _net.OnStatusChanged += HandleStatusChanged;
            _net.OnServerError += msg => AppendChat($"[系统异常] {msg}");
            _net.OnPresenceChanged += p => AppendChat($"[城池动态] {p.playerName} {(p.action == "joined" ? "进入" : "离开")}了城池（当前在线 {p.onlinePlayers} 人）");
            _net.OnChatReceived += c => AppendChat($"{c.senderName}：{c.text}");
            _renderer.OnTileInspected += (cell, occ) =>
                _toolHintText.text = $"巡查地格 ({cell.x}, {cell.y}) · 地形={_mapState.GetTerrain(cell.x, cell.y)} · 建筑={(string.IsNullOrEmpty(occ) ? "空地" : occ)}";

            SelectTool(0);
            ShowLoginMenu();
        }

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("YunjianCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var safeGo = new GameObject("SafeAreaRoot", typeof(RectTransform), typeof(SafeAreaFitter));
            safeGo.transform.SetParent(canvasGo.transform, false);
            TaoistUiFactory.Stretch(safeGo.GetComponent<RectTransform>(), 0, 0, 0, 0);

            BuildLoginPanel(safeGo.transform);
            BuildHud(safeGo.transform);
        }

        private void BuildLoginPanel(Transform parent)
        {
            _loginRoot = new GameObject("LoginScreen", typeof(RectTransform));
            _loginRoot.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_loginRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // Real Taoist city background
            var bg = TaoistUiFactory.CreatePanel(_loginRoot.transform, "Background", "city-day", new Color(0.84f, 0.89f, 0.86f, 1f));
            bg.preserveAspect = false;
            TaoistUiFactory.Stretch(bg.rectTransform, 0, 0, 0, 0);

            // Subtle translucent veil for crisp readability
            var veil = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            veil.transform.SetParent(_loginRoot.transform, false);
            veil.GetComponent<Image>().color = new Color(0.08f, 0.14f, 0.14f, 0.30f);
            TaoistUiFactory.Stretch(veil.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // Transparent Brand Logo at top center
            var logo = TaoistUiFactory.CreatePanel(_loginRoot.transform, "BrandLogo", "logo-primary", Color.clear);
            logo.preserveAspect = true;
            var logoRt = logo.rectTransform;
            logoRt.anchorMin = new Vector2(0.5f, 1f);
            logoRt.anchorMax = new Vector2(0.5f, 1f);
            logoRt.pivot = new Vector2(0.5f, 1f);
            logoRt.anchoredPosition = new Vector2(0, -28);
            logoRt.sizeDelta = new Vector2(680, 296);

            // Main Taoist 9-sliced panel
            var panel = TaoistUiFactory.CreatePanel(_loginRoot.transform, "LoginPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.anchoredPosition = new Vector2(0, -110);
            pRt.sizeDelta = new Vector2(1180, 620);

            // Left column: Login form
            var left = new GameObject("LeftForm", typeof(RectTransform));
            left.transform.SetParent(panel.transform, false);
            var lRt = left.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.5f, 1f);
            lRt.offsetMin = new Vector2(85, 68);
            lRt.offsetMax = new Vector2(-24, -76);

            var title = TaoistUiFactory.CreateText(left.transform, "Title", "联机城池接入（全平台 WebSocket / HTTP）", 28, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            SetAnchoredRow(title.rectTransform, 0, 44);

            _serverUrlInput = TaoistUiFactory.CreateInputField(left.transform, "ServerUrl", "服务端地址", _net.serverBaseUrl, 22);
            SetAnchoredRow(_serverUrlInput.GetComponent<RectTransform>(), -58, 56);

            _accountInput = TaoistUiFactory.CreateInputField(left.transform, "Account", "账号（自动注册）", "mayor01", 22);
            SetAnchoredRow(_accountInput.GetComponent<RectTransform>(), -128, 56);

            _nicknameInput = TaoistUiFactory.CreateInputField(left.transform, "Nickname", "城主道号", "青云子", 22);
            SetAnchoredRow(_nicknameInput.GetComponent<RectTransform>(), -198, 56);

            var loginBtn = TaoistUiFactory.CreateButton(left.transform, "LoginBtn", "登录并刷新联机城池", "button_primary", 24, OnClickLogin);
            SetAnchoredRow(loginBtn.GetComponent<RectTransform>(), -274, 68);

            var offlineBtn = TaoistUiFactory.CreateButton(left.transform, "OfflineBtn", "本地离线预览（立即验美术）", "button_secondary", 22, OnClickOfflinePreview);
            SetAnchoredRow(offlineBtn.GetComponent<RectTransform>(), -356, 60);

            _loginStatusText = TaoistUiFactory.CreateText(left.transform, "Status", $"平台：{YunjianNetClient.DetectPlatformTag()} · 就绪", 20, TaoistUiFactory.InkDark, TextAnchor.UpperLeft);
            SetAnchoredRow(_loginStatusText.GetComponent<RectTransform>(), -428, 52);

            // Right column: Online city list + Create city
            var right = new GameObject("RightCities", typeof(RectTransform));
            right.transform.SetParent(panel.transform, false);
            var rRt = right.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.offsetMin = new Vector2(24, 68);
            rRt.offsetMax = new Vector2(-85, -76);

            var rTitle = TaoistUiFactory.CreateText(right.transform, "CityListTitle", "在线多人城池列表（点击直接进入共建）", 26, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            SetAnchoredRow(rTitle.rectTransform, 0, 44);

            _cityNameInput = TaoistUiFactory.CreateInputField(right.transform, "NewCityName", "新开城池名称", "云岫仙城", 22);
            var cnRt = _cityNameInput.GetComponent<RectTransform>();
            cnRt.anchorMin = new Vector2(0f, 1f);
            cnRt.anchorMax = new Vector2(0.66f, 1f);
            cnRt.pivot = new Vector2(0f, 1f);
            cnRt.anchoredPosition = new Vector2(0, -58);
            cnRt.sizeDelta = new Vector2(0, 56);

            var createBtn = TaoistUiFactory.CreateButton(right.transform, "CreateCityBtn", "新建城池", "button_primary", 22, OnClickCreateCity);
            var cbRt = createBtn.GetComponent<RectTransform>();
            cbRt.anchorMin = new Vector2(0.68f, 1f);
            cbRt.anchorMax = new Vector2(1f, 1f);
            cbRt.pivot = new Vector2(0f, 1f);
            cbRt.anchoredPosition = new Vector2(0, -58);
            cbRt.sizeDelta = new Vector2(0, 56);

            var listBox = TaoistUiFactory.CreatePanel(right.transform, "CityListBox", "paper_tile", new Color(0.97f, 0.95f, 0.90f, 0.92f));
            var lbRt = listBox.rectTransform;
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(1f, 1f);
            lbRt.offsetMin = new Vector2(0, 0);
            lbRt.offsetMax = new Vector2(0, -130);

            var vlg = listBox.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 14, 14);
            vlg.spacing = 10;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _cityListContainer = listBox.transform;
        }

        private void BuildHud(Transform parent)
        {
            _hudRoot = new GameObject("GameHud", typeof(RectTransform));
            _hudRoot.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_hudRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // Top status bar
            var topBar = TaoistUiFactory.CreatePanel(_hudRoot.transform, "TopBar", "paper_tile", TaoistUiFactory.PaperFallback);
            var tbRt = topBar.rectTransform;
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0, -10);
            tbRt.sizeDelta = new Vector2(-24, 78);

            _topCityTitle = TaoistUiFactory.CreateText(topBar.transform, "CityTitle", "云间城记", 28, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            _topCityTitle.rectTransform.anchorMin = new Vector2(0f, 0f);
            _topCityTitle.rectTransform.anchorMax = new Vector2(0.24f, 1f);
            _topCityTitle.rectTransform.offsetMin = new Vector2(24, 6);
            _topCityTitle.rectTransform.offsetMax = new Vector2(0, -6);

            _topStatsText = TaoistUiFactory.CreateText(topBar.transform, "Stats", "银两 0 | 人口 0 | 电力 0/0 | 供水 0/0 | 在线 1", 22, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            _topStatsText.rectTransform.anchorMin = new Vector2(0.24f, 0f);
            _topStatsText.rectTransform.anchorMax = new Vector2(0.76f, 1f);
            _topStatsText.rectTransform.offsetMin = Vector2.zero;
            _topStatsText.rectTransform.offsetMax = Vector2.zero;

            _topNetStatus = TaoistUiFactory.CreateText(topBar.transform, "NetStatus", "就绪", 20, TaoistUiFactory.JadeAccent, TextAnchor.MiddleRight);
            _topNetStatus.rectTransform.anchorMin = new Vector2(0.76f, 0f);
            _topNetStatus.rectTransform.anchorMax = new Vector2(0.90f, 1f);
            _topNetStatus.rectTransform.offsetMin = Vector2.zero;
            _topNetStatus.rectTransform.offsetMax = new Vector2(-10, 0);

            var menuBtn = TaoistUiFactory.CreateButton(topBar.transform, "MenuBtn", "切换城池", "button_secondary", 20, () =>
            {
                _net.Disconnect();
                ShowLoginMenu();
            });
            var mbRt = menuBtn.GetComponent<RectTransform>();
            mbRt.anchorMin = new Vector2(0.91f, 0.14f);
            mbRt.anchorMax = new Vector2(0.99f, 0.86f);
            mbRt.offsetMin = Vector2.zero;
            mbRt.offsetMax = Vector2.zero;

            // Left-bottom multiplayer chat drawer
            var chatPanel = TaoistUiFactory.CreatePanel(_hudRoot.transform, "ChatPanel", "panel_content", new Color(0.95f, 0.92f, 0.85f, 0.90f));
            var cpRt = chatPanel.rectTransform;
            cpRt.anchorMin = new Vector2(0f, 0f);
            cpRt.anchorMax = new Vector2(0f, 0f);
            cpRt.pivot = new Vector2(0f, 0f);
            cpRt.anchoredPosition = new Vector2(14, 152);
            cpRt.sizeDelta = new Vector2(460, 260);

            _chatLogText = TaoistUiFactory.CreateText(chatPanel.transform, "ChatLog", "【城池公屏】欢迎来到云间城记！", 18, TaoistUiFactory.InkDark, TextAnchor.LowerLeft);
            TaoistUiFactory.Stretch(_chatLogText.rectTransform, 34, 72, -34, -28);

            _chatInput = TaoistUiFactory.CreateInputField(chatPanel.transform, "ChatInput", "输入联机城池消息...", "", 18);
            var ciRt = _chatInput.GetComponent<RectTransform>();
            ciRt.anchorMin = new Vector2(0f, 0f);
            ciRt.anchorMax = new Vector2(0.74f, 0f);
            ciRt.pivot = new Vector2(0f, 0f);
            ciRt.anchoredPosition = new Vector2(28, 22);
            ciRt.sizeDelta = new Vector2(-28, 42);

            var sendBtn = TaoistUiFactory.CreateButton(chatPanel.transform, "SendChatBtn", "发送", "button_primary", 18, () =>
            {
                if (!string.IsNullOrWhiteSpace(_chatInput.text))
                {
                    if (_net.IsOnline)
                        _net.SendChat(_chatInput.text);
                    else
                        AppendChat($"本地城主：{_chatInput.text}");
                    _chatInput.text = "";
                }
            });
            var sbRt = sendBtn.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.75f, 0f);
            sbRt.anchorMax = new Vector2(1f, 0f);
            sbRt.pivot = new Vector2(0f, 0f);
            sbRt.anchoredPosition = new Vector2(0, 22);
            sbRt.sizeDelta = new Vector2(-28, 42);

            // Bottom construction toolbar
            var bottomBar = TaoistUiFactory.CreatePanel(_hudRoot.transform, "BuildToolbar", "paper_tile", TaoistUiFactory.PaperFallback);
            var bbRt = bottomBar.rectTransform;
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 0f);
            bbRt.pivot = new Vector2(0.5f, 0f);
            bbRt.anchoredPosition = new Vector2(0, 10);
            bbRt.sizeDelta = new Vector2(-24, 132);

            _toolHintText = TaoistUiFactory.CreateText(bottomBar.transform, "ToolHint", "左键/点击放置建筑 · 右键/单指拖拽平移 · 滚轮/双指缩放", 18, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            _toolHintText.rectTransform.anchorMin = new Vector2(0f, 1f);
            _toolHintText.rectTransform.anchorMax = new Vector2(1f, 1f);
            _toolHintText.rectTransform.pivot = new Vector2(0.5f, 1f);
            _toolHintText.rectTransform.anchoredPosition = new Vector2(0, -4);
            _toolHintText.rectTransform.sizeDelta = new Vector2(-36, 26);

            var row = new GameObject("ToolRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(bottomBar.transform, false);
            TaoistUiFactory.Stretch(row.GetComponent<RectTransform>(), 16, 8, -16, -30);
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _toolHighlights.Clear();
            for (int i = 0; i < DefaultTools.Length; i++)
            {
                int idx = i;
                var tool = DefaultTools[i];
                var card = TaoistUiFactory.CreatePanel(row.transform, $"Tool_{tool.label}", "list_card_normal", new Color(0.92f, 0.89f, 0.82f, 1f));
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() => SelectTool(idx));
                _toolHighlights.Add(card);

                var icon = TaoistUiFactory.CreatePanel(card.transform, "Icon", tool.iconId, Color.clear);
                icon.preserveAspect = true;
                var iRt = icon.rectTransform;
                iRt.anchorMin = new Vector2(0.5f, 1f);
                iRt.anchorMax = new Vector2(0.5f, 1f);
                iRt.pivot = new Vector2(0.5f, 1f);
                iRt.anchoredPosition = new Vector2(0, -8);
                iRt.sizeDelta = new Vector2(54, 54);

                var lbl = TaoistUiFactory.CreateText(card.transform, "Name", tool.label, 18, TaoistUiFactory.InkDark, TextAnchor.LowerCenter);
                TaoistUiFactory.Stretch(lbl.rectTransform, 4, 6, -4, -58);
            }
        }

        private void SelectTool(int idx)
        {
            if (idx < 0 || idx >= DefaultTools.Length) return;
            var tool = DefaultTools[idx];
            _renderer.CurrentMode = tool.mode;
            _renderer.SelectedAssetId = tool.assetId;

            Sprite normalSp = ArtCatalog.Instance.LoadUiSprite("list_card_normal");
            Sprite selSp = ArtCatalog.Instance.LoadUiSprite("list_card_selected");
            for (int i = 0; i < _toolHighlights.Count; i++)
            {
                var img = _toolHighlights[i];
                if (normalSp != null && selSp != null)
                    img.sprite = (i == idx) ? selSp : normalSp;
                img.color = (i == idx) ? new Color(1f, 0.96f, 0.85f, 1f) : Color.white;
            }

            _toolHintText.text = tool.mode == BuildToolMode.PlaceBuilding
                ? $"当前建造：{tool.label}（{tool.assetId}）· 点击绿格放置，联机实时同步给所有在线城主"
                : (tool.mode == BuildToolMode.Bulldoze ? "当前工具：拆除 · 点击已有建筑移除" : "当前工具：巡查 · 点击地块查看详情");
        }

        private void OnClickLogin()
        {
            _loginStatusText.text = "正在登录服务端...";
            _net.Login(_serverUrlInput.text, _accountInput.text, _nicknameInput.text, resp =>
            {
                if (resp != null && resp.ok)
                {
                    _loginStatusText.text = $"登录成功：{resp.nickname} · 正在加载在线城池...";
                    RefreshCityList();
                }
                else
                {
                    _loginStatusText.text = "连接失败，请确认 go/city_node 已启动，或点击「本地离线预览」";
                }
            });
        }

        private void OnClickCreateCity()
        {
            if (string.IsNullOrEmpty(_net.AuthToken))
            {
                _loginStatusText.text = "请先点击「登录并刷新联机城池」";
                return;
            }
            _net.CreateCity(_cityNameInput.text, 24, 24, resp =>
            {
                if (resp != null && resp.ok && resp.city != null)
                {
                    EnterOnlineCity(resp.city.cityId);
                }
                else
                {
                    _loginStatusText.text = "创建城池失败：" + (resp?.error ?? "网络错误");
                }
            });
        }

        private void OnClickOfflinePreview()
        {
            _mapState.LoadOfflineDemoCity();
            ShowHud();
            _topNetStatus.text = "本地离线预览";
            AppendChat("已进入本地离线预览模式（可直接验证全部道家 Q 版美术和等距建造）");
        }

        private void RefreshCityList()
        {
            _net.ListCities(resp =>
            {
                for (int i = _cityListContainer.childCount - 1; i >= 0; i--)
                    Destroy(_cityListContainer.GetChild(i).gameObject);

                if (resp == null || !resp.ok || resp.cities == null || resp.cities.Count == 0)
                {
                    var empty = TaoistUiFactory.CreateText(_cityListContainer, "Empty", "暂无在线城池，请在上方输入城池名称点击「新建城池」", 20, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
                    return;
                }

                foreach (var c in resp.cities)
                {
                    string cid = c.cityId;
                    string label = $"{c.name}（城主：{c.ownerName} · 建筑 {c.buildingCount} · 在线 {c.onlinePlayers} 人）";
                    var btn = TaoistUiFactory.CreateButton(_cityListContainer, $"City_{cid}", label, "list_row_normal", 20, () => EnterOnlineCity(cid));
                    btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                    btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
                }
            });
        }

        private void EnterOnlineCity(string cityId)
        {
            ShowHud();
            _net.ConnectToCity(cityId);
        }

        private void ShowLoginMenu()
        {
            _loginRoot.SetActive(true);
            _hudRoot.SetActive(false);
        }

        private void ShowHud()
        {
            _loginRoot.SetActive(false);
            _hudRoot.SetActive(true);
            RefreshHudStats(_mapState.Stats);
        }

        private void RefreshHudStats(CityStatsDto st)
        {
            if (st == null || _topStatsText == null) return;
            _topCityTitle.text = _mapState.CityName;
            _topStatsText.text = $"银两 {st.treasury:N0}  |  人口 {st.population:N0}  |  灵电 {st.powerProduced}/{st.powerDemand}  |  供水 {st.waterProduced}/{st.waterDemand}  |  在线 {st.onlinePlayers} 人";
        }

        private void HandleStatusChanged(string msg)
        {
            if (_loginStatusText != null) _loginStatusText.text = msg;
            if (_topNetStatus != null) _topNetStatus.text = msg;
        }

        private void AppendChat(string line)
        {
            _chatLines.Add(line);
            while (_chatLines.Count > 7) _chatLines.RemoveAt(0);
            if (_chatLogText != null)
                _chatLogText.text = string.Join("\n", _chatLines);
        }

        private static void SetAnchoredRow(RectTransform rt, float topOffsetY, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, topOffsetY);
            rt.sizeDelta = new Vector2(0, height);
        }
    }
}
