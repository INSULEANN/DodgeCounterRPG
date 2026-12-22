// Console test harness for the pure combat core (Assets/Game/Scripts/Core).
// Runs without Unity: see run-tests.ps1. Mirrors Assets/Game/Tests/EditMode (NUnit, run inside Unity).
using System;
using System.Collections.Generic;
using DodgeCounter.Core;

public static class LogicTests
{
    private static int passed;
    private static int failed;

    private static readonly DodgeWindows W = DodgeWindows.FromMilliseconds(120, 300, 100);
    private const double Impact = 10.0;

    public static int Main()
    {
        Console.WriteLine("Windows: " + W);

        // --- Spec test list (section 14) ---
        Check("1. correct dir + perfect timing = Perfect", Eval(DodgeDirection.Left, DodgeDirection.Left, 0.00), DodgeResult.Perfect);
        Check("1b. perfect edge early (-120ms)", Eval(DodgeDirection.Left, DodgeDirection.Left, -0.12), DodgeResult.Perfect);
        Check("1c. perfect edge late (+120ms)", Eval(DodgeDirection.Back, DodgeDirection.Back, 0.12), DodgeResult.Perfect);
        Check("2. correct dir + normal timing (-250ms) = Normal", Eval(DodgeDirection.Right, DodgeDirection.Right, -0.25), DodgeResult.Normal);
        Check("2b. correct dir + normal timing (+200ms) = Normal", Eval(DodgeDirection.Right, DodgeDirection.Right, 0.20), DodgeResult.Normal);
        Check("3. wrong dir + perfect timing = Fail", Eval(DodgeDirection.Left, DodgeDirection.Right, 0.0), DodgeResult.FailWrongDirection);
        Check("3b. wrong dir (back vs left) + perfect timing = Fail", Eval(DodgeDirection.Left, DodgeDirection.Back, 0.05), DodgeResult.FailWrongDirection);
        Check("4. correct dir + early outside window+buffer = FailEarly", Eval(DodgeDirection.Left, DodgeDirection.Left, -0.45), DodgeResult.FailEarly);
        Check("5. correct dir + late outside window = FailLate", Eval(DodgeDirection.Left, DodgeDirection.Left, 0.31), DodgeResult.FailLate);
        Check("6. no input = FailNoInput", Eval(DodgeDirection.Left, DodgeDirection.None, 0.0), DodgeResult.FailNoInput);

        // --- Buffer ---
        DodgeEvaluation buffered = DodgeEvaluator.Evaluate(DodgeDirection.Left, Impact, DodgeDirection.Left, Impact - 0.35, W);
        Check("buffer: -350ms correct dir = Normal (held to window)", buffered.Result, DodgeResult.Normal);
        CheckTrue("buffer: flagged buffered", buffered.Buffered);
        Check("buffer: never fixes wrong direction", Eval(DodgeDirection.Left, DodgeDirection.Right, -0.35), DodgeResult.FailWrongDirection);
        DodgeWindows perfectEqualsNormal = DodgeWindows.FromMilliseconds(300, 300, 100);
        Check("buffer: never grades Perfect", DodgeEvaluator.Evaluate(DodgeDirection.Left, Impact, DodgeDirection.Left, Impact - 0.35, perfectEqualsNormal).Result, DodgeResult.Normal);
        DodgeWindows noBuffer = DodgeWindows.FromMilliseconds(120, 300, 0);
        Check("buffer disabled: -350ms = FailEarly", DodgeEvaluator.Evaluate(DodgeDirection.Left, Impact, DodgeDirection.Left, Impact - 0.35, noBuffer).Result, DodgeResult.FailEarly);

        // --- Feints ---
        Check("feint: no input = Read", Eval(DodgeDirection.None, DodgeDirection.None, 0), DodgeResult.FeintRead);
        Check("feint: any input = Baited", Eval(DodgeDirection.None, DodgeDirection.Left, 0), DodgeResult.FailBaited);

        // --- Parry (Right Punch: dodge Right = away from fist, parry Left = toward fist) ---
        Check("parry: toward fist inside parry window = Parry", Parry(DodgeDirection.Left, 0.05), DodgeResult.Parry);
        Check("parry: edge -90ms = Parry", Parry(DodgeDirection.Left, -0.09), DodgeResult.Parry);
        Check("parry: toward fist, perfect-dodge timing but outside parry (+110ms) = FailParryTiming", Parry(DodgeDirection.Left, 0.11), DodgeResult.FailParryTiming);
        Check("parry: toward fist, normal timing (-250ms) = FailParryTiming", Parry(DodgeDirection.Left, -0.25), DodgeResult.FailParryTiming);
        Check("parry: buffered press never parries", Parry(DodgeDirection.Left, -0.35), DodgeResult.FailParryTiming);
        Check("parry: toward fist way too early = FailEarly", Parry(DodgeDirection.Left, -0.6), DodgeResult.FailEarly);
        Check("parry: away from fist still dodges Perfect", Parry(DodgeDirection.Right, 0.0), DodgeResult.Perfect);
        Check("parry: backstep on a punch = wrong direction", Parry(DodgeDirection.Back, 0.0), DodgeResult.FailWrongDirection);
        Check("parry: unparryable attack, toward-side press = wrong direction", Eval(DodgeDirection.Back, DodgeDirection.Left, 0.0), DodgeResult.FailWrongDirection);
        CheckTrue("parry: success counts as success", DodgeResult.Parry.IsSuccess() && DodgeResult.FailParryTiming.IsFailure());

        // --- Status effects ---
        StatusSet statuses = new StatusSet();
        statuses.Apply(StatusKind.Bleed, 3, 9);
        statuses.Apply(StatusKind.Bleed, 1, 5);
        Check("status: re-applying keeps the longer duration", statuses.TurnsLeft(StatusKind.Bleed), 3);
        Check("status: re-applying keeps the stronger power", statuses.TickDamage(StatusKind.Bleed), 9);
        statuses.Apply(StatusKind.Weaken, 1, 35);
        CheckTrue("status: weaken 35 = x0.65", Math.Abs(statuses.ReductionMultiplier(StatusKind.Weaken) - 0.65) < 1e-9);
        statuses.EndTurn(StatusKind.Weaken);
        CheckFalse("status: expires after its last turn", statuses.Has(StatusKind.Weaken));
        Check("status: other durations untouched", statuses.TurnsLeft(StatusKind.Bleed), 3);
        CheckTrue("status: inactive reduction = x1", statuses.ReductionMultiplier(StatusKind.Daze) == 1.0);

        // --- Window scaling ---
        DodgeWindows tight = W.Scaled(0.5);
        Check("scaled 0.5: +100ms is Normal not Perfect", DodgeEvaluator.Evaluate(DodgeDirection.Left, Impact, DodgeDirection.Left, Impact + 0.10, tight).Result, DodgeResult.Normal);

        // --- Combo runner ---
        TestComboRunnerFullCombo();
        TestComboRunnerIgnoresMashing();
        TestComboRunnerNoInputResolvesLate();
        TestComboRunnerEarlyCommitResolvesAtImpact();
        TestComboRunnerParry();

        // --- Flow (7 + 8) ---
        TestFlowTransitions();

        Console.WriteLine();
        Console.WriteLine(string.Format("{0} passed, {1} failed", passed, failed));
        return failed == 0 ? 0 : 1;
    }

