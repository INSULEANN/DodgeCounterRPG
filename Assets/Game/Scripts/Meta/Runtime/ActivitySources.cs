using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace DodgeCounter.Meta
{
    /// <summary>Fake walker for the editor and PC. Set stepsPerMinute above 0 to start walking.</summary>
    public sealed class SimulatedActivitySource : IActivitySource
    {
        public float stepsPerMinute;
        private double carry;

        public bool IsReady => true;
        public string Status => "Simulated (" + stepsPerMinute.ToString("0") + " steps/min)";
        public void Begin() { }
        public void End() { }

        public ActivitySample Poll(double deltaSeconds)
        {
            if (stepsPerMinute <= 0f) return default;
            carry += stepsPerMinute / 60.0 * deltaSeconds;
            int steps = (int)carry;
            carry -= steps;
            return new ActivitySample { steps = steps, distanceMeters = steps * PhoneActivitySource.StrideMeters, activeSeconds = deltaSeconds };
        }
    }

    /// <summary>
    /// Phone step counter (Input System) plus GPS distance.
    ///
    /// SKELETON - written against the API but never run on a phone. Before a device build:
    ///  - Android: request ACTIVITY_RECOGNITION and ACCESS_FINE_LOCATION at runtime, and declare them in the manifest.
    ///  - iOS: fill in Motion Usage (Input System settings) and Location Usage Description (Player settings).
    ///  - It only counts while the game is running. Steps taken with the app closed need Health Connect (Android)
    ///    or HealthKit (iOS): write another IActivitySource for them.
    /// </summary>
    public sealed class PhoneActivitySource : IActivitySource
    {
        /// <summary>Average stride, used when GPS gives no distance.</summary>
        public const double StrideMeters = 0.7;
        /// <summary>Steps this far apart (seconds) still count as continuous movement.</summary>
        private const double IdleAfterSeconds = 3;

        private readonly GpsDistanceFilter gps = new GpsDistanceFilter();
        private int lastCounter = -1;
        private double lastFix;
        private double sinceStep = double.MaxValue;

        public bool IsReady { get; private set; }
        public string Status { get; private set; } = "Not started";
        private static bool GpsRunning => Input.location.status == LocationServiceStatus.Running;

        public void Begin()
        {
#if ENABLE_INPUT_SYSTEM
            if (StepCounter.current == null) { Status = "No step counter on this device"; return; }
            InputSystem.EnableDevice(StepCounter.current);
            lastCounter = -1;
            IsReady = true;
            Status = "Counting steps";
#else
            Status = "Step counting needs the Input System package";
#endif
            if (Input.location.isEnabledByUser) Input.location.Start(10f, 5f);
        }

        public ActivitySample Poll(double deltaSeconds)
        {
            if (!IsReady) return default;
            var sample = new ActivitySample();
#if ENABLE_INPUT_SYSTEM
            int counter = StepCounter.current != null ? StepCounter.current.stepCounter.ReadValue() : 0;
            // The sensor reports a running total (0 until its first event); a lower value means it restarted.
            if (counter > 0)
            {
                if (lastCounter >= 0 && counter > lastCounter) sample.steps = counter - lastCounter;
                lastCounter = counter;
            }
#endif
            sinceStep = sample.steps > 0 ? 0 : sinceStep + deltaSeconds;
            if (sinceStep < IdleAfterSeconds) sample.activeSeconds = deltaSeconds;

            if (GpsRunning)
            {
                var fix = Input.location.lastData;
                if (fix.timestamp > lastFix)
                {
                    lastFix = fix.timestamp;
                    sample.distanceMeters = gps.Add(fix.latitude, fix.longitude, fix.horizontalAccuracy, fix.timestamp);
                }
            }
            else sample.distanceMeters = sample.steps * StrideMeters;
            return sample;
        }

        public void End()
        {
#if ENABLE_INPUT_SYSTEM
            if (StepCounter.current != null) InputSystem.DisableDevice(StepCounter.current);
#endif
            Input.location.Stop();
            gps.Reset();
            IsReady = false;
            Status = "Stopped";
        }
    }
}
