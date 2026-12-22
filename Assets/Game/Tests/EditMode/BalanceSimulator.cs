using System;
using System.Collections.Generic;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.Data;

namespace DodgeCounter.Tests
{
    /// <summary>
    /// Plays fights without a scene, using the game's own rules (enemy AI, dodge grading, damage, statuses, items),
    /// so balance can be measured over thousands of fights. Mirrors the turn order of CombatManager.
    /// The dodging hands are a model, not measured players: replace the numbers in Hands with trial data.
    /// </summary>
    public sealed class BalanceSimulator
    {
        /// <summary>Timing spread and the chance to misread an attack of difficulty 2.</summary>
        public readonly struct Hands
        {
            public readonly double TimingMs, Misread;
            public Hands(double timingMs, double misread) { TimingMs = timingMs; Misread = misread; }
        }

        public static readonly Hands Beginner = new Hands(160, 0.25), Average = new Hands(110, 0.14), Skilled = new Hands(70, 0.06);

        public struct Result
        {
            public double WinRate, Turns, HpLeft;
            public Dictionary<string, int> Used;
            public override string ToString() => (WinRate * 100).ToString("0") + "% " + Turns.ToString("0.0") + "t hp" + (HpLeft * 100).ToString("0");
        }

        private readonly GameContent content;
        private readonly DifficultySettings difficulty;
        private readonly CombatSettings settings;
        private float enemyHp, enemyDamage;

        public BalanceSimulator(GameContent content, int difficultyIndex = 1)
        {
            this.content = content;
            settings = content.combatSettings;
            difficulty = content.difficulties[difficultyIndex];
        }

        /// <summary>Win rate over many stages, each starting at full health.</summary>
        public Result Play(PlayerLoadout loadout, IReadOnlyList<EnemyData> enemies, Hands hands, int runs, float enemyHp = 1f, float enemyDamage = 1f, bool items = true, int seed = 1)
        {
            UnityEngine.Random.InitState(seed);
            this.enemyHp = enemyHp;
            this.enemyDamage = enemyDamage;
            var rng = new Random(seed);
            var r = new Result { Used = new Dictionary<string, int>() };
            for (int i = 0; i < runs; i++)
            {
                int turns = 0;
                double hp = PlayStage(loadout, enemies, hands, items, rng, r.Used, ref turns);
                if (hp > 0) r.WinRate += 1.0 / runs;
                r.HpLeft += hp / runs;
                r.Turns += turns / (double)runs / enemies.Count;
            }
            return r;
        }

        private double PlayStage(PlayerLoadout loadout, IReadOnlyList<EnemyData> enemies, Hands hands, bool useItems, Random rng, Dictionary<string, int> used, ref int turns)
        {
            var skills = new SkillSystem(settings, content.basicAttack, loadout.skills ?? content.skills, loadout.damageMultiplier, loadout.skillDamageMultiplier);
            var hp = new HealthSystem(difficulty.playerMaxHp + loadout.bonusHp);
            var energy = new ResourcePool(settings.maxEnergy + loadout.bonusEnergy, settings.startingEnergy + loadout.bonusEnergy);
            var statuses = new StatusSet();
            var bag = new InventorySystem(content.items);
            for (int i = 0; i < enemies.Count; i++)
            {
                if (i > 0) hp.Heal((int)Math.Round(hp.Max * content.healBetweenEncounters));
                if (!Fight(loadout, enemies[i], skills, hp, energy, statuses, bag, hands, useItems, rng, used, ref turns)) return 0;
            }
            return hp.Fraction;
        }

