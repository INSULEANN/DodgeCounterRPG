using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    /// <summary>One fight on the map.</summary>
    [Serializable]
    public class StageDefinition
    {
        public string id;
        public string title;
        public string text;
        /// <summary>EnemyData.enemyName, in order. Empty = every enemy in the game.</summary>
        public List<string> enemies = new List<string>();
        /// <summary>Level the stage is tuned for. Advice only: it locks nothing.</summary>
        public int level = 1;
        /// <summary>Multiplies the enemies' own HP and damage.</summary>
        public float enemyHp = 1f, enemyDamage = 1f;
        /// <summary>Walked in total, on top of the combat unlock level.</summary>
        public int requiredSteps;
        /// <summary>Stage to clear first, or empty.</summary>
        public string requiredStage = "";
        /// <summary>Paid the first time it is cleared.</summary>
        public List<Reward> firstClear = new List<Reward>();
    }

    /// <summary>Which stages are open and cleared.</summary>
    public sealed class StageSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;
        private readonly ActivityLog log;
        private readonly CharacterSystem character;

        public StageSystem(PlayerProfile profile, MetaDefinitions defs, ActivityLog log, CharacterSystem character)
        {
            this.profile = profile;
            this.defs = defs;
            this.log = log;
            this.character = character;
        }

        public bool IsCleared(string id) => profile.clearedStages.Contains(id);

        public bool IsOpen(StageDefinition s) => Need(s) == "";

        /// <summary>The first open stage not cleared yet, or else the last one cleared. Null while none is open.</summary>
        public StageDefinition Next => defs.stages.Find(s => IsOpen(s) && !IsCleared(s.id)) ?? defs.stages.FindLast(s => IsOpen(s));

        /// <summary>The next thing to do to open the stage, or empty when it is open.</summary>
        public string Need(StageDefinition s)
        {
            if (!character.CombatUnlocked) return "Reach level " + defs.combatUnlockLevel;
            if (!string.IsNullOrEmpty(s.requiredStage) && !IsCleared(s.requiredStage)) return "Clear " + (defs.Stage(s.requiredStage)?.title ?? s.requiredStage);
            if (log.TotalSteps < s.requiredSteps) return log.TotalSteps.ToString("N0") + " / " + s.requiredSteps.ToString("N0") + " steps in total";
            return "";
        }

        /// <summary>Walking more is what opens it, rather than a fight.</summary>
        public bool NeedsSteps(StageDefinition s) => !character.CombatUnlocked ||
            ((string.IsNullOrEmpty(s.requiredStage) || IsCleared(s.requiredStage)) && log.TotalSteps < s.requiredSteps);

        /// <summary>Marks the stage and pays its reward once. Returns false when it was cleared before.</summary>
        public bool Clear(string id)
        {
            var s = defs.Stage(id);
            if (s == null || IsCleared(id)) return false;
            profile.clearedStages.Add(id);
            character.Grant(s.firstClear);
            return true;
        }
    }
}
