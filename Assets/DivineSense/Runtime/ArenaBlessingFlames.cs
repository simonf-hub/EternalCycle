using UnityEngine;

namespace DivineSense
{
    [RequireComponent(typeof(GameSession))]
    public sealed class ArenaBlessingFlames : MonoBehaviour
    {
        [SerializeField] private Sprite athenaFlame;
        [SerializeField] private Sprite zeusFlame;
        [SerializeField] private Sprite heraFlame;
        [SerializeField] private Sprite aresFlame;

        private readonly FlameBurst[] bursts = new FlameBurst[2];
        private GameSession session;

        private void Awake() => session = GetComponent<GameSession>();

        private void OnEnable()
        {
            foreach (PlayerContext player in session.Registry.Players)
                player.Abilities.BlessingGranted += ShowBlessing;
        }

        private void OnDisable()
        {
            foreach (PlayerContext player in session.Registry.Players)
                player.Abilities.BlessingGranted -= ShowBlessing;
            foreach (FlameBurst burst in bursts)
                burst?.Hide();
        }

        private void ShowBlessing(PlayerContext player, GodKind kind)
        {
            // Match the flame artwork, whose colors are baked into the sprites.
            (Sprite sprite, string word, Color32 color) = kind switch
            {
                GodKind.Athena => (athenaFlame, "swap", new Color32(255, 225, 125, 255)),
                GodKind.Zeus => (zeusFlame, "shield", new Color32(153, 213, 217, 255)),
                GodKind.Hera => (heraFlame, "drag", new Color32(236, 165, 160, 255)),
                GodKind.Ares => (aresFlame, "freeze", new Color32(204, 173, 192, 255)),
                _ => default
            };
            if (word == null) return;

            player.Visuals.ShowBlessingLabel(word, color);
            if (!sprite) return;

            FlameBurst burst = bursts[player.Id] ??= new FlameBurst(transform, player);
            burst.Play(sprite, session.Now);
        }

        private void LateUpdate()
        {
            foreach (FlameBurst burst in bursts)
                burst?.Draw(session.Now, session.IsPlaying);
        }

        private sealed class FlameBurst
        {
            private const int FlameCount = 8;
            private const int HeldFlameCount = 2;
            private const float Stagger = .07f;
            private const float RiseDuration = 1.55f;

            private readonly PlayerContext player;
            private readonly Transform root;
            private readonly SpriteRenderer[] flames = new SpriteRenderer[FlameCount];
            private float startedAt;
            private float scalePerUnit;

            public FlameBurst(Transform parent, PlayerContext player)
            {
                this.player = player;
                root = new GameObject($"Blessing Flames ({player.Id})").transform;
                root.SetParent(parent, false);

                SpriteRenderer body = player.Visuals.Renderers[0];
                for (int i = 0; i < flames.Length; i++)
                {
                    SpriteRenderer flame = new GameObject($"Flame {i + 1}").AddComponent<SpriteRenderer>();
                    flame.transform.SetParent(root, false);
                    flame.sharedMaterial = body.sharedMaterial;
                    flame.sortingLayerID = body.sortingLayerID;
                    flame.sortingOrder = body.sortingOrder - 2;
                    flame.flipX = (i & 1) != 0;
                    flames[i] = flame;
                }

                Hide();
            }

            public void Play(Sprite sprite, float now)
            {
                startedAt = now;
                scalePerUnit = 1f / sprite.bounds.size.y;
                foreach (SpriteRenderer flame in flames)
                    flame.sprite = sprite;
                root.gameObject.SetActive(true);
            }

            public void Draw(float now, bool playing)
            {
                if (!root.gameObject.activeSelf) return;
                if (!playing || !player.Abilities.Blessing.HasValue)
                {
                    Hide();
                    return;
                }

                float elapsed = now - startedAt;
                bool alive = player.Life.State == LifeState.Alive;
                root.position = alive ? player.transform.position : (Vector3)player.Respawn.Position;
                Vector2 halfSize = alive ? (Vector2)player.Motor.Collider.bounds.extents : new Vector2(.28f, .36f);

                for (int i = 0; i < HeldFlameCount; i++)
                {
                    float side = i == 0 ? -1f : 1f;
                    float bob = Mathf.Sin(elapsed * 5f + i * Mathf.PI);
                    DrawFlame(flames[i], side * (halfSize.x + .39f + bob * .05f),
                        -.18f * halfSize.y + bob * .11f, -side * 18f, .49f + bob * .05f, .9f);
                }

                int risingCount = flames.Length - HeldFlameCount;
                for (int i = 0; i < risingCount; i++)
                {
                    SpriteRenderer flame = flames[HeldFlameCount + i];
                    float age = (elapsed - i * Stagger) / RiseDuration;
                    if (age < 0f || age >= 1f)
                    {
                        flame.enabled = false;
                        continue;
                    }

                    float angle = i * (Mathf.PI * 2f / risingCount) + age * 1.65f;
                    float side = Mathf.Cos(angle);
                    float x = side * (halfSize.x + .39f + .51f * age);
                    float y = -.8f * halfSize.y + Mathf.Sin(angle) * .16f + age * (halfSize.y * 1.6f + .75f);
                    float size = Mathf.Lerp(i % 2 == 0 ? .58f : .46f, .25f, age);
                    float alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.43f, 1f, age));
                    DrawFlame(flame, x, y, -side * 24f, size, alpha);
                }
            }

            private void DrawFlame(SpriteRenderer flame, float x, float y, float angle, float size, float alpha)
            {
                flame.enabled = true;
                flame.transform.localPosition = new Vector3(x, y);
                flame.transform.localRotation = Quaternion.Euler(0f, 0f, angle);
                flame.transform.localScale = Vector3.one * (size * scalePerUnit);
                flame.color = new Color(1f, 1f, 1f, alpha);
            }

            public void Hide() => root.gameObject.SetActive(false);
        }
    }
}
