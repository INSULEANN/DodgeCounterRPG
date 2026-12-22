using System.Collections.Generic;
using DodgeCounter.Combat;
using DodgeCounter.InputHandling;
using DodgeCounter.Meta;
using DodgeCounter.Presentation;
using UnityEngine;
using UnityEngine.UI;

namespace DodgeCounter.UI
{
    public enum MetaScreen { CreateCharacter, Camp, Quests, Combat, Run, Hero, Body, Shop, Profile, Map, Journal, Settings, Leaderboard, Account, Collection }

    /// <summary>
    /// Shows the RPG screens over the combat scene and moves between them:
    ///   first launch -> Create character -> Camp <-> Quests <-> Shop <-> Hero, Camp -> Profile, Map or Journal, any tab -> Settings -> Account, Leaderboard -> Account, Camp -> Run -> Camp or Quests, Camp -> Combat -> Camp
    /// Screens read GameProgress and call back here; they hold no game state.
    /// </summary>
    public class MetaUIManager : MonoBehaviour
    {
        /// <summary>Easy running pace, for the simulated source.</summary>
        public const float SimulatedStepsPerMinute = 160f;

        private const float ToastSeconds = 2.6f;

        private Camera cam;
        private MetaGameController meta;
        private CombatManager combat;
        private CombatUIManager combatUi;
        private PlayerInputHandler input;
        private AudioManager sfx;

        private Canvas canvas;
        private RectTransform toast;
        private CanvasGroup toastGroup;
        private Text toastText;
        private float toastTime = float.MaxValue, refreshTimer;
        private bool dirty;
        private int rewardsBeforeRun;
        private bool syncing, bodyAfterCreation;
        private MetaScreen beforeSettings, beforeBody, beforeAccount;
        private Vector2 insets = new Vector2(-1f, -1f);

        public GameProgress Progress => meta.Progress;
        public AccountService Accounts => meta.Account;
        public ReminderService Reminders => meta.Reminders;
        public bool SaveBelongsToAnotherAccount => meta.SaveBelongsToAnotherAccount;
        public MetaScreen Screen { get; private set; }
        public CharacterCreationScreen Creation { get; private set; }
        public CampScreen Camp { get; private set; }
        public QuestScreen Quests { get; private set; }
        public NavBar Nav { get; private set; }
        public string LastToast { get; private set; } = "";
        public RunScreen Run { get; private set; }
        public HeroScreen Hero { get; private set; }
        public BodyScreen Body { get; private set; }
        public ShopScreen Shop { get; private set; }
        public ProfileScreen ProfileCard { get; private set; }
        public MapScreen Map { get; private set; }
        public JournalScreen Journal { get; private set; }
        public SettingsScreen Settings { get; private set; }
        public LeaderboardScreen Ranking { get; private set; }
        public AccountScreen Account { get; private set; }
        public CollectionScreen Collection { get; private set; }

