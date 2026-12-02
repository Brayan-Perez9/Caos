using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Caos.EditorTools
{
    /// <summary>
    /// Coloca el pedestal 3D final en el lobby, oculta el cilindro de apoyo que
    /// usa CaosLobbyScreen como ancla, añade el fuego morado en los dos
    /// braseros y monta una iluminación de estudio (key cálida, rim frío y
    /// relleno suave) sobre el volumen global con ACES + Bloom.
    /// </summary>
    public static class PedestalSceneBuilder
    {
        const string PedestalPrefabPath = "Assets/_Project/Prefabs/Pedestal_Final.prefab";
        const string FlamePrefabPath = "Assets/_Project/VFX/FuegoMagicoMorado.prefab";

        static readonly Color KeyColor = new Color(1f, 0.94f, 0.86f, 1f);
        static readonly Color RimColor = new Color(0.38f, 0.82f, 1f, 1f);
        static readonly Color FillColor = new Color(0.66f, 0.72f, 1f, 1f);

        public static void Build(Transform parent, Transform anchor)
        {
            if (parent == null || anchor == null) return;

            PedestalAssetBuilder.BuildPedestalAssets();
            PedestalVfxBuilder.RebuildVfx();

            GameObject pedestalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PedestalPrefabPath);
            GameObject flamePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlamePrefabPath);
            if (pedestalPrefab == null)
            {
                Debug.LogError("[Caos] No se encontró " + PedestalPrefabPath);
                return;
            }

            GameObject pedestal = (GameObject)PrefabUtility.InstantiatePrefab(pedestalPrefab);
            pedestal.name = "CaosPedestal3D";
            pedestal.transform.SetParent(parent, true);
            // La escena de revisión coloca el pedestal en el origen. El ancla
            // invisible solo se usa para el encuadre de la cámara del campeón.
            pedestal.transform.position = Vector3.zero;
            pedestal.transform.rotation = Quaternion.identity;

            // El ancla sigue viva para la cámara del campeón, pero no se ve.
            Renderer anchorRenderer = anchor.GetComponent<Renderer>();
            if (anchorRenderer != null) anchorRenderer.enabled = false;
            Collider anchorCollider = anchor.GetComponent<Collider>();
            if (anchorCollider != null) anchorCollider.enabled = false;

            BuildVolume(parent);
            BuildStudioLights(parent);

            if (flamePrefab != null)
            {
                AttachBrazier(parent, pedestal.transform, flamePrefab,
                    "BrazierAnchor_01", "FuegoMagico_01");
                AttachBrazier(parent, pedestal.transform, flamePrefab,
                    "BrazierAnchor_02", "FuegoMagico_02");
            }
            else
            {
                Debug.LogWarning("[Caos] No se encontró " + FlamePrefabPath);
            }
        }

        static void BuildVolume(Transform parent)
        {
            var volumeObject = new GameObject("PedestalGlowVolume");
            volumeObject.transform.SetParent(parent, false);

            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 20f;
            volume.profile = PedestalVfxBuilder.GetPedestalVolumeProfile();
        }

        static void BuildStudioLights(Transform parent)
        {
            // Key: cálida, frontal-izquierda, con sombras suaves.
            CreateSpot(parent, "StudioKey", new Vector3(1.6f, 2.7f, 3.1f),
                new Vector3(0f, 1.05f, 0f), KeyColor, 2.2f, 8f, 52f,
                LightShadows.Soft);

            // Rim: fría, desde atrás, separa la silueta del fondo.
            CreateSpot(parent, "StudioRim", new Vector3(-1.9f, 2.9f, -2.7f),
                new Vector3(0f, 1.15f, 0f), RimColor, 2.6f, 9f, 56f,
                LightShadows.None);

            // Relleno bajo y suave delante del campeón.
            var fillObject = new GameObject("StudioFill");
            fillObject.transform.SetParent(parent, false);
            fillObject.transform.position = new Vector3(0f, 0.85f, 2.3f);
            Light fill = fillObject.AddComponent<Light>();
            fill.type = LightType.Point;
            fill.color = FillColor;
            fill.intensity = 0.9f;
            fill.range = 4.5f;
            fill.shadows = LightShadows.None;
        }

        static void CreateSpot(Transform parent, string name, Vector3 position,
            Vector3 target, Color color, float intensity, float range,
            float angle, LightShadows shadows)
        {
            var lightObject = new GameObject(name);
            lightObject.transform.SetParent(parent, false);
            lightObject.transform.position = position;
            lightObject.transform.rotation = Quaternion.LookRotation(
                (target - position).normalized, Vector3.up);

            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Spot;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.spotAngle = angle;
            light.innerSpotAngle = angle * 0.55f;
            light.shadows = shadows;
            light.shadowStrength = 0.65f;
            light.renderMode = LightRenderMode.Auto;
        }

        static void AttachBrazier(Transform parent, Transform pedestal,
            GameObject flamePrefab, string anchorName, string flameName)
        {
            Transform anchor = FindChild(pedestal, anchorName);
            if (anchor == null)
            {
                Debug.LogWarning("[Caos] Falta el ancla " + anchorName +
                    " en el prefab del pedestal.");
                return;
            }

            GameObject flame = (GameObject)PrefabUtility.InstantiatePrefab(flamePrefab);
            flame.name = flameName;
            flame.transform.SetParent(parent, true);
            flame.transform.position = anchor.position + Vector3.up * 0.015f;
            flame.transform.rotation = Quaternion.identity;
        }

        static Transform FindChild(Transform root, string name)
        {
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name) return all[i];
            }
            return null;
        }
    }
}
