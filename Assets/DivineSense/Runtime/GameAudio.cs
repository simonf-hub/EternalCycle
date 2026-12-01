using FMOD.Studio;
using FMODUnity;
using UnityEngine;

namespace DivineSense
{
    internal static class GameAudio
    {
        internal const string Jump = "event:/SFX_jump";
        internal const string Land = "event:/SFX_land";
        internal const string Death = "event:/SFX_death";
        internal const string Footsteps = "event:/SFX_footsteps";
        internal const string UpDash = "event:/SFX_upDash";
        internal const string ForwardDash = "event:/SFX_forwardDash";
        internal const string Glide = "event:/SFX_glide";

        internal const string Blessing = "event:/SFX_blessing";
        internal const string AthenaPosition = "event:/SFX_Athena'sPosition";
        internal const string ZeusAgility = "event:/SFX_Zeus'sAgility";
        internal const string HeraPull = "event:/SFX_Hera'sPull";
        internal const string AresStareCast = "event:/SFX_Ares'sStare_cast";
        internal const string AresStareHit = "event:/SFX_Ares'sStare_hit";

        internal const string UiClick = "event:/UI_click";
        internal const string LevelZeroAmbience = "event:/ambience_level_0";
        internal const string LevelZeroMusic = "event:/music_level_0";
        internal const string LevelOneMusic = "event:/music_level_1";

        internal static void Play(string path) => RuntimeManager.PlayOneShot(path);

        internal static EventInstance Start(string path, float initialVolume = 1f)
        {
            try
            {
                EventInstance instance = RuntimeManager.CreateInstance(path);
                if (initialVolume != 1f)
                    instance.setVolume(initialVolume);
                FMOD.RESULT result = instance.start();
                if (result == FMOD.RESULT.OK)
                    return instance;

                instance.release();
                Debug.LogWarning($"[FMOD] Could not start {path} ({result}).");
            }
            catch (EventNotFoundException)
            {
                Debug.LogWarning($"[FMOD] Event not found: {path}");
            }

            return default;
        }

        internal static void Stop(ref EventInstance instance)
        {
            if (instance.isValid())
            {
                instance.stop(FMOD.Studio.STOP_MODE.ALLOWFADEOUT);
                instance.release();
            }

            instance = default;
        }
    }
}
