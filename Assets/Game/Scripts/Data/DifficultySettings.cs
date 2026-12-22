using DodgeCounter.Core;
using UnityEngine;

namespace DodgeCounter.Data
{
    [CreateAssetMenu(menuName = "DodgeCounter/Difficulty Settings", fileName = "Difficulty_New")]
    public class DifficultySettings : ScriptableObject
    {
        public string displayName = "Normal";

        [Header("Dodge windows (milliseconds, +/- around impact)")]
        [Range(20, 300)] public float perfectWindowMs = 120f;
        [Range(60, 600)] public float normalWindowMs = 300f;
        [Tooltip("Presses this long BEFORE the Normal window are held and executed when it opens (graded Normal).")]
        [Range(0, 250)] public float inputBufferMs = 100f;
        [Tooltip("Parry window (+/- ms around impact) for presses TOWARD the fist. Missing it means taking the hit.")]
        [Range(20, 300)] public float parryWindowMs = 90f;

        [Header("Enemy")]
        [Tooltip("Multiplies every wind-up duration. >1 = longer, easier to read.")]
        [Range(0.5f, 2f)] public float telegraphMultiplier = 1f;
        [Tooltip("Global enemy speed. >1 = faster attacks, shorter recoveries.")]
        [Range(0.5f, 2f)] public float attackSpeedMultiplier = 1f;
        [Tooltip("Extra attacks appended to combos (still clamped by enemy min/max combo length).")]
        [Range(-2, 3)] public int comboLengthBonus;
        [Range(0.1f, 3f)] public float enemyDamageMultiplier = 1f;
        [Range(0.5f, 3f)] public float enemyHpMultiplier = 1f;

        [Header("Player")]
        [Min(1)] public int playerMaxHp = 100;

        public DodgeWindows ToWindows()
        {
            return DodgeWindows.FromMilliseconds(perfectWindowMs, normalWindowMs, inputBufferMs, parryWindowMs);
        }

        private void OnValidate()
        {
            if (perfectWindowMs > normalWindowMs) perfectWindowMs = normalWindowMs;
            if (parryWindowMs > normalWindowMs) parryWindowMs = normalWindowMs;
        }
    }
}
