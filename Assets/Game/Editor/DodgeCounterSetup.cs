using System.IO;
using DodgeCounter.Bootstrap;
using DodgeCounter.Data;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DodgeCounter.EditorTools
{
    /// <summary>One-click project setup: data assets, combat scene, portrait player settings.</summary>
    public static class DodgeCounterSetup
    {
        private const string DataRoot = "Assets/Game/Data";
        private const string ScenePath = "Assets/Scenes/Combat.unity";

        [MenuItem("Tools/Dodge Counter/1. Create Default Data Assets", priority = 1)]
        public static void CreateDataAssets()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameContent>(DataRoot + "/GameContent.asset");
            if (existing != null && !EditorUtility.DisplayDialog("Dodge Counter",
                    "Data assets already exist in " + DataRoot + ". Overwrite them with the defaults?", "Overwrite", "Cancel"))
                return;

            var lib = DefaultContent.Build();
            foreach (var sub in new[] { "Attacks", "Combos", "Enemies", "Skills", "Items", "Difficulty" })
                Directory.CreateDirectory(Path.Combine(DataRoot, sub));

            foreach (var so in lib.all)
            {
                string folder = so switch
                {
                    AttackData _ => "Attacks",
                    ComboData _ => "Combos",
                    EnemyData _ => "Enemies",
                    SkillData _ => "Skills",
                    ItemData _ => "Items",
                    DifficultySettings _ => "Difficulty",
                    _ => ""
                };
                string path = string.IsNullOrEmpty(folder) ? DataRoot + "/" + so.name + ".asset" : DataRoot + "/" + folder + "/" + so.name + ".asset";
                if (AssetDatabase.LoadAssetAtPath<ScriptableObject>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(so, path);
            }
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = lib.content;
            Debug.Log("[DodgeCounter] Created " + lib.all.Count + " data assets in " + DataRoot);
        }

        [MenuItem("Tools/Dodge Counter/2. Create Combat Scene", priority = 2)]
        public static void CreateScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var camGo = new GameObject("Main Camera") { tag = "MainCamera" };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.orthographicSize = 8f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.07f, 0.08f, 0.1f);
            camGo.transform.position = new Vector3(0, 0, -10);
            camGo.AddComponent<AudioListener>();

            var boot = new GameObject("GameBootstrap").AddComponent<GameBootstrap>();
            boot.content = AssetDatabase.LoadAssetAtPath<GameContent>(DataRoot + "/GameContent.asset");
            boot.enableMeta = true;

            Directory.CreateDirectory("Assets/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            var scenes = EditorBuildSettings.scenes;
            bool listed = false;
            foreach (var s in scenes) if (s.path == ScenePath) listed = true;
            if (!listed)
            {
                var list = new System.Collections.Generic.List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(ScenePath, true) };
                list.AddRange(scenes);
                EditorBuildSettings.scenes = list.ToArray();
            }
            Debug.Log("[DodgeCounter] Combat scene saved to " + ScenePath + (boot.content == null ? " (using built-in default content)" : ""));
        }

        [MenuItem("Tools/Dodge Counter/3. Apply Portrait Player Settings", priority = 3)]
        public static void ApplyPlayerSettings()
        {
            PlayerSettings.companyName = "DodgeCounter";
            PlayerSettings.productName = "Dodge & Counter";
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.iOS, "com.dodgecounter.prototype");
            PlayerSettings.iOS.targetOSVersionString = "15.0";
            Debug.Log("[DodgeCounter] Player settings: 540x960 windowed on PC, portrait-only on iOS.");
        }

        [MenuItem("Tools/Dodge Counter/Run All Setup Steps", priority = 20)]
        public static void RunAll()
        {
            CreateDataAssets();
            ApplyPlayerSettings();
            CreateScene();
        }
    }
}
