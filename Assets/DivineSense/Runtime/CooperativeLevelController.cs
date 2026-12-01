using System;
using EternalCycle;
using MicroSense;
using UnityEngine;
using UnityEngine.Serialization;

namespace DivineSense
{
    [DisallowMultipleComponent]
    public sealed class CooperativeLevelController : MonoBehaviour
    {
        [Serializable]
        public sealed class Checkpoint
        {
            public Collider2D Zone;
            [FormerlySerializedAs("AngelSpawn")] public Transform AmbroSpawn;
            [FormerlySerializedAs("DevilSpawn")] public Transform SiaSpawn;

            public Transform SpawnFor(int player) => player == 0 ? AmbroSpawn : SiaSpawn;
        }

        [Serializable]
        public sealed class Lesson
        {
            public Collider2D Zone;
            public string Title;
            [TextArea] public string Instructions;
        }

        [Header("Trial")]
        public GameSession Session;
        public MatchSetupController Setup;
        public string Title;
        [FormerlySerializedAs("AngelStart")] public Transform AmbroStart;
        [FormerlySerializedAs("DevilStart")] public Transform SiaStart;
        public Collider2D Exit;
        public Checkpoint[] Checkpoints = Array.Empty<Checkpoint>();
        public Lesson[] Lessons = Array.Empty<Lesson>();

        [Header("Exit requirements")]
        public SensePlatform[] RequiredReveals = Array.Empty<SensePlatform>();
        public SensePlatform[] RequiredBreaks = Array.Empty<SensePlatform>();
        public GodPickup[] RequiredGifts = Array.Empty<GodPickup>();
        public CooperativeGate[] RequiredGates = Array.Empty<CooperativeGate>();

        [Header("Camera and recovery")]
        [Min(3f)] public float ViewHeight = 5.5f;
        public Transform LeftLimit;
        public Transform RightLimit;
        public Transform FallLimit;

        private static readonly Color HeadingColor = new(1f, .88f, .62f);
        private static readonly Color TextColor = new(.99f, .96f, .92f);

        private Checkpoint checkpoint;
        private string checkpointNotice;
        private float checkpointNoticeUntil;
        private GUIStyle titleStyle, bodyStyle, centeredStyle, completionStyle;
        private bool complete;

        private PlayerContext[] Players => Session.Registry.Players;

        private void Start()
        {
            Session.Settings.ScrollSpeed = 0;
            Session.BeginCooperativeLevel(() =>
            {
                Setup.BeginTrial();
                ResetPosition(Players[0]);
                ResetPosition(Players[1]);
            });
            FollowPlayers(AmbroStart.position, SiaStart.position);
        }

        private void LateUpdate()
        {
            if (!Session.IsPlaying || complete)
                return;

            var first = Players[0];
            var second = Players[1];
            if (first.Endpoint.y < FallLimit.position.y)
            {
                ResetPosition(first);
                first.Life.PlayDeathFeedback();
            }
            if (second.Endpoint.y < FallLimit.position.y)
            {
                ResetPosition(second);
                second.Life.PlayDeathFeedback();
            }

            foreach (var gate in RequiredGates)
                gate.TryOpen(first, second);

            ActivateCheckpoint(first, second);
            FollowPlayers(first.Endpoint, second.Endpoint);
            if (!IsAtExit(first) || !IsAtExit(second) || RemainingObjective() != null)
                return;

            complete = true;
            Session.CompleteCooperativeLevel();
        }

        private void ResetPosition(PlayerContext player)
        {
            Transform spawn = checkpoint == null
                ? player.Id == 0 ? AmbroStart : SiaStart
                : checkpoint.SpawnFor(player.Id);
            player.Status.Clear();
            player.Motor.SetSize(1f);
            player.Motor.Teleport(spawn.position, true);
            player.Input.DiscardActions();
        }

        private void ActivateCheckpoint(PlayerContext first, PlayerContext second)
        {
            foreach (var candidate in Checkpoints)
            {
                if (candidate == checkpoint || !ContainsBoth(candidate.Zone, first, second))
                    continue;
                checkpoint = candidate;
                checkpointNotice = "Checkpoint reached";
                checkpointNoticeUntil = Session.Now + 2.5f;
                return;
            }
        }

        private void FollowPlayers(Vector2 first, Vector2 second)
        {
            Camera view = Session.World.Camera;
            float halfHeight = Mathf.Max(ViewHeight,
                Mathf.Abs(first.y - second.y) * .5f + 2.8f,
                (Mathf.Abs(first.x - second.x) * .5f + 3.5f) / view.aspect);
            float halfWidth = halfHeight * view.aspect;
            float left = LeftLimit.position.x + halfWidth;
            float right = RightLimit.position.x - halfWidth;
            Vector2 center = (first + second) * .5f + Vector2.up * .85f;
            center.x = left <= right ? Mathf.Clamp(center.x, left, right) : (left + right) * .5f;
            center.y = Mathf.Max(FallLimit.position.y + halfHeight, center.y);
            view.orthographicSize = halfHeight;
            view.transform.position = new Vector3(center.x, center.y, view.transform.position.z);
        }

