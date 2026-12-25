#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace IsekaiSurvivors.Editor
{
    /// <summary>
    /// Automatically builds, saves, and opens the main entry-point scene
    /// (Assets/_Game/Scenes/MainGame.unity) when the project is first imported into Unity 6.
    /// Also provides a direct top-level menu item to open MainGame.unity at any time.
    /// </summary>
    [InitializeOnLoad]
    public static class IsekaiEntryPointAutoSetup
    {
        public const string MainScenePath = "Assets/_Game/Scenes/MainGame.unity";
        private const string SessionInitKey = "IsekaiSurvivors_AutoEntryChecked_v1";

        static IsekaiEntryPointAutoSetup()
        {
            if (SessionState.GetBool(SessionInitKey, false))
            {
                return;
            }

            SessionState.SetBool(SessionInitKey, true);
            EditorApplication.delayCall += EnsureMainSceneExistsAndOpen;
        }

        [MenuItem("IsekaiSurvivors/0. OPEN MAIN ENTRY SCENE (Press Play)")]
        public static void OpenMainEntryScene()
        {
            if (EditorApplication.isPlaying)
            {
                EditorApplication.isPlaying = false;
                Debug.Log("[IsekaiSurvivors] Stopped Play mode. Click '0. OPEN MAIN ENTRY SCENE' again if needed.");
                return;
            }

            if (!File.Exists(MainScenePath))
            {
                IsekaiMvpBootstrapper.BuildPlayableScene();
            }

            if (File.Exists(MainScenePath))
            {
                EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
                Debug.Log($"[IsekaiSurvivors] Opened entry point scene: {MainScenePath} — Press PLAY to start!");
            }
        }

        private static void EnsureMainSceneExistsAndOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isBatchMode)
            {
                return;
            }

            if (!File.Exists(MainScenePath))
            {
                Debug.Log("[IsekaiSurvivors] First import detected — automatically building entry point scene Assets/_Game/Scenes/MainGame.unity...");
                IsekaiMvpBootstrapper.BuildPlayableScene();
            }
        }
    }
}
#endif
