using System;
using System.Collections.Generic;
using System.IO;
using System.Xml;
using DodgeCounter.EditorTools;
using DodgeCounter.Meta;
using NUnit.Framework;

namespace DodgeCounter.Tests
{
    /// <summary>Accounts and the online ranking against FakeServer.</summary>
    public class OnlineTests
    {
        private string file;
        private DateTime utc;
        private FakeServer server;
        private AccountService account;
        private string error;

        [SetUp]
        public void SetUp()
        {
            file = Path.Combine(Path.GetTempPath(), "dc_account_" + Guid.NewGuid().ToString("N") + ".json");
            utc = new DateTime(2026, 12, 21, 9, 0, 0);
            server = new FakeServer();
            account = server.Connect(file, () => utc);
        }

        [TearDown]
        public void TearDown() => File.Delete(file);

        private void LogIn(string email = "a@test", string password = "password-a") => account.LogIn(email, password, e => error = e);

        private GameProgress Game(PlayerProfile p = null)
        {
            var game = new GameProgress(p ?? new PlayerProfile(), DefaultMetaDefinitions.Create(), new OnlineLeaderboard(account, () => true), () => utc);
            game.CreateCharacter("Test", "knight");
            return game;
        }

        [Test]
        public void SignUp_ConfirmByLink_ChooseName_StayLoggedIn_LogOut()
        {
            server.confirmEmails = true;
            server.Add("b@test", "password-b", "Taken");
            bool mail = false;
            account.SignUp("a@test", "short", (e, m) => error = e);
            StringAssert.Contains("8", error);
            Assert.IsEmpty(server.log, "Refused before anything is sent");
            account.SignUp(" a@test ", "password-a", (e, m) => { error = e; mail = m; });
            Assert.AreEqual("", error);
            Assert.IsTrue(mail);
            LogIn();
            StringAssert.Contains("email", error);

            account = server.Connect(file, () => utc); // the game was closed while the email was read
            var kind = AccountLink.Provider;
            account.LinkOpened += (k, e) => { kind = k; error = e; };
            string link = server.LinkFor(server.users.Find(u => u.email == "a@test"));
            account.HandleLink(link);
            Assert.AreEqual("", error);
            Assert.AreEqual(AccountLink.SignUp, kind);
            Assert.AreEqual(AccountState.NeedsUsername, account.State);
            int sent = server.log.Count;
            account.HandleLink(link);
            Assert.AreEqual(sent, server.log.Count, "A link works once");

            account.SetUsername("taken", e => error = e);
            StringAssert.Contains("taken", error);
            account.SetUsername("Runner", e => error = e);
            Assert.AreEqual("", error);
            Assert.AreEqual(AccountState.LoggedIn, account.State);

            account = server.Connect(file, () => utc);
            Assert.AreEqual("Runner", account.Username, "Survives a restart");
            StringAssert.DoesNotContain("password-a", File.ReadAllText(file));
            server.offline = true;
            account.LogOut();
            Assert.AreEqual(AccountState.LoggedOut, server.Connect(file, () => utc).State, "Works without a connection");
        }

        [Test]
        public void Links_FromElsewhereAreIgnored()
        {
            account.HandleLink("rune://auth?code=abc");
            account.LogInWith("google");
            StringAssert.StartsWith(FakeServer.Url + "/auth/v1/authorize?provider=google&", server.opened[0]);
            account.HandleLink("rune://authentic?code=abc");
            account.HandleLink("https://evil.test/?code=abc");
            Assert.IsEmpty(server.log);
            account.LinkOpened += (k, e) => error = e;
            account.HandleLink("rune://auth?error=access_denied&error_description=Not+allowed");
            Assert.AreEqual("Not allowed", error);
        }

        [Test]
        public void Reset_SetsANewPassword()
        {
            var u = server.Add("a@test", "password-a", "Runner");
            account.SendReset("a@test", e => error = e);
            Assert.AreEqual("", error);
            account.HandleLink(server.LinkFor(u));
            account.SetPassword("password-new", e => error = e);
            Assert.AreEqual("", error);
            account.LogOut();
            LogIn();
            StringAssert.Contains("Wrong", error);
            LogIn(password: "password-new");
            Assert.AreEqual("", error);
        }