        private static bool ContainsBoth(Collider2D zone, PlayerContext first, PlayerContext second) =>
            first.CanAct && second.CanAct && zone.OverlapPoint(first.Endpoint) && zone.OverlapPoint(second.Endpoint);

        private bool IsAtExit(PlayerContext player)
        {
            if (!player.CanAct)
                return false;

            ColliderDistance2D contact = Exit.Distance(player.Motor.Collider);
            return contact.isValid && contact.distance <= 0f;
        }

        private string RemainingObjective()
        {
            // Once a route has been opened, later casts should not put the objective back behind a checkpoint.
            foreach (var platform in RequiredReveals)
                if (!platform.HasExisted)
                    return "Make the remaining steps solid with Sight.";
            foreach (var wall in RequiredBreaks)
                if (!wall.HasBeenAbsent)
                    return "Make the remaining walls fade with Sound.";
            foreach (var pickup in RequiredGifts)
                if (pickup)
                    return "Collect " + GodPickup.DisplayName(pickup.Kind) + ".";
            foreach (var gate in RequiredGates)
                if (!gate.IsOpen)
                    return "Open the remaining gates by standing on both plates together.";
            return null;
        }

        private Lesson CurrentLesson()
        {
            foreach (var lesson in Lessons)
            {
                if (lesson.Zone.OverlapPoint(Players[0].Endpoint) ||
                    lesson.Zone.OverlapPoint(Players[1].Endpoint))
                    return lesson;
            }
            return null;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || Session.IsShowingNarrative || (!Session.IsPlaying && !complete))
                return;

            InitializeStyles();
            Matrix4x4 previousMatrix = ResponsiveGui.ApplyScale(out var canvas);
            Color previousColor = GUI.color;

            if (complete && Session.Trial == TrialLevel.Cooperative)
            {
                var panel = new Rect((canvas.x - 660f) / 2f, canvas.y / 2f - 116f, 660f, 228f);
                TextBoxSkin.Draw(panel);
                GUI.color = HeadingColor;
                GUI.Label(new Rect(panel.x + 20f, panel.y + 29f, panel.width - 40f, 70f),
                    "The trial is complete", completionStyle);
                GUI.color = TextColor;
                GUI.Label(new Rect(panel.x + 20f, panel.y + 127f, panel.width - 40f, 52f),
                    "Press A, Space, or Enter to return to Level 0.", centeredStyle);
            }
            else if (Session.IsPlaying)
            {
                DrawStatus(canvas);
                DrawLesson(canvas);
            }

            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawStatus(Vector2 canvas)
        {
            var panel = new Rect(18f, 9f, canvas.x - 36f, 82f);
            TextBoxSkin.Draw(panel);
            GUI.color = HeadingColor;
            const float inset = 18f;
            const float gap = 14f;
            GUI.Label(new Rect(panel.x + inset, panel.y + 7f, panel.width - inset * 2f, 34f), Title, titleStyle);
            float columnWidth = (panel.width - inset * 2f - gap) * .5f;

            for (int i = 0; i < Players.Length; i++)
            {
                var player = Players[i];
                var loadout = player.EquippedLoadout;
                string ready = player.Abilities.Cooldown > 0
                    ? $"{Mathf.CeilToInt(player.Abilities.Cooldown)}s"
                    : "Ready";
                GUI.color = HUDController.FollowerColor(i);
                GUI.Label(new Rect(panel.x + inset + i * (columnWidth + gap), panel.y + 38f, columnWidth, 30f),
                    $"{LocalGamepads.ContestantName(i)} · {loadout.ActiveKind} / {loadout.MovementKind} · {ready}", bodyStyle);
            }
            GUI.color = Color.white;
        }

        private void DrawLesson(Vector2 canvas)
        {
            Lesson lesson = CurrentLesson();
            bool atExit = IsAtExit(Players[0]) || IsAtExit(Players[1]);
            string checkpointCue = Session.Now < checkpointNoticeUntil ? checkpointNotice : null;
            string header = checkpointCue ?? (atExit ? "Exit" : lesson?.Title);
            string instructions = atExit
                ? RemainingObjective() ?? "Bring both mortals to the exit together."
                : lesson?.Instructions;
            if (header == null && instructions == null)
                return;

            var panel = new Rect(18f, canvas.y - 105f, canvas.x - 36f, 88f);
            TextBoxSkin.Draw(panel);
            GUI.color = HeadingColor;
            GUI.Label(new Rect(panel.x + 18f, panel.y + 9f, panel.width - 36f, 29f), header, titleStyle);
            GUI.color = TextColor;
            GUI.Label(new Rect(panel.x + 18f, panel.y + 37f, panel.width - 36f, 43f), instructions, bodyStyle);
        }

        private void InitializeStyles()
        {
            if (titleStyle != null)
                return;

            titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
            bodyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 18,
                wordWrap = true,
                normal = { textColor = Color.white }
            };
            centeredStyle = new GUIStyle(bodyStyle) { alignment = TextAnchor.MiddleCenter };
            completionStyle = new GUIStyle(centeredStyle) { fontSize = 38, fontStyle = FontStyle.Bold };
        }
    }
}
