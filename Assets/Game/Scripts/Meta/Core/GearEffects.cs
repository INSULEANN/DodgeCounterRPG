using System;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// What stats and worn gear do in a fight, all in one place. Tuned with the fight simulator in
    /// Tests/EditMode/BalanceTests: run it after changing a number here.
    /// </summary>
    public static class GearEffects
    {
        public const double DamagePercentPerPower = 1, HpPerPower = 1, AgilityPerPower = 0.5;
        public const double DamagePercentPerStrength = 2.5, HpPerVitality = 2, EnergyPercentPerFocus = 2, SkillPercentPerFocus = 1.5;
        public const double WindowPercentPerAgility = 0.5, CounterPercentPerAgility = 4;
        /// <summary>Timing must stay a skill, whatever is worn.</summary>
        public const double MaxWindowPercent = 20;

        public static double DamagePercent(CharacterSystem c) =>
            c.Stat(StatType.Strength) * DamagePercentPerStrength + Power(c, EquipSlot.MainHand) * DamagePercentPerPower;

        public static int BonusHp(CharacterSystem c) => (int)Math.Round(c.Stat(StatType.Vitality) * HpPerVitality +
            (Power(c, EquipSlot.OffHand) + Power(c, EquipSlot.Armor)) * HpPerPower);

        public static double WindowPercent(CharacterSystem c) =>
            Math.Min(MaxWindowPercent, Agility(c) * WindowPercentPerAgility);

        /// <summary>A stronger bonus for dodging well.</summary>
        public static double CounterPercent(CharacterSystem c) => Agility(c) * CounterPercentPerAgility;

        /// <summary>More energy from dodges and basic attacks.</summary>
        public static double EnergyPercent(CharacterSystem c) => c.Stat(StatType.Focus) * EnergyPercentPerFocus;

        /// <summary>Added to skills, not to the basic attack.</summary>
        public static double SkillDamagePercent(CharacterSystem c) => c.Stat(StatType.Focus) * SkillPercentPerFocus;

        private static int Agility(CharacterSystem c) => c.Stat(StatType.Agility) + BootsAgility(Power(c, EquipSlot.Boots));

        private static int BootsAgility(int power) => (int)Math.Round(power * AgilityPerPower);

        private static int Power(CharacterSystem c, EquipSlot slot) => c.EquippedIn(slot)?.power ?? 0;

        /// <summary>"+12% damage"</summary>
        public static string Describe(StatType stat, int value)
        {
            switch (stat)
            {
                case StatType.Strength: return "+" + Number(value * DamagePercentPerStrength) + "% damage";
                case StatType.Vitality: return "+" + Math.Round(value * HpPerVitality) + " max HP";
                case StatType.Focus: return "+" + Number(value * SkillPercentPerFocus) + "% skill damage, +" + Number(value * EnergyPercentPerFocus) + "% energy";
                default: return "+" + Number(Math.Min(MaxWindowPercent, value * WindowPercentPerAgility)) + "% dodge window, +" + Number(value * CounterPercentPerAgility) + "% counter bonus";
            }
        }

        /// <summary>"+8% damage"</summary>
        public static string Describe(ItemDefinition item)
        {
            switch (item.slot)
            {
                case EquipSlot.MainHand: return "+" + Number(item.power * DamagePercentPerPower) + "% damage";
                case EquipSlot.OffHand:
                case EquipSlot.Armor: return "+" + Number(item.power * HpPerPower) + " HP";
                case EquipSlot.Boots: return "+" + BootsAgility(item.power) + " Agility";
                default: return "";
            }
        }

        private static string Number(double v) => v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture);
    }
}
