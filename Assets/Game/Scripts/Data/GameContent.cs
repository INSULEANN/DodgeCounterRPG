using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Data
{
    /// <summary>Root data container: everything one run of the game needs.</summary>
    [CreateAssetMenu(menuName = "DodgeCounter/Game Content", fileName = "GameContent")]
    public class GameContent : ScriptableObject
    {
        public const int CurrentVersion = 2;
        [Tooltip("Content version. Older assets get the new default attacks, combos, phases, skills and items added in the editor.")]
        [HideInInspector] public int contentVersion;

        public CombatSettings combatSettings;
        [Tooltip("Index 0 = Easy, 1 = Normal, 2 = Hard.")]
        public List<DifficultySettings> difficulties = new List<DifficultySettings>();
        [Range(0, 2)] public int defaultDifficultyIndex = 1;

        [Header("Encounter progression (fought in order)")]
        public List<EnemyData> encounters = new List<EnemyData>();
        [Tooltip("Fraction of max HP restored between encounters.")]
        [Range(0f, 1f)] public float healBetweenEncounters = 0.5f;

        [Header("Player")]
        public SkillData basicAttack;
        public List<SkillData> skills = new List<SkillData>();
        public List<ItemData> items = new List<ItemData>();

        [Header("Debug")]
        [Tooltip("Every attack available to the debug 'test single attack' mode.")]
        public List<AttackData> allAttacks = new List<AttackData>();
    }
}
