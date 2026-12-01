using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Caos.EditorTools
{
    /// <summary>
    /// Coloca el pedestal 3D en el lobby, oculta el cilindro de apoyo que usa
    /// CaosLobbyScreen como ancla y añade Bloom + fuego en los dos braseros.
    /// </summary>
    public static class PedestalSceneBuilder
    {
        const string PedestalPrefabPath = "Assets/_Project/Prefabs/CaosPedestal.prefab";
        const string FlamePrefabPath = "Assets/_Project/Prefabs/CaosBrazierFlame.prefab";

        static readonly Color PurpleLight = new Color(0.64f, 0.24f, 1f, 1f);

        public static void Build(Transform parent, Transform anchor)
        {
            if (parent == null || anchor == null) return;

            PedestalAssetBuilder.BuildPedestalAssets();
            PedestalVfxBuilder.RebuildVfx();

            GameObject pedestalPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PedestalPrefabPath);
            GameObject flamePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(FlamePrefabPath);
            if (pedestalPrefab == null) return;

            GameObject pedestal = (GameObject)PrefabUtility.InstantiatePrefab(pedestalPrefab);
            pedestal.name = "CaosPedestal3D";
            pedestal.transform.SetParent(parent, true);
            pedestal.transform.position = new Vector3(anchor.position.x, 0f, anchor.position.z);
            pedestal.transform.rotation = Quaternion.identity;

            // El ancla sigue viva para la cámara del campeón, pero no se ve.
            Renderer anchorRenderer = anchor.GetComponent<Renderer>();
            if (anchorRenderer != null) anchorRenderer.enabled = false;
            Collider anchorCollider = anchor.GetComponent<Collider>();
            if (anchorCollider != null) anchorCollider.enabled = false;

            BuildVolume(parent);

            if (flamePrefab != null)
            {
                AttachBrazier(parent, pedestal.transform, flamePrefab, "PED_Brazier_01_Bowl", "BrazierFlame_01");
                AttachBrazier(parent, pedestal.transform, flamePrefab, "PED_Brazier_02_Bowl", "BrazierFlame_02");
            }
        }

        static void BuildVolume(Transform parent)
        {
            var volumeObject = new GameObject("PedestalGlowVolume");
            volumeObject.transform.SetParent(parent, false);

            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.profile = PedestalVfxBuilder.GetPedestalVolumeProfile();
        }

        static void AttachBrazier(Transform parent, Transform pedestal,
            GameObject flamePrefab, string bowlName, string flameName)
        {
            Transform bowl = FindChild(pedestal, bowlName);
            if (bowl == null) return;

            GameObject flame = (GameObject)PrefabUtility.InstantiatePrefab(flamePrefab);
            flame.name = flameName;
            flame.transform.SetParent(parent, true);
            flame.transform.position = bowl.position + Vector3.up * 0.02f;
            flame.transform.rotation = Quaternion.identity;

            var lightObject = new GameObject(flameName.Replace("Flame", "Light"));
            lightObject.transform.SetParent(parent, true);
            lightObject.transform.position = bowl.position + Vector3.up * 0.06f;

            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = PurpleLight;
            light.intensity = 1.6f;
            light.range = 1.8f;
            light.shadows = LightShadows.None;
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