    private static DodgeResult Eval(DodgeDirection required, DodgeDirection input, double offset)
    {
        return DodgeEvaluator.Evaluate(required, Impact, input, Impact + offset, W).Result;
    }

    private static DodgeResult Parry(DodgeDirection input, double offset)
    {
        return DodgeEvaluator.Evaluate(DodgeDirection.Right, DodgeDirection.Left, Impact, input, Impact + offset, W).Result;
    }

    private static void TestComboRunnerParry()
    {
        ComboRunner r = new ComboRunner();
        DodgeEvaluation last = new DodgeEvaluation();
        ComboSummary sum = null;
        r.AttackResolved += (i, s, e) => last = e;
        r.ComboFinished += s => sum = s;
        List<AttackSpec> one = new List<AttackSpec>();
        AttackSpec punch = Spec("Right Punch", DodgeDirection.Right, 0.75);
        punch.Parry = DodgeDirection.Left;
        one.Add(punch);
        r.Start(one, W);
        WaitForAttack(r, 0);
        TickUntil(r, r.ImpactTime - 0.03);
        r.SubmitDodge(DodgeDirection.Left);
        TickUntil(r, r.Time + 2);
        Check("runner: parry resolves as Parry", last.Result, DodgeResult.Parry);
        CheckTrue("runner: parry attempt flagged", last.IsParryAttempt);
        CheckTrue("runner: summary counts parry, combo flawless", sum != null && sum.Parries == 1 && sum.Flawless);
    }

