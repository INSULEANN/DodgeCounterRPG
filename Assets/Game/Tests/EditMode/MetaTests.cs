using System;
using System.Collections.Generic;
using System.IO;
using DodgeCounter.Data;
using DodgeCounter.Meta;
using NUnit.Framework;

namespace DodgeCounter.Tests
{
    /// <summary>Rules of the RPG / gamification layer, with a clock the test controls.</summary>
    public class MetaTests
    {
        private DateTime now;
        private GameProgress game;

        [SetUp]
        public void SetUp()
        {
            now = new DateTime(2026, 12, 21, 9, 0, 0); // a Monday
            game = New(new PlayerProfile());
            Assert.IsTrue(game.CreateCharacter("Test", "knight"));
        }

        private GameProgress New(PlayerProfile p) => new GameProgress(p, DefaultMetaDefinitions.Create(), new LocalLeaderboardService(), () => now);
        private void Walk(int steps) => game.AddActivity(new ActivitySample { steps = steps, distanceMeters = steps * 0.7, activeSeconds = steps * 0.6 });
        private QuestStatus Quest(string id) => game.Quests.Status(game.Definitions.Quest(id), game.Today);

        [Test]
        public void Reminders_OnceADay_OnlyWhileTheGoalIsOpen()
        {
            var plan = ReminderPlan.Create(game, 19);
            Assert.AreEqual(4, plan.Count, "Today and the next three days");
            for (int i = 0; i < plan.Count; i++) Assert.AreEqual(now.Date.AddDays(i).AddHours(19), plan[i].at);
            StringAssert.Contains("3,000 steps", plan[0].text);
            StringAssert.DoesNotContain("streak", plan[0].title, "There is no streak to lose yet");

            Walk(3000);
            plan = ReminderPlan.Create(game, 19);
            Assert.AreEqual(3, plan.Count, "Today is done");
            StringAssert.Contains("1-day streak", plan[0].title);
            StringAssert.DoesNotContain("streak", plan[1].title, "The day after depends on tomorrow");

            now = now.AddDays(1);
            Walk(100);
            plan = ReminderPlan.Create(game, 19);
            StringAssert.Contains("1-day streak", plan[0].title);
            StringAssert.DoesNotContain("streak", plan[1].title);
            now = now.Date.AddHours(20);
            Assert.AreEqual(now.Date.AddDays(1).AddHours(19), ReminderPlan.Create(game, 19)[0].at, "Never in the past");
            Assert.IsEmpty(ReminderPlan.Create(New(new PlayerProfile()), 19), "Not before there is a character");
        }

        [Test]
        public void Training_IsOfferedOnce_AndNeverToOldSaves()
        {
            Assert.IsTrue(game.NeedsTraining);
            game.FinishTraining();
            Assert.IsFalse(New(UnityEngine.JsonUtility.FromJson<PlayerProfile>(UnityEngine.JsonUtility.ToJson(game.Profile))).NeedsTraining);
            Assert.IsFalse(New(new PlayerProfile { clearedStages = new List<string> { "forest_edge" } }).NeedsTraining);
        }

        [Test]
        public void DailyQuest_CompletesClaimsOnce_AndResetsNextDay()
        {
            Assert.IsFalse(game.ClaimQuest("steps_3k"));
            Walk(3000);
            Assert.IsTrue(game.ClaimQuest("steps_3k"));
            Assert.IsFalse(game.ClaimQuest("steps_3k"), "No double claim");
            Assert.AreEqual(50, game.Profile.coins);
            now = now.AddDays(1);
            Assert.AreEqual(0, Quest("steps_3k").progress);
            Assert.IsFalse(Quest("steps_3k").claimed);
        }

