using System;
using System.Collections.Generic;
using EternalCycle;
using MicroSense;
using UnityEngine;
using UnityEngine.InputSystem;

namespace DivineSense
{
    public sealed class LevelZeroPresentation : MonoBehaviour
    {
        private enum Screen { None, Logo, Controls, Opening, Tutorial, Zeus, Lightning }

        private const string ContinuePrompt = "Press Space or B to continue";
        private const float LogoDuration = 3f;
        private const float LightningDuration = .46f;

        private static readonly Color Ink = new(.09f, .07f, .13f, .98f);
        private static readonly Color Rim = new(.53f, .42f, .41f);
        private static readonly Color Gold = new(.98f, .78f, .50f);
        private static readonly Color Ivory = new(.98f, .94f, .88f);
        private static readonly Color Muted = new(.81f, .77f, .83f);
        private static readonly Color AmbroAccent = new(.56f, .89f, .91f);
        private static readonly Color SiaAccent = new(.97f, .64f, .76f);
        private static readonly Rect FullImage = new(0f, 0f, 1f, 1f);
        private static readonly Rect LogoArtwork = new(.20f, .35f, .60f, .31f);
        private static readonly Rect HeraArtwork = ImageRegion(334f, 311f, 1060f, 1137f);
        private static readonly Rect ZeusArtwork = ImageRegion(273f, 495f, 1000f, 907f);
        private static readonly Rect ZeusExcitedArtwork = ImageRegion(260f, 465f, 1080f, 935f);

        [SerializeField] private Texture2D backdrop, logo;
        [SerializeField] private Texture2D ambroIdle, siaIdle;
        [SerializeField] private Texture2D heraIdle, heraTalking;
        [SerializeField] private Texture2D zeusIdle, zeusTalking, zeusExcited;

        private readonly List<(string Speaker, string Text)> lines = new();
        private Screen screen;
        private TrialStory story;
        private Texture2D controllerGuide;
        private Action onComplete;
        private int lineIndex, heldInputs;
        private bool heraHasAppeared;
        private float screenStartedAt, lineStartedAt;
        private string guidance, objective, tutorialTitle, tutorialText;
        private Texture2D tutorialScreenshot;
        private GUIStyle title, heading, body, small, centered, key, direction;

        public bool IsShowingControllerGuide => screen == Screen.Controls;
        public bool IsShowingNarrative => screen is Screen.Opening or Screen.Zeus or Screen.Lightning;
        public bool IsShowingTutorial => screen == Screen.Tutorial;

        public void PlayOpening(Action beginPlay)
        {
            story = Resources.Load<TrialStory>("TrialStory");
            controllerGuide = Resources.Load<Texture2D>("Controller-Guide");
            onComplete = beginPlay;
            heraHasAppeared = false;
            Enter(Screen.Logo);
        }

        public void PlayZeus(Action loadArena)
        {
            ClearGuidance();
            SetObjective(null);
            onComplete = loadArena;
            if (!story)
                story = Resources.Load<TrialStory>("TrialStory");
            BeginDialogue(Screen.Zeus, story ? story.ZeusTransition : null);
        }

        public void SetGuidance(string text) => guidance = text;
        public void ClearGuidance() => guidance = null;
        public void SetObjective(string text) => objective = text;

        public void ShowTutorial(string title, string text, Texture2D screenshot, Action resume)
        {
            tutorialTitle = title;
            tutorialText = text;
            tutorialScreenshot = screenshot;
            onComplete = resume;
            Enter(Screen.Tutorial);
        }

        private void Enter(Screen next)
        {
            screen = next;
            screenStartedAt = Time.unscaledTime;
            heldInputs = ReadContinueInputs();
        }

        private void Update()
        {
            if (screen == Screen.None)
                return;

            int currentInputs = ReadContinueInputs();
            bool pressed = (currentInputs & ~heldInputs) != 0;
            heldInputs = currentInputs;
            float elapsed = Time.unscaledTime - screenStartedAt;

            switch (screen)
            {
                case Screen.Logo when elapsed >= LogoDuration || (elapsed > .35f && pressed):
                    if (elapsed < LogoDuration)
                        GameAudio.Play(GameAudio.UiClick);
                    Enter(Screen.Controls);
                    break;
                case Screen.Controls when pressed:
                    GameAudio.Play(GameAudio.UiClick);
                    BeginDialogue(Screen.Opening, story ? story.Opening : null);
                    break;
                case Screen.Opening or Screen.Zeus when pressed:
                    GameAudio.Play(GameAudio.UiClick);
                    AdvanceDialogue();
                    break;
                case Screen.Tutorial when pressed:
                    GameAudio.Play(GameAudio.UiClick);
                    Finish();
                    break;
                case Screen.Lightning when elapsed >= LightningDuration:
                    Finish();
                    break;
            }
        }

