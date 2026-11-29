using System.Collections.Generic;
using UnityEngine;

namespace DivineSense
{
    public sealed class PlatformSpawner : MonoBehaviour
    {
        public GameSession Session;
        public Transform Root;
        [Tooltip("Disable to use only the platforms placed in this scene.")]
        public bool GeneratePlatforms = true;
        [SerializeField] private Transform startingDais;
        [SerializeField, Min(0f), Tooltip("Use zero to keep the shared platform spacing.")]
        private float rowSpacingOverride;

        private const float PlatformThickness = .35f;
        private const float MinimumPlatformGap = 1.1f;
        private const float OuterWidthScale = .58f;
        private const float OuterInwardShift = .16f;
        private const float OuterHorizontalJitter = 1.7f;
        private const float MissingOuterLaneChance = .4f;
        private const float RouteLandingOverlap = .55f;
        private float routeDirection;
        private float nextRowSpacing;
        private bool initialized;
        private float[] laneOffsets;
        private readonly List<Row> rows = new List<Row>();
        private bool UsesArenaLayout => Session.Trial == TrialLevel.Arena;

        // A row follows its surviving platforms rather than an elapsed-time estimate.
        private sealed class Row
        {
            public readonly List<Transform> Platforms = new List<Transform>();
            public readonly List<float> Offsets = new List<float>();
            public Transform Anchor { get; private set; }
            public int RouteIndex;
            private float anchorOffset;

            public void Add(Transform platform, float height)
            {
                Platforms.Add(platform);
                Offsets.Add(platform.position.y - height);
            }

            public void AnchorTo(Transform platform, float height)
            {
                Anchor = platform;
                anchorOffset = platform.position.y - height;
            }

            public bool TryGetHeight(bool requireAnchor, out float height)
            {
                if (Anchor)
                {
                    height = Anchor.position.y - anchorOffset;
                    return true;
                }
                if (!requireAnchor)
                {
                    for (int i = 0; i < Platforms.Count; i++)
                        if (Platforms[i]) { height = Platforms[i].position.y - Offsets[i]; return true; }
                }
                height = 0;
                return false;
            }

            public void CullSurvivingPlatforms()
            {
                foreach (Transform platform in Platforms)
                {
                    if (!platform) continue;
                    platform.gameObject.SetActive(false);
                    Object.Destroy(platform.gameObject);
                }
            }
        }

        private void Start() => PopulateInitialPlatforms();

        public void PopulateInitialPlatforms()
        {
            if (!GeneratePlatforms || initialized) return;
            initialized = true;
            if (UsesArenaLayout)
                routeDirection = Random.value < .5f ? -1f : 1f;
            Rect bounds = Session.World.VisibleBounds;
            if (startingDais)
            {
                float daisHeight = startingDais.position.y;
                SpawnRow(daisHeight, isDaisRow: true);
                for (float y = daisHeight + SampleSpacing(); y < bounds.yMax + 1; y += SampleSpacing())
                    SpawnRow(y);
                for (float y = daisHeight - SampleSpacing(); y > bounds.yMin - 1; y -= SampleSpacing())
                    SpawnRow(y);
            }
            else
            {
                for (float y = bounds.yMin + 1; y < bounds.yMax + 1; y += SampleSpacing())
                    SpawnRow(y);
            }
            nextRowSpacing = SampleSpacing();
        }

        private float SampleSpacing()
        {
            GameSettings settings = Session.Settings;
            float spacing = rowSpacingOverride > 0 ? rowSpacingOverride : settings.PlatformSpacing;
            return Mathf.Max(.5f, spacing +
                Random.Range(-settings.PlatformSpacingVariation, settings.PlatformSpacingVariation));
        }

        private void Update()
        {
            if (!GeneratePlatforms || !Session.IsPlaying) return;
            float velocity = Session.World.ScrollVelocity;
            if (velocity == 0f) return;

            bool movingDown = velocity < 0f;
            bool trackStableRoute = UsesArenaLayout;
            float frontier = movingDown ? float.NegativeInfinity : float.PositiveInfinity;
            for (int i = rows.Count - 1; i >= 0; i--)
            {
                if (!rows[i].TryGetHeight(trackStableRoute, out float height))
                {
                    // Once the steady landing scrolls out, side remnants must not
                    // reserve this row or obstruct its replacement after a reversal.
                    if (trackStableRoute) rows[i].CullSurvivingPlatforms();
                    rows.RemoveAt(i);
                    continue;
                }
                frontier = movingDown ? Mathf.Max(frontier, height) : Mathf.Min(frontier, height);
            }

            Rect bounds = Session.World.VisibleBounds;
            float entry = movingDown ? bounds.yMax + 1 : bounds.yMin - 1;
            float gap = movingDown ? entry - frontier : frontier - entry;
            // On reversal, keep the existing rows and wait for real space at the new edge.
            if (gap < nextRowSpacing) return;
            if (SpawnRow(entry)) nextRowSpacing = SampleSpacing();
        }

