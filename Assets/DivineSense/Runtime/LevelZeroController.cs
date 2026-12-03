using UnityEngine;

namespace DivineSense
{
    [RequireComponent(typeof(GameSession), typeof(MatchSetupController), typeof(LevelZeroCourse))]
    [RequireComponent(typeof(LevelZeroPresentation), typeof(LevelZeroBlessings))]
    public sealed class LevelZeroController : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer backdrop;

        private const float ViewHalfHeight = 5.5f;

        private GameSession session;
        private MatchSetupController setup;
        private LevelZeroCourse course;
        private LevelZeroPresentation presentation;
        private LevelZeroBlessings blessings;
        private bool gateOpened;
        private int shownCrumbleCount = -1;

        private int Area { get; set; }
        private PlayerContext Ambro => session.Registry.Players[0];
        private PlayerContext Sia => session.Registry.Players[1];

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

            ResetAtCheckpoint(Ambro);
            ResetAtCheckpoint(Sia);
            FollowPlayers();
            session.BeginCooperativeLevel(() =>
            {
                setup.Begin(ActiveKind.None, MovementKind.Touch, ActiveKind.None, MovementKind.Taste);
                EnterArea(0);
            });
        }

        private void LateUpdate()
        {
            if (!session.IsPlaying)
                return;

            if (Ambro.Endpoint.y < course.FallHeight)
            {
                ResetAtCheckpoint(Ambro);
                Ambro.Life.PlayDeathFeedback();
            }
            if (Sia.Endpoint.y < course.FallHeight)
            {
                ResetAtCheckpoint(Sia);
                Sia.Life.PlayDeathFeedback();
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
                if (Area == 0)
                    presentation.SetGuidance("The gate is open. Meet at the next checkpoint.");
            }

            int nextArea = Area + 1;
            if (gateOpened && course.EnteredArea(nextArea, Ambro) && course.EnteredArea(nextArea, Sia))
                EnterArea(nextArea);
        }

        private bool LessonComplete() => Area switch
        {
            0 => course.MovementGemCollected,
            1 => course.CrumbledCount == course.CrumbleCount,
            2 => blessings.AllAcquired,
            _ => false
        };

        private void EnterArea(int area)
        {
            Area = area;
            gateOpened = false;
            blessings.SetArea(area + 1);
            course.SetMovementDemoVisible(area == 0);
            course.SetDashInstructionsVisible(area == 1);
            presentation.ClearGuidance();

            switch (area)
            {
                case 0:
                    presentation.SetGuidance("Collect the gem over the gap to unlock the next area.");
                    break;
                case 1:
                    presentation.SetGuidance("Land on each orange platform and move before it falls.");
                    break;
                case 3:
                    presentation.SetObjective("Approach Zeus together");
                    break;
            }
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
    }
}
