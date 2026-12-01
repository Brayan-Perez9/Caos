using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using Caos.Dungeon;
using Caos.Maps;
using Caos.Net;
using Caos.Player;

namespace Caos.UI
{
    /// <summary>
    /// Lobby principal. Reproduce la composición de la referencia: perfil
    /// arriba a la derecha, estadísticas y arma a la izquierda, el campeón
    /// sobre una plataforma sin marco y las tarjetas de modo a la derecha.
    /// El muñeco se dibuja desde una RenderTexture transparente para que la
    /// plataforma 3D quede integrada con el fondo ilustrado.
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

        const int IconHeart = 0;
        const int IconSword = 1;
        const int IconShield = 2;
        const int IconBoot = 3;

        static readonly Color Green = new Color32(96, 210, 110, 255);
        static readonly Color Orange = new Color32(255, 146, 64, 255);

        int _focus = OptionDungeon;
        float _scale = 1f;
        float _offsetX;
        float _offsetY;

        Transform _preview;
        Transform _head;
        Renderer _headRenderer;
        Transform _pedestal;
        Renderer _pedestalRenderer;
        CharacterCustomization _previewCustomization;
        Camera _portraitCamera;
        RenderTexture _portrait;
        Camera _championCamera;
        Camera _screenCamera;
        RenderTexture _champion;
        readonly CaosPreviewControl _previewControl = new CaosPreviewControl();

        GUIStyle _playerNameStyle;
        GUIStyle _statValueStyle;
        GUIStyle _bigValue;
        GUIStyle _modeTitleStyle;
        GUIStyle _cardBodyCenter;
        GUIStyle _badgeText;
        GUIStyle _ctaText;
        GUIStyle _centerBold;
        GUIStyle _smallCenter;
        GUIStyle _actionTitle;
        GUIStyle _actionSubtitle;
        GUIStyle _logoGold;
        GUIStyle _logoWhite;
        GUIStyle _purpleBadge;
        GUIStyle _badgeDark;
        GUIStyle _purpleButton;
        GUIStyle _orangeButton;
        Texture2D _circle;
        Mesh _ringMesh;
        Material _ringMaterial;

        void Start()
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _circle = MakeCircleTexture();

            var previewObject = GameObject.Find("PreviewCharacter");
            if (previewObject != null)
            {
                _preview = previewObject.transform;
                _previewCustomization = previewObject.GetComponent<CharacterCustomization>();
                _preview.rotation = Quaternion.Euler(0f, 28f, 0f);
                _head = _preview.Find("Head");
                if (_head != null) _headRenderer = _head.GetComponent<Renderer>();
                // El basamento del lobby es más alto que el disco del resto
                // de pantallas: el campeón sube con la nueva tapa.
                _preview.position = new Vector3(
                    _preview.position.x, CaosPedestalGlow.StageTopY,
                    _preview.position.z);
            }
            ApplyPreviewWeapon();

            _pedestal = GameObject.Find("Pedestal")?.transform;
            if (_pedestal != null) _pedestalRenderer = _pedestal.GetComponent<Renderer>();
            HideStagePiece("Floor");
            HideStagePiece("Backdrop");
            PreparePlatform();

            var cameraObject = GameObject.Find("PortraitCamera");
            _portraitCamera = cameraObject != null
                ? cameraObject.GetComponent<Camera>()
                : Camera.main;

            if (_portraitCamera != null)
            {
                _portrait = new RenderTexture(512, 512, 24, RenderTextureFormat.ARGB32)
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
                _portraitCamera.clearFlags = CameraClearFlags.SolidColor;
                _portraitCamera.backgroundColor = new Color(0f, 0f, 0f, 0f);
            }

            CreateChampionCamera();

            _previewControl.Area = new Rect(60f, 240f, 560f, 810f);
            _previewControl.StageMoveX = 0.42f;
            // El campeón no debe hundirse ni flotar sobre el pedestal.
            _previewControl.StageMoveY = 0f;
            _previewControl.Configure(_preview, _portraitCamera, false);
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

            if (_championCamera != null)
            {
                _championCamera.targetTexture = null;
                Destroy(_championCamera.gameObject);
                _championCamera = null;
            }
            if (_champion != null)
            {
                _champion.Release();
                Destroy(_champion);
                _champion = null;
            }

            if (_screenCamera != null)
            {
                Destroy(_screenCamera.gameObject);
                _screenCamera = null;
            }

            if (_circle != null)
            {
                Destroy(_circle);
                _circle = null;
            }

            if (_ringMesh != null)
            {
                Destroy(_ringMesh);
                _ringMesh = null;
            }

