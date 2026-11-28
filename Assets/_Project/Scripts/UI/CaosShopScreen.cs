using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Módulo de tienda. Vive solo en la escena Shop, con su propio fondo y
    /// el personaje girando a la izquierda. Las monedas y las skins compradas
    /// viven en CaosProfile, así que cualquier compra se guarda al instante.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class CaosShopScreen : MonoBehaviour
    {
        CharacterCustomization _character;
        Transform _preview;

        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _character = CharacterCustomization.Instance != null
                ? CharacterCustomization.Instance
                : FindFirstObjectByType<CharacterCustomization>();

            var previewObject = GameObject.Find("PreviewCharacter");
            if (previewObject != null) _preview = previewObject.transform;

            Debug.Log($"[Caos] Modulo tienda abierto: monedas={CaosProfile.Coins}, " +
                $"skins={CaosSkinCatalog.Skins.Length}");
        }

        void Update()
        {
            if (CaosSceneLoader.IsLoading) return;

            if (_preview != null)
                _preview.Rotate(0f, 18f * Time.unscaledDeltaTime, 0f, Space.World);

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;
            bool back = (keyboard != null && keyboard.escapeKey.wasPressedThisFrame) ||
                (gamepad != null && gamepad.buttonEast.wasPressedThisFrame);
            if (back) Back();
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
            var full = new Rect(0f, 0f, CaosShellUI.ReferenceWidth,
                CaosShellUI.ReferenceHeight);

            CaosShellUI.ComputeScale(out _scale, out _offsetX, out _offsetY);
            if (_scale <= 0f) return;

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Customization), 0.72f);
                CaosShellUI.DrawRect(full, new Color(0.02f, 0.03f, 0.07f, 0.26f));

                CaosShellUI.DrawShadowLabel(new Rect(76f, 40f, 1100f, 110f),
                    "TIENDA", styles.Title, new Color(0f, 0f, 0f, 0.78f));
                GUI.Label(new Rect(84f, 148f, 1000f, 44f),
                    "Cambia el look de tu campeón con las monedas que consigas",
                    styles.Subtitle);

                Color before = GUI.color;
                GUI.color = CaosShellUI.Gold;
                GUI.Label(new Rect(84f, 198f, 860f, 48f),
                    $"MONEDAS: {CaosProfile.Coins}", styles.Subtitle);
                GUI.color = before;

                var panel = new Rect(1000f, 140f, 840f, 800f);
                GUI.Box(panel, GUIContent.none, styles.Panel);

                OutfitUI.DrawShopStandalone(
                    new Rect(panel.x + 26f, panel.y + 24f,
                        panel.width - 52f, panel.height - 48f),
                    _character);

                if (GUI.Button(new Rect(80f, 936f, 320f, 58f),
                        "VOLVER AL LOBBY", styles.Button)) Back();

                GUI.Label(new Rect(84f, 1000f, 860f, 30f),
                    "ESC o B · vuelve al lobby", styles.Hint);
                GUI.Label(new Rect(28f, 1032f, 320f, 34f), "omar hpta", styles.Credit);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }
        }
    }
}
