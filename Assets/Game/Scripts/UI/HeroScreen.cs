using System;
using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    public enum HeroTab { Build, Gear, Records }

    /// <summary>
    /// The character: stat points and skills, equipment and inventory, activity records. Classes, skills and items come
    /// from the definitions. The list is rebuilt when a tab opens and after each change the player makes.
    /// </summary>
    public class HeroScreen : MonoBehaviour
    {
        private const float HeaderHeight = 640f, Gap = 24f;
        private const int RecentRuns = 10;

        private static readonly EquipSlot[] Slots = { EquipSlot.MainHand, EquipSlot.OffHand, EquipSlot.Armor, EquipSlot.Boots };

        private MetaUIManager host;
        private RectTransform header, viewport, content, list;
        private Text coins, heroName, className;
        private PixelText power;
        private Image hero;
        private PixelTabs tabs;
        private float listHeight, topInset, bottomInset;

        public HeroTab Tab { get; private set; }
        private GameProgress Progress => host.Progress;
        private CharacterSystem Character => host.Progress.Character;

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("hero") ?? PixelUI.Art("camp"));
            art.color = new Color(0.5f, 0.45f, 0.42f);
            PixelUI.FadeToPage(transform, 320, 680);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 680, 1080, 400), PixelUI.Page);

            content = PixelUI.Scroll("Scroll", transform, out viewport);

            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            coins = host.BuildWallet(header);
            hero = PixelUI.Picture("Hero", header, 40, 90, 360, 400, null);
            heroName = PixelUI.Label("Name", header, 430, 170, 620, 76, "", 54, PixelUI.Ink, outline: true);
            heroName.supportRichText = false;
            QuestScreen.FitOneLine(heroName);
            className = PixelUI.Label("Class", header, 430, 250, 620, 54, "", 38, PixelUI.Gold, outline: true);
            PixelUI.Label("PowerLabel", header, 430, 322, 620, 44, "Combat Power", 30, PixelUI.Muted, outline: true);
            power = PixelText.Create("Power", header, 430, 372, 620, 90, "0", 11, PixelUI.Ink, 0f);
            tabs = new PixelTabs(header, 504, new[] { "Build", "Gear", "Records" }, i => { host.PlayMove(); Open((HeroTab)i); });
        }

        public void Open(HeroTab tab)
        {
            Tab = tab;
            tabs.Select((int)tab);
            hero.sprite = PixelUI.Art(Progress.Profile.classId);
            hero.enabled = hero.sprite != null;
            Rebuild();
            content.anchoredPosition = Vector2.zero;
        }

        /// <summary>Redraws the open tab and keeps the scroll position.</summary>
        public void Rebuild()
        {
            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            switch (Tab)
            {
                case HeroTab.Build: listHeight = BuildSkills(BuildStats(0)); break;
                case HeroTab.Gear: listHeight = BuildInventory(BuildSlots(0)); break;
                default: listHeight = BuildRuns(BuildBody(BuildTotals(0))); break;
            }
            Layout();
            Refresh();
        }

        public void Refresh()
        {
            var p = Progress.Profile;
            coins.text = p.coins.ToString("N0");
            heroName.text = p.characterName;
            className.text = "Level " + p.level + " " + (Character.Class != null ? Character.Class.displayName : "");
            power.SetText(Character.CombatPower.ToString());
            tabs.SetDot((int)HeroTab.Build, Character.CanImproveBuild);
            tabs.SetDot((int)HeroTab.Gear, Character.CanFillGearSlot);
        }

        // =====================================================================
        // Build: stats and skills
        // =====================================================================

        private float BuildStats(float y)
        {
            int points = Progress.Profile.statPoints;
            var stats = (StatType[])Enum.GetValues(typeof(StatType));
            float height = 120 + stats.Length * 126;
            var panel = Section("Stats", y, height, points > 0 ? points + (points == 1 ? " point to spend" : " points to spend") : "Level up for more points", points > 0);
            for (int i = 0; i < stats.Length; i++)
            {
                var stat = stats[i];
                var row = PixelUI.Panel("Stat_" + stat, panel, 24, 104 + i * 126, 984, 114, PixelUI.CardFill, PixelUI.PanelBorder);
                PixelUI.Label("Name", row, 32, 12, 520, 50, stat.ToString(), 36, PixelUI.Ink);
                PixelUI.Label("Effect", row, 32, 60, 600, 40, GearEffects.Describe(stat, Character.Stat(stat)), 27, PixelUI.Muted);
                PixelUI.Label("Value", row, 640, 0, 180, 114, Character.Stat(stat).ToString(), 56, PixelUI.Gold, TextAnchor.MiddleRight);
                if (points <= 0) continue;
                var add = PixelUI.Panel("Add_" + stat, row, 860, 12, 100, 90, PixelUI.GoldFill, PixelUI.Gold);
                PixelText.Create("Label", add, 0, 0, 100, 90, "+", 8, PixelUI.Gold);
                PixelUI.Button(add, () => host.AssignStat(stat));
            }
            return y + height + Gap;
        }

        private float BuildSkills(float y)
        {
            var equipped = Progress.Profile.equippedSkills;
            var skills = Character.Class != null ? Character.Class.skills : new List<SkillUnlock>();
            float height = 120 + skills.Count * 162;
            var panel = Section("Skills", y, height, equipped.Count + " / " + Progress.Definitions.skillSlots + " equipped", false);
            for (int i = 0; i < skills.Count; i++)
            {
                var unlock = skills[i];
                string id = unlock.skillId;
                bool locked = Progress.Profile.level < unlock.level, on = equipped.Contains(id);
                var data = host.Skill(id);
                var row = PixelUI.Panel("SkillRow_" + id, panel, 24, 104 + i * 162, 984, 150, PixelUI.CardFill, on ? PixelUI.Gold : PixelUI.PanelBorder);
                PixelUI.Label("Name", row, 32, 12, 660, 48, id + (data == null ? "" : "   <size=26><color=#F3B24A>" + data.energyCost + " energy</color></size>"), 36, locked ? PixelUI.Muted : PixelUI.Ink);
                PixelUI.Label("Text", row, 32, 58, 670, 78, data == null ? "" : data.description, 26, PixelUI.Muted);
                if (locked) Tag(row, 720, 33, "LV " + unlock.level);
                else Toggle(row, "Skill_" + id, 720, 33, on, () => host.ToggleSkill(id));
            }
            return y + height + Gap;
        }

        // =====================================================================
        // Gear
        // =====================================================================

        private float BuildSlots(float y)
        {
            const float height = 474;
            var panel = Section("Equipped", y, height, "", false);
            for (int i = 0; i < Slots.Length; i++)
            {
                var slot = Slots[i];
                var item = Character.EquippedIn(slot);
                var box = PixelUI.Panel("Slot_" + slot, panel, 24 + i % 2 * 498, 104 + i / 2 * 178, 486, 164, PixelUI.CardFill, item != null ? QuestScreen.RarityColor(item.rarity) : PixelUI.PanelBorder);
                var icon = PixelUI.Icon(QuestScreen.SlotIcon(slot), box, 24, 42, 80);
                if (item == null) icon.color = new Color(1f, 1f, 1f, 0.25f);
                PixelUI.Label("Slot", box, 124, 22, 340, 40, QuestScreen.SlotName(slot), 27, PixelUI.Muted);
                QuestScreen.FitOneLine(PixelUI.Label("Item", box, 124, 60, 340, 48, item != null ? item.displayName : "Empty", 34, item != null ? PixelUI.Ink : PixelUI.Muted));
                if (item != null) QuestScreen.FitOneLine(PixelUI.Label("Power", box, 124, 108, 340, 40, "+" + item.power + " CP   " + GearEffects.Describe(item), 28, PixelUI.Gold));
            }
            return y + height + Gap;
        }

        private float BuildInventory(float y)
        {
            var items = new List<ItemDefinition>();
            foreach (var stack in Progress.Profile.inventory)
            {
                var item = Progress.Definitions.Item(stack.itemId);
                if (item != null && stack.count > 0) items.Add(item);
            }
            float height = 120 + Mathf.Max(1, items.Count) * 146;
            var panel = Section("Inventory", y, height, items.Count == 0 ? "" : items.Count + (items.Count == 1 ? " item" : " items"), false);
            if (items.Count == 0)
                PixelUI.Label("Empty", panel, 40, 104, 950, 120, "No items yet. Weekly and season quests reward gear.", 32, PixelUI.Muted, TextAnchor.MiddleCenter);
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                string id = item.id;
                Color tint = QuestScreen.RarityColor(item.rarity);
                int count = Character.ItemCount(id);
                var row = PixelUI.Panel("ItemRow_" + id, panel, 24, 104 + i * 146, 984, 134, PixelUI.CardFill, tint);
                PixelUI.Icon(QuestScreen.SlotIcon(item.slot), row, 28, 29, 76);
                QuestScreen.FitOneLine(PixelUI.Label("Rarity", row, 130, 18, 560, 40, item.rarity + (item.slot == EquipSlot.None ? "" : " - " + QuestScreen.SlotName(item.slot)) + (item.power > 0 ? "   +" + item.power + " CP   " + GearEffects.Describe(item) : ""), 27, tint));
                QuestScreen.FitOneLine(PixelUI.Label("Name", row, 130, 62, 560, 50, item.displayName + (count > 1 ? "  x" + count : ""), 36, PixelUI.Ink));
                if (item.slot != EquipSlot.None)
                    Toggle(row, "Item_" + id, 720, 25, Character.IsEquipped(id), () => host.ToggleItem(id));
            }
            return y + height + Gap;
        }

        // =====================================================================
        // Records
        // =====================================================================

        private float BuildTotals(float y)
        {
            double farthest = 0, longest = 0;
            foreach (var r in Progress.Profile.runs)
            {
                farthest = Math.Max(farthest, r.distanceMeters);
                longest = Math.Max(longest, r.seconds);
            }
            var log = Progress.Activity;
            var values = new[]
            {
                ("boot", log.TotalSteps.ToString("N0"), "total steps"),
                ("flag", RunScreen.Km(log.Sum(ActivityMetric.DistanceMeters, int.MinValue, int.MaxValue)) + " km", "total distance"),
                ("flag", RunScreen.Km(farthest) + " km", "farthest run"),
                ("clock", RunScreen.FormatTime(longest), "longest run"),
                ("flame", Progress.Profile.streakBest + (Progress.Profile.streakBest == 1 ? " day" : " days"), "best streak"),
                ("swords", log.Sum(ActivityMetric.BattlesWon, int.MinValue, int.MaxValue).ToString("N0"), "battles won")
            };
            const float height = 598;
            var panel = Section("Records", y, height, "", false);
            for (int i = 0; i < values.Length; i++)
                PixelUI.StatCard(panel, 24 + i % 2 * 498, 104 + i / 2 * 160, values[i].Item1, values[i].Item2, values[i].Item3);
            return y + height + Gap;
        }

        private float BuildBody(float y)
        {
            const float height = 240;
            var b = Progress.Profile.body;
            var panel = Section("Body", y, height, "For the calorie estimate", false);
            PixelUI.Label("Text", panel, 40, 104, 680, 100, b.IsComplete
                ? b.age + " years,  " + BodyScreen.Number(b.weightKg) + " kg,  " + BodyScreen.Number(b.heightCm) + " cm"
                : "Not set. Calories use an average.", 34, b.IsComplete ? PixelUI.Ink : PixelUI.Muted);
            var edit = PixelUI.Panel("EditBody", panel, 768, 112, 240, 84, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", edit, 0, 0, 240, 84, "EDIT", 5, PixelUI.Gold);
            PixelUI.Button(edit, () => { host.PlayMove(); host.ShowBody(false); });
            return y + height + Gap;
        }

        private float BuildRuns(float y)
        {
            var runs = Progress.Profile.runs;
            int shown = Mathf.Min(RecentRuns, runs.Count);
            float height = 120 + Mathf.Max(1, shown) * 116;
            var panel = Section("Recent Runs", y, height, runs.Count == 0 ? "" : runs.Count + " in total", false);
            if (shown == 0)
                PixelUI.Label("Empty", panel, 40, 104, 950, 100, "No runs yet. Press TRAIN in Camp to start one.", 32, PixelUI.Muted, TextAnchor.MiddleCenter);
            for (int i = 0; i < shown; i++)
            {
                var r = runs[runs.Count - 1 - i];
                var row = PixelUI.Panel("Run" + i, panel, 24, 104 + i * 116, 984, 104, PixelUI.CardFill, PixelUI.PanelBorder);
                PixelUI.Label("Date", row, 32, 0, 250, 104, GameCalendar.Date(r.day).ToString("d MMM", System.Globalization.CultureInfo.InvariantCulture), 32, PixelUI.Muted);
                PixelUI.Label("Distance", row, 240, 0, 240, 104, RunScreen.Km(r.distanceMeters) + " km", 36, PixelUI.Ink, TextAnchor.MiddleRight);
                PixelUI.Label("Time", row, 500, 0, 200, 104, RunScreen.FormatTime(r.seconds), 36, PixelUI.Ink, TextAnchor.MiddleRight);
                PixelUI.Label("Steps", row, 710, 0, 246, 104, r.steps.ToString("N0") + " steps", 30, PixelUI.Muted, TextAnchor.MiddleRight);
            }
            return y + height + Gap;
        }

        // =====================================================================
        // Parts and layout
        // =====================================================================

        private RectTransform Section(string title, float y, float height, string note, bool highlight)
        {
            var panel = PixelUI.Panel("Section_" + title, list, 24, y, 1032, height, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", panel, 36, 32, 560, 48, title, 5, PixelUI.Ink, 0f);
            PixelUI.Label("Note", panel, 560, 28, 436, 56, note, 30, highlight ? PixelUI.Gold : PixelUI.Muted, TextAnchor.MiddleRight);
            return panel;
        }

        private static void Toggle(RectTransform row, string name, float x, float y, bool on, Action clicked)
        {
            var b = PixelUI.Panel(name, row, x, y, 240, 84, on ? PixelUI.CardFill : PixelUI.GoldFill, on ? PixelUI.Muted : PixelUI.Gold);
            PixelText.Create("Label", b, 0, 0, 240, 84, on ? "REMOVE" : "EQUIP", 5, on ? PixelUI.Muted : PixelUI.Gold);
            PixelUI.Button(b, clicked);
        }

        private static void Tag(RectTransform row, float x, float y, string text)
        {
            var t = PixelUI.Panel("Tag", row, x, y, 240, 84, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelUI.Icon("lock", t, 32, 18, 48);
            PixelText.Create("Label", t, 84, 0, 140, 84, text, 5, PixelUI.Muted);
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
