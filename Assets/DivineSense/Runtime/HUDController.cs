using MicroSense;
using UnityEngine;

namespace DivineSense
{
    public sealed class HUDController : MonoBehaviour
    {
        public GameSession Session;
        public GodDirector Gods;
        [SerializeField] private Sprite followerSilhouette, athenaIcon, zeusIcon, heraIcon, aresIcon;

        private const int SeatLimit = 100;
        private const int SeatsPerTier = 10;
        private const float TierSpacing = 10.8f;
        private const float SeatArrivalDuration = .46f;
        private const float CrowdLossDuration = .72f;

        private static readonly Color PanelColor = new(.045f, .055f, .085f, .94f);
        private static readonly Color BorderColor = new(.30f, .35f, .45f, .72f);
        private static readonly Color TextColor = new(.96f, .96f, 1f);
        private static readonly Color MutedColor = new(.75f, .79f, .86f);
        private static readonly Color GemColor = new(1f, .89f, .62f);

        private readonly ArenaScoreDisplay[] scores = { new(), new() };
        private readonly float[,] seatArrivalEnds = new float[2, SeatLimit];
        private readonly float[] crowdLossEnds = new float[2];
        private GUIStyle status, mode, roundTime, clockLabel, clockValue;

        internal static Color FollowerColor(int player) => player == 0
            ? new Color(1f, .88f, .5f) : new Color(1f, .46f, .46f);

        internal static int FollowerSeatCount(int total) => total <= 0 ? 0 : Mathf.Min(SeatLimit, 1 + (total - 1) / 100);

        internal static Rect PlayerCard(int player, Vector2 canvas) =>
            new(player == 0 ? 22f : canvas.x - 288f, canvas.y - 66f, 266f, 52f);

        internal static Rect ScoreLabelRect(int player, Vector2 canvas)
        {
            Rect card = PlayerCard(player, canvas);
            return new Rect(card.x + (player == 0 ? 10f : 58f), card.y + 6f, 198f, 40f);
        }

        internal static Rect AbilityRect(int player, Vector2 canvas)
        {
            Rect card = PlayerCard(player, canvas);
            return new Rect(player == 0 ? card.xMax - 49f : card.x + 9f, card.y + 6f, 40f, 40f);
        }

        private void OnEnable()
        {
            foreach (PlayerContext player in Session.Registry.Players)
                player.Score.Changed += RecordFollowerChange;
        }

        private void OnDisable()
        {
            if (!Session || !Session.Registry) return;
            foreach (PlayerContext player in Session.Registry.Players)
                if (player && player.Score) player.Score.Changed -= RecordFollowerChange;
        }

        private void RecordFollowerChange(int player, int total, int delta)
        {
            if (delta == 0) return;

            float now = Time.unscaledTime;
            scores[player].RecordChange(delta, now);
            if (delta < 0)
            {
                crowdLossEnds[player] = now + CrowdLossDuration;
                return;
            }

            int currentSeats = FollowerSeatCount(total);
            for (int i = FollowerSeatCount(total - delta); i < currentSeats; i++)
                seatArrivalEnds[player, i] = now + SeatArrivalDuration;
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Session.IsPlaying || Session.IsShowingNarrative)
                return;

            InitializeStyles();
            Matrix4x4 previousMatrix = ResponsiveGui.ApplyScale(out Vector2 canvas);
            Color previousColor = GUI.color;

            DrawPlayer(Session.Registry.Players[0], canvas);
            DrawClocks(new Rect(canvas.x * .5f - 145f, 14f, 290f, 100f));
            DrawPlayer(Session.Registry.Players[1], canvas);

            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawPlayer(PlayerContext player, Vector2 canvas)
        {
            int id = player.Id;
            int total = player.Score.Total;
            int seats = FollowerSeatCount(total);
            int tiers = (seats + SeatsPerTier - 1) / SeatsPerTier;
            float now = Time.unscaledTime;
            Rect card = PlayerCard(id, canvas);
            Color accent = FollowerColor(id);

            DrawAudience(id, card, seats, tiers, now);
            DrawPlayerStatus(player, card, tiers);
            DrawPanel(card, accent);
            scores[id].Draw(ScoreLabelRect(id, canvas), total, accent, now);
            DrawAbility(player, AbilityRect(id, canvas));
        }

