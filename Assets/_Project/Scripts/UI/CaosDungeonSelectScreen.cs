using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Dungeon;
using Caos.Net;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Selector previo de mazmorra. Vive en su propia escena para que entrar en
    /// "Mazmorra" desde el lobby siempre pase por aquí. La elección se guarda
    /// en CaosSession y se empaqueta en la semilla al iniciar la partida.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class CaosDungeonSelectScreen : MonoBehaviour
    {
        int _focus;
        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        GUIStyle _cardTitle;
        GUIStyle _cta;
        GUIStyle _miniValue;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Debug.Log($"[Caos] Selector de mazmorras abierto: {DungeonVariants.Count} opciones");
        }

        void Update()
        {
            if (CaosSceneLoader.IsLoading) return;

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;

            int move = 0;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame) move = -1;
                if (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame) move = 1;
                if (keyboard.upArrowKey.wasPressedThisFrame || keyboard.wKey.wasPressedThisFrame) move = -2;
                if (keyboard.downArrowKey.wasPressedThisFrame || keyboard.sKey.wasPressedThisFrame) move = 2;
            }
            if (gamepad != null)
            {
                if (gamepad.dpad.left.wasPressedThisFrame) move = -1;
                if (gamepad.dpad.right.wasPressedThisFrame) move = 1;
                if (gamepad.dpad.up.wasPressedThisFrame) move = -2;
                if (gamepad.dpad.down.wasPressedThisFrame) move = 2;
            }

            int count = DungeonVariants.Count;
            if (move == -1) _focus = (_focus + count - 1) % count;
            else if (move == 1) _focus = (_focus + 1) % count;
            else if (move == -2) _focus = (_focus + count - 2) % count;
            else if (move == 2) _focus = (_focus + 2) % count;

            bool confirm = (keyboard != null &&
                            (keyboard.enterKey.wasPressedThisFrame ||
                             keyboard.spaceKey.wasPressedThisFrame)) ||
                           (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);
            bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                        (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);

            if (confirm) Choose(_focus);
            else if (back) Back();
        }

        void Choose(int index)
        {
            if (CaosSceneLoader.IsLoading) return;
            if (index < 0 || index >= DungeonVariants.Count) index = DungeonVariants.Classic;

            DungeonVariantProfile profile = DungeonVariants.Get(index);
            CaosSession.ResetForMenu();
            CaosSession.LocalName = PlayerPrefs.GetString("Caos.PlayerName", "Jugador");
            CaosSession.DungeonVariant = index;
            Debug.Log($"[Caos] Mazmorra seleccionada: {profile.Name} · " +
                $"enemigos={profile.Enemies}");
            CaosSceneLoader.Begin("Dungeon", $"Preparando {profile.Name}...",
                profile.Enemies, "Generando el caos...",
                CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon));
        }

        void Back()
        {
            if (CaosSceneLoader.IsLoading) return;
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

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon), 0.62f);
                CaosShellUI.DrawRect(full, new Color(0.01f, 0.02f, 0.05f, 0.58f));
                CaosShellUI.DrawRect(new Rect(0f, 0f, full.width, 200f),
                    new Color(0.01f, 0.02f, 0.05f, 0.38f));

                Vector2 mouse = CaosShellUI.ToReference(
                    Event.current != null ? Event.current.mousePosition : Vector2.zero,
                    _scale, _offsetX, _offsetY);

                DrawHeader(styles);
                DrawCard(0, new Rect(80f, 236f, 830f, 320f), mouse, styles);
                DrawCard(1, new Rect(950f, 236f, 830f, 320f), mouse, styles);
                DrawCard(2, new Rect(80f, 588f, 830f, 320f), mouse, styles);
                DrawCard(3, new Rect(950f, 588f, 830f, 320f), mouse, styles);
                DrawFooter(styles);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }
        }

        void DrawHeader(CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawShadowLabel(new Rect(70f, 18f, 1200f, 112f),
                "ELIGE TU MAZMORRA", styles.Title, new Color(0f, 0f, 0f, 0.80f));
            GUI.Label(new Rect(78f, 128f, 1200f, 44f),
                "CUATRO RUTAS, CUATRO FORMAS DE CAOS", styles.Subtitle);
            CaosShellUI.DrawRect(new Rect(80f, 176f, 430f, 4f), CaosShellUI.Violet);
            GUI.Label(new Rect(80f, 184f, 1200f, 28f),
                "La semilla y el multijugador no cambian: solo el reparto de enemigos.",
                styles.Hint);

            var profile = new Rect(1400f, 32f, 450f, 120f);
            DrawPanel(profile, CaosShellUI.Cyan, styles.Panel);
            GUI.Label(new Rect(profile.x + 22f, profile.y + 14f, 300f, 22f),
                "TU PERFIL", styles.Kicker);
            DrawMiniStat(profile.x + 22f, profile.y + 46f, "MONEDAS",
                CaosProfile.Coins.ToString(), CaosShellUI.Gold, styles);
            DrawMiniStat(profile.x + 22f, profile.y + 76f, "SKINS",
                CaosProfile.OwnedCount.ToString(), CaosShellUI.Cyan, styles);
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
                "Flechas/WASD + ENTER · Ratón: clic · Mando: cruceta + A",
                styles.Kicker);
            GUI.Label(new Rect(430f, 974f, 900f, 24f),
                "B / ESC: volver al lobby", styles.Hint);
        }

        void DrawCard(int index, Rect rect, Vector2 mouse, CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;

            DungeonVariantProfile profile = DungeonVariants.Get(index);
            bool focused = _focus == index;

            CaosShellUI.DrawRect(new Rect(rect.x + 6f, rect.y + 8f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.42f));
            GUI.Box(rect, GUIContent.none, styles.Card);

            var art = new Rect(rect.x + 12f, rect.y + 12f, 210f, rect.height - 24f);
            CaosShellUI.DrawCover(art,
                CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon), 0.95f);
            CaosShellUI.DrawRect(new Rect(art.x, art.y, 6f, art.height), profile.Accent);

            float textX = rect.x + 244f;
            float textWidth = rect.width - 268f;
            GUI.Label(new Rect(textX, rect.y + 22f, textWidth, 30f),
                $"MAZMORRA {index + 1:00}", styles.Kicker);
            GUI.Label(new Rect(textX, rect.y + 52f, textWidth, 56f),
                profile.Name, _cardTitle);
            GUI.Label(new Rect(textX, rect.y + 112f, textWidth, 72f),
                profile.Subtitle, styles.CardBody);
            GUI.Label(new Rect(textX, rect.y + 190f, textWidth, 26f),
                "ENEMIGOS: " + profile.Enemies, styles.CardBody);
            GUI.Label(new Rect(textX, rect.y + 220f, textWidth, 26f),
                $"VIDA x{profile.HealthMultiplier:0.00} · DAÑO x{profile.DamageMultiplier:0.00}",
                styles.CardBody);
            GUI.Label(new Rect(textX, rect.y + 250f, textWidth, 26f),
                $"RAYO DEL GUARDIÁN: {profile.CasterInterval:0.0}s", styles.CardBody);
            GUI.Label(new Rect(rect.xMax - 210f, rect.yMax - 42f, 190f, 26f),
                "ENTRAR →", _cta);

            if (focused)
            {
                CaosShellUI.DrawOutline(rect, profile.Accent, 4f);
                CaosShellUI.DrawRect(new Rect(rect.x + 10f, rect.y + rect.height - 14f,
                    rect.width - 20f, 4f), profile.Accent);
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Choose(index);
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

        void EnsureStyles(CaosShellUI.Styles styles)
        {
            if (_cardTitle != null) return;

            _cardTitle = new GUIStyle(styles.CardTitle) { fontSize = 34 };
            _cta = new GUIStyle(styles.Kicker)
            {
                alignment = TextAnchor.MiddleRight
            };
            _miniValue = new GUIStyle(styles.Section) { fontSize = 20 };
            _miniValue.normal = new GUIStyleState { textColor = Color.white };
        }
    }
}
