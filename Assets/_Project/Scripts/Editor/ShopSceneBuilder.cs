using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Caos.UI;

namespace Caos.EditorTools
{
    /// <summary>
    /// Crea la escena Shop como módulo separado: escenario, cámara y el
    /// personaje real girando. La compra y el saldo los gestiona CaosProfile.
    /// Menú: Caos → Create Shop Scene.
    /// </summary>
    public static class ShopSceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/Shop.unity";

        [MenuItem("Caos/Create Shop Scene")]
        public static void CreateShopScene()
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            CreateShopSceneInternal();
        }

        public static void CreateShopSceneInternal()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SandboxSceneBuilder.SetupLighting();

            var root = new GameObject("Shop");
            MenuSceneBuilder.BuildStage(root.transform);
            MenuSceneBuilder.CreatePreviewCharacter(root.transform);
            MenuSceneBuilder.CreateCamera(root.transform);

            new GameObject("CaosShopScreen").AddComponent<CaosShopScreen>();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Caos] Tienda creada en {ScenePath}.");
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Any(entry => entry.path == ScenePath)) return;

            int customize = scenes.FindIndex(entry =>
                entry.path == CustomizeSceneBuilder.ScenePath);
            scenes.Insert(customize >= 0 ? customize + 1 : 0,
                new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
