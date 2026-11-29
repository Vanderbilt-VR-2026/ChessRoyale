using UnityEngine;

namespace ChessRoyale.Home
{
    /// <summary>Breathing glow for the target squares, light shafts and candle halos (no material instances created).</summary>
    public sealed class HomepagePulse : MonoBehaviour
    {
        [SerializeField] private Renderer target;
        [SerializeField] private Color color = Color.white;
        [SerializeField] private float minIntensity = 0.5f;
        [SerializeField] private float maxIntensity = 1f;
        [SerializeField] private float speed = 1.5f;
        [SerializeField] private float phase;
        [SerializeField] private bool faceCamera;

        private MaterialPropertyBlock block;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        public void Configure(Renderer renderer, Color tint, float min, float max, float pulseSpeed, float pulsePhase, bool billboard)
        {
            target = renderer;
            color = tint;
            minIntensity = min;
            maxIntensity = max;
            speed = pulseSpeed;
            phase = pulsePhase;
            faceCamera = billboard;
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            if (target == null)
                target = GetComponent<Renderer>();
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            float wave = 0.5f + 0.5f * Mathf.Sin(Time.time * speed + phase);
            float intensity = Mathf.Lerp(minIntensity, maxIntensity, wave);
            Color tinted = new Color(color.r * intensity, color.g * intensity, color.b * intensity, color.a);
            target.GetPropertyBlock(block);
            block.SetColor(BaseColor, tinted);
            target.SetPropertyBlock(block);

            if (faceCamera && Camera.main != null)
                transform.rotation = Quaternion.LookRotation(transform.position - Camera.main.transform.position);
        }
    }
}