        public void Init(Camera viewCamera, MetaGameController controller, CombatManager combatManager, CombatUIManager combatUiManager,
            PlayerInputHandler inputHandler, AudioManager audioManager)
        {
            cam = viewCamera;
            meta = controller;
            combat = combatManager;
            combatUi = combatUiManager;
            input = inputHandler;
            sfx = audioManager;

            var go = new GameObject("MetaCanvas", typeof(RectTransform));
            go.transform.SetParent(transform, false);
            canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = cam;
            canvas.planeDistance = 4f;
            canvas.sortingOrder = 2000; // above the combat UI
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = 0f;
            go.AddComponent<GraphicRaycaster>();
            UIFactory.Image("Background", go.transform, PixelUI.Page, raycast: true);

            Creation = UIFactory.Stretch("CreateCharacter", go.transform).gameObject.AddComponent<CharacterCreationScreen>();
            Creation.Build(this);
            Camp = UIFactory.Stretch("Camp", go.transform).gameObject.AddComponent<CampScreen>();
            Camp.Build(this);
            Quests = UIFactory.Stretch("Quests", go.transform).gameObject.AddComponent<QuestScreen>();
            Quests.Build(this);
            Run = UIFactory.Stretch("Run", go.transform).gameObject.AddComponent<RunScreen>();
            Run.Build(this);
            Hero = UIFactory.Stretch("HeroScreen", go.transform).gameObject.AddComponent<HeroScreen>();
            Hero.Build(this);
            Body = UIFactory.Stretch("BodyScreen", go.transform).gameObject.AddComponent<BodyScreen>();
            Body.Build(this);
            Shop = UIFactory.Stretch("ShopScreen", go.transform).gameObject.AddComponent<ShopScreen>();
            Shop.Build(this);
            ProfileCard = UIFactory.Stretch("ProfileScreen", go.transform).gameObject.AddComponent<ProfileScreen>();
            ProfileCard.Build(this);
            Map = UIFactory.Stretch("MapScreen", go.transform).gameObject.AddComponent<MapScreen>();
            Map.Build(this);
            Journal = UIFactory.Stretch("JournalScreen", go.transform).gameObject.AddComponent<JournalScreen>();
            Journal.Build(this);
            Settings = UIFactory.Stretch("SettingsScreen", go.transform).gameObject.AddComponent<SettingsScreen>();
            Settings.Build(this, combat.Music, sfx, combat.Difficulty);
            Ranking = UIFactory.Stretch("LeaderboardScreen", go.transform).gameObject.AddComponent<LeaderboardScreen>();
            Ranking.Build(this);
            Account = UIFactory.Stretch("AccountScreen", go.transform).gameObject.AddComponent<AccountScreen>();
            Account.Build(this);
            Collection = UIFactory.Stretch("CollectionScreen", go.transform).gameObject.AddComponent<CollectionScreen>();
            Collection.Build(this);
            Nav = NavBar.Create(go.transform, this);
            BuildToast(go.transform);

            Progress.Changed += OnProgressChanged;
            Accounts.LinkOpened += OnAccountLink;
            combat.SetCampExit(ShowCamp);
            ApplyInsets();
            if (Progress.Run.State != RunState.Idle) ReturnToRun();
            else if (Progress.Profile.HasCharacter) ShowCamp();
            else Show(MetaScreen.CreateCharacter);
        }

        private void OnDestroy()
        {
            if (meta == null || meta.Progress == null) return;
            meta.Progress.Changed -= OnProgressChanged;
            Accounts.LinkOpened -= OnAccountLink;
        }

        private void OnProgressChanged() => dirty = true;

        private void LateUpdate()
        {
            if (meta == null) return;
            ApplyInsets();
            UpdateToast();
            if (!HasNav(Screen) && Screen != MetaScreen.Run) return;
            refreshTimer += Time.unscaledDeltaTime; // once a second also catches midnight
            if (!dirty && refreshTimer < 1f) return;
            RefreshScreen();
        }

        private void RefreshScreen()
        {
            dirty = false;
            refreshTimer = 0f;
            if (Screen == MetaScreen.Quests) Quests.Refresh();
            else if (Screen == MetaScreen.Run) Run.Refresh();
            else if (Screen == MetaScreen.Hero) Hero.Refresh();
            else if (Screen == MetaScreen.Shop) Shop.Refresh();
            else if (Screen == MetaScreen.Journal) Journal.Refresh();
            else if (Screen == MetaScreen.Camp) Camp.Refresh();
            Nav.SetHeroDot(Progress.Character.CanImproveBuild || Progress.Character.CanFillGearSlot);
            Nav.SetQuestDot(AnyClaimable);
        }

        // =====================================================================
        // Navigation
        // =====================================================================

        private static bool HasNav(MetaScreen s) => s == MetaScreen.Camp || s == MetaScreen.Quests || s == MetaScreen.Hero
            || s == MetaScreen.Shop || s == MetaScreen.Profile || s == MetaScreen.Map
            || s == MetaScreen.Journal || s == MetaScreen.Settings || s == MetaScreen.Leaderboard || s == MetaScreen.Collection;

        private void Show(MetaScreen screen)
        {
            if (screen != Screen) toastTime = ToastSeconds; // a message belongs to the screen it appeared on
            Screen = screen;
            bool fighting = screen == MetaScreen.Combat;
            canvas.enabled = !fighting;
            combatUi.Canvas.enabled = fighting;
            input.enabled = fighting; // typing a name must not trigger combat hotkeys
            Creation.gameObject.SetActive(screen == MetaScreen.CreateCharacter);
            Camp.gameObject.SetActive(screen == MetaScreen.Camp);
            Run.gameObject.SetActive(screen == MetaScreen.Run);
            Quests.gameObject.SetActive(screen == MetaScreen.Quests);
            Body.gameObject.SetActive(screen == MetaScreen.Body);
            ProfileCard.gameObject.SetActive(screen == MetaScreen.Profile);
            Ranking.gameObject.SetActive(screen == MetaScreen.Leaderboard);
            Account.gameObject.SetActive(screen == MetaScreen.Account);
            Collection.gameObject.SetActive(screen == MetaScreen.Collection);
            Journal.gameObject.SetActive(screen == MetaScreen.Journal);
            Settings.gameObject.SetActive(screen == MetaScreen.Settings);
            Map.gameObject.SetActive(screen == MetaScreen.Map);
            Shop.gameObject.SetActive(screen == MetaScreen.Shop);
            Hero.gameObject.SetActive(screen == MetaScreen.Hero);
            Nav.gameObject.SetActive(HasNav(screen));
            Nav.SetCurrent(screen.ToString());
        }

