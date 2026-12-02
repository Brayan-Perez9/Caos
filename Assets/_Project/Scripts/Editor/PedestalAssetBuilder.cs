using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Caos.Props;

namespace Caos.EditorTools
{
    /// <summary>
    /// Integra el pedestal PBR generado por IA (FBX + texturas 4K) como un
    /// prefab limpio para PC. Normaliza la escala, importa las texturas a 4K
    /// con filtrado trilineal, crea el material URP/Lit con emisión cian y
    /// deja anclas para el fuego morado de los dos braseros traseros.
    /// </summary>
    public static class PedestalAssetBuilder
    {
        const string ModelPath = "Assets/_Project/Models/Pedestal/CaosPedestalAI.fbx";
        const string TextureFolder = "Assets/_Project/Art/Pedestal";
        const string MaterialsRoot = "Assets/_Project/Materials";
        const string MaterialsFolder = MaterialsRoot + "/Pedestal";
        const string MeshesRoot = "Assets/_Project/Meshes";
        const string MeshesFolder = MeshesRoot + "/Pedestal";
        const string PlinthMeshPath = MeshesFolder + "/CaosPlinth.asset";
        const string SeamMeshPath = MeshesFolder + "/CaosPlinthSeam.asset";
        const string PrefabsRoot = "Assets/_Project/Prefabs";
        const string PrefabPath = PrefabsRoot + "/Pedestal_Final.prefab";

        const string AlbedoPath = TextureFolder + "/PedestalAI_Albedo.png";
        const string NormalPath = TextureFolder + "/PedestalAI_Normal.png";
        const string MetallicPath = TextureFolder + "/PedestalAI_Metallic.png";
        const string RoughnessPath = TextureFolder + "/PedestalAI_Roughness.png";
        const string MaskPath = TextureFolder + "/PedestalAI_MetallicSmoothness.png";
        const string EmissionPath = TextureFolder + "/PedestalAI_Emission.png";

        /// <summary>Huella horizontal objetivo del pedestal, en metros.</summary>
        const float TargetFootprint = 1.65f;

        /// <summary>Altura del plinto oscuro bajo el modelo.</summary>
        const float PlinthTop = 0.316f;

        /// <summary>
        /// Altura del disco central del modelo sobre su base, en metros tras
        /// aplicar globalScale = 100 al FBX. Se usa para que el campeón quede
        /// exactamente sobre la tapa y no flotando.
        /// </summary>
        const float ModelCenterTop = 0.156f;

        static readonly Color RuneEmission = new Color(0.16f, 1.55f, 2.15f, 1f);
        static readonly Color PlinthColor = new Color(0.13f, 0.15f, 0.20f, 1f);
        static readonly Color SeamEmission = new Color(0.10f, 1.15f, 1.75f, 1f);

        [MenuItem("Caos/Rebuild Pedestal Final")]
        public static void BuildPedestalAssetsMenu()
        {
            BuildPedestalAssets();
        }

        public static void BuildPedestalAssets()
        {
            EnsureFolder("Assets/_Project", "Art");
            EnsureFolder("Assets/_Project/Art", "Pedestal");
            EnsureFolder("Assets/_Project", "Prefabs");
            EnsureFolder(MaterialsRoot, "Pedestal");
            EnsureFolder("Assets/_Project", "Meshes");
            EnsureFolder(MeshesRoot, "Pedestal");

            ConfigureModelImporter();
            ConfigureTextures();

            Material surface = CreateSurfaceMaterial();
            Material plinth = CreatePlinthMaterial();
            Material seam = CreateSeamMaterial();

            BuildPrefab(surface, plinth, seam);
            AssetDatabase.SaveAssets();

            Debug.Log("[Caos] Pedestal_Final generado en " + PrefabPath +
                " (huella " + TargetFootprint + " m, tapa del campeón a " +
                Caos.UI.CaosPedestalGlow.StageTopY + " m).");
        }

