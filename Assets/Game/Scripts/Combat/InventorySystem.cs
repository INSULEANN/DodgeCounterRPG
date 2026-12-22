using System;
using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Combat
{
    public class InventorySystem
    {
        private readonly List<ItemData> order = new List<ItemData>();
        private readonly Dictionary<ItemData, int> counts = new Dictionary<ItemData, int>();

        public event Action Changed;
        public IReadOnlyList<ItemData> Items => order;

        public InventorySystem(IEnumerable<ItemData> items)
        {
            foreach (var item in items)
            {
                if (item == null || counts.ContainsKey(item)) continue;
                order.Add(item);
                counts[item] = item.startingCount;
            }
        }

        public int Count(ItemData item) => item != null && counts.TryGetValue(item, out int c) ? c : 0;

        public bool CanUse(ItemData item, HealthSystem hp, ResourcePool energy, StatusSet statuses = null)
        {
            if (Count(item) <= 0) return false;
            switch (item.kind)
            {
                case ItemKind.Heal: return !hp.IsFull;
                case ItemKind.Energy: return !energy.IsFull;
                case ItemKind.Cleanse: return !hp.IsFull || (statuses != null && statuses.Count > 0);
            }
            return true;
        }

        /// <summary>Consumes the item and applies it. Returns the amount restored (0 if unusable).</summary>
        public int Use(ItemData item, HealthSystem hp, ResourcePool energy, StatusSet statuses = null)
        {
            if (!CanUse(item, hp, energy, statuses)) return 0;
            counts[item]--;
            if (item.kind == ItemKind.Cleanse) statuses?.Clear();
            int restored = item.kind == ItemKind.Energy ? energy.Add(item.amount) : hp.Heal(Mathf.RoundToInt(hp.Max * item.amount / 100f));
            Changed?.Invoke();
            return restored;
        }

        public void Refill()
        {
            foreach (var item in order) counts[item] = item.startingCount;
            Changed?.Invoke();
        }
    }
}
