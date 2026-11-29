using System;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Caos.Dungeon;
using Caos.Maps;

namespace Caos.Tests
{
    public class DungeonAggroTests
    {
        [Test]
        public void KillBonus_GrowsWithKillsAndStopsAtCap()
        {
            Assert.That(DungeonAggro.KillBonus(0), Is.EqualTo(0f));
            Assert.That(DungeonAggro.KillBonus(1), Is.EqualTo(DungeonAggro.PerKill));
            Assert.That(DungeonAggro.KillBonus(5), Is.EqualTo(DungeonAggro.MaxKillBonus));
            Assert.That(DungeonAggro.KillBonus(500), Is.EqualTo(DungeonAggro.MaxKillBonus));
        }

        [Test]
        public void DistanceFactor_PenalizesFarTargetsWithoutRemovingThem()
        {
            Assert.That(DungeonAggro.DistanceFactor(0f), Is.EqualTo(1f));
            Assert.That(DungeonAggro.DistanceFactor(4f), Is.EqualTo(1f));
            Assert.That(DungeonAggro.DistanceFactor(40f), Is.GreaterThan(0f));
            Assert.That(DungeonAggro.DistanceFactor(40f),
                Is.LessThan(DungeonAggro.DistanceFactor(10f)));
        }

        [Test]
        public void PickTarget_UsesWeightsAndHandlesEmptyCases()
        {
            var weights = new List<float> { 2f, 1f };

            Assert.That(DungeonAggro.PickTarget(new float[0], 0.5f), Is.EqualTo(-1));
            Assert.That(DungeonAggro.PickTarget(new[] { 0f, 0f }, 0.5f), Is.EqualTo(0));
            Assert.That(DungeonAggro.PickTarget(weights, 0.1f), Is.EqualTo(0));
            Assert.That(DungeonAggro.PickTarget(weights, 0.9f), Is.EqualTo(1));
            Assert.That(DungeonAggro.PickTarget(weights, 1f), Is.EqualTo(1));
        }

        [Test]
        public void Kills_ReachEnemiesThroughTheCombatDirector()
        {
            var go = new GameObject("AgroDirectorTest");
            try
            {
                var director = go.AddComponent<DungeonDirector>();
                var bridge = go.AddComponent<DungeonCombatBridge>();
                Field(bridge, "_director").SetValue(bridge, director);
                MethodInfo register = typeof(DungeonDirector).GetMethod("RegisterKill",
                    BindingFlags.NonPublic | BindingFlags.Instance);
                Assert.That(register, Is.Not.Null, "RegisterKill no encontrado");

                Assert.That(director.LocalKills, Is.EqualTo(0));
                register.Invoke(director, null);
                register.Invoke(director, null);

                IArenaCombatDirector enemiesView = bridge;
                Assert.That(director.LocalKills, Is.EqualTo(2));
                Assert.That(enemiesView.LocalKills, Is.EqualTo(2));
                Assert.That(DungeonAggro.KillBonus(enemiesView.LocalKills),
                    Is.GreaterThan(0f));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(go);
            }
        }

        static FieldInfo Field(object target, string name)
        {
            FieldInfo field = target.GetType().GetField(name,
                BindingFlags.NonPublic | BindingFlags.Instance);
            Assert.That(field, Is.Not.Null, "Campo no encontrado: " + name);
            return field;
        }

        [Test]
        public void PickTarget_LeaderGetsMoreAggroButTeammateStillGetsPicked()
        {
            float leader = 1f + DungeonAggro.KillBonus(5);
            var weights = new[] { leader, 1f };
            var random = new System.Random(20261129);
            int leaderPicks = 0;
            int teammatePicks = 0;

            for (int i = 0; i < 1000; i++)
            {
                if (DungeonAggro.PickTarget(weights, (float)random.NextDouble()) == 0)
                    leaderPicks++;
                else
                    teammatePicks++;
            }

            Assert.That(leaderPicks, Is.GreaterThan(teammatePicks),
                "Quien más bajas lleva debe ser perseguido más a menudo");
            Assert.That(teammatePicks, Is.GreaterThan(100),
                "El compañero no debe desaparecer de la ruleta de agro");
        }
    }
}
