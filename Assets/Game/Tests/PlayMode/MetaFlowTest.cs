using System.Collections;
using System.Collections.Generic;
using System.IO;
using DodgeCounter.Bootstrap;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.InputHandling;
using DodgeCounter.Meta;
using DodgeCounter.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;

namespace DodgeCounter.Tests
{
    /// <summary>
    /// The RPG screens in the real game: create a character, earn the combat unlock by walking, fight, return to camp,
    /// and find the same character after a restart. Uses a temporary save, never the player's own.
    /// Screenshots go to DC_SCREENSHOT_DIR (skipped when unset).
    /// </summary>
    public class MetaFlowTest
    {
        private static readonly string[] SettingKeys = { "dc.musicMuted", "dc.sfxMuted", "dc.difficulty", "dc.indicators",
            ReminderService.PrefOn, ReminderService.PrefHour, ReminderService.PrefAsked, ReminderService.PrefAllowed };
        private readonly Dictionary<string, int> settings = new Dictionary<string, int>(); // the player's own, put back afterwards
        private string save, accountFile;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            save = Path.Combine(Application.temporaryCachePath, "dc_test_meta_flow.json");
            File.Delete(save);
            File.Delete(save + ".bak");
            accountFile = Path.Combine(Application.temporaryCachePath, "dc_test_account.json");
            File.Delete(accountFile);
            settings.Clear();
            foreach (var key in SettingKeys)
            {
                if (PlayerPrefs.HasKey(key)) settings[key] = PlayerPrefs.GetInt(key);
                PlayerPrefs.DeleteKey(key);
            }
            yield return Clear();
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            foreach (var key in SettingKeys)
                if (settings.TryGetValue(key, out int value)) PlayerPrefs.SetInt(key, value);
                else PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
            yield return Clear();
        }

        private static IEnumerator Clear()
        {
            foreach (var old in Object.FindObjectsByType<GameBootstrap>(FindObjectsInactive.Include)) Object.Destroy(old.gameObject);
            yield return null;
        }

        private IEnumerator Boot(System.Action<GameBootstrap> result, IActivitySource source = null, FakeServer server = null, IReminderCenter reminders = null)
        {
            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.enableMeta = true;
            boot.profileStore = new ProfileStore(save);
            boot.reminderCenter = reminders ?? new NoReminders();
            boot.activitySource = source ?? new SimulatedActivitySource();
            // Never the real server, whatever backend.json says.
            boot.accountService = server != null ? server.Connect(accountFile) : new AccountService(new BackendConfig(), null, accountFile, _ => { }, () => System.DateTime.UtcNow);
            for (int i = 0; i < 4; i++) yield return null;
            Assert.IsNotNull(boot.MetaUI, "RPG screens were not created");
            result(boot);
        }

