using System;
using System.Collections;
using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.InputHandling;
using DodgeCounter.Presentation;
using DodgeCounter.UI;
using UnityEngine;

namespace DodgeCounter.Combat
{
    public class RunStats
    {
        public int perfects, normals, parries, feintsRead, failures, damageDealt, damageTaken, enemiesDefeated, combosSurvived, bestStreak;
    }

    /// <summary>
    /// Orchestrates one run: the combat state machine
    ///   Intro -> EnemyTurnStart -> EnemyCombo -> ComboComplete -> PlayerCommand -> PlayerAction -> (EnemyTurnStart | free turn | EnemyDefeated)
    /// Combat rules live in Core (ComboRunner, DodgeEvaluator, CombatFlow, CounterBonus); this class connects them to
    /// input, the characters, effects, audio and UI. It never decides dodge success itself.
    /// </summary>
    public partial class CombatManager : MonoBehaviour
    {
        // ---------------- wiring ----------------
        private GameContent content;
        private CombatSettings settings;
        private Transform world;
        private CombatUIManager ui;
        private CombatEffectsManager fx;
        private AudioManager sfx;
        private MusicManager music;
        private PlayerInputHandler input;
        private TelegraphIndicator indicator;
        private PlayerController player;
        private EnemyController enemy;

        private readonly StateMachine<CombatPhase> fsm = new StateMachine<CombatPhase>();
        private EnemyAI ai;
        private SkillSystem skills;
        private InventorySystem inventory;

        private PlayerLoadout loadout = new PlayerLoadout();
        private PlayerLoadout pendingLoadout;
        private int PlayerMaxHp => Difficulty.Current.playerMaxHp + loadout.bonusHp;
        private int PlayerMaxEnergy => settings.maxEnergy + loadout.bonusEnergy;

        private IReadOnlyList<EnemyData> encounters; // of this run: a stage, or all of them
        private float enemyHpScale = 1f, enemyDamageScale = 1f; // how strong the stage makes them
        private int encounterIndex;
        private CounterBonus bonus = CounterBonus.None;
        private bool freeTurn;
        private int streak;                 // consecutive successful reads across combos
        private ComboData forcedCombo;      // a phase's opening combo
        private SkillData pendingSkill;
        private ItemData pendingItem;
        private Action resultPrimary, resultSecondary;
        private Coroutine actionRoutine;
        private Action campExit;            // set when the RPG layer is running

        // ---------------- public state (debug overlay, tests) ----------------
        public ComboRunner Runner { get; } = new ComboRunner();
        public CombatPhase Phase => fsm.HasState ? fsm.Current : CombatPhase.None;
        public double TimeInPhase => fsm.TimeInState;
        public DifficultyManager Difficulty { get; private set; }
        public EnemyController Enemy => enemy;
        public PlayerController Player => player;
        public GameContent Content => content;
        public EnemyAI AI => ai;
        public RunStats Stats { get; private set; } = new RunStats();
        public CounterBonus Bonus => bonus;
        public int EncounterIndex => encounterIndex;
        public int Streak => streak;
        public MusicManager Music => music;
        /// <summary>(from, to) - lets other systems react to the fight without touching combat code.</summary>
        public event Action<CombatPhase, CombatPhase> PhaseChanged;

        public readonly List<DodgeEvaluation> History = new List<DodgeEvaluation>();
        public readonly List<string> HistoryNames = new List<string>();
        public bool HasLastEvaluation { get; private set; }
        public DodgeEvaluation LastEvaluation { get; private set; }
        public double LastPressTime { get; private set; } = double.NaN;
        public AttackData TestAttack { get; set; }
        public bool GodMode
        {
            get => player != null && player.Health.Invulnerable;
            set { if (player != null) player.Health.Invulnerable = value; }
        }

        public event Action<DodgeEvaluation> DodgeEvaluated;

        // =====================================================================
        // Setup
        // =====================================================================

        public void Init(GameContent gameContent, Transform worldRoot, CombatUIManager combatUi, CombatEffectsManager effects,
            AudioManager audioManager, MusicManager musicManager, PlayerInputHandler inputHandler)
        {
            content = gameContent;
            encounters = content.encounters;
            settings = content.combatSettings != null ? content.combatSettings : ScriptableObject.CreateInstance<CombatSettings>();
            world = worldRoot;
            ui = combatUi;
            fx = effects;
            sfx = audioManager;
            music = musicManager;
            input = inputHandler;

            Difficulty = new DifficultyManager(content.difficulties, content.defaultDifficultyIndex, settings.defaultIndicatorMode);
            Difficulty.Changed += OnDifficultyChanged;

            var playerGo = new GameObject("Player");
            playerGo.transform.SetParent(world, false);
            playerGo.transform.localPosition = new Vector3(0f, -3.95f, 0f);
            player = playerGo.AddComponent<PlayerController>();
            player.Init(PlayerMaxHp, settings.maxEnergy, settings.startingEnergy);
            player.Health.Changed += (cur, max, delta) => ui.SetPlayerHp(cur, max);
            player.Energy.Changed += (cur, max, delta) => ui.SetPlayerEnergy(cur, max);
            player.Statuses.Changed += () => ui.SetPlayerStatus(DescribeStatuses(player.Statuses));
            ui.SetPlayerHp(player.Health.Current, player.Health.Max, true);
            ui.SetPlayerEnergy(player.Energy.Current, player.Energy.Max, true);

            var indicatorGo = new GameObject("TelegraphIndicator");
            indicatorGo.transform.SetParent(world, false);
            indicator = indicatorGo.AddComponent<TelegraphIndicator>();
            indicator.Init();
            indicator.Mode = Difficulty.Indicators;

            skills = new SkillSystem(settings, content.basicAttack, content.skills);
            inventory = new InventorySystem(content.items);
            ai = new EnemyAI(Environment.TickCount);

            Runner.AttackStarted += OnAttackStarted;
            Runner.InputCommitted += OnInputCommitted;
            Runner.AttackResolved += OnAttackResolved;
            Runner.ComboFinished += OnComboFinished;

            input.DirectionPressed += OnDirection;
            input.DodgeButtonPressed += OnDodgeButton;
            input.ConfirmPressed += () => { if (Paused) Resume(); else ui.HandleConfirm(); };
            input.BackPressed += OnBack; // also the back button of an Android phone
            input.NumberPressed += n => { if (!Paused) ui.HandleNumber(n); };
            input.DebugKeyPressed += OnDebugKey;

            ui.AttackChosen += () => ChooseSkill(content.basicAttack);
            ui.SkillChosen += ChooseSkill;
            ui.ItemChosen += ChooseItem;
            ui.MenuMoved += () => sfx.Play(Sfx.UiMove, 0.6f);
            ui.MenuDenied += () => sfx.Play(Sfx.UiDeny);
            ui.StartRequested += idx => { if (Phase == CombatPhase.None) { Difficulty.Apply(idx); StartRun(); } };
            ui.CampRequested += () => { if (Phase == CombatPhase.None) LeaveRun(); };
            ui.TrainingRequested += () => { if (Phase == CombatPhase.None) StartTraining(); };
            ui.PauseRequested += Pause;
            ui.ResumeRequested += Resume;
            ui.LeaveRequested += LeaveFight;
            ui.CycleIndicatorsRequested += () => Difficulty.CycleIndicators();
            ui.PrimaryResultAction += () => { var a = resultPrimary; ClearResult(); a?.Invoke(); };
            ui.SecondaryResultAction += () => { var a = resultSecondary; ClearResult(); a?.Invoke(); };

            DefineStates();
            fsm.Changed += (from, to) => { UpdateMusic(to); PhaseChanged?.Invoke(from, to); };
            OnDifficultyChanged();
            ShowTitle();
        }

