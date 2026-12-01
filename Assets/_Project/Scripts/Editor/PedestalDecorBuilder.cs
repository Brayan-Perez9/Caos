using UnityEditor;
using UnityEngine;
using Caos.UI;

namespace Caos.EditorTools
{
    /// <summary>
    /// Construye el basamento del campeón como en la referencia: un dais
    /// circular de piedra con cuatro escalones, bloques biselados, juntas de
    /// energía cian y una estrella dorada incrustada al frente. Todo se genera
    /// con primitivas y materiales procedurales: sin assets externos ni
    /// Animator.
    /// </summary>
    public static class PedestalDecorBuilder
    {
        const string MaterialFolder = "Assets/_Project/Materials/";

        /// <summary>Altura de la cara superior del basamento.</summary>
        public const float TopY = CaosPedestalGlow.StageTopY;

        const float Step = TopY / 4f;

        struct Tier
        {
            public readonly float Outer;
            public readonly float Inner;
            public readonly float Bottom;
            public readonly float Top;
            public readonly int Count;

            public Tier(float outer, float inner, float bottom, float top, int count)
            {
                Outer = outer;
                Inner = inner;
                Bottom = bottom;
                Top = top;
                Count = count;
            }

            public float Height => Top - Bottom;
            public float Depth => Outer - Inner;
            public float Middle => (Outer + Inner) * 0.5f;
        }

        // Cuatro escalones que se estrechan hacia arriba. El último es el
        // borde de la tapa, donde se apoya el campeón.
        static readonly Tier[] Tiers =
        {
            new Tier(1.00f, 0.88f, 0f, Step, 20),
            new Tier(0.96f, 0.84f, Step, Step * 2f, 20),
            new Tier(0.92f, 0.80f, Step * 2f, Step * 3f, 18),
            new Tier(0.90f, 0.855f, Step * 3f, TopY, 18),
        };

        public static void Build(Transform pedestal)
        {
            if (pedestal == null) return;

            var root = new GameObject("PedestalDecor");
            root.transform.SetParent(pedestal.parent, false);
            // Las piezas se colocan desde el suelo, no desde el centro del
            // cilindro del pedestal.
            root.transform.position = new Vector3(
                pedestal.position.x, 0f, pedestal.position.z);
            root.transform.rotation = Quaternion.identity;

            Material slabA = GetMaterial("PedestalSlabA",
                new Color(0.24f, 0.30f, 0.40f), null, 0.28f, 0.05f);
            Material slabB = GetMaterial("PedestalSlabB",
                new Color(0.30f, 0.36f, 0.46f), null, 0.30f, 0.05f);
            Material slabC = GetMaterial("PedestalSlabC",
                new Color(0.34f, 0.27f, 0.24f), null, 0.26f, 0.04f);
            Material slabD = GetMaterial("PedestalSlabD",
                new Color(0.15f, 0.19f, 0.26f), null, 0.24f, 0.04f);
            Material cap = GetMaterial("PedestalSlabEdge",
                new Color(0.42f, 0.48f, 0.58f), null, 0.34f, 0.08f);
            Material core = GetMaterial("PedestalCore",
                new Color(0.07f, 0.09f, 0.13f), null, 0.20f, 0.02f);
            Material seam = GetMaterial("PedestalSeamCyan",
                new Color(0.20f, 0.85f, 1f),
                new Color(0.18f, 0.80f, 1f) * 1.35f, 0.40f, 0f);
            Material gold = GetMaterial("PedestalStarGold",
                new Color(0.95f, 0.70f, 0.25f),
                new Color(1f, 0.66f, 0.20f) * 1.15f, 0.80f, 0.90f);
            Material starStone = GetMaterial("PedestalStarStone",
                new Color(0.38f, 0.27f, 0.19f), null, 0.34f, 0.18f);
            Material starCap = GetMaterial("PedestalStarEdge",
                new Color(0.50f, 0.37f, 0.24f), null, 0.38f, 0.20f);
            Material starDark = GetMaterial("PedestalStarDark",
                new Color(0.09f, 0.06f, 0.04f), null, 0.22f, 0.10f);

            // La estrella y su contorno deben verse por ambas caras.
            SetCullOff(gold);
            SetCullOff(starDark);

            var slabs = new[] { slabA, slabB, slabC, slabD };

            for (int i = 0; i < Tiers.Length; i++)
                BuildTier(root.transform, i, Tiers[i], slabs, cap, core, seam);

            for (int i = 1; i < Tiers.Length; i++)
                BuildTreadGlow(root.transform, Tiers[i - 1], Tiers[i], seam);

            BuildStar(root.transform, gold, starStone, starCap, starDark);
            BuildLights(root.transform);

            root.AddComponent<CaosPedestalGlow>();
        }