        public void ShowCamp()
        {
            Show(MetaScreen.Camp);
            Camp.ScrollToTop();
            RefreshScreen();
            meta.Save();
            if (Reminders.ShouldAsk) Reminders.Ask();
        }

        /// <summary>Opens on the first tab with a reward waiting, otherwise on Daily.</summary>
        public void ShowQuests()
        {
            var open = QuestPeriod.Daily;
            foreach (var p in new[] { QuestPeriod.Season, QuestPeriod.Weekly, QuestPeriod.Daily })
                if (HasClaimable(p)) open = p;
            Show(MetaScreen.Quests);
            Quests.Open(open);
            RefreshScreen();
        }

        public void ShowProfile()
        {
            Show(MetaScreen.Profile);
            ProfileCard.Open();
            RefreshScreen();
        }

        public void ShowMap()
        {
            Show(MetaScreen.Map);
            Map.Open();
            RefreshScreen();
        }

        public void ShowJournal()
        {
            Show(MetaScreen.Journal);
            Journal.Open(false);
            RefreshScreen();
        }

        public void ShowLeaderboard()
        {
            Show(MetaScreen.Leaderboard);
            Ranking.Open();
            RefreshScreen();
        }

        /// <summary>Opened from Settings or the leaderboard and returns there.</summary>
        public void ShowAccount()
        {
            if (Screen != MetaScreen.Account) beforeAccount = Screen;
            Show(MetaScreen.Account);
            Account.Open(Account.Home);
        }

        public void CloseAccount()
        {
            if (beforeAccount == MetaScreen.Leaderboard) ShowLeaderboard();
            else OpenSettings();
        }

        public void DeleteAccount(System.Action<string> done) => meta.DeleteAccount(done);

        /// <summary>A link from an email or the browser brought the player back. A run, a fight or a new character is not interrupted.</summary>
        private void OnAccountLink(AccountLink link, string error)
        {
            if (Screen == MetaScreen.Run || Screen == MetaScreen.Combat || Screen == MetaScreen.CreateCharacter || Screen == MetaScreen.Body)
            {
                Toast(error != "" ? error : "You are logged in.");
                return;
            }
            ShowAccount();
            if (error != "") Account.Open(AccountPage.Login, error);
            else if (link == AccountLink.Recover) Account.Open(AccountPage.Reset);
            else if (Accounts.State == AccountState.LoggedIn) { CloseAccount(); Toast("Welcome, " + Accounts.Username); }
        }

        public bool ClaimRankReward(LeaderboardBoard board, LeaderboardPage page)
        {
            int before = Progress.Profile.level;
            var reward = Progress.Ranking.Waiting(Progress.Leaderboard, board, page, Progress.Today);
            if (reward == null || !Progress.ClaimRankReward(board, page)) return false;
            sfx.Play(Progress.Profile.level > before ? Sfx.Victory : Sfx.PerfectChime);
            Toast(Describe(reward.rewards, Progress.Definitions));
            meta.Save();
            return true;
        }

        public void ChooseCosmetic(string id)
        {
            if (!Progress.ChooseCosmetic(id)) { Deny(Progress.Cosmetics.Need(Progress.Definitions.Cosmetic(id))); return; }
            sfx.Play(Sfx.UiConfirm);
            Collection.Rebuild();
            meta.Save();
        }

        public void ShowCollection(bool banners)
        {
            Show(MetaScreen.Collection);
            Collection.Open(banners);
            RefreshScreen();
        }

        public void ShowSettings()
        {
            beforeSettings = Screen;
            OpenSettings();
        }

        private void OpenSettings()
        {
            Show(MetaScreen.Settings);
            Settings.Open();
            RefreshScreen();
        }

        /// <summary>Back to the tab whose gear button was tapped.</summary>
        public void CloseSettings()
        {
            if (beforeSettings == MetaScreen.Quests) ShowQuests();
            else if (beforeSettings == MetaScreen.Shop) ShowShop();
            else if (beforeSettings == MetaScreen.Hero) ShowHero(Hero.Tab);
            else ShowCamp();
        }

