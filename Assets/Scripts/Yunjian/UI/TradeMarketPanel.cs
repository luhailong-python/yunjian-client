using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Network;
using Yunjian.World;

namespace Yunjian.UI
{
    /// <summary>
    /// 跨城商贸与资源互助挂单市场（托管资金防双花，支持电力契约/供水契约/银两支援包）。
    /// </summary>
    public class TradeMarketPanel : MonoBehaviour
    {
        private YunjianNetClient _net;
        private CityMapState _state;

        private GameObject _root;
        private Transform _ordersContainer;
        private Text _statusText;
        private readonly List<TradeOrderDto> _offlineOrders = new List<TradeOrderDto>();

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Initialize(Transform parent, YunjianNetClient net, CityMapState state)
        {
            _net = net;
            _state = state;

            _offlineOrders.Add(new TradeOrderDto { orderId = "off_1", sellerCityId = "demo_jianye", sellerCityName = "建业仙城", sellerName = "孙权", resourceType = "power", amount = 120, priceSilver = 800, status = "open" });
            _offlineOrders.Add(new TradeOrderDto { orderId = "off_2", sellerCityId = "demo_wolong", sellerCityName = "卧龙岗坊", sellerName = "诸葛亮", resourceType = "water", amount = 100, priceSilver = 650, status = "open" });

            _root = new GameObject("TradeMarketModal", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_root.GetComponent<RectTransform>(), 0, 0, 0, 0);
            _root.GetComponent<Image>().color = new Color(0.05f, 0.08f, 0.08f, 0.56f);

            var panel = TaoistUiFactory.CreatePanel(_root.transform, "TradePanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(960, 620);

            var title = TaoistUiFactory.CreateText(panel.transform, "Title", "云间商路 · 跨城水电银两交易行", 28, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0, -48);
            tRt.sizeDelta = new Vector2(-160, 44);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 18, () => SetVisible(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-42, -40);
            cRt.sizeDelta = new Vector2(54, 54);

            // 快速发布商单栏
            var postRow = new GameObject("PostRow", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            postRow.transform.SetParent(panel.transform, false);
            var prRt = postRow.GetComponent<RectTransform>();
            prRt.anchorMin = new Vector2(0f, 1f);
            prRt.anchorMax = new Vector2(1f, 1f);
            prRt.pivot = new Vector2(0.5f, 1f);
            prRt.anchoredPosition = new Vector2(0, -108);
            prRt.sizeDelta = new Vector2(-150, 50);
            var hlg = postRow.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            TaoistUiFactory.CreateButton(postRow.transform, "PostPower", "挂单：灵电×100 (售800两)", "button_primary", 16, () => PostOrder("power", 100, 800));
            TaoistUiFactory.CreateButton(postRow.transform, "PostWater", "挂单：供水×100 (售700两)", "button_primary", 16, () => PostOrder("water", 100, 700));
            var refBtn = TaoistUiFactory.CreateButton(postRow.transform, "Refresh", "刷新商单", "button_secondary", 16, RefreshOrders);
            refBtn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;

            var listBox = TaoistUiFactory.CreatePanel(panel.transform, "OrderListBox", "paper_tile", new Color(0.97f, 0.95f, 0.90f, 0.92f));
            var lbRt = listBox.rectTransform;
            lbRt.anchorMin = new Vector2(0f, 0f);
            lbRt.anchorMax = new Vector2(1f, 1f);
            lbRt.offsetMin = new Vector2(74, 108);
            lbRt.offsetMax = new Vector2(-74, -172);
            var vlg = listBox.gameObject.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(12, 12, 12, 12);
            vlg.spacing = 8;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            _ordersContainer = listBox.transform;

            _statusText = TaoistUiFactory.CreateText(panel.transform, "Status", "全部商单由大区 Actor 托管押金撮合，成交双方共享城池荣誉加成。", 17, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var sRt = _statusText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 0f);
            sRt.anchorMax = new Vector2(1f, 0f);
            sRt.pivot = new Vector2(0.5f, 0f);
            sRt.anchoredPosition = new Vector2(0, 56);
            sRt.sizeDelta = new Vector2(-148, 38);

            SetVisible(false);
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
            if (visible) RefreshOrders();
        }

        private void RefreshOrders()
        {
            if (_net != null && _net.IsOnline)
            {
                _net.FetchRegionWorld(resp =>
                {
                    if (resp != null && resp.ok) RenderOrders(resp.orders);
                    else RenderOrders(_offlineOrders);
                });
            }
            else
            {
                RenderOrders(_offlineOrders);
            }
        }

        private void PostOrder(string resType, int amount, long price)
        {
            if (_net != null && _net.IsOnline)
            {
                _net.CreateTradeOrder(_state.CityId, resType, amount, price, resp =>
                {
                    _statusText.text = (resp != null && resp.ok) ? "商单发布成功，等待邻城成交！" : ("发布失败：" + (resp?.error ?? "网络异常"));
                    RefreshOrders();
                });
            }
            else
            {
                _offlineOrders.Insert(0, new TradeOrderDto
                {
                    orderId = "off_" + (_offlineOrders.Count + 1),
                    sellerCityId = _state.CityId,
                    sellerCityName = _state.CityName,
                    sellerName = "本地城主",
                    resourceType = resType,
                    amount = amount,
                    priceSilver = price,
                    status = "open"
                });
                _statusText.text = "[本地演练] 已发布跨城商单！";
                RenderOrders(_offlineOrders);
            }
        }

        private void RenderOrders(List<TradeOrderDto> orders)
        {
            for (int i = _ordersContainer.childCount - 1; i >= 0; i--) Destroy(_ordersContainer.GetChild(i).gameObject);

            if (orders == null || orders.Count == 0)
            {
                var empty = TaoistUiFactory.CreateText(_ordersContainer, "Empty", "当前暂无在售跨城商单，点击上方按钮即可挂出本城盈余资源。", 18, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
                empty.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;
                return;
            }

            foreach (var o in orders)
            {
                var ord = o;
                var row = TaoistUiFactory.CreatePanel(_ordersContainer, "Ord_" + ord.orderId, "list_row_normal", TaoistUiFactory.PaperFallback);
                row.gameObject.AddComponent<LayoutElement>().preferredHeight = 56;

                string resZh = ord.resourceType == "power" ? "灵电契约" : (ord.resourceType == "water" ? "供水契约" : "银两支援");
                var lbl = TaoistUiFactory.CreateText(row.transform, "Info", $"【{ord.sellerCityName}】{ord.sellerName} · {resZh} × {ord.amount}  |  售价 {ord.priceSilver} 两", 17, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
                var lRt = lbl.rectTransform;
                lRt.anchorMin = new Vector2(0f, 0f);
                lRt.anchorMax = new Vector2(0.75f, 1f);
                lRt.offsetMin = new Vector2(18, 0);
                lRt.offsetMax = Vector2.zero;

                bool isSelf = ord.sellerCityId == _state.CityId;
                var btn = TaoistUiFactory.CreateButton(row.transform, "ActBtn", isSelf ? "撤单" : "成交购买", isSelf ? "button_secondary" : "button_primary", 16, () =>
                {
                    if (_net != null && _net.IsOnline)
                    {
                        if (isSelf)
                            _net.CancelTradeOrder(ord.orderId, r => { _statusText.text = (r != null && r.ok) ? "已撤单并退还托管押金" : (r?.error ?? "撤单失败"); RefreshOrders(); });
                        else
                            _net.AcceptTradeOrder(ord.orderId, _state.CityId, r => { _statusText.text = (r != null && r.ok) ? "跨城贸易成交！双方荣誉提升" : (r?.error ?? "购买失败"); RefreshOrders(); });
                    }
                    else
                    {
                        _offlineOrders.Remove(ord);
                        _statusText.text = isSelf ? "[本地演练] 已撤单" : $"[本地演练] 已向【{ord.sellerCityName}】采购成功！";
                        RenderOrders(_offlineOrders);
                    }
                });
                if (isSelf) btn.GetComponentInChildren<Text>().color = TaoistUiFactory.InkDark;
                var bRt = btn.GetComponent<RectTransform>();
                bRt.anchorMin = new Vector2(0.77f, 0.14f);
                bRt.anchorMax = new Vector2(0.97f, 0.86f);
                bRt.offsetMin = Vector2.zero;
                bRt.offsetMax = Vector2.zero;
            }
        }
    }
}
