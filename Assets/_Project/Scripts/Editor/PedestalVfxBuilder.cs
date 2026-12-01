using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Caos.EditorTools
{
    /// <summary>
    /// Perfil de postprocesado del pedestal y prefab de fuego morado para los
    /// braseros. Todo se genera con URP y Particle System, sin assets externos.
    /// </summary>
    public static class PedestalVfxBuilder
    {
        const string ProfilePath = "Assets/Settings/CaosPedestalVolumeProfile.asset";
        const string MaterialsRoot = "Assets/_Project/Materials";
        const string MaterialsFolder = MaterialsRoot + "/Pedestal";
        const string PrefabsRoot = "Assets/_Project/Prefabs";
        const string FlamePrefabPath = PrefabsRoot + "/CaosBrazierFlame.prefab";

        static readonly Color FlameCore = new Color(0.72f, 0.16f, 1f, 1f);
        static readonly Color FlameMid = new Color(0.42f, 0.10f, 0.92f, 1f);
        static readonly Color FlameTip = new Color(0.12f, 0.03f, 0.30f, 0f);
        static readonly Color SparkColor = new Color(0.86f, 0.42f, 1f, 1f);

        [MenuItem("Caos/Rebuild Pedestal VFX")]
        public static void RebuildVfxMenu()
        {
            RebuildVfx();
        }

        public static void RebuildVfx()
        {
            EnsureFolder(MaterialsRoot, "Pedestal");
            EnsureFolder("Assets/_Project", "Prefabs");

            GetPedestalVolumeProfile();
            BuildFlamePrefab();
            AssetDatabase.SaveAssets();
            Debug.Log("[Caos] VFX del pedestal listos: Bloom y fuego morado.");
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
            bloom.threshold.Override(0.72f);
            bloom.intensity.Override(0.85f);
            bloom.scatter.Override(0.70f);
            bloom.tint.Override(new Color(0.88f, 0.72f, 1f, 1f));
            bloom.highQualityFiltering.Override(true);

            AddSubAssetIfNeeded(bloom, profile);
            EditorUtility.SetDirty(profile);
            return profile;
        }

        static void BuildFlamePrefab()
        {
            Material flameMaterial = GetParticleMaterial("Pedestal_Flame", FlameCore, 1.7f);
            Material sparkMaterial = GetParticleMaterial("Pedestal_Spark", SparkColor, 2.2f);

            GameObject root = new GameObject("CaosBrazierFlame");
            ConfigureParticle(CreateParticle("Flame", root.transform), flameMaterial, false);
            ConfigureParticle(CreateParticle("Sparks", root.transform), sparkMaterial, true);

            PrefabUtility.SaveAsPrefabAsset(root, FlamePrefabPath);
            Object.DestroyImmediate(root);
        }

        static ParticleSystem CreateParticle(string name, Transform parent)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<ParticleSystem>();
        }

        static void ConfigureParticle(ParticleSystem system, Material material, bool sparks)
        {
            var main = system.main;
            main.duration = 4f;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.startLifetime = sparks ? new ParticleSystem.MinMaxCurve(0.9f, 1.5f)
                                        : new ParticleSystem.MinMaxCurve(0.8f, 1.3f);
            main.startSpeed = sparks ? new ParticleSystem.MinMaxCurve(0f) : new ParticleSystem.MinMaxCurve(0.45f, 0.8f);
            main.startSize = sparks ? new ParticleSystem.MinMaxCurve(0.012f, 0.022f)
                                    : new ParticleSystem.MinMaxCurve(0.12f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                sparks ? SparkColor : FlameCore);
            main.maxParticles = sparks ? 80 : 150;

            var emission = system.emission;
            emission.rateOverTime = sparks ? 18f : 60f;

            var shape = system.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = sparks ? 0.065f : 0.10f;
            shape.arc = 360f;

            // Velocidad local: el fuego sube con seguridad aunque cambie la
            // orientación por defecto del módulo Shape.
            var velocity = system.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.Local;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            velocity.y = sparks ? new ParticleSystem.MinMaxCurve(0.60f, 0.95f)
                                : new ParticleSystem.MinMaxCurve(0.40f, 0.65f);
            velocity.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);

            var colorLife = system.colorOverLifetime;
            colorLife.enabled = true;
            colorLife.color = new ParticleSystem.MinMaxGradient(
                sparks ? MakeSparkGradient() : MakeFlameGradient());

            var sizeLife = system.sizeOverLifetime;
            sizeLife.enabled = true;
            AnimationCurve sizeCurve = sparks ? MakeSparkSizeCurve() : MakeFlameSizeCurve();
            sizeLife.size = new ParticleSystem.MinMaxCurve(1f, sizeCurve);

            ParticleSystemRenderer renderer = system.GetComponent<ParticleSystemRenderer>();
            renderer.material = material;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.sortingFudge = sparks ? 2f : 1f;
        }

        static Gradient MakeFlameGradient()
        {
            var gradient = new Gradient();
            gradient.SetKeys(
                new[]
                {
                    new GradientColorKey(FlameCore, 0f),
                    new GradientColorKey(FlameMid, 0.5f),
                    new GradientColorKey(FlameTip, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(0.95f, 0.16f),
                    new GradientAlphaKey(0.55f, 0.62f),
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
                    new GradientColorKey(FlameCore, 0.6f),
                    new GradientColorKey(FlameTip, 1f),
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.12f),
                    new GradientAlphaKey(0f, 1f),
                });
            return gradient;
        }

        static AnimationCurve MakeFlameSizeCurve()
        {
            return new AnimationCurve(
                new Keyframe(0f, 0.35f),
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

        static Material GetParticleMaterial(string name, Color color, float emissionScale)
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

            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * emissionScale);
            }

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
