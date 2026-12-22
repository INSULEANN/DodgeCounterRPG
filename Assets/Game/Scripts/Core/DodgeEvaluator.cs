// Pure C# (no UnityEngine), C# 5 compatible.
namespace DodgeCounter.Core
{
    /// <summary>
    /// Grades a single dodge. A dodge succeeds only when BOTH the direction and the timing are correct.
    ///
    /// Order of checks:
    ///  1. Feint (required == None): any input = Baited, no input = Read.
    ///  2. No input = FailNoInput.
    ///  3. Too early (before Normal window and outside the buffer) = FailEarly.
    ///     Inside the buffer: the press is held until the window opens and graded at the window edge.
    ///  4. Too late (after Normal window) = FailLate.
    ///  5. Press TOWARD the fist (parry direction): inside the Parry window and not buffered = Parry,
    ///     otherwise FailParryTiming (the player takes the hit - high risk, high reward).
    ///  6. Wrong direction inside the window = FailWrongDirection (perfect timing never rescues it).
    ///  7. Inside the Perfect window (and not buffered) = Perfect, otherwise Normal.
    /// </summary>
    public static class DodgeEvaluator
    {
        private const double Epsilon = 1e-9;

        /// <summary>Evaluation for an attack that cannot be parried.</summary>
        public static DodgeEvaluation Evaluate(DodgeDirection required, double impactTime,
            DodgeDirection input, double inputTime, DodgeWindows windows)
        {
            return Evaluate(required, DodgeDirection.None, impactTime, input, inputTime, windows);
        }

        public static DodgeEvaluation Evaluate(DodgeDirection required, DodgeDirection parry, double impactTime,
            DodgeDirection input, double inputTime, DodgeWindows windows)
        {
            DodgeEvaluation e = new DodgeEvaluation();
            e.Required = required;
            e.ParryDirection = required == DodgeDirection.None || parry == required ? DodgeDirection.None : parry;
            e.Input = input;
            e.ImpactTime = impactTime;
            e.HasInput = input != DodgeDirection.None;
            e.InputTime = e.HasInput ? inputTime : double.NaN;
            e.EffectiveInputTime = e.InputTime;

            if (required == DodgeDirection.None)
            {
                e.Result = e.HasInput ? DodgeResult.FailBaited : DodgeResult.FeintRead;
                return e;
            }

            if (!e.HasInput)
            {
                e.Result = DodgeResult.FailNoInput;
                return e;
            }

            DodgeWindows w = windows.Sanitized();
            double offset = inputTime - impactTime;

            if (offset < -w.NormalEarly - Epsilon)
            {
                bool insideBuffer = w.Buffer > 0 && offset >= -(w.NormalEarly + w.Buffer) - Epsilon;
                if (!insideBuffer)
                {
                    e.Result = DodgeResult.FailEarly;
                    return e;
                }
                e.Buffered = true;
                offset = -w.NormalEarly;
                e.EffectiveInputTime = impactTime + offset;
            }

            if (offset > w.NormalLate + Epsilon)
            {
                e.Result = DodgeResult.FailLate;
                return e;
            }

            if (e.ParryDirection != DodgeDirection.None && input == e.ParryDirection)
            {
                bool inParry = offset >= -w.ParryEarly - Epsilon && offset <= w.ParryLate + Epsilon;
                e.Result = (!e.Buffered && inParry) ? DodgeResult.Parry : DodgeResult.FailParryTiming;
                return e;
            }

            if (input != required)
            {
                e.Result = DodgeResult.FailWrongDirection;
                return e;
            }

            bool inPerfect = offset >= -w.PerfectEarly - Epsilon && offset <= w.PerfectLate + Epsilon;
            e.Result = (!e.Buffered && inPerfect) ? DodgeResult.Perfect : DodgeResult.Normal;
            return e;
        }
    }
}
