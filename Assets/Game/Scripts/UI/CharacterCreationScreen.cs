using System.Collections.Generic;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>First launch: name the hero and pick a class. Classes, stats and skills all come from MetaDefinitions.</summary>
    public class CharacterCreationScreen : MonoBehaviour
    {
        public const int MaxNameLength = 20;
        private const float StatBarMax = 10f;

        private MetaUIManager host;
        private MetaDefinitions defs;
        private RectTransform page, footer;
        private InputField nameField;
        private Image portrait;
        private Text description, hint;
        private readonly List<RectTransform> tabs = new List<RectTransform>();
        private readonly List<PixelText> tabLabels = new List<PixelText>();
        private readonly PixelBar[] statBars = new PixelBar[4];
        private readonly Text[] statValues = new Text[4];
        private readonly List<Text> skillLabels = new List<Text>();
        private RectTransform begin;

        public string SelectedClassId { get; private set; }
        public string EnteredName { get => nameField.text; set => nameField.text = value; }
        private bool NameValid => !string.IsNullOrWhiteSpace(nameField.text);

        public void Build(MetaUIManager owner)
        {
            host = owner;
            defs = host.Progress.Definitions;

            var art = PixelUI.Picture("Camp", transform, 0, 0, 1080, 1080, PixelUI.Art("camp"));
            art.color = new Color(0.55f, 0.55f, 0.6f);
            PixelUI.FadeToPage(transform, 720, 1080);

            page = PixelUI.Box("Page", transform, 0, 0, 1080, 1700);
            PixelText.Create("Title", page, 0, 40, 1080, 90, "CREATE YOUR HERO", 9, PixelUI.Ink);

            PixelUI.Label("NameLabel", page, 90, 150, 900, 44, "Hero name", 32, PixelUI.Muted, outline: true);
            nameField = PixelUI.Field(PixelUI.Panel("NameField", page, 90, 200, 900, 110, PixelUI.PanelFill, PixelUI.Gold), "Tap to enter a name", MaxNameLength);
            nameField.onValueChanged.AddListener(_ => RefreshSubmit());

            portrait = PixelUI.Picture("Portrait", page, 240, 330, 600, 480, null);

            var classes = defs.classes;
            const float gap = 20f;
            float width = (1032f - gap * (classes.Count - 1)) / classes.Count;
            for (int i = 0; i < classes.Count; i++)
            {
                string id = classes[i].id;
                var tab = PixelUI.Panel("Class_" + id, page, 24 + i * (width + gap), 830, width, 110, PixelUI.PanelFill, PixelUI.PanelBorder);
                tabLabels.Add(PixelText.Create("Name", tab, 0, 0, width, 110, classes[i].displayName, 6, PixelUI.Muted));
                PixelUI.Button(tab, () => { host.PlayMove(); Select(id); });
                tabs.Add(tab);
            }
            description = PixelUI.Label("Description", page, 40, 952, 1000, 56, "", 34, PixelUI.Ink, TextAnchor.MiddleCenter);

            var stats = PixelUI.Panel("Stats", page, 24, 1020, 1032, 310, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", stats, 40, 24, 400, 40, "STATS", 4, PixelUI.Gold, 0f);
            Color[] colors = { PixelUI.Red, PixelUI.Green, PixelUI.Blue, PixelUI.Gold };
            for (int i = 0; i < 4; i++)
            {
                float y = 76 + i * 54;
                PixelUI.Label("Name" + i, stats, 40, y, 240, 48, ((StatType)i).ToString(), 34, PixelUI.Ink);
                statBars[i] = PixelBar.Create("Bar" + i, stats, 290, y + 13, 610, 22, colors[i]);
                statValues[i] = PixelUI.Label("Value" + i, stats, 910, y, 80, 48, "", 36, PixelUI.Ink, TextAnchor.MiddleRight);
            }

            var skills = PixelUI.Panel("Skills", page, 24, 1350, 1032, 250, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Header", skills, 40, 24, 400, 40, "SKILLS", 4, PixelUI.Gold, 0f);
            for (int i = 0; i < 4; i++)
                skillLabels.Add(PixelUI.Label("Skill" + i, skills, 40 + i % 2 * 490, 80 + i / 2 * 76, 470, 70, "", 34, PixelUI.Ink));

            footer = UIFactory.Rect("Footer", transform, new Vector2(0, 0), new Vector2(0, 0), Vector2.zero, new Vector2(1080, 230));
            hint = PixelUI.Label("Hint", footer, 0, 0, 1080, 50, "", 30, PixelUI.Muted, TextAnchor.MiddleCenter);
            begin = PixelUI.Panel("Begin", footer, 190, 58, 700, 140, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", begin, 0, 0, 700, 140, "BEGIN", 9, PixelUI.Ink);
            PixelUI.Button(begin, Submit);

            Select(classes[0].id);
            RefreshSubmit();
        }

        public void Select(string classId)
        {
            var c = defs.Class(classId);
            if (c == null) return;
            SelectedClassId = classId;
            for (int i = 0; i < tabs.Count; i++)
            {
                bool on = defs.classes[i].id == classId;
                PixelUI.Recolor(tabs[i], on ? PixelUI.GoldFill : PixelUI.PanelFill, on ? PixelUI.Gold : PixelUI.PanelBorder);
                tabLabels[i].SetColor(on ? PixelUI.Gold : PixelUI.Muted);
            }
            portrait.sprite = PixelUI.Art(classId);
            portrait.enabled = portrait.sprite != null;
            description.text = c.description;
            for (int i = 0; i < 4; i++)
            {
                statBars[i].Set(c.baseStats[i] / StatBarMax);
                statValues[i].text = c.baseStats[i].ToString();
            }
            for (int i = 0; i < skillLabels.Count; i++)
            {
                bool used = i < c.skills.Count;
                skillLabels[i].text = !used ? "" : c.skills[i].skillId +
                    (c.skills[i].level <= 1 ? "  <color=#58BE60><size=28>Ready</size></color>" : "  <color=#ACA392><size=28>Lv " + c.skills[i].level + "</size></color>");
            }
        }

        private void RefreshSubmit()
        {
            PixelUI.Recolor(begin, NameValid ? PixelUI.GoldFill : PixelUI.PanelFill, NameValid ? PixelUI.Gold : PixelUI.PanelBorder);
            hint.text = NameValid ? "Your class cannot be changed later." : "Enter a name to continue.";
        }

        public void Submit()
        {
            if (!NameValid) { host.Deny("Enter a name first."); nameField.ActivateInputField(); return; }
            host.CreateCharacter(nameField.text, SelectedClassId);
        }

        public void SetInsets(float top, float bottom)
        {
            PixelUI.SetTop(page, top);
            footer.offsetMin = new Vector2(0, bottom);
            footer.offsetMax = new Vector2(1080, bottom + 230);
        }
    }
}
