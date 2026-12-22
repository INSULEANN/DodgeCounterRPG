using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Optional helper on top of the enemy's body language.
    ///  Off    - nothing; read the animation.
    ///  Subtle - a faint arrow appears late in the wind-up.
    ///  Strong - (accessibility) big arrow + label from the start, plus a closing timing ring that meets the
    ///           player's ring exactly at the impact timestamp.
    /// </summary>
    public class TelegraphIndicator : MonoBehaviour
    {
        private SpriteRenderer arrow;
        private SpriteRenderer ringOuter;
        private SpriteRenderer ringInner;
        private TextMesh label;
        private AttackSpec spec;
        private double start;
        private bool active;

        public IndicatorMode Mode = IndicatorMode.Subtle;

        public void Init()
        {
            arrow = MakeSprite("Arrow", ProceduralSprites.Triangle, 560);
            ringOuter = MakeSprite("RingOuter", ProceduralSprites.Ring, 555);
            ringInner = MakeSprite("RingInner", ProceduralSprites.Ring, 554);
            var font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var go = new GameObject("Label");
            go.transform.SetParent(transform, false);
            label = go.AddComponent<TextMesh>();
            label.font = font;
            label.fontSize = 64;
            label.characterSize = 0.05f;
            label.anchor = TextAnchor.MiddleCenter;
            label.alignment = TextAlignment.Center;
            label.fontStyle = FontStyle.Bold;
            var mr = go.GetComponent<MeshRenderer>();
            mr.sharedMaterial = font.material;
            mr.sortingOrder = 561;
            Hide();
        }

        private SpriteRenderer MakeSprite(string name, Sprite sprite, int order)
        {
            var sr = new GameObject(name).AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        public void Begin(AttackSpec attack, double startTime)
        {
            spec = attack;
            start = startTime;
            active = Mode != IndicatorMode.Off;
            if (!active) { Hide(); return; }

            float angle = 0f;
            string text = "";
            switch (attack.Required)
            {
                case DodgeDirection.Left: angle = 180f; text = "DODGE LEFT"; break;
                case DodgeDirection.Right: angle = 0f; text = "DODGE RIGHT"; break;
                case DodgeDirection.Back: angle = -90f; text = "BACKSTEP"; break;
                case DodgeDirection.None: text = "WAIT..."; break;
            }
            if (attack.Parry == DodgeDirection.Left) text += "\n<size=44>or PARRY LEFT</size>";
            if (attack.Parry == DodgeDirection.Right) text += "\n<size=44>or PARRY RIGHT</size>";
            arrow.transform.localRotation = Quaternion.Euler(0, 0, angle);
            arrow.enabled = attack.Required != DodgeDirection.None;
            label.richText = true;
            label.text = text;
        }

        /// <param name="playerAnchor">World position the timing ring centres on (player chest).</param>
        public void Tick(double combatTime, Vector3 playerAnchor)
        {
            if (!active || spec == null) return;
            float t = (float)(combatTime - start);
            float telegraph = Mathf.Max(0.05f, (float)spec.Telegraph);
            float impact = (float)spec.Impact;
            bool strong = Mode == IndicatorMode.Strong;
            Color baseColor = spec.Heavy ? new Color(1f, 0.4f, 0.3f) : new Color(1f, 0.95f, 0.8f);
            if (spec.Required == DodgeDirection.None) baseColor = new Color(0.7f, 0.85f, 1f);

            // Arrow sits between the two fighters.
            Vector3 arrowPos = playerAnchor + new Vector3(0f, 2.3f, 0f);
            if (spec.Required == DodgeDirection.Left) arrowPos.x -= 1.1f;
            if (spec.Required == DodgeDirection.Right) arrowPos.x += 1.1f;
            arrow.transform.position = arrowPos;
            label.transform.position = playerAnchor + new Vector3(0f, 3.1f, 0f);

            float alpha;
            if (strong) alpha = Mathf.Clamp01(t / 0.15f);
            else alpha = Mathf.Clamp01((t - telegraph * 0.55f) / (telegraph * 0.3f)) * 0.45f;
            float pulse = 1f + 0.08f * Mathf.Sin(t * 20f);
            float size = (strong ? 0.9f : 0.55f) * pulse;
            arrow.transform.localScale = new Vector3(size, size, 1f);
            arrow.color = WithAlpha(baseColor, alpha);
            label.color = WithAlpha(baseColor, strong ? alpha : 0f);

            // Timing ring (Strong only): closes from 3x to 1x exactly at impact.
            if (strong)
            {
                float k = Mathf.Clamp01(t / Mathf.Max(0.05f, impact));
                float outer = Mathf.Lerp(3.6f, 1.2f, k);
                ringOuter.transform.position = playerAnchor;
                ringInner.transform.position = playerAnchor;
                ringOuter.transform.localScale = new Vector3(outer, outer, 1f);
                ringInner.transform.localScale = new Vector3(1.2f, 1.2f, 1f);
                bool inWindow = Mathf.Abs(t - impact) < 0.12f;
                ringOuter.color = WithAlpha(inWindow ? new Color(0.5f, 1f, 1f) : baseColor, 0.85f * alpha);
                ringInner.color = WithAlpha(Color.white, 0.35f * alpha);
            }
            else
            {
                ringOuter.color = Color.clear;
                ringInner.color = Color.clear;
            }
        }

        public void Hide()
        {
            active = false;
            if (arrow != null) arrow.color = Color.clear;
            if (ringOuter != null) ringOuter.color = Color.clear;
            if (ringInner != null) ringInner.color = Color.clear;
            if (label != null) label.color = Color.clear;
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