        private void DefineStates()
        {
            fsm.Define(CombatPhase.None, null, null, null);
            fsm.Define(CombatPhase.Intro, EnterIntro, dt => { if (fsm.TimeInState > 1.6) fsm.ChangeState(CombatFlow.AfterIntro()); }, null);
            fsm.Define(CombatPhase.EnemyTurnStart, EnterEnemyTurnStart, dt => { if (fsm.TimeInState > 0.8) fsm.ChangeState(CombatFlow.AfterEnemyTurnStart()); }, null);
            fsm.Define(CombatPhase.EnemyCombo, EnterEnemyCombo, TickEnemyCombo, ExitEnemyCombo);
            fsm.Define(CombatPhase.ComboComplete, EnterComboComplete, dt => { if (fsm.TimeInState > 0.95) fsm.ChangeState(CombatFlow.AfterComboComplete()); }, null);
            fsm.Define(CombatPhase.PlayerCommand, EnterPlayerCommand, null, null);
            fsm.Define(CombatPhase.PlayerAction, EnterPlayerAction, null, null);
            fsm.Define(CombatPhase.EnemyDefeated, EnterEnemyDefeated, null, null);
            fsm.Define(CombatPhase.Victory, EnterVictory, null, null);
            fsm.Define(CombatPhase.Defeat, EnterDefeat, null, null);
            fsm.Define(CombatPhase.Training, EnterTraining, TickEnemyCombo, ExitTraining);
        }

        private void UpdateMusic(CombatPhase phase)
        {
            if (music == null) return;
            switch (phase)
            {
                case CombatPhase.None: music.SetMood(MusicManager.Mood.Title); break;
                case CombatPhase.Intro:
                case CombatPhase.EnemyTurnStart:
                case CombatPhase.EnemyCombo: music.SetMood(MusicManager.Mood.EnemyTurn); break;
                case CombatPhase.ComboComplete:
                case CombatPhase.PlayerCommand:
                case CombatPhase.PlayerAction:
                case CombatPhase.Training: music.SetMood(MusicManager.Mood.PlayerTurn); break;
                default: music.SetMood(MusicManager.Mood.Quiet); break;
            }
            float tier = enemy == null ? 0f : enemy.Data.tier == EnemyTier.Boss ? 0.4f : enemy.Data.tier == EnemyTier.Elite ? 0.2f : 0f;
            music.SetPressure(tier + (enemy != null ? enemy.PhaseIndex * 0.3f : 0f));
        }

        private void Update()
        {
            ui.SetPauseButton(CanPause && !Paused);
            if (Paused) TickPause();
            else fsm.Tick(Time.deltaTime);
        }

        // =====================================================================
        // Run flow
        // =====================================================================

        public void ShowTitle()
        {
            Unpause();
            ResetTransient();
            if (enemy != null) { Destroy(enemy.gameObject); enemy = null; }
            fsm.ChangeState(CombatPhase.None);
            player.ResetForEncounter(PlayerMaxHp, true, 1f);
            ui.SetCounterInfo("");
            ui.ShowStartScreen(Difficulty.Index, Difficulty.PresetName, Difficulty.Indicators);
        }

        /// <summary>Gives the title and result screens a way back to camp. Without it they lead to the title screen.</summary>
        public void SetCampExit(Action exit)
        {
            campExit = exit;
            ui.SetCampButtonVisible(exit != null);
        }

        private string ExitLabel => campExit != null ? "Back to Camp" : "Title Screen";

        /// <summary>Ends the run: back to camp, or to the title screen when combat runs alone.</summary>
        public void LeaveRun()
        {
            ShowTitle();
            campExit?.Invoke();
        }

        /// <summary>Character stats and equipped skills. Takes effect when the next run starts.</summary>
        public void SetLoadout(PlayerLoadout value) => pendingLoadout = value ?? new PlayerLoadout();

