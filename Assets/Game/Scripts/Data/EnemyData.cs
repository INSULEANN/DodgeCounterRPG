using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Data
{
    public enum EnemyTier { Normal, Elite, Boss }

    /// <summary>A stage of the fight that starts when HP drops to a threshold (boss phases, elite enrage).</summary>
    [System.Serializable]
    public class EnemyPhase
    {
        public string phaseName = "ENRAGED";
        [Tooltip("Starts when enemy HP is at or below this fraction. List phases from high to low.")]
        [Range(0.05f, 0.95f)] public float hpThreshold = 0.5f;
        [Tooltip("Attack speed multiplier. Wind-ups never drop below AttackData.MinTelegraph.")]
        [Range(0.8f, 1.5f)] public float speedMultiplier = 1.08f;
        [Range(0.5f, 2f)] public float damageMultiplier = 1.1f;
        [Tooltip("Always the first combo after the transition.")]
        public ComboData openingCombo;
        public Color auraColor = new Color(1f, 0.3f, 0.15f);
    }

    [CreateAssetMenu(menuName = "DodgeCounter/Enemy Data", fileName = "Enemy_New")]
    public class EnemyData : ScriptableObject
    {
        public string enemyName = "Hollow Brawler";
        public EnemyTier tier = EnemyTier.Normal;
        [TextArea] public string description;

        [Header("Stats")]
        [Min(1)] public int maxHp = 120;
        [Tooltip("Stagger needed to Break the enemy. A broken enemy loses its next turn.")]
        [Min(1)] public int maxStagger = 80;
        [Min(0f)] public float damageMultiplier = 1f;

        [Header("Combos")]
        public List<ComboData> combos = new List<ComboData>();
        [Tooltip("Attacks used to extend combos on harder difficulties.")]
        public List<AttackData> extensionPool = new List<AttackData>();
        [Tooltip("Combo length limits. Normal 2-4, Elite 3-5, Boss 4-7 by default.")]
        [Min(1)] public int minComboLength = 2;
        [Min(1)] public int maxComboLength = 4;

        [Header("Phases (optional, high HP to low HP)")]
        public List<EnemyPhase> phases = new List<EnemyPhase>();

        /// <summary>Number of phases started at this HP fraction (0 = opening phase).</summary>
        public int PhaseCountAt(float hpFraction)
        {
            int n = 0;
            foreach (var p in phases) if (p != null && hpFraction <= p.hpThreshold + 0.0001f) n++;
            return n;
        }

        [Header("Look (placeholder puppet)")]
        public Color skinColor = new Color(0.86f, 0.72f, 0.6f);
        public Color hairColor = new Color(0.12f, 0.1f, 0.1f);
        public Color coatColor = new Color(0.12f, 0.16f, 0.32f);
        public Color pantsColor = new Color(0.22f, 0.3f, 0.16f);
        public Color capeColor = new Color(0.45f, 0.08f, 0.08f);
        public Color accentColor = new Color(0.08f, 0.08f, 0.1f);
        [Range(0.7f, 1.4f)] public float bodyScale = 1f;
        [Tooltip("Optional sprite replacing the placeholder portrait in UI.")]
        public Sprite portrait;
    }
}