        static void BuildTier(Transform parent, int index, Tier tier,
            Material[] slabs, Material cap, Material core, Material seam)
        {
            var group = new GameObject($"Tier{index + 1}");
            group.transform.SetParent(parent, false);

            // Núcleo oscuro: cierra el hueco entre bloques y da profundidad.
            Disc("Core", group.transform, tier.Bottom,
                tier.Inner - 0.008f, tier.Height, core);

            float step = Mathf.PI * 2f / tier.Count;
            const float gap = 0.012f;
            float y = (tier.Bottom + tier.Top) * 0.5f;

            for (int i = 0; i < tier.Count; i++)
            {
                float angle = (i + 0.5f) * step;
                float arc = step * tier.Middle;
                float width = Mathf.Max(0.05f, arc - gap);
                int seed = index * 97 + i;
                float jitter = Hash(seed);

                Material slab = slabs[
                    Mathf.Clamp((int)(Hash(seed + 11) * slabs.Length),
                        0, slabs.Length - 1)];

                var position = new Vector3(
                    Mathf.Sin(angle) * tier.Middle, y,
                    Mathf.Cos(angle) * tier.Middle);
                var rotation = Quaternion.Euler(0f, angle * Mathf.Rad2Deg, 0f);

                Piece(PrimitiveType.Cube, "Slab", group.transform, position,
                    new Vector3(width + (jitter - 0.5f) * 0.006f,
                        tier.Height - 0.004f, tier.Depth),
                    slab, rotation);

                // Bisel: franja clara en el borde superior de la cara frontal.
                var edgePosition = position + rotation * new Vector3(
                    0f, tier.Height * 0.5f - 0.008f, tier.Depth * 0.5f - 0.006f);
                Piece(PrimitiveType.Cube, "SlabEdge", group.transform,
                    edgePosition, new Vector3(width - 0.012f, 0.012f, 0.012f),
                    cap, rotation);

                // Solo algunas juntas emiten luz, como en la referencia.
                if (Hash(seed + 53) > 0.55f)
                {
                    float jointAngle = i * step;
                    var jointPosition = new Vector3(
                        Mathf.Sin(jointAngle) * tier.Middle, y,
                        Mathf.Cos(jointAngle) * tier.Middle);
                    var jointRotation = Quaternion.Euler(
                        0f, jointAngle * Mathf.Rad2Deg, 0f);
                    Piece(PrimitiveType.Cube, "GlowJoint", group.transform,
                        jointPosition, new Vector3(0.007f,
                            tier.Height - 0.018f, 0.02f), seam, jointRotation);
                }
            }
        }

        /// <summary>Línea de energía sobre la huella de cada escalón.</summary>
        static void BuildTreadGlow(Transform parent, Tier lower, Tier upper,
            Material seam)
        {
            Disc("TreadGlow", parent, upper.Bottom - 0.001f,
                lower.Outer - 0.006f, 0.004f, seam);
        }

        static void BuildStar(Transform parent, Material gold,
            Material stone, Material cap, Material dark)
        {
            var emblem = new GameObject("StarEmblem");
            emblem.transform.SetParent(parent, false);
            emblem.transform.localRotation = Quaternion.Euler(0f, 26f, 0f);

            const float radius = 0.905f;
            const float centerY = 0.33f;
            const float depth = 0.16f;

            // Marco oscuro que separa el bloque del resto de la piedra.
            Piece(PrimitiveType.Cube, "StarFrame", emblem.transform,
                new Vector3(0f, centerY, radius - 0.02f),
                new Vector3(0.46f, 0.32f, 0.12f), dark);
            // Bloque de bronce que sobresale del borde superior.
            Piece(PrimitiveType.Cube, "StarBlock", emblem.transform,
                new Vector3(0f, centerY, radius),
                new Vector3(0.42f, 0.28f, depth), stone);
            // Tapa biselada del bloque.
            Piece(PrimitiveType.Cube, "StarCap", emblem.transform,
                new Vector3(0f, centerY + 0.147f, radius),
                new Vector3(0.42f, 0.014f, depth), cap);

            float front = radius + depth * 0.5f;
            CreateStar(emblem.transform, "StarOutline", 0.125f, 0.050f,
                centerY, front + 0.002f, dark);
            CreateStar(emblem.transform, "StarGold", 0.108f, 0.044f,
                centerY, front + 0.007f, gold);
            CreateStar(emblem.transform, "StarHighlight", 0.066f, 0.027f,
                centerY, front + 0.012f, gold);
        }

        static void CreateStar(Transform parent, string name, float outer,
            float inner, float centerY, float z, Material material)
        {
            var star = new GameObject(name);
            star.transform.SetParent(parent, false);
            star.transform.localPosition = new Vector3(0f, centerY, z);

            var mesh = BuildStarMesh(outer, inner);
            star.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = star.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
        }

