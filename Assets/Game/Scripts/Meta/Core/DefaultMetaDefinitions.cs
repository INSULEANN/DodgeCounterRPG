using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// PLACEHOLDER content: every name, number and line of story here is a stand-in to be replaced by the final design.
    /// Skill ids must match SkillData.skillName (an EditMode test checks this).
    /// </summary>
    public static class DefaultMetaDefinitions
    {
        public static MetaDefinitions Create()
        {
            var d = new MetaDefinitions();

            d.classes.Add(Class("knight", "Knight", "Tough and steady.", 6, 8, 4, 4,
                ("Heavy Strike", 1), ("Breaker", 3), ("Counter Blow", 5), ("Crippling Blow", 8)));
            d.classes.Add(Class("ranger", "Ranger", "Quick, wins by many small cuts.", 5, 5, 8, 4,
                ("Quick Combo", 1), ("Rending Slash", 3), ("Counter Blow", 5), ("Crippling Blow", 8)));
            d.classes.Add(Class("monk", "Monk", "Reads the enemy and strikes back.", 5, 6, 5, 6,
                ("Counter Blow", 1), ("Quick Combo", 3), ("Crippling Blow", 5), ("Breaker", 8)));

            d.items.Add(new ItemDefinition { id = "traveler_boots", displayName = "Traveler Boots", rarity = ItemRarity.Common, slot = EquipSlot.Boots, power = 8, price = 300 });
            d.items.Add(new ItemDefinition { id = "heavy_might", displayName = "Heavy Might", rarity = ItemRarity.Epic, slot = EquipSlot.MainHand, power = 37 });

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

            d.narrative.Add(new NarrativeBeat { id = "prologue", title = "Prologue", text = "[placeholder] The camp needs an errand runner.", trigger = BeatTrigger.NewGame });
            d.narrative.Add(new NarrativeBeat { id = "first_road", title = "The First Road", text = "[placeholder] The path out of camp opens.", trigger = BeatTrigger.TotalSteps, threshold = 5000 });
            d.narrative.Add(new NarrativeBeat { id = "first_fight", title = "Drawn Blades", text = "[placeholder] Something waits in the forest.", trigger = BeatTrigger.Level, threshold = 3 });
            d.narrative.Add(new NarrativeBeat { id = "graves_quiet", title = "Quiet Graves", text = "[placeholder] The warden rests.", trigger = BeatTrigger.BossDefeated, targetId = "The Gravewarden" });
            return d;
        }

        private static ClassDefinition Class(string id, string name, string description, int str, int vit, int agi, int foc, params (string skill, int level)[] skills)
        {
            var c = new ClassDefinition { id = id, displayName = name, description = description, baseStats = new[] { str, vit, agi, foc } };
            foreach (var s in skills) c.skills.Add(new SkillUnlock { skillId = s.skill, level = s.level });
            return c;
        }

        private static QuestDefinition Quest(string id, string title, QuestPeriod period, ActivityMetric metric, int target, string track, params Reward[] rewards) =>
            new QuestDefinition { id = id, title = title, period = period, metric = metric, target = target, trackId = track, rewards = new List<Reward>(rewards) };
    }
}
