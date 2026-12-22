using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>
    /// Picks which combo the enemy performs. Weighted random among combos allowed at the current HP and difficulty,
    /// never the same combo twice in a row when an alternative exists, then lengthened/shortened to respect the
    /// enemy's combo length range plus the difficulty's combo length bonus.
    /// </summary>
    public class EnemyAI
    {
        private ComboData lastCombo;
        private readonly System.Random rng;

        public string LastComboName { get; private set; } = "-";

        public EnemyAI(int seed)
        {
            rng = new System.Random(seed);
        }

        public List<AttackData> ChooseCombo(EnemyData enemy, float hpFraction, int difficultyIndex, int comboLengthBonus, ComboData forced = null)
        {
            var candidates = new List<ComboData>();
            foreach (var c in enemy.combos)
            {
                if (c == null || c.attacks.Count == 0) continue;
                if (hpFraction > c.availableBelowHp + 0.0001f) continue;
                if (difficultyIndex < c.minDifficultyIndex) continue;
                candidates.Add(c);
            }
            if (candidates.Count == 0)
                foreach (var c in enemy.combos) if (c != null && c.attacks.Count > 0) candidates.Add(c);
            if (candidates.Count > 1 && lastCombo != null) candidates.Remove(lastCombo);

            ComboData chosen = forced != null && forced.attacks.Count > 0 ? forced : WeightedPick(candidates);
            lastCombo = chosen;
            LastComboName = chosen != null ? chosen.comboName : "-";

            var attacks = new List<AttackData>();
            if (chosen != null) attacks.AddRange(chosen.attacks);

            int min = Mathf.Max(1, enemy.minComboLength);
            int max = Mathf.Max(min, enemy.maxComboLength);
            int target = Mathf.Clamp(attacks.Count + comboLengthBonus, min, max);

            // Extend from the pool, avoiding three identical attacks in a row.
            int guard = 0;
            while (attacks.Count < target && enemy.extensionPool.Count > 0 && guard++ < 50)
            {
                var a = enemy.extensionPool[rng.Next(enemy.extensionPool.Count)];
                int n = attacks.Count;
                if (n >= 2 && attacks[n - 1] == a && attacks[n - 2] == a) continue;
                // Insert before the finisher so heavy enders stay at the end.
                attacks.Insert(Mathf.Max(0, attacks.Count - 1), a);
            }
            while (attacks.Count > target) attacks.RemoveAt(attacks.Count - 2 >= 0 ? attacks.Count - 2 : 0);
            return attacks;
        }

        private ComboData WeightedPick(List<ComboData> list)
        {
            if (list.Count == 0) return null;
            float total = 0f;
            foreach (var c in list) total += Mathf.Max(0.0001f, c.weight);
            double roll = rng.NextDouble() * total;
            foreach (var c in list)
            {
                roll -= Mathf.Max(0.0001f, c.weight);
                if (roll <= 0) return c;
            }
            return list[list.Count - 1];
        }
    }

    /// <summary>Converts authored attacks into runtime timing specs for the current difficulty.</summary>
    public static class EnemyAttackController
    {
        public static List<AttackSpec> BuildSpecs(IList<AttackData> attacks, DifficultySettings difficulty, EnemyData enemy,
            EnemyPhase phase = null, float damageScale = 1f)
        {
            var specs = new List<AttackSpec>(attacks.Count);
            float dmgMul = (enemy != null ? enemy.damageMultiplier : 1f) * damageScale * (phase != null ? phase.damageMultiplier : 1f);
            float speed = phase != null ? phase.speedMultiplier : 1f;
            foreach (var a in attacks) specs.Add(a.ToSpec(difficulty, dmgMul, speed));
            if (specs.Count > 0) specs[0].LeadIn += 0.15; // a beat to settle before the first wind-up
            return specs;
        }
    }
}
