using System;
using System.Collections.Generic;
using System.Linq;
using DodgeCounter.Combat;
using DodgeCounter.Data;
using DodgeCounter.Meta;
using NUnit.Framework;
using UnityEditor;

namespace DodgeCounter.Tests
{
    /// <summary>
    /// Keeps classes, stats, skills, gear and stages within limits by simulating fights on Normal with the data the game plays.
    /// The limits are design goals. The dodging hands are a model: see BalanceSimulator.
    /// </summary>
    public class BalanceTests
    {
        private const int Runs = 500;

        /// <summary>What someone walking about 7,000 steps a day owns when a stage opens.</summary>
        private static readonly (string stage, string[] gear)[] Road =
        {
            ("forest_edge", new string[0]),
            ("ash_road", new[] { "training_sword", "wooden_shield" }),
            ("veiled_pass", new[] { "iron_sword", "wooden_shield", "padded_vest", "traveler_boots" }),
            ("the_graves", new[] { "iron_sword", "iron_shield", "chain_mail", "traveler_boots" }),
            ("long_night", new[] { "iron_sword", "iron_shield", "chain_mail", "swift_boots" })
        };

        private GameContent content;
        private MetaDefinitions defs;
        private BalanceSimulator normal;

        [SetUp]
        public void SetUp()
        {
            content = AssetDatabase.LoadAssetAtPath<GameContent>("Assets/Game/Data/GameContent.asset") ?? DefaultContent.Create();
            defs = DefaultMetaDefinitions.Create();
            normal = new BalanceSimulator(content);
        }

        /// <summary>Points are spread evenly unless one stat gets them all.</summary>
        private PlayerLoadout Hero(string classId, int level, string[] gear, StatType? only = null)
        {
            var game = new GameProgress(new PlayerProfile { level = level }, defs, new LocalLeaderboardService(), () => new DateTime(2026, 12, 22));
            game.Character.Create("Test", classId);
            for (int i = 0; i < (level - 1) * defs.statPointsPerLevel; i++) game.Profile.assignedStats[only.HasValue ? (int)only.Value : i % 4]++;
            foreach (var id in gear)
            {
                game.Character.AddItem(id, 1);
                game.Character.EquipItem(id);
            }
            return MetaGameController.BuildLoadout(game, content.skills);
        }

        private double WinRate(PlayerLoadout hero, string stageId, BalanceSimulator.Hands hands, BalanceSimulator sim = null)
        {
            var s = defs.Stage(stageId);
            var enemies = s.enemies.Count == 0 ? content.encounters : s.enemies.ConvertAll(n => content.encounters.Find(e => e.enemyName == n));
            return (sim ?? normal).Play(hero, enemies, hands, Runs, s.enemyHp, s.enemyDamage).WinRate;
        }

        [Test]
        public void Classes_AreEvenlyMatched_OnEveryStage()
        {
            foreach (var (stage, gear) in Road)
            {
                int level = defs.Stage(stage).level;
                var beginner = defs.classes.ToDictionary(c => c.id, c => WinRate(Hero(c.id, level, gear), stage, BalanceSimulator.Beginner));
                string all = stage + ": " + string.Join(", ", beginner.Select(b => b.Key + " " + b.Value.ToString("0.00")));
                TestContext.WriteLine(all);
                Assert.LessOrEqual(beginner.Values.Max() - beginner.Values.Min(), 0.17, all);
                Assert.GreaterOrEqual(beginner.Values.Min(), stage == "forest_edge" ? 0.95 : 0.3, "Too hard. " + all);
                foreach (var c in defs.classes)
                    Assert.GreaterOrEqual(WinRate(Hero(c.id, level, gear), stage, BalanceSimulator.Average), 0.85, stage + " " + c.id);
            }
            Assert.LessOrEqual(WinRate(Hero("knight", 11, Road[3].gear), "the_graves", BalanceSimulator.Beginner), 0.75, "The boss must be a challenge");
        }

