using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DodgeCounter.EditorTools
{
    /// <summary>
    /// Convenience for the prototype:
    ///  - When the editor loads with an empty, unsaved "Untitled" scene, the Combat scene is opened automatically.
    ///  - Tools ▸ Dodge Counter ▸ Play (Portrait 9:16) opens the Combat scene, sets the Game view to 1080x1920 and enters Play.
    ///  - If the file Library/dc_open_and_play.flag exists (written by tooling), the same happens once on load.
    /// </summary>
    [InitializeOnLoad]
    public static class DodgeCounterAutoOpen
    {
        private const string ScenePath = "Assets/Scenes/Combat.unity";
        private const string PlayFlag = "Library/dc_open_and_play.flag";

        static DodgeCounterAutoOpen()
        {
            EditorApplication.delayCall += OnEditorLoaded;
        }

        private static void OnEditorLoaded()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(ScenePath)) return;

            if (File.Exists(PlayFlag))
            {
                File.Delete(PlayFlag);
                PlayPortrait();
                return;
            }

            var active = EditorSceneManager.GetActiveScene();
            if (string.IsNullOrEmpty(active.path) && !active.isDirty)
                EditorSceneManager.OpenScene(ScenePath);
        }

        [MenuItem("Tools/Dodge Counter/Play (Portrait 9:16) %#p", priority = 0)]
        public static void PlayPortrait()
        {
            if (EditorApplication.isPlaying) return;
            if (EditorSceneManager.GetActiveScene().path != ScenePath)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
                EditorSceneManager.OpenScene(ScenePath);
            }
            SetGameViewPortrait();
            EditorApplication.isPlaying = true;
        }

        /// <summary>Adds/selects a 1080x1920 Game view size. Uses internal editor API, so failure is harmless (the game pillarboxes itself).</summary>
        private static void SetGameViewPortrait()
        {
            try
            {
                Assembly asm = typeof(Editor).Assembly;
                Type sizesType = asm.GetType("UnityEditor.GameViewSizes");
                Type singleton = typeof(ScriptableSingleton<>).MakeGenericType(sizesType);
                object sizes = singleton.GetProperty("instance").GetValue(null);
                object group = sizesType.GetMethod("GetGroup").Invoke(sizes, new object[] { GameViewSizeGroupType.Standalone });
                Type groupType = group.GetType();

                int total = (int)groupType.GetMethod("GetTotalCount").Invoke(group, null);
                int index = -1;
                for (int i = 0; i < total; i++)
                {
                    object s = groupType.GetMethod("GetGameViewSize").Invoke(group, new object[] { i });
                    int w = (int)s.GetType().GetProperty("width").GetValue(s);
                    int h = (int)s.GetType().GetProperty("height").GetValue(s);
                    if (w == 1080 && h == 1920) { index = i; break; }
                }
                if (index < 0)
                {
                    Type sizeType = asm.GetType("UnityEditor.GameViewSize");
                    Type kindType = asm.GetType("UnityEditor.GameViewSizeType");
                    ConstructorInfo ctor = sizeType.GetConstructor(new[] { kindType, typeof(int), typeof(int), typeof(string) });
                    object size = ctor.Invoke(new object[] { Enum.Parse(kindType, "FixedResolution"), 1080, 1920, "Portrait 9:16" });
                    groupType.GetMethod("AddCustomSize").Invoke(group, new[] { size });
                    index = total;
                }

                Type gameViewType = asm.GetType("UnityEditor.GameView");
                EditorWindow gameView = EditorWindow.GetWindow(gameViewType);
                MethodInfo select = gameViewType.GetMethod("SizeSelectionCallback", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                select?.Invoke(gameView, new object[] { index, null });
            }
            catch (Exception e)
            {
                Debug.Log("[DodgeCounter] Could not set the Game view to 1080x1920 automatically (" + e.GetType().Name + "). Pick a portrait size in the Game view's resolution menu.");
            }
        }
    }
}
