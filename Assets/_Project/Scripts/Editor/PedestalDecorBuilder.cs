using UnityEditor;
using UnityEngine;
using Caos.UI;

namespace Caos.EditorTools
{
    /// <summary>
    /// Decora el pedestal del campeón con una banda de runas, un círculo
    /// mágico giratorio, dos candelabros con llama y una calavera. Todo se
    /// construye con primitivas y materiales procedurales: sin assets externos
    /// ni Animator.
    /// </summary>
    public static class PedestalDecorBuilder
    {
        const string MaterialFolder = "Assets/_Project/Materials/";

        readonly struct Bar
        {
            public readonly float X;
            public readonly float Y;
            public readonly float W;
            public readonly float H;
            public readonly float Angle;

            public Bar(float x, float y, float w, float h, float angle)
            {
                X = x;
                Y = y;
                W = w;
                H = h;
                Angle = angle;
            }
        }

        // Cada patrón es un glifo angular de 2-3 trazos. Se alternan para que
        // la banda no parezca una repetición mecánica.
        static readonly Bar[][] Patterns =
        {
            new[]
            {
                new Bar(0f, 0f, 0.014f, 0.09f, 0f),
                new Bar(0.022f, 0.018f, 0.05f, 0.014f, 38f)
            },
            new[]
            {
                new Bar(-0.026f, 0f, 0.014f, 0.08f, 0f),
                new Bar(0.026f, 0f, 0.014f, 0.08f, 0f),
                new Bar(0f, 0.036f, 0.06f, 0.014f, 0f)
            },
            new[]
            {
                new Bar(0f, 0.02f, 0.045f, 0.045f, 45f),
                new Bar(0f, -0.03f, 0.014f, 0.045f, 0f)
            },
            new[]
            {
                new Bar(-0.02f, -0.025f, 0.014f, 0.05f, 25f),
                new Bar(0.02f, 0f, 0.014f, 0.05f, -25f),
                new Bar(0f, 0.03f, 0.05f, 0.014f, 0f)
            },
            new[]
            {
                new Bar(0f, -0.01f, 0.014f, 0.08f, 0f),
                new Bar(-0.022f, 0.03f, 0.04f, 0.014f, 40f),
                new Bar(0.022f, 0.03f, 0.04f, 0.014f, -40f)
            },
            new[]
            {
                new Bar(0f, 0f, 0.014f, 0.085f, 0f),
                new Bar(0f, -0.035f, 0.06f, 0.014f, 0f),
                new Bar(0.025f, 0.03f, 0.045f, 0.014f, 35f)
            },
            new[]
            {
                new Bar(0f, 0.025f, 0.06f, 0.014f, 0f),
                new Bar(-0.025f, -0.005f, 0.014f, 0.06f, 20f),
                new Bar(0.025f, -0.005f, 0.014f, 0.06f, -20f)
            },
            new[]
            {
                new Bar(0f, 0f, 0.014f, 0.09f, 0f),
                new Bar(0f, 0.015f, 0.055f, 0.014f, 0f),
                new Bar(-0.022f, -0.028f, 0.04f, 0.014f, -30f)
            }
        };