        private bool Fight(PlayerLoadout loadout, EnemyData data, SkillSystem skills, HealthSystem hp, ResourcePool energy, StatusSet statuses,
            InventorySystem bag, Hands hands, bool useItems, Random rng, Dictionary<string, int> used, ref int turns)
        {
            var ai = new EnemyAI(rng.Next());
            var foe = new HealthSystem(Math.Max(1, (int)Math.Round(data.maxHp * enemyHp * difficulty.enemyHpMultiplier)));
            var stagger = new StaggerSystem(data.maxStagger);
            var foeStatuses = new StatusSet();
            int phase = 0;
            ComboData forced = null;
            for (int guard = 0; guard < 80; guard++)
            {
                // Enemy turn
                var attacks = ai.ChooseCombo(data, foe.Fraction, content.difficulties.IndexOf(difficulty), difficulty.comboLengthBonus, forced);
                forced = null;
                var specs = EnemyAttackController.BuildSpecs(attacks, difficulty, data, phase > 0 ? data.phases[phase - 1] : null, enemyDamage * (float)foeStatuses.ReductionMultiplier(StatusKind.Weaken));
                var summary = new ComboSummary { AttackCount = specs.Count };
                for (int i = 0; i < specs.Count; i++)
                {
                    var spec = specs[i];
                    var windows = Windows().Scaled(statuses.ReductionMultiplier(StatusKind.Daze) * loadout.dodgeWindowMultiplier).Scaled(spec.WindowScale);
                    var e = Dodge(spec, windows, hands, rng);
                    summary.Add(e, i == specs.Count - 1);
                    switch (e.Result)
                    {
                        case DodgeResult.Perfect:
                            energy.Add(loadout.EnergyGain(settings.perfectDodgeEnergy));
                            int room = stagger.Max - 1 - stagger.Current;
                            if (room > 0) stagger.AddStagger(Math.Min(room, settings.perfectDodgeStagger));
                            break;
                        case DodgeResult.Normal: energy.Add(loadout.EnergyGain(settings.normalDodgeEnergy)); break;
                        case DodgeResult.FeintRead: energy.Add(loadout.EnergyGain(settings.feintReadEnergy)); break;
                        case DodgeResult.Parry: energy.Add(loadout.EnergyGain(settings.parryEnergy)); break;
                        default:
                            hp.TakeDamage(spec.Damage);
                            if (hp.IsDead) return false;
                            var a = (AttackData)spec.Source;
                            if (spec.Damage > 0) statuses.Apply(a.inflicts, a.inflictTurns, a.inflictPower);
                            break;
                    }
                }
                hp.TakeDamage(Math.Min(statuses.TickDamage(StatusKind.Poison), hp.Current - 1));
                statuses.EndTurn();
                foeStatuses.EndTurn(StatusKind.Weaken);
                var bonus = loadout.Counter(CounterBonusCalculator.Compute(summary, settings.ToCounterConfig()));
                energy.Add(bonus.BonusEnergy);

                // Player turn, twice when the enemy Breaks
                turns++;
                Act(loadout, skills, hp, energy, statuses, bag, foe, stagger, foeStatuses, bonus, useItems, used);
                if (foe.IsDead) return true;
                if (stagger.IsBroken)
                {
                    Act(loadout, skills, hp, energy, statuses, bag, foe, stagger, foeStatuses, CounterBonus.None, useItems, used);
                    if (foe.IsDead) return true;
                    stagger.ClearBreak();
                }
                int bleed = foeStatuses.TickDamage(StatusKind.Bleed);
                if (bleed > 0) { foe.TakeDamage(bleed); foeStatuses.EndTurn(StatusKind.Bleed); }
                if (foe.IsDead) return true;
                if (data.PhaseCountAt(foe.Fraction) > phase)
                {
                    phase = data.PhaseCountAt(foe.Fraction);
                    foeStatuses.Clear();
                    forced = data.phases[phase - 1].openingCombo;
                }
            }
            return false;
        }

        private DodgeWindows Windows() => DodgeWindows.FromMilliseconds(difficulty.perfectWindowMs, difficulty.normalWindowMs, difficulty.inputBufferMs, difficulty.parryWindowMs);

