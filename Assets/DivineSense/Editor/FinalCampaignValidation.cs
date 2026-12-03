using System;
using System.Collections;
using System.Collections.Generic;
using DivineSense;
using EternalCycle;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using SensePlatform = MicroSense.SensePlatform;

namespace DivineSenseEditor
{
    public static class FinalCampaignValidation
    {
        private const string PendingKey = "FinalCampaignValidation.Pending";
        private const string StartedKey = "FinalCampaignValidation.Started";
        private const string PlayAttemptsKey = "FinalCampaignValidation.PlayAttempts";
        private const string TutorialPath = "Assets/Scenes/Level_0.unity";
        private const double StartupQuietSeconds = 2;
        private static double readyAt;

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (!SessionState.GetBool(PendingKey, false))
                return;

            readyAt = EditorApplication.timeSinceStartup + StartupQuietSeconds;
            EditorApplication.update -= PreparePlayMode;
            EditorApplication.update += PreparePlayMode;
        }

        public static void Run()
        {
            try
            {
                string[] expected =
                {
                    TutorialPath,
                    "Assets/Scenes/Level_1.unity",
                    "Assets/Scenes/Level_2.unity"
                };
                EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
                Require(scenes.Length == expected.Length, "Build Settings must contain exactly three scenes.");
                for (int i = 0; i < expected.Length; i++)
                    Require(scenes[i].enabled && scenes[i].path == expected[i],
                        $"Build slot {i} must be enabled and use {expected[i]}.");

                SessionState.SetFloat(StartedKey, (float)EditorApplication.timeSinceStartup);
                SessionState.SetInt(PlayAttemptsKey, 0);
                SessionState.SetBool(PendingKey, true);
                Resume();
            }
            catch (Exception error)
            {
                Exit(error);
            }
        }

