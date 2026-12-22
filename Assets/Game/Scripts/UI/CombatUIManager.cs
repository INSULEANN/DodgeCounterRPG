using System;
using System.Collections.Generic;
using DodgeCounter.Core;
using DodgeCounter.Data;
using DodgeCounter.InputHandling;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    /// <summary>Everything the command menu needs to know to draw itself.</summary>
    public struct CommandMenuContext
    {
        public SkillData basicAttack;
        public IReadOnlyList<SkillData> skills;
        public Func<SkillData, bool> canUseSkill;
        public Func<SkillData, bool> isEmpowered;
        public IReadOnlyList<ItemData> items;
        public Func<ItemData, int> itemCount;
        public Func<ItemData, bool> canUseItem;
        public int energy;
    }

    /// <summary>
    /// Builds and drives the portrait combat UI. Pure presentation: it raises events and never changes combat state.
    ///  TOP: enemy name, HP, stagger, status, combo pips.
    ///  LOWER MIDDLE: feedback text, counter bonus, player HP + energy.
    ///  BOTTOM: dodge buttons (enemy phase) OR Item / Attack / Skill (player phase).
    /// </summary>
    public class CombatUIManager : MonoBehaviour
    {
        public event Action AttackChosen;
        public event Action<SkillData> SkillChosen;
        public event Action<ItemData> ItemChosen;
        public event Action<int> StartRequested;               // difficulty index
        public event Action CampRequested;
        public event Action TrainingRequested;
        public event Action PauseRequested, ResumeRequested, LeaveRequested;
        public event Action CycleIndicatorsRequested;
        public event Action PrimaryResultAction;
        public event Action SecondaryResultAction;
        public event Action MenuMoved;
        public event Action MenuDenied;

        public Canvas Canvas { get; private set; }
        public Image FlashImage { get; private set; }

        private RectTransform safeRoot;
        private Text enemyName, enemyTier, enemyStatus, banner, feedback, counterInfo, menuInfo, debugHint, playerStatus;
        private UIBar enemyHp, enemyStagger, playerHp, playerEnergy;
        private RectTransform pipRow;
        private readonly List<Image> pips = new List<Image>();
        private RectTransform dodgePanel, commandPanel, commandButtons;
        private PressButton dodgeLeft, dodgeBack, dodgeRight;
        private readonly List<PressButton> menuButtons = new List<PressButton>();
        private readonly List<Action> menuActions = new List<Action>();
        private readonly List<string> menuDescriptions = new List<string>();
        private int menuFocus;
        private int menuCols = 3;
        private readonly List<Image> phaseMarks = new List<Image>();
        private enum MenuMode { Hidden, Main, Skills, Items }
        private MenuMode mode = MenuMode.Hidden;
        private CommandMenuContext menuContext;

        private float bannerTime, bannerDuration, feedbackTime, feedbackDuration;
        private float feedbackScale = 1f;

        // Overlays
        private RectTransform startOverlay, resultOverlay;
        private Text startDifficultyText, startIndicatorText, resultTitle, resultBody;
        private PressButton resultPrimary, resultSecondary;
        private readonly List<PressButton> difficultyButtons = new List<PressButton>();
        private int startDifficulty;
        private int startFocusRow;
        private PressButton startIndicatorButton, startButton;
        private RectTransform campButton;
        private Func<int, string> difficultyName;

        public bool StartScreenOpen => startOverlay != null && startOverlay.gameObject.activeSelf;
        public bool ResultScreenOpen => resultOverlay != null && resultOverlay.gameObject.activeSelf;
        public bool MenuOpen => mode != MenuMode.Hidden;

        public void Build(Camera cam, PlayerInputHandler input)
        {
            // ---------- Canvas ----------
            var canvasGo = new GameObject("CombatCanvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.AddComponent<Canvas>();
            Canvas.renderMode = RenderMode.ScreenSpaceCamera;
            Canvas.worldCamera = cam;
            Canvas.planeDistance = 5f;
            Canvas.sortingOrder = 1000; // above every world sprite (characters 100-450, effects 500-600)
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f; // portrait: match width
            canvasGo.AddComponent<GraphicRaycaster>();

            safeRoot = UIFactory.Stretch("SafeArea", canvasGo.transform);
            var fitter = safeRoot.gameObject.AddComponent<SafeAreaFitter>();
            fitter.viewCamera = cam;

            BuildTop();
            BuildMiddle();
            BuildBottom(input);
            BuildStartOverlay();
            BuildResultOverlay();
            BuildLesson();
            BuildPause();

            FlashImage = UIFactory.Image("ScreenFlash", canvasGo.transform, new Color(1, 1, 1, 0));
            FlashImage.enabled = false;
        }

        // =====================================================================
        // Layout
        // =====================================================================

        private void BuildTop()
        {
            var top = UIFactory.Rect("Top", safeRoot, new Vector2(0, 1), new Vector2(1, 1), new Vector2(40, -310), new Vector2(-40, -20));
            UIFactory.Image("Shade", top, new Color(0, 0, 0, 0.25f));

            enemyName = UIFactory.Text("EnemyName", top, "", 64, new Color(0.96f, 0.92f, 0.85f), TextAnchor.MiddleRight);
            Place(enemyName.rectTransform, 1, 1, -100, -10, 20, -20);

            enemyTier = UIFactory.Text("Tier", top, "", 34, new Color(0.85f, 0.7f, 0.45f), TextAnchor.MiddleLeft);
            Place(enemyTier.rectTransform, 1, 1, -100, -10, 20, -20);

            var hpHolder = UIFactory.Stretch("EnemyHp", top);
            Place(hpHolder, 1, 1, -160, -108, 20, -20);
            enemyHp = UIBar.Create("Bar", hpHolder, new Color(0.62f, 0.06f, 0.08f), new Color(0.12f, 0.03f, 0.03f), "{0} / {1}", 30);

            var stHolder = UIFactory.Stretch("EnemyStagger", top);
            Place(stHolder, 1, 1, -192, -168, 20, -20);
            enemyStagger = UIBar.Create("Bar", stHolder, new Color(0.95f, 0.6f, 0.15f), new Color(0.12f, 0.08f, 0.02f), null, 20);

            var stLabel = UIFactory.Text("StaggerLabel", top, "STAGGER", 22, new Color(0.9f, 0.75f, 0.5f), TextAnchor.MiddleLeft);
            Place(stLabel.rectTransform, 1, 1, -228, -196, 24, -20);

            enemyStatus = UIFactory.Text("Status", top, "", 36, new Color(1f, 0.75f, 0.3f), TextAnchor.MiddleRight);
            Place(enemyStatus.rectTransform, 1, 1, -238, -194, 20, -20);

            pipRow = UIFactory.Rect("ComboPips", top, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(-300, -290), new Vector2(300, -250));

            debugHint = UIFactory.Text("DebugHint", safeRoot, "F1 debug", 22, new Color(1, 1, 1, 0.35f), TextAnchor.UpperLeft, false);
            Place(debugHint.rectTransform, 1, 1, -360, -320, 46, -20);
        }

        private void BuildMiddle()
        {
            var bannerRt = UIFactory.Rect("Banner", safeRoot, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(0, -70), new Vector2(0, 70));
            var stripe = UIFactory.Image("Stripe", bannerRt, new Color(0, 0, 0, 0.55f));
            banner = UIFactory.Text("Text", bannerRt, "", 84, new Color(1f, 0.92f, 0.75f));
            banner.fontStyle = FontStyle.Bold;
            bannerRt.gameObject.SetActive(false);
            stripe.raycastTarget = false;

            var fbRt = UIFactory.Rect("Feedback", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 560), new Vector2(0, 700));
            feedback = UIFactory.Text("Text", fbRt, "", 92, Color.white);
            feedback.fontStyle = FontStyle.Bold;
            var shadow = feedback.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0, 0, 0, 0.9f);
            shadow.effectDistance = new Vector2(6, -6);

            var ciRt = UIFactory.Rect("CounterInfo", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(40, 485), new Vector2(-40, 540));
            counterInfo = UIFactory.Text("Text", ciRt, "", 34, new Color(1f, 0.85f, 0.4f));

            var psRt = UIFactory.Rect("PlayerStatus", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 584), new Vector2(-60, 622));
            playerStatus = UIFactory.Text("Text", psRt, "", 30, Color.white, TextAnchor.MiddleLeft);

            var hpRt = UIFactory.Rect("PlayerHp", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 430), new Vector2(-60, 478));
            playerHp = UIBar.Create("Bar", hpRt, new Color(0.35f, 0.72f, 0.2f), new Color(0.05f, 0.12f, 0.03f), "HP {0} / {1}", 30);
            var enRt = UIFactory.Rect("PlayerEnergy", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(60, 392), new Vector2(-60, 424));
            playerEnergy = UIBar.Create("Bar", enRt, new Color(0.25f, 0.65f, 1f), new Color(0.03f, 0.07f, 0.14f), "EP {0} / {1}", 24);
        }

        private void BuildBottom(PlayerInputHandler input)
        {
            var bottom = UIFactory.Rect("Bottom", safeRoot, new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 0), new Vector2(0, 380));
            UIFactory.Image("Back", bottom, new Color(0.04f, 0.04f, 0.05f, 0.92f));

            // ---- Dodge controls (also the iOS touch controls) ----
            dodgePanel = UIFactory.Stretch("DodgePanel", bottom);
            var leftRt = UIFactory.Rect("L", dodgePanel, new Vector2(0, 0), new Vector2(1 / 3f, 1), new Vector2(12, 16), new Vector2(-6, -16));
            var backRt = UIFactory.Rect("B", dodgePanel, new Vector2(1 / 3f, 0), new Vector2(2 / 3f, 1), new Vector2(6, 16), new Vector2(-6, -16));
            var rightRt = UIFactory.Rect("R", dodgePanel, new Vector2(2 / 3f, 0), new Vector2(1, 1), new Vector2(6, 16), new Vector2(-12, -16));
            dodgeLeft = UIFactory.Button("DodgeLeft", leftRt, "<<\nDODGE\n<size=30>[A]</size>", 52, () => input.RaiseDodge(DodgeDirection.Left), fireOnDown: true);
            dodgeBack = UIFactory.Button("Backstep", backRt, "vv\nBACK\n<size=30>[S]</size>", 52, () => input.RaiseDodge(DodgeDirection.Back), fireOnDown: true);
            dodgeRight = UIFactory.Button("DodgeRight", rightRt, ">>\nDODGE\n<size=30>[D]</size>", 52, () => input.RaiseDodge(DodgeDirection.Right), fireOnDown: true);

            // ---- Command menu ----
            commandPanel = UIFactory.Stretch("CommandPanel", bottom);
            var infoRt = UIFactory.Rect("Info", commandPanel, new Vector2(0, 1), new Vector2(1, 1), new Vector2(30, -70), new Vector2(-30, -6));
            menuInfo = UIFactory.Text("Text", infoRt, "", 30, new Color(0.85f, 0.82f, 0.75f));
            commandButtons = UIFactory.Rect("Buttons", commandPanel, Vector2.zero, Vector2.one, new Vector2(0, 0), new Vector2(0, -72));
            commandPanel.gameObject.SetActive(false);
        }

        private void BuildStartOverlay()
        {
            startOverlay = UIFactory.Stretch("StartOverlay", safeRoot);
            UIFactory.Image("Dim", startOverlay, new Color(0.02f, 0.02f, 0.04f, 0.96f), raycast: true);

            var title = UIFactory.Text("Title", startOverlay, "DODGE\n<size=70>&</size>\nCOUNTER", 120, new Color(0.95f, 0.88f, 0.7f));
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 1, 1, -620, -180, 40, -40);

            var sub = UIFactory.Text("Sub", startOverlay, "Read the enemy.  Pick the direction.  Hit the timing.\nSurvive the combo - then counterattack.", 34, new Color(0.8f, 0.78f, 0.72f));
            Place(sub.rectTransform, 1, 1, -760, -630, 40, -40);

            var diffLabel = UIFactory.Text("DiffLabel", startOverlay, "DIFFICULTY", 34, new Color(0.85f, 0.7f, 0.45f));
            Place(diffLabel.rectTransform, 0.5f, 0.5f, 170, 230, 40, -40);
            for (int i = 0; i < 3; i++)
            {
                int idx = i;
                var rt = UIFactory.Rect("Diff" + i, startOverlay, new Vector2(i / 3f, 0.5f), new Vector2((i + 1) / 3f, 0.5f), new Vector2(i == 0 ? 60 : 10, 50), new Vector2(i == 2 ? -60 : -10, 160));
                var b = UIFactory.Button("Diff", rt, "", 44, () => { SelectDifficulty(idx); startFocusRow = 0; RefreshStart(); });
                difficultyButtons.Add(b);
            }
            startDifficultyText = UIFactory.Text("DiffDesc", startOverlay, "", 28, new Color(0.8f, 0.8f, 0.8f));
            Place(startDifficultyText.rectTransform, 0.5f, 0.5f, -30, 40, 40, -40);

            var indRt = UIFactory.Rect("Indicators", startOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-330, -180), new Vector2(330, -70));
            startIndicatorButton = UIFactory.Button("IndicatorButton", indRt, "", 36, () => { CycleIndicatorsRequested?.Invoke(); startFocusRow = 1; RefreshStart(); });
            startIndicatorText = startIndicatorButton.Label;

            var startRt = UIFactory.Rect("Start", startOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-260, -380), new Vector2(260, -230));
            startButton = UIFactory.Button("StartButton", startRt, "START", 64, () => StartRequested?.Invoke(startDifficulty));

            campButton = UIFactory.Rect("Camp", startOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-480, -500), new Vector2(-10, -405));
            UIFactory.Button("CampButton", campButton, "Back to Camp", 38, () => CampRequested?.Invoke());
            campButton.gameObject.SetActive(false);
            var trainingRt = UIFactory.Rect("Training", startOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(10, -500), new Vector2(480, -405));
            UIFactory.Button("TrainingButton", trainingRt, "How to Fight", 38, () => TrainingRequested?.Invoke());

            var help = UIFactory.Text("Help", startOverlay,
                "ENEMY TURN:  A = dodge left   D = dodge right   S = backstep\n" +
                "Dodge AWAY from the cocked fist - or press TOWARD it on the impact to PARRY (tight timing!).\nBackstep big, low or grabbing attacks.  Enemy leans BACK and taunts = feint, don't move.\nTrust the GLOWING fist: a switch punch shows the wrong one first.\n" +
                "YOUR TURN:  arrows / mouse / 1-6, Enter to confirm, Esc to go back     M = music", 28, new Color(0.75f, 0.75f, 0.72f));
            Place(help.rectTransform, 0, 0, 60, 330, 50, -50);
            startOverlay.gameObject.SetActive(false);
        }

        private void BuildResultOverlay()
        {
            resultOverlay = UIFactory.Stretch("ResultOverlay", safeRoot);
            UIFactory.Image("Dim", resultOverlay, new Color(0, 0, 0, 0.7f), raycast: true);
            resultTitle = UIFactory.Text("Title", resultOverlay, "", 110, Color.white);
            resultTitle.fontStyle = FontStyle.Bold;
            Place(resultTitle.rectTransform, 0.5f, 0.5f, 250, 450, 40, -40);
            resultBody = UIFactory.Text("Body", resultOverlay, "", 36, new Color(0.88f, 0.86f, 0.8f));
            Place(resultBody.rectTransform, 0.5f, 0.5f, -120, 240, 60, -60);
            var pRt = UIFactory.Rect("Primary", resultOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, -300), new Vector2(280, -170));
            resultPrimary = UIFactory.Button("Primary", pRt, "", 52, () => PrimaryResultAction?.Invoke());
            var sRt = UIFactory.Rect("Secondary", resultOverlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-220, -430), new Vector2(220, -330));
            resultSecondary = UIFactory.Button("Secondary", sRt, "", 38, () => SecondaryResultAction?.Invoke());
            resultOverlay.gameObject.SetActive(false);
        }

        /// <summary>Anchor horizontally stretched between vertical anchors (anchorY) with pixel offsets.</summary>
        private static void Place(RectTransform rt, float anchorYMin, float anchorYMax, float yMin, float yMax, float left, float right)
        {
            rt.anchorMin = new Vector2(0, anchorYMin);
            rt.anchorMax = new Vector2(1, anchorYMax);
            rt.offsetMin = new Vector2(left, yMin);
            rt.offsetMax = new Vector2(right, yMax);
        }

        // =====================================================================
        // HUD updates
        // =====================================================================

        public void SetEnemy(EnemyData data, int hp, int maxHp, int stagger, int maxStagger)
        {
            enemyName.text = data.enemyName;
            enemyTier.text = data.tier == EnemyTier.Normal ? "" : data.tier.ToString().ToUpperInvariant();
            enemyTier.color = data.tier == EnemyTier.Boss ? new Color(1f, 0.35f, 0.3f) : new Color(0.85f, 0.7f, 0.45f);
            enemyTierBase = enemyTier.text;
            enemyHp.Set(hp, maxHp, true);
            enemyStagger.Set(stagger, maxStagger, true);
            enemyStatus.text = "";
        }

        private string enemyTierBase = "";

        public void SetEnemyPhase(EnemyData data, int phaseIndex)
        {
            enemyTier.text = enemyTierBase + (phaseIndex > 0 ? "\n<size=26>PHASE " + (phaseIndex + 1) + " / " + (data.phases.Count + 1) + "</size>" : "");
        }

        /// <summary>Ticks on the enemy HP bar where a new phase begins.</summary>
        public void SetPhaseMarks(IReadOnlyList<float> fractions)
        {
            foreach (var m in phaseMarks) Destroy(m.gameObject);
            phaseMarks.Clear();
            foreach (float f in fractions)
            {
                var img = UIFactory.Image("PhaseMark", enemyHp.transform, new Color(1f, 0.85f, 0.5f, 0.9f));
                img.rectTransform.anchorMin = new Vector2(f, 0f);
                img.rectTransform.anchorMax = new Vector2(f, 1f);
                img.rectTransform.offsetMin = new Vector2(-2f, 0f);
                img.rectTransform.offsetMax = new Vector2(2f, 0f);
                phaseMarks.Add(img);
            }
        }

        public void SetPlayerStatus(string text) => playerStatus.text = text;
        public void SetEnemyHp(int hp, int max) => enemyHp.Set(hp, max);
        public void SetEnemyStagger(int value, int max) => enemyStagger.Set(value, max);
        public void SetEnemyStatus(string text) => enemyStatus.text = text;
        public void SetPlayerHp(int hp, int max, bool instant = false) => playerHp.Set(hp, max, instant);
        public void SetPlayerEnergy(int ep, int max, bool instant = false) => playerEnergy.Set(ep, max, instant);
        public void SetCounterInfo(string text) => counterInfo.text = text;
        public void SetDebugHint(string text) => debugHint.text = text;

        public void SetComboPips(int count)
        {
            foreach (var p in pips) Destroy(p.gameObject);
            pips.Clear();
            const float size = 34f, gap = 14f;
            float total = count * size + (count - 1) * gap;
            for (int i = 0; i < count; i++)
            {
                var rt = UIFactory.Rect("Pip" + i, pipRow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
                rt.sizeDelta = new Vector2(size, size);
                rt.anchoredPosition = new Vector2(-total / 2f + size / 2f + i * (size + gap), 0);
                var img = rt.gameObject.AddComponent<Image>();
                img.sprite = Presentation.ProceduralSprites.Circle;
                img.color = new Color(1, 1, 1, 0.25f);
                img.raycastTarget = false;
                pips.Add(img);
            }
        }

        public void HighlightPip(int index)
        {
            for (int i = 0; i < pips.Count; i++)
                if (i == index) { pips[i].color = new Color(1f, 0.9f, 0.6f, 0.9f); pips[i].rectTransform.localScale = Vector3.one * 1.3f; }
        }

        public void SetPipResult(int index, DodgeResult result)
        {
            if (index < 0 || index >= pips.Count) return;
            Color c;
            switch (result)
            {
                case DodgeResult.Perfect: c = new Color(1f, 0.82f, 0.2f); break;
                case DodgeResult.Normal: c = new Color(0.85f, 0.95f, 1f); break;
                case DodgeResult.FeintRead: c = new Color(0.5f, 0.8f, 1f); break;
                case DodgeResult.Parry: c = new Color(1f, 0.55f, 0.1f); break;
                default: c = new Color(0.9f, 0.15f, 0.12f); break;
            }
            pips[index].color = c;
            pips[index].rectTransform.localScale = Vector3.one;
        }

        public void ShowBanner(string text, float duration, Color color)
        {
            banner.text = text;
            banner.color = color;
            bannerTime = 0f;
            bannerDuration = duration;
            banner.transform.parent.gameObject.SetActive(true);
        }

        public void ShowFeedback(string text, Color color, float scale = 1f, float duration = 0.8f)
        {
            feedback.text = text;
            feedback.color = color;
            feedbackTime = 0f;
            feedbackDuration = duration;
            feedbackScale = scale;
        }

        public void ShowDodgeControls(bool visible)
        {
            dodgePanel.gameObject.SetActive(visible);
        }

        public void FlashDodgeButton(DodgeDirection dir)
        {
            switch (dir)
            {
                case DodgeDirection.Left: dodgeLeft.Pulse(); break;
                case DodgeDirection.Right: dodgeRight.Pulse(); break;
                case DodgeDirection.Back: dodgeBack.Pulse(); break;
            }
        }

        public void SetDodgeInteractable(bool value)
        {
            dodgeLeft.SetInteractable(value);
            dodgeBack.SetInteractable(value);
            dodgeRight.SetInteractable(value);
        }

        private void Update()
        {
            if (PauseOpen) return; // banners and callouts wait too
            float dt = Time.unscaledDeltaTime;
            if (banner.transform.parent.gameObject.activeSelf)
            {
                bannerTime += dt;
                float k = bannerTime / Mathf.Max(0.01f, bannerDuration);
                float a = k < 0.15f ? k / 0.15f : k > 0.75f ? 1f - (k - 0.75f) / 0.25f : 1f;
                var c = banner.color; c.a = Mathf.Clamp01(a); banner.color = c;
                banner.transform.localScale = new Vector3(1f, Mathf.Lerp(0.2f, 1f, Mathf.Clamp01(k / 0.12f)), 1f);
                if (k >= 1f) banner.transform.parent.gameObject.SetActive(false);
            }

            if (feedbackTime < feedbackDuration)
            {
                feedbackTime += dt;
                float k = feedbackTime / feedbackDuration;
                float pop = k < 0.1f ? Mathf.Lerp(1.6f, 1f, k / 0.1f) : 1f;
                feedback.transform.localScale = Vector3.one * pop * feedbackScale;
                var c = feedback.color; c.a = k > 0.65f ? 1f - (k - 0.65f) / 0.35f : 1f; feedback.color = c;
            }
            else if (feedback.text.Length > 0)
            {
                feedback.text = "";
            }
        }

        // =====================================================================
        // Command menu
        // =====================================================================

        public void ShowCommandMenu(CommandMenuContext context)
        {
            menuContext = context;
            ShowDodgeControls(false);
            commandPanel.gameObject.SetActive(true);
            OpenMain(1);
        }

        public void HideCommandMenu()
        {
            mode = MenuMode.Hidden;
            commandPanel.gameObject.SetActive(false);
        }

        private void OpenMain(int focus)
        {
            mode = MenuMode.Main;
            menuCols = 3;
            ClearMenu();
            AddMenuButton(0, 0, 3, 1, "Item", "Use a consumable. Ends your turn.", () => OpenItems(), true);
            bool empowered = menuContext.isEmpowered != null && menuContext.isEmpowered(menuContext.basicAttack);
            AddMenuButton(1, 0, 3, 1, empowered ? "<color=#FFD24A>Attack</color>" : "Attack",
                empowered ? "RIPOSTE! Counter Chance: basic attack deals bonus damage." : menuContext.basicAttack.description,
                () => AttackChosen?.Invoke(), true);
            AddMenuButton(2, 0, 3, 1, "Skill", "Spend energy on a special technique.", () => OpenSkills(), true);
            SetFocus(focus);
        }

        private void OpenSkills()
        {
            mode = MenuMode.Skills;
            menuCols = menuContext.skills.Count > 4 ? 3 : 2;
            ClearMenu();
            var skills = menuContext.skills;
            for (int i = 0; i < skills.Count && i < menuCols * 2; i++)
            {
                var s = skills[i];
                bool can = menuContext.canUseSkill(s);
                bool emp = menuContext.isEmpowered != null && menuContext.isEmpowered(s);
                string name = emp ? "<color=#FFD24A>" + s.skillName + "</color>" : s.skillName;
                string desc = s.description + (emp ? "  <color=#FFD24A>EMPOWERED!</color>" : "");
                AddMenuButton(i % menuCols, i / menuCols, menuCols, 3, name + "\n<size=28>" + s.energyCost + " EP</size>", desc,
                    () => SkillChosen?.Invoke(s), can);
            }
            AddBackRow();
            SetFocus(0);
        }

        private void OpenItems()
        {
            mode = MenuMode.Items;
            menuCols = 2;
            ClearMenu();
            var items = menuContext.items;
            for (int i = 0; i < items.Count && i < 4; i++)
            {
                var it = items[i];
                int count = menuContext.itemCount(it);
                bool can = menuContext.canUseItem(it);
                AddMenuButton(i % 2, i / 2, 2, 3, it.itemName + "\n<size=28>x" + count + "</size>", it.description,
                    () => ItemChosen?.Invoke(it), can);
            }
            AddBackRow();
            SetFocus(0);
        }

        private void AddBackRow()
        {
            // Pad to a full row so "Back" sits in its own row.
            while (menuButtons.Count % menuCols != 0) { menuButtons.Add(null); menuActions.Add(null); menuDescriptions.Add(""); }
            var rt = UIFactory.Rect("Back", commandButtons, new Vector2(0, 0), new Vector2(1, 0), new Vector2(14, 10), new Vector2(-14, 80));
            var b = UIFactory.Button("BackButton", rt, "Back  <size=26>[Esc]</size>", 36, () => GoBack());
            menuButtons.Add(b);
            menuActions.Add(() => GoBack());
            menuDescriptions.Add("Return to the command menu.");
            while (menuButtons.Count % menuCols != 0) { menuButtons.Add(null); menuActions.Add(null); menuDescriptions.Add(""); }
        }

        private void AddMenuButton(int col, int row, int cols, int rows, string label, string description, Action action, bool interactable)
        {
            // rows: main menu uses one full-height row; submenus use 2 rows above a back bar.
            Vector2 aMin, aMax, oMin, oMax;
            if (rows == 1)
            {
                aMin = new Vector2((float)col / cols, 0);
                aMax = new Vector2((float)(col + 1) / cols, 1);
                oMin = new Vector2(col == 0 ? 12 : 6, 16);
                oMax = new Vector2(col == cols - 1 ? -12 : -6, -4);
            }
            else
            {
                float rowH = 1f / 2f;
                aMin = new Vector2((float)col / cols, 1f - (row + 1) * rowH);
                aMax = new Vector2((float)(col + 1) / cols, 1f - row * rowH);
                oMin = new Vector2(col == 0 ? 14 : 6, row == 1 ? 94 : 50);
                oMax = new Vector2(col == cols - 1 ? -14 : -6, row == 1 ? 40 : -4);
            }
            var rt = UIFactory.Rect("Cmd", commandButtons, aMin, aMax, oMin, oMax);
            var b = UIFactory.Button("Button", rt, label, rows == 1 ? 60 : cols == 3 ? 34 : 40, null);
            int index = menuButtons.Count;
            b.SetAction(() =>
            {
                SetFocus(index);
                if (!b.Interactable) { MenuDenied?.Invoke(); return; }
                action();
            });
            b.Hovered += () => SetFocus(index, false);
            b.SetInteractable(interactable);
            menuButtons.Add(b);
            menuActions.Add(() =>
            {
                if (!b.Interactable) { MenuDenied?.Invoke(); return; }
                b.Pulse();
                action();
            });
            menuDescriptions.Add(description);
        }

        private void ClearMenu()
        {
            foreach (var b in menuButtons) if (b != null) Destroy(b.transform.parent.gameObject);
            menuButtons.Clear();
            menuActions.Clear();
            menuDescriptions.Clear();
        }

        private void SetFocus(int index, bool sound = true)
        {
            if (menuButtons.Count == 0) return;
            index = Mathf.Clamp(index, 0, menuButtons.Count - 1);
            if (menuButtons[index] == null) return;
            if (sound && index != menuFocus) MenuMoved?.Invoke();
            menuFocus = index;
            for (int i = 0; i < menuButtons.Count; i++) if (menuButtons[i] != null) menuButtons[i].SetFocused(i == menuFocus);
            menuInfo.text = menuDescriptions[menuFocus];
        }

        private void MoveFocus(int dx, int dy)
        {
            int cols = menuCols;
            int idx = menuFocus;
            for (int guard = 0; guard < 8; guard++)
            {
                if (dx != 0)
                {
                    int row = idx / cols, col = idx % cols;
                    col = (col + dx + cols) % cols;
                    idx = row * cols + col;
                }
                if (dy != 0) idx = (idx + dy * cols + menuButtons.Count) % menuButtons.Count;
                if (idx >= 0 && idx < menuButtons.Count && menuButtons[idx] != null) break;
            }
            SetFocus(idx);
        }

        private bool GoBack()
        {
            if (mode == MenuMode.Skills) OpenMain(2);
            else if (mode == MenuMode.Items) OpenMain(0);
            else return false;
            return true;
        }

        // ---- Keyboard routing (called by CombatManager during the player phase / overlays) ----

        public bool HandleDirection(InputAction4 dir)
        {
            if (StartScreenOpen) { StartDirection(dir); return true; }
            if (!MenuOpen) return false;
            switch (dir)
            {
                case InputAction4.Left: MoveFocus(-1, 0); break;
                case InputAction4.Right: MoveFocus(1, 0); break;
                case InputAction4.Up: if (mode != MenuMode.Main) MoveFocus(0, -1); break;
                case InputAction4.Down: if (mode != MenuMode.Main) MoveFocus(0, 1); break;
            }
            return true;
        }

        public bool HandleConfirm()
        {
            if (StartScreenOpen)
            {
                if (startFocusRow == 1) { CycleIndicatorsRequested?.Invoke(); RefreshStart(); }
                else StartRequested?.Invoke(startDifficulty);
                return true;
            }
            if (ResultScreenOpen) { resultPrimary.Pulse(); PrimaryResultAction?.Invoke(); return true; }
            if (LessonOpen) { lessonAction?.Invoke(); return true; }
            if (!MenuOpen || menuFocus >= menuActions.Count || menuActions[menuFocus] == null) return false;
            menuActions[menuFocus]();
            return true;
        }

        public bool HandleBack()
        {
            if (StartScreenOpen && campButton.gameObject.activeSelf) { CampRequested?.Invoke(); return true; }
            if (ResultScreenOpen && resultSecondary.transform.parent.gameObject.activeSelf) { SecondaryResultAction?.Invoke(); return true; }
            return MenuOpen && GoBack();
        }

        public bool HandleNumber(int n)
        {
            if (StartScreenOpen) { SelectDifficulty(n - 1); RefreshStart(); return true; }
            if (!MenuOpen) return false;
            int idx = n - 1;
            if (mode == MenuMode.Main) { if (idx < 3) { SetFocus(idx); menuActions[idx](); } return true; }
            if (idx < menuButtons.Count && menuButtons[idx] != null && idx < menuCols * 2) { SetFocus(idx); menuActions[idx](); }
            return true;
        }

        // =====================================================================
        // Overlays
        // =====================================================================

        public void ShowStartScreen(int difficultyIndex, Func<int, string> nameOf, IndicatorMode indicators)
        {
            difficultyName = nameOf;
            startDifficulty = difficultyIndex;
            startFocusRow = 2;
            startOverlay.gameObject.SetActive(true);
            ShowDodgeControls(false);
            HideCommandMenu();
            SetIndicatorLabel(indicators);
            RefreshStart();
        }

        public void SetCampButtonVisible(bool value) => campButton.gameObject.SetActive(value);

        public void HideStartScreen() => startOverlay.gameObject.SetActive(false);

        public void SetIndicatorLabel(IndicatorMode mode)
        {
            string desc = mode == IndicatorMode.Off ? "Off (read the body language)" : mode == IndicatorMode.Subtle ? "Subtle" : "Strong (accessibility)";
            startIndicatorText.text = "Attack indicators: " + desc;
        }

        private void SelectDifficulty(int i)
        {
            startDifficulty = Mathf.Clamp(i, 0, 2);
        }

        private void StartDirection(InputAction4 dir)
        {
            if (dir == InputAction4.Up) startFocusRow = Mathf.Max(0, startFocusRow - 1);
            else if (dir == InputAction4.Down) startFocusRow = Mathf.Min(2, startFocusRow + 1);
            else if (startFocusRow == 0) SelectDifficulty(startDifficulty + (dir == InputAction4.Left ? -1 : 1));
            else if (startFocusRow == 1) CycleIndicatorsRequested?.Invoke();
            MenuMoved?.Invoke();
            RefreshStart();
        }

        private void RefreshStart()
        {
            string[] desc =
            {
                "Longer wind-ups, wide timing windows, gentle damage.",
                "The intended experience. Balanced windows and damage.",
                "Short wind-ups, narrow windows, longer combos."
            };
            for (int i = 0; i < difficultyButtons.Count; i++)
            {
                string n = difficultyName != null ? difficultyName(i) : i.ToString();
                difficultyButtons[i].Label.text = i == startDifficulty ? "<color=#FFD24A>" + n + "</color>" : n;
                difficultyButtons[i].SetFocused(i == startDifficulty && startFocusRow == 0);
            }
            startDifficultyText.text = desc[Mathf.Clamp(startDifficulty, 0, 2)];
            startIndicatorButton.SetFocused(startFocusRow == 1);
            startButton.SetFocused(startFocusRow == 2);
        }

        public void ShowResult(string title, Color titleColor, string body, string primaryLabel, string secondaryLabel)
        {
            HideCommandMenu();
            ShowDodgeControls(false);
            resultOverlay.gameObject.SetActive(true);
            resultTitle.text = title;
            resultTitle.color = titleColor;
            resultBody.text = body;
            resultPrimary.Label.text = primaryLabel + "  <size=30>[Enter]</size>";
            resultPrimary.SetFocused(true);
            resultSecondary.gameObject.transform.parent.gameObject.SetActive(!string.IsNullOrEmpty(secondaryLabel));
            resultSecondary.Label.text = secondaryLabel + "  <size=24>[Esc]</size>";
        }

        public void HideResult() => resultOverlay.gameObject.SetActive(false);

        // ---- Training card ----

        private RectTransform lessonOverlay;
        private Text lessonStep, lessonTitle, lessonBody;
        private PressButton lessonButton;
        private Action lessonAction;

        public bool LessonOpen => lessonOverlay.gameObject.activeSelf;

        private void BuildLesson()
        {
            lessonOverlay = UIFactory.Stretch("LessonOverlay", safeRoot);
            UIFactory.Image("Dim", lessonOverlay, new Color(0, 0, 0, 0.6f), raycast: true);
            var card = UIFactory.Rect("Card", lessonOverlay, new Vector2(0, 0.5f), new Vector2(1, 0.5f), new Vector2(50, -330), new Vector2(-50, 330));
            UIFactory.Image("Back", card, new Color(0.05f, 0.05f, 0.06f, 0.96f));
            lessonStep = UIFactory.Text("Step", card, "", 30, new Color(0.85f, 0.7f, 0.45f));
            Place(lessonStep.rectTransform, 1, 1, -90, -30, 40, -40);
            lessonTitle = UIFactory.Text("Title", card, "", 68, new Color(0.96f, 0.92f, 0.85f));
            lessonTitle.fontStyle = FontStyle.Bold;
            Place(lessonTitle.rectTransform, 1, 1, -190, -90, 40, -40);
            lessonBody = UIFactory.Text("Body", card, "", 38, new Color(0.88f, 0.86f, 0.8f));
            Place(lessonBody.rectTransform, 0, 1, 190, -200, 50, -50);
            var rt = UIFactory.Rect("Go", card, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-260, 40), new Vector2(260, 165));
            lessonButton = UIFactory.Button("LessonButton", rt, "", 50, () => lessonAction?.Invoke());
            lessonButton.SetFocused(true);
            lessonOverlay.gameObject.SetActive(false);
        }

        public void ShowLesson(string step, string title, string body, string button, Action onButton)
        {
            lessonStep.text = step;
            lessonTitle.text = title;
            lessonBody.text = body;
            lessonButton.Label.text = button;
            lessonAction = onButton;
            lessonOverlay.gameObject.SetActive(true);
        }

        public void HideLesson() => lessonOverlay.gameObject.SetActive(false);

        // ---- Pause ----

        private RectTransform pauseButton, pauseOverlay, pauseMenu;
        private Text pauseNote, pauseCount;
        private Image pauseDim;
        private PressButton leaveButton;

        public bool PauseOpen => pauseOverlay.gameObject.activeSelf;

        private void BuildPause()
        {
            pauseButton = UIFactory.Rect("PauseHolder", safeRoot, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-150, -440), new Vector2(-40, -330));
            UIFactory.Button("PauseButton", pauseButton, "II", 48, () => PauseRequested?.Invoke());
            pauseButton.gameObject.SetActive(false);

            pauseOverlay = UIFactory.Stretch("PauseOverlay", safeRoot);
            pauseDim = UIFactory.Image("Dim", pauseOverlay, new Color(0, 0, 0, 0.72f), raycast: true);
            pauseCount = UIFactory.Text("Count", pauseOverlay, "", 260, new Color(1f, 0.85f, 0.4f));
            pauseCount.fontStyle = FontStyle.Bold;
            pauseMenu = UIFactory.Stretch("Menu", pauseOverlay);
            var title = UIFactory.Text("Title", pauseMenu, "PAUSED", 110, new Color(0.96f, 0.92f, 0.85f));
            title.fontStyle = FontStyle.Bold;
            Place(title.rectTransform, 0.5f, 0.5f, 200, 350, 40, -40);
            var resume = UIFactory.Rect("Resume", pauseMenu, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, 20), new Vector2(280, 160));
            UIFactory.Button("ResumeButton", resume, "Resume", 56, () => ResumeRequested?.Invoke()).SetFocused(true);
            var leave = UIFactory.Rect("Leave", pauseMenu, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-280, -140), new Vector2(280, -20));
            leaveButton = UIFactory.Button("LeaveButton", leave, "", 42, () => LeaveRequested?.Invoke());
            pauseNote = UIFactory.Text("Note", pauseMenu, "", 32, new Color(0.8f, 0.78f, 0.72f));
            Place(pauseNote.rectTransform, 0.5f, 0.5f, -290, -170, 60, -60);
            pauseOverlay.gameObject.SetActive(false);
        }

        public void SetPauseButton(bool visible)
        {
            if (pauseButton.gameObject.activeSelf != visible) pauseButton.gameObject.SetActive(visible);
        }

        public void ShowPause(string leaveLabel, string note)
        {
            leaveButton.Label.text = leaveLabel;
            pauseNote.text = note;
            pauseCount.text = "";
            pauseDim.color = new Color(0, 0, 0, LessonOpen ? 0.95f : 0.72f);
            pauseMenu.gameObject.SetActive(true);
            pauseOverlay.gameObject.SetActive(true);
        }

        /// <summary>The fight is visible again but still frozen: time to find the buttons.</summary>
        public void ShowPauseCount(int count)
        {
            pauseMenu.gameObject.SetActive(false);
            pauseDim.color = new Color(0, 0, 0, 0.2f);
            pauseCount.text = count.ToString();
        }

        public void HidePause() => pauseOverlay.gameObject.SetActive(false);
    }
}
