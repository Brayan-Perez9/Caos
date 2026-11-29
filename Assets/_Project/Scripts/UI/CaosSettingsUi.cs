using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Settings;

namespace Caos.UI
{
    /// <summary>
    /// Panel de ajustes compartido por la pantalla inicial, el lobby y la
    /// pausa. Es IMGUI como el resto del proyecto: no añade escenas ni
    /// componentes nuevos a los builders.
    /// </summary>
    public static class CaosSettingsUi
    {
        const int RowCount = 8;

        static readonly Color Gold = new Color32(255, 211, 96, 255);
        static readonly Color Cyan = new Color32(62, 220, 237, 255);
        static readonly Color Ink = new Color(0.03f, 0.07f, 0.13f, 0.96f);

        static bool _open;
        static int _selection;
        static float _uiScale = -1f;

        static GUIStyle _titleStyle;
        static GUIStyle _hintStyle;
        static GUIStyle _labelStyle;
        static GUIStyle _valueStyle;
        static GUIStyle _buttonStyle;
        static GUIStyle _panelStyle;

        static Texture2D _panelTexture;
        static Texture2D _buttonTexture;
        static Texture2D _buttonHoverTexture;

        public static bool IsOpen => _open;

        public static void Open()
        {
            if (_open) return;
            _open = true;
            _selection = 0;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log("[Caos] Ajustes: panel abierto.");
        }

        public static void Close()
        {
            if (!_open) return;
            _open = false;
            Debug.Log("[Caos] Ajustes: panel cerrado.");
        }

        public static void Toggle()
        {
            if (_open) Close();
            else Open();
        }

        /// <summary>Lo llama el MonoBehaviour activo antes de leer su propia entrada.</summary>
        public static void Update()
        {
            if (!_open) return;

            var keyboard = Keyboard.current;
            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame ||
                    keyboard.backspaceKey.wasPressedThisFrame)
                {
                    Close();
                    return;
                }

                if (keyboard.upArrowKey.wasPressedThisFrame ||
                    keyboard.wKey.wasPressedThisFrame) Move(-1);
                if (keyboard.downArrowKey.wasPressedThisFrame ||
                    keyboard.sKey.wasPressedThisFrame) Move(1);
                if (keyboard.leftArrowKey.wasPressedThisFrame ||
                    keyboard.aKey.wasPressedThisFrame) Adjust(-1);
                if (keyboard.rightArrowKey.wasPressedThisFrame ||
                    keyboard.dKey.wasPressedThisFrame) Adjust(1);
                if (keyboard.enterKey.wasPressedThisFrame ||
                    keyboard.spaceKey.wasPressedThisFrame) Activate();
            }

            var gamepad = Gamepad.current;
            if (gamepad == null) return;

