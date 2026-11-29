using System;
using System.Collections.Generic;
using UnityEngine;
using Caos.Maps;
using Caos.Player;

namespace Caos.Settings
{
    /// <summary>
    /// Preferencias básicas del juego: vídeo, volumen, cámara y accesibilidad.
    /// Todo se guarda con PlayerPrefs, como el resto del perfil de Caos.
    /// </summary>
    public static class CaosSettings
    {
        public enum DisplayMode
        {
            PantallaCompleta,
            Maximizada,
            Ventana
        }

        public struct ResolutionOption
        {
            public int Width;
            public int Height;

            public ResolutionOption(int width, int height)
            {
                Width = width;
                Height = height;
            }

            public bool IsNative => Width <= 0 || Height <= 0;
            public string Label => IsNative ? "NATIVA" : Width + "x" + Height;
        }

        const string ModeKey = "Caos.Settings.DisplayMode";
        const string WidthKey = "Caos.Settings.Width";
        const string HeightKey = "Caos.Settings.Height";
        const string MasterKey = "Caos.Settings.MasterVolume";
        const string SfxKey = "Caos.Settings.SfxVolume";
        const string ZoomKey = "Caos.Settings.ZoomSpeed";

        static bool _loaded;
        static DisplayMode _mode;
        static int _width;
        static int _height;
        static float _master;
        static float _sfx;
        static float _zoom;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void ApplyOnSceneLoad()
        {
            EnsureLoaded();
            ApplyAudio();
            ApplyDisplay(false);
        }

        public static DisplayMode Mode
        {
            get { EnsureLoaded(); return _mode; }
        }

        public static int Width
        {
            get { EnsureLoaded(); return _width; }
        }

        public static int Height
        {
            get { EnsureLoaded(); return _height; }
        }

        public static float MasterVolume
        {
            get { EnsureLoaded(); return _master; }
        }

        public static float SfxVolume
        {
            get { EnsureLoaded(); return _sfx; }
        }

        public static float ZoomSpeed
        {
            get { EnsureLoaded(); return _zoom; }
        }

        public static bool ReduceMotion
        {
            get => PlayerPrefs.GetInt("Caos.ReduceMotion", 0) == 1;
            set
            {
                PlayerPrefs.SetInt("Caos.ReduceMotion", value ? 1 : 0);
                PlayerPrefs.Save();
                Debug.Log("[Caos] Ajustes: menos movimiento " + (value ? "activado" : "desactivado") + ".");

                Camera camera = Camera.main;
                if (camera == null) return;
                PlayerCamera follow = camera.GetComponent<PlayerCamera>();
                if (follow != null) follow.ReduceMotion = value;
            }
        }

        public static bool ReduceFlashing
        {
            get => ArenaJuice.ReduceFlashing;
            set
            {
                ArenaJuice.ReduceFlashing = value;
                Debug.Log("[Caos] Ajustes: destellos reducidos " +
                          (value ? "activados" : "desactivados") + ".");
            }
        }

        /// <summary>Vuelve a leer PlayerPrefs. Útil para tests y para herramientas de editor.</summary>
        public static void Reload()
        {
            _loaded = false;
            EnsureLoaded();
        }

        public static void SetMasterVolume(float value)
        {
            EnsureLoaded();
            _master = Clamp01(value);
            PlayerPrefs.SetFloat(MasterKey, _master);
            PlayerPrefs.Save();
            ApplyAudio();
            Debug.Log("[Caos] Ajustes: volumen general " +
                      Mathf.RoundToInt(_master * 100f) + "%.");
        }

        public static void SetSfxVolume(float value)
        {
            EnsureLoaded();
            _sfx = Clamp01(value);
            PlayerPrefs.SetFloat(SfxKey, _sfx);
            PlayerPrefs.Save();
            Debug.Log("[Caos] Ajustes: efectos " +
                      Mathf.RoundToInt(_sfx * 100f) + "%.");
        }

        public static void SetZoomSpeed(float value)
        {
            EnsureLoaded();
            _zoom = Mathf.Clamp(value, 0.5f, 4f);
            PlayerPrefs.SetFloat(ZoomKey, _zoom);
            PlayerPrefs.Save();
            Debug.Log("[Caos] Ajustes: zoom de cámara x" + _zoom.ToString("0.00") + ".");
        }

        public static void SetDisplayMode(DisplayMode mode)
        {
            EnsureLoaded();
            _mode = mode;
            if (_mode == DisplayMode.Ventana && (_width <= 0 || _height <= 0))
            {
                _width = 1280;
                _height = 720;
            }
            SaveDisplay();
            ApplyDisplay(true);
            Debug.Log("[Caos] Ajustes: modo de ventana " + _mode + ".");
        }

        public static void SetResolution(int width, int height)
        {
            EnsureLoaded();
            _width = Mathf.Max(640, width);
            _height = Mathf.Max(360, height);
            SaveDisplay();
            ApplyDisplay(true);
            Debug.Log("[Caos] Ajustes: resolución " + _width + "x" + _height + ".");
        }