        public static void Build(Transform pedestal)
        {
            if (pedestal == null) return;

            var root = new GameObject("PedestalDecor");
            root.transform.SetParent(pedestal.parent, false);
            // Las piezas se colocan desde el suelo, no desde el centro del
            // cilindro del pedestal (que está a y = 0.1).
            root.transform.position = new Vector3(
                pedestal.position.x, 0f, pedestal.position.z);
            root.transform.rotation = Quaternion.identity;

            Material stone = GetMaterial("PedestalStone",
                new Color(0.12f, 0.15f, 0.25f), null, 0.62f, 0.45f);
            Material stoneDark = GetMaterial("PedestalStoneDark",
                new Color(0.06f, 0.08f, 0.14f), null, 0.52f, 0.40f);
            Material gold = GetMaterial("PedestalGold",
                new Color(0.82f, 0.60f, 0.22f),
                new Color(0.42f, 0.26f, 0.06f), 0.82f, 0.90f);
            Material runeCyan = GetMaterial("PedestalRuneCyan",
                new Color(0.18f, 0.82f, 1f),
                new Color(0.18f, 0.82f, 1f) * 2.4f, 0.50f, 0f);
            Material runeViolet = GetMaterial("PedestalRuneViolet",
                new Color(0.62f, 0.38f, 1f),
                new Color(0.62f, 0.38f, 1f) * 2.2f, 0.50f, 0f);
            Material iron = GetMaterial("PedestalIron",
                new Color(0.10f, 0.10f, 0.14f), null, 0.55f, 0.85f);
            Material wax = GetMaterial("PedestalWax",
                new Color(0.93f, 0.87f, 0.72f), null, 0.30f, 0f);
            Material flame = GetMaterial("PedestalFlame",
                new Color(1f, 0.72f, 0.28f),
                new Color(1f, 0.55f, 0.12f) * 3f, 0.20f, 0f);
            Material bone = GetMaterial("PedestalBone",
                new Color(0.84f, 0.80f, 0.66f), null, 0.25f, 0f);
            Material skullDark = GetMaterial("PedestalSkullDark",
                new Color(0.02f, 0.02f, 0.03f), null, 0.20f, 0f);

            // Base escalonada que enmarca el pedestal.
            Piece(PrimitiveType.Cylinder, "PedestalBase", root.transform,
                new Vector3(0f, 0.03f, 0f), new Vector3(2.20f, 0.03f, 2.20f), stoneDark);
            Piece(PrimitiveType.Cylinder, "PedestalBaseTrim", root.transform,
                new Vector3(0f, 0.062f, 0f), new Vector3(2.12f, 0.006f, 2.12f), gold);

            // Banda de piedra con remates dorados.
            Piece(PrimitiveType.Cylinder, "RuneBand", root.transform,
                new Vector3(0f, 0.10f, 0f), new Vector3(1.78f, 0.075f, 1.78f), stone);
            Piece(PrimitiveType.Cylinder, "RuneBandTop", root.transform,
                new Vector3(0f, 0.178f, 0f), new Vector3(1.80f, 0.006f, 1.80f), gold);
            Piece(PrimitiveType.Cylinder, "RuneBandBottom", root.transform,
                new Vector3(0f, 0.026f, 0f), new Vector3(1.80f, 0.006f, 1.80f), gold);

            CreateSideRunes(root.transform, runeCyan, runeViolet);
            CreateRuneCircle(root.transform, runeCyan, runeViolet);
            CreateCandelabra(root.transform, new Vector3(-0.90f, 0f, -0.15f), iron, wax, flame);
            CreateCandelabra(root.transform, new Vector3(0.90f, 0f, -0.15f), iron, wax, flame);
            CreateSkull(root.transform, new Vector3(0f, 0f, 1.0f), bone, skullDark);

            root.AddComponent<CaosPedestalGlow>();
        }

        static void CreateSideRunes(Transform parent, Material cyan, Material violet)
        {
            var group = new GameObject("RuneBandGlyphs");
            group.transform.SetParent(parent, false);

            const float radius = 0.895f;
            const float y = 0.10f;

            for (int i = 0; i < 10; i++)
            {
                float angle = i * 36f;
                float rad = angle * Mathf.Deg2Rad;
                var position = new Vector3(
                    Mathf.Sin(rad) * radius, y, Mathf.Cos(rad) * radius);
                CreateGlyph(group.transform, position, angle,
                    i % 2 == 0 ? cyan : violet, i % Patterns.Length, false);
            }
        }

        static void CreateRuneCircle(Transform parent, Material cyan, Material violet)
        {
            var circle = new GameObject("RuneCircle");
            circle.transform.SetParent(parent, false);

            const float radius = 0.58f;
            const float y = 0.207f;

            for (int i = 0; i < 10; i++)
            {
                float angle = i * 36f + 18f;
                float rad = angle * Mathf.Deg2Rad;
                var position = new Vector3(
                    Mathf.Sin(rad) * radius, y, Mathf.Cos(rad) * radius);
                CreateGlyph(circle.transform, position, angle,
                    i % 2 == 0 ? cyan : violet,
                    (i + 3) % Patterns.Length, true);
            }
        }