        private static int ReadContinueInputs()
        {
            int inputs = Keyboard.current?.spaceKey.isPressed == true ? 1 : 0;
            for (int i = 0; i < 2; i++)
            {
                if (LocalGamepads.ForPlayer(i)?.buttonEast.isPressed == true)
                    inputs |= 2 << i;
            }
            return inputs;
        }

        private void BeginDialogue(Screen next, IReadOnlyList<NarrativePage> pages)
        {
            lines.Clear();
            if (pages != null)
            {
                foreach (NarrativePage page in pages)
                {
                    if (page.Dialogue.Count == 0)
                        lines.Add((string.Empty, page.Narration));
                    else
                        foreach (NarrativeLine line in page.Dialogue)
                            lines.Add((line.Speaker, line.Text));
                }
            }

            if (lines.Count == 0)
            {
                Finish();
                return;
            }

            Enter(next);
            lineIndex = -1;
            AdvanceDialogue();
        }

        private void AdvanceDialogue()
        {
            lineIndex++;
            if (lineIndex < lines.Count)
            {
                lineStartedAt = Time.unscaledTime;
                heraHasAppeared |= lines[lineIndex].Speaker == "Hera";
                return;
            }

            if (screen == Screen.Zeus)
            {
                lineIndex = lines.Count - 1;
                Enter(Screen.Lightning);
            }
            else
                Finish();
        }

        private void Finish()
        {
            screen = Screen.None;
            tutorialScreenshot = null;
            Action complete = onComplete;
            onComplete = null;
            complete?.Invoke();
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint)
                return;
            if (screen == Screen.None && string.IsNullOrEmpty(guidance) && string.IsNullOrEmpty(objective))
                return;

            InitializeStyles();
            Matrix4x4 matrix = ResponsiveGui.ApplyScale(out Vector2 canvas);
            Color color = GUI.color;
            int depth = GUI.depth;
            GUI.depth = -100;

            switch (screen)
            {
                case Screen.Logo:
                    DrawLogo(canvas);
                    break;
                case Screen.Controls:
                    DrawControls(canvas);
                    break;
                case Screen.Opening:
                case Screen.Zeus:
                case Screen.Lightning:
                    DrawDialogue(canvas);
                    break;
                case Screen.Tutorial:
                    Fill(new Rect(Vector2.zero, canvas), new Color(.055f, .036f, .08f, .52f));
                    DrawGuidance(canvas);
                    DrawTutorial(canvas);
                    break;
                default:
                    DrawGuidance(canvas);
                    DrawObjective(canvas);
                    break;
            }

            GUI.depth = depth;
            GUI.color = color;
            GUI.matrix = matrix;
        }

        private void DrawLogo(Vector2 canvas)
        {
            DrawBackdrop(canvas, new Color(.30f, .23f, .34f));
            Vector2 center = canvas * .5f;
            Rect logoBounds = new(center.x - 260f, center.y - 118f, 520f, 236f);
            float elapsed = Time.unscaledTime - screenStartedAt;
            float opacity = Mathf.SmoothStep(0f, 1f, elapsed / .42f);
            float zoom = Mathf.SmoothStep(1f, 1.25f, elapsed / LogoDuration);

            Matrix4x4 matrix = GUI.matrix;
            Vector2 offset = center * (1f - zoom);
            GUI.matrix = matrix * Matrix4x4.TRS(offset, Quaternion.identity, new Vector3(zoom, zoom, 1f));
            if (logo)
                DrawArtwork(logoBounds, logo, LogoArtwork, opacity: opacity);
            else
                Label(logoBounds, "Eternal Cycle", centered, new Color(Gold.r, Gold.g, Gold.b, opacity));
            GUI.matrix = matrix;
        }

        private void DrawControls(Vector2 canvas)
        {
            DrawBackdrop(canvas, new Color(.31f, .25f, .35f));
            Rect panel = new(canvas.x * .5f - 564f, canvas.y * .5f - 244f, 1128f, 464f);
            TextBoxSkin.Draw(panel);
            Label(new Rect(panel.x + 40f, panel.y + 26f, 440f, 49f), "Controls", title, Ivory);

            const float controlsTop = 93f;
            float left = panel.x + 28f;
            float right = panel.x + 684f;
            Label(new Rect(left + 12f, panel.y + controlsTop, 500f, 28f), "Controller", heading, Gold);
            Label(new Rect(right, panel.y + controlsTop, 382f, 28f), "Keyboard", heading, Gold);
            Fill(new Rect(right - 20f, panel.y + controlsTop, 1f, 315f), Rim);
            if (controllerGuide)
                DrawArtwork(new Rect(left, panel.y + 125f, 618f, 278f), controllerGuide, FullImage);
            else
                Label(new Rect(left + 12f, panel.y + 144f, 600f, 76f),
                    "Left stick to move · A to jump · B to use a blessing", body, Ivory);

            float keyTop = panel.y + 130f;
            Label(new Rect(right + 156f, keyTop, 88f, 24f), "Ambro", key, AmbroAccent);
            Label(new Rect(right + 272f, keyTop, 88f, 24f), "Sia", key, SiaAccent);
            DrawKeyRow(right, keyTop + 39f, "Move left / right", "A  /  D", "←  /  →");
            DrawKeyRow(right, keyTop + 104f, "Jump", "W", "↑");
            DrawKeyRow(right, keyTop + 169f, "Use blessing", "S", "↓");
            DrawPrompt(new Rect(0f, canvas.y - 56f, canvas.x, 34f));
        }

