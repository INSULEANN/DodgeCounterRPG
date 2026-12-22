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
    /// UI screens still to be built read from Progress:
    ///   Camp         Profile, Streak.Current, Activity.Day, Quests.TryGetNextMove, Character.CombatUnlocked
    ///   Quests       Quests.List(Daily | Weekly | Season), ClaimQuest
    ///   Leaderboard  SubmitScores, Leaderboard.Fetch
    ///   Shop / Hero  Character.Buy, EquipItem, AssignStat, EquipSkill
    /// </summary>
    public class MetaGameController : MonoBehaviour
    {
        private const float PollSeconds = 1f;
        private const float SaveSeconds = 15f;

        public GameProgress Progress { get; private set; }
        public IActivitySource Source { get; private set; }

        private ProfileStore store;
        private CombatManager combat;
        private float pollTimer, saveTimer;
        private bool dirty;

        public void Init(CombatManager combatManager, ProfileStore profileStore = null, IActivitySource source = null)
        {
            store = profileStore ?? ProfileStore.Default;
            combat = combatManager;
            Progress = new GameProgress(store.Load(), DefaultMetaDefinitions.Create(), new LocalLeaderboardService(), () => System.DateTime.Now);
            Progress.Changed += OnChanged;
            Source = source ?? (Application.isMobilePlatform ? new PhoneActivitySource() : (IActivitySource)new SimulatedActivitySource());
            Source.Begin();
            if (combat != null) combat.PhaseChanged += OnCombatPhase;
            ApplyLoadout();
        }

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
                Progress.AddActivity(Source.Poll(pollTimer));
                pollTimer = 0f;
            }
            saveTimer += Time.unscaledDeltaTime;
            if (saveTimer >= SaveSeconds) Save();
        }

        public void Save()
        {
            saveTimer = 0f;
            if (!dirty || Progress == null) return;
            store.Save(Progress.Profile);
            Progress.SubmitScores();
            dirty = false;
        }

        // ---------------- Combat bridge ----------------

        /// <summary>Stats and equipped skills become the player's combat loadout, used from the next run on.</summary>
        private void ApplyLoadout()
        {
            if (combat == null || !Progress.Profile.HasCharacter) return;
            combat.SetLoadout(BuildLoadout(Progress, combat.Content.skills));
        }

        /// <summary>PLACEHOLDER balance: +2% damage per Strength, +4 HP per Vitality, +2 energy per Focus. Agility is unused so far.</summary>
        public static PlayerLoadout BuildLoadout(GameProgress progress, IReadOnlyList<SkillData> allSkills)
        {
            var c = progress.Character;
            var equipped = new List<SkillData>();
            foreach (var id in progress.Profile.equippedSkills)
                foreach (var s in allSkills)
                    if (s != null && s.skillName == id) equipped.Add(s);
            return new PlayerLoadout
            {
                bonusHp = c.Stat(StatType.Vitality) * 4,
                bonusEnergy = c.Stat(StatType.Focus) * 2 + progress.Profile.bonusStamina,
                damageMultiplier = 1f + c.Stat(StatType.Strength) * 0.02f,
                skills = equipped
            };
        }

        private void OnCombatPhase(CombatPhase from, CombatPhase to)
        {
            if (to != CombatPhase.EnemyDefeated || combat.Enemy == null) return;
            var enemy = combat.Enemy.Data;
            int scale = enemy.tier == EnemyTier.Boss ? 4 : enemy.tier == EnemyTier.Elite ? 2 : 1;
            Progress.RecordVictory(enemy.enemyName, enemy.tier == EnemyTier.Boss,
                new[] { Reward.Of(RewardKind.Exp, 40 * scale), Reward.Of(RewardKind.Coins, 30 * scale) });
        }

        private void OnApplicationPause(bool paused) { if (paused) Save(); }
        private void OnApplicationQuit() => Save();

        private void OnDestroy()
        {
            if (combat != null) combat.PhaseChanged -= OnCombatPhase;
            Source?.End();
        }
    }
}
