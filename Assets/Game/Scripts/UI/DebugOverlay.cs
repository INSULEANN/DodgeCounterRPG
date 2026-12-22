using System.Text;
using DodgeCounter.Combat;
using DodgeCounter.Core;
using DodgeCounter.InputHandling;
using UnityEngine;

namespace DodgeCounter.UI
{
    /// <summary>
    /// Combat testing panel (F1). Shows phase, current attack, required dodge, impact timestamp, the player's press
    /// timestamp and offset, the evaluation (Perfect / Normal / Wrong direction / Early / Late / No input / Baited),
    /// a history list, a live timing bar, and sliders to tune the windows while playing.
    /// </summary>
    public class DebugOverlay : MonoBehaviour
    {
        private CombatManager combat;
        private bool visible;
        private GUIStyle box, label, small, header;
        private Texture2D white;
        private Vector2 scroll;

        public void Init(CombatManager manager, PlayerInputHandler input)
        {
            combat = manager;
            input.DebugKeyPressed += k => { if (k == DebugKey.ToggleOverlay) visible = !visible; };
            white = Texture2D.whiteTexture;
        }

        private void EnsureStyles()
        {
            if (box != null) return;
            box = new GUIStyle(GUI.skin.box) { normal = { background = MakeTex(new Color(0, 0, 0, 0.78f)) } };
            label = new GUIStyle(GUI.skin.label) { fontSize = 14, richText = true, normal = { textColor = Color.white } };
            small = new GUIStyle(label) { fontSize = 12 };
            header = new GUIStyle(label) { fontSize = 16, fontStyle = FontStyle.Bold };
        }