        /// <summary>The enemies of the next run. Null or empty = all of them.</summary>
        public void SetEncounters(IReadOnlyList<EnemyData> enemies, float hpScale = 1f, float damageScale = 1f)
        {
            encounters = enemies != null && enemies.Count > 0 ? enemies : content.encounters;
            enemyHpScale = hpScale;
            enemyDamageScale = damageScale;
        }

        /// <summary>Extra line on the victory screen, such as a stage reward. Cleared when a run starts.</summary>
        public string VictoryNote { get; set; } = "";

        public void StartRun()
        {
            VictoryNote = "";
            ApplyPendingLoadout();
            ui.HideStartScreen();
            Stats = new RunStats();
            History.Clear();
            HistoryNames.Clear();
            encounterIndex = 0;
            ResetPlayerFull();
            fsm.ChangeState(CombatPhase.Intro);
        }

        private void ApplyPendingLoadout()
        {
            if (pendingLoadout == null) return;
            loadout = pendingLoadout;
            pendingLoadout = null;
            skills = new SkillSystem(settings, content.basicAttack, loadout.skills ?? content.skills, loadout.damageMultiplier, loadout.skillDamageMultiplier);
        }

        public void RetryEncounter()
        {
            ResetTransient();
            ResetPlayerFull();
            fsm.ChangeState(CombatPhase.Intro);
        }

        private void NextEncounter()
        {
            encounterIndex++;
            player.ResetForEncounter(PlayerMaxHp, false, content.healBetweenEncounters);
            fsm.ChangeState(CombatPhase.Intro);
        }

        private void ResetPlayerFull()
        {
            player.Health.Reset(PlayerMaxHp, PlayerMaxHp);
            player.Energy.Reset(PlayerMaxEnergy, settings.startingEnergy + loadout.bonusEnergy);
            inventory.Refill();
            player.Statuses.Clear();
            streak = 0;
            player.ResetForEncounter(PlayerMaxHp, true, 1f);
        }

        private void ResetTransient()
        {
            if (actionRoutine != null) StopCoroutine(actionRoutine);
            actionRoutine = null;
            StopAllCoroutines();
            Runner.Abort();
            indicator.Hide();
            fx.ResetTime();
            fx.ClearAll();
            ui.HideResult();
            ui.HideCommandMenu();
            ClearResult();
            bonus = CounterBonus.None;
            freeTurn = false;
            forcedCombo = null;
            pendingItem = null;
            pendingSkill = null;
        }

        // =====================================================================
        // States
        // =====================================================================

        private void EnterIntro()
        {
            ResetTransient();
            var data = encounters[Mathf.Clamp(encounterIndex, 0, encounters.Count - 1)];
            SpawnEnemy(data);
            ui.ShowDodgeControls(true);
            ui.SetDodgeInteractable(false);
            ui.SetComboPips(0);
            ui.SetCounterInfo(data.description);
            string tier = data.tier == EnemyTier.Boss ? "BOSS" : data.tier == EnemyTier.Elite ? "ELITE" : "";
            ui.ShowBanner((tier.Length > 0 ? tier + "  -  " : "") + data.enemyName + "\n<size=40>Encounter " + (encounterIndex + 1) + " / " + encounters.Count + "</size>",
                1.6f, data.tier == EnemyTier.Boss ? new Color(1f, 0.4f, 0.35f) : new Color(1f, 0.92f, 0.75f));
            sfx.Play(Sfx.TurnStart);
        }

        private void SpawnEnemy(EnemyData data) => SpawnEnemy(data, enemyHpScale);

        private void SpawnEnemy(EnemyData data, float hpScale)
        {
            if (enemy != null) Destroy(enemy.gameObject);
            var go = new GameObject("Enemy_" + data.enemyName);
            go.transform.SetParent(world, false);
            go.transform.localPosition = new Vector3(0f, -0.75f, 0f);
            enemy = go.AddComponent<EnemyController>();
            enemy.Init(data, Difficulty.Current, hpScale);
            enemy.Health.Changed += (cur, max, d) => ui.SetEnemyHp(cur, max);
            enemy.Stagger.Changed += (cur, max, d) => ui.SetEnemyStagger(cur, max);
            enemy.Statuses.Changed += RefreshEnemyStatus;
            var marks = new List<float>();
            foreach (var p in data.phases) marks.Add(p.hpThreshold);
            ui.SetPhaseMarks(marks);
            ui.SetEnemy(data, enemy.Health.Current, enemy.Health.Max, enemy.Stagger.Current, enemy.Stagger.Max);
        }

        private void EnterEnemyTurnStart()
        {
            ui.HideCommandMenu();
            ui.ShowDodgeControls(true);
            ui.SetDodgeInteractable(true);
            ui.SetCounterInfo("");
            ui.ShowBanner("ENEMY TURN", 0.9f, new Color(1f, 0.45f, 0.35f));
            sfx.Play(Sfx.TurnStart, 0.8f);
            bonus = CounterBonus.None;
        }

        private void EnterEnemyCombo()
        {
            List<AttackData> attacks;
            string comboLabel;
            if (TestAttack != null)
            {
                attacks = new List<AttackData> { TestAttack, TestAttack, TestAttack };
                comboLabel = "TEST: " + TestAttack.attackName + " x3";
            }
            else
            {
                attacks = ai.ChooseCombo(enemy.Data, enemy.Health.Fraction, Difficulty.Index, Difficulty.Current.comboLengthBonus, forcedCombo);
                forcedCombo = null;
                comboLabel = ai.LastComboName;
            }
            var specs = EnemyAttackController.BuildSpecs(attacks, Difficulty.Current, enemy.Data, enemy.CurrentPhase,
                enemyDamageScale * (float)enemy.Statuses.ReductionMultiplier(StatusKind.Weaken));
            ui.SetComboPips(specs.Count);
            ui.SetCounterInfo("<color=#BBBBBB>" + comboLabel + "</color>");
            indicator.Mode = Difficulty.Indicators;
            Runner.Start(specs, CurrentWindows());
        }