        private static DodgeEvaluation Dodge(AttackSpec spec, DodgeWindows windows, Hands hands, Random rng)
        {
            bool misread = rng.NextDouble() < hands.Misread * ((AttackData)spec.Source).difficultyRating / 2.0; // tricky attacks fool more often
            var press = spec.Required;
            if (misread) press = spec.Required == DodgeDirection.Back ? DodgeDirection.Left : DodgeDirection.Back;
            double gauss = Math.Sqrt(-2 * Math.Log(1 - rng.NextDouble())) * Math.Cos(2 * Math.PI * rng.NextDouble());
            return DodgeEvaluator.Evaluate(spec.Required, spec.Parry, spec.Impact, press, spec.Impact + gauss * hands.TimingMs / 1000, windows);
        }

        /// <summary>A sensible player: heals when low, keeps statuses up, saves Counter Blow for its chance, else hits hardest.</summary>
        private void Act(PlayerLoadout loadout, SkillSystem skills, HealthSystem hp, ResourcePool energy, StatusSet statuses, InventorySystem bag,
            HealthSystem foe, StaggerSystem stagger, StatusSet foeStatuses, CounterBonus bonus, bool useItems, Dictionary<string, int> used)
        {
            var skill = Choose(skills, energy, foe, stagger, foeStatuses, bonus);
            bool kills = Damage(skills, skill, bonus, stagger.IsBroken) >= foe.Current;
            if (useItems && !kills)
                foreach (var item in bag.Items)
                {
                    bool wanted = item.kind == ItemKind.Energy ? energy.Current < 20 && !bonus.CounterChance
                        : hp.Fraction < 0.4f || (item.kind == ItemKind.Cleanse && statuses.Count > 0 && hp.Fraction < 0.7f);
                    if (!wanted || !bag.CanUse(item, hp, energy, statuses)) continue;
                    bag.Use(item, hp, energy, statuses);
                    Count(used, item.itemName);
                    return;
                }
            Count(used, skill.skillName);
            energy.TrySpend(skill.energyCost);
            for (int i = 0; i < Math.Max(1, skill.hits) && !foe.IsDead; i++)
            {
                var hit = skills.ComputeHit(skill, i, bonus, stagger.IsBroken);
                foe.TakeDamage(hit.damage);
                stagger.AddStagger(hit.stagger);
            }
            foeStatuses.Apply(skill.applies, skill.statusTurns, skills.StatusPower(skill));
            if (skill.energyGain > 0) energy.Add(loadout.EnergyGain(skill.energyGain));
        }

        private static void Count(Dictionary<string, int> used, string name) => used[name] = used.TryGetValue(name, out int n) ? n + 1 : 1;

        private static double Damage(SkillSystem skills, SkillData s, CounterBonus bonus, bool broken) => skills.ComputeHit(s, 0, bonus, broken).damage * Math.Max(1, s.hits);

        private static SkillData Choose(SkillSystem skills, ResourcePool energy, HealthSystem foe, StaggerSystem stagger, StatusSet foeStatuses, CounterBonus bonus)
        {
            SkillData best = skills.BasicAttack;
            double basic = Damage(skills, skills.BasicAttack, CounterBonus.None, false), bestScore = Damage(skills, best, bonus, stagger.IsBroken);
            foreach (var s in skills.Skills)
            {
                if (!skills.CanUse(s, energy)) continue;
                double score = Damage(skills, s, bonus, stagger.IsBroken);
                if (score < foe.Current)
                {
                    if (s.applies == StatusKind.Bleed && foeStatuses.TurnsLeft(StatusKind.Bleed) == 0) score += Math.Min(foe.Current, skills.StatusPower(s) * s.statusTurns);
                    if (s.applies == StatusKind.Weaken && foeStatuses.TurnsLeft(StatusKind.Weaken) == 0) score += basic * 1.5;
                    // A Break is a free turn at x1.5: worth about three basic attacks, shared over the bar.
                    if (!stagger.IsBroken) score += Math.Min(stagger.Max - stagger.Current, s.staggerPerHit * s.hits) * basic * 3 / stagger.Max;
                    score -= s.energyCost * 0.3 * basic / 12;
                }
                if (score > bestScore) { bestScore = score; best = s; }
            }
            return best;
        }
    }
}
