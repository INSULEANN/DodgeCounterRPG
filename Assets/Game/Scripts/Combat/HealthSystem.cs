using System;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>A clamped integer resource with change events. Used for HP, energy and stagger.</summary>
    public class ResourcePool
    {
        public int Max { get; private set; }
        public int Current { get; private set; }
        public float Fraction => Max > 0 ? (float)Current / Max : 0f;
        public bool IsEmpty => Current <= 0;
        public bool IsFull => Current >= Max;

        /// <summary>(current, max, delta)</summary>
        public event Action<int, int, int> Changed;

        public ResourcePool(int max, int current)
        {
            Reset(max, current);
        }

        public void Reset(int max, int current)
        {
            Max = Mathf.Max(1, max);
            Current = Mathf.Clamp(current, 0, Max);
            Changed?.Invoke(Current, Max, 0);
        }

        public int Add(int amount)
        {
            int before = Current;
            Current = Mathf.Clamp(Current + amount, 0, Max);
            int delta = Current - before;
            if (delta != 0) Changed?.Invoke(Current, Max, delta);
            return delta;
        }

        public bool TrySpend(int amount)
        {
            if (amount > Current) return false;
            Add(-amount);
            return true;
        }
    }

    public class HealthSystem : ResourcePool
    {
        public event Action Died;
        public bool IsDead => IsEmpty;
        /// <summary>Debug: ignore all damage.</summary>
        public bool Invulnerable;

        public HealthSystem(int max) : base(max, max) { }

        /// <summary>Returns damage actually dealt.</summary>
        public int TakeDamage(int amount)
        {
            if (IsDead || amount <= 0) return 0;
            if (Invulnerable) return 0;
            int dealt = -Add(-amount);
            if (IsDead) Died?.Invoke();
            return dealt;
        }

        public int Heal(int amount)
        {
            if (IsDead) return 0;
            return Add(amount);
        }
    }

    /// <summary>Stagger meter. When it fills the owner is Broken until ClearBreak().</summary>
    public class StaggerSystem : ResourcePool
    {
        public bool IsBroken { get; private set; }
        public event Action Broke;

        public StaggerSystem(int max) : base(max, 0) { }

        /// <summary>Returns true if this hit caused the break.</summary>
        public bool AddStagger(int amount)
        {
            if (IsBroken || amount <= 0) return false;
            Add(amount);
            if (!IsFull) return false;
            IsBroken = true;
            Broke?.Invoke();
            return true;
        }

        public void ClearBreak()
        {
            IsBroken = false;
            Add(-Max);
        }
    }
}
