using UnityEngine;

namespace Caos.Props
{
    /// <summary>
    /// Pulso suave de las runas cian del pedestal. Mantiene la emisión en HDR
    /// y la anima con un seno lento para que el brillo respire sin cambiar el
    /// material compartido (usa MaterialPropertyBlock). No usa Animator ni
    /// Input legacy.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RunePulse : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Renderer runeRenderer;
        [SerializeField] Color glowColor = new Color(0.16f, 1.55f, 2.15f, 1f);
        [SerializeField] float minIntensity = 0.85f;
        [SerializeField] float maxIntensity = 1.45f;
        [SerializeField] float pulseSpeed = 1.35f;
        [SerializeField] float phase = 0f;

        MaterialPropertyBlock _block;

        /// <summary>Asigna el renderer y el color HDR de la emisión.</summary>
        public void Configure(Renderer renderer, Color emissionColor)
        {
            runeRenderer = renderer;
            glowColor = emissionColor;
            Apply(Mathf.Lerp(minIntensity, maxIntensity, 0.5f));
        }

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (runeRenderer == null)
                runeRenderer = GetComponentInChildren<Renderer>(true);
            Apply(Mathf.Lerp(minIntensity, maxIntensity, 0.5f));
        }

        void Update()
        {
            // unscaledTime: el pulso sigue vivo aunque el lobby esté en pausa.
            float wave = 0.5f + 0.5f * Mathf.Sin(
                Time.unscaledTime * pulseSpeed + phase);
            Apply(Mathf.Lerp(minIntensity, maxIntensity, wave));
        }

        void OnValidate()
        {
            if (pulseSpeed < 0.01f) pulseSpeed = 0.01f;
            if (maxIntensity < minIntensity) maxIntensity = minIntensity;
        }

        void Apply(float intensity)
        {
            if (runeRenderer == null) return;
            if (_block == null) _block = new MaterialPropertyBlock();

            Color emission = glowColor * intensity;
            emission.a = 1f;
            _block.SetColor(EmissionColorId, emission);
            runeRenderer.SetPropertyBlock(_block);
        }
    }
}
