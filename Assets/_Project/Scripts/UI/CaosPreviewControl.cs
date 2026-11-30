using UnityEngine;
using UnityEngine.InputSystem;

namespace Caos.UI
{
    /// <summary>
    /// Control manual del muñeco de las pantallas del armazón. Sustituye al
    /// giro automático: arrastrar con el botón izquierdo gira, con el derecho
    /// desplaza; el mando usa el stick derecho para girar y el izquierdo para
    /// desplazar. Q/E giran y R devuelve la pose inicial.
    /// </summary>
    public sealed class CaosPreviewControl
    {
        const float PixelRotate = 0.42f;
        const float PixelMove = 0.008f;
        const float StickRotate = 150f;
        const float StickMove = 1.1f;
        const float KeyRotate = 100f;
        const float FaceLimitX = 0.35f;
        const float FaceLimitY = 0.28f;
        const float StageLimitX = 1.2f;
        const float StageLimitY = 0.9f;

        Transform _preview;
        Transform _head;
        Camera _camera;
        Vector3 _home;
        Vector3 _homeHead;
        Vector3 _homeForward;
        Quaternion _homeRotation;
        Vector2 _offset;
        float _yaw;
        bool _rotating;
        bool _moving;

        /// <summary>Rectángulo (coordenadas de referencia) donde se acepta el arrastre.</summary>
        public Rect Area { get; set; }

        /// <summary>Segunda zona válida, por ejemplo la miniatura de la cabecera.</summary>
        public Rect ExtraArea { get; set; }

        public float Scale { get; set; } = 1f;
        public float OffsetX { get; set; }
        public float OffsetY { get; set; }

        /// <summary>Cuando es cierto, la cámara sigue la cabeza para mostrar solo la cara.</summary>
        public bool FollowHead { get; set; }

        /// <summary>Límite de desplazamiento lateral en el escenario.</summary>
        public float StageMoveX { get; set; } = StageLimitX;

        /// <summary>Límite de desplazamiento vertical en el escenario.</summary>
        public float StageMoveY { get; set; } = StageLimitY;

        float LimitX => FollowHead ? FaceLimitX : StageMoveX;
        float LimitY => FollowHead ? FaceLimitY : StageMoveY;

        public void Configure(Transform preview, Camera camera, bool followHead)
        {
            _preview = preview;
            _camera = camera;
            FollowHead = followHead;

            if (_preview == null) return;

            _home = _preview.position;
            _homeRotation = _preview.rotation;
            _homeForward = _preview.forward;
            _yaw = _preview.eulerAngles.y;
            _offset = Vector2.zero;
            _rotating = false;
            _moving = false;
            _head = FindChild(_preview, "Head");
            _homeHead = _head != null
                ? _head.position
                : _preview.position + Vector3.up * 1.9f;
        }

        public void Tick(float delta)
        {
            if (_preview == null) return;

            ReadMouse();
            ReadKeyboard(delta);
            ReadGamepad(delta);
            Apply();
        }

        void ReadMouse()
        {
            var mouse = Mouse.current;
            if (mouse == null) return;

            Vector2 pixel = mouse.position.ReadValue();
            var imguiPoint = new Vector2(pixel.x, Screen.height - pixel.y);
            Vector2 reference = CaosShellUI.ToReference(
                imguiPoint, Scale, OffsetX, OffsetY);
            bool inside = (Area.width > 0f && Area.height > 0f && Area.Contains(reference)) ||
                          (ExtraArea.width > 0f && ExtraArea.height > 0f &&
                           ExtraArea.Contains(reference));

            if (mouse.leftButton.wasPressedThisFrame && inside) _rotating = true;
            if (mouse.leftButton.wasReleasedThisFrame) _rotating = false;
            if (mouse.rightButton.wasPressedThisFrame && inside) _moving = true;
            if (mouse.rightButton.wasReleasedThisFrame) _moving = false;

            Vector2 drag = mouse.delta.ReadValue() / Mathf.Max(0.01f, Scale);
            if (_rotating) _yaw += drag.x * PixelRotate;
            if (_moving)
            {
                _offset.x = Mathf.Clamp(_offset.x + drag.x * PixelMove,
                    -LimitX, LimitX);
                _offset.y = Mathf.Clamp(_offset.y + drag.y * PixelMove,
                    -LimitY, LimitY);
            }
        }

        void ReadKeyboard(float delta)
        {
            var keyboard = Keyboard.current;
            if (keyboard == null) return;

            if (keyboard.qKey.isPressed) _yaw -= KeyRotate * delta;
            if (keyboard.eKey.isPressed) _yaw += KeyRotate * delta;
            if (keyboard.rKey.wasPressedThisFrame) Reset();
        }

        void ReadGamepad(float delta)
        {
            var gamepad = Gamepad.current;
            if (gamepad == null) return;

            Vector2 look = gamepad.rightStick.ReadValue();
            _yaw += look.x * StickRotate * delta;

            Vector2 move = gamepad.leftStick.ReadValue();
            _offset.x = Mathf.Clamp(_offset.x + move.x * StickMove * delta, -LimitX, LimitX);
            _offset.y = Mathf.Clamp(_offset.y + move.y * StickMove * delta, -LimitY, LimitY);
        }

        void Apply()
        {
            Vector3 position = _home;
            position.x += _offset.x;
            position.y += _offset.y;
            _preview.position = position;

            Vector3 angles = _homeRotation.eulerAngles;
            if (FollowHead)
            {
                // En el retrato solo se muestra la cara: se permite girar un
                // poco, pero nunca dar la vuelta completa al personaje.
                float delta = Mathf.DeltaAngle(angles.y, _yaw);
                _yaw = angles.y + Mathf.Clamp(delta, -55f, 55f);
            }
            _preview.rotation = Quaternion.Euler(angles.x, _yaw, angles.z);

            if (FollowHead && _camera != null) FrameHead();
        }

        void FrameHead()
        {
            Vector3 head = _head != null
                ? _head.position
                : _preview.position + Vector3.up * 1.9f;

            float height = 0.6f;
            if (_head != null)
            {
                var renderer = _head.GetComponent<Renderer>();
                if (renderer != null) height = Mathf.Max(0.3f, renderer.bounds.size.y);
            }

            float fov = Mathf.Max(10f, _camera.fieldOfView);
            float distance = height * 1.45f /
                (2f * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
            distance = Mathf.Clamp(distance, 0.9f, 2.6f);

            // La cámara acompaña solo parte del desplazamiento: el movimiento
            // se ve en pantalla, pero la cara no sale del encuadre.
            Vector3 framed = _homeHead + (head - _homeHead) * 0.45f;
            Vector3 target = framed + _homeForward * distance;
            _camera.transform.position = target;
            _camera.transform.rotation =
                Quaternion.LookRotation(framed - target, Vector3.up);
        }

        public void Reset()
        {
            if (_preview == null) return;
            _yaw = _homeRotation.eulerAngles.y;
            _offset = Vector2.zero;
            Apply();
        }

        static Transform FindChild(Transform root, string name)
        {
            if (root == null) return null;
            if (root.name == name) return root;

            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChild(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }
    }
}
