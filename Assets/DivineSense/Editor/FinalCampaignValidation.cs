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

        [InitializeOnLoadMethod]
        private static void Resume()
        {
            if (SessionState.GetBool(PendingKey, false))
                EditorApplication.update += Attach;
        }

        public static void Run()
        {
            try
            {
                string[] expected =
                {
                    "Assets/Scenes/Level_0.unity",
                    "Assets/Scenes/Level_1.unity",
                    "Assets/Scenes/Level_2.unity"
                };
                EditorBuildSettingsScene[] scenes = EditorBuildSettings.scenes;
                Require(scenes.Length == expected.Length, "Build Settings must contain exactly three scenes.");
                for (int i = 0; i < expected.Length; i++)
                    Require(scenes[i].enabled && scenes[i].path == expected[i],
                        $"Build slot {i} must be enabled and use {expected[i]}.");

                EditorSceneManager.OpenScene(expected[0]);
                SessionState.SetBool(PendingKey, true);
                EditorApplication.update += Attach;
                EditorApplication.isPlaying = true;
            }
            catch (Exception error)
            {
                Exit(error);
            }
        }

        private static void Attach()
        {
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
                return;

            EditorApplication.update -= Attach;
            new GameObject("Final Campaign Validation").AddComponent<FinalCampaignValidationRunner>();
        }

        internal static void Require(bool condition, string message)
        {
            if (!condition)
                throw new InvalidOperationException(message);
        }

        internal static void Exit(Exception error = null)
        {
            SessionState.SetBool(PendingKey, false);
            if (error == null)
                Debug.Log("FINAL_CAMPAIGN_VALIDATION_OK: build order, controller guide, opening, A/left-stick/B controls, " +
                    "tutorial exit and gifts, Zeus transition, timed arena blessings and Zeus shield, timed arena results, " +
                    "Athena transition, co-op gates and exit, replay.");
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
        private double started;
        private string milestone = "controller guide";
        private bool finished;

        private IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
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
            if (!finished && EditorApplication.timeSinceStartup - started > 30)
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
            foreach (object step in DismissControllerGuide(tutorial, first))
                yield return step;

            milestone = "opening";
            foreach (object step in AdvanceStory(tutorial, story.Opening.Count, first))
                yield return step;
            CheckScene("Level_0", TrialLevel.Tutorial, playing: true);

            milestone = "tutorial controller controls";
            PlayerContext ambro = tutorial.Registry.Players[0];
            PlayerContext sia = tutorial.Registry.Players[1];
            InputSystem.QueueStateEvent(first, new GamepadState().WithButton(GamepadButton.DpadRight));
            yield return null;
            yield return null;
            FinalCampaignValidation.Require(Mathf.Abs(ambro.Input.Horizontal) < 0.01f,
                "D-pad movement must be ignored in the final campaign.");

            bool castSight = false;
            ambro.Abilities.Activated += sense => castSight = sense == ActiveKind.Sight;
            InputSystem.QueueStateEvent(first,
                new GamepadState { leftStick = new Vector2(0.8f, 0) }.WithButton(GamepadButton.East));
            yield return null;
            yield return null;
            yield return new WaitForFixedUpdate();
            FinalCampaignValidation.Require(ambro.Input.Horizontal > 0.5f && Mathf.Abs(sia.Input.Horizontal) < 0.01f,
                "The first controller's left stick must move only Ambro.");
            FinalCampaignValidation.Require(castSight, "The first controller's B button did not cast Sight.");
            InputSystem.QueueStateEvent(first, new GamepadState());
            yield return null;
            yield return null;

            milestone = "tutorial jump";
            yield return new WaitUntil(() => ambro.Motor.Grounded);
            InputSystem.QueueStateEvent(first, new GamepadState().WithButton(GamepadButton.South));
            for (int step = 0; step < 8 && ambro.Motor.Body.linearVelocity.y < 1f; step++)
                yield return new WaitForFixedUpdate();
            FinalCampaignValidation.Require(ambro.Motor.Body.linearVelocity.y > 1f,
                "The first controller's A button did not jump from the tutorial floor.");
            InputSystem.QueueStateEvent(first, new GamepadState());

            milestone = "tutorial exit";
            foreach (object step in ClearCooperativeLayout(tutorial))
                yield return step;

            milestone = "Zeus transition";
            yield return new WaitForSecondsRealtime(0.55f);
            foreach (object step in AdvanceStory(tutorial, story.ZeusTransition.Count, second))
                yield return step;
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == "Level_1");
            yield return null;

            milestone = "timed arena blessings";
            GameSession arena = CheckScene("Level_1", TrialLevel.Arena, playing: true);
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
            foreach (object step in DismissControllerGuide(replay, second))
                yield return step;

            milestone = "optional tutorial gifts";
            foreach (object step in AdvanceStory(replay, story.Opening.Count, first))
                yield return step;
            foreach (object step in CollectTutorialGifts(replay))
                yield return step;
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

        private static IEnumerable<object> ClearCooperativeLayout(GameSession session)
        {
            var layout = session.GetComponent<CooperativeLevelController>();
            var first = session.Registry.Players[0];
            var second = session.Registry.Players[1];
            string sceneName = SceneManager.GetActiveScene().name;
            bool tutorial = session.Trial == TrialLevel.Tutorial;
            FinalCampaignValidation.Require(layout && layout.Exit && layout.Checkpoints.Length > 0,
                $"The {sceneName} layout is missing its exit or recovery points.");

            Bounds exitBounds = layout.Exit.bounds;
            Vector2 exit = exitBounds.center;
            if (!tutorial)
            {
                FinalCampaignValidation.Require(layout.RequiredReveals.Length > 0 && layout.RequiredBreaks.Length > 0 &&
                    layout.RequiredGates.Length == 2, "The final cooperative level is missing its required objectives.");
                Place(first, exit + Vector2.left * .55f);
                Place(second, exit + Vector2.right * .55f);
                yield return null;
                yield return null;
                FinalCampaignValidation.Require(session.IsPlaying,
                    $"The {sceneName} exit advanced before its objectives were cleared.");
            }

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

            if (!tutorial)
            {
                var firstStep = layout.RequiredReveals[0];
                var firstWall = layout.RequiredBreaks[0];
                Place(second, (Vector2)firstStep.transform.position + Vector2.up);
                second.Abilities.Sound.Activate(second);
                Place(first, (Vector2)firstWall.transform.position + Vector2.right * 1.5f);
                first.Abilities.Sight.Activate(first);
                FinalCampaignValidation.Require(!firstStep.Exists && firstWall.Exists,
                    "Sight and Sound must be able to reverse completed objectives without blocking the exit.");
            }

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

            if (tutorial)
            {
                var platforms = FindObjectsByType<SensePlatform>();
                var bridge = Array.Find(platforms, platform => !platform.InitiallyExists);
                var wall = Array.Find(platforms, platform => platform.InitiallyExists);
                FinalCampaignValidation.Require(bridge && !bridge.Exists && wall && wall.Exists &&
                    FindObjectsByType<GodPickup>().Length == 4,
                    "The tutorial must finish with the bridge faint, the wall solid, and all four gifts available.");
            }
        }

        private static IEnumerable<object> CollectTutorialGifts(GameSession session)
        {
            var first = session.Registry.Players[0];
            var second = session.Registry.Players[1];
            foreach (var gift in FindObjectsByType<GodPickup>())
            {
                string giftName = GodPickup.DisplayName(gift.Kind);
                Vector2 pickupPosition = gift.transform.position;
                float collectedAt = 0f;
                bool isAthena = gift.Kind == GodKind.Athena;
                bool isHera = gift.Kind == GodKind.Hera;
                if (isAthena || isHera)
                    gift.Collected += _ => collectedAt = session.Now;
                Place(second, pickupPosition + Vector2.left * 2f);
                Place(first, pickupPosition);
                for (int step = 0; step < 6 && gift; step++)
                {
                    yield return new WaitForFixedUpdate();
                    yield return null;
                }
                FinalCampaignValidation.Require(!gift, $"The tutorial gift {giftName} did not collect on contact.");
                if (isAthena)
                    foreach (object step in CheckAthenaSwap(session, first, second, collectedAt, pickupPosition.x))
                        yield return step;
                if (isHera)
                    foreach (object step in CheckHeraPull(session, first, second, collectedAt, pickupPosition.x - 2f))
                        yield return step;
            }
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

            yield return new WaitUntil(() => session.Now >= collectedAt + 1.03f);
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
            if (playing && trial == TrialLevel.Arena)
                FinalCampaignValidation.Require(session.Registry.Players[0].HomeLoadout.ActiveKind == ActiveKind.None &&
                    session.Registry.Players[1].HomeLoadout.ActiveKind == ActiveKind.None,
                    "Arena mortals must start without Sight or Sound.");
            else if (playing)
                FinalCampaignValidation.Require(session.Registry.Players[0].HomeLoadout.ActiveKind == ActiveKind.Sight &&
                    session.Registry.Players[1].HomeLoadout.ActiveKind == ActiveKind.Sound,
                    $"The campaign powers changed in {sceneName}.");
            return session;
        }

        private static IEnumerable<object> DismissControllerGuide(GameSession session, Gamepad pad)
        {
            FinalCampaignValidation.Require(session.IsShowingControllerGuide && !session.IsShowingNarrative &&
                !session.IsPlaying, "The controller guide must appear before the opening narration.");
            foreach (object step in TapA(pad))
                yield return step;
            FinalCampaignValidation.Require(!session.IsShowingControllerGuide && session.IsShowingNarrative &&
                !session.IsPlaying, "A must close the controller guide and start the opening narration.");
        }

        private IEnumerable<object> AdvanceStory(GameSession session, int pageCount, Gamepad pad)
        {
            FinalCampaignValidation.Require(pageCount > 0, $"No narrative pages configured for {milestone}.");
            for (int i = 0; i < pageCount; i++)
            {
                FinalCampaignValidation.Require(session && session.IsShowingNarrative,
                    $"Narrative ended before page {i + 1} at {milestone}.");
                foreach (object step in TapA(pad))
                    yield return step;
            }
            FinalCampaignValidation.Require(!session || !session.IsShowingNarrative,
                $"A did not finish the narrative at {milestone}.");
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
            foreach (InputDevice device in disabledDevices)
            {
                if (device.added)
                    InputSystem.EnableDevice(device);
            }
            if (validationSettings)
            {
                InputSystem.settings = originalSettings;
                Destroy(validationSettings);
            }
            FinalCampaignValidation.Exit(error);
        }
    }
}
