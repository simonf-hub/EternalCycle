using System;
using UnityEngine;

namespace DivineSense
{
    public sealed class TextBoxSkin : ScriptableObject
    {
        [SerializeField] private Texture2D artwork;

        // Preserve the corners and centered ornaments while stretching the plain sections.
        private static readonly float[] ArtworkColumns = { 0f, 46f, 248f, 321f, 523f, 569f };
        private static readonly float[] ArtworkRows = { 0f, 45f, 120f, 190f, 265f, 310f };
        private static readonly Rect[] ArtworkSlices = BuildArtworkSlices();
        private static TextBoxSkin shared;
        private static bool loaded;

        public static void Draw(Rect bounds, float opacity = 1f)
        {
            if (bounds.width <= 0f || bounds.height <= 0f || opacity <= 0f)
                return;

            if (!loaded)
            {
                shared = Resources.Load<TextBoxSkin>(nameof(TextBoxSkin));
                loaded = true;
            }

            Color previous = GUI.color;
            if (!shared || !shared.artwork)
            {
                GUI.color = new Color(.12f, .07f, .11f, opacity);
                GUI.DrawTexture(bounds, Texture2D.whiteTexture);
            }
            else
            {
                GUI.color = new Color(1f, 1f, 1f, opacity);
                float scale = Mathf.Min(.75f, Mathf.Min(bounds.width / 255f, bounds.height / 340f));
                Span<float> columns = stackalloc float[6];
                Span<float> rows = stackalloc float[6];
                Matrix4x4 matrix = GUI.matrix;
                FitSlices(columns, bounds.xMin, bounds.xMax, ArtworkColumns, scale, matrix.m00);
                FitSlices(rows, bounds.yMin, bounds.yMax, ArtworkRows, scale, matrix.m11);

                for (int row = 0; row < 5; row++)
                for (int column = 0; column < 5; column++)
                {
                    var area = Rect.MinMaxRect(columns[column], rows[row], columns[column + 1], rows[row + 1]);
                    GUI.DrawTextureWithTexCoords(area, shared.artwork, ArtworkSlices[row * 5 + column]);
                }
            }

            GUI.color = previous;
        }

        private static void FitSlices(Span<float> destination, float min, float max, float[] source,
            float scale, float pixelsPerUnit)
        {
            float center = (min + max) * .5f;
            float halfOrnament = (source[3] - source[2]) * .5f * scale;
            destination[0] = min;
            destination[1] = min + source[1] * scale;
            destination[2] = center - halfOrnament;
            destination[3] = center + halfOrnament;
            destination[4] = max - (source[5] - source[4]) * scale;
            destination[5] = max;

            // Shared edges should land on the same screen pixel at fractional UI scales.
            for (int edge = 0; edge < destination.Length; edge++)
                destination[edge] = Mathf.Round(destination[edge] * pixelsPerUnit) / pixelsPerUnit;
        }

        private static Rect[] BuildArtworkSlices()
        {
            var slices = new Rect[25];
            float width = ArtworkColumns[5];
            float height = ArtworkRows[5];
            for (int row = 0; row < 5; row++)
            for (int column = 0; column < 5; column++)
            {
                slices[row * 5 + column] = Rect.MinMaxRect(ArtworkColumns[column] / width,
                    1f - ArtworkRows[row + 1] / height, ArtworkColumns[column + 1] / width,
                    1f - ArtworkRows[row] / height);
            }

            return slices;
        }
    }
}
