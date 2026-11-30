using UnityEngine;

namespace DivineSense
{
    public sealed class PullOpponentEffect : MonoBehaviour
    {
        private const float Duration = .55f;
        private const float SparkTravelTime = .36f;
        private static readonly Color Rose = GodPickup.PickupColor(GodKind.Hera);
        private static readonly Color Highlight = new Color(1f, .84f, .94f);

        private readonly Vector3[] path = new Vector3[25];
        private readonly ParticleSystem.Particle[] sparks = new ParticleSystem.Particle[6];
        private PlayerContext collector;
        private PlayerContext target;
        private float startedAt;
        private LineRenderer glow;
        private LineRenderer ribbon;
        private ParticleSystem particles;
        private Material ribbonMaterial;
        private Material particleMaterial;

        public static void Apply(PlayerContext collector)
        {
            if (!collector || !collector.CanAct) return;
            PlayerContext target = collector.Registry.Opponent(collector);
            if (!target || !target.CanAct || target.Status.ShieldedFromGodPowers) return;
            Vector2 towardCollector = collector.Endpoint - target.Endpoint;
            float strength = Mathf.Max(0f, collector.Settings.PullImpulse);
            if (towardCollector.sqrMagnitude < .01f || strength == 0f) return;
            target.Motor.QueueKnockback(towardCollector.normalized * strength);
            if (!target.Status.Frozen)
                GameAudio.Play(GameAudio.HeraPull);

            if (collector.Status.Hidden || target.Status.Hidden || target.Status.Frozen) return;
            var shader = Shader.Find("Sprites/Default");
            if (!shader) return;

            var root = new GameObject("Hera Pull Tether");
            root.transform.SetParent(collector.Session.transform, false);
            root.AddComponent<PullOpponentEffect>().Begin(collector, target, shader);
        }

        private void Begin(PlayerContext source, PlayerContext opponent, Shader shader)
        {
            collector = source;
            target = opponent;
            startedAt = collector.Session.Now;
            ribbonMaterial = new Material(shader);
            glow = CreateLine("Glow", .27f, 40);
            ribbon = CreateLine("Ribbon", .075f, 41);

            particles = gameObject.AddComponent<ParticleSystem>();
            particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = particles.main;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = sparks.Length;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            particleMaterial = new Material(shader);
            if (collector.Settings.CircleSprite)
                particleMaterial.mainTexture = collector.Settings.CircleSprite.texture;
            var renderer = GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.sortingOrder = 42;
            particles.Play();
            Draw(0f, target.transform.position, collector.transform.position);
        }

        private LineRenderer CreateLine(string name, float width, int order)
        {
            var root = new GameObject(name);
            root.transform.SetParent(transform, false);
            var line = root.AddComponent<LineRenderer>();
            line.sharedMaterial = ribbonMaterial;
            line.useWorldSpace = true;
            line.positionCount = path.Length;
            line.widthMultiplier = width;
            line.widthCurve = new AnimationCurve(new Keyframe(0f, .24f), new Keyframe(.5f, 1f), new Keyframe(1f, .24f));
            line.numCapVertices = 4;
            line.sortingOrder = order;
            return line;
        }

        private void LateUpdate()
        {
            if (!collector || !target || !collector.CanAct || !target.CanAct ||
                collector.Status.Hidden || target.Status.Hidden || target.Status.Frozen)
            {
                Destroy(gameObject);
                return;
            }

            float elapsed = collector.Session.Now - startedAt;
            Vector3 start = target.transform.position;
            Vector3 end = collector.transform.position;
            if (elapsed >= Duration || (end - start).sqrMagnitude < .01f)
            {
                Destroy(gameObject);
                return;
            }

            Draw(elapsed, start, end);
        }

        private void Draw(float elapsed, Vector3 start, Vector3 end)
        {
            float opacity = 1f - Mathf.SmoothStep(0f, 1f, elapsed / Duration);
            Vector2 span = end - start;
            Vector3 bow = Vector2.Perpendicular(span.normalized) * Mathf.Min(span.magnitude * .24f, 1f);
            for (int i = 0; i < path.Length; i++)
                path[i] = PointOnRibbon(start, end, bow, i / (float)(path.Length - 1));

            glow.SetPositions(path);
            glow.startColor = glow.endColor = WithOpacity(Rose, opacity * .36f);
            ribbon.SetPositions(path);
            ribbon.startColor = WithOpacity(Rose, opacity);
            ribbon.endColor = WithOpacity(Highlight, opacity);

            for (int i = 0; i < sparks.Length; i++)
            {
                float along = Mathf.Repeat(elapsed / SparkTravelTime + i / (float)sparks.Length, 1f);
                float taper = Mathf.Sin(along * Mathf.PI);
                sparks[i] = new ParticleSystem.Particle
                {
                    position = PointOnRibbon(start, end, bow, along),
                    startSize = Mathf.Lerp(.07f, .17f, taper),
                    startColor = WithOpacity(Highlight, opacity * taper),
                    startLifetime = 1f,
                    remainingLifetime = 1f
                };
            }
            particles.SetParticles(sparks, sparks.Length);
        }

        private static Vector3 PointOnRibbon(Vector3 start, Vector3 end, Vector3 bow, float along) =>
            Vector3.Lerp(start, end, along) + bow * Mathf.Sin(along * Mathf.PI);

        private static Color WithOpacity(Color color, float opacity)
        {
            color.a = opacity;
            return color;
        }

        private void OnDestroy()
        {
            if (ribbonMaterial) Destroy(ribbonMaterial);
            if (particleMaterial) Destroy(particleMaterial);
        }
    }
}