        /// <summary>Estrella plana de cinco puntas con centro y perímetro.</summary>
        static Mesh BuildStarMesh(float outer, float inner)
        {
            var vertices = new Vector3[11];
            var normals = new Vector3[11];
            vertices[0] = Vector3.zero;
            normals[0] = Vector3.forward;

            for (int i = 0; i < 10; i++)
            {
                // Empieza en la punta superior y avanza en sentido horario.
                float angle = Mathf.PI * 0.5f - i * Mathf.PI / 5f;
                float radius = (i % 2 == 0) ? outer : inner;
                vertices[i + 1] = new Vector3(
                    Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius, 0f);
                normals[i + 1] = Vector3.forward;
            }

            var triangles = new int[10 * 3];
            for (int i = 0; i < 10; i++)
            {
                int a = i + 1;
                int b = (i + 1) % 10 + 1;
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = a;
                triangles[i * 3 + 2] = b;
            }

            var mesh = new Mesh { name = "CaosStar" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        static void BuildLights(Transform parent)
        {
            // Luz cian que sale del centro del basamento y baña los pies.
            var cyan = new GameObject("PedestalCyanLight");
            cyan.transform.SetParent(parent, false);
            cyan.transform.localPosition = new Vector3(0f, TopY + 0.04f, 0f);
            AddLight(cyan, new Color(0.25f, 0.85f, 1f), 2.4f, 1.05f);

            // Luz cálida de la estrella, como un ascua delante del bloque.
            var star = new GameObject("StarLight");
            star.transform.SetParent(parent, false);
            star.transform.localPosition = new Vector3(
                Mathf.Sin(26f * Mathf.Deg2Rad) * 1.06f, 0.36f,
                Mathf.Cos(26f * Mathf.Deg2Rad) * 1.06f);
            AddLight(star, new Color(1f, 0.62f, 0.26f), 1.5f, 0.85f);

            // Refuerzo cian bajo el frente para que los escalones no queden
            // negros donde no llega la luz del sol.
            var baseLight = new GameObject("PedestalBaseLight");
            baseLight.transform.SetParent(parent, false);
            baseLight.transform.localPosition = new Vector3(0f, 0.10f, 1.02f);
            AddLight(baseLight, new Color(0.22f, 0.75f, 1f), 1.8f, 0.45f);
        }

        static void AddLight(GameObject target, Color color, float range,
            float intensity)
        {
            var light = target.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = range;
            light.intensity = intensity;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        static GameObject Disc(string name, Transform parent, float bottom,
            float radius, float height, Material material)
        {
            return Piece(PrimitiveType.Cylinder, name, parent,
                new Vector3(0f, bottom + height * 0.5f, 0f),
                new Vector3(radius * 2f, height * 0.5f, radius * 2f),
                material);
        }

        static GameObject Piece(PrimitiveType type, string name, Transform parent,
            Vector3 position, Vector3 scale, Material material,
            Quaternion? rotation = null)
        {
            var piece = GameObject.CreatePrimitive(type);
            piece.name = name;
            piece.transform.SetParent(parent, false);
            piece.transform.localPosition = position;
            piece.transform.localScale = scale;
            piece.transform.localRotation = rotation ?? Quaternion.identity;

            var collider = piece.GetComponent<Collider>();
            if (collider != null) Object.DestroyImmediate(collider);

            var renderer = piece.GetComponent<Renderer>();
            if (renderer != null) renderer.sharedMaterial = material;
            return piece;
        }

        /// <summary>Ruido determinista para que el build siempre dé lo mismo.</summary>
        static float Hash(int seed)
        {
            uint x = (uint)seed * 747796405u + 2891336453u;
            x = ((x >> ((int)(x >> 28) + 4)) ^ x) * 277803737u;
            x = (x >> 22) ^ x;
            return (x & 0xFFFFFF) / 16777215f;
        }

        static void SetCullOff(Material material)
        {
            if (material == null) return;
            if (material.HasProperty("_Cull")) material.SetFloat("_Cull", 0f);
            material.doubleSidedGI = true;
        }

        static Material GetMaterial(string name, Color baseColor,
            Color? emission, float smoothness, float metallic)
        {
            string path = MaterialFolder + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }

            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", baseColor);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", baseColor);
            if (material.HasProperty("_Smoothness"))
                material.SetFloat("_Smoothness", smoothness);
            if (material.HasProperty("_Metallic"))
                material.SetFloat("_Metallic", metallic);

            if (emission.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission.Value);
                material.globalIlluminationFlags =
                    MaterialGlobalIlluminationFlags.None;
            }

            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