        private void TickEnemyCombo(double dt)
        {
            Runner.Windows = CurrentWindows(); // live-tunable from the debug panel
            Runner.Tick(dt);
            if (Phase != CombatPhase.EnemyCombo && Phase != CombatPhase.Training) return;
            if (Runner.IsRunning && Runner.CurrentStage == ComboRunner.Stage.Active)
            {
                enemy.SampleAttack(Runner.Time);
                indicator.Tick(Runner.Time, player.HitPoint);
            }
        }

        /// <summary>Difficulty windows, widened by the loadout and tightened while the player is dazed.</summary>
        private DodgeWindows CurrentWindows() => (Phase == CombatPhase.Training ? TrainingDifficulty.ToWindows() : Difficulty.Windows).Scaled(player.Statuses.ReductionMultiplier(StatusKind.Daze) * loadout.dodgeWindowMultiplier);

        private void ExitEnemyCombo()
        {
            indicator.Hide();
            ui.SetDodgeInteractable(false);
        }

        private void EnterComboComplete()
        {
            Stats.combosSurvived++;
            TickPoison();
            player.Statuses.EndTurn();
            enemy.Statuses.EndTurn(StatusKind.Weaken);
            bonus = loadout.Counter(CounterBonusCalculator.Compute(Runner.Summary, settings.ToCounterConfig()));
            if (bonus.BonusEnergy > 0) player.Energy.Add(bonus.BonusEnergy);
            ui.ShowDodgeControls(false);
            ui.ShowBanner("YOUR TURN", 1.0f, new Color(1f, 0.85f, 0.4f));
            ui.SetCounterInfo(FormatBonus(bonus, Runner.Summary != null ? Runner.Summary.Parries : 0));
            if (bonus.Flawless) ui.ShowFeedback("FLAWLESS!", new Color(1f, 0.82f, 0.25f), 1.1f, 1.0f);
            sfx.Play(Sfx.TurnStart);
        }

        /// <summary>Poison hurts after the enemy's turn but never kills: only an attack can end the run.</summary>
        private void TickPoison()
        {
            int damage = Mathf.Min(player.Statuses.TickDamage(StatusKind.Poison), player.Health.Current - 1);
            if (damage <= 0) return;
            int dealt = player.Health.TakeDamage(damage);
            Stats.damageTaken += dealt;
            sfx.Play(Sfx.PoisonTick);
            fx.Sparkle(player.HitPoint, StatusColor(StatusKind.Poison), 10);
            fx.DamageNumber(player.HitPoint + Vector3.up * 0.6f, "-" + dealt, StatusColor(StatusKind.Poison), 0.8f);
        }

        /// <summary>Bleed hurts before the enemy's turn and can finish it off.</summary>
        private void TickBleed()
        {
            int damage = enemy.Statuses.TickDamage(StatusKind.Bleed);
            if (damage <= 0) return;
            int dealt = enemy.Health.TakeDamage(damage);
            Stats.damageDealt += dealt;
            enemy.Statuses.EndTurn(StatusKind.Bleed);
            sfx.Play(Sfx.BleedCut);
            fx.Burst(enemy.HitPoint, 12, StatusColor(StatusKind.Bleed), 4f);
            fx.DamageNumber(enemy.HitPoint + Vector3.up * 0.5f, "-" + dealt, StatusColor(StatusKind.Bleed), 0.9f);
            if (enemy.Health.IsDead) KnockOut();
            else enemy.PlayHurt(0.15f, false);
        }

        private void KnockOut()
        {
            enemy.PlayDeath();
            fx.SlowMotion(0.25f, 0.7f);
            fx.Flash(Color.white, 0.5f);
            fx.ZoomPunch(enemy.HitPoint, 1.6f);
            fx.SpeedLines(enemy.HitPoint, Color.white, 26);
            sfx.Play(Sfx.SubDrop);
            music.Duck(0.1f, 0.8f);
            ui.ShowFeedback("K.O.!", new Color(1f, 0.8f, 0.25f), 1.4f, 1.3f);
        }

        /// <summary>The enemy shakes off its ailments and opens the next phase with its signature combo.</summary>
        private IEnumerator RunPhaseShift()
        {
            const float duration = 1.7f;
            var phase = enemy.AdvancePhase();
            enemy.Statuses.Clear();
            forcedCombo = phase.openingCombo;
            UpdateMusic(Phase);
            enemy.PlayRoar(duration);
            ui.SetEnemyPhase(enemy.Data, enemy.PhaseIndex);
            yield return AnimationController.Wait(duration * 0.3f);
            ui.ShowBanner(phase.phaseName, 1.3f, Color.Lerp(phase.auraColor, Color.white, 0.25f));
            sfx.Play(Sfx.Roar);
            music.Duck(0.25f, 0.6f);
            fx.AddTrauma(0.8f);
            fx.Flash(phase.auraColor, 0.35f);
            fx.ZoomPunch(enemy.HeadPoint, 1.4f);
            fx.Ring(enemy.HitPoint, phase.auraColor, 0.6f, 7f, 0.6f);
            fx.Burst(enemy.HitPoint, 30, phase.auraColor, 11f);
            yield return AnimationController.Wait(duration * 0.7f);
        }

        private static Color StatusColor(StatusKind kind)
        {
            switch (kind)
            {
                case StatusKind.Poison: return new Color(0.45f, 1f, 0.4f);
                case StatusKind.Daze: return new Color(1f, 0.9f, 0.4f);
                case StatusKind.Bleed: return new Color(1f, 0.25f, 0.3f);
                default: return new Color(0.6f, 0.75f, 1f);
            }
        }

        private static string DescribeStatuses(StatusSet set)
        {
            var parts = new List<string>();
            foreach (var kind in set.Active)
                parts.Add("<color=#" + ColorUtility.ToHtmlStringRGB(StatusColor(kind)) + ">" + kind.ToString().ToUpperInvariant() + " " + set.TurnsLeft(kind) + "</color>");
            return string.Join("  ", parts);
        }

