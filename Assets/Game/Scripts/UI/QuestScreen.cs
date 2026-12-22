using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Daily, weekly and season quests with their rewards. Any daily quest that counts claimed quests is drawn as the
    /// bonus chest. Content comes from MetaDefinitions, so new quests need no UI work.
    /// </summary>
    public class QuestScreen : MonoBehaviour
    {
        private const float HeaderHeight = 560f, CardGap = 24f;

        private class Card
        {
            public string questId;
            public bool chest;
            public Color accent;
            public RectTransform panel, claim, state;
            public PixelText stateLabel;
            public Text title, progress, percent;
            public PixelBar bar;
        }

        private MetaUIManager host;
        private RectTransform header, viewport, content, list;
        private Text coins, resets;
        private PixelTabs tabs;
        private readonly List<Card> cards = new List<Card>();
        private float listHeight, topInset, bottomInset;

        public QuestPeriod Period { get; private set; }
        private GameProgress Progress => host.Progress;

        public void Build(MetaUIManager owner)
        {
            host = owner;

            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("quests") ?? PixelUI.Art("camp"));
            art.color = new Color(0.5f, 0.45f, 0.42f);
            PixelUI.FadeToPage(transform, 240, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);

            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            coins = host.BuildWallet(header);
            PixelText.Create("Title", header, 0, 170, 1080, 110, "QUESTS", 13, PixelUI.Ink);
            PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "Complete quests. Earn rewards. Get stronger.", 32, PixelUI.Muted, TextAnchor.MiddleCenter, true);

            tabs = new PixelTabs(header, 370, new[] { "Daily", "Weekly", "Season" }, i => { host.PlayMove(); Open((QuestPeriod)i); });
            resets = PixelUI.Label("Resets", header, 40, 494, 1000, 46, "", 28, PixelUI.Muted, TextAnchor.MiddleRight);
        }

        /// <summary>Switches tab and rebuilds the list from the top.</summary>
        public void Open(QuestPeriod period)
        {
            Period = period;
            tabs.Select((int)period);

            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            cards.Clear();
            float y = 0f;
            var quests = Progress.Quests.List(period, Progress.Today);
            foreach (var s in quests) if (IsChest(s.quest)) y = BuildChest(s.quest, y);
            foreach (var s in quests) if (!IsChest(s.quest)) y = BuildCard(s.quest, y);
            listHeight = y;
            Layout();
            content.anchoredPosition = Vector2.zero;
            Refresh();
        }

        private static bool IsChest(QuestDefinition q) => q.metric == ActivityMetric.QuestsClaimed;

        // =====================================================================
        // Cards
        // =====================================================================

        private float BuildChest(QuestDefinition q, float y)
        {
            const float height = 230;
            var card = new Card { questId = q.id, chest = true, accent = PixelUI.Gold };
            card.panel = PixelUI.Panel("Quest_" + q.id, list, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.PanelBorder);
            BuildBadge(card.panel, "chest", 32, 40, 150);
            PixelText.Create("Title", card.panel, 212, 34, 460, 44, "BONUS CHEST", 5, PixelUI.Gold, 0f);
            card.title = PixelUI.Label("Text", card.panel, 212, 82, 560, 46, "", 31, PixelUI.Ink);
            card.bar = PixelBar.Create("Bar", card.panel, 212, 138, 560, 20, PixelUI.Gold);
            PixelUI.Label("Reward", card.panel, 212, 168, 560, 44, "Reward: " + MetaUIManager.Describe(q.rewards, Progress.Definitions), 28, PixelUI.Muted);
            card.progress = PixelUI.Label("Count", card.panel, 790, 60, 206, 110, "", 60, PixelUI.Gold, TextAnchor.MiddleRight);
            BuildClaim(card, 784, 74);
            cards.Add(card);
            return y + height + CardGap;
        }

        private float BuildCard(QuestDefinition q, float y)
        {
            const float height = 410;
            var card = new Card { questId = q.id, accent = MetricColor(q.metric) };
            card.panel = PixelUI.Panel("Quest_" + q.id, list, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.PanelBorder);
            BuildBadge(card.panel, MetricIcon(q.metric), 32, 36, 140);
            card.title = PixelUI.Label("Title", card.panel, 204, 30, 560, 60, q.title, 38, PixelUI.Ink);
            FitOneLine(card.title);
            card.progress = PixelUI.Label("Progress", card.panel, 204, 92, 560, 46, "", 32, PixelUI.Green);
            card.bar = PixelBar.Create("Bar", card.panel, 204, 152, 792, 24, card.accent);
            card.percent = PixelUI.Label("Percent", card.panel, 796, 180, 200, 42, "", 28, PixelUI.Muted, TextAnchor.MiddleRight);
            BuildClaim(card, 784, 32);

            UIFactory.Image("Divider", PixelUI.Box("Divider", card.panel, 32, 232, 968, 4), PixelUI.PanelBorder);
            PixelText.Create("RewardLabel", card.panel, 40, 292, 160, 44, "REWARD", 3.5f, PixelUI.Muted, 0f);
            float weights = 0f, x = 204f;
            foreach (var r in q.rewards) weights += Weight(r);
            foreach (var r in q.rewards)
            {
                float width = (792f - 20f * (q.rewards.Count - 1)) * Weight(r) / weights;
                BuildReward(card.panel, r, x, 260, width);
                x += width + 20f;
            }
            cards.Add(card);
            return y + height + CardGap;
        }

        /// <summary>Items show rarity, slot, name and CP, so they get a wider box.</summary>
        private static float Weight(Reward r) => r.kind == RewardKind.Item ? 1.6f : 1f;

        /// <summary>One line that shrinks instead of wrapping.</summary>
        internal static void FitOneLine(Text text)
        {
            text.resizeTextMaxSize = text.fontSize;
            text.resizeTextMinSize = 18;
            text.resizeTextForBestFit = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Truncate;
        }

        private static void BuildBadge(RectTransform panel, string icon, float x, float y, float size)
        {
            var badge = PixelUI.Panel("Badge", panel, x, y, size, size, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelUI.Icon(icon, badge, size * 0.19f, size * 0.19f, size * 0.62f);
        }

        /// <summary>CLAIM button, and the ACTIVE / CLAIMED tag shown in its place.</summary>
        private void BuildClaim(Card card, float x, float y)
        {
            string id = card.questId;
            card.claim = PixelUI.Panel("Claim_" + id, card.panel, x, y, 216, 84, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", card.claim, 0, 0, 216, 84, "CLAIM", 5, PixelUI.Gold);
            PixelUI.Button(card.claim, () => host.ClaimQuest(id));
            card.state = PixelUI.Panel("State", card.panel, x, y, 216, 84, PixelUI.CardFill, PixelUI.PanelBorder);
            card.stateLabel = PixelText.Create("Label", card.state, 0, 0, 216, 84, "ACTIVE", 4, PixelUI.Muted);
        }

        private void BuildReward(RectTransform panel, Reward reward, float x, float y, float width)
        {
            var item = reward.kind == RewardKind.Item ? Progress.Definitions.Item(reward.itemId) : null;
            Color tint = item != null ? RarityColor(item.rarity) : PixelUI.PanelBorder;
            var box = PixelUI.Panel("Reward", panel, x, y, width, 116, PixelUI.CardFill, tint);
            PixelUI.Icon(RewardIcon(reward, item), box, 22, 24, 68);
            if (item == null)
            {
                PixelUI.Label("Text", box, 108, 0, width - 120, 116, MetaUIManager.Describe(new[] { reward }, Progress.Definitions), 32, PixelUI.Ink);
                return;
            }
            float textWidth = width - 200;
            FitOneLine(PixelUI.Label("Rarity", box, 108, 14, textWidth, 40, item.rarity + (item.slot == EquipSlot.None ? "" : " - " + SlotName(item.slot)), 26, tint));
            FitOneLine(PixelUI.Label("Text", box, 108, 52, textWidth, 48, item.displayName + (reward.amount > 1 ? "  x" + reward.amount : ""), 32, PixelUI.Ink));
            if (item.power > 0) PixelUI.Label("Power", box, width - 100, 0, 80, 116, item.power + "\n<size=24><color=#ACA392>CP</color></size>", 36, PixelUI.Ink, TextAnchor.MiddleRight);
        }

        private static string MetricIcon(ActivityMetric m)
        {
            switch (m)
            {
                case ActivityMetric.ActiveMinutes: return "clock";
                case ActivityMetric.Calories: return "food";
                case ActivityMetric.BattlesWon: return "swords";
                default: return "boot";
            }
        }

        private static Color MetricColor(ActivityMetric m)
        {
            switch (m)
            {
                case ActivityMetric.ActiveMinutes: return PixelUI.Blue;
                case ActivityMetric.Calories: return PixelUI.Orange;
                case ActivityMetric.BattlesWon: return PixelUI.Red;
                default: return PixelUI.Green;
            }
        }

        private static string RewardIcon(Reward r, ItemDefinition item)
        {
            switch (r.kind)
            {
                case RewardKind.Coins: return "coin";
                case RewardKind.Exp: return "star";
                case RewardKind.MaxStamina: return "bolt";
                case RewardKind.Power: return "swords";
            }
            return SlotIcon(item != null ? item.slot : EquipSlot.None);
        }

        internal static string SlotIcon(EquipSlot slot)
        {
            switch (slot)
            {
                case EquipSlot.MainHand: return "swords";
                case EquipSlot.Boots: return "boot";
                case EquipSlot.Armor: return "helmet";
                default: return "bag";
            }
        }

        internal static string SlotName(EquipSlot slot) => slot == EquipSlot.MainHand ? "Main-hand" : slot == EquipSlot.OffHand ? "Off-hand" : slot.ToString();

        internal static Color RarityColor(ItemRarity r)
        {
            switch (r)
            {
                case ItemRarity.Rare: return PixelUI.Blue;
                case ItemRarity.Epic: return new Color32(168, 120, 226, 255);
                case ItemRarity.Legendary: return PixelUI.Orange;
                default: return PixelUI.Muted;
            }
        }

        // =====================================================================
        // Data
        // =====================================================================

        public void Refresh()
        {
            int today = Progress.Today;
            coins.text = Progress.Profile.coins.ToString("N0");
            resets.text = ResetText(today);
            for (int i = 0; i < 3; i++) tabs.SetDot(i, host.HasClaimable((QuestPeriod)i));

            foreach (var card in cards)
            {
                var s = Progress.Quests.Status(Progress.Definitions.Quest(card.questId), today);
                int shown = Mathf.Min(s.progress, s.quest.target);
                card.bar.Set(s.Fraction);
                card.claim.gameObject.SetActive(s.CanClaim);
                card.state.gameObject.SetActive(!s.CanClaim && (!card.chest || s.claimed));
                card.stateLabel.SetText(s.claimed ? "CLAIMED" : "ACTIVE");
                card.stateLabel.SetColor(s.claimed ? PixelUI.Green : PixelUI.Muted);
                PixelUI.Recolor(card.panel, PixelUI.PanelFill, s.CanClaim ? PixelUI.Gold : PixelUI.PanelBorder);
                if (card.chest)
                {
                    int left = s.quest.target - shown;
                    card.title.text = s.claimed ? "Opened. A new one arrives tomorrow." : left == 0 ? "Ready to open!" : "Claim " + left + (left == 1 ? " more quest" : " more quests") + " to unlock";
                    card.progress.text = s.CanClaim || s.claimed ? "" : shown + "<size=38><color=#ACA392> / " + s.quest.target + "</color></size>";
                    continue;
                }
                card.title.color = s.claimed ? PixelUI.Muted : PixelUI.Ink;
                card.progress.text = shown.ToString("N0") + " / " + s.quest.target.ToString("N0");
                card.percent.text = s.complete ? "" : Mathf.FloorToInt(s.Fraction * 100f) + "%";
            }
        }

        private string ResetText(int today)
        {
            if (Period == QuestPeriod.Daily) return "Resets at midnight";
            int end = Period == QuestPeriod.Weekly ? GameCalendar.WeekStart(today) + 7
                : GameCalendar.SeasonStart(today, Progress.Profile.seasonStartDay, Progress.Definitions.seasonLengthDays) + Progress.Definitions.seasonLengthDays;
            int days = end - today;
            return days <= 1 ? "Last day" : days + " days left";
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
