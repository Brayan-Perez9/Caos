using UnityEngine;

namespace Caos.UI
{
    /// <summary>
    /// Da vida al pedestal del campeón: gira el círculo de runas y hace
    /// parpadear las velas de los candelabros. No usa Animator ni assets.
    /// </summary>
    public class CaosPedestalGlow : MonoBehaviour
    {
        /// <summary>Grados por segundo del círculo de runas.</summary>
        public float SpinSpeed = 7f;

        Transform _runeCircle;
        Light[] _lights;
        float[] _baseIntensity;

        void Awake()
        {
            _runeCircle = transform.Find("RuneCircle");

            _lights = GetComponentsInChildren<Light>(true);
            _baseIntensity = new float[_lights.Length];
            for (int i = 0; i < _lights.Length; i++)
                _baseIntensity[i] = _lights[i].intensity;
        }

        void Update()
        {
            if (_runeCircle != null)
                _runeCircle.Rotate(0f, SpinSpeed * Time.deltaTime, 0f,
                    Space.Self);

            for (int i = 0; i < _lights.Length; i++)
            {
                if (_lights[i] == null) continue;
                float noise = Mathf.PerlinNoise(Time.time * 2.4f + i * 7.3f, 0.5f);
                _lights[i].intensity =
                    _baseIntensity[i] * Mathf.Lerp(0.78f, 1.12f, noise);
            }
        }
    }
}