        private void DrawAudience(int player, Rect card, int seats, int tiers, float now)
        {
            if (seats == 0 || !followerSilhouette) return;

            for (int tier = tiers - 1; tier >= 0; tier--)
            {
                float width = TierWidth(tier);
                float y = card.y - 6f - tier * TierSpacing;
                DrawFill(new Rect(card.center.x - width * .5f, y + 3f, width, 2f),
                    new Color(.11f, .085f, .12f, .57f));
            }

            Texture2D texture = followerSilhouette.texture;
            Rect source = followerSilhouette.rect;
            Rect uv = SpriteUv(source, texture);
            float aspect = source.width / source.height;
            float loss = Mathf.Clamp01((crowdLossEnds[player] - now) / CrowdLossDuration);
            Color supporter = player == 0 ? Color.white : new Color(1f, .69f, .77f);
            Color tint = Color.Lerp(supporter, new Color(1f, .36f, .43f, .73f), loss);
            float direction = player == 0 ? 1f : -1f;

            for (int i = seats - 1; i >= 0; i--)
            {
                int tier = i / SeatsPerTier;
                float column = i % SeatsPerTier - (SeatsPerTier - 1) * .5f;
                float stagger = (tier & 1) == 0 ? 0f : 4f;
                float x = card.center.x + direction * (column * TierWidth(tier) / SeatsPerTier + stagger);
                float entrance = Mathf.Clamp01((seatArrivalEnds[player, i] - now) / SeatArrivalDuration);
                float height = (20f - tier * .37f) * (1f + .18f * Mathf.Sin(entrance * Mathf.PI) - .3f * entrance);
                float y = card.y - 6f - tier * TierSpacing + Mathf.Abs(column) * .56f + 12f * entrance + 4f * loss;
                var bounds = new Rect(x - height * aspect * .5f, y - height, height * aspect, height);

                GUI.color = new Color(.16f, .12f, .18f, .87f);
                GUI.DrawTextureWithTexCoords(new Rect(bounds.x + 1f, bounds.y + 1.6f, bounds.width, bounds.height), texture, uv);
                GUI.color = Color.Lerp(tint, Color.white, .65f * entrance);
                GUI.DrawTextureWithTexCoords(bounds, texture, uv);
            }
        }

        private static float TierWidth(int tier) => 234f - tier * 1.4f;

        private void DrawAbility(PlayerContext player, Rect tile)
        {
            DrawFill(tile, new Color(.13f, .16f, .22f, .98f));
            Sprite icon = player.Abilities.Blessing switch
            {
                GodKind.Athena => athenaIcon,
                GodKind.Zeus => zeusIcon,
                GodKind.Hera => heraIcon,
                GodKind.Ares => aresIcon,
                _ => null
            };
            if (icon)
                DrawSprite(new Rect(tile.x + 3f, tile.y + 3f, 34f, 34f), icon,
                    player.CanAct && !player.Status.Frozen ? 1f : .55f);
        }

        private void DrawPlayerStatus(PlayerContext player, Rect card, int tiers)
        {
            string label;
            Color color = MutedColor;
            if (player.Life.State == LifeState.RespawnPlacement)
                label = $"Place cross · {player.Respawn.Remaining:0.0}s";
            else if (player.Status.Frozen)
                label = $"Stunned · {Mathf.CeilToInt(player.Status.FreezeRemaining)}s";
            else if (player.Status.ShieldedFromGodPowers)
            {
                label = $"Shield · {Mathf.CeilToInt(player.Status.GrownUntil - Session.Now)}s";
                color = new Color(.64f, .88f, 1f);
            }
            else return;

            Rect tag = new(card.center.x - 69f, card.y - 36f - tiers * TierSpacing, 138f, 21f);
            DrawFill(tag, PanelColor);
            DrawLabel(tag, label, status, color);
        }

