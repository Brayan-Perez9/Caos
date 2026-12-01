using UnityEngine;
using UnityEngine.InputSystem;
using Caos.Net;

namespace Caos.Player
{
    /// <summary>
    /// Emotes del jugador: al pulsar el ratón con el menú cerrado se abre una
    /// rueda con cuatro opciones que se elige con el ratón; el emote elegido
    /// se proyecta como un efecto luminoso sobre la cabeza del personaje.
    /// El ratón se lee con el Input System (Mouse.current) y no se toca el
    /// Input Manager legacy. Sin Animator ni assets: el efecto se hace con una
    /// esfera emissiva en tiempo de ejecución.
    /// </summary>
    public class CaosEmoteSystem : MonoBehaviour
    {
        public enum Emote
        {
            Cheer = 0,
            Salute = 1,
            Laugh = 2,
            Sad = 3,
        }

        /// <summary>Las cuatro opciones del menú de emotes.</summary>
        public static readonly string[] Labels =
        {
            "FELIZ", "SALUDO", "RISA", "LLORO",
        };

        const float MarkerRise = 3.2f;
        const float MarkerLife = 1.6f;
        const float MarkerScale = 0.16f;
        const float EmoteEmission = 2.4f;

        Transform _anchor;
        Transform _head;
        bool _open;

        GameObject _marker;
        Renderer _markerRenderer;
        Material _markerMaterial;
        Color _markerColor;
        float _markerT;

        Texture2D _background;
        GUIStyle _panelStyle;
        GUIStyle _buttonStyle;
        float _uiScale = -1f;

        void Awake()
        {
            _anchor = transform;
            _head = FindChild(transform, "Head");

            _background = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            _background.SetPixels(new Color[] { new Color(0.035f, 0.05f, 0.09f, 1f) });
            _background.Apply();

            _panelStyle = new GUIStyle(GUI.skin.box)
            {
                normal = new GUIStyleState { background = _background },
                border = new RectOffset(16, 16, 16, 16),
            };

            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = 26,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                normal = new GUIStyleState
                {
                    background = _background,
                    textColor = new Color(0.95f, 0.95f, 0.98f, 1f),
                },
                hover = new GUIStyleState
                {
                    background = _background,
                    textColor = Color.white,
                },
            };
        }

        void Update()
        {
            // No se abre el menú mientras haya pausa o pantalla de carga.
            if (Time.timeScale <= 0f)
            {
                Debug.Log("[Caos] Emote: update bloqueado (Time.timeScale <= 0).");
                return;
            }

            var controller = GetComponent<PlayerController>();
            if (controller != null && !controller.InputEnabled)
            {
                Debug.Log("[Caos] Emote: update bloqueado (PlayerController.InputEnabled = false).");
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                Debug.Log("[Caos] Emote: Escape -> cerrar menú.");
                _open = false;
            }
            else if (!_open && Mouse.current != null &&
                Mouse.current.leftButton.wasPressedThisFrame)
            {
                Debug.Log("[Caos] Emote: ratón -> abrir menú.");
                _open = true;
            }

            // Ratón 1 / 2 / 3 / 4 disparan directamente los bailes del personaje
            // cuando el menú de emotes está cerrado.
            if (!_open && Keyboard.current != null)
            {
                if (Keyboard.current.digit1Key.wasPressedThisFrame)
                {
                    Debug.Log("[Caos] Emote: tecla 1 -> Cheer.");
                    Play(Emote.Cheer);
                }
                else if (Keyboard.current.digit2Key.wasPressedThisFrame)
                {
                    Debug.Log("[Caos] Emote: tecla 2 -> Salute.");
                    Play(Emote.Salute);
                }
                else if (Keyboard.current.digit3Key.wasPressedThisFrame)
                {
                    Debug.Log("[Caos] Emote: tecla 3 -> Laugh.");
                    Play(Emote.Laugh);
                }
                else if (Keyboard.current.digit4Key.wasPressedThisFrame)
                {
                    Debug.Log("[Caos] Emote: tecla 4 -> Sad.");
                    Play(Emote.Sad);
                }
            }

            if (_marker != null)
            {
                _markerT += Time.deltaTime;
                _marker.transform.localPosition = Vector3.up *
                    Mathf.Min(_markerT * MarkerRise, MarkerRise);

                float alpha = Mathf.Lerp(1f, 0f, _markerT / MarkerLife);
                _markerRenderer.material.SetColor("_BaseColor",
                    new Color(_markerColor.r, _markerColor.g, _markerColor.b, alpha));
                _markerRenderer.material.SetColor("_EmissionColor",
                    _markerColor * Mathf.Lerp(0.6f, EmoteEmission, 1f - alpha));

                if (_markerT >= MarkerLife)
                {
                    Debug.Log("[Caos] Emote: marcador terminó su vida.");
                    Destroy(_marker);
                    _marker = null;
                    _markerRenderer = null;
                    _markerMaterial = null;
                }
            }
        }

