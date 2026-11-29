using System;
using System.Collections.Generic;
using DivineSense;
using MicroSense;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
namespace DivineSenseEditor {
 public static class PlatformGenerationValidation {
        private const string LevelOnePendingKey = "PlatformGenerationValidation.LevelOne";
        private const string LevelOne = "Level_1";
        private const float ExpectedRowSpacing = 2.65f;
        private const float MinimumPlatformGap = 1.1f;
        private const float PositionTolerance = .01f;
        private static readonly (int seed, float aspect)[] ArenaCases =
        {
            (461, 16f / 9f), (1203, 4f / 3f), (9322, 16f / 9f)
        };

        private static double started;
        private static GameSession arena;
        private static PlatformSpawner arenaSpawner;
        private static int arenaCase;
        private static bool loading;
        private static int openingTimedCount;
        private static int timedCount, outerCount;
        private static int directionsWithNewFixtures;
        private static int stationaryCount = -1;
        private static readonly HashSet<PlatformScroller> SeenSupports = new HashSet<PlatformScroller>();
        private static Color startingDaisColor;
        private static PlatformScroller openingPlatform;
        private static Vector2 firstOpeningPlatformPosition;

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(LevelOnePendingKey, false))
                return;

            started = EditorApplication.timeSinceStartup;
            EditorApplication.update -= TickLevelOne;
            EditorApplication.update += TickLevelOne;
        }

        private static void Check(bool condition, string message)
        {
            if (!condition)
                throw new Exception(message);
        }

        public static void RunLevelOne()
        {
            // Loading from an empty Play Mode scene lets each case seed Random before the spawner's Start.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SessionState.SetBool(LevelOnePendingKey, true);
            Resume();
            EditorApplication.isPlaying = true;
        }

        private static void PrepareArena(Scene scene, LoadSceneMode mode)
        {
            if (scene.name != LevelOne)
                return;

            SceneManager.sceneLoaded -= PrepareArena;
            var (seed, aspect) = ArenaCases[arenaCase];
            UnityEngine.Random.InitState(seed);
            arena = UnityEngine.Object.FindAnyObjectByType<GameSession>();
            arena.World.Camera.aspect = aspect;
            arenaSpawner = UnityEngine.Object.FindAnyObjectByType<PlatformSpawner>();
            UnityEngine.Object.FindAnyObjectByType<GodDirector>().enabled = false;
        }

        private static void TickLevelOne()
        {
            try
            {
                Check(EditorApplication.timeSinceStartup - started < 100, "Level_1 platform validation timed out");
                if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
                    return;

                if (!loading && !arena)
                {
                    loading = true;
                    SceneManager.sceneLoaded += PrepareArena;
                    SceneManager.LoadScene(LevelOne);
                    return;
                }
                if (!arena || !arena.IsPlaying)
                    return;

                PlatformScroller[] platforms = arenaSpawner.Root.GetComponentsInChildren<PlatformScroller>();
                Physics2D.SyncTransforms();
                bool opening = loading;
                if (opening)
                {
                    loading = false;
                    var startingDais = Array.Find(platforms, platform => platform.name == "Starting Dais");
                    Check(startingDais, "Level_1 needs its Starting Dais");
                    var daisSprite = startingDais.GetComponent<SpriteRenderer>();
                    Check(daisSprite && daisSprite.enabled, "The Starting Dais needs a visible sprite");
                    startingDaisColor = daisSprite.color;
                    SeenSupports.Clear();
                    timedCount = outerCount = 0;
                    stationaryCount = -1;
                    directionsWithNewFixtures = 0;
                    foreach (PlayerContext player in arena.Registry.Players)
                    {
                        player.Motor.enabled = false;
                        player.Motor.Body.simulated = false;
                        player.Life.enabled = false;
                    }
                    Time.timeScale = 15;
                }

                ValidateArenaPlatforms(platforms, opening);
                if (opening)
                {
                    openingTimedCount = timedCount;
                    Check(timedCount * 2 > SeenSupports.Count,
                        "Timed platforms must outnumber steady platforms in the opening layout");
                    Check(Mathf.Approximately(arena.Settings.CrumbleDelay, .5f),
                        "Level_1 timed platforms must crumble 0.5 seconds after landing");
                }

                if (arena.Now >= 5f && arena.Now < 8f)
                {
                    arena.Settings.ScrollSpeed = 0;
                    if (arena.Now >= 6f)
                    {
                        if (stationaryCount < 0)
                            stationaryCount = platforms.Length;
                        Check(platforms.Length == stationaryCount, "Level_1 spawns platforms while scrolling is stopped");
                    }
                }
                else if (arena.Now >= 8f)
                    arena.Settings.ScrollSpeed = 4f;

                if (arena.Now < 50f)
                    return;

                Check(!openingPlatform, "The opening platform did not cull during scrolling");
                Check(stationaryCount > 0, "Stationary platform check did not run");
                Check(directionsWithNewFixtures == 3, "Platforms must spawn with either scroll direction");
                Check(timedCount > openingTimedCount, "Timed orange landings must recur in new rows");
                int steadyCount = SeenSupports.Count - timedCount;
                // At 16:9, the outer pads sit beyond the range of ordinary connectors.
                if (ArenaCases[arenaCase].aspect > 1.5f)
                {
                    Check(outerCount < steadyCount * 1.9f, "The outer routes need occasional gaps");
                }
                Debug.Log($"Level_1 seed {ArenaCases[arenaCase].seed}: {steadyCount} steady landings, {timedCount} timed landings");
                if (++arenaCase == ArenaCases.Length)
                    ExitLevelOne();
                else
                    arena = null;
            }
            catch (Exception error)
            {
                ExitLevelOne(error);
            }
        }

        private static void ValidateLandingRoutes(List<(Bounds bounds, PlatformScroller platform)> landings, bool opening)
        {
            Rect visible = arena.World.VisibleBounds;
            var steady = new List<Bounds>();
            PlatformScroller outerLeft = null;
            bool hasOuterRight = false;
            foreach (var (bounds, platform) in landings)
            {
                bool firstObservation = SeenSupports.Add(platform);
                if (firstObservation)
                    RecordFixtureDirection();
                if (platform.TryGetComponent<CrumblingPlatform>(out var temporary))
                {
                    if (firstObservation)
                    {
                        timedCount++;
                        Color color = temporary.Visual.color;
                        Check(color.r > color.g && color.g > color.b, "Generated crumble platforms must start orange");
                    }

                    if (bounds.size.x < 2.55f)
                    {
                        float side = bounds.center.x - visible.center.x;
                        if (firstObservation && Mathf.Abs(side) > visible.width * .20f)
                            outerCount++;
                        if (opening && side < -visible.width * .18f && (!outerLeft || bounds.center.x < outerLeft.transform.position.x))
                            outerLeft = platform;
                        if (opening && side > visible.width * .18f)
                            hasOuterRight = true;
                    }
                    continue;
                }

                steady.Add(bounds);

                if (firstObservation && platform.name != "Starting Dais")
                {
                    var sprite = platform.GetComponent<SpriteRenderer>();
                    Check(sprite && sprite.enabled && sprite.color == startingDaisColor,
                        "Steady landings must match the Starting Dais color");
                }
            }

            Check(steady.Count >= 4, "Too few supports on the steady route");
            steady.Sort((a, b) => a.center.y.CompareTo(b.center.y));
            float spacingVariation = arena.Settings.PlatformSpacingVariation +
                2f * arena.Settings.PlatformVerticalJitter + PositionTolerance;
            float minimumSpacing = ExpectedRowSpacing - spacingVariation;
            // At accelerated scroll the frame that reaches the threshold can overshoot by one update.
            float maximumSpacing = ExpectedRowSpacing + spacingVariation + (opening ? 0f : 1.25f);
            for (int i = 1; i < steady.Count; i++)
            {
                Bounds lower = steady[i - 1];
                Bounds upper = steady[i];
                float gap = upper.center.y - lower.center.y;
                float overlap = Mathf.Min(lower.max.x, upper.max.x) - Mathf.Max(lower.min.x, upper.min.x);
                if (gap < minimumSpacing || gap > maximumSpacing || overlap < .5f)
                {
                    string neighboringLandings = string.Join(", ", landings.FindAll(landing =>
                            landing.bounds.center.y >= lower.center.y - .1f && landing.bounds.center.y <= upper.center.y + .1f)
                        .ConvertAll(landing => $"{landing.platform.name} {landing.bounds.center:F2}"));
                    throw new Exception($"Level_1 seed {ArenaCases[arenaCase].seed}, time {arena.Now:F2}, " +
                        $"opening {opening}, scroll {arena.World.ScrollVelocity:F2}. The steady route lost a reachable " +
                        $"landing between {lower.center:F2} and {upper.center:F2}: vertical gap {gap:F2}, " +
                        $"horizontal overlap {overlap:F2}. Landings within the gap: {neighboringLandings}");
                }
            }

            if (!opening)
                return;

            float leftmost = steady[0].center.x;
            float rightmost = leftmost;
            foreach (Bounds landing in steady)
            {
                leftmost = Mathf.Min(leftmost, landing.center.x);
                rightmost = Mathf.Max(rightmost, landing.center.x);
            }
            Check(leftmost < visible.center.x - visible.width * .06f &&
                rightmost > visible.center.x + visible.width * .06f && rightmost - leftmost > visible.width * .20f,
                "The opening steady route must spread across both sides of the arena");
            Check(outerLeft && hasOuterRight, "The opening needs narrow, temporary landings on both sides");
            Vector2 position = outerLeft.transform.position;
            if (arenaCase == 0)
                firstOpeningPlatformPosition = position;
            if (arenaCase == 2)
                Check(Vector2.Distance(firstOpeningPlatformPosition, position) > .01f,
                    "Distinct seeds produced the same opening position at the same aspect ratio");
            openingPlatform = outerLeft;
        }

        private static void ValidateArenaPlatforms(PlatformScroller[] platforms, bool opening)
        {
            Check(platforms.Length < 90, "Level_1 platform population grew without bounds");
            var landings = new List<(Bounds bounds, PlatformScroller platform)>();
            foreach (PlatformScroller platform in platforms)
            {
                Check(!platform.GetComponent<SensePlatform>(), "Level_1 must use solid or timed platforms");
                var collider = platform.GetComponent<Collider2D>();
                Check(collider && collider.enabled && !collider.isTrigger, "Every arena platform must provide support");
                Bounds bounds = collider.bounds;
                foreach (var (previous, other) in landings)
                {
                    float horizontal = Mathf.Max(0f, Mathf.Max(previous.min.x - bounds.max.x, bounds.min.x - previous.max.x));
                    float vertical = Mathf.Max(0f, Mathf.Max(previous.min.y - bounds.max.y, bounds.min.y - previous.max.y));
                    float gap = new Vector2(horizontal, vertical).magnitude;
                    if (gap < MinimumPlatformGap - PositionTolerance)
                        throw new Exception($"{platform.name} at {bounds.center:F2} and {other.name} at {previous.center:F2} " +
                            $"are only {gap:F2} units apart");
                }
                landings.Add((bounds, platform));
            }

            ValidateLandingRoutes(landings, opening);
        }

        private static void RecordFixtureDirection()
        {
            if (arena.Now < 1f || arena.World.ScrollVelocity == 0f)
                return;

            directionsWithNewFixtures |= arena.World.ScrollVelocity > 0f ? 1 : 2;
        }

        private static void ExitLevelOne(Exception error = null)
        {
            EditorApplication.update -= TickLevelOne;
            SceneManager.sceneLoaded -= PrepareArena;
            SessionState.SetBool(LevelOnePendingKey, false);
            Time.timeScale = 1;
            if (error == null)
                Debug.Log("LEVEL_ONE_PLATFORM_GENERATION_OK: reachable solid routes, orange landings with a 0.5-second crumble setting, minimum platform gaps, and scroll reversals across seeded layouts");
            else
                Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
 }
}