        private void RefreshEnemyStatus()
        {
            if (enemy == null) return;
            string text = DescribeStatuses(enemy.Statuses);
            if (enemy.Stagger.IsBroken) text = text.Length > 0 ? "BROKEN  " + text : "BROKEN";
            ui.SetEnemyStatus(text);
        }

        private static string FormatBonus(CounterBonus b, int parries)
        {
            var parts = new List<string>();
            var counts = new List<string>();
            if (b.Perfects > 0) counts.Add(b.Perfects + " PERFECT");
            if (parries > 0) counts.Add(parries + " PARRY");
            string detail = counts.Count > 0 ? "  (" + string.Join(", ", counts) + ")" : "";
            if (b.DamageMultiplier > 1.001) parts.Add("COUNTER x" + b.DamageMultiplier.ToString("0.00") + detail);
            else if (parries > 0) parts.Add(parries + " PARRY");
            if (b.Flawless) parts.Add("FLAWLESS +" + b.BonusEnergy + " EP");
            if (b.CounterChance) parts.Add("<color=#FFD24A>COUNTER CHANCE!</color>");
            return parts.Count == 0 ? "<color=#999999>No counter bonus - dodge perfectly to power up</color>" : string.Join("   ", parts);
        }

        private void EnterPlayerCommand()
        {
            ui.ShowCommandMenu(new CommandMenuContext
            {
                basicAttack = content.basicAttack,
                skills = skills.Skills,
                canUseSkill = s => skills.CanUse(s, player.Energy),
                isEmpowered = s => skills.IsEmpowered(s, bonus),
                items = inventory.Items,
                itemCount = inventory.Count,
                canUseItem = it => inventory.CanUse(it, player.Health, player.Energy, player.Statuses),
                energy = player.Energy.Current
            });
        }

        public void ChooseSkill(SkillData skill)
        {
            if (Phase == CombatPhase.Training) { ChooseTrainingSkill(skill); return; }
            if (Phase != CombatPhase.PlayerCommand || skill == null) return;
            if (!skills.CanUse(skill, player.Energy)) { sfx.Play(Sfx.UiDeny); return; }
            pendingSkill = skill;
            pendingItem = null;
            sfx.Play(Sfx.UiConfirm);
            fsm.ChangeState(CombatFlow.AfterCommandChosen());
        }

        public void ChooseItem(ItemData item)
        {
            if (Phase == CombatPhase.Training) { sfx.Play(Sfx.UiDeny); return; } // the lesson is to strike back
            if (Phase != CombatPhase.PlayerCommand || item == null) return;
            if (!inventory.CanUse(item, player.Health, player.Energy, player.Statuses)) { sfx.Play(Sfx.UiDeny); return; }
            pendingItem = item;
            pendingSkill = null;
            sfx.Play(Sfx.UiConfirm);
            fsm.ChangeState(CombatFlow.AfterCommandChosen());
        }

        private void EnterPlayerAction()
        {
            ui.HideCommandMenu();
            actionRoutine = StartCoroutine(RunPlayerAction());
        }

        private IEnumerator RunPlayerAction()
        {
            if (pendingItem != null)
            {
                var item = pendingItem;
                pendingItem = null;
                ui.ShowFeedback(item.itemName, item.color, 0.8f, 0.9f);
                yield return player.PerformItem(() =>
                {
                    int restored = inventory.Use(item, player.Health, player.Energy, player.Statuses);
                    sfx.Play(Sfx.Heal);
                    fx.Sparkle(player.HitPoint, item.color, 16);
                    fx.DamageNumber(player.HitPoint + Vector3.up * 0.6f, "+" + restored + (item.kind == ItemKind.Energy ? " EP" : " HP"),
                        item.kind != ItemKind.Energy ? new Color(0.5f, 1f, 0.5f) : new Color(0.5f, 0.8f, 1f), 0.9f);
                });
            }
            else if (pendingSkill != null)
            {
                var skill = pendingSkill;
                pendingSkill = null;
                if (skill.energyCost > 0) player.Energy.TrySpend(skill.energyCost);
                bool empowered = skills.IsEmpowered(skill, bonus);
                string title = empowered ? (skill == content.basicAttack ? "RIPOSTE!" : skill.skillName.ToUpperInvariant() + "!") : skill.skillName;
                ui.ShowFeedback(title, empowered ? new Color(1f, 0.82f, 0.25f) : new Color(0.9f, 0.9f, 0.95f), empowered ? 1.0f : 0.75f, 0.8f);
                sfx.Play(skill.impactTier == ImpactTier.Heavy ? Sfx.HeavySwing : Sfx.Whoosh, 0.8f);
                yield return player.PerformSkill(skill, i => ApplyHit(skill, i));
                if (skill.energyGain > 0) player.Energy.Add(loadout.EnergyGain(skill.energyGain));
            }

            bonus = CounterBonus.None;
            ui.SetCounterInfo("");
            yield return AnimationController.Wait(0.25f);
            if (enemy.Health.IsDead) yield return AnimationController.Wait(0.5f);

            bool brokeNow = !enemy.Health.IsDead && enemy.Stagger.IsBroken && !freeTurn;
            if (freeTurn && !brokeNow)
            {
                freeTurn = false;
                if (!enemy.Health.IsDead)
                {
                    enemy.RecoverFromBreak();
                    RefreshEnemyStatus();
                }
            }
            if (brokeNow)
            {
                freeTurn = true;
                ui.ShowBanner("BREAK!  FREE TURN", 1.0f, new Color(1f, 0.65f, 0.2f));
            }
            else if (!enemy.Health.IsDead)
            {
                // The enemy's turn is next: bleed first, then a phase change if this turn's damage earned one.
                TickBleed();
                if (enemy.Health.IsDead) yield return AnimationController.Wait(0.75f);
                else if (enemy.PhasePending) yield return RunPhaseShift();
            }
            actionRoutine = null;
            fsm.ChangeState(CombatFlow.AfterPlayerAction(enemy.Health.IsDead, player.Health.IsDead, brokeNow));
        }

