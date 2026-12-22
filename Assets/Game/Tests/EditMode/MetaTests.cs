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

        [Test]
        public void Leaderboard_RanksBySteps()
        {
            Walk(4000);
            game.SubmitScores();
            game.Leaderboard.Submit(LeaderboardScope.Daily, game.Today, new LeaderboardEntry { playerId = "other", displayName = "Other", steps = 9000 });
            List<LeaderboardEntry> board = null;
            game.Leaderboard.Fetch(LeaderboardScope.Daily, game.Today, 10, r => board = r);
            Assert.AreEqual("Other", board[0].displayName);
            Assert.AreEqual(2, board[1].rank);
            Assert.AreEqual(4000, board[1].steps);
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
        }
    }
}