        [UnityTest]
        public IEnumerator CreateCharacter_UnlockCombat_FightAndReturnToCamp()
        {
            GameBootstrap boot = null;
            yield return Boot(b => boot = b);
            var ui = boot.MetaUI;
            var progress = boot.Meta.Progress;
            var input = Object.FindAnyObjectByType<PlayerInputHandler>(FindObjectsInactive.Include);

            // ---- Create character ----
            Assert.AreEqual(MetaScreen.CreateCharacter, ui.Screen, "First launch starts with character creation");
            Assert.IsFalse(input.enabled, "Typing a name must not trigger combat hotkeys");
            ui.Creation.Submit();
            Assert.IsFalse(progress.Profile.HasCharacter, "An empty name is refused");
            foreach (var c in progress.Definitions.classes)
            {
                ui.Creation.Select(c.id);
                Assert.IsNotNull(PixelUI.Art(c.id), "Class art missing: " + c.id);
                yield return Capture("20_create_" + c.id, 1080, 1920);
            }
            ui.Creation.EnteredName = "สมสัก ตักข้าว";
            ui.Creation.Select("knight");
            yield return Capture("21_create_tall", 1080, 2340);
            AssertOnScreen("Title");
            AssertOnScreen("NameField");
            Tap("Begin");

            // ---- Body data ----
            Assert.AreEqual(MetaScreen.Body, ui.Screen);
            yield return null;
            AssertOnScreen("Title");
            AssertOnScreen("SkipBody");
            ui.Body.SetFields("21", "600", "165");
            Tap("SaveBody");
            Assert.AreEqual(MetaScreen.Body, ui.Screen, "Impossible numbers are refused");
            ui.Body.SetFields("21", "60.5", "165");
            yield return Capture("27_body", 1080, 1920);
            Tap("SaveBody");
            Assert.AreEqual(60.5, progress.Profile.body.weightKg);

            // ---- Camp, locked ----
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            Assert.AreEqual("สมสัก ตักข้าว", progress.Profile.characterName);
            yield return null;
            AssertOnScreen("Streak");
            AssertOnScreen("Settings");
            Tap("Combat");
            Assert.IsFalse(ui.EnterCombat(), "Combat stays locked at level 1");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            StringAssert.Contains("level 3", ui.LastToast);
            yield return Capture("22_camp_locked", 1080, 1920);

            // ---- Map while the fight is locked ----
            Tap("Map");
            Assert.AreEqual(MetaScreen.Map, ui.Screen);
            yield return null;
            AssertOnScreen("Back");
            foreach (var stop in progress.Definitions.mapOrder) Find("Stop_" + stop);
            yield return Capture("70_map_locked", 1080, 1920);
            Tap("Stop_first_road");
            yield return Capture("71_map_need", 1080, 1920);
            Tap("GoTrain");
            Assert.AreEqual(MetaScreen.Run, ui.Screen);
            yield return null;
            Tap("Back");
            yield return null;

            // ---- Walk, claim, unlock ----
            Tap("Train");
            Assert.AreEqual(MetaScreen.Run, ui.Screen);
            yield return null;
            AssertOnScreen("Back");
            AssertOnScreen("Start");
            yield return Capture("40_run_ready", 1080, 1920);
            Tap("SimSpeed");
            Tap("Start");
            Assert.AreEqual(RunState.Running, progress.Run.State);
            yield return Wait(3f);
            yield return Capture("41_run_running", 1080, 1920);
            Tap("Stop");
            Assert.AreEqual(RunState.Paused, progress.Run.State);
            Assert.IsTrue(ui.Run.PauseOpen);
            int runSteps = progress.Run.Steps;
            Assert.Greater(runSteps, 0, "The simulated walk was counted");
            yield return Wait(1.5f);
            Assert.AreEqual(runSteps, progress.Run.Steps, "Nothing is counted while paused");
            yield return Capture("42_run_pause", 1080, 1920);
            Tap("KeepRunning");
            Assert.AreEqual(RunState.Running, progress.Run.State);
            // 2,990 more steps finish the first quest during this run.
            progress.AddActivity(new ActivitySample { steps = 2990, activeSeconds = 1, distanceMeters = 2093 });
            yield return Capture("43_run_tall", 1080, 2340);
            Tap("Stop");
            yield return null; // the dialog can be tapped once it has been drawn
            Tap("Finish");
            Assert.IsTrue(ui.Run.SummaryOpen);
            Assert.AreEqual(1, progress.Profile.runs.Count);
            Assert.GreaterOrEqual(progress.Profile.runs[0].steps, 2990 + runSteps);
            yield return Capture("44_run_summary", 1080, 1920);
            Tap("ToCamp");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            Assert.IsTrue(ui.Nav.QuestDotVisible);

            progress.AddActivity(new ActivitySample { steps = 10300, activeSeconds = 2700, distanceMeters = 7200 });
            for (int i = 0; i < 3; i++) yield return null;
            Assert.IsTrue(ui.Nav.QuestDotVisible, "The Quests tab shows a reward is waiting");
            yield return Capture("23_camp_reward", 1080, 2740);

            Tap("Nav_Quests");
            Assert.AreEqual(MetaScreen.Quests, ui.Screen);
            Assert.AreEqual(QuestPeriod.Daily, ui.Quests.Period);
            yield return null;
            AssertOnScreen("Tabs");
            yield return Capture("30_quests_daily", 1080, 1920);
            Tap("Claim_steps_3k");
            Assert.AreEqual(60, progress.Profile.exp, "Claiming pays the quest's EXP");
            Assert.AreEqual(50, progress.Profile.coins);
            Assert.IsFalse(ui.ClaimQuest("steps_3k"), "Rewards are paid once");
            Assert.IsFalse(ui.ClaimQuest("active_60"), "Unfinished quests cannot be claimed");
            Assert.IsFalse(ui.ClaimQuest("bonus_chest"), "The chest needs four claims");
            Assert.IsTrue(ui.ClaimQuest("steps_6k"));
            Assert.IsTrue(ui.ClaimQuest("steps_10k"));
            Assert.AreEqual(3, progress.Profile.level, "10k steps in one day reach the unlock level");
            StringAssert.Contains("Combat unlocked", ui.LastToast);
            Assert.IsTrue(ui.ClaimQuest("active_20"));
            yield return Capture("31_quests_claimed", 1080, 3400);
            Tap("Claim_bonus_chest");
            Assert.AreEqual(330, progress.Profile.coins);
            Assert.IsTrue(ui.ClaimQuest("active_40"));
            Assert.IsFalse(ui.Nav.QuestDotVisible, "Nothing left to claim");
            int coins = progress.Profile.coins;

            // Every quest in every tab has a card.
            Tap("Tab_Weekly");
            foreach (var q in progress.Definitions.quests)
                if (q.period == QuestPeriod.Weekly) Find("Quest_" + q.id);
            yield return Capture("32_quests_weekly", 1080, 1920);
            Tap("Tab_Season");
            Find("Quest_season_150k");
            yield return Capture("33_quests_season", 1080, 1920);

            Tap("Nav_Camp");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            yield return Capture("24_camp_unlocked", 1080, 2340);

            // ---- Hero: spend points, equip a skill and an item ----
            Assert.IsTrue(ui.Nav.HeroDotVisible, "Points are waiting");
            Tap("Nav_Hero");
            Assert.AreEqual(MetaScreen.Hero, ui.Screen);
            yield return null;
            AssertOnScreen("Name");
            AssertOnScreen("Tabs");
            int points = progress.Profile.statPoints, vitality = progress.Character.Stat(StatType.Vitality);
            Tap("Add_Vitality");
            Assert.AreEqual(points - 1, progress.Profile.statPoints);
            Assert.AreEqual(vitality + 1, progress.Character.Stat(StatType.Vitality));
            yield return Capture("50_hero_build", 1080, 2340);
            while (progress.Profile.statPoints > 0) Assert.IsTrue(ui.AssignStat(StatType.Strength));
            Assert.IsFalse(ui.AssignStat(StatType.Strength), "No points left");
            Assert.IsTrue(ui.ToggleSkill("Breaker"));
            Assert.IsTrue(progress.Profile.equippedSkills.Contains("Breaker"));
            Assert.IsFalse(ui.ToggleSkill("Counter Blow"), "Locked until level 5");
            StringAssert.Contains("locked", ui.LastToast);
            Assert.IsFalse(ui.Nav.HeroDotVisible, "Nothing left to do");

            yield return null;
            Tap("Tab_Gear");
            yield return Capture("51_hero_gear_empty", 1080, 1920);
            progress.Character.AddItem("traveler_boots", 1);
            progress.Character.AddItem("heavy_might", 1);
            progress.AfterChange();
            Tap("Nav_Camp");
            yield return null;
            Tap("Inventory");
            Assert.AreEqual(HeroTab.Gear, ui.Hero.Tab);
            Assert.IsTrue(ui.Nav.HeroDotVisible, "Items can be equipped");
            yield return null;
            int power = progress.Character.CombatPower;
            Tap("Item_traveler_boots");
            Assert.AreEqual(power + 8, progress.Character.CombatPower);
            yield return Capture("52_hero_gear", 1080, 1920);
            Tap("Tab_Records");
            yield return Capture("53_hero_records", 1080, 2340);
            Tap("EditBody");
            Assert.AreEqual(MetaScreen.Body, ui.Screen);
            yield return null;
            Tap("SkipBody");
            Assert.AreEqual(HeroTab.Records, ui.Hero.Tab);
            yield return null;
            Tap("Nav_Camp");
            yield return null;

            // ---- Shop: buy, equip, too expensive ----
            Tap("Nav_Shop");
            Assert.AreEqual(MetaScreen.Shop, ui.Screen);
            yield return null;
            AssertOnScreen("Tabs");
            yield return Capture("60_shop", 1080, 1920);
            Tap("Shop_training_sword");
            yield return Capture("61_shop_buy", 1080, 1920);
            Tap("BuyItem");
            Assert.AreEqual(80, progress.Profile.coins);
            Assert.AreEqual(1, progress.Character.ItemCount("training_sword"));
            yield return null;
            Tap("EquipBought");
            Assert.IsTrue(progress.Character.IsEquipped("training_sword"));
            yield return null;
            Tap("CloseDetails");
            Assert.IsFalse(ui.Shop.DetailsOpen);
            Tap("Shop_iron_sword");
            yield return Capture("62_shop_short", 1080, 1920);
            Assert.IsFalse(ui.BuyItem("iron_sword"));
            Tap("EarnCoins");
            Assert.AreEqual(MetaScreen.Quests, ui.Screen);
            yield return null;
            Tap("Nav_Shop");
            Assert.IsFalse(ui.Shop.DetailsOpen, "Opens on the goods again");
            yield return null;
            Tap("Tab_Boots");
            yield return Capture("63_shop_boots", 1080, 1920);
            Tap("Nav_Camp");
            yield return null;
            coins = progress.Profile.coins;

            // ---- Profile and the open map ----
            Tap("Avatar");
            Assert.AreEqual(MetaScreen.Profile, ui.Screen);
            yield return null;
            AssertOnScreen("Back");
            AssertOnScreen("EditBanner");
            StringAssert.IsMatch("^[0-9A-F]{4}-[0-9A-F]{4}$", ui.ProfileCard.Uid);
            yield return Capture("72_profile", 1080, 2700);
            Tap("Back");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            yield return null;
            Tap("Map");
            yield return Capture("73_map_open", 1080, 2340);
            progress.FinishTraining(); // has its own test
            ui.Map.ShowDetails("forest_edge");
            yield return Capture("74_map_fight", 1080, 1920);
            Tap("Fight");
            Assert.AreEqual(MetaScreen.Combat, ui.Screen);
            ui.ShowCamp();
            Assert.IsFalse(ui.EnterCombat("the_graves"), "Locked stages cannot be entered");
            yield return null;

            // ---- Journal ----
            var story = progress.Definitions.narrative[1];
            string shortText = story.text;
            for (int i = 0; i < 4; i++) story.text += " A longer story must push the next card down instead of running over it.";
            Tap("Journal");
            Assert.AreEqual(MetaScreen.Journal, ui.Screen);
            yield return null;
            AssertOnScreen("Back");
            AssertOnScreen("Tabs");
            foreach (var beat in progress.Definitions.narrative) Find("Beat_" + beat.id);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(Find("Beat_" + story.id).rect.height, Find("Beat_" + progress.Definitions.narrative[0].id).rect.height + 80f, "The card grows with its text");
            yield return Capture("80_journal_story", 1080, 1920);
            story.text = shortText;
            ui.ShowJournal();
            yield return Capture("84_journal_short", 1080, 1920);
            for (int i = 1; i < 6; i++) // earlier days, for the chart; removed again below
                progress.Profile.days.Add(new DayRecord { day = progress.Today - i, steps = i == 3 ? 0 : 1700 * i, distanceMeters = 1190 * i, activeSeconds = 900 * i, calories = 60 * i });
            Tap("Tab_Days");
            Find("Day_" + progress.Today);
            Find("Day_" + (progress.Today - 5));
            yield return Capture("81_journal_days", 1080, 2340);
            progress.Profile.days.RemoveAll(d => d.day < progress.Today);
            Tap("Back");
            yield return null;

            // ---- Settings ----
            Tap("Nav_Shop");
            yield return null;
            Tap("Settings");
            Assert.AreEqual(MetaScreen.Settings, ui.Screen);
            yield return null;
            AssertOnScreen("Back");
            var music = boot.Combat.Music;
            var sounds = Object.FindAnyObjectByType<DodgeCounter.Presentation.AudioManager>();
            Tap("Switch_Music");
            Assert.IsTrue(music.Muted);
            yield return null;
            Tap("Switch_Sound effects");
            Assert.IsTrue(sounds.Muted);
            yield return null;
            Tap("Difficulty_" + boot.Combat.Difficulty.PresetName(0));
            Assert.AreEqual(0, boot.Combat.Difficulty.Index);
            yield return null;
            Tap("Hints_Off");
            Assert.AreEqual(DodgeCounter.Data.IndicatorMode.Off, boot.Combat.Difficulty.Indicators);
            yield return null;
            yield return Capture("82_settings", 1080, 2340);
            yield return Capture("83_settings_short", 1080, 1920);
            ui.ShowBody(false);
            yield return null;
            Tap("SkipBody");
            Assert.AreEqual(MetaScreen.Settings, ui.Screen, "Body data returns to where it was opened");
            yield return null;
            Tap("Back");
            Assert.AreEqual(MetaScreen.Shop, ui.Screen, "Settings returns to the tab it was opened from");
            Tap("Nav_Camp");
            yield return null;

            // ---- Leaderboard without a server ----
            Tap("Nav_Leaderboard");
            Assert.AreEqual(MetaScreen.Leaderboard, ui.Screen);
            yield return null;
            AssertOnScreen("Tabs");
            Assert.AreEqual(1, ui.Ranking.Shown.entries.Count, "Only the run on this phone");
            Assert.AreEqual(progress.Profile.level, ui.Ranking.Shown.me.level);
            yield return Capture("90_leaderboard_offline", 1080, 1920);
            Tap("Rank_Me");
            Assert.IsTrue(ui.Ranking.PlayerOpen);
            yield return null;
            Tap("ClosePlayer");
            Tap("Tab_You");
            Find("RankRewards");
            yield return Capture("91_leaderboard_you", 1080, 2340);
            Tap("Nav_Camp");
            yield return null;

            // ---- Titles and banners ----
            Tap("Avatar");
            yield return null;
            Tap("EditTitle");
            Assert.IsFalse(ui.Collection.ShowsBanners);
            yield return null;
            Tap("Cosmetic_title_wayfarer");
            Assert.AreEqual("", progress.Profile.titleId, "Not earned yet");
            StringAssert.Contains("50,000", ui.LastToast);
            Tap("Cosmetic_title_first_steps");
            Assert.AreEqual("title_first_steps", progress.Profile.titleId);
            yield return Capture("92_titles", 1080, 1920);
            Tap("Back");
            yield return null;
            Tap("EditBanner");
            Assert.IsTrue(ui.Collection.ShowsBanners);
            yield return null;
            Tap("Cosmetic_banner_camp");
            yield return Capture("93_banners", 1080, 2340);
            Tap("Back");
            yield return Capture("94_profile_dressed", 1080, 1920);

            // ---- Account pages without a server ----
            ui.ShowSettings();
            ui.ShowAccount();
            yield return null;
            AssertOnScreen("ToForgot");
            Tap("AccountMain");
            StringAssert.Contains("Nothing was sent", ui.LastToast);
            yield return Capture("95_login_offline", 1080, 1920);
            Tap("ToSignUp");
            yield return null;
            Tap("Back");
            yield return null;
            Tap("Back");
            Assert.AreEqual(MetaScreen.Settings, ui.Screen);
            yield return Capture("99_settings_account", 1080, 2700);
            Tap("Nav_Camp");
            yield return null;

            // ---- Combat and back ----
            Tap("Combat");
            Assert.AreEqual(MetaScreen.Combat, ui.Screen);
            Assert.IsTrue(input.enabled);
            yield return Capture("25_combat_title", 1080, 1920);
            var combat = boot.Combat;
            var combatUi = Object.FindAnyObjectByType<CombatUIManager>();
            Assert.IsTrue(combatUi.HandleBack(), "Back leaves the title screen");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);

