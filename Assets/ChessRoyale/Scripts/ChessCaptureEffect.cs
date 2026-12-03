using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace ChessRoyale
{
    // A visual-only copy lets the actual piece leave play immediately.
    public sealed class ChessCaptureEffect : MonoBehaviour
    {
        private const float DissolveDuration = 0.14f;
        private const float Duration = 1.1f;
        private const float HapticDuration = 0.18f;
        private const float HapticAmplitude = 0.65f;
        private const float HapticCoalesceWindow = 0.1f;
        private static float lastSmokeHue;
        private static float nextHapticTime;
        private readonly List<Renderer> ghosts = new List<Renderer>();
        private readonly List<Color> colors = new List<Color>();
        private readonly List<Mesh> bakedMeshes = new List<Mesh>();
        private Material material;
        private Material particleMaterial;
        private Material smokeMaterial;
        private Material shardMaterial;
        private Transform ghostRoot;
        private MaterialPropertyBlock properties;
        private float elapsed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetHapticGate()
        {
            nextHapticTime = 0f;
        }

        public static ChessCaptureEffect Play(Transform piece)
        {
            Shader shader = Resources.Load<Shader>("ChessCaptureGlow");
            if (shader == null)
                return null;

            var root = new GameObject("Chess Capture Effect");
            root.transform.SetParent(piece.parent, false);
            root.transform.position = piece.position;
            var effect = root.AddComponent<ChessCaptureEffect>();
            effect.material = new Material(shader);
            effect.particleMaterial = new Material(shader);
            effect.particleMaterial.SetFloat("_Particle", 1f);
            effect.shardMaterial = new Material(shader);
            effect.shardMaterial.SetFloat("_Smoke", 1f); // vertex-colour mode with the default white texture
            effect.properties = new MaterialPropertyBlock();
            effect.ghostRoot = new GameObject("Dissolving Piece").transform;
            effect.ghostRoot.SetParent(root.transform, false);
            Bounds bounds = new Bounds(piece.position, Vector3.zero);
            bool hasBounds = false;

            foreach (Renderer source in piece.GetComponentsInChildren<Renderer>())
            {
                if (!source.enabled || !source.gameObject.activeInHierarchy)
                    continue;
                Mesh mesh = null;
                if (source is SkinnedMeshRenderer skinned)
                {
                    mesh = new Mesh();
                    skinned.BakeMesh(mesh);
                    effect.bakedMeshes.Add(mesh);
                }
                else if (source is MeshRenderer && source.TryGetComponent(out MeshFilter filter))
                    mesh = filter.sharedMesh;
                if (mesh == null)
                    continue;

                var visual = new GameObject("Capture Ghost");
                visual.transform.SetParent(source.transform, false);
                visual.transform.SetParent(effect.ghostRoot, true);
                visual.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = visual.AddComponent<MeshRenderer>();
                var materials = new Material[mesh.subMeshCount];
                for (int i = 0; i < materials.Length; i++)
                    materials[i] = effect.material;
                renderer.sharedMaterials = materials;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
                Color color = source.sharedMaterial != null && source.sharedMaterial.HasProperty("_BaseColor")
                    ? source.sharedMaterial.GetColor("_BaseColor") : Color.white;
                effect.ghosts.Add(renderer);
                effect.colors.Add(Color.Lerp(color, new Color(0.35f, 0.8f, 1f), 0.4f));
                if (!hasBounds) { bounds = source.bounds; hasBounds = true; }
                else bounds.Encapsulate(source.bounds);
            }

            effect.SetOpacity(1f);
            effect.CreateFlash(bounds);
            effect.CreateShards(bounds);
            effect.CreateParticles(bounds);
            effect.CreateSmoke(bounds, shader);
            PlayCaptureHaptic();
            return effect;
        }

        private void CreateParticles(Bounds bounds)
        {
            var host = new GameObject("Magic Sparks");
            host.transform.SetParent(transform, false);
            host.transform.position = bounds.center;
            var particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float size = Mathf.Max(bounds.size.magnitude, 0.05f);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Duration;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.12f, 0.3f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.15f, size * 0.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(size * 0.015f, size * 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(Rainbow());
            main.maxParticles = 48;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.15f;
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            particles.Play();
            particles.Emit(40);
        }

        private void CreateSmoke(Bounds bounds, Shader shader)
        {
            Texture2D texture = Resources.Load<Texture2D>("CaptureSmoke/whitePuff00");
            if (texture == null)
                return;

            smokeMaterial = new Material(shader);
            smokeMaterial.SetFloat("_Smoke", 1f);
            smokeMaterial.SetTexture("_BaseMap", texture);
            var host = new GameObject("Kenney Magic Smoke");
            host.transform.SetParent(transform, false);
            host.transform.position = bounds.center;
            var particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float size = Mathf.Max(bounds.size.magnitude, 0.05f);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Duration;
            main.maxParticles = 6;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.48f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.08f, size * 0.22f);
            // Even at birth, the smoke extends beyond the captured piece's bounds.
            main.startSize = new ParticleSystem.MinMaxCurve(size * 1.25f, size * 1.5f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            // Choose a fresh hue per capture, with a nearby tint within this smoke burst.
            lastSmokeHue = Mathf.Repeat(lastSmokeHue + Random.Range(0.18f, 0.82f), 1f);
            Color smokeColor = Color.HSVToRGB(lastSmokeHue, 0.65f, 1f);
            Color smokeTint = Color.HSVToRGB(Mathf.Repeat(lastSmokeHue + 0.05f, 1f), 0.4f, 1f);
            smokeColor.a = smokeTint.a = 0.65f;
            main.startColor = new ParticleSystem.MinMaxGradient(smokeColor, smokeTint);
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.1f;
            var velocity = particles.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = 0f;
            velocity.y = size * 0.15f;
            velocity.z = 0f;
            var scale = particles.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.9f, 1f, 1.3f));
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0.8f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0f, 1f) });
            color.color = gradient;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = smokeMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            particles.Play();
            particles.Emit(6);
        }

        private static Gradient Rainbow()
        {
            var rainbow = new Gradient();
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

        // One short, bright, multicoloured burst at the moment of impact.
        private void CreateFlash(Bounds bounds)
        {
            var host = new GameObject("Capture Flash");
            host.transform.SetParent(transform, false);
            host.transform.position = bounds.center;
            var particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float size = Mathf.Max(bounds.size.magnitude, 0.05f);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = 0.3f;
            main.maxParticles = 4;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 0.22f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(size * 2.2f, size * 3f);
            main.startColor = new ParticleSystem.MinMaxGradient(Rainbow());
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.enabled = false;
            var scale = particles.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.3f, 1f, 1.2f));
            var color = particles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = fade;
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            particles.Play();
            particles.Emit(3);
        }

        // Coloured fragments burst outward, spin, bounce once on the board and shrink away.
        private void CreateShards(Bounds bounds)
        {
            var host = new GameObject("Shattered Fragments");
            host.transform.SetParent(transform, false);
            host.transform.position = bounds.center;
            var particles = host.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            float size = Mathf.Max(bounds.size.magnitude, 0.05f);
            var main = particles.main;
            main.loop = false;
            main.playOnAwake = false;
            main.duration = Duration;
            main.maxParticles = 32;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.7f, 1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(size * 0.9f, size * 2.2f);
            main.startSize3D = true;
            main.startSizeX = new ParticleSystem.MinMaxCurve(size * 0.025f, size * 0.07f);
            main.startSizeY = new ParticleSystem.MinMaxCurve(size * 0.025f, size * 0.09f);
            main.startSizeZ = new ParticleSystem.MinMaxCurve(size * 0.01f, size * 0.03f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(Rainbow());
            main.gravityModifier = 0.9f;
            var emission = particles.emission;
            emission.rateOverTime = 0f;
            var shape = particles.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = size * 0.08f;
            var spin = particles.rotationOverLifetime;
            spin.enabled = true;
            spin.separateAxes = true;
            spin.x = new ParticleSystem.MinMaxCurve(-12f, 12f);
            spin.y = new ParticleSystem.MinMaxCurve(-12f, 12f);
            spin.z = new ParticleSystem.MinMaxCurve(-12f, 12f);
            var scale = particles.sizeOverLifetime;
            scale.enabled = true;
            scale.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0f));

            // Bounce on the board surface (the piece's feet) so fragments do not fall through the board.
            var floor = new GameObject("Board Surface").transform;
            floor.SetParent(transform, false);
            floor.position = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            floor.rotation = Quaternion.identity;
            var collision = particles.collision;
            collision.enabled = true;
            collision.type = ParticleSystemCollisionType.Planes;
            collision.mode = ParticleSystemCollisionMode.Collision3D;
            collision.SetPlane(0, floor);
            collision.bounce = 0.35f;
            collision.dampen = 0.3f;
            collision.lifetimeLoss = 0.1f;

            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Mesh;
            renderer.mesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            renderer.sharedMaterial = shardMaterial;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            renderer.lightProbeUsage = LightProbeUsage.Off;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            particles.Play();
            particles.Emit(28);
        }

        // One duration-based command replaces the old per-frame impulse stream. Captures resolved
        // in the same Chaos batch share this pulse instead of stacking several haptic commands.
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

        private void Update()
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / DissolveDuration);
            float eased = 1f - Mathf.Pow(1f - progress, 3f);
            ghostRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.25f, eased);
            SetOpacity(1f - eased);
            if (elapsed >= Duration) Cancel();
        }

        private void SetOpacity(float alpha)
        {
            for (int i = 0; i < ghosts.Count; i++)
            {
                Color color = colors[i];
                color.a = alpha;
                properties.SetColor("_BaseColor", color);
                ghosts[i].SetPropertyBlock(properties);
            }
        }

        public void Cancel()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (material != null) Destroy(material);
            if (particleMaterial != null) Destroy(particleMaterial);
            if (smokeMaterial != null) Destroy(smokeMaterial);
            if (shardMaterial != null) Destroy(shardMaterial);
            foreach (Mesh mesh in bakedMeshes) Destroy(mesh);
        }
    }
}
