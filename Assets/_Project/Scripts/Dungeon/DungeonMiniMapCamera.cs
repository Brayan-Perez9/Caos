using UnityEngine;
using UnityEngine.InputSystem;

namespace Caos.Dungeon
{
    /// <summary>
    /// Cámara cenital que renderiza la mazmorra real (mallas, materiales,
    /// jugador, monstruos y puertas) a una textura para el minimapa del HUD.
    /// No añade colliders, no usa Animator y respeta Input System.
    /// </summary>
    public class DungeonMiniMapCamera : MonoBehaviour
    {
        /// <summary>Capa del techo de cueva: la cámara del mapa la excluye para ver el interior.</summary>
        public const int CeilingLayer = 8;

        const int TextureWidth = 640;
        const int TextureHeight = 360;
        const int UiLayer = 5;
        const float MinZoom = 0.35f;
        const float MaxZoom = 2.2f;

        static Rect _panelRect;
        static bool _hasPanelRect;
        static bool _panelLogged;

        DungeonDirector _director;
        Camera _camera;
        RenderTexture _texture;
        bool _wholeDungeon;
        bool _logged;
        Vector3 _lastLoggedPosition;
        float _lastMoveLog;
        float _zoom = 1f;
        float _wheelDelta;

        public Texture Texture => _texture;
        public bool WholeDungeon => _wholeDungeon;
        public string ModeLabel => _wholeDungeon ? "TODO" : "SALA";
        public int ZoomPercent => Mathf.RoundToInt(_zoom * 100f);

        /// <summary>Alterna entre vista de sala y vista completa de la mazmorra.</summary>
        public void ToggleZoom()
        {
            _wholeDungeon = !_wholeDungeon;
            Debug.Log($"[Caos] Zoom del mapa real: {ModeLabel} {ZoomPercent}%");
        }

        /// <summary>Acerca el mapa un paso (botón + o rueda hacia delante).</summary>
        public void ZoomIn() => ChangeZoom(-0.18f, "+");

        /// <summary>Aleja el mapa un paso (botón - o rueda hacia atrás).</summary>
        public void ZoomOut() => ChangeZoom(0.18f, "-");

        void ChangeZoom(float delta, string source)
        {
            float previous = _zoom;
            _zoom = Mathf.Clamp(_zoom + delta, MinZoom, MaxZoom);
            if (Mathf.Abs(previous - _zoom) < 0.001f) return;
            Debug.Log($"[Caos] Zoom del mapa real ({source}): {ModeLabel} {ZoomPercent}%");
        }

        /// <summary>El HUD publica el rect del panel para detectar la rueda sobre él.</summary>
        public static void SetPanelRect(Rect rect)
        {
            _panelRect = rect;
            _hasPanelRect = rect.width > 0f && rect.height > 0f;
            if (!_panelLogged)
            {
                Debug.Log("[Caos] Mapa real: rueda sobre el panel o botones +/- ajustan el zoom.");
                _panelLogged = true;
            }
        }

        public static void ClearPanelRect()
        {
            _hasPanelRect = false;
            _panelRect = default;
        }

        /// <summary>
        /// Comprueba la posición de Input System (origen abajo-izquierda) contra
        /// el panel publicado por el HUD (origen arriba-izquierda).
        /// </summary>
        public static bool IsPointerOverPanel(Vector2 inputPosition)
        {
            if (!_hasPanelRect || Screen.height <= 0) return false;
            var guiPoint = new Vector2(inputPosition.x, Screen.height - inputPosition.y);
            return _panelRect.Contains(guiPoint);
        }

        /// <summary>Crea (o reutiliza) la minicámara ligada al director.</summary>
        public static DungeonMiniMapCamera Ensure(DungeonDirector director)
        {
            if (director == null) return null;

            DungeonMiniMapCamera existing = director.GetComponent<DungeonMiniMapCamera>();
            if (existing != null) return existing;

            var holder = new GameObject("DungeonMiniMap");
            holder.transform.SetParent(director.transform, false);
            DungeonMiniMapCamera map = holder.AddComponent<DungeonMiniMapCamera>();
            map._director = director;
            map.Build();
            return map;
        }

