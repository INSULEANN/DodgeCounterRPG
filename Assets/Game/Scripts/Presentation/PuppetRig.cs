using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>Joints of the placeholder puppet characters.</summary>
    public enum Part
    {
        Root, Body, Head, ArmR, HandR, ArmL, HandL, LegR, LegL, Cape, Weapon
    }

    /// <summary>Offset of one joint relative to its bind pose.</summary>
    public struct PartPose
    {
        public Vector2 pos;
        public float rot;
        public Vector2 scale;

        public static PartPose Identity => new PartPose { scale = Vector2.one };

        public static PartPose Lerp(PartPose a, PartPose b, float t)
        {
            return new PartPose
            {
                pos = Vector2.LerpUnclamped(a.pos, b.pos, t),
                rot = Mathf.LerpUnclamped(a.rot, b.rot, t),
                scale = Vector2.LerpUnclamped(a.scale, b.scale, t)
            };
        }
    }

    /// <summary>A full-body pose: one PartPose per joint. Built fluently: new PuppetPose().Set(Part.ArmR, rot: -120).</summary>
    public class PuppetPose
    {
        public static readonly int Count = System.Enum.GetValues(typeof(Part)).Length;
        public readonly PartPose[] parts = new PartPose[Count];

        public PuppetPose()
        {
            for (int i = 0; i < Count; i++) parts[i] = PartPose.Identity;
        }

        public PuppetPose Clone()
        {
            var p = new PuppetPose();
            System.Array.Copy(parts, p.parts, Count);
            return p;
        }

        public PuppetPose Set(Part part, float x = 0f, float y = 0f, float rot = 0f, float sx = 1f, float sy = 1f)
        {
            parts[(int)part] = new PartPose { pos = new Vector2(x, y), rot = rot, scale = new Vector2(sx, sy) };
            return this;
        }

        public PuppetPose Scale(Part part, float s) { var p = parts[(int)part]; p.scale = new Vector2(s, s); parts[(int)part] = p; return this; }

        /// <summary>Mirror left/right (swap arms and legs, negate x and rotation).</summary>
        public PuppetPose Mirrored()
        {
            var m = new PuppetPose();
            for (int i = 0; i < Count; i++)
            {
                Part src = (Part)i;
                Part dst = src switch
                {
                    Part.ArmR => Part.ArmL, Part.ArmL => Part.ArmR,
                    Part.HandR => Part.HandL, Part.HandL => Part.HandR,
                    Part.LegR => Part.LegL, Part.LegL => Part.LegR,
                    _ => src
                };
                var p = parts[i];
                p.pos.x = -p.pos.x;
                p.rot = -p.rot;
                m.parts[(int)dst] = p;
            }
            return m;
        }

        public static PuppetPose Lerp(PuppetPose a, PuppetPose b, float t, PuppetPose into = null)
        {
            into ??= new PuppetPose();
            for (int i = 0; i < Count; i++) into.parts[i] = PartPose.Lerp(a.parts[i], b.parts[i], t);
            return into;
        }
    }

    /// <summary>
    /// Hierarchy of pivot transforms (animated) with visual children (SpriteRenderers sized to the body part).
    /// </summary>
    public class PuppetRig : MonoBehaviour
    {
        private struct Bind { public Transform t; public Vector3 pos; public float rot; public Vector3 scale; }

        private readonly Bind[] binds = new Bind[PuppetPose.Count];
        private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>();
        private readonly List<Color> baseColors = new List<Color>();
        private readonly Dictionary<Part, List<int>> partRenderers = new Dictionary<Part, List<int>>();

        private Color flashColor;
        private float flashAmount;
        private readonly Dictionary<Part, (Color color, float amount)> glows = new Dictionary<Part, (Color, float)>();

        public IReadOnlyList<SpriteRenderer> Renderers => renderers;

        private TrailRenderer[] trails;
        /// <summary>Motion-trail renderers on this rig (cached on first use, after the rig is built).</summary>
        public TrailRenderer[] Trails => trails ??= GetComponentsInChildren<TrailRenderer>();

        public Transform Joint(Part p) => binds[(int)p].t;

        public void RegisterJoint(Part part, Transform t)
        {
            binds[(int)part] = new Bind
            {
                t = t, pos = t.localPosition, rot = t.localEulerAngles.z, scale = t.localScale
            };
        }

        public SpriteRenderer AddVisual(Part part, Sprite sprite, Vector2 size, Vector2 offset, Color color, int order, float rotation = 0f)
        {
            Transform parent = Joint(part);
            if (parent == null) parent = transform;
            var go = new GameObject(part + "_Visual");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = offset;
            go.transform.localRotation = Quaternion.Euler(0, 0, rotation);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.color = color;
            sr.sortingOrder = order;
            if (!partRenderers.TryGetValue(part, out var list)) partRenderers[part] = list = new List<int>();
            list.Add(renderers.Count);
            renderers.Add(sr);
            baseColors.Add(color);
            return sr;
        }

        public void ApplyPose(PuppetPose pose)
        {
            for (int i = 0; i < PuppetPose.Count; i++)
            {
                var b = binds[i];
                if (b.t == null) continue;
                var p = pose.parts[i];
                b.t.localPosition = b.pos + (Vector3)p.pos;
                b.t.localRotation = Quaternion.Euler(0, 0, b.rot + p.rot);
                b.t.localScale = new Vector3(b.scale.x * p.scale.x, b.scale.y * p.scale.y, b.scale.z);
            }
        }

        public void SetSortingOffset(int offset)
        {
            for (int i = 0; i < renderers.Count; i++) renderers[i].sortingOrder += offset;
        }

        /// <summary>Whole-body colour flash (hit flash, perfect-dodge flash).</summary>
        public void Flash(Color color, float amount)
        {
            flashColor = color;
            flashAmount = Mathf.Max(flashAmount, amount);
        }

        /// <summary>Telegraph glow on one part (e.g. the cocked fist). amount 0 clears it.</summary>
        public void SetGlow(Part part, Color color, float amount)
        {
            if (amount <= 0f) glows.Remove(part);
            else glows[part] = (color, amount);
        }

        public void ClearGlows() => glows.Clear();

        public void SetAlpha(float alpha)
        {
            for (int i = 0; i < baseColors.Count; i++)
            {
                var c = baseColors[i];
                c.a = alpha;
                baseColors[i] = c;
            }
        }

        private void LateUpdate()
        {
            for (int i = 0; i < renderers.Count; i++) renderers[i].color = baseColors[i];
            foreach (var kv in glows)
            {
                if (!partRenderers.TryGetValue(kv.Key, out var list)) continue;
                foreach (int idx in list) renderers[idx].color = Color.Lerp(baseColors[idx], kv.Value.color, kv.Value.amount);
            }
            if (flashAmount > 0.001f)
            {
                for (int i = 0; i < renderers.Count; i++)
                {
                    var c = Color.Lerp(renderers[i].color, flashColor, flashAmount);
                    c.a = baseColors[i].a;
                    renderers[i].color = c;
                }
                flashAmount = Mathf.MoveTowards(flashAmount, 0f, Time.unscaledDeltaTime * 6f);
            }
        }
    }
}
