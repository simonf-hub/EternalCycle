using UnityEngine;

namespace DivineSense
{
    [RequireComponent(typeof(GameSession), typeof(MatchSetupController), typeof(LevelZeroCourse))]
    [RequireComponent(typeof(LevelZeroPresentation), typeof(LevelZeroBlessings))]
    public sealed class LevelZeroController : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer backdrop;
        [SerializeField] private Texture2D movementDemonstration;
        [SerializeField] private Texture2D platformDemonstration;

        private const float ViewHalfHeight = 5.5f;
        private const float GlidePracticeSeconds = .12f;

        private GameSession session;
        private MatchSetupController setup;
        private LevelZeroCourse course;
        private LevelZeroPresentation presentation;
        private LevelZeroBlessings blessings;
        private bool gateOpened;
        private bool ambroGlided, ambroDashed, siaJumped, siaDashed;
        private float glideTime;
        private int shownCrumbleCount = -1;

        private int Area { get; set; }
        private PlayerContext Ambro => session.Registry.Players[0];
        private PlayerContext Sia => session.Registry.Players[1];
        private bool PracticingMovement => session.IsPlaying && Area == 0;

        private void Start()
        {
            session = GetComponent<GameSession>();
            setup = GetComponent<MatchSetupController>();
            course = GetComponent<LevelZeroCourse>();
            presentation = GetComponent<LevelZeroPresentation>();
            blessings = GetComponent<LevelZeroBlessings>();

            session.Settings.ScrollSpeed = 0f;
            course.Build(session);
            Vector3 blessingEntrance = course.BlessingHall.position;
            blessings.Initialize(session, blessingEntrance.x, course.BlessingEnd,
                blessingEntrance.y, course.ZeusLocation.position);
            Ambro.Motor.DashStepped += RecordAmbroDash;
            Sia.Motor.DoubleJumped += RecordSiaJump;
            Sia.Motor.DashStepped += RecordSiaDash;

            ResetAtCheckpoint(Ambro);
            ResetAtCheckpoint(Sia);
            FollowPlayers();
            session.BeginCooperativeLevel(() =>
            {
                setup.Begin(ActiveKind.None, MovementKind.Touch, ActiveKind.None, MovementKind.Taste);
                EnterArea(0);
            });
        }

        private void FixedUpdate()
        {
            if (!PracticingMovement || ambroGlided)
                return;

            bool crossing = course.InMovementGap(Ambro.Endpoint) && Ambro.Motor.Glide.Charging;
            glideTime = crossing ? glideTime + Time.fixedDeltaTime : 0f;
            if (glideTime < GlidePracticeSeconds)
                return;

            ambroGlided = true;
            UpdateMovementGuidance();
        }

        private void LateUpdate()
        {
            if (!session.IsPlaying)
                return;

            if (Ambro.Endpoint.y < course.FallHeight)
            {
                ResetAtCheckpoint(Ambro);
                session.World.ShakeOnDeath();
            }
            if (Sia.Endpoint.y < course.FallHeight)
            {
                ResetAtCheckpoint(Sia);
                session.World.ShakeOnDeath();
            }

            FollowPlayers();
            if (Area == 3)
            {
                if (blessings.IsNearZeus(Ambro) && blessings.IsNearZeus(Sia))
                    session.CompleteCooperativeLevel();
                return;
            }

            if (Area == 1 && shownCrumbleCount != course.CrumbledCount)
            {
                shownCrumbleCount = course.CrumbledCount;
                presentation.SetGuidance(shownCrumbleCount == course.CrumbleCount
                    ? "You’ve broken the temporary platforms. Meet at the next checkpoint."
                    : $"Land on each orange platform and move before it falls. {shownCrumbleCount}/{course.CrumbleCount} broken.");
            }

            if (!gateOpened && LessonComplete())
            {
                course.OpenGate(Area);
                gateOpened = true;
            }

            int nextArea = Area + 1;
            if (gateOpened && course.EnteredArea(nextArea, Ambro) && course.EnteredArea(nextArea, Sia))
                EnterArea(nextArea);
        }

        private bool LessonComplete() => Area switch
        {
            1 => course.CrumbledCount == course.CrumbleCount,
            2 => blessings.AllAcquired,
            _ => false
        };

