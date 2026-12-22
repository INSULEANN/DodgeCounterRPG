using System.Collections.Generic;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// Runs the RPG layer in a scene: loads and saves the profile, feeds activity into it, and connects it to combat.
    /// Off by default (GameBootstrap.enableMeta), so the combat prototype keeps working on its own.
    ///
    /// Built (UI/MetaUIManager): character creation, Camp, Quests, Run, Hero, Body, Shop, Profile, Map, Journal, Settings, Leaderboard, Account and Collection.
    /// </summary>
    public class MetaGameController : MonoBehaviour
    {
        private const float PollSeconds = 1f;
        private const float SaveSeconds = 15f;

        public GameProgress Progress { get; private set; }
        public IActivitySource Source { get; private set; }
        public AccountService Account { get; private set; }
        public ReminderService Reminders { get; private set; }

        private ProfileStore store;
        private CombatManager combat;
        private PedometerSync sync;
        private float pollTimer, saveTimer;
        private bool dirty;

        public void Init(CombatManager combatManager, ProfileStore profileStore = null, IActivitySource source = null, AccountService account = null,
            IReminderCenter reminders = null)
        {
            store = profileStore ?? ProfileStore.Default;
            combat = combatManager;
            Account = account ?? AccountService.CreateDefault();
            var ranking = Account.State == AccountState.NotConfigured ? new LocalLeaderboardService() : (ILeaderboardService)new OnlineLeaderboard(Account, () => !SaveBelongsToAnotherAccount);
            Progress = new GameProgress(store.Load(), DefaultMetaDefinitions.Create(), ranking, () => System.DateTime.Now);
            Progress.Changed += OnChanged;
            Source = source ?? DefaultSource();
            Source.Begin();
            Progress.Run.Touch();
            if (Source is IPedometer pedometer)
            {
                sync = new PedometerSync(Progress, pedometer);
                sync.Resume();
            }
            if (combat != null) combat.PhaseChanged += OnCombatPhase;
            ApplyLoadout();
            Account.Changed += OnAccountChanged;
            OnAccountChanged();
            Application.deepLinkActivated += Account.HandleLink;
            Reminders = new ReminderService(reminders ?? DefaultReminders(), Progress);
            Reminders.ClearShown();
            Reminders.Refresh();
        }

        private IReminderCenter DefaultReminders()
        {
#if UNITY_IOS || UNITY_ANDROID || UNITY_EDITOR
            if (Application.isMobilePlatform) return new PhoneReminderCenter(this);
#endif
            return new NoReminders();
        }

        /// <summary>Call once the screens listen: the game may have been opened by a link.</summary>
        public void OpenLaunchLink() => Account.HandleLink(Application.absoluteURL);

        // ---------------- Account ----------------

        /// <summary>The first account to log in owns the save, so nobody ranks with someone else's runs on a shared phone.</summary>
        public bool SaveBelongsToAnotherAccount => Account.State == AccountState.LoggedIn && Progress.Profile.accountId != "" && Progress.Profile.accountId != Account.UserId;

        private void OnAccountChanged()
        {
            if (Account.State == AccountState.LoggedIn && Progress.Profile.accountId == "")
            {
                Progress.Profile.accountId = Account.UserId;
                dirty = true;
            }
            Progress.Ranking.ForgetSent();
            Progress.SubmitScores();
        }

        /// <summary>Deletes the account on the server. The save stays on the phone, free for a new account.</summary>
        public void DeleteAccount(System.Action<string> done)
        {
            string id = Account.UserId;
            Account.DeleteAccount(error =>
            {
                if (error == "" && Progress.Profile.accountId == id)
                {
                    Progress.Profile.accountId = "";
                    dirty = true;
                    Save();
                }
                done(error);
            });
        }

        private static IActivitySource DefaultSource()
        {
#if UNITY_IOS || UNITY_EDITOR
            if (Application.platform == RuntimePlatform.IPhonePlayer) return new IosPedometerSource();
#endif
            return Application.isMobilePlatform ? new PhoneActivitySource() : (IActivitySource)new SimulatedActivitySource();
        }

        /// <summary>True when steps keep counting with the screen off or the game closed.</summary>
        public bool CountsWhileLocked => sync != null;

        private void OnChanged()
        {
            dirty = true;
            ApplyLoadout();
        }

        private void Update()
        {
            if (Progress == null) return;
            pollTimer += Time.unscaledDeltaTime;
            if (pollTimer >= PollSeconds)
            {
                if (Progress.Run.Touch()) Progress.AfterChange();
                PollNow();
            }
            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer >= SaveSeconds) Save();
        }

        /// <summary>Reads the sensors at once, so a run starts and stops on the exact step.</summary>
        public void PollNow()
        {
            if (sync != null) sync.Tick();
            else Progress.AddActivity(Source.Poll(pollTimer));
            pollTimer = 0f;
        }

        /// <summary>Runs the action once every step up to now is counted. The iPhone needs a moment to answer.</summary>
        public void AfterSync(System.Action action)
        {
            if (sync != null) { sync.Then(action); return; }
            PollNow();
            action();
        }

        public void Save()
        {
            saveTimer = 0f;
            if (Progress == null || (!dirty && Progress.Run.State != RunState.Running)) return;
            store.Save(Progress.Profile);
            Progress.SubmitScores();
            Reminders?.Refresh();
            dirty = false;
        }

        // ---------------- Combat bridge ----------------

        /// <summary>Stats and equipped skills become the player's combat loadout, used from the next run on.</summary>
        private void ApplyLoadout()
        {
            if (combat == null || !Progress.Profile.HasCharacter) return;
            combat.SetLoadout(BuildLoadout(Progress, combat.Content.skills));
        }

        private string stageId = "";

        /// <summary>Chooses the stage of the next fight. Refused while it is locked.</summary>
        public bool PrepareStage(string id)
        {
            var stage = Progress.Definitions.Stage(id);
            if (stage == null || !Progress.Stages.IsOpen(stage)) return false;
            stageId = id;
            var all = combat.Content.encounters;
            combat.SetEncounters(stage.enemies.ConvertAll(name => all.Find(e => e.enemyName == name)), stage.enemyHp, stage.enemyDamage);
            return true;
        }

        private void WinStage()
        {
            var stage = Progress.Definitions.Stage(stageId);
            if (stage == null) return;
            bool first = Progress.ClearStage(stageId);
            combat.VictoryNote = stage.title + " cleared" + (first ? "\n" + UI.MetaUIManager.Describe(stage.firstClear, Progress.Definitions) : "\n" + UI.MapScreen.RewardsLeft(Progress));
            Save();
        }

        public static PlayerLoadout BuildLoadout(GameProgress progress, IReadOnlyList<SkillData> allSkills)
        {
            var c = progress.Character;
            var equipped = new List<SkillData>();
            foreach (var id in progress.Profile.equippedSkills)
                foreach (var s in allSkills)
                    if (s != null && s.skillName == id) equipped.Add(s);
            return new PlayerLoadout
            {
                bonusHp = GearEffects.BonusHp(c),
                bonusEnergy = progress.Profile.bonusStamina,
                energyGainMultiplier = 1f + (float)GearEffects.EnergyPercent(c) / 100f,
                damageMultiplier = 1f + (float)GearEffects.DamagePercent(c) / 100f,
                skillDamageMultiplier = 1f + (float)GearEffects.SkillDamagePercent(c) / 100f,
                dodgeWindowMultiplier = 1f + (float)GearEffects.WindowPercent(c) / 100f,
                counterBonusMultiplier = 1f + (float)GearEffects.CounterPercent(c) / 100f,
                skills = equipped
            };
        }

        private RunStats currentFight;

        private void OnCombatPhase(CombatPhase from, CombatPhase to)
        {
            if (from == CombatPhase.Training)
            {
                Progress.FinishTraining(); // skipping counts too: it is offered, not forced
                Save();
            }
            if (to == CombatPhase.Intro && currentFight != combat.Stats)
            {
                currentFight = combat.Stats; // a retry keeps the same stats
                Progress.StartFight();
            }
            if (to == CombatPhase.Victory) WinStage();
            if (to != CombatPhase.EnemyDefeated || combat.Enemy == null) return;
            var enemy = combat.Enemy.Data;
            int scale = enemy.tier == EnemyTier.Boss ? 4 : enemy.tier == EnemyTier.Elite ? 2 : 1;
            Progress.RecordVictory(enemy.enemyName, enemy.tier == EnemyTier.Boss,
                new[] { Reward.Of(RewardKind.Exp, 40 * scale), Reward.Of(RewardKind.Coins, 30 * scale) });
        }

        private void OnApplicationPause(bool paused)
        {
            if (Progress == null) return;
            if (paused) { Save(); Reminders.Refresh(); return; }
            Reminders.ClearShown();
            if (Progress.Run.Touch()) Progress.AfterChange();
            sync?.Resume();
        }
        private void OnApplicationQuit() => Save();

        private void OnDestroy()
        {
            if (combat != null) combat.PhaseChanged -= OnCombatPhase;
            Source?.End();
            if (Account == null) return;
            Account.Changed -= OnAccountChanged;
            Application.deepLinkActivated -= Account.HandleLink;
        }
    }
}