        private void ApplyHit(SkillData skill, int hitIndex)
        {
            if (enemy == null || enemy.Health.IsDead) return;
            var r = skills.ComputeHit(skill, hitIndex, bonus, enemy.Stagger.IsBroken);
            int dealt = enemy.Health.TakeDamage(r.damage);
            Stats.damageDealt += dealt;
            bool broke = enemy.Stagger.AddStagger(r.stagger);

            ImpactTier tier = skill.impactTier;
            if (r.critical && tier == ImpactTier.Normal) tier = ImpactTier.Skill;
            if (r.critical && tier == ImpactTier.Skill) tier = ImpactTier.Heavy;
            var profile = settings.Profile(tier);
            bool heavy = tier == ImpactTier.Heavy || tier == ImpactTier.EnemyCritical;

            Vector3 hp = enemy.HitPoint;
            // Alternate the blow's direction so a flurry rocks the target from side to side.
            var blow = new Vector2(hitIndex % 2 == 0 ? -0.8f : 0.8f, heavy ? 0.9f : 0.5f);
            fx.DirectionalImpact(profile, hp, blow, new Color(1f, 0.8f, 0.45f));
            if (heavy) music.Duck(0.35f, 0.25f);
            fx.SlashArc(hp, UnityEngine.Random.Range(-40f, 40f) + (hitIndex % 2 == 0 ? 0f : 180f), heavy ? 3.2f : 2.3f, new Color(1f, 1f, 1f, 0.9f));
            sfx.Play(Sfx.Slash, 0.8f);
            sfx.PlayImpact(heavy, skill.sfx, 1f + 0.07f * hitIndex);
            enemy.PlayHurt(profile.knockback, heavy);
            fx.DamageNumber(hp + Vector3.up * 0.8f, (r.critical ? "CRIT " : "") + dealt,
                r.critical ? new Color(1f, 0.82f, 0.25f) : Color.white, profile.damageTextScale * (r.critical ? 1.15f : 1f));

            if (broke)
            {
                RefreshEnemyStatus();
                ui.ShowFeedback("BREAK!", new Color(1f, 0.6f, 0.15f), 1.2f, 1.0f);
                sfx.Play(Sfx.Break);
                fx.Flash(new Color(1f, 0.6f, 0.2f), 0.3f);
                fx.AddTrauma(0.3f);
                enemy.PlayBroken();
            }

            if (enemy.Health.IsDead) { KnockOut(); return; }
            if (hitIndex == Mathf.Max(1, skill.hits) - 1 && skill.applies != StatusKind.None)
            {
                enemy.Statuses.Apply(skill.applies, skill.statusTurns, skills.StatusPower(skill));
                fx.Ring(hp, StatusColor(skill.applies), 0.5f, 3f, 0.35f);
                fx.DamageNumber(hp + Vector3.up * 1.6f, skill.applies.ToString().ToUpperInvariant(), StatusColor(skill.applies), 0.7f);
            }
        }

        private void EnterEnemyDefeated()
        {
            Stats.enemiesDefeated++;
            ui.HideCommandMenu();
            ui.SetEnemyStatus("DEFEATED");
            ui.ShowBanner(enemy.Data.enemyName + "\n<size=48>DEFEATED</size>", 1.6f, new Color(1f, 0.85f, 0.4f));
            bool more = encounterIndex + 1 < encounters.Count;
            if (!more)
            {
                fsm.ChangeState(CombatFlow.AfterEnemyDefeated(false));
                return;
            }
            var next = encounters[encounterIndex + 1];
            StartCoroutine(After(1.8f, () => ShowResult("CLEARED", new Color(1f, 0.85f, 0.4f),
                "Next: <b>" + next.enemyName + "</b>" + (next.tier != EnemyTier.Normal ? "  (" + next.tier + ")" : "") + "\n" + next.description +
                "\n\nYou recover " + Mathf.RoundToInt(content.healBetweenEncounters * 100) + "% HP.",
                "Continue", NextEncounter, campExit != null ? ExitLabel : null, LeaveRun)));
        }

        private void EnterVictory()
        {
            ui.ShowDodgeControls(false);
            player.PlayVictory();
            sfx.Play(Sfx.Victory);
            StartCoroutine(After(1.4f, () => ShowResult("VICTORY", new Color(1f, 0.85f, 0.35f), (VictoryNote.Length > 0 ? "<color=#FFD24A>" + VictoryNote + "</color>\n\n" : "") + StatsText(),
                "Play Again", StartRun, ExitLabel, LeaveRun)));
        }

        private void EnterDefeat()
        {
            Runner.Abort();
            if (actionRoutine != null) StopCoroutine(actionRoutine);
            enemy.CancelAttack();
            indicator.Hide();
            ui.ShowDodgeControls(false);
            ui.HideCommandMenu();
            player.PlayDeath();
            sfx.Play(Sfx.Defeat);
            fx.SlowMotion(0.3f, 0.8f);
            StartCoroutine(After(1.6f, () => ShowResult("DEFEATED", new Color(0.9f, 0.25f, 0.2f), StatsText(),
                "Retry Encounter", RetryEncounter, ExitLabel, LeaveRun)));
        }

        private string StatsText()
        {
            return "Enemies defeated: " + Stats.enemiesDefeated + " / " + encounters.Count +
                   "\nPerfect dodges: " + Stats.perfects + "    Dodges: " + Stats.normals +
                   "\nParries: " + Stats.parries + "    Feints read: " + Stats.feintsRead + "    Hits taken: " + Stats.failures +
                   "\nBest streak: " + Stats.bestStreak +
                   "\nDamage dealt: " + Stats.damageDealt + "    Damage taken: " + Stats.damageTaken +
                   "\nDifficulty: " + Difficulty.Current.displayName;
        }