        [Test]
        public void Run_CountsOnlyBetweenStartAndStop_AndIsSaved()
        {
            Walk(500);
            Assert.IsTrue(game.Run.Start());
            Assert.IsFalse(game.Run.Start(), "Already running");
            now = now.AddMinutes(10);
            Walk(1000);
            Assert.AreEqual(600, game.Run.Seconds, 0.01);
            Assert.AreEqual(600 / 0.7, game.Run.SecondsPerKm, 0.5);

            Assert.IsTrue(game.Run.Pause());
            now = now.AddMinutes(30);
            Walk(200);
            Assert.AreEqual(1000, game.Run.Steps, "Steps during a pause count for the day, not the run");
            Assert.IsTrue(game.Run.Resume());
            now = now.AddMinutes(5);
            Walk(400);

            var run = game.FinishRun(out bool saved);
            Assert.IsTrue(saved);
            Assert.AreEqual(900, run.seconds, 0.01, "The pause is not run time");
            Assert.AreEqual(1400, run.steps);
            Assert.AreEqual(980, run.distanceMeters, 0.01);
            Assert.AreEqual(2100, game.Activity.Day(game.Today).steps, "Every step counts once for the day");
            Assert.AreEqual(1, UnityEngine.JsonUtility.FromJson<PlayerProfile>(UnityEngine.JsonUtility.ToJson(game.Profile)).runs.Count);

            Assert.IsTrue(game.Run.Start(), "A new run starts from zero");
            Assert.AreEqual(0, game.Run.Steps);
            game.FinishRun(out saved);
            Assert.IsFalse(saved, "A run without steps is not kept");
            Assert.AreEqual(1, game.Profile.runs.Count);
        }

        [Test]
        public void Gear_EquipsRemoves_AndSignalsWhatCanBeImproved()
        {
            var c = game.Character;
            Assert.IsFalse(c.CanImproveBuild, "A new knight has nothing to spend");
            Assert.IsFalse(c.CanFillGearSlot);
            Assert.IsFalse(c.EquipItem("traveler_boots"), "Not owned");

            c.AddItem("traveler_boots", 1);
            Assert.IsTrue(c.CanFillGearSlot);
            int power = c.CombatPower;
            Assert.IsTrue(c.EquipItem("traveler_boots"));
            Assert.AreEqual(power + 8, c.CombatPower);
            Assert.AreEqual("traveler_boots", c.EquippedIn(EquipSlot.Boots).id);
            Assert.IsNull(c.EquippedIn(EquipSlot.MainHand));
            Assert.IsFalse(c.CanFillGearSlot);
            Assert.IsTrue(c.UnequipItem("traveler_boots"));
            Assert.AreEqual(power, c.CombatPower);
            Assert.AreEqual(1, c.ItemCount("traveler_boots"), "Still owned");

            c.AddExp(CharacterSystem.ExpToNext(1));
            Assert.IsTrue(c.CanImproveBuild, "Stat points");
            while (c.AssignStat(StatType.Focus)) { }
            Assert.IsFalse(c.CanImproveBuild);
            c.AddExp(CharacterSystem.ExpToNext(2));
            while (c.AssignStat(StatType.Focus)) { }
            Assert.IsTrue(c.CanImproveBuild, "Breaker unlocked at level 3 and a slot is free");
            Assert.IsTrue(c.EquipSkill("Breaker"));
            Assert.IsFalse(c.CanImproveBuild);
            Assert.AreEqual(now.Date, GameCalendar.Date(game.Today));
        }

        /// <summary>A phone with step history. Answers when told to.</summary>
        private class FakePhone : IPedometer
        {
            public readonly List<(DateTime at, int steps)> walked = new List<(DateTime, int)>();
            public readonly Queue<Action> answers = new Queue<Action>();
            public bool fail;
            public bool IsReady => true;
            public void Query(DateTime from, DateTime to, Action<PedometerReading> done) => answers.Enqueue(() =>
            {
                int total = 0;
                foreach (var w in walked) if (w.at >= from && w.at < to) total += w.steps;
                done(new PedometerReading { ok = !fail, steps = total, distanceMeters = total * 0.7 });
            });
            public void Answer() { while (answers.Count > 0) answers.Dequeue()(); }
        }

