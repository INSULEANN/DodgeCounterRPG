using DodgeCounter.Meta;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>Choice of title or banner for the profile. Locked ones say how to earn them.</summary>
    public class CollectionScreen : MonoBehaviour
    {
        private const float HeaderHeight = 390f;

        private MetaUIManager host;
        private RectTransform header, viewport, content, list;
        private PixelText title;
        private Text subtitle;
        private float listHeight, topInset, bottomInset;

        public bool ShowsBanners { get; private set; }

        public void Build(MetaUIManager owner)
        {
            host = owner;
            var art = PixelUI.Picture("Art", transform, 0, 0, 1080, 1080, PixelUI.Art("camp"));
            art.color = new Color(0.4f, 0.4f, 0.45f);
            PixelUI.FadeToPage(transform, 200, 600);
            UIFactory.Image("Cover", PixelUI.Box("Cover", transform, 0, 600, 1080, 480), PixelUI.Page);
            content = PixelUI.Scroll("Scroll", transform, out viewport);
            header = PixelUI.Box("Header", transform, 0, 0, 1080, HeaderHeight);
            host.BuildBack(header, host.ShowProfile);
            title = PixelText.Create("Title", header, 0, 170, 1080, 110, "", 13, PixelUI.Ink);
            subtitle = PixelUI.Label("Subtitle", header, 0, 292, 1080, 50, "", 32, PixelUI.Muted, TextAnchor.MiddleCenter, true);
        }

        public void Open(bool banners)
        {
            ShowsBanners = banners;
            title.SetText(banners ? "BANNERS" : "TITLES");
            content.anchoredPosition = Vector2.zero;
            Rebuild();
        }

        /// <summary>Redraws and keeps the scroll position.</summary>
        public void Rebuild()
        {
            if (list != null)
            {
                list.gameObject.SetActive(false); // Destroy waits until the end of the frame
                Destroy(list.gameObject);
            }
            list = PixelUI.Box("List", content, 0, 0, 1080, 100);
            var rules = host.Progress.Cosmetics;
            var all = rules.List(ShowsBanners ? CosmeticKind.Banner : CosmeticKind.Title);
            float height = ShowsBanners ? 330f : 160f;
            int earned = 0;
            for (int i = 0; i < all.Count; i++)
            {
                var c = all[i];
                bool open = rules.IsUnlocked(c), chosen = open && rules.IsChosen(c);
                if (open) earned++;
                var card = PixelUI.Panel("Cosmetic_" + c.id, list, 24, i * (height + 24), 1032, height, chosen ? PixelUI.GoldFill : PixelUI.PanelFill, chosen ? PixelUI.Gold : PixelUI.PanelBorder);
                float textY = ShowsBanners ? 200 : 20;
                if (ShowsBanners)
                {
                    var frame = PixelUI.Box("Picture", card, 10, 10, 1012, 190);
                    frame.gameObject.AddComponent<RectMask2D>();
                    var picture = Banner(frame, c, 1012, 190);
                    if (!open) picture.color *= new Color(0.35f, 0.35f, 0.35f);
                    if (!open) PixelUI.Icon("lock", frame, 466, 55, 80);
                }
                else PixelUI.Icon(open ? "crown" : "lock", card, 40, 40, 80);
                float x = ShowsBanners ? 40 : 160, width = ShowsBanners ? 700 : 580;
                PixelUI.Label("Name", card, x, textY, width, 64, c.displayName, 40, open ? PixelUI.Ink : PixelUI.Muted);
                QuestScreen.FitOneLine(PixelUI.Label("Need", card, x, textY + 60, width, 48, open ? "Earned" : rules.Need(c), 30, PixelUI.Muted));
                PixelUI.Label("State", card, 752, textY, 240, 110, chosen ? "In use" : open ? "Use" : "Locked", 36, chosen || open ? PixelUI.Gold : PixelUI.Muted, TextAnchor.MiddleRight);
                PixelUI.Button(card, () => host.ChooseCosmetic(c.id));
            }
            subtitle.text = earned + " of " + all.Count + " earned";
            listHeight = all.Count * (height + 24);
            Layout();
        }

        /// <summary>A banner picture cropped to a frame that has a RectMask2D.</summary>
        internal static Image Banner(Transform frame, CosmeticDefinition c, float width, float height)
        {
            var sprite = PixelUI.Art(c.art);
            float w = width, h = sprite != null ? width * sprite.rect.height / sprite.rect.width : height;
            if (h < height) { w *= height / h; h = height; }
            var picture = PixelUI.Picture("Art", frame, (width - w) / 2, (height - h) / 2, w, h, sprite);
            picture.color = Tint(c);
            return picture;
        }

        internal static Color Tint(CosmeticDefinition c) => ColorUtility.TryParseHtmlString("#" + c.tint, out var color) ? color : Color.white;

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
