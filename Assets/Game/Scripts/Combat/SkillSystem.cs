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
        /// <summary>On top of damageMultiplier, for everything but the basic attack.</summary>
        public float skillDamageMultiplier = 1f;
        /// <summary>Applies to energy earned by dodging and by the basic attack, not to potions.</summary>
        public float energyGainMultiplier = 1f;
        /// <summary>Above 1 = more time to dodge and parry.</summary>
        public float dodgeWindowMultiplier = 1f;
        /// <summary>Scales the extra damage earned by dodging well.</summary>
        public float counterBonusMultiplier = 1f;
        /// <summary>Equipped skills. Null = every skill in GameContent.</summary>
        public IReadOnlyList<SkillData> skills;

        public CounterBonus Counter(CounterBonus b)
        {
            b.DamageMultiplier = 1.0 + (b.DamageMultiplier - 1.0) * counterBonusMultiplier;
            b.BonusEnergy = EnergyGain(b.BonusEnergy);
            return b;
        }

        public int EnergyGain(int amount) => Mathf.RoundToInt(amount * energyGainMultiplier);
    }

    /// <summary>Skill availability, energy costs and damage math. No presentation here.</summary>
    public class SkillSystem
    {
        private readonly CombatSettings settings;
        public SkillData BasicAttack { get; }
        private readonly float damageMultiplier, skillDamageMultiplier;
        public IReadOnlyList<SkillData> Skills { get; }

        public SkillSystem(CombatSettings settings, SkillData basicAttack, IReadOnlyList<SkillData> skills, float damageMultiplier = 1f, float skillDamageMultiplier = 1f)
        {
            this.settings = settings;
            BasicAttack = basicAttack;
            this.damageMultiplier = damageMultiplier;
            this.skillDamageMultiplier = skillDamageMultiplier;
            Skills = skills;
        }

        public bool CanUse(SkillData skill, ResourcePool energy) => skill != null && energy.Current >= skill.energyCost;

        private float Power(SkillData skill) => skill == BasicAttack ? damageMultiplier : damageMultiplier * skillDamageMultiplier;

        /// <summary>Bleed grows with the player's damage. Weaken is a percentage and does not.</summary>
        public int StatusPower(SkillData skill) => skill.applies == StatusKind.Bleed ? Mathf.RoundToInt(skill.statusPower * Power(skill)) : skill.statusPower;

        public bool IsEmpowered(SkillData skill, CounterBonus bonus)
        {
            if (!bonus.CounterChance) return false;
            return skill == BasicAttack || skill.counterChanceMultiplier > 1f;
        }

        public HitResult ComputeHit(SkillData skill, int hitIndex, CounterBonus bonus, bool enemyBroken)
        {
            float dmg = skill.damagePerHit * (float)bonus.DamageMultiplier * Power(skill);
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