        public static FullScreenMode UnityMode(DisplayMode mode)
        {
            switch (mode)
            {
                case DisplayMode.Maximizada: return FullScreenMode.MaximizedWindow;
                case DisplayMode.Ventana: return FullScreenMode.Windowed;
                default: return FullScreenMode.FullScreenWindow;
            }
        }

        public static IList<ResolutionOption> Resolutions()
        {
            var options = new List<ResolutionOption> { new ResolutionOption(0, 0) };
            var seen = new HashSet<int>();

            foreach (Resolution resolution in Screen.resolutions)
            {
                float ratio = resolution.height > 0
                    ? resolution.width / (float)resolution.height
                    : 0f;
                if (resolution.width < 1024 || resolution.height < 576) continue;
                if (ratio < 1.5f || ratio > 2.1f) continue;

                int key = resolution.width * 10000 + resolution.height;
                if (!seen.Add(key)) continue;
                options.Add(new ResolutionOption(resolution.width, resolution.height));
            }

            if (options.Count == 1)
            {
                options.Add(new ResolutionOption(1280, 720));
                options.Add(new ResolutionOption(1600, 900));
                options.Add(new ResolutionOption(1920, 1080));
            }

            // La lista de resoluciones del sistema puede ser muy larga; se
            // conserva NATIVA y las últimas ocho, que suelen ser las útiles.
            if (options.Count > 9) options.RemoveRange(9, options.Count - 9);
            return options;
        }

        public static string CurrentResolutionLabel()
        {
            EnsureLoaded();
            if (_width <= 0 || _height <= 0) return "NATIVA";

            foreach (ResolutionOption option in Resolutions())
            {
                if (option.Width == _width && option.Height == _height)
                    return option.Label;
            }
            return _width + "x" + _height;
        }

        public static void CycleResolution(int delta)
        {
            IList<ResolutionOption> options = Resolutions();
            if (options.Count <= 1) return;

            EnsureLoaded();
            int index = 0;
            for (int i = 0; i < options.Count; i++)
            {
                if (options[i].Width == _width && options[i].Height == _height)
                {
                    index = i;
                    break;
                }
            }

            index = (index + delta + options.Count) % options.Count;
            ResolutionOption selected = options[index];
            _width = selected.Width;
            _height = selected.Height;
            SaveDisplay();
            ApplyDisplay(true);
            Debug.Log("[Caos] Ajustes: resolución " + selected.Label + ".");
        }

        public static void CycleDisplayMode(int delta)
        {
            EnsureLoaded();
            int count = Enum.GetValues(typeof(DisplayMode)).Length;
            int index = ((int)_mode + delta + count) % count;
            SetDisplayMode((DisplayMode)index);
        }

        static void EnsureLoaded()
        {
            if (_loaded) return;
            _loaded = true;

            _mode = (DisplayMode)Mathf.Clamp(
                PlayerPrefs.GetInt(ModeKey, (int)DisplayMode.PantallaCompleta), 0, 2);
            _width = PlayerPrefs.GetInt(WidthKey, 0);
            _height = PlayerPrefs.GetInt(HeightKey, 0);
            _master = ReadFloat(MasterKey, 1f);
            _sfx = ReadFloat(SfxKey, 1f);
            _zoom = Mathf.Clamp(ReadFloat(ZoomKey, 2f), 0.5f, 4f);
        }

        static float ReadFloat(string key, float fallback)
        {
            float value = PlayerPrefs.GetFloat(key, fallback);
            return float.IsNaN(value) ? fallback : value;
        }

        static float Clamp01(float value)
        {
            return float.IsNaN(value) ? 0f : Mathf.Clamp01(value);
        }

        static void SaveDisplay()
        {
            PlayerPrefs.SetInt(ModeKey, (int)_mode);
            PlayerPrefs.SetInt(WidthKey, _width);
            PlayerPrefs.SetInt(HeightKey, _height);
            PlayerPrefs.Save();
        }

        static void ApplyAudio()
        {
            EnsureLoaded();
            AudioListener.volume = _master;
        }

        static void ApplyDisplay(bool force)
        {
            EnsureLoaded();
            if (Application.isEditor && !Application.isPlaying) return;
            if (!force && HasDisplayArguments()) return;

            FullScreenMode mode = UnityMode(_mode);
            Screen.fullScreenMode = mode;
            if (_width > 0 && _height > 0)
                Screen.SetResolution(_width, _height, mode);
            else
                Screen.fullScreen = _mode != DisplayMode.Ventana;
        }

        /// <summary>
        /// Las verificaciones automáticas lanzan el juego con -windowed y
        /// -screen-width/-screen-height; esos argumento ganan a la preferencia
        /// guardadas para no romper las pruebas ni el tamaño elegido al abrir.
        /// </summary>
        static bool HasDisplayArguments()
        {
            foreach (string argument in Environment.GetCommandLineArgs())
            {
                if (argument == null) continue;
                if (argument == "-windowed" || argument == "-fullscreen" ||
                    argument.StartsWith("-screen-width", StringComparison.OrdinalIgnoreCase) ||
                    argument.StartsWith("-screen-height", StringComparison.OrdinalIgnoreCase))
                    return true;
            }
            return false;
        }
    }
}
