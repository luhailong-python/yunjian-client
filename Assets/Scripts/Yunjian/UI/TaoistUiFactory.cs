using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Yunjian.Core;

namespace Yunjian.UI
{
    /// <summary>
    /// 道家 Q 版 UI 控件工厂（支持「新春迎财」与「经典道家」双主题实时无刷新切换，
    /// 全量接入 13 张春节主题 UI 精灵及主/次按钮按下态 SpriteSwap）。
    /// </summary>
    public static class TaoistUiFactory
    {
        public static readonly Color InkDark = new Color(0.18f, 0.16f, 0.13f, 1f);
        public static readonly Color JadeAccent = new Color(0.16f, 0.44f, 0.39f, 1f);
        public static readonly Color GoldHighlight = new Color(0.76f, 0.58f, 0.22f, 1f);
        public static readonly Color PaperFallback = new Color(0.95f, 0.92f, 0.85f, 0.96f);

        public static bool SpringFestivalTheme { get; private set; } = true;
        public static event Action OnThemeChanged;

        private sealed class ThemeImageBinding
        {
            public Image Image;
            public Button Button;
            public string ClassicSpriteId;
            public string SpringSpriteId;
            public string ClassicPressedId;
            public string SpringPressedId;
            public Color FallbackColor;
        }

        private static readonly List<ThemeImageBinding> Bindings = new List<ThemeImageBinding>();

        public static void SetSpringFestivalTheme(bool enabled)
        {
            if (SpringFestivalTheme == enabled) return;
            SpringFestivalTheme = enabled;
            for (int i = Bindings.Count - 1; i >= 0; i--)
            {
                var b = Bindings[i];
                if (b.Image == null)
                {
                    Bindings.RemoveAt(i);
                    continue;
                }
                ApplyBinding(b);
            }
            OnThemeChanged?.Invoke();
        }

        public static string ResolveThemeSpriteId(string classicId)
        {
            if (!SpringFestivalTheme || string.IsNullOrEmpty(classicId)) return classicId;
            switch (classicId)
            {
                case "city-day": return "spring_login_bg";
                case "world_map_bg": return "spring_world_map_bg";
                case "panel_main": return "spring_panel_main";
                case "button_primary": return "spring_btn_primary_normal";
                case "button_secondary": return "spring_btn_secondary_normal";
                case "avatar_frame_visitor":
                case "avatar_frame_owner":
                case "avatar_frame_commander":
                    return "spring_avatar_frame";
                case "defense_result_victory": return "spring_defense_victory_banner";
                default: return classicId;
            }
        }

        public static Image CreatePanel(Transform parent, string name, string uiSpriteId, Color fallbackColor)
        {
            string springMapped = MapDefaultSpringId(uiSpriteId);
            return CreateThemedPanel(parent, name, uiSpriteId, springMapped, fallbackColor);
        }

        public static Image CreateThemedPanel(Transform parent, string name, string classicSpriteId, string springSpriteId, Color fallbackColor)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();

            var binding = new ThemeImageBinding
            {
                Image = img,
                ClassicSpriteId = classicSpriteId,
                SpringSpriteId = string.IsNullOrEmpty(springSpriteId) ? classicSpriteId : springSpriteId,
                FallbackColor = fallbackColor
            };
            ApplyBinding(binding);
            if (binding.ClassicSpriteId != binding.SpringSpriteId)
                Bindings.Add(binding);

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
            string springId = MapDefaultSpringId(spriteId);
            string springPressed = MapSpringPressedId(spriteId);
            string classicPressed = spriteId == "button_primary" ? "button_primary_pressed" : "";

            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            if (onClick != null) btn.onClick.AddListener(onClick);

            var binding = new ThemeImageBinding
            {
                Image = img,
                Button = btn,
                ClassicSpriteId = spriteId,
                SpringSpriteId = springId,
                ClassicPressedId = classicPressed,
                SpringPressedId = springPressed,
                FallbackColor = JadeAccent
            };
            ApplyBinding(binding);
            if (binding.ClassicSpriteId != binding.SpringSpriteId || !string.IsNullOrEmpty(binding.SpringPressedId))
                Bindings.Add(binding);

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

        private static string MapDefaultSpringId(string classicId)
        {
            switch (classicId)
            {
                case "city-day": return "spring_login_bg";
                case "world_map_bg": return "spring_world_map_bg";
                case "panel_main": return "spring_panel_main";
                case "button_primary": return "spring_btn_primary_normal";
                case "button_secondary": return "spring_btn_secondary_normal";
                case "avatar_frame_visitor":
                case "avatar_frame_owner":
                case "avatar_frame_commander":
                    return "spring_avatar_frame";
                case "defense_result_victory": return "spring_defense_victory_banner";
                default: return classicId;
            }
        }

        private static string MapSpringPressedId(string classicId)
        {
            if (classicId == "button_primary") return "spring_btn_primary_pressed";
            if (classicId == "button_secondary") return "spring_btn_secondary_pressed";
            return "";
        }

        private static void ApplyBinding(ThemeImageBinding b)
        {
            if (b.Image == null) return;
            string targetId = SpringFestivalTheme ? b.SpringSpriteId : b.ClassicSpriteId;
            var sp = ArtCatalog.Instance.LoadUiSprite(targetId);
            if (sp == null && targetId != b.ClassicSpriteId)
            {
                targetId = b.ClassicSpriteId;
                sp = ArtCatalog.Instance.LoadUiSprite(targetId);
            }
            if (sp != null)
            {
                b.Image.sprite = sp;
                b.Image.type = HasBorder(targetId) ? Image.Type.Sliced : Image.Type.Simple;
                b.Image.color = Color.white;
            }
            else
            {
                b.Image.color = b.FallbackColor;
            }

            if (b.Button != null)
            {
                string pressedId = SpringFestivalTheme ? b.SpringPressedId : b.ClassicPressedId;
                var pressedSp = string.IsNullOrEmpty(pressedId) ? null : ArtCatalog.Instance.LoadUiSprite(pressedId);
                if (pressedSp != null)
                {
                    b.Button.transition = Selectable.Transition.SpriteSwap;
                    var ss = b.Button.spriteState;
                    ss.pressedSprite = pressedSp;
                    ss.highlightedSprite = sp;
                    ss.selectedSprite = sp;
                    b.Button.spriteState = ss;
                }
                else
                {
                    b.Button.transition = Selectable.Transition.ColorTint;
                }
            }
        }

        private static bool HasBorder(string uiSpriteId)
        {
            var e = ArtCatalog.Instance.GetUiEntry(uiSpriteId);
            return e != null && (e.borderL > 0 || e.borderB > 0 || e.borderR > 0 || e.borderT > 0);
        }
    }
}