        [Test]
        public void Pedometer_CatchesUpAfterLock_OncePerStep_OnTheRightDay()
        {
            var phone = new FakePhone();
            phone.walked.Add((now.AddHours(-1), 700)); // before the game was installed
            var sync = new PedometerSync(game, phone);
            sync.Resume();
            phone.Answer();
            Assert.AreEqual(0, game.Activity.TotalSteps);

            Assert.IsTrue(game.Run.Start());
            phone.walked.Add((now.AddMinutes(10), 4000));
            now = now.AddMinutes(40); // locked all this time
            sync.Resume();
            bool stopped = false;
            sync.Then(() => stopped = true);
            Assert.IsFalse(stopped, "STOP waits for the phone's answer");
            phone.Answer();
            Assert.IsTrue(stopped);
            Assert.AreEqual(4000, game.Run.Steps);
            Assert.AreEqual(2800, game.Run.DistanceMeters, 0.01);
            Assert.AreEqual(2200, game.Activity.Day(game.Today).activeSeconds, 1);
            game.Run.Pause();
            sync.Tick();
            phone.Answer();
            Assert.AreEqual(4000, game.Activity.Day(game.Today).steps, "Never counted twice");

            int monday = game.Today;
            phone.walked.Add((now.AddHours(5), 500));
            phone.walked.Add((now.AddDays(1), 3000));
            phone.walked.Add((now.AddDays(2), 3500));
            now = now.AddDays(2).AddHours(1);
            sync = new PedometerSync(New(game.Profile), phone); // the game was closed for two days
            sync.Resume();
            phone.Answer();
            Assert.AreEqual(4500, game.Activity.Day(monday).steps);
            Assert.AreEqual(3000, game.Activity.Day(monday + 1).steps);
            Assert.AreEqual(3500, game.Activity.Day(monday + 2).steps);
            Assert.AreEqual(3, game.Profile.streakCount, "Days are credited in order");
        }

        [Test]
        public void Pedometer_NoAnswerOrError_DoesNotBlockTheRun()
        {
            var phone = new FakePhone();
            var sync = new PedometerSync(game, phone);
            bool done = false;
            sync.Then(() => done = true);
            now = now.AddSeconds(6);
            sync.Tick();
            Assert.IsTrue(done, "Gives up waiting");
            phone.fail = true;
            done = false;
            sync.Then(() => done = true);
            phone.Answer();
            Assert.IsTrue(done);
            phone.fail = false;
            phone.walked.Add((now, 100));
            now = now.AddSeconds(5);
            sync.Tick();
            phone.Answer();
            Assert.AreEqual(100, game.Activity.TotalSteps, "Recovers");
        }

        [Test]
        public void ActiveRun_SurvivesRestart_AndAForgottenOnePauses()
        {
            game.Run.Start();
            now = now.AddMinutes(10);
            Walk(1000);
            game.Run.Touch();
            var saved = UnityEngine.JsonUtility.FromJson<PlayerProfile>(UnityEngine.JsonUtility.ToJson(game.Profile));
            now = now.AddMinutes(20);
            game = New(saved);
            Assert.IsFalse(game.Run.Touch());
            Assert.AreEqual(RunState.Running, game.Run.State);
            Assert.AreEqual(1800, game.Run.Seconds, 0.01);
            Assert.AreEqual(1000, game.Run.Steps);

            now = now.AddHours(9);
            Assert.IsTrue(game.Run.Touch(), "Forgotten");
            Assert.AreEqual(RunState.Paused, game.Run.State);
            Assert.AreEqual(1800, game.Run.Seconds, 0.01, "Paused when it was last seen");
        }

