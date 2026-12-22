using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>
    /// The player's card: banner, name, title, UID, character, gear and totals. Reads what the game already has.
    /// </summary>
    public class ProfileScreen : MonoBehaviour
    {
        private MetaUIManager host;
        private RectTransform page, content, list, banner;
        private Text heroName, className;
        private Image hero;
        private float listHeight, topInset, bottomInset;

        private GameProgress Progress => host.Progress;

        /// <summary>Short form of the random player id. Holds nothing personal.</summary>
        public string Uid
        {
            get
            {
                string id = Progress.Profile.playerId.ToUpperInvariant();
                return id.Length < 8 ? id : id.Substring(0, 4) + "-" + id.Substring(4, 4);
            }
        }

        public void Build(MetaUIManager owner)
        {
            host = owner;
            content = PixelUI.Scroll("Scroll", transform, out _);
            banner = PixelUI.Box("Banner", content, -130, 0, 1340, 838);
            banner.gameObject.AddComponent<RectMask2D>();
            PixelUI.FadeToPage(content, 420, 760);
            UIFactory.Image("Cover", PixelUI.Box("Cover", content, 0, 760, 1080, 90), PixelUI.Page);

            page = PixelUI.Box("Page", content, 0, 0, 1080, 100);
            host.BuildBack(page, host.ShowCamp);
            var edit = PixelUI.Panel("EditBanner", page, 736, 30, 320, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Label", edit, 0, 0, 320, 100, "BANNER", 5, PixelUI.Muted);
            PixelUI.Button(edit, () => { host.PlayMove(); host.ShowCollection(true); });

            hero = PixelUI.Picture("Hero", page, 330, 150, 420, 470, null);
            heroName = PixelUI.Label("Name", page, 60, 640, 960, 84, "", 60, PixelUI.Ink, TextAnchor.MiddleCenter, true);
            heroName.supportRichText = false;
            QuestScreen.FitOneLine(heroName);
            className = PixelUI.Label("Class", page, 60, 724, 960, 50, "", 36, PixelUI.Gold, TextAnchor.MiddleCenter, true);
        }

        public void Open()
        {
            content.anchoredPosition = Vector2.zero;
            hero.sprite = PixelUI.Art(Progress.Profile.classId);
            hero.enabled = hero.sprite != null;
            foreach (Transform old in banner)
            {
                old.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(old.gameObject);
            }
            var look = Progress.Cosmetics.Banner;
            if (look != null) CollectionScreen.Banner(banner, look, 1340, 838).color *= new Color(0.8f, 0.8f, 0.85f);
            Rebuild();
        }

        private void Rebuild()
        {
            var p = Progress.Profile;
            var log = Progress.Activity;
            heroName.text = p.characterName;
            className.text = "Level " + p.level + " " + (Progress.Character.Class != null ? Progress.Character.Class.displayName : "");

            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", page, 0, 800, 1080, 100);

            var id = PixelUI.Panel("Identity", list, 24, 0, 1032, 236, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelUI.Label("TitleLabel", id, 40, 20, 160, 92, "Title", 32, PixelUI.Muted);
            var title = Progress.Cosmetics.Title;
            PixelUI.Label("Title", id, 200, 20, 540, 92, title != null ? title.displayName : "None", 36, title != null ? PixelUI.Gold : PixelUI.Muted);
            Small(id, "EditTitle", "CHOOSE", 28, () => { host.PlayMove(); host.ShowCollection(false); });
            PixelUI.Label("UidLabel", id, 40, 124, 160, 92, "UID", 32, PixelUI.Muted);
            PixelUI.Label("Uid", id, 200, 124, 540, 92, Uid, 40, PixelUI.Ink);
            Small(id, "CopyUid", "COPY", 132, () => { GUIUtility.systemCopyBuffer = Uid; host.PlayMove(); host.Toast("UID copied"); });

            float y = 260;
            var totals = PixelUI.Panel("Totals", list, 24, y, 1032, 758, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", totals, 36, 32, 560, 48, "STATS", 5, PixelUI.Ink, 0f);
            int all = int.MinValue, end = int.MaxValue;
            var cards = new List<(string icon, string value, string unit)>
            {
                ("swords", Progress.Character.CombatPower.ToString("N0"), "combat power"),
                ("boot", log.TotalSteps.ToString("N0"), "total steps"),
                ("flag", RunScreen.Km(log.Sum(ActivityMetric.DistanceMeters, all, end)) + " km", "total distance"),
                ("clock", p.runs.Count.ToString("N0"), "runs finished"),
                ("flame", Days(p.streakBest), "best streak"),
                ("scroll", log.Sum(ActivityMetric.QuestsClaimed, all, end).ToString("N0"), "quests claimed"),
                ("swords", log.Sum(ActivityMetric.BattlesWon, all, end).ToString("N0"), "battles won"),
                ("crown", p.defeatedBosses.Count.ToString("N0"), "bosses defeated")
            };
            for (int i = 0; i < cards.Count; i++)
                PixelUI.StatCard(totals, 24 + i % 2 * 498, 104 + i / 2 * 160, cards[i].icon, cards[i].value, cards[i].unit);
            y += 782;

            var open = PixelUI.Panel("OpenHero", list, 24, y, 1032, 130, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", open, 0, 0, 1032, 130, "HERO AND GEAR", 7, PixelUI.Gold);
            PixelUI.Button(open, () => { host.PlayMove(); host.ShowHero(HeroTab.Build); });
            listHeight = 800 + y + 154;
            Layout();
        }

        private static string Days(int n) => n + (n == 1 ? " day" : " days");

        private static void Small(RectTransform parent, string name, string label, float y, System.Action clicked)
        {
            var b = PixelUI.Panel(name, parent, 768, y, 240, 78, PixelUI.CardFill, PixelUI.PanelBorder);
            PixelText.Create("Label", b, 0, 0, 240, 78, label, 5, PixelUI.Gold);
            PixelUI.Button(b, clicked);
        }

        public void SetInsets(float top, float bottom)
        {
            topInset = top;
            bottomInset = bottom;
            PixelUI.SetTop(page, top);
            Layout();
        }

        private void Layout() => content.sizeDelta = new Vector2(0, topInset + listHeight + NavBar.Height + bottomInset);
    }
}
