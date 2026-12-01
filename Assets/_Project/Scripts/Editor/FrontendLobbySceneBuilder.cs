using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Caos.UI;

namespace Caos.EditorTools
{
    /// <summary>
    /// Crea el lobby principal como escena propia: personaje a la izquierda
    /// y tarjetas de MAZMORRA, ARENAS y PERSONALIZAR PERSONAJE a la derecha.
    /// El personaje se renderiza a textura para que CaosLobbyScreen lo dibuje
    /// en el mismo orden que el resto de elementos de la interfaz.
    /// </summary>
    public static class FrontendLobbySceneBuilder
    {
        public const string ScenePath = "Assets/_Project/Scenes/FrontendLobby.unity";

        [MenuItem("Caos/Create Frontend Lobby Scene")]
        public static void CreateFrontendLobbyScene()
        {
            EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo();
            CreateFrontendLobbySceneInternal();
        }

        public static void CreateFrontendLobbySceneInternal()
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            SandboxSceneBuilder.SetupLighting();

            var root = new GameObject("FrontendLobby");
            Transform pedestal = MenuSceneBuilder.BuildStage(root.transform);
            // El basamento del lobby es más alto que el disco del resto de
            // pantallas: cuatro escalones hasta la tapa del campeón.
            pedestal.position = new Vector3(
                pedestal.position.x, 0.225f, pedestal.position.z);
            pedestal.localScale = new Vector3(1.7f, 0.225f, 1.7f);

            MenuSceneBuilder.CreatePreviewCharacter(root.transform);
            var preview = GameObject.Find("PreviewCharacter");
            if (preview != null)
            {
                preview.transform.position = new Vector3(
                    preview.transform.position.x, CaosPedestalGlow.StageTopY,
                    preview.transform.position.z);
            }

            PedestalSceneBuilder.Build(root.transform, pedestal);

            var cameraObject = new GameObject("PortraitCamera");
            cameraObject.transform.SetParent(root.transform, false);
            // Delante de la cara del personaje (los ojos miran hacia +Z).
            // CaosLobbyScreen ajusta la distancia exacta en tiempo de ejecución.
            cameraObject.transform.position = new Vector3(-1.7f, 2.12f, 1.4f);
            cameraObject.transform.rotation = Quaternion.Euler(0f, 180f, 0f);

            var camera = cameraObject.AddComponent<Camera>();
            camera.tag = "MainCamera";
            camera.fieldOfView = 30f;
            camera.nearClipPlane = 0.15f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.04f, 0.06f, 0.10f, 0f);
            camera.allowHDR = false;
            cameraObject.AddComponent<AudioListener>();
            SandboxSceneBuilder.EnablePostProcessing(cameraObject);

            new GameObject("CaosLobbyScreen").AddComponent<CaosLobbyScreen>();

            EditorSceneManager.SaveScene(EditorSceneManager.GetActiveScene(), ScenePath);
            AddSceneToBuildSettings();
            AssetDatabase.SaveAssets();

            Debug.Log($"[Caos] Lobby principal creado en {ScenePath}.");
        }

        static void AddSceneToBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Any(entry => entry.path == ScenePath)) return;

            int menu = scenes.FindIndex(entry => entry.path == MenuSceneBuilder.ScenePath);
            scenes.Insert(menu >= 0 ? menu + 1 : 0,
                new EditorBuildSettingsScene(ScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
