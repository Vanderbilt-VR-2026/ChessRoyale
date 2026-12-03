using UnityEngine;

namespace ChessRoyale.Home
{
    /// <summary>Candle flame flicker: wobbles a point light and squashes the flame mesh.</summary>
    public sealed class HomepageFlicker : MonoBehaviour
    {
        [SerializeField] private Light flameLight;
        [SerializeField] private Transform flame;
        [SerializeField] private float baseIntensity = 2f;
        [SerializeField] private float amount = 0.25f;
        [SerializeField] private float seed;

        private Vector3 flameScale;

        public void Configure(Light light, Transform flameMesh, float intensity)
        {
            flameLight = light;
            flame = flameMesh;
            baseIntensity = intensity;
            seed = Random.value * 100f;
        }

        private void Awake()
        {
            if (flame != null)
                flameScale = flame.localScale;
        }

        private void Update()
        {
            float noise = Mathf.PerlinNoise(Time.time * 6f + seed, seed) * 2f - 1f;
            float slow = Mathf.PerlinNoise(Time.time * 1.3f, seed + 7f) * 2f - 1f;
            float flicker = 1f + (noise * 0.6f + slow * 0.4f) * amount;
            if (flameLight != null)
                flameLight.intensity = baseIntensity * flicker;
            if (flame != null)
                flame.localScale = new Vector3(flameScale.x * (2f - flicker), flameScale.y * flicker, flameScale.z * (2f - flicker));
        }
    }
}