            Assert.IsTrue(ui.EnterCombat());
            Assert.IsTrue(combatUi.HandleConfirm(), "Start from the title screen");
            Assert.AreEqual(0, combat.Difficulty.Index, "The difficulty chosen in Settings is the one that starts");
            Assert.AreEqual(combat.Difficulty.Current.playerMaxHp + GearEffects.BonusHp(progress.Character), combat.Player.Health.Max, "Vitality reaches the fight");
            float t0 = Time.realtimeSinceStartup;
            combat.GodMode = true;
            while (combat.Phase != CombatPhase.PlayerCommand && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            Assert.AreEqual(CombatPhase.PlayerCommand, combat.Phase);
            int battles = progress.Activity.Day(progress.Today).battlesWon;
            combat.DebugKillEnemy();
            t0 = Time.realtimeSinceStartup;
            while (!combatUi.ResultScreenOpen && Time.realtimeSinceStartup - t0 < 8f) yield return null;
            Assert.IsTrue(combatUi.ResultScreenOpen);
            yield return Capture("26_combat_result", 1080, 1920);
            Assert.IsTrue(combatUi.HandleBack(), "The result screen offers a way back to camp");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            Assert.AreEqual(CombatPhase.None, combat.Phase);
            Assert.AreEqual(battles + 1, progress.Activity.Day(progress.Today).battlesWon);
            Assert.AreEqual(coins + 30 + 150, progress.Profile.coins, "The enemy and the first clear pay coins");
            Assert.IsTrue(progress.Stages.IsCleared("forest_edge"));
            StringAssert.Contains("Forest Edge cleared", combat.VictoryNote);
            Assert.AreEqual(3, progress.FightRewardsLeft, "The first clear is not a replay");
            yield return null;
            Tap("Map");
            yield return Capture("75_map_cleared", 1080, 2340);
            ui.Map.ShowDetails("forest_edge");
            yield return Capture("76_map_again", 1080, 1920);
            ui.Map.CloseDetails();

            // ---- Replays: only the first three pay ----
            for (int i = 1; i <= 4; i++)
            {
                coins = progress.Profile.coins;
                Assert.IsTrue(ui.EnterCombat("forest_edge"));
                Assert.IsTrue(combatUi.HandleConfirm());
                combat.GodMode = true;
                t0 = Time.realtimeSinceStartup;
                while (combat.Phase != CombatPhase.PlayerCommand && Time.realtimeSinceStartup - t0 < 30f) yield return null;
                combat.DebugKillEnemy();
                t0 = Time.realtimeSinceStartup;
                while (!combatUi.ResultScreenOpen && Time.realtimeSinceStartup - t0 < 8f) yield return null;
                Assert.IsTrue(combatUi.ResultScreenOpen);
                Assert.AreEqual(coins + (i <= 3 ? 30 : 0), progress.Profile.coins, "Replay " + i);
                if (i == 4) yield return Capture("27_no_replay_reward", 1080, 1920);
                Assert.IsTrue(combatUi.HandleBack());
            }
            yield return null;
            Tap("Map");
            ui.Map.ShowDetails("forest_edge");
            yield return Capture("77_map_no_reward", 1080, 1920);
            ui.Map.CloseDetails();

            // ---- Restart ----
            string id = progress.Profile.playerId;
            yield return Clear();
            yield return Boot(b => boot = b);
            Assert.AreEqual(MetaScreen.Camp, boot.MetaUI.Screen, "A saved character goes straight to camp");
            Assert.AreEqual(id, boot.Meta.Progress.Profile.playerId);
            Assert.AreEqual(1, boot.Meta.Progress.Profile.runs.Count, "The run was saved");
            Assert.IsTrue(boot.Combat.Music.Muted, "Settings were saved");
            Assert.IsTrue(Object.FindAnyObjectByType<DodgeCounter.Presentation.AudioManager>().Muted);
            Assert.AreEqual(0, boot.Combat.Difficulty.Index);
            Assert.IsTrue(boot.Meta.Progress.Character.IsEquipped("traveler_boots"), "Equipment was saved");
            Assert.IsTrue(boot.Meta.Progress.Stages.IsCleared("forest_edge"), "The stage was saved");

            // ---- Closed during a run ----
            boot.MetaUI.ShowRun();
            boot.MetaUI.StartRun();
            boot.Meta.Progress.AddActivity(new ActivitySample { steps = 100, activeSeconds = 40, distanceMeters = 70 });
            boot.Meta.Save();
            yield return Clear();
            yield return Boot(b => boot = b);
            Assert.AreEqual(MetaScreen.Run, boot.MetaUI.Screen, "The run goes on");
            Assert.AreEqual(RunState.Running, boot.Meta.Progress.Run.State);
            Assert.GreaterOrEqual(boot.Meta.Progress.Run.Steps, 100);
        }

