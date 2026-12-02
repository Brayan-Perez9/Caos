using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using Caos.Props;

namespace Caos.EditorTools
{
    /// <summary>
    /// Perfil de postprocesado del pedestal (ACES + Bloom) y prefab de fuego
    /// morado para los braseros. Genera la textura suave del fuego, partículas
    /// aditivas y una Point Light #B042FF con parpadeo Perlin. Todo con URP y
    /// Particle System, sin assets externos ni Animator.
    /// </summary>
    public static class PedestalVfxBuilder
    {
        const string ProfilePath = "Assets/Settings/CaosPedestalVolumeProfile.asset";
        const string MaterialsRoot = "Assets/_Project/Materials";
        const string MaterialsFolder = MaterialsRoot + "/Pedestal";
        const string VfxFolder = "Assets/_Project/VFX";
        const string VfxTextureFolder = VfxFolder + "/Textures";
        const string FlameTexturePath = VfxTextureFolder + "/FuegoMorado_Soft.png";
        const string FlamePrefabPath = VfxFolder + "/FuegoMagicoMorado.prefab";

        static readonly Color FlameCore = new Color(0.78f, 0.30f, 1f, 1f);
        static readonly Color FlameMid = new Color(0.52f, 0.12f, 0.98f, 1f);
        static readonly Color FlameTip = new Color(0.20f, 0.04f, 0.42f, 0f);
        static readonly Color SparkColor = new Color(0.92f, 0.52f, 1f, 1f);
        static readonly Color GlowColor = new Color(0.62f, 0.20f, 1f, 1f);

        [MenuItem("Caos/Rebuild Pedestal VFX")]
        public static void RebuildVfxMenu()
        {
            RebuildVfx();
        }

        public static void RebuildVfx()
        {
            EnsureFolder(MaterialsRoot, "Pedestal");
            EnsureFolder("Assets/_Project", "VFX");
            EnsureFolder(VfxFolder, "Textures");

            GetPedestalVolumeProfile();
            EnsureFlameTexture();
            BuildFlamePrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[Caos] VFX del pedestal listos: ACES, Bloom y fuego morado.");
        }

        public static VolumeProfile GetPedestalVolumeProfile()
        {
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            bool created = profile == null;
            if (created)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                profile.name = "CaosPedestalVolumeProfile";
                AssetDatabase.CreateAsset(profile, ProfilePath);
            }

            Bloom bloom = GetOrAdd<Bloom>(profile);
            bloom.active = true;
            bloom.threshold.Override(0.80f);
            bloom.intensity.Override(1.0f);
            bloom.scatter.Override(0.72f);
            bloom.tint.Override(new Color(0.90f, 0.74f, 1f, 1f));
            bloom.highQualityFiltering.Override(true);

            Tonemapping tonemapping = GetOrAdd<Tonemapping>(profile);
            tonemapping.active = true;
            tonemapping.mode.Override(TonemappingMode.ACES);

            ColorAdjustments color = GetOrAdd<ColorAdjustments>(profile);
            color.active = true;
            color.postExposure.Override(0.10f);
            color.contrast.Override(8f);
            color.saturation.Override(8f);