    private static List<AttackSpec> MakeCombo()
    {
        List<AttackSpec> list = new List<AttackSpec>();
        list.Add(Spec("Right Punch", DodgeDirection.Left, 0.75));
        list.Add(Spec("Left Punch", DodgeDirection.Right, 0.75));
        list.Add(Spec("Overhead", DodgeDirection.Back, 1.0));
        return list;
    }

    private static AttackSpec Spec(string name, DodgeDirection dir, double impact)
    {
        AttackSpec s = new AttackSpec();
        s.Name = name;
        s.Required = dir;
        s.LeadIn = 0.2;
        s.Telegraph = impact;
        s.Impact = impact;
        s.Recovery = 0.4;
        s.Damage = 10;
        return s;
    }

    private static void TickUntil(ComboRunner r, double time)
    {
        while (r.IsRunning && r.Time < time - 1e-9) r.Tick(Math.Min(1.0 / 120.0, time - r.Time));
    }

    private static void TestComboRunnerFullCombo()
    {
        ComboRunner r = new ComboRunner();
        List<DodgeEvaluation> resolved = new List<DodgeEvaluation>();
        ComboSummary finished = null;
        r.AttackResolved += (i, s, e) => resolved.Add(e);
        r.ComboFinished += s => finished = s;
        r.Start(MakeCombo(), W);

        // Attack 1: perfect left
        TickUntil(r, 0.2 + 0.75);
        CheckTrue("runner: accepts press on attack 1", r.SubmitDodge(DodgeDirection.Left));
        TickUntil(r, r.ImpactTime + 0.01);
        // Attack 2: normal right (-200ms)
        WaitForAttack(r, 1);
        TickUntil(r, r.ImpactTime - 0.2);
        r.SubmitDodge(DodgeDirection.Right);
        // Attack 3: perfect back
        WaitForAttack(r, 2);
        TickUntil(r, r.ImpactTime);
        r.SubmitDodge(DodgeDirection.Back);
        TickUntil(r, r.Time + 2.0);

        CheckTrue("runner: 3 attacks resolved separately", resolved.Count == 3);
        if (resolved.Count == 3)
        {
            Check("runner: attack 1 perfect", resolved[0].Result, DodgeResult.Perfect);
            Check("runner: attack 2 normal", resolved[1].Result, DodgeResult.Normal);
            Check("runner: attack 3 perfect", resolved[2].Result, DodgeResult.Perfect);
        }
        CheckTrue("runner: combo finished", finished != null);
        if (finished != null)
        {
            CheckTrue("runner: flawless + final perfect", finished.Flawless && finished.FinalAttackPerfect && finished.Perfects == 2);
            CounterBonus b = CounterBonusCalculator.Compute(finished, CounterBonusConfig.Default);
            CheckTrue("bonus: counter chance after final perfect", b.CounterChance);
            CheckTrue("bonus: multiplier 1 + 0.2 + 0.1 + 0.15 = 1.45", Math.Abs(b.DamageMultiplier - 1.45) < 1e-9);
        }
    }

    private static void WaitForAttack(ComboRunner r, int index)
    {
        int guard = 0;
        while (r.IsRunning && (r.Index < index || r.CurrentStage != ComboRunner.Stage.Active) && guard++ < 100000)
            r.Tick(1.0 / 240.0);
    }

    private static void TestComboRunnerIgnoresMashing()
    {
        ComboRunner r = new ComboRunner();
        DodgeEvaluation last = new DodgeEvaluation();
        r.AttackResolved += (i, s, e) => last = e;
        List<AttackSpec> one = new List<AttackSpec>();
        one.Add(Spec("Jab", DodgeDirection.Left, 0.75));
        r.Start(one, W);
        WaitForAttack(r, 0);
        TickUntil(r, r.ImpactTime - 0.5);            // way too early
        CheckTrue("mash: first press accepted", r.SubmitDodge(DodgeDirection.Left));
        TickUntil(r, r.ImpactTime);
        CheckFalse("mash: second press ignored", r.SubmitDodge(DodgeDirection.Left));
        TickUntil(r, r.Time + 1);
        Check("mash: early commit stays FailEarly", last.Result, DodgeResult.FailEarly);
    }