        public int EnemyCount => combat.Content.encounters.Count;

        public void ShowShop()
        {
            Show(MetaScreen.Shop);
            Shop.Open(Shop.Category);
            RefreshScreen();
        }

        public void ShowHero(HeroTab tab)
        {
            Show(MetaScreen.Hero);
            Hero.Open(tab);
            RefreshScreen();
        }

        /// <summary>The phone closed the game during a run: carry on where it was.</summary>
        private void ReturnToRun()
        {
            rewardsBeforeRun = ClaimableCount;
            Show(MetaScreen.Run);
            Run.Open();
            AfterRunChange(Sfx.UiConfirm);
        }

        public void ShowBody(bool afterCreation)
        {
            bodyAfterCreation = afterCreation;
            beforeBody = Screen;
            Show(MetaScreen.Body);
            Body.Open(afterCreation);
        }

        public void CloseBody()
        {
            if (bodyAfterCreation) ShowCamp();
            else if (beforeBody == MetaScreen.Settings) OpenSettings();
            else ShowHero(HeroTab.Records);
        }

        public void SaveBody(BodyData body)
        {
            Progress.SetBody(body);
            sfx.Play(Sfx.UiConfirm);
            meta.Save();
            CloseBody();
        }

        public void ShowRun()
        {
            sfx.Play(Sfx.UiConfirm);
            Show(MetaScreen.Run);
            Run.Open();
        }

        public bool CreateCharacter(string heroName, string classId)
        {
            if (!Progress.CreateCharacter(heroName, classId)) { Deny("Enter a name first."); return false; }
            sfx.Play(Sfx.UiConfirm);
            meta.Save();
            ShowBody(true);
            return true;
        }

        /// <summary>Opens a stage's title screen, by default the next one to clear. Refused while it is locked.</summary>
        public bool EnterCombat(string stageId = null)
        {
            if (!Progress.Character.CombatUnlocked)
            {
                Deny("Reach level " + Progress.Definitions.combatUnlockLevel + " to fight. Move and claim rewards to earn EXP.");
                return false;
            }
            var stage = stageId != null ? Progress.Definitions.Stage(stageId) : Progress.Stages.Next;
            if (stage == null || !meta.PrepareStage(stage.id))
            {
                Deny(stage != null ? Progress.Stages.Need(stage) : "There is no fight here.");
                return false;
            }
            sfx.Play(Sfx.UiConfirm);
            combat.ShowTitle(); // picks up a difficulty changed in Settings
            Show(MetaScreen.Combat);
            if (Progress.NeedsTraining) combat.StartTraining(); // ends on this stage's title screen
            return true;
        }

        // =====================================================================
        // Actions
        // =====================================================================

        /// <summary>Starts counting a run. Refused when the phone gives no step data: a run of zeros helps nobody.</summary>
        public void StartRun()
        {
            if (!meta.Source.IsReady) meta.Source.Begin(); // permission may have been granted since launch
            if (!meta.Source.IsReady) { Deny(SensorMessage); RefreshScreen(); return; }
            AfterSync(() => // earlier steps belong to the day, not to this run
            {
                if (!Progress.Run.Start()) return;
                rewardsBeforeRun = ClaimableCount;
                AfterRunChange(Sfx.UiConfirm);
            });
        }

        public void PauseRun()
        {
            var pressed = Progress.Now;
            AfterSync(() => { if (Progress.Run.Pause(pressed)) AfterRunChange(Sfx.UiConfirm); });
        }

        public void ResumeRun() => AfterSync(() => { if (Progress.Run.Resume()) AfterRunChange(Sfx.UiConfirm); });

        /// <summary>One press at a time: the iPhone may need a moment to report the newest steps.</summary>
        private void AfterSync(System.Action action)
        {
            if (syncing) return;
            syncing = true;
            meta.AfterSync(() => { syncing = false; action(); });
        }

        public bool CountsWhileLocked => meta.CountsWhileLocked;

        public void FinishRun()
        {
            var run = Progress.FinishRun(out bool saved);
            if (run == null) return;
            AfterRunChange(saved ? Sfx.Victory : Sfx.UiMove);
            Run.ShowSummary(run, saved, Mathf.Max(0, ClaimableCount - rewardsBeforeRun));
            meta.Save();
        }

