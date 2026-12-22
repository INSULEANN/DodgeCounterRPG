// Pure C# (no UnityEngine). Kept C# 5 compatible so it can be compiled and unit-tested outside Unity
// by Tools/LogicTests/run-tests.ps1.
using System;

namespace DodgeCounter.Core
{
    /// <summary>Directions the player can dodge. None = "do not dodge" (the correct answer to a feint).</summary>
    public enum DodgeDirection
    {
        None = 0,
        Left = 1,
        Right = 2,
        Back = 3
    }

    public enum DodgeResult
    {
        Perfect,
        Normal,
        FeintRead,          // player correctly held still during a feint
        FailWrongDirection,
        FailEarly,
        FailLate,
        FailNoInput,
        FailBaited,         // player dodged into a feint
        Parry,              // pressed TOWARD the fist inside the parry window
        FailParryTiming     // pressed toward the fist but missed the parry window (takes the hit)
    }

    public static class DodgeResultExtensions
    {
        public static bool IsSuccess(this DodgeResult r)
        {
            return r == DodgeResult.Perfect || r == DodgeResult.Normal || r == DodgeResult.FeintRead || r == DodgeResult.Parry;
        }

        public static bool IsFailure(this DodgeResult r)
        {
            return !IsSuccess(r);
        }

        public static string Label(this DodgeResult r)
        {
            switch (r)
            {
                case DodgeResult.Perfect: return "PERFECT DODGE";
                case DodgeResult.Normal: return "DODGE";
                case DodgeResult.FeintRead: return "READ IT!";
                case DodgeResult.FailWrongDirection: return "WRONG WAY";
                case DodgeResult.FailEarly: return "TOO EARLY";
                case DodgeResult.FailLate: return "TOO LATE";
                case DodgeResult.FailNoInput: return "HIT";
                case DodgeResult.FailBaited: return "BAITED!";
                case DodgeResult.Parry: return "PARRY!";
                case DodgeResult.FailParryTiming: return "PARRY MISSED";
            }
            return r.ToString();
        }
    }

    /// <summary>
    /// Timing windows, in seconds, measured from the attack's impact timestamp.
    /// An input at (impact - NormalEarly .. impact + NormalLate) is inside the Normal window.
    /// Buffer: presses up to Buffer seconds BEFORE the Normal window opens are held and executed when
    /// the window opens (always graded Normal, never Perfect, direction never changed).
    /// Parry: a press TOWARD the incoming fist inside +/- Parry of impact. Never buffered.
    /// </summary>
    [Serializable]
    public struct DodgeWindows
    {
        public double PerfectEarly;
        public double PerfectLate;
        public double NormalEarly;
        public double NormalLate;
        public double Buffer;
        public double ParryEarly;
        public double ParryLate;

        public static DodgeWindows Symmetric(double perfect, double normal, double buffer)
        {
            return Symmetric(perfect, normal, buffer, perfect * 0.75);
        }

        public static DodgeWindows Symmetric(double perfect, double normal, double buffer, double parry)
        {
            DodgeWindows w = new DodgeWindows();
            w.PerfectEarly = perfect;
            w.PerfectLate = perfect;
            w.NormalEarly = normal;
            w.NormalLate = normal;
            w.Buffer = buffer;
            w.ParryEarly = parry;
            w.ParryLate = parry;
            return w.Sanitized();
        }

        public static DodgeWindows FromMilliseconds(double perfectMs, double normalMs, double bufferMs)
        {
            return Symmetric(perfectMs / 1000.0, normalMs / 1000.0, bufferMs / 1000.0);
        }

        public static DodgeWindows FromMilliseconds(double perfectMs, double normalMs, double bufferMs, double parryMs)
        {
            return Symmetric(perfectMs / 1000.0, normalMs / 1000.0, bufferMs / 1000.0, parryMs / 1000.0);
        }

        /// <summary>Scales the perfect and normal windows (per-attack tuning). The buffer is not scaled.</summary>
        public DodgeWindows Scaled(double factor)
        {
            if (factor <= 0) factor = 1;
            DodgeWindows w = this;
            w.PerfectEarly *= factor;
            w.PerfectLate *= factor;
            w.NormalEarly *= factor;
            w.NormalLate *= factor;
            w.ParryEarly *= factor;
            w.ParryLate *= factor;
            return w.Sanitized();
        }

        /// <summary>Clamps negatives and guarantees Perfect is never wider than Normal.</summary>
        public DodgeWindows Sanitized()
        {
            DodgeWindows w = this;
            if (w.PerfectEarly < 0) w.PerfectEarly = 0;
            if (w.PerfectLate < 0) w.PerfectLate = 0;
            if (w.NormalEarly < 0) w.NormalEarly = 0;
            if (w.NormalLate < 0) w.NormalLate = 0;
            if (w.Buffer < 0) w.Buffer = 0;
            if (w.PerfectEarly > w.NormalEarly) w.PerfectEarly = w.NormalEarly;
            if (w.PerfectLate > w.NormalLate) w.PerfectLate = w.NormalLate;
            if (w.ParryEarly < 0) w.ParryEarly = 0;
            if (w.ParryLate < 0) w.ParryLate = 0;
            if (w.ParryEarly > w.NormalEarly) w.ParryEarly = w.NormalEarly;
            if (w.ParryLate > w.NormalLate) w.ParryLate = w.NormalLate;
            return w;
        }

        public override string ToString()
        {
            return string.Format("Perfect -{0:0}/+{1:0}ms  Normal -{2:0}/+{3:0}ms  Parry -{5:0}/+{6:0}ms  Buffer {4:0}ms",
                PerfectEarly * 1000, PerfectLate * 1000, NormalEarly * 1000, NormalLate * 1000, Buffer * 1000, ParryEarly * 1000, ParryLate * 1000);
        }
    }

    /// <summary>The full record of how one attack was (or was not) dodged. Used by gameplay and the debug overlay.</summary>
    public struct DodgeEvaluation
    {
        public DodgeResult Result;
        public DodgeDirection Required;
        /// <summary>Direction that parries this attack (toward the fist). None = cannot be parried.</summary>
        public DodgeDirection ParryDirection;
        public DodgeDirection Input;
        public bool HasInput;
        public double ImpactTime;
        /// <summary>Time the button was actually pressed (NaN when there was no input).</summary>
        public double InputTime;
        /// <summary>Time used for grading (differs from InputTime only when the press was buffered).</summary>
        public double EffectiveInputTime;
        public bool Buffered;

        public bool IsSuccess { get { return Result.IsSuccess(); } }

        /// <summary>True when the press was toward the fist (a parry attempt, successful or not).</summary>
        public bool IsParryAttempt
        {
            get { return HasInput && ParryDirection != DodgeDirection.None && Input == ParryDirection; }
        }

        /// <summary>Press time minus impact time, in ms. Negative = early. NaN when no input.</summary>
        public double OffsetMs
        {
            get { return HasInput ? (InputTime - ImpactTime) * 1000.0 : double.NaN; }
        }

        public override string ToString()
        {
            string offset = HasInput ? string.Format("{0:+0;-0;0}ms", OffsetMs) : "no input";
            return string.Format("{0} (need {1}, got {2}, {3}{4})", Result, Required, HasInput ? Input.ToString() : "-",
                offset, Buffered ? ", buffered" : "");
        }
    }
}
