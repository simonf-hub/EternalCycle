using UnityEngine;

namespace DivineSense
{
    public sealed class MatchSetupController : MonoBehaviour
    {
        public GameSession Session;

        public void BeginTrial()
        {
            bool arena = Session.Trial == TrialLevel.Arena;
            Begin(arena ? ActiveKind.None : ActiveKind.Sight, MovementKind.Touch,
                arena ? ActiveKind.None : ActiveKind.Sound, MovementKind.Taste);
        }

        public void Begin(ActiveKind ambroSense, MovementKind ambroMovement, ActiveKind siaSense, MovementKind siaMovement)
        {
            if (Session.State != MatchState.Setup)
                return;

            PlayerContext[] players = Session.Registry.Players;
            players[0].HomeLoadout = new RuntimeLoadout(0, ambroSense, ambroMovement);
            players[1].HomeLoadout = new RuntimeLoadout(1, siaSense, siaMovement);

            foreach (PlayerContext player in players)
            {
                player.EquippedLoadout = player.HomeLoadout;
                player.Score.Initialize();
                player.Input.Placement(false);
                player.Motor.Begin();
            }

            Session.StartRound();
        }
    }
}
