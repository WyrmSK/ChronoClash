using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix 8.17: no boss or character talks in a run (RunQuoteRules). The fight's mission is the boss's own adventure mission
// (RunBossVoices), so the client's mission script (MissionEntity and its adventure subclasses: GIL_Dungeon's Graymane, BRM's
// Coren and Nefarian, LOOT/DALA/ULDA/TRL) speaks its scripted lines, and the run screen (DungeonCrawlSubDef_VOLines) speaks
// its own. Every one of them ends in one of the client's line primitives, and those are what is cut here, balloon and voice:
// - MissionEntity.PlaySoundAndWait and VoPlaybackHandler.PlaySoundAndWait: small balloons with their VO (scripted lines,
//   hero power lines, emote replies). Returns an empty coroutine, as the client's own "sound failed" path does.
// - MissionEntity.PlayCharacterQuoteAndWait (12 parameters; the short overload calls it): big and banner quotes.
// - NotificationManager.CreateCharacterQuote (9 parameters; the short one calls it) and CreateBigCharacterQuoteWithText:
//   direct quotes (Nefarian on Coren's death, KT) and every run-screen line. Returns null, as a repeat-once quote does, and
//   runs the finish callback so a chain of lines ends.
// - Card.PlayEmote on the opposing hero in a run fight: the boss's START, low-cards and death lines. Never the player's own.
// - AdventureDungeonCrawlBossGraveyard.LoadBossLostToEmote: the boss's taunt when a run is lost.
// MISSION_EVENT and the turn hooks stay: missions also drive visuals from them (George and Karl's banner, Majordomo's swap).
// NotificationManager.CreateSpeechBubble stays too: the plugin's own shop balloon goes through it (NativeRunVisitKit).
// remix 8.19: a mission's own intro steps go as well (RunQuoteRules.IntroSkips): with its lines cut, Nazra Wildaxe's portal
// cutscene still held the start for many seconds, and played again every fight (its once-per-session flag is the line's).
internal static class NativeRunQuotes
{
    private static ManualLogSource log;
    private static readonly RunQuoteRules.Once logged = new RunQuoteRules.Once();
    // Lines cut in the fight counted so far (its match key) and on the run screen since the last fight's log.
    private static string countedMatch;
    private static int fightLines, screenLines;
    /// <summary>While true a character quote is the plugin's own (NativeCompanions) and shows.</summary>
    internal static bool Ours;

    private static bool RunFight => NativeRunModes.OwnsMatch;
    private static bool Silenced => RunQuoteRules.Silences(RunQuoteRules.QuotesOff, RunFight, SafeRunScreen());

