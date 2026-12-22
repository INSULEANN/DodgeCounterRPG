using System;

namespace DodgeCounter.Meta
{
    // Serialized by number: only append.
    public enum RunState { Idle = 0, Running = 1, Paused = 2 }

    /// <summary>One finished run. Totals only: no route or GPS positions.</summary>
    [Serializable]
    public class RunRecord
    {
        public int day;
        /// <summary>Time running, pauses excluded.</summary>
        public double seconds;
        public int steps;
        public double distanceMeters;
        public double calories;
        /// <summary>Time actually moving. Ranks the longest run.</summary>
        public double activeSeconds;
    }

    /// <summary>The run in progress. Saved, so it survives the phone closing the game.</summary>
    [Serializable]
    public class ActiveRun
    {
        public RunState state;
        public long resumedAtTicks;
        public long lastSeenTicks;
        public double bankedSeconds;
        public int steps;
        public double distanceMeters;
        public double calories;
        public double activeSeconds;
    }

    /// <summary>
    /// Start, stop, continue, finish. Measures the activity between those presses; daily totals and quests are counted
    /// separately, so nothing is lost or counted twice. Time comes from the clock, not from frames, so it stays right
    /// when the phone suspends the game.
    /// </summary>
    public sealed class RunSession
    {
        /// <summary>Pace is noise before this distance.</summary>
        public const double MinPaceMeters = 50;
        /// <summary>Longer than this without opening the game means the run was forgotten.</summary>
        public const double ForgottenHours = 6;

        private readonly Func<DateTime> clock;
        private readonly ActiveRun run;

        public RunSession(Func<DateTime> clock, ActiveRun saved = null)
        {
            this.clock = clock;
            run = saved ?? new ActiveRun();
        }

        public RunState State => run.state;
        public int Steps => run.steps;
        public double DistanceMeters => run.distanceMeters;
        public double Calories => run.calories;
        public double Seconds => run.bankedSeconds + (State == RunState.Running ? SinceResume(clock()) : 0);

        /// <summary>Seconds per kilometre, or 0 while there is too little distance.</summary>
        public double SecondsPerKm => DistanceMeters < MinPaceMeters ? 0 : Seconds / (DistanceMeters / 1000);

        private double SinceResume(DateTime at) => Math.Max(0, (at - new DateTime(run.resumedAtTicks)).TotalSeconds);

        public bool Start()
        {
            if (State != RunState.Idle) return false;
            run.steps = 0;
            run.distanceMeters = 0;
            run.calories = 0;
            run.activeSeconds = 0;
            run.bankedSeconds = 0;
            Go();
            return true;
        }

        public bool Pause() => Pause(clock());

        /// <summary>Pauses as of an earlier moment, such as when STOP was pressed.</summary>
        public bool Pause(DateTime at)
        {
            if (State != RunState.Running) return false;
            run.bankedSeconds += SinceResume(at);
            run.state = RunState.Paused;
            return true;
        }

        public bool Resume()
        {
            if (State != RunState.Paused) return false;
            Go();
            return true;
        }

        private void Go()
        {
            run.resumedAtTicks = run.lastSeenTicks = clock().Ticks;
            run.state = RunState.Running;
        }

        /// <summary>Call while the game is open. Returns true when it just paused a forgotten run at the last sign of life.</summary>
        public bool Touch()
        {
            if (State != RunState.Running) return false;
            var seen = new DateTime(run.lastSeenTicks);
            if ((clock() - seen).TotalHours > ForgottenHours) return Pause(seen);
            run.lastSeenTicks = clock().Ticks;
            return false;
        }

        /// <summary>Ignored unless running.</summary>
        public void Add(ActivitySample s, double calories)
        {
            if (State != RunState.Running) return;
            run.steps += Math.Max(0, s.steps);
            run.distanceMeters += Math.Max(0, s.distanceMeters);
            run.calories += Math.Max(0, calories);
            run.activeSeconds += Math.Max(0, s.activeSeconds);
        }

        /// <summary>Ends the run and returns its totals, or null when there is no run.</summary>
        public RunRecord Finish(int day)
        {
            if (State == RunState.Idle) return null;
            Pause();
            run.state = RunState.Idle;
            return new RunRecord { day = day, seconds = run.bankedSeconds, steps = Steps, distanceMeters = DistanceMeters, calories = Calories, activeSeconds = run.activeSeconds };
        }
    }
}