        private void AfterRunChange(Sfx sound)
        {
            bool running = Progress.Run.State == RunState.Running;
            // Without step history the game must stay open to count, so the phone must not lock itself.
            UnityEngine.Screen.sleepTimeout = running && !meta.CountsWhileLocked ? SleepTimeout.NeverSleep : SleepTimeout.SystemSetting;
            ApplySimulatedPace();
            Progress.AfterChange();
            meta.Save(); // a run survives the phone closing the game
            sfx.Play(sound);
            RefreshScreen();
        }

        // ---- Simulated walk (editor and PC only) ----

        public bool IsSimulated => meta.Source is SimulatedActivitySource;
        public int SimulatedSpeed { get; private set; } = 1;

        public void CycleSimulatedSpeed()
        {
            SimulatedSpeed = SimulatedSpeed == 1 ? 10 : 1;
            ApplySimulatedPace();
            PlayMove();
            RefreshScreen();
        }

        private void ApplySimulatedPace()
        {
            if (meta.Source is SimulatedActivitySource s)
                s.stepsPerMinute = Progress.Run.State == RunState.Running ? SimulatedStepsPerMinute * SimulatedSpeed : 0f;
        }

        public string SensorMessage => IsSimulated ? "No step sensor here: steps are simulated." : meta.Source.Status;

        public bool AnyClaimable => ClaimableCount > 0;

        private int ClaimableCount
        {
            get
            {
                int n = 0;
                foreach (var q in Progress.Definitions.quests) if (Progress.Quests.Status(q, Progress.Today).CanClaim) n++;
                return n;
            }
        }

        public List<QuestStatus> TrackQuests(string trackId) =>
            Progress.Quests.List(QuestPeriod.Daily, Progress.Today).FindAll(s => s.quest.trackId == trackId);

        public bool HasClaimable(QuestPeriod period) =>
            Progress.Quests.List(period, Progress.Today).Exists(s => s.CanClaim);

        public bool ClaimQuest(string questId)
        {
            int before = Progress.Profile.level;
            bool couldFight = Progress.Character.CombatUnlocked;
            if (!Progress.ClaimQuest(questId)) return false;

            bool leveled = Progress.Profile.level > before;
            string message = Describe(Progress.Definitions.Quest(questId).rewards, Progress.Definitions);
            if (leveled) message += "\nLEVEL UP!  Level " + Progress.Profile.level;
            if (!couldFight && Progress.Character.CombatUnlocked) message += "  -  Combat unlocked";
            sfx.Play(leveled ? Sfx.Victory : Sfx.PerfectChime);
            Toast(message);
            RefreshScreen();
            meta.Save();
            return true;
        }

        // ---- Character. Changes reach combat with the next fight. ----

        /// <summary>Combat data of a skill, or null.</summary>
        public Data.SkillData Skill(string skillId)
        {
            foreach (var s in combat.Content.skills) if (s != null && s.skillName == skillId) return s;
            return null;
        }

        public bool AssignStat(StatType stat) => AfterHeroChange(Progress.Character.AssignStat(stat), "No points left.");

        public bool ToggleSkill(string skillId)
        {
            bool on = Progress.Profile.equippedSkills.Contains(skillId);
            return AfterHeroChange(on ? Progress.Character.UnequipSkill(skillId) : Progress.Character.EquipSkill(skillId),
                Progress.Character.UnlockedSkills().Contains(skillId)
                    ? "All " + Progress.Definitions.skillSlots + " skill slots are full. Remove one first."
                    : "This skill is still locked.");
        }

        public bool ToggleItem(string itemId)
        {
            bool on = Progress.Character.IsEquipped(itemId);
            return AfterHeroChange(on ? Progress.Character.UnequipItem(itemId) : Progress.Character.EquipItem(itemId), "This item cannot be equipped.");
        }

        public bool BuyItem(string itemId)
        {
            bool bought = AfterHeroChange(Progress.Character.Buy(itemId), "You cannot buy this now.");
            if (bought) Toast("Bought " + Progress.Definitions.Item(itemId).displayName);
            return bought;
        }

        private bool AfterHeroChange(bool done, string refusal)
        {
            if (!done) { Deny(refusal); return false; }
            Progress.AfterChange();
            sfx.Play(Sfx.UiConfirm);
            if (Screen == MetaScreen.Shop) Shop.Rebuild();
            else Hero.Rebuild();
            RefreshScreen();
            meta.Save();
            return true;
        }

