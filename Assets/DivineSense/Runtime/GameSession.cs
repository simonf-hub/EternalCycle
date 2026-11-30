using System;
using System.Collections;
using System.Collections.Generic;
using EternalCycle;
using FMOD.Studio;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DivineSense
{
    public enum TrialLevel { Tutorial = 1, Arena = 2, Cooperative = 3 }

    [DefaultExecutionOrder(-200)]
    public sealed class GameSession : MonoBehaviour
    {
        private const string TutorialScene = "Level_0";
        private const string ArenaScene = "Level_1";
        private const string CooperativeScene = "Level_2";
        private const float LevelZeroMusicFadeOutSeconds = 10f;

        public TrialLevel Trial;
        public GameSettings Settings;
        public PlayerRegistry Registry;
        public SceneModeController World;
        [SerializeField, Min(0f), Tooltip("Seconds from landing to crumble. Zero uses the shared settings.")]
        private float crumbleDelayOverride;
        [SerializeField, Min(0f), Tooltip("Seconds for Level 0 gameplay music to fade in. Zero starts at full volume.")]
        private float levelZeroMusicFadeSeconds = 3f;

        public MatchState State { get; private set; }
        public bool IsPlaying => State == MatchState.Playing && !tutorialSuspended;
        public bool IsPuzzle => Trial == TrialLevel.Tutorial || Trial == TrialLevel.Cooperative;
        public float Now { get; private set; }
        public string Result { get; private set; }
        public bool IsShowingResults => results != null && results.enabled;
        public bool IsShowingControllerGuide => tutorialPresentation
            ? tutorialPresentation.IsShowingControllerGuide
            : narrative != null && narrative.enabled && narrative.IsShowingControllerGuide;
        public bool IsShowingNarrative => tutorialPresentation
            ? tutorialPresentation.IsShowingNarrative
            : narrative != null && narrative.enabled && !narrative.IsShowingControllerGuide;
        public event Action<string> Finished;

        private TrialStory story;
        private LevelZeroPresentation tutorialPresentation;
        private NarrativeSequence narrative;
        private ArenaResults results;
        private TrialContinueInput completionInput;
        private EventInstance music;
        private EventInstance ambience;
        private Coroutine musicFade;
        private bool tutorialSuspended;

        private void Awake()
        {
            Settings = Instantiate(Settings);
            if (crumbleDelayOverride > 0f)
                Settings.CrumbleDelay = crumbleDelayOverride;
            story = Resources.Load<TrialStory>("TrialStory");
            if (Trial == TrialLevel.Tutorial)
                tutorialPresentation = GetComponent<LevelZeroPresentation>();
        }

        private void Start()
        {
            if (Trial == TrialLevel.Arena)
                GetComponent<MatchSetupController>().BeginTrial();
        }

        private void Update()
        {
            if (IsPlaying)
            {
                Now = IsPuzzle ? Now + Time.deltaTime : Mathf.Min(Now + Time.deltaTime, Settings.RoundDuration);
                if (!IsPuzzle && Now >= Settings.RoundDuration)
                    FinishRound();
            }
            else if (Trial == TrialLevel.Cooperative && State == MatchState.Finished && completionInput.Pressed())
            {
                GameAudio.Play(GameAudio.UiClick);
                SceneManager.LoadScene(TutorialScene);
            }
        }

        public void StartRound()
        {
            Now = 0;
            State = MatchState.Playing;

            if (Trial == TrialLevel.Tutorial)
            {
                GameAudio.Stop(ref ambience);
                if (music.isValid())
                    return;

                float fadeSeconds = levelZeroMusicFadeSeconds;
                music = GameAudio.Start(GameAudio.LevelZeroMusic, fadeSeconds > 0f ? 0f : 1f);
                if (fadeSeconds > 0f && music.isValid())
                    musicFade = StartCoroutine(FadeMusic(0f, 1f, fadeSeconds));
            }
            else if (Trial == TrialLevel.Arena)
            {
                // Let the authored track finish even if the round or scene ends first.
                GameAudio.Play(GameAudio.LevelOneMusic);
            }
        }

        private IEnumerator FadeMusic(float startVolume, float targetVolume, float seconds)
        {
            double startedAt = Time.unscaledTimeAsDouble;
            float progress = 0f;
            while (progress < 1f)
            {
                yield return null;
                if (!music.isValid())
                    break;

                progress = Mathf.Clamp01((float)((Time.unscaledTimeAsDouble - startedAt) / seconds));
                music.setVolume(Mathf.SmoothStep(startVolume, targetVolume, progress));
            }

            musicFade = null;
            if (targetVolume == 0f)
                GameAudio.Stop(ref music);
        }

        private void FadeOutLevelZeroMusic()
        {
            if (!music.isValid())
                return;

            if (musicFade != null)
                StopCoroutine(musicFade);

            music.getVolume(out float startVolume);
            musicFade = StartCoroutine(FadeMusic(startVolume, 0f, LevelZeroMusicFadeOutSeconds));
        }

        public void BeginCooperativeLevel(Action start)
        {
            if (Trial == TrialLevel.Tutorial && !ambience.isValid())
                ambience = GameAudio.Start(GameAudio.LevelZeroAmbience);

            if (tutorialPresentation)
                tutorialPresentation.PlayOpening(start);
            else if (Trial == TrialLevel.Tutorial)
                Present(story?.Opening, start, controllerGuide: Resources.Load<Texture2D>("Controller-Guide"));
            else
                start();
        }

        public void CompleteCooperativeLevel()
        {
            if (!IsPlaying)
                return;

            Result = Trial == TrialLevel.Tutorial ? "Tutorial complete" : "Trials complete";
            EndPlay();
            if (Trial == TrialLevel.Tutorial)
                FadeOutLevelZeroMusic();

            if (tutorialPresentation)
                tutorialPresentation.PlayZeus(() => SceneManager.LoadScene(ArenaScene));
            else if (Trial == TrialLevel.Tutorial)
                Present(story?.ZeusTransition, () => SceneManager.LoadScene(ArenaScene), fadeIn: true);
            else
                completionInput.Reset();
        }

        internal void SetTutorialSuspended(bool suspended)
        {
            if (Trial != TrialLevel.Tutorial || State != MatchState.Playing || tutorialSuspended == suspended)
                return;

            tutorialSuspended = suspended;
            foreach (PlayerContext player in Registry.Players)
            {
                player.Input.DiscardActions();
                if (suspended)
                    player.Motor.Freeze();
                else
                    player.Motor.Begin();
            }
        }

        public void FinishRound()
        {
            if (!IsPlaying)
                return;

            int ambroScore = Registry.Players[0].Score.Total;
            int siaScore = Registry.Players[1].Score.Total;
            Result = ambroScore == siaScore ? "DRAW — THE GODS DEMAND A REMATCH"
                : LocalGamepads.ContestantName(ambroScore > siaScore ? 0 : 1) + " WINS THE GODS' APPROVAL";

            if (Trial == TrialLevel.Arena)
            {
                results = gameObject.AddComponent<ArenaResults>();
                results.Play(this, () => Present(story?.AthenaTransition,
                    () => SceneManager.LoadScene(CooperativeScene), fadeIn: true));
            }
            EndPlay();
        }

        private void EndPlay()
        {
            State = MatchState.Finished;
            foreach (PlayerContext player in Registry.Players)
            {
                player.Status.Clear();
                player.Input.DiscardActions();
                player.Motor.Freeze();
            }

            Finished?.Invoke(Result);
        }

        private void OnDestroy()
        {
            GameAudio.Stop(ref music);
            GameAudio.Stop(ref ambience);
        }

        private void Present(IReadOnlyList<NarrativePage> pages, Action complete, bool fadeIn = false,
            Texture2D controllerGuide = null)
        {
            if (IsShowingNarrative || IsShowingControllerGuide)
                return;

            if (pages == null || pages.Count == 0)
            {
                Debug.LogError($"No story pages configured for {Trial}.", this);
                complete();
                return;
            }

            narrative = gameObject.AddComponent<NarrativeSequence>();
            narrative.Play(pages, complete, fadeIn, controllerGuide: controllerGuide);
        }
    }
}
