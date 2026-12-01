using MicroSense;
using UnityEngine;

namespace DivineSense
{
    [RequireComponent(typeof(GodDirector))]
    public sealed class ArenaBlessingGods : MonoBehaviour
    {
        private const int SortingOrder = -50;
        private const float SwipeDuration = .4f;
        private const float FadeStart = 2f;
        private const float FadeDuration = .45f;
        private const float FollowerBenchGap = 6f;

        [SerializeField] private Sprite athenaIdle;
        [SerializeField] private Sprite zeusIdle;
        [SerializeField] private Sprite heraIdle;
        [SerializeField] private Sprite aresIdle;
        [SerializeField] private Material portraitMaterial;

        private readonly SpriteRenderer[] portraits = new SpriteRenderer[2];
        private readonly float[] startedAt = new float[2];
        private GodDirector gods;

        private void Awake() => gods = GetComponent<GodDirector>();

        private void OnEnable() => gods.Blessed += ShowGod;

        private void OnDisable()
        {
            gods.Blessed -= ShowGod;
            foreach (SpriteRenderer portrait in portraits)
                if (portrait) portrait.enabled = false;
        }

        private void ShowGod(PlayerContext player, GodKind kind)
        {
            Sprite sprite = kind switch
            {
                GodKind.Athena => athenaIdle,
                GodKind.Zeus => zeusIdle,
                GodKind.Hera => heraIdle,
                GodKind.Ares => aresIdle,
                _ => null
            };
            if (!sprite)
                return;

            int side = player.Id;
            SpriteRenderer portrait = portraits[side];
            if (!portrait)
            {
                var artwork = new GameObject(side == 0 ? "Ambro's blessing god" : "Sia's blessing god");
                artwork.transform.SetParent(transform, false);
                portrait = portraits[side] = artwork.AddComponent<SpriteRenderer>();
                portrait.sharedMaterial = portraitMaterial;
                // The arena backdrop is at -100, with gameplay sprites above this order.
                portrait.sortingOrder = SortingOrder;
                // Each source sprite faces right, so the right-hand portrait faces left.
                portrait.flipX = side == 1;
            }

            portrait.sprite = sprite;
            startedAt[side] = gods.Session.Now;
            portrait.enabled = true;
        }

        private void LateUpdate()
        {
            GameSession session = gods.Session;
            Rect view = session.World.VisibleBounds;
            Vector2 canvas = ResponsiveGui.GetCanvasSize(out _);
            for (int side = 0; side < portraits.Length; side++)
            {
                SpriteRenderer portrait = portraits[side];
                if (!portrait || !portrait.enabled)
                    continue;

                float age = session.Now - startedAt[side];
                if (!session.IsPlaying || age >= FadeStart + FadeDuration)
                {
                    portrait.enabled = false;
                    continue;
                }

                DrawPortrait(portrait, side, view, canvas, age);
            }
        }

        private static void DrawPortrait(SpriteRenderer portrait, int side, Rect view, Vector2 canvas, float age)
        {
            Rect bench = HUDController.BenchRect(side, canvas);
            float worldPerCanvasX = view.width / canvas.x;
            float worldPerCanvasY = view.height / canvas.y;
            Bounds art = portrait.sprite.bounds;
            float scale = bench.width * worldPerCanvasX / art.size.x;
            float halfWidth = art.extents.x * scale;
            float startX = side == 0 ? view.xMin - halfWidth : view.xMax + halfWidth;
            float endX = view.xMin + bench.center.x * worldPerCanvasX;
            float swipe = Mathf.SmoothStep(0f, 1f, age / SwipeDuration);
            float centerX = Mathf.Lerp(startX, endX, swipe);
            float bottom = view.yMax - (bench.yMin - FollowerBenchGap) * worldPerCanvasY;
            float pivotOffsetX = portrait.flipX ? -art.center.x : art.center.x;
            portrait.transform.position = new Vector3(centerX - pivotOffsetX * scale,
                bottom - art.min.y * scale, 0f);
            portrait.transform.localScale = new Vector3(scale, scale, 1f);

            float fade = 1f - Mathf.SmoothStep(0f, 1f, (age - FadeStart) / FadeDuration);
            portrait.color = new Color(1f, 1f, 1f, fade);
        }
    }
}