        private void DrawKeyRow(float x, float y, string action, string ambroKeys, string siaKeys)
        {
            Fill(new Rect(x, y + 50f, 375f, 1f), new Color(Rim.r, Rim.g, Rim.b, .52f));
            Label(new Rect(x, y + 8f, 151f, 28f), action, body, Ivory);
            DrawKey(new Rect(x + 156f, y + 2f, 88f, 37f), ambroKeys, AmbroAccent);
            DrawKey(new Rect(x + 272f, y + 2f, 88f, 37f), siaKeys, SiaAccent);
        }

        private void DrawKey(Rect box, string text, Color accent)
        {
            TextBoxSkin.Draw(box);
            Label(box, text, key, accent);
        }

        private void DrawDialogue(Vector2 canvas)
        {
            DrawBackdrop(canvas, Color.white);
            (string speaker, string text) = lines[lineIndex];
            bool withZeus = screen is Screen.Zeus or Screen.Lightning;
            bool withGod = withZeus || heraHasAppeared;
            bool exchangeLook = withZeus && string.IsNullOrEmpty(speaker);
            float movement = Mathf.SmoothStep(0f, 1f, (Time.unscaledTime - lineStartedAt) / .26f);
            float stageCenter = canvas.x * .5f;
            float feet = canvas.y - 142f;

            float ambroX = stageCenter + (withGod ? -320f : -220f);
            float siaX = stageCenter + (withGod ? -101f : 220f);
            bool siaFacesLeft = !withGod || exchangeLook;
            DrawActor(ambroIdle, FullImage, ambroX, feet, 350f, false, speaker == "Ambro", movement);
            DrawActor(siaIdle, FullImage, siaX, feet, 345f, siaFacesLeft, speaker == "Sia", movement);

            if (withZeus)
            {
                bool speaking = speaker == "Zeus";
                bool excited = zeusExcited && (screen == Screen.Lightning || (speaking && lineIndex == lines.Count - 2));
                Texture2D expression = excited ? zeusExcited : speaking ? zeusTalking : zeusIdle;
                DrawActor(expression, excited ? ZeusExcitedArtwork : ZeusArtwork,
                    stageCenter + 275f, feet - 76f, 365f, true, speaking, movement);
            }
            else if (withGod)
            {
                bool speaking = speaker == "Hera";
                DrawActor(speaking ? heraTalking : heraIdle, HeraArtwork,
                    stageCenter + 275f, feet - 42f, 390f, true, speaking, movement);
            }

            Rect panel = new(stageCenter - 520f, canvas.y - 152f, 1040f, 132f);
            TextBoxSkin.Draw(panel);
            if (screen == Screen.Lightning)
            {
                float elapsed = (Time.unscaledTime - screenStartedAt) / LightningDuration;
                Color flash = new(1f, .96f, .82f, Mathf.SmoothStep(0f, 1f, elapsed * 2f));
                Fill(new Rect(Vector2.zero, canvas), flash);
                return;
            }

            if (string.IsNullOrEmpty(speaker))
                Label(new Rect(panel.x + 26f, panel.y + 23f, panel.width - 52f, 67f), text, direction, Muted);
            else
            {
                Label(new Rect(panel.x + 26f, panel.y + 15f, panel.width - 52f, 26f), speaker, heading,
                    speaker == "Ambro" ? AmbroAccent : speaker == "Sia" ? SiaAccent : Gold);
                Label(new Rect(panel.x + 26f, panel.y + 49f, panel.width - 52f, 49f), text, body, Ivory);
            }
            DrawPrompt(new Rect(panel.x + 26f, panel.yMax - 36f, panel.width - 52f, 27f));
        }

