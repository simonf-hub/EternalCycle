using UnityEngine;

namespace DivineSense
{
    [DisallowMultipleComponent]
    public sealed class PositionSwapEffect : MonoBehaviour
    {
        private const float WarningDuration = 1f;
        private const float RingInterval = .12f;
        private static readonly Color Gold = new Color(1f, .86f, .54f);

        public GameSession Session;

        private readonly ParticleSystem[] effects = new ParticleSystem[2];
        private Material particleMaterial;
        private int pendingSwaps;
        private float swapAt;
        private float nextRingAt;

        public void Apply() => Apply(Session);

        public static void Apply(GameSession session)
        {
            if (!session || !session.IsPlaying) return;

            // The pickup is destroyed on contact, so the warning belongs to the session.
            if (!session.TryGetComponent<PositionSwapEffect>(out var effect))
                effect = session.gameObject.AddComponent<PositionSwapEffect>();
            effect.Session = session;
            effect.pendingSwaps++;
            if (effect.pendingSwaps == 1)
                effect.BeginWarning();
            GameAudio.Play(GameAudio.AthenaPosition);
        }

        private void BeginWarning()
        {
            if (!particleMaterial)
            {
                particleMaterial = new Material(Shader.Find("Sprites/Default"));
                if (Session.Settings.CircleSprite)
                    particleMaterial.mainTexture = Session.Settings.CircleSprite.texture;
                for (int i = 0; i < effects.Length; i++)
                    effects[i] = CreateParticles(i);
            }

            swapAt = Session.Now + WarningDuration;
            nextRingAt = Session.Now;
            foreach (var particles in effects)
                particles.Play();
            UpdateWarning();
        }

        private void LateUpdate()
        {
            if (!Session || !Session.IsPlaying)
            {
                if (pendingSwaps > 0 || (effects[0] && (effects[0].IsAlive(false) || effects[1].IsAlive(false))))
                    StopEffects();
                return;
            }
            if (pendingSwaps == 0) return;
            if (Session.Now < swapAt)
            {
                UpdateWarning();
                return;
            }

            bool swapped = TrySwapEndpoints();
            for (int i = 0; i < effects.Length; i++)
            {
                var particles = effects[i];
                particles.Clear();
                if (swapped)
                {
                    PlaceParticles(i);
                    EmitRing(particles, 18, .24f, 0f, 3.8f, .3f);
                }
                particles.Stop(false, ParticleSystemStopBehavior.StopEmitting);
            }

            // Each collected pickup gets its own full warning, even if two are collected together.
            if (--pendingSwaps > 0)
                BeginWarning();
        }

        private void UpdateWarning()
        {
            bool emit = Session.Now >= nextRingAt;
            float elapsed = WarningDuration - (swapAt - Session.Now);
            float radius = Mathf.Lerp(.96f, .52f, elapsed / WarningDuration);
            for (int i = 0; i < effects.Length; i++)
            {
                PlaceParticles(i);
                if (emit)
                    EmitRing(effects[i], 12, radius, elapsed * 4f, -.25f, .24f);
            }
            if (emit)
                nextRingAt = Session.Now + RingInterval;
        }

        private void PlaceParticles(int index)
        {
            PlayerContext player = Session.Registry.Players[index];
            var particles = effects[index];
            particles.transform.position = (Vector3)player.Endpoint;
            particles.GetComponent<ParticleSystemRenderer>().enabled =
                player.Life.State == LifeState.RespawnPlacement || !player.Status.Hidden;
        }

        private ParticleSystem CreateParticles(int index)
        {
            var root = new GameObject($"Athena Swap Particles ({index + 1})");
            root.transform.SetParent(transform, false);
            var particles = root.AddComponent<ParticleSystem>();
            particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = particles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 128;
            var emission = particles.emission;
            emission.enabled = false;
            var shape = particles.shape;
            shape.enabled = false;

            var fade = particles.colorOverLifetime;
            fade.enabled = true;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(.9f, .45f), new GradientAlphaKey(0f, 1f) });
            fade.color = gradient;

            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = particleMaterial;
            renderer.sortingOrder = 45;
            return particles;
        }

        private static void EmitRing(ParticleSystem particles, int count, float radius, float angle, float speed, float lifetime)
        {
            Color violet = GodPickup.PickupColor(GodKind.Athena);
            for (int i = 0; i < count; i++)
            {
                float radians = angle + Mathf.PI * 2f * i / count;
                var direction = new Vector3(Mathf.Cos(radians), Mathf.Sin(radians), 0f);
                bool accent = i % 3 == 0;
                particles.Emit(new ParticleSystem.EmitParams
                {
                    position = direction * radius,
                    velocity = direction * speed,
                    startColor = accent ? Gold : violet,
                    startSize = accent ? .16f : .11f,
                    startLifetime = lifetime
                }, 1);
            }
        }

        private bool TrySwapEndpoints()
        {
            var players = Session.Registry.Players;
            if (players[0].Status.ShieldedFromGodPowers || players[1].Status.ShieldedFromGodPowers)
                return false;

            // Both mortals can move during the warning. Swap where they are when it expires.
            Vector2 first = players[0].Endpoint;
            Vector2 second = players[1].Endpoint;
            players[0].SetEndpoint(second);
            players[1].SetEndpoint(first);

            if (!Session.IsPuzzle)
                foreach (var player in players)
                    if (player.CanAct && !Session.World.Contains(player.Endpoint))
                        player.Life.TryDie();

            return true;
        }

        private void StopEffects()
        {
            pendingSwaps = 0;
            foreach (var particles in effects)
                if (particles) particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private void OnDisable() => StopEffects();

        private void OnDestroy()
        {
            foreach (var particles in effects)
                if (particles) Destroy(particles.gameObject);
            if (particleMaterial) Destroy(particleMaterial);
        }
    }
}
