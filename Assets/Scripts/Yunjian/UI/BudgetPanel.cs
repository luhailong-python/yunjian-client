using System;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Network;

namespace Yunjian.UI
{
    /// <summary>
    /// Taoist paper UI budget & tax panel: lets mayors adjust R/C/I tax rates, view cashflow,
    /// and issue/repay municipal bonds synced live with go/city_node.
    /// </summary>
    public class BudgetPanel : MonoBehaviour
    {
        public event Action<int, int, int, int, int, string> OnApplyBudget;

        private GameObject _root;
        private Text _taxResText;
        private Text _taxComText;
        private Text _taxIndText;
        private Text _summaryText;

        private int _taxR = 7;
        private int _taxC = 7;
        private int _taxI = 7;
        private int _fundSvc = 100;
        private int _fundTrn = 100;

        public bool IsOpen => _root != null && _root.activeSelf;

        public void Initialize(Transform parent)
        {
            _root = new GameObject("BudgetModal", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            TaoistUiFactory.Stretch(_root.GetComponent<RectTransform>(), 0, 0, 0, 0);

            var dim = _root.AddComponent<Image>();
            dim.color = new Color(0.05f, 0.08f, 0.08f, 0.55f);

            var panel = TaoistUiFactory.CreatePanel(_root.transform, "BudgetPanel", "panel_main", TaoistUiFactory.PaperFallback);
            var pRt = panel.rectTransform;
            pRt.anchorMin = new Vector2(0.5f, 0.5f);
            pRt.anchorMax = new Vector2(0.5f, 0.5f);
            pRt.sizeDelta = new Vector2(780, 520);

            var badge = TaoistUiFactory.CreatePanel(panel.transform, "TreasuryBadge", "spring_treasury_badge", Color.clear);
            badge.preserveAspect = true;
            var bgRt = badge.rectTransform;
            bgRt.anchorMin = new Vector2(0f, 1f);
            bgRt.anchorMax = new Vector2(0f, 1f);
            bgRt.pivot = new Vector2(0f, 1f);
            bgRt.anchoredPosition = new Vector2(68, -40);
            bgRt.sizeDelta = new Vector2(64, 64);

            var title = TaoistUiFactory.CreateText(panel.transform, "Title", "云间府库 · 税率与市政债券", 30, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var tRt = title.rectTransform;
            tRt.anchorMin = new Vector2(0f, 1f);
            tRt.anchorMax = new Vector2(1f, 1f);
            tRt.pivot = new Vector2(0.5f, 1f);
            tRt.anchoredPosition = new Vector2(0, -54);
            tRt.sizeDelta = new Vector2(-140, 44);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 18, () => SetVisible(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-46, -42);
            cRt.sizeDelta = new Vector2(56, 56);

            _taxResText = BuildTaxRow(panel.transform, "住宅税率", -125, () => ChangeTax(ref _taxR, -1), () => ChangeTax(ref _taxR, 1));
            _taxComText = BuildTaxRow(panel.transform, "商业税率", -190, () => ChangeTax(ref _taxC, -1), () => ChangeTax(ref _taxC, 1));
            _taxIndText = BuildTaxRow(panel.transform, "工业税率", -255, () => ChangeTax(ref _taxI, -1), () => ChangeTax(ref _taxI, 1));

            _summaryText = TaoistUiFactory.CreateText(panel.transform, "Summary", "国库结算加载中...", 22, TaoistUiFactory.InkDark, TextAnchor.MiddleCenter);
            var sRt = _summaryText.rectTransform;
            sRt.anchorMin = new Vector2(0f, 1f);
            sRt.anchorMax = new Vector2(1f, 1f);
            sRt.pivot = new Vector2(0.5f, 1f);
            sRt.anchoredPosition = new Vector2(0, -326);
            sRt.sizeDelta = new Vector2(-140, 66);

            var issueBtn = TaoistUiFactory.CreateButton(panel.transform, "IssueBond", "发行债券 (+10,000两)", "button_primary", 20, () =>
                OnApplyBudget?.Invoke(_taxR, _taxC, _taxI, _fundSvc, _fundTrn, "issue"));
            var ibRt = issueBtn.GetComponent<RectTransform>();
            ibRt.anchorMin = new Vector2(0.5f, 0f);
            ibRt.anchorMax = new Vector2(0.5f, 0f);
            ibRt.pivot = new Vector2(1f, 0f);
            ibRt.anchoredPosition = new Vector2(-16, 54);
            ibRt.sizeDelta = new Vector2(270, 58);

            var repayBtn = TaoistUiFactory.CreateButton(panel.transform, "RepayBond", "偿还债券 (-10,000两)", "button_secondary", 20, () =>
                OnApplyBudget?.Invoke(_taxR, _taxC, _taxI, _fundSvc, _fundTrn, "repay"));
            var rbRt = repayBtn.GetComponent<RectTransform>();
            rbRt.anchorMin = new Vector2(0.5f, 0f);
            rbRt.anchorMax = new Vector2(0.5f, 0f);
            rbRt.pivot = new Vector2(0f, 0f);
            rbRt.anchoredPosition = new Vector2(16, 54);
            rbRt.sizeDelta = new Vector2(270, 58);

            SetVisible(false);
        }

        private Text BuildTaxRow(Transform parent, string label, float yOffset, UnityEngine.Events.UnityAction onMinus, UnityEngine.Events.UnityAction onPlus)
        {
            var row = new GameObject("Row_" + label, typeof(RectTransform));
            row.transform.SetParent(parent, false);
            var rt = row.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, yOffset);
            rt.sizeDelta = new Vector2(-160, 52);

            var lbl = TaoistUiFactory.CreateText(row.transform, "Label", label, 24, TaoistUiFactory.InkDark, TextAnchor.MiddleLeft);
            lbl.rectTransform.anchorMin = new Vector2(0f, 0f);
            lbl.rectTransform.anchorMax = new Vector2(0.45f, 1f);
            lbl.rectTransform.offsetMin = Vector2.zero;
            lbl.rectTransform.offsetMax = Vector2.zero;

            var minus = TaoistUiFactory.CreateButton(row.transform, "Minus", "-", "step_minus", 24, onMinus);
            var mRt = minus.GetComponent<RectTransform>();
            mRt.anchorMin = new Vector2(0.55f, 0.5f);
            mRt.anchorMax = new Vector2(0.55f, 0.5f);
            mRt.sizeDelta = new Vector2(48, 48);

            var val = TaoistUiFactory.CreateText(row.transform, "Value", "7%", 24, TaoistUiFactory.JadeAccent, TextAnchor.MiddleCenter);
            var vRt = val.rectTransform;
            vRt.anchorMin = new Vector2(0.60f, 0f);
            vRt.anchorMax = new Vector2(0.84f, 1f);
            vRt.offsetMin = Vector2.zero;
            vRt.offsetMax = Vector2.zero;

            var plus = TaoistUiFactory.CreateButton(row.transform, "Plus", "+", "step_plus", 24, onPlus);
            var pRt = plus.GetComponent<RectTransform>();
            pRt.anchorMin = new Vector2(0.90f, 0.5f);
            pRt.anchorMax = new Vector2(0.90f, 0.5f);
            pRt.sizeDelta = new Vector2(48, 48);

            return val;
        }

        private void ChangeTax(ref int target, int delta)
        {
            target = Mathf.Clamp(target + delta, 0, 20);
            RefreshTaxLabels();
            OnApplyBudget?.Invoke(_taxR, _taxC, _taxI, _fundSvc, _fundTrn, "");
        }

        public void SyncFromStats(CityStatsDto stats)
        {
            if (stats == null) return;
            if (stats.budget != null)
            {
                _taxR = stats.budget.taxResidential;
                _taxC = stats.budget.taxCommercial;
                _taxI = stats.budget.taxIndustrial;
                _fundSvc = stats.budget.fundingServices;
                _fundTrn = stats.budget.fundingTransport;
            }
            RefreshTaxLabels();
            if (_summaryText != null)
            {
                long net = stats.lastTaxIncome - stats.lastUpkeepExpense;
                long debt = stats.budget != null ? stats.budget.bondDebt : 0;
                _summaryText.text = $"上期税收：+{stats.lastTaxIncome:N0} 两   |   维护与利息：-{stats.lastUpkeepExpense:N0} 两   |   净收支：{(net >= 0 ? "+" : "")}{net:N0} 两\n当前国库：{stats.treasury:N0} 两   |   未偿债券：{debt:N0} 两";
            }
        }

        private void RefreshTaxLabels()
        {
            if (_taxResText != null) _taxResText.text = $"{_taxR}%";
            if (_taxComText != null) _taxComText.text = $"{_taxC}%";
            if (_taxIndText != null) _taxIndText.text = $"{_taxI}%";
        }

        public void SetVisible(bool visible)
        {
            if (_root != null) _root.SetActive(visible);
        }
    }
}