        private static void DrawActor(Texture2D texture, Rect source, float x, float feet, float height,
            bool mirror, bool speaking, float movement)
        {
            float lift = speaking ? 5f * movement : 0f;
            float opacity = speaking ? Mathf.Lerp(.76f, 1f, movement) : .58f;
            DrawArtwork(new Rect(x - height * .5f, feet - height - lift, height, height), texture, source,
                mirror, opacity, speaking ? 1f : .78f);
        }

        private void DrawGuidance(Vector2 canvas)
        {
            if (string.IsNullOrEmpty(guidance))
                return;

            Rect panel = new(canvas.x * .5f - 374f, 17f, 748f, 98f);
            TextBoxSkin.Draw(panel);
            DrawArtwork(new Rect(panel.x + 12f, panel.y + 9f, 87f, 80f), heraTalking, HeraArtwork);
            Label(new Rect(panel.x + 105f, panel.y + 11f, panel.width - 120f, 24f), "Hera", heading, Gold);
            Label(new Rect(panel.x + 105f, panel.y + 39f, panel.width - 130f, 48f), guidance, body, Ivory);
        }

        private void DrawTutorial(Vector2 canvas)
        {
            const float width = 750f;
            const float imageWidth = width - 48f;
            float imageHeight = tutorialScreenshot
                ? Mathf.Min(300f, imageWidth * tutorialScreenshot.height / tutorialScreenshot.width)
                : 0f;
            float height = 178f + imageHeight;
            Rect panel = new((canvas.x - width) * .5f, (canvas.y - height) * .5f + 30f, width, height);
            TextBoxSkin.Draw(panel);
            Label(new Rect(panel.x + 24f, panel.y + 23f, panel.width - 48f, 43f), tutorialTitle, title, Gold);
            if (tutorialScreenshot)
                DrawArtwork(new Rect(panel.x + 24f, panel.y + 66f, imageWidth, imageHeight),
                    tutorialScreenshot, FullImage);
            Label(new Rect(panel.x + 24f, panel.y + 77f + imageHeight, imageWidth, 50f), tutorialText, body, Ivory);
            DrawPrompt(new Rect(panel.x + 20f, panel.yMax - 50f, panel.width - 40f, 28f));
        }

        private void DrawObjective(Vector2 canvas)
        {
            if (string.IsNullOrEmpty(objective))
                return;

            float width = Mathf.Clamp(small.CalcSize(new GUIContent(objective)).x + 42f, 240f, 950f);
            Rect box = new(canvas.x * .5f - width * .5f, canvas.y - 58f, width, 38f);
            TextBoxSkin.Draw(box);
            Label(box, objective, centered, Ivory);
        }

        private void DrawBackdrop(Vector2 canvas, Color tint)
        {
            Rect area = new(Vector2.zero, canvas);
            Fill(area, Ink);
            if (!backdrop)
                return;
            GUI.color = tint;
            GUI.DrawTexture(area, backdrop, ScaleMode.ScaleAndCrop);
        }

        private static void DrawArtwork(Rect bounds, Texture2D texture, Rect source,
            bool mirror = false, float opacity = 1f, float brightness = 1f)
        {
            if (!texture)
                return;

            float aspect = texture.width * source.width / (texture.height * source.height);
            float width = Mathf.Min(bounds.width, bounds.height * aspect);
            Vector2 size = new(width, width / aspect);
            if (mirror)
                source = new Rect(source.xMax, source.y, -source.width, source.height);
            GUI.color = new Color(brightness, brightness, brightness, opacity);
            GUI.DrawTextureWithTexCoords(new Rect(bounds.center - size * .5f, size), texture, source);
        }

        private static Rect ImageRegion(float x, float y, float width, float height) =>
            new(x / 2388f, y / 1668f, width / 2388f, height / 1668f);

        private static void Fill(Rect bounds, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(bounds, Texture2D.whiteTexture);
        }

        private void DrawPrompt(Rect area) => Label(area, ContinuePrompt, centered, Muted);

        private static void Label(Rect area, string text, GUIStyle style, Color color)
        {
            GUI.color = color;
            GUI.Label(area, text, style);
        }

        private void InitializeStyles()
        {
            if (title != null)
                return;

            title = MakeStyle(32, FontStyle.Bold);
            heading = MakeStyle(20, FontStyle.Bold);
            body = MakeStyle(20);
            small = MakeStyle(16);
            centered = MakeStyle(16, FontStyle.Normal, TextAnchor.MiddleCenter);
            key = MakeStyle(18, FontStyle.Bold, TextAnchor.MiddleCenter);
            direction = MakeStyle(20, FontStyle.Italic, TextAnchor.MiddleCenter);
        }

        private static GUIStyle MakeStyle(int size, FontStyle weight = FontStyle.Normal,
            TextAnchor align = TextAnchor.UpperLeft) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = weight,
            alignment = align,
            wordWrap = true,
            normal = { textColor = Color.white }
        };
    }
}
