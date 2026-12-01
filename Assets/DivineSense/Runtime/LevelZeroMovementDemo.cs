using UnityEngine;

namespace DivineSense
{
    internal sealed class LevelZeroMovementDemo : MonoBehaviour
    {
        private const float LoopDuration = 4.8f;
        private const float SiaDelay = .42f;
        private const float Opacity = .5f;
        private const int BodyOrder = -10;

        private enum Motion { Idle, Run, Airborne, Dash }

        // Each key describes the route and pose leading into its timestamp. Lift adds
        // a parabolic arc between the two endpoints for jumps and normal falls.
        private readonly struct Key
        {
            public readonly float Time;
            public readonly Vector2 Feet;
            public readonly Motion Motion;
            public readonly float Lift;

            public Key(float time, Vector2 feet, Motion motion, float lift = 0f)
            {
                Time = time;
                Feet = feet;
                Motion = motion;
                Lift = lift;
            }
        }

        private Ghost ambro;
        private Ghost sia;
        private double startedAt;

        internal void Initialize(PlayerVisuals ambroVisuals, PlayerVisuals siaVisuals,
            Vector2 launch, Vector2 landing, Vector2 ledge)
        {
            // Ambro holds the glide across the gap and releases it at the face of the ledge.
            Vector2 ambroStart = launch + Vector2.left * 2.4f;
            Vector2 ambroGlideEnd = new(ledge.x - .52f, launch.y + 1.84f);
            var ambroRoute = new Key[]
            {
                new(0f, ambroStart, Motion.Idle),
                new(.25f, ambroStart, Motion.Idle),
                new(.59f, launch + Vector2.left * .36f, Motion.Run),
                new(.98f, launch + new Vector2(1.98f, 2.34f), Motion.Airborne, .56f),
                new(2.36f, ambroGlideEnd, Motion.Airborne),
                new(2.48f, ambroGlideEnd + new Vector2(.06f, 3.72f), Motion.Dash),
                new(2.91f, ledge + Vector2.right * 2.12f, Motion.Airborne, .68f),
                new(3.16f, ledge + Vector2.right * 3.62f, Motion.Run),
                new(3.57f, ledge + Vector2.right * 3.62f, Motion.Idle)
            };

            // Sia dashes across the gap and jumps again at the apex of her first ledge jump.
            Vector2 siaSecondJump = new(ledge.x - .78f, landing.y + 2.44f);
            var siaRoute = new Key[]
            {
                new(0f, launch + Vector2.left * 1.85f, Motion.Idle),
                new(.34f, launch + Vector2.right * .19f, Motion.Run),
                new(.46f, launch + new Vector2(.91f, 1.23f), Motion.Airborne, .05f),
                new(.58f, launch + new Vector2(2.91f, 2.03f), Motion.Dash, .05f),
                new(1.18f, landing + Vector2.right * .06f, Motion.Airborne, 1.32f),
                new(1.36f, new Vector2(siaSecondJump.x - 2.4f, landing.y), Motion.Run),
                new(1.76f, siaSecondJump, Motion.Airborne, .59f),
                new(2.41f, ledge + Vector2.right * 3.12f, Motion.Airborne, 1.55f),
                new(2.59f, ledge + Vector2.right * 4.2f, Motion.Run),
                new(3.01f, ledge + Vector2.right * 4.2f, Motion.Idle)
            };

            ambro = new Ghost("Ambro Demo", transform, ambroVisuals, ambroRoute);
            sia = new Ghost("Sia Demo", transform, siaVisuals, siaRoute);
        }

        private void OnEnable()
        {
            startedAt = Time.timeAsDouble;
            Draw(0f);
        }

        private void Update() => Draw((float)((Time.timeAsDouble - startedAt) % LoopDuration));

        private void Draw(float time)
        {
            ambro.Draw(time);
            sia.Draw(time - SiaDelay);
        }

