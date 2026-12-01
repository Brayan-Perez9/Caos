using System;
using UnityEngine;

namespace Caos.Props
{
    /// <summary>
    /// Pulso suave de las runas celestes del pedestal. Modifica _EmissionColor
    /// mediante MaterialPropertyBlock para no compartir Mutaciones entre
    /// instancias del prefab. No lee Input legacy y no depende de Animator.
    /// </summary>
    public sealed class CaosPedestalRunes : MonoBehaviour
    {
        static readonly int EmissionColorId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Renderer[] runeRenderers = Array.Empty<Renderer>();
        [SerializeField] Color glowColor = new Color(0.14f, 0.86f, 1f, 1f);
        [SerializeField] float minIntensity = 0.75f;
        [SerializeField] float maxIntensity = 2.35f;
        [SerializeField] float pulseSpeed = 1.7f;

        MaterialPropertyBlock _block;

        /// <summary>Asigna explícitamente los renderers que deben pulsar.</summary>
        public void Configure(Renderer[] renderers)
        {
            runeRenderers = renderers ?? Array.Empty<Renderer>();
            Apply(Mathf.Lerp(minIntensity, maxIntensity, 0.5f));
        }

        void Awake()
        {
            _block = new MaterialPropertyBlock();
            if (runeRenderers == null || runeRenderers.Length == 0)
                CollectRuneRenderers();

            Apply(Mathf.Lerp(minIntensity, maxIntensity, 0.5f));
        }

        void Update()
        {
            // Tiempo sin escalar: el brillo sigue vivo aunque el juego esté en pausa.
            float wave = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * pulseSpeed);
            Apply(Mathf.Lerp(minIntensity, maxIntensity, wave));
        }

        void CollectRuneRenderers()
        {
            var found = new System.Collections.Generic.List<Renderer>();
            Renderer[] all = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Material[] materials = all[i].sharedMaterials;
                for (int j = 0; j < materials.Length; j++)
                {
                    if (materials[j] != null &&
                        materials[j].name.IndexOf("Rune", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        found.Add(all[i]);
                        break;
                    }
                }
            }
            runeRenderers = found.ToArray();
        }

        void Apply(float intensity)
        {
            if (_block == null) _block = new MaterialPropertyBlock();
            if (runeRenderers == null) return;

            Color emission = glowColor * intensity;
            emission.a = 1f;
            _block.SetColor(EmissionColorId, emission);

            for (int i = 0; i < runeRenderers.Length; i++)
            {
                if (runeRenderers[i] != null)
                    runeRenderers[i].SetPropertyBlock(_block);
            }
        }
    }
}
