using System;
using DivineSense;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class RespawnRegression
{
    private const string PendingKey = "RespawnCheck";
    private static GameSession session;
    private static PlayerContext player;
    private static Vector2 markerPosition, expectedPosition;
    private static double started;
    private static float deathAt, rebornAt;
    private static int completedCycles, rebirths;
    private static bool wrongPosition, waitingForRebirth;

    [InitializeOnLoadMethod]
    private static void Resume()
    {
        if (!SessionState.GetBool(PendingKey, false))
            return;
        started = EditorApplication.timeSinceStartup;
        EditorApplication.update += Tick;
    }

    public static void Run()
    {
        SessionState.SetBool(PendingKey, true);
        EditorSceneManager.OpenScene("Assets/Scenes/Level_1.unity");
        Resume();
        EditorApplication.isPlaying = true;
    }

    private static void Tick()
    {
        try
        {
            if (EditorApplication.timeSinceStartup - started > 60)
                throw new InvalidOperationException("Respawn validation timed out");
            if (!EditorApplication.isPlaying || EditorApplication.isCompiling)
                return;

            if (!player)
            {
                session = UnityEngine.Object.FindAnyObjectByType<GameSession>();
                if (!session || !session.IsPlaying)
                    return;
                Begin();
            }

            if (!waitingForRebirth && player.Life.State == LifeState.RespawnPlacement)
            {
                deathAt = session.Now;
                player.Respawn.SetPosition(markerPosition);
                expectedPosition = player.Respawn.Position;
                waitingForRebirth = true;
            }

            float wait = session.Settings.RespawnDuration;
            if (!waitingForRebirth || session.Now <= deathAt + wait + .3f)
                return;

            if (wrongPosition || rebirths != 1 || player.Life.State != LifeState.Alive ||
                !session.World.VisibleBounds.Contains(player.Motor.BodyVisual.position))
                throw new InvalidOperationException("Offscreen death failed visible respawn");
            if (Mathf.Abs(rebornAt - deathAt - wait) > .1f)
                throw new InvalidOperationException("Respawn timing did not match the arena settings");

            if (++completedCycles < 3)
            {
                PlaceOffscreen();
                return;
            }

            Debug.Log("RESPAWN_REGRESSION_PASS: 3 offscreen deaths, 3 timed respawns at marker");
            Finish(0);
        }
        catch (Exception error)
        {
            Debug.LogException(error);
            Finish(1);
        }
    }

    private static void Begin()
    {
        var spawner = session.GetComponent<PlatformSpawner>();
        var dais = spawner.Root.Find("Starting Dais");
        if (!dais)
            throw new InvalidOperationException("Level_1 needs its Starting Dais");

        session.Settings.ScrollSpeed = 0;
        spawner.enabled = false;
        session.GetComponent<GodDirector>().enabled = false;
        foreach (var platform in spawner.Root.GetComponentsInChildren<PlatformScroller>())
        {
            if (platform.transform != dais)
                platform.gameObject.SetActive(false);
        }

        markerPosition = (Vector2)dais.position + Vector2.up * 1.5f;
        var other = session.Registry.Players[1];
        other.Motor.enabled = false;
        other.Motor.Body.simulated = false;
        other.Life.enabled = false;

        player = session.Registry.Players[0];
        player.Life.Reborn += RecordRebirth;
        PlaceOffscreen();
    }

    private static void PlaceOffscreen()
    {
        rebirths = 0;
        wrongPosition = false;
        waitingForRebirth = false;
        var outside = new Vector2(markerPosition.x, session.World.VisibleBounds.yMin - session.Settings.BoundaryMargin - 2f);
        player.Motor.Teleport(outside, true);
    }

    private static void RecordRebirth()
    {
        rebirths++;
        rebornAt = session.Now;
        wrongPosition = Vector2.Distance(player.Motor.Body.position, expectedPosition) > .1f ||
            Vector2.Distance(player.Motor.BodyVisual.position, expectedPosition) > .1f;
    }

    private static void Finish(int exit)
    {
        SessionState.SetBool(PendingKey, false);
        EditorApplication.update -= Tick;
        EditorApplication.Exit(exit);
    }
}
