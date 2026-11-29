using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;

namespace Yunjian.UI
{
    /// <summary>
    /// Helper factory constructing Taoist Q-version paper UI controls using the real
    /// 9-sliced sprites and Noto Sans/Serif SC fonts imported from the art pack.
    /// </summary>
    public static class TaoistUiFactory
    {
        public static readonly Color InkDark = new Color(0.18f, 0.16f, 0.13f, 1f);
        public static readonly Color JadeAccent = new Color(0.16f, 0.44f, 0.39f, 1f);
        public static readonly Color GoldHighlight = new Color(0.76f, 0.58f, 0.22f, 1f);
        public static readonly Color PaperFallback = new Color(0.95f, 0.92f, 0.85f, 0.96f);

        public static Image CreatePanel(Transform parent, string name, string uiSpriteId, Color fallbackColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            var sp = ArtCatalog.Instance.LoadUiSprite(uiSpriteId);
            if (sp != null)
            {
                img.sprite = sp;
                img.type = HasBorder(uiSpriteId) ? Image.Type.Sliced : Image.Type.Simple;
                img.color = Color.white;
            }
            else
            {
                img.color = fallbackColor;
            }
            return img;
        }

        public static Text CreateText(Transform parent, string name, string content, int fontSize, Color color, TextAnchor align = TextAnchor.MiddleCenter)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Text));
            go.transform.SetParent(parent, false);
            var txt = go.GetComponent<Text>();
            txt.font = ArtCatalog.Instance.LoadPrimaryFont();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.color = color;
            txt.alignment = align;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            return txt;
        }

        public static Button CreateButton(Transform parent, string name, string label, string spriteId, int fontSize, UnityEngine.Events.UnityAction onClick)
        {
            var img = CreatePanel(parent, name, spriteId, JadeAccent);
            var btn = img.gameObject.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var txt = CreateText(img.transform, "Label", label, fontSize, Color.white, TextAnchor.MiddleCenter);
            var rt = txt.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(12, 4);
            rt.offsetMax = new Vector2(-12, -4);
            return btn;
        }

        public static InputField CreateInputField(Transform parent, string name, string placeholder, string initialValue, int fontSize = 24)
        {
            var bg = CreatePanel(parent, name, "field_value", new Color(0.98f, 0.96f, 0.91f, 1f));
            var input = bg.gameObject.AddComponent<InputField>();

            var ph = CreateText(bg.transform, "Placeholder", placeholder, fontSize, new Color(0.45f, 0.42f, 0.36f, 0.75f), TextAnchor.MiddleLeft);
            Stretch(ph.rectTransform, 18, 6, -18, -6);

            var txt = CreateText(bg.transform, "Text", initialValue, fontSize, InkDark, TextAnchor.MiddleLeft);
            txt.supportRichText = false;
            Stretch(txt.rectTransform, 18, 6, -18, -6);

            input.textComponent = txt;
            input.placeholder = ph;
            input.text = initialValue;
            return input;
        }

        public static void Stretch(RectTransform rt, float left, float bottom, float right, float top)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(right, top);
        }

        private static bool HasBorder(string uiSpriteId)
        {
            var e = ArtCatalog.Instance.GetUiEntry(uiSpriteId);
            return e != null && (e.borderL > 0 || e.borderB > 0 || e.borderR > 0 || e.borderT > 0);
        }
    }
}
