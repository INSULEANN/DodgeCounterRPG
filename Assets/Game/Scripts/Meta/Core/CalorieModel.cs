using System;

namespace DodgeCounter.Meta
{
    /// <summary>Optional, entered by the player. Used for the calorie estimate only and never sent anywhere.</summary>
    [Serializable]
    public class BodyData
    {
        public const int MinAge = 10, MaxAge = 99;
        public const double MinWeight = 25, MaxWeight = 250, MinHeight = 100, MaxHeight = 230;

        public int age;
        public double weightKg;
        public double heightCm;

        /// <summary>All three given and plausible.</summary>
        public bool IsComplete => age >= MinAge && age <= MaxAge && weightKg >= MinWeight && weightKg <= MaxWeight
            && heightCm >= MinHeight && heightCm <= MaxHeight;
    }

    /// <summary>
    /// Calories burned while moving, resting burn included.
    ///   effort: MET from the ACSM walking / running equations on flat ground, VO2 = k * speed + 3.5
    ///   person: one MET is the resting burn from Mifflin-St Jeor (weight, height, age)
    /// Sex is not asked, so the resting burn uses the middle of the male and female constants.
    /// An estimate for motivation, not a medical or research measurement.
    /// </summary>
    public static class CalorieModel
    {
        /// <summary>Rough average, used until the player enters body data.</summary>
        public const double PerStep = 0.04;

        private const double RunningMetersPerMinute = 134; // 8 km/h
        private const double ImpossibleMetersPerMinute = 420; // 25 km/h
        private const double WalkingMetersPerMinute = 80;

        public static double RestingPerMinute(BodyData b) =>
            (10 * b.weightKg + 6.25 * b.heightCm - 5 * b.age - 78) / 1440;

        public static double Estimate(BodyData body, ActivitySample s)
        {
            double steps = Math.Max(0, s.steps);
            if (body == null || !body.IsComplete) return steps * PerStep;
            double meters = Math.Max(0, s.distanceMeters), minutes = Math.Max(0, s.activeSeconds) / 60;
            // Distance can arrive in a burst without its time.
            if (minutes <= 0 || meters / minutes > ImpossibleMetersPerMinute) minutes = meters / WalkingMetersPerMinute;
            if (minutes <= 0) return 0;
            double k = meters / minutes >= RunningMetersPerMinute ? 0.2 : 0.1;
            double metMinutes = minutes + k * meters / 3.5;
            return metMinutes * RestingPerMinute(body);
        }
    }
}
