using System.Globalization;
using UnityEngine;

namespace DivineSense
{
    internal sealed class ArenaScoreDisplay
    {
        private const float GainDuration = .46f;
        private const float LossDuration = .76f;
        private const float GlyphAspect = 60f / 88f;
        private const float Advance = .9f;

        private static readonly Color GainColor = new(1f, .95f, .71f);
        private static readonly Color LossColor = new(1f, .51f, .49f);

        private static Texture2D digits;
        private static GUIStyle fallback;

        private int changeDirection;
        private float changedAt = float.NegativeInfinity;

        internal void RecordChange(int delta, float now)
        {
            if (delta == 0) return;

            changeDirection = delta > 0 ? 1 : -1;
            changedAt = now;
        }

        internal void Draw(Rect bounds, int amount, Color restingTint, float now)
        {
            digits ??= Resources.Load<Texture2D>("ArenaScoreDigits");
            string value = Mathf.Max(0, amount).ToString(CultureInfo.InvariantCulture);

            bool gained = changeDirection > 0;
            float progress = Mathf.Clamp01((now - changedAt) / (gained ? GainDuration : LossDuration));
            float pulse = Mathf.Sin(progress * Mathf.PI);
            float strength = 1f - Mathf.SmoothStep(0f, 1f, progress);
            Color tint = Color.Lerp(restingTint, gained ? GainColor : LossColor, strength);
            tint.a = restingTint.a;

            Vector2 center = bounds.center;
            center.y += gained ? -7f * pulse : 5f * pulse;
            if (!gained)
                center.x += Mathf.Sin(progress * 7f * Mathf.PI) * 5f * strength;

            float scale = gained ? 1f + .16f * pulse : 1f - .08f * pulse;
            Color previousColor = GUI.color;
            if (digits)
                DrawDigits(bounds, center, value, scale, tint);
            else
                DrawFallback(bounds, center, value, scale, tint);
            GUI.color = previousColor;
        }

        private static void DrawDigits(Rect bounds, Vector2 center, string value, float scale, Color tint)
        {
            float runAspect = GlyphAspect * (1f + (value.Length - 1) * Advance);
            float height = Mathf.Min(bounds.height * scale, bounds.width / runAspect);
            float width = height * GlyphAspect;
            float step = width * Advance;
            float left = center.x - height * runAspect * .5f;
            float top = center.y - height * .5f;
            Color shadow = new(.035f, .025f, .07f, tint.a * .84f);

            for (int i = 0; i < value.Length; i++)
            {
                int digit = value[i] - '0';
                var uv = new Rect(digit * .1f, 0f, .1f, 1f);
                var glyph = new Rect(left + i * step, top, width, height);
                GUI.color = shadow;
                GUI.DrawTextureWithTexCoords(new Rect(glyph.x + 1f, glyph.y + 2f, width, height), digits, uv);
                GUI.color = tint;
                GUI.DrawTextureWithTexCoords(glyph, digits, uv);
            }
        }

        private static void DrawFallback(Rect bounds, Vector2 center, string value, float scale, Color tint)
        {
            fallback ??= new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            fallback.fontSize = Mathf.Max(1, Mathf.FloorToInt(Mathf.Min(bounds.height * .84f * scale,
                bounds.width / (.66f * value.Length))));
            bounds.center = center;
            GUI.color = tint;
            GUI.Label(bounds, value, fallback);
        }
    }
}
