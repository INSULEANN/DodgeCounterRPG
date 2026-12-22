using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Category -> item -> details -> buy, or equip when owned. Too few coins: a way to the quests.
    /// Sells every item with a price in MetaDefinitions, so new goods need no UI work.
    /// </summary>
    public class ShopScreen : MonoBehaviour
    {
        private const float HeaderHeight = 520f, CardHeight = 190f, Gap = 24f;

        private static readonly EquipSlot[] Categories = { EquipSlot.MainHand, EquipSlot.OffHand, EquipSlot.Armor, EquipSlot.Boots };

        private MetaUIManager host;
        private RectTransform header, viewport, content, list, dialog, dialogPanel, details;
        private Text coins;
        private PixelTabs tabs;
        private float listHeight, topInset, bottomInset;
        private string openItem;

        public EquipSlot Category { get; private set; } = EquipSlot.MainHand;
        public bool DetailsOpen => dialog.gameObject.activeSelf;
        private GameProgress Progress => host.Progress;
        private CharacterSystem Character => host.Progress.Character;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("shop") ?? PixelUI.Art("camp"));
            art.color = new Color(0.5f, 0.45f, 0.42f);
            PixelUI.FadeToPage(transform, 240, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);

            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            coins = host.BuildWallet(header);
            PixelText.Create("Title", header, 0, 170, 1080, 110, "SHOP", 13, PixelUI.Ink);
            PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "Spend the coins you walked for.", 32, PixelUI.Muted, TextAnchor.MiddleCenter, true);
            tabs = new PixelTabs(header, 370, new[] { "Weapon", "Shield", "Armor", "Boots" }, i => { host.PlayMove(); Open(Categories[i]); });

            dialog = PixelUI.Dialog("Details", transform, 900, out dialogPanel);
        }

        public void Open(EquipSlot category)
        {
            Category = category;
            tabs.Select(System.Array.IndexOf(Categories, category));
            CloseDetails();
            Rebuild();
            content.anchoredPosition = Vector2.zero;
        }

        public void Refresh() => coins.text = Progress.Profile.coins.ToString("N0");

        /// <summary>Redraws the goods and the open details after a purchase or a change of equipment.</summary>
        public void Rebuild()
        {
            Discard(list);
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            float y = 0f;
            foreach (var item in Progress.Definitions.items)
                if (item.price > 0 && item.slot == Category) y = BuildCard(item, y);
            if (y <= 0f) PixelUI.Label("Empty", list, 60, 60, 960, 100, "Nothing for sale here yet.", 34, PixelUI.Muted, TextAnchor.MiddleCenter);
            listHeight = y;
            Layout();
            if (DetailsOpen) BuildDetails();
            Refresh();
        }

        private static void Discard(RectTransform old)
        {
            if (old == null) return;
            old.gameObject.SetActive(false); // Destroy waits until the end of the frame
            Destroy(old.gameObject);
        }

        private float BuildCard(ItemDefinition item, float y)
        {
            string id = item.id;
            Color tint = QuestScreen.RarityColor(item.rarity);
            bool owned = Character.ItemCount(id) > 0;
            var card = PixelUI.Panel("Shop_" + id, list, 24, y, 1032, CardHeight, PixelUI.PanelFill, owned ? PixelUI.PanelBorder : tint);
            var badge = PixelUI.Panel("Badge", card, 28, 28, 134, 134, PixelUI.CardFill, tint);
            PixelUI.Icon(QuestScreen.SlotIcon(item.slot), badge, 25, 25, 84);
            PixelUI.Label("Rarity", card, 194, 24, 500, 40, item.rarity.ToString(), 27, tint);
            QuestScreen.FitOneLine(PixelUI.Label("Name", card, 194, 62, 500, 56, item.displayName, 40, PixelUI.Ink));
            QuestScreen.FitOneLine(PixelUI.Label("Power", card, 194, 120, 500, 42, GearEffects.Describe(item) + "   +" + item.power + " Combat Power", 28, PixelUI.Muted));
            if (owned)
            {
                var tag = PixelUI.Panel("Owned", card, 740, 53, 256, 84, PixelUI.CardFill, PixelUI.PanelBorder);
                PixelText.Create("Label", tag, 0, 0, 256, 84, Character.IsEquipped(id) ? "EQUIPPED" : "OWNED", 4, PixelUI.Green);
            }
            else Price(card, 740, 53, 256, item.price);
            PixelUI.Button(card, () => { host.PlayMove(); ShowDetails(id); });
            return y + CardHeight + Gap;
        }

        private void Price(RectTransform parent, float x, float y, float width, int price)
        {
            bool enough = Progress.Profile.coins >= price;
            var tag = PixelUI.Panel("Price", parent, x, y, width, 84, PixelUI.CardFill, enough ? PixelUI.Gold : PixelUI.PanelBorder);
            PixelUI.Icon("coin", tag, 24, 17, 50);
            PixelUI.Label("Text", tag, 84, 0, width - 100, 84, price.ToString("N0"), 38, enough ? PixelUI.Ink : PixelUI.Red);
        }

        // =====================================================================
        // Details
        // =====================================================================

        public void ShowDetails(string itemId)
        {
            openItem = itemId;
            dialog.gameObject.SetActive(true);
            BuildDetails();
        }

        public void CloseDetails()
        {
            openItem = null;
            dialog.gameObject.SetActive(false);
        }

        private void BuildDetails()
        {
            Discard(details);
            details = PixelUI.Box("Content", dialogPanel, 0, 0, 960, 900);
            var item = Progress.Definitions.Item(openItem);
            string id = item.id;
            Color tint = QuestScreen.RarityColor(item.rarity);
            var badge = PixelUI.Panel("Badge", details, 370, 50, 220, 220, PixelUI.CardFill, tint);
            PixelUI.Icon(QuestScreen.SlotIcon(item.slot), badge, 40, 40, 140);
            PixelUI.Label("Rarity", details, 60, 290, 840, 44, item.rarity + " - " + QuestScreen.SlotName(item.slot), 30, tint, TextAnchor.MiddleCenter);
            PixelUI.Label("Name", details, 60, 334, 840, 70, item.displayName, 50, PixelUI.Ink, TextAnchor.MiddleCenter);
            PixelUI.Label("Compare", details, 60, 408, 840, 90, Compare(item), 32, PixelUI.Muted, TextAnchor.MiddleCenter);

            bool owned = Character.ItemCount(id) > 0;
            if (Character.IsEquipped(id))
                PixelUI.Label("State", details, 60, 530, 840, 150, "Equipped", 40, PixelUI.Green, TextAnchor.MiddleCenter);
            else if (owned)
                Action("EquipBought", "EQUIP", 540, () => host.ToggleItem(id));
            else if (Progress.Profile.coins >= item.price)
            {
                var buy = Action("BuyItem", "BUY", 540, () => host.BuyItem(id));
                PixelUI.Icon("coin", buy, 470, 45, 60);
                PixelUI.Label("Price", buy, 544, 0, 230, 150, item.price.ToString("N0"), 48, PixelUI.Ink);
            }
            else
            {
                PixelUI.Label("Short", details, 60, 490, 840, 50, (item.price - Progress.Profile.coins).ToString("N0") + " more coins needed", 32, PixelUI.Red, TextAnchor.MiddleCenter);
                Action("EarnCoins", "EARN COINS", 550, () => { host.PlayMove(); host.ShowQuests(); });
            }
            var close = PixelUI.Panel("CloseDetails", details, 80, 720, 800, 130, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", close, 0, 0, 800, 130, "CLOSE", 6, PixelUI.Muted);
            PixelUI.Button(close, () => { host.PlayMove(); CloseDetails(); });
        }

        private RectTransform Action(string name, string label, float y, System.Action clicked)
        {
            var b = PixelUI.Panel(name, details, 80, y, 800, 150, PixelUI.GoldFill, PixelUI.Gold);
            bool priced = name == "BuyItem";
            PixelText.Create("Label", b, priced ? 180 : 0, 0, priced ? 260 : 800, 150, label, 9, PixelUI.Gold);
            PixelUI.Button(b, clicked);
            return b;
        }

        private string Compare(ItemDefinition item)
        {
            var worn = Character.EquippedIn(item.slot);
            string gain = GearEffects.Describe(item) + "   +" + item.power + " Combat Power";
            if (worn == null || worn.id == item.id) return gain;
            int change = item.power - worn.power;
            return gain + "\n" + (change >= 0 ? "+" : "") + change + " compared with " + worn.displayName;
        }

        public void SetInsets(float top, float bottom)
        {
            topInset = top;
            bottomInset = bottom;
            PixelUI.SetTop(header, top);
            Layout();
        }

        private void Layout()
        {
            viewport.offsetMax = new Vector2(0, -(topInset + HeaderHeight));
            content.sizeDelta = new Vector2(0, listHeight + NavBar.Height + bottomInset);
        }
    }
}
