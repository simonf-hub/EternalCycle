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
            int first = Random.Range(0, BlessingGods.Length);
            int second = Random.Range(0, BlessingGods.Length - 1);
            if (second >= first) second++;

            PlayerContext[] players = Session.Registry.Players;
            players[0].Abilities.GrantBlessing(BlessingGods[first]);
            players[1].Abilities.GrantBlessing(BlessingGods[second]);
            GameAudio.Play(GameAudio.Blessing);
            Blessed?.Invoke(players[0], BlessingGods[first]);
            Blessed?.Invoke(players[1], BlessingGods[second]);
        }
    }
}
