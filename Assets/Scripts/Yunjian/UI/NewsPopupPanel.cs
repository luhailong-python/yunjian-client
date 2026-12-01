using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;
using Yunjian.Network;

namespace Yunjian.UI
{
    /// <summary>
    /// Taoist newspaper / city event popup displaying real 390px illustrated stories
    /// pushed by go/city_node (population milestones, bond issues, fires, tornados, recovery).
    /// </summary>
    public class NewsPopupPanel : MonoBehaviour
    {
        private GameObject _root;
        private Text _headline;
        private Text _body;
        private Image _illustration;

        public void Initialize(Transform parent)
        {
            _root = new GameObject("NewsPopup", typeof(RectTransform));
            _root.transform.SetParent(parent, false);
            var rt = _root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 1f);
            rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0, -104);
            rt.sizeDelta = new Vector2(760, 250);

            var panel = TaoistUiFactory.CreatePanel(_root.transform, "PaperBg", "panel_main", TaoistUiFactory.PaperFallback);
            TaoistUiFactory.Stretch(panel.rectTransform, 0, 0, 0, 0);

            // 新春报刊顶部装饰横幅（接入 spring_news_header）
            var headerBanner = TaoistUiFactory.CreatePanel(panel.transform, "NewsHeaderBanner", "spring_news_header", Color.clear);
            headerBanner.preserveAspect = true;
            var hbRt = headerBanner.rectTransform;
            hbRt.anchorMin = new Vector2(0.5f, 1f);
            hbRt.anchorMax = new Vector2(0.5f, 1f);
            hbRt.pivot = new Vector2(0.5f, 0.5f);
            hbRt.anchoredPosition = new Vector2(0, -10);
            hbRt.sizeDelta = new Vector2(560, 82);
            TaoistUiFactory.OnThemeChanged += () => { if (headerBanner != null) headerBanner.gameObject.SetActive(TaoistUiFactory.SpringFestivalTheme); };
            headerBanner.gameObject.SetActive(TaoistUiFactory.SpringFestivalTheme);

            var illGo = new GameObject("Illustration", typeof(RectTransform), typeof(Image));
            illGo.transform.SetParent(panel.transform, false);
            _illustration = illGo.GetComponent<Image>();
            _illustration.preserveAspect = true;
            var iRt = _illustration.rectTransform;
            iRt.anchorMin = new Vector2(0f, 0.5f);
            iRt.anchorMax = new Vector2(0f, 0.5f);
            iRt.pivot = new Vector2(0f, 0.5f);
            iRt.anchoredPosition = new Vector2(56, 0);
            iRt.sizeDelta = new Vector2(210, 150);

            _headline = TaoistUiFactory.CreateText(panel.transform, "Headline", "云间早报", 26, TaoistUiFactory.JadeAccent, TextAnchor.UpperLeft);
            var hRt = _headline.rectTransform;
            hRt.anchorMin = new Vector2(0f, 1f);
            hRt.anchorMax = new Vector2(1f, 1f);
            hRt.pivot = new Vector2(0.5f, 1f);
            hRt.anchoredPosition = new Vector2(110, -48);
            hRt.sizeDelta = new Vector2(-340, 40);

            _body = TaoistUiFactory.CreateText(panel.transform, "Body", "", 20, TaoistUiFactory.InkDark, TextAnchor.UpperLeft);
            var bRt = _body.rectTransform;
            bRt.anchorMin = new Vector2(0f, 0f);
            bRt.anchorMax = new Vector2(1f, 1f);
            bRt.offsetMin = new Vector2(284, 42);
            bRt.offsetMax = new Vector2(-78, -94);

            var closeBtn = TaoistUiFactory.CreateButton(panel.transform, "CloseBtn", "", "close_button", 16, () => _root.SetActive(false));
            var cRt = closeBtn.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(1f, 1f);
            cRt.anchorMax = new Vector2(1f, 1f);
            cRt.pivot = new Vector2(1f, 1f);
            cRt.anchoredPosition = new Vector2(-38, -32);
            cRt.sizeDelta = new Vector2(46, 46);

            _root.SetActive(false);
        }

        public void Show(NewsEventDto ev)
        {
            if (ev == null || _root == null) return;
            _headline.text = "【云间早报】" + ev.headline;
            _body.text = ev.body;
            var sp = ArtCatalog.Instance.LoadUiSprite(ev.illustrationId) ?? ArtCatalog.Instance.LoadUiSprite("illustration-worldnews");
            if (sp != null)
            {
                _illustration.sprite = sp;
                _illustration.color = Color.white;
            }
            else
            {
                _illustration.color = new Color(0.82f, 0.80f, 0.72f, 1f);
            }
            _root.SetActive(true);
        }
    }
}
