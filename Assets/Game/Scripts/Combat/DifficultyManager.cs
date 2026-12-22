using System;
using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using UnityEngine;

namespace DodgeCounter.Combat
{
    /// <summary>
    /// Owns the active difficulty. Works on runtime copies so debug tweaks never modify the source assets.
    /// The chosen preset and indicator mode are remembered between sessions.
    /// </summary>
    public class DifficultyManager
    {
        private const string PrefDifficulty = "dc.difficulty";
        private const string PrefIndicators = "dc.indicators";

        private readonly List<DifficultySettings> presets = new List<DifficultySettings>();

        public int Index { get; private set; }
        public DifficultySettings Current { get; private set; }
        public IndicatorMode Indicators { get; private set; }
        public int PresetCount => presets.Count;

        public event Action Changed;

        public DifficultyManager(IList<DifficultySettings> source, int defaultIndex, IndicatorMode defaultIndicators)
        {
            foreach (var d in source)
                if (d != null) presets.Add(d);
            if (presets.Count == 0) presets.Add(ScriptableObject.CreateInstance<DifficultySettings>());

            Index = Mathf.Clamp(PlayerPrefs.GetInt(PrefDifficulty, defaultIndex), 0, presets.Count - 1);
            Indicators = (IndicatorMode)Mathf.Clamp(PlayerPrefs.GetInt(PrefIndicators, (int)defaultIndicators), 0, 2);
            Apply(Index);
        }

        public string PresetName(int i) => presets[Mathf.Clamp(i, 0, presets.Count - 1)].displayName;

        public void Apply(int index)
        {
            Index = Mathf.Clamp(index, 0, presets.Count - 1);
            Current = UnityEngine.Object.Instantiate(presets[Index]);
            Current.name = presets[Index].name + " (Runtime)";
            PlayerPrefs.SetInt(PrefDifficulty, Index);
            Changed?.Invoke();
        }

        public void Cycle() => Apply((Index + 1) % presets.Count);

        public void SetIndicators(IndicatorMode mode)
        {
            Indicators = mode;
            PlayerPrefs.SetInt(PrefIndicators, (int)mode);
            Changed?.Invoke();
        }

        public void CycleIndicators() => SetIndicators((IndicatorMode)(((int)Indicators + 1) % 3));

        public DodgeWindows Windows => Current.ToWindows();

        /// <summary>Live tweak from the debug panel (affects the current runtime copy only).</summary>
        public void SetWindows(float perfectMs, float normalMs, float bufferMs, float parryMs)
        {
            Current.perfectWindowMs = Mathf.Clamp(perfectMs, 10f, normalMs);
            Current.normalWindowMs = Mathf.Max(normalMs, 20f);
            Current.inputBufferMs = Mathf.Max(0f, bufferMs);
            Current.parryWindowMs = Mathf.Clamp(parryMs, 10f, Current.normalWindowMs);
            Changed?.Invoke();
        }
    }
}
