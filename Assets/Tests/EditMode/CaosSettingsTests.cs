using NUnit.Framework;
using UnityEngine;
using Caos.Settings;

namespace Caos.Tests
{
    public class CaosSettingsTests
    {
        static readonly string[] Keys =
        {
            "Caos.Settings.DisplayMode",
            "Caos.Settings.Width",
            "Caos.Settings.Height",
            "Caos.Settings.MasterVolume",
            "Caos.Settings.SfxVolume",
            "Caos.Settings.ZoomSpeed"
        };

        [SetUp]
        public void SetUp()
        {
            Clear();
            CaosSettings.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            Clear();
            CaosSettings.Reload();
        }

        [Test]
        public void Defaults_KeepTheCurrentGameFeel()
        {
            Assert.That(CaosSettings.Mode, Is.EqualTo(CaosSettings.DisplayMode.PantallaCompleta));
            Assert.That(CaosSettings.Width, Is.Zero);
            Assert.That(CaosSettings.Height, Is.Zero);
            Assert.That(CaosSettings.MasterVolume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(CaosSettings.SfxVolume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(CaosSettings.ZoomSpeed, Is.EqualTo(2f).Within(0.001f));
        }

        [Test]
        public void VolumesAndZoom_AreClampedToSafeValues()
        {
            CaosSettings.SetMasterVolume(4f);
            CaosSettings.SetSfxVolume(-3f);
            CaosSettings.SetZoomSpeed(99f);

            Assert.That(CaosSettings.MasterVolume, Is.EqualTo(1f).Within(0.001f));
            Assert.That(CaosSettings.SfxVolume, Is.Zero);
            Assert.That(CaosSettings.ZoomSpeed, Is.EqualTo(4f).Within(0.001f));

            CaosSettings.SetMasterVolume(-1f);
            CaosSettings.SetSfxVolume(0.35f);
            CaosSettings.SetZoomSpeed(0f);

            Assert.That(CaosSettings.MasterVolume, Is.Zero);
            Assert.That(CaosSettings.SfxVolume, Is.EqualTo(0.35f).Within(0.001f));
            Assert.That(CaosSettings.ZoomSpeed, Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void Settings_SurviveAReloadFromPlayerPrefs()
        {
            CaosSettings.SetMasterVolume(0.42f);
            CaosSettings.SetSfxVolume(0.63f);
            CaosSettings.SetZoomSpeed(1.25f);

            CaosSettings.Reload();

            Assert.That(CaosSettings.MasterVolume, Is.EqualTo(0.42f).Within(0.001f));
            Assert.That(CaosSettings.SfxVolume, Is.EqualTo(0.63f).Within(0.001f));
            Assert.That(CaosSettings.ZoomSpeed, Is.EqualTo(1.25f).Within(0.001f));
        }

        [Test]
        public void DisplayModes_MapToUnityWithoutExclusiveFullScreen()
        {
            Assert.That(CaosSettings.UnityMode(CaosSettings.DisplayMode.PantallaCompleta),
                Is.EqualTo(FullScreenMode.FullScreenWindow));
            Assert.That(CaosSettings.UnityMode(CaosSettings.DisplayMode.Maximizada),
                Is.EqualTo(FullScreenMode.MaximizedWindow));
            Assert.That(CaosSettings.UnityMode(CaosSettings.DisplayMode.Ventana),
                Is.EqualTo(FullScreenMode.Windowed));
        }

        [Test]
        public void ResolutionCycle_ChangesAndWrapsAround()
        {
            string initial = CaosSettings.CurrentResolutionLabel();
            CaosSettings.CycleResolution(1);
            Assert.That(CaosSettings.CurrentResolutionLabel(), Is.Not.EqualTo(initial));

            CaosSettings.CycleResolution(-1);
            Assert.That(CaosSettings.CurrentResolutionLabel(), Is.EqualTo(initial));
        }

        static void Clear()
        {
            foreach (string key in Keys) PlayerPrefs.DeleteKey(key);
            PlayerPrefs.Save();
        }
    }
}
