using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    // Serialized by number: only append.
    public enum CosmeticKind { Title = 0, Banner = 1 }
    public enum CosmeticGoal { Free = 0, Level = 1, TotalSteps = 2, BestStreak = 3, RunsFinished = 4, FarthestRunMeters = 5, StageCleared = 6, BattlesWon = 7 }

    /// <summary>A title or banner for the profile, earned by playing. It changes nothing but looks.</summary>
    [Serializable]
    public class CosmeticDefinition
    {
        public string id;
        public string displayName;
        public CosmeticKind kind;
        public CosmeticGoal goal;
        public int target;
        /// <summary>For StageCleared.</summary>
        public string stageId = "";
        /// <summary>Banner: picture in Resources/Art and an RRGGBB tint.</summary>
        public string art = "";
        public string tint = "FFFFFF";
    }

    public sealed class CosmeticSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly ActivityLog log;

        public CosmeticSystem(PlayerProfile profile, MetaDefinitions defs, ActivityLog log)
        {
            this.profile = profile;
            this.defs = defs;
            this.log = log;
        }

        public List<CosmeticDefinition> List(CosmeticKind kind) => defs.cosmetics.FindAll(c => c.kind == kind);

        public CosmeticDefinition Title => defs.Cosmetic(profile.titleId);
        public CosmeticDefinition Banner => defs.Cosmetic(profile.bannerId) ?? defs.cosmetics.Find(c => c.kind == CosmeticKind.Banner && c.goal == CosmeticGoal.Free);

        public bool IsUnlocked(CosmeticDefinition c) => c.goal == CosmeticGoal.StageCleared ? profile.clearedStages.Contains(c.stageId) : Progress(c) >= c.target;

        private int Progress(CosmeticDefinition c)
        {
            switch (c.goal)
            {
                case CosmeticGoal.Level: return profile.level;
                case CosmeticGoal.TotalSteps: return log.TotalSteps;
                case CosmeticGoal.BestStreak: return profile.streakBest;
                case CosmeticGoal.RunsFinished: return profile.runs.Count;
                case CosmeticGoal.BattlesWon: return log.Sum(ActivityMetric.BattlesWon, int.MinValue, int.MaxValue);
                case CosmeticGoal.FarthestRunMeters:
                    double best = 0;
                    foreach (var r in profile.runs) best = Math.Max(best, r.distanceMeters);
                    return (int)best;
                default: return 0;
            }
        }

        /// <summary>"Walk 50,000 steps in total (13,377)"</summary>
        public string Need(CosmeticDefinition c)
        {
            string have = " (" + Progress(c).ToString("N0") + ")", n = c.target.ToString("N0");
            switch (c.goal)
            {
                case CosmeticGoal.Level: return "Reach level " + n + have;
                case CosmeticGoal.TotalSteps: return "Walk " + n + " steps in total" + have;
                case CosmeticGoal.BestStreak: return "Keep a " + n + " day streak" + have;
                case CosmeticGoal.RunsFinished: return "Finish " + n + (c.target == 1 ? " run" : " runs") + have;
                case CosmeticGoal.BattlesWon: return "Win " + n + " battles" + have;
                case CosmeticGoal.FarthestRunMeters: return "Run " + (c.target / 1000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " km in one go";
                case CosmeticGoal.StageCleared: return "Clear " + (defs.Stage(c.stageId)?.title ?? c.stageId);
                default: return "";
            }
        }

        public bool IsChosen(CosmeticDefinition c) => (c.kind == CosmeticKind.Title ? Title : Banner) == c;

        /// <summary>Choosing the current title again takes it off.</summary>
        public bool Choose(string id)
        {
            var c = defs.Cosmetic(id);
            if (c == null || !IsUnlocked(c)) return false;
            if (c.kind == CosmeticKind.Banner) profile.bannerId = id;
            else profile.titleId = profile.titleId == id ? "" : id;
            return true;
        }
    }
}
