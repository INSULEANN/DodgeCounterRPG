using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Presentation
{
    /// <summary>
    /// Key poses for every attack's wind-up (telegraph) and strike. Enemy is front-facing, so ArmR (the enemy's
    /// right arm) is on screen-LEFT. Rotation: degrees counter-clockwise; an arm at 0 hangs straight down.
    ///
    /// Readability rules the poses follow:
    ///  - Punches: the striking fist is pulled up and out on its own side, the body shifts weight to that side.
    ///    Player rule: "slip toward the cocked fist".
    ///  - Big/low/grab attacks: whole-body changes (arms high, crouch, arms wide). Player rule: "step back".
    ///  - Feint: leans BACK and tilts the head instead of loading weight forward.
    /// </summary>
    public static class EnemyPoses
    {
        public static PuppetPose Idle()
        {
            return new PuppetPose()
                .Set(Part.ArmR, rot: 32f).Set(Part.ArmL, rot: -32f)
                .Set(Part.HandR, sx: 1.1f, sy: 1.1f).Set(Part.HandL, sx: 1.1f, sy: 1.1f);
        }

        public static PuppetPose Recovery()
        {
            return new PuppetPose()
                .Set(Part.Root, y: -0.08f)
                .Set(Part.Body, rot: 3f, sy: 0.97f)
                .Set(Part.Head, y: -0.05f, rot: -4f)
                .Set(Part.ArmR, rot: 12f).Set(Part.ArmL, rot: -10f);
        }

        public static PuppetPose Hurt(float side)
        {
            return new PuppetPose()
                .Set(Part.Root, y: 0.05f, sx: 0.96f, sy: 0.96f)
                .Set(Part.Body, rot: 9f * side, sy: 0.96f)
                .Set(Part.Head, rot: 18f * side, y: -0.04f)
                .Set(Part.ArmR, rot: -25f).Set(Part.ArmL, rot: 25f)
                .Set(Part.Cape, rot: -6f * side);
        }

        public static PuppetPose Broken()
        {
            return new PuppetPose()
                .Set(Part.Root, y: -0.45f)
                .Set(Part.Body, rot: 14f, sy: 0.9f)
                .Set(Part.Head, rot: 28f, y: -0.08f)
                .Set(Part.ArmR, rot: 4f).Set(Part.ArmL, rot: -3f)
                .Set(Part.LegR, rot: -12f).Set(Part.LegL, rot: 14f);
        }

        public static PuppetPose Dead()
        {
            return new PuppetPose()
                .Set(Part.Root, x: 0.8f, y: -0.3f, rot: -82f)
                .Set(Part.Head, rot: 20f)
                .Set(Part.ArmR, rot: 40f).Set(Part.ArmL, rot: 60f);
        }

        public static PuppetPose Windup(AttackType type)
        {
            switch (type)
            {
                case AttackType.RightPunch: return RightWindup(1f);
                case AttackType.LeftPunch: return RightWindup(1f).Mirrored();
                case AttackType.QuickJabRight: return RightWindup(0.6f);
                case AttackType.QuickJabLeft: return RightWindup(0.6f).Mirrored();
                case AttackType.HeavyPunch: return RightWindup(1.35f);
                case AttackType.DelayedPunch: return RightWindup(1.2f).Mirrored();
                case AttackType.SwitchRight: return RightWindup(1.1f);
                case AttackType.SwitchLeft: return RightWindup(1.1f).Mirrored();
                case AttackType.VenomJab: return RightWindup(0.75f);
                case AttackType.LeapSlam:
                    return new PuppetPose()
                        .Set(Part.Root, y: 0.85f, sx: 0.94f, sy: 0.94f)
                        .Set(Part.Body, sy: 1.04f)
                        .Set(Part.Head, y: 0.02f)
                        .Set(Part.ArmR, rot: -155f).Set(Part.ArmL, rot: 155f)
                        .Set(Part.HandR, sx: 1.25f, sy: 1.25f).Set(Part.HandL, sx: 1.25f, sy: 1.25f)
                        .Set(Part.LegR, rot: -32f, sy: 0.75f).Set(Part.LegL, rot: 32f, sy: 0.75f)
                        .Set(Part.Cape, sy: 1.25f);
                case AttackType.HeldOverhead:
                case AttackType.Overhead:
                    return new PuppetPose()
                        .Set(Part.Root, y: 0.28f, sy: 1.04f)
                        .Set(Part.Body, sy: 1.06f)
                        .Set(Part.Head, y: 0.06f, rot: 0f)
                        .Set(Part.ArmR, rot: -168f).Set(Part.ArmL, rot: 168f)
                        .Set(Part.HandR, sx: 1.15f, sy: 1.15f).Set(Part.HandL, sx: 1.15f, sy: 1.15f)
                        .Set(Part.Cape, sy: 1.05f);
                case AttackType.LowSweep:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.6f, x: 0.15f)
                        .Set(Part.Body, rot: 10f, sy: 0.92f)
                        .Set(Part.Head, y: -0.05f, rot: 6f)
                        .Set(Part.ArmR, rot: -70f).Set(Part.ArmL, rot: 75f)
                        .Set(Part.LegR, rot: -58f, sy: 1.1f).Set(Part.LegL, rot: 12f, sy: 0.85f);
                case AttackType.Grab:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.05f, sx: 1.05f, sy: 1.05f)
                        .Set(Part.Body, sy: 0.98f)
                        .Set(Part.Head, y: -0.08f)
                        .Set(Part.ArmR, rot: -92f, sy: 1.05f).Set(Part.ArmL, rot: 92f, sy: 1.05f)
                        .Set(Part.HandR, sx: 1.25f, sy: 1.25f).Set(Part.HandL, sx: 1.25f, sy: 1.25f);
                case AttackType.Feint:
                    return new PuppetPose()
                        .Set(Part.Root, y: 0.12f, sx: 0.95f, sy: 0.95f)          // leaning AWAY
                        .Set(Part.Body, rot: -7f, sy: 1.03f)
                        .Set(Part.Head, rot: -14f, x: 0.05f)                     // smug head tilt
                        .Set(Part.ArmR, rot: -105f).Set(Part.ArmL, rot: -150f)   // off hand beckons
                        .Set(Part.HandR, sx: 0.9f, sy: 0.9f);
            }
            return Idle();
        }

        /// <summary>First half of a switch punch: the wind-up of the OTHER fist.</summary>
        public static PuppetPose FakeWindup(AttackType type) =>
            type == AttackType.SwitchLeft ? RightWindup(0.95f) : RightWindup(0.95f).Mirrored();

        /// <summary>Boss phase change: arms thrown wide, chest out.</summary>
        public static PuppetPose Roar()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 0.12f, sx: 1.1f, sy: 1.1f)
                .Set(Part.Body, sy: 1.08f)
                .Set(Part.Head, y: 0.08f, rot: -6f)
                .Set(Part.ArmR, rot: -118f).Set(Part.ArmL, rot: 118f)
                .Set(Part.HandR, sx: 1.3f, sy: 1.3f).Set(Part.HandL, sx: 1.3f, sy: 1.3f)
                .Set(Part.LegR, rot: -14f).Set(Part.LegL, rot: 14f)
                .Set(Part.Cape, sy: 1.3f);
        }

        /// <summary>PuppetPose reached exactly at the impact timestamp.</summary>
        public static PuppetPose Strike(AttackType type)
        {
            switch (type)
            {
                case AttackType.RightPunch: return RightStrike(1f);
                case AttackType.LeftPunch: return RightStrike(1f).Mirrored();
                case AttackType.QuickJabRight: return RightStrike(0.75f);
                case AttackType.QuickJabLeft: return RightStrike(0.75f).Mirrored();
                case AttackType.HeavyPunch: return RightStrike(1.3f);
                case AttackType.DelayedPunch: return RightStrike(1.1f).Mirrored();
                case AttackType.SwitchRight: return RightStrike(1.1f);
                case AttackType.SwitchLeft: return RightStrike(1.1f).Mirrored();
                case AttackType.VenomJab: return RightStrike(0.85f);
                case AttackType.LeapSlam:
                case AttackType.HeldOverhead:
                case AttackType.Overhead:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.55f, sx: 1.16f, sy: 1.16f)
                        .Set(Part.Body, sy: 0.9f)
                        .Set(Part.Head, y: -0.1f)
                        .Set(Part.ArmR, rot: 28f, sy: 0.78f).Set(Part.ArmL, rot: -28f, sy: 0.78f)
                        .Set(Part.HandR, sx: 2.1f, sy: 2.1f).Set(Part.HandL, sx: 2.1f, sy: 2.1f);
                case AttackType.LowSweep:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.65f, x: -0.1f, sx: 1.08f, sy: 1.08f)
                        .Set(Part.Body, rot: -14f, sy: 0.9f)
                        .Set(Part.Head, rot: -8f)
                        .Set(Part.ArmR, rot: -100f).Set(Part.ArmL, rot: 40f)
                        .Set(Part.LegR, rot: 68f, sy: 1.25f).Set(Part.LegL, rot: 10f, sy: 0.85f);
                case AttackType.Grab:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.4f, sx: 1.2f, sy: 1.2f)
                        .Set(Part.Head, y: -0.1f)
                        .Set(Part.ArmR, rot: 48f, sy: 0.8f).Set(Part.ArmL, rot: -48f, sy: 0.8f)
                        .Set(Part.HandR, sx: 1.9f, sy: 1.9f).Set(Part.HandL, sx: 1.9f, sy: 1.9f);
                case AttackType.Feint:
                    // A half-hearted shoulder twitch that stops well short.
                    return new PuppetPose()
                        .Set(Part.Root, y: 0.05f, x: 0.05f)
                        .Set(Part.Body, rot: -3f)
                        .Set(Part.Head, rot: 10f)
                        .Set(Part.ArmR, rot: -40f).Set(Part.ArmL, rot: -130f)
                        .Set(Part.HandR, sx: 1.1f, sy: 1.1f);
            }
            return Idle();
        }

        /// <summary>Over-extension after a dodged attack (sells the whiff).</summary>
        public static PuppetPose Overextend(AttackType type)
        {
            var p = Strike(type);
            var root = p.parts[(int)Part.Root];
            root.pos.y -= 0.12f;
            root.rot += type.IsLeftFist() ? -6f : 6f;
            p.parts[(int)Part.Root] = root;
            var body = p.parts[(int)Part.Body];
            body.rot *= 1.6f;
            p.parts[(int)Part.Body] = body;
            return p;
        }

        private static PuppetPose RightWindup(float k)
        {
            return new PuppetPose()
                .Set(Part.Root, x: -0.28f * k, y: 0.04f * k)
                .Set(Part.Body, rot: 7f * k, sx: 1f - 0.05f * k)          // right shoulder rotates back
                .Set(Part.Head, rot: 4f * k)
                .Set(Part.ArmR, rot: Mathf.Lerp(32f, -128f, Mathf.Clamp01(k)) - Mathf.Max(0f, k - 1f) * 40f)
                .Set(Part.HandR, sx: 0.85f, sy: 0.85f)
                .Set(Part.ArmL, rot: -38f)
                .Set(Part.LegR, rot: -5f * k).Set(Part.LegL, rot: -3f * k)
                .Set(Part.Cape, rot: 5f * k);
        }

        private static PuppetPose RightStrike(float k)
        {
            return new PuppetPose()
                .Set(Part.Root, x: 0.12f * k, y: -0.28f * k, sx: 1f + 0.1f * k, sy: 1f + 0.1f * k)
                .Set(Part.Body, rot: -10f * k)
                .Set(Part.Head, rot: -5f * k)
                .Set(Part.ArmR, rot: 58f, sy: 0.75f)
                .Set(Part.HandR, sx: 1.4f + 0.55f * k, sy: 1.4f + 0.55f * k)
                .Set(Part.ArmL, rot: -14f)
                .Set(Part.LegR, rot: 4f).Set(Part.LegL, rot: 6f)
                .Set(Part.Cape, rot: -8f * k);
        }

        /// <summary>Which parts glow during the telegraph (readability helper; body language stays primary).</summary>
        public static Part[] TelegraphParts(AttackType type)
        {
            if (type.IsRightFist()) return new[] { Part.HandR };
            if (type.IsLeftFist()) return new[] { Part.HandL };
            switch (type)
            {
                case AttackType.Overhead:
                case AttackType.LeapSlam:
                case AttackType.HeldOverhead:
                case AttackType.Grab: return new[] { Part.HandR, Part.HandL };
                case AttackType.LowSweep: return new[] { Part.LegR };
                default: return new Part[0];
            }
        }
    }

    /// <summary>Player poses (seen from behind; ArmR = sword arm, on screen-right).</summary>
    public static class PlayerPoses
    {
        public static PuppetPose Idle()
        {
            return new PuppetPose()
                .Set(Part.ArmR, rot: 22f).Set(Part.ArmL, rot: -14f);
        }

        public static PuppetPose Dodge(Core.DodgeDirection dir, bool perfect)
        {
            float k = perfect ? 1.15f : 1f;
            switch (dir)
            {
                case Core.DodgeDirection.Left:
                    return new PuppetPose()
                        .Set(Part.Root, x: -1.55f * k, y: -0.08f, rot: 11f)
                        .Set(Part.Body, rot: 6f, sy: 0.95f)
                        .Set(Part.Head, x: -0.05f, rot: 5f)
                        .Set(Part.ArmR, rot: 40f).Set(Part.ArmL, rot: -40f)
                        .Set(Part.LegL, rot: -18f).Set(Part.LegR, rot: 22f)
                        .Set(Part.Cape, rot: -14f);
                case Core.DodgeDirection.Right:
                    return new PuppetPose()
                        .Set(Part.Root, x: 1.55f * k, y: -0.08f, rot: -11f)
                        .Set(Part.Body, rot: -6f, sy: 0.95f)
                        .Set(Part.Head, x: 0.05f, rot: -5f)
                        .Set(Part.ArmR, rot: 45f).Set(Part.ArmL, rot: -25f)
                        .Set(Part.LegL, rot: -22f).Set(Part.LegR, rot: 18f)
                        .Set(Part.Cape, rot: 14f);
                case Core.DodgeDirection.Back:
                    return new PuppetPose()
                        .Set(Part.Root, y: -0.55f * k, sx: 1.08f, sy: 1.08f)
                        .Set(Part.Body, sy: 0.9f, rot: 2f)
                        .Set(Part.Head, y: -0.06f)
                        .Set(Part.ArmR, rot: 55f).Set(Part.ArmL, rot: -35f)
                        .Set(Part.LegL, rot: -10f).Set(Part.LegR, rot: 10f)
                        .Set(Part.Cape, sy: 1.1f);
            }
            return Idle();
        }

        /// <summary>Sword swung across toward the incoming fist (dir = side the fist comes from).</summary>
        public static PuppetPose Parry(Core.DodgeDirection dir, bool impact)
        {
            float s = dir == Core.DodgeDirection.Left ? -1f : 1f;
            float k = impact ? 1f : 0.7f;
            return new PuppetPose()
                .Set(Part.Root, x: 0.35f * s * k, y: impact ? 0.15f : 0.05f, rot: -6f * s)
                .Set(Part.Body, rot: -12f * s * k, sy: 1.02f)
                .Set(Part.Head, rot: -6f * s)
                .Set(Part.ArmR, rot: s < 0 ? -150f * k : 125f * k, sy: 1.05f)
                .Set(Part.Weapon, rot: s < 0 ? 75f : -25f)
                .Set(Part.ArmL, rot: s < 0 ? -60f : -20f)
                .Set(Part.LegL, rot: -12f * s).Set(Part.LegR, rot: -12f * s)
                .Set(Part.Cape, rot: 12f * s);
        }

        public static PuppetPose Hurt()
        {
            return new PuppetPose()
                .Set(Part.Root, y: -0.15f, rot: 4f)
                .Set(Part.Body, rot: -9f, sy: 0.93f)
                .Set(Part.Head, rot: -14f, y: -0.04f)
                .Set(Part.ArmR, rot: 60f).Set(Part.ArmL, rot: -55f)
                .Set(Part.Cape, rot: 10f);
        }

        public static PuppetPose Dead()
        {
            return new PuppetPose()
                .Set(Part.Root, y: -0.25f)
                .Set(Part.Body, sy: 0.62f, rot: 6f)
                .Set(Part.Head, y: -0.25f, rot: 20f)
                .Set(Part.ArmR, rot: 10f).Set(Part.ArmL, rot: -5f)
                .Set(Part.LegL, rot: -70f, sy: 0.6f).Set(Part.LegR, rot: 70f, sy: 0.6f);
        }

        public static PuppetPose Victory()
        {
            return new PuppetPose()
                .Set(Part.ArmR, rot: 165f).Set(Part.ArmL, rot: -20f)
                .Set(Part.Head, y: 0.04f)
                .Set(Part.Weapon, rot: 40f);
        }

        /// <summary>Approach position near the enemy (moves up-screen and shrinks = moves away from camera).</summary>
        public static PuppetPose Approach(float raiseSword, float height = 2.7f)
        {
            return new PuppetPose()
                .Set(Part.Root, y: height, sx: 0.8f, sy: 0.8f)
                .Set(Part.Body, rot: -4f)
                .Set(Part.ArmR, rot: Mathf.Lerp(30f, 150f, raiseSword))
                .Set(Part.ArmL, rot: -30f)
                .Set(Part.LegL, rot: -15f).Set(Part.LegR, rot: 15f)
                .Set(Part.Cape, rot: 10f, sy: 1.1f);
        }

        public static PuppetPose SlashThrough(float height = 2.7f, float dir = 1f)
        {
            return new PuppetPose()
                .Set(Part.Root, y: height + 0.15f, x: -0.25f * dir, sx: 0.8f, sy: 0.8f)
                .Set(Part.Body, rot: 14f * dir)
                .Set(Part.ArmR, rot: dir > 0 ? -80f : 150f)
                .Set(Part.ArmL, rot: -50f)
                .Set(Part.Cape, rot: -12f * dir);
        }

        public static PuppetPose HeavyRaise()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 3.5f, sx: 0.76f, sy: 0.76f)
                .Set(Part.Body, sy: 1.08f)
                .Set(Part.ArmR, rot: 175f).Set(Part.ArmL, rot: -170f)
                .Set(Part.LegL, rot: -25f, sy: 0.8f).Set(Part.LegR, rot: 25f, sy: 0.8f)
                .Set(Part.Cape, sy: 1.25f);
        }

        public static PuppetPose HeavySlam()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 2.6f, sx: 0.82f, sy: 0.82f)
                .Set(Part.Body, sy: 0.85f, rot: -3f)
                .Set(Part.ArmR, rot: -15f).Set(Part.ArmL, rot: 20f)
                .Set(Part.Weapon, rot: -20f)
                .Set(Part.LegL, rot: -30f).Set(Part.LegR, rot: 30f);
        }

        public static PuppetPose BashWindup()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 2.2f, sx: 0.82f, sy: 0.82f)
                .Set(Part.Body, rot: -16f)
                .Set(Part.ArmL, rot: 40f).Set(Part.ArmR, rot: 60f)
                .Set(Part.Cape, rot: 18f);
        }

        public static PuppetPose BashImpact()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 2.85f, sx: 0.8f, sy: 0.8f)
                .Set(Part.Body, rot: 18f, sx: 1.05f)
                .Set(Part.ArmL, rot: -95f, sy: 1.1f).Set(Part.ArmR, rot: 30f)
                .Set(Part.Cape, rot: -15f);
        }

        public static PuppetPose Thrust()
        {
            return new PuppetPose()
                .Set(Part.Root, y: 2.9f, sx: 0.8f, sy: 0.8f)
                .Set(Part.Body, rot: -6f)
                .Set(Part.ArmR, rot: 92f, sy: 1.15f)
                .Set(Part.Weapon, rot: 40f)
                .Set(Part.ArmL, rot: -60f);
        }

        public static PuppetPose Drink()
        {
            return new PuppetPose()
                .Set(Part.ArmL, rot: -150f)
                .Set(Part.Head, rot: 8f, y: 0.04f);
        }
    }
}
