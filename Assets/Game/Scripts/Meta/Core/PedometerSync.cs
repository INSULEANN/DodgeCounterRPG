using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    public struct PedometerReading
    {
        public bool ok;
        public int steps;
        /// <summary>Below 0 when the phone cannot measure distance.</summary>
        public double distanceMeters;
    }

    /// <summary>A phone that keeps its own step history, also while the game is closed.</summary>
    public interface IPedometer
    {
        bool IsReady { get; }
        /// <summary>Total between two local times. Answers later, on the main thread.</summary>
        void Query(DateTime from, DateTime to, Action<PedometerReading> done);
    }

    /// <summary>
    /// Copies the phone's step history into the game. Each query asks for a whole day so far and credits only what the
    /// day does not have yet, so nothing is lost or counted twice however long the screen was off.
    /// </summary>
    public sealed class PedometerSync
    {
        /// <summary>The iPhone keeps seven days.</summary>
        private const int HistoryDays = 7;
        private const double TimeoutSeconds = 5;
        private const double StrideMeters = 0.7;
        /// <summary>Walking pace, 110 steps a minute. Turns steps taken out of sight into active time.</summary>
        private const double SecondsPerStep = 0.55;

        private readonly GameProgress progress;
        private readonly IPedometer pedometer;
        private readonly List<Action> waiting = new List<Action>();
        private int ticket, lastDay = -1;
        private bool busy, catchUp = true;
        private DateTime askedAt, creditedAt;

        public PedometerSync(GameProgress progress, IPedometer pedometer)
        {
            this.progress = progress;
            this.pedometer = pedometer;
            // Steps from before the first launch are not the game's.
            if (progress.Profile.trackingSinceTicks <= 0) progress.Profile.trackingSinceTicks = progress.Now.Ticks;
        }

        /// <summary>Call on launch and when the game returns to the front: also checks earlier days.</summary>
        public void Resume()
        {
            catchUp = true;
            busy = false; // an answer from before the phone was locked is out of date
            Tick();
        }

        /// <summary>Call about once a second.</summary>
        public void Tick()
        {
            if (busy && Math.Abs((progress.Now - askedAt).TotalSeconds) < TimeoutSeconds) return;
            if (busy || !pedometer.IsReady) { busy = false; Release(); }
            if (!pedometer.IsReady) return;

            int today = progress.Today;
            int firstTracked = GameCalendar.Day(new DateTime(progress.Profile.trackingSinceTicks));
            int from = catchUp ? today - HistoryDays + 1 : lastDay >= 0 ? lastDay : today; // the last steps before midnight
            busy = true;
            Ask(Math.Min(today, Math.Max(from, firstTracked)), today, ++ticket);
        }

        /// <summary>Runs the action once the newest steps are in, or after a few seconds without an answer.</summary>
        public void Then(Action action)
        {
            waiting.Add(action);
            Tick();
        }

        /// <summary>One day at a time, oldest first, because the streak needs them in order.</summary>
        private void Ask(int day, int today, int myTicket)
        {
            askedAt = progress.Now;
            var start = GameCalendar.Date(day);
            var tracked = new DateTime(progress.Profile.trackingSinceTicks);
            if (tracked > start) start = tracked;
            var end = day == today ? progress.Now : GameCalendar.Date(day + 1);
            pedometer.Query(start, end, r =>
            {
                if (myTicket != ticket || !busy) return;
                if (r.ok) Credit(day, r);
                if (r.ok && day < today) { Ask(day + 1, today, myTicket); return; }
                if (r.ok) { catchUp = false; lastDay = today; }
                busy = false;
                Release();
            });
        }

        private void Credit(int day, PedometerReading r)
        {
            double meters = r.distanceMeters >= 0 ? r.distanceMeters : r.steps * StrideMeters;
            int steps = progress.MissingSteps(day, r.steps);
            double active = steps * SecondsPerStep;
            if (creditedAt != default) active = Math.Min(active, Math.Max(0, (progress.Now - creditedAt).TotalSeconds));
            progress.SyncDay(day, r.steps, meters, active);
            if (steps > 0 && day == progress.Today) creditedAt = progress.Now;
        }

        private void Release()
        {
            var ready = waiting.ToArray();
            waiting.Clear();
            foreach (var action in ready) action();
        }
    }
}
