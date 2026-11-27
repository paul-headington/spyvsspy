using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;

namespace Spy.EditorTools
{
    /// <summary>
    /// Enter Play Mode through the Bootstrap scene, so services and the NetworkManager exist
    /// (also applies to Multiplayer Play Mode virtual players). Test runs are left alone.
    /// Toggle under the Spy menu.
    /// </summary>
    [InitializeOnLoad]
    static class PlayFromBootstrap
    {
        const string ScenePath = "Assets/_Project/Scenes/Bootstrap.unity";
        const string MenuPath = "Spy/Play From Bootstrap";
        const string PrefKey = "Spy.PlayFromBootstrap";

        static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        static PlayFromBootstrap()
        {
            EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
        }

        static void OnPlayModeStateChanged(PlayModeStateChange change)
        {
            if (change == PlayModeStateChange.ExitingEditMode)
            {
                // The Test Runner enters Play Mode from a generated "InitTestScene…" scene.
                bool isTestRun = SceneManager.GetActiveScene().name.StartsWith("InitTestScene");
                EditorSceneManager.playModeStartScene = Enabled && !isTestRun
                    ? AssetDatabase.LoadAssetAtPath<SceneAsset>(ScenePath)
                    : null;
            }
            else if (change == PlayModeStateChange.EnteredEditMode)
            {
                EditorSceneManager.playModeStartScene = null;
            }
        }

        [MenuItem(MenuPath)]
        static void Toggle() => Enabled = !Enabled;

        [MenuItem(MenuPath, true)]
        static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }
    }
}