        [Test]
        public void EasyDifficulty_LetsBeginnersFinish()
        {
            var easy = new BalanceSimulator(content, 0);
            foreach (var (stage, gear) in Road)
                Assert.GreaterOrEqual(WinRate(Hero("ranger", defs.Stage(stage).level, gear), stage, BalanceSimulator.Beginner, easy), 0.85, stage);
        }

        [Test]
        public void EveryStat_IsWorthItsPoints()
        {
            double Mean(StatType? only) => defs.classes.Average(c => WinRate(Hero(c.id, 11, Road[3].gear, only), "the_graves", BalanceSimulator.Beginner));
            var rates = Enum.GetValues(typeof(StatType)).Cast<StatType>().ToDictionary(s => s, s => Mean(s));
            double unspent = defs.classes.Average(c => WinRate(Hero(c.id, 1, Road[3].gear), "the_graves", BalanceSimulator.Beginner)), even = Mean(null);
            string all = "unspent " + unspent.ToString("0.00") + ", even " + even.ToString("0.00") + ", " + string.Join(", ", rates.Select(r => r.Key + " " + r.Value.ToString("0.00")));
            TestContext.WriteLine(all);
            foreach (var r in rates) Assert.Greater(r.Value, unspent + 0.08, all);
            Assert.LessOrEqual(rates.Values.Max() - rates.Values.Min(), 0.22, all);
            Assert.LessOrEqual(rates.Values.Max(), even + 0.1, "One stat beats every mix. " + all);
        }

        [Test]
        public void EverySkill_Helps_AndNoneDominates()
        {
            double With(params SkillData[] skills) => WinRate(new PlayerLoadout { bonusHp = 40, damageMultiplier = 1.2f, skills = skills }, "the_graves", BalanceSimulator.Average);
            double none = With();
            var rates = content.skills.ToDictionary(s => s.skillName, s => With(s));
            string all = "none " + none.ToString("0.00") + ", " + string.Join(", ", rates.Select(r => r.Key + " " + r.Value.ToString("0.00")));
            TestContext.WriteLine(all);
            Assert.Greater(rates.Values.Min(), none + 0.2, all);
            Assert.LessOrEqual(rates.Values.Max() - rates.Values.Min(), 0.35, all);
        }

        [Test]
        public void GearAndLevelsHelp_ButDodgingMattersMore()
        {
            const string stage = "the_graves";
            double early = WinRate(Hero("monk", 3, new string[0]), stage, BalanceSimulator.Average);
            double levels = WinRate(Hero("monk", 11, new string[0]), stage, BalanceSimulator.Average);
            double geared = WinRate(Hero("monk", 11, Road[3].gear), stage, BalanceSimulator.Average);
            TestContext.WriteLine(early + " < " + levels + " < " + geared);
            Assert.Greater(levels, early + 0.1);
            Assert.Greater(geared, levels);
            Assert.Greater(WinRate(Hero("monk", 3, new string[0]), stage, BalanceSimulator.Skilled), WinRate(Hero("monk", 11, Road[3].gear), stage, BalanceSimulator.Beginner));
        }

        [Test]
        public void ShopGear_CostsMore_WhenItIsStronger()
        {
            foreach (var slot in defs.items.Where(i => i.price > 0).GroupBy(i => i.slot))
            {
                var byPrice = slot.OrderBy(i => i.price).ToList();
                for (int i = 1; i < byPrice.Count; i++) Assert.Greater(byPrice[i].power, byPrice[i - 1].power, byPrice[i].displayName);
            }
        }

        [Test]
        public void Potions_HealAShareOfMaxHp()
        {
            var bag = new InventorySystem(content.items);
            var hp = new HealthSystem(200);
            hp.TakeDamage(150);
            Assert.AreEqual(70, bag.Use(content.items.Find(i => i.kind == ItemKind.Heal), hp, new ResourcePool(100, 0)));
        }
    }
}