            if (_ringMaterial != null)
            {
                Destroy(_ringMaterial);
                _ringMaterial = null;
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

            if (confirm && _focus >= 0) Activate(_focus);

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

        void LateUpdate()
        {
            UpdateChampionCamera();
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

                CaosShellUI.DrawCover(full,
                    CaosFrontendArt.Get(CaosFrontendArt.Slot.Startup), 0.78f);
                CaosShellUI.DrawRect(full, new Color(0.01f, 0.03f, 0.08f, 0.38f));
                CaosShellUI.DrawRect(new Rect(0f, 0f, full.width, 170f),
                    new Color(0.01f, 0.02f, 0.05f, 0.34f));
                CaosShellUI.DrawRect(new Rect(0f, full.height - 120f, full.width, 120f),
                    new Color(0.01f, 0.02f, 0.05f, 0.34f));

                DrawChampion();

                Vector2 mouse = CaosShellUI.ToReference(
                    Event.current != null ? Event.current.mousePosition : Vector2.zero,
                    _scale, _offsetX, _offsetY);

                DrawLogo();
                DrawProfile(styles, mouse);
                DrawChampionPanel(styles);
                DrawWeaponPanel(styles);
                DrawProgressPanel(styles);

                DrawModeCard(OptionDungeon, new Rect(1000f, 190f, 430f, 510f),
                    CaosFrontendArt.Slot.Dungeon, CaosShellUI.Violet,
                    "MODO AVENTURA", "MAZMORRA",
                    "Explora mazmorras, enfrenta enemigos y derrota jefes épicos.",
                    "ENTRAR A LA MAZMORRA →", mouse, styles);

                DrawModeCard(OptionArena, new Rect(1450f, 190f, 430f, 510f),
                    CaosFrontendArt.Slot.Arena, Orange,
                    "MODO COMPETITIVO", "ARENAS",
                    "Oleadas, jefes y caos directo en arenas llenas de peligros.",
                    "ENTRAR A LAS ARENAS →", mouse, styles);

                DrawActionCard(OptionCustomize, new Rect(1000f, 730f, 430f, 90f),
                    "PERSONALIZAR", "Tu estilo, tu caos", CaosShellUI.Cyan, 0, mouse, styles);
                DrawActionCard(OptionShop, new Rect(1450f, 730f, 430f, 90f),
                    "TIENDA", "Skins, objetos y más", Green, 1, mouse, styles);

                DrawBottomBar(styles, mouse);

                GUI.Label(new Rect(52f, 1028f, 420f, 22f), "omar hpta", styles.Credit);
                GUI.Label(new Rect(52f, 1050f, 420f, 22f), "v0.1.0 Early Access",
                    styles.Credit);
            }
            finally
            {
                CaosShellUI.Restore(previous);
            }

            CaosSettingsUi.Draw();
        }

        void DrawChampion()
        {
            if (_champion == null) return;
            GUI.DrawTexture(new Rect(60f, 240f, 560f, 810f), _champion,
                ScaleMode.ScaleToFit, true);
        }

        void DrawLogo()
        {
            CaosShellUI.DrawShadowLabel(new Rect(58f, 4f, 700f, 100f),
                "ARENA", _logoGold, new Color(0f, 0f, 0f, 0.85f));
            CaosShellUI.DrawShadowLabel(new Rect(58f, 86f, 700f, 100f),
                "CAOS", _logoWhite, new Color(0f, 0f, 0f, 0.85f));

            DrawDiamond(new Rect(370f, 10f, 20f, 20f), CaosShellUI.Violet);

            var badge = new Rect(58f, 196f, 300f, 38f);
            GUI.Box(badge, GUIContent.none, _purpleBadge);
            CaosShellUI.DrawOutline(badge, new Color(0.78f, 0.58f, 1f, 0.9f), 2f);
            GUI.Label(badge, "ELIGE TU DESTINO", _badgeText);
        }

        void DrawProfile(CaosShellUI.Styles styles, Vector2 mouse)
        {
            var panel = new Rect(1300f, 20f, 580f, 104f);
            DrawPanel(panel, CaosShellUI.Cyan, styles.Panel);

            var avatar = new Rect(panel.x + 18f, panel.y + 18f, 68f, 68f);
            CaosShellUI.DrawRect(avatar, new Color(0.02f, 0.06f, 0.11f, 1f));
            if (_portrait != null)
                GUI.DrawTexture(avatar, _portrait, ScaleMode.ScaleAndCrop, true);
            CaosShellUI.DrawOutline(avatar, CaosShellUI.Gold, 2f);

            GUI.Label(new Rect(panel.x + 100f, panel.y + 10f, 340f, 34f),
                PlayerName, _playerNameStyle);

            DrawCoin(new Rect(panel.x + 102f, panel.y + 54f, 20f, 20f),
                CaosShellUI.Gold);
            GUI.Label(new Rect(panel.x + 128f, panel.y + 48f, 120f, 28f),
                CaosProfile.Coins.ToString("N0"), _statValueStyle);

            DrawDiamond(new Rect(panel.x + 262f, panel.y + 56f, 18f, 18f),
                CaosShellUI.Violet);
            GUI.Label(new Rect(panel.x + 286f, panel.y + 48f, 90f, 28f),
                CaosProfile.OwnedCount.ToString(), _statValueStyle);

            var gear = new Rect(panel.xMax - 66f, panel.y + 28f, 48f, 48f);
            if (gear.Contains(mouse)) _focus = OptionSettings;
            if (GUI.Button(gear, GUIContent.none, GUIStyle.none))
                CaosSettingsUi.Open();
            DrawGear(new Rect(gear.x + 9f, gear.y + 9f, 30f, 30f),
                new Color(0.82f, 0.90f, 1f, 1f));
            if (_focus == OptionSettings) CaosShellUI.DrawOutline(gear,
                CaosShellUI.Cyan, 3f);

            var hit = new Rect(panel.x, panel.y, panel.width - 86f, panel.height);
            if (hit.Contains(mouse)) _focus = OptionCustomize;
            if (GUI.Button(hit, GUIContent.none, GUIStyle.none))
                Activate(OptionCustomize);
        }

