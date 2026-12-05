using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;
using Yunjian.Network;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// 区域联机大地图与城池繁荣榜（全屏接入 world_map_bg、4 级城池地标 city_pin_lv1..4 与三色标旗 pin_flag_*）。
    /// 支持点击任意城池访问参观、灾情千里驰援、发起协同守城或城主 PvP 攻防演武。
    /// </summary>
    public class WorldMapPanel : MonoBehaviour
    {
        public event Action<string> OnVisitCity;
        public event Action<CitySummary, string> OnLaunchBattleForCity; // (city, mode: coop_wave | pvp_duel)

        private YunjianNetClient _net;
        private CityMapState _state;

        private GameObject _root;
        private Transform _pinsContainer;
        private Transform _rankContainer;
        private Text _detailText;
        private Text _feedbackText;
        private CitySummary _selectedCity;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Initialize(Transform parent, YunjianNetClient net, CityMapState state)
        {
            _net = net;
            _state = state;

            _root = new GameObject("WorldMapModal", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_root.GetComponent<RectTransform>(), 0, 0, 0, 0);

            // 全屏大地图底图（1920x1080 道家Q版山水）
            var bg = TaoistUiFactory.CreatePanel(_root.transform, "WorldMapBg", "world_map_bg", new Color(0.76f, 0.84f, 0.72f, 1f));
            bg.preserveAspect = false;
            TaoistUiFactory.Stretch(bg.rectTransform, 0, 0, 0, 0);

            // 顶部标题条（春节主题使用 spring_top_bar）
            var topBar = TaoistUiFactory.CreateThemedPanel(_root.transform, "TopHeader", "paper_tile", "spring_top_bar", TaoistUiFactory.PaperFallback);
            var tbRt = topBar.rectTransform;
            tbRt.anchorMin = new Vector2(0f, 1f);
            tbRt.anchorMax = new Vector2(1f, 1f);
            tbRt.pivot = new Vector2(0.5f, 1f);
            tbRt.anchoredPosition = new Vector2(0, -10);
            tbRt.sizeDelta = new Vector2(-32, 68);

            var title = TaoistUiFactory.CreateText(topBar.transform, "Title", "云间九州 · 区域联机大地图与城池繁荣榜", 26, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            TaoistUiFactory.Stretch(title.rectTransform, 24, 0, -320, 0);

            var refreshBtn = TaoistUiFactory.CreateButton(topBar.transform, "RefreshBtn", "刷新大区", "button_primary", 18, RefreshWorld);
            var rfRt = refreshBtn.GetComponent<RectTransform>();
            rfRt.anchorMin = new Vector2(1f, 0.5f);
            rfRt.anchorMax = new Vector2(1f, 0.5f);
            rfRt.pivot = new Vector2(1f, 0.5f);
            rfRt.anchoredPosition = new Vector2(-150, 0);
            rfRt.sizeDelta = new Vector2(126, 46);

            var closeBtn = TaoistUiFactory.CreateButton(topBar.transform, "CloseBtn", "返回城池", "button_secondary", 18, () => SetVisible(false));
            closeBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var clRt = closeBtn.GetComponent<RectTransform>();
            clRt.anchorMin = new Vector2(1f, 0.5f);
            clRt.anchorMax = new Vector2(1f, 0.5f);
            clRt.pivot = new Vector2(1f, 0.5f);
            clRt.anchoredPosition = new Vector2(-16, 0);
            clRt.sizeDelta = new Vector2(124, 46);

            // 左侧可点击城池节点容器
            var pinsGo = new GameObject("CityPins", typeof(RectTransform));
            pinsGo.transform.SetParent(_root.transform, false);
            var pRt = pinsGo.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0f, 0f);
            pRt.anchorMax = new Vector2(0.73f, 1f);
            pRt.offsetMin = new Vector2(24, 24);
            pRt.offsetMax = new Vector2(-10, -86);
            _pinsContainer = pinsGo.transform;

            // 右侧详情 + 繁荣榜侧栏
            var side = TaoistUiFactory.CreatePanel(_root.transform, "SidePanel", "panel_content", TaoistUiFactory.PaperFallback);
            var sRt = side.rectTransform;
            sRt.anchorMin = new Vector2(0.74f, 0f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.offsetMin = new Vector2(0, 20);
            sRt.offsetMax = new Vector2(-18, -86);

            _detailText = TaoistUiFactory.CreateText(side.transform, "Detail", "点击大地图上任意城池地标，查看详情并发起访问、驰援或守城演武。", 18, TaoistUiFactory.InkDark, TextAnchor.UpperLeft);
            var dRt = _detailText.rectTransform;
            dRt.anchorMin = new Vector2(0f, 1f);
            dRt.anchorMax = new Vector2(1f, 1f);
            dRt.pivot = new Vector2(0.5f, 1f);
            dRt.anchoredPosition = new Vector2(0, -24);
            dRt.sizeDelta = new Vector2(-46, 128);

            // 5 个城际轻重互动按钮（含串门贴招财符轻社交）
            AddSideAction(side.transform, "VisitBtn", "访问该城", "button_primary", -148, () =>
            {
                if (_selectedCity == null) return;
                SetVisible(false);
                OnVisitCity?.Invoke(_selectedCity.cityId);
            }, "mp_visit_city");
            AddSideAction(side.transform, "CharmBtn", "串门贴招财符（双方添喜+游历经验）", "button_primary", -196, OnClickNeighborCharm, "spring_treasury_badge");
            AddSideAction(side.transform, "AidBtn", "灾情驰援（灭火 + 赠1,000两）", "button_secondary", -244, OnClickAid);
            AddSideAction(side.transform, "CoopBtn", "发起协同守城（妖潮联防）", "button_primary", -292, () =>
            {
                if (_selectedCity == null) return;
                SetVisible(false);
                OnLaunchBattleForCity?.Invoke(_selectedCity, "coop_wave");
            }, "mp_defense_battle");
            AddSideAction(side.transform, "PvpBtn", "发起城主攻防演武（PvP公平）", "button_secondary", -340, () =>
            {
                if (_selectedCity == null) return;
                SetVisible(false);
                OnLaunchBattleForCity?.Invoke(_selectedCity, "pvp_duel");
            });

            _feedbackText = TaoistUiFactory.CreateText(side.transform, "Feedback", "", 15, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var fRt = _feedbackText.rectTransform;
            fRt.anchorMin = new Vector2(0f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0.5f, 1f);
            fRt.anchoredPosition = new Vector2(0, -390);
            fRt.sizeDelta = new Vector2(-42, 34);

            var rankIcon = TaoistUiFactory.CreatePanel(side.transform, "RankIcon", "mp_rank", Color.clear);
            rankIcon.preserveAspect = true;
            var riRt = rankIcon.rectTransform;
            riRt.anchorMin = new Vector2(0f, 1f);
            riRt.anchorMax = new Vector2(0f, 1f);
            riRt.pivot = new Vector2(0f, 1f);
            riRt.anchoredPosition = new Vector2(22, -422);
            riRt.sizeDelta = new Vector2(34, 34);

            var rankTitle = TaoistUiFactory.CreateText(side.transform, "RankHeader", "大区城池繁荣排行榜", 20, TaoistUiFactory.JadeAccent, TextAnchor.MiddleLeft);
            var rkRt = rankTitle.rectTransform;
            rkRt.anchorMin = new Vector2(0f, 1f);
            rkRt.anchorMax = new Vector2(1f, 1f);
            rkRt.pivot = new Vector2(0.5f, 1f);
            rkRt.anchoredPosition = new Vector2(20, -422);
            rkRt.sizeDelta = new Vector2(-86, 34);

            var rankList = new GameObject("RankList", typeof(RectTransform), typeof(VerticalLayoutGroup));
            rankList.transform.SetParent(side.transform, false);
            var rlRt = rankList.GetComponent<RectTransform>();
            rlRt.anchorMin = new Vector2(0f, 0f);
            rlRt.anchorMax = new Vector2(1f, 1f);
            rlRt.offsetMin = new Vector2(22, 22);
            rlRt.offsetMax = new Vector2(-22, -460);
            var vlg = rankList.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 6;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _rankContainer = rankList.transform;

            SetVisible(false);
        }

        private void AddSideAction(Transform parent, string name, string label, string spriteId, float yOffset, UnityEngine.Events.UnityAction onClick, string iconId = null)
        {
            var btn = TaoistUiFactory.CreateButton(parent, name, label, spriteId, 17, onClick);
            if (spriteId == "button_secondary") btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
            var rt = btn.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, yOffset);
            rt.sizeDelta = new Vector2(-48, 42);
            if (!string.IsNullOrEmpty(iconId))
            {
                var ic = TaoistUiFactory.CreatePanel(btn.transform, "BtnIcon", iconId, Color.clear);
                ic.preserveAspect = true;
                var iRt = ic.rectTransform;
                iRt.anchorMin = new Vector2(0f, 0.5f);
                iRt.anchorMax = new Vector2(0f, 0.5f);
                iRt.pivot = new Vector2(0f, 0.5f);
                iRt.anchoredPosition = new Vector2(10, 0);
                iRt.sizeDelta = new Vector2(32, 32);
            }
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (visible) RefreshWorld();
        }

        public void RefreshWorld()
        {
            _feedbackText.text = "";
            if (_net != null && _net.IsOnline)
            {
                _net.FetchRegionWorld(resp =>
                {
                    if (resp != null && resp.ok) RenderWorld(resp.cities, resp.rankings);
                    else RenderOfflineFallbackWorld();
                });
            }
            else
            {
                RenderOfflineFallbackWorld();
            }
        }

        private void RenderOfflineFallbackWorld()
        {
            var demoCities = new List<CitySummary>
            {
                new CitySummary { cityId = _state.CityId, name = _state.CityName, ownerId = _state.OwnerId, ownerName = _state.OwnerName, population = _state.Stats.population, buildingCount = _state.Buildings.Count, honor = _state.Honor + 120, prosperityTier = 3, mapX = 0.50f, mapY = 0.52f, onlinePlayers = 1, openBuild = true },
                new CitySummary { cityId = "demo_jianye", name = "建业仙城（盟友）", ownerId = "npc_sunquan", ownerName = "孙权", population = 840, buildingCount = 38, honor = 260, prosperityTier = 4, mapX = 0.25f, mapY = 0.66f, onlinePlayers = 3, hasDisaster = true },
                new CitySummary { cityId = "demo_wolong", name = "卧龙岗坊（友城）", ownerId = "npc_zhuge", ownerName = "诸葛亮", population = 420, buildingCount = 22, honor = 155, prosperityTier = 2, mapX = 0.74f, mapY = 0.60f, onlinePlayers = 2 },
                new CitySummary { cityId = "demo_liangshan", name = "水泊青云寨", ownerId = "npc_chaijin", ownerName = "柴进", population = 180, buildingCount = 12, honor = 60, prosperityTier = 1, mapX = 0.36f, mapY = 0.28f, onlinePlayers = 1 }
            };
            RenderWorld(demoCities, demoCities);
        }

        private void RenderWorld(List<CitySummary> cities, List<CitySummary> rankings)
        {
            for (int i = _pinsContainer.childCount - 1; i >= 0; i--) Destroy(_pinsContainer.GetChild(i).gameObject);
            for (int i = _rankContainer.childCount - 1; i >= 0; i--) Destroy(_rankContainer.GetChild(i).gameObject);

            if (cities != null)
            {
                for (int i = 0; i < cities.Count; i++)
                {
                    var city = cities[i];
                    SpawnCityPin(city);
                    if (_selectedCity == null || city.cityId == _selectedCity.cityId) SelectCity(city);
                }
            }
            if (rankings != null)
            {
                int limit = Mathf.Min(6, rankings.Count);
                for (int i = 0; i < limit; i++)
                {
                    var c = rankings[i];
                    var row = TaoistUiFactory.CreateButton(_rankContainer, "Rank_" + i, $"#{i + 1} {c.name} · 人口{c.population} · 荣誉{c.honor}", "list_row_normal", 15, () => SelectCity(c));
                    row.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                    row.gameObject.AddComponent<LayoutElement>().preferredHeight = 42;
                }
            }
        }

        private void SpawnCityPin(CitySummary city)
        {
            int tier = Mathf.Clamp(city.prosperityTier, 1, 4);
            string pinId = $"city_pin_lv{tier}";

            var go = new GameObject("Pin_" + city.cityId, typeof(RectTransform), typeof(Button));
            go.transform.SetParent(_pinsContainer, false);
            var rt = go.GetComponent<RectTransform>();
            float mx = city.mapX > 0.05f ? city.mapX : 0.5f;
            float my = city.mapY > 0.05f ? city.mapY : 0.5f;
            rt.anchorMin = new Vector2(mx, my);
            rt.anchorMax = new Vector2(mx, my);
            rt.pivot = new Vector2(0.5f, 0.35f);
            rt.sizeDelta = new Vector2(138, 138);

            var img = TaoistUiFactory.CreatePanel(go.transform, "Landmark", pinId, Color.white);
            img.preserveAspect = true;
            TaoistUiFactory.Stretch(img.rectTransform, 0, 18, 0, 0);
            go.GetComponent<Button>().targetGraphic = img;
            go.GetComponent<Button>().onClick.AddListener(() => SelectCity(city));

            string flagId = city.hasDisaster ? "pin_flag_alert" : (city.cityId == _state.CityId || city.ownerId == _net?.PlayerId ? "pin_flag_self" : "pin_flag_ally");
            var flag = TaoistUiFactory.CreatePanel(go.transform, "Flag", flagId, Color.clear);
            flag.preserveAspect = true;
            var fRt = flag.rectTransform;
            fRt.anchorMin = new Vector2(1f, 1f);
            fRt.anchorMax = new Vector2(1f, 1f);
            fRt.pivot = new Vector2(0.8f, 0.8f);
            fRt.anchoredPosition = new Vector2(-6, -4);
            fRt.sizeDelta = new Vector2(46, 46);

            var plate = TaoistUiFactory.CreatePanel(go.transform, "NamePlate", "paper_tile", TaoistUiFactory.PaperFallback);
            var plRt = plate.rectTransform;
            plRt.anchorMin = new Vector2(0.5f, 0f);
            plRt.anchorMax = new Vector2(0.5f, 0f);
            plRt.pivot = new Vector2(0.5f, 0f);
            plRt.anchoredPosition = new Vector2(0, 0);
            plRt.sizeDelta = new Vector2(168, 28);
            var lbl = TaoistUiFactory.CreateText(plate.transform, "Name", $"{city.name} ({city.onlinePlayers}人)", 14, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            TaoistUiFactory.Stretch(lbl.rectTransform, 4, 0, -4, 0);
        }

        private void SelectCity(CitySummary city)
        {
            _selectedCity = city;
            string alert = city.hasDisaster ? "【火情/灾情求援中！】" : "平安繁荣";
            _detailText.text = $"【{city.name}】 Lv.{Mathf.Clamp(city.prosperityTier, 1, 4)}\n城主：{city.ownerName} · 在线 {city.onlinePlayers} 人\n人口：{city.population} · 建筑：{city.buildingCount} · 荣誉：{city.honor} · 招财符：{city.charmCount}\n状态：{alert}";
        }

        private void OnClickNeighborCharm()
        {
            if (_selectedCity == null) return;
            if (_selectedCity.cityId == _state.CityId) { _feedbackText.text = "请选择邻城串门贴招财符哦！"; return; }
            if (_net != null && _net.IsOnline)
            {
                _net.SendNeighborCharm(_state.CityId, _selectedCity.cityId, "招财进宝，岁岁长安！", resp =>
                {
                    if (resp != null && resp.ok)
                    {
                        _feedbackText.text = resp.message;
                        YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                        RefreshWorld();
                    }
                    else _feedbackText.text = "贴符失败：" + (resp?.error ?? "网络异常");
                });
            }
            else
            {
                _selectedCity.charmCount++;
                _feedbackText.text = $"[本地演练] 已赴【{_selectedCity.name}】贴上招财纳福符（+200两 · 荣誉+15 · 游历经验+30）！";
                YunjianAudioAndFeedback.Instance?.PlayCelebrate();
                SelectCity(_selectedCity);
            }
        }

        private void OnClickAid()
        {
            if (_selectedCity == null) return;
            if (_selectedCity.cityId == _state.CityId) { _feedbackText.text = "请选择其他城主的城池进行驰援"; return; }
            if (_net != null && _net.IsOnline)
            {
                _net.SendNeighborAid(_state.CityId, _selectedCity.cityId, 1000, resp =>
                {
                    if (resp != null && resp.ok)
                    {
                        _feedbackText.text = resp.message;
                        RefreshWorld();
                    }
                    else _feedbackText.text = "驰援失败：" + (resp?.error ?? "网络异常");
                });
            }
            else
            {
                _selectedCity.hasDisaster = false;
                _feedbackText.text = $"[本地演练] 已驰援【{_selectedCity.name}】，扑灭灾情并获荣誉 +45！";
                RenderOfflineFallbackWorld();
            }
        }
    }
}
