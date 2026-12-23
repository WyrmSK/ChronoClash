using System;
using Assets;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// Remix 9.7: under the ChronoClash loading screen the game plays only its music. Everything else (the box and the book opening behind it,
// voices, ambience) is silent, and comes up as that screen goes. The client asks one place how loud each kind of sound is,
// SoundUtils.GetCategoryVolume, and this follows it there: the player's options are read, never written.
internal static class NativeLoadingSound
{
    private static ManualLogSource log;
    private static bool silent;
    private static float rising = -1;
    private static bool musicWaits;

    internal static void Silence(ManualLogSource logger)
    {
        log = logger;
        try
        {
            new Harmony("solostone.loading-sound").Patch(
                AccessTools.Method(typeof(SoundUtils), "GetCategoryVolume", new[] { typeof(Global.SoundCategory) }) ?? throw new MissingMethodException("SoundUtils", "GetCategoryVolume"),
                postfix: new HarmonyMethod(typeof(NativeLoadingSound), nameof(VolumeAsked)));
            silent = true;
        }
        catch (Exception error) { log.LogWarning("LOADING_SOUND the game is not silent while it loads: " + error.Message); }
    }

    // The loading screen is going, for whatever reason.
    internal static void Return()
    {
        if (!silent) return;
        silent = false;
        rising = Time.realtimeSinceStartup;
        log.LogInfo("LOADING_SOUND the game's sounds come up");
    }

    // Every frame while they come up: what is already playing is set again.
    internal static void Update()
    {
        if (silent) musicWaits = NativeLoadingScreen.OwnMusic;
        if (rising < 0) return;
        if (Level >= 1) rising = -1;
        SoundManager sound = SoundManager.Get();
        if (sound == null || !sound.IsInitialized()) return;
        foreach (Global.SoundCategory kind in Enum.GetValues(typeof(Global.SoundCategory)))
            try { sound.UpdateCategoryVolume(kind); }
            catch (Exception error) { if (rising < 0) log.LogInfo("LOADING_SOUND " + kind + ": " + error.Message); }   // a source without its data; new sounds are not affected
    }

    private static float Level => silent ? 0 : rising < 0 ? 1 : LoadingScreenRules.SoundLevel(Time.realtimeSinceStartup - rising);

    private static void VolumeAsked(Global.SoundCategory cat, ref float __result)
    {
        // With music of its own under the screen, the game's waits too: two at once, or one cut by the next, is what it is there to avoid.
        if ((silent || rising >= 0) && (musicWaits || !SoundUtils.IsMusicCategory(cat))) __result *= Level;
    }
}