        static void ConfigureModelImporter()
        {
            var importer = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (importer == null)
                throw new InvalidOperationException("No se encontró el FBX del pedestal en " + ModelPath);

            bool dirty = false;

            // El FBX viene en centímetros (fileScale 0.01). globalScale = 100
            // lo devuelve a metros reales antes de normalizar la huella.
            if (!Mathf.Approximately(importer.globalScale, 100f))
            {
                importer.globalScale = 100f;
                dirty = true;
            }

            if (importer.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.None;
                dirty = true;
            }

            if (importer.importAnimation)
            {
                importer.importAnimation = false;
                dirty = true;
            }

            if (importer.animationType != ModelImporterAnimationType.None)
            {
                importer.animationType = ModelImporterAnimationType.None;
                dirty = true;
            }

            if (importer.importCameras)
            {
                importer.importCameras = false;
                dirty = true;
            }

            if (importer.importLights)
            {
                importer.importLights = false;
                dirty = true;
            }

            if (importer.importBlendShapes)
            {
                importer.importBlendShapes = false;
                dirty = true;
            }

            if (importer.meshCompression != ModelImporterMeshCompression.Off)
            {
                importer.meshCompression = ModelImporterMeshCompression.Off;
                dirty = true;
            }

            if (importer.isReadable)
            {
                importer.isReadable = false;
                dirty = true;
            }

            if (!importer.optimizeMesh)
            {
                importer.optimizeMesh = true;
                dirty = true;
            }

            if (!importer.weldVertices)
            {
                importer.weldVertices = true;
                dirty = true;
            }

            if (importer.importNormals != ModelImporterNormals.Import)
            {
                importer.importNormals = ModelImporterNormals.Import;
                dirty = true;
            }

            if (importer.importTangents != ModelImporterTangents.CalculateMikk)
            {
                importer.importTangents = ModelImporterTangents.CalculateMikk;
                dirty = true;
            }

            if (importer.generateSecondaryUV)
            {
                importer.generateSecondaryUV = false;
                dirty = true;
            }

            if (importer.indexFormat != ModelImporterIndexFormat.Auto)
            {
                importer.indexFormat = ModelImporterIndexFormat.Auto;
                dirty = true;
            }

            if (importer.preserveHierarchy)
            {
                importer.preserveHierarchy = false;
                dirty = true;
            }

            if (!importer.sortHierarchyByName)
            {
                importer.sortHierarchyByName = true;
                dirty = true;
            }

            if (importer.bakeAxisConversion)
            {
                importer.bakeAxisConversion = false;
                dirty = true;
            }

            if (!importer.useFileUnits)
            {
                importer.useFileUnits = true;
                dirty = true;
            }

            if (importer.swapUVChannels)
            {
                importer.swapUVChannels = false;
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        static void ConfigureTextures()
        {
            ConfigureTexture(AlbedoPath, true, false, TextureImporterFormat.BC7);
            ConfigureTexture(NormalPath, false, true, TextureImporterFormat.BC5);
            ConfigureTexture(MetallicPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(RoughnessPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(MaskPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(EmissionPath, true, false, TextureImporterFormat.BC7);
        }

        static void ConfigureTexture(string path, bool sRGB, bool normalMap,
            TextureImporterFormat standaloneFormat)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Caos] No se encontró la textura " + path);
                return;
            }

            bool dirty = false;

            if (importer.maxTextureSize != 4096)
            {
                importer.maxTextureSize = 4096;
                dirty = true;
            }

            if (importer.filterMode != FilterMode.Trilinear)
            {
                importer.filterMode = FilterMode.Trilinear;
                dirty = true;
            }

            if (importer.anisoLevel != 8)
            {
                importer.anisoLevel = 8;
                dirty = true;
            }

            if (!importer.mipmapEnabled)
            {
                importer.mipmapEnabled = true;
                dirty = true;
            }

            if (importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter)
            {
                importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter;
                dirty = true;
            }

            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                dirty = true;
            }

            if (importer.textureCompression != TextureImporterCompression.CompressedHQ)
            {
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                dirty = true;
            }

            if (importer.compressionQuality != 100)
            {
                importer.compressionQuality = 100;
                dirty = true;
            }

            if (importer.sRGBTexture != sRGB)
            {
                importer.sRGBTexture = sRGB;
                dirty = true;
            }

            TextureImporterType type = normalMap
                ? TextureImporterType.NormalMap
                : TextureImporterType.Default;
            if (importer.textureType != type)
            {
                importer.textureType = type;
                dirty = true;
            }

            if (importer.textureShape != TextureImporterShape.Texture2D)
            {
                importer.textureShape = TextureImporterShape.Texture2D;
                dirty = true;
            }

            if (importer.alphaSource != TextureImporterAlphaSource.FromInput)
            {
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                dirty = true;
            }

            if (importer.alphaIsTransparency)
            {
                importer.alphaIsTransparency = false;
                dirty = true;
            }

            if (importer.isReadable)
            {
                importer.isReadable = false;
                dirty = true;
            }

            if (importer.npotScale != TextureImporterNPOTScale.None)
            {
                importer.npotScale = TextureImporterNPOTScale.None;
                dirty = true;
            }

            if (importer.streamingMipmaps)
            {
                importer.streamingMipmaps = false;
                dirty = true;
            }

            TextureImporterPlatformSettings settings =
                importer.GetPlatformTextureSettings("Standalone");
            if (!settings.overridden ||
                settings.maxTextureSize != 4096 ||
                settings.format != standaloneFormat ||
                settings.textureCompression != TextureImporterCompression.CompressedHQ ||
                settings.compressionQuality != 100 ||
                settings.crunchedCompression)
            {
                settings.overridden = true;
                settings.maxTextureSize = 4096;
                settings.format = standaloneFormat;
                settings.textureCompression = TextureImporterCompression.CompressedHQ;
                settings.compressionQuality = 100;
                settings.crunchedCompression = false;
                importer.SetPlatformTextureSettings(settings);
                dirty = true;
            }

            if (dirty) importer.SaveAndReimport();
        }

        static Material CreateSurfaceMaterial()
        {
            Material material = GetOrCreateMaterial("PedestalAI_Surface");
            Shader shader = GetLitShader();
            material.shader = shader;

            Texture2D albedo = LoadTexture(AlbedoPath);
            Texture2D normal = LoadTexture(NormalPath);
            Texture2D mask = LoadTexture(MaskPath);
            Texture2D emission = LoadTexture(EmissionPath);

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", albedo);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", mask);
            if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", emission);

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 1f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 1f);
            if (material.HasProperty("_SmoothnessTextureChannel"))
                material.SetFloat("_SmoothnessTextureChannel", 0f);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
            if (material.HasProperty("_WorkflowMode")) material.SetFloat("_WorkflowMode", 1f);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 1f);

            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", RuneEmission);
                material.EnableKeyword("_EMISSION");
            }

            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.renderQueue = -1;
            material.enableInstancing = false;

            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CreatePlinthMaterial()
        {
            Material material = GetOrCreateMaterial("PedestalAI_Plinth");
            material.shader = GetLitShader();

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", PlinthColor);
            if (material.HasProperty("_Color")) material.SetColor("_Color", PlinthColor);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.18f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.02f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", Color.black);
                material.DisableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CreateSeamMaterial()
        {
            Material material = GetOrCreateMaterial("PedestalAI_Seam");
            material.shader = GetLitShader();

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", new Color(0.04f, 0.30f, 0.42f, 1f));
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", new Color(0.04f, 0.30f, 0.42f, 1f));
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.32f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0f);
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", SeamEmission);
                material.EnableKeyword("_EMISSION");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        static void BuildPrefab(Material surface, Material plinthMaterial, Material seamMaterial)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
            if (source == null)
                throw new InvalidOperationException("No se pudo cargar el modelo del pedestal.");

            var root = new GameObject("Pedestal_Final");

            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "Pedestal_AI";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Renderer[] renderers = model.GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0)
                throw new InvalidOperationException("El modelo del pedestal no tiene renderers.");

            Bounds bounds = CalculateBounds(renderers);
            float footprint = Mathf.Max(bounds.size.x, bounds.size.z);
            float scale = TargetFootprint / Mathf.Max(0.0001f, footprint);

            model.transform.localScale = Vector3.one * scale;
            bounds = CalculateBounds(renderers);

            Vector3 modelPosition = new Vector3(
                -bounds.center.x,
                -bounds.min.y,
                -bounds.center.z);
            model.transform.localPosition = modelPosition;

            foreach (Renderer renderer in renderers)
            {
                int slots = Mathf.Max(1, renderer.sharedMaterials.Length);
                var materials = new Material[slots];
                for (int i = 0; i < slots; i++) materials[i] = surface;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.lightProbeUsage = LightProbeUsage.BlendProbes;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            MeshFilter modelFilter = model.GetComponentInChildren<MeshFilter>();
            if (modelFilter != null && modelFilter.sharedMesh != null)
            {
                var collider = modelFilter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = modelFilter.sharedMesh;
                collider.convex = false;
            }

            // Sin plataforma inferior: el modelo se apoya en el suelo y no se
            // genera malla separada (Plinth/PlinthSeam). La plataforma inferior
            // se retira porque es otra malla que no pertenece al pedestal.

            RunePulse pulse = root.AddComponent<RunePulse>();
            pulse.Configure(renderers[0], RuneEmission);

            // Los dos braseros están en la parte trasera del modelo. Las
            // coordenadas se midieron sobre la malla importada (Y-up de Unity):
            // centro de cada copa y altura del borde. Se transforman con la
            // misma escala y desplazamiento que el modelo.
            Vector3 brazierA = ModelToRoot(new Vector3(-0.326f, 0.206f, -0.238f),
                modelPosition, scale);
            Vector3 brazierB = ModelToRoot(new Vector3(0.349f, 0.208f, -0.246f),
                modelPosition, scale);
            CreateAnchor(root.transform, "BrazierAnchor_01", brazierA);
            CreateAnchor(root.transform, "BrazierAnchor_02", brazierB);

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            float topY = ModelCenterTop * scale;
            Debug.Log("[Caos] Pedestal normalizado: escala=" + scale.ToString("F3") +
                " bounds=" + bounds.size.ToString("F3") +
                " tapa=" + topY.ToString("F3") +
                " brazeroA=" + brazierA.ToString("F3") +
                " brazeroB=" + brazierB.ToString("F3"));
        }

        static void BuildPlinth(Transform parent, Material material)
        {
            var plinth = new GameObject("Plinth");
            plinth.transform.SetParent(parent, false);

            Mesh mesh = SaveMeshAsset(
                BuildPlinthMesh(PlinthTop, 0.76f, 0.70f, 16), PlinthMeshPath);
            plinth.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = plinth.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.On;
            renderer.receiveShadows = true;

            var collider = plinth.AddComponent<MeshCollider>();
            collider.sharedMesh = mesh;
            collider.convex = false;
        }

        static void BuildSeam(Transform parent, Material material)
        {
            var seam = new GameObject("PlinthSeam");
            seam.transform.SetParent(parent, false);

            Mesh mesh = SaveMeshAsset(
                BuildSeamMesh(PlinthTop - 0.022f, PlinthTop - 0.008f, 0.707f, 32),
                SeamMeshPath);
            seam.AddComponent<MeshFilter>().sharedMesh = mesh;

            var renderer = seam.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        static Mesh BuildPlinthMesh(float topY, float bottomRadius, float topRadius, int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            float[] heights = { 0f, 0.025f, topY - 0.025f, topY };
            float[] radii =
            {
                bottomRadius,
                bottomRadius * 1.035f,
                topRadius * 1.01f,
                topRadius,
            };

            for (int ring = 0; ring < heights.Length - 1; ring++)
            {
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i * Mathf.PI * 2f / sides;
                    float a1 = (i + 1) * Mathf.PI * 2f / sides;
                    Vector3 b0 = new Vector3(Mathf.Cos(a0) * radii[ring], heights[ring], Mathf.Sin(a0) * radii[ring]);
                    Vector3 b1 = new Vector3(Mathf.Cos(a1) * radii[ring], heights[ring], Mathf.Sin(a1) * radii[ring]);
                    Vector3 t1 = new Vector3(Mathf.Cos(a1) * radii[ring + 1], heights[ring + 1], Mathf.Sin(a1) * radii[ring + 1]);
                    Vector3 t0 = new Vector3(Mathf.Cos(a0) * radii[ring + 1], heights[ring + 1], Mathf.Sin(a0) * radii[ring + 1]);
                    AddQuad(vertices, triangles, b0, b1, t1, t0);
                }
            }

            int center = vertices.Count;
            vertices.Add(new Vector3(0f, topY, 0f));
            int topStart = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * topRadius, topY, Mathf.Sin(a) * topRadius));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = topStart + i;
                int b = topStart + (i + 1) % sides;
                triangles.Add(center); triangles.Add(a); triangles.Add(b);
            }

            int bottomCenter = vertices.Count;
            vertices.Add(Vector3.zero);
            int bottomStart = vertices.Count;
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides;
                vertices.Add(new Vector3(Mathf.Cos(a) * bottomRadius, 0f, Mathf.Sin(a) * bottomRadius));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = bottomStart + i;
                int b = bottomStart + (i + 1) % sides;
                triangles.Add(bottomCenter); triangles.Add(b); triangles.Add(a);
            }

            var mesh = new Mesh { name = "CaosPlinth" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static Mesh BuildSeamMesh(float bottomY, float topY, float radius, int sides)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();

            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides;
                float a1 = (i + 1) * Mathf.PI * 2f / sides;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * radius, bottomY, Mathf.Sin(a0) * radius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * radius, bottomY, Mathf.Sin(a1) * radius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * radius, topY, Mathf.Sin(a1) * radius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * radius, topY, Mathf.Sin(a0) * radius);
                AddQuad(vertices, triangles, b0, b1, t1, t0);
            }

            var mesh = new Mesh { name = "CaosPlinthSeam" };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        static void AddQuad(List<Vector3> vertices, List<int> triangles,
            Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0)
        {
            int index = vertices.Count;
            vertices.Add(b0);
            vertices.Add(b1);
            vertices.Add(t1);
            vertices.Add(t0);
            triangles.Add(index);
            triangles.Add(index + 2);
            triangles.Add(index + 1);
            triangles.Add(index);
            triangles.Add(index + 3);
            triangles.Add(index + 2);
        }

        static Vector3 ModelToRoot(Vector3 modelPoint, Vector3 modelPosition,
            float scale)
        {
            return modelPosition + modelPoint * scale;
        }

        static void CreateAnchor(Transform parent, string name, Vector3 localPosition)
        {
            var anchor = new GameObject(name);
            anchor.transform.SetParent(parent, false);
            anchor.transform.localPosition = localPosition;
        }

        static Bounds CalculateBounds(Renderer[] renderers)
        {
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                bounds.Encapsulate(renderers[i].bounds);
            return bounds;
        }

        static Shader GetLitShader()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return shader;
        }

        static Material GetOrCreateMaterial(string name)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(GetLitShader()) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            return material;
        }

        static Texture2D LoadTexture(string path)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null)
                Debug.LogWarning("[Caos] Falta la textura " + path);
            return texture;
        }

        static Mesh SaveMeshAsset(Mesh mesh, string path)
        {
            // Los meshes generados en memoria no se serializan dentro del
            // prefab: hay que guardarlos como asset para que la malla sobreviva
            // al guardado y al build.
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                UnityEngine.Object.DestroyImmediate(mesh);
                return existing;
            }

            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }
    }
}
