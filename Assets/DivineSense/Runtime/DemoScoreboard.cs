using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace DivineSense
{
    [Serializable]
    internal sealed class DemoScoreboard
    {
        internal const int Capacity = 5;
        private const string PreferenceKey = "EternalCycle.DemoScoreboard";

        [SerializeField] private List<Round> topRounds = new();

        internal Round Latest { get; private set; }
        internal IReadOnlyList<Round> TopRounds => topRounds;

        internal static DemoScoreboard RecordRound(int ambroScore, int siaScore)
        {
            DemoScoreboard scoreboard = Load();
            var round = new Round(ambroScore, siaScore);
            scoreboard.Latest = round;

            int rank = scoreboard.topRounds.FindIndex(saved => saved.BestScore < round.BestScore);
            if (rank < 0)
                scoreboard.topRounds.Add(round);
            else
                scoreboard.topRounds.Insert(rank, round);

            if (scoreboard.topRounds.Count > Capacity)
                scoreboard.topRounds.RemoveAt(Capacity);

            try
            {
                PlayerPrefs.SetString(PreferenceKey, JsonUtility.ToJson(scoreboard));
                PlayerPrefs.Save();
            }
            catch (PlayerPrefsException exception)
            {
                Debug.LogWarning($"Could not save the demo scoreboard. {exception.Message}");
            }

            return scoreboard;
        }

        private static DemoScoreboard Load()
        {
            string json = PlayerPrefs.GetString(PreferenceKey);
            if (string.IsNullOrEmpty(json))
                return new DemoScoreboard();

            try
            {
                DemoScoreboard scoreboard = JsonUtility.FromJson<DemoScoreboard>(json);
                if (scoreboard?.topRounds != null)
                {
                    scoreboard.topRounds = scoreboard.topRounds
                        .Where(round => round != null && round.AmbroScore >= 0 && round.SiaScore >= 0)
                        .OrderByDescending(round => round.BestScore)
                        .Take(Capacity)
                        .ToList();
                    return scoreboard;
                }
            }
            catch (ArgumentException)
            {
                // Start a new scoreboard if the saved JSON cannot be read.
            }

            return new DemoScoreboard();
        }

        [Serializable]
        internal sealed class Round
        {
            [SerializeField] private int ambroScore;
            [SerializeField] private int siaScore;

            internal int AmbroScore => ambroScore;
            internal int SiaScore => siaScore;
            internal int BestScore => Math.Max(ambroScore, siaScore);

            internal Round(int ambroScore, int siaScore)
            {
                this.ambroScore = ambroScore;
                this.siaScore = siaScore;
            }
        }
    }
}
