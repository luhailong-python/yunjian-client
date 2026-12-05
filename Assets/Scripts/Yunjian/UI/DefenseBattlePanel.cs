using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.Platform;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// 独立多人守城与演武战服界面：
    ///   1. 战局大厅（创建/加入「协同守城」或「PvP 攻防演武」房间，支持单机本地演练）
    ///   2. 战局顶栏（接入 defense_hud_wave_bar + 九宫格 defense_hp_bar_bg + defense_hp_bar_fill + 队友头像框）
    ///   3. 战术操作栏（守方 3 阵塔 def_tower_* + 3 技能 def_skill_*；攻方 3 妖军出兵卡 enemy_*）
    ///   4. 结算弹窗（接入 defense_result_victory / defense_result_defeat 顶饰横幅）
    /// </summary>
    public class DefenseBattlePanel : MonoBehaviour
    {
        public event Action<bool> OnBattleModeChanged;

        private YunjianNetClient _cityNet;
        private DefenseNetClient _defNet;
        private CityMapState _cityState;
        private DefenseBattleRenderer _battleRenderer;
        private FairCommercePanel _fairCommerce;

        private GameObject _lobbyModal;
        private InputField _defenseUrlInput;
        private InputField _inviteCodeInput;
        private Transform _roomListRoot;
        private Text _lobbyStatusText;
        private Text _affixBtnText;
        private int _selectedAffixIdx;
        private static readonly string[] AffixIds = { "normal", "wealth_rain", "thunder_storm" };
        private static readonly string[] AffixLabels = { "房间词缀：风调雨顺（标准）", "房间词缀：招财天降（灵力+20%/银+25%）", "房间词缀：天雷劫域（感电+25%/敌速+15%）" };

        private GameObject _battleHudRoot;
        private Text _waveTitleText;
        private RectTransform _hpFillRt;
        private Text _hpLabelText;
        private Text _spiritText;
        private Text _battleHintText;
        private Text _inviteBadgeText;
        private GameObject _withdrawEndlessBtnGo;
        private Transform _teamRosterRoot;
        private GameObject _defenderBarRoot;
        private GameObject _attackerBarRoot;
        private readonly List<Image> _towerCardImages = new List<Image>();

        private GameObject _blessingModal;
        private Transform _blessingOptionsRoot;
        private Button _rerollBlessingBtn;
        private Text _rerollBlessingText;
        private string _lastBlessingSignature;

        private GameObject _resultModal;
        private Image _resultBannerImg;
        private Text _resultTitleText;
        private Text _resultBodyText;

        public string SelectedTowerKind { get; private set; } = "thunder";
        public bool IsLobbyOpen => _lobbyModal != null && _lobbyModal.activeSelf;
        public bool IsBattleActive => _battleHudRoot != null && _battleHudRoot.activeSelf;

        public void SetFairCommerce(FairCommercePanel panel) => _fairCommerce = panel;

        public void Initialize(Transform parent, YunjianNetClient cityNet, DefenseNetClient defNet, CityMapState cityState, DefenseBattleRenderer battleRenderer)
        {
            _cityNet = cityNet;
            _defNet = defNet;
            _cityState = cityState;
            _battleRenderer = battleRenderer;

            BuildLobbyModal(parent);
            BuildBattleHud(parent);
            BuildBlessingModal(parent);
            BuildResultModal(parent);

            _defNet.OnBattleState += HandleBattleState;
            _defNet.OnMatchResult += HandleMatchResult;
            _defNet.OnEmoteReceived += em =>
            {
                if (_battleHintText != null && em != null)
                    _battleHintText.text = $"[快捷表情] {em.senderName}：{em.label}";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
            };
            _defNet.OnBattleError += err => { if (_battleHintText != null) _battleHintText.text = "[提示] " + err; };
            _defNet.OnStatusChanged += msg => { if (_lobbyStatusText != null) _lobbyStatusText.text = msg; };

            SelectTowerKind("thunder");
        }

        private void BuildLobbyModal(Transform parent)
        {
            _lobbyModal = new GameObject("DefenseLobbyModal", typeof(RectTransform), typeof(Image));
            _lobbyModal.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_lobbyModal.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _lobbyModal.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.58f);

            var panel = TaoistUiFactory.CreatePanel(_lobbyModal.transform, "LobbyPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(1060, 650);

            var title = TaoistUiFactory.CreateText(panel.transform, "Title", "独立多人战斗服 · 护城联防 & 城主演武", 28, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0, -48);
            tRt.sizeDelta = new Vector2(-160, 44);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 18, () => SetLobbyVisible(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-42, -40);
            cRt.sizeDelta = new Vector2(54, 54);

            // 左侧：快速发起两种实时多人战局
            var left = new GameObject("LeftActions", typeof(RectTransform));
            left.transform.SetParent(panel.transform, false);
            var lRt = left.GetComponent<RectTransform>();
            lRt.anchorMin = new Vector2(0f, 0f);
            lRt.anchorMax = new Vector2(0.46f, 1f);
            lRt.offsetMin = new Vector2(74, 64);
            lRt.offsetMax = new Vector2(-12, -108);

            var urlLbl = TaoistUiFactory.CreateText(left.transform, "UrlLbl", "独立战服地址 (go/defense_node)", 17, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            SetRow(urlLbl.rectTransform, 0, 30);
            _defenseUrlInput = TaoistUiFactory.CreateInputField(left.transform, "DefUrl", "http://127.0.0.1:18081", _defNet.defenseBaseUrl, 18);
            SetRow(_defenseUrlInput.GetComponent<RectTransform>(), -34, 48);

            var coopBtn = TaoistUiFactory.CreateButton(left.transform, "CreateCoop", "创建联机【协同守城·5波妖潮】", "button_primary", 17, () => LaunchOnlineBattle("coop_wave", _cityState.CityId, _cityState.CityName, "defender"));
            SetRow(coopBtn.GetComponent<RectTransform>(), -92, 48);

            var endlessBtn = TaoistUiFactory.CreateButton(left.transform, "CreateEndless", "创建联机【无尽妖潮·随时撤离领奖】", "button_primary", 17, () => LaunchOnlineBattle("endless_wave", _cityState.CityId, _cityState.CityName, "defender"));
            SetRow(endlessBtn.GetComponent<RectTransform>(), -148, 48);

            var pvpDefBtn = TaoistUiFactory.CreateButton(left.transform, "CreatePvp", "创建联机【PvP 城主攻防演武·公平】", "button_primary", 17, () => LaunchOnlineBattle("pvp_duel", _cityState.CityId, _cityState.CityName, "defender"));
            SetRow(pvpDefBtn.GetComponent<RectTransform>(), -204, 48);

            var affixBtn = TaoistUiFactory.CreateButton(left.transform, "AffixCycleBtn", AffixLabels[0], "button_secondary", 15, OnCycleAffix);
            _affixBtnText = affixBtn.GetComponentInChildren<Text>();
            _affixBtnText.color = TaoistUiFactory.InkDark;
            SetRow(affixBtn.GetComponent<RectTransform>(), -260, 42);

            var offCoopBtn = TaoistUiFactory.CreateButton(left.transform, "OfflineCoop", "本地直玩：协同/无尽演练", "button_secondary", 15, () => StartOfflineBattle("endless_wave", "defender"));
            offCoopBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var ocRt = offCoopBtn.GetComponent<RectTransform>();
            ocRt.anchorMin = new Vector2(0f, 1f); ocRt.anchorMax = new Vector2(0.49f, 1f);
            ocRt.pivot = new Vector2(0f, 1f); ocRt.anchoredPosition = new Vector2(0, -310); ocRt.sizeDelta = new Vector2(0, 44);

            var offPvpAtkBtn = TaoistUiFactory.CreateButton(left.transform, "OfflinePvpAtk", "本地直玩：PvP攻城派妖", "button_secondary", 15, () => StartOfflineBattle("pvp_duel", "attacker"));
            offPvpAtkBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var opRt = offPvpAtkBtn.GetComponent<RectTransform>();
            opRt.anchorMin = new Vector2(0.51f, 1f); opRt.anchorMax = new Vector2(1f, 1f);
            opRt.pivot = new Vector2(0f, 1f); opRt.anchoredPosition = new Vector2(0, -310); opRt.sizeDelta = new Vector2(0, 44);

            _lobbyStatusText = TaoistUiFactory.CreateText(left.transform, "LobbyStatus", "你的城池电网/水网覆盖率会自动转化为城防耐久与灵力加成。", 15, TaoistUiFactory.JadeAccent, TextAnchor.UpperLeft);
            SetRow(_lobbyStatusText.rectTransform, -362, 84);

            // 右侧：战服在线房间列表
            var right = new GameObject("RightRooms", typeof(RectTransform));
            right.transform.SetParent(panel.transform, false);
            var rRt = right.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.48f, 0f);
            rRt.anchorMax = new Vector2(1f, 1f);
            rRt.offsetMin = new Vector2(12, 64);
            rRt.offsetMax = new Vector2(-74, -108);

            var rTitle = TaoistUiFactory.CreateText(right.transform, "RoomListTitle", "好友邀请码直连 & 在线战局列表", 18, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            SetRow(rTitle.rectTransform, 0, 32);

            _inviteCodeInput = TaoistUiFactory.CreateInputField(right.transform, "InviteCodeInput", "输入6位邀请码(如 YJ4821)", "", 16);
            var icRt = _inviteCodeInput.GetComponent<RectTransform>();
            icRt.anchorMin = new Vector2(0f, 1f); icRt.anchorMax = new Vector2(0.56f, 1f);
            icRt.pivot = new Vector2(0f, 1f); icRt.anchoredPosition = new Vector2(0, -36); icRt.sizeDelta = new Vector2(0, 44);

            var joinCodeBtn = TaoistUiFactory.CreateButton(right.transform, "JoinByCodeBtn", "码入房", "button_primary", 15, OnJoinByInviteCode);
            var jcRt = joinCodeBtn.GetComponent<RectTransform>();
            jcRt.anchorMin = new Vector2(0.58f, 1f); jcRt.anchorMax = new Vector2(0.78f, 1f);
            jcRt.pivot = new Vector2(0f, 1f); jcRt.anchoredPosition = new Vector2(0, -36); jcRt.sizeDelta = new Vector2(0, 44);

            var refBtn = TaoistUiFactory.CreateButton(right.transform, "RefreshRooms", "刷新", "button_secondary", 15, RefreshRoomList);
            refBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var rfRt = refBtn.GetComponent<RectTransform>();
            rfRt.anchorMin = new Vector2(0.80f, 1f); rfRt.anchorMax = new Vector2(1f, 1f);
            rfRt.pivot = new Vector2(0f, 1f); rfRt.anchoredPosition = new Vector2(0, -36); rfRt.sizeDelta = new Vector2(0, 44);

            var listBox = TaoistUiFactory.CreatePanel(right.transform, "RoomListBox", "paper_tile", new Color(0.97f, 0.95f, 0.90f, 0.92f));
            TaoistUiFactory.Stretch(listBox.rectTransform, 0, 0, 0, -90);
            var vlg = listBox.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 10, 10, 10);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _roomListRoot = listBox.transform;

            _lobbyModal.SetActive(false);
        }

        private void BuildBattleHud(Transform parent)
        {
            _battleHudRoot = new GameObject("DefenseBattleHud", typeof(RectTransform));
            _battleHudRoot.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_battleHudRoot.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // 顶中：Codex 交付的 defense_hud_wave_bar (720x120) + defense_hp_bar_bg + defense_hp_bar_fill
            var waveBar = TaoistUiFactory.CreatePanel(_battleHudRoot.transform, "WaveBar", "defense_hud_wave_bar", TaoistUiFactory.PaperFallback);
            waveBar.preserveAspect = false;
            var wbRt = waveBar.rectTransform;
            wbRt.anchorMin = new Vector2(0.5f, 1f);
            wbRt.anchorMax = new Vector2(0.5f, 1f);
            wbRt.pivot = new Vector2(0.5f, 1f);
            wbRt.anchoredPosition = new Vector2(0, -10);
            wbRt.sizeDelta = new Vector2(720, 120);

            _waveTitleText = TaoistUiFactory.CreateText(waveBar.transform, "WaveTitle", "第 1/5 波 · 剩余 120秒 · 击杀 0", 20, Color.white, TextAnchor.MiddleCenter);
            var wtRt = _waveTitleText.rectTransform;
            wtRt.anchorMin = new Vector2(0.16f, 0.56f);
            wtRt.anchorMax = new Vector2(0.84f, 0.92f);
            wtRt.offsetMin = Vector2.zero;
            wtRt.offsetMax = Vector2.zero;

            var hpBg = TaoistUiFactory.CreatePanel(waveBar.transform, "HpBarBg", "defense_hp_bar_bg", new Color(0.12f, 0.24f, 0.20f, 1f));
            var hbRt = hpBg.rectTransform;
            hbRt.anchorMin = new Vector2(0.5f, 0.28f);
            hbRt.anchorMax = new Vector2(0.5f, 0.28f);
            hbRt.pivot = new Vector2(0.5f, 0.5f);
            hbRt.sizeDelta = new Vector2(360, 32);

            var hpFill = TaoistUiFactory.CreatePanel(hpBg.transform, "HpBarFill", "defense_hp_bar_fill", new Color(0.32f, 0.88f, 0.56f, 1f));
            _hpFillRt = hpFill.rectTransform;
            _hpFillRt.anchorMin = new Vector2(0f, 0.5f);
            _hpFillRt.anchorMax = new Vector2(0f, 0.5f);
            _hpFillRt.pivot = new Vector2(0f, 0.5f);
            _hpFillRt.anchoredPosition = new Vector2(8, 0);
            _hpFillRt.sizeDelta = new Vector2(344, 22);

            _hpLabelText = TaoistUiFactory.CreateText(hpBg.transform, "HpLbl", "城防耐久 260/260", 15, Color.white, TextAnchor.MiddleCenter);
            TaoistUiFactory.Stretch(_hpLabelText.rectTransform, 0, 0, 0, 0);

            // 左上：参战队友头像与灵力/积分栏
            var rosterBox = TaoistUiFactory.CreatePanel(_battleHudRoot.transform, "TeamRoster", "panel_content", TaoistUiFactory.PaperFallback);
            var rbRt = rosterBox.rectTransform;
            rbRt.anchorMin = new Vector2(0f, 1f);
            rbRt.anchorMax = new Vector2(0f, 1f);
            rbRt.pivot = new Vector2(0f, 1f);
            rbRt.anchoredPosition = new Vector2(14, -14);
            rbRt.sizeDelta = new Vector2(310, 178);

            var vlg = rosterBox.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _teamRosterRoot = rosterBox.transform;

            // 右上：撤离按钮 + 一键复制/分享房间邀请码（拉好友 3 秒入房协防）
            var exitBtn = TaoistUiFactory.CreateButton(_battleHudRoot.transform, "LeaveBattleBtn", "退出战局返回城池", "button_secondary", 17, ExitBattleToCity);
            exitBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var exRt = exitBtn.GetComponent<RectTransform>();
            exRt.anchorMin = new Vector2(1f, 1f);
            exRt.anchorMax = new Vector2(1f, 1f);
            exRt.pivot = new Vector2(1f, 1f);
            exRt.anchoredPosition = new Vector2(-18, -22);
            exRt.sizeDelta = new Vector2(198, 48);

            var shareCodeBtn = TaoistUiFactory.CreateButton(_battleHudRoot.transform, "ShareInviteCodeBtn", "邀请码：------（点分享）", "button_primary", 14, OnClickShareInviteCode);
            _inviteBadgeText = shareCodeBtn.GetComponentInChildren<Text>();
            var scRt = shareCodeBtn.GetComponent<RectTransform>();
            scRt.anchorMin = new Vector2(1f, 1f);
            scRt.anchorMax = new Vector2(1f, 1f);
            scRt.pivot = new Vector2(1f, 1f);
            scRt.anchoredPosition = new Vector2(-18, -78);
            scRt.sizeDelta = new Vector2(198, 42);

            var emoteBtn = TaoistUiFactory.CreateButton(_battleHudRoot.transform, "BattleEmoteBtn", "发道家表情：招财大吉", "button_secondary", 14, () => _defNet.SendQuickEmote("thunder_water"));
            emoteBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var emRt = emoteBtn.GetComponent<RectTransform>();
            emRt.anchorMin = new Vector2(1f, 1f); emRt.anchorMax = new Vector2(1f, 1f);
            emRt.pivot = new Vector2(1f, 1f); emRt.anchoredPosition = new Vector2(-18, -126); emRt.sizeDelta = new Vector2(198, 38);

            var withdrawBtn = TaoistUiFactory.CreateButton(_battleHudRoot.transform, "WithdrawEndlessBtn", "无尽见好就收（领奖撤离）", "button_primary", 14, () => _defNet.SendWithdrawEndless());
            _withdrawEndlessBtnGo = withdrawBtn.gameObject;
            var wdRt = withdrawBtn.GetComponent<RectTransform>();
            wdRt.anchorMin = new Vector2(1f, 1f); wdRt.anchorMax = new Vector2(1f, 1f);
            wdRt.pivot = new Vector2(1f, 1f); wdRt.anchoredPosition = new Vector2(-18, -170); wdRt.sizeDelta = new Vector2(198, 40);
            _withdrawEndlessBtnGo.SetActive(false);

            // 底部战术操作栏（春节主题使用 spring_bottom_bar）
            var bottomBar = TaoistUiFactory.CreateThemedPanel(_battleHudRoot.transform, "DefenseBottomBar", "paper_tile", "spring_bottom_bar", TaoistUiFactory.PaperFallback);
            var bbRt = bottomBar.rectTransform;
            bbRt.anchorMin = new Vector2(0.5f, 0f);
            bbRt.anchorMax = new Vector2(0.5f, 0f);
            bbRt.pivot = new Vector2(0.5f, 0f);
            bbRt.anchoredPosition = new Vector2(0, 10);
            bbRt.sizeDelta = new Vector2(1140, 152);

            _spiritText = TaoistUiFactory.CreateText(bottomBar.transform, "SpiritText", "当前灵力：180", 20, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            var spRt = _spiritText.rectTransform;
            spRt.anchorMin = new Vector2(0f, 1f);
            spRt.anchorMax = new Vector2(0.32f, 1f);
            spRt.pivot = new Vector2(0f, 1f);
            spRt.anchoredPosition = new Vector2(20, -6);
            spRt.sizeDelta = new Vector2(0, 32);

            _battleHintText = TaoistUiFactory.CreateText(bottomBar.transform, "HintText", "选中下方防塔后点击城池空地即可布阵（再点同格可升级）；技能点击即刻释放！", 16, TaoistUiFactory.InkDark, TextAnchor.MiddleRight);
            var htRt = _battleHintText.rectTransform;
            htRt.anchorMin = new Vector2(0.32f, 1f);
            htRt.anchorMax = new Vector2(1f, 1f);
            htRt.pivot = new Vector2(0.5f, 1f);
            htRt.anchoredPosition = new Vector2(0, -6);
            htRt.sizeDelta = new Vector2(-24, 32);

            // 守方操作栏（3 阵塔 + 3 阵法技能）
            _defenderBarRoot = new GameObject("DefenderBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _defenderBarRoot.transform.SetParent(bottomBar.transform, false);
            TaoistUiFactory.Stretch(_defenderBarRoot.GetComponent<RectTransform>(), 18, 10, -18, -42);
            var dHlg = _defenderBarRoot.GetComponent<HorizontalLayoutGroup>();
            dHlg.spacing = 10;
            dHlg.childControlWidth = true;
            dHlg.childControlHeight = true;
            dHlg.childForceExpandWidth = true;
            dHlg.childForceExpandHeight = true;

            _towerCardImages.Clear();
            AddTacticalCard(_defenderBarRoot.transform, "def_tower_thunder", "雷霆阵塔(40)\n单体高伤", true, () => SelectTowerKind("thunder"));
            AddTacticalCard(_defenderBarRoot.transform, "def_tower_water", "寒水减速(35)\n范围缓速", true, () => SelectTowerKind("water"));
            AddTacticalCard(_defenderBarRoot.transform, "def_tower_fire", "离火焚阵(45)\n范围群攻", true, () => SelectTowerKind("fire"));
            AddTacticalCard(_defenderBarRoot.transform, "def_skill_shield", "护城结界(35)\n减伤50% 6秒", false, () => _defNet.SendCastSkill("shield"));
            AddTacticalCard(_defenderBarRoot.transform, "def_skill_repair", "紧急抢修(40)\n回城防耐久", false, () => _defNet.SendCastSkill("repair"));
            AddTacticalCard(_defenderBarRoot.transform, "def_skill_reinforce", "灵力驰援(30)\n全队提速充灵", false, () => _defNet.SendCastSkill("reinforce"));

            // 攻方操作栏（PvP 攻防演武时切换显示：派遣小妖/石傀/牛魔王妖将）
            _attackerBarRoot = new GameObject("AttackerBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            _attackerBarRoot.transform.SetParent(bottomBar.transform, false);
            TaoistUiFactory.Stretch(_attackerBarRoot.GetComponent<RectTransform>(), 18, 10, -18, -42);
            var aHlg = _attackerBarRoot.GetComponent<HorizontalLayoutGroup>();
            aHlg.spacing = 14;
            aHlg.childControlWidth = true;
            aHlg.childControlHeight = true;
            aHlg.childForceExpandWidth = true;
            aHlg.childForceExpandHeight = true;

            AddAssaultCard(_attackerBarRoot.transform, "enemy_imp_01", "派遣鼠妖斥候 ×2\n消耗 44 妖力 · 高速突袭", () => _defNet.SendDispatchAssault("imp", 2));
            AddAssaultCard(_attackerBarRoot.transform, "enemy_golem_01", "派遣重甲石傀 ×1\n消耗 42 妖力 · 厚盾攻城", () => _defNet.SendDispatchAssault("golem", 1));
            AddAssaultCard(_attackerBarRoot.transform, "enemy_boss_01", "派遣天劫妖将 ×1\n消耗 85 妖力 · 首领破阵", () => _defNet.SendDispatchAssault("boss", 1));
            _attackerBarRoot.SetActive(false);

            _battleHudRoot.SetActive(false);
        }

        private void AddTacticalCard(Transform parent, string iconId, string label, bool isTowerCard, UnityEngine.Events.UnityAction onClick)
        {
            var card = TaoistUiFactory.CreatePanel(parent, "Card_" + iconId, "list_card_normal", TaoistUiFactory.PaperFallback);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(onClick);
            if (isTowerCard) _towerCardImages.Add(card);

            var icon = TaoistUiFactory.CreatePanel(card.transform, "Icon", iconId, Color.clear);
            icon.preserveAspect = true;
            var iRt = icon.rectTransform;
            iRt.anchorMin = new Vector2(0.5f, 1f);
            iRt.anchorMax = new Vector2(0.5f, 1f);
            iRt.pivot = new Vector2(0.5f, 1f);
            iRt.anchoredPosition = new Vector2(0, -4);
            iRt.sizeDelta = new Vector2(54, 54);

            var txt = TaoistUiFactory.CreateText(card.transform, "Lbl", label, 14, TaoistUiFactory.InkDark, TextAnchor.LowerCenter);
            TaoistUiFactory.Stretch(txt.rectTransform, 4, 4, -4, -56);
        }

        private void AddAssaultCard(Transform parent, string worldIconId, string label, UnityEngine.Events.UnityAction onClick)
        {
            var card = TaoistUiFactory.CreatePanel(parent, "Assault_" + worldIconId, "list_card_normal", TaoistUiFactory.PaperFallback);
            var btn = card.gameObject.AddComponent<Button>();
            btn.targetGraphic = card;
            btn.onClick.AddListener(onClick);

            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(card.transform, false);
            var img = iconGo.GetComponent<Image>();
            img.sprite = ArtCatalog.Instance.LoadWorldSprite(worldIconId);
            img.preserveAspect = true;
            var iRt = img.rectTransform;
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(14, 0);
            iRt.sizeDelta = new Vector2(78, 78);

            var txt = TaoistUiFactory.CreateText(card.transform, "Lbl", label, 17, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            TaoistUiFactory.Stretch(txt.rectTransform, 102, 6, -12, -6);
        }

        private void BuildResultModal(Transform parent)
        {
            _resultModal = new GameObject("DefenseResultModal", typeof(RectTransform), typeof(Image));
            _resultModal.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_resultModal.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _resultModal.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.62f);

            var panel = TaoistUiFactory.CreatePanel(_resultModal.transform, "ResultPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(820, 480);

            _resultBannerImg = TaoistUiFactory.CreatePanel(panel.transform, "Banner", "defense_result_victory", Color.clear);
            _resultBannerImg.preserveAspect = true;
            var bRt = _resultBannerImg.rectTransform;
            bRt.anchorMin = new Vector2(0.5f, 1f);
            bRt.anchorMax = new Vector2(0.5f, 1f);
            bRt.pivot = new Vector2(0.5f, 0.5f);
            bRt.anchoredPosition = new Vector2(0, -18);
            bRt.sizeDelta = new Vector2(720, 180);

            _resultTitleText = TaoistUiFactory.CreateText(_resultBannerImg.transform, "BannerTitle", "护 城 大 捷", 34, Color.white, TextAnchor.MiddleCenter);
            TaoistUiFactory.Stretch(_resultTitleText.rectTransform, 80, 32, -80, -32);

            _resultBodyText = TaoistUiFactory.CreateText(panel.transform, "ResultBody", "结算数据加载中...", 22, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            TaoistUiFactory.Stretch(_resultBodyText.rectTransform, 76, 120, -76, -130);

            var okBtn = TaoistUiFactory.CreateButton(panel.transform, "ConfirmBtn", "领取战果并返回城池", "button_primary", 22, () =>
            {
                _resultModal.SetActive(false);
                ExitBattleToCity();
            });
            var okRt = okBtn.GetComponent<RectTransform>();
            okRt.anchorMin = new Vector2(0.5f, 0f);
            okRt.anchorMax = new Vector2(0.5f, 0f);
            okRt.pivot = new Vector2(0.5f, 0f);
            okRt.anchoredPosition = new Vector2(0, 52);
            okRt.sizeDelta = new Vector2(300, 62);

            _resultModal.SetActive(false);
        }

        private void BuildBlessingModal(Transform parent)
        {
            _blessingModal = new GameObject("DefenseBlessingModal", typeof(RectTransform), typeof(Image));
            _blessingModal.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_blessingModal.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _blessingModal.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.56f);

            var panel = TaoistUiFactory.CreatePanel(_blessingModal.transform, "BlessingPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(880, 440);

            var title = TaoistUiFactory.CreateText(panel.transform, "BTitle", "波次告捷 · 道家祝福二选一（纯策略趣味 · 0数值内购）", 24, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f); tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f); tRt.anchoredPosition = new Vector2(0, -44); tRt.sizeDelta = new Vector2(-120, 40);

            var row = new GameObject("OptionsRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            row.transform.SetParent(panel.transform, false);
            TaoistUiFactory.Stretch(row.GetComponent<RectTransform>(), 68, 114, -68, -104);
            var hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 24;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;
            _blessingOptionsRoot = row.transform;

            _rerollBlessingBtn = TaoistUiFactory.CreateButton(panel.transform, "RerollBtn", "重随祝福（剩余1次 · 纯自愿/免广告卡直通）", "button_secondary", 15, OnClickRerollBlessing);
            _rerollBlessingText = _rerollBlessingBtn.GetComponentInChildren<Text>();
            _rerollBlessingText.color = TaoistUiFactory.InkDark;
            var rRt = _rerollBlessingBtn.GetComponent<RectTransform>();
            rRt.anchorMin = new Vector2(0.5f, 0f); rRt.anchorMax = new Vector2(0.5f, 0f);
            rRt.pivot = new Vector2(0.5f, 0f); rRt.anchoredPosition = new Vector2(-150, 44); rRt.sizeDelta = new Vector2(400, 48);

            var skipBtn = TaoistUiFactory.CreateButton(panel.transform, "SkipBlessingBtn", "跳过换 +35 灵力", "button_primary", 15, () =>
            {
                YunjianAudioAndFeedback.Instance?.PlayBuildClick();
                _defNet.SendSkipBlessing();
            });
            var skRt = skipBtn.GetComponent<RectTransform>();
            skRt.anchorMin = new Vector2(0.5f, 0f); skRt.anchorMax = new Vector2(0.5f, 0f);
            skRt.pivot = new Vector2(0.5f, 0f); skRt.anchoredPosition = new Vector2(210, 44); skRt.sizeDelta = new Vector2(260, 48);

            _blessingModal.SetActive(false);
        }

        private void OnCycleAffix()
        {
            _selectedAffixIdx = (_selectedAffixIdx + 1) % AffixIds.Length;
            if (_affixBtnText != null) _affixBtnText.text = AffixLabels[_selectedAffixIdx];
        }

        private void OnJoinByInviteCode()
        {
            string code = _inviteCodeInput != null ? _inviteCodeInput.text.Trim().ToUpperInvariant() : "";
            if (string.IsNullOrEmpty(code)) { _lobbyStatusText.text = "请先输入 6 位战局邀请码（如 YJ4821）"; return; }
            SyncIdentity();
            _defNet.LookupRoomByCode(code, resp =>
            {
                if (resp != null && resp.ok && resp.rooms != null && resp.rooms.Count > 0)
                {
                    var rm = resp.rooms[0];
                    JoinOnlineRoom(rm.roomId, "defender");
                }
                else _lobbyStatusText.text = $"未找到邀请码「{code}」对应的在线战局。";
            });
        }

        private void OnClickShareInviteCode()
        {
            var st = _defNet?.LastState;
            string code = st != null && !string.IsNullOrEmpty(st.inviteCode) ? st.inviteCode : "YJDEMO";
            string modeZh = st != null && st.mode == "pvp_duel" ? "PvP 攻防演武" : "协同守城";
            PlatformServiceLocator.Current.ShareBattleInviteCode(code, _cityState.CityName, modeZh);
            if (_battleHintText != null) _battleHintText.text = $"已复制/分享房间邀请码：{code}，发给好友即可一键入房并肩守城！";
            YunjianAudioAndFeedback.Instance?.PlayCelebrate();
        }

        private void OnClickRerollBlessing()
        {
            bool hasAdFree = _fairCommerce != null && _fairCommerce.HasAdFreeForever;
            PlatformServiceLocator.Current.ShowVoluntaryRewardedAd("blessing_reroll", hasAdFree, (ok, msg) =>
            {
                if (!ok) return;
                _defNet.SendRerollBlessing(hasAdFree);
                if (_battleHintText != null) _battleHintText.text = msg;
            });
        }

        public void SetLobbyVisible(bool visible)
        {
            if (_lobbyModal != null) _lobbyModal.SetActive(visible);
            if (visible)
            {
                if (_cityNet != null && !string.IsNullOrWhiteSpace(_cityNet.defenseBaseUrl))
                    _defNet.defenseBaseUrl = _cityNet.defenseBaseUrl.TrimEnd('/');
                if (_defenseUrlInput != null) _defenseUrlInput.text = _defNet.defenseBaseUrl;
                var syn = _cityState?.DefenseSynergy;
                if (_lobbyStatusText != null && syn != null && syn.summaryTags != null && syn.summaryTags.Count > 0)
                    _lobbyStatusText.text = "【本城守城联动词条】" + string.Join(" · ", syn.summaryTags);
                RefreshRoomList();
            }
        }

        public void LaunchBattleForCity(CitySummary city, string mode)
        {
            if (city == null) return;
            if (_cityNet != null && _cityNet.IsOnline)
                LaunchOnlineBattle(mode, city.cityId, city.name, "defender");
            else
                StartOfflineBattle(mode, mode == "pvp_duel" && city.cityId != _cityState.CityId ? "attacker" : "defender");
        }

        public void HandleBattleTileClick(Vector2Int cell)
        {
            if (!IsBattleActive || _defNet == null) return;
            if (_defNet.LocalTeam == "defender")
                _defNet.SendPlaceTower(SelectedTowerKind, cell.x, cell.y);
        }

        private void SelectTowerKind(string kind)
        {
            SelectedTowerKind = kind;
            int idx = kind == "water" ? 1 : (kind == "fire" ? 2 : 0);
            Sprite norm = ArtCatalog.Instance.LoadUiSprite("list_card_normal");
            Sprite sel = ArtCatalog.Instance.LoadUiSprite("list_card_selected");
            for (int i = 0; i < _towerCardImages.Count; i++)
            {
                if (norm != null && sel != null) _towerCardImages[i].sprite = (i == idx) ? sel : norm;
                _towerCardImages[i].color = (i == idx) ? new Color(1f, 0.96f, 0.84f, 1f) : Color.white;
            }
        }

        private void RefreshRoomList()
        {
            SyncIdentity();
            _defNet.ListRooms(resp =>
            {
                for (int i = _roomListRoot.childCount - 1; i >= 0; i--) Destroy(_roomListRoot.GetChild(i).gameObject);
                if (resp == null || !resp.ok || resp.rooms == null || resp.rooms.Count == 0)
                {
                    var empty = TaoistUiFactory.CreateText(_roomListRoot, "Empty", "暂无活跃联机战局。点击左侧可立即开局（或点本地演练无服直玩）！", 17, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                    empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;
                    return;
                }
                foreach (var r in resp.rooms)
                {
                    if (r.status == "finished") continue;
                    var room = r;
                    string modeZh = room.mode == "pvp_duel" ? "PvP攻防演武" : "协同守城";
                    string lbl = $"[{modeZh}] {room.cityName} · 第{room.currentWave}/{room.maxWaves}波 · 守{room.defenderCount} 攻{room.attackerCount}";
                    var row = TaoistUiFactory.CreatePanel(_roomListRoot, "Room_" + room.roomId, "list_row_normal", TaoistUiFactory.PaperFallback);
                    row.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
                    var txt = TaoistUiFactory.CreateText(row.transform, "Info", lbl, 15, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
                    TaoistUiFactory.Stretch(txt.rectTransform, 14, 0, -196, 0);

                    var joinDef = TaoistUiFactory.CreateButton(row.transform, "JoinDef", "守城", "button_primary", 14, () => JoinOnlineRoom(room.roomId, "defender"));
                    var dRt = joinDef.GetComponent<RectTransform>();
                    dRt.anchorMin = new Vector2(1f, 0.14f); dRt.anchorMax = new Vector2(1f, 0.86f);
                    dRt.pivot = new Vector2(1f, 0.5f); dRt.anchoredPosition = new Vector2(room.mode == "pvp_duel" ? -96 : -10, 0); dRt.sizeDelta = new Vector2(82, 0);

                    if (room.mode == "pvp_duel")
                    {
                        var joinAtk = TaoistUiFactory.CreateButton(row.transform, "JoinAtk", "攻城", "button_secondary", 14, () => JoinOnlineRoom(room.roomId, "attacker"));
                        joinAtk.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                        var aRt = joinAtk.GetComponent<RectTransform>();
                        aRt.anchorMin = new Vector2(1f, 0.14f); aRt.anchorMax = new Vector2(1f, 0.86f);
                        aRt.pivot = new Vector2(1f, 0.5f); aRt.anchoredPosition = new Vector2(-10, 0); aRt.sizeDelta = new Vector2(82, 0);
                    }
                }
            });
        }

        private void LaunchOnlineBattle(string mode, string cityId, string cityName, string team)
        {
            SyncIdentity();
            if (!_cityNet.IsOnline || string.IsNullOrEmpty(_cityNet.AuthToken))
            {
                _lobbyStatusText.text = "当前处于离线预览，已自动为你启动本地即时演练！";
                StartOfflineBattle(mode, team);
                return;
            }
            int pBonus = _cityState.Stats.powerDemand > 0 ? Mathf.Clamp(_cityState.Stats.powerProduced * 100 / _cityState.Stats.powerDemand, 0, 100) : 60;
            int wBonus = Mathf.Clamp(_cityState.Stats.wateredTileCount * 3, 0, 100);
            var syn = _cityState.DefenseSynergy ?? new CityDefenseSynergyDto();
            string sharedTheme = (_fairCommerce == null || _fairCommerce.ShareThemeInRoom)
                ? (_fairCommerce != null ? _fairCommerce.EquippedThemeId : (TaoistUiFactory.SpringFestivalTheme ? "theme_spring_festival" : "theme_classic"))
                : "";
            var req = new CreateDefenseRoomRequest
            {
                mode = mode,
                roomAffix = AffixIds[_selectedAffixIdx],
                cityId = cityId,
                cityName = cityName,
                gridWidth = _cityState.Width,
                gridHeight = _cityState.Height,
                powerBonus = pBonus,
                waterBonus = wBonus,
                sharedThemeId = sharedTheme,
                synergy = new CitySynergyRequestDto
                {
                    thunderHastePct = syn.thunderHastePct,
                    waterSlowPct = syn.waterSlowPct,
                    repairBoostPct = syn.repairBoostPct,
                    startSpiritBonus = syn.startSpiritBonus,
                    maxHpBonus = syn.maxHpBonus
                },
                roadPath = _cityState.BuildDefenseRoadPath()
            };
            _defNet.CreateRoom(req, resp =>
            {
                if (resp != null && resp.ok && resp.room != null)
                {
                    EnterBattleHud();
                    _defNet.ConnectRoom(resp.room.roomId, resp.wsUrl, team, sharedTheme);
                }
                else
                {
                    _lobbyStatusText.text = "未检测到在线 defense_node (:18081)，已为你切换本地演练！";
                    StartOfflineBattle(mode, team);
                }
            });
        }

        private void JoinOnlineRoom(string roomId, string team)
        {
            SyncIdentity();
            EnterBattleHud();
            string sharedTheme = (_fairCommerce == null || _fairCommerce.ShareThemeInRoom)
                ? (_fairCommerce != null ? _fairCommerce.EquippedThemeId : (TaoistUiFactory.SpringFestivalTheme ? "theme_spring_festival" : ""))
                : "";
            _defNet.ConnectRoom(roomId, "", team, sharedTheme);
        }

        private void StartOfflineBattle(string mode, string team)
        {
            SyncIdentity();
            EnterBattleHud();
            _defNet.StartOfflineDemoBattle(mode, _cityState.CityId, _cityState.CityName, _cityState.BuildDefenseRoadPath(), team, AffixIds[_selectedAffixIdx]);
        }

        private void EnterBattleHud()
        {
            _lobbyModal.SetActive(false);
            _resultModal.SetActive(false);
            _battleHudRoot.SetActive(true);
            OnBattleModeChanged?.Invoke(true);
        }

        private void ExitBattleToCity()
        {
            _defNet.LeaveBattle();
            _battleRenderer.ClearBattleVisuals();
            _battleHudRoot.SetActive(false);
            if (_blessingModal != null) _blessingModal.SetActive(false);
            _resultModal.SetActive(false);
            _lastBlessingSignature = null;
            OnBattleModeChanged?.Invoke(false);
        }

        private void HandleBattleState(BattleStateSnapshotDto st)
        {
            if (st == null || !IsBattleActive) return;
            _battleRenderer.ApplyBattleState(st);

            string modeZh = st.mode == "pvp_duel" ? "城主攻防演武" : (st.mode == "endless_wave" ? $"无尽妖潮第 {st.currentWave} 波" : $"妖潮第 {st.currentWave}/{st.maxWaves} 波");
            string buff = (st.shieldSeconds > 0 ? $" [结界{st.shieldSeconds}s]" : "") + (st.reinforceSeconds > 0 ? $" [驰援{st.reinforceSeconds}s]" : "");
            string comboStr = st.comboCount > 0 ? $" · 元素联动 {st.comboCount}" : "";
            string affixTag = !string.IsNullOrEmpty(st.roomAffix) && st.roomAffix != "normal" ? $" [{st.roomAffix}]" : "";
            _waveTitleText.text = $"{modeZh}{affixTag} · 剩余 {st.remainingSeconds}秒 · 击杀 {st.totalKills}{comboStr}{buff}";

            if (_withdrawEndlessBtnGo != null)
                _withdrawEndlessBtnGo.SetActive(st.mode == "endless_wave" && st.status == "running");

            if (_inviteBadgeText != null && !string.IsNullOrEmpty(st.inviteCode))
                _inviteBadgeText.text = $"邀请码：{st.inviteCode}（点分享）";

            float ratio = st.maxCityHp > 0 ? Mathf.Clamp01((float)st.cityHp / st.maxCityHp) : 0f;
            _hpFillRt.sizeDelta = new Vector2(344f * ratio, 22f);
            _hpLabelText.text = $"城防耐久 {st.cityHp} / {st.maxCityHp}";

            bool isAttacker = _defNet.LocalTeam == "attacker";
            _defenderBarRoot.SetActive(!isAttacker);
            _attackerBarRoot.SetActive(isAttacker);

            // 波次二选一道家祝福弹窗同步
            bool showBlessings = !isAttacker && st.status == "running" && st.pendingBlessings != null && st.pendingBlessings.Count > 0;
            if (_blessingModal != null)
            {
                _blessingModal.SetActive(showBlessings);
                if (showBlessings)
                {
                    string sig = $"{st.currentWave}:{st.blessingRerollsLeft}:{st.pendingBlessings[0].blessingId}";
                    if (sig != _lastBlessingSignature)
                    {
                        _lastBlessingSignature = sig;
                        RebuildBlessingOptions(st);
                    }
                }
                else
                {
                    _lastBlessingSignature = null;
                }
            }

            int mySpirit = 0;
            for (int i = _teamRosterRoot.childCount - 1; i >= 0; i--) Destroy(_teamRosterRoot.GetChild(i).gameObject);
            if (st.players != null)
            {
                foreach (var p in st.players)
                {
                    if (p.playerId == _defNet.LocalPlayerId) mySpirit = p.spirit;
                    AddRosterChip(p);
                }
            }
            string themeSharer = string.IsNullOrEmpty(st.sharedThemeBy) ? "全队" : st.sharedThemeBy;
            string themeTag = st.sharedThemeId == "theme_spring_festival" ? $" · [{themeSharer}]共享新春氛围" : "";
            _spiritText.text = (isAttacker ? $"当前攻城妖力：{mySpirit}" : $"当前护城灵力：{mySpirit}") + themeTag;
        }

        private void RebuildBlessingOptions(BattleStateSnapshotDto st)
        {
            for (int i = _blessingOptionsRoot.childCount - 1; i >= 0; i--)
                Destroy(_blessingOptionsRoot.GetChild(i).gameObject);
            foreach (var opt in st.pendingBlessings)
            {
                var b = opt;
                var card = TaoistUiFactory.CreatePanel(_blessingOptionsRoot, "Bless_" + b.blessingId, "list_card_normal", TaoistUiFactory.PaperFallback);
                var btn = card.gameObject.AddComponent<Button>();
                btn.targetGraphic = card;
                btn.onClick.AddListener(() =>
                {
                    YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    _defNet.SendChooseBlessing(b.blessingId);
                });
                var title = TaoistUiFactory.CreateText(card.transform, "Name", $"【{b.title}】", 22, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
                TaoistUiFactory.Stretch(title.rectTransform, 14, 110, -14, -18);
                var desc = TaoistUiFactory.CreateText(card.transform, "Desc", b.description + "\n\n（点击立即生效并开启下一波）", 16, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                TaoistUiFactory.Stretch(desc.rectTransform, 18, 16, -18, -78);
            }
            if (_rerollBlessingBtn != null)
            {
                bool canReroll = st.blessingRerollsLeft > 0;
                _rerollBlessingBtn.interactable = canReroll;
                bool adFree = _fairCommerce != null && _fairCommerce.HasAdFreeForever;
                _rerollBlessingText.text = canReroll
                    ? (adFree ? "免广告特权直通：重随祝福（剩余1次）" : "重随祝福（剩余1次 · 纯自愿/绝无插屏）")
                    : "本局重随次数已使用";
            }
        }

        private void AddRosterChip(DefensePlayerDto p)
        {
            var row = new GameObject("Pl_" + p.playerId, typeof(RectTransform));
            row.transform.SetParent(_teamRosterRoot, false);
            row.AddComponent<LayoutElement>().preferredHeight = 46;

            var av = TaoistUiFactory.CreatePanel(row.transform, "Av", string.IsNullOrEmpty(p.avatarId) ? "avatar_01" : p.avatarId, Color.clear);
            av.preserveAspect = true;
            var aRt = av.rectTransform;
            aRt.anchorMin = new Vector2(0f, 0.5f); aRt.anchorMax = new Vector2(0f, 0.5f);
            aRt.pivot = new Vector2(0f, 0.5f); aRt.anchoredPosition = new Vector2(2, 0); aRt.sizeDelta = new Vector2(42, 42);

            string frameId = p.isCommander ? "avatar_frame_commander" : "avatar_frame_owner";
            var fr = TaoistUiFactory.CreatePanel(av.transform, "Frame", frameId, Color.clear);
            fr.preserveAspect = true;
            TaoistUiFactory.Stretch(fr.rectTransform, -4, -4, 4, 4);

            string teamZh = p.team == "attacker" ? "攻" : "守";
            var txt = TaoistUiFactory.CreateText(row.transform, "Lbl", $"[{teamZh}] {p.nickname} · 灵{p.spirit} · 分{p.score}", 15, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            TaoistUiFactory.Stretch(txt.rectTransform, 52, 0, 0, 0);
        }

        private void HandleMatchResult(MatchResultEventDto res)
        {
            if (res == null) return;
            bool localWin = (_defNet.LocalTeam == "defender" && res.defenderVictory) || (_defNet.LocalTeam == "attacker" && !res.defenderVictory);
            string bannerId = localWin
                ? (TaoistUiFactory.SpringFestivalTheme ? "spring_defense_victory_banner" : "defense_result_victory")
                : "defense_result_defeat";
            var bannerSp = ArtCatalog.Instance.LoadUiSprite(bannerId);
            if (bannerSp != null) _resultBannerImg.sprite = bannerSp;
            _resultTitleText.text = localWin ? "护 城 大 捷" : "防 线 失 守";
            _resultBodyText.text = $"{res.summaryText}\n\n击溃妖魔：{res.totalKills}   |   抵御波次：{res.wavesCleared}\n国库奖励：+{res.rewardSilver:N0} 两   |   城池荣誉：+{res.rewardHonor}";
            if (_blessingModal != null) _blessingModal.SetActive(false);
            _resultModal.SetActive(true);
            YunjianAudioAndFeedback.Instance?.PlayCelebrate();
        }

        private void SyncIdentity()
        {
            string url = _cityNet != null && !string.IsNullOrWhiteSpace(_cityNet.defenseBaseUrl) ? _cityNet.defenseBaseUrl : _defNet.defenseBaseUrl;
            if (_defenseUrlInput != null && !string.IsNullOrWhiteSpace(_defenseUrlInput.text) &&
                !string.Equals(_defenseUrlInput.text.Trim(), "http://127.0.0.1:18081", StringComparison.OrdinalIgnoreCase))
            {
                url = _defenseUrlInput.text.Trim();
            }
            if (_defenseUrlInput != null && !string.IsNullOrWhiteSpace(url))
                _defenseUrlInput.text = url;
            _defNet.ConfigureIdentity(url, _cityNet.AuthToken, _cityNet.PlayerId, _cityNet.PlayerNickname, _cityNet.PlayerAvatarId);
        }

        private static void SetRow(RectTransform rt, float yTop, float height)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, yTop);
            rt.sizeDelta = new Vector2(0, height);
        }
    }
}
