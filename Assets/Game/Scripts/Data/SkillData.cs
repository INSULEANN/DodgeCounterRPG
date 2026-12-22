using DodgeCounter.Core;
using UnityEngine;

namespace DodgeCounter.Data
{
    /// <summary>Which player animation sequence plays. Hit moments come from SkillData.hitTimes, not from the animation.</summary>
    public enum PlayerAttackStyle { Basic, Heavy, Flurry, Counter, Breaker, Rend, Cripple }

    /// <summary>Which impact profile (hit-stop, shake, flash...) a hit uses.</summary>
    public enum ImpactTier { Normal, Heavy, Skill, PerfectDodge, EnemyCritical }

    [CreateAssetMenu(menuName = "DodgeCounter/Skill Data", fileName = "Skill_New")]
    public class SkillData : ScriptableObject
    {
        public string skillName = "Heavy Strike";
        [TextArea] public string description;
        [Min(0)] public int energyCost = 30;
        [Tooltip("Energy gained when used (basic attack builds energy).")]
        [Min(0)] public int energyGain;

        [Header("Damage")]
        [Min(1)] public int hits = 1;
        [Min(0)] public int damagePerHit = 20;
        [Min(0)] public int staggerPerHit = 10;
        [Tooltip("Damage multiplier when the last enemy attack was Perfect-dodged (Counter Chance).")]
        [Min(1f)] public float counterChanceMultiplier = 1f;

        [Header("Status applied by the last hit")]
        public StatusKind applies = StatusKind.None;
        [Min(0)] public int statusTurns;
        [Tooltip("Bleed: damage per enemy turn. Weaken: % less enemy damage.")]
        [Min(0)] public int statusPower;

        [Header("Timing (explicit hit timestamps, seconds from action start)")]
        [Tooltip("One entry per hit. Damage is applied exactly at these times.")]
        public float[] hitTimes = { 0.35f };
        [Tooltip("Total length of the action before control returns.")]
        [Min(0.1f)] public float actionDuration = 0.9f;

        [Header("Presentation")]
        public PlayerAttackStyle style = PlayerAttackStyle.Basic;
        public ImpactTier impactTier = ImpactTier.Normal;
        public AnimationClip animationClip;
        public AudioClip sfx;

        public float HitTime(int index)
        {
            if (hitTimes == null || hitTimes.Length == 0) return 0.35f;
            return hitTimes[Mathf.Clamp(index, 0, hitTimes.Length - 1)];
        }
    }
}