        [Test]
        public void OldTokens_AreRenewedOnce_AndALostConnectionKeepsTheLogIn()
        {
            server.Add("a@test", "password-a", "Runner");
            LogIn();
            utc = utc.AddHours(2);
            server.offline = true;
            account.SetUsername("Other", e => error = e);
            StringAssert.Contains("connection", error);
            Assert.AreEqual(AccountState.LoggedIn, account.State);

            server.offline = false;
            server.held = new Queue<Action>();
            var results = new List<string>();
            account.SetPassword("password-1", results.Add);
            account.SetPassword("password-2", results.Add);
            while (server.held.Count > 0) server.held.Dequeue()();
            server.held = null;
            CollectionAssert.AreEqual(new[] { "", "" }, results);
            Assert.AreEqual(1, server.Refreshes, "Both requests share one renewal");

            server.ExpireAccess(); // refused although the clock says it is fresh
            account.SetPassword("password-3", e => error = e);
            Assert.AreEqual("", error);
            server.EndSessions();
            account.SetPassword("password-4", e => error = e);
            Assert.AreEqual(AccountState.LoggedOut, account.State, "Ended by the server");
        }

        [Test]
        public void Scores_AreSentOnce_RankedAndPaidAfterThePeriod()
        {
            server.Add("a@test", "password-a", "Runner");
            var rival = server.Add("b@test", "password-b", "Rival");
            var third = server.Add("c@test", "password-c", "Third");
            var game = Game();
            game.Profile.body = new BodyData { age = 21, weightKg = 60.5, heightCm = 165 };
            game.Profile.runs.Add(new RunRecord { day = game.Today, distanceMeters = 3200, seconds = 9000, activeSeconds = 1500, steps = 4500, calories = 210 });
            game.SubmitScores();
            Assert.IsEmpty(server.bodies, "Nothing is sent without an account");
            LogIn();
            server.offline = true;
            game.SubmitScores();
            server.offline = false;
            game.SubmitScores();
            string body = server.bodies[server.bodies.Count - 1];
            StringAssert.Contains("3200", body);
            foreach (var secret in new[] { "60.5", "165", "4500", "210", "9000" }) StringAssert.DoesNotContain(secret, body);
            int sent = server.log.Count;
            game.SubmitScores();
            Assert.AreEqual(sent, server.log.Count, "Nothing new to send");

            var daily = game.Ranking.Board(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily, game.Today);
            server.SetScore(rival, daily, 5000);
            LeaderboardPage page = null;
            game.Leaderboard.Fetch(daily, 1, p => page = p);
            Assert.AreEqual("Rival", page.entries[0].displayName);
            Assert.AreEqual(1, page.entries.Count);
            Assert.AreEqual(2, page.me.rank, "The own row comes along below the listed ones");
            Assert.IsNull(game.Ranking.Waiting(game.Leaderboard, daily, page, game.Today), "Today is not over");

            utc = utc.AddDays(1);
            LogIn();
            game.Leaderboard.Fetch(daily, 10, p => page = p);
            Assert.IsFalse(game.ClaimRankReward(daily, page), "Two players are too few");
            server.SetScore(third, daily, 100);
            game.Leaderboard.Fetch(daily, 10, p => page = p);
            Assert.IsTrue(game.ClaimRankReward(daily, page));
            Assert.AreEqual(40, game.Profile.coins);
            Assert.IsFalse(game.ClaimRankReward(daily, page), "Paid once");

            game.Leaderboard.Fetch(new LeaderboardBoard(LeaderboardMetric.LongestRun, LeaderboardScope.Daily, daily.period - 5), 10, p => page = p);
            Assert.IsEmpty(page.entries);
            Assert.IsNull(page.me);
            server.offline = true;
            game.Leaderboard.Fetch(daily, 10, p => page = p);
            Assert.AreNotEqual("", page.error);
        }

        [Test]
        public void NotConfigured_NothingIsSent()
        {
            var off = new AccountService(new BackendConfig { url = "http://plain.test", publicKey = "k" }, server, file, server.opened.Add, () => utc);
            Assert.AreEqual(AccountState.NotConfigured, off.State, "Only https");
            off.LogIn("a@test", "password-a", e => error = e);
            StringAssert.Contains("not connected", error);
            Assert.IsEmpty(server.log);
            Assert.IsFalse(File.Exists(file));
        }

        [Test]
        public void Android_LinkOpensTheGame_DeclaredOnce()
        {
            var doc = new XmlDocument();
            doc.LoadXml("<manifest xmlns:android='http://schemas.android.com/apk/res/android'><application><activity><intent-filter>" +
                "<action android:name='android.intent.action.MAIN'/><category android:name='android.intent.category.LAUNCHER'/></intent-filter></activity></application></manifest>");
            MobileSensorBuildSettings.AddLink(doc, "rune");
            MobileSensorBuildSettings.AddLink(doc, "rune");
            Assert.AreEqual(1, doc.GetElementsByTagName("data").Count);
            Assert.AreEqual(2, doc.SelectNodes("/manifest/application/activity/intent-filter").Count);
        }
    }
}
