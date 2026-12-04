using UnityEngine;

namespace ChessRoyale.Home
{
    /// <summary>Slow pendulum sway for the chandelier and hanging banners.</summary>
    public sealed class HomepageSway : MonoBehaviour
    {
        [SerializeField] private float degrees = 1.2f;
        [SerializeField] private float speed = 0.5f;
        [SerializeField] private float phase;

        private Quaternion baseRotation;

        public void Configure(float swayDegrees, float swaySpeed, float swayPhase)
        {
            degrees = swayDegrees;
            speed = swaySpeed;
            phase = swayPhase;
        }

        private void Awake()
        {
            baseRotation = transform.localRotation;
        }

        private void Update()
        {
            float t = Time.time * speed + phase;
            transform.localRotation = baseRotation * Quaternion.Euler(Mathf.Sin(t) * degrees, 0f, Mathf.Cos(t * 0.83f) * degrees);
        }
    }
}
