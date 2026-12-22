// Pure C# (no UnityEngine), C# 5 compatible.
using System;
using System.Collections.Generic;

namespace DodgeCounter.Core
{
    /// <summary>Runtime timing of one enemy attack after difficulty scaling. Times are in seconds.</summary>
    public sealed class AttackSpec
    {
        public string Name = "Attack";
        /// <summary>Required dodge. None means the attack is a feint: the player must NOT dodge.</summary>
        public DodgeDirection Required = DodgeDirection.Left;
        /// <summary>Direction that parries this attack (toward the incoming fist). None = cannot be parried.</summary>
        public DodgeDirection Parry = DodgeDirection.None;
        /// <summary>Neutral gap before the attack begins.</summary>
        public double LeadIn = 0.2;
        /// <summary>Duration of the readable wind-up animation (from attack start).</summary>
        public double Telegraph = 0.75;
        /// <summary>Impact timestamp, measured from attack start. Always >= Telegraph (extra = held/delayed wind-up).</summary>
        public double Impact = 0.75;
        /// <summary>Recovery after the attack resolves.</summary>
        public double Recovery = 0.45;
        public int Damage = 10;
        public bool Heavy;
        /// <summary>Per-attack multiplier on the dodge windows (e.g. 0.85 for a quick jab).</summary>
        public double WindowScale = 1.0;
        /// <summary>Opaque link back to the authoring data (AttackData in Unity).</summary>
        public object Source;
    }

    public sealed class ComboSummary
    {
        public readonly List<DodgeEvaluation> Results = new List<DodgeEvaluation>();
        public int AttackCount;
        public int Perfects;
        public int Normals;
        public int Parries;
        public int FeintsRead;
        public int Failures;
        public bool FinalAttackPerfect;
        public bool Aborted;

        public bool Flawless { get { return !Aborted && AttackCount > 0 && Failures == 0; } }

        public void Add(DodgeEvaluation e, bool isFinal)
        {
            Results.Add(e);
            switch (e.Result)
            {
                case DodgeResult.Perfect: Perfects++; break;
                case DodgeResult.Normal: Normals++; break;
                case DodgeResult.Parry: Parries++; break;
                case DodgeResult.FeintRead: FeintsRead++; break;
                default: Failures++; break;
            }
            if (isFinal) FinalAttackPerfect = e.Result == DodgeResult.Perfect;
        }
    }

    /// <summary>
    /// Plays an enemy combo as a deterministic timeline driven by Tick(dt).
    /// Every attack has its own lead-in, telegraph, impact timestamp, dodge evaluation and recovery.
    ///
    /// Input rules:
    ///  - Input is accepted only while an attack is Active (from its first wind-up frame until it resolves).
    ///  - The first press commits the player; later presses for the same attack are ignored (no mashing).
    ///  - A committed press resolves at max(impact, press time). With no press, the attack resolves at
    ///    impact + NormalLate (the last moment a late dodge could still count).
    /// </summary>
    public sealed class ComboRunner
    {
        public enum Stage { Idle, LeadIn, Active, Recovery, Done }

        public event Action<int, AttackSpec> AttackStarted;
        public event Action<int, AttackSpec, DodgeEvaluation> InputCommitted;
        public event Action<int, AttackSpec, DodgeEvaluation> AttackResolved;
        public event Action<ComboSummary> ComboFinished;

        private readonly List<AttackSpec> attacks = new List<AttackSpec>();
        private bool committed;
        private DodgeEvaluation commitEvaluation;
        private double stageEnd;

        public DodgeWindows Windows { get; set; }
        public double Time { get; private set; }
        public Stage CurrentStage { get; private set; }
        public int Index { get; private set; }
        public AttackSpec Current { get; private set; }
        public double AttackStartTime { get; private set; }
        public double ImpactTime { get; private set; }
        public double ResolveTime { get; private set; }
        public bool HasCommitted { get { return committed; } }
        public DodgeEvaluation CommittedEvaluation { get { return commitEvaluation; } }
        public ComboSummary Summary { get; private set; }
        public int AttackCount { get { return attacks.Count; } }

        public bool IsRunning
        {
            get { return CurrentStage != Stage.Idle && CurrentStage != Stage.Done; }
        }