        void OnGUI()
        {
            if (!_open) return;

            float scale = UiScale();
            EnsureStyles(scale);

            float width = 470f * scale;
            float height = 380f * scale;
            var panel = new Rect(
                (Screen.width - width) * 0.5f,
                Screen.height - height - 40f * scale,
                width, height);
            GUI.Box(panel, GUIContent.none, _panelStyle);

            float padding = 26f * scale;
            float gap = 16f * scale;
            float buttonHeight = (height - padding * 2f - gap * (Labels.Length - 1)) /
                Labels.Length;

            for (int i = 0; i < Labels.Length; i++)
            {
                var rect = new Rect(
                    panel.x + padding,
                    panel.y + padding + i * (buttonHeight + gap),
                    width - padding * 2f, buttonHeight);
                if (GUI.Button(rect, new GUIContent(Labels[i], Labels[i]), _buttonStyle))
                {
                    Play((Emote)i);
                }
            }
        }

        /// <summary>Dispara el emote elegido: el efecto sube desde la cabeza.</summary>
        public void Play(Emote emote)
        {
            _open = false;
            Debug.Log($"[Caos] Emote: Play -> {emote} (menu cerrado).");

            if (_marker == null)
            {
                Debug.Log("[Caos] Emote: creando marcador de efecto.");
                _marker = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                _marker.name = "EmoteFx";
                _marker.transform.SetParent(_anchor, false);
                _marker.transform.localScale = Vector3.one * MarkerScale;
                var collider = _marker.GetComponent<Collider>();
                if (collider != null) Object.Destroy(collider);

                _markerRenderer = _marker.GetComponent<Renderer>();
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) shader = Shader.Find("Standard");
                _markerMaterial = new Material(shader) { name = "EmoteFxMat" };
                _markerRenderer.sharedMaterial = _markerMaterial;
            }

            Color color = EmoteColor(emote);
            _markerColor = color;
            _markerT = 0f;
            _marker.transform.localPosition = HeadPosition +
                Vector3.up * Mathf.Max(0.05f, HeadHeight * 0.75f);
            _markerRenderer.material.SetColor("_BaseColor", color);
            _markerRenderer.material.SetColor("_EmissionColor", color * EmoteEmission);
        }

        static Color EmoteColor(Emote emote)
        {
            switch (emote)
            {
                case Emote.Cheer: return new Color(1f, 0.90f, 0.30f, 1f);
                case Emote.Salute: return new Color(0.30f, 0.85f, 1f, 1f);
                case Emote.Laugh: return new Color(1f, 0.55f, 0.85f, 1f);
                default: return new Color(0.55f, 0.65f, 1f, 1f);
            }
        }

        void EnsureStyles(float scale)
        {
            if (_panelStyle != null && Mathf.Abs(_uiScale - scale) < 0.001f) return;
            _uiScale = scale;

            _buttonStyle.fontSize = Mathf.Max(12, (int)Mathf.RoundToInt(26f * scale));
        }

        float UiScale() => Mathf.Clamp(Mathf.Min(Screen.width / 1920f, Screen.height / 1080f), 0.8f, 1.5f);

        static Transform FindChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                if (child.name == name) return child;
                Transform found = FindChild(child, name);
                if (found != null) return found;
            }
            return null;
        }

        Vector3 HeadPosition
        {
            get
            {
                float height = 0.55f;
                if (_head != null)
                {
                    var renderer = _head.GetComponent<Renderer>();
                    if (renderer != null) height = Mathf.Max(0.3f, renderer.bounds.size.y);
                }

                Vector3 origin = _head != null ? _head.position : _anchor.position;
                return origin + Vector3.up * height * 0.8f;
            }
        }

        float HeadHeight
        {
            get
            {
                float height = 0.55f;
                if (_head != null)
                {
                    var renderer = _head.GetComponent<Renderer>();
                    if (renderer != null) height = Mathf.Max(0.3f, renderer.bounds.size.y);
                }
                return height;
            }
        }
    }
}