        private void DrawClocks(Rect card)
        {
            bool heaven = Session.World.CurrentMode == SceneMode.Heaven;
            Color accent = heaven ? new Color(.68f, .87f, 1f) : new Color(1f, .63f, .60f);
            DrawPanel(card, accent);
            DrawLabel(new Rect(card.x + 14f, card.y + 6f, 110f, 32f), heaven ? "HEAVEN" : "HELL", mode, accent);

            float roundRemaining = Mathf.Max(0f, Session.Settings.RoundDuration - Session.Now);
            int seconds = Mathf.CeilToInt(roundRemaining);
            DrawLabel(new Rect(card.xMax - 116f, card.y + 4f, 102f, 36f),
                $"{seconds / 60:00}:{seconds % 60:00}", roundTime, TextColor);
            DrawLine(card);

            float flip = Session.World.FlipRemaining;
            float blessing = Gods.BlessingRemaining;
            DrawClock(card, 14f, "NEXT FLIP", flip, roundRemaining, accent);
            DrawClock(card, card.width * .5f + 6f, "NEXT BLESSING", blessing, roundRemaining, GemColor);
        }

        private void DrawClock(Rect card, float x, string label, float time, float roundRemaining, Color accent)
        {
            DrawLabel(new Rect(card.x + x, card.y + 48f, 132f, 18f), label, clockLabel, MutedColor);
            DrawLabel(new Rect(card.x + x, card.y + 65f, 132f, 25f),
                time < roundRemaining ? $"{Mathf.CeilToInt(time)}s" : "—", clockValue, accent);
        }

        private static void DrawSprite(Rect bounds, Sprite sprite, float opacity)
        {
            Texture2D texture = sprite.texture;
            Rect source = sprite.rect;
            float fit = Mathf.Min(bounds.width / source.width, bounds.height / source.height);
            Vector2 size = source.size * fit;
            GUI.color = new Color(1f, 1f, 1f, opacity);
            GUI.DrawTextureWithTexCoords(new Rect(bounds.center - size * .5f, size), texture, SpriteUv(source, texture));
        }

        private static Rect SpriteUv(Rect source, Texture2D texture) =>
            new(source.x / texture.width, source.y / texture.height,
                source.width / texture.width, source.height / texture.height);

        private static void DrawPanel(Rect rect, Color accent)
        {
            DrawFill(rect, BorderColor);
            DrawFill(new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f), PanelColor);
            DrawFill(new Rect(rect.x, rect.y, rect.width, 2f), accent);
        }

        private static void DrawLine(Rect rect) =>
            DrawFill(new Rect(rect.x + 14f, rect.y + 42f, rect.width - 28f, 1f), BorderColor);

        private static void DrawFill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        private static void DrawLabel(Rect rect, string value, GUIStyle style, Color color)
        {
            GUI.color = color;
            GUI.Label(rect, value, style);
        }

        private void InitializeStyles()
        {
            if (status != null) return;

            status = LabelStyle(13, FontStyle.Bold, TextAnchor.MiddleCenter);
            mode = LabelStyle(19, FontStyle.Bold);
            roundTime = LabelStyle(27, FontStyle.Bold, TextAnchor.MiddleRight);
            clockLabel = LabelStyle(11, FontStyle.Bold);
            clockValue = LabelStyle(17, FontStyle.Bold);
        }

        private static GUIStyle LabelStyle(int size, FontStyle weight = FontStyle.Normal,
            TextAnchor align = TextAnchor.MiddleLeft) => new(GUI.skin.label)
        {
            fontSize = size,
            fontStyle = weight,
            alignment = align,
            padding = new RectOffset(),
            normal = { textColor = Color.white }
        };
    }
}
