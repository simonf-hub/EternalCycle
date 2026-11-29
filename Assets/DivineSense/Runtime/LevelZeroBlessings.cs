using System.Collections.Generic;
using EternalCycle;
using MicroSense;
using UnityEngine;

namespace DivineSense
{
    [DisallowMultipleComponent]
    public sealed class LevelZeroBlessings : MonoBehaviour
    {
        [SerializeField] private Sprite athenaIdle, zeusIdle, heraIdle, aresIdle;
        [SerializeField] private Material portraitMaterial;

        private const int HallArea = 3;
        private const int ZeusArea = 4;
        private const float AcquireRadius = 2.85f;
        private const float ZeusRadius = 3.25f;
        private static readonly GodKind[] Roster = { GodKind.Hera, GodKind.Athena, GodKind.Ares, GodKind.Zeus };
        private static readonly Color Panel = new(.065f, .055f, .09f, .97f);
        private static readonly Color Gold = new(1f, .88f, .61f);
        private static readonly Color Text = new(.98f, .95f, .90f);
        private static readonly Color Muted = new(.77f, .72f, .78f);
        private static readonly Color Acquired = new(.68f, .90f, .72f);

        private sealed class Station
        {
            public readonly GodKind Kind;
            public readonly Vector2 Ground;
            public readonly SpriteRenderer Portrait;

            public Station(GodKind kind, Vector2 ground, SpriteRenderer portrait)
            {
                Kind = kind;
                Ground = ground;
                Portrait = portrait;
            }

            public void Float(float time, float phase)
            {
                Bounds sprite = Portrait.sprite ? Portrait.sprite.bounds : default;
                float scale = Portrait.transform.localScale.x;
                float bob = .14f * Mathf.Sin(time * 1.8f + phase);
                float centerOffset = (Portrait.flipX ? -sprite.center.x : sprite.center.x) * scale;
                Portrait.transform.position = new Vector3(Ground.x - centerOffset,
                    Ground.y + .72f - sprite.min.y * scale + bob, 0f);
            }

            public Vector2 InteractionPoint => Ground + Vector2.up * .8f;
        }

        private readonly Station[] stations = new Station[Roster.Length];
        private readonly HashSet<GodKind> acquired = new();
        private GameSession session;
        private Station finalZeus;
        private int activeArea;
        private GUIStyle headingStyle, nameStyle, textStyle, promptStyle, progressStyle, acquiredStyle;

        public int AcquiredCount => acquired.Count;
        public bool AllAcquired => AcquiredCount == Roster.Length;
        internal Transform EffectsRoot { get; private set; }

        public void Initialize(GameSession gameSession, float areaStartX, float areaEndX, float floorY,
            Vector2 finalZeusGround)
        {
            session = gameSession;
            foreach (PlayerContext player in session.Registry.Players)
                player.Abilities.TutorialBlessings = this;

            EffectsRoot = new GameObject("Tutorial Blessing Effects").transform;
            EffectsRoot.SetParent(transform, false);

            float margin = Mathf.Min(5f, (areaEndX - areaStartX) * .17f);
            for (int i = 0; i < Roster.Length; i++)
            {
                GodKind kind = Roster[i];
                float x = Mathf.Lerp(areaStartX + margin, areaEndX - margin, i / (Roster.Length - 1f));
                stations[i] = CreateStation(kind, new Vector2(x, floorY), 2.75f, kind.ToString());
            }

            finalZeus = CreateStation(GodKind.Zeus, finalZeusGround, 3.65f, "Zeus · Trial Entrance");
            SetArea(0);
        }

        public void SetArea(int area)
        {
            if (activeArea == HallArea && area != HallArea)
                ClearBlessings();

            activeArea = area;
            foreach (Station station in stations)
                station.Portrait.gameObject.SetActive(area == HallArea);
            finalZeus.Portrait.gameObject.SetActive(area == ZeusArea);
            EffectsRoot.gameObject.SetActive(area == HallArea);
        }

        public bool TryAcquire(PlayerContext player)
        {
            if (activeArea != HallArea || !isActiveAndEnabled || player.Session != session ||
                player.Abilities.Blessing.HasValue || player.Status.Frozen)
                return false;

            Station station = FindClosest(player);
            if (station == null)
                return false;

            player.Abilities.GrantBlessing(station.Kind);
            acquired.Add(station.Kind);
            return true;
        }