        private sealed class Ghost
        {
            private const float TrailStep = .045f;
            private readonly SpriteRenderer[] echoes = new SpriteRenderer[4];
            private readonly Transform actor;
            private readonly PlayerVisuals source;
            private readonly SpriteRenderer body, cape;
            private readonly Sprite idleBody, idleCape;
            private readonly Key[] route;

            public Ghost(string name, Transform parent, PlayerVisuals source, Key[] route)
            {
                this.source = source;
                this.route = route;
                actor = new GameObject(name).transform;
                actor.SetParent(parent, false);

                body = CopySprite(source.BodyRenderer, actor, BodyOrder);
                idleBody = body.sprite;
                if (source.CapeRenderer)
                {
                    cape = CopySprite(source.CapeRenderer, body.transform, BodyOrder - 1);
                    cape.transform.localPosition = source.CapeRenderer.transform.localPosition;
                    idleCape = cape.sprite;
                }

                for (int i = 0; i < echoes.Length; i++)
                {
                    echoes[i] = CopySprite(source.BodyRenderer, actor, BodyOrder - 2 - i);
                    echoes[i].name = "Dash Echo";
                }
            }

            public void Draw(float time)
            {
                Vector2 feet = Sample(time, out Motion motion, out float motionTime);
                actor.localPosition = feet;
                float opacity = Opacity * Mathf.SmoothStep(0f, 1f, time / .24f) *
                    Mathf.SmoothStep(0f, 1f, (route[^1].Time - time) / .45f);
                bool airborne = motion is Motion.Airborne or Motion.Dash;
                body.sprite = airborne ? source.JumpSprite(idleBody) : motion == Motion.Run
                    ? source.WalkSprite(motionTime, idleBody) : idleBody;
                SetOpacity(body, opacity);
                if (cape)
                {
                    cape.sprite = airborne ? source.AirborneCapeSprite(time, idleCape) : idleCape;
                    SetOpacity(cape, opacity);
                }

                for (int i = 0; i < echoes.Length; i++)
                {
                    SpriteRenderer echo = echoes[i];
                    Vector2 pastFeet = Sample(time - (i + 1) * TrailStep, out Motion pastMotion, out _);
                    bool showEcho = pastMotion == Motion.Dash && opacity > 0f;
                    echo.enabled = showEcho;
                    if (!showEcho)
                        continue;

                    echo.sprite = source.JumpSprite(idleBody);
                    echo.transform.localPosition = pastFeet - feet;
                    SetOpacity(echo, opacity * (.46f - i * .10f));
                }
            }

            private Vector2 Sample(float time, out Motion motion, out float motionTime)
            {
                int index = 1;
                while (index < route.Length - 1 && time > route[index].Time)
                    index++;

                Key from = route[index - 1];
                Key to = route[index];
                motion = to.Motion;
                motionTime = Mathf.Max(0f, time - from.Time);
                float progress = Mathf.InverseLerp(from.Time, to.Time, time);
                return Vector2.Lerp(from.Feet, to.Feet, progress) +
                    Vector2.up * (4f * to.Lift * progress * (1f - progress));
            }

            private static SpriteRenderer CopySprite(SpriteRenderer source, Transform parent, int order)
            {
                var renderer = new GameObject(source.name).AddComponent<SpriteRenderer>();
                renderer.transform.SetParent(parent, false);
                renderer.transform.localRotation = source.transform.localRotation;
                renderer.transform.localScale = source.transform.localScale;
                renderer.sprite = source.sprite;
                renderer.sharedMaterial = source.sharedMaterial;
                renderer.color = source.color;
                renderer.sortingLayerID = source.sortingLayerID;
                renderer.sortingOrder = order;
                renderer.flipY = source.flipY;
                renderer.enabled = false;
                return renderer;
            }

            private static void SetOpacity(SpriteRenderer renderer, float opacity)
            {
                Color color = renderer.color;
                color.a = opacity;
                renderer.color = color;
                renderer.enabled = opacity > 0f;
            }
        }
    }
}