        private static Texture2D MakeTex(Color c)
        {
            var t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void OnGUI()
        {
            if (!visible || combat == null || combat.Difficulty == null) return;
            EnsureStyles();
            float w = Mathf.Min(430, Screen.width - 20);
            GUILayout.BeginArea(new Rect(10, 10, w, Screen.height - 20), box);
            scroll = GUILayout.BeginScrollView(scroll);

            var r = combat.Runner;
            var d = combat.Difficulty.Current;
            GUILayout.Label("COMBAT DEBUG  <size=11>(F1 hide, F2 difficulty, F3 test attack, F4 god, F5 indicators, R title)</size>", header);
            GUILayout.Label("Phase: <b>" + combat.Phase + "</b>  (" + combat.TimeInPhase.ToString("0.00") + "s)   Difficulty: <b>" + d.displayName + "</b>", label);
            if (combat.Enemy != null)
                GUILayout.Label("Enemy: " + combat.Enemy.Data.enemyName + "  HP " + combat.Enemy.Health.Current + "/" + combat.Enemy.Health.Max +
                                "  Stagger " + combat.Enemy.Stagger.Current + "/" + combat.Enemy.Stagger.Max + (combat.Enemy.Stagger.IsBroken ? " BROKEN" : ""), label);
            GUILayout.Label("Combo: " + (combat.TestAttack != null ? "<color=#FFD24A>TEST " + combat.TestAttack.attackName + "</color>" : combat.AI.LastComboName) +
                            "   God mode: " + (combat.GodMode ? "<color=#7CFC00>ON</color>" : "off"), label);

            GUILayout.Space(6);
            if (r.IsRunning && r.Current != null)
            {
                var w2 = r.WindowsFor(r.Current);
                GUILayout.Label("Attack " + (r.Index + 1) + "/" + r.AttackCount + ": <b>" + r.Current.Name + "</b>  stage " + r.CurrentStage, label);
                GUILayout.Label("Required: <b><color=#FFD24A>" + (r.Current.Required == DodgeDirection.None ? "NONE (feint - wait)" : r.Current.Required.ToString()) + "</color></b>" +
                                "   Parry: <b><color=#FF9A2A>" + (r.Current.Parry == DodgeDirection.None ? "-" : r.Current.Parry.ToString()) + "</color></b>" +
                                "   dmg " + r.Current.Damage + (r.Current.Heavy ? " HEAVY" : ""), label);
                GUILayout.Label("Combat time: " + r.Time.ToString("0.000") + "s   Attack start: " + r.AttackStartTime.ToString("0.000") +
                                "\nImpact at: <b>" + r.ImpactTime.ToString("0.000") + "s</b>   (in " + ((r.ImpactTime - r.Time) * 1000).ToString("0") + " ms)" +
                                "\nTelegraph " + (r.Current.Telegraph * 1000).ToString("0") + "ms   Impact " + (r.Current.Impact * 1000).ToString("0") + "ms   Window x" + r.Current.WindowScale.ToString("0.00"), label);
                if (r.HasCommitted)
                    GUILayout.Label("Pressed: " + r.CommittedEvaluation.Input + " at " + r.CommittedEvaluation.InputTime.ToString("0.000") +
                                    "s  (" + r.CommittedEvaluation.OffsetMs.ToString("+0;-0;0") + " ms) -> " + r.CommittedEvaluation.Result, label);
                DrawTimingBar(r, w2, w - 30);
            }
            else
            {
                GUILayout.Label("<color=#999999>No attack active</color>", label);
            }

            GUILayout.Space(6);
            if (combat.HasLastEvaluation)
            {
                var e = combat.LastEvaluation;
                GUILayout.Label("Last result: <b>" + Colorize(e.Result) + "</b>", header);
                GUILayout.Label("Impact " + e.ImpactTime.ToString("0.000") + "s   Input " + (e.HasInput ? e.InputTime.ToString("0.000") + "s (" + e.OffsetMs.ToString("+0;-0;0") + " ms)" : "none") +
                                (e.Buffered ? "  [buffered]" : ""), label);
            }

            GUILayout.Label("History (newest first):", label);
            var sb = new StringBuilder();
            for (int i = 0; i < combat.History.Count; i++)
            {
                var e = combat.History[i];
                sb.Append(Colorize(e.Result)).Append("  ").Append(combat.HistoryNames[i]).Append("  need ").Append(e.Required)
                  .Append(e.HasInput ? "  got " + e.Input + " " + e.OffsetMs.ToString("+0;-0;0") + "ms" : "  no input").Append('\n');
            }
            GUILayout.Label(sb.ToString(), small);

            GUILayout.Space(6);
            GUILayout.Label("Timing windows (live)", header);
            float perfect = Slider("Perfect +/- ms", d.perfectWindowMs, 20, 300);
            float normal = Slider("Normal +/- ms", d.normalWindowMs, 60, 600);
            float buffer = Slider("Input buffer ms", d.inputBufferMs, 0, 250);
            float parry = Slider("Parry +/- ms", d.parryWindowMs, 20, 300);
            if (!Mathf.Approximately(perfect, d.perfectWindowMs) || !Mathf.Approximately(normal, d.normalWindowMs) ||
                !Mathf.Approximately(buffer, d.inputBufferMs) || !Mathf.Approximately(parry, d.parryWindowMs))
                combat.Difficulty.SetWindows(perfect, normal, buffer, parry);
            d.telegraphMultiplier = Slider("Telegraph x (next combo)", d.telegraphMultiplier, 0.5f, 2f, "0.00");
            d.attackSpeedMultiplier = Slider("Attack speed x (next combo)", d.attackSpeedMultiplier, 0.5f, 2f, "0.00");

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Test attack (F3)")) combat.CycleTestAttack();
            if (GUILayout.Button("God mode (F4)")) combat.GodMode = !combat.GodMode;
            if (GUILayout.Button("Kill enemy")) combat.DebugKillEnemy();
            GUILayout.EndHorizontal();

            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        private float Slider(string name, float value, float min, float max, string fmt = "0")
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label(name + ": " + value.ToString(fmt), label, GUILayout.Width(210));
            float v = GUILayout.HorizontalSlider(value, min, max);
            GUILayout.EndHorizontal();
            return fmt == "0" ? Mathf.Round(v) : v;
        }

        /// <summary>Bar centred on the impact: red = early/late, white = Normal window, gold = Perfect window, cyan line = now, green = press.</summary>
        private void DrawTimingBar(ComboRunner r, DodgeWindows w, float width)
        {
            GUILayout.Space(4);
            Rect rect = GUILayoutUtility.GetRect(width, 22);
            const double span = 0.8; // seconds shown each side of impact
            float Px(double offset) => rect.x + rect.width * (float)((offset + span) / (2 * span));

            DrawRect(rect, new Color(0.5f, 0.1f, 0.1f, 0.8f));
            DrawRect(Rect.MinMaxRect(Px(-w.NormalEarly - w.Buffer), rect.y, Px(-w.NormalEarly), rect.yMax), new Color(0.5f, 0.5f, 0.6f, 0.8f));
            DrawRect(Rect.MinMaxRect(Px(-w.NormalEarly), rect.y, Px(w.NormalLate), rect.yMax), new Color(0.85f, 0.85f, 0.9f, 0.9f));
            DrawRect(Rect.MinMaxRect(Px(-w.PerfectEarly), rect.y, Px(w.PerfectLate), rect.yMax), new Color(1f, 0.8f, 0.2f, 1f));
            if (r.Current.Parry != DodgeDirection.None)
                DrawRect(Rect.MinMaxRect(Px(-w.ParryEarly), rect.yMax - 6, Px(w.ParryLate), rect.yMax), new Color(1f, 0.45f, 0.05f, 1f));
            DrawRect(new Rect(Px(0) - 1, rect.y - 3, 2, rect.height + 6), Color.black);
            double now = r.Time - r.ImpactTime;
            if (now > -span && now < span) DrawRect(new Rect(Px(now) - 1.5f, rect.y - 4, 3, rect.height + 8), Color.cyan);
            if (r.HasCommitted)
            {
                double press = r.CommittedEvaluation.InputTime - r.ImpactTime;
                if (press > -span && press < span) DrawRect(new Rect(Px(press) - 2, rect.y - 6, 4, rect.height + 12), Color.green);
            }
            GUILayout.Label("<size=11>grey = buffer   white = Normal   gold = Perfect   orange strip = Parry   cyan = now   green = your press</size>", small);
        }

        private void DrawRect(Rect rect, Color c)
        {
            var old = GUI.color;
            GUI.color = c;
            GUI.DrawTexture(rect, white);
            GUI.color = old;
        }

        private static string Colorize(DodgeResult r)
        {
            string c = r == DodgeResult.Perfect ? "#FFD24A" : r == DodgeResult.Normal ? "#FFFFFF" : r == DodgeResult.FeintRead ? "#7FD4FF" : r == DodgeResult.Parry ? "#FF9A2A" : "#FF5A4A";
            string text;
            switch (r)
            {
                case DodgeResult.FailWrongDirection: text = "FAILED - INCORRECT DIRECTION"; break;
                case DodgeResult.FailEarly: text = "FAILED - EARLY INPUT"; break;
                case DodgeResult.FailLate: text = "FAILED - LATE INPUT"; break;
                case DodgeResult.FailNoInput: text = "FAILED - NO INPUT"; break;
                case DodgeResult.FailBaited: text = "FAILED - BAITED BY FEINT"; break;
                case DodgeResult.FailParryTiming: text = "FAILED - PARRY MISTIMED"; break;
                case DodgeResult.Parry: text = "PARRY"; break;
                case DodgeResult.Perfect: text = "PERFECT DODGE"; break;
                case DodgeResult.Normal: text = "NORMAL DODGE"; break;
                default: text = "FEINT READ"; break;
            }
            return "<color=" + c + ">" + text + "</color>";
        }
    }
}
