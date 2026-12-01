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
        private const int FrontRowSeats = 14;
        private const float SeatSpacing = 16f;
        private const float RowSpacing = 11.5f;
        private const float SeatArrivalDuration = .46f;
        private const float CrowdLossDuration = .72f;
        private const float EdgeMargin = 22f;
        private const float BottomMargin = 14f;
        private const float AbilitySize = 58f;
        private const float AbilityLift = 8f;
        private const float AbilityRingInset = 2f;
        private const float AbilityRingWidth = 4f;
        private const float AbilityPulsePeriod = 1.25f;
        private const int BlessingArcSize = 128;
        private const int BlessingArcSteps = 360;
        private const float BenchGap = 16f;
        private const float BenchWidth = 248f;
        private const float BenchHeight = 52f;
        private const float OffscreenArrowInset = 16f;
        private const float OffscreenArrowRadius = 12f;
        private const float OffscreenArrowSeparation = 28f;
        private const float ArenaObjectiveDuration = 3f;

        private static readonly Color DividerColor = new(.81f, .60f, .33f, .58f);
        private static readonly Color TextColor = new(.99f, .96f, .92f);
        private static readonly Color MutedColor = new(.87f, .84f, .90f);
        private static readonly Color GemColor = new(1f, .89f, .62f);
        private static readonly Color WoodOutline = new(.22f, .115f, .095f);
        private static readonly Color WoodFront = new(.42f, .23f, .16f);
        private static readonly Color WoodSeat = new(.68f, .41f, .23f);
        private static readonly Color WoodHighlight = new(.85f, .61f, .35f);
        private static readonly Color Brass = new(.78f, .57f, .34f);
        private static readonly Color HudShadow = new(.10f, .065f, .095f, .68f);
        private static readonly Color AmbroArrowColor = new Color32(255, 218, 77, 255);
        private static readonly Color SiaArrowColor = new Color32(255, 97, 94, 255);

        private readonly ArenaScoreDisplay[] scores = { new(), new() };
        private readonly float[,] seatArrivalEnds = new float[2, SeatLimit];
        private readonly float[] crowdLossEnds = new float[2];
        private readonly float[] blessingGrantedAt = new float[2];
        private GUIStyle status, mode, roundTime, clockLabel, clockValue, abilityPrompt, arenaObjective;
        private Texture2D blessingArc;
        private (float Step, float Coverage)[] blessingArcSamples;
        private Color32[] blessingArcPixels;
        private int blessingArcStep = -1;

        internal static Color FollowerColor(int player) => player == 0
            ? new Color(1f, .88f, .5f) : new Color(1f, .63f, .64f);

        internal static int FollowerSeatCount(int total) => total <= 0 ? 0 : Mathf.Min(SeatLimit, 1 + (total - 1) / 100);

        internal static Rect BenchRect(int player, Vector2 canvas)
        {
            float inset = EdgeMargin + AbilitySize + BenchGap;
            float x = player == 0 ? inset : canvas.x - inset - BenchWidth;
            return new Rect(x, canvas.y - BottomMargin - BenchHeight, BenchWidth, BenchHeight);
        }

        internal static Rect ScoreLabelRect(int player, Vector2 canvas)
        {
            Rect bench = BenchRect(player, canvas);
            return new Rect(bench.x + 28f, bench.y + 9f, bench.width - 56f, 27f);
        }

        internal static Rect AbilityRect(int player, Vector2 canvas)
        {
            float x = player == 0 ? EdgeMargin : canvas.x - EdgeMargin - AbilitySize;
            return new Rect(x, canvas.y - BottomMargin - AbilityLift - AbilitySize, AbilitySize, AbilitySize);
        }

        private static Rect AbilityPromptRect(Rect circle) => new(circle.center.x - 12f, circle.yMin - 17f, 24f, 14f);

        private void OnEnable()
        {
            foreach (PlayerContext player in Session.Registry.Players)
            {
                if (Session.Trial == TrialLevel.Arena)
                    player.Score.Changed += RecordFollowerChange;
                player.Abilities.BlessingGranted += RecordBlessingGrant;
            }
        }

        private void OnDisable()
        {
            if (!Session || !Session.Registry) return;
            foreach (PlayerContext player in Session.Registry.Players)
            {
                if (!player) continue;
                if (Session.Trial == TrialLevel.Arena && player.Score) player.Score.Changed -= RecordFollowerChange;
                if (player.Abilities) player.Abilities.BlessingGranted -= RecordBlessingGrant;
            }
        }

        private void OnDestroy()
        {
            if (blessingArc) Destroy(blessingArc);
        }

        private void RecordBlessingGrant(PlayerContext player, GodKind _) => blessingGrantedAt[player.Id] = Time.unscaledTime;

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
            PlayerContext[] players = Session.Registry.Players;

            if (Session.Trial == TrialLevel.Arena)
            {
                float blessingProgress = BlessingProgress();
                Rect clock = new(canvas.x * .5f - 145f, 14f, 290f, 82f);
                DrawPlayer(players[0], canvas, blessingProgress);
                DrawClocks(clock);
                DrawPlayer(players[1], canvas, blessingProgress);
                DrawOffscreenPlayers(canvas, clock);
                DrawArenaObjective(canvas);
            }
            else
            {
                float now = Time.unscaledTime;
                foreach (PlayerContext player in players)
                    DrawAbility(player, AbilityRect(player.Id, canvas), FollowerColor(player.Id), 0f, now);
            }

            GUI.color = previousColor;
            GUI.matrix = previousMatrix;
        }

        private void DrawArenaObjective(Vector2 canvas)
        {
            if (Session.Now >= ArenaObjectiveDuration)
                return;

            const string text = "Collect gems to gain followers";
            float opacity = 1f - Session.Now / ArenaObjectiveDuration;
            Color outline = HudShadow;
            outline.a = opacity;
            Color gold = GemColor;
            gold.a = opacity;
            DrawLabel(new Rect(new Vector2(-2f, 0f), canvas), text, arenaObjective, outline);
            DrawLabel(new Rect(new Vector2(2f, 0f), canvas), text, arenaObjective, outline);
            DrawLabel(new Rect(new Vector2(0f, -2f), canvas), text, arenaObjective, outline);
            DrawLabel(new Rect(new Vector2(0f, 2f), canvas), text, arenaObjective, outline);
            DrawLabel(new Rect(Vector2.zero, canvas), text, arenaObjective, gold);
        }

        private void DrawOffscreenPlayers(Vector2 canvas, Rect clock)
        {
            PlayerContext[] players = Session.Registry.Players;
            Rect view = Session.World.VisibleBounds;
            bool showAmbro = TryGetOffscreenArrow(players[0], view, canvas, out Vector2 ambro, out Vector2 ambroDirection);
            bool showSia = TryGetOffscreenArrow(players[1], view, canvas, out Vector2 sia, out Vector2 siaDirection);

            if (showAmbro && showSia && (ambro - sia).sqrMagnitude < OffscreenArrowSeparation * OffscreenArrowSeparation)
            {
                // Separate the arrows along the edge when both players leave together.
                int axis = Mathf.Abs(ambroDirection.x) > Mathf.Abs(ambroDirection.y) ? 1 : 0;
                float halfGap = OffscreenArrowSeparation * .5f;
                float middle = Mathf.Clamp((ambro[axis] + sia[axis]) * .5f,
                    OffscreenArrowInset + halfGap, canvas[axis] - OffscreenArrowInset - halfGap);
                float offset = ambro[axis] <= sia[axis] ? -halfGap : halfGap;
                ambro[axis] = middle + offset;
                sia[axis] = middle - offset;
            }

            if (showAmbro) DrawOffscreenArrow(ambro, ambroDirection, clock, AmbroArrowColor);
            if (showSia) DrawOffscreenArrow(sia, siaDirection, clock, SiaArrowColor);
        }

        private static bool TryGetOffscreenArrow(PlayerContext player, Rect view, Vector2 canvas,
            out Vector2 center, out Vector2 direction)
        {
            center = direction = default;
            if (!player.CanAct) return false;

            // Use the same position as the death check, with the tighter camera bounds.
            Vector2 position = player.Motor.Body.position;
            Vector2 edge = new(Mathf.Clamp(position.x, view.xMin, view.xMax),
                Mathf.Clamp(position.y, view.yMin, view.yMax));
            Vector2 canvasPerUnit = new(canvas.x / view.width, canvas.y / view.height);
            Vector2 beyondEdge = position - edge;
            if (beyondEdge.x == 0f && beyondEdge.y == 0f) return false;

            direction = new Vector2(beyondEdge.x * canvasPerUnit.x, -beyondEdge.y * canvasPerUnit.y);
            center = new Vector2(
                Mathf.Clamp((edge.x - view.xMin) * canvasPerUnit.x, OffscreenArrowInset, canvas.x - OffscreenArrowInset),
                Mathf.Clamp((view.yMax - edge.y) * canvasPerUnit.y, OffscreenArrowInset, canvas.y - OffscreenArrowInset));
            return true;
        }

        private static void DrawOffscreenArrow(Vector2 center, Vector2 direction, Rect clock, Color color)
        {
            const float clockClearance = OffscreenArrowRadius + 6f;
            if (Inset(clock, -clockClearance).Contains(center))
                center.y = clock.yMax + clockClearance;

            Vector2 radius = Vector2.one * OffscreenArrowRadius;
            DrawRoundedFill(new Rect(center - radius, radius * 2f), OffscreenArrowRadius, new Color(.14f, .09f, .13f, .95f));

            Matrix4x4 previousMatrix = GUI.matrix;
            float angle = Mathf.Atan2(direction.x, -direction.y) * Mathf.Rad2Deg;
            Matrix4x4 arrow = previousMatrix * Matrix4x4.TRS(center, Quaternion.AngleAxis(angle, Vector3.forward), Vector3.one);
            GUI.matrix = arrow;
            DrawRoundedFill(new Rect(-1.5f, -7f, 3f, 14f), 1.5f, color);

            Vector3 tip = new(0f, -5.5f, 0f);
            Rect wing = new(-1.5f, -1.5f, 3f, 9f);
            GUI.matrix = arrow * Matrix4x4.TRS(tip, Quaternion.AngleAxis(47f, Vector3.forward), Vector3.one);
            DrawRoundedFill(wing, 1.5f, color);
            GUI.matrix = arrow * Matrix4x4.TRS(tip, Quaternion.AngleAxis(-47f, Vector3.forward), Vector3.one);
            DrawRoundedFill(wing, 1.5f, color);
            GUI.matrix = previousMatrix;
        }

        private void DrawPlayer(PlayerContext player, Vector2 canvas, float blessingProgress)
        {
            int id = player.Id;
            int total = player.Score.Total;
            int seats = FollowerSeatCount(total);
            int rows = AudienceRowCount(seats);
            float now = Time.unscaledTime;
            Rect bench = BenchRect(id, canvas);
            Color accent = FollowerColor(id);

            DrawAudience(id, bench, seats, rows, now);
            DrawPlayerStatus(player, bench, rows);
            DrawBench(bench);
            scores[id].Draw(ScoreLabelRect(id, canvas), total, accent, now);
            DrawAbility(player, AbilityRect(id, canvas), accent, blessingProgress, now);
        }

        // Sum the capacities of the wider rows below this one.
        private static int FirstSeatInRow(int row) => row * (2 * FrontRowSeats - row + 1) / 2;

        private static int AudienceRowCount(int seats)
        {
            int rows = 0;
            while (FirstSeatInRow(rows) < seats)
                rows++;
            return rows;
        }

        private static float SeatOffset(int position, int rowSeats)
        {
            // Fill from the center out. Even rows start a half-seat from center so
            // every seat above the front row lines up between two below it.
            int side = position % 2;
            float distance = position / 2 + (rowSeats % 2 == 0 ? .5f : side);
            return (side == 0 ? distance : -distance) * SeatSpacing;
        }

        private void DrawAudience(int player, Rect bench, int seats, int rows, float now)
        {
            if (seats == 0 || !followerSilhouette) return;

            Texture2D texture = followerSilhouette.texture;
            Rect source = followerSilhouette.rect;
            Rect uv = SpriteUv(source, texture);
            float aspect = source.width / source.height;
            float loss = Mathf.Clamp01((crowdLossEnds[player] - now) / CrowdLossDuration);
            Color supporter = player == 0 ? Color.white : new Color(1f, .69f, .77f);
            Color tint = Color.Lerp(supporter, new Color(1f, .36f, .43f, .73f), loss);
            float direction = player == 0 ? 1f : -1f;

            for (int row = rows - 1; row >= 0; row--)
            {
                int rowSeats = FrontRowSeats - row;
                int first = FirstSeatInRow(row);
                int last = Mathf.Min(seats, first + rowSeats) - 1;
                float baseline = bench.y + 1f - row * RowSpacing + 4f * loss;
                for (int i = last; i >= first; i--)
                {
                    float x = bench.center.x + direction * SeatOffset(i - first, rowSeats);
                    float entrance = Mathf.Clamp01((seatArrivalEnds[player, i] - now) / SeatArrivalDuration);
                    float height = (20f - row * .3f) * (1f + .18f * Mathf.Sin(entrance * Mathf.PI) - .3f * entrance);
                    float y = baseline + 12f * entrance;
                    var bounds = new Rect(x - height * aspect * .5f, y - height, height * aspect, height);

                    GUI.color = new Color(.16f, .12f, .18f, .87f);
                    GUI.DrawTextureWithTexCoords(new Rect(bounds.x + 1f, bounds.y + 1.6f, bounds.width, bounds.height), texture, uv);
                    GUI.color = Color.Lerp(tint, Color.white, .65f * entrance);
                    GUI.DrawTextureWithTexCoords(bounds, texture, uv);
                }
            }
        }

        private static void DrawBench(Rect bench)
        {
            float left = bench.x;
            float right = bench.xMax;
            float top = bench.y;
            float width = bench.width;

            DrawRoundedFill(new Rect(left + 10f, bench.yMax - 5f, width - 20f, 7f), 3f, HudShadow);
            DrawBenchLeg(left + 15f, top + 29f);
            DrawBenchLeg(right - 30f, top + 29f);

            DrawRoundedFill(new Rect(left + 4f, top + 6f, width - 8f, 33f), 4f, WoodOutline);
            DrawRoundedFill(new Rect(left + 6f, top + 8f, width - 12f, 28f), 3f, WoodFront);
            DrawRoundedFill(new Rect(left + 10f, top + 12f, width - 42f, 2f), 1f, new Color(.62f, .36f, .23f, .65f));
            DrawRoundedFill(new Rect(left + 34f, top + 31f, width - 44f, 2f), 1f, WoodOutline);
            DrawRoundedFill(new Rect(left + 14f, top + 24f, 18f, 3f), 1.5f, new Color(.33f, .17f, .13f));
            DrawRoundedFill(new Rect(right - 35f, top + 17f, 22f, 3f), 1.5f, new Color(.33f, .17f, .13f));

            DrawRoundedFill(new Rect(left + 18f, top + 18f, 4f, 4f), 2f, Brass);
            DrawRoundedFill(new Rect(right - 22f, top + 22f, 4f, 4f), 2f, Brass);
            DrawRoundedFill(new Rect(left, top, width, 10f), 4f, WoodOutline);
            DrawRoundedFill(new Rect(left + 2f, top, width - 4f, 7f), 3f, WoodSeat);
            DrawRoundedFill(new Rect(left + 5f, top + 1f, width - 10f, 2f), 1f, WoodHighlight);
        }

        private static void DrawBenchLeg(float x, float y)
        {
            DrawRoundedFill(new Rect(x, y, 15f, 23f), 3f, WoodOutline);
            DrawRoundedFill(new Rect(x + 2f, y, 9f, 20f), 2f, WoodFront);
            DrawRoundedFill(new Rect(x + 3f, y + 9f, 2f, 8f), 1f, WoodSeat);
        }

        private static bool CanCastBlessing(PlayerContext player) =>
            player.Abilities.IsReady && player.CanAct && !player.Status.Frozen;

        private float BlessingProgress()
        {
            float remaining = Gods.BlessingRemaining;
            float roundRemaining = Session.Settings.RoundDuration - Session.Now;
            return remaining < roundRemaining ? Mathf.Clamp01(1f - remaining / Session.Settings.GodInterval) : 0f;
        }

        private void DrawAbility(PlayerContext player, Rect circle, Color accent, float blessingProgress, float now)
        {
            Sprite icon = player.Abilities.Blessing switch
            {
                GodKind.Athena => athenaIcon,
                GodKind.Zeus => zeusIcon,
                GodKind.Hera => heraIcon,
                GodKind.Ares => aresIcon,
                _ => null
            };
            float radius = circle.width * .5f;
            bool ready = icon && CanCastBlessing(player);
            float pulse = 0f;
            if (ready)
            {
                pulse = .5f + .5f * Mathf.Cos((now - blessingGrantedAt[player.Id]) * (2f * Mathf.PI / AbilityPulsePeriod));
                float spread = 2f + 4f * pulse;
                Color halo = accent;
                halo.a = .18f + .28f * pulse;
                DrawRoundedFill(Inset(circle, -spread), radius + spread, halo);
            }

            DrawRoundedFill(new Rect(circle.x, circle.y + 3f, circle.width, circle.height), radius, HudShadow);
            DrawRoundedFill(circle, radius, new Color(.16f, .10f, .13f));
            DrawRoundedFill(Inset(circle, AbilityRingInset), radius - AbilityRingInset, new Color(.40f, .29f, .27f));
            DrawRoundedFill(Inset(circle, 6f), radius - 6f, new Color(.28f, .17f, .18f));

            Color well = new(.16f, .12f, .18f);
            if (ready) well = Color.Lerp(well, accent, .15f + .22f * pulse);
            DrawRoundedFill(Inset(circle, 7f), radius - 7f, well);
            DrawBlessingArc(circle, blessingProgress);
            if (icon)
                DrawSprite(Inset(circle, 9f - 2f * pulse), icon, ready ? 1f : .55f);

            if (ready)
            {
                Rect prompt = AbilityPromptRect(circle);
                DrawRoundedFill(prompt, 4f, WoodOutline);
                DrawRoundedFill(Inset(prompt, 1f), 3f, Color.Lerp(Brass, accent, .55f + .25f * pulse));
                DrawLabel(prompt, "[B]", abilityPrompt, new Color(.18f, .10f, .13f));
            }
        }

        private void DrawBlessingArc(Rect circle, float progress)
        {
            int step = Mathf.RoundToInt(progress * BlessingArcSteps);
            if (step == 0) return;
            if (!blessingArc) InitializeBlessingArc();

            // Both slots share the same clock texture. Refresh it only when the sweep moves.
            if (step != blessingArcStep)
            {
                float tip = step == BlessingArcSteps ? step + 1f : step;
                for (int i = 0; i < blessingArcPixels.Length; i++)
                {
                    var sample = blessingArcSamples[i];
                    byte alpha = (byte)(255f * sample.Coverage * Mathf.Clamp01(tip - sample.Step + .5f));
                    blessingArcPixels[i] = new Color32(255, 255, 255, alpha);
                }
                blessingArc.SetPixels32(blessingArcPixels);
                blessingArc.Apply(updateMipmaps: false);
                blessingArcStep = step;
            }

            GUI.color = GemColor;
            GUI.DrawTexture(circle, blessingArc);
            float angle = step * (2f * Mathf.PI / BlessingArcSteps);
            float ringCenter = circle.width * .5f - AbilityRingInset - AbilityRingWidth * .5f;
            Vector2 tipCenter = circle.center + new Vector2(Mathf.Sin(angle), -Mathf.Cos(angle)) * ringCenter;
            DrawRoundedFill(new Rect(tipCenter - Vector2.one * 2.5f, Vector2.one * 5f), 2.5f, TextColor);
        }

        private void InitializeBlessingArc()
        {
            blessingArc = new Texture2D(BlessingArcSize, BlessingArcSize, TextureFormat.RGBA32, mipChain: false)
            {
                name = "Blessing Countdown",
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.HideAndDontSave
            };
            blessingArcSamples = new (float Step, float Coverage)[BlessingArcSize * BlessingArcSize];
            blessingArcPixels = new Color32[blessingArcSamples.Length];
            float center = (BlessingArcSize - 1f) * .5f;
            float unitsPerPixel = AbilitySize / BlessingArcSize;
            float outer = AbilitySize * .5f - AbilityRingInset;
            float inner = outer - AbilityRingWidth;

            for (int y = 0; y < BlessingArcSize; y++)
            for (int x = 0; x < BlessingArcSize; x++)
            {
                Vector2 offset = new Vector2(x - center, y - center) * unitsPerPixel;
                float radius = offset.magnitude;
                float edge = Mathf.Min(radius - inner, outer - radius);
                float coverage = Mathf.Clamp01(edge / unitsPerPixel + .5f);
                // Texture coordinates start at the bottom, so this angle sweeps clockwise from twelve.
                float angle = Mathf.Repeat(Mathf.Atan2(offset.x, offset.y) / (2f * Mathf.PI), 1f);
                blessingArcSamples[y * BlessingArcSize + x] = (angle * BlessingArcSteps, coverage);
            }
        }

        private void DrawPlayerStatus(PlayerContext player, Rect bench, int rows)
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

            Rect tag = new(bench.center.x - 69f, bench.y - 35f - rows * RowSpacing, 138f, 21f);
            TextBoxSkin.Draw(tag);
            DrawLabel(tag, label, status, color);
        }

        private void DrawClocks(Rect card)
        {
            bool heaven = Session.World.CurrentMode == SceneMode.Heaven;
            Color accent = heaven ? new Color(.68f, .87f, 1f) : new Color(1f, .63f, .60f);
            TextBoxSkin.Draw(card);
            DrawLabel(new Rect(card.x + 14f, card.y + 6f, 110f, 32f), heaven ? "HEAVEN" : "HELL", mode, accent);

            float roundRemaining = Mathf.Max(0f, Session.Settings.RoundDuration - Session.Now);
            int seconds = Mathf.CeilToInt(roundRemaining);
            DrawLabel(new Rect(card.xMax - 116f, card.y + 4f, 102f, 36f),
                $"{seconds / 60:00}:{seconds % 60:00}", roundTime, TextColor);
            DrawLine(card);

            float flip = Session.World.FlipRemaining;
            DrawLabel(new Rect(card.x + 14f, card.y + 49f, 132f, 23f), "NEXT FLIP", clockLabel, MutedColor);
            DrawLabel(new Rect(card.xMax - 116f, card.y + 49f, 102f, 23f),
                flip < roundRemaining ? $"{Mathf.CeilToInt(flip)}s" : "—", clockValue, accent);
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

        private static void DrawLine(Rect rect) =>
            DrawFill(new Rect(rect.x + 14f, rect.y + 42f, rect.width - 28f, 1f), DividerColor);

        private static void DrawFill(Rect rect, Color color)
        {
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }

        private static Rect Inset(Rect rect, float amount) =>
            Rect.MinMaxRect(rect.xMin + amount, rect.yMin + amount, rect.xMax - amount, rect.yMax - amount);

        private static void DrawRoundedFill(Rect rect, float radius, Color color)
        {
            GUI.color = Color.white;
            GUI.DrawTexture(rect, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0f, color, 0f, radius);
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
            clockValue = LabelStyle(17, FontStyle.Bold, TextAnchor.MiddleRight);
            abilityPrompt = LabelStyle(12, FontStyle.Bold, TextAnchor.MiddleCenter);
            arenaObjective = LabelStyle(46, FontStyle.Bold, TextAnchor.MiddleCenter);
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
