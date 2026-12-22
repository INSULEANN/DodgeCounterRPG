using System;
using System.Collections;
using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.Presentation;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>One thing to learn: a card, then real attacks to try it on.</summary>
    public class TrainingLesson
    {
        public string title, text, prompt;
        public AttackType[] attacks;
        /// <summary>The result that shows the lesson was understood.</summary>
        public Func<DodgeResult, bool> passes;
        /// <summary>Ends with a strike of the player's own.</summary>
        public bool strikeBack;

        public static readonly TrainingLesson[] All =
        {
            new TrainingLesson
            {
                title = "Dodge", attacks = new[] { AttackType.RightPunch, AttackType.LeftPunch }, passes = Dodged,
                text = "Before a punch, the enemy pulls one fist back.\nDodge AWAY from that fist.\n\nPress when the big ring closes on the small one.",
                prompt = "Dodge AWAY from the raised fist"
            },
            new TrainingLesson
            {
                title = "Step Back", attacks = new[] { AttackType.Overhead, AttackType.LowSweep }, passes = Dodged,
                text = "Slams, sweeps and grabs hit both sides.\nLeft and right do not help.\n\nPress BACK when the ring closes.",
                prompt = "Both sides are hit: press BACK"
            },
            new TrainingLesson
            {
                title = "Feints", attacks = new[] { AttackType.Feint }, passes = r => r == DodgeResult.FeintRead,
                text = "Sometimes the enemy only leans back and taunts.\nIt is a trick to make you move.\n\nDo not press anything.",
                prompt = "A feint: do NOT press"
            },
            new TrainingLesson
            {
                title = "Parry", attacks = new[] { AttackType.RightPunch, AttackType.LeftPunch }, passes = r => r == DodgeResult.Parry,
                text = "Press TOWARD the raised fist to parry.\nIt gives the most energy, but the timing is tighter and a miss hurts.\n\nOnly punches can be parried.",
                prompt = "Press TOWARD the raised fist, right on impact"
            },
            new TrainingLesson
            {
                title = "Strike Back", attacks = new[] { AttackType.RightPunch }, passes = Dodged, strikeBack = true,
                text = "After the enemy's attacks it is your turn.\nPerfect dodges make your next hit stronger.\nAttack is free. Skills cost energy (EP).\n\nDodge once, then strike.",
                prompt = "Dodge, then strike back"
            }
        };

        private static bool Dodged(DodgeResult r) => r == DodgeResult.Perfect || r == DodgeResult.Normal || r == DodgeResult.Parry;

        /// <summary>What to change after a miss.</summary>
        public string Hint(DodgeResult r)
        {
            switch (r)
            {
                case DodgeResult.FailEarly: return "Too early. Wait for the ring to close.";
                case DodgeResult.FailLate:
                case DodgeResult.FailNoInput: return "Too late. Press as the ring closes.";
                case DodgeResult.FailBaited: return "It was a feint. Keep your hands off the buttons.";
                case DodgeResult.FailParryTiming: return "Right side, wrong moment. Press exactly on impact.";
                case DodgeResult.FailWrongDirection: return "Wrong direction. Watch the arrow.";
                default: return "Good dodge. Now press TOWARD the fist instead."; // a dodge in the parry lesson
            }
        }
    }

    /// <summary>
    /// Guided practice against a harmless enemy. It uses the real attacks, timing and buttons, but its own phase, so
    /// nothing in it counts as a fight: no rewards, no quest progress, no used-up paid fight.
    /// </summary>
    public partial class CombatManager
    {
        /// <summary>After this many misses the training moves on, so nobody gets stuck in it.</summary>
        public const int TrainingTries = 5;

        private bool wasInvulnerable;
        private bool lessonConfirmed;
        private SkillData trainingSkill;

        /// <summary>Always the gentlest timing, whatever difficulty is chosen.</summary>
        private DifficultySettings TrainingDifficulty => content.difficulties.Count > 0 ? content.difficulties[0] : Difficulty.Current;

        public int TrainingStep { get; private set; }

        public void StartTraining()
        {
            if (Phase != CombatPhase.None) return;
            ApplyPendingLoadout();
            ui.HideStartScreen();
            fsm.ChangeState(CombatPhase.Training);
        }

        private void EnterTraining()
        {
            ResetTransient();
            ResetPlayerFull();
            wasInvulnerable = GodMode;
            GodMode = true;
            SpawnEnemy(content.encounters[0], 20f); // enough HP to survive any strike
            ui.ShowDodgeControls(true);
            ui.SetDodgeInteractable(false);
            ui.SetComboPips(0);
            ui.SetCounterInfo("");
            indicator.Mode = IndicatorMode.Strong;
            StartCoroutine(RunTraining());
        }

        private void ExitTraining()
        {
            GodMode = wasInvulnerable;
            indicator.Hide();
            indicator.Mode = Difficulty.Indicators;
            ui.HideLesson();
            ui.HideCommandMenu();
        }

        private IEnumerator RunTraining()
        {
            var lessons = TrainingLesson.All;
            for (int i = 0; i < lessons.Length; i++)
            {
                var lesson = lessons[i];
                TrainingStep = i + 1;
                yield return ShowCard("TRAINING  " + (i + 1) + " / " + lessons.Length, lesson.title, lesson.text, "Try It");
                ui.ShowDodgeControls(true);
                foreach (var type in lesson.attacks)
                {
                    var attack = content.allAttacks.Find(a => a.attackType == type);
                    if (attack != null) yield return Practise(lesson, attack);
                }
                if (lesson.strikeBack) yield return PractiseStrike();
            }
            TrainingStep = 0;
            sfx.Play(Sfx.Victory);
            yield return ShowCard("TRAINING COMPLETE", "Ready", "The big arrows were only for training.\nIn a fight, watch the enemy's body.\n\nHow to Fight opens this again. Hints can be changed in Settings.", "Continue");
            ShowTitle();
        }

        private IEnumerator ShowCard(string step, string title, string text, string button)
        {
            lessonConfirmed = false;
            ui.SetCounterInfo("");
            ui.ShowLesson(step, title, text, button, () => { if (!Paused) lessonConfirmed = true; });
            while (!lessonConfirmed) yield return null;
            sfx.Play(Sfx.UiConfirm);
            ui.HideLesson();
        }

        private IEnumerator Practise(TrainingLesson lesson, AttackData attack)
        {
            for (int tries = 0; tries < TrainingTries; tries++)
            {
                ui.SetCounterInfo(lesson.prompt);
                ui.SetComboPips(1);
                ui.SetDodgeInteractable(true);
                Runner.Start(EnemyAttackController.BuildSpecs(new List<AttackData> { attack }, TrainingDifficulty, enemy.Data, null, 0f), CurrentWindows());
                while (Runner.IsRunning) yield return null;
                ui.SetDodgeInteractable(false);
                if (lesson.passes(LastEvaluation.Result)) { yield return AnimationController.Wait(0.4f); yield break; }
                ui.SetCounterInfo("<color=#FF9A7A>" + lesson.Hint(LastEvaluation.Result) + "</color>");
                yield return AnimationController.Wait(1.6f);
            }
        }

        private IEnumerator PractiseStrike()
        {
            bonus = loadout.Counter(CounterBonusCalculator.Compute(Runner.Summary, settings.ToCounterConfig()));
            player.Energy.Reset(PlayerMaxEnergy, PlayerMaxEnergy);
            ui.ShowBanner("YOUR TURN", 1.0f, new Color(1f, 0.85f, 0.4f));
            ui.SetCounterInfo(FormatBonus(bonus, Runner.Summary.Parries));
            trainingSkill = null;
            EnterPlayerCommand();
            while (trainingSkill == null) yield return null;
            ui.HideCommandMenu();
            var skill = trainingSkill;
            trainingSkill = null;
            if (skill.energyCost > 0) player.Energy.TrySpend(skill.energyCost);
            ui.ShowFeedback(skill.skillName, new Color(1f, 0.82f, 0.25f), 0.8f, 0.8f);
            yield return player.PerformSkill(skill, i => ApplyHit(skill, i));
            bonus = CounterBonus.None;
            yield return AnimationController.Wait(1f);
        }

        private void ChooseTrainingSkill(SkillData skill)
        {
            if (!ui.MenuOpen || trainingSkill != null || skill == null) return;
            if (!skills.CanUse(skill, player.Energy)) { sfx.Play(Sfx.UiDeny); return; }
            sfx.Play(Sfx.UiConfirm);
            trainingSkill = skill;
        }
    }
}
