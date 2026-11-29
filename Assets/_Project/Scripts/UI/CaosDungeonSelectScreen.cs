using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Dungeon;
using Caos.Net;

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

            if (move == -1 || move == 1) _focus = (_focus + move + DungeonVariants.Count) % DungeonVariants.Count;
            else if (move == -2) _focus = (_focus + 2) % DungeonVariants.Count;
            else if (move == 2) _focus = (_focus + 2) % DungeonVariants.Count;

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
            var full = new Rect(0f, 0f, CaosShellUI.ReferenceWidth,
                CaosShellUI.ReferenceHeight);

            CaosShellUI.ComputeScale(out _scale, out _offsetX, out _offsetY);
            if (_scale <= 0f) return;

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon), 0.76f);
                CaosShellUI.DrawRect(full, new Color(0.02f, 0.03f, 0.07f, 0.34f));

                CaosShellUI.DrawShadowLabel(new Rect(76f, 34f, 1200f, 112f),
                    "ELIGE TU MAZMORRA", styles.Title, new Color(0f, 0f, 0f, 0.78f));
                GUI.Label(new Rect(84f, 148f, 1400f, 46f),
                    "Cuatro rutas, cuatro grupos de enemigos. La semilla sigue siendo la de siempre.",
                    styles.Subtitle);

                Vector2 mouse = CaosShellUI.ToReference(
                    Event.current != null ? Event.current.mousePosition : Vector2.zero,
                    _scale, _offsetX, _offsetY);

                DrawCard(0, new Rect(80f, 236f, 830f, 320f), mouse, styles);
                DrawCard(1, new Rect(950f, 236f, 830f, 320f), mouse, styles);
                DrawCard(2, new Rect(80f, 588f, 830f, 320f), mouse, styles);
                DrawCard(3, new Rect(950f, 588f, 830f, 320f), mouse, styles);

                if (GUI.Button(new Rect(80f, 952f, 320f, 58f),
                        "VOLVER AL LOBBY", styles.Button)) Back();

                GUI.Label(new Rect(84f, 1014f, 1200f, 30f),
                    "Flechas/WASD + ENTER · Ratón: clic · Mando: cruceta + A · B: volver",
                    styles.Hint);
                GUI.Label(new Rect(28f, 1032f, 320f, 34f), "omar hpta", styles.Credit);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }
        }

        void DrawCard(int index, Rect rect, Vector2 mouse, CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;

            DungeonVariantProfile profile = DungeonVariants.Get(index);
            bool focused = _focus == index;

            GUI.Box(rect, GUIContent.none, styles.Card);
            if (focused) GUI.Box(rect, GUIContent.none, styles.Button);

            var art = new Rect(rect.x + 10f, rect.y + 10f, 176f, rect.height - 20f);
            CaosShellUI.DrawCover(art,
                CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon), 0.95f);
            CaosShellUI.DrawRect(new Rect(art.x, art.y, 6f, art.height), profile.Accent);

            float textX = rect.x + 210f;
            float textWidth = rect.width - 230f;
            GUI.Label(new Rect(textX, rect.y + 22f, textWidth, 30f),
                $"MAZMORRA {index + 1:00}", styles.Kicker);
            GUI.Label(new Rect(textX, rect.y + 56f, textWidth, 52f),
                profile.Name, styles.CardTitle);
            GUI.Label(new Rect(textX, rect.y + 116f, textWidth, 72f),
                profile.Subtitle, styles.CardBody);
            GUI.Label(new Rect(textX, rect.y + 194f, textWidth, 46f),
                "ENEMIGOS: " + profile.Enemies, styles.CardBody);
            GUI.Label(new Rect(textX, rect.y + 252f, textWidth, 44f),
                $"VIDA x{profile.HealthMultiplier:0.00} · DAÑO x{profile.DamageMultiplier:0.00} " +
                $"· RAYO {profile.CasterInterval:0.0}s", styles.CardBody);

            if (focused)
            {
                CaosShellUI.DrawOutline(rect, profile.Accent, 4f);
                CaosShellUI.DrawRect(new Rect(rect.x + 10f, rect.y + rect.height - 14f,
                    rect.width - 20f, 4f), profile.Accent);
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Choose(index);
        }
    }
}
