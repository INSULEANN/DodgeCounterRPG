// Pure C# (no UnityEngine), C# 5 compatible.
namespace DodgeCounter.Core
{
    public struct CounterBonusConfig
    {
        /// <summary>Damage bonus per Perfect Dodge in the combo (0.1 = +10%).</summary>
        public double PerPerfect;
        /// <summary>Extra bonus when 2+ Perfect Dodges happened in one combo.</summary>
        public double MultiPerfectBonus;
        /// <summary>Extra bonus when the whole combo was avoided.</summary>
        public double FlawlessBonus;
        public int FlawlessEnergy;
        public double MaxMultiplier;

        public static CounterBonusConfig Default
        {
            get
            {
                CounterBonusConfig c = new CounterBonusConfig();
                c.PerPerfect = 0.10;
                c.MultiPerfectBonus = 0.10;
                c.FlawlessBonus = 0.15;
                c.FlawlessEnergy = 15;
                c.MaxMultiplier = 2.0;
                return c;
            }
        }
    }

    /// <summary>What the player earned by dodging the last enemy combo.</summary>
    public struct CounterBonus
    {
        public double DamageMultiplier;
        /// <summary>The final attack of the combo was Perfect-dodged: Counter Blow is empowered and basic attacks crit.</summary>
        public bool CounterChance;
        public bool Flawless;
        public int Perfects;
        public int BonusEnergy;

        public static CounterBonus None
        {
            get
            {
                CounterBonus b = new CounterBonus();
                b.DamageMultiplier = 1.0;
                return b;
            }
        }
    }

    public static class CounterBonusCalculator
    {
        public static CounterBonus Compute(ComboSummary summary, CounterBonusConfig config)
        {
            CounterBonus b = CounterBonus.None;
            if (summary == null || summary.Aborted) return b;

            b.Perfects = summary.Perfects;
            b.Flawless = summary.Flawless;
            b.CounterChance = summary.FinalAttackPerfect;

            double mult = 1.0 + config.PerPerfect * summary.Perfects;
            if (summary.Perfects >= 2) mult += config.MultiPerfectBonus;
            if (b.Flawless) mult += config.FlawlessBonus;
            if (config.MaxMultiplier > 1.0 && mult > config.MaxMultiplier) mult = config.MaxMultiplier;
            b.DamageMultiplier = mult;
            b.BonusEnergy = b.Flawless ? config.FlawlessEnergy : 0;
            return b;
        }
    }
}
