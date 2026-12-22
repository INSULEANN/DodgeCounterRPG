using System.Globalization;
using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>Age, weight and height for the calorie estimate. Optional: shown once after character creation, later opened from Hero.</summary>
    public class BodyScreen : MonoBehaviour
    {
        private MetaUIManager host;
        private RectTransform page;
        private InputField age, weight, height;
        private Text hint;
        private PixelText skipLabel;

        private static readonly string Ranges = "Age " + BodyData.MinAge + "-" + BodyData.MaxAge + ", weight " + BodyData.MinWeight + "-" + BodyData.MaxWeight +
            " kg, height " + BodyData.MinHeight + "-" + BodyData.MaxHeight + " cm";

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Camp", transform, 0, 0, 1080, 1080, PixelUI.Art("camp"));
            art.color = new Color(0.4f, 0.4f, 0.45f);
            PixelUI.FadeToPage(transform, 300, 900);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 900, 1080, 180), PixelUI.Page);

            page = PixelUI.Box("Page", transform, 0, 0, 1080, 1700);
            PixelText.Create("Title", page, 0, 80, 1080, 90, "ABOUT YOU", 11, PixelUI.Ink);
            PixelUI.Label("Why", page, 90, 200, 900, 130, "Used only to estimate the calories you burn.\nKept in this game's save, never on the leaderboard.", 34, PixelUI.Muted, TextAnchor.MiddleCenter, true);

            age = Field("Age", "years", 370, InputField.ContentType.IntegerNumber, 2);
            weight = Field("Weight", "kg", 570, InputField.ContentType.DecimalNumber, 5);
            height = Field("Height", "cm", 770, InputField.ContentType.DecimalNumber, 5);
            hint = PixelUI.Label("Hint", page, 60, 960, 960, 100, "", 30, PixelUI.Muted, TextAnchor.MiddleCenter);

            var save = PixelUI.Panel("SaveBody", page, 190, 1090, 700, 140, PixelUI.GoldFill, PixelUI.Gold);
            PixelText.Create("Label", save, 0, 0, 700, 140, "SAVE", 9, PixelUI.Ink);
            PixelUI.Button(save, () => Submit());
            var skip = PixelUI.Panel("SkipBody", page, 190, 1260, 700, 120, PixelUI.CardFill, PixelUI.PanelBorder);
            skipLabel = PixelText.Create("Label", skip, 0, 0, 700, 120, "", 6, PixelUI.Muted);
            PixelUI.Button(skip, () => { host.PlayMove(); host.CloseBody(); });
        }

        private InputField Field(string title, string unit, float y, InputField.ContentType type, int limit)
        {
            PixelUI.Label(title + "Label", page, 90, y, 900, 44, title, 32, PixelUI.Muted, outline: true);
            var box = PixelUI.Panel(title + "Field", page, 90, y + 50, 900, 110, PixelUI.PanelFill, PixelUI.PanelBorder);
            var field = PixelUI.Field(box, "Tap to enter", limit);
            field.contentType = type;
            PixelUI.Label("Unit", box, 700, 0, 164, 110, unit, 36, PixelUI.Muted, TextAnchor.MiddleRight);
            return field;
        }

        public void Open(bool firstTime)
        {
            var b = host.Progress.Profile.body;
            SetFields(b.age > 0 ? b.age.ToString() : "", b.weightKg > 0 ? Number(b.weightKg) : "", b.heightCm > 0 ? Number(b.heightCm) : "");
            skipLabel.SetText(firstTime ? "SKIP" : "BACK");
            hint.text = firstTime ? "Optional. You can fill this in later under Hero." : "Clear all three to go back to an average.";
            hint.color = PixelUI.Muted;
        }

        public void SetFields(string ageText, string weightText, string heightText)
        {
            age.text = ageText;
            weight.text = weightText;
            height.text = heightText;
        }

        public bool Submit()
        {
            var b = new BodyData();
            bool empty = age.text.Trim() == "" && weight.text.Trim() == "" && height.text.Trim() == "";
            if (!empty)
            {
                int.TryParse(age.text, out b.age);
                b.weightKg = Parse(weight.text);
                b.heightCm = Parse(height.text);
                if (!b.IsComplete)
                {
                    hint.text = Ranges;
                    hint.color = PixelUI.Red;
                    host.Deny("Please check the numbers.");
                    return false;
                }
            }
            host.SaveBody(b);
            return true;
        }

        private static double Parse(string text) =>
            double.TryParse(text.Replace(',', '.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double v) ? v : 0;

        public static string Number(double v) => v.ToString("0.#", CultureInfo.InvariantCulture);

        public void SetInsets(float top) => PixelUI.SetTop(page, top);
    }
}