        private static void PreparePlayMode()
        {
            try
            {
                double now = EditorApplication.timeSinceStartup;
                if (now - SessionState.GetFloat(StartedKey, (float)now) > 60)
                    throw new TimeoutException("Campaign validation could not start Play Mode.");
                if (EditorApplication.isCompiling || EditorApplication.isUpdating)
                {
                    readyAt = now + StartupQuietSeconds;
                    return;
                }
                if (now < readyAt)
                    return;

                if (EditorApplication.isPlaying)
                {
                    EditorApplication.update -= PreparePlayMode;
                    if (!UnityEngine.Object.FindAnyObjectByType<FinalCampaignValidationRunner>())
                        new GameObject("Final Campaign Validation").AddComponent<FinalCampaignValidationRunner>();
                    return;
                }
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                    return;

                int attempts = SessionState.GetInt(PlayAttemptsKey, 0);
                Require(attempts < 3, "Unity repeatedly left Play Mode before campaign validation could start.");
                SessionState.SetInt(PlayAttemptsKey, attempts + 1);
                EditorSceneManager.OpenScene(TutorialPath);
                readyAt = now + StartupQuietSeconds;
                EditorApplication.isPlaying = true;
            }
            catch (Exception error)
            {
                Exit(error);
            }
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        internal static void Exit(Exception error = null)
        {
            EditorApplication.update -= PreparePlayMode;
            SessionState.SetBool(PendingKey, false);
            if (error == null)
                Debug.Log("FINAL_CAMPAIGN_VALIDATION_OK: build order, opening dialogue, A/left-stick/B controls, Space backup, " +
                    "movement demonstration and abilities, checkpoints, crumbles, blessings and Zeus transition, " +
                    "arena intro, blessings, shield and results, Athena transition, co-op gates and exit, replay.");
            else
                Debug.LogException(error);

            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }

    public sealed class FinalCampaignValidationRunner : MonoBehaviour
    {
        private readonly List<InputDevice> disabledDevices = new List<InputDevice>();
        private InputSettings originalSettings, validationSettings;
        private Gamepad first, second;
        private Keyboard keyboard;
        private double started;
        private string milestone = "opening";
        private bool finished;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            Debug.Log("Running campaign validation in Play Mode.");
            started = EditorApplication.timeSinceStartup;
            IEnumerator steps = Verify();
            while (!finished)
            {
                object next = null;
                bool hasNext;
                try
                {
                    hasNext = steps.MoveNext();
                    if (hasNext)
                        next = steps.Current;
                }
                catch (Exception error)
                {
                    Finish(error);
                    break;
                }

                if (!hasNext)
                {
                    Finish();
                    break;
                }
                yield return next;
            }
            (steps as IDisposable)?.Dispose();
        }

        private void Update()
        {
            if (!finished && EditorApplication.timeSinceStartup - started > 50)
                Finish(new TimeoutException($"Campaign validation stalled at {milestone}."));
        }

        private IEnumerator Verify()
        {
            ConfigureInput();
            yield return SceneManager.LoadSceneAsync(0);
            yield return null;
            TrialStory story = Resources.Load<TrialStory>("TrialStory");
            FinalCampaignValidation.Require(story, "The campaign could not load its editable TrialStory asset.");
            GameSession tutorial = CheckScene("Level_0", TrialLevel.Tutorial, playing: false);
            foreach (object step in WaitForOpening(tutorial))
                yield return step;

            foreach (object step in AdvanceStory(tutorial, story.Opening.Count, first))
                yield return step;

            foreach (object step in ClearTutorial(tutorial))
                yield return step;

            milestone = "Zeus transition";
            foreach (object step in AdvanceStory(tutorial, story.ZeusTransition.Count, second))
                yield return step;
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Level_1");

            milestone = "arena intro";
            GameSession arena = CheckScene("Level_1", TrialLevel.Arena, playing: false);
            double introObservedAt = Time.unscaledTimeAsDouble;
            double lastIntroFrame;
            do
            {
                FinalCampaignValidation.Require(arena.State == MatchState.Setup && arena.Now == 0f,
                    "The arena clock must stay at zero during the intro.");
                lastIntroFrame = Time.unscaledTimeAsDouble;
                yield return null;
            } while (!arena.IsPlaying);

            // The transition can fall between the last intro sample and this frame.
            FinalCampaignValidation.Require(Time.unscaledTimeAsDouble - introObservedAt >= 1.75 &&
                lastIntroFrame - introObservedAt <= 2.25, "The arena intro should last about two seconds.");
            CheckScene("Level_1", TrialLevel.Arena, playing: true);
            FinalCampaignValidation.Require(arena.Now <= Time.deltaTime, "The arena clock must start from zero after the intro.");
            yield return new WaitUntil(() => arena.Now > 0f);

            milestone = "timed arena blessings";
            CheckArenaObstacles(arena);
            foreach (object step in CheckArenaBlessings(arena))
                yield return step;

            milestone = "Zeus shield";
            foreach (object step in CheckZeusShield(arena))
                yield return step;

            milestone = "timed arena results";
            FinalCampaignValidation.Require(arena.Settings.RoundDuration > 0, "The arena timer was not configured.");
            arena.Settings.RoundDuration = arena.Now + 0.1f;
            yield return new WaitUntil(() => arena.IsShowingResults);
            FinalCampaignValidation.Require(!arena.IsPlaying && !arena.IsShowingNarrative,
                "Arena results must stop gameplay before the next narrative.");
            yield return new WaitForSecondsRealtime(1.5f);
            foreach (object step in TapA(first))
                yield return step;
            yield return new WaitUntil(() => arena.IsShowingNarrative);
            FinalCampaignValidation.Require(!arena.IsShowingResults,
                "The results must close before Athena's transition.");

            milestone = "Athena transition";
            yield return new WaitForSecondsRealtime(0.55f);
            foreach (object step in AdvanceStory(arena, story.AthenaTransition.Count, second))
                yield return step;
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Level_2");
            yield return null;

            milestone = "cooperative completion";
            GameSession cooperative = CheckScene("Level_2", TrialLevel.Cooperative, playing: true);
            foreach (object step in ClearCooperativeLayout(cooperative))
                yield return step;
            FinalCampaignValidation.Require(cooperative.State == MatchState.Finished && !cooperative.IsShowingNarrative,
                "The last cooperative level should end the campaign.");
            foreach (object step in TapA(second))
                yield return step;

            milestone = "replay";
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Level_0");
            yield return null;
            GameSession replay = CheckScene("Level_0", TrialLevel.Tutorial, playing: false);
            foreach (object step in WaitForOpening(replay))
                yield return step;
            foreach (object step in AdvanceStory(replay, story.Opening.Count, first, useSpaceFirst: true))
                yield return step;
            CheckMovementDemoReady(replay);
            FinalCampaignValidation.Require(replay.GetComponent<LevelZeroBlessings>().AcquiredCount == 0,
                "A replay must start with fresh blessings.");
        }

        private static void CheckArenaObstacles(GameSession arena)
        {
            var spawner = arena.GetComponent<PlatformSpawner>();
            FinalCampaignValidation.Require(spawner && spawner.Root, "The arena is missing its platform generator.");
            FinalCampaignValidation.Require(spawner.Root.GetComponentsInChildren<SensePlatform>(true).Length == 0,
                "The arena must open with only solid and temporary platforms.");
            var platforms = spawner.Root.GetComponentsInChildren<PlatformScroller>();
            FinalCampaignValidation.Require(Array.Exists(platforms, platform => platform.name == "Starting Dais") &&
                Array.Exists(platforms, platform => platform.GetComponent<CrumblingPlatform>()),
                "The arena must open with a solid starting platform and crumbling platforms.");
        }

        private IEnumerable<object> CheckArenaBlessings(GameSession arena)
        {
            const float interval = 20f;
            FinalCampaignValidation.Require(Mathf.Approximately(arena.Settings.GodInterval, interval),
                "The arena must schedule blessings every 20 seconds.");
            var ambro = arena.Registry.Players[0];
            var sia = arena.Registry.Players[1];
            var spawner = arena.GetComponent<PlatformSpawner>();
            spawner.enabled = false;
            spawner.Root.gameObject.SetActive(false);
            ambro.Motor.Body.gravityScale = 0f;
            sia.Motor.Body.gravityScale = 0f;
            Rect bounds = arena.World.VisibleBounds;
            Vector2 center = new Vector2(bounds.center.x, bounds.yMax - 2f);
            Place(ambro, center + Vector2.left * 2f);
            Place(sia, center + Vector2.right * 2f);

            bool castWhileEmpty = false;
            void RecordEmptyCast(ActiveKind _) => castWhileEmpty = true;
            ambro.Abilities.Activated += RecordEmptyCast;
            foreach (object step in TapAbility(first))
                yield return step;
            ambro.Abilities.Activated -= RecordEmptyCast;
            FinalCampaignValidation.Require(!castWhileEmpty && !ambro.Abilities.Blessing.HasValue &&
                !sia.Abilities.Blessing.HasValue, "Both mortals must start with an empty active slot.");

            float originalScale = Time.timeScale;
            float originalPullImpulse = arena.Settings.PullImpulse;
            var originalRandom = UnityEngine.Random.state;
            try
            {
                Time.timeScale = 12f;
                arena.Settings.PullImpulse = 1f;
                UnityEngine.Random.InitState(411);
                yield return new WaitUntil(() => arena.Now >= interval - 1f);
                FinalCampaignValidation.Require(!ambro.Abilities.Blessing.HasValue && !sia.Abilities.Blessing.HasValue,
                    "A blessing arrived before the first 20 seconds of arena play.");

                yield return new WaitUntil(() => arena.Now >= interval + .1f);
                RequireArenaBlessingPair(ambro, sia);
                GodKind? firstSiaBlessing = sia.Abilities.Blessing;
                Time.timeScale = originalScale;
                foreach (object step in TapAbility(first))
                    yield return step;
                FinalCampaignValidation.Require(!ambro.Abilities.Blessing.HasValue &&
                    sia.Abilities.Blessing == firstSiaBlessing,
                    "Ambro's B button must spend only their own blessing.");
                foreach (object step in TapAbility(first))
                    yield return step;
                FinalCampaignValidation.Require(!ambro.Abilities.Blessing.HasValue,
                    "A spent blessing must leave the slot empty until the next wave.");

                Time.timeScale = 12f;
                yield return new WaitUntil(() => arena.Now >= interval * 2f - 1f);
                FinalCampaignValidation.Require(!ambro.Abilities.Blessing.HasValue &&
                    sia.Abilities.Blessing == firstSiaBlessing,
                    "An unused blessing must remain available until the next wave.");
                for (int wave = 2; wave <= 4; wave++)
                {
                    yield return new WaitUntil(() => arena.Now >= interval * wave + .1f);
                    RequireArenaBlessingPair(ambro, sia);
                    if (sia.Abilities.Blessing != firstSiaBlessing)
                        break;
                }
                FinalCampaignValidation.Require(sia.Abilities.Blessing != firstSiaBlessing,
                    "A new blessing must replace the unused one.");
                Time.timeScale = originalScale;
                foreach (object step in TapAbility(second))
                    yield return step;
                FinalCampaignValidation.Require(!sia.Abilities.Blessing.HasValue,
                    "Casting the replacement must leave the slot empty.");
            }
            finally
            {
                Time.timeScale = originalScale;
                arena.Settings.PullImpulse = originalPullImpulse;
                UnityEngine.Random.state = originalRandom;
            }
        }

        private static void RequireArenaBlessingPair(PlayerContext ambro, PlayerContext sia)
        {
            FinalCampaignValidation.Require(ambro.Abilities.Blessing.HasValue && sia.Abilities.Blessing.HasValue &&
                ambro.Abilities.Blessing != sia.Abilities.Blessing,
                "A wave must assign a different god directly to each mortal.");
            FinalCampaignValidation.Require(FindObjectsByType<GodPickup>().Length == 0,
                "Arena blessings must not spawn ground pickups.");
        }

        private static IEnumerable<object> CheckZeusShield(GameSession arena)
        {
            var shielded = arena.Registry.Players[0];
            var opponent = arena.Registry.Players[1];
            // Give the preceding cast time to resolve before positioning the two mortals.
            yield return new WaitForSeconds(1.2f);
            shielded.Status.Clear();
            opponent.Status.Clear();
            Rect bounds = arena.World.VisibleBounds;
            Vector2 center = new Vector2(bounds.center.x, bounds.yMax - 2f);
            Vector2 shieldedStart = center + Vector2.right;
            Vector2 opponentStart = center + Vector2.left;
            Place(shielded, shieldedStart);
            Place(opponent, opponentStart);

            float warnedAt = arena.Now;
            PositionSwapEffect.Apply(arena);
            HomingBomb.Launch(opponent, arena.transform);
            var bomb = arena.GetComponentInChildren<HomingBomb>();
            FinalCampaignValidation.Require(bomb, "The shield check could not launch Ares's bomb.");
            arena.gameObject.AddComponent<GrowthEffect>().Apply(shielded);
            FinalCampaignValidation.Require(shielded.Status.Grown && shielded.Status.ShieldedFromGodPowers &&
                Mathf.Approximately(shielded.Status.GrownUntil, arena.Now + arena.Settings.GrowthDuration),
                "Zeus must grant growth and shield its mortal for the configured duration.");
            PullOpponentEffect.Apply(opponent);

            yield return new WaitUntil(() => arena.Now >= warnedAt + 1.1f);
            FinalCampaignValidation.Require(!bomb && !shielded.Status.Frozen,
                "Ares's bomb must harmlessly detonate on the Zeus shield.");
            FinalCampaignValidation.Require(Mathf.Abs(shielded.Endpoint.x - shieldedStart.x) < .05f &&
                Mathf.Abs(opponent.Endpoint.x - opponentStart.x) < .05f,
                "The Zeus shield must stop Hera's pull and an already-pending Athena swap.");

            yield return new WaitUntil(() => arena.Now >= shielded.Status.GrownUntil + .05f);
            FinalCampaignValidation.Require(!shielded.Status.ShieldedFromGodPowers,
                "The Zeus shield must expire with growth.");
            PullOpponentEffect.Apply(opponent);
            yield return new WaitForFixedUpdate();
            yield return null;
            FinalCampaignValidation.Require(shielded.Motor.Body.linearVelocity.x < -.05f,
                "Hera's pull must affect the mortal once the Zeus shield expires.");
        }

        private static IEnumerable<object> TapAbility(Gamepad pad)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.East));
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
            FinalCampaignValidation.Require(pad.buttonEast.isPressed, "The virtual pad did not receive B.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        private IEnumerable<object> ClearTutorial(GameSession session)
        {
            var course = session.GetComponent<LevelZeroCourse>();
            var blessings = session.GetComponent<LevelZeroBlessings>();
            var ambro = session.Registry.Players[0];
            var sia = session.Registry.Players[1];
            var gate1 = FindGate(course, 1);
            var gate2 = FindGate(course, 2);
            var gate3 = FindGate(course, 3);

            milestone = "movement demonstration";
            CheckScene("Level_0", TrialLevel.Tutorial, playing: true);
            Transform demo = CheckMovementDemoReady(session);
            var gem = course.GetComponentInChildren<FollowerCollectible>();
            FinalCampaignValidation.Require(gate1.enabled && gem && gem.Session == session,
                "Movement practice must start with the exit gate locked and a gem to unlock it.");
            Transform demoAmbro = demo.Find("Ambro Demo");
            Transform demoSia = demo.Find("Sia Demo");
            FinalCampaignValidation.Require(demoAmbro && demoSia &&
                demo.GetComponentsInChildren<Collider2D>(true).Length == 0 &&
                demo.GetComponentsInChildren<Rigidbody2D>(true).Length == 0,
                "The movement demonstration must contain both characters without physics components.");
            Vector3 ambroStart = demoAmbro.position;
            Vector3 siaStart = demoSia.position;
            yield return new WaitForSecondsRealtime(.7f);
            FinalCampaignValidation.Require(Vector3.Distance(demoAmbro.position, ambroStart) > .1f &&
                Vector3.Distance(demoSia.position, siaStart) > .1f &&
                IsTranslucent(demoAmbro) && IsTranslucent(demoSia),
                "Both translucent movement demonstrations must animate during gameplay.");

            InputSystem.QueueStateEvent(first, new GamepadState().WithButton(GamepadButton.DpadRight));
            yield return null;
            FinalCampaignValidation.Require(Mathf.Abs(ambro.Input.Horizontal) < .01f,
                "D-pad movement must be ignored in the campaign.");

            milestone = "Ambro glide";
            InputSystem.QueueStateEvent(first, new GamepadState());
            Place(ambro, new Vector2(3.8f, course.Spawn(0, 0).y));
            yield return new WaitUntil(() => ambro.Motor.Grounded);
            QueueMovement(first, right: true, jump: true);
            yield return new WaitUntil(() => ambro.Motor.Body.linearVelocity.y > 1f);
            FinalCampaignValidation.Require(ambro.Input.Horizontal > .5f && Mathf.Abs(sia.Input.Horizontal) < .01f,
                "The first controller's left stick must move only Ambro.");
            yield return new WaitUntil(() => ambro.Motor.Glide.Charging);
            yield return new WaitUntil(() => ambro.Endpoint.x > 11f);
            QueueMovement(first);
            yield return null;
            FinalCampaignValidation.Require(!gem && !gate1.enabled,
                "Collecting the gem during the glide over the gap must open the gate for both mortals.");

            milestone = "Ambro up-dash";
            Place(ambro, new Vector2(12.25f, -1.71f));
            yield return new WaitUntil(() => ambro.Motor.Grounded);
            QueueMovement(first, right: true, jump: true);
            yield return new WaitUntil(() => ambro.Motor.Glide.Charge01 >= .2f);
            QueueMovement(first, right: true);
            yield return new WaitUntil(() => ambro.Endpoint.x > 18f);
            QueueMovement(first);
            yield return null;
            FinalCampaignValidation.Require(!gate1.enabled, "The exit gate must stay open after the gem is collected.");

            milestone = "Sia forward dash";
            Place(sia, new Vector2(4.18f, course.Spawn(0, 1).y));
            yield return new WaitUntil(() => sia.Motor.Grounded);
            QueueMovement(second, right: true, jump: true);
            yield return null;
            QueueMovement(second, jump: true);
            yield return null;
            QueueMovement(second, right: true, jump: true);
            yield return new WaitUntil(() => sia.Motor.Body.linearVelocity.x > sia.Settings.MoveSpeed + 1f);
            yield return new WaitUntil(() => sia.Endpoint.x > 10.75f);
            QueueMovement(second);
            yield return null;

            milestone = "Sia double jump";
            Place(sia, new Vector2(12.25f, -1.71f));
            yield return new WaitUntil(() => sia.Motor.Grounded);
            QueueMovement(second, right: true, jump: true);
            yield return new WaitUntil(() => sia.Motor.Body.linearVelocity.y > 1f);
            QueueMovement(second, right: true);
            yield return new WaitUntil(() => sia.Motor.Body.linearVelocity.y < 4f);
            QueueMovement(second, right: true, jump: true);
            yield return new WaitUntil(() => sia.Endpoint.x > 16f);
            QueueMovement(second);

            milestone = "temporary platform lesson";
            QueueMovement(first, right: true);
            QueueMovement(second, right: true);
            yield return new WaitUntil(() => course.EnteredArea(1, ambro) && course.EnteredArea(1, sia));
            float ambroEntryX = ambro.Endpoint.x;
            float siaEntryX = sia.Endpoint.x;
            yield return new WaitUntil(() => !demo.gameObject.activeInHierarchy);
            QueueMovement(first);
            QueueMovement(second);
            FinalCampaignValidation.Require(Mathf.Abs(ambro.Endpoint.x - ambroEntryX) < .75f &&
                Mathf.Abs(sia.Endpoint.x - siaEntryX) < .75f,
                "Activating the next checkpoint must not move either mortal to its spawn point.");
            FinalCampaignValidation.Require(session.IsPlaying && gate2.enabled,
                "The temporary-platform area must begin in live gameplay with its exit gate closed.");
            Place(ambro, new Vector2(course.Spawn(1, 0).x, course.FallHeight - .5f));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(session.IsPlaying &&
                Vector2.Distance(ambro.Endpoint, course.Spawn(1, 0)) < .4f,
                "A fall must return the mortal to the current area's checkpoint.");

            milestone = "temporary platforms crumble after landing";
            var platforms = course.GetComponentsInChildren<CrumblingPlatform>();
            FinalCampaignValidation.Require(platforms.Length > 0 && platforms.Length == course.CrumbleCount,
                "Every temporary platform in the second area must be tracked.");
            for (int i = 0; i < platforms.Length; i++)
            {
                var platform = platforms[i];
                var bounds = platform.GetComponent<Collider2D>().bounds;
                bool landed = false;
                platform.Started += () => landed = true;
                Place(ambro, new Vector2(bounds.center.x, bounds.max.y + .8f));
                yield return new WaitUntil(() => landed);
                FinalCampaignValidation.Require(platform && gate2.enabled, "Landing must start the delay before breaking the platforms.");
                yield return new WaitUntil(() => !platform);
                FinalCampaignValidation.Require(course.CrumbledCount == i + 1, "The platform must count only after it breaks.");
            }
            yield return null;
            FinalCampaignValidation.Require(!gate2.enabled && gate3.enabled,
                "The next gate must open after every temporary platform has crumbled.");

            milestone = "blessing hall acquisition and casting";
            Vector2 hall = course.BlessingHall.position;
            Place(ambro, hall + new Vector2(-1f, .6f));
            Place(sia, hall + new Vector2(-2.5f, .6f));
            QueueMovement(first, right: true);
            QueueMovement(second, right: true);
            yield return new WaitUntil(() => course.EnteredArea(2, ambro) && course.EnteredArea(2, sia));
            QueueMovement(first);
            QueueMovement(second);
            yield return null;

            foreach (object step in CheckTutorialBlessings(session, blessings, hall.y + .6f))
                yield return step;
            FinalCampaignValidation.Require(blessings.AllAcquired && !gate3.enabled,
                "Receiving each distinct blessing must open the gate to Zeus.");

            milestone = "both mortals approach Zeus";
            Vector2 zeus = course.ZeusLocation.position;
            Place(ambro, zeus + new Vector2(-1f, .6f));
            Place(sia, zeus + new Vector2(-7f, .6f));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(session.IsPlaying && !session.IsShowingNarrative &&
                !ambro.Abilities.Blessing.HasValue && !sia.Abilities.Blessing.HasValue,
                "Zeus must wait for both mortals, and leaving the hall must clear held blessings.");
            var arenaZeus = blessings.transform.Find("Zeus · Trial Entrance").GetComponent<SpriteRenderer>();
            bool hallVisible = Array.Exists(new[] { "Hera", "Athena", "Ares", "Zeus" },
                name => blessings.transform.Find(name).gameObject.activeInHierarchy);
            FinalCampaignValidation.Require(arenaZeus.sprite && arenaZeus.gameObject.activeInHierarchy &&
                !hallVisible,
                "Zeus must be the only god visible in the final area.");
            Place(sia, zeus + new Vector2(-2.25f, .6f));
            yield return new WaitUntil(() => session.IsShowingNarrative);
            FinalCampaignValidation.Require(session.State == MatchState.Finished && !session.IsPlaying,
                "Approaching Zeus together must freeze gameplay and start the final dialogue.");
        }

        private IEnumerable<object> CheckTutorialBlessings(GameSession session, LevelZeroBlessings blessings, float floorY)
        {
            var ambro = session.Registry.Players[0];
            var sia = session.Registry.Players[1];
            var blessingsAndLabels = new[]
            {
                (GodKind.Hera, "drag"), (GodKind.Athena, "swap"),
                (GodKind.Ares, "freeze"), (GodKind.Zeus, "shield")
            };
            foreach (var (kind, word) in blessingsAndLabels)
            {
                var portrait = blessings.transform.Find(kind.ToString()).GetComponent<SpriteRenderer>();
                FinalCampaignValidation.Require(portrait.sprite && portrait.gameObject.activeInHierarchy,
                    $"The blessing hall is missing {kind}'s portrait.");
                float x = portrait.bounds.center.x;
                var learner = kind == GodKind.Ares ? sia : ambro;
                var partner = learner == ambro ? sia : ambro;
                var pad = learner == ambro ? first : second;
                Place(learner, new Vector2(x, floorY));
                Place(partner, new Vector2(x - 2f, floorY));
                int count = blessings.AcquiredCount;
                foreach (object step in TapAbility(pad))
                    yield return step;
                FinalCampaignValidation.Require(blessings.AcquiredCount == count + 1 && learner.Abilities.Blessing == kind,
                    $"B must receive {kind}'s blessing while nearby with an empty slot.");
                var label = learner.transform.Find("Blessing Label")?.GetComponent<TextMesh>();
                FinalCampaignValidation.Require(label && label.gameObject.activeInHierarchy && label.text == word &&
                    Mathf.Abs(label.transform.position.x - learner.transform.position.x) < .05f &&
                    label.transform.position.y < learner.Visuals.Renderers[0].bounds.min.y,
                    $"Receiving {kind}'s blessing must show '{word}' directly below the mortal.");

                if (kind != GodKind.Hera && kind != GodKind.Athena)
                    continue;
                float castAt = session.Now;
                foreach (object step in TapAbility(pad))
                    yield return step;
                FinalCampaignValidation.Require(!learner.Abilities.Blessing.HasValue && blessings.AcquiredCount == count + 1,
                    "Casting must clear the held slot and preserve the lesson's progress.");
                foreach (object step in kind == GodKind.Hera
                    ? CheckHeraPull(session, learner, partner, castAt, x - 2f)
                    : CheckAthenaSwap(session, learner, partner, castAt, x))
                    yield return step;
            }
        }

        private static Transform CheckMovementDemoReady(GameSession session)
        {
            Transform demo = Array.Find(session.GetComponentsInChildren<Transform>(true),
                child => child.name == "Movement Demo");
            FinalCampaignValidation.Require(session.IsPlaying && demo && demo.gameObject.activeInHierarchy,
                "Movement practice must start in live gameplay with an active background demonstration.");
            return demo;
        }

        private static bool IsTranslucent(Transform actor) =>
            Array.Exists(actor.GetComponentsInChildren<SpriteRenderer>(),
                renderer => renderer.enabled && renderer.sprite && renderer.color.a > 0f && renderer.color.a < 1f);

        private static BoxCollider2D FindGate(LevelZeroCourse course, int area) =>
            Array.Find(course.GetComponentsInChildren<BoxCollider2D>(), collider => collider.name == $"Area {area} gate");

        private static void QueueMovement(Gamepad pad, bool right = false, bool jump = false)
        {
            var state = new GamepadState { leftStick = right ? Vector2.right : Vector2.zero };
            InputSystem.QueueStateEvent(pad, jump ? state.WithButton(GamepadButton.South) : state);
        }

        private static IEnumerable<object> ClearCooperativeLayout(GameSession session)
        {
            var layout = session.GetComponent<CooperativeLevelController>();
            var first = session.Registry.Players[0];
            var second = session.Registry.Players[1];
            string sceneName = SceneManager.GetActiveScene().name;
            FinalCampaignValidation.Require(layout && layout.Exit && layout.Checkpoints.Length > 0,
                $"The {sceneName} layout is missing its exit or recovery points.");

            Bounds exitBounds = layout.Exit.bounds;
            Vector2 exit = exitBounds.center;
            FinalCampaignValidation.Require(layout.RequiredReveals.Length > 0 && layout.RequiredBreaks.Length > 0 &&
                layout.RequiredGates.Length == 2, "The final cooperative level is missing its required objectives.");
            Place(first, exit + Vector2.left * .55f);
            Place(second, exit + Vector2.right * .55f);
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(session.IsPlaying,
                $"The {sceneName} exit advanced before its objectives were cleared.");

            var checkpoint = layout.Checkpoints[0];
            Place(first, checkpoint.AmbroSpawn.position);
            Place(second, checkpoint.SiaSpawn.position);
            yield return null;
            Place(first, new Vector2(checkpoint.AmbroSpawn.position.x, layout.FallLimit.position.y - .5f));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(Vector2.Distance(first.Endpoint, checkpoint.AmbroSpawn.position) < .4f,
                $"A fall in {sceneName} did not return the player to their checkpoint.");

            foreach (var platform in layout.RequiredReveals)
            {
                Place(first, (Vector2)platform.transform.position + Vector2.up);
                first.Abilities.Sight.Activate(first);
                FinalCampaignValidation.Require(platform.Exists && platform.IsSolid,
                    $"Sight did not make {platform.name} solid in {sceneName}.");
            }

            foreach (var wall in layout.RequiredBreaks)
            {
                Place(second, (Vector2)wall.transform.position + Vector2.left * 1.5f);
                second.Abilities.Sound.Activate(second);
                FinalCampaignValidation.Require(!wall.Exists && !wall.IsSolid,
                    $"Sound did not make {wall.name} passable in {sceneName}.");
            }

            var firstStep = layout.RequiredReveals[0];
            var firstWall = layout.RequiredBreaks[0];
            Place(second, (Vector2)firstStep.transform.position + Vector2.up);
            second.Abilities.Sound.Activate(second);
            Place(first, (Vector2)firstWall.transform.position + Vector2.right * 1.5f);
            first.Abilities.Sight.Activate(first);
            FinalCampaignValidation.Require(!firstStep.Exists && firstWall.Exists,
                "Sight and Sound must be able to reverse completed objectives without blocking the exit.");

            foreach (var gate in layout.RequiredGates)
            {
                Place(first, (Vector2)gate.LowerPlate.Zone.bounds.center + Vector2.up * .17f);
                Place(second, layout.SiaStart.position);
                yield return null;
                yield return null;
                FinalCampaignValidation.Require(!gate.IsOpen && gate.Barrier.enabled,
                    $"{gate.name} opened while only one pressure plate was occupied.");

                Place(second, (Vector2)gate.UpperPlate.Zone.bounds.center + Vector2.up * .17f);
                yield return null;
                yield return null;
                FinalCampaignValidation.Require(gate.IsOpen && !gate.Barrier.enabled,
                    $"{gate.name} did not open with a different mortal on each plate.");
            }

            Vector2 firstExitContact = new Vector2(exitBounds.min.x - .15f, exit.y);
            Vector2 secondExitContact = new Vector2(exitBounds.max.x + .15f, exit.y);
            Place(first, firstExitContact);
            Place(second, layout.SiaStart.position);
            yield return null;
            FinalCampaignValidation.Require(session.IsPlaying, $"The {sceneName} exit advanced with only one mortal.");

            Place(second, secondExitContact);
            FinalCampaignValidation.Require(!layout.Exit.OverlapPoint(first.Endpoint) &&
                !layout.Exit.OverlapPoint(second.Endpoint) && layout.Exit.Distance(first.Motor.Collider).isOverlapped &&
                layout.Exit.Distance(second.Motor.Collider).isOverlapped,
                $"Both mortals must overlap the {sceneName} exit with their centers outside it for this check.");
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(session.State == MatchState.Finished,
                $"The {sceneName} exit did not advance when both mortals touched it.");
        }

        private static IEnumerable<object> CheckAthenaSwap(GameSession session, PlayerContext first, PlayerContext second,
            float collectedAt, float firstX)
        {
            var effect = session.GetComponent<PositionSwapEffect>();
            FinalCampaignValidation.Require(effect && Mathf.Abs(first.Endpoint.x - firstX) < .05f,
                "Athena must warn before swapping positions.");
            var particles = effect.GetComponentsInChildren<ParticleSystem>();
            FinalCampaignValidation.Require(particles.Length == 2 && particles[0].particleCount > 0 && particles[1].particleCount > 0,
                "Athena must start particles around both mortals on pickup.");

            yield return new WaitUntil(() => session.Now >= collectedAt + .4f);
            firstX += .6f;
            float secondX = second.Endpoint.x;
            Place(first, new Vector2(firstX, first.Endpoint.y));
            yield return null;
            FinalCampaignValidation.Require(Mathf.Abs(particles[0].transform.position.x - firstX) < .05f &&
                Mathf.Abs(particles[1].transform.position.x - secondX) < .05f,
                "Athena's particles must follow both mortals during the warning.");
            while (session.Now < collectedAt + .98f)
            {
                FinalCampaignValidation.Require(Mathf.Abs(first.Endpoint.x - firstX) < .05f &&
                    Mathf.Abs(second.Endpoint.x - secondX) < .05f,
                    "Athena switched positions before the warning finished.");
                yield return null;
            }

            yield return new WaitUntil(() => session.Now >= collectedAt + 1.2f);
            FinalCampaignValidation.Require(Mathf.Abs(first.Endpoint.x - secondX) < .05f &&
                Mathf.Abs(second.Endpoint.x - firstX) < .05f,
                "Athena must exchange the mortals' current positions after one second.");
        }

        private static IEnumerable<object> CheckHeraPull(GameSession session, PlayerContext collector,
            PlayerContext target, float collectedAt, float originalTargetX)
        {
            var effect = session.GetComponentInChildren<PullOpponentEffect>();
            FinalCampaignValidation.Require(effect, "Hera must show a tether when the pickup pulls the other mortal.");
            var line = effect.GetComponentInChildren<LineRenderer>();
            var particles = effect.GetComponent<ParticleSystem>();
            FinalCampaignValidation.Require(line && line.positionCount > 2 && particles && particles.particleCount > 0,
                "Hera's tether must show a ribbon and moving particles.");

            yield return new WaitForFixedUpdate();
            yield return null;
            FinalCampaignValidation.Require(target.Endpoint.x > originalTargetX + .05f,
                "Hera's impulse must move the targeted mortal toward the collector.");
            FinalCampaignValidation.Require(Vector3.Distance(line.GetPosition(0), target.transform.position) < .35f &&
                Vector3.Distance(line.GetPosition(line.positionCount - 1), collector.transform.position) < .35f,
                "Hera's ribbon must follow both mortals while the target moves.");

            yield return new WaitUntil(() => session.Now >= collectedAt + .65f);
            FinalCampaignValidation.Require(!effect, "Hera's tether must clear after its brief fade.");
        }

        private static void Place(PlayerContext player, Vector2 position) =>
            player.Motor.Teleport(position, true);

        private void ConfigureInput()
        {
            originalSettings = InputSystem.settings;
            validationSettings = Instantiate(originalSettings);
            validationSettings.hideFlags = HideFlags.HideAndDontSave;
            validationSettings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            validationSettings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            validationSettings.updateMode = InputSettings.UpdateMode.ProcessEventsInDynamicUpdate;
            InputSystem.settings = validationSettings;

            foreach (InputDevice device in InputSystem.devices)
            {
                if (device.enabled && (device is Gamepad || device is Joystick))
                    disabledDevices.Add(device);
            }
            foreach (InputDevice device in disabledDevices)
                InputSystem.DisableDevice(device);

            first = InputSystem.AddDevice<Gamepad>();
            second = InputSystem.AddDevice<Gamepad>();
            keyboard = InputSystem.AddDevice<Keyboard>();
            keyboard.MakeCurrent();
            FinalCampaignValidation.Require(LocalGamepads.ForPlayer(0)?.Device == first &&
                LocalGamepads.ForPlayer(1)?.Device == second, "Virtual controller assignment failed.");
        }

        private static GameSession CheckScene(string sceneName, TrialLevel trial, bool playing)
        {
            GameSession session = FindAnyObjectByType<GameSession>();
            FinalCampaignValidation.Require(SceneManager.GetActiveScene().name == sceneName && session &&
                session.Trial == trial && session.IsPuzzle == (trial != TrialLevel.Arena),
                $"Scene {sceneName} did not load its configured campaign level.");
            FinalCampaignValidation.Require(session.IsPlaying == playing, $"Unexpected gameplay state in {sceneName}.");
            if (playing && trial != TrialLevel.Cooperative)
                FinalCampaignValidation.Require(session.Registry.Players[0].HomeLoadout.ActiveKind == ActiveKind.None &&
                    session.Registry.Players[1].HomeLoadout.ActiveKind == ActiveKind.None,
                    "Tutorial and arena mortals must start without Sight or Sound.");
            else if (playing)
                FinalCampaignValidation.Require(session.Registry.Players[0].HomeLoadout.ActiveKind == ActiveKind.Sight &&
                    session.Registry.Players[1].HomeLoadout.ActiveKind == ActiveKind.Sound,
                    $"The campaign powers changed in {sceneName}.");
            return session;
        }

        private static IEnumerable<object> WaitForOpening(GameSession session)
        {
            yield return new WaitUntil(() => session.IsShowingNarrative || session.IsShowingControllerGuide || session.IsPlaying);
            FinalCampaignValidation.Require(session.IsShowingNarrative && !session.IsShowingControllerGuide &&
                !session.IsPlaying, "The opening story must follow the logo directly and complete before gameplay.");
        }

        private IEnumerable<object> AdvanceStory(GameSession session, int pageCount, Gamepad pad, bool useSpaceFirst = false)
        {
            FinalCampaignValidation.Require(pageCount > 0, $"No narrative pages configured for {milestone}.");
            bool tutorial = session.Trial == TrialLevel.Tutorial;
            for (int i = 0; i < pageCount; i++)
            {
                FinalCampaignValidation.Require(session && session.IsShowingNarrative,
                    $"Narrative ended before page {i + 1} at {milestone}.");
                IEnumerable<object> continuePress = tutorial ? TapAbility(pad) : TapA(pad);
                if (i == 0 && useSpaceFirst)
                    continuePress = TapSpace();
                foreach (object step in continuePress)
                    yield return step;
            }
            if (tutorial && session && session.State == MatchState.Finished)
                yield return new WaitUntil(() => !session || !session.IsShowingNarrative);
            FinalCampaignValidation.Require(!session || !session.IsShowingNarrative,
                $"Continue did not finish the narrative at {milestone}.");
        }

        private IEnumerable<object> TapSpace()
        {
            InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Space));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(keyboard.spaceKey.isPressed, "The virtual keyboard did not receive Space.");
            InputSystem.QueueStateEvent(keyboard, new KeyboardState());
            yield return null;
            yield return null;
        }

        private static IEnumerable<object> TapA(Gamepad pad)
        {
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(pad.buttonSouth.isPressed, "The virtual pad did not receive A.");
            InputSystem.QueueStateEvent(pad, new GamepadState());
            yield return null;
            yield return null;
        }

        private void Finish(Exception error = null)
        {
            finished = true;
            if (first != null && first.added)
                InputSystem.RemoveDevice(first);
            if (second != null && second.added)
                InputSystem.RemoveDevice(second);
            if (keyboard != null && keyboard.added)
                InputSystem.RemoveDevice(keyboard);
            foreach (InputDevice device in disabledDevices)
            {
                if (device.added)
                    InputSystem.EnableDevice(device);
            }
            if (validationSettings && originalSettings)
            {
                InputSystem.settings = originalSettings;
                Destroy(validationSettings);
            }
            FinalCampaignValidation.Exit(error);
        }
    }
}