        [Test]
        public void Calories_UseBodyData_OrAnAverage()
        {
            // 1 hour at 5 km/h.
            var walk = new ActivitySample { steps = 6600, distanceMeters = 5000, activeSeconds = 3600 };
            Assert.AreEqual(264, CalorieModel.Estimate(new BodyData(), walk), 0.01, "Average without body data");
            var body = new BodyData { age = 21, weightKg = 60, heightCm = 165 };
            // Resting (600 + 1031.25 - 105 - 78) / 1440 = 1.0057 kcal/min; 60 + 0.1 * 5000 / 3.5 = 202.86 MET-minutes.
            Assert.AreEqual(204.0, CalorieModel.Estimate(body, walk), 0.1);
            var run = new ActivitySample { steps = 9600, distanceMeters = 10000, activeSeconds = 3600 };
            Assert.AreEqual(635.0, CalorieModel.Estimate(body, run), 0.2, "Running costs more per metre");
            Assert.Greater(CalorieModel.Estimate(new BodyData { age = 21, weightKg = 90, heightCm = 165 }, walk), 204);
            Assert.Less(CalorieModel.Estimate(new BodyData { age = 60, weightKg = 60, heightCm = 165 }, walk), 204);
            Assert.IsFalse(new BodyData { age = 21, weightKg = 600, heightCm = 165 }.IsComplete);

            game.SetBody(body);
            game.Run.Start();
            game.AddActivity(walk);
            Assert.AreEqual(204.0, game.Run.Calories, 0.1);
            Assert.AreEqual(204.0, game.Activity.Day(game.Today).calories, 0.1);
        }

        [Test]
        public void Shop_TakesCoins_SellsEquipmentOnce_AndStocksEverySlot()
        {
            var c = game.Character;
            game.Profile.coins = 249;
            Assert.IsFalse(c.Buy("training_sword"), "Too few coins");
            game.Profile.coins = 600;
            Assert.IsTrue(c.Buy("training_sword"));
            Assert.AreEqual(350, game.Profile.coins);
            Assert.IsFalse(c.Buy("training_sword"), "Already owned");
            Assert.IsFalse(c.Buy("heavy_might"), "A quest reward, not for sale");
            Assert.AreEqual(350, game.Profile.coins, "Refusals are free");

            var ids = new HashSet<string>();
            foreach (var item in game.Definitions.items) Assert.IsTrue(ids.Add(item.id), "Duplicate id " + item.id);
            foreach (EquipSlot slot in Enum.GetValues(typeof(EquipSlot)))
                if (slot != EquipSlot.None) Assert.IsTrue(game.Definitions.items.Exists(i => i.slot == slot && i.price > 0), "Nothing for sale: " + slot);
        }

        [Test]
        public void WeeklyQuest_SumsTheWeek_AndResetsOnMonday()
        {
            Walk(16000);
            now = now.AddDays(6); // Sunday
            Walk(16000);
            Assert.IsTrue(Quest("week_30k").CanClaim);
            now = now.AddDays(1);
            Assert.AreEqual(0, Quest("week_30k").progress);
        }

        [Test]
        public void BonusChest_NeedsFourOtherDailyClaims()
        {
            Walk(10000); // 100 active minutes
            foreach (var id in new[] { "steps_3k", "steps_6k", "steps_10k" }) Assert.IsTrue(game.ClaimQuest(id), id);
            Assert.IsFalse(game.ClaimQuest("bonus_chest"));
            Assert.IsTrue(game.ClaimQuest("active_20"));
            Assert.IsTrue(game.ClaimQuest("bonus_chest"));
        }

        [Test]
        public void Streak_GrowsDaily_AndBreaksAfterAMissedDay()
        {
            for (int i = 0; i < 3; i++) { Walk(3000); now = now.AddDays(1); }
            Assert.AreEqual(3, game.Streak.Current(game.Today), "Alive until today ends");
            now = now.AddDays(1);
            Assert.AreEqual(0, game.Streak.Current(game.Today));
            Walk(3000);
            Assert.AreEqual(1, game.Streak.Current(game.Today));
            Assert.AreEqual(3, game.Profile.streakBest);
        }

