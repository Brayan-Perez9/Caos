using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Caos.Props;

namespace Caos.EditorTools
{
    /// <summary>
    /// Crea los materiales URP del pedestal y guarda un prefab con el FBX de
    /// Blender ya enlazado. Se puede ejecutar por menú o por lotes:
    ///   Unity.exe -batchmode -quit -executeMethod Caos.EditorTools.PedestalAssetBuilder.BuildPedestalAssets
    /// </summary>
    public static class PedestalAssetBuilder
    {
        const string MaterialsRoot = "Assets/_Project/Materials";
        const string MaterialsFolder = MaterialsRoot + "/Pedestal";
        const string PrefabsRoot = "Assets/_Project/Prefabs";
        const string ModelPath = "Assets/_Project/Models/Pedestal/CaosPedestal.fbx";
        const string PrefabPath = PrefabsRoot + "/CaosPedestal.prefab";

        [MenuItem("Caos/Rebuild Pedestal Asset")]
        public static void BuildPedestalAssetsMenu()
        {
            BuildPedestalAssets();
        }

        public static void BuildPedestalAssets()
        {
            EnsureFolder(MaterialsRoot, "Pedestal");
            EnsureFolder("Assets/_Project", "Prefabs");

            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer != null && importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                importer.SaveAndReimport();
            }

            Dictionary<string, Material> materials = CreateMaterials();

            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null)
                throw new InvalidOperationException("No se encontró el FBX del pedestal en " + ModelPath);

            GameObject instance = UnityEngine.Object.Instantiate(source);
            instance.name = "CaosPedestal";
            AssignMaterials(instance, materials);

            Renderer[] runeRenderers = CollectRuneRenderers(instance, materials["Rune"]);
            CaosPedestalRunes pulse = instance.AddComponent<CaosPedestalRunes>();
            pulse.Configure(runeRenderers);

            PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            UnityEngine.Object.DestroyImmediate(instance);

            AssetDatabase.SaveAssets();
            Debug.Log($"[Caos] Pedestal listo: {PrefabPath} ({runeRenderers.Length} renderers de runa).");
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }

        static Dictionary<string, Material> CreateMaterials()
        {
            var materials = new Dictionary<string, Material>
            {
                { "Stone", GetMaterial("Pedestal_Stone", new Color(0.29f, 0.34f, 0.42f), null, 0.20f, 0f) },
                { "StoneDark", GetMaterial("Pedestal_StoneDark", new Color(0.16f, 0.20f, 0.27f), null, 0.16f, 0f) },
                { "StoneLight", GetMaterial("Pedestal_StoneLight", new Color(0.39f, 0.44f, 0.51f), null, 0.24f, 0f) },
                { "Gold", GetMaterial("Pedestal_Gold", new Color(0.86f, 0.66f, 0.24f), null, 0.66f, 0.70f) },
                { "Cloth", GetMaterial("Pedestal_PurpleCloth", new Color(0.38f, 0.17f, 0.57f), null, 0.14f, 0f, true) },
                { "Bone", GetMaterial("Pedestal_Bone", new Color(0.86f, 0.82f, 0.70f), null, 0.30f, 0f) },
                { "Metal", GetMaterial("Pedestal_BrazierMetal", new Color(0.20f, 0.19f, 0.24f), null, 0.38f, 0.50f) },
                { "Eye", GetMaterial("Pedestal_EyeSocket", new Color(0.025f, 0.025f, 0.04f), null, 0.05f, 0f) },
                { "Rune", GetMaterial("Pedestal_RuneSlot", new Color(0.03f, 0.09f, 0.15f),
                    new Color(0.10f, 0.74f, 1f), 0.42f, 0f) },
            };
            return materials;
        }

        static Material GetMaterial(string name, Color baseColor, Color? emission,
            float smoothness, float metallic, bool doubleSided = false)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");

            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", baseColor);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", metallic);

            if (emission.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else if (material.HasProperty("_EmissionColor"))
            {
                material.DisableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", Color.black);
            }

            if (doubleSided && material.HasProperty("_Cull"))
                material.SetFloat("_Cull", 0f);

            EditorUtility.SetDirty(material);
            return material;
        }

        static void AssignMaterials(GameObject root, Dictionary<string, Material> materials)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] source = renderer.sharedMaterials;
                var mapped = new Material[source.Length];
                for (int i = 0; i < source.Length; i++)
                    mapped[i] = ResolveMaterial(renderer.gameObject.name, source[i], materials, i);
                renderer.sharedMaterials = mapped;
            }
        }

        static Material ResolveMaterial(string objectName, Material source,
            Dictionary<string, Material> materials, int slot)
        {
            string name = objectName ?? string.Empty;

            if (name.Contains("RuneSlot") || name.Contains("RuneBar") || name.Contains("CenterSlot"))
                return materials["Rune"];

            // Las calaveras de los estandartes también empiezan por PED_Banner,
            // por eso se resuelven antes que la tela y el dorado.
            if (name.IndexOf("_Skull", StringComparison.Ordinal) >= 0)
                return name.IndexOf("Eye", StringComparison.Ordinal) >= 0
                    ? materials["Eye"]
                    : materials["Bone"];

            if (name.StartsWith("PED_Banner", StringComparison.Ordinal))
            {
                if (name.Contains("Trim") || name.Contains("Pole")) return materials["Gold"];
                return materials["Cloth"];
            }

            if (name.StartsWith("PED_Brazier", StringComparison.Ordinal))
            {
                if (name.Contains("Rim")) return materials["Gold"];
                if (name.Contains("Hollow")) return materials["Rune"];
                return materials["Metal"];
            }

            if (name.StartsWith("PED_Skull", StringComparison.Ordinal))
                return name.Contains("Eye") ? materials["Eye"] : materials["Bone"];

            if (name.StartsWith("PED_Tier", StringComparison.Ordinal))
            {
                if (name.Contains("GoldRim")) return materials["Gold"];
                return name.Contains("_02") ? materials["StoneLight"] : materials["Stone"];
            }

            if (name.StartsWith("PED_TopPlate", StringComparison.Ordinal))
                return name.Contains("GoldRim") ? materials["Gold"] : materials["StoneLight"];

            if (name.StartsWith("PED_Rock", StringComparison.Ordinal))
                return StableIndex(name, slot) % 3 == 0 ? materials["StoneDark"] : materials["Stone"];

            // Respaldo por nombre de material importado, por si cambia la malla.
            if (source != null)
            {
                string materialName = source.name;
                if (materialName.Contains("Gold")) return materials["Gold"];
                if (materialName.Contains("Purple")) return materials["Cloth"];
                if (materialName.Contains("Bone")) return materials["Bone"];
                if (materialName.Contains("Rune") || materialName.Contains("Slot")) return materials["Rune"];
                if (materialName.Contains("Metal")) return materials["Metal"];
                if (materialName.Contains("Eye")) return materials["Eye"];
                if (materialName.Contains("Dark")) return materials["StoneDark"];
                if (materialName.Contains("Light")) return materials["StoneLight"];
            }

            return materials["Stone"];
        }

        static int StableIndex(string name, int seed)
        {
            int hash = 17;
            for (int i = 0; i < name.Length; i++)
                hash = hash * 31 + name[i];
            return Math.Abs(hash + seed * 101);
        }

        static Renderer[] CollectRuneRenderers(GameObject root, Material runeMaterial)
        {
            var found = new List<Renderer>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == runeMaterial)
                    {
                        found.Add(renderer);
                        break;
                    }
                }
            }
            return found.ToArray();
        }
    }
}