        /// <summary>"+150 EXP   +130 Coins", with rewards of the same kind added together.</summary>
        public static string Describe(IEnumerable<Reward> rewards, MetaDefinitions defs)
        {
            var order = new List<string>();
            var totals = new Dictionary<string, int>();
            foreach (var r in rewards)
            {
                string label = r.kind == RewardKind.Item ? defs.Item(r.itemId)?.displayName ?? r.itemId
                    : r.kind == RewardKind.Exp ? "EXP" : r.kind == RewardKind.MaxStamina ? "Max Stamina" : r.kind.ToString();
                if (!totals.ContainsKey(label)) { totals[label] = 0; order.Add(label); }
                totals[label] += r.amount;
            }
            return string.Join("   ", order.ConvertAll(l => "+" + totals[l] + " " + l));
        }

        /// <summary>Coin counter and settings button at the top right of every tab. Returns the coin text.</summary>
        public Text BuildWallet(Transform page)
        {
            var pill = PixelUI.Panel("Coins", page, 640, 30, 280, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelUI.Icon("coin", pill, 26, 20, 60);
            var gear = PixelUI.Panel("Settings", page, 940, 30, 116, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelUI.Icon("gear", gear, 26, 18, 64);
            PixelUI.Button(gear, () => { PlayMove(); ShowSettings(); });
            return PixelUI.Label("Text", pill, 104, 0, 166, 100, "", 40, PixelUI.Ink);
        }

        /// <summary>BACK button at the top left of screens that are not a tab.</summary>
        public void BuildBack(Transform page, System.Action back)
        {
            var button = PixelUI.Panel("Back", page, 24, 30, 220, 100, PixelUI.PanelFill, PixelUI.PanelBorder);
            PixelText.Create("Label", button, 0, 0, 220, 100, "BACK", 5, PixelUI.Ink);
            PixelUI.Button(button, () => { PlayMove(); back(); });
        }

        public void PlayMove() => sfx.Play(Sfx.UiMove, 0.6f);

        public void Deny(string message)
        {
            sfx.Play(Sfx.UiDeny);
            Toast(message);
        }

        // =====================================================================
        // Toast and safe area
        // =====================================================================

        private void BuildToast(Transform root)
        {
            toast = UIFactory.Rect("Toast", root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-480, 280), new Vector2(480, 420));
            var panel = PixelUI.Panel("Panel", toast, 0, 0, 960, 140, new Color32(40, 32, 20, 252), PixelUI.Gold);
            toastText = PixelUI.Label("Text", panel, 30, 0, 900, 140, "", 34, PixelUI.Ink, TextAnchor.MiddleCenter);
            toastGroup = toast.gameObject.AddComponent<CanvasGroup>();
            toastGroup.blocksRaycasts = false;
            toastGroup.alpha = 0f;
        }

        public void Toast(string message)
        {
            LastToast = message;
            toastText.text = message;
            toastTime = 0f;
        }

        public void HideToast() => toastTime = ToastSeconds;

        private void UpdateToast()
        {
            if (toastTime < ToastSeconds) toastTime += Time.unscaledDeltaTime;
            toastGroup.alpha = Mathf.Clamp01((ToastSeconds - toastTime) / 0.4f);
        }

        /// <summary>Notch and home indicator, in UI units. Backgrounds run underneath them, content does not.</summary>
        private void ApplyInsets()
        {
            Rect view = cam.pixelRect, safe = UnityEngine.Screen.safeArea;
            if (view.width <= 0f) return;
            if (cam.targetTexture != null) safe = view; // a screenshot, not the device screen
            float unit = 1080f / view.width;
            var now = new Vector2(Mathf.Max(0f, view.yMax - safe.yMax), Mathf.Max(0f, safe.yMin - view.yMin)) * unit;
            if (now == insets) return;
            insets = now;
            Creation.SetInsets(now.x, now.y);
            Camp.SetInsets(now.x, now.y);
            Quests.SetInsets(now.x, now.y);
            Run.SetInsets(now.x, now.y);
            Hero.SetInsets(now.x, now.y);
            Body.SetInsets(now.x);
            Shop.SetInsets(now.x, now.y);
            ProfileCard.SetInsets(now.x, now.y);
            Map.SetInsets(now.x, now.y);
            Journal.SetInsets(now.x, now.y);
            Settings.SetInsets(now.x, now.y);
            Ranking.SetInsets(now.x, now.y);
            Account.SetInsets(now.x);
            Collection.SetInsets(now.x, now.y);
            Nav.SetInset(now.y);
        }
    }
}