        [Test]
        public void LevelUp_GivesStatPoints_UnlocksSkillsAndCombat()
        {
            Assert.IsFalse(game.Character.CombatUnlocked);
            Assert.IsFalse(game.Character.EquipSkill("Breaker"));
            game.Character.AddExp(CharacterSystem.ExpToNext(1) + CharacterSystem.ExpToNext(2) + 5);
            Assert.AreEqual(3, game.Profile.level);
            Assert.AreEqual(5, game.Profile.exp);
            Assert.AreEqual(6, game.Profile.statPoints);
            Assert.IsTrue(game.Character.CombatUnlocked);
            Assert.IsTrue(game.Character.EquipSkill("Breaker"));
            Assert.IsFalse(game.Character.EquipSkill("Breaker"), "Already equipped");
        }

        [Test]
        public void Equipment_NeedsOwnership_AndRaisesCombatPower()
        {
            Assert.IsFalse(game.Character.EquipItem("heavy_might"));
            int before = game.Character.CombatPower;
            game.Character.AddItem("heavy_might", 1);
            Assert.IsTrue(game.Character.EquipItem("heavy_might"));
            Assert.AreEqual(before + 37, game.Character.CombatPower);
        }

        [Test]
        public void Narrative_UnlocksOnce_PerTrigger()
        {
            var seen = new List<string>();
            game.Narrative.BeatUnlocked += b => seen.Add(b.id);
            Assert.Contains("prologue", game.Profile.unlockedBeats);
            Walk(5000);
            Walk(10);
            game.RecordVictory("The Gravewarden", true, null);
            CollectionAssert.AreEqual(new[] { "first_road", "graves_quiet" }, seen);
        }

        [Test]
        public void Gps_CountsWalking_RejectsVehiclesAndBadFixes()
        {
            const double metre = 1.0 / 111195.0; // degrees of latitude
            var gps = new GpsDistanceFilter();
            Assert.AreEqual(0, gps.Add(13.73, 100.56, 5, 0));
            Assert.AreEqual(14, gps.Add(13.73 + 14 * metre, 100.56, 5, 10), 0.1);
            Assert.AreEqual(0, gps.Add(13.73 + 214 * metre, 100.56, 5, 20), "20 m/s is a vehicle");
            Assert.AreEqual(0, gps.Add(13.73 + 230 * metre, 100.56, 80, 30), "Inaccurate fix");
        }

        private void FinishRun(double meters, double moving, double onTheClock)
        {
            game.Run.Start();
            game.AddActivity(new ActivitySample { steps = (int)meters, distanceMeters = meters, activeSeconds = moving });
            now = now.AddSeconds(onTheClock);
            game.FinishRun(out _);
        }

        [Test]
        public void Ranking_TakesTheBestRunOfThePeriod()
        {
            FinishRun(3000, 1200, 1300);
            FinishRun(2000, 900, 8000); // left on by mistake
            int Best(LeaderboardMetric m, LeaderboardScope s) => game.Ranking.Best(game.Ranking.Board(m, s, game.Today));
            Assert.AreEqual(3000, Best(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily), "The best run, not the sum");
            Assert.AreEqual(1200, Best(LeaderboardMetric.LongestRun, LeaderboardScope.Daily), "Time moving");
            now = now.AddDays(1);
            FinishRun(1000, 400, 500);
            Assert.AreEqual(1000, Best(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily));
            Assert.AreEqual(3000, Best(LeaderboardMetric.FarthestRun, LeaderboardScope.Weekly));
            now = now.AddDays(7);
            Assert.AreEqual(0, Best(LeaderboardMetric.FarthestRun, LeaderboardScope.Weekly));
            Assert.AreEqual(3000, Best(LeaderboardMetric.FarthestRun, LeaderboardScope.AllTime));

            var other = New(new PlayerProfile { seasonStartDay = game.Today - 3 });
            Assert.AreEqual(game.Ranking.Period(LeaderboardScope.Season, game.Today), other.Ranking.Period(LeaderboardScope.Season, game.Today), "Everyone shares the ranking season");
        }

