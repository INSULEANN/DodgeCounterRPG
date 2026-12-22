using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.Data
{
    [CreateAssetMenu(menuName = "DodgeCounter/Combo Data", fileName = "Combo_New")]
    public class ComboData : ScriptableObject
    {
        public string comboName = "Basic Combo";
        [Tooltip("Attacks in order. Each one is telegraphed, timed and evaluated separately.")]
        public List<AttackData> attacks = new List<AttackData>();
        [Min(0f)] public float weight = 1f;
        [Tooltip("Only used when enemy HP fraction is at or below this value (1 = always available).")]
        [Range(0f, 1f)] public float availableBelowHp = 1f;
        [Tooltip("Only used on these difficulties or harder (0 = Easy, 1 = Normal, 2 = Hard).")]
        [Range(0, 2)] public int minDifficultyIndex = 0;
    }
}