        private void ShowResult(string title, Color color, string body, string primary, Action onPrimary, string secondary, Action onSecondary)
        {
            resultPrimary = onPrimary;
            resultSecondary = onSecondary;
            ui.ShowResult(title, color, body, primary, secondary);
        }

        private void ClearResult()
        {
            resultPrimary = null;
            resultSecondary = null;
            ui.HideResult();
        }

        private IEnumerator After(float seconds, Action action)
        {
            float t = 0f;
            while (t < seconds) { if (!Paused) t += Time.unscaledDeltaTime; yield return null; }
            action();
        }

        // =====================================================================
        // Combo runner events
        // =====================================================================

        private void OnAttackStarted(int index, AttackSpec spec)
        {
            enemy.BeginAttack(spec, Runner.AttackStartTime);
            indicator.Begin(spec, Runner.AttackStartTime);
            ui.HighlightPip(index);
            var data = spec.Source as AttackData;
            if (data != null && data.telegraphSfx != null) sfx.PlayClip(data.telegraphSfx);
            else if (spec.Required == DodgeDirection.None) sfx.Play(Sfx.Taunt, 0.6f);
            else sfx.Play(spec.Heavy ? Sfx.TelegraphHeavy : Sfx.TelegraphTick, spec.Heavy ? 0.9f : 0.5f);
        }

        private void OnInputCommitted(int index, AttackSpec spec, DodgeEvaluation eval)
        {
            LastPressTime = eval.InputTime;
            player.Dodge.StartDodge(eval);
            sfx.Play(Sfx.Whoosh, 0.75f, 0.1f);
            ui.FlashDodgeButton(eval.Input);
        }

        private void OnAttackResolved(int index, AttackSpec spec, DodgeEvaluation eval)
        {
            indicator.Hide();
            ui.SetPipResult(index, eval.Result);
            Record(eval, spec);
            var data = spec.Source as AttackData;

            if (data != null && data.attackType.IsSlam())
                fx.GroundSlam(Vector3.Lerp(player.transform.position, enemy.transform.position, 0.3f), eval.IsSuccess ? 0.7f : 1f);

            if (eval.IsSuccess)
            {
                streak++;
                Stats.bestStreak = Mathf.Max(Stats.bestStreak, streak);
                string streakLabel = streak >= 3 ? "\n<size=48>STREAK x" + streak + "</size>" : "";
                float climb = 1f + 0.04f * Mathf.Min(streak - 1, 8); // cues rise in pitch as the streak grows
                if (eval.Result == DodgeResult.Parry) enemy.ResolveParried((float)spec.Recovery);
                else enemy.ResolveAttack(true, (float)spec.Recovery);
                player.Dodge.OnResolved(eval);
                switch (eval.Result)
                {
                    case DodgeResult.Parry:
                        Stats.parries++;
                        player.Energy.Add(loadout.EnergyGain(settings.parryEnergy));
                        // Contact point: between the fighters, on the side the fist came from.
                        Vector3 contact = Vector3.Lerp(player.HitPoint, enemy.HitPoint, 0.45f) + Vector3.right * (eval.Input == DodgeDirection.Left ? -0.7f : 0.7f);
                        fx.DirectionalImpact(settings.parry, contact, new Vector2(eval.Input == DodgeDirection.Left ? -0.7f : 0.7f, 1f), new Color(1f, 0.85f, 0.45f));
                        music.Duck(0.45f, 0.15f);
                        fx.SlashArc(contact, eval.Input == DodgeDirection.Left ? 200f : -20f, 2.4f, new Color(1f, 0.95f, 0.75f, 0.95f));
                        sfx.Play(Sfx.Clang, 1f, 0.02f, climb);
                        sfx.Play(Sfx.PunchBody, 0.8f);
                        sfx.Play(Sfx.ImpactCrack, 0.6f);
                        ui.ShowFeedback("PARRY!" + streakLabel, new Color(1f, 0.6f, 0.15f), 1.2f, 0.9f);
                        fx.DamageNumber(player.HitPoint + Vector3.up * 1.2f, "+" + loadout.EnergyGain(settings.parryEnergy) + " EP", new Color(0.55f, 0.9f, 1f), 0.7f);
                        break;
                    case DodgeResult.Perfect:
                        Stats.perfects++;
                        player.Energy.Add(loadout.EnergyGain(settings.perfectDodgeEnergy));
                        fx.PerfectDodge(player.HitPoint, player.Rig);
                        sfx.Play(Sfx.PerfectChime, 1f, 0.01f, climb);
                        ui.ShowFeedback("PERFECT DODGE" + streakLabel, new Color(1f, 0.85f, 0.3f), 1.1f, 0.9f);
                        fx.DamageNumber(player.HitPoint + Vector3.up * 1.2f, "+" + loadout.EnergyGain(settings.perfectDodgeEnergy) + " EP", new Color(0.55f, 0.9f, 1f), 0.65f);
                        int room = enemy.Stagger.Max - 1 - enemy.Stagger.Current; // a dodge never Breaks mid-combo
                        if (room > 0) enemy.Stagger.AddStagger(Mathf.Min(room, settings.perfectDodgeStagger));
                        break;
                    case DodgeResult.Normal:
                        Stats.normals++;
                        player.Energy.Add(loadout.EnergyGain(settings.normalDodgeEnergy));
                        ui.ShowFeedback("DODGE" + streakLabel, new Color(0.9f, 0.95f, 1f), 0.85f, 0.6f);
                        break;
                    case DodgeResult.FeintRead:
                        Stats.feintsRead++;
                        player.Energy.Add(loadout.EnergyGain(settings.feintReadEnergy));
                        ui.ShowFeedback("READ IT!" + streakLabel, new Color(0.55f, 0.85f, 1f), 1f, 0.8f);
                        fx.Ring(player.HitPoint, new Color(0.55f, 0.85f, 1f), 0.5f, 2.2f, 0.3f);
                        break;
                }
            }
            else
            {
                Stats.failures++;
                streak = 0;
                int dealt = player.Health.TakeDamage(spec.Damage);
                Stats.damageTaken += dealt;
                bool heavy = spec.Heavy;
                var profile = heavy ? settings.enemyCritical : settings.playerHit;
                Vector3 hp = player.HitPoint;
                float push = data != null && data.attackType.IsLeftFist() ? -0.6f : data != null && data.attackType.IsRightFist() ? 0.6f : 0f;
                fx.DirectionalImpact(profile, hp, new Vector2(push, -1f), new Color(1f, 0.35f, 0.25f));
                music.Duck(heavy ? 0.3f : 0.5f, 0.2f);
                sfx.PlayImpact(heavy, data != null ? data.impactSfx : null);
                if (data != null && data.impactEffect != null) Destroy(Instantiate(data.impactEffect, hp, Quaternion.identity), 3f);
                player.PlayHurt(profile.knockback, heavy);
                enemy.ResolveAttack(false, (float)spec.Recovery);
                fx.DamageNumber(hp + Vector3.up * 0.4f, dealt > 0 ? "-" + dealt : "0", new Color(1f, 0.3f, 0.25f), profile.damageTextScale);
                ui.ShowFeedback(eval.Result.Label(), new Color(1f, 0.35f, 0.3f), 0.9f, 0.7f);

                if (!player.Health.IsDead && dealt > 0 && data != null && data.inflicts != StatusKind.None)
                {
                    player.Statuses.Apply(data.inflicts, data.inflictTurns, data.inflictPower);
                    sfx.Play(data.inflicts == StatusKind.Daze ? Sfx.DazeRing : Sfx.PoisonTick);
                    fx.DamageNumber(hp + Vector3.up * 1.3f, data.inflicts.ToString().ToUpperInvariant(), StatusColor(data.inflicts), 0.75f);
                }

                if (player.Health.IsDead)
                {
                    Runner.Abort();
                    fsm.ChangeState(CombatFlow.AfterCombo(true));
                }
            }
        }