        [UnityTest]
        public IEnumerator Online_SignUp_Rank_Claim_LogOut()
        {
            var server = new FakeServer { confirmEmails = true };
            GameBootstrap boot = null;
            yield return Boot(b => boot = b, null, server);
            var ui = boot.MetaUI;
            var progress = boot.Meta.Progress;
            Assert.IsTrue(ui.CreateCharacter("Hero", "ranger"));
            ui.CloseBody();
            progress.Profile.runs.Add(new RunRecord { day = progress.Today, distanceMeters = 4210, seconds = 1900, activeSeconds = 1810, steps = 5200 });
            progress.Profile.runs.Add(new RunRecord { day = progress.Today - 1, distanceMeters = 3000, seconds = 1500, activeSeconds = 1400, steps = 4000 });

            // ---- Sign up from the leaderboard ----
            yield return null;
            Tap("Nav_Leaderboard");
            yield return Capture("100_leaderboard_login", 1080, 1920);
            Tap("LeaderboardLogin");
            Assert.AreEqual(MetaScreen.Account, ui.Screen);
            yield return Capture("101_login", 1080, 1920);
            Tap("ToSignUp");
            yield return null;
            ui.Account.Type("hero@test", "password-1", "password-2", "");
            Tap("AccountMain");
            StringAssert.Contains("not the same", ui.LastToast);
            ui.Account.Type("hero@test", "password-1", "password-1", "");
            yield return Capture("102_signup", 1080, 1920);
            Tap("AccountMain");
            Assert.AreEqual(AccountPage.Login, ui.Account.Page);
            StringAssert.Contains("email", ui.Account.Notice);
            yield return Capture("103_check_email", 1080, 1920);
            boot.Meta.Account.HandleLink(server.LinkFor(server.users[0]));
            Assert.AreEqual(AccountPage.Username, ui.Account.Page);
            yield return null;
            ui.Account.Type("", "", "", "SwiftHero");
            yield return Capture("104_username", 1080, 1920);
            Tap("AccountMain");
            Assert.AreEqual(MetaScreen.Leaderboard, ui.Screen, "Returns to where the player came from");

            // ---- Ranked among others, with a slow connection ----
            var today = progress.Ranking.Board(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily, progress.Today);
            var yesterday = progress.Ranking.Finished(LeaderboardMetric.FarthestRun, LeaderboardScope.Daily, progress.Today);
            Assert.AreEqual(4210, server.Score(server.users[0], today), "Sent as soon as the name exists");
            Assert.AreEqual(3000, server.Score(server.users[0], yesterday), "Runs from before the log-in count");
            string[] names = { "<b>Bold</b>", "นักวิ่ง", "Nova", "Mist", "Kestrel" }, classes = { "knight", "monk", "ranger", "knight", "monk" };
            for (int i = 0; i < names.Length; i++)
            {
                var u = server.Add(i + "@test", "password-x", names[i]);
                u.classId = classes[i];
                u.level = 4 + i;
                u.titleId = "title_wayfarer";
                u.bannerId = "banner_moon";
                server.SetScore(u, today, 8200 - i * 1500);
                server.SetScore(u, yesterday, 2000 - i * 100);
            }
            server.held = new Queue<System.Action>();
            ui.ShowLeaderboard();
            Assert.IsNull(ui.Ranking.Shown);
            Find("Message");
            while (server.held.Count > 0) server.held.Dequeue()();
            server.held = null;
            Assert.AreEqual(4, ui.Ranking.Shown.me.rank);
            yield return Wait(2.8f); // the welcome message is gone
            yield return Capture("105_leaderboard", 1080, 1920);
            Tap("Rank_" + ui.Ranking.Shown.entries[1].playerId);
            yield return Capture("106_player", 1080, 1920);
            Tap("ClosePlayer");
            yield return null;
            Tap("OtherPeriod");
            Assert.AreEqual(1, ui.Ranking.Shown.me.rank);
            yield return Capture("107_leaderboard_reward", 1080, 1920);
            Tap("ClaimRank");
            Assert.AreEqual(100, progress.Profile.coins);
            yield return null;
            server.offline = true;
            Tap("Tab_Weekly");
            Assert.AreNotEqual("", ui.Ranking.Shown.error);
            yield return Capture("108_leaderboard_error", 1080, 1920);
            server.offline = false;
            Tap("Retry");
            Assert.AreEqual("", ui.Ranking.Shown.error);

            // ---- Another account on this phone does not take the runs ----
            ui.ShowAccount();
            Assert.AreEqual(AccountPage.Manage, ui.Account.Page);
            yield return Capture("109_account", 1080, 1920);
            Tap("LogOut");
            Assert.AreEqual(AccountState.LoggedOut, boot.Meta.Account.State);
            var other = server.users[1];
            yield return null;
            ui.Account.Type(other.email, "password-x", "", "");
            Tap("AccountMain");
            Assert.AreEqual(AccountState.LoggedIn, boot.Meta.Account.State);
            Assert.IsTrue(ui.SaveBelongsToAnotherAccount);
            Assert.AreEqual(8200, server.Score(other, today));
            Assert.AreEqual(0, server.Score(other, progress.Ranking.Board(LeaderboardMetric.LongestRun, LeaderboardScope.Daily, progress.Today)));

            // ---- Delete ----
            boot.Meta.Account.LogOut();
            boot.Meta.Account.LogIn("hero@test", "password-1", _ => { });
            ui.ShowAccount();
            yield return null;
            Tap("ToDelete");
            yield return Capture("110_delete", 1080, 1920);
            Tap("ConfirmDelete");
            Assert.IsFalse(server.users.Exists(u => u.email == "hero@test"));
            Assert.AreEqual("", progress.Profile.accountId);
            Assert.AreEqual(2, progress.Profile.runs.Count, "The character stays");
        }