    private static void TestComboRunnerNoInputResolvesLate()
    {
        ComboRunner r = new ComboRunner();
        double resolveTime = -1;
        DodgeEvaluation last = new DodgeEvaluation();
        r.AttackResolved += (i, s, e) => { last = e; resolveTime = r.ResolveTime; };
        List<AttackSpec> one = new List<AttackSpec>();
        one.Add(Spec("Jab", DodgeDirection.Left, 0.75));
        r.Start(one, W);
        WaitForAttack(r, 0);
        double impact = r.ImpactTime;
        TickUntil(r, impact + 0.25);
        CheckTrue("late press inside window still accepted", r.SubmitDodge(DodgeDirection.Left));
        TickUntil(r, r.Time + 1);
        Check("late press +250ms = Normal", last.Result, DodgeResult.Normal);

        ComboRunner r2 = new ComboRunner();
        r2.AttackResolved += (i, s, e) => { last = e; resolveTime = r2.ResolveTime; };
        r2.Start(one, W);
        WaitForAttack(r2, 0);
        impact = r2.ImpactTime;
        TickUntil(r2, impact + 2);
        Check("no press = FailNoInput", last.Result, DodgeResult.FailNoInput);
        CheckTrue("no press resolves at impact + NormalLate", Math.Abs(resolveTime - (impact + 0.3)) < 1e-9);
    }

    private static void TestComboRunnerEarlyCommitResolvesAtImpact()
    {
        ComboRunner r = new ComboRunner();
        double resolveTime = -1;
        r.AttackResolved += (i, s, e) => resolveTime = r.ResolveTime;
        List<AttackSpec> one = new List<AttackSpec>();
        one.Add(Spec("Jab", DodgeDirection.Left, 0.75));
        r.Start(one, W);
        WaitForAttack(r, 0);
        TickUntil(r, r.ImpactTime - 0.1);
        r.SubmitDodge(DodgeDirection.Left);
        double impact = r.ImpactTime;
        TickUntil(r, impact + 1);
        CheckTrue("committed press resolves exactly at impact", Math.Abs(resolveTime - impact) < 1e-9);
    }

    private static void TestFlowTransitions()
    {
        StateMachine<CombatPhase> fsm = new StateMachine<CombatPhase>();
        ComboRunner runner = new ComboRunner();
        bool enemyDead = false;
        fsm.Define(CombatPhase.EnemyCombo, () => runner.Start(MakeCombo(), W), dt => runner.Tick(dt), null);
        fsm.Define(CombatPhase.ComboComplete, null, dt => { if (fsm.TimeInState > 0.5) fsm.ChangeState(CombatFlow.AfterComboComplete()); }, null);
        runner.ComboFinished += s => fsm.ChangeState(CombatFlow.AfterCombo(false));

        fsm.ChangeState(CombatPhase.EnemyCombo);
        for (int i = 0; i < 2000 && fsm.Current != CombatPhase.PlayerCommand; i++) fsm.Tick(1.0 / 60.0);
        Check("7. combo completion -> PlayerCommand", fsm.Current, CombatPhase.PlayerCommand);

        fsm.ChangeState(CombatFlow.AfterCommandChosen());
        fsm.ChangeState(CombatFlow.AfterPlayerAction(enemyDead, false, false));
        Check("8. counterattack completion -> next enemy turn", fsm.Current, CombatPhase.EnemyTurnStart);

        Check("flow: stagger break grants free turn", CombatFlow.AfterPlayerAction(false, false, true), CombatPhase.PlayerCommand);
        Check("flow: enemy death", CombatFlow.AfterPlayerAction(true, false, false), CombatPhase.EnemyDefeated);
        Check("flow: player death during combo", CombatFlow.AfterCombo(true), CombatPhase.Defeat);
        Check("flow: last enemy -> victory", CombatFlow.AfterEnemyDefeated(false), CombatPhase.Victory);
    }

    private static void Check<T>(string name, T actual, T expected)
    {
        if (EqualityComparer<T>.Default.Equals(actual, expected)) Pass(name);
        else Fail(name, "expected " + expected + ", got " + actual);
    }

    private static void CheckTrue(string name, bool condition)
    {
        if (condition) Pass(name); else Fail(name, "expected true");
    }

    private static void CheckFalse(string name, bool condition)
    {
        if (!condition) Pass(name); else Fail(name, "expected false");
    }

    private static void Pass(string name)
    {
        passed++;
        Console.WriteLine("  PASS  " + name);
    }

    private static void Fail(string name, string why)
    {
        failed++;
        Console.WriteLine("  FAIL  " + name + "  -> " + why);
    }
}
