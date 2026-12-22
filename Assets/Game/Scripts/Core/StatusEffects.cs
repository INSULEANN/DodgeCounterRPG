// Pure C# (no UnityEngine), C# 5 compatible.
using System;
using System.Collections.Generic;

namespace DodgeCounter.Core
{
    /// <summary>Lasting effects. Numeric values are serialized in assets: only append.</summary>
    public enum StatusKind
    {
        None = 0,
        Poison = 1,     // damage over time on the player (never lethal)
        Daze = 2,       // the player's dodge windows shrink
        Bleed = 3,      // damage over time on the enemy
        Weaken = 4      // the enemy's attacks deal less damage
    }

    /// <summary>
    /// Active status effects on one fighter. Applying a status that is already active refreshes it
    /// (longest duration, strongest power) instead of stacking.
    ///
    /// Turn rules: damage over time ticks through TickDamage, durations drop by one in EndTurn. The combat manager
    /// decides when each fighter's "turn" is, so the rules stay testable without Unity.
    /// </summary>
    public sealed class StatusSet
    {
        private sealed class Entry
        {
            public StatusKind Kind;
            public int Turns;
            public int Power;
        }

        private readonly List<Entry> entries = new List<Entry>();

        public event Action Changed;

        public int Count { get { return entries.Count; } }

        public void Apply(StatusKind kind, int turns, int power)
        {
            if (kind == StatusKind.None || turns <= 0) return;
            Entry e = Find(kind);
            if (e == null)
            {
                e = new Entry();
                e.Kind = kind;
                entries.Add(e);
            }
            e.Turns = Math.Max(e.Turns, turns);
            e.Power = Math.Max(e.Power, power);
            RaiseChanged();
        }

        public bool Has(StatusKind kind) { return Find(kind) != null; }

        public int TurnsLeft(StatusKind kind)
        {
            Entry e = Find(kind);
            return e == null ? 0 : e.Turns;
        }

        /// <summary>Damage this status deals per tick (0 when inactive).</summary>
        public int TickDamage(StatusKind kind)
        {
            Entry e = Find(kind);
            return e == null ? 0 : e.Power;
        }

        /// <summary>Multiplier from a percentage status: power 30 = 0.7. Returns 1 when inactive.</summary>
        public double ReductionMultiplier(StatusKind kind)
        {
            Entry e = Find(kind);
            if (e == null) return 1.0;
            return 1.0 - Math.Min(90, Math.Max(0, e.Power)) / 100.0;
        }

        /// <summary>Counts every duration down by one and removes expired effects.</summary>
        public void EndTurn()
        {
            if (entries.Count == 0) return;
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                entries[i].Turns--;
                if (entries[i].Turns <= 0) entries.RemoveAt(i);
            }
            RaiseChanged();
        }

        /// <summary>Counts one status down by one (used when effects expire at different moments).</summary>
        public void EndTurn(StatusKind kind)
        {
            Entry e = Find(kind);
            if (e == null) return;
            e.Turns--;
            if (e.Turns <= 0) entries.Remove(e);
            RaiseChanged();
        }

        public void Clear()
        {
            if (entries.Count == 0) return;
            entries.Clear();
            RaiseChanged();
        }

        public IEnumerable<StatusKind> Active
        {
            get { foreach (Entry e in entries) yield return e.Kind; }
        }

        private Entry Find(StatusKind kind)
        {
            foreach (Entry e in entries) if (e.Kind == kind) return e;
            return null;
        }

        private void RaiseChanged()
        {
            if (Changed != null) Changed();
        }
    }
}