            AddSubAssetIfNeeded(bloom, profile);
            AddSubAssetIfNeeded(tonemapping, profile);
            AddSubAssetIfNeeded(color, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void BuildFlamePrefab()
        {
            Texture2D soft = AssetDatabase.LoadAssetAtPath<Texture2D>(FlameTexturePath);
            Material flameMaterial = GetParticleMaterial("Pedestal_FuegoMorado", soft);
            Material sparkMaterial = GetParticleMaterial("Pedestal_FuegoChispa", soft);
            Material glowMaterial = GetParticleMaterial("Pedestal_FuegoHalo", soft);

            GameObject root = new GameObject("FuegoMagicoMorado");
            ConfigureParticle(CreateParticle("Flame", root.transform), flameMaterial, ParticleKind.Flame);
            ConfigureParticle(CreateParticle("Embers", root.transform), sparkMaterial, ParticleKind.Embers);
            ConfigureParticle(CreateParticle("Halo", root.transform), glowMaterial, ParticleKind.Halo);

            var lightObject = new GameObject("PurpleLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 0.10f, 0f);
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color32(0xB0, 0x42, 0xFF, 0xFF);
            light.intensity = 2.0f;
            light.range = 2.2f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
            lightObject.AddComponent<CaosPurpleFireLight>();

            PrefabUtility.SaveAsPrefabAsset(root, FlamePrefabPath);
            Object.DestroyImmediate(root);
        }

        enum ParticleKind
        {
            Flame,
            Embers,
            Halo,
        }

        static ParticleSystem CreateParticle(string name, Transform parent)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<ParticleSystem>();
        }

        static void ConfigureParticle(ParticleSystem system, Material material,
            ParticleKind kind)
        {
            bool sparks = kind == ParticleKind.Embers;
            bool halo = kind == ParticleKind.Halo;

            var main = system.main;
            main.duration = 4f;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = sparks
                ? new ParticleSystem.MinMaxCurve(0.9f, 1.6f)
                : halo
                    ? new ParticleSystem.MinMaxCurve(0.7f, 1.1f)
                    : new ParticleSystem.MinMaxCurve(0.50f, 0.80f);
            main.startSpeed = sparks
                ? new ParticleSystem.MinMaxCurve(0.05f, 0.18f)
                : new ParticleSystem.MinMaxCurve(0.30f, 0.55f);

            if (sparks)
            {
                main.startSize3D = false;
                main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.016f);
            }
            else
            {
                // Billboards más altos que anchos: la gota de la textura se
                // estira en vertical y la llama deja de parecer una nube.
                main.startSize3D = true;
                float min = halo ? 0.14f : 0.08f;
                float max = halo ? 0.24f : 0.15f;
                main.startSizeX = new ParticleSystem.MinMaxCurve(min, max);
                main.startSizeY = new ParticleSystem.MinMaxCurve(min * 1.9f, max * 2.1f);
                main.startSizeZ = new ParticleSystem.MinMaxCurve(min, max);
            }

            main.startRotation = new ParticleSystem.MinMaxCurve(-0.25f, 0.25f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                sparks ? SparkColor : halo ? GlowColor : FlameCore);
            main.maxParticles = sparks ? 60 : halo ? 6 : 100;
            main.gravityModifier = sparks ? 0.02f : 0f;

            var emission = system.emission;
            emission.rateOverTime = sparks ? 11f : halo ? 2f : 62f;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = sparks ? 0.055f : halo ? 0.02f : 0.055f;
            shape.arc = 360f;
            shape.rotation = new Vector3(-90f, 0f, 0f);

            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);
            velocity.y = sparks
                ? new ParticleSystem.MinMaxCurve(0.75f, 1.25f)
                : halo
                    ? new ParticleSystem.MinMaxCurve(0.04f, 0.10f)
                    : new ParticleSystem.MinMaxCurve(0.55f, 0.90f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.03f, 0.03f);

            var noise = system.noise;
            noise.enabled = !halo;
            noise.strength = sparks ? 0.10f : 0.05f;
            noise.frequency = 0.65f;
            noise.scrollSpeed = 0.25f;
            noise.damping = true;

            var colorLife = system.colorOverLifetime;
            colorLife.enabled = true;
            colorLife.color = new ParticleSystem.MinMaxGradient(
                sparks ? MakeSparkGradient()
                    : halo ? MakeHaloGradient()
                    : MakeFlameGradient());

            var sizeLife = system.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = sparks ? MakeSparkSizeCurve()
                : halo ? MakeHaloSizeCurve()
                : MakeFlameSizeCurve();
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.material = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = sparks ? 3f : halo ? -1f : 1f;
        }

        static Gradient MakeFlameGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(FlameCore, 0f),
                    new GradientColorKey(FlameMid, 0.45f),
                    new GradientColorKey(FlameTip, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.14f),
                    new GradientAlphaKey(0.55f, 0.60f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        static Gradient MakeSparkGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(SparkColor, 0f),
                    new GradientColorKey(FlameCore, 0.55f),
                    new GradientColorKey(FlameTip, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.10f),
                    new GradientAlphaKey(0.7f, 0.55f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        static Gradient MakeHaloGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(GlowColor, 0f),
                    new GradientColorKey(GlowColor, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.14f, 0.25f),
                    new GradientAlphaKey(0.06f, 0.7f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        static AnimationCurve MakeFlameSizeCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.30f),
                new Keyframe(0.25f, 1f),
                new Keyframe(1f, 0.05f));
        }