        void DrawChampionPanel(CaosShellUI.Styles styles)
        {
            var panel = new Rect(620f, 250f, 360f, 320f);
            DrawPanel(panel, CaosShellUI.Cyan, styles.Panel);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, 280f, 26f),
                "TU CAMPEÓN", styles.Kicker);

            int coins = CaosProfile.Coins;
            int level = 1 + Mathf.Clamp(coins / 1200, 0, 98);
            int xp = coins % 1200;

            DrawDiamond(new Rect(panel.x + 18f, panel.y + 48f, 18f, 18f),
                CaosShellUI.Gold);
            GUI.Label(new Rect(panel.x + 42f, panel.y + 40f, 200f, 30f),
                $"NIVEL {level}", _bigValue);

            var bar = new Rect(panel.x + 18f, panel.y + 78f, panel.width - 36f, 12f);
            CaosShellUI.DrawRect(bar, new Color(1f, 1f, 1f, 0.12f));
            CaosShellUI.DrawRect(new Rect(bar.x, bar.y,
                bar.width * (xp / 1200f), bar.height), CaosShellUI.Gold);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 94f, 200f, 22f),
                $"{xp} / 1200", styles.Hint);

            int health = 1000 + level * 40;
            int damage = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada
                ? 185 : 120;
            int defense = 60 + CaosProfile.OwnedCount * 10;
            int speed = 140;

            float y = panel.y + 126f;
            DrawStatRow(panel.x + 18f, y, "VIDA", health.ToString(),
                CaosShellUI.Coral, IconHeart, styles);
            y += 44f;
            DrawStatRow(panel.x + 18f, y, "DAÑO", damage.ToString(),
                Orange, IconSword, styles);
            y += 44f;
            DrawStatRow(panel.x + 18f, y, "DEFENSA", defense.ToString(),
                CaosShellUI.Cyan, IconShield, styles);
            y += 44f;
            DrawStatRow(panel.x + 18f, y, "VELOCIDAD", speed.ToString(),
                CaosShellUI.Violet, IconBoot, styles);
        }

        void DrawProgressPanel(CaosShellUI.Styles styles)
        {
            var panel = new Rect(620f, 790f, 360f, 120f);
            DrawPanel(panel, CaosShellUI.Violet, styles.Panel);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 10f, 280f, 24f),
                "PROGRESO", styles.Kicker);

            int best = Mathf.Max(CaosMatchResult.GetBestScore("Arena"),
                CaosMatchResult.GetBestScore("Dungeon"));
            string dungeon = DungeonVariants.Get(CaosSession.DungeonVariant).ShortName;

            GUI.Label(new Rect(panel.x + 18f, panel.y + 44f, 324f, 24f),
                $"MAZMORRA · {dungeon}", _actionSubtitle);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 72f, 324f, 24f),
                $"RÉCORD · {best:N0}", _actionSubtitle);
        }

        void DrawWeaponPanel(CaosShellUI.Styles styles)
        {
            var panel = new Rect(620f, 590f, 360f, 180f);
            DrawPanel(panel, CaosShellUI.Gold, styles.Panel);
            GUI.Label(new Rect(panel.x + 18f, panel.y + 12f, 280f, 26f),
                "ARMA INICIAL", styles.Kicker);

            bool sword = CaosLoadout.StartingWeapon == ArenaWeaponKind.Espada;
            DrawWeaponCard(new Rect(panel.x + 18f, panel.y + 44f, 154f, 96f),
                true, sword, styles);
            DrawWeaponCard(new Rect(panel.x + 188f, panel.y + 44f, 154f, 96f),
                false, !sword, styles);

            GUI.Label(new Rect(panel.x + 18f, panel.y + 148f, 324f, 24f),
                "Z / X o clic para cambiar", styles.Hint);
        }

        void DrawWeaponCard(Rect rect, bool sword, bool selected,
            CaosShellUI.Styles styles)
        {
            GUI.Box(rect, GUIContent.none, styles.Card);
            CaosShellUI.DrawOutline(rect,
                selected ? CaosShellUI.Gold : new Color(1f, 1f, 1f, 0.12f),
                selected ? 3f : 1f);

            Color color = selected
                ? CaosShellUI.Gold
                : new Color(0.65f, 0.72f, 0.82f, 0.85f);
            var iconRect = new Rect(rect.x + 16f, rect.y + 8f, 34f, 34f);
            if (sword) DrawSword(iconRect, color);
            else DrawPistol(iconRect, color);

            GUI.Label(new Rect(rect.x + 6f, rect.y + 52f, rect.width - 12f, 22f),
                sword ? "ESPADA RAYO" : "PISTOLA", _smallCenter);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none))
                SelectWeapon(sword ? ArenaWeaponKind.Espada : ArenaWeaponKind.Pistola);
        }

        void DrawModeCard(int index, Rect rect, CaosFrontendArt.Slot slot,
            Color accent, string badge, string title, string body, string cta,
            Vector2 mouse, CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;
            bool focused = _focus == index;

            CaosShellUI.DrawRect(new Rect(rect.x + 6f, rect.y + 8f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.45f));
            CaosShellUI.DrawCover(rect, CaosFrontendArt.Get(slot), 1f);
            CaosShellUI.DrawRect(rect, new Color(0.02f, 0.03f, 0.08f, 0.22f));
            CaosShellUI.DrawRect(new Rect(rect.x, rect.y, rect.width, 150f),
                new Color(0.02f, 0.03f, 0.08f, 0.72f));
            CaosShellUI.DrawRect(new Rect(rect.x, rect.yMax - 150f,
                rect.width, 150f), new Color(0.02f, 0.03f, 0.08f, 0.78f));
            CaosShellUI.DrawOutline(rect, new Color(1f, 1f, 1f, 0.10f), 2f);

            var badgeRect = new Rect(rect.center.x - 112f, rect.y + 18f, 224f, 34f);
            GUI.Box(badgeRect, GUIContent.none, _badgeDark);
            CaosShellUI.DrawOutline(badgeRect, accent, 2f);
            DrawDiamond(new Rect(badgeRect.x + 12f, badgeRect.y + 10f, 14f, 14f),
                accent);
            GUI.Label(badgeRect, badge, _badgeText);

            GUI.Label(new Rect(rect.x + 20f, rect.y + 62f, rect.width - 40f, 60f),
                title, _modeTitleStyle);
            GUI.Label(new Rect(rect.x + 38f, rect.y + 128f,
                rect.width - 76f, 80f), body, _cardBodyCenter);

            var ctaRect = new Rect(rect.x + 24f, rect.yMax - 78f,
                rect.width - 48f, 54f);
            GUI.Box(ctaRect, GUIContent.none,
                accent == CaosShellUI.Violet ? _purpleButton : _orangeButton);
            GUI.Label(ctaRect, cta, _ctaText);

            if (focused) CaosShellUI.DrawOutline(rect, accent, 4f);

            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Activate(index);
        }

        void DrawActionCard(int index, Rect rect, string title, string subtitle,
            Color accent, int icon, Vector2 mouse, CaosShellUI.Styles styles)
        {
            if (rect.Contains(mouse)) _focus = index;

            CaosShellUI.DrawRect(new Rect(rect.x + 4f, rect.y + 6f,
                rect.width, rect.height), new Color(0f, 0f, 0f, 0.35f));
            GUI.Box(rect, GUIContent.none, styles.Panel);
            CaosShellUI.DrawOutline(rect, accent, 2f);

            var iconRect = new Rect(rect.x + 18f, rect.y + 18f, 54f, 54f);
            CaosShellUI.DrawRect(iconRect,
                new Color(accent.r, accent.g, accent.b, 0.16f));
            CaosShellUI.DrawOutline(iconRect, accent, 2f);
            if (icon == 0) DrawTshirt(iconRect, accent);
            else DrawBag(iconRect, accent);

            GUI.Label(new Rect(rect.x + 88f, rect.y + 10f,
                rect.width - 104f, 38f), title, _actionTitle);
            GUI.Label(new Rect(rect.x + 88f, rect.y + 46f,
                rect.width - 104f, 28f), subtitle, _actionSubtitle);

            if (_focus == index) CaosShellUI.DrawOutline(rect, accent, 4f);
            if (GUI.Button(rect, GUIContent.none, GUIStyle.none)) Activate(index);
        }

        void DrawBottomBar(CaosShellUI.Styles styles, Vector2 mouse)
        {
            var bar = new Rect(1000f, 860f, 880f, 100f);
            DrawPanel(bar, CaosShellUI.Cyan, styles.Panel);

            var multiplayer = new Rect(bar.x + 16f, bar.y + 18f, 330f, 64f);
            if (multiplayer.Contains(mouse)) _focus = OptionMultiplayer;
            if (GUI.Button(multiplayer, "SALA MULTIJUGADOR", styles.Button))
                Activate(OptionMultiplayer);
            if (_focus == OptionMultiplayer)
                CaosShellUI.DrawOutline(multiplayer, CaosShellUI.Coral, 4f);

            var settings = new Rect(bar.x + 360f, bar.y + 18f, 300f, 64f);
            if (settings.Contains(mouse)) _focus = OptionSettings;
            if (GUI.Button(settings, "CONFIGURACIÓN", styles.Button))
                Activate(OptionSettings);
            if (_focus == OptionSettings)
                CaosShellUI.DrawOutline(settings, CaosShellUI.Cyan, 4f);

            DrawSocial(new Rect(bar.xMax - 202f, bar.y + 22f, 54f, 54f),
                0, CaosShellUI.Violet);
            DrawSocial(new Rect(bar.xMax - 140f, bar.y + 22f, 54f, 54f),
                1, CaosShellUI.Cyan);
            DrawSocial(new Rect(bar.xMax - 78f, bar.y + 22f, 54f, 54f),
                2, CaosShellUI.Coral);
        }

        void DrawSocial(Rect rect, int kind, Color color)
        {
            CaosShellUI.DrawRect(rect, new Color(0.03f, 0.07f, 0.12f, 1f));
            CaosShellUI.DrawOutline(rect, color, 2f);
            if (kind == 0) GUI.Label(rect, "D", _centerBold);
            else if (kind == 1) GUI.Label(rect, "X", _centerBold);
            else DrawPlay(rect, Color.white);
        }

        string PlayerName
        {
            get
            {
                string name = _previewCustomization != null
                    ? _previewCustomization.PlayerName
                    : PlayerPrefs.GetString("Caos.PlayerName", "Jugador");
                return string.IsNullOrWhiteSpace(name) ? "Jugador" : name;
            }
        }

        void DrawStatRow(float x, float y, string label, string value,
            Color color, int icon, CaosShellUI.Styles styles)
        {
            DrawStatIcon(new Rect(x, y, 24f, 24f), icon, color);
            GUI.Label(new Rect(x + 34f, y - 4f, 120f, 30f), value, _statValueStyle);
            GUI.Label(new Rect(x + 150f, y + 1f, 140f, 22f), label, styles.Kicker);
        }

        void DrawStatIcon(Rect rect, int icon, Color color)
        {
            switch (icon)
            {
                case IconHeart: DrawHeart(rect, color); break;
                case IconSword: DrawSword(rect, color); break;
                case IconShield: DrawShield(rect, color); break;
                default: DrawBoot(rect, color); break;
            }
        }

        void DrawHeart(Rect r, Color color)
        {
            float w = r.width;
            float h = r.height;
            DrawCircle(new Rect(r.x + w * 0.02f, r.y + h * 0.12f,
                w * 0.52f, h * 0.52f), color);
            DrawCircle(new Rect(r.x + w * 0.46f, r.y + h * 0.12f,
                w * 0.52f, h * 0.52f), color);
            for (int i = 0; i < 4; i++)
            {
                CaosShellUI.DrawRect(new Rect(r.x + w * (0.10f + i * 0.10f),
                    r.y + h * (0.44f + i * 0.12f),
                    w * (0.80f - i * 0.20f), h * 0.14f), color);
            }
        }

        void DrawSword(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.center.x - 2f, r.y + 2f,
                4f, r.height * 0.62f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.18f,
                r.y + r.height * 0.58f, r.width * 0.64f, 4f), color);
            CaosShellUI.DrawRect(new Rect(r.center.x - 4f,
                r.y + r.height * 0.58f, 8f, r.height * 0.30f), color);
        }

        void DrawShield(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.18f,
                r.y + r.height * 0.10f, r.width * 0.64f, r.height * 0.48f), color);
            for (int i = 0; i < 4; i++)
            {
                CaosShellUI.DrawRect(new Rect(r.x + r.width * (0.18f + i * 0.08f),
                    r.y + r.height * (0.58f + i * 0.08f),
                    r.width * (0.64f - i * 0.16f), r.height * 0.10f), color);
            }
        }

        void DrawBoot(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.30f,
                r.y + r.height * 0.08f, r.width * 0.30f, r.height * 0.62f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.30f,
                r.y + r.height * 0.62f, r.width * 0.56f, r.height * 0.22f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.18f,
                r.y + r.height * 0.80f, r.width * 0.70f, r.height * 0.10f), color);
        }

        void DrawPistol(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.12f,
                r.y + r.height * 0.28f, r.width * 0.62f, r.height * 0.20f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.62f,
                r.y + r.height * 0.24f, r.width * 0.20f, r.height * 0.28f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.30f,
                r.y + r.height * 0.46f, r.width * 0.22f, r.height * 0.34f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.48f,
                r.y + r.height * 0.50f, r.width * 0.08f, r.height * 0.12f), color);
        }

        void DrawTshirt(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.30f,
                r.y + r.height * 0.18f, r.width * 0.40f, r.height * 0.62f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.12f,
                r.y + r.height * 0.22f, r.width * 0.24f, r.height * 0.22f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.64f,
                r.y + r.height * 0.22f, r.width * 0.24f, r.height * 0.22f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.38f,
                r.y + r.height * 0.12f, r.width * 0.24f, r.height * 0.12f),
                new Color(0.02f, 0.06f, 0.10f, 1f));
        }

        void DrawBag(Rect r, Color color)
        {
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.22f,
                r.y + r.height * 0.34f, r.width * 0.56f, r.height * 0.48f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.32f,
                r.y + r.height * 0.18f, r.width * 0.06f, r.height * 0.24f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.62f,
                r.y + r.height * 0.18f, r.width * 0.06f, r.height * 0.24f), color);
            CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.32f,
                r.y + r.height * 0.14f, r.width * 0.36f, r.height * 0.06f), color);
        }

        void DrawPlay(Rect r, Color color)
        {
            for (int i = 0; i < 6; i++)
            {
                CaosShellUI.DrawRect(new Rect(r.x + r.width * 0.34f + i * 2f,
                    r.y + r.height * (0.24f + i * 0.04f), 3f,
                    r.height * (0.52f - i * 0.08f)), color);
            }
        }

        void DrawDiamond(Rect r, Color color)
        {
            Matrix4x4 previous = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, r.center);
            float size = Mathf.Min(r.width, r.height) * 0.72f;
            CaosShellUI.DrawRect(new Rect(r.center.x - size * 0.5f,
                r.center.y - size * 0.5f, size, size), color);
            GUI.matrix = previous;
        }

        void DrawCircle(Rect r, Color color)
        {
            if (_circle == null) return;
            Color previous = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(r, _circle, ScaleMode.StretchToFill, true);
            GUI.color = previous;
        }

        void DrawCoin(Rect r, Color color)
        {
            DrawCircle(r, color);
            DrawCircle(new Rect(r.x + r.width * 0.28f, r.y + r.height * 0.28f,
                r.width * 0.44f, r.height * 0.44f),
                new Color(0.55f, 0.40f, 0.08f, 1f));
        }

        void DrawGear(Rect r, Color color)
        {
            float cx = r.center.x;
            float cy = r.center.y;
            float radius = r.width * 0.38f;
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI * 0.25f;
                float x = cx + Mathf.Cos(angle) * radius;
                float y = cy + Mathf.Sin(angle) * radius;
                CaosShellUI.DrawRect(new Rect(x - 3f, y - 3f, 6f, 6f), color);
            }
            CaosShellUI.DrawRect(new Rect(cx - 10f, cy - 10f, 20f, 20f), color);
            CaosShellUI.DrawRect(new Rect(cx - 4f, cy - 4f, 8f, 8f),
                new Color(0.03f, 0.06f, 0.10f, 1f));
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

            _playerNameStyle = new GUIStyle(styles.Subtitle) { fontSize = 26 };
            _playerNameStyle.normal = new GUIStyleState { textColor = Color.white };

            _statValueStyle = new GUIStyle(styles.Section) { fontSize = 23 };
            _statValueStyle.normal = new GUIStyleState { textColor = Color.white };

            _bigValue = new GUIStyle(styles.Section)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold
            };
            _bigValue.normal = new GUIStyleState { textColor = Color.white };

            _modeTitleStyle = new GUIStyle(styles.CardTitle)
            {
                fontSize = 44,
                alignment = TextAnchor.MiddleCenter
            };
            _modeTitleStyle.normal = new GUIStyleState { textColor = Color.white };

            _cardBodyCenter = new GUIStyle(styles.CardBody)
            {
                fontSize = 19,
                alignment = TextAnchor.UpperCenter
            };
            _cardBodyCenter.normal = new GUIStyleState
            {
                textColor = new Color(0.82f, 0.88f, 0.96f, 1f)
            };

            _badgeText = new GUIStyle(styles.Kicker)
            {
                fontSize = 18,
                alignment = TextAnchor.MiddleCenter
            };
            _badgeText.normal = new GUIStyleState { textColor = Color.white };

            _ctaText = new GUIStyle(styles.Section)
            {
                fontSize = 20,
                alignment = TextAnchor.MiddleCenter
            };
            _ctaText.normal = new GUIStyleState { textColor = Color.white };

            _centerBold = new GUIStyle(styles.Kicker)
            {
                fontSize = 22,
                alignment = TextAnchor.MiddleCenter
            };
            _centerBold.normal = new GUIStyleState { textColor = Color.white };

            _smallCenter = new GUIStyle(styles.Kicker)
            {
                fontSize = 16,
                alignment = TextAnchor.MiddleCenter
            };
            _smallCenter.normal = new GUIStyleState { textColor = Color.white };

            _actionTitle = new GUIStyle(styles.Section)
            {
                fontSize = 26,
                alignment = TextAnchor.MiddleLeft
            };
            _actionTitle.normal = new GUIStyleState { textColor = Color.white };

            _actionSubtitle = new GUIStyle(styles.Hint) { fontSize = 17 };
            _actionSubtitle.normal = new GUIStyleState
            {
                textColor = new Color(0.74f, 0.82f, 0.92f, 1f)
            };

            _logoGold = new GUIStyle(styles.Title) { fontSize = 92 };
            _logoGold.normal = new GUIStyleState { textColor = CaosShellUI.Gold };

            _logoWhite = new GUIStyle(styles.Title) { fontSize = 92 };
            _logoWhite.normal = new GUIStyleState { textColor = Color.white };

            _purpleBadge = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(16, 16, 16, 16),
                normal = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(66, 36, 110, 240), 12f)
                }
            };

            _badgeDark = new GUIStyle(GUI.skin.box)
            {
                border = new RectOffset(16, 16, 16, 16),
                normal = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(10, 22, 38, 236), 12f)
                }
            };

            _purpleButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 18, 18),
                normal = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(96, 52, 168, 250), 16f),
                    textColor = Color.white
                },
                hover = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(126, 74, 208, 255), 16f),
                    textColor = Color.white
                },
                active = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(74, 38, 134, 255), 16f),
                    textColor = Color.white
                }
            };

            _orangeButton = new GUIStyle(GUI.skin.button)
            {
                fontSize = 21,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                border = new RectOffset(18, 18, 18, 18),
                normal = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(206, 92, 36, 250), 16f),
                    textColor = Color.white
                },
                hover = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(240, 118, 52, 255), 16f),
                    textColor = Color.white
                },
                active = new GUIStyleState
                {
                    background = CaosFrontendArt.RoundedTexture(
                        new Color32(168, 70, 26, 255), 16f),
                    textColor = Color.white
                }
            };
        }

        void CreateChampionCamera()
        {
            _champion = new RenderTexture(560, 810, 24, RenderTextureFormat.ARGB32)
            {
                name = "CaosLobbyChampion",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
                antiAliasing = 2
            };
            _champion.Create();

            var cameraObject = new GameObject("ChampionCamera");
            _championCamera = cameraObject.AddComponent<Camera>();
            _championCamera.clearFlags = CameraClearFlags.SolidColor;
            _championCamera.backgroundColor = new Color(0.02f, 0.05f, 0.11f, 0f);
            _championCamera.allowHDR = false;
            _championCamera.allowMSAA = true;
            _championCamera.fieldOfView = 34f;
            _championCamera.nearClipPlane = 0.2f;
            _championCamera.farClipPlane = 40f;
            _championCamera.targetTexture = _champion;
            _championCamera.depth = 5;

            // Bloom de las runas también en la vista del campeón: FXAA y HDR
            // apagados, sin otros efectos globales.
            var championData = cameraObject.GetComponent<UniversalAdditionalCameraData>();
            if (championData == null) championData = cameraObject.AddComponent<UniversalAdditionalCameraData>();
            championData.renderPostProcessing = true;
            championData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            // La cámara de pantalla solo limpia el fondo: todo lo visible lo
            // pinta la interfaz y el campeón llega desde su RenderTexture.
            var screenObject = new GameObject("LobbyScreenCamera");
            var screen = screenObject.AddComponent<Camera>();
            _screenCamera = screen;
            screen.clearFlags = CameraClearFlags.SolidColor;
            screen.backgroundColor = new Color(0.01f, 0.03f, 0.08f, 1f);
            screen.cullingMask = 0;
            screen.depth = -100;
            screen.allowHDR = false;

            if (_preview != null)
            {
                Vector3 anchor = _pedestal != null
                    ? _pedestal.position
                    : _preview.position;
                Vector3 center = new Vector3(anchor.x, 1.35f, 0f);
                _championCamera.transform.position =
                    center + new Vector3(0f, 0.34f, 5.8f);
                _championCamera.transform.rotation = Quaternion.LookRotation(
                    center - _championCamera.transform.position, Vector3.up);
            }
        }

        void UpdateChampionCamera()
        {
            if (_preview == null) return;

            if (_championCamera != null)
            {
                Vector3 anchor = _pedestal != null
                    ? _pedestal.position
                    : _preview.position;
                Vector3 center = new Vector3(anchor.x, 1.25f, 0f);
                Vector3 desired = center + new Vector3(0f, 0.34f, 5.8f);
                _championCamera.transform.position = desired;
                _championCamera.transform.rotation = Quaternion.LookRotation(
                    center - desired, Vector3.up);
            }

            if (_portraitCamera != null && _head != null)
            {
                float height = 0.6f;
                if (_headRenderer != null)
                    height = Mathf.Max(0.3f, _headRenderer.bounds.size.y);

                float fov = 26f;
                _portraitCamera.fieldOfView = fov;
                float distance = height * 1.45f /
                    (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
                distance = Mathf.Clamp(distance, 1f, 2.6f);

                Vector3 head = _head.position;
                Vector3 forward = _preview.forward;
                Vector3 position = head + forward * distance +
                    Vector3.up * (height * 0.08f);
                _portraitCamera.transform.position = position;
                _portraitCamera.transform.rotation = Quaternion.LookRotation(
                    head - position, Vector3.up);
            }
        }

        void PreparePlatform()
        {
            if (_pedestal == null) return;

            float x = _preview != null ? _preview.position.x : -1.7f;
            _pedestal.position = new Vector3(x, 0.275f, 0f);
            _pedestal.localScale = new Vector3(1.7f, 0.275f, 1.7f);

            if (_pedestalRenderer != null)
            {
                var material = _pedestalRenderer.material;
                var baseColor = new Color(0.17f, 0.21f, 0.28f, 1f);
                if (material.HasProperty("_BaseColor"))
                    material.SetColor("_BaseColor", baseColor);
                if (material.HasProperty("_Color"))
                    material.SetColor("_Color", baseColor);
                if (material.HasProperty("_Metallic"))
                    material.SetFloat("_Metallic", 0.05f);
                if (material.HasProperty("_Smoothness"))
                    material.SetFloat("_Smoothness", 0.24f);
            }

            CreatePlatformRing();
        }

        void CreatePlatformRing()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) return;

            var ringObject = new GameObject("PlatformRing");
            ringObject.transform.position = new Vector3(
                _pedestal != null ? _pedestal.position.x : -1.7f, 0.551f, 0f);

            _ringMesh = BuildRingMesh(0.862f, 0.895f, 96);
            ringObject.AddComponent<MeshFilter>().sharedMesh = _ringMesh;
            var ringRenderer = ringObject.AddComponent<MeshRenderer>();

            var material = new Material(shader) { name = "PlatformRingMat" };
            var glow = new Color(0.18f, 0.78f, 1f, 1f);
            if (material.HasProperty("_BaseColor"))
                material.SetColor("_BaseColor", glow);
            if (material.HasProperty("_Color"))
                material.SetColor("_Color", glow);
            if (material.HasProperty("_EmissionColor"))
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", glow * 1.15f);
            }

            _ringMaterial = material;
            ringRenderer.sharedMaterial = material;
        }

        static Mesh BuildRingMesh(float inner, float outer, int segments)
        {
            var vertices = new Vector3[segments * 2];
            var uvs = new Vector2[segments * 2];
            var triangles = new int[segments * 6];

            for (int i = 0; i < segments; i++)
            {
                float angle = i / (float)segments * Mathf.PI * 2f;
                float sin = Mathf.Sin(angle);
                float cos = Mathf.Cos(angle);

                vertices[i * 2] = new Vector3(cos * inner, 0f, sin * inner);
                vertices[i * 2 + 1] = new Vector3(cos * outer, 0f, sin * outer);
                uvs[i * 2] = new Vector2(i / (float)segments, 0f);
                uvs[i * 2 + 1] = new Vector2(i / (float)segments, 1f);

                int next = (i + 1) % segments;
                int triangle = i * 6;
                triangles[triangle] = i * 2;
                triangles[triangle + 1] = next * 2;
                triangles[triangle + 2] = i * 2 + 1;
                triangles[triangle + 3] = i * 2 + 1;
                triangles[triangle + 4] = next * 2;
                triangles[triangle + 5] = next * 2 + 1;
            }

            var mesh = new Mesh { name = "CaosPlatformRing" };
            mesh.vertices = vertices;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        void HideStagePiece(string pieceName)
        {
            var piece = GameObject.Find(pieceName);
            if (piece != null) piece.SetActive(false);
        }

        Texture2D MakeCircleTexture()
        {
            const int size = 64;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                name = "CaosLobbyCircle",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };

            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float distance = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(1f - distance);
                    alpha = alpha * alpha * (3f - 2f * alpha);
                    pixels[y * size + x] = new Color(1f, 1f, 1f, alpha);
                }
            }

            texture.SetPixels(pixels);
            texture.Apply();
            return texture;
        }
    }
}
