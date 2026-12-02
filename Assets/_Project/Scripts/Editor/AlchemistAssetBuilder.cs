using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Caos.EditorTools
{
    /// <summary>
    /// Integra el Alquimista (modelo Mixamo + atlas PBR) en el armazón:
    /// rig Humanoid, clip Idle generado, material URP Lit con emisión en las
    /// runas, prefab con WeaponSocket_RightHand y colocación sobre el pedestal.
    /// </summary>
    public static class AlchemistAssetBuilder
    {
        const string ModelsFolder = "Assets/_Project/Models/Alquimista";
        const string TexturesPath = "Assets/_Project/Models/Alquimista/Textures";
        const string AlbedoPath = TexturesPath + "/Alquimista_Albedo.png";
        const string NormalPath = TexturesPath + "/Alquimista_Normal.png";
        const string MetallicPath = TexturesPath + "/Alquimista_Metallic.png";
        const string RoughnessPath = TexturesPath + "/Alquimista_Roughness.png";
        const string MetalSmoothPath = TexturesPath + "/Alquimista_MetallicSmoothness.png";
        const string EmissionMaskPath = TexturesPath + "/Alquimista_EmissionMask.png";
        const string FbxPath = ModelsFolder + "/Alquimista.fbx";
        const string SurfaceMaterialPath = "Assets/_Project/Materials/Alquimista/Alquimista_Surface.mat";
        const string IdleClipPath = "Assets/_Project/Animations/Alquimista_Idle.anim";
        const string ControllerPath = "Assets/_Project/Animations/Alquimista_Animator.controller";
        const string PrefabPath = "Assets/_Project/Prefabs/Alquimista_Final.prefab";

        const float StageTopY = 0.234f;
        const float CharacterScale = 1.5f;
        const float EmissionIntensity = 2.0f;
        const float EmissionBase = 0.30f;
        const float EmissionGreen = 2.0f;
        const float EmissionBlue = 1.65f;

        public static void BuildAlchemistAssets()
        {
            EnsureFolders();
            ConfigureImporter();
            ConfigureTexture(AlbedoPath, true, false, TextureImporterFormat.BC7);
            ConfigureTexture(NormalPath, false, true, TextureImporterFormat.BC5);
            ConfigureTexture(MetallicPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(RoughnessPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(MetalSmoothPath, false, false, TextureImporterFormat.BC7);
            ConfigureTexture(EmissionMaskPath, false, false, TextureImporterFormat.BC7);
            Texture2D metalSmooth = BuildMetalSmoothMask();
            Texture2D emissionMask = BuildEmissionMask();
            if (metalSmooth != null) SaveTexture(metalSmooth, MetalSmoothPath);
            if (emissionMask != null) SaveTexture(emissionMask, EmissionMaskPath);

            if (AssetDatabase.LoadAssetAtPath<Material>(SurfaceMaterialPath) != null) AssetDatabase.DeleteAsset(SurfaceMaterialPath);
            CreateSurfaceMaterial();
            AnimationClip idleClip = BuildIdleClip();
            if (AssetDatabase.LoadAssetAtPath<AnimationClip>(IdleClipPath) != null) AssetDatabase.DeleteAsset(IdleClipPath);
            AssetDatabase.CreateAsset(idleClip, IdleClipPath);
            AnimatorController controller = BuildAnimatorController(idleClip);
            GameObject prefab = BuildPrefab(controller, AssetDatabase.LoadAllAssetsAtPath(FbxPath)
                .OfType<Avatar>().FirstOrDefault());

            EditorUtility.SetDirty(prefab);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log("[Caos] Alquimista listo: prefab=" + PrefabPath + " idle=" + IdleClipPath +
                " controller=" + ControllerPath);
        }

        public static GameObject CreateLobbyCharacter(Transform parent, Transform anchor)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("No se encontró el prefab del Alquimista: " + PrefabPath);

            GameObject instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            instance.name = "PreviewCharacter";
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.rotation = Quaternion.identity;
            instance.transform.localScale = Vector3.one * CharacterScale;

            // Colocar el campeón sobre la tapa del pedestal (CaosLobbyScreen re-confirma).
            instance.transform.position = new Vector3(
                anchor.position.x, StageTopY, anchor.position.z);

            // Alinear por la malla riggeada real (no la caja suelta).
            GroundInstance(instance.transform, CharacterScale, StageTopY);

            return instance;
        }

        /// <summary>
        /// Añade el Alquimista como personaje principal jugable bajo el jugador
        /// (rig Humanoid + Animator Idle + PBR + WeaponSocket_RightHand).
        /// Se usa tanto en la arena como en la mazmorra.
        /// </summary>
        public static GameObject AddAlchemistVisual(GameObject player, string name = "Alquimista_Champion", float scale = CharacterScale)
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            if (prefab == null)
                throw new System.InvalidOperationException("No se encontró el prefab del Alquimista: " + PrefabPath);

            GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            visual.name = name;
            visual.transform.SetParent(player.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;
            visual.transform.localScale = Vector3.one * scale;

            // Alinear por la malla riggeada real: pies a local 0 (renderedMin == instance.y).
            GroundInstance(visual.transform, scale, visual.transform.position.y);
            return visual;
        }

        static void EnsureFolders()
        {
            EnsureFolder("Assets/_Project", "Materials");
            EnsureFolder("Assets/_Project", "Materials/Alquimista");
            EnsureFolder("Assets/_Project", "Animations");
            EnsureFolder("Assets/_Project", "Models/Alquimista");
            EnsureFolder(ModelsFolder, "Textures");
        }

        // Bounds reales de la malla riggeada (no la caja suelta de renderer.bounds):
        // usa SkinnedMeshRenderer.BakeMesh y transforma a espacio mundo.
        static Bounds RenderedWorldBounds(Transform root)
        {
            Bounds result = new Bounds(Vector3.zero, Vector3.zero); bool first = true;
            Mesh baked = new Mesh();
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null || !r.enabled) continue;
                Vector3[] verts = null;
                Matrix4x4 localToWorld = r.transform.localToWorldMatrix;

                if (r is SkinnedMeshRenderer smr)
                {
                    baked.Clear();
                    smr.BakeMesh(baked);
                    verts = baked.vertices;
                    localToWorld = r.transform.localToWorldMatrix;
                }
                else
                {
                    var mf = r.GetComponent<MeshFilter>();
                    if (mf != null && mf.sharedMesh != null) verts = mf.sharedMesh.vertices;
                }
                if (verts == null) continue;

                for (int i = 0; i < verts.Length; i++)
                {
                    Vector3 w = localToWorld.MultiplyPoint3x4(verts[i]);
                    if (first) { result = new Bounds(w, Vector3.zero); first = false; }
                    else result.Encapsulate(w);
                }
            }
            UnityEngine.Object.DestroyImmediate(baked);
            return result;
        }

        static Transform FindModelRoot(Transform instance)
        {
            Renderer[] rends = instance.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer r in rends)
            {
                Transform t = r.transform;
                while (t.parent != null && t.parent != instance) t = t.parent;
                if (t != instance) return t;
            }
            return null;
        }

        static void GroundInstance(Transform instance, float scale, float targetMinY)
        {
            // Reposicionar modelo para que el renderizado real tenga minY == targetMinY.
            Transform modelRoot = FindModelRoot(instance);
            if (modelRoot == null) return;
            float sy = instance.transform.localScale.y != 0f ? instance.transform.localScale.y : 1f;

            Bounds b = RenderedWorldBounds(instance);
            float renderedMin = b.min.y;
            float currentMin = modelRoot.position.y; // no usar como referencia; recalcular offset
            // Corregir en espacio local del modelo: ajustar modelRoot localPosition Y.
            // renderedMin = instance.y + sy * (modelRoot.localY + childRenderedLocalMin).
            // Recalcular offset medido: shift = (targetMinY - renderedMin) / sy.
            modelRoot.localPosition = new Vector3(
                modelRoot.localPosition.x,
                modelRoot.localPosition.y + (targetMinY - renderedMin) / sy,
                modelRoot.localPosition.z);
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (AssetDatabase.IsValidFolder(path)) return;
            string current = parent;
            foreach (string part in child.Split('/'))
            {
                string next = current + "/" + part;
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, part);
                current = next;
            }
        }

        static void SaveTexture(Texture2D tex, string assetPath)
        {
            byte[] bytes = tex.EncodeToPNG();
            string fullPath = "C:/Users/bcgut/OneDrive/Desktop/Caos/ProyectoCaos/" + assetPath;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(fullPath));
            File.WriteAllBytes(fullPath, bytes);
            AssetDatabase.ImportAsset(fullPath);
        }

        static void ConfigureImporter()
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null)
                throw new System.InvalidOperationException("No se encontró el ModelImporter del Alquimista.");

            importer.animationType = ModelImporterAnimationType.Human;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            importer.globalScale = 100f;
            importer.importAnimation = true;
            importer.importBlendShapes = false;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.SaveAndReimport();
        }

        static void ConfigureTexture(string path, bool sRGB, bool normalMap, TextureImporterFormat standaloneFormat)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null)
            {
                Debug.LogWarning("[Caos] No se encontró la textura " + path);
                return;
            }

            bool dirty = false;
            if (importer.maxTextureSize != 4096) { importer.maxTextureSize = 4096; dirty = true; }
            if (importer.filterMode != FilterMode.Trilinear) { importer.filterMode = FilterMode.Trilinear; dirty = true; }
            if (importer.anisoLevel != 8) { importer.anisoLevel = 8; dirty = true; }
            if (!importer.mipmapEnabled) { importer.mipmapEnabled = true; dirty = true; }
            if (importer.mipmapFilter != TextureImporterMipFilter.KaiserFilter) { importer.mipmapFilter = TextureImporterMipFilter.KaiserFilter; dirty = true; }
            if (importer.wrapMode != TextureWrapMode.Repeat) { importer.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            if (importer.textureCompression != TextureImporterCompression.CompressedHQ) { importer.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (importer.compressionQuality != 100) { importer.compressionQuality = 100; dirty = true; }
            if (importer.sRGBTexture != sRGB) { importer.sRGBTexture = sRGB; dirty = true; }
            TextureImporterType type = normalMap ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (importer.textureType != type) { importer.textureType = type; dirty = true; }
            if (importer.textureShape != TextureImporterShape.Texture2D) { importer.textureShape = TextureImporterShape.Texture2D; dirty = true; }
            if (importer.alphaSource != TextureImporterAlphaSource.FromInput) { importer.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
            if (importer.alphaIsTransparency) { importer.alphaIsTransparency = false; dirty = true; }
            if (importer.isReadable) { importer.isReadable = false; dirty = true; }
            if (importer.npotScale != TextureImporterNPOTScale.None) { importer.npotScale = TextureImporterNPOTScale.None; dirty = true; }
            if (importer.streamingMipmaps) { importer.streamingMipmaps = false; dirty = true; }

            TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings("Standalone");
            if (!settings.overridden || settings.maxTextureSize != 4096 || settings.format != standaloneFormat ||
                settings.textureCompression != TextureImporterCompression.CompressedHQ ||
                settings.compressionQuality != 100 || settings.crunchedCompression)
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

        static Texture2D BuildMetalSmoothMask()
        {
            Texture2D metallic = ReadTexture(MetallicPath);
            Texture2D roughness = ReadTexture(RoughnessPath);
            if (metallic == null || roughness == null) return null;

            int w = metallic.width;
            int h = metallic.height;
            Color32[] m = metallic.GetPixels32();
            Color32[] r = roughness.GetPixels32();
            Color[] outPixels = new Color[w * h];

            for (int i = 0; i < w * h; i++)
            {
                float metalValue = Mathf.Max(Mathf.Max(m[i].r, m[i].g), m[i].b);
                float roughnessValue = Mathf.Max(Mathf.Max(r[i].r, r[i].g), r[i].b);
                float metallicAmount = Mathf.Clamp01(metalValue);
                float smoothness = Mathf.Clamp01(1f - roughnessValue);
                outPixels[i] = new Color(0f, 0f, 0f, 0f) { b = metallicAmount, a = smoothness };
            }

            Texture2D mask = new Texture2D(w, h, TextureFormat.RGBA32, false);
            mask.SetPixels(outPixels);
            mask.Apply(false, false);
            return mask;
        }

        static Texture2D BuildEmissionMask()
        {
            Texture2D albedo = ReadTexture(AlbedoPath);
            if (albedo == null) return null;

            int w = albedo.width;
            int h = albedo.height;
            Color32[] c32 = albedo.GetPixels32();
            Color[] pixels = new Color[w * h];
            for (int i = 0; i < w * h; i++) pixels[i] = new Color(c32[i].r, c32[i].g, c32[i].b, c32[i].a);
            Color[] outPixels = new Color[w * h];

            for (int i = 0; i < w * h; i++)
            {
                Color c = pixels[i];
                float maxc = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
                float minc = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                bool greenTinted = c.b > c.r * 1.15f && c.g > c.r * 1.02f;
                float glow = greenTinted ? Mathf.Max(0f, (maxc - minc) - 0.05f) * 4.5f : 0f;
                float brightness = Mathf.Clamp01(maxc * 1.7f);
                float value = Mathf.Clamp01(glow * brightness);
                outPixels[i] = new Color(value, value, value, 0f);
            }

            Texture2D mask = new Texture2D(w, h, TextureFormat.RGBA32, false);
            mask.SetPixels(outPixels);
            mask.Apply(false, false);
            return mask;
        }

        static Texture2D ReadTexture(string path)
        {
            string fullPath = "C:/Users/bcgut/OneDrive/Desktop/Caos/ProyectoCaos/" + path;
            if (File.Exists(fullPath))
            {
                byte[] bytes = File.ReadAllBytes(fullPath);
                Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                tex.LoadImage(bytes);
                tex.Apply();
                return tex;
            }
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            bool wasReadable = importer.isReadable;
            importer.isReadable = true;
            importer.SaveAndReimport();
            Texture2D loaded = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            importer.isReadable = wasReadable;
            importer.SaveAndReimport();
            return loaded;
        }

        static Texture2D LoadTexture(string path)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture == null) Debug.LogWarning("[Caos] Falta la textura " + path);
            return texture;
        }

        static Material CreateSurfaceMaterial()
        {
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = "Alquimista_Surface" };

            Texture2D albedo = LoadTexture(AlbedoPath);
            Texture2D normal = LoadTexture(NormalPath);
            Texture2D mask = LoadTexture(MetalSmoothPath);
            Texture2D emission = LoadTexture(EmissionMaskPath);

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", albedo);
            if (material.HasProperty("_BumpMap")) material.SetTexture("_BumpMap", normal);
            if (material.HasProperty("_MetallicGlossMap")) material.SetTexture("_MetallicGlossMap", mask);
            if (material.HasProperty("_EmissionMap")) material.SetTexture("_EmissionMap", emission);

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 1f);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.35f);
            if (material.HasProperty("_SmoothnessTextureChannel")) material.SetFloat("_SmoothnessTextureChannel", 0f);
            if (material.HasProperty("_BumpScale")) material.SetFloat("_BumpScale", 1f);
            if (material.HasProperty("_WorkflowMode")) material.SetFloat("_WorkflowMode", 1f);
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 0f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 0f);
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 2f);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 1f);

            Color emissionColor = new Color(EmissionBase, EmissionGreen, EmissionBlue, 1f) * EmissionIntensity;
            if (material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", emissionColor);
                material.EnableKeyword("_EMISSION");
            }

            material.EnableKeyword("_NORMALMAP");
            material.EnableKeyword("_METALLICSPECGLOSSMAP");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            material.renderQueue = -1;
            material.enableInstancing = false;

            AssetDatabase.CreateAsset(material, SurfaceMaterialPath);
            return material;
        }

        static AnimationClip BuildIdleClip()
        {
            const int frameRate = 30;
            // Sin respiración ni balanceo: pose de reposo normal, quieto.
            // Clip sin curvas => el Animator no mueve nada (estado Idle).
            AnimationClip clip = new AnimationClip { name = "Alquimista_Idle", frameRate = frameRate };
            return clip;
        }

        static void AddMuscleCurve(AnimationClip clip, string muscleName, float baseValue,
            float amplitude, float phase, float frequency)
        {
            EditorCurveBinding binding = new EditorCurveBinding
            {
                path = "",
                type = typeof(Animator),
                propertyName = muscleName,
            };

            int frameCount = Mathf.CeilToInt(6f * clip.frameRate);
            AnimationCurve curve = new AnimationCurve();
            for (int frame = 0; frame < frameCount; frame++)
            {
                float t = frame / (float)clip.frameRate;
                float angle = baseValue + amplitude * Mathf.Sin(t * Mathf.PI * 2f * frequency + phase);
                curve.AddKey(t, angle);
            }

            AnimationUtility.SetEditorCurve(clip, binding, curve);
        }

        static AnimatorController BuildAnimatorController(AnimationClip idleClip)
        {
            AnimatorController.CreateAnimatorControllerAtPathWithClip(ControllerPath, idleClip);
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (controller == null)
                throw new System.InvalidOperationException("No se pudo crear el controlador: " + ControllerPath);
            AnimatorStateMachine stateMachine = controller.layers[0].stateMachine;
            if (stateMachine != null && stateMachine.defaultState != null)
                stateMachine.defaultState.name = "Idle";
            return controller;
        }

        static GameObject BuildPrefab(AnimatorController controller, Avatar avatar)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            if (source == null)
                throw new System.InvalidOperationException("No se pudo cargar el FBX del Alquimista.");

            GameObject root = new GameObject("Alquimista_Final");
            GameObject model = (GameObject)PrefabUtility.InstantiatePrefab(source);
            model.name = "Alquimista";
            model.transform.SetParent(root.transform, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            model.transform.localScale = Vector3.one;

            Renderer[] modelRenderers = model.GetComponentsInChildren<Renderer>(true);
            Bounds modelBounds = new Bounds(Vector3.zero, Vector3.zero);
            bool modelFirst = true;
            foreach (Renderer r in modelRenderers)
            {
                if (modelFirst) { modelBounds = r.bounds; modelFirst = false; }
                else modelBounds.Encapsulate(r.bounds);
            }
            model.transform.localPosition = new Vector3(
                model.transform.localPosition.x,
                -modelBounds.min.y,
                model.transform.localPosition.z);

            Avatar modelAvatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            Animator animator = root.AddComponent<Animator>();
            animator.avatar = modelAvatar;
            animator.applyRootMotion = false;
            animator.runtimeAnimatorController = controller;

            SkinnedMeshRenderer skinned = model.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skinned != null)
            {
                skinned.sharedMaterial = CreateSurfaceMaterial();
                skinned.shadowCastingMode = ShadowCastingMode.On;
                skinned.receiveShadows = true;
                skinned.updateWhenOffscreen = true; // no recortar por caja: malla riggeada correcta
                skinned.lightProbeUsage = LightProbeUsage.BlendProbes;
                skinned.reflectionProbeUsage = ReflectionProbeUsage.BlendProbes;
            }

            Transform rightHand = FindBone(model.transform, "RightHand");
            if (rightHand != null)
            {
                GameObject socket = new GameObject("WeaponSocket_RightHand");
                socket.transform.SetParent(rightHand, false);
                socket.transform.localPosition = rightHand.localPosition + rightHand.up * 0.02f;
                socket.transform.localRotation = Quaternion.LookRotation(rightHand.forward, rightHand.up);
            }

            Transform headBone = FindBone(model.transform, "Head");
            if (headBone != null)
            {
                GameObject headMarker = new GameObject("Head");
                headMarker.transform.SetParent(headBone, false);
                headMarker.transform.localPosition = Vector3.zero;
            }

            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            GameObject prefabAsset = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            Animator prefabAnimator = prefabAsset.GetComponent<Animator>();
            prefabAnimator.runtimeAnimatorController = controller;
            prefabAnimator.avatar = modelAvatar;
            EditorUtility.SetDirty(prefabAsset);

            UnityEngine.Object.DestroyImmediate(root);

            return prefabAsset;
        }

        static Transform FindBone(Transform root, string name)
        {
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name || t.name.EndsWith(":" + name)) return t;
            }
            return null;
        }
    }
}