        private bool SpawnRow(float y, bool isDaisRow = false)
        {
            GameSettings settings = Session.Settings;
            Rect bounds = Session.World.VisibleBounds;
            int lanes = Mathf.Max(1, settings.PlatformLaneCount);
            float usableWidth = Mathf.Max(1, bounds.width - settings.PlatformEdgeInset * 2);
            float laneWidth = usableWidth / lanes;
            float[] centers = new float[lanes];
            float[] widths = new float[lanes];
            var row = new Row();
            if (isDaisRow)
            {
                row.Add(startingDais, y);
                row.AnchorTo(startingDais, y);
            }

            int centerLane = lanes / 2;
            bool fragileSides = UsesArenaLayout;
            int skippedLane = -1;
            if (fragileSides && !isDaisRow && lanes > 2 && Random.value < MissingOuterLaneChance)
            {
                skippedLane = Random.Range(0, lanes - 1);
                if (skippedLane >= centerLane) skippedLane++;
            }

            if (laneOffsets == null || laneOffsets.Length != lanes)
            {
                laneOffsets = new float[lanes];
                for (int lane = 0; lane < lanes; lane++)
                    laneOffsets[lane] = Random.Range(-settings.PlatformLaneStagger,
                        settings.PlatformLaneStagger);
                if (startingDais) laneOffsets[centerLane] = 0f;
            }

            PlatformScroller SpawnLane(int lane)
            {
                bool isCenterLane = lane == centerLane;
                float width = Random.Range(settings.PlatformMinimumWidth, settings.PlatformWidth);
                if (fragileSides && !isCenterLane) width *= OuterWidthScale;
                width = Mathf.Min(width, laneWidth * .85f);
                float center = bounds.center.x - usableWidth * .5f + laneWidth * (lane + .5f);
                float horizontalJitter = settings.PlatformHorizontalJitter;
                if (fragileSides && !isCenterLane)
                {
                    center = Mathf.Lerp(center, bounds.center.x, OuterInwardShift);
                    horizontalJitter = Mathf.Max(horizontalJitter, OuterHorizontalJitter);
                }
                float jitter = Mathf.Min(horizontalJitter, (laneWidth - width) * .5f);
                bool stable = isCenterLane && fragileSides;
                centers[lane] = stable
                    ? SteadyLandingX(y, width, bounds.center.x, usableWidth, row)
                    : center + Random.Range(-jitter, jitter);
                float height = y + laneOffsets[lane] + Random.Range(-settings.PlatformVerticalJitter,
                    settings.PlatformVerticalJitter);
                var platform = TrySpawnPlatform(centers[lane], height, width, y, row,
                    stable: stable);
                if (!fragileSides || platform) widths[lane] = width;
                return platform;
            }

            if (fragileSides && !isDaisRow)
            {
                var steadyPlatform = SpawnLane(centerLane);
                if (!steadyPlatform) return false;
                row.AnchorTo(steadyPlatform.transform, y);
            }

            for (int lane = 0; lane < lanes; lane++)
            {
                if (lane == skippedLane || (fragileSides && lane == centerLane)) continue;
                SpawnLane(lane);
            }

            if (lanes > 1 && Random.value < settings.PlatformConnectorChance)
                TrySpawnConnector(centers, widths, y, row);
            if (row.Platforms.Count == 0) return false;

            PopulateFollowers(row);
            rows.Add(row);
            return true;
        }

