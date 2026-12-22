using System;
using System.Collections.Generic;
using DodgeCounter.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Pixel-style building blocks for the RPG screens, on top of UIFactory. Pages are laid out in a 1080-wide space
    /// measured from the top left, y pointing down, like the mockups.
    /// </summary>
    public static class PixelUI
    {
        public static readonly Color Page = new Color32(12, 11, 10, 255);
        public static readonly Color PanelFill = new Color32(24, 20, 15, 245);
        public static readonly Color PanelBorder = new Color32(62, 52, 38, 255);
        public static readonly Color CardFill = new Color32(33, 28, 21, 255);
        public static readonly Color Track = new Color32(56, 49, 40, 255);
        public static readonly Color Gold = new Color32(243, 178, 74, 255);
        public static readonly Color GoldFill = new Color32(74, 52, 20, 255);
        public static readonly Color Ink = new Color32(246, 241, 230, 255);
        public static readonly Color Muted = new Color32(172, 163, 146, 255);
        public static readonly Color Green = new Color32(88, 190, 96, 255);
        public static readonly Color Blue = new Color32(98, 176, 214, 255);
        public static readonly Color Orange = new Color32(240, 146, 24, 255);
        public static readonly Color Red = new Color32(214, 74, 62, 255);

        /// <summary>UI units per art pixel in panel corners.</summary>
        private const float PanelPixel = 4f;
        private static Sprite panelFill, panelBorder;

        // ---------------- Sprites ----------------

        public static Sprite MakeSprite(Color32[] pixels, int w, int h, Vector4 border, float pixelsPerUnit)
        {
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply();
            return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0, SpriteMeshType.FullRect, border);
        }

        /// <summary>Imported art from Resources/Art, or null.</summary>
        public static Sprite Art(string name) => Resources.Load<Sprite>("Art/" + name);

        private static Sprite PanelSprite(bool ring)
        {
            const int size = 14, corner = 5;
            int[] inset = { 4, 2, 1, 1, 0 };
            bool Inside(int x, int y)
            {
                if (x < 0 || y < 0 || x >= size || y >= size) return false;
                int row = Mathf.Min(y, size - 1 - y), col = Mathf.Min(x, size - 1 - x);
                return row >= corner || col >= inset[row];
            }
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    bool on = Inside(x, y);
                    if (on && ring) on = !(Inside(x - 1, y) && Inside(x + 1, y) && Inside(x, y - 1) && Inside(x, y + 1));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(on ? 255 : 0));
                }
            return MakeSprite(px, size, size, Vector4.one * corner, 100f / PanelPixel);
        }

        // ---------------- Layout ----------------

        /// <summary>A rect at (x, y) from the parent's top left.</summary>
        public static RectTransform Box(string name, Transform parent, float x, float y, float w, float h)
        {
            var rt = UIFactory.Rect(name, parent, new Vector2(0, 1), new Vector2(0, 1), Vector2.zero, Vector2.zero);
            rt.offsetMin = new Vector2(x, -y - h);
            rt.offsetMax = new Vector2(x + w, -y);
            return rt;
        }

        /// <summary>Moves a Box down to y without touching its x, width or height.</summary>
        public static void SetTop(RectTransform box, float y)
        {
            float height = box.offsetMax.y - box.offsetMin.y;
            box.offsetMax = new Vector2(box.offsetMax.x, -y);
            box.offsetMin = new Vector2(box.offsetMin.x, -y - height);
        }

        /// <summary>Stepped fade from clear to the page colour, for the bottom edge of background art.</summary>
        public static void FadeToPage(Transform parent, float top, float bottom)
        {
            const int steps = 12;
            float h = (bottom - top) / steps;
            for (int i = 0; i < steps; i++)
            {
                var c = Page;
                c.a = (i + 1f) / steps;
                UIFactory.Image("Step", Box("Fade" + i, parent, 0, top + i * h, 1080, h), c);
            }
        }

        public static RectTransform Panel(string name, Transform parent, float x, float y, float w, float h, Color fill, Color border)
        {
            var rt = Box(name, parent, x, y, w, h);
            if (panelFill == null) panelFill = PanelSprite(false);
            if (panelBorder == null) panelBorder = PanelSprite(true);
            Sliced("Fill", rt, panelFill, fill);
            Sliced("Border", rt, panelBorder, border);
            return rt;
        }

        private static void Sliced(string name, Transform parent, Sprite sprite, Color color)
        {
            var img = UIFactory.Image(name, parent, color);
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
        }

        public static void Recolor(RectTransform panel, Color fill, Color border)
        {
            panel.Find("Fill").GetComponent<Image>().color = fill;
            panel.Find("Border").GetComponent<Image>().color = border;
        }

        public static Text Label(string name, Transform parent, float x, float y, float w, float h, string text, int size, Color color,
            TextAnchor anchor = TextAnchor.MiddleLeft, bool outline = false)
        {
            var t = UIFactory.Text(name, Box(name, parent, x, y, w, h), text, size, color, anchor, outline);
            return t;
        }

        public static Image Picture(string name, Transform parent, float x, float y, float w, float h, Sprite sprite)
        {
            var img = UIFactory.Image(name, Box(name, parent, x, y, w, h), Color.white);
            img.sprite = sprite;
            img.preserveAspect = true;
            return img;
        }

        /// <summary>Resources/Art/icon_{name} when it exists, otherwise the icon drawn in PixelIcons.</summary>
        public static Image Icon(string name, Transform parent, float x, float y, float size)
        {
            var art = Art("icon_" + name);
            return Picture("Icon_" + name, parent, x, y, size, size, art != null ? art : PixelIcons.Get(name));
        }

        /// <summary>Vertical scroll area filling the parent. Returns the content, anchored to the top.</summary>
        public static RectTransform Scroll(string name, Transform parent, out RectTransform viewport)
        {
            viewport = UIFactory.Stretch(name, parent);
            viewport.gameObject.AddComponent<RectMask2D>();
            var hit = viewport.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.004f); // drag area only
            var content = UIFactory.Rect("Content", viewport, new Vector2(0, 1), new Vector2(1, 1), Vector2.zero, Vector2.zero);
            content.pivot = new Vector2(0.5f, 1f);
            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = content;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;
            scroll.scrollSensitivity = 60f;
            return content;
        }

        /// <summary>Icon, big value and unit in a 486 x 148 card; two fit side by side in a section.</summary>
        public static void StatCard(Transform parent, float x, float y, string icon, string value, string unit)
        {
            var card = Panel("Stat", parent, x, y, 486, 148, CardFill, PanelBorder);
            Icon(icon, card, 28, 38, 72);
            QuestScreen.FitOneLine(Label("Value", card, 124, 20, 345, 64, value, 46, Ink));
            Label("Unit", card, 124, 88, 345, 40, unit, 27, Muted);
        }

        /// <summary>Hidden 960-wide box in the middle of a dimmed screen. Activate the returned root to show it.</summary>
        public static RectTransform Dialog(string name, Transform parent, float height, out RectTransform panel)
        {
            var root = UIFactory.Stretch(name, parent);
            UIFactory.Image("Dim", root, new Color(0, 0, 0, 0.78f), raycast: true);
            var holder = UIFactory.Rect("Holder", root, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-480, -height / 2), new Vector2(480, height / 2));
            panel = Panel("Panel", holder, 0, 0, 960, height, PanelFill, Gold);
            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>Turns a panel into a one-line text field.</summary>
        public static InputField Field(RectTransform box, string placeholder, int limit)
        {
            var hit = box.gameObject.AddComponent<Image>();
            hit.color = new Color(0, 0, 0, 0.004f);
            float w = box.rect.width - 72, h = box.rect.height;
            var text = Label("Text", box, 36, 0, w, h, "", 48, Ink);
            text.supportRichText = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            var field = box.gameObject.AddComponent<InputField>();
            field.targetGraphic = hit;
            field.transition = Selectable.Transition.None;
            field.textComponent = text;
            field.placeholder = Label("Placeholder", box, 36, 0, w, h, placeholder, 44, Muted);
            field.lineType = InputField.LineType.SingleLine;
            field.characterLimit = limit;
            field.customCaretColor = true;
            field.caretColor = Gold;
            field.caretWidth = 4;
            return field;
        }

        public static PixelButton Button(RectTransform panel, Action onClick)
        {
            var hit = panel.gameObject.AddComponent<Image>();
            hit.sprite = ProceduralSprites.Square;
            hit.color = new Color(0, 0, 0, 0.004f); // raycast area only
            var b = panel.gameObject.AddComponent<PixelButton>();
            b.Clicked = onClick;
            // Scale around the centre when pressed.
            Vector2 min = panel.offsetMin, max = panel.offsetMax;
            panel.pivot = new Vector2(0.5f, 0.5f);
            panel.offsetMin = min;
            panel.offsetMax = max;
            return b;
        }
    }

    /// <summary>Click target that shrinks slightly while pressed. Drags pass through to a ScrollRect behind it.</summary>
    public class PixelButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Action Clicked;

        public void Click() => Clicked?.Invoke();
        public void OnPointerDown(PointerEventData e) => transform.localScale = Vector3.one * 0.96f;
        public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one;
        public void OnPointerExit(PointerEventData e) => transform.localScale = Vector3.one;
        public void OnPointerClick(PointerEventData e) => Click();
        private void OnDisable() => transform.localScale = Vector3.one;
    }

    /// <summary>Flat progress bar.</summary>
    public class PixelBar : MonoBehaviour
    {
        private RectTransform fill;

        public static PixelBar Create(string name, Transform parent, float x, float y, float w, float h, Color color)
        {
            var rt = PixelUI.Box(name, parent, x, y, w, h);
            UIFactory.Image("Back", rt, PixelUI.Track);
            var bar = rt.gameObject.AddComponent<PixelBar>();
            var img = UIFactory.Image("Fill", rt, color);
            var shine = UIFactory.Image("Shine", img.transform, new Color(1f, 1f, 1f, 0.22f));
            shine.rectTransform.anchorMin = new Vector2(0, 0.6f);
            bar.fill = img.rectTransform;
            bar.Set(0f);
            return bar;
        }

        public float Value { get; private set; }

        public void Set(float value)
        {
            Value = Mathf.Clamp01(value);
            fill.anchorMax = new Vector2(Value, 1f);
        }
    }

    /// <summary>
    /// Headline text in a 5x7 pixel font (A-Z, 0-9 and a little punctuation). Player names and body text use
    /// UIFactory.Text, which also covers Thai.
    /// </summary>
    public class PixelText : MonoBehaviour
    {
        private const int GlyphW = 5, GlyphH = 7;

        // Seven rows per glyph, top first, five bits per row.
        private static readonly Dictionary<char, byte[]> Glyphs = new Dictionary<char, byte[]>
        {
            { 'A', new byte[] { 0x0E, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 } }, { 'B', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x11, 0x11, 0x1E } },
            { 'C', new byte[] { 0x0E, 0x11, 0x10, 0x10, 0x10, 0x11, 0x0E } }, { 'D', new byte[] { 0x1E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x1E } },
            { 'E', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x1F } }, { 'F', new byte[] { 0x1F, 0x10, 0x10, 0x1E, 0x10, 0x10, 0x10 } },
            { 'G', new byte[] { 0x0E, 0x11, 0x10, 0x17, 0x11, 0x11, 0x0F } }, { 'H', new byte[] { 0x11, 0x11, 0x11, 0x1F, 0x11, 0x11, 0x11 } },
            { 'I', new byte[] { 0x0E, 0x04, 0x04, 0x04, 0x04, 0x04, 0x0E } }, { 'J', new byte[] { 0x07, 0x02, 0x02, 0x02, 0x02, 0x12, 0x0C } },
            { 'K', new byte[] { 0x11, 0x12, 0x14, 0x18, 0x14, 0x12, 0x11 } }, { 'L', new byte[] { 0x10, 0x10, 0x10, 0x10, 0x10, 0x10, 0x1F } },
            { 'M', new byte[] { 0x11, 0x1B, 0x15, 0x15, 0x11, 0x11, 0x11 } }, { 'N', new byte[] { 0x11, 0x11, 0x19, 0x15, 0x13, 0x11, 0x11 } },
            { 'O', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } }, { 'P', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x10, 0x10, 0x10 } },
            { 'Q', new byte[] { 0x0E, 0x11, 0x11, 0x11, 0x15, 0x12, 0x0D } }, { 'R', new byte[] { 0x1E, 0x11, 0x11, 0x1E, 0x14, 0x12, 0x11 } },
            { 'S', new byte[] { 0x0F, 0x10, 0x10, 0x0E, 0x01, 0x01, 0x1E } }, { 'T', new byte[] { 0x1F, 0x04, 0x04, 0x04, 0x04, 0x04, 0x04 } },
            { 'U', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x11, 0x0E } }, { 'V', new byte[] { 0x11, 0x11, 0x11, 0x11, 0x11, 0x0A, 0x04 } },
            { 'W', new byte[] { 0x11, 0x11, 0x11, 0x15, 0x15, 0x1B, 0x11 } }, { 'X', new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x0A, 0x11, 0x11 } },
            { 'Y', new byte[] { 0x11, 0x11, 0x0A, 0x04, 0x04, 0x04, 0x04 } }, { 'Z', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x10, 0x1F } },
            { '0', new byte[] { 0x0E, 0x11, 0x13, 0x15, 0x19, 0x11, 0x0E } }, { '1', new byte[] { 0x04, 0x0C, 0x04, 0x04, 0x04, 0x04, 0x0E } },
            { '2', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0x08, 0x1F } }, { '3', new byte[] { 0x1F, 0x02, 0x04, 0x02, 0x01, 0x11, 0x0E } },
            { '4', new byte[] { 0x02, 0x06, 0x0A, 0x12, 0x1F, 0x02, 0x02 } }, { '5', new byte[] { 0x1F, 0x10, 0x1E, 0x01, 0x01, 0x11, 0x0E } },
            { '6', new byte[] { 0x06, 0x08, 0x10, 0x1E, 0x11, 0x11, 0x0E } }, { '7', new byte[] { 0x1F, 0x01, 0x02, 0x04, 0x08, 0x08, 0x08 } },
            { '8', new byte[] { 0x0E, 0x11, 0x11, 0x0E, 0x11, 0x11, 0x0E } }, { '9', new byte[] { 0x0E, 0x11, 0x11, 0x0F, 0x01, 0x02, 0x0C } },
            { '.', new byte[] { 0, 0, 0, 0, 0, 0x0C, 0x0C } }, { '-', new byte[] { 0, 0, 0, 0x1F, 0, 0, 0 } },
            { '!', new byte[] { 0x04, 0x04, 0x04, 0x04, 0x04, 0, 0x04 } }, { '/', new byte[] { 0x01, 0x01, 0x02, 0x04, 0x08, 0x10, 0x10 } },
            { '?', new byte[] { 0x0E, 0x11, 0x01, 0x02, 0x04, 0, 0x04 } }, { ':', new byte[] { 0, 0x0C, 0x0C, 0, 0x0C, 0x0C, 0 } }, { '+', new byte[] { 0, 0x04, 0x04, 0x1F, 0x04, 0x04, 0 } },
        };

        private static readonly Dictionary<string, Sprite> Cache = new Dictionary<string, Sprite>();

        private Image image;
        private float scale;
        public string Text { get; private set; }

        /// <param name="scale">UI units per font pixel. A letter is 5 wide, 7 high, plus one pixel of spacing.</param>
        public static PixelText Create(string name, Transform parent, float x, float y, float w, float h, string text, float scale, Color color,
            float align = 0.5f)
        {
            var box = PixelUI.Box(name, parent, x, y, w, h);
            var t = box.gameObject.AddComponent<PixelText>();
            t.scale = scale;
            t.image = UIFactory.Image("Glyphs", box, color);
            var rt = t.image.rectTransform;
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(align, 0.5f);
            var shadow = t.image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.8f);
            shadow.effectDistance = new Vector2(scale, -scale);
            t.SetText(text);
            return t;
        }

        public void SetText(string text)
        {
            if (Text == text) return;
            Text = text;
            image.enabled = !string.IsNullOrEmpty(text);
            if (!image.enabled) return;
            image.sprite = Render(text.ToUpperInvariant());
            image.rectTransform.sizeDelta = image.sprite.rect.size * scale;
            image.rectTransform.anchoredPosition = Vector2.zero;
        }

        public void SetColor(Color c) => image.color = c;

        private static Sprite Render(string text)
        {
            if (Cache.TryGetValue(text, out var cached) && cached != null) return cached;
            int w = text.Length * (GlyphW + 1) - 1;
            var px = new Color32[w * GlyphH];
            for (int i = 0; i < text.Length; i++)
            {
                if (!Glyphs.TryGetValue(text[i], out var rows)) continue; // unknown characters stay blank
                for (int y = 0; y < GlyphH; y++)
                    for (int x = 0; x < GlyphW; x++)
                        if ((rows[y] >> (GlyphW - 1 - x) & 1) != 0)
                            px[(GlyphH - 1 - y) * w + i * (GlyphW + 1) + x] = new Color32(255, 255, 255, 255);
            }
            return Cache[text] = PixelUI.MakeSprite(px, w, GlyphH, Vector4.zero, 100f);
        }
    }
}
