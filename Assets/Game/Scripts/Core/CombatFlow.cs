// Pure C# (no UnityEngine), C# 5 compatible.
using System;
using System.Collections.Generic;

namespace DodgeCounter.Core
{
    public enum CombatPhase
    {
        None,
        Intro,
        EnemyTurnStart,
        EnemyCombo,
        ComboComplete,
        PlayerCommand,
        PlayerAction,
        EnemyDefeated,
        Victory,
        Defeat,
        Training
    }

    /// <summary>The transition rules of the combat loop, kept pure so they can be unit tested.</summary>
    public static class CombatFlow
    {
        public static CombatPhase AfterIntro() { return CombatPhase.EnemyTurnStart; }

        public static CombatPhase AfterEnemyTurnStart() { return CombatPhase.EnemyCombo; }

        /// <summary>Called when an enemy combo finishes or is aborted.</summary>
        public static CombatPhase AfterCombo(bool playerDead)
        {
            return playerDead ? CombatPhase.Defeat : CombatPhase.ComboComplete;
        }

        public static CombatPhase AfterComboComplete() { return CombatPhase.PlayerCommand; }

        public static CombatPhase AfterCommandChosen() { return CombatPhase.PlayerAction; }

        /// <param name="enemyBrokenFreeTurn">True when the enemy was staggered this turn and loses its next turn.</param>
        public static CombatPhase AfterPlayerAction(bool enemyDead, bool playerDead, bool enemyBrokenFreeTurn)
        {
            if (playerDead) return CombatPhase.Defeat;
            if (enemyDead) return CombatPhase.EnemyDefeated;
            if (enemyBrokenFreeTurn) return CombatPhase.PlayerCommand;
            return CombatPhase.EnemyTurnStart;
        }

        public static CombatPhase AfterEnemyDefeated(bool moreEnemies)
        {
            return moreEnemies ? CombatPhase.Intro : CombatPhase.Victory;
        }
    }

    /// <summary>Small generic state machine with enter / tick / exit callbacks.</summary>
    public sealed class StateMachine<TState> where TState : struct
    {
        private sealed class StateDef
        {
            public Action Enter;
            public Action<double> Tick;
            public Action Exit;
        }

        private readonly Dictionary<TState, StateDef> states = new Dictionary<TState, StateDef>();
        private bool changing;
        private bool hasPending;
        private TState pending;

        public TState Current { get; private set; }
        public TState Previous { get; private set; }
        public bool HasState { get; private set; }
        public double TimeInState { get; private set; }

        /// <summary>(from, to)</summary>
        public event Action<TState, TState> Changed;

        public void Define(TState state, Action enter, Action<double> tick, Action exit)
        {
            StateDef def = new StateDef();
            def.Enter = enter;
            def.Tick = tick;
            def.Exit = exit;
            states[state] = def;
        }

        /// <summary>Changes state. Calls made from inside Enter/Exit are queued and applied afterwards.</summary>
        public void ChangeState(TState next)
        {
            if (changing)
            {
                pending = next;
                hasPending = true;
                return;
            }

            changing = true;
            StateDef def;
            if (HasState && states.TryGetValue(Current, out def) && def.Exit != null) def.Exit();
            Previous = Current;
            Current = next;
            HasState = true;
            TimeInState = 0;
            if (states.TryGetValue(Current, out def) && def.Enter != null) def.Enter();
            changing = false;
            if (Changed != null) Changed(Previous, Current);

            if (hasPending)
            {
                hasPending = false;
                ChangeState(pending);
            }
        }

        public void Tick(double deltaTime)
        {
            if (!HasState) return;
            TimeInState += deltaTime;
            StateDef def;
            if (states.TryGetValue(Current, out def) && def.Tick != null) def.Tick(deltaTime);
        }
    }
}
