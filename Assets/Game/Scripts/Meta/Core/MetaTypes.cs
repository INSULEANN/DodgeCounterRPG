using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    // Definitions (design data) and save data for the RPG / gamification layer.
    // Everything in Meta/Core is plain C# without UnityEngine, so the rules can be unit tested.
    // Enums are serialized by number: only append.

    public enum StatType { Strength = 0, Vitality = 1, Agility = 2, Focus = 3 }
    public enum RewardKind { Coins = 0, Exp = 1, Item = 2, MaxStamina = 3, Power = 4 }
    public enum QuestPeriod { Daily = 0, Weekly = 1, Season = 2 }
    public enum ActivityMetric { Steps = 0, DistanceMeters = 1, ActiveMinutes = 2, Calories = 3, BattlesWon = 4, QuestsClaimed = 5 }
    public enum ItemRarity { Common = 0, Rare = 1, Epic = 2, Legendary = 3 }
    public enum EquipSlot { None = 0, MainHand = 1, OffHand = 2, Armor = 3, Boots = 4 }
    public enum BeatTrigger { NewGame = 0, Level = 1, TotalSteps = 2, BossDefeated = 3 }

    // ---------------- Definitions ----------------

    [Serializable]
    public class SkillUnlock
    {
        /// <summary>Matches SkillData.skillName in the combat data.</summary>
        public string skillId;
        public int level = 1;
    }

    [Serializable]
    public class ClassDefinition
    {
        public string id;
        public string displayName;
        public string description;
        /// <summary>Indexed by StatType.</summary>
        public int[] baseStats = new int[4];
        public List<SkillUnlock> skills = new List<SkillUnlock>();
    }

    [Serializable]
    public class ItemDefinition
    {
        public string id;
        public string displayName;
        public ItemRarity rarity;
        public EquipSlot slot;
        /// <summary>Combat Power (CP) added while equipped.</summary>
        public int power;
        /// <summary>Shop price. 0 = not sold.</summary>
        public int price;
    }

    [Serializable]
    public class Reward
    {
        public RewardKind kind;
        public int amount;
        public string itemId;

        public static Reward Of(RewardKind kind, int amount) => new Reward { kind = kind, amount = amount };
        public static Reward OfItem(string itemId, int count = 1) => new Reward { kind = RewardKind.Item, itemId = itemId, amount = count };
    }

    [Serializable]
    public class QuestDefinition
    {
        public string id;
        public string title;
        public QuestPeriod period;
        public ActivityMetric metric;
        public int target = 1;
        /// <summary>Quests sharing a track are its tiers, e.g. Exploration 3k / 6k / 10k steps.</summary>
        public string trackId = "";
        public List<Reward> rewards = new List<Reward>();
    }

    [Serializable]
    public class NarrativeBeat
    {
        public string id;
        public string title;
        public string text;
        public BeatTrigger trigger;
        public int threshold;
        /// <summary>For BossDefeated: EnemyData.enemyName.</summary>
        public string targetId = "";
    }

    [Serializable]
    public class MetaDefinitions
    {
        public List<ClassDefinition> classes = new List<ClassDefinition>();
        public List<ItemDefinition> items = new List<ItemDefinition>();
        public List<QuestDefinition> quests = new List<QuestDefinition>();
        public List<NarrativeBeat> narrative = new List<NarrativeBeat>();
        public List<StageDefinition> stages = new List<StageDefinition>();
        /// <summary>Ids of story beats and stages along the road.</summary>
        public List<string> mapOrder = new List<string>();
        public List<CosmeticDefinition> cosmetics = new List<CosmeticDefinition>();
        public List<RankRewardDefinition> rankRewards = new List<RankRewardDefinition>();
        /// <summary>With fewer players a rank is no achievement.</summary>
        public int rankRewardMinPlayers = 3;

        public int combatUnlockLevel = 3;
        /// <summary>Replayed fights that pay each day, so levels come from moving, not from grinding.</summary>
        public int dailyRewardedFights = 3;
        public int maxLevel = 100;
        public int skillSlots = 4;
        public int statPointsPerLevel = 3;
        public int streakDailySteps = 3000;
        /// <summary>One season = the 4-week study period.</summary>
        public int seasonLengthDays = 28;

        public ClassDefinition Class(string id) => classes.Find(c => c.id == id);
        public ItemDefinition Item(string id) => items.Find(i => i.id == id);
        public QuestDefinition Quest(string id) => quests.Find(q => q.id == id);
        public StageDefinition Stage(string id) => stages.Find(s => s.id == id);
        public CosmeticDefinition Cosmetic(string id) => cosmetics.Find(c => c.id == id);
    }

    // ---------------- Save data ----------------

    /// <summary>One calendar day of activity. Holds totals only: raw GPS positions are never stored.</summary>
    [Serializable]
    public class DayRecord
    {
        public int day;
        public int steps;
        public double distanceMeters;
        public double activeSeconds;
        /// <summary>Estimate for motivation only, not a medical measurement.</summary>
        public double calories;
        public int battlesWon;
        /// <summary>Fights that paid EXP and coins. A stage's first clear does not count.</summary>
        public int rewardedFights;
        public int questsClaimed;
    }

    [Serializable]
    public class QuestClaim
    {
        public string questId;
        /// <summary>Day, week or season number the claim belongs to.</summary>
        public int periodKey;
    }

    [Serializable]
    public class ItemStack
    {
        public string itemId;
        public int count;
    }

    [Serializable]
    public class PlayerProfile
    {
        public int version = 1;
        /// <summary>Random id of this save. Not tied to a name, phone or email.</summary>
        public string playerId = "";
        public string characterName = "";
        public string classId = "";

        public int level = 1;
        public int exp;
        public int coins;
        public int statPoints;
        public int bonusStamina;
        public int bonusPower;
        /// <summary>Points the player assigned, indexed by StatType.</summary>
        public int[] assignedStats = new int[4];

        public List<string> equippedSkills = new List<string>();
        public List<ItemStack> inventory = new List<ItemStack>();
        /// <summary>At most one item per EquipSlot.</summary>
        public List<string> equippedItems = new List<string>();

        public BodyData body = new BodyData();
        /// <summary>First launch on a phone with step history (local DateTime ticks).</summary>
        public long trackingSinceTicks;
        public ActiveRun activeRun = new ActiveRun();

        public int seasonStartDay;
        public List<DayRecord> days = new List<DayRecord>();
        /// <summary>Finished runs, oldest first.</summary>
        public List<RunRecord> runs = new List<RunRecord>();
        public List<QuestClaim> claims = new List<QuestClaim>();
        public int streakCount;
        public int streakLastDay = -1;
        public int streakBest;

        public List<string> unlockedBeats = new List<string>();
        public List<string> defeatedBosses = new List<string>();
        public List<string> clearedStages = new List<string>();
        /// <summary>The fight training was finished or skipped.</summary>
        public bool trainingDone;
        public string titleId = "";
        public string bannerId = "";
        public List<QuestClaim> rankClaims = new List<QuestClaim>();
        /// <summary>The account this save sends scores for. Another account cannot take them over.</summary>
        public string accountId = "";

        public bool HasCharacter => !string.IsNullOrEmpty(classId);
    }
}
