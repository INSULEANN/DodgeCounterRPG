using System.Collections.Generic;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.Data;
using NUnit.Framework;
using UnityEngine;

namespace DodgeCounter.Tests
{
    /// <summary>The required dodge test list (spec section 14) plus combo-runner and flow checks. Window > General > Test Runner.</summary>
    public class DodgeEvaluatorTests
    {
        private static readonly DodgeWindows W = DodgeWindows.FromMilliseconds(120, 300, 100);
        private const double Impact = 10.0;

        private static DodgeResult Eval(DodgeDirection required, DodgeDirection input, double offset)
        {
            return DodgeEvaluator.Evaluate(required, Impact, input, Impact + offset, W).Result;
        }

        [Test] public void T1_CorrectDirection_PerfectTiming_IsPerfect() => Assert.AreEqual(DodgeResult.Perfect, Eval(DodgeDirection.Left, DodgeDirection.Left, 0.05));
        [Test] public void T2_CorrectDirection_NormalTiming_IsNormal() => Assert.AreEqual(DodgeResult.Normal, Eval(DodgeDirection.Right, DodgeDirection.Right, -0.25));
        [Test] public void T3_WrongDirection_PerfectTiming_Fails() => Assert.AreEqual(DodgeResult.FailWrongDirection, Eval(DodgeDirection.Left, DodgeDirection.Right, 0.0));
        [Test] public void T4_CorrectDirection_TooEarly_Fails() => Assert.AreEqual(DodgeResult.FailEarly, Eval(DodgeDirection.Back, DodgeDirection.Back, -0.5));
        [Test] public void T5_CorrectDirection_TooLate_Fails() => Assert.AreEqual(DodgeResult.FailLate, Eval(DodgeDirection.Back, DodgeDirection.Back, 0.35));
        [Test] public void T6_NoInput_Fails() => Assert.AreEqual(DodgeResult.FailNoInput, Eval(DodgeDirection.Left, DodgeDirection.None, 0));

        [Test]
        public void Buffer_HoldsEarlyPress_AsNormal_NeverPerfect_NeverFixesDirection()
        {
            var e = DodgeEvaluator.Evaluate(DodgeDirection.Left, Impact, DodgeDirection.Left, Impact - 0.35, W);
            Assert.AreEqual(DodgeResult.Normal, e.Result);
            Assert.IsTrue(e.Buffered);
            Assert.AreEqual(DodgeResult.FailWrongDirection, Eval(DodgeDirection.Left, DodgeDirection.Right, -0.35));
        }

        [Test]
        public void Feint_ReadWhenStill_BaitedWhenDodging()
        {
            Assert.AreEqual(DodgeResult.FeintRead, Eval(DodgeDirection.None, DodgeDirection.None, 0));
            Assert.AreEqual(DodgeResult.FailBaited, Eval(DodgeDirection.None, DodgeDirection.Back, 0));
        }

        private static DodgeResult Parry(DodgeDirection input, double offset)
        {
            // Right Punch: fist on screen-left -> dodge Right (away), parry Left (toward).
            return DodgeEvaluator.Evaluate(DodgeDirection.Right, DodgeDirection.Left, Impact, input, Impact + offset, W).Result;
        }

        [Test]
        public void Parry_TowardFist_InsideParryWindow_IsParry()
        {
            Assert.AreEqual(DodgeResult.Parry, Parry(DodgeDirection.Left, 0.05));
            Assert.AreEqual(DodgeResult.Parry, Parry(DodgeDirection.Left, -0.09));
        }

        [Test]
        public void Parry_TowardFist_OutsideParryWindow_TakesHit()
        {
            Assert.AreEqual(DodgeResult.FailParryTiming, Parry(DodgeDirection.Left, 0.11));
            Assert.AreEqual(DodgeResult.FailParryTiming, Parry(DodgeDirection.Left, -0.25));
            Assert.AreEqual(DodgeResult.FailParryTiming, Parry(DodgeDirection.Left, -0.35)); // buffered never parries
            Assert.IsTrue(DodgeResult.FailParryTiming.IsFailure());
        }

        [Test]
        public void Parry_AwayFromFist_IsStillADodge_BackstepIsWrong()
        {
            Assert.AreEqual(DodgeResult.Perfect, Parry(DodgeDirection.Right, 0.0));
            Assert.AreEqual(DodgeResult.FailWrongDirection, Parry(DodgeDirection.Back, 0.0));
        }

