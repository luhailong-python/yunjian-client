using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.CameraControl;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.Platform;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// Full Taoist Q-version HUD V2:
    ///   - Login / Server Endpoint / Multiplayer City List
    ///   - Top Status Bar with Date, RCI Demand, Treasury, Population, Power/Water + Unpowered Alert, Underground View toggle, Budget modal
    ///   - 6-Tab Categorized Construction Bar (Zones / Buildings / Roads-Utilities / Underground / Terrain / Disasters)
    ///   - Interactive Heatmap Minimap + Illustrated Newspaper Popup + Multiplayer Chat Drawer
    /// </summary>
    public class YunjianUiController : MonoBehaviour
    {
        private struct PaletteTool
        {
            public string category;
            public string label;
            public string iconId;
            public BuildToolMode mode;
            public string assetId;
            public string subAction;
            public bool preferUnderground;

            public PaletteTool(string cat, string l, string i, BuildToolMode m, string a, string sub = "", bool ug = false)
            {
                category = cat; label = l; iconId = i; mode = m; assetId = a; subAction = sub; preferUnderground = ug;
            }
        }

        private static readonly string[] Categories = new[] { "分区", "建筑", "路电水", "地下", "地形", "救灾" };

        private static readonly PaletteTool[] AllTools = new[]
        {
            // 分区（规划后由服务端 RCI 自动发育出真实建筑）
            new PaletteTool("分区", "轻住宅区", "housing",   BuildToolMode.PlaceZone, "zone-residential-light"),
            new PaletteTool("分区", "密住宅区", "housing",   BuildToolMode.PlaceZone, "zone-residential-dense"),
            new PaletteTool("分区", "轻商业区", "commerce",  BuildToolMode.PlaceZone, "zone-commercial-light"),
            new PaletteTool("分区", "密商业区", "commerce",  BuildToolMode.PlaceZone, "zone-commercial-dense"),
            new PaletteTool("分区", "轻工业区", "industry",  BuildToolMode.PlaceZone, "zone-industrial-light"),
            new PaletteTool("分区", "密工业区", "industry",  BuildToolMode.PlaceZone, "zone-industrial-dense"),
            new PaletteTool("分区", "拆除分区", "bulldoze",  BuildToolMode.Bulldoze,  ""),

            // 建筑（直建代表建筑与公共市政设施）
            new PaletteTool("建筑", "宅邸1x1",   "housing",   BuildToolMode.PlaceBuilding, "xbld-70"),
            new PaletteTool("建筑", "雅居1x1",   "housing",   BuildToolMode.PlaceBuilding, "xbld-71"),
            new PaletteTool("建筑", "商肆1x1",   "commerce",  BuildToolMode.PlaceBuilding, "xbld-7c"),
            new PaletteTool("建筑", "客栈1x1",   "commerce",  BuildToolMode.PlaceBuilding, "xbld-7d"),
            new PaletteTool("建筑", "工坊1x1",   "industry",  BuildToolMode.PlaceBuilding, "xbld-84"),
            new PaletteTool("建筑", "府衙3x3",   "police",    BuildToolMode.PlaceBuilding, "xbld-d0"),
            new PaletteTool("建筑", "消防署3x3", "fire",      BuildToolMode.PlaceBuilding, "xbld-d3"),
            new PaletteTool("建筑", "医馆3x3",   "health",    BuildToolMode.PlaceBuilding, "xbld-d1"),
            new PaletteTool("建筑", "学堂3x3",   "education", BuildToolMode.PlaceBuilding, "xbld-d6"),
            new PaletteTool("建筑", "藏书阁2x2", "education", BuildToolMode.PlaceBuilding, "xbld-f5"),
            new PaletteTool("建筑", "仙舟渡3x3", "port",      BuildToolMode.PlaceBuilding, "xbld-f8"),
            new PaletteTool("建筑", "城主府2x2", "reward",    BuildToolMode.PlaceBuilding, "xbld-f3"),
            new PaletteTool("建筑", "游园1x1",   "park",      BuildToolMode.PlaceBuilding, "xbld-0d"),
            new PaletteTool("建筑", "青松1x1",   "trees",     BuildToolMode.PlaceBuilding, "xbld-06"),

            // 路网与水电（道路与输电线支持 4 向自动拼接与 BFS 连通）
            new PaletteTool("路电水", "青石路",    "road",      BuildToolMode.PlaceBuilding, "xbld-1d"),
            new PaletteTool("路电水", "输电线",    "power",     BuildToolMode.PlaceBuilding, "xbld-0e"),
            new PaletteTool("路电水", "灵风电1x1", "power",     BuildToolMode.PlaceBuilding, "xbld-c8"),
            new PaletteTool("路电水", "气电厂4x4", "power",     BuildToolMode.PlaceBuilding, "xbld-c9"),
            new PaletteTool("路电水", "引水坊1x1", "water",     BuildToolMode.PlaceBuilding, "xbld-dc"),
            new PaletteTool("路电水", "蓄水塔2x2", "water",     BuildToolMode.PlaceBuilding, "xbld-eb"),

            // 地下管网（自动切至地下视图）
            new PaletteTool("地下", "供水管",   "underground", BuildToolMode.PlaceUndergroundPipe, "xund-10", "pipe", true),
            new PaletteTool("地下", "拆水管",   "bulldoze",    BuildToolMode.Bulldoze,             "",        "",     true),

            // 地形编辑
            new PaletteTool("地形", "抬升地形", "terrain",   BuildToolMode.EditTerrain, "", "raise"),
            new PaletteTool("地形", "降低地形", "terrain",   BuildToolMode.EditTerrain, "", "lower"),
            new PaletteTool("地形", "开凿水渠", "water",     BuildToolMode.EditTerrain, "", "water"),
            new PaletteTool("地形", "填平陆地", "terrain",   BuildToolMode.EditTerrain, "", "land"),

            // 救灾与工具
            new PaletteTool("救灾", "消防调度", "dispatch",  BuildToolMode.DispatchEmergency, ""),
            new PaletteTool("救灾", "测试火情", "disaster",  BuildToolMode.TriggerDisaster,   "", "fire"),
            new PaletteTool("救灾", "测试旋风", "disaster",  BuildToolMode.TriggerDisaster,   "", "tornado"),
            new PaletteTool("救灾", "拆除",     "bulldoze",  BuildToolMode.Bulldoze,          ""),
            new PaletteTool("救灾", "巡查地块", "query",     BuildToolMode.Inspect,           ""),
        };

        private YunjianNetClient _net;
        private DefenseNetClient _defenseNet;
        private CityMapState _mapState;
        private CityWorldRenderer _renderer;
        private DefenseBattleRenderer _battleRenderer;
        private IsometricCameraController _cam;

        private GameObject _loginRoot;
        private GameObject _hudRoot;
        private GameObject _cityChromeRoot;
        private GameObject _chatPanelGo;

        private InputField _serverUrlInput;
        private InputField _accountInput;
        private InputField _nicknameInput;
        private InputField _cityNameInput;
        private Text _loginStatusText;
        private Transform _cityListContainer;

        private Text _topCityTitle;
        private Text _topStatsText;
        private Text _topRciText;
        private Text _topNetStatus;
        private Text _undergroundBtnText;
        private Text _themeBtnText;
        private Text _toolHintText;
        private Text _chatLogText;
        private InputField _chatInput;
        private Transform _toolRowContainer;

        private MinimapPanel _minimap;
        private BudgetPanel _budgetPanel;
        private NewsPopupPanel _newsPopup;
        private OnlineRosterPanel _rosterPanel;
        private WorldMapPanel _worldMapPanel;
        private TradeMarketPanel _tradePanel;
        private DefenseBattlePanel _defensePanel;
        private FairCommercePanel _fairCommercePanel;

        private readonly List<string> _chatLines = new List<string>();
        private readonly List<Image> _catTabImages = new List<Image>();
        private readonly List<Image> _toolCardImages = new List<Image>();
        private readonly List<PaletteTool> _visibleTools = new List<PaletteTool>();
        private int _currentCatIndex;

        public void Initialize(YunjianNetClient net, DefenseNetClient defenseNet, CityMapState mapState, CityWorldRenderer renderer, DefenseBattleRenderer battleRenderer, IsometricCameraController cam)
        {
            _net = net;
            _defenseNet = defenseNet;
            _mapState = mapState;
            _renderer = renderer;
            _battleRenderer = battleRenderer;
            _cam = cam;

            BuildCanvas();

            _mapState.OnStatsUpdated += RefreshHudStats;
            _mapState.OnMapRebuilt += () => RefreshHudStats(_mapState.Stats);
            _net.OnStatusChanged += HandleStatusChanged;
            _net.OnServerError += msg => AppendChat($"[系统提示] {msg}");
            _net.OnPresenceChanged += p => AppendChat($"[城池动态] {p.playerName} {(p.action == "joined" ? "进入" : "离开")}了城池（在线 {p.onlinePlayers} 人）");
            _net.OnChatReceived += c => AppendChat($"{c.senderName}：{c.text}");
            _net.OnEmoteReceived += em =>
            {
                if (em != null) AppendChat($"[道家表情] {em.senderName}：{em.label}");
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
            };
            _net.OnNewsEvent += ev => { _mapState.RecordNews(ev); _newsPopup.Show(ev); AppendChat($"[云间早报] {ev.headline}"); };
            _renderer.OnBattleTileClicked += cell => _defensePanel?.HandleBattleTileClick(cell);
            _renderer.OnUndergroundViewChanged += ug =>
            {
                if (_undergroundBtnText != null) _undergroundBtnText.text = ug ? "返回地表(U)" : "地下管网(U)";
            };
            _renderer.OnTileInspected += (cell, occ) =>
            {
                string powerStr = _mapState.IsUnpowered(cell.x, cell.y) ? "断电" : "正常";
                string waterStr = _mapState.IsWatered(cell.x, cell.y) ? "已供水" : "未供水";
                _toolHintText.text = $"巡查 ({cell.x},{cell.y}) · 地形={_mapState.GetTerrain(cell.x, cell.y)} H={_mapState.GetElevation(cell.x, cell.y)} · 建筑={(string.IsNullOrEmpty(occ) ? "空地" : occ)} · 电力={powerStr} · {waterStr}";
            };

            SelectCategory(0);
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

            var bg = TaoistUiFactory.CreatePanel(_loginRoot.transform, "Background", "city-day", new Color(0.84f, 0.89f, 0.86f, 1f));
            bg.preserveAspect = false;
            TaoistUiFactory.Stretch(bg.rectTransform, 0, 0, 0, 0);

            var veil = new GameObject("Veil", typeof(RectTransform), typeof(Image));
            veil.transform.SetParent(_loginRoot.transform, false);
            veil.GetComponent<Image>().color = new Color(0.08f, 0.14f, 0.14f, 0.30f);
            TaoistUiFactory.Stretch(veil.GetComponent<RectTransform>(), 0, 0, 0, 0);

            var logo = TaoistUiFactory.CreatePanel(_loginRoot.transform, "BrandLogo", "logo-primary", Color.clear);
            logo.preserveAspect = true;
            var logoRt = logo.rectTransform;
            logoRt.anchorMin = new Vector2(0.5f, 1f);
            logoRt.anchorMax = new Vector2(0.5f, 1f);
            logoRt.pivot = new Vector2(0.5f, 1f);
            logoRt.anchoredPosition = new Vector2(0, -28);
            logoRt.sizeDelta = new Vector2(680, 296);

            var panel = TaoistUiFactory.CreatePanel(_loginRoot.transform, "LoginPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.anchoredPosition = new Vector2(0, -110);
            pRt.sizeDelta = new Vector2(1180, 620);

            var left = new GameObject("LeftForm", typeof(RectTransform));
            left.transform.SetParent(panel.transform, false);
            var lRt = left.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.5f, 1f);
            lRt.offsetMin = new Vector2(85, 68);
            lRt.offsetMax = new Vector2(-24, -76);

            var title = TaoistUiFactory.CreateText(left.transform, "Title", "联机城池接入（全平台 WebSocket / HTTP）", 26, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            SetAnchoredRow(title.rectTransform, 0, 44);

            _serverUrlInput = TaoistUiFactory.CreateInputField(left.transform, "ServerUrl", "服务端地址", _net.serverBaseUrl, 22);
            SetAnchoredRow(_serverUrlInput.GetComponent<RectTransform>(), -58, 56);

            _accountInput = TaoistUiFactory.CreateInputField(left.transform, "Account", "账号（自动注册）", "mayor01", 22);
            SetAnchoredRow(_accountInput.GetComponent<RectTransform>(), -128, 56);

            _nicknameInput = TaoistUiFactory.CreateInputField(left.transform, "Nickname", "城主道号", "青云子", 22);
            SetAnchoredRow(_nicknameInput.GetComponent<RectTransform>(), -198, 56);

            var loginBtn = TaoistUiFactory.CreateButton(left.transform, "LoginBtn", "登录并刷新联机城池", "button_primary", 24, OnClickLogin);
            SetAnchoredRow(loginBtn.GetComponent<RectTransform>(), -274, 68);

            var offlineBtn = TaoistUiFactory.CreateButton(left.transform, "OfflineBtn", "本地离线预览（立即验美术与地下管网）", "button_secondary", 20, OnClickOfflinePreview);
            SetAnchoredRow(offlineBtn.GetComponent<RectTransform>(), -356, 60);

            _loginStatusText = TaoistUiFactory.CreateText(left.transform, "Status", $"底座：{PlatformServiceLocator.Current.DisplayNameZh} ({YunjianNetClient.DetectPlatformTag()}) · 就绪", 19, TaoistUiFactory.InkDark, TextAnchor.UpperLeft);
            SetAnchoredRow(_loginStatusText.GetComponent<RectTransform>(), -428, 52);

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
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _cityListContainer = listBox.transform;
        }

        private void BuildHud(Transform parent)
        {
            _hudRoot = new GameObject("GameHud", typeof(RectTransform));
            _hudRoot.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_hudRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);

            _cityChromeRoot = new GameObject("CityChrome", typeof(RectTransform));
            _cityChromeRoot.transform.SetParent(_hudRoot.transform, false);
            TaoistUiFactory.Stretch(_cityChromeRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // Top status bar（春节主题使用 spring_top_bar 80px 端头九宫格，经典主题切回 paper_tile）
            var topBar = TaoistUiFactory.CreateThemedPanel(_cityChromeRoot.transform, "TopBar", "paper_tile", "spring_top_bar", TaoistUiFactory.PaperFallback);
            var tbRt = topBar.rectTransform;
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0, -6);
            tbRt.sizeDelta = new Vector2(-20, 88);

            // 新春招财聚宝盆徽标（接入 spring_treasury_badge）
            var treasuryBadge = TaoistUiFactory.CreatePanel(topBar.transform, "TreasuryBadge", "spring_treasury_badge", Color.clear);
            treasuryBadge.preserveAspect = true;
            var tbgRt = treasuryBadge.rectTransform;
            tbgRt.anchorMin = new Vector2(0f, 0.5f);
            tbgRt.anchorMax = new Vector2(0f, 0.5f);
            tbgRt.pivot = new Vector2(0f, 0.5f);
            tbgRt.anchoredPosition = new Vector2(16, 0);
            tbgRt.sizeDelta = new Vector2(58, 58);

            _topCityTitle = TaoistUiFactory.CreateText(topBar.transform, "CityTitle", "云间城记", 22, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            _topCityTitle.rectTransform.anchorMin = new Vector2(0f, 0.45f);
            _topCityTitle.rectTransform.anchorMax = new Vector2(0.19f, 1f);
            _topCityTitle.rectTransform.offsetMin = new Vector2(82, 0);
            _topCityTitle.rectTransform.offsetMax = Vector2.zero;

            _topNetStatus = TaoistUiFactory.CreateText(topBar.transform, "NetStatus", "就绪", 15, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            _topNetStatus.rectTransform.anchorMin = new Vector2(0f, 0f);
            _topNetStatus.rectTransform.anchorMax = new Vector2(0.19f, 0.45f);
            _topNetStatus.rectTransform.offsetMin = new Vector2(82, 2);
            _topNetStatus.rectTransform.offsetMax = Vector2.zero;

            _topStatsText = TaoistUiFactory.CreateText(topBar.transform, "Stats", "银两 50,000 | 人口 0 | 灵电 0/0 | 供水 0/0", 19, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            _topStatsText.rectTransform.anchorMin = new Vector2(0.19f, 0.42f);
            _topStatsText.rectTransform.anchorMax = new Vector2(0.66f, 1f);
            _topStatsText.rectTransform.offsetMin = Vector2.zero;
            _topStatsText.rectTransform.offsetMax = Vector2.zero;

            _topRciText = TaoistUiFactory.CreateText(topBar.transform, "RCI", "RCI需求：住 +0  商 +0  工 +0  |  1950年1月", 16, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            _topRciText.rectTransform.anchorMin = new Vector2(0.19f, 0f);
            _topRciText.rectTransform.anchorMax = new Vector2(0.66f, 0.44f);
            _topRciText.rectTransform.offsetMin = Vector2.zero;
            _topRciText.rectTransform.offsetMax = Vector2.zero;

            var ugBtn = TaoistUiFactory.CreateButton(topBar.transform, "UndergroundBtn", "地下管网(U)", "button_primary", 16, () =>
                _renderer.SetUndergroundView(!_renderer.IsUndergroundView));
            _undergroundBtnText = ugBtn.GetComponentInChildren<Text>();
            AnchorTopBtn(ugBtn.GetComponent<RectTransform>(), 0.665f, 0.748f);

            var budgetBtn = TaoistUiFactory.CreateButton(topBar.transform, "BudgetBtn", "财政预算", "button_secondary", 16, () =>
                _budgetPanel.SetVisible(!_budgetPanel.IsOpen));
            budgetBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            AnchorTopBtn(budgetBtn.GetComponent<RectTransform>(), 0.752f, 0.828f);

            var themeBtn = TaoistUiFactory.CreateButton(topBar.transform, "ThemeToggleBtn", TaoistUiFactory.SpringFestivalTheme ? "新春主题" : "经典主题", "button_secondary", 16, () =>
            {
                bool next = !TaoistUiFactory.SpringFestivalTheme;
                TaoistUiFactory.SetSpringFestivalTheme(next);
                PlatformServiceLocator.Current.SavePreference("spring_theme", next ? "1" : "0");
                if (_themeBtnText != null) _themeBtnText.text = next ? "新春主题" : "经典主题";
            });
            _themeBtnText = themeBtn.GetComponentInChildren<Text>();
            _themeBtnText.color = TaoistUiFactory.InkDark;
            AnchorTopBtn(themeBtn.GetComponent<RectTransform>(), 0.832f, 0.908f);

            var menuBtn = TaoistUiFactory.CreateButton(topBar.transform, "MenuBtn", "切换城池", "button_secondary", 16, () =>
            {
                _net.Disconnect();
                ShowLoginMenu();
            });
            menuBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            AnchorTopBtn(menuBtn.GetComponent<RectTransform>(), 0.912f, 0.99f);

            // Left-bottom multiplayer chat drawer
            var chatPanel = TaoistUiFactory.CreatePanel(_cityChromeRoot.transform, "ChatPanel", "panel_content", new Color(0.95f, 0.92f, 0.85f, 0.90f));
            _chatPanelGo = chatPanel.gameObject;
            var cpRt = chatPanel.rectTransform;
            cpRt.anchorMin = new Vector2(0f, 0f);
            cpRt.anchorMax = new Vector2(0f, 0f);
            cpRt.pivot = new Vector2(0f, 0f);
            cpRt.anchoredPosition = new Vector2(14, 166);
            cpRt.sizeDelta = new Vector2(440, 240);

            _chatLogText = TaoistUiFactory.CreateText(chatPanel.transform, "ChatLog", "【城池公屏】欢迎来到云间城记！点击右侧大地图/守城演武体验全套多人玩法。", 17, TaoistUiFactory.InkDark, TextAnchor.LowerLeft);
            TaoistUiFactory.Stretch(_chatLogText.rectTransform, 32, 68, -32, -24);

            _chatInput = TaoistUiFactory.CreateInputField(chatPanel.transform, "ChatInput", "输入联机消息...", "", 17);
            var ciRt = _chatInput.GetComponent<RectTransform>();
            ciRt.anchorMin = new Vector2(0f, 0f);
            ciRt.anchorMax = new Vector2(0.58f, 0f);
            ciRt.pivot = new Vector2(0f, 0f);
            ciRt.anchoredPosition = new Vector2(26, 20);
            ciRt.sizeDelta = new Vector2(-26, 40);

            var emoteBtn = TaoistUiFactory.CreateButton(chatPanel.transform, "EmoteChatBtn", "招财礼", "button_secondary", 15, () =>
            {
                if (_net.IsOnline) _net.SendQuickEmote("fortune");
                else AppendChat("[道家表情] 本地城主：招财进宝，岁岁长安！");
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
            });
            emoteBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var ebRt = emoteBtn.GetComponent<RectTransform>();
            ebRt.anchorMin = new Vector2(0.59f, 0f);
            ebRt.anchorMax = new Vector2(0.77f, 0f);
            ebRt.pivot = new Vector2(0f, 0f);
            ebRt.anchoredPosition = new Vector2(0, 20);
            ebRt.sizeDelta = new Vector2(-4, 40);

            var sendBtn = TaoistUiFactory.CreateButton(chatPanel.transform, "SendChatBtn", "发送", "button_primary", 17, () =>
            {
                if (!string.IsNullOrWhiteSpace(_chatInput.text))
                {
                    if (_net.IsOnline) _net.SendChat(_chatInput.text);
                    else AppendChat($"本地城主：{_chatInput.text}");
                    _chatInput.text = "";
                }
            });
            var sbRt = sendBtn.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(0.78f, 0f);
            sbRt.anchorMax = new Vector2(1f, 0f);
            sbRt.pivot = new Vector2(0f, 0f);
            sbRt.anchoredPosition = new Vector2(0, 20);
            sbRt.sizeDelta = new Vector2(-26, 40);

            // Right-top Multiplayer Icon Dock（接入 Codex 交付的联机专属图标）
            var mpDock = new GameObject("MultiplayerDock", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            mpDock.transform.SetParent(_cityChromeRoot.transform, false);
            var mdRt = mpDock.GetComponent<RectTransform>();
            mdRt.anchorMin = new Vector2(1f, 1f);
            mdRt.anchorMax = new Vector2(1f, 1f);
            mdRt.pivot = new Vector2(1f, 1f);
            mdRt.anchoredPosition = new Vector2(-14, -98);
            mdRt.sizeDelta = new Vector2(670, 90);
            var mdHlg = mpDock.GetComponent<HorizontalLayoutGroup>();
            mdHlg.spacing = 8;
            mdHlg.childControlWidth = true;
            mdHlg.childControlHeight = true;
            mdHlg.childForceExpandWidth = true;
            mdHlg.childForceExpandHeight = true;

            AddDockButton(mpDock.transform, "mp_world_map", "大地图", () => _worldMapPanel?.SetVisible(true));
            AddDockButton(mpDock.transform, "mp_defense_battle", "守城演武", () => _defensePanel?.SetLobbyVisible(true));
            AddDockButton(mpDock.transform, "mp_trade_market", "跨城商贸", () => _tradePanel?.SetVisible(true));
            AddDockButton(mpDock.transform, "spring_treasury_badge", "雅集外观", () => _fairCommercePanel?.SetVisible(true));
            AddDockButton(mpDock.transform, "mp_friends", "权限头像", () => _rosterPanel?.SetVisible(true));
            AddDockButton(mpDock.transform, "news", "云间早报", ShowLatestNews);
            AddDockButton(mpDock.transform, "mp_chat", "公屏开关", () => { if (_chatPanelGo != null) _chatPanelGo.SetActive(!_chatPanelGo.activeSelf); });

            // Right-bottom interactive heatmap minimap
            _minimap = _cityChromeRoot.AddComponent<MinimapPanel>();
            _minimap.Initialize(_cityChromeRoot.transform, _mapState, _cam);

            // Bottom categorized construction toolbar（春节主题使用 spring_bottom_bar 80px 端头九宫格）
            var bottomBar = TaoistUiFactory.CreateThemedPanel(_cityChromeRoot.transform, "BuildToolbar", "paper_tile", "spring_bottom_bar", TaoistUiFactory.PaperFallback);
            var bbRt = bottomBar.rectTransform;
            bbRt.anchorMin = new Vector2(0f, 0f);
            bbRt.anchorMax = new Vector2(1f, 0f);
            bbRt.pivot = new Vector2(0.5f, 0f);
            bbRt.anchoredPosition = new Vector2(0, 8);
            bbRt.sizeDelta = new Vector2(-24, 150);

            // Category Tabs Row
            var catRow = new GameObject("CategoryTabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            catRow.transform.SetParent(bottomBar.transform, false);
            var crRt = catRow.GetComponent<RectTransform>();
            crRt.anchorMin = new Vector2(0f, 1f);
            crRt.anchorMax = new Vector2(0.42f, 1f);
            crRt.pivot = new Vector2(0f, 1f);
            crRt.anchoredPosition = new Vector2(16, -6);
            crRt.sizeDelta = new Vector2(0, 36);
            var cHlg = catRow.GetComponent<HorizontalLayoutGroup>();
            cHlg.spacing = 6;
            cHlg.childControlWidth = true;
            cHlg.childControlHeight = true;
            cHlg.childForceExpandWidth = true;
            cHlg.childForceExpandHeight = true;

            _catTabImages.Clear();
            for (int i = 0; i < Categories.Length; i++)
            {
                int ci = i;
                var tabBtn = TaoistUiFactory.CreateButton(catRow.transform, "Tab_" + Categories[i], Categories[i], "tab_normal", 18, () => SelectCategory(ci));
                tabBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                _catTabImages.Add(tabBtn.GetComponent<Image>());
            }

            _toolHintText = TaoistUiFactory.CreateText(bottomBar.transform, "ToolHint", "左键放置 · 右键/单指平移 · 滚轮/双指缩放 · 按 U 切地下管网", 17, TaoistUiFactory.JadeAccent, TextAnchor.MiddleRight);
            var thRt = _toolHintText.rectTransform;
            thRt.anchorMin = new Vector2(0.43f, 1f);
            thRt.anchorMax = new Vector2(1f, 1f);
            thRt.pivot = new Vector2(0.5f, 1f);
            thRt.anchoredPosition = new Vector2(0, -6);
            thRt.sizeDelta = new Vector2(-36, 36);

            var row = new GameObject("ToolRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(bottomBar.transform, false);
            TaoistUiFactory.Stretch(row.GetComponent<RectTransform>(), 16, 8, -16, -46);
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            _toolRowContainer = row.transform;

            // Illustrated Newspaper Popup, Budget Modal, Roster/Permissions, Trade, WorldMap & Defense Battle
            _newsPopup = _hudRoot.AddComponent<NewsPopupPanel>();
            _newsPopup.Initialize(_hudRoot.transform);

            _budgetPanel = _hudRoot.AddComponent<BudgetPanel>();
            _budgetPanel.Initialize(_hudRoot.transform);
            _budgetPanel.OnApplyBudget += (r, c, i, svc, trn, bond) =>
            {
                if (_net.IsOnline)
                    _net.SendSetBudget(r, c, i, svc, trn, bond);
                else
                {
                    if (_mapState.Stats.budget == null) _mapState.Stats.budget = new BudgetPolicyDto();
                    _mapState.Stats.budget.taxResidential = r;
                    _mapState.Stats.budget.taxCommercial = c;
                    _mapState.Stats.budget.taxIndustrial = i;
                    if (bond == "issue") { _mapState.Stats.budget.bondDebt += 10000; _mapState.Stats.treasury += 10000; }
                    else if (bond == "repay" && _mapState.Stats.budget.bondDebt >= 10000 && _mapState.Stats.treasury >= 10000)
                    {
                        _mapState.Stats.budget.bondDebt -= 10000; _mapState.Stats.treasury -= 10000;
                    }
                    RefreshHudStats(_mapState.Stats);
                }
            };

            _rosterPanel = _hudRoot.AddComponent<OnlineRosterPanel>();
            _rosterPanel.Initialize(_hudRoot.transform, _net, _mapState);

            _tradePanel = _hudRoot.AddComponent<TradeMarketPanel>();
            _tradePanel.Initialize(_hudRoot.transform, _net, _mapState);

            _worldMapPanel = _hudRoot.AddComponent<WorldMapPanel>();
            _worldMapPanel.Initialize(_hudRoot.transform, _net, _mapState);
            _worldMapPanel.OnVisitCity += cid =>
            {
                if (_net.IsOnline) EnterOnlineCity(cid);
                else AppendChat($"[区域大地图] 本地预览模式已查看城池 {cid}（启动城建服即可真实跨城访问）");
            };
            _worldMapPanel.OnLaunchBattleForCity += (city, mode) => _defensePanel?.LaunchBattleForCity(city, mode);

            _fairCommercePanel = _hudRoot.AddComponent<FairCommercePanel>();
            _fairCommercePanel.Initialize(_hudRoot.transform, _net, _mapState);

            _defensePanel = _hudRoot.AddComponent<DefenseBattlePanel>();
            _defensePanel.Initialize(_hudRoot.transform, _net, _defenseNet, _mapState, _battleRenderer);
            _defensePanel.SetFairCommerce(_fairCommercePanel);
            _defensePanel.OnBattleModeChanged += inBattle =>
            {
                if (_cityChromeRoot != null) _cityChromeRoot.SetActive(!inBattle);
                if (_renderer != null) _renderer.IsBattleModeActive = inBattle;
                if (inBattle && _renderer != null && _renderer.IsUndergroundView) _renderer.SetUndergroundView(false);
            };
        }

        private void AddDockButton(Transform parent, string iconId, string label, UnityEngine.Events.UnityAction onClick)
        {
            var card = TaoistUiFactory.CreatePanel(parent, "Dock_" + iconId, "list_card_normal", TaoistUiFactory.PaperFallback);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(onClick);

            var icon = TaoistUiFactory.CreatePanel(card.transform, "Icon", iconId, Color.clear);
            icon.preserveAspect = true;
            var iRt = icon.rectTransform;
            iRt.anchorMin = new Vector2(0.5f, 1f);
            iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f);
            iRt.anchoredPosition = new Vector2(0, -4);
            iRt.sizeDelta = new Vector2(54, 54);

            var lbl = TaoistUiFactory.CreateText(card.transform, "Label", label, 14, TaoistUiFactory.InkDark, TextAnchor.LowerCenter);
            TaoistUiFactory.Stretch(lbl.rectTransform, 2, 4, -2, -56);
        }

        private void ShowLatestNews()
        {
            if (_mapState.NewsArchive != null && _mapState.NewsArchive.Count > 0)
            {
                _newsPopup.Show(_mapState.NewsArchive[_mapState.NewsArchive.Count - 1]);
            }
            else
            {
                _newsPopup.Show(new NewsEventDto
                {
                    headline = "云间早报 · 九州城池繁荣播报",
                    body = "城池电网、供水与护城大阵均已就绪！点击「大地图」可驰援邻城，点击「守城演武」可邀请好友协同抵御天劫妖潮或展开城主攻防演武。",
                    illustrationId = "illustration-worldnews"
                });
            }
        }

        private void SelectCategory(int catIndex)
        {
            _currentCatIndex = Mathf.Clamp(catIndex, 0, Categories.Length - 1);
            string cat = Categories[_currentCatIndex];

            Sprite tabNorm = ArtCatalog.Instance.LoadUiSprite("tab_normal");
            Sprite tabSel = ArtCatalog.Instance.LoadUiSprite("tab_selected");
            for (int i = 0; i < _catTabImages.Count; i++)
            {
                if (tabNorm != null && tabSel != null)
                    _catTabImages[i].sprite = (i == _currentCatIndex) ? tabSel : tabNorm;
                _catTabImages[i].color = (i == _currentCatIndex) ? new Color(1f, 0.97f, 0.86f, 1f) : Color.white;
            }

            for (int i = _toolRowContainer.childCount - 1; i >= 0; i--)
                Destroy(_toolRowContainer.GetChild(i).gameObject);

            _visibleTools.Clear();
            _toolCardImages.Clear();
            foreach (var t in AllTools)
            {
                if (t.category == cat) _visibleTools.Add(t);
            }

            for (int i = 0; i < _visibleTools.Count; i++)
            {
                int idx = i;
                var tool = _visibleTools[i];
                var card = TaoistUiFactory.CreatePanel(_toolRowContainer, $"Tool_{tool.label}", "list_card_normal", new Color(0.92f, 0.89f, 0.82f, 1f));
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() => SelectTool(idx));
                _toolCardImages.Add(card);

                var icon = TaoistUiFactory.CreatePanel(card.transform, "Icon", tool.iconId, Color.clear);
                icon.preserveAspect = true;
                var iRt = icon.rectTransform;
                iRt.anchorMin = new Vector2(0.5f, 1f);
                iRt.anchorMax = new Vector2(0.5f, 1f);
                iRt.pivot = new Vector2(0.5f, 1f);
                iRt.anchoredPosition = new Vector2(0, -6);
                iRt.sizeDelta = new Vector2(52, 52);

                var lbl = TaoistUiFactory.CreateText(card.transform, "Name", tool.label, 17, TaoistUiFactory.InkDark, TextAnchor.LowerCenter);
                TaoistUiFactory.Stretch(lbl.rectTransform, 4, 6, -4, -54);
            }

            if (_visibleTools.Count > 0) SelectTool(0);
        }

        private void SelectTool(int idx)
        {
            if (idx < 0 || idx >= _visibleTools.Count) return;
            var tool = _visibleTools[idx];
            _renderer.CurrentMode = tool.mode;
            _renderer.SelectedAssetId = tool.assetId;
            _renderer.SelectedSubAction = tool.subAction;
            if (tool.preferUnderground && !_renderer.IsUndergroundView)
                _renderer.SetUndergroundView(true);
            else if (!tool.preferUnderground && _renderer.IsUndergroundView && tool.category != "地下")
                _renderer.SetUndergroundView(false);

            Sprite normalSp = ArtCatalog.Instance.LoadUiSprite("list_card_normal");
            Sprite selSp = ArtCatalog.Instance.LoadUiSprite("list_card_selected");
            for (int i = 0; i < _toolCardImages.Count; i++)
            {
                if (normalSp != null && selSp != null)
                    _toolCardImages[i].sprite = (i == idx) ? selSp : normalSp;
                _toolCardImages[i].color = (i == idx) ? new Color(1f, 0.96f, 0.85f, 1f) : Color.white;
            }
            _toolHintText.text = $"当前工具：【{tool.category}】{tool.label} · 点击地图执行，联机实时同步给所有在线城主";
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
                if (resp != null && resp.ok && resp.city != null) EnterOnlineCity(resp.city.cityId);
                else _loginStatusText.text = "创建城池失败：" + (resp?.error ?? "网络错误");
            });
        }

        private void OnClickOfflinePreview()
        {
            _mapState.LoadOfflineDemoCity();
            ShowHud();
            _topNetStatus.text = "本地离线预览";
            AppendChat("已进入本地离线预览（按 U 可随时切换地下供水管网视图）");
        }

        private void RefreshCityList()
        {
            _net.ListCities(resp =>
            {
                for (int i = _cityListContainer.childCount - 1; i >= 0; i--)
                    Destroy(_cityListContainer.GetChild(i).gameObject);

                if (resp == null || !resp.ok)
                {
                    string err = resp?.error ?? "无法读取城池列表，请确认服务端已启动";
                    _loginStatusText.text = "加载城池失败：" + err;
                    var empty = TaoistUiFactory.CreateText(_cityListContainer, "Empty", "加载在线城池失败：" + err, 20, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_cityListContainer as RectTransform);
                    return;
                }

                if (resp.cities == null || resp.cities.Count == 0)
                {
                    _loginStatusText.text = "登录成功，暂无在线城池；请在右侧点击「新建城池」";
                    var empty = TaoistUiFactory.CreateText(_cityListContainer, "Empty", "暂无在线城池，请在上方输入城池名称点击「新建城池」", 20, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
                    LayoutRebuilder.ForceRebuildLayoutImmediate(_cityListContainer as RectTransform);
                    return;
                }

                foreach (var c in resp.cities)
                {
                    string cid = c.cityId;
                    string label = $"▶ 进入 · {c.name}（人口 {c.population} · 建筑 {c.buildingCount} · 在线 {c.onlinePlayers} 人）";
                    var btn = TaoistUiFactory.CreateButton(_cityListContainer, $"City_{cid}", label, "list_row_normal", 20, () => EnterOnlineCity(cid));
                    btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                    btn.gameObject.AddComponent<LayoutElement>().preferredHeight = 60;
                }

                _loginStatusText.text = $"已加载 {resp.cities.Count} 座在线城池 · 请点击右侧城池立即进入共建";
                LayoutRebuilder.ForceRebuildLayoutImmediate(_cityListContainer as RectTransform);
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
            string powerAlert = st.unpoweredCount > 0 ? $" (断电{st.unpoweredCount})" : "";
            _topStatsText.text = $"银两 {st.treasury:N0} | 人口 {st.population:N0} | 灵电 {st.powerProduced}/{st.powerDemand}{powerAlert} | 供水 {st.waterProduced}/{st.waterDemand} | 在线 {st.onlinePlayers}人";
            _topRciText.text = $"RCI 需求：住宅 {FormatSigned(st.rciR)}  商业 {FormatSigned(st.rciC)}  工业 {FormatSigned(st.rciI)}  |  {st.gameYear}年{st.gameMonth}月  |  供水覆盖 {st.wateredTileCount}格";
            _budgetPanel?.SyncFromStats(st);
        }

        private static string FormatSigned(int v) => v >= 0 ? $"+{v}" : v.ToString();

        private void HandleStatusChanged(string msg)
        {
            if (_loginStatusText != null) _loginStatusText.text = msg;
            if (_topNetStatus != null) _topNetStatus.text = msg;
        }

        private void AppendChat(string line)
        {
            _chatLines.Add(line);
            while (_chatLines.Count > 7) _chatLines.RemoveAt(0);
            if (_chatLogText != null) _chatLogText.text = string.Join("\n", _chatLines);
        }

        private static void AnchorTopBtn(RectTransform rt, float minX, float maxX)
        {
            rt.anchorMin = new Vector2(minX, 0.14f);
            rt.anchorMax = new Vector2(maxX, 0.86f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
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