        /// <summary>A phone with step history, answering when told to.</summary>
        private class FakePhone : IActivitySource, IPedometer
        {
            public int steps;
            public System.Action answer;
            public bool IsReady => true;
            public string Status => "Fake phone";
            public void Begin() { }
            public void End() { }
            public ActivitySample Poll(double deltaSeconds) => default;
            public void Query(System.DateTime from, System.DateTime to, System.Action<PedometerReading> done) =>
                answer = () => done(new PedometerReading { ok = true, steps = steps, distanceMeters = steps * 0.7 });
        }

        [UnityTest]
        public IEnumerator LockedPhone_StopWaitsForTheStepsWalkedMeanwhile()
        {
            var phone = new FakePhone();
            GameBootstrap boot = null;
            yield return Boot(b => boot = b, phone);
            var ui = boot.MetaUI;
            var run = boot.Meta.Progress.Run;
            phone.answer();
            Assert.IsTrue(ui.CreateCharacter("Test", "knight"));
            ui.CloseBody();
            ui.ShowRun();
            ui.StartRun();
            phone.answer();
            Assert.AreEqual(RunState.Running, run.State);
            Assert.AreEqual(SleepTimeout.SystemSetting, Screen.sleepTimeout, "The screen may turn off");
            yield return null;
            yield return Capture("45_run_lockable", 1080, 1920);

            phone.steps = 4000;
            boot.Meta.SendMessage("OnApplicationPause", true);
            boot.Meta.SendMessage("OnApplicationPause", false);
            Tap("Stop"); // before the phone has answered
            Assert.AreEqual(RunState.Running, run.State);
            phone.answer();
            Assert.AreEqual(RunState.Paused, run.State);
            Assert.AreEqual(4000, run.Steps);
            Assert.AreEqual(4000, boot.Meta.Progress.Activity.TotalSteps);
        }