        private void EnterArea(int area)
        {
            Area = area;
            gateOpened = false;
            blessings.SetArea(area + 1);
            presentation.ClearGuidance();

            switch (area)
            {
                case 0:
                    course.OpenGate(area);
                    gateOpened = true;
                    UpdateMovementGuidance();
                    ShowLesson("Movement abilities",
                        "As Ambro, hold jump while falling to glide. Release it to dash up.\n" +
                        "As Sia, jump again in midair. Tap right twice quickly to dash.",
                        movementDemonstration);
                    break;
                case 1:
                    presentation.SetGuidance("Land on each orange platform and move before it falls.");
                    ResetAtCheckpoint(Ambro);
                    ResetAtCheckpoint(Sia);
                    FollowPlayers();
                    ShowLesson("Temporary platforms",
                        "Orange platforms crack after you land on them. Hop to a solid platform and let the orange one break. Break them all to open the gate.",
                        platformDemonstration);
                    break;
                case 3:
                    presentation.SetObjective("Approach Zeus together");
                    break;
            }
        }

        private void ShowLesson(string title, string body, Texture2D demonstration)
        {
            session.SetTutorialSuspended(true);
            presentation.ShowTutorial(title, body, demonstration, () => session.SetTutorialSuspended(false));
        }

        private void RecordAmbroDash()
        {
            if (!PracticingMovement || ambroDashed || !course.InMovementRise(Ambro.Endpoint))
                return;

            ambroDashed = true;
            UpdateMovementGuidance();
        }

        private void RecordSiaDash()
        {
            if (!PracticingMovement || siaDashed || !course.InMovementGap(Sia.Endpoint) ||
                Sia.Motor.Body.linearVelocity.x <= Sia.Settings.MoveSpeed)
                return;

            siaDashed = true;
            UpdateMovementGuidance();
        }

        private void RecordSiaJump()
        {
            if (!PracticingMovement || siaJumped || !course.InMovementRise(Sia.Endpoint))
                return;

            siaJumped = true;
            UpdateMovementGuidance();
        }

        private void UpdateMovementGuidance()
        {
            if (ambroGlided && ambroDashed && siaJumped && siaDashed)
            {
                presentation.SetGuidance("Well done, both of you. Meet at the next checkpoint.");
                return;
            }

            string ambro = !ambroGlided ? "Ambro, hold jump as you fall over the gap."
                : !ambroDashed ? "Ambro, release your glide to dash up the ledge." : "";
            string sia = !siaDashed ? "Sia, double-tap right across the gap."
                : !siaJumped ? "Sia, jump again in midair to reach the ledge." : "";
            presentation.SetGuidance(ambro.Length != 0 && sia.Length != 0 ? ambro + " " + sia : ambro + sia);
        }

        private void ResetAtCheckpoint(PlayerContext player)
        {
            player.Status.Clear();
            player.Motor.SetSize(1f);
            player.Motor.Teleport(course.Spawn(Area, player.Id), true);
            player.Input.DiscardActions();
        }

        private void FollowPlayers()
        {
            Camera view = session.World.Camera;
            Vector2 first = Ambro.Endpoint;
            Vector2 second = Sia.Endpoint;
            float halfHeight = Mathf.Max(ViewHalfHeight, Mathf.Max(
                Mathf.Abs(first.y - second.y) * .5f + 2.8f,
                (Mathf.Abs(first.x - second.x) * .5f + 3.5f) / view.aspect));
            float halfWidth = halfHeight * view.aspect;
            float left = course.LeftLimit + halfWidth;
            float right = course.RightLimit - halfWidth;
            Vector2 center = (first + second) * .5f + Vector2.up * 1.2f;
            center.x = left <= right ? Mathf.Clamp(center.x, left, right) : (left + right) * .5f;
            center.y = Mathf.Max(course.FallHeight + halfHeight, center.y);

            view.orthographicSize = halfHeight;
            view.transform.position = new Vector3(center.x, center.y, view.transform.position.z);
            if (!backdrop)
                return;

            Vector2 artSize = backdrop.sprite.bounds.size;
            float padding = 2f * SceneModeController.DeathShakeDistance;
            float scale = Mathf.Max((2f * halfWidth + padding) / artSize.x, (2f * halfHeight + padding) / artSize.y);
            backdrop.transform.localScale = new Vector3(scale, scale, 1f);
        }

        private void OnDestroy()
        {
            if (!session)
                return;

            if (Ambro)
                Ambro.Motor.DashStepped -= RecordAmbroDash;
            if (Sia)
            {
                Sia.Motor.DoubleJumped -= RecordSiaJump;
                Sia.Motor.DashStepped -= RecordSiaDash;
            }
        }
    }
}
