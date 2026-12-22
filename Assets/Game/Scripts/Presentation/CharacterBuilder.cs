using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Builds the placeholder puppet characters out of procedural shapes.
    /// Enemy: front-facing (its RIGHT arm is on screen-LEFT). Player: seen from behind, in the foreground.
    /// Each puppet has named joints so attacks can be telegraphed with real body language (shoulder turns,
    /// cocked fists, crouches, lunges) instead of UI arrows.
    /// </summary>
    public static class CharacterBuilder
    {
        public const int EnemySortBase = 100;
        public const int PlayerSortBase = 300;

        public static PuppetRig BuildEnemy(Transform parent, EnemyData data)
        {
            var rig = CreateRig(parent, "EnemyPuppet");
            int o = EnemySortBase;

            Color coat = data.coatColor, skin = data.skinColor, hair = data.hairColor, pants = data.pantsColor, cape = data.capeColor, accent = data.accentColor;
            Color boots = Color.Lerp(accent, Color.black, 0.4f);

            Joint(rig, Part.Root, rig.transform, Vector2.zero);
            Joint(rig, Part.LegR, rig.Joint(Part.Root), new Vector2(-0.3f, 1.7f));
            Joint(rig, Part.LegL, rig.Joint(Part.Root), new Vector2(0.3f, 1.7f));
            Joint(rig, Part.Body, rig.Joint(Part.Root), new Vector2(0f, 1.6f));
            Joint(rig, Part.Cape, rig.Joint(Part.Body), new Vector2(0f, 1.75f));
            Joint(rig, Part.Head, rig.Joint(Part.Body), new Vector2(0f, 1.8f));
            Joint(rig, Part.ArmR, rig.Joint(Part.Body), new Vector2(-0.74f, 1.62f));
            Joint(rig, Part.HandR, rig.Joint(Part.ArmR), new Vector2(0f, -1.12f));
            Joint(rig, Part.ArmL, rig.Joint(Part.Body), new Vector2(0.74f, 1.62f));
            Joint(rig, Part.HandL, rig.Joint(Part.ArmL), new Vector2(0f, -1.12f));

            // Ground shadow
            rig.AddVisual(Part.Root, ProceduralSprites.SoftCircle, new Vector2(2.6f, 0.7f), new Vector2(0, 0.05f), new Color(0, 0, 0, 0.55f), o - 10);

            // Cape behind everything
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(1.9f, 2.6f), Vector2.zero, Color.Lerp(cape, Color.black, 0.25f), o - 5);
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(0.14f, 2.5f), new Vector2(-0.95f, 0f), cape, o - 4);
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(0.14f, 2.5f), new Vector2(0.95f, 0f), cape, o - 4);

            // Legs
            foreach (var (leg, sign) in new[] { (Part.LegR, -1f), (Part.LegL, 1f) })
            {
                rig.AddVisual(leg, ProceduralSprites.SquareTop, new Vector2(0.46f, 1.45f), Vector2.zero, pants, o);
                rig.AddVisual(leg, ProceduralSprites.SquareTop, new Vector2(0.52f, 0.32f), new Vector2(0.04f * sign, -1.38f), boots, o + 1);
            }

            // Torso
            rig.AddVisual(Part.Body, ProceduralSprites.SquareBottom, new Vector2(1.35f, 1.85f), new Vector2(0, -0.1f), coat, o + 2);
            rig.AddVisual(Part.Body, ProceduralSprites.SquareBottom, new Vector2(1.38f, 0.22f), new Vector2(0, 0.0f), accent, o + 3);        // belt
            rig.AddVisual(Part.Body, ProceduralSprites.Square, new Vector2(0.12f, 2.0f), new Vector2(0, 0.95f), accent, o + 3, 33f);        // strap
            rig.AddVisual(Part.Body, ProceduralSprites.Square, new Vector2(0.12f, 2.0f), new Vector2(0, 0.95f), accent, o + 3, -33f);       // strap
            rig.AddVisual(Part.Body, ProceduralSprites.Square, new Vector2(1.6f, 0.35f), new Vector2(0, 1.65f), Color.Lerp(cape, coat, 0.3f), o + 4); // collar/shoulders

            // Head
            rig.AddVisual(Part.Head, ProceduralSprites.SquareBottom, new Vector2(0.32f, 0.3f), new Vector2(0, -0.08f), Color.Lerp(skin, Color.black, 0.2f), o + 4);
            rig.AddVisual(Part.Head, ProceduralSprites.Circle, new Vector2(0.78f, 0.9f), new Vector2(0, 0.45f), skin, o + 5);
            rig.AddVisual(Part.Head, ProceduralSprites.Circle, new Vector2(0.82f, 0.55f), new Vector2(0, 0.78f), hair, o + 6);
            rig.AddVisual(Part.Head, ProceduralSprites.Square, new Vector2(0.12f, 0.07f), new Vector2(-0.15f, 0.47f), new Color(0.08f, 0.06f, 0.06f), o + 7); // eyes
            rig.AddVisual(Part.Head, ProceduralSprites.Square, new Vector2(0.12f, 0.07f), new Vector2(0.15f, 0.47f), new Color(0.08f, 0.06f, 0.06f), o + 7);
            rig.AddVisual(Part.Head, ProceduralSprites.Square, new Vector2(0.2f, 0.04f), new Vector2(0f, 0.22f), Color.Lerp(skin, Color.black, 0.45f), o + 7); // mouth

            // Arms (upper arm + fist)
            foreach (var (arm, hand) in new[] { (Part.ArmR, Part.HandR), (Part.ArmL, Part.HandL) })
            {
                rig.AddVisual(arm, ProceduralSprites.SquareTop, new Vector2(0.4f, 1.15f), Vector2.zero, coat, o + 8);
                rig.AddVisual(arm, ProceduralSprites.SquareTop, new Vector2(0.44f, 0.18f), new Vector2(0, -0.82f), accent, o + 9); // cuff
                rig.AddVisual(hand, ProceduralSprites.Circle, new Vector2(0.48f, 0.48f), Vector2.zero, skin, o + 10);
            }

            rig.transform.localScale = Vector3.one * data.bodyScale;
            AddTrail(rig.Joint(Part.HandR), new Color(1f, 0.9f, 0.7f, 0.5f), 0.35f);
            AddTrail(rig.Joint(Part.HandL), new Color(1f, 0.9f, 0.7f, 0.5f), 0.35f);
            return rig;
        }

        public static PuppetRig BuildPlayer(Transform parent)
        {
            var rig = CreateRig(parent, "PlayerPuppet");
            int o = PlayerSortBase;

            Color armor = new Color(0.32f, 0.38f, 0.5f);
            Color armorDark = new Color(0.2f, 0.24f, 0.33f);
            Color cape = new Color(0.14f, 0.22f, 0.42f);
            Color hair = new Color(0.9f, 0.9f, 0.93f);
            Color boots = new Color(0.18f, 0.15f, 0.13f);
            Color steel = new Color(0.78f, 0.82f, 0.88f);

            Joint(rig, Part.Root, rig.transform, Vector2.zero);
            Joint(rig, Part.LegL, rig.Joint(Part.Root), new Vector2(-0.22f, 0.95f));
            Joint(rig, Part.LegR, rig.Joint(Part.Root), new Vector2(0.22f, 0.95f));
            Joint(rig, Part.Body, rig.Joint(Part.Root), new Vector2(0f, 0.9f));
            Joint(rig, Part.ArmL, rig.Joint(Part.Body), new Vector2(-0.55f, 0.92f));
            Joint(rig, Part.HandL, rig.Joint(Part.ArmL), new Vector2(0f, -0.72f));
            Joint(rig, Part.ArmR, rig.Joint(Part.Body), new Vector2(0.55f, 0.92f));
            Joint(rig, Part.HandR, rig.Joint(Part.ArmR), new Vector2(0f, -0.72f));
            Joint(rig, Part.Weapon, rig.Joint(Part.HandR), Vector2.zero, -62f);
            Joint(rig, Part.Cape, rig.Joint(Part.Body), new Vector2(0f, 1.0f));
            Joint(rig, Part.Head, rig.Joint(Part.Body), new Vector2(0f, 1.0f));

            rig.AddVisual(Part.Root, ProceduralSprites.SoftCircle, new Vector2(2.0f, 0.55f), new Vector2(0, 0.05f), new Color(0, 0, 0, 0.6f), o - 10);

            foreach (var leg in new[] { Part.LegL, Part.LegR })
            {
                rig.AddVisual(leg, ProceduralSprites.SquareTop, new Vector2(0.36f, 0.75f), Vector2.zero, armorDark, o);
                rig.AddVisual(leg, ProceduralSprites.SquareTop, new Vector2(0.42f, 0.35f), new Vector2(0, -0.62f), boots, o + 1);
            }

            // Arms behind the torso/cape (seen from the back)
            foreach (var (arm, hand) in new[] { (Part.ArmL, Part.HandL), (Part.ArmR, Part.HandR) })
            {
                rig.AddVisual(arm, ProceduralSprites.SquareTop, new Vector2(0.3f, 0.78f), Vector2.zero, armor, o + 2);
                rig.AddVisual(hand, ProceduralSprites.Circle, new Vector2(0.3f, 0.3f), Vector2.zero, armorDark, o + 3);
            }

            // Sword (child of right hand)
            rig.AddVisual(Part.Weapon, ProceduralSprites.SquareBottom, new Vector2(0.13f, 1.9f), new Vector2(0, 0.12f), steel, o + 4);
            rig.AddVisual(Part.Weapon, ProceduralSprites.Square, new Vector2(0.42f, 0.09f), new Vector2(0, 0.12f), new Color(0.4f, 0.32f, 0.2f), o + 5);
            rig.AddVisual(Part.Weapon, ProceduralSprites.Square, new Vector2(0.09f, 0.28f), new Vector2(0, -0.02f), new Color(0.3f, 0.2f, 0.12f), o + 5);
            var tip = new GameObject("SwordTip").transform;
            tip.SetParent(rig.Joint(Part.Weapon), false);
            tip.localPosition = new Vector3(0, 2.0f, 0);
            AddTrail(tip, new Color(0.75f, 0.9f, 1f, 0.8f), 0.18f, 0.12f);

            rig.AddVisual(Part.Body, ProceduralSprites.SquareBottom, new Vector2(1.0f, 1.05f), new Vector2(0, -0.05f), armor, o + 6);
            rig.AddVisual(Part.Body, ProceduralSprites.SquareBottom, new Vector2(1.04f, 0.16f), new Vector2(0, 0.0f), new Color(0.25f, 0.18f, 0.12f), o + 7); // belt
            // Shoulder pauldrons
            rig.AddVisual(Part.Body, ProceduralSprites.Circle, new Vector2(0.5f, 0.42f), new Vector2(-0.5f, 0.9f), armorDark, o + 8);
            rig.AddVisual(Part.Body, ProceduralSprites.Circle, new Vector2(0.5f, 0.42f), new Vector2(0.5f, 0.9f), armorDark, o + 8);
            // Cape covers the back (we see the player from behind)
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(1.05f, 1.25f), new Vector2(0, -0.05f), cape, o + 9);
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(0.12f, 1.2f), new Vector2(-0.48f, -0.05f), Color.Lerp(cape, Color.black, 0.3f), o + 10);
            rig.AddVisual(Part.Cape, ProceduralSprites.SquareTop, new Vector2(0.12f, 1.2f), new Vector2(0.48f, -0.05f), Color.Lerp(cape, Color.black, 0.3f), o + 10);
            // Hair (back of head)
            rig.AddVisual(Part.Head, ProceduralSprites.Circle, new Vector2(0.86f, 0.86f), new Vector2(0, 0.32f), hair, o + 11);
            rig.AddVisual(Part.Head, ProceduralSprites.Circle, new Vector2(0.5f, 0.5f), new Vector2(-0.3f, 0.12f), Color.Lerp(hair, Color.gray, 0.2f), o + 11);
            rig.AddVisual(Part.Head, ProceduralSprites.Circle, new Vector2(0.5f, 0.5f), new Vector2(0.3f, 0.12f), Color.Lerp(hair, Color.gray, 0.2f), o + 11);

            rig.transform.localScale = Vector3.one * 1.45f;
            return rig;
        }

        private static PuppetRig CreateRig(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.AddComponent<PuppetRig>();
        }

        private static void Joint(PuppetRig rig, Part part, Transform parent, Vector2 localPos, float rot = 0f)
        {
            Transform t;
            if (part == Part.Root)
            {
                t = new GameObject("Root").transform;
                t.SetParent(parent, false);
            }
            else
            {
                t = new GameObject(part.ToString()).transform;
                t.SetParent(parent, false);
                t.localPosition = localPos;
                t.localRotation = Quaternion.Euler(0, 0, rot);
            }
            rig.RegisterJoint(part, t);
        }

        private static void AddTrail(Transform t, Color color, float width, float time = 0.1f)
        {
            var tr = t.gameObject.AddComponent<TrailRenderer>();
            tr.time = time;
            tr.minVertexDistance = 0.05f;
            tr.widthMultiplier = width;
            tr.widthCurve = AnimationCurve.Linear(0, 1, 1, 0);
            tr.material = ProceduralSprites.SpriteMaterial;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(color, 0), new GradientColorKey(color, 1) },
                new[] { new GradientAlphaKey(color.a, 0), new GradientAlphaKey(0, 1) });
            tr.colorGradient = g;
            tr.sortingOrder = 450;
            tr.emitting = false;
        }

        public static void SetTrails(PuppetRig rig, bool on)
        {
            foreach (var tr in rig.Trails) tr.emitting = on;
        }
    }
}
