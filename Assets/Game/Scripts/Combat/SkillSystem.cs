using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Combat
{
    public struct HitResult
    {
        public int damage;
        public int stagger;
        public bool critical;   // riposte / empowered counter
        public bool brokeEnemy;
    }

    /// <summary>What a character brings into combat. Defaults change nothing.</summary>
    public class PlayerLoadout
    {
        public int bonusHp;
        public int bonusEnergy;
        public float damageMultiplier = 1f;
        /// <summary>Equipped skills. Null = every skill in GameContent.</summary>
        public IReadOnlyList<SkillData> skills;
    }

    /// <summary>Skill availability, energy costs and damage math. No presentation here.</summary>
    public class SkillSystem
    {
        private readonly CombatSettings settings;
        public SkillData BasicAttack { get; }
        private readonly float damageMultiplier;
        public IReadOnlyList<SkillData> Skills { get; }

        public SkillSystem(CombatSettings settings, SkillData basicAttack, IReadOnlyList<SkillData> skills, float damageMultiplier = 1f)
        {
            this.settings = settings;
            BasicAttack = basicAttack;
            this.damageMultiplier = damageMultiplier;
            Skills = skills;
        }

        public bool CanUse(SkillData skill, ResourcePool energy) => skill != null && energy.Current >= skill.energyCost;

        public bool IsEmpowered(SkillData skill, CounterBonus bonus)
        {
            if (!bonus.CounterChance) return false;
            return skill == BasicAttack || skill.counterChanceMultiplier > 1f;
        }

        public HitResult ComputeHit(SkillData skill, int hitIndex, CounterBonus bonus, bool enemyBroken)
        {
            float dmg = skill.damagePerHit * (float)bonus.DamageMultiplier * damageMultiplier;
            bool crit = false;
            if (bonus.CounterChance)
            {
                if (skill == BasicAttack) { dmg *= settings.riposteMultiplier; crit = true; }
                else if (skill.counterChanceMultiplier > 1f) { dmg *= skill.counterChanceMultiplier; crit = true; }
            }
            if (enemyBroken) dmg *= settings.brokenDamageMultiplier;
            // Small variance keeps numbers lively without making outcomes random.
            dmg *= Random.Range(0.95f, 1.05f);
            return new HitResult
            {
                damage = Mathf.Max(1, Mathf.RoundToInt(dmg)),
                stagger = skill.staggerPerHit,
                critical = crit
            };
        }
    }
}
