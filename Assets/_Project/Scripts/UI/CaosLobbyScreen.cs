using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Dungeon;
using Caos.Maps;
using Caos.Net;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Lobby principal. Módulo independiente en la escena FrontendLobby.
    /// El personaje se renderiza a una textura y se dibuja desde OnGUI antes
    /// que las tarjetas: por eso comparte el mismo orden de dibujo que los
    /// demás elementos y no queda "de fondo" detrás de la interfaz.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    public class CaosLobbyScreen : MonoBehaviour
    {
        const int OptionDungeon = 0;
        const int OptionArena = 1;
        const int OptionCustomize = 2;
        const int OptionShop = 3;
        const int OptionMultiplayer = 4;
        const int OptionSettings = 5;
        const int OptionCount = 6;

        int _focus;
        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        Transform _preview;
        CharacterCustomization _previewCustomization;
        Camera _portraitCamera;
        RenderTexture _portrait;
        readonly CaosPreviewControl _previewControl = new CaosPreviewControl();

        GUIStyle _playerNameStyle;
        GUIStyle _statValueStyle;
        GUIStyle _modeTitleStyle;
        GUIStyle _rightKicker;
        GUIStyle _centerBold;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            var previewObject = GameObject.Find("PreviewCharacter");
            if (previewObject != null)
            {
                _preview = previewObject.transform;
                _previewCustomization = previewObject.GetComponent<CharacterCustomization>();
            }
            ApplyPreviewWeapon();

            var cameraObject = GameObject.Find("PortraitCamera");
            _portraitCamera = cameraObject != null
                ? cameraObject.GetComponent<Camera>()
                : Camera.main;

            if (_portraitCamera != null)
            {
                _portrait = new RenderTexture(720, 1080, 24, RenderTextureFormat.ARGB32)
                {
                    name = "CaosLobbyPortrait",
                    filterMode = FilterMode.Bilinear,
                    wrapMode = TextureWrapMode.Clamp,
                    useMipMap = false,
                    autoGenerateMips = false
                };
                _portrait.Create();
                _portraitCamera.targetTexture = _portrait;
                _portraitCamera.allowHDR = false;
            }

            // Retrato de cara: la cámara sigue la cabeza y el jugador decide
            // la pose con el ratón o el mando.
            _previewControl.Area = new Rect(84f, 264f, 300f, 442f);
            _previewControl.Configure(_preview, _portraitCamera, true);
        }

        void OnDestroy()
        {
            if (_portraitCamera != null) _portraitCamera.targetTexture = null;
            if (_portrait != null)
            {
                _portrait.Release();
                Destroy(_portrait);
                _portrait = null;
            }
        }

        void Update()
        {
            if (CaosSceneLoader.IsLoading) return;

            bool settingsWasOpen = CaosSettingsUi.IsOpen;
            CaosSettingsUi.Update();
            if (settingsWasOpen || CaosSettingsUi.IsOpen) return;

            _previewControl.Tick(Time.unscaledDeltaTime);

            var keyboard = Keyboard.current;
            var gamepad = Gamepad.current;

            int move = 0;
            if (keyboard != null)
            {
                if (keyboard.leftArrowKey.wasPressedThisFrame ||
                    keyboard.aKey.wasPressedThisFrame ||
                    keyboard.upArrowKey.wasPressedThisFrame ||
                    keyboard.wKey.wasPressedThisFrame) move--;
                if (keyboard.rightArrowKey.wasPressedThisFrame ||
                    keyboard.dKey.wasPressedThisFrame ||
                    keyboard.downArrowKey.wasPressedThisFrame ||
                    keyboard.sKey.wasPressedThisFrame) move++;
            }

            if (gamepad != null)
            {
                if (gamepad.dpad.left.wasPressedThisFrame ||
                    gamepad.dpad.up.wasPressedThisFrame) move--;
                if (gamepad.dpad.right.wasPressedThisFrame ||
                    gamepad.dpad.down.wasPressedThisFrame) move++;
            }

            if (move != 0) _focus = (_focus + move + OptionCount) % OptionCount;

            bool confirm = (keyboard != null &&
                (keyboard.enterKey.wasPressedThisFrame ||
                 keyboard.spaceKey.wasPressedThisFrame)) ||
                (gamepad != null && gamepad.buttonSouth.wasPressedThisFrame);

            if (confirm) Activate(_focus);

            if (keyboard != null)
            {
                if (keyboard.escapeKey.wasPressedThisFrame ||
                    keyboard.pKey.wasPressedThisFrame)
                    Activate(OptionSettings);
                if (keyboard.tKey.wasPressedThisFrame)
                    Activate(OptionShop);
                if (keyboard.zKey.wasPressedThisFrame)
                    SelectWeapon(ArenaWeaponKind.Espada);
                if (keyboard.xKey.wasPressedThisFrame)
                    SelectWeapon(ArenaWeaponKind.Pistola);
            }

            if (gamepad != null)
            {
                if (gamepad.buttonEast.wasPressedThisFrame)
                    Activate(OptionSettings);
                if (gamepad.buttonNorth.wasPressedThisFrame)
                    Activate(OptionShop);
                if (gamepad.leftShoulder.wasPressedThisFrame)
                    SelectWeapon(ArenaWeaponKind.Espada);
                if (gamepad.rightShoulder.wasPressedThisFrame)
                    SelectWeapon(ArenaWeaponKind.Pistola);
            }
        }

        void SelectWeapon(ArenaWeaponKind kind)
        {
            if (CaosLoadout.StartingWeapon == kind) return;
            CaosLoadout.StartingWeapon = kind;
            ApplyPreviewWeapon();
        }

        void ApplyPreviewWeapon()
        {
            if (_previewCustomization == null) return;
            _previewCustomization.SetWeaponVisible(
                CaosLoadout.StartingWeapon, CaosLoadout.StartingElement);
        }

        void Activate(int option)
        {
            if (CaosSceneLoader.IsLoading) return;

            switch (option)
            {
                case OptionDungeon:
                    Go(CaosShell.DungeonSelectScene, "Eligiendo la mazmorra...",
                        "Abriendo el mapa del caos...", CaosFrontendArt.Slot.Dungeon);
                    break;
                case OptionArena:
                    Go("ArenaCaos", "Preparando las arenas...", "Calentando a los campeones...",
                        CaosFrontendArt.Slot.Arena);
                    break;
                case OptionCustomize:
                    Go(CaosShell.CustomizeScene, "Preparando la personalización...",
                        "Abriendo a tu campeón...", CaosFrontendArt.Slot.Customization);
                    break;
                case OptionShop:
                    Go(CaosShell.ShopScene, "Preparando la tienda...",
                        "Abriendo el mercadillo del caos...", CaosFrontendArt.Slot.Customization);
                    break;
                case OptionSettings:
                    CaosSettingsUi.Open();
                    break;
                default:
                    Go(CaosShell.MultiplayerScene, "Conectando con la sala...",
                        "Abriendo la sala multijugador...", CaosFrontendArt.Slot.Startup);
                    break;
            }
        }

        void Go(string sceneName, string subtitle, string detail, CaosFrontendArt.Slot slot)
        {
            CaosSession.ResetForMenu();
            CaosSession.LocalName = PlayerPrefs.GetString("Caos.PlayerName", "Jugador");
            CaosSceneLoader.Begin(sceneName, "ARENA CAOS", subtitle, detail,
                CaosFrontendArt.Get(slot));
        }

        void OnGUI()
        {
            if (CaosSceneLoader.IsLoading) return;

            var styles = CaosShellUI.GetStyles();
            EnsureStyles(styles);

            CaosShellUI.ComputeScale(out _scale, out _offsetX, out _offsetY);
            if (_scale <= 0f) return;

            _previewControl.Scale = _scale;
            _previewControl.OffsetX = _offsetX;
            _previewControl.OffsetY = _offsetY;

            Matrix4x4 previous = CaosShellUI.Begin(_scale, _offsetX, _offsetY);
            try
            {
                var full = new Rect(0f, 0f, CaosShellUI.ReferenceWidth,
                    CaosShellUI.ReferenceHeight);

                // Fondo: arte del lobby con un velo oscuro para que la
                // interfaz mantenga contraste en cualquier resolución.
                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Startup), 0.62f);
                CaosShellUI.DrawRect(full, new Color(0.01f, 0.02f, 0.05f, 0.58f));
                CaosShellUI.DrawRect(new Rect(0f, 0f, full.width, 200f),
                    new Color(0.01f, 0.02f, 0.05f, 0.38f));

                Vector2 mouse = CaosShellUI.ToReference(
                    Event.current != null ? Event.current.mousePosition : Vector2.zero,
                    _scale, _offsetX, _offsetY);

                DrawHeader(styles, mouse);
                DrawChampionPanel(styles, mouse);

                DrawModeCard(OptionDungeon, new Rect(820f, 214f, 1040f, 244f),
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Dungeon), CaosShellUI.Violet,
                    "MODO 01", "MAZMORRA",
                    "Cuatro mazmorras con enemigos, cofres y un guardián distinto cada vez.",
                    "ENTRAR →", mouse, styles);

                DrawModeCard(OptionArena, new Rect(820f, 474f, 1040f, 244f),
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Arena), CaosShellUI.Coral,
                    "MODO 02", "ARENAS",
                    "Oleadas, jefes y caos directo en la arena que ya conoces.",
                    "ENTRAR →", mouse, styles);

                DrawActionButtons(styles, mouse);
                DrawBottomBar(styles, mouse);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }

            CaosSettingsUi.Draw();
        }

        void DrawHeader(CaosShellUI.Styles styles, Vector2 mouse)
        {
            CaosShellUI.DrawShadowLabel(new Rect(70f, 18f, 1000f, 112f),
                "ARENA CAOS", styles.Title, new Color(0f, 0f, 0f, 0.80f));
            GUI.Label(new Rect(78f, 128f, 760f, 44f),
                "ELIGE TU CAOS", styles.Subtitle);
            CaosShellUI.DrawRect(new Rect(80f, 176f, 430f, 4f), CaosShellUI.Cyan);
            GUI.Label(new Rect(80f, 184f, 900f, 28f),
                "Tu campeón está listo. Elige dónde se arma el desmadre.",
                styles.Hint);

            // Perfil local: nombre, monedas y skins desbloqueadas.
            var profile = new Rect(1400f, 32f, 450f, 132f);
            DrawPanel(profile, CaosShellUI.Cyan, styles.Panel);

            var avatar = new Rect(profile.x + 18f, profile.y + 18f, 72f, 96f);
            CaosShellUI.DrawRect(avatar, new Color(0.03f, 0.07f, 0.12f, 1f));
            if (_portrait != null)
                GUI.DrawTexture(avatar, _portrait, ScaleMode.ScaleAndCrop, true);
            CaosShellUI.DrawOutline(avatar, CaosShellUI.Gold, 2f);

            string playerName = _previewCustomization != null
                ? _previewCustomization.PlayerName
                : PlayerPrefs.GetString("Caos.PlayerName", "Jugador");
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "Jugador";

            GUI.Label(new Rect(profile.x + 104f, profile.y + 10f, 330f, 34f),
                playerName, _playerNameStyle);
            GUI.Label(new Rect(profile.x + 104f, profile.y + 44f, 330f, 22f),
                "PERFIL LOCAL", styles.Kicker);
            DrawMiniStat(profile.x + 104f, profile.y + 70f, "MONEDAS",
                CaosProfile.Coins.ToString(), CaosShellUI.Gold, styles);
            DrawMiniStat(profile.x + 104f, profile.y + 96f, "SKINS",
                CaosProfile.OwnedCount.ToString(), CaosShellUI.Cyan, styles);

            if (profile.Contains(mouse)) _focus = OptionCustomize;
            if (GUI.Button(profile, GUIContent.none, GUIStyle.none))
                Activate(OptionCustomize);
        }

        void DrawChampionPanel(CaosShellUI.Styles styles, Vector2 mouse)
        {
            var panel = new Rect(60f, 214f, 720f, 660f);
            DrawPanel(panel, CaosShellUI.Cyan, styles.Panel);
            GUI.Label(new Rect(84f, 228f, 400f, 26f), "TU CAMPEÓN", styles.Kicker);

            var frame = new Rect(84f, 264f, 300f, 442f);
            CaosShellUI.DrawRect(frame, new Color(0.02f, 0.04f, 0.08f, 1f));
            if (_portrait != null)
                GUI.DrawTexture(frame, _portrait, ScaleMode.ScaleAndCrop, true);
            CaosShellUI.DrawOutline(frame, CaosShellUI.Cyan, 3f);
            GUI.Label(new Rect(84f, 712f, 300f, 22f),
                "TU CARA · ARRASTRA PARA GIRAR", styles.Kicker);

            string playerName = _previewCustomization != null
                ? _previewCustomization.PlayerName
                : PlayerPrefs.GetString("Caos.PlayerName", "Jugador");
            if (string.IsNullOrWhiteSpace(playerName)) playerName = "Jugador";

            float statsX = 408f;
            CaosShellUI.DrawRect(new Rect(396f, 264f, 2f, 442f),
                new Color(1f, 1f, 1f, 0.08f));
            GUI.Label(new Rect(statsX, 264f, 340f, 40f), playerName, _playerNameStyle);
            GUI.Label(new Rect(statsX, 306f, 340f, 24f), "CAMPEÓN DEL CAOS",
                styles.Kicker);

            string weapon = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada
                ? "ESPADA RAYO" : "PISTOLA";
            string dungeon = DungeonVariants.Get(CaosSession.DungeonVariant).ShortName;
            int best = Mathf.Max(CaosMatchResult.GetBestScore("Arena"),
                Mathf.Max(CaosMatchResult.GetBestScore("Mazmorra"),
                    CaosMatchResult.GetBestScore("Caos Express")));

            DrawStatRow(statsX, 352f, "MONEDAS", CaosProfile.Coins.ToString(),
                CaosShellUI.Gold, styles);
            DrawStatRow(statsX, 412f, "RÉCORD", best > 0 ? best.ToString() : "—",
                CaosShellUI.Cyan, styles);
            DrawStatRow(statsX, 472f, "ARMA", weapon, CaosShellUI.Coral, styles);
            DrawStatRow(statsX, 532f, "MAZMORRA", dungeon, CaosShellUI.Violet, styles);

            GUI.Label(new Rect(statsX, 606f, 330f, 24f), "CONTROL DEL RETRATO", styles.Kicker);
            GUI.Label(new Rect(statsX, 632f, 340f, 28f),
                "Arrastra: girar · clic derecho: mover", styles.Hint);
            GUI.Label(new Rect(statsX, 662f, 340f, 28f),
                "Q/E y sticks: girar · R: centrar", styles.Hint);

            GUI.Label(new Rect(84f, 742f, 300f, 22f), "ARMA INICIAL", styles.Kicker);

            bool sword = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada;
            var swordRect = new Rect(84f, 768f, 300f, 52f);
            var pistolRect = new Rect(396f, 768f, 300f, 52f);
            if (GUI.Button(swordRect, "ESPADA RAYO", styles.Button))
                SelectWeapon(ArenaWeaponKind.Espada);
            if (GUI.Button(pistolRect, "PISTOLA", styles.Button))
                SelectWeapon(ArenaWeaponKind.Pistola);
            CaosShellUI.DrawOutline(sword ? swordRect : pistolRect,
                CaosShellUI.Coral, 3f);
            GUI.Label(new Rect(84f, 826f, 612f, 22f),
                "Z / X o clic · se mantiene al entrar", styles.Hint);
        }

        void DrawModeCard(int index, Rect rect, Texture2D art, Color accent,
            string kicker, string title, string body, string cta, Vector2 mouse,
            CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;
            bool focused = _focus == index;

            CaosShellUI.DrawRect(new Rect(rect.x + 6f, rect.y + 8f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.42f));
            GUI.Box(rect, GUIContent.none, styles.Card);

            var artRect = new Rect(rect.x + 12f, rect.y + 12f,
                300f, rect.height - 24f);
            CaosShellUI.DrawCover(artRect, art, 0.95f);
            CaosShellUI.DrawRect(new Rect(artRect.x, artRect.y, 6f, artRect.height),
                accent);

            float textX = rect.x + 334f;
            GUI.Label(new Rect(textX, rect.y + 20f, rect.width - 360f, 26f),
                kicker, styles.Kicker);
            GUI.Label(new Rect(textX, rect.y + 48f, rect.width - 360f, 56f),
                title, _modeTitleStyle);
            GUI.Label(new Rect(textX, rect.y + 108f, rect.width - 390f, 86f),
                body, styles.CardBody);
            GUI.Label(new Rect(rect.xMax - 210f, rect.yMax - 42f, 190f, 26f),
                cta, _rightKicker);

            if (focused)
            {
                CaosShellUI.DrawOutline(rect, accent, 4f);
                CaosShellUI.DrawRect(new Rect(rect.x + 10f,
                    rect.y + rect.height - 14f, rect.width - 20f, 4f), accent);
            }

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Activate(index);
        }

        void DrawActionButtons(CaosShellUI.Styles styles, Vector2 mouse)
        {
            DrawActionButton(OptionCustomize, new Rect(820f, 738f, 510f, 76f),
                "PERSONALIZAR", "Color, ropa y skins de tu campeón",
                CaosShellUI.Cyan, mouse, styles);
            DrawActionButton(OptionShop, new Rect(1350f, 738f, 510f, 76f),
                "TIENDA", "Compra skins con las monedas de la mazmorra",
                CaosShellUI.Gold, mouse, styles);
        }

        void DrawActionButton(int index, Rect rect, string label, string hint,
            Color accent, Vector2 mouse, CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;
            if (GUI.Button(rect, label, styles.Button)) Activate(index);
            if (_focus == index) CaosShellUI.DrawOutline(rect, accent, 4f);
            GUI.Label(new Rect(rect.x, rect.yMax + 6f, rect.width, 22f),
                hint, styles.Hint);
        }

        void DrawBottomBar(CaosShellUI.Styles styles, Vector2 mouse)
        {
            CaosShellUI.DrawRect(new Rect(60f, 912f, 1800f, 3f), CaosShellUI.Gold);
            var bar = new Rect(60f, 918f, 1800f, 112f);
            DrawPanel(bar, CaosShellUI.Cyan, styles.Panel);

            var multiplayer = new Rect(82f, 942f, 420f, 64f);
            if (multiplayer.Contains(mouse)) _focus = OptionMultiplayer;
            if (GUI.Button(multiplayer, "SALA MULTIJUGADOR", styles.Button))
                Activate(OptionMultiplayer);
            if (_focus == OptionMultiplayer)
                CaosShellUI.DrawOutline(multiplayer, CaosShellUI.Coral, 4f);

            var settings = new Rect(520f, 942f, 300f, 64f);
            if (settings.Contains(mouse)) _focus = OptionSettings;
            if (GUI.Button(settings, "CONFIGURACIÓN", styles.Button))
                Activate(OptionSettings);
            if (_focus == OptionSettings)
                CaosShellUI.DrawOutline(settings, CaosShellUI.Cyan, 4f);

            GUI.Label(new Rect(850f, 944f, 620f, 24f),
                "WASD/Flechas · ENTER · T · Y · ESC", styles.Kicker);
            GUI.Label(new Rect(850f, 974f, 620f, 24f),
                "Ratón: clic · Mando: cruceta + A", styles.Hint);

            GUI.Label(new Rect(1500f, 936f, 260f, 22f), "SÍGUENOS",
                _rightKicker);
            DrawSocialIcon(new Rect(1600f, 964f, 56f, 56f), "D",
                CaosShellUI.Violet);
            DrawSocialIcon(new Rect(1668f, 964f, 56f, 56f), "Y",
                CaosShellUI.Coral);
            DrawSocialIcon(new Rect(1736f, 964f, 56f, 56f), "T",
                CaosShellUI.Cyan);
        }

        void DrawMiniStat(float x, float y, string label, string value,
            Color accent, CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawRect(new Rect(x, y + 7f, 8f, 8f), accent);
            GUI.Label(new Rect(x + 16f, y, 96f, 20f), label, styles.Kicker);
            GUI.Label(new Rect(x + 112f, y, 200f, 20f), value, styles.Section);
        }

        void DrawStatRow(float x, float y, string label, string value,
            Color accent, CaosShellUI.Styles styles)
        {
            CaosShellUI.DrawRect(new Rect(x, y, 4f, 38f), accent);
            GUI.Label(new Rect(x + 16f, y - 2f, 300f, 20f), label, styles.Kicker);
            GUI.Label(new Rect(x + 16f, y + 18f, 300f, 26f), value, _statValueStyle);
        }

        void DrawSocialIcon(Rect rect, string letter, Color color)
        {
            CaosShellUI.DrawRect(rect, new Color(0.03f, 0.07f, 0.12f, 1f));
            CaosShellUI.DrawOutline(rect, color, 2f);
            GUI.Label(rect, letter, _centerBold);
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
            if (_playerNameStyle != null) return;

            _playerNameStyle = new GUIStyle(styles.Subtitle)
            {
                fontSize = 26,
                alignment = TextAnchor.MiddleLeft
            };
            _playerNameStyle.normal = new GUIStyleState { textColor = Color.white };

            _statValueStyle = new GUIStyle(styles.Section)
            {
                fontSize = 23
            };
            _statValueStyle.normal = new GUIStyleState { textColor = Color.white };

            _modeTitleStyle = new GUIStyle(styles.CardTitle)
            {
                fontSize = 42
            };

            _rightKicker = new GUIStyle(styles.Kicker)
            {
                alignment = TextAnchor.MiddleRight
            };

            _centerBold = new GUIStyle(styles.Kicker)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter
            };
        }
    }
}