        public bool IsNearZeus(PlayerContext player) => activeArea == ZeusArea && player.CanAct &&
            (player.Endpoint - finalZeus.InteractionPoint).sqrMagnitude <= ZeusRadius * ZeusRadius;

        private Station CreateStation(GodKind kind, Vector2 ground, float height, string stationName)
        {
            var portraitObject = new GameObject(stationName);
            portraitObject.transform.SetParent(transform, false);
            var portrait = portraitObject.AddComponent<SpriteRenderer>();
            portrait.sprite = kind switch
            {
                GodKind.Hera => heraIdle,
                GodKind.Athena => athenaIdle,
                GodKind.Ares => aresIdle,
                _ => zeusIdle
            };
            if (portraitMaterial)
                portrait.sharedMaterial = portraitMaterial;

            portrait.sortingOrder = -2;
            portrait.flipX = true;
            if (portrait.sprite)
                portrait.transform.localScale = Vector3.one * (height / portrait.sprite.bounds.size.y);

            var station = new Station(kind, ground, portrait);
            station.Float(0f, 0f);
            return station;
        }

        private void ClearBlessings()
        {
            foreach (PlayerContext player in session.Registry.Players)
            {
                player.Abilities.ClearBlessing();
                player.Status.Clear();
                player.Motor.SetSize(1f);
            }

            // The arena attaches Athena's warning and Hera's tether to the session so they can outlive pickups.
            if (session.TryGetComponent<PositionSwapEffect>(out var swap))
                swap.enabled = false;
            foreach (PullOpponentEffect pull in session.GetComponentsInChildren<PullOpponentEffect>())
            {
                pull.gameObject.SetActive(false);
                Destroy(pull.gameObject);
            }

            foreach (Transform effect in EffectsRoot)
                Destroy(effect.gameObject);
        }

        private Station FindClosest(PlayerContext player)
        {
            if (!player.CanAct)
                return null;

            Station closest = null;
            float best = AcquireRadius * AcquireRadius;
            foreach (Station station in stations)
            {
                float distance = (station.InteractionPoint - player.Endpoint).sqrMagnitude;
                if (distance <= best)
                {
                    best = distance;
                    closest = station;
                }
            }

            return closest;
        }

        private void LateUpdate()
        {
            if (activeArea == HallArea)
                for (int i = 0; i < stations.Length; i++)
                    stations[i].Float(session.Now, i * 1.3f);
            if (activeArea == ZeusArea)
                finalZeus.Float(session.Now, 0f);
        }

