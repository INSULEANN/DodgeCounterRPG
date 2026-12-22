using System;
using System.Collections.Generic;

namespace DodgeCounter.Meta
{
    /// <summary>Class choice, levels, stat points, skill slots, items and equipment.</summary>
    public sealed class CharacterSystem
    {
        private readonly PlayerProfile profile;
        private readonly MetaDefinitions defs;

        public event Action<int> LeveledUp;

        public CharacterSystem(PlayerProfile profile, MetaDefinitions defs)
        {
            this.profile = profile;
            this.defs = defs;
        }

        public ClassDefinition Class => defs.Class(profile.classId);

        /// <summary>Creates the character once. Returns false for an unknown class, empty name or existing character.</summary>
        public bool Create(string name, string classId)
        {
            if (profile.HasCharacter || string.IsNullOrWhiteSpace(name) || defs.Class(classId) == null) return false;
            profile.characterName = name.Trim();
            profile.classId = classId;
            foreach (var s in UnlockedSkills())
                if (profile.equippedSkills.Count < defs.skillSlots) profile.equippedSkills.Add(s);
            return true;
        }

        // ---------------- Level ----------------

        /// <summary>EXP needed to go from this level to the next.</summary>
        public static int ExpToNext(int level) => 100 + (level - 1) * 50;

        public void AddExp(int amount)
        {
            if (amount <= 0 || profile.level >= defs.maxLevel) return;
            profile.exp += amount;
            while (profile.level < defs.maxLevel && profile.exp >= ExpToNext(profile.level))
            {
                profile.exp -= ExpToNext(profile.level);
                profile.level++;
                profile.statPoints += defs.statPointsPerLevel;
                LeveledUp?.Invoke(profile.level);
            }
            if (profile.level >= defs.maxLevel) profile.exp = 0;
        }

        public bool CombatUnlocked => profile.HasCharacter && profile.level >= defs.combatUnlockLevel;

        // ---------------- Stats ----------------

        public int Stat(StatType stat)
        {
            var c = Class;
            return (c != null ? c.baseStats[(int)stat] : 0) + profile.assignedStats[(int)stat];
        }

        public bool AssignStat(StatType stat)
        {
            if (profile.statPoints <= 0) return false;
            profile.statPoints--;
            profile.assignedStats[(int)stat]++;
            return true;
        }

        public int CombatPower
        {
            get
            {
                int cp = profile.bonusPower + profile.level * 5;
                foreach (StatType s in Enum.GetValues(typeof(StatType))) cp += Stat(s);
                foreach (var id in profile.equippedItems) cp += defs.Item(id)?.power ?? 0;
                return cp;
            }
        }

        // ---------------- Skills ----------------

        public List<string> UnlockedSkills()
        {
            var list = new List<string>();
            if (Class != null)
                foreach (var s in Class.skills) if (profile.level >= s.level) list.Add(s.skillId);
            return list;
        }

        public bool EquipSkill(string skillId)
        {
            if (profile.equippedSkills.Contains(skillId) || profile.equippedSkills.Count >= defs.skillSlots) return false;
            if (!UnlockedSkills().Contains(skillId)) return false;
            profile.equippedSkills.Add(skillId);
            return true;
        }

        public bool UnequipSkill(string skillId) => profile.equippedSkills.Remove(skillId);

        // ---------------- Items ----------------

        public int ItemCount(string itemId) => profile.inventory.Find(s => s.itemId == itemId)?.count ?? 0;

        public void AddItem(string itemId, int count)
        {
            if (defs.Item(itemId) == null || count <= 0) return;
            var stack = profile.inventory.Find(s => s.itemId == itemId);
            if (stack == null) profile.inventory.Add(new ItemStack { itemId = itemId, count = count });
            else stack.count += count;
        }

        /// <summary>Equips an owned item, replacing whatever used the same slot.</summary>
        public bool EquipItem(string itemId)
        {
            var item = defs.Item(itemId);
            if (item == null || item.slot == EquipSlot.None || ItemCount(itemId) <= 0) return false;
            profile.equippedItems.RemoveAll(id => defs.Item(id)?.slot == item.slot);
            profile.equippedItems.Add(itemId);
            return true;
        }

        public bool UnequipItem(string itemId) => profile.equippedItems.Remove(itemId);

        public bool IsEquipped(string itemId) => profile.equippedItems.Contains(itemId);

        /// <summary>The item worn in this slot, or null.</summary>
        public ItemDefinition EquippedIn(EquipSlot slot)
        {
            foreach (var id in profile.equippedItems)
            {
                var item = defs.Item(id);
                if (item != null && item.slot == slot) return item;
            }
            return null;
        }

        /// <summary>Stat points to spend, or an unlocked skill that a free slot could hold.</summary>
        public bool CanImproveBuild => profile.statPoints > 0 ||
            (profile.equippedSkills.Count < defs.skillSlots && UnlockedSkills().Exists(s => !profile.equippedSkills.Contains(s)));

        /// <summary>An owned item fits a slot that is still empty.</summary>
        public bool CanFillGearSlot => profile.inventory.Exists(s =>
        {
            var item = defs.Item(s.itemId);
            return item != null && s.count > 0 && item.slot != EquipSlot.None && EquippedIn(item.slot) == null;
        });

        /// <summary>Equipment can be owned once.</summary>
        public bool Buy(string itemId)
        {
            var item = defs.Item(itemId);
            if (item == null || item.price <= 0 || profile.coins < item.price) return false;
            if (item.slot != EquipSlot.None && ItemCount(itemId) > 0) return false;
            profile.coins -= item.price;
            AddItem(itemId, 1);
            return true;
        }

        public void Grant(IEnumerable<Reward> rewards)
        {
            foreach (var r in rewards)
                switch (r.kind)
                {
                    case RewardKind.Coins: profile.coins += Math.Max(0, r.amount); break;
                    case RewardKind.Exp: AddExp(r.amount); break;
                    case RewardKind.Item: AddItem(r.itemId, r.amount); break;
                    case RewardKind.MaxStamina: profile.bonusStamina += Math.Max(0, r.amount); break;
                    case RewardKind.Power: profile.bonusPower += Math.Max(0, r.amount); break;
                }
        }
    }
}
