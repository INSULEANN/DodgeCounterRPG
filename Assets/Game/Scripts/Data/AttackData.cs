using DodgeCounter.Core;
using UnityEngine;

namespace DodgeCounter.Data
{
    /// <summary>Body-language family of an attack. Drives which telegraph/strike pose the enemy uses.</summary>
    public enum AttackType
    {
        RightPunch,     // enemy's right arm (screen-left) winds back  -> dodge Right / parry Left
        LeftPunch,      // enemy's left arm (screen-right) winds back  -> dodge Left / parry Right
        QuickJabRight,  // short wind-up, right arm                     -> dodge Right / parry Left
        QuickJabLeft,   // short wind-up, left arm                      -> dodge Left / parry Right
        Overhead,       // both arms raised high                        -> Backstep
        LowSweep,       // crouch, leg swings out                       -> Backstep
        Grab,           // both arms spread wide, steps in              -> Backstep
        Feint,          // leans back, shoulder shimmy, no real strike  -> do NOT dodge
        DelayedPunch,   // left arm cocked and HELD, trembling           -> dodge Left / parry Right (late)
        HeavyPunch,     // huge right wind-up with red glow             -> dodge Right / parry Left
        // Serialized by number: only append below this line.
        SwitchRight,    // fakes a LEFT punch, then the right fist cocks -> dodge Right / parry Left
        SwitchLeft,     // fakes a RIGHT punch, then the left fist cocks -> dodge Left / parry Right
        LeapSlam,       // jumps high with both fists raised             -> Backstep
        HeldOverhead,   // both arms raised and HELD, trembling          -> Backstep (late)
        VenomJab        // green-glowing right jab, poisons              -> dodge Right / parry Left
    }

    public static class AttackTypeInfo
    {
        /// <summary>Fraction of the wind-up a switch punch spends on the fake side.</summary>
        public const float SwitchPoint = 0.42f;

        /// <summary>The real strike comes from the enemy's LEFT fist (screen-right).</summary>
        public static bool IsLeftFist(this AttackType t)
        {
            return t == AttackType.LeftPunch || t == AttackType.QuickJabLeft || t == AttackType.DelayedPunch || t == AttackType.SwitchLeft;
        }

        /// <summary>The real strike comes from the enemy's RIGHT fist (screen-left).</summary>
        public static bool IsRightFist(this AttackType t)
        {
            return t == AttackType.RightPunch || t == AttackType.QuickJabRight || t == AttackType.HeavyPunch ||
                   t == AttackType.SwitchRight || t == AttackType.VenomJab;
        }

        public static bool IsSwitch(this AttackType t) => t == AttackType.SwitchLeft || t == AttackType.SwitchRight;

        /// <summary>Attacks that hit the ground: dust and an extra camera kick.</summary>
        public static bool IsSlam(this AttackType t) => t == AttackType.Overhead || t == AttackType.LeapSlam || t == AttackType.HeldOverhead;
    }

    [CreateAssetMenu(menuName = "DodgeCounter/Attack Data", fileName = "Attack_New")]
    public class AttackData : ScriptableObject
    {
        public string attackName = "Right Punch";
        public AttackType attackType = AttackType.RightPunch;
        [Tooltip("Direction the player must dodge (AWAY from the fist for punches). None = feint (player must not dodge).")]
        public DodgeDirection requiredDodge = DodgeDirection.Right;
        [Tooltip("Pressing this direction (TOWARD the fist) inside the parry window parries the attack. None = cannot be parried.")]
        public DodgeDirection parryDirection = DodgeDirection.None;

        public const int CurrentSchema = 2;
        [Tooltip("Data version. Assets below CurrentSchema are upgraded automatically in the editor.")]
        [HideInInspector] public int schemaVersion;

        [Header("Timing (seconds, NORMAL difficulty, before scaling)")]
        [Tooltip("Neutral pause before this attack's wind-up begins.")]
        [Min(0f)] public float leadIn = 0.25f;
        [Tooltip("Length of the readable wind-up animation.")]
        [Min(0.1f)] public float telegraphDuration = 0.75f;
        [Tooltip("Impact timestamp from attack start. Must be >= telegraph. Extra time = held wind-up (delayed attacks).")]
        [Min(0.1f)] public float impactTime = 0.75f;
        [Min(0f)] public float recoveryDuration = 0.45f;
        [Tooltip("Multiplier on the Perfect/Normal dodge windows for this attack (quick jabs < 1).")]
        [Range(0.4f, 1.5f)] public float windowScale = 1f;

        [Header("Damage")]
        [Min(0)] public int damage = 10;
        [Tooltip("Heavy attacks use the enemy-critical impact profile and a red telegraph glow.")]
        public bool isHeavy;

        [Header("Status inflicted on a clean hit")]
        public StatusKind inflicts = StatusKind.None;
        [Min(0)] public int inflictTurns;
        [Tooltip("Poison: damage per turn. Daze: % the dodge windows shrink.")]
        [Min(0)] public int inflictPower;

        [Header("Presentation (optional, procedural fallbacks are used when empty)")]
        [Tooltip("Optional animation for a future sprite/Animator based enemy. Gameplay timing never depends on it.")]
        public AnimationClip animationClip;
        public AudioClip impactSfx;
        public AudioClip telegraphSfx;
        public GameObject impactEffect;

        [Header("Design")]
        [Range(1, 5)] public int difficultyRating = 1;
        [TextArea] public string designNotes;

        private void OnValidate()
        {
            if (impactTime < telegraphDuration) impactTime = telegraphDuration;
        }

        /// <summary>Enraged phases never shorten a wind-up below this: an attack must stay readable.</summary>
        public const float MinTelegraph = 0.32f;

        /// <summary>Builds the runtime timing for this attack under a difficulty setting (and a boss phase's speed).</summary>
        public AttackSpec ToSpec(DifficultySettings difficulty, float enemyDamageMultiplier, float phaseSpeed = 1f)
        {
            float speed = Mathf.Max(0.1f, difficulty != null ? difficulty.attackSpeedMultiplier : 1f) * Mathf.Max(0.1f, phaseSpeed);
            float telegraphMul = difficulty != null ? difficulty.telegraphMultiplier : 1f;
            float damageMul = (difficulty != null ? difficulty.enemyDamageMultiplier : 1f) * enemyDamageMultiplier;

            float telegraph = Mathf.Max(MinTelegraph, telegraphDuration * telegraphMul / speed);
            float hold = Mathf.Max(0f, impactTime - telegraphDuration) / speed;

            return new AttackSpec
            {
                Name = attackName,
                Required = requiredDodge,
                Parry = parryDirection,
                LeadIn = leadIn / speed,
                Telegraph = telegraph,
                Impact = telegraph + hold,
                Recovery = recoveryDuration / speed,
                Damage = Mathf.Max(0, Mathf.RoundToInt(damage * damageMul)),
                Heavy = isHeavy,
                WindowScale = windowScale,
                Source = this
            };
        }
    }
}