        private void OnGUI()
        {
            if (activeArea != HallArea || !session.IsPlaying || Event.current.type != EventType.Repaint)
                return;

            InitializeStyles();
            Matrix4x4 previousMatrix = ResponsiveGui.ApplyScale(out Vector2 canvas);
            Color previousColor = GUI.color;
            GUI.color = Color.white;

            PlayerContext ambro = session.Registry.Players[0];
            PlayerContext sia = session.Registry.Players[1];
            Station ambroStation = FindClosest(ambro);
            Station siaStation = FindClosest(sia);
            foreach (Station station in stations)
                DrawStation(station, station == ambroStation ? ambro : null, station == siaStation ? sia : null, canvas);

            DrawProgress(canvas);
            DrawPlayerCard(ambro, 18f, canvas.y);
            DrawPlayerCard(sia, canvas.x - 282f, canvas.y);

            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawStation(Station station, PlayerContext ambro, PlayerContext sia, Vector2 canvas)
        {
            float headY = station.Portrait.sprite ? station.Portrait.bounds.max.y : station.Ground.y + 3.5f;
            Vector3 anchor = session.World.Camera.WorldToViewportPoint(new Vector3(station.Ground.x, headY + .16f));
            if (anchor.z < 0f || anchor.x < 0f || anchor.x > 1f || anchor.y < 0f || anchor.y > 1f)
                return;

            float x = anchor.x * canvas.x;
            float y = (1f - anchor.y) * canvas.y;
            bool seen = acquired.Contains(station.Kind);
            if (!ambro && !sia)
            {
                float labelWidth = seen ? 156f : 106f;
                var name = new Rect(Mathf.Clamp(x - labelWidth * .5f, 12f, canvas.x - labelWidth - 12f),
                    y - 30f, labelWidth, 26f);
                Fill(name, Panel, 8f);
                Label(name, seen ? $"{station.Kind} · received" : station.Kind.ToString(), nameStyle, seen ? Acquired : Gold);
                return;
            }

            const float width = 292f;
            const float height = 116f;
            var bubble = new Rect(Mathf.Clamp(x - width / 2f, 12f, canvas.x - width - 12f),
                Mathf.Clamp(y - height - 13f, 74f, canvas.y - height - 88f), width, height);
            Vector2 tail = new(Mathf.Clamp(x, bubble.xMin + 18f, bubble.xMax - 18f), bubble.yMax - 1f);
            Matrix4x4 previousMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, tail);
            Fill(new Rect(tail.x - 8f, tail.y - 8f, 16f, 16f), Panel);
            GUI.matrix = previousMatrix;
            Fill(bubble, Panel, 12f);

            Color accent = GodPickup.PickupColor(station.Kind);
            Fill(new Rect(bubble.x + 14f, bubble.y + 12f, 3f, 23f), accent, 1f);
            Label(new Rect(bubble.x + 25f, bubble.y + 9f, width - 40f, 28f),
                GodPickup.DisplayName(station.Kind), headingStyle, Gold);
            if (seen)
                Label(new Rect(bubble.x + width - 90f, bubble.y + 10f, 76f, 24f), "Received", acquiredStyle, Acquired);
            Label(new Rect(bubble.x + 14f, bubble.y + 38f, width - 28f, 40f),
                Describe(station.Kind), textStyle, Text);

            bool ambroCanAcquire = ambro && !ambro.Abilities.Blessing.HasValue;
            bool siaCanAcquire = sia && !sia.Abilities.Blessing.HasValue;
            string prompt = ambroCanAcquire && siaCanAcquire ? "B / S / ↓ to receive"
                : ambroCanAcquire ? "B / S to receive"
                : siaCanAcquire ? "B / ↓ to receive"
                : "Use your held blessing first";
            Label(new Rect(bubble.x + 14f, bubble.y + 83f, width - 28f, 22f), prompt, promptStyle, Gold);
        }

        private void DrawProgress(Vector2 canvas)
        {
            const float width = 386f;
            var box = new Rect((canvas.x - width) * .5f, 18f, width, 42f);
            Fill(box, Panel, 10f);
            string progress = $"Blessings acquired  {AcquiredCount}/{Roster.Length}";
            if (AllAcquired)
                progress += "  ·  Continue together";
            Label(box, progress, progressStyle, AllAcquired ? Acquired : Gold);
        }

        private void DrawPlayerCard(PlayerContext player, float x, float screenHeight)
        {
            var box = new Rect(x, screenHeight - 74f, 264f, 56f);
            Fill(box, Panel, 9f);
            Label(new Rect(box.x + 13f, box.y + 5f, box.width - 26f, 22f),
                LocalGamepads.ContestantName(player.Id), headingStyle, HUDController.FollowerColor(player.Id));

            string status = player.Abilities.Blessing is GodKind kind
                ? $"{GodPickup.DisplayName(kind)}  ·  B / {(player.Id == 0 ? "S" : "↓")} to cast"
                : "No blessing held";
            Label(new Rect(box.x + 13f, box.y + 27f, box.width - 26f, 20f), status, promptStyle, Muted);
        }

        private static string Describe(GodKind kind) => kind switch
        {
            GodKind.Hera => "Pull the other player toward you.",
            GodKind.Athena => "Swap places with the other player after a short warning.",
            GodKind.Ares => "Send a homing blast that briefly freezes the other player.",
            _ => "Grow, jump higher, and briefly shield yourself from rival blessings."
        };

        private void InitializeStyles()
        {
            if (headingStyle != null)
                return;

            headingStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
            nameStyle = new GUIStyle(headingStyle) { fontSize = 15, alignment = TextAnchor.MiddleCenter };
            textStyle = new GUIStyle(GUI.skin.label) { fontSize = 16, wordWrap = true };
            promptStyle = new GUIStyle(GUI.skin.label) { fontSize = 15 };
            progressStyle = new GUIStyle(headingStyle) { alignment = TextAnchor.MiddleCenter };
            acquiredStyle = new GUIStyle(promptStyle) { fontSize = 13, alignment = TextAnchor.MiddleRight };
        }

        private static void Label(Rect rect, string value, GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            GUI.Label(rect, value, style);
        }

        private static void Fill(Rect rect, Color color, float radius = 0f) =>
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
    }
}
