using System.Collections.Generic;
using NUnit.Framework;
using Caos.Dungeon;
using Caos.Player;

namespace Caos.Tests
{
    public class DungeonVariantTests
    {
        [Test]
        public void Pack_Unpack_RoundTripsEveryDungeon()
        {
            for (int id = 0; id < DungeonVariants.Count; id++)
            {
                int seed = 20261127 + id * 7919;
                int packed = DungeonVariants.Pack(id, seed);
                DungeonVariants.Unpack(packed, out int actualId, out int actualSeed);

                Assert.That(actualId, Is.EqualTo(id), "Id de mazmorra perdido");
                Assert.That(actualSeed, Is.EqualTo(seed), "Semilla base perdida");
            }
        }

        [Test]
        public void Unpack_LegacySeed_KeepsClassicDungeon()
        {
            DungeonVariants.Unpack(20261127, out int id, out int seed);

            Assert.That(id, Is.EqualTo(DungeonVariants.Classic));
            Assert.That(seed, Is.EqualTo(20261127));
        }

        [Test]
        public void Variants_HaveDistinctNamesEnemiesAndBossPools()
        {
            var names = new HashSet<string>();
            var enemies = new HashSet<string>();

            for (int id = 0; id < DungeonVariants.Count; id++)
            {
                DungeonVariantProfile profile = DungeonVariants.Get(id);
                Assert.That(profile.Name, Is.Not.Null.And.Not.Empty);
                Assert.That(names.Add(profile.Name), Is.True, "Nombre repetido: " + profile.Name);
                Assert.That(enemies.Add(profile.Enemies), Is.True,
                    "Descripción de enemigos repetida: " + profile.Enemies);
                Assert.That(profile.Bosses, Is.Not.Null);
                Assert.That(profile.Bosses.Length, Is.GreaterThan(0));
                Assert.That(profile.Shapes, Is.Not.Null);
                Assert.That(profile.Shapes.Length, Is.GreaterThan(0));
                Assert.That(profile.HealthMultiplier, Is.GreaterThan(0f));
            }
        }

        [Test]
        public void CharacterCatalog_UsesAppendedCostumeIndices()
        {
            Assert.That(OutfitCatalog.Costumes.Length, Is.GreaterThanOrEqualTo(5));
            Assert.That(OutfitCatalog.Costumes[3], Is.EqualTo("Panda"));
            Assert.That(OutfitCatalog.Costumes[4], Is.EqualTo("Pollito"));

            Assert.That(CaosCharacterCatalog.Count, Is.EqualTo(3));
            Assert.That(CaosCharacterCatalog.Names, Is.EqualTo(
                new[] { "Capi Pachón", "Mochi Bambú", "Pío Rayo" }));
            Assert.That(CaosCharacterCatalog.PandaCostume, Is.EqualTo(3));
            Assert.That(CaosCharacterCatalog.ChickCostume, Is.EqualTo(4));
        }

        [Test]
        public void CharacterCatalog_HasCreativeUniqueNamesAndCompleteDescriptions()
        {
            var names = new HashSet<string>();
            for (int i = 0; i < CaosCharacterCatalog.Count; i++)
            {
                Assert.That(CaosCharacterCatalog.Names[i], Is.Not.Null.And.Not.Empty);
                Assert.That(names.Add(CaosCharacterCatalog.Names[i]), Is.True,
                    "Nombre repetido: " + CaosCharacterCatalog.Names[i]);
                Assert.That(CaosCharacterCatalog.Descriptions[i], Is.Not.Null.And.Not.Empty);
                Assert.That(CaosCharacterCatalog.Colors[i].a, Is.EqualTo(1f));
            }

            Assert.That(CaosCharacterCatalog.Descriptions[CaosCharacterCatalog.Panda],
                Does.Contain("bambú"));
            Assert.That(CaosCharacterCatalog.Descriptions[CaosCharacterCatalog.Chick],
                Does.Contain("pico afilado").And.Contain("alas"));
        }
    }
}
