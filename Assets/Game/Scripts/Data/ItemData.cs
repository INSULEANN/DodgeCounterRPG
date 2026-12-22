using UnityEngine;

namespace DodgeCounter.Data
{
    public enum ItemKind { Heal, Energy, Cleanse }

    [CreateAssetMenu(menuName = "DodgeCounter/Item Data", fileName = "Item_New")]
    public class ItemData : ScriptableObject
    {
        public string itemName = "Healing Potion";
        [TextArea] public string description;
        public ItemKind kind = ItemKind.Heal;
        [Tooltip("Heal and Cleanse: % of max HP, so potions keep up with levels. Energy: points.")]
        [Min(0)] public int amount = 35;
        [Min(0)] public int startingCount = 2;
        public Color color = new Color(0.85f, 0.2f, 0.25f);
    }
}
