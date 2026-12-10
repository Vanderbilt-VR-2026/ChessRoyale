using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessRoyale
{
    // Holds a render-only copy of the victim until impact, then scatters debris over the board.
    public sealed class ChessCaptureEffect : MonoBehaviour
    {
        private const float DebrisLifetime = 2.5f;
        private const float DebrisFadeDuration = 0.32f;
        private const float HapticDuration = 0.18f;
        private const float HapticAmplitude = 0.65f;
        private const float HapticCoalesceWindow = 0.1f;
        private static float nextHapticTime;
        private readonly List<Mesh> ownedMeshes = new List<Mesh>();
        private readonly List<Shard> shards = new List<Shard>();
        private GameObject ghost;
        private Bounds bounds;
        private Material debrisMaterial;
        private Material flashMaterial;
        private Color debrisColor = Color.white;
        private Material stoneSurface;
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");

        internal Vector3 ImpactPoint => bounds.center;
        private float floor;
        private float elapsed;
        private bool impacted;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHapticGate()
        {
            nextHapticTime = 0f;
        }

        private struct Shard
        {
            public Transform Transform;
            public Vector3 Origin;
            public Vector3 Velocity;
            public Vector3 Axis;
            public Vector3 Scale;
        }

        public static ChessCaptureEffect Hold(Transform piece, Vector3 restingPosition)
        {
            var root = new GameObject("Chess Capture Effect");
            root.transform.SetParent(piece.parent, false);
            root.transform.SetPositionAndRotation(piece.position, Quaternion.identity);
            var effect = root.AddComponent<ChessCaptureEffect>();
            effect.ghost = new GameObject("Captured Piece");
            effect.ghost.transform.SetParent(root.transform, false);
            effect.bounds = new Bounds(piece.position, Vector3.zero);
            var properties = new MaterialPropertyBlock();

            foreach (Renderer source in piece.GetComponentsInChildren<Renderer>())
            {
                if (!source.enabled || source.forceRenderingOff)
                    continue;

                Mesh mesh = null;
                if (source is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    effect.ownedMeshes.Add(mesh);
                }
                else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
                {
                    mesh = filter.sharedMesh;
                }

                if (mesh == null)
                    continue;

                var visual = new GameObject(source.name);
                visual.layer = source.gameObject.layer;
                visual.transform.SetParent(source.transform, false);
                visual.transform.SetParent(effect.ghost.transform, true);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = visual.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = source.shadowCastingMode;
                renderer.receiveShadows = source.receiveShadows;
                source.GetPropertyBlock(properties);
                renderer.SetPropertyBlock(properties);

                if (effect.ghost.transform.childCount == 1)
                {
                    effect.bounds = source.bounds;
                    Material material = source.sharedMaterial;
                    if (material != null && material.HasProperty(BaseColor))
                        effect.debrisColor = material.GetColor(BaseColor);
                }
                else
                {
                    effect.bounds.Encapsulate(source.bounds);
                }

                foreach (Material material in renderer.sharedMaterials)
                {
                    if (material != null && (material.name == "Ivory" || material.name == "Slate"))
                    {
                        effect.stoneSurface = material;
                        effect.debrisColor = material.GetColor(BaseColor);
                        break;
                    }
                }
            }

            effect.bounds.center += restingPosition - root.transform.position;
            root.transform.position = restingPosition;
            effect.floor = effect.bounds.min.y;
            return effect;
        }

        public void Impact(Vector3 direction, bool playSound)
        {
            if (impacted)
                return;

            impacted = true;
            ghost.SetActive(false);
            if (playSound)
                ChessAudio.PlayAt(ChessSfx.Capture, bounds.center);
            PlayCaptureHaptic();

            Material source = stoneSurface != null ? stoneSurface : Resources.Load<Material>("PalaceChess/Ivory");
            if (source == null || bounds.size.sqrMagnitude < 0.0001f)
                return;

            debrisMaterial = new Material(source);
            debrisMaterial.SetFloat("_Surface", 1f);
            debrisMaterial.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            debrisMaterial.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            debrisMaterial.SetFloat("_ZWrite", 0f);
            debrisMaterial.SetOverrideTag("RenderType", "Transparent");
            debrisMaterial.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            debrisMaterial.renderQueue = (int)RenderQueue.Transparent;
            CreateRainbowFlash();
            Mesh mesh = CreateShardMesh();
            ownedMeshes.Add(mesh);
            float height = bounds.size.y;
            for (int i = 0; i < 16; i++)
            {
                var fragment = new GameObject("Chess Fragment");
                fragment.transform.SetParent(transform, false);
                fragment.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = fragment.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = debrisMaterial;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                Vector3 offset = Random.insideUnitSphere;
                Vector3 outward = new Vector3(offset.x, 0f, offset.z);
                float size = Random.Range(0.09f, 0.19f) * height;
                shards.Add(new Shard
                {
                    Transform = fragment.transform,
                    Origin = bounds.center + Vector3.Scale(bounds.extents * 0.8f, offset),
                    Velocity = height * (outward * 1.1f + direction * 0.5f + Vector3.up * Random.Range(0.65f, 1.6f)),
                    Axis = Random.onUnitSphere,
                    Scale = new Vector3(size, size * Random.Range(0.6f, 1.45f), size)
                });
            }

            UpdateDebris(0f);
        }

        private void CreateRainbowFlash()
        {
            Shader shader = Resources.Load<Shader>("ChessCaptureGlow");
            if (shader == null)
                return;

            flashMaterial = new Material(shader);
            flashMaterial.SetFloat("_Particle", 1f);
            GameObject host = new GameObject("Capture Rainbow Flash");
            host.transform.SetParent(transform, false);
            host.transform.position = bounds.center;
            ParticleSystem particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float size = Mathf.Max(bounds.size.magnitude, 0.05f);
            ParticleSystem.MainModule main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.3f;
            main.maxParticles = 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.22f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 2.2f, size * 3f);
            main.startColor = new ParticleSystem.MinMaxGradient(Rainbow());
            ParticleSystem.EmissionModule emission = particles.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = particles.shape;
            shape.enabled = false;
            ParticleSystem.SizeOverLifetimeModule scale = particles.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.2f));
            ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
            color.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            ParticleSystemRenderer renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = flashMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            particles.Emit(3);
        }

        private static Gradient Rainbow()
        {
            Gradient rainbow = new Gradient();
            rainbow.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1f, 0.25f, 0.35f), 0f),
                    new GradientColorKey(new Color(1f, 0.85f, 0.2f), 0.25f),
                    new GradientColorKey(new Color(0.3f, 1f, 0.5f), 0.5f),
                    new GradientColorKey(new Color(0.25f, 0.8f, 1f), 0.75f),
                    new GradientColorKey(new Color(0.8f, 0.35f, 1f), 1f),
                },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
            return rainbow;
        }

        // A single duration-based command replaces per-frame impulses. Captures resolved in the
        // same Chaos batch share this pulse instead of stacking multiple controller commands.
        private static void PlayCaptureHaptic()
        {
            float now = Time.unscaledTime;
            if (now < nextHapticTime)
                return;

            nextHapticTime = now + HapticCoalesceWindow;
            RumbleNode(UnityEngine.XR.XRNode.LeftHand);
            RumbleNode(UnityEngine.XR.XRNode.RightHand);
        }

        private static void RumbleNode(UnityEngine.XR.XRNode node)
        {
            UnityEngine.XR.InputDevice device = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(node);
            if (device.isValid)
                device.SendHapticImpulse(0, HapticAmplitude, HapticDuration);
        }

        private void UpdateDebris(float time)
        {
            float gravity = Mathf.Max(3f, bounds.size.y * 9f);
            float fade = Mathf.SmoothStep(1f, 0f,
                Mathf.InverseLerp(DebrisLifetime - DebrisFadeDuration, DebrisLifetime, time));
            if (debrisMaterial != null)
            {
                Color tint = debrisColor;
                tint.a = fade;
                debrisMaterial.SetColor(BaseColor, tint);
            }
            foreach (Shard shard in shards)
            {
                float ground = floor + shard.Scale.y * 0.5f;
                float dropTime = (shard.Velocity.y + Mathf.Sqrt(shard.Velocity.y * shard.Velocity.y +
                    2f * gravity * Mathf.Max(0f, shard.Origin.y - ground))) / gravity;
                float flight = Mathf.Min(time, dropTime);
                Vector3 position = shard.Origin + shard.Velocity * flight;
                position.y = Mathf.Max(ground, position.y - 0.5f * gravity * flight * flight);
                shard.Transform.SetPositionAndRotation(position, Quaternion.AngleAxis(540f * flight, shard.Axis));
                shard.Transform.localScale = shard.Scale / transform.lossyScale.x * Mathf.Lerp(0.86f, 1f, fade);
            }
        }

        private static Mesh CreateShardMesh()
        {
            var mesh = new Mesh { name = "Angular Chess Fragment" };
            var corners = new[]
            {
                new Vector3(-0.53f, -0.21f, -0.41f), new Vector3(0.34f, -0.43f, -0.35f),
                new Vector3(0.48f, -0.29f, 0.23f), new Vector3(-0.27f, -0.38f, 0.44f),
                new Vector3(-0.35f, 0.30f, -0.46f), new Vector3(0.27f, 0.51f, -0.23f),
                new Vector3(0.36f, 0.22f, 0.37f), new Vector3(-0.38f, 0.25f, 0.24f)
            };
            int[] faces = { 0,1,2, 0,2,3, 4,6,5, 4,7,6,
                0,4,5, 0,5,1, 1,5,6, 1,6,2, 2,6,7, 2,7,3, 3,7,4, 3,4,0 };
            var vertices = new Vector3[faces.Length];
            for (int i = 0; i < faces.Length; i++)
            {
                vertices[i] = corners[faces[i]];
                faces[i] = i;
            }
            mesh.vertices = vertices;
            mesh.triangles = faces;
            mesh.RecalculateNormals();
            return mesh;
        }

        private void Update()
        {
            if (!impacted)
                return;

            elapsed += Time.deltaTime;
            UpdateDebris(elapsed);
            if (elapsed >= DebrisLifetime)
                Cancel();
        }

        public void Cancel()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (debrisMaterial != null)
                Destroy(debrisMaterial);
            if (flashMaterial != null)
                Destroy(flashMaterial);
            foreach (Mesh mesh in ownedMeshes)
                Destroy(mesh);
        }
    }
}
