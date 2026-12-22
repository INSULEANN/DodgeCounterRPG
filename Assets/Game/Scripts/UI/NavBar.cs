using System.Collections.Generic;
using UnityEngine;

namespace DodgeCounter.UI
{
    /// <summary>Bottom tab bar shared by the RPG screens.</summary>
    public class NavBar : MonoBehaviour
    {
        /// <summary>Space a scrolling screen must leave free at its bottom.</summary>
        public const float Height = 250f;

        private readonly Dictionary<string, RectTransform> tabs = new Dictionary<string, RectTransform>();
        private readonly Dictionary<string, PixelText> labels = new Dictionary<string, PixelText>();
        private GameObject questDot, heroDot;
        private string current;

        public bool QuestDotVisible => questDot.activeSelf;
        public bool HeroDotVisible => heroDot.activeSelf;

        public static NavBar Create(Transform parent, MetaUIManager host)
        {
            var rt = UIFactory.Rect("Nav", parent, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, Height));
            var nav = rt.gameObject.AddComponent<NavBar>();
            nav.Build(rt, host);
            return nav;
        }

        private void Build(RectTransform root, MetaUIManager host)
        {
            UIFactory.Image("Back", root, PixelUI.Page, raycast: true); // nothing behind the bar can be tapped
            var bar = PixelUI.Panel("Bar", root, 12, 10, 1056, Height - 24, PixelUI.PanelFill, PixelUI.PanelBorder);
            string[] names = { "Camp", "Quests", "Leaderboard", "Shop", "Hero" };
            string[] icons = { "flame", "scroll", "crown", "shop", "helmet" };
            float[] widths = { 186, 186, 260, 186, 186 };
            float x = 26;
            for (int i = 0; i < names.Length; i++)
            {
                string title = names[i];
                var tab = PixelUI.Panel("Nav_" + title, bar, x, 18, widths[i], 190, Color.clear, Color.clear);
                PixelUI.Icon(icons[i], tab, widths[i] / 2 - 42, 30, 84);
                labels[title] = PixelText.Create("Label", tab, 0, 130, widths[i], 36, title, 3.5f, PixelUI.Muted);
                PixelUI.Button(tab, () => Open(host, title));
                tabs[title] = tab;
                x += widths[i];
            }
            questDot = Dot("Quests");
            heroDot = Dot("Hero");
        }

        private GameObject Dot(string title)
        {
            var dot = PixelUI.Panel("Dot", tabs[title], 128, 16, 40, 40, PixelUI.Red, PixelUI.Ink).gameObject;
            dot.SetActive(false);
            return dot;
        }

        private void Open(MetaUIManager host, string title)
        {
            if (title == current) return;
            if (title == "Camp") { host.PlayMove(); host.ShowCamp(); }
            else if (title == "Quests") { host.PlayMove(); host.ShowQuests(); }
            else if (title == "Hero") { host.PlayMove(); host.ShowHero(HeroTab.Build); }
            else if (title == "Shop") { host.PlayMove(); host.ShowShop(); }
            else { host.PlayMove(); host.ShowLeaderboard(); }
        }

        public void SetCurrent(string title)
        {
            current = title;
            foreach (var t in tabs)
            {
                bool on = t.Key == title;
                PixelUI.Recolor(t.Value, on ? PixelUI.GoldFill : Color.clear, on ? PixelUI.Gold : Color.clear);
                labels[t.Key].SetColor(on ? PixelUI.Gold : PixelUI.Muted);
            }
        }

        /// <summary>Red dot on Quests while a reward is waiting.</summary>
        public void SetQuestDot(bool visible) => questDot.SetActive(visible);

        /// <summary>Red dot on Hero while points, a skill or an item can be put to use.</summary>
        public void SetHeroDot(bool visible) => heroDot.SetActive(visible);

        public void SetInset(float bottom) => ((RectTransform)transform).offsetMax = new Vector2(0, Height + bottom);
    }
}