        void Build()
        {
            _texture = new RenderTexture(TextureWidth, TextureHeight, 16,
                RenderTextureFormat.ARGB32)
            {
                name = "Caos Dungeon MiniMap",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                useMipMap = false,
                autoGenerateMips = false,
            };
            _texture.Create();

            var renderObject = new GameObject("MiniMapRenderCamera");
            renderObject.transform.SetParent(transform, false);
            renderObject.transform.rotation = Quaternion.Euler(90f, 0f, 0f);

            _camera = renderObject.AddComponent<Camera>();
            _camera.targetTexture = _texture;
            _camera.orthographic = true;
            _camera.orthographicSize = 22f;
            _camera.nearClipPlane = 0.1f;
            _camera.farClipPlane = 1200f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = new Color(0.02f, 0.04f, 0.07f, 1f);
            _camera.cullingMask = ~( (1 << UiLayer) | (1 << CeilingLayer) );
            _camera.allowHDR = false;
            _camera.allowMSAA = false;
            _camera.useOcclusionCulling = false;
            _camera.depth = -10f;

            Debug.Log($"[Caos] Minicamara real de mazmorra: {TextureWidth}x{TextureHeight}, " +
                "M alterna SALA/TODO, rueda y +/- ajustan el zoom.");
        }

        void Update()
        {
            if (_camera == null || _director == null) return;

            if (Keyboard.current != null && Keyboard.current.mKey.wasPressedThisFrame)
                ToggleZoom();

            var mouse = Mouse.current;
            if (mouse != null && IsPointerOverPanel(mouse.position.ReadValue()))
            {
                // Input System entrega la rueda en unidades pequeñas; acumular
                // evita pasos diminutos y da un salto por cada giro del ratón.
                _wheelDelta += mouse.scroll.ReadValue().y;
                if (Mathf.Abs(_wheelDelta) >= 0.5f)
                {
                    ChangeZoom(_wheelDelta > 0f ? -0.18f : 0.18f, "rueda");
                    _wheelDelta = 0f;
                }
            }
            else
            {
                _wheelDelta = 0f;
            }

            UpdateCamera();
        }

        void LateUpdate() => UpdateCamera();

        void UpdateCamera()
        {
            DungeonRoom[] rooms = _director.Rooms;
            if (rooms == null || rooms.Length == 0) return;

            Vector3 target;
            Vector3 focus = Vector3.zero;
            float size;

            if (_wholeDungeon)
            {
                float minZ = rooms[0].Center.z - rooms[0].Radius;
                float maxZ = rooms[rooms.Length - 1].Center.z + rooms[rooms.Length - 1].Radius;
                target = new Vector3(0f, 420f, (minZ + maxZ) * 0.5f);
                size = Mathf.Max(22f, (maxZ - minZ) * 0.52f);
            }
            else
            {
                DungeonRoom room = _director.CurrentRoom;
                if (room == null) return;

                focus = _director.Player != null
                    ? _director.Player.transform.position
                    : room.Center;

                // Sigue al personaje dentro de la sala, sin perder el encuadre
                // del tablero cuando se acerca a una puerta o a un atajo.
                float z = Mathf.Clamp(focus.z,
                    room.Center.z - room.Radius * 0.65f,
                    room.Center.z + room.Radius * 0.65f);
                target = new Vector3(0f, room.Center.y + 140f, z);
                size = Mathf.Max(18f, room.Radius + 6f);
            }

            size = Mathf.Clamp(size * _zoom, 8f, 260f);

            float positionBlend = 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime);
            float sizeBlend = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
            _camera.transform.position = Vector3.Lerp(_camera.transform.position, target, positionBlend);
            _camera.orthographicSize = Mathf.Lerp(_camera.orthographicSize, size, sizeBlend);

            if (!_logged)
            {
                Debug.Log($"[Caos] Mapa real siguiendo al jugador: {rooms.Length} salas, " +
                    $"zoom inicial {ModeLabel}, texturas y monstruos incluidos.");
                _logged = true;
            }

            if (!_wholeDungeon && _director.Player != null &&
                Time.unscaledTime - _lastMoveLog > 4f &&
                Vector3.Distance(_lastLoggedPosition, focus) > 1.5f)
            {
                Debug.Log($"[Caos] Mapa real en tiempo real: jugador " +
                    $"x={focus.x:0.0} z={focus.z:0.0} · cámara z={target.z:0.0}");
                _lastLoggedPosition = focus;
                _lastMoveLog = Time.unscaledTime;
            }
        }

        void OnDestroy()
        {
            ClearPanelRect();
            if (_texture == null) return;
            _texture.Release();
            Destroy(_texture);
        }
    }
}
