using System;
using System.Globalization;
using EternalCycle;
using MicroSense;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DivineSense
{
    internal sealed class DemoEndingScreen : MonoBehaviour
    {
        private static readonly Color Background = new(.054f, .039f, .078f, .97f);
        private static readonly Color Card = new(.127f, .085f, .143f);
        private static readonly Color Border = new(.42f, .30f, .26f);
        private static readonly Color Gold = new(.98f, .78f, .50f);
        private static readonly Color Ivory = new(.99f, .95f, .90f);
        private static readonly Color Muted = new(.83f, .77f, .83f);
        private static readonly Color EmptyRow = new(.83f, .77f, .83f, .55f);
        private static readonly Color ButtonInk = new(.16f, .09f, .09f);
        private static readonly Color Highlight = new(.99f, .75f, .46f, .19f);
        private const float PanelWidth = 648f;
        private const float RowHeight = 33f;

        private readonly ArenaScoreDisplay scoreDisplay = new();
        private DemoScoreboard scoreboard;
        private Action onReplay;
        private TrialContinueInput replayInput;
        private bool pointerPressed;
        private GUIStyle title, sectionTitle, caption, centeredCaption, score, rowLabel, buttonLabel;

        internal void Show(DemoScoreboard scores, Action replay)
        {
            scoreboard = scores;
            onReplay = replay;
            replayInput.Reset();
        }

        private void Update()
        {
            if (replayInput.Pressed() || ReplayClicked())
            {
                enabled = false;
                onReplay();
            }
        }

        private bool ReplayClicked()
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                pointerPressed = false;
                return false;
            }

            Vector2 canvas = ResponsiveGui.GetCanvasSize(out float scale);
            bool hovered = ReplayButton(canvas).Contains(PointerPosition(mouse, scale));
            if (mouse.leftButton.wasPressedThisFrame)
                pointerPressed = hovered;
            if (!mouse.leftButton.wasReleasedThisFrame)
                return false;

            bool clicked = pointerPressed && hovered;
            pointerPressed = false;
            return clicked;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;

            InitializeStyles();
            Matrix4x4 previousMatrix = ResponsiveGui.ApplyScale(out Vector2 canvas);
            Color previousColor = GUI.color;
            int previousDepth = GUI.depth;
            GUI.depth = -100;

            Vector2 center = canvas * .5f;
            float top = center.y - 310f;
            Fill(new Rect(Vector2.zero, canvas), Background);
            Label(new Rect(0f, top, canvas.x, 65f), "Thanks for playing!", title, Ivory);
            Fill(new Rect(center.x - 58f, top + 73f, 116f, 2f), Gold);

            float left = center.x - PanelWidth * .5f;
            DrawLatest(new Rect(left, top + 94f, PanelWidth, 115f));
            DrawScoreboard(new Rect(left, top + 229f, PanelWidth, 271f));
            DrawReplay(canvas);

            GUI.depth = previousDepth;
            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawLatest(Rect panel)
        {
            Fill(panel, Border);
            Fill(Rect.MinMaxRect(panel.xMin + 1f, panel.yMin + 1f, panel.xMax - 1f, panel.yMax - 1f), Card);
            Label(new Rect(panel.x, panel.y + 9f, panel.width, 24f), "THIS ROUND", centeredCaption, Gold);
            Fill(new Rect(panel.center.x, panel.y + 42f, 1f, 52f), Border);

            DemoScoreboard.Round round = scoreboard.Latest;
            DrawLatestScore(panel, 0, round.AmbroScore);
            DrawLatestScore(panel, 1, round.SiaScore);
        }

        private void DrawLatestScore(Rect panel, int player, int total)
        {
            float width = panel.width * .5f;
            Rect column = new(panel.x + player * width, panel.y + 36f, width, 24f);
            Color accent = HUDController.FollowerColor(player);
            Label(column, LocalGamepads.ContestantName(player), centeredCaption, accent);
            scoreDisplay.Draw(new Rect(column.x + 26f, column.yMax + 2f, column.width - 52f, 42f),
                total, accent, Time.unscaledTime);
        }

        private void DrawScoreboard(Rect panel)
        {
            TextBoxSkin.Draw(panel);
            float left = panel.x + 36f;
            Label(new Rect(left, panel.y + 18f, 240f, 34f), "Scoreboard", sectionTitle, Ivory);
            Label(new Rect(panel.xMax - 286f, panel.y + 18f, 250f, 34f),
                $"Top {DemoScoreboard.Capacity} · highest individual score", caption, Muted);

            const float rankWidth = 162f;
            float scoreWidth = (panel.width - 72f - rankWidth) * .5f;
            Rect rank = new(left + 12f, panel.y + 53f, rankWidth - 12f, 27f);
            Rect ambro = new(left + rankWidth, rank.y, scoreWidth, rank.height);
            Rect sia = new(ambro.xMax, rank.y, scoreWidth, rank.height);
            Label(rank, "RANK", rowLabel, Muted);
            Label(ambro, LocalGamepads.ContestantName(0), centeredCaption, HUDController.FollowerColor(0));
            Label(sia, LocalGamepads.ContestantName(1), centeredCaption, HUDController.FollowerColor(1));

            var rounds = scoreboard.TopRounds;
            for (int i = 0; i < DemoScoreboard.Capacity; i++)
            {
                DemoScoreboard.Round round = i < rounds.Count ? rounds[i] : null;
                bool latest = round == scoreboard.Latest;
                Color rowColor = round == null ? EmptyRow : Ivory;
                float y = panel.y + 82f + i * RowHeight;
                Fill(new Rect(left, y, panel.width - 72f, 1f), Border);
                if (latest)
                    Fill(new Rect(left, y + 1f, panel.width - 72f, RowHeight - 1f), Highlight);

                rank.y = ambro.y = sia.y = y;
                rank.height = ambro.height = sia.height = RowHeight;
                Label(rank, latest ? $"{i + 1}     This round" : $"{i + 1}", rowLabel, latest ? Gold : rowColor);
                Label(ambro, round?.AmbroScore.ToString("N0", CultureInfo.InvariantCulture) ?? "—", score, rowColor);
                Label(sia, round?.SiaScore.ToString("N0", CultureInfo.InvariantCulture) ?? "—", score, rowColor);
            }
        }

        private void DrawReplay(Vector2 canvas)
        {
            Rect button = ReplayButton(canvas);
            Mouse mouse = Mouse.current;
            ResponsiveGui.GetCanvasSize(out float scale);
            bool hovered = mouse != null && button.Contains(PointerPosition(mouse, scale));
            Color fill = hovered ? Color.Lerp(Gold, Color.white, .23f) : Gold;
            if (hovered && pointerPressed)
                fill = Color.Lerp(Gold, ButtonInk, .15f);

            Fill(new Rect(button.x, button.y + 4f, button.width, button.height), ButtonInk);
            Fill(button, fill);
            Label(button, "Replay", buttonLabel, ButtonInk);
            Label(new Rect(0f, button.yMax + 9f, canvas.x, 24f), "A / Space / Enter", centeredCaption, Muted);
        }

        private static Rect ReplayButton(Vector2 canvas) => new(canvas.x * .5f - 132f, canvas.y * .5f + 222f, 264f, 56f);

        private static Vector2 PointerPosition(Mouse mouse, float scale)
        {
            Vector2 position = mouse.position.ReadValue();
            return new Vector2(position.x, Screen.height - position.y) / scale;
        }

        private static void Fill(Rect bounds, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        }

        private static void Label(Rect bounds, string text, GUIStyle style, Color color)
        {
            GUI.color = color;
            GUI.Label(bounds, text, style);
        }

        private void InitializeStyles()
        {
            if (title != null)
                return;

            title = MakeStyle(50, FontStyle.Bold, TextAnchor.MiddleCenter);
            sectionTitle = MakeStyle(26, FontStyle.Bold, TextAnchor.MiddleLeft);
            caption = MakeStyle(14, FontStyle.Normal, TextAnchor.MiddleRight);
            centeredCaption = MakeStyle(16, FontStyle.Bold, TextAnchor.MiddleCenter);
            score = MakeStyle(19, FontStyle.Bold, TextAnchor.MiddleCenter);
            rowLabel = MakeStyle(15, FontStyle.Bold, TextAnchor.MiddleLeft);
            buttonLabel = MakeStyle(25, FontStyle.Bold, TextAnchor.MiddleCenter);
        }

        private static GUIStyle MakeStyle(int size, FontStyle weight, TextAnchor align) => new(GUI.skin.label)
        {
            alignment = align,
            fontSize = size,
            fontStyle = weight,
            padding = new RectOffset(),
            normal = { textColor = Color.white }
        };
    }
}
