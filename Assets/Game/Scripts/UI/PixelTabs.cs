using System;
using UnityEngine;

namespace DodgeCounter.UI
{
    /// <summary>Row of tabs under a screen's title. Buttons are named Tab_{name}.</summary>
    public class PixelTabs
    {
        private readonly RectTransform[] tabs;
        private readonly PixelText[] labels;
        private readonly GameObject[] dots;

        public int Current { get; private set; } = -1;

        /// <summary>picked runs only when another tab than the current one is tapped.</summary>
        public PixelTabs(Transform parent, float y, string[] names, Action<int> picked)
        {
            int n = names.Length;
            tabs = new RectTransform[n];
            labels = new PixelText[n];
            dots = new GameObject[n];
            var bar = PixelUI.Panel("Tabs", parent, 24, y, 1032, 116, PixelUI.PanelFill, PixelUI.PanelBorder);
            float step = 1014f / n;
            for (int i = 0; i < n; i++)
            {
                int index = i;
                tabs[i] = PixelUI.Panel("Tab_" + names[i], bar, 10 + i * step, 10, step - 2, 96, Color.clear, Color.clear);
                labels[i] = PixelText.Create("Label", tabs[i], 0, 0, step - 2, 96, names[i], 5, PixelUI.Muted);
                dots[i] = PixelUI.Panel("Dot", tabs[i], step - (n > 4 ? 36 : 54), n > 4 ? 2 : 14, 36, 36, PixelUI.Red, PixelUI.Ink).gameObject;
                dots[i].SetActive(false);
                PixelUI.Button(tabs[i], () => { if (Current != index) picked(index); });
            }
        }

        public void Select(int index)
        {
            Current = index;
            for (int i = 0; i < tabs.Length; i++)
            {
                bool on = i == index;
                PixelUI.Recolor(tabs[i], on ? PixelUI.GoldFill : Color.clear, on ? PixelUI.Gold : Color.clear);
                labels[i].SetColor(on ? PixelUI.Gold : PixelUI.Muted);
            }
        }

        /// <summary>Red dot: something waits on that tab.</summary>
        public void SetDot(int index, bool visible) => dots[index].SetActive(visible);
    }
}