            if (gamepad.buttonEast.wasPressedThisFrame)
            {
                Close();
                return;
            }
            if (gamepad.dpad.up.wasPressedThisFrame ||
                gamepad.leftStick.up.wasPressedThisFrame) Move(-1);
            if (gamepad.dpad.down.wasPressedThisFrame ||
                gamepad.leftStick.down.wasPressedThisFrame) Move(1);
            if (gamepad.dpad.left.wasPressedThisFrame ||
                gamepad.leftStick.left.wasPressedThisFrame) Adjust(-1);
            if (gamepad.dpad.right.wasPressedThisFrame ||
                gamepad.leftStick.right.wasPressedThisFrame) Adjust(1);
            if (gamepad.buttonSouth.wasPressedThisFrame) Activate();
        }

        public static void Draw()
        {
            if (!_open) return;

            float scale = UiScale();
            EnsureStyles(scale);

            CaosShellUI.DrawRect(new Rect(0f, 0f, Screen.width, Screen.height),
                new Color(0f, 0f, 0f, 0.74f));

            float width = Mathf.Min(660f * scale, Screen.width - 36f);
            float height = Mathf.Min(650f * scale, Screen.height - 36f);
            var panel = new Rect((Screen.width - width) * 0.5f,
                (Screen.height - height) * 0.5f, width, height);

            GUI.Box(new Rect(panel.x + 3f, panel.y + 5f, panel.width, panel.height),
                GUIContent.none, _panelStyle);
            GUI.Box(panel, GUIContent.none, _panelStyle);
            CaosShellUI.DrawOutline(panel, Cyan, Mathf.Max(2f, 3f * scale));

            float x = panel.x + 30f * scale;
            float w = panel.width - 60f * scale;
            float y = panel.y + 22f * scale;

            GUI.Label(new Rect(x, y, w, 54f * scale), "CONFIGURACIÓN", _titleStyle);
            y += 60f * scale;
            GUI.Label(new Rect(x, y, w, 34f * scale),
                "Flechas/WASD: elegir y ajustar · ENTER: aplicar · ESC: cerrar",
                _hintStyle);
            y += 46f * scale;

            float rowHeight = 52f * scale;
            float gap = 10f * scale;

            DrawCycleRow(0, "MODO DE VENTANA", ModeLabel(), x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawCycleRow(1, "RESOLUCIÓN", CaosSettings.CurrentResolutionLabel(),
                x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawSliderRow(2, "VOLUMEN GENERAL", CaosSettings.MasterVolume,
                Percent(CaosSettings.MasterVolume), x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawSliderRow(3, "EFECTOS", CaosSettings.SfxVolume,
                Percent(CaosSettings.SfxVolume), x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawSliderRow(4, "ZOOM DE CÁMARA",
                Mathf.InverseLerp(0.5f, 4f, CaosSettings.ZoomSpeed),
                "x" + CaosSettings.ZoomSpeed.ToString("0.00"),
                x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawToggleRow(5, "MENOS MOVIMIENTO", CaosSettings.ReduceMotion,
                x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawToggleRow(6, "DESTELLOS REDUCIDOS", CaosSettings.ReduceFlashing,
                x, y, w, rowHeight, scale);
            y += rowHeight + gap;
            DrawCycleRow(7, "VOLVER AL JUEGO", "", x, y, w, rowHeight, scale);
        }

        static void DrawCycleRow(int index, string label, string value,
            float x, float y, float w, float h, float scale)
        {
            var row = new Rect(x, y, w, h);
            string text = string.IsNullOrEmpty(value) ? label : label + ":  " + value;
            if (GUI.Button(row, text, _buttonStyle))
            {
                _selection = index;
                Activate(index);
            }
            DrawSelection(row, index, scale);
        }

        static void DrawToggleRow(int index, string label, bool value,
            float x, float y, float w, float h, float scale)
        {
            var row = new Rect(x, y, w, h);
            if (GUI.Button(row, label + (value ? "   ✓" : "   —"), _buttonStyle))
            {
                _selection = index;
                Adjust(index, 1);
            }
            DrawSelection(row, index, scale);
        }

        static void DrawSliderRow(int index, string label, float value, string text,
            float x, float y, float w, float h, float scale)
        {
            var row = new Rect(x, y, w, h);
            CaosShellUI.DrawRect(row, new Color(0.05f, 0.12f, 0.20f, 0.92f));

            float labelWidth = 190f * scale;
            GUI.Label(new Rect(row.x + 12f * scale, row.y, labelWidth, row.height),
                label, _labelStyle);

            float buttonSize = 38f * scale;
            var minus = new Rect(row.x + labelWidth + 8f * scale,
                row.y + (row.height - buttonSize) * 0.5f, buttonSize, buttonSize);
            var plus = new Rect(row.xMax - buttonSize - 12f * scale,
                minus.y, buttonSize, buttonSize);
            var bar = new Rect(minus.xMax + 12f * scale,
                row.y + row.height * 0.62f,
                Mathf.Max(20f * scale, plus.xMin - minus.xMax - 24f * scale),
                8f * scale);

            if (GUI.Button(minus, "−", _buttonStyle))
            {
                _selection = index;
                Adjust(index, -1);
            }
            if (GUI.Button(plus, "+", _buttonStyle))
            {
                _selection = index;
                Adjust(index, 1);
            }

            CaosShellUI.DrawRect(bar, new Color(1f, 1f, 1f, 0.16f));
            CaosShellUI.DrawRect(new Rect(bar.x, bar.y,
                bar.width * Mathf.Clamp01(value), bar.height), Cyan);
            GUI.Label(new Rect(bar.x, row.y, bar.width, row.height * 0.55f),
                text, _valueStyle);

            Event current = Event.current;
            if (current != null &&
                (current.type == EventType.MouseDown || current.type == EventType.MouseDrag) &&
                current.button == 0 && bar.Contains(current.mousePosition))
            {
                _selection = index;
                float amount = Mathf.InverseLerp(bar.x, bar.xMax, current.mousePosition.x);
                SetSlider(index, amount);
                current.Use();
            }

            DrawSelection(row, index, scale);
        }

        static void DrawSelection(Rect row, int index, float scale)
        {
            if (_selection != index) return;
            CaosShellUI.DrawOutline(row, Gold, Mathf.Max(2f, 3f * scale));
        }

        static void Move(int delta)
        {
            _selection = (_selection + delta + RowCount) % RowCount;
        }

        static void Activate(int index)
        {
            if (index == 7)
            {
                Close();
                return;
            }
            Adjust(index, 1);
        }

        static void Activate()
        {
            Activate(_selection);
        }

        static void Adjust(int delta)
        {
            Adjust(_selection, delta);
        }

        static void Adjust(int index, int delta)
        {
            switch (index)
            {
                case 0:
                    CaosSettings.CycleDisplayMode(delta);
                    break;
                case 1:
                    CaosSettings.CycleResolution(delta);
                    break;
                case 2:
                    SetSlider(2, CaosSettings.MasterVolume + delta * 0.1f);
                    break;
                case 3:
                    SetSlider(3, CaosSettings.SfxVolume + delta * 0.1f);
                    break;
                case 4:
                    float zoom = Mathf.InverseLerp(0.5f, 4f, CaosSettings.ZoomSpeed);
                    SetSlider(4, zoom + delta * 0.08f);
                    break;
                case 5:
                    CaosSettings.ReduceMotion = !CaosSettings.ReduceMotion;
                    break;
                case 6:
                    CaosSettings.ReduceFlashing = !CaosSettings.ReduceFlashing;
                    break;
            }
        }

        static void SetSlider(int index, float amount)
        {
            switch (index)
            {
                case 2:
                    CaosSettings.SetMasterVolume(amount);
                    break;
                case 3:
                    CaosSettings.SetSfxVolume(amount);
                    break;
                case 4:
                    CaosSettings.SetZoomSpeed(Mathf.Lerp(0.5f, 4f, Mathf.Clamp01(amount)));
                    break;
            }
        }

        static string ModeLabel()
        {
            switch (CaosSettings.Mode)
            {
                case CaosSettings.DisplayMode.Maximizada: return "MAXIMIZADA";
                case CaosSettings.DisplayMode.Ventana: return "VENTANA";
                default: return "PANTALLA COMPLETA";
            }
        }

        static string Percent(float value)
        {
            return Mathf.RoundToInt(Mathf.Clamp01(value) * 100f) + "%";
        }

        static float UiScale()
        {
            return Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 0.7f, 1.5f);
        }

        static void EnsureStyles(float scale)
        {
            if (_titleStyle != null && Mathf.Abs(_uiScale - scale) < 0.001f) return;
            _uiScale = scale;
            EnsureTextures();

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(22, Mathf.RoundToInt(36f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _titleStyle.normal.textColor = Gold;

            _hintStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(16f * scale)),
                alignment = TextAnchor.MiddleLeft,
                wordWrap = true
            };
            _hintStyle.normal.textColor = new Color(0.82f, 0.89f, 1f, 0.9f);

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(16f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft
            };
            _labelStyle.normal.textColor = Color.white;

            _valueStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = Mathf.Max(11, Mathf.RoundToInt(15f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.LowerCenter
            };
            _valueStyle.normal.textColor = Gold;

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = Mathf.Max(12, Mathf.RoundToInt(17f * scale)),
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 18, 18),
                normal = new GUIStyleState
                {
                    background = _buttonTexture,
                    textColor = new Color(0.96f, 0.98f, 1f, 1f)
                },
                hover = new GUIStyleState
                {
                    background = _buttonHoverTexture,
                    textColor = Color.white
                },
                active = new GUIStyleState
                {
                    background = _buttonHoverTexture,
                    textColor = Gold
                },
                focused = new GUIStyleState { textColor = Gold }
            };
        }

        static void EnsureTextures()
        {
            if (_panelTexture != null) return;

            _panelTexture = CaosFrontendArt.RoundedTexture(
                new Color32(8, 20, 34, 246), 22f);
            _buttonTexture = CaosFrontendArt.RoundedTexture(
                new Color32(32, 74, 104, 248), 18f);
            _buttonHoverTexture = CaosFrontendArt.RoundedTexture(
                new Color32(46, 116, 146, 255), 18f);

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(22, 22, 22, 22),
                normal = new GUIStyleState { background = _panelTexture }
            };
        }
    }
}