        private void OnComboFinished(ComboSummary summary)
        {
            if (Phase == CombatPhase.Training) return; // the lesson decides what comes next
            fsm.ChangeState(CombatFlow.AfterCombo(player.Health.IsDead));
        }

        private void Record(DodgeEvaluation eval, AttackSpec spec)
        {
            LastEvaluation = eval;
            HasLastEvaluation = true;
            History.Insert(0, eval);
            HistoryNames.Insert(0, spec.Name);
            if (History.Count > 10) { History.RemoveAt(10); HistoryNames.RemoveAt(10); }
            DodgeEvaluated?.Invoke(eval);
        }

        // =====================================================================
        // Input
        // =====================================================================

        private void OnDirection(InputAction4 dir)
        {
            if (Paused) return;
            if (Phase == CombatPhase.EnemyCombo || (Phase == CombatPhase.Training && Runner.IsRunning))
            {
                TryDodge(PlayerInputHandler.ToDodge(dir));
                return;
            }
            ui.HandleDirection(dir);
        }

        private void OnDodgeButton(DodgeDirection dir)
        {
            if (!Paused && (Phase == CombatPhase.EnemyCombo || Phase == CombatPhase.Training)) TryDodge(dir);
        }

        private void TryDodge(DodgeDirection dir)
        {
            if (dir == DodgeDirection.None) return;
            Runner.SubmitDodge(dir); // ignored automatically outside an active attack or after the first press
        }

        private void OnDebugKey(DebugKey key)
        {
            switch (key)
            {
                case DebugKey.CycleDifficulty:
                    Difficulty.Cycle();
                    ui.ShowFeedback("Difficulty: " + Difficulty.Current.displayName, Color.white, 0.6f, 1f);
                    break;
                case DebugKey.CycleTestAttack:
                    CycleTestAttack();
                    break;
                case DebugKey.ToggleGodMode:
                    GodMode = !GodMode;
                    ui.ShowFeedback(GodMode ? "GOD MODE ON" : "GOD MODE OFF", Color.white, 0.6f, 1f);
                    break;
                case DebugKey.CycleIndicators:
                    Difficulty.CycleIndicators();
                    ui.ShowFeedback("Indicators: " + Difficulty.Indicators, Color.white, 0.6f, 1f);
                    break;
                case DebugKey.ToggleMusic:
                    music.ToggleMute();
                    ui.ShowFeedback(music.Muted ? "MUSIC OFF" : "MUSIC ON", Color.white, 0.6f, 1f);
                    break;
                case DebugKey.Restart:
                    if (Phase != CombatPhase.None) ShowTitle();
                    break;
            }
        }

        public void CycleTestAttack()
        {
            var all = content.allAttacks;
            if (all.Count == 0) return;
            int idx = TestAttack == null ? 0 : all.IndexOf(TestAttack) + 1;
            TestAttack = idx >= all.Count ? null : all[idx];
            ui.ShowFeedback(TestAttack == null ? "Test attack: OFF" : "Test: " + TestAttack.attackName + " (" + TestAttack.attackType + ")", Color.white, 0.55f, 1.2f);
        }

        public void DebugKillEnemy()
        {
            if (enemy == null || enemy.Health.IsDead) return;
            if (Phase != CombatPhase.PlayerCommand) return;
            enemy.Health.TakeDamage(enemy.Health.Current);
            enemy.PlayDeath();
            fsm.ChangeState(CombatPhase.EnemyDefeated);
        }

        private void OnDifficultyChanged()
        {
            indicator.Mode = Difficulty.Indicators;
            ui.SetIndicatorLabel(Difficulty.Indicators);
            ui.SetDebugHint("F1 debug   " + Difficulty.Current.displayName + "   indicators: " + Difficulty.Indicators);
        }
    }
}
