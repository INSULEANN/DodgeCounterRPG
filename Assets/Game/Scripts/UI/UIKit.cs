using System;
using DodgeCounter.Presentation;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>Code-built uGUI helpers (no prefabs needed). Reference resolution is 1080 x 1920 portrait.</summary>
    public static class UIFactory
    {
        private static Font font;
        public static Font Font => font != null ? font : (font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        public static RectTransform Rect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = (RectTransform)go.transform;
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            return rt;
        }

        public static RectTransform Stretch(string name, Transform parent) => Rect(name, parent, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);

        public static Image Image(string name, Transform parent, Color color, bool raycast = false)
        {
            var rt = Stretch(name, parent);
            var img = rt.gameObject.AddComponent<Image>();
            img.sprite = ProceduralSprites.Square;
            img.color = color;
            img.raycastTarget = raycast;
            return img;
        }

        public static Text Text(string name, Transform parent, string text, int size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, bool outline = true)
        {
            var rt = Stretch(name, parent);
            var t = rt.gameObject.AddComponent<Text>();
            t.font = Font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = anchor;
            t.raycastTarget = false;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            t.supportRichText = true;
            if (outline)
            {
                var o = rt.gameObject.AddComponent<Outline>();
                o.effectColor = new Color(0, 0, 0, 0.85f);
                o.effectDistance = new Vector2(3, -3);
            }
            return t;
        }

        public static PressButton Button(string name, Transform parent, string label, int fontSize, Action onPress, bool fireOnDown = false)
        {
            var rt = Stretch(name, parent);
            var bg = rt.gameObject.AddComponent<Image>();
            bg.sprite = ProceduralSprites.Square;
            bg.raycastTarget = true;
            var btn = rt.gameObject.AddComponent<PressButton>();
            var border = Image("Border", rt, new Color(0.55f, 0.5f, 0.42f, 0.9f));
            border.rectTransform.offsetMin = new Vector2(0, 0);
            border.rectTransform.offsetMax = new Vector2(0, 0);
            var inner = Image("Inner", rt, new Color(0.08f, 0.08f, 0.09f, 0.95f));
            inner.rectTransform.offsetMin = new Vector2(4, 4);
            inner.rectTransform.offsetMax = new Vector2(-4, -4);
            var text = Text("Label", rt, label, fontSize, new Color(0.95f, 0.92f, 0.85f));
            btn.Setup(bg, inner, border, text, onPress, fireOnDown);
            return btn;
        }
    }

    /// <summary>
    /// Button that can fire on pointer DOWN (dodge buttons: no release latency, timing matters) or on click
    /// (menus). Also supports keyboard focus highlighting and disabled state.
    /// </summary>
    public class PressButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerEnterHandler, IPointerExitHandler, IPointerClickHandler
    {
        public Text Label { get; private set; }
        public bool Interactable { get; private set; } = true;
        public event Action Hovered;

        private Image background, inner, border;
        private Action onPress;
        private bool fireOnDown, pressed, hovered, focused;
        private float pulse;

        public static readonly Color InnerNormal = new Color(0.08f, 0.08f, 0.09f, 0.95f);
        public static readonly Color InnerHover = new Color(0.16f, 0.15f, 0.14f, 0.97f);
        public static readonly Color InnerPressed = new Color(0.35f, 0.3f, 0.2f, 1f);
        public static readonly Color BorderNormal = new Color(0.45f, 0.42f, 0.36f, 0.9f);
        public static readonly Color BorderFocus = new Color(1f, 0.85f, 0.45f, 1f);

        public void Setup(Image bg, Image innerImg, Image borderImg, Text label, Action press, bool onDown)
        {
            background = bg;
            inner = innerImg;
            border = borderImg;
            Label = label;
            onPress = press;
            fireOnDown = onDown;
            background.color = new Color(0, 0, 0, 0.001f); // raycast area only
            Refresh();
        }

        public void SetAction(Action press) => onPress = press;

        public void SetInteractable(bool value)
        {
            Interactable = value;
            Refresh();
        }

        public void SetFocused(bool value)
        {
            focused = value;
            Refresh();
        }

        /// <summary>Visual press feedback when triggered from the keyboard.</summary>
        public void Pulse() => pulse = 1f;

        public void OnPointerDown(PointerEventData e)
        {
            if (!Interactable) return;
            pressed = true;
            Refresh();
            if (fireOnDown) { pulse = 1f; onPress?.Invoke(); }
        }

        public void OnPointerUp(PointerEventData e)
        {
            pressed = false;
            Refresh();
        }

        public void OnPointerClick(PointerEventData e)
        {
            if (!Interactable || fireOnDown) return;
            onPress?.Invoke();
        }

        public void OnPointerEnter(PointerEventData e)
        {
            hovered = true;
            Hovered?.Invoke();
            Refresh();
        }

        public void OnPointerExit(PointerEventData e)
        {
            hovered = false;
            pressed = false;
            Refresh();
        }

        private void Update()
        {
            if (pulse > 0f)
            {
                pulse = Mathf.MoveTowards(pulse, 0f, Time.unscaledDeltaTime * 5f);
                Refresh();
            }
        }

        private void Refresh()
        {
            if (inner == null) return;
            Color c = pressed ? InnerPressed : (hovered || focused) ? InnerHover : InnerNormal;
            c = Color.Lerp(c, InnerPressed, pulse);
            if (!Interactable) c = new Color(0.05f, 0.05f, 0.05f, 0.9f);
            inner.color = c;
            border.color = focused && Interactable ? BorderFocus : Interactable ? BorderNormal : new Color(0.25f, 0.25f, 0.25f, 0.8f);
            if (Label != null) Label.color = Interactable ? new Color(0.95f, 0.92f, 0.85f) : new Color(0.45f, 0.45f, 0.45f);
            transform.localScale = Vector3.one * (1f - 0.04f * Mathf.Max(pulse, pressed ? 1f : 0f));
        }
    }

    /// <summary>HP / energy / stagger bar with a delayed "ghost" fill that drains after damage.</summary>
    public class UIBar : MonoBehaviour
    {
        private Image fill, ghost;
        private Text label;
        private float target, ghostValue, ghostDelay;
        private string format;
        private Color baseColor;
        private float flash;

        public static UIBar Create(string name, Transform parent, Color fillColor, Color backColor, string labelFormat, int fontSize)
        {
            var rt = UIFactory.Stretch(name, parent);
            var bar = rt.gameObject.AddComponent<UIBar>();
            UIFactory.Image("Frame", rt, new Color(0.02f, 0.02f, 0.02f, 0.9f));
            var back = UIFactory.Image("Back", rt, backColor);
            back.rectTransform.offsetMin = new Vector2(4, 4);
            back.rectTransform.offsetMax = new Vector2(-4, -4);
            bar.ghost = UIFactory.Image("Ghost", back.rectTransform, new Color(1f, 0.95f, 0.85f, 0.85f));
            bar.fill = UIFactory.Image("Fill", back.rectTransform, fillColor);
            foreach (var img in new[] { bar.ghost, bar.fill })
            {
                img.type = UnityEngine.UI.Image.Type.Filled;
                img.fillMethod = UnityEngine.UI.Image.FillMethod.Horizontal;
                img.fillOrigin = 0;
                img.fillAmount = 1f;
            }
            var shine = UIFactory.Image("Shine", back.rectTransform, new Color(1f, 1f, 1f, 0.12f));
            shine.rectTransform.anchorMin = new Vector2(0, 0.55f);
            bar.label = labelFormat != null ? UIFactory.Text("Label", rt, "", fontSize, Color.white) : null;
            bar.format = labelFormat;
            bar.baseColor = fillColor;
            bar.target = bar.ghostValue = 1f;
            return bar;
        }

        public void Set(int current, int max, bool instant = false)
        {
            float v = max > 0 ? Mathf.Clamp01((float)current / max) : 0f;
            if (v < target) { ghostDelay = 0.45f; flash = 1f; }
            target = v;
            fill.fillAmount = v;
            if (instant || v > ghostValue) ghostValue = v;
            if (label != null) label.text = string.Format(format, current, max);
        }

        public void SetColor(Color c)
        {
            baseColor = c;
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            if (ghostDelay > 0f) ghostDelay -= dt;
            else ghostValue = Mathf.MoveTowards(ghostValue, target, dt * 0.8f);
            ghost.fillAmount = ghostValue;
            flash = Mathf.MoveTowards(flash, 0f, dt * 4f);
            fill.color = Color.Lerp(baseColor, Color.white, flash * 0.7f);
        }
    }

    /// <summary>Fits a RectTransform to Screen.safeArea (notches / home indicator on iOS), within the camera viewport.</summary>
    public class SafeAreaFitter : MonoBehaviour
    {
        public Camera viewCamera;
        private Rect lastSafe;
        private Rect lastPixel;

        private void Update() => Apply();

        public void Apply()
        {
            var rt = (RectTransform)transform;
            Rect safe = Screen.safeArea;
            Rect view = viewCamera != null ? viewCamera.pixelRect : new Rect(0, 0, Screen.width, Screen.height);
            if (viewCamera != null && viewCamera.targetTexture != null) safe = view; // a screenshot, not the device screen
            if (safe == lastSafe && view == lastPixel) return;
            lastSafe = safe;
            lastPixel = view;
            if (view.width <= 0 || view.height <= 0) return;

            float xMin = Mathf.Max(safe.xMin, view.xMin), xMax = Mathf.Min(safe.xMax, view.xMax);
            float yMin = Mathf.Max(safe.yMin, view.yMin), yMax = Mathf.Min(safe.yMax, view.yMax);
            rt.anchorMin = new Vector2((xMin - view.xMin) / view.width, (yMin - view.yMin) / view.height);
            rt.anchorMax = new Vector2((xMax - view.xMin) / view.width, (yMax - view.yMin) / view.height);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