        private class FakeReminders : IReminderCenter
        {
            public int asked, cleared;
            public bool answer = true;
            public List<Reminder> waiting = new List<Reminder>();
            public bool Works => true;
            public void Ask(System.Action<bool> done) { asked++; done(answer); }
            public void Replace(List<Reminder> reminders) => waiting = reminders;
            public void ClearShown() => cleared++;
        }

        [UnityTest]
        public IEnumerator Reminders_AskAfterTheFirstReward_AndFollowTheSettings()
        {
            var phone = new FakeReminders();
            GameBootstrap boot = null;
            yield return Boot(b => boot = b, null, null, phone);
            var ui = boot.MetaUI;
            Assert.IsTrue(ui.CreateCharacter("Test", "knight"));
            ui.CloseBody();
            Assert.AreEqual(0, phone.asked, "Not before there is a reason to come back");
            Assert.IsEmpty(phone.waiting);
            boot.Meta.Progress.AddActivity(new ActivitySample { steps = 3000, activeSeconds = 1500, distanceMeters = 2100 });
            Assert.IsTrue(ui.ClaimQuest("steps_3k"));
            ui.ShowCamp();
            Assert.AreEqual(1, phone.asked);
            Assert.AreEqual(ReminderPlan.DaysAhead, phone.waiting.Count, "Today is done, the next days wait");
            ui.ShowCamp();
            Assert.AreEqual(1, phone.asked, "Asked once");

            ui.ShowSettings();
            yield return null;
            ui.Settings.GetComponentInChildren<UnityEngine.UI.ScrollRect>().verticalNormalizedPosition = 0f;
            yield return null;
            Tap("ReminderHour_21:00");
            Assert.AreEqual(21, phone.waiting[0].at.Hour);
            yield return null;
            Tap("Switch_Daily reminder");
            Assert.IsEmpty(phone.waiting, "Off means none");
            phone.answer = false;
            yield return null;
            Tap("Switch_Daily reminder");
            Assert.AreEqual(2, phone.asked, "Turning it on checks again");
            yield return null;
            StringAssert.Contains("Blocked", Find("ReminderNote").GetComponentInChildren<UnityEngine.UI.Text>().text);
            yield return Capture("84_settings_reminders", 1080, 2700);

            int cleared = phone.cleared;
            boot.Meta.SendMessage("OnApplicationPause", true);
            boot.Meta.SendMessage("OnApplicationPause", false);
            Assert.AreEqual(cleared + 1, phone.cleared, "Opening the game clears the lock screen");
        }