        static AnimationCurve MakeSparkSizeCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.2f),
                new Keyframe(0.4f, 1f),
                new Keyframe(1f, 0f));
        }

        static AnimationCurve MakeHaloSizeCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.7f),
                new Keyframe(0.4f, 1f),
                new Keyframe(1f, 0.75f));
        }

        /// <summary>
        /// Textura blanda en forma de llama (blanco + alfa) para que las
        /// partículas no se vean como cuadrados. Se genera una sola vez.
        /// </summary>
        static void EnsureFlameTexture()
        {
            const int size = 256;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "FuegoMorado_Soft"
            };

            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                float v = (y + 0.5f) / size; // 0 abajo, 1 arriba
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size;
                    float dx = (u - 0.5f) / 0.5f;
                    float dy = (v - 0.40f) / 0.5f;

                    // Se estrecha hacia arriba para formar una gota de llama.
                    float taper = 1f - 0.55f *
                        Mathf.Clamp01((v - 0.40f) / 0.60f);
                    float nx = dx / Mathf.Max(0.30f, taper);
                    float r = Mathf.Sqrt(nx * nx * 0.80f + dy * dy * 0.75f);

                    float alpha = Mathf.Clamp01(1f - r);
                    alpha *= alpha;

                    // Máscara de borde: garantiza alfa 0 en todo el contorno
                    // del quad para que no se vean los bordes de la partícula.
                    float border =
                        Smooth01(u / 0.10f) * Smooth01((1f - u) / 0.10f) *
                        Smooth01(v / 0.10f) * Smooth01((1f - v) / 0.08f);
                    alpha *= border;

                    byte a = (byte)(Mathf.Clamp01(alpha) * 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, a);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            File.WriteAllBytes(FlameTexturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(FlameTexturePath, ImportAssetOptions.ForceUpdate);

            var importer = AssetImporter.GetAtPath(FlameTexturePath) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.alphaIsTransparency = true;
                importer.alphaSource = TextureImporterAlphaSource.FromInput;
                importer.sRGBTexture = true;
                importer.mipmapEnabled = true;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.filterMode = FilterMode.Bilinear;
                importer.maxTextureSize = 256;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }

        static float Smooth01(float value)
        {
            float t = Mathf.Clamp01(value);
            return t * t * (3f - 2f * t);
        }

        static Material GetParticleMaterial(string name, Texture2D soft)
        {
            string path = MaterialsFolder + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (shader == null) shader = Shader.Find("Particles/Standard Unlit");

            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", soft);
            if (material.HasProperty("_MainTex")) material.SetTexture("_MainTex", soft);
            // El color real lo aporta el Particle System (startColor y
            // colorOverLifetime); el material se queda blanco para no teñir dos
            // veces la llama.
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", Color.white);
            if (material.HasProperty("_Color")) material.SetColor("_Color", Color.white);

            // Fuego con suavidad y filtrado de alta calidad para que no se vea
            // pixelado y los bordes sean suaves.
            if (material.HasProperty("_SoftParticlesEnabled")) material.SetFloat("_SoftParticlesEnabled", 1f);
            if (material.HasProperty("_SoftParticlesFarFadeDistance")) material.SetFloat("_SoftParticlesFarFadeDistance", 2f);
            if (material.HasProperty("_SoftParticlesNearFadeDistance")) material.SetFloat("_SoftParticlesNearFadeDistance", 0f);

            // Transparente aditivo: el fuego suma luz en vez de tapar la piedra.
            if (material.HasProperty("_Surface")) material.SetFloat("_Surface", 1f);
            if (material.HasProperty("_Blend")) material.SetFloat("_Blend", 2f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)BlendMode.One);
            if (material.HasProperty("_SrcBlendAlpha")) material.SetFloat("_SrcBlendAlpha", (float)BlendMode.SrcAlpha);
            if (material.HasProperty("_DstBlendAlpha")) material.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", 0f);

            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetOverrideTag("RenderType", "Transparent");
            material.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void EnsureFolder(string parent, string child)
        {
            string path = parent + "/" + child;
            if (!AssetDatabase.IsValidFolder(path))
                AssetDatabase.CreateFolder(parent, child);
        }

        static T GetOrAdd<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet<T>(out T component) && component != null) return component;
            return profile.Add<T>(true);
        }

        static void AddSubAssetIfNeeded(Object child, Object parent)
        {
            if (child == null || AssetDatabase.Contains(child)) return;
            AssetDatabase.AddObjectToAsset(child, parent);
        }
    }
}
