using System;

namespace DodgeCounter.Meta
{
    /// <summary>Activity since the previous sample.</summary>
    public struct ActivitySample
    {
        public int steps;
        public double distanceMeters;
        public double activeSeconds;

        public bool IsEmpty => steps <= 0 && distanceMeters <= 0 && activeSeconds <= 0;
    }

    /// <summary>Where activity comes from: phone sensors, a simulator, or later Health Connect / HealthKit.</summary>
    public interface IActivitySource
    {
        /// <summary>False until sensors are permitted and running.</summary>
        bool IsReady { get; }
        string Status { get; }
        void Begin();
        /// <summary>Returns what happened since the last call.</summary>
        ActivitySample Poll(double deltaSeconds);
        void End();
    }

    /// <summary>
    /// Turns GPS fixes into walked distance. Rejects inaccurate fixes, standing-still jitter, and speeds that mean
    /// a vehicle. Keeps only the previous fix, in memory.
    /// </summary>
    public sealed class GpsDistanceFilter
    {
        public double maxAccuracyMeters = 25;
        public double minMoveMeters = 4;
        /// <summary>7 m/s = 25 km/h.</summary>
        public double maxSpeed = 7;

        private bool hasLast;
        private double lastLat, lastLon, lastTime;

        /// <summary>Metres to credit for this fix (0 when rejected).</summary>
        public double Add(double latitude, double longitude, double accuracyMeters, double timeSeconds)
        {
            if (accuracyMeters > maxAccuracyMeters) return 0;
            if (!hasLast) { Remember(latitude, longitude, timeSeconds); return 0; }
            double dt = timeSeconds - lastTime;
            if (dt <= 0) return 0;
            double d = Haversine(lastLat, lastLon, latitude, longitude);
            if (d < minMoveMeters) return 0; // keep the old anchor so slow walking still adds up
            bool tooFast = d / dt > maxSpeed;
            Remember(latitude, longitude, timeSeconds);
            return tooFast ? 0 : d;
        }

        public void Reset() => hasLast = false;

        private void Remember(double lat, double lon, double time)
        {
            hasLast = true;
            lastLat = lat;
            lastLon = lon;
            lastTime = time;
        }

        public static double Haversine(double lat1, double lon1, double lat2, double lon2)
        {
            const double radius = 6371000, toRad = Math.PI / 180;
            double dLat = (lat2 - lat1) * toRad, dLon = (lon2 - lon1) * toRad;
            double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                       Math.Cos(lat1 * toRad) * Math.Cos(lat2 * toRad) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return 2 * radius * Math.Asin(Math.Min(1, Math.Sqrt(a)));
        }
    }

    /// <summary>Per-day activity history on the profile.</summary>
    public sealed class ActivityLog
    {
        /// <summary>Rough average. Replace with a weight-based formula if the study needs one.</summary>
        public const double CaloriesPerStep = 0.04;

        private readonly PlayerProfile profile;

        public ActivityLog(PlayerProfile profile) { this.profile = profile; }

        public DayRecord Day(int day)
        {
            for (int i = profile.days.Count - 1; i >= 0; i--)
                if (profile.days[i].day == day) return profile.days[i];
            var r = new DayRecord { day = day };
            profile.days.Add(r);
            return r;
        }

        public void Add(int day, ActivitySample s)
        {
            if (s.IsEmpty) return;
            var r = Day(day);
            r.steps += Math.Max(0, s.steps);
            r.distanceMeters += Math.Max(0, s.distanceMeters);
            r.activeSeconds += Math.Max(0, s.activeSeconds);
            r.calories += Math.Max(0, s.steps) * CaloriesPerStep;
        }

        /// <summary>Total of a metric over an inclusive day range.</summary>
        public int Sum(ActivityMetric metric, int fromDay, int toDay)
        {
            double total = 0;
            foreach (var r in profile.days)
                if (r.day >= fromDay && r.day <= toDay) total += Value(r, metric);
            return (int)Math.Floor(total);
        }

        public int TotalSteps => Sum(ActivityMetric.Steps, int.MinValue, int.MaxValue);

        private static double Value(DayRecord r, ActivityMetric metric)
        {
            switch (metric)
            {
                case ActivityMetric.Steps: return r.steps;
                case ActivityMetric.DistanceMeters: return r.distanceMeters;
                case ActivityMetric.ActiveMinutes: return r.activeSeconds / 60.0;
                case ActivityMetric.Calories: return r.calories;
                case ActivityMetric.BattlesWon: return r.battlesWon;
                default: return r.questsClaimed;
            }
        }
    }
}
