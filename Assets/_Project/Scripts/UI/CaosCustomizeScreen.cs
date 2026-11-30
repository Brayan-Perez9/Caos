using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Módulo de personalización. Vive solo en la escena Customize, con su
    /// propio fondo, su cámara y el personaje real bajo control del jugador.
    /// No comparte pantalla con el lobby ni con la carga.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class CaosCustomizeScreen : MonoBehaviour
    {
        CharacterCustomization _character;
        Transform _preview;
        readonly CaosPreviewControl _previewControl = new CaosPreviewControl();

        int _tab;

        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        GUIStyle _miniValue;

        void Start()
        {
            _character = CharacterCustomization.Instance != null
                ? CharacterCustomization.Instance
                : FindFirstObjectByType<CharacterCustomization>();

            var previewObject = GameObject.Find("PreviewCharacter");
            if (previewObject != null) _preview = previewObject.transform;

            var pedestalObject = GameObject.Find("Pedestal");
            Transform pedestal = pedestalObject != null ? pedestalObject.transform : null;

            if (_preview != null)
            {
                // El personaje queda centrado en el marco izquierdo; desde ahí
                // el jugador lo mueve y lo gira libremente.
                _preview.position = new Vector3(0.45f, _preview.position.y,
                    _preview.position.z);
                if (pedestal != null)
                    pedestal.position = new Vector3(0.45f, pedestal.position.y,
                        pedestal.position.z);
            }

            _previewControl.Area = new Rect(60f, 214f, 1060f, 700f);
            _previewControl.Configure(_preview, null, false);

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        void Update()
        {
            if (CaosSceneLoader.IsLoading) return;

            ResolveCharacter();
            _previewControl.Tick(Time.unscaledDeltaTime);

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
            if (back) Back();
        }

        void ResolveCharacter()
        {
            if (_character != null) return;
            _character = CharacterCustomization.Instance != null
                ? CharacterCustomization.Instance
                : FindFirstObjectByType<CharacterCustomization>();
        }

        void Back()
        {
            if (CaosSceneLoader.IsLoading) return;
            _character?.Save();

            CaosSceneLoader.Begin(CaosShell.LobbyScene, "ARENA CAOS",
                "Volviendo al lobby...", "Preparando el caos...",
                CaosFrontendArt.Get(CaosFrontendArt.Slot.Startup));
        }

        void OnGUI()
        {
            if (CaosSceneLoader.IsLoading) return;

            var styles = CaosShellUI.GetStyles();
            EnsureStyles(styles);

            var full = new Rect(0f, 0f, CaosShellUI.ReferenceWidth,
                CaosShellUI.ReferenceHeight);

            CaosShellUI.ComputeScale(out _scale, out _offsetX, out _offsetY);
            if (_scale <= 0f) return;

            _previewControl.Scale = _scale;
            _previewControl.OffsetX = _offsetX;
            _previewControl.OffsetY = _offsetY;

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Customization), 0.52f);
                CaosShellUI.DrawRect(full, new Color(0.01f, 0.02f, 0.05f, 0.22f));
                CaosShellUI.DrawRect(new Rect(0f, 0f, full.width, 200f),
                    new Color(0.01f, 0.02f, 0.05f, 0.38f));

                DrawHeader(styles);
                DrawPreviewFrame(styles);
                DrawEditor(styles);
                DrawFooter(styles);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }
        }

        void DrawHeader(CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawShadowLabel(new Rect(70f, 18f, 1100f, 112f),
                "PERSONALIZAR", styles.Title, new Color(0f, 0f, 0f, 0.80f));
            GUI.Label(new Rect(78f, 128f, 1100f, 44f),
                "COLOR, ROPA Y SKINS DE TU CAMPEÓN", styles.Subtitle);
            CaosShellUI.DrawRect(new Rect(80f, 176f, 430f, 4f), CaosShellUI.Cyan);
            GUI.Label(new Rect(80f, 184f, 1100f, 28f),
                "Los cambios se guardan al volver al lobby.", styles.Hint);

            var profile = new Rect(1400f, 32f, 450f, 120f);
            DrawPanel(profile, CaosShellUI.Cyan, styles.Panel);
            GUI.Label(new Rect(profile.x + 22f, profile.y + 14f, 300f, 22f),
                "TU PERFIL", styles.Kicker);
            DrawMiniStat(profile.x + 22f, profile.y + 46f, "MONEDAS",
                CaosProfile.Coins.ToString(), CaosShellUI.Gold, styles);
            DrawMiniStat(profile.x + 22f, profile.y + 76f, "SKINS",
                CaosProfile.OwnedCount.ToString(), CaosShellUI.Cyan, styles);
        }

        void DrawPreviewFrame(CaosShellUI.Styles styles)
        {
            var frame = new Rect(60f, 214f, 1060f, 700f);
            DrawCorners(frame, CaosShellUI.Cyan, 46f, 4f);

            GUI.Label(new Rect(frame.x + 24f, frame.y + 16f, 500f, 24f),
                "VISTA EN TIEMPO REAL", styles.Kicker);
            GUI.Label(new Rect(frame.x + 24f, frame.yMax - 70f, 800f, 24f),
                "Arrastra para girar · clic derecho para mover", styles.Hint);
            GUI.Label(new Rect(frame.x + 24f, frame.yMax - 42f, 800f, 24f),
                "Q/E y sticks: girar y mover · R: centrar", styles.Hint);

            string name = _character != null ? _character.PlayerName : "Jugador";
            if (string.IsNullOrWhiteSpace(name)) name = "Jugador";
            GUI.Label(new Rect(frame.x + 24f, frame.y + 46f, 600f, 40f),
                name, styles.Subtitle);
        }

        void DrawEditor(CaosShellUI.Styles styles)
        {
            var panel = new Rect(1160f, 214f, 700f, 700f);
            DrawPanel(panel, CaosShellUI.Gold, styles.Panel);

            GUI.Label(new Rect(panel.x + 28f, panel.y + 22f,
                    panel.width - 56f, 26f),
                "TU CAMPEÓN", styles.Kicker);

            GUI.Label(new Rect(panel.x + 28f, panel.y + 56f, 200f, 28f),
                "NOMBRE", styles.Section);

            if (_character != null)
            {
                string current = GUI.TextField(
                    new Rect(panel.x + 28f, panel.y + 88f, panel.width - 56f, 48f),
                    _character.PlayerName, 16, styles.Field);
                if (current != _character.PlayerName) _character.SetName(current);
            }

            _tab = OutfitUI.Draw(
                new Rect(panel.x + 24f, panel.y + 152f,
                    panel.width - 48f, panel.height - 236f),
                _character, _tab);

            GUI.Label(new Rect(panel.x + 28f, panel.yMax - 66f,
                    panel.width - 56f, 48f),
                "Completa la mazmorra para ganar monedas y desbloquear skins.",
                styles.Hint);
        }

        void DrawFooter(CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawRect(new Rect(60f, 912f, 1800f, 3f), CaosShellUI.Gold);
            var bar = new Rect(60f, 918f, 1800f, 112f);
            DrawPanel(bar, CaosShellUI.Cyan, styles.Panel);

            if (GUI.Button(new Rect(82f, 942f, 320f, 64f),
                    "VOLVER AL LOBBY", styles.Button))
                Back();

            GUI.Label(new Rect(430f, 944f, 900f, 24f),
                "ESC / B: volver · Ratón: arrastra al campeón y elige pieza",
                styles.Kicker);
            GUI.Label(new Rect(430f, 974f, 900f, 24f),
                "Los cambios se aplican al instante en el campeón.", styles.Hint);
        }

        void DrawMiniStat(float x, float y, string label, string value,
            Color accent, CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawRect(new Rect(x, y + 7f, 8f, 8f), accent);
            GUI.Label(new Rect(x + 16f, y, 96f, 20f), label, styles.Kicker);
            GUI.Label(new Rect(x + 112f, y, 260f, 20f), value, _miniValue);
        }

        void DrawPanel(Rect rect, Color outline, GUIStyle style)
        {
            CaosShellUI.DrawRect(new Rect(rect.x + 8f, rect.y + 10f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.38f));
            GUI.Box(rect, GUIContent.none, style);
            CaosShellUI.DrawOutline(rect, outline, 2f);
        }

        void DrawCorners(Rect rect, Color color, float length, float thickness)
        {
            CaosShellUI.DrawRect(new Rect(rect.x, rect.y, length, thickness), color);
            CaosShellUI.DrawRect(new Rect(rect.x, rect.y, thickness, length), color);
            CaosShellUI.DrawRect(new Rect(rect.xMax - length, rect.y, length, thickness), color);
            CaosShellUI.DrawRect(new Rect(rect.xMax - thickness, rect.y, thickness, length), color);
            CaosShellUI.DrawRect(new Rect(rect.x, rect.yMax - thickness, length, thickness), color);
            CaosShellUI.DrawRect(new Rect(rect.x, rect.yMax - length, thickness, length), color);
            CaosShellUI.DrawRect(new Rect(rect.xMax - length, rect.yMax - thickness, length, thickness), color);
            CaosShellUI.DrawRect(new Rect(rect.xMax - thickness, rect.yMax - length, thickness, length), color);
        }

        void EnsureStyles(CaosShellUI.Styles styles)
        {
            if (_miniValue != null) return;
            _miniValue = new GUIStyle(styles.Section) { fontSize = 20 };
            _miniValue.normal = new GUIStyleState { textColor = Color.white };
        }
    }
}
