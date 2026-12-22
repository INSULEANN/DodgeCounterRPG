#if UNITY_IOS || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using AOT;
using UnityEngine;

namespace DodgeCounter.Meta
{
    /// <summary>
    /// iPhone steps and distance from the system's own history, so the screen can be off during a run and no GPS is
    /// needed. PedometerSync does the counting; Poll has nothing to add. Never run on a phone yet.
    /// </summary>
    public sealed class IosPedometerSource : IActivitySource, IPedometer
    {
        private delegate void StepsCallback(int request, int ok, int steps, double meters);

        [DllImport("__Internal")] private static extern int RunePedometerAvailable();
        [DllImport("__Internal")] private static extern int RunePedometerAuthorization();
        [DllImport("__Internal")] private static extern void RunePedometerQuery(int request, double from, double to, StepsCallback callback);

        private static readonly Dictionary<int, Action<PedometerReading>> Requests = new Dictionary<int, Action<PedometerReading>>();
        private static int lastRequest;

        private bool available;

        private static bool Refused { get { int a = RunePedometerAuthorization(); return a == 1 || a == 2; } }

        public bool IsReady => available && !Refused;
        public string Status => !available ? "No step counter on this device"
            : Refused ? "Allow Motion & Fitness for this game in the phone's settings." : "Counting steps";

        public void Begin() => available = RunePedometerAvailable() != 0;
        public ActivitySample Poll(double deltaSeconds) => default;
        public void End() => Requests.Clear();

        public void Query(DateTime from, DateTime to, Action<PedometerReading> done)
        {
            int id = ++lastRequest;
            Requests[id] = done;
            RunePedometerQuery(id, Unix(from), Unix(to), OnSteps);
        }

        private static double Unix(DateTime local) =>
            new DateTimeOffset(DateTime.SpecifyKind(local, DateTimeKind.Local)).ToUnixTimeMilliseconds() / 1000.0;

        [MonoPInvokeCallback(typeof(StepsCallback))]
        private static void OnSteps(int request, int ok, int steps, double meters)
        {
            if (!Requests.TryGetValue(request, out var done)) return;
            Requests.Remove(request);
            try { done(new PedometerReading { ok = ok != 0, steps = steps, distanceMeters = meters }); }
            catch (Exception e) { Debug.LogException(e); } // must not escape into native code
        }
    }
}
#endif
