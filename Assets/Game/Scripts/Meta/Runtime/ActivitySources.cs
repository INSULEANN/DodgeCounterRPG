using UnityEngine;
using UnityEngine.Android;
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
    /// Android step counter (Input System) plus GPS distance. iPhones use IosPedometerSource.
    ///
    /// Written against the API but never run on a phone. Begin asks for the permissions; what they need in the build
    /// (Android manifest) is added by Editor/MobileSensorBuildSettings.
    /// It only counts while the game is running. Steps taken with the app closed need Health Connect:
    /// implement IPedometer on top of it, as IosPedometerSource does for the iPhone.
    /// </summary>
    public sealed class PhoneActivitySource : IActivitySource
    {
        /// <summary>Average stride, used when GPS gives no distance.</summary>
        public const double StrideMeters = 0.7;
        /// <summary>Steps this far apart (seconds) still count as continuous movement.</summary>
        private const double IdleAfterSeconds = 3;
        /// <summary>A slow walk. Limits the active time credited for steps that arrive after the phone was locked.</summary>
        private const double MaxSecondsPerStep = 1;

        private readonly GpsDistanceFilter gps = new GpsDistanceFilter();
        private int lastCounter = -1;
        private double lastFix;
        private double sinceStep = double.MaxValue;

        private const string StepPermission = "android.permission.ACTIVITY_RECOGNITION";
        private const string NotAllowed = "Allow physical activity for this game in the phone's settings.";
        private bool started;
        private string status = "Not started";

        public bool IsReady => started;
        public string Status => status;
        private static bool GpsRunning => Input.location.status == LocationServiceStatus.Running;

        /// <summary>Asks for permission when it is missing, and starts once the player allows it. Safe to call again.</summary>
        public void Begin()
        {
            if (Application.platform == RuntimePlatform.Android && RequestAndroidPermissions()) return;
            StartSteps();
            StartLocation();
        }

        /// <summary>True when the player is being asked; the answers start the sensors.</summary>
        private bool RequestAndroidPermissions()
        {
            bool steps = StepsAllowed, location = Permission.HasUserAuthorizedPermission(Permission.FineLocation);
            if (steps && location) return false;
            var missing = new System.Collections.Generic.List<string>();
            if (!steps) missing.Add(StepPermission);
            if (!location) { missing.Add(Permission.FineLocation); missing.Add(Permission.CoarseLocation); }
            var answers = new PermissionCallbacks();
            answers.PermissionGranted += p => { if (p == StepPermission) StartSteps(); else StartLocation(); };
            answers.PermissionDenied += p => { if (p == StepPermission) status = NotAllowed; };
            status = "Allow physical activity so your steps count.";
            if (steps) StartSteps(); // distance falls back to steps without GPS
            Permission.RequestUserPermissions(missing.ToArray(), answers);
            return true;
        }

        /// <summary>The permission exists from Android 10 (API 29); older phones count steps without asking.</summary>
        private static bool StepsAllowed
        {
            get
            {
                if (Permission.HasUserAuthorizedPermission(StepPermission)) return true;
                using (var version = new AndroidJavaClass("android.os.Build$VERSION")) return version.GetStatic<int>("SDK_INT") < 29;
            }
        }

        private void StartSteps()
        {
            if (started) return;
#if ENABLE_INPUT_SYSTEM
            if (StepCounter.current == null) { status = "No step counter on this device"; return; }
            InputSystem.EnableDevice(StepCounter.current);
            lastCounter = -1; // the sensor counts from the last reboot
            started = true;
            status = "Counting steps";
#else
            status = "Step counting needs the Input System package";
#endif
        }

        private static void StartLocation()
        {
            if (Input.location.isEnabledByUser && Input.location.status == LocationServiceStatus.Stopped) Input.location.Start(10f, 5f);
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
            if (sinceStep < IdleAfterSeconds)
                sample.activeSeconds = deltaSeconds <= IdleAfterSeconds ? deltaSeconds : System.Math.Min(deltaSeconds, sample.steps * MaxSecondsPerStep);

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
            started = false;
            status = "Stopped";
        }
    }
}
