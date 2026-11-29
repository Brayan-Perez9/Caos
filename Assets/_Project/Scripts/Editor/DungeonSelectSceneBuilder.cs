using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Caos.UI;

namespace Caos.EditorTools
{
    /// <summary>
    /// Crea la escena DungeonSelect: mismo escenario que las pantallas del
    /// armazón y un único CaosDungeonSelectScreen. Menú: Caos → Create Dungeon Select Scene.
    /// </summary>
    public static class DungeonSelectSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/DungeonSelect.unity";

        [MenuItem("Caos/Create Dungeon Select Scene")]
        public static void CreateDungeonSelectScene()
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            CreateDungeonSelectSceneInternal();
        }

        public static void CreateDungeonSelectSceneInternal()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SandboxSceneBuilder.SetupLighting();

            var root = new GameObject("DungeonSelect");
            MenuSceneBuilder.BuildStage(root.transform);
            MenuSceneBuilder.CreatePreviewCharacter(root.transform);
            MenuSceneBuilder.CreateCamera(root.transform);

            new GameObject("CaosDungeonSelectScreen").AddComponent<CaosDungeonSelectScreen>();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Caos] Selector de mazmorras creado en {ScenePath}.");
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Any(entry => entry.path == ScenePath)) return;

            int lobby = scenes.FindIndex(entry =>
                entry.path == FrontendLobbySceneBuilder.ScenePath);
            scenes.Insert(lobby >= 0 ? lobby + 1 : 0,
                new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