        /// <summary>Plays the training like a player: wrong first, then right. Then pauses a real fight in the middle of a punch.</summary>
        [UnityTest]
        public IEnumerator Training_ThenPause()
        {
            GameBootstrap boot = null;
            yield return Boot(b => boot = b);
            var ui = boot.MetaUI;
            var progress = boot.Meta.Progress;
            var combat = boot.Combat;
            Assert.IsTrue(ui.CreateCharacter("Test", "knight"));
            ui.CloseBody();
            progress.AddActivity(new ActivitySample { steps = 10000, activeSeconds = 2700, distanceMeters = 7000 });
            foreach (var q in new[] { "steps_3k", "steps_6k", "steps_10k" }) Assert.IsTrue(ui.ClaimQuest(q));
            int coins = progress.Profile.coins, exp = progress.Profile.exp;

            // ---- Training, opened by the first fight ----
            Assert.IsTrue(ui.EnterCombat());
            Assert.AreEqual(CombatPhase.Training, combat.Phase);
            bool missed = false, struck = false, paused = false;
            int cards = 0, lastStep = 0;
            float t0 = Time.realtimeSinceStartup;
            while (combat.Phase == CombatPhase.Training)
            {
                Assert.Less(Time.realtimeSinceStartup - t0, 120f, "Training is stuck at lesson " + combat.TrainingStep);
                var runner = combat.Runner;
                if (CombatUi.LessonOpen)
                {
                    if (combat.TrainingStep != lastStep) { lastStep = combat.TrainingStep; cards++; yield return Capture("110_lesson_" + cards, 1080, 1920); }
                    Tap("LessonButton");
                    yield return null;
                }
                else if (runner.IsRunning && runner.CurrentStage == ComboRunner.Stage.Active && !runner.HasCommitted && runner.Current.Required != DodgeDirection.None)
                {
                    if (!missed) { missed = true; runner.SubmitDodge(DodgeDirection.Back); yield return Wait(1.6f); yield return Capture("111_hint", 1080, 1920); continue; }
                    if (!paused && runner.Time > runner.ImpactTime - 0.3)
                    {
                        paused = true;
                        yield return Capture("112_practice", 1080, 1920);
                        continue;
                    }
                    if (runner.Time >= runner.ImpactTime - 0.02) runner.SubmitDodge(combat.TrainingStep == 4 ? runner.Current.Parry : runner.Current.Required);
                }
                else if (CombatUi.MenuOpen && !struck)
                {
                    struck = true;
                    int hp = combat.Enemy.Health.Current;
                    yield return Capture("113_strike", 1080, 1920);
                    combat.ChooseSkill(combat.Content.basicAttack);
                    yield return Wait(1f);
                    Assert.Less(combat.Enemy.Health.Current, hp);
                }
                yield return null;
            }
            Assert.IsTrue(struck && missed && paused);
            Assert.AreEqual(TrainingLesson.All.Length + 1, cards, "Every lesson and the last card were shown");
            Assert.AreEqual(CombatPhase.None, combat.Phase);
            Assert.IsTrue(CombatUi.StartScreenOpen, "Ends on the stage's title screen");
            Assert.IsFalse(combat.GodMode);
            Assert.IsFalse(progress.NeedsTraining);
            Assert.AreEqual(coins, progress.Profile.coins, "Practice pays nothing");
            Assert.AreEqual(exp, progress.Profile.exp);
            Assert.AreEqual(3, progress.FightRewardsLeft);
            Assert.AreEqual(0, progress.Activity.Day(progress.Today).battlesWon);
            yield return Capture("114_title_after", 1080, 1920);

            // ---- Open it again and skip it ----
            Tap("TrainingButton");
            Assert.AreEqual(CombatPhase.Training, combat.Phase);
            yield return null;
            combat.Pause();
            yield return Capture("115_training_pause", 1080, 1920);
            Tap("LeaveButton");
            Assert.AreEqual(CombatPhase.None, combat.Phase);
            Assert.AreEqual(1f, Time.timeScale);
            Assert.IsFalse(CombatUi.LessonOpen);

            // ---- Pause in the middle of a punch ----
            combat.StartRun();
            t0 = Time.realtimeSinceStartup;
            while (!(combat.Runner.IsRunning && combat.Runner.CurrentStage == ComboRunner.Stage.Active) && Time.realtimeSinceStartup - t0 < 20f) yield return null;
            yield return null;
            AssertOnScreen("PauseButton");
            Tap("PauseButton");
            Assert.IsTrue(combat.Paused);
            double at = combat.Runner.Time;
            yield return null;
            Assert.IsNull(TryFind("PauseButton"));
            yield return Wait(1f);
            Object.FindAnyObjectByType<PlayerInputHandler>().RaiseDodge(DodgeDirection.Left);
            Assert.IsFalse(combat.Runner.HasCommitted, "Buttons do nothing while paused");
            Assert.AreEqual(at, combat.Runner.Time, "The fight stands still");
            yield return Capture("116_pause", 1080, 1920);
            yield return Capture("117_pause_tall", 1080, 2340);
            Tap("ResumeButton");
            Assert.IsTrue(combat.Paused, "Counts down first");
            yield return Capture("118_countdown", 1080, 1920);
            Assert.AreEqual(at, combat.Runner.Time);
            combat.Pause(); // again, during the countdown
            Assert.IsFalse(combat.Resuming);
            yield return Wait(2.5f);
            Assert.IsTrue(combat.Paused);
            Tap("ResumeButton");
            yield return Wait(2.6f);
            Assert.IsFalse(combat.Paused);
            Assert.Greater(combat.Runner.Time, at);
            Assert.AreEqual(0, combat.Stats.enemiesDefeated);

            // ---- A phone call, then leaving ----
            boot.Meta.SendMessage("OnApplicationPause", true);
            boot.Meta.SendMessage("OnApplicationPause", false);
            Assert.IsTrue(combat.Paused, "A phone call pauses the fight");
            yield return null;
            Tap("LeaveButton");
            Assert.AreEqual(MetaScreen.Camp, ui.Screen);
            Assert.AreEqual(CombatPhase.None, combat.Phase);
            Assert.IsFalse(combat.Paused);
            Assert.AreEqual(3, progress.FightRewardsLeft, "No enemy was beaten, so no paid fight is used");
            yield return null;
            Assert.AreEqual(1f, Time.timeScale);
        }

