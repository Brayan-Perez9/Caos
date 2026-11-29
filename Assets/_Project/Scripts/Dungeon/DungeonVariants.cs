using UnityEngine;
using Caos.Maps;

namespace Caos.Dungeon
{
    /// <summary>
    /// Perfil de una mazmorra. No sustituye a DungeonConfig: solo tiñe la
    /// generación y el combate para que cada nombre tenga enemigos propios.
    /// Todo se deriva de la semilla que ya viaja por la red, así que el
    /// protocolo DungeonStart sigue teniendo exactamente los mismos campos.
    /// </summary>
    public sealed class DungeonVariantProfile
    {
        public int Id;
        public string Name;
        public string ShortName;
        public string Subtitle;
        public string Enemies;
        public Color Accent;
        public int[] Shapes;
        public int CasterShape;
        public int EliteShape;
        public Color CasterAccent;
        public Color EliteAccent;
        public float HealthMultiplier = 1f;
        public float SpeedMultiplier = 1f;
        public float DamageMultiplier = 1f;
        public float CasterInterval = 2.6f;
        public ArenaBossKind[] Bosses;
    }

    /// <summary>
    /// Cuatro mazmorras seleccionables. La original conserva el id 0 para que
    /// las partidas y los guardados antiguos sigan funcionando igual.
    /// </summary>
    public static class DungeonVariants
    {
        public const int Classic = 0;
        public const int CrimsonCave = 1;
        public const int VoltCrypt = 2;
        public const int PoisonMarsh = 3;
        public const int Count = 4;

        // La semilla viaja como un solo int. Los dos bits altos marcan el
        // empaquetado, los dos siguientes el id y los 26 bajos la semilla real.
        const int Marker = unchecked((int)0x40000000);
        const int MarkerMask = unchecked((int)0xC0000000);
        const int BaseMask = 0x03FFFFFF;

        public static readonly DungeonVariantProfile[] All =
        {
            new DungeonVariantProfile
            {
                Id = Classic,
                Name = "MAZMORRA DEL CAOS",
                ShortName = "CLÁSICA",
                Subtitle = "La ruta original: cofres, oleadas y un guardián distinto cada vez.",
                Enemies = "Bestias rojas, lanzadores y élites clásicas",
                Accent = DungeonPalette.UiViolet,
                Shapes = new[] { 0, 1, 2, 3 },
                CasterShape = 2,
                EliteShape = 1,
                CasterAccent = DungeonPalette.UiCyan,
                EliteAccent = DungeonPalette.UiViolet,
                HealthMultiplier = 1f,
                SpeedMultiplier = 1f,
                DamageMultiplier = 1f,
                CasterInterval = 2.6f,
                Bosses = new[]
                {
                    ArenaBossKind.Martillo, ArenaBossKind.Canion, ArenaBossKind.Tormenta
                }
            },
            new DungeonVariantProfile
            {
                Id = CrimsonCave,
                Name = "CUEVA ESCARLATA",
                ShortName = "CUEVA",
                Subtitle = "Roca caliente, bestias de fuego y tanques blindados.",
                Enemies = "Bestias ígneas, tanques escarlatas y lanzadores bruscos",
                Accent = new Color32(255, 118, 72, 255),
                Shapes = new[] { 3, 3, 1, 0 },
                CasterShape = 3,
                EliteShape = 1,
                CasterAccent = new Color32(255, 150, 70, 255),
                EliteAccent = new Color32(168, 62, 48, 255),
                HealthMultiplier = 1.18f,
                SpeedMultiplier = 1.08f,
                DamageMultiplier = 1.28f,
                CasterInterval = 3.2f,
                Bosses = new[] { ArenaBossKind.Canion, ArenaBossKind.Martillo }
            },
            new DungeonVariantProfile
            {
                Id = VoltCrypt,
                Name = "CRIPTA VOLTÁCEA",
                ShortName = "CRIPTA",
                Subtitle = "Pasillos estrechos llenos de rayos y centinelas veloces.",
                Enemies = "Lanzadores eléctricos y centinelas de rayo",
                Accent = DungeonPalette.UiCyan,
                Shapes = new[] { 2, 2, 1, 0 },
                CasterShape = 2,
                EliteShape = 1,
                CasterAccent = DungeonPalette.UiCyan,
                EliteAccent = new Color32(112, 196, 255, 255),
                HealthMultiplier = 0.92f,
                SpeedMultiplier = 1.24f,
                DamageMultiplier = 1.12f,
                CasterInterval = 1.9f,
                Bosses = new[] { ArenaBossKind.Tormenta, ArenaBossKind.Canion }
            },
            new DungeonVariantProfile
            {
                Id = PoisonMarsh,
                Name = "PANTANO PONZOÑOSO",
                ShortName = "PANTANO",
                Subtitle = "Enjambres lentos, tanques corruptos y mucho veneno.",
                Enemies = "Enjambres verdes y tanques ponzoñosos",
                Accent = new Color32(126, 214, 96, 255),
                Shapes = new[] { 0, 0, 1, 3 },
                CasterShape = 0,
                EliteShape = 1,
                CasterAccent = new Color32(150, 226, 104, 255),
                EliteAccent = new Color32(74, 118, 52, 255),
                HealthMultiplier = 1.35f,
                SpeedMultiplier = 0.86f,
                DamageMultiplier = 1.38f,
                CasterInterval = 3.6f,
                Bosses = new[] { ArenaBossKind.Martillo, ArenaBossKind.Tormenta }
            }
        };

        public static DungeonVariantProfile Get(int id)
        {
            if (id < 0 || id >= All.Length) id = Classic;
            return All[id];
        }

        /// <summary>Empaqueta id y semilla en el único int que ya envía la red.</summary>
        public static int Pack(int id, int seed)
        {
            if (id < 0 || id >= Count) id = Classic;
            int baseSeed = seed & BaseMask;
            if (baseSeed <= 0) baseSeed = 20261127 & BaseMask;
            return Marker | ((id & 3) << 26) | baseSeed;
        }

        /// <summary>Recupera la variante sin alterar semillas de partidas antiguas.</summary>
        public static void Unpack(int packed, out int id, out int seed)
        {
            if ((packed & MarkerMask) == Marker)
            {
                id = (packed >> 26) & 3;
                if (id >= Count) id = Classic;
                seed = packed & BaseMask;
                if (seed <= 0) seed = 20261127;
                return;
            }

            id = Classic;
            seed = packed;
        }
    }
}