        static void CreateGlyph(Transform parent, Vector3 position, float yaw,
            Material material, int pattern, bool flat)
        {
            var glyph = new GameObject(flat ? "RuneTop" : "RuneSide");
            glyph.transform.SetParent(parent, false);
            glyph.transform.localPosition = position;
            glyph.transform.localRotation =
                Quaternion.Euler(flat ? 90f : 0f, yaw, 0f);

            Bar[] bars = Patterns[pattern];
            for (int i = 0; i < bars.Length; i++)
            {
                Bar bar = bars[i];
                Piece(PrimitiveType.Cube, "Bar", glyph.transform,
                    new Vector3(bar.X, bar.Y, 0f),
                    new Vector3(bar.W, bar.H, 0.012f),
                    material, Quaternion.Euler(0f, 0f, bar.Angle));
            }
        }

        static void CreateCandelabra(Transform parent, Vector3 position,
            Material iron, Material wax, Material flame)
        {
            var root = new GameObject("Candelabra");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;

            Piece(PrimitiveType.Cylinder, "Base", root.transform,
                new Vector3(0f, 0.02f, 0f), new Vector3(0.34f, 0.02f, 0.34f), iron);
            Piece(PrimitiveType.Cylinder, "BaseStep", root.transform,
                new Vector3(0f, 0.05f, 0f), new Vector3(0.24f, 0.015f, 0.24f), iron);
            Piece(PrimitiveType.Cylinder, "Stem", root.transform,
                new Vector3(0f, 0.46f, 0f), new Vector3(0.07f, 0.42f, 0.07f), iron);
            Piece(PrimitiveType.Sphere, "Knop", root.transform,
                new Vector3(0f, 0.62f, 0f), new Vector3(0.13f, 0.10f, 0.13f), iron);
            Piece(PrimitiveType.Cube, "Arm", root.transform,
                new Vector3(0f, 0.92f, 0f), new Vector3(0.44f, 0.035f, 0.035f), iron);

            for (int i = -1; i <= 1; i++)
            {
                float x = i * 0.18f;
                Piece(PrimitiveType.Cylinder, "Cup", root.transform,
                    new Vector3(x, 0.945f, 0f), new Vector3(0.12f, 0.02f, 0.12f), iron);
                Piece(PrimitiveType.Cylinder, "Candle", root.transform,
                    new Vector3(x, 1.04f, 0f), new Vector3(0.065f, 0.09f, 0.065f), wax);
                Piece(PrimitiveType.Sphere, "Flame", root.transform,
                    new Vector3(x, 1.16f, 0f), new Vector3(0.05f, 0.085f, 0.05f), flame);
            }

            var lightObject = new GameObject("CandleLight");
            lightObject.transform.SetParent(root.transform, false);
            lightObject.transform.localPosition = new Vector3(0f, 1.18f, 0f);

            var light = lightObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(1f, 0.60f, 0.26f);
            light.range = 2.8f;
            light.intensity = 1.1f;
            light.shadows = LightShadows.None;
            light.renderMode = LightRenderMode.Auto;
        }

        static void CreateSkull(Transform parent, Vector3 position,
            Material bone, Material dark)
        {
            var root = new GameObject("Skull");
            root.transform.SetParent(parent, false);
            root.transform.localPosition = position;
            root.transform.localRotation = Quaternion.Euler(0f, -8f, 4f);

            Piece(PrimitiveType.Sphere, "Cranium", root.transform,
                new Vector3(0f, 0.17f, 0.02f), new Vector3(0.24f, 0.21f, 0.26f), bone);
            Piece(PrimitiveType.Cube, "Jaw", root.transform,
                new Vector3(0f, 0.10f, 0.06f), new Vector3(0.16f, 0.08f, 0.14f), bone);
            Piece(PrimitiveType.Sphere, "EyeL", root.transform,
                new Vector3(-0.065f, 0.18f, 0.14f), new Vector3(0.065f, 0.07f, 0.06f), dark);
            Piece(PrimitiveType.Sphere, "EyeR", root.transform,
                new Vector3(0.065f, 0.18f, 0.14f), new Vector3(0.065f, 0.07f, 0.06f), dark);
            Piece(PrimitiveType.Cube, "Nose", root.transform,
                new Vector3(0f, 0.14f, 0.155f), new Vector3(0.035f, 0.035f, 0.03f),
                dark, Quaternion.Euler(0f, 0f, 45f));

            for (int i = -2; i <= 2; i++)
            {
                Piece(PrimitiveType.Cube, "Tooth", root.transform,
                    new Vector3(i * 0.026f, 0.075f, 0.14f),
                    new Vector3(0.018f, 0.03f, 0.03f), bone);
            }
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
