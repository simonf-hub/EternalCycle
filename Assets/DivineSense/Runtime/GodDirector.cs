using System;
using UnityEngine;
using Random = UnityEngine.Random;

namespace DivineSense
{
    public sealed class GodDirector : MonoBehaviour
    {
        private static readonly GodKind[] BlessingGods =
            { GodKind.Athena, GodKind.Zeus, GodKind.Hera, GodKind.Ares };

        public GameSession Session;
        internal event Action<PlayerContext, GodKind> Blessed;
        internal float BlessingRemaining => Mathf.Max(0f, nextAt - Session.Now);

        private float nextAt;

        private void Start() => nextAt = Session.Settings.GodInterval;

        private void Update()
        {
            if (!Session.IsPlaying || Session.Trial != TrialLevel.Arena || Session.Now < nextAt)
                return;

            nextAt += Session.Settings.GodInterval;
            PlayerContext[] players = Session.Registry.Players;
            var (first, second) = DrawBlessings(players[0].Score.Total, players[1].Score.Total);
            players[0].Abilities.GrantBlessing(first);
            players[1].Abilities.GrantBlessing(second);
            GameAudio.Play(GameAudio.Blessing);
            Blessed?.Invoke(players[0], first);
            Blessed?.Invoke(players[1], second);
        }

        private static (GodKind First, GodKind Second) DrawBlessings(int firstFollowers, int secondFollowers)
        {
            // Draw for the trailing player first so the other draw can exclude their power.
            int first;
            if (firstFollowers == secondFollowers)
                first = Random.Range(0, BlessingGods.Length);
            else
            {
                GodKind trailingBlessing = Random.Range(0, 4) switch
                {
                    0 or 1 => GodKind.Athena,
                    2 => GodKind.Ares,
                    _ => GodKind.Hera
                };
                first = Array.IndexOf(BlessingGods, trailingBlessing);
            }

            int second = Random.Range(0, BlessingGods.Length - 1);
            if (second >= first) second++;

            return firstFollowers > secondFollowers
                ? (BlessingGods[second], BlessingGods[first])
                : (BlessingGods[first], BlessingGods[second]);
        }
    }
}