        private float SteadyLandingX(float y, float width, float arenaCenter, float usableWidth, Row row)
        {
            Row neighbor = null;
            float nearestDistance = float.PositiveInfinity;
            float heightDifference = 0f;
            foreach (Row candidate in rows)
            {
                if (!candidate.TryGetHeight(requireAnchor: true, out float height)) continue;
                float difference = y - height;
                if (Mathf.Abs(difference) >= nearestDistance) continue;
                neighbor = candidate;
                nearestDistance = Mathf.Abs(difference);
                heightDifference = difference;
            }

            if (neighbor != null)
                row.RouteIndex = neighbor.RouteIndex + (heightDifference > 0f ? 1 : -1);

            float amplitude = Mathf.Min(6f, usableWidth * .22f);
            float position = arenaCenter + Mathf.Sin(row.RouteIndex * .5f) * amplitude * routeDirection
                + Random.Range(-.35f, .35f);
            if (neighbor == null) return position;

            // Keep a shared landing area even where the route turns across the arena.
            float reach = Mathf.Max(0f, (width + Mathf.Abs(neighbor.Anchor.lossyScale.x)) * .5f - RouteLandingOverlap);
            float neighborX = neighbor.Anchor.position.x;
            return Mathf.Clamp(position, neighborX - reach, neighborX + reach);
        }

        private bool TrySpawnConnector(float[] centers, float[] widths, float y, Row row)
        {
            GameSettings settings = Session.Settings;
            int gapCount = centers.Length - 1;
            int firstGap = Random.Range(0, gapCount);
            float height = y + settings.PlatformConnectorHeight;
            int gapsToTry = UsesArenaLayout ? gapCount : 1;
            for (int i = 0; i < gapsToTry; i++)
            {
                int gap = (firstGap + i) % gapCount;
                if (widths[gap] <= 0f || widths[gap + 1] <= 0f) continue;
                float left = centers[gap] + widths[gap] * .5f + MinimumPlatformGap;
                float right = centers[gap + 1] - widths[gap + 1] * .5f - MinimumPlatformGap;
                float width = Mathf.Min(settings.PlatformMinimumWidth, right - left);
                if (width < 1f) continue;

                if (TrySpawnPlatform((left + right) * .5f, height, width, y, row)) return true;
            }
            return false;
        }

        private PlatformScroller TrySpawnPlatform(float x, float y, float width, float rowHeight, Row row,
            bool stable = false)
        {
            var position = new Vector2(x, y);
            var size = new Vector2(width, PlatformThickness);
            if (!HasClearance(position, size)) return null;

            GameSettings settings = Session.Settings;
            bool crumble = !stable && (UsesArenaLayout || Random.value < settings.CrumbleChance);
            var prefab = (crumble ? settings.CrumblePrefab : settings.PlatformPrefab).GetComponent<PlatformScroller>();
            var platform = SpawnScrolling(prefab, position, size);
            row.Add(platform.transform, rowHeight);
            return platform;
        }

        private PlatformScroller SpawnScrolling(PlatformScroller prefab, Vector2 position, Vector2 size)
        {
            var instance = Instantiate(prefab, position, Quaternion.identity, Root);
            instance.transform.localScale = new Vector3(size.x, size.y, 1);
            instance.Session = Session;
            return instance;
        }

        private bool HasClearance(Vector2 position, Vector2 size)
        {
            float halfWidth = size.x * .5f;
            float halfHeight = size.y * .5f;
            foreach (var existing in Root.GetComponentsInChildren<PlatformScroller>())
            {
                var collider = existing.GetComponent<Collider2D>();
                if (!collider || !collider.enabled) continue;
                // Read authored box geometry directly: newly spawned transforms may not
                // have been synchronized to the physics world until the next fixed step.
                Bounds occupied = collider is BoxCollider2D box
                    ? new Bounds(box.transform.TransformPoint(box.offset),
                        Vector3.Scale(box.size, box.transform.lossyScale))
                    : collider.bounds;
                float horizontalGap = Mathf.Max(0f,
                    Mathf.Max(position.x - halfWidth - occupied.max.x, occupied.min.x - position.x - halfWidth));
                float verticalGap = Mathf.Max(0f,
                    Mathf.Max(position.y - halfHeight - occupied.max.y, occupied.min.y - position.y - halfHeight));
                if (horizontalGap * horizontalGap + verticalGap * verticalGap < MinimumPlatformGap * MinimumPlatformGap)
                    return false;
            }
            return true;
        }

        private void PopulateFollowers(Row row)
        {
            foreach (Transform platform in row.Platforms)
            {
                if (platform == startingDais) continue;
                foreach (FollowerCollectible follower in platform.GetComponentsInChildren<FollowerCollectible>())
                {
                    follower.Session = Session;
                    if (Random.value > Session.Settings.FollowerDensity)
                        Destroy(follower.gameObject);
                }
            }
        }
    }
}