    private static bool SafeRunScreen()
    {
        try { return NativeRunModes.OnRunScreen; } catch (Exception) { return false; }
    }

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        if (!RunQuoteRules.QuotesOff) { log.LogInfo("RUN_QUOTES on (switch off)"); return; }
        var direction = typeof(Notification.SpeechBubbleDirection);
        Patch(harmony, AccessTools.Method(typeof(MissionEntity), "PlaySoundAndWait"), nameof(SilentCoroutine));
        Patch(harmony, AccessTools.Method(typeof(VoPlaybackHandler), "PlaySoundAndWait"), nameof(SilentCoroutine));
        Patch(harmony, AccessTools.Method(typeof(MissionEntity), "PlayCharacterQuoteAndWait", new[] {
            typeof(string), typeof(string), typeof(string), typeof(Vector3), typeof(float), typeof(float), typeof(bool), typeof(bool),
            typeof(bool), direction, typeof(bool), typeof(bool) }), nameof(SilentCoroutine));
        Patch(harmony, AccessTools.Method(typeof(NotificationManager), "CreateCharacterQuote", new[] {
            typeof(string), typeof(Vector3), typeof(string), typeof(string), typeof(bool), typeof(float), typeof(Action<int>),
            typeof(CanvasAnchor), typeof(bool) }), nameof(NoCharacterQuote));
        Patch(harmony, AccessTools.Method(typeof(NotificationManager), "CreateBigCharacterQuoteWithText"), nameof(NoBigQuote));
        Patch(harmony, AccessTools.Method(typeof(Card), "PlayEmote", new[] { typeof(EmoteType), direction, typeof(bool) }), nameof(NoBossEmote));
        Patch(harmony, AccessTools.Method(typeof(AdventureDungeonCrawlBossGraveyard), "LoadBossLostToEmote"), nameof(NoLostTaunt));
        Patch(harmony, AccessTools.Method(typeof(GameEntity), "NotifyOfMulliganInitialized"), nameof(MatchStarted), postfix: true);
        InstallIntros(harmony);
    }

    // remix 8.19: every mission's own intro steps (RunQuoteRules.IntroSkips), found on the client's GameEntity subclasses. A
    // name filter over whatever the client has: no method is required (ClientChecks.NoteSelfAdapting).
    private static void InstallIntros(Harmony harmony)
    {
        var hooked = new List<string>();
        try
        {
            Type[] types;
            try { types = typeof(GameEntity).Assembly.GetTypes(); }
            catch (System.Reflection.ReflectionTypeLoadException partial) { types = partial.Types.Where(type => type != null).ToArray(); }
            foreach (Type type in types)
            {
                if (type == null || type.IsAbstract || !typeof(GameEntity).IsAssignableFrom(type) || type == typeof(GameEntity)) continue;
                var declared = new HashSet<string>();
                foreach (string name in RunQuoteRules.IntroSteps.Concat(new[] { RunQuoteRules.IntroHide }))
                    if (AccessTools.DeclaredMethod(type, name) != null) declared.Add(name);
                foreach (string step in RunQuoteRules.IntroSkips(declared))
                {
                    var method = AccessTools.DeclaredMethod(type, step);
                    string hook = step == RunQuoteRules.IntroHide ? nameof(SkipIntroHide) : nameof(SkipIntroStep);
                    try
                    {
                        harmony.Patch(method, prefix: new HarmonyMethod(typeof(NativeRunQuotes), hook));
                        ClientChecks.NoteSelfAdapting(method);
                        hooked.Add(type.Name + "." + step);
                    }
                    catch (Exception error) { log?.LogWarning("RUN_INTRO unavailable for " + type.Name + "." + step + ": " + error.Message); }
                }
            }
            log?.LogInfo("RUN_INTRO skips in run fights: " + (hooked.Count == 0 ? "none" : string.Join(", ", hooked.ToArray())));
        }
        catch (Exception error) { log?.LogWarning("RUN_INTRO unavailable: " + error.Message); }
    }

    // A mission's own intro step in a run fight: nothing, at once (its lines are cut anyway, and its waits and animations
    // held the game for many seconds). The mulligan then runs the client's plain intro.
    private static bool SkipIntroStep(object __instance, System.Reflection.MethodBase __originalMethod, ref IEnumerator __result)
    {
        if (!RunQuoteRules.SkipsIntro(RunQuoteRules.QuotesOff, RunFight)) return true;
        IntroSkipped(__instance, __originalMethod);
        __result = Enumerable.Empty<object>().GetEnumerator();
        return false;
    }

    // The step that hides the cards its skipped after-intro step would show again: skipped with it, no alternate mulligan.
    private static bool SkipIntroHide(object __instance, System.Reflection.MethodBase __originalMethod, ref bool __result)
    {
        if (!RunQuoteRules.SkipsIntro(RunQuoteRules.QuotesOff, RunFight)) return true;
        IntroSkipped(__instance, __originalMethod);
        __result = false;
        return false;
    }

    private static void IntroSkipped(object entity, System.Reflection.MethodBase method)
    {
        try
        {
            log?.LogInfo("RUN_INTRO_SKIPPED match=" + ClientBridge.TestControlMatchId + " mission=" + (GameMgr.Get()?.GetMissionId() ?? 0)
                + " " + (entity?.GetType().Name ?? method?.DeclaringType?.Name ?? "?") + "." + (method?.Name ?? "?"));
        }
        catch (Exception) { }
    }

    private static void Patch(Harmony harmony, System.Reflection.MethodInfo method, string hook, bool postfix = false)
    {
        try
        {
            if (method == null) throw new MissingMethodException(hook);
            var patch = new HarmonyMethod(typeof(NativeRunQuotes), hook);
            if (postfix) harmony.Patch(method, postfix: patch); else harmony.Patch(method, prefix: patch);
        }
        catch (Exception error) { log?.LogWarning("RUN_QUOTES unavailable for " + hook + ": " + error.Message); }
    }

    // Once per run fight, at the mulligan: the fight's lines are off. GameEntity.NotifyOfMulliganInitialized is virtual, and a
    // mission's override that skips the base would skip this postfix too, so the first line cut in a fight logs it as well.
    // cut-in-fight: this fight's lines cut so far (before the mulligan: its intro); run-screen: the run screen's since the last
    // fight. (8.17's silenced-before also counted the previous fight's closing lines.)
    private static void MatchStarted()
    {
        try
        {
            string match = ClientBridge.TestControlMatchId;
            if (!RunFight || !logged.First(match)) return;
            if (countedMatch != match) { countedMatch = match; fightLines = 0; }
            log?.LogInfo("RUN_QUOTES_OFF match=" + match + " mission=" + (GameMgr.Get()?.GetMissionId() ?? 0)
                + " cut-in-fight=" + fightLines + " run-screen=" + screenLines);
            screenLines = 0;
        }
        catch (Exception) { }
    }

    private static void Cut()
    {
        try
        {
            if (!RunFight) { screenLines++; return; }
            string match = ClientBridge.TestControlMatchId;
            if (countedMatch != match) { countedMatch = match; fightLines = 0; }
            fightLines++;
        }
        catch (Exception) { }
        MatchStarted();
    }

    private static bool SilentCoroutine(ref IEnumerator __result)
    {
        if (!Silenced) return true;
        Cut();
        __result = Enumerable.Empty<object>().GetEnumerator();
        return false;
    }

    private static bool NoCharacterQuote(Action<int> finishCallback, ref Notification __result)
    {
        if (Ours || !Silenced) return true;
        Cut();
        __result = null;
        try { finishCallback?.Invoke(0); } catch (Exception error) { log?.LogWarning("RUN_QUOTES quote callback: " + error.Message); }
        return false;
    }

    private static bool NoBigQuote(Action<int> finishCallback, ref Notification __result) => NoCharacterQuote(finishCallback, ref __result);

    private static bool NoBossEmote(Card __instance, ref CardSoundSpell __result)
    {
        bool opposing;
        try { opposing = __instance?.GetEntity()?.IsControlledByOpposingSidePlayer() == true; } catch (Exception) { opposing = false; }
        if (!RunQuoteRules.SilencesEmote(RunQuoteRules.QuotesOff, RunFight, opposing)) return true;
        Cut();
        __result = null;
        return false;
    }

    private static bool NoLostTaunt(ref bool __result)
    {
        if (!Silenced) return true;
        Cut();
        __result = false;
        return false;
    }
}
