using UnityEngine;

namespace Caos.Props
{
    /// <summary>
    /// Parpadeo orgánico del fuego morado de los braseros. Usa ruido Perlin
    /// para variar intensidad y rango de una Point Light sin tocar el color
    /// base #B042FF. No usa Animator ni Input legacy.
    /// </summary>
    [RequireComponent(typeof(Light))]
    [DisallowMultipleComponent]
    public sealed class CaosPurpleFireLight : MonoBehaviour
    {
        [SerializeField] float baseIntensity = 2.0f;
        [SerializeField] float intensityVariation = 0.35f;
        [SerializeField] float baseRange = 2.2f;
        [SerializeField] float rangeVariation = 0.22f;
        [SerializeField] float flickerSpeed = 3.4f;

        Light _light;
        float _seed;

        void Awake()
        {
            _light = GetComponent<Light>();
            _light.type = LightType.Point;
            _light.color = new Color32(0xB0, 0x42, 0xFF, 0xFF);
            _light.shadows = LightShadows.None;
            _seed = Mathf.Abs(GetInstanceID() % 1000) * 0.013f;
            Apply(0.5f);
        }

        void Update()
        {
            float t = Time.unscaledTime * flickerSpeed + _seed;
            float noise = Mathf.PerlinNoise(t, 0.37f);
            Apply(noise);
        }

        void Apply(float noise)
        {
            if (_light == null) return;
            float intensity = baseIntensity +
                (noise - 0.5f) * 2f * intensityVariation;
            float range = baseRange + (noise - 0.5f) * 2f * rangeVariation;
            _light.intensity = Mathf.Max(0.01f, intensity);
            _light.range = Mathf.Max(0.2f, range);
        }

        void OnValidate()
        {
            if (baseIntensity < 0.01f) baseIntensity = 0.01f;
            if (baseRange < 0.2f) baseRange = 0.2f;
            if (flickerSpeed < 0.01f) flickerSpeed = 0.01f;
        }
    }
}
