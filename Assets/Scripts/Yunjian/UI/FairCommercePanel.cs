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
    /// 云间雅集 & 良心外观铺（严格遵循不肝、不氪、不像上班、零 Pay-to-Win 红线）：
    ///   - Tab 1：一次性城主晋升里程碑（自然新手引导，绝无每日任务/打卡清零）
    ///   - Tab 2：0 数值纯外观直购 & 按端分层权益（PC 买断+DLC / 小游戏永久免广告卡+纯自愿激励试穿 + 多人房主主题共享）
    ///   - Tab 3：云间游历（永不过期通行证，随玩随领，绝不赛季清零）
    /// </summary>
    public class FairCommercePanel : MonoBehaviour
    {
        private YunjianNetClient _net;
        private CityMapState _state;

        private GameObject _root;
        private Transform _contentRoot;
        private Text _headerSummary;
        private Text _feedbackText;
        private readonly List<Image> _tabImages = new List<Image>();

        private int _activeTab;
        private ProfileCommerceResponse _cachedCommerce;

        public bool IsOpen => _root != null && _root.activeSelf;
        public bool HasAdFreeForever => _cachedCommerce?.profile != null && _cachedCommerce.profile.adFreeForever;
        public string EquippedThemeId => _cachedCommerce?.profile != null && !string.IsNullOrEmpty(_cachedCommerce.profile.equippedTheme)
            ? _cachedCommerce.profile.equippedTheme
            : (TaoistUiFactory.SpringFestivalTheme ? "theme_spring_festival" : "theme_classic");
        public bool ShareThemeInRoom => _cachedCommerce?.profile == null || _cachedCommerce.profile.shareThemeInRoom;

        public void Initialize(Transform parent, YunjianNetClient net, CityMapState state)
        {
            _net = net;
            _state = state;
            EnsureOfflineFallbackCache();

            _root = new GameObject("FairCommerceModal", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_root.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _root.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.60f);

            var panel = TaoistUiFactory.CreatePanel(_root.transform, "FairPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(1120, 690);

            var title = TaoistUiFactory.CreateText(panel.transform, "Title", "云间雅集 · 城主里程碑 / 零数值外观铺 / 永不过期游历", 25, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0, -42);
            tRt.sizeDelta = new Vector2(-180, 40);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 18, () => SetVisible(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-42, -38);
            cRt.sizeDelta = new Vector2(54, 54);

            // 良心承诺与当前运行平台策略说明条
            _headerSummary = TaoistUiFactory.CreateText(panel.transform, "PolicySummary",
                PlatformServiceLocator.Current.Monetization.summaryZh, 15, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            var hsRt = _headerSummary.rectTransform;
            hsRt.anchorMin = new Vector2(0f, 1f);
            hsRt.anchorMax = new Vector2(1f, 1f);
            hsRt.pivot = new Vector2(0.5f, 1f);
            hsRt.anchoredPosition = new Vector2(0, -86);
            hsRt.sizeDelta = new Vector2(-140, 32);

            // 三大分页按钮
            var tabRow = new GameObject("Tabs", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            tabRow.transform.SetParent(panel.transform, false);
            var trRt = tabRow.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(0f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(0.5f, 1f);
            trRt.anchoredPosition = new Vector2(0, -124);
            trRt.sizeDelta = new Vector2(-150, 44);
            var hlg = tabRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _tabImages.Clear();
            string[] tabLabels = { "城主里程碑（一次性）", "纯外观铺 & 渠道权益（0数值）", "云间游历（永不过期）" };
            for (int i = 0; i < tabLabels.Length; i++)
            {
                int idx = i;
                var tb = TaoistUiFactory.CreateButton(tabRow.transform, "FairTab_" + i, tabLabels[i], "tab_normal", 17, () => SelectTab(idx));
                tb.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                _tabImages.Add(tb.GetComponent<Image>());
            }

            // 主内容区
            var box = TaoistUiFactory.CreatePanel(panel.transform, "ContentBox", "paper_tile", new Color(0.97f, 0.95f, 0.90f, 0.94f));
            TaoistUiFactory.Stretch(box.rectTransform, 74, 96, -74, -178);
            var vlg = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(14, 14, 12, 12);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _contentRoot = box.transform;

            _feedbackText = TaoistUiFactory.CreateText(panel.transform, "Feedback", "承诺：绝无每日打卡、绝无数值售卖、绝无强制插屏广告，随时开玩随时停！", 16, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var fRt = _feedbackText.rectTransform;
            fRt.anchorMin = new Vector2(0f, 0f);
            fRt.anchorMax = new Vector2(1f, 0f);
            fRt.pivot = new Vector2(0.5f, 0f);
            fRt.anchoredPosition = new Vector2(0, 46);
            fRt.sizeDelta = new Vector2(-140, 38);

            _root.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (visible) RefreshFromServer();
        }

        public void RefreshFromServer()
        {
            if (_net != null && _net.IsOnline)
            {
                _net.FetchProfileCommerce(resp =>
                {
                    if (resp != null && resp.ok && resp.profile != null)
                        _cachedCommerce = resp;
                    SelectTab(_activeTab);
                });
            }
            else
            {
                EnsureOfflineFallbackCache();
                SelectTab(_activeTab);
            }
        }

        private void SelectTab(int idx)
        {
            _activeTab = Mathf.Clamp(idx, 0, 2);
            Sprite norm = ArtCatalog.Instance.LoadUiSprite("tab_normal");
            Sprite sel = ArtCatalog.Instance.LoadUiSprite("tab_selected");
            for (int i = 0; i < _tabImages.Count; i++)
            {
                if (norm != null && sel != null) _tabImages[i].sprite = (i == _activeTab) ? sel : norm;
                _tabImages[i].color = (i == _activeTab) ? new Color(1f, 0.96f, 0.84f, 1f) : Color.white;
            }
            ClearContent();
            UpdateHeader();
            if (_activeTab == 0) RenderMilestonesTab();
            else if (_activeTab == 1) RenderCosmeticsTab();
            else RenderJourneyTab();
        }

        private void UpdateHeader()
        {
            var prof = _cachedCommerce?.profile;
            var pol = PlatformServiceLocator.Current.Monetization;
            string coinsStr = prof != null ? $"福禄纪念币：{prof.cosmeticCoins}  |  游历经验：{prof.journeyXp} (Lv.{prof.journeyLevel})" : "";
            string adFreeStr = prof != null && prof.adFreeForever ? "  |  [永久免广告卡已生效]" : "";
            _headerSummary.text = $"{coinsStr}{adFreeStr}  ·  {pol.summaryZh}";
        }

        private void ClearContent()
        {
            for (int i = _contentRoot.childCount - 1; i >= 0; i--)
                Destroy(_contentRoot.GetChild(i).gameObject);
        }

        private void RenderMilestonesTab()
        {
            // 显示城建->守城实时联动词条摘要
            var syn = _state.DefenseSynergy;
            string synLine = syn != null && syn.summaryTags != null && syn.summaryTags.Count > 0
                ? "【本城守城战术词条】" + string.Join(" · ", syn.summaryTags)
                : "【本城守城战术词条】建造电厂/水塔/消防署/地标可为协同守城提供真实战术加成（PvP 演武统一公平归一化）";
            var synBanner = TaoistUiFactory.CreateText(_contentRoot, "SynBanner", synLine, 15, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            synBanner.gameObject.AddComponent<LayoutElement>().preferredHeight = 32;

            var list = _state.Milestones;
            for (int i = 0; i < list.Count; i++)
            {
                var m = list[i];
                var row = TaoistUiFactory.CreatePanel(_contentRoot, "Ms_" + m.milestoneId, m.completed ? "list_card_selected" : "list_row_normal", TaoistUiFactory.PaperFallback);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;
                string badge = m.completed ? "【已达成】" : "【待达成】";
                var txt = TaoistUiFactory.CreateText(row.transform, "Lbl",
                    $"{badge} {m.title} — {m.description}（奖赏 {m.rewardSilver} 两 · 荣誉+{m.rewardHonor}）",
                    15, m.completed ? TaoistUiFactory.JadeAccent : TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
                TaoistUiFactory.Stretch(txt.rectTransform, 16, 0, -16, 0);
            }
        }

        private void RenderCosmeticsTab()
        {
            var prof = _cachedCommerce.profile;
            var pol = PlatformServiceLocator.Current.Monetization;

            // 顶行：房主共享主题开关 + 小游戏纯自愿激励入口
            var topRow = new GameObject("TopTools", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            topRow.transform.SetParent(_contentRoot, false);
            topRow.AddComponent<LayoutElement>().preferredHeight = 44;
            var hlg = topRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            var shareBtn = TaoistUiFactory.CreateButton(topRow.transform, "ShareThemeBtn",
                prof.shareThemeInRoom ? "联机房主主题共享：已开启（好友免费观赏）" : "联机房主主题共享：已关闭",
                "button_secondary", 15, OnToggleShareTheme);
            shareBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;

            if (pol.allowsVoluntaryRewardedAd)
            {
                string adLbl = prof.adFreeForever ? "永久免广告直领：福禄纪念币 +40" : "自愿看 1 次视频：福禄纪念币 +40（绝无插屏）";
                TaoistUiFactory.CreateButton(topRow.transform, "VolAdCoins", adLbl, "button_primary", 15, () => TriggerVoluntaryAd("cosmetic_coin_bonus", ""));
            }

            int shown = 0;
            foreach (var item in _cachedCommerce.catalog)
            {
                // 按当前运行端筛选专属渠道项（PC/主机隐藏小游戏免广告卡，小游戏隐藏 PC 买断 DLC）
                if (item.applicablePlatforms == "pc_console" && !pol.supportsDlcExpansion) continue;
                if (item.applicablePlatforms == "minigame_mobile" && !pol.supportsAdFreeForeverCard) continue;
                if (shown >= 6) break;
                shown++;

                var it = item;
                bool owned = prof.ownedItems.Contains(it.itemId);
                bool equipped = it.itemId == prof.equippedTheme || it.itemId == prof.equippedTowerSkin || it.itemId == prof.equippedFrame || it.itemId == prof.equippedTitle || it.itemId == prof.equippedBanner || it.itemId == prof.equippedMvpAction || it.itemId == prof.equippedChatBubble || it.itemId == prof.equippedEmotePack;
                var row = TaoistUiFactory.CreatePanel(_contentRoot, "Cat_" + it.itemId, owned ? "list_card_selected" : "list_row_normal", TaoistUiFactory.PaperFallback);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;

                string discountTag = it.bundleDiscountPct > 0 ? $"省{it.bundleDiscountPct}% 原¥{it.originalPriceCny}→" : "";
                string priceHint = owned ? "已拥有" : (it.cosmeticCoinsCost > 0 ? $"纪念币 {it.cosmeticCoinsCost} 或 ¥{it.priceCny}" : $"明码直购 {discountTag}¥{it.priceCny}");
                var txt = TaoistUiFactory.CreateText(row.transform, "Desc", $"[{it.name}] {it.description} ({priceHint} · combat_bonus={it.combatBonus})", 14, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
                TaoistUiFactory.Stretch(txt.rectTransform, 14, 0, -290, 0);

                string btnText = equipped ? "已装备" : (owned ? (IsEquippable(it.category) ? "装备" : "已生效") : (it.cosmeticCoinsCost > 0 ? "纪念币兑换" : "直购解锁"));
                var btn = TaoistUiFactory.CreateButton(row.transform, "ActBtn", btnText, owned ? "button_secondary" : "button_primary", 14, () => OnClickCatalogItem(it, owned));
                if (owned) btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                var bRt = btn.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(1f, 0.14f); bRt.anchorMax = new Vector2(1f, 0.86f);
                bRt.pivot = new Vector2(1f, 0.5f); bRt.anchoredPosition = new Vector2(-10, 0); bRt.sizeDelta = new Vector2(150, 0);

                if (it.cosmeticCoinsCost > 0 || it.category == "bundle")
                {
                    var giftBtn = TaoistUiFactory.CreateButton(row.transform, "GiftBtn", "赠友", "button_secondary", 13, () => OnGiftCosmeticToFriend(it));
                    giftBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                    var gRt = giftBtn.GetComponent<RectTransform>();
                    gRt.anchorMin = new Vector2(1f, 0.14f); gRt.anchorMax = new Vector2(1f, 0.86f);
                    gRt.pivot = new Vector2(1f, 0.5f); gRt.anchoredPosition = new Vector2(-168, 0); gRt.sizeDelta = new Vector2(96, 0);
                }
            }
        }

        private void RenderJourneyTab()
        {
            var prof = _cachedCommerce.profile;
            var banner = new GameObject("JourneyBar", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            banner.transform.SetParent(_contentRoot, false);
            banner.AddComponent<LayoutElement>().preferredHeight = 44;
            var hlg = banner.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 12;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TaoistUiFactory.CreateText(banner.transform, "JInfo",
                $"云间游历（永不过期 · 绝不赛季清零） · 当前经验 {prof.journeyXp} · 建城/商贸/驰援/守城自然累积",
                15, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);

            if (!prof.journeyPassOwned)
            {
                var buyBtn = TaoistUiFactory.CreateButton(banner.transform, "BuyPass", "解锁高级纯外观轨 ¥18（永不过期）", "button_primary", 14, () => UnlockItem("pass_evergreen_journey", "store_direct"));
                buyBtn.gameObject.AddComponent<LayoutElement>().preferredWidth = 280;
            }

            foreach (var tier in _cachedCommerce.journeyTiers)
            {
                var t = tier;
                bool reached = prof.journeyXp >= t.requiredXp;
                bool freeClaimed = prof.claimedFreeTiers.Contains(t.tier);
                bool passClaimed = prof.claimedPassTiers.Contains(t.tier);

                var row = TaoistUiFactory.CreatePanel(_contentRoot, "Tier_" + t.tier, reached ? "list_card_selected" : "list_row_normal", TaoistUiFactory.PaperFallback);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 52;

                var lbl = TaoistUiFactory.CreateText(row.transform, "TLbl",
                    $"第 {t.tier} 阶 (需 {t.requiredXp} 经验)  |  免费：{t.freeRewardLabel}  |  高级：{t.passRewardLabel}",
                    14, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
                TaoistUiFactory.Stretch(lbl.rectTransform, 14, 0, -250, 0);

                var freeBtn = TaoistUiFactory.CreateButton(row.transform, "ClaimFree", freeClaimed ? "免费已领" : "领免费", "button_secondary", 13, () => ClaimTier(t.tier, "free"));
                freeBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                var fRt = freeBtn.GetComponent<RectTransform>();
                fRt.anchorMin = new Vector2(1f, 0.14f); fRt.anchorMax = new Vector2(1f, 0.86f);
                fRt.pivot = new Vector2(1f, 0.5f); fRt.anchoredPosition = new Vector2(-128, 0); fRt.sizeDelta = new Vector2(110, 0);

                var passBtn = TaoistUiFactory.CreateButton(row.transform, "ClaimPass", passClaimed ? "高级已领" : "领高级", "button_primary", 13, () => ClaimTier(t.tier, "pass"));
                var pRt = passBtn.GetComponent<RectTransform>();
                pRt.anchorMin = new Vector2(1f, 0.14f); pRt.anchorMax = new Vector2(1f, 0.86f);
                pRt.pivot = new Vector2(1f, 0.5f); pRt.anchoredPosition = new Vector2(-10, 0); pRt.sizeDelta = new Vector2(110, 0);
            }
        }

        private void OnToggleShareTheme()
        {
            var prof = _cachedCommerce.profile;
            bool next = !prof.shareThemeInRoom;
            prof.shareThemeInRoom = next;
            if (_net != null && _net.IsOnline)
            {
                _net.EquipCosmetic("share_toggle", "", next, resp =>
                {
                    if (resp != null && resp.ok && resp.profile != null) _cachedCommerce = resp;
                    _feedbackText.text = next ? "已开启房主主题共享：好友进入你的城池或守城房可免费观赏你的主题皮肤！" : "已关闭房主主题共享。";
                    SelectTab(1);
                });
            }
            else
            {
                _feedbackText.text = next ? "[本地预览] 已开启房主主题共享！" : "[本地预览] 已关闭房主主题共享。";
                SelectTab(1);
            }
        }

        private void OnClickCatalogItem(CosmeticCatalogItemDto it, bool owned)
        {
            if (owned)
            {
                if (!IsEquippable(it.category)) { _feedbackText.text = $"[{it.name}] 已永久生效！"; return; }
                EquipItem(it.category, it.itemId);
                return;
            }
            if (it.cosmeticCoinsCost > 0)
            {
                UnlockItem(it.itemId, "cosmetic_coins");
            }
            else
            {
                PlatformServiceLocator.Current.RequestStorePurchase(it.itemId, (ok, msg) =>
                {
                    if (!ok) { _feedbackText.text = msg; return; }
                    UnlockItem(it.itemId, it.category == "dlc_pack" ? "dlc_entitlement" : "store_direct");
                });
            }
        }

        private void EquipItem(string category, string itemId)
        {
            if (category == "theme")
            {
                bool spring = itemId == "theme_spring_festival";
                TaoistUiFactory.SetSpringFestivalTheme(spring);
                PlatformServiceLocator.Current.SavePreference("spring_theme", spring ? "1" : "0");
            }
            if (_net != null && _net.IsOnline)
            {
                _net.EquipCosmetic(category, itemId, _cachedCommerce.profile.shareThemeInRoom, resp =>
                {
                    if (resp != null && resp.ok && resp.profile != null)
                    {
                        _cachedCommerce = resp;
                        _feedbackText.text = $"已装备纯外观：{itemId}（0 数值加成）";
                        YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    }
                    else _feedbackText.text = resp?.error ?? "装备失败";
                    SelectTab(1);
                });
            }
            else
            {
                var p = _cachedCommerce.profile;
                if (category == "theme") p.equippedTheme = itemId;
                else if (category == "tower_skin") p.equippedTowerSkin = itemId;
                else if (category == "avatar_frame") p.equippedFrame = itemId;
                else if (category == "title") p.equippedTitle = itemId;
                else if (category == "banner") p.equippedBanner = itemId;
                else if (category == "mvp_action") p.equippedMvpAction = itemId;
                else if (category == "chat_bubble") p.equippedChatBubble = itemId;
                else if (category == "emote_pack") p.equippedEmotePack = itemId;
                _feedbackText.text = $"[本地预览] 已装备纯外观：{itemId}（combat_bonus=0）";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                SelectTab(1);
            }
        }

        private void OnGiftCosmeticToFriend(CosmeticCatalogItemDto it)
        {
            string targetId = "friend_ally";
            string targetNick = "同城盟友";
            if (_state != null && _state.OnlineRoster != null)
            {
                foreach (var op in _state.OnlineRoster)
                {
                    if (_net == null || op.playerId != _net.PlayerId)
                    {
                        targetId = op.playerId;
                        targetNick = op.nickname;
                        break;
                    }
                }
            }
            if (_net != null && _net.IsOnline)
            {
                _net.GiftCosmetic(targetId, targetNick, it.itemId, "新春开黑送你一套纯外观！", resp =>
                {
                    _feedbackText.text = resp != null && resp.ok ? resp.message : ("赠礼失败：" + (resp?.error ?? "网络异常"));
                    if (resp != null && resp.ok) YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    RefreshFromServer();
                });
            }
            else
            {
                _feedbackText.text = $"[本地预览] 已向好友【{targetNick}】赠送纯外观《{it.name}》（combat_bonus=0，游历经验+25）！";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
            }
        }

        private void UnlockItem(string itemId, string source)
        {
            if (_net != null && _net.IsOnline)
            {
                _net.UnlockCommerceItem(itemId, source, resp =>
                {
                    if (resp != null && resp.ok && resp.profile != null)
                    {
                        _cachedCommerce = resp;
                        _feedbackText.text = $"解锁成功：{itemId}！";
                        YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    }
                    else _feedbackText.text = resp?.error ?? "解锁失败";
                    SelectTab(_activeTab);
                });
            }
            else
            {
                var p = _cachedCommerce.profile;
                if (!p.ownedItems.Contains(itemId)) p.ownedItems.Add(itemId);
                if (itemId == "entitlement_ad_free_forever") p.adFreeForever = true;
                if (itemId == "pass_evergreen_journey") p.journeyPassOwned = true;
                _feedbackText.text = $"[本地预览] 已解锁 {itemId}（0 数值加成）！";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                SelectTab(_activeTab);
            }
        }

        private void ClaimTier(int tier, string track)
        {
            if (_net != null && _net.IsOnline)
            {
                _net.ClaimJourneyTier(tier, track, resp =>
                {
                    if (resp != null && resp.ok && resp.profile != null)
                    {
                        _cachedCommerce = resp;
                        _feedbackText.text = $"已领取云间游历第 {tier} 阶奖励！";
                        YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    }
                    else _feedbackText.text = resp?.error ?? "暂不可领取";
                    SelectTab(2);
                });
            }
            else
            {
                var p = _cachedCommerce.profile;
                if (track == "free" && !p.claimedFreeTiers.Contains(tier)) { p.claimedFreeTiers.Add(tier); p.cosmeticCoins += 60; }
                else if (track == "pass" && p.journeyPassOwned && !p.claimedPassTiers.Contains(tier)) { p.claimedPassTiers.Add(tier); p.cosmeticCoins += 60; }
                else { _feedbackText.text = "请先解锁高级轨或已领取过该阶梯"; return; }
                _feedbackText.text = $"[本地预览] 已领取第 {tier} 阶游历奖励！";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                SelectTab(2);
            }
        }

        private void TriggerVoluntaryAd(string placement, string targetItemId)
        {
            PlatformServiceLocator.Current.ShowVoluntaryRewardedAd(placement, HasAdFreeForever, (ok, msg) =>
            {
                if (!ok) { _feedbackText.text = msg; return; }
                if (_net != null && _net.IsOnline)
                {
                    _net.ClaimVoluntaryRewardedAd(placement, targetItemId, resp =>
                    {
                        _feedbackText.text = resp != null && resp.ok ? resp.message : (resp?.error ?? msg);
                        YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                        RefreshFromServer();
                    });
                }
                else
                {
                    _cachedCommerce.profile.cosmeticCoins += 40;
                    _feedbackText.text = msg;
                    YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                    SelectTab(1);
                }
            });
        }

        private static bool IsEquippable(string cat) =>
            cat == "theme" || cat == "tower_skin" || cat == "avatar_frame" || cat == "title" || cat == "banner" || cat == "mvp_action" || cat == "chat_bubble" || cat == "emote_pack";

        private void EnsureOfflineFallbackCache()
        {
            if (_cachedCommerce != null && _cachedCommerce.profile != null) return;
            _cachedCommerce = new ProfileCommerceResponse
            {
                ok = true,
                zeroPayToWinGuaranteed = true,
                neverExpiresPass = true,
                noForcedInterstitialAds = true,
                profile = new PlayerCommerceProfileDto
                {
                    playerId = "local",
                    nickname = "本地城主",
                    cosmeticCoins = 260,
                    ownedItems = new List<string> { "theme_classic", "theme_spring_festival", "tower_skin_default", "frame_default" },
                    equippedTheme = "theme_spring_festival",
                    equippedTowerSkin = "tower_skin_default",
                    equippedFrame = "frame_default",
                    shareThemeInRoom = true,
                    journeyXp = 140,
                    journeyLevel = 2
                },
                catalog = new List<CosmeticCatalogItemDto>
                {
                    new CosmeticCatalogItemDto { itemId = "theme_spring_festival", category = "theme", name = "招财迎春主题", description = "道家Q版+春节招财界面，房主开启好友免费观赏", priceCny = 12, cosmeticCoinsCost = 240, zeroPayToWin = true, applicablePlatforms = "all", shareableInRoom = true },
                    new CosmeticCatalogItemDto { itemId = "tower_skin_five_thunder", category = "tower_skin", name = "五雷天师金印塔效", description = "雷霆阵塔纯视觉特效皮肤", priceCny = 12, cosmeticCoinsCost = 220, zeroPayToWin = true, applicablePlatforms = "all" },
                    new CosmeticCatalogItemDto { itemId = "frame_spring_fortune", category = "avatar_frame", name = "招财纳福金框", description = "铜钱红绸流苏头像框", priceCny = 6, cosmeticCoinsCost = 120, zeroPayToWin = true, applicablePlatforms = "all" },
                    new CosmeticCatalogItemDto { itemId = "title_cloud_mayor", category = "title", name = "云间招财大执政称号", description = "大区繁荣榜与公屏专属称号", priceCny = 6, cosmeticCoinsCost = 100, zeroPayToWin = true, applicablePlatforms = "all" },
                    new CosmeticCatalogItemDto { itemId = "entitlement_ad_free_forever", category = "ad_free_card", name = "永久免广告特权卡", description = "买断后跳过全部纯自愿激励视频直领奖励", priceCny = 18, zeroPayToWin = true, applicablePlatforms = "minigame_mobile" },
                    new CosmeticCatalogItemDto { itemId = "bundle_spring_full", category = "bundle", name = "招财迎春全套组合包", description = "打包主题+金框+战旗+拱手MVP+祥云气泡+招财表情包", priceCny = 28, originalPriceCny = 44, bundleDiscountPct = 36, combatBonus = 0, zeroPayToWin = true, applicablePlatforms = "all", shareableInRoom = true },
                    new CosmeticCatalogItemDto { itemId = "dlc_spring_fest_pack", category = "dlc_pack", name = "新春招财内容扩展包 DLC", description = "PC/主机一次性合集解锁主题+头像框+战旗+醒狮塔效", priceCny = 18, originalPriceCny = 38, bundleDiscountPct = 52, combatBonus = 0, zeroPayToWin = true, applicablePlatforms = "pc_console" }
                },
                journeyTiers = new List<JourneyTierDto>
                {
                    new JourneyTierDto { tier = 1, requiredXp = 50, freeRewardLabel = "福禄纪念币 ×60", passRewardLabel = "招财纳福金框" },
                    new JourneyTierDto { tier = 2, requiredXp = 120, freeRewardLabel = "福禄纪念币 ×80", passRewardLabel = "称号：云间招财大执政" },
                    new JourneyTierDto { tier = 3, requiredXp = 220, freeRewardLabel = "福禄纪念币 ×100", passRewardLabel = "招财进宝入场战旗" },
                    new JourneyTierDto { tier = 4, requiredXp = 340, freeRewardLabel = "福禄纪念币 ×120", passRewardLabel = "五雷天师金印塔效" },
                    new JourneyTierDto { tier = 5, requiredXp = 480, freeRewardLabel = "福禄纪念币 ×150", passRewardLabel = "醒狮爆竹焚阵塔效" },
                    new JourneyTierDto { tier = 6, requiredXp = 650, freeRewardLabel = "招财迎春主题（免费肝出）", passRewardLabel = "福禄纪念币 ×200" }
                }
            };
        }
    }
}