        [Test]
        public void DefaultContent_PunchesParryTowardFist_BigAttacksUnparryable()
        {
            var content = DefaultContent.Create();
            foreach (var a in content.allAttacks)
            {
                switch (a.attackType)
                {
                    case AttackType.RightPunch:
                    case AttackType.QuickJabRight:
                    case AttackType.HeavyPunch:
                    case AttackType.SwitchRight:
                    case AttackType.VenomJab:
                        Assert.AreEqual(DodgeDirection.Right, a.requiredDodge, a.name);
                        Assert.AreEqual(DodgeDirection.Left, a.parryDirection, a.name);
                        break;
                    case AttackType.LeftPunch:
                    case AttackType.QuickJabLeft:
                    case AttackType.DelayedPunch:
                    case AttackType.SwitchLeft:
                        Assert.AreEqual(DodgeDirection.Left, a.requiredDodge, a.name);
                        Assert.AreEqual(DodgeDirection.Right, a.parryDirection, a.name);
                        break;
                    default:
                        Assert.AreEqual(DodgeDirection.None, a.parryDirection, a.name);
                        break;
                }
            }
            Object.DestroyImmediate(content);
        }

        [Test]
        public void T7_ComboCompletion_TransitionsToPlayerCommand()
        {
            var fsm = new StateMachine<CombatPhase>();
            var runner = new ComboRunner();
            fsm.Define(CombatPhase.EnemyCombo, () => runner.Start(Combo(), W), dt => runner.Tick(dt), null);
            fsm.Define(CombatPhase.ComboComplete, null, dt => { if (fsm.TimeInState > 0.5) fsm.ChangeState(CombatFlow.AfterComboComplete()); }, null);
            runner.ComboFinished += s => fsm.ChangeState(CombatFlow.AfterCombo(false));
            fsm.ChangeState(CombatPhase.EnemyCombo);
            for (int i = 0; i < 2000 && fsm.Current != CombatPhase.PlayerCommand; i++) fsm.Tick(1.0 / 60.0);
            Assert.AreEqual(CombatPhase.PlayerCommand, fsm.Current);
        }

        [Test]
        public void T8_CounterattackCompletion_StartsNextEnemyTurn()
        {
            Assert.AreEqual(CombatPhase.EnemyTurnStart, CombatFlow.AfterPlayerAction(false, false, false));
            Assert.AreEqual(CombatPhase.PlayerCommand, CombatFlow.AfterPlayerAction(false, false, true));
            Assert.AreEqual(CombatPhase.EnemyDefeated, CombatFlow.AfterPlayerAction(true, false, false));
        }

        [Test]
        public void ComboRunner_EvaluatesEveryAttackSeparately()
        {
            var runner = new ComboRunner();
            var results = new List<DodgeResult>();
            runner.AttackResolved += (i, s, e) => results.Add(e.Result);
            runner.Start(Combo(), W);
            int pressed = -1;
            for (int f = 0; f < 5000 && runner.IsRunning; f++)
            {
                runner.Tick(1.0 / 240.0);
                if (runner.CurrentStage == ComboRunner.Stage.Active && pressed != runner.Index && runner.Time >= runner.ImpactTime - 0.01)
                {
                    pressed = runner.Index;
                    runner.SubmitDodge(runner.Current.Required);
                }
            }
            CollectionAssert.AreEqual(new[] { DodgeResult.Perfect, DodgeResult.Perfect, DodgeResult.Perfect }, results);
        }

        [Test]
        public void DefaultContent_AllAttacksAreFair()
        {
            var content = DefaultContent.Create();
            foreach (var diff in content.difficulties)
            foreach (var a in content.allAttacks)
            {
                var spec = a.ToSpec(diff, 1f);
                Assert.GreaterOrEqual(spec.Impact, spec.Telegraph, a.name);
                // The wind-up must be visible before the dodge window opens (no unreadable instant attacks).
                Assert.Greater(spec.Telegraph, 0.3, a.name + " on " + diff.displayName);
            }
            Object.DestroyImmediate(content);
        }

        [Test]
        public void EnemyAI_RespectsComboLengthLimits()
        {
            var content = DefaultContent.Create();
            var ai = new EnemyAI(42);
            foreach (var enemy in content.encounters)
            for (int i = 0; i < 50; i++)
            {
                var combo = ai.ChooseCombo(enemy, Random.value, 2, 1);
                Assert.GreaterOrEqual(combo.Count, enemy.minComboLength, enemy.enemyName);
                Assert.LessOrEqual(combo.Count, enemy.maxComboLength, enemy.enemyName);
            }
        }

        private static List<AttackSpec> Combo()
        {
            return new List<AttackSpec>
            {
                new AttackSpec { Name = "R", Required = DodgeDirection.Left, Telegraph = 0.75, Impact = 0.75 },
                new AttackSpec { Name = "L", Required = DodgeDirection.Right, Telegraph = 0.75, Impact = 0.75 },
                new AttackSpec { Name = "O", Required = DodgeDirection.Back, Telegraph = 1.0, Impact = 1.0 }
            };
        }
    }
}