        private static CombatUIManager CombatUi => Object.FindAnyObjectByType<CombatUIManager>();

        private static RectTransform TryFind(string name)
        {
            foreach (var root in new MonoBehaviour[] { Object.FindAnyObjectByType<MetaUIManager>(), CombatUi })
                foreach (var rt in root.GetComponentsInChildren<RectTransform>())
                    if (rt.name == name && rt.GetComponentInParent<Canvas>().enabled) return rt;
            return null;
        }

        private static RectTransform Find(string name)
        {
            var found = TryFind(name);
            if (found != null) return found;
            Assert.Fail("Not visible: " + name);
            return null;
        }

        private static IEnumerator Wait(float seconds)
        {
            float t0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - t0 < seconds) yield return null;
        }

        /// <summary>Checked against the real game view, including its pillarbox and safe area.</summary>
        private static void AssertOnScreen(string name)
        {
            Canvas.ForceUpdateCanvases();
            var corners = new Vector3[4];
            Find(name).GetWorldCorners(corners);
            foreach (var c in corners)
            {
                Vector3 v = Camera.main.WorldToViewportPoint(c);
                Assert.That(v.x > -0.001f && v.x < 1.001f && v.y > -0.001f && v.y < 1.001f, name + " is off screen at " + v);
            }
        }

        /// <summary>Taps the middle of a button through the event system, so anything covering it fails the test.</summary>
        private static void Tap(string name)
        {
            Canvas.ForceUpdateCanvases();
            var rt = Find(name);
            var data = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(Camera.main, rt.TransformPoint(rt.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(data, hits);
            Assert.IsNotEmpty(hits, "Nothing to tap at " + name);
            var target = ExecuteEvents.ExecuteHierarchy(hits[0].gameObject, data, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(rt.gameObject, target, name + " is covered by " + hits[0].gameObject.name);
        }

        /// <summary>Gives the canvas a few frames at the new size, then writes a PNG.</summary>
        private static IEnumerator Capture(string name, int width, int height)
        {
            string dir = System.Environment.GetEnvironmentVariable("DC_SCREENSHOT_DIR");
            if (string.IsNullOrEmpty(dir)) yield break;
            var cam = Camera.main;
            var rt = new RenderTexture(width, height, 24);
            var oldRect = cam.rect;
            float oldSize = cam.orthographicSize;
            cam.targetTexture = rt;
            cam.rect = new Rect(0, 0, 1, 1);
            cam.orthographicSize = 4.5f * height / width;
            for (int i = 0; i < 4; i++) yield return null;
            cam.Render();
            var previous = RenderTexture.active;
            RenderTexture.active = rt;
            var tex = new Texture2D(width, height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            tex.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            cam.rect = oldRect;
            cam.orthographicSize = oldSize;
            Directory.CreateDirectory(dir);
            File.WriteAllBytes(Path.Combine(dir, name + ".png"), tex.EncodeToPNG());
            Object.Destroy(tex);
            rt.Release();
            Object.Destroy(rt);
            for (int i = 0; i < 2; i++) yield return null;
        }
    }
}