        public IList<AttackSpec> Attacks { get { return attacks.AsReadOnly(); } }

        public void Start(IList<AttackSpec> combo, DodgeWindows windows)
        {
            if (combo == null || combo.Count == 0) throw new ArgumentException("Combo must contain at least one attack.");
            attacks.Clear();
            attacks.AddRange(combo);
            Windows = windows;
            Time = 0;
            Index = 0;
            Current = attacks[0];
            committed = false;
            Summary = new ComboSummary();
            Summary.AttackCount = attacks.Count;
            CurrentStage = Stage.LeadIn;
            stageEnd = Current.LeadIn;
            // Allow a zero lead-in to start the attack immediately.
            Advance();
        }

        public void Abort()
        {
            if (!IsRunning) return;
            Summary.Aborted = true;
            CurrentStage = Stage.Idle;
        }

        public DodgeWindows WindowsFor(AttackSpec spec)
        {
            return Windows.Scaled(spec.WindowScale);
        }

        public void Tick(double deltaTime)
        {
            if (!IsRunning || deltaTime < 0) return;
            Time += deltaTime;
            Advance();
        }

        /// <summary>Press a dodge at the runner's current time.</summary>
        public bool SubmitDodge(DodgeDirection direction)
        {
            return SubmitDodgeAt(direction, Time);
        }

        /// <summary>Press a dodge at an explicit timestamp (combat time). Returns false if ignored.</summary>
        public bool SubmitDodgeAt(DodgeDirection direction, double time)
        {
            if (CurrentStage != Stage.Active || committed || direction == DodgeDirection.None) return false;
            if (time < AttackStartTime) time = AttackStartTime;

            commitEvaluation = DodgeEvaluator.Evaluate(Current.Required, Current.Parry, ImpactTime, direction, time, WindowsFor(Current));
            committed = true;
            if (InputCommitted != null) InputCommitted(Index, Current, commitEvaluation);
            // A very late press may already be past the resolve point.
            Advance();
            return true;
        }

        /// <summary>Time at which the current attack will resolve given the current input state.</summary>
        public double PendingResolveTime
        {
            get
            {
                if (CurrentStage != Stage.Active) return double.NaN;
                return committed
                    ? Math.Max(ImpactTime, commitEvaluation.InputTime)
                    : ImpactTime + WindowsFor(Current).NormalLate;
            }
        }

        private void Advance()
        {
            int guard = 0;
            while (IsRunning && guard++ < 256)
            {
                if (!Step()) break;
            }
        }

        private bool Step()
        {
            switch (CurrentStage)
            {
                case Stage.LeadIn:
                    if (Time + 1e-12 < stageEnd) return false;
                    BeginAttack(stageEnd);
                    return true;

                case Stage.Active:
                    double resolveAt = PendingResolveTime;
                    if (Time + 1e-12 < resolveAt) return false;
                    Resolve(resolveAt);
                    return true;

                case Stage.Recovery:
                    if (Time + 1e-12 < stageEnd) return false;
                    Index++;
                    if (Index >= attacks.Count)
                    {
                        CurrentStage = Stage.Done;
                        if (ComboFinished != null) ComboFinished(Summary);
                        return false;
                    }
                    Current = attacks[Index];
                    CurrentStage = Stage.LeadIn;
                    stageEnd = stageEnd + Current.LeadIn;
                    return true;
            }
            return false;
        }

        private void BeginAttack(double startTime)
        {
            Current = attacks[Index];
            AttackStartTime = startTime;
            ImpactTime = startTime + Math.Max(Current.Impact, Current.Telegraph);
            committed = false;
            CurrentStage = Stage.Active;
            if (AttackStarted != null) AttackStarted(Index, Current);
        }

        private void Resolve(double resolveTime)
        {
            DodgeEvaluation eval = committed
                ? commitEvaluation
                : DodgeEvaluator.Evaluate(Current.Required, Current.Parry, ImpactTime, DodgeDirection.None, 0, WindowsFor(Current));
            ResolveTime = resolveTime;
            Summary.Add(eval, Index == attacks.Count - 1);
            CurrentStage = Stage.Recovery;
            stageEnd = resolveTime + Current.Recovery;
            if (AttackResolved != null) AttackResolved(Index, Current, eval);
        }
    }
}
