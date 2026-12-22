using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// PLACEHOLDER content: names and story are stand-ins to be replaced by the final design.
    /// Class stats, gear power and stage strength are tuned with Tests/EditMode/BalanceTests.
    /// Skill ids must match SkillData.skillName (an EditMode test checks this).
    /// </summary>
    public static class DefaultMetaDefinitions
    {
        public static MetaDefinitions Create()
        {
            var d = new MetaDefinitions();

            d.classes.Add(Class("knight", "Knight", "Tough and steady.", 6, 7, 4, 5,
                ("Heavy Strike", 1), ("Breaker", 3), ("Counter Blow", 5), ("Crippling Blow", 8)));
            d.classes.Add(Class("ranger", "Ranger", "Quick, wins by many small cuts.", 5, 6, 7, 4,
                ("Quick Combo", 1), ("Rending Slash", 3), ("Counter Blow", 5), ("Crippling Blow", 8)));
            d.classes.Add(Class("monk", "Monk", "Reads the enemy and strikes back.", 5, 6, 5, 6,
                ("Counter Blow", 1), ("Quick Combo", 3), ("Crippling Blow", 5), ("Breaker", 8)));

            d.items.Add(new ItemDefinition { id = "traveler_boots", displayName = "Traveler Boots", rarity = ItemRarity.Common, slot = EquipSlot.Boots, power = 8, price = 300 });
            d.items.Add(new ItemDefinition { id = "heavy_might", displayName = "Heavy Might", rarity = ItemRarity.Epic, slot = EquipSlot.MainHand, power = 37 });
            // Shop goods. A full day of quests pays about 330 coins.
            d.items.Add(Item("training_sword", "Training Sword", ItemRarity.Common, EquipSlot.MainHand, 6, 250));
            d.items.Add(Item("iron_sword", "Iron Sword", ItemRarity.Rare, EquipSlot.MainHand, 16, 900));
            d.items.Add(Item("wooden_shield", "Wooden Shield", ItemRarity.Common, EquipSlot.OffHand, 6, 250));
            d.items.Add(Item("iron_shield", "Iron Shield", ItemRarity.Rare, EquipSlot.OffHand, 16, 900));
            d.items.Add(Item("padded_vest", "Padded Vest", ItemRarity.Common, EquipSlot.Armor, 8, 300));
            d.items.Add(Item("chain_mail", "Chain Mail", ItemRarity.Rare, EquipSlot.Armor, 18, 1000));
            d.items.Add(Item("swift_boots", "Swift Boots", ItemRarity.Rare, EquipSlot.Boots, 18, 1000));

            // Exploration track: 3k / 6k / 10k steps.
            d.quests.Add(Quest("steps_3k", "Walk 3,000 steps", QuestPeriod.Daily, ActivityMetric.Steps, 3000, "exploration", Reward.Of(RewardKind.Exp, 60), Reward.Of(RewardKind.Coins, 50)));
            d.quests.Add(Quest("steps_6k", "Walk 6,000 steps", QuestPeriod.Daily, ActivityMetric.Steps, 6000, "exploration", Reward.Of(RewardKind.Exp, 90), Reward.Of(RewardKind.Coins, 80)));
            d.quests.Add(Quest("steps_10k", "Walk 10,000 steps", QuestPeriod.Daily, ActivityMetric.Steps, 10000, "exploration", Reward.Of(RewardKind.Exp, 140), Reward.Of(RewardKind.MaxStamina, 1)));
            // Training track: 20 / 40 / 60 active minutes.
            d.quests.Add(Quest("active_20", "Move for 20 minutes", QuestPeriod.Daily, ActivityMetric.ActiveMinutes, 20, "training", Reward.Of(RewardKind.Exp, 60), Reward.Of(RewardKind.Power, 1)));
            d.quests.Add(Quest("active_40", "Move for 40 minutes", QuestPeriod.Daily, ActivityMetric.ActiveMinutes, 40, "training", Reward.Of(RewardKind.Exp, 90)));
            d.quests.Add(Quest("active_60", "Move for 60 minutes", QuestPeriod.Daily, ActivityMetric.ActiveMinutes, 60, "training", Reward.Of(RewardKind.Exp, 140)));
            d.quests.Add(Quest("bonus_chest", "Bonus Chest: claim 4 daily quests", QuestPeriod.Daily, ActivityMetric.QuestsClaimed, 4, "", Reward.Of(RewardKind.Coins, 200)));

            d.quests.Add(Quest("week_30k", "Walk 30,000 steps this week", QuestPeriod.Weekly, ActivityMetric.Steps, 30000, "", Reward.Of(RewardKind.Coins, 500), Reward.OfItem("traveler_boots")));
            d.quests.Add(Quest("week_battles", "Win 5 battles this week", QuestPeriod.Weekly, ActivityMetric.BattlesWon, 5, "", Reward.Of(RewardKind.Exp, 250)));
            d.quests.Add(Quest("season_150k", "Walk 150,000 steps this season", QuestPeriod.Season, ActivityMetric.Steps, 150000, "", Reward.OfItem("heavy_might")));

            // DRAFT story, to be replaced or approved by the author.
            Beat(d, "prologue", "Prologue", "The old camp has lost its runners, and the road beyond the gate has gone silent. You are given worn boots and one task: keep moving. Every step you take wakes the road a little.", BeatTrigger.NewGame);
            Beat(d, "first_road", "The First Road", "Past the gate the path remembers your feet. Lanterns that were cold for years begin to glow. Someone in the forest has noticed the light.", BeatTrigger.TotalSteps, 5000);
            Beat(d, "first_fight", "Drawn Blades", "Your legs are strong enough now to stand your ground. A hollow shape waits between the trees. Watch its shoulders: they move before the blow does.", BeatTrigger.Level, 3);
            Beat(d, "graves_quiet", "Quiet Graves", "The Gravewarden kneels, and the bells stop. It was never guarding the dead. It was waiting for someone who would keep walking.", BeatTrigger.BossDefeated, 0, "The Gravewarden");

            // Steps are counted since the first day, about 7,000 a day over a 4-week season.
            d.stages.Add(Stage("forest_edge", "Forest Edge", "A single hollow fighter guards the path.", 3, 1.6f, 1.7f, 0, "", new[] { "Hollow Brawler" }, Reward.Of(RewardKind.Coins, 150), Reward.Of(RewardKind.Exp, 80)));
            d.stages.Add(Stage("ash_road", "Ash Road", "Raiders strike fast where the trees have burned.", 5, 1.9f, 1.8f, 20000, "forest_edge", new[] { "Hollow Brawler", "Ash Raider" }, Reward.Of(RewardKind.Coins, 250), Reward.Of(RewardKind.MaxStamina, 2)));
            d.stages.Add(Stage("veiled_pass", "Veiled Pass", "Nothing here attacks when it seems to.", 8, 2.2f, 1.8f, 45000, "ash_road", new[] { "Ash Raider", "Veil Trickster" }, Reward.Of(RewardKind.Coins, 350), Reward.Of(RewardKind.Exp, 200)));
            d.stages.Add(Stage("the_graves", "The Graves", "The warden of this place does not sleep.", 11, 2.0f, 1.6f, 80000, "veiled_pass", new[] { "The Gravewarden" }, Reward.Of(RewardKind.Coins, 600), Reward.Of(RewardKind.Power, 10)));
            d.stages.Add(Stage("long_night", "The Long Night", "Everything you have met, one after another.", 13, 2.1f, 1.5f, 120000, "the_graves", new string[0], Reward.Of(RewardKind.Coins, 1000), Reward.Of(RewardKind.Power, 15)));
            d.mapOrder.AddRange(new[] { "prologue", "first_road", "first_fight", "forest_edge", "ash_road", "veiled_pass", "the_graves", "graves_quiet", "long_night" });

            Title(d, "title_first_steps", "First Steps", CosmeticGoal.RunsFinished, 1);
            Title(d, "title_wayfarer", "Wayfarer", CosmeticGoal.TotalSteps, 50000);
            Title(d, "title_unbroken", "Unbroken", CosmeticGoal.BestStreak, 7);
            Title(d, "title_long_runner", "Long Runner", CosmeticGoal.FarthestRunMeters, 5000);
            Title(d, "title_blade", "Tested Blade", CosmeticGoal.BattlesWon, 10);
            Title(d, "title_warden", "Warden's Rest", CosmeticGoal.StageCleared, 0, "the_graves");
            Banner(d, "banner_castle", "Castle Road", "road", "FFFFFF", CosmeticGoal.Free, 0);
            Banner(d, "banner_camp", "Night Camp", "camp", "FFFFFF", CosmeticGoal.Level, 3);
            Banner(d, "banner_dusk", "Dusk Road", "road", "F0A080", CosmeticGoal.BestStreak, 3);
            Banner(d, "banner_moon", "Moonlit Road", "road", "7080C0", CosmeticGoal.TotalSteps, 30000);
            Banner(d, "banner_ember", "Ember Camp", "camp", "FFA070", CosmeticGoal.StageCleared, 0, "ash_road");
            Banner(d, "banner_grave", "Quiet Graves", "camp", "80B090", CosmeticGoal.StageCleared, 0, "the_graves");

            RankReward(d, LeaderboardScope.Daily, 1, 100);
            RankReward(d, LeaderboardScope.Daily, 10, 40);
            RankReward(d, LeaderboardScope.Weekly, 1, 400);
            RankReward(d, LeaderboardScope.Weekly, 10, 200);
            RankReward(d, LeaderboardScope.Weekly, 50, 80);
            RankReward(d, LeaderboardScope.Season, 1, 1500);
            RankReward(d, LeaderboardScope.Season, 10, 800);
            RankReward(d, LeaderboardScope.Season, 50, 300);
            return d;
        }

        private static ClassDefinition Class(string id, string name, string description, int str, int vit, int agi, int foc, params (string skill, int level)[] skills)
        {
            var c = new ClassDefinition { id = id, displayName = name, description = description, baseStats = new[] { str, vit, agi, foc } };
            foreach (var s in skills) c.skills.Add(new SkillUnlock { skillId = s.skill, level = s.level });
            return c;
        }

        private static void Beat(MetaDefinitions d, string id, string title, string text, BeatTrigger trigger, int threshold = 0, string target = "") =>
            d.narrative.Add(new NarrativeBeat { id = id, title = title, text = text, trigger = trigger, threshold = threshold, targetId = target });

        private static StageDefinition Stage(string id, string title, string text, int level, float enemyHp, float enemyDamage, int steps, string after, string[] enemies, params Reward[] firstClear) =>
            new StageDefinition { id = id, title = title, text = text, level = level, enemyHp = enemyHp, enemyDamage = enemyDamage, requiredSteps = steps, requiredStage = after, enemies = new List<string>(enemies), firstClear = new List<Reward>(firstClear) };

        private static void Title(MetaDefinitions d, string id, string name, CosmeticGoal goal, int target, string stage = "") =>
            d.cosmetics.Add(new CosmeticDefinition { id = id, displayName = name, kind = CosmeticKind.Title, goal = goal, target = target, stageId = stage });

        private static void Banner(MetaDefinitions d, string id, string name, string art, string tint, CosmeticGoal goal, int target, string stage = "") =>
            d.cosmetics.Add(new CosmeticDefinition { id = id, displayName = name, kind = CosmeticKind.Banner, art = art, tint = tint, goal = goal, target = target, stageId = stage });

        private static void RankReward(MetaDefinitions d, LeaderboardScope scope, int maxRank, int coins) =>
            d.rankRewards.Add(new RankRewardDefinition { scope = scope, maxRank = maxRank, rewards = new List<Reward> { Reward.Of(RewardKind.Coins, coins) } });

        private static ItemDefinition Item(string id, string name, ItemRarity rarity, EquipSlot slot, int power, int price) =>
            new ItemDefinition { id = id, displayName = name, rarity = rarity, slot = slot, power = power, price = price };

        private static QuestDefinition Quest(string id, string title, QuestPeriod period, ActivityMetric metric, int target, string track, params Reward[] rewards) =>
            new QuestDefinition { id = id, title = title, period = period, metric = metric, target = target, trackId = track, rewards = new List<Reward>(rewards) };
    }
}
