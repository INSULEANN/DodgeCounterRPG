using System;
using DodgeCounter.Core;
using UnityEngine;

namespace DodgeCounter.Data
{
    public enum IndicatorMode { Off, Subtle, Strong }

    /// <summary>Strength of one category of impact. All values are tunable in the CombatSettings asset.</summary>
    [Serializable]
    public struct ImpactProfile
    {
        [Tooltip("Freeze-frame duration (real seconds).")]
        [Range(0f, 0.3f)] public float hitStop;
        [Tooltip("Camera trauma added (0-1). Shake = trauma^2 * max offset.")]
        [Range(0f, 1f)] public float shakeTrauma;
        [Range(0f, 1f)] public float flashAlpha;
        public Color flashColor;
        [Range(0, 60)] public int particles;
        [Tooltip("World units the target is pushed back.")]
        [Range(0f, 1.5f)] public float knockback;
        [Range(0.5f, 2.5f)] public float damageTextScale;

        public static ImpactProfile Make(float hitStop, float trauma, float flash, Color flashColor, int particles, float knockback, float textScale)
        {
            return new ImpactProfile
            {
                hitStop = hitStop, shakeTrauma = trauma, flashAlpha = flash, flashColor = flashColor,
                particles = particles, knockback = knockback, damageTextScale = textScale
            };
        }
    }

    [CreateAssetMenu(menuName = "DodgeCounter/Combat Settings", fileName = "CombatSettings")]
    public class CombatSettings : ScriptableObject
    {
        [Header("Energy")]
        [Min(1)] public int maxEnergy = 100;
        [Min(0)] public int startingEnergy = 30;
        [Min(0)] public int perfectDodgeEnergy = 18;
        [Min(0)] public int normalDodgeEnergy = 8;
        [Min(0)] public int feintReadEnergy = 10;
        [Tooltip("Energy for a successful Parry (higher than a Perfect Dodge: it is riskier).")]
        [Min(0)] public int parryEnergy = 25;
        [Tooltip("Stagger dealt to the enemy by each Perfect Dodge (it overextends).")]
        [Min(0)] public int perfectDodgeStagger = 6;

        [Header("Counterattack bonus")]
        [Range(0f, 0.5f)] public float damageBonusPerPerfect = 0.10f;
        [Range(0f, 0.5f)] public float multiPerfectBonus = 0.10f;
        [Range(0f, 0.5f)] public float flawlessBonus = 0.15f;
        [Min(0)] public int flawlessEnergy = 15;
        [Range(1f, 3f)] public float maxCounterMultiplier = 2f;
        [Tooltip("Basic attack damage multiplier during a Counter Chance (riposte).")]
        [Range(1f, 3f)] public float riposteMultiplier = 1.5f;
        [Tooltip("Damage multiplier against a Broken (staggered) enemy.")]
        [Range(1f, 3f)] public float brokenDamageMultiplier = 1.5f;

        [Header("Time effects")]
        [Range(0.05f, 1f)] public float perfectSlowMoScale = 0.3f;
        [Tooltip("Real seconds of slow motion after a Perfect Dodge.")]
        [Range(0f, 1f)] public float perfectSlowMoDuration = 0.35f;

        [Header("Camera shake")]
        [Tooltip("Global multiplier (accessibility). 0 disables shake.")]
        [Range(0f, 1.5f)] public float shakeMultiplier = 1f;
        [Range(0.05f, 1f)] public float maxShakeOffset = 0.35f;
        [Range(0f, 8f)] public float maxShakeRotation = 2.5f;
        [Range(0.5f, 5f)] public float traumaDecayPerSecond = 2.2f;

        [Header("Punch camera")]
        [Tooltip("How far the view punches in on a full-strength impact (fraction of the view).")]
        [Range(0f, 0.2f)] public float zoomPunch = 0.07f;
        [Tooltip("How far the view is shoved along the hit direction, in world units.")]
        [Range(0f, 1f)] public float directionalKick = 0.28f;

        [Header("Impact profiles")]
        public ImpactProfile normalHit = ImpactProfile.Make(0.07f, 0.3f, 0.10f, Color.white, 12, 0.35f, 1f);
        public ImpactProfile heavyHit = ImpactProfile.Make(0.15f, 0.65f, 0.25f, Color.white, 26, 0.8f, 1.4f);
        public ImpactProfile skillHit = ImpactProfile.Make(0.1f, 0.45f, 0.2f, new Color(1f, 0.85f, 0.5f), 18, 0.45f, 1.25f);
        public ImpactProfile perfectDodge = ImpactProfile.Make(0.03f, 0.12f, 0.35f, new Color(0.5f, 0.9f, 1f), 16, 0f, 1f);
        public ImpactProfile enemyCritical = ImpactProfile.Make(0.14f, 0.65f, 0.35f, new Color(1f, 0.2f, 0.15f), 26, 0.8f, 1.5f);
        public ImpactProfile playerHit = ImpactProfile.Make(0.07f, 0.35f, 0.2f, new Color(1f, 0.2f, 0.15f), 12, 0.35f, 1.1f);
        public ImpactProfile parry = ImpactProfile.Make(0.13f, 0.4f, 0.3f, new Color(1f, 0.9f, 0.6f), 24, 0.4f, 1.2f);

        [Header("Accessibility")]
        public IndicatorMode defaultIndicatorMode = IndicatorMode.Subtle;

        public ImpactProfile Profile(ImpactTier tier)
        {
            switch (tier)
            {
                case ImpactTier.Heavy: return heavyHit;
                case ImpactTier.Skill: return skillHit;
                case ImpactTier.PerfectDodge: return perfectDodge;
                case ImpactTier.EnemyCritical: return enemyCritical;
                default: return normalHit;
            }
        }

        public CounterBonusConfig ToCounterConfig()
        {
            return new CounterBonusConfig
            {
                PerPerfect = damageBonusPerPerfect,
                MultiPerfectBonus = multiPerfectBonus,
                FlawlessBonus = flawlessBonus,
                FlawlessEnergy = flawlessEnergy,
                MaxMultiplier = maxCounterMultiplier
            };
        }
    }
}
