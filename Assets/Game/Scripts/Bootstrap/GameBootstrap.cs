using DodgeCounter.Combat;
using DodgeCounter.Data;
using DodgeCounter.InputHandling;
using DodgeCounter.Meta;
using DodgeCounter.Presentation;
using DodgeCounter.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

namespace DodgeCounter.Bootstrap
{
    /// <summary>
    /// Builds the whole combat scene at runtime: camera, background, characters, UI, effects, audio, input.
    ///
    /// Usage: either open Assets/Scenes/Combat.unity (created by Tools > Dodge Counter > Create Combat Scene),
    /// or just press Play in ANY scene without a GameBootstrap: one is created automatically.
    /// Assign a GameContent asset to tune data; when empty, DefaultContent is used.
    /// </summary>
    public class GameBootstrap : MonoBehaviour
    {
        [Tooltip("Optional. Leave empty to use the built-in default content (DefaultContent.cs).")]
        public GameContent content;

        [Tooltip("Create a bootstrap automatically when entering Play mode in a scene that has none.")]
        public static bool AutoBootstrap = true;

        [Tooltip("Run the RPG layer: character creation and camp first, combat from there. Off = combat prototype alone.")]
        public bool enableMeta;

        public CombatManager Combat { get; private set; }
        public MetaGameController Meta { get; private set; }
        public MetaUIManager MetaUI { get; private set; }

        /// <summary>Set before Start to replace the real save file or step source (tests).</summary>
        [System.NonSerialized] public ProfileStore profileStore;
        [System.NonSerialized] public IActivitySource activitySource;
        [System.NonSerialized] public AccountService accountService;
        [System.NonSerialized] public IReminderCenter reminderCenter;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void AutoCreate()
        {
            if (!AutoBootstrap) return;
            if (FindAnyObjectByType<GameBootstrap>() != null) return;
            new GameObject("GameBootstrap (auto)").AddComponent<GameBootstrap>();
        }

        private void Start()
        {
            Application.targetFrameRate = 60;
            QualitySettings.vSyncCount = 0;
            Time.timeScale = 1f;
            if (content == null) content = DefaultContent.Create();
            Build();
        }

        private void Build()
        {
            // ---------- Cameras ----------
            var cam = Camera.main;
            if (cam == null)
            {
                var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = camGo.AddComponent<Camera>();
                camGo.AddComponent<AudioListener>();
            }
            else if (cam.GetComponent<AudioListener>() == null && FindAnyObjectByType<AudioListener>() == null)
            {
                cam.gameObject.AddComponent<AudioListener>();
            }
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.1f);
            cam.transform.position = new Vector3(0, 0, -10);
            cam.transform.rotation = Quaternion.identity;
            cam.depth = 0;
            if (cam.GetComponent<CameraFitter>() == null) cam.gameObject.AddComponent<CameraFitter>().Apply();

            // Clears the pillarbox bars when the window is wider than 9:16.
            var barsCam = new GameObject("PillarboxCamera").AddComponent<Camera>();
            barsCam.transform.SetParent(transform, false);
            barsCam.depth = -100;
            barsCam.clearFlags = CameraClearFlags.SolidColor;
            barsCam.backgroundColor = Color.black;
            barsCam.cullingMask = 0;

            // ---------- World (shaken by camera shake) ----------
            var world = new GameObject("World").transform;
            world.SetParent(transform, false);

            var bg = new GameObject("Background").AddComponent<SpriteRenderer>();
            bg.transform.SetParent(world, false);
            bg.sprite = ProceduralSprites.ForestBackground(96, 192, 7);
            bg.transform.localPosition = new Vector3(0, 1.5f, 0);
            bg.transform.localScale = new Vector3(1.25f, 1.45f, 1f); // larger than the view so shake never shows edges
            bg.sortingOrder = -100;
            var vignette = new GameObject("GroundShade").AddComponent<SpriteRenderer>();
            vignette.transform.SetParent(world, false);
            vignette.sprite = ProceduralSprites.SoftCircle;
            vignette.color = new Color(0, 0, 0, 0.35f);
            vignette.transform.localPosition = new Vector3(0, -2.5f, 0);
            vignette.transform.localScale = new Vector3(12f, 5f, 1f);
            vignette.sortingOrder = -90;

            // ---------- Systems ----------
            var systems = new GameObject("Systems").transform;
            systems.SetParent(transform, false);

            var input = systems.gameObject.AddComponent<PlayerInputHandler>();
            var audioManager = systems.gameObject.AddComponent<AudioManager>();
            audioManager.Init();
            var music = systems.gameObject.AddComponent<MusicManager>();
            music.Init();

            EnsureEventSystem();

            var ui = new GameObject("UI").AddComponent<CombatUIManager>();
            ui.transform.SetParent(transform, false);
            ui.Build(cam, input);

            var fxGo = new GameObject("Effects");
            fxGo.transform.SetParent(world, false);
            var fx = fxGo.AddComponent<CombatEffectsManager>();
            fx.Init(content.combatSettings != null ? content.combatSettings : ScriptableObject.CreateInstance<CombatSettings>(), cam, world, ui.FlashImage);

            Combat = systems.gameObject.AddComponent<CombatManager>();
            Combat.Init(content, world, ui, fx, audioManager, music, input);

            if (enableMeta)
            {
                Meta = systems.gameObject.AddComponent<MetaGameController>();
                Meta.Init(Combat, profileStore, activitySource, accountService, reminderCenter);
                MetaUI = new GameObject("MetaUI").AddComponent<MetaUIManager>();
                MetaUI.transform.SetParent(transform, false);
                MetaUI.Init(cam, Meta, Combat, ui, input, audioManager);
                Meta.OpenLaunchLink();
            }

            var debug = systems.gameObject.AddComponent<DebugOverlay>();
            debug.Init(Combat, input);
        }

        private void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var es = new GameObject("EventSystem");
            es.transform.SetParent(transform, false);
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            var module = es.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        /// <summary>Full reset (rebuilds everything). The in-game "R" / Title Screen path uses CombatManager.ShowTitle instead.</summary>
        public static void ReloadScene()
        {
            SceneManager.LoadScene(SceneManager.GetActiveScene().name);
        }
    }
}
