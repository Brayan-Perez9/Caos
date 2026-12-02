using UnityEngine;

namespace Caos.UI
{
    /// <summary>
    /// Da vida al basamento del campeón: hace respirar las juntas de energía,
    /// la estrella y las luces del pedestal. No usa Animator ni assets.
    /// </summary>
    public class CaosPedestalGlow : MonoBehaviour
    {
        /// <summary>Altura de la cara superior del basamento del lobby.</summary>
        public const float StageTopY = 0.234f;

        /// <summary>Velocidad del pulso, en ciclos por segundo aproximados.</summary>
        public float PulseSpeed = 1.1f;

        Material _starMaterial;
        Color _starEmission;
        Material _seamMaterial;
        Color _seamEmission;
        Light[] _lights;
        float[] _baseIntensity;

        void Awake()
        {
            var star = transform.Find("StarEmblem/StarGold");
            if (star != null)
            {
                var renderer = star.GetComponent<Renderer>();
                if (renderer != null)
                {
                    _starMaterial = renderer.sharedMaterial;
                    if (_starMaterial != null &&
                        _starMaterial.HasProperty("_EmissionColor"))
                    {
                        _starEmission =
                            _starMaterial.GetColor("_EmissionColor");
                    }
                }
            }

            var seam = transform.Find("TreadGlow");
            if (seam != null)
            {
                var renderer = seam.GetComponent<Renderer>();
                if (renderer != null)
                {
                    _seamMaterial = renderer.sharedMaterial;
                    if (_seamMaterial != null &&
                        _seamMaterial.HasProperty("_EmissionColor"))
                    {
                        _seamEmission =
                            _seamMaterial.GetColor("_EmissionColor");
                    }
                }
            }

            _lights = GetComponentsInChildren<Light>(true);
            _baseIntensity = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++)
                _baseIntensity[i] = _lights[i].intensity;
        }

        void Update()
        {
            float time = Time.time * Mathf.Max(0.01f, PulseSpeed);

            if (_starMaterial != null)
            {
                float star = Mathf.PerlinNoise(time, 0.37f);
                _starMaterial.SetColor("_EmissionColor",
                    _starEmission * Mathf.Lerp(0.88f, 1.08f, star));
            }

            if (_seamMaterial != null)
            {
                float seam = Mathf.PerlinNoise(time * 1.6f + 5f, 0.71f);
                _seamMaterial.SetColor("_EmissionColor",
                    _seamEmission * Mathf.Lerp(0.82f, 1.06f, seam));
            }

            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] == null) continue;
                float noise = Mathf.PerlinNoise(
                    time * 1.3f + i * 7.3f, 0.5f);
                _lights[i].intensity =
                    _baseIntensity[i] * Mathf.Lerp(0.86f, 1.08f, noise);
            }
        }
    }
}