        [Test]
        public void Ranking_LocalBoard_SharesRanksAndPaysNothing()
        {
            FinishRun(3000, 1200, 1300);
            game.SubmitScores();
            var board = game.Ranking.Board(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily, game.Today);
            foreach (var (id, value) in new[] { ("a", 9000), ("b", 3000), ("c", 10) })
                game.Leaderboard.Submit(new LeaderboardEntry { playerId = id, displayName = id }, new List<LeaderboardScore> { new LeaderboardScore { board = board, value = value } }, null);
            LeaderboardPage page = null;
            game.Leaderboard.Fetch(board, 10, p => page = p);
            Assert.AreEqual("a", page.entries[0].displayName);
            CollectionAssert.AreEqual(new[] { 1, 2, 2, 4 }, page.entries.ConvertAll(e => e.rank));
            Assert.IsTrue(page.me.isMe);
            now = now.AddDays(1);
            Assert.IsFalse(game.ClaimRankReward(board, page), "No server, no rank rewards");
        }

        [Test]
        public void Stages_OpenInOrder_AndPayOnce()
        {
            var d = game.Definitions;
            StageDefinition edge = d.Stage("forest_edge"), ash = d.Stage("ash_road");
            Assert.IsNull(game.Stages.Next);
            Assert.IsTrue(game.Stages.NeedsSteps(edge));
            game.Character.AddExp(CharacterSystem.ExpToNext(1) + CharacterSystem.ExpToNext(2));
            Assert.AreEqual(edge, game.Stages.Next);
            Assert.AreEqual("Clear Forest Edge", game.Stages.Need(ash));
            Assert.IsTrue(game.ClearStage("forest_edge"));
            Assert.AreEqual(150, game.Profile.coins);
            Assert.IsFalse(game.ClearStage("forest_edge"));
            Assert.AreEqual(150, game.Profile.coins);
            Assert.IsTrue(game.Stages.NeedsSteps(ash));
            Walk(ash.requiredSteps);
            Assert.IsTrue(game.Stages.IsOpen(ash));
        }

        [Test]
        public void ReplayedFights_PayThreeTimesADay_FirstClearsAlways()
        {
            var pay = new[] { Reward.Of(RewardKind.Coins, 10) };
            void Fight(int enemies = 1)
            {
                game.StartFight();
                for (int i = 0; i < enemies; i++) game.RecordVictory("Hollow Brawler", false, pay);
            }

            Fight();
            Assert.AreEqual(2, game.FightRewardsLeft);
            Assert.IsTrue(game.ClearStage("forest_edge"));
            Assert.AreEqual(3, game.FightRewardsLeft, "A first clear is free");
            int coins = game.Profile.coins;
            Fight(4);
            Assert.AreEqual(coins + 40, game.Profile.coins, "Every enemy of a paid fight pays");
            Assert.AreEqual(2, game.FightRewardsLeft, "One fight, however many enemies");
            Fight();
            Fight();
            Assert.AreEqual(0, game.FightRewardsLeft);
            Fight();
            Assert.IsFalse(game.ClearStage("forest_edge"));
            Assert.AreEqual(coins + 60, game.Profile.coins, "The fourth replay pays nothing");
            Assert.AreEqual(8, game.Activity.Day(game.Today).battlesWon, "It still counts as a win");

            Fight(2); // a new stage after the limit
            Assert.AreEqual(coins + 60, game.Profile.coins);
            Assert.IsTrue(game.ClearStage("ash_road"));
            Assert.AreEqual(coins + 60 + 20 + 250, game.Profile.coins, "A first clear pays in full");
            now = now.AddDays(1);
            Assert.AreEqual(3, game.FightRewardsLeft);
        }

        [Test]
        public void Cosmetics_MustBeEarned()
        {
            Assert.IsFalse(game.ChooseCosmetic("title_first_steps"));
            Assert.AreEqual("banner_castle", game.Cosmetics.Banner.id);
            FinishRun(500, 300, 300);
            Assert.IsTrue(game.ChooseCosmetic("title_first_steps"));
            Assert.AreEqual("First Steps", game.Cosmetics.Title.displayName);
            Assert.IsTrue(game.ChooseCosmetic("title_first_steps"));
            Assert.IsNull(game.Cosmetics.Title, "A second tap takes it off");
        }

        [Test]
        public void Gear_WorksInFights_WithinLimits()
        {
            double damage = GearEffects.DamagePercent(game.Character), window = GearEffects.WindowPercent(game.Character);
            int hp = GearEffects.BonusHp(game.Character);
            double counter = GearEffects.CounterPercent(game.Character);
            foreach (var id in new[] { "heavy_might", "iron_shield", "chain_mail", "swift_boots" })
            {
                game.Character.AddItem(id, 1);
                game.Character.EquipItem(id);
            }
            Assert.AreEqual(damage + 37, GearEffects.DamagePercent(game.Character), 0.001);
            Assert.AreEqual(hp + 34, GearEffects.BonusHp(game.Character));
            Assert.AreEqual(window + 4.5, GearEffects.WindowPercent(game.Character), 0.001);
            Assert.AreEqual(counter + 36, GearEffects.CounterPercent(game.Character), 0.001, "Swift boots are worth 9 Agility");
            game.Profile.assignedStats[(int)StatType.Agility] = 500;
            Assert.AreEqual(GearEffects.MaxWindowPercent, GearEffects.WindowPercent(game.Character));
        }

        [Test]
        public void Save_RoundTrips_AndFallsBackToBackup()
        {
            string dir = Path.Combine(Path.GetTempPath(), "dc_meta_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "profile.json");
                var store = new ProfileStore(file);
                Walk(3000);
                game.ClaimQuest("steps_3k");
                store.Save(game.Profile);
                store.Save(game.Profile);
                var again = New(store.Load());
                Assert.AreEqual("knight", again.Profile.classId);
                Assert.AreEqual(3000, again.Activity.Day(again.Today).steps);
                Assert.IsTrue(again.Quests.Status(again.Definitions.Quest("steps_3k"), again.Today).claimed);

                File.WriteAllText(file, "{ broken");
                UnityEngine.TestTools.LogAssert.ignoreFailingMessages = true;
                Assert.AreEqual("knight", store.Load().classId);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Test]
        public void Definitions_ReferToRealSkillsItemsAndBosses()
        {
            var content = DefaultContent.Create();
            var defs = game.Definitions;
            foreach (var c in defs.classes)
            foreach (var s in c.skills)
                Assert.IsTrue(content.skills.Exists(k => k.skillName == s.skillId), c.id + ": " + s.skillId);
            foreach (var q in defs.quests)
            foreach (var r in q.rewards)
                if (r.kind == RewardKind.Item) Assert.IsNotNull(defs.Item(r.itemId), q.id);
            foreach (var b in defs.narrative)
                if (b.trigger == BeatTrigger.BossDefeated) Assert.IsTrue(content.encounters.Exists(e => e.enemyName == b.targetId), b.id);
            foreach (var st in defs.stages)
            {
                foreach (var name in st.enemies) Assert.IsTrue(content.encounters.Exists(e => e.enemyName == name), st.id + ": " + name);
                if (st.requiredStage != "") Assert.IsNotNull(defs.Stage(st.requiredStage), st.id);
                CollectionAssert.Contains(defs.mapOrder, st.id);
            }
            foreach (var b in defs.narrative) CollectionAssert.Contains(defs.mapOrder, b.id);
            foreach (var c in defs.cosmetics)
                if (c.goal == CosmeticGoal.StageCleared) Assert.IsNotNull(defs.Stage(c.stageId), c.id);
        }
    }
}
