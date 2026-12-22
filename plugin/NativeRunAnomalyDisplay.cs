using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix.8.3: the run's anomaly where the player sees it (remix/README.md, "Anomalías"). Not live-tested.
//
// - Run screen: the client draws the anomaly as the first tile of the deck tray from two fields of its own, the display's
//   m_anomalyModeCardDbId and AdventureConfig.AnomalyModeActivated, which it reads from the save subkeys 377 and 243 only
//   when the screen loads. Before each deck list is built (the screen's own build and the plugin's rebuilds), both follow
//   the run: an anomaly chosen on the screen shows at once, "none" shows no tile. The client adds the tile itself, so the
//   plugin never adds the card to the list (it would show twice). A postfix logs what the client held and whether the tile
//   is in the deck.
// - Fight start (config Remix.AnomalyFightBanner, on by default): NativeMatch puts the human's copy of the anomaly (a
//   set-aside loadout card the client knows with its card id) in the game entity's ANOMALY1 (3182). The client's mulligan
//   then shows its "Anomaly" banner with the card before the deal, and the board's medallion opens it on hover. The
//   client's banner code waits on its PlayMaker state with no time limit and stops the deal on any exception, so it is
//   guarded here: its parts and the entity are checked first, the wait has a time limit, and an exception is logged and
//   swallowed, so the mulligan always goes on (at worst without the banner).
internal static class NativeRunAnomalyDisplay
{
    private const float IntroTimeout = 8f;

    private static ManualLogSource log;
    // The banner could not be set up this fight: its intro is skipped, the deal goes on.
    private static bool skipIntro;

    private static readonly System.Reflection.FieldInfo AnomalyCard = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_anomalyModeCardDbId");
    private static readonly System.Reflection.FieldInfo DeckField = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_dungeonCrawlDeck");
    private static readonly System.Reflection.FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    // A PlayMakerFSM: the plugin does not reference PlayMaker, so it is read and driven by reflection.
    private static readonly System.Reflection.FieldInfo BannerFsm = AccessTools.Field(typeof(Banner), "m_fsmHearthstoneAnomaly");
    // UberTexts, set through their Text property (the plugin does not compile against UberText).
    private static readonly System.Reflection.FieldInfo Headline = AccessTools.Field(typeof(Banner), "m_headline");
    private static readonly System.Reflection.FieldInfo Caption = AccessTools.Field(typeof(Banner), "m_caption");
    private static readonly System.Reflection.MethodInfo ChooseBannerPrefab = AccessTools.Method(typeof(MulliganManager), "GetChooseBannerPrefab");
    // The game whose anomaly gate was logged (once per game).
    private static int gateLogged;

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        try
        {
            // Read when each fight's game is sent (NativeMatch.WithRunAnomaly), through RunRemixScreen.AnomalyFightBanner.
            ConfigEntry<bool> fightBanner = config.Bind("Remix", "AnomalyFightBanner", true,
                "Show the run's anomaly at the start of each run fight with the client's own mulligan banner and board medallion (GameEntity ANOMALY1). Turn off if a run fight's mulligan does not start.");
            RunRemixScreen.AnomalyFightBanner = fightBanner.Value;
            fightBanner.SettingChanged += (_, __) => RunRemixScreen.AnomalyFightBanner = fightBanner.Value;
            log.LogInfo("RUN_ANOMALY fight banner " + (fightBanner.Value ? "on" : "off") + " (config Remix.AnomalyFightBanner)");
        }
        catch (Exception error) { log.LogWarning("RUN_ANOMALY config unavailable, the fight banner stays on: " + error.Message); }
        Patch(harmony, "run screen tile", () =>
        {
            if (AnomalyCard == null || ServerKey == null) throw new MissingFieldException("AdventureDungeonCrawlDisplay", AnomalyCard == null ? "m_anomalyModeCardDbId" : "m_gameSaveDataServerKey");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlDisplay), "SetUpDeckList"),
                prefix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BeforeDeckList)),
                postfix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(AfterDeckList)));
        });
        Patch(harmony, "fight banner guards", () =>
        {
            if (BannerFsm == null) throw new MissingFieldException("Banner", "m_fsmHearthstoneAnomaly");
            if (ChooseBannerPrefab == null) throw new MissingMethodException("MulliganManager", "GetChooseBannerPrefab");
            harmony.Patch(Method(typeof(MulliganManager), "IsHearthstoneAnomaliesActive"),
                prefix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BeforeAnomaliesActive)));
            harmony.Patch(Method(typeof(Banner), "SetHearthstoneAnomaliesBannerText"),
                prefix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BeforeBannerText)),
                postfix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(AfterBannerText)),
                finalizer: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BannerTextFailed)));
            harmony.Patch(Method(typeof(Banner), "ShowHearthstoneAnomalyIntro"),
                prefix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BeforeIntro)));
            harmony.Patch(AccessTools.Method(typeof(AnomalyMedallion), "InitializeAnomalyUI", new[] { typeof(List<int>), typeof(bool) })
                    ?? throw new MissingMethodException("AnomalyMedallion", "InitializeAnomalyUI"),
                prefix: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(BeforeMedallion)),
                finalizer: new HarmonyMethod(typeof(NativeRunAnomalyDisplay), nameof(MedallionFailed)));
        });
    }

    private static System.Reflection.MethodInfo Method(Type type, string name) =>
        AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

    private static void Patch(Harmony harmony, string what, Action patch)
    {
        try { patch(); log.LogInfo("RUN_ANOMALY " + what + " hooks installed"); }
        catch (Exception error) { log.LogWarning("RUN_ANOMALY " + what + " unavailable: " + error.Message); }
    }

    // ---- Run screen: the deck tray's anomaly tile.

    private static bool RunScreen() =>
        AdventureDungeonCrawlDisplay.Get() != null && NativeRunModes.OwnsKey((GameSaveKeyId)ServerKey.GetValue(null));

    // The client's two fields follow the run before the list is built. No active run (the new-run screen): no tile.
    private static void BeforeDeckList(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            if (__instance == null || !RunScreen()) return;
            AdventureConfig config = AdventureConfig.Get();
            if (config == null) return;
            bool active = NativeRunModes.ActiveRunAnomaly(out string anomaly, out int dbf);
            long want = active && dbf > 0 ? dbf : 0;
            long had = (long)AnomalyCard.GetValue(__instance);
            bool hadMode = config.AnomalyModeActivated;
            if (had == want && hadMode == (want != 0)) return;
            AnomalyCard.SetValue(__instance, want);
            config.AnomalyModeActivated = want != 0;
            log?.LogInfo("RUN_ANOMALY run screen: the client held card=" + had + " mode=" + hadMode + "; set card=" + want + " mode=" + (want != 0)
                + " (" + (active ? anomaly ?? "none" : "no active run") + ")");
        }
        catch (Exception error) { log?.LogWarning("RUN_ANOMALY run screen fields not set: " + error.Message); }
    }

    private static void AfterDeckList(AdventureDungeonCrawlDisplay __instance)
    {
        try
        {
            if (__instance == null || !RunScreen()) return;
            long card = (long)AnomalyCard.GetValue(__instance);
            bool mode = AdventureConfig.Get()?.AnomalyModeActivated ?? false;
            if (card == 0 && !mode) return;
            string id = card == 0 ? null : GameUtils.TranslateDbIdToCardId((int)card);
            bool listed = id != null && DeckField?.GetValue(__instance) is CollectionDeck deck && deck.FindFirstSlotByCardId(id) != null;
            log?.LogInfo("RUN_ANOMALY run screen: deck list built with card=" + card + " (" + (id ?? "?") + ") mode=" + mode + " tile=" + (listed ? "yes" : "no"));
        }
        catch (Exception error) { log?.LogWarning("RUN_ANOMALY run screen check failed: " + error.Message); }
    }

    // ---- Fight start: the client's anomaly banner and medallion, guarded.

    // Every id names an entity the client knows with a card it has.
    private static bool Known(List<int> ids, out string why)
    {
        why = null;
        GameState state = GameState.Get();
        if (ids == null || ids.Count == 0 || ids.Count > 2) { why = "ids " + (ids?.Count ?? 0); return false; }
        foreach (int id in ids)
        {
            string card = state?.GetEntity(id)?.GetCardId();
            if (string.IsNullOrEmpty(card) || GameUtils.TranslateCardIdToDbId(card) <= 0) { why = "entity " + id + " has no known card"; return false; }
        }
        return true;
    }

    // The gate before anything: with ANOMALY1 set, the mulligan takes its anomaly path only when the banner it will create has
    // every anomaly part and the entity is known; otherwise the client sees no anomaly at all and deals as usual.
    private static bool BeforeAnomaliesActive(MulliganManager __instance, ref bool __result)
    {
        try
        {
            GameEntity game = GameState.Get()?.GetGameEntity();
            int id = game == null ? 0 : game.GetTag((GAME_TAG)RunRemixScreen.Anomaly1Tag);
            if (id == 0) return true;
            string why = null;
            Banner banner = (ChooseBannerPrefab.Invoke(__instance, null) as GameObject)?.GetComponent<Banner>();
            if (banner == null) why = "the mulligan banner has no Banner";
            else if (Headline?.GetValue(banner) == null || Caption?.GetValue(banner) == null || banner.m_bannerHearthstoneAnomaly == null
                || banner.m_medallionHearthstoneAnomaly == null || BannerFsm?.GetValue(banner) == null)
                why = "the mulligan banner has no anomaly parts";
            else Known(new List<int> { id }, out why);
            int key = game.GetHashCode();
            if (gateLogged != key)
            {
                gateLogged = key;
                if (why == null) log?.LogInfo("RUN_ANOMALY fight banner gate: open (ANOMALY1=" + id + ")");
                else log?.LogWarning("RUN_ANOMALY fight banner gate: closed, " + why + " (ANOMALY1=" + id + ")");
            }
            if (why == null) return true;
            __result = false;
            return false;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUN_ANOMALY fight banner gate failed, no banner: " + error.Message);
            __result = false;
            return false;
        }
    }

    private static bool BeforeBannerText(Banner __instance, List<int> __2)
    {
        skipIntro = false;
        string why = null;
        if (__instance == null || Headline?.GetValue(__instance) == null || Caption?.GetValue(__instance) == null || __instance.m_bannerHearthstoneAnomaly == null
            || __instance.m_medallionHearthstoneAnomaly == null || BannerFsm?.GetValue(__instance) == null)
            why = "the mulligan banner has no anomaly parts";
        else Known(__2, out why);
        if (why == null) { log?.LogInfo("RUN_ANOMALY fight banner: showing " + string.Join(",", __2)); return true; }
        skipIntro = true;
        log?.LogWarning("RUN_ANOMALY fight banner skipped: " + why);
        return false;
    }

    private static void AfterBannerText(Banner __instance)
    {
        if (skipIntro || RunRemixScreen.AnomalySentCard == null || __instance == null) return;
        try
        {
            string locale = LocalNativeText.ClientLocale();
            void Set(System.Reflection.FieldInfo field, string text)
            {
                object uber = field?.GetValue(__instance);
                uber?.GetType().GetProperty("Text")?.SetValue(uber, text, null);
            }
            Set(Headline, RunRemixScreen.AnomalyBannerHeadline(locale));
            Set(Caption, RunRemixScreen.AnomalyBannerCaption(locale));
        }
        catch (Exception error) { log?.LogWarning("RUN_ANOMALY fight banner texts not set: " + error.Message); }
    }

    private static Exception BannerTextFailed(Exception __exception)
    {
        if (__exception == null) return null;
        skipIntro = true;
        log?.LogWarning("RUN_ANOMALY fight banner failed, the deal goes on without it: " + __exception);
        return null;
    }

    private static bool BeforeIntro(Banner __instance, List<int> __0, ref IEnumerator __result)
    {
        __result = GuardedIntro(__instance, __0);
        return false;
    }

    // The banner's intro with a time limit: the medallion's cards load, the banner's state machine plays "Show 1" (or 2) and
    // reaches "End". Skipped when the banner was not set up; ends after IntroTimeout whatever the state.
    private static IEnumerator GuardedIntro(Banner banner, List<int> ids)
    {
        AnomalyMedallion medallion = banner == null ? null : banner.m_medallionHearthstoneAnomaly;
        object fsm = banner == null ? null : BannerFsm?.GetValue(banner);
        if (skipIntro || medallion == null || fsm == null || ids == null || ids.Count < 1 || ids.Count > 2)
        {
            log?.LogInfo("RUN_ANOMALY fight banner intro skipped");
            yield break;
        }
        float start = Time.realtimeSinceStartup;
        bool TimedOut() => Time.realtimeSinceStartup - start > IntroTimeout;
        Try(() => medallion.SetAnimating(true));
        while (medallion != null && Try(medallion.IsLoading) && !TimedOut()) yield return null;
        var send = fsm.GetType().GetMethod("SendEvent", new[] { typeof(string) });
        var state = fsm.GetType().GetProperty("ActiveStateName");
        bool sent = send != null && state != null && Try(() => { send.Invoke(fsm, new object[] { ids.Count == 1 ? "Show 1" : "Show 2" }); return true; });
        while (sent && !TimedOut() && Try(() => (fsm as UnityEngine.Object) != null && state.GetValue(fsm, null) as string != "End")) yield return null;
        if (medallion != null) Try(() => medallion.SetAnimating(false));
        log?.LogInfo("RUN_ANOMALY fight banner intro " + (!sent ? "not played (no state machine)" : TimedOut() ? "cut after " + IntroTimeout + "s" : "done")
            + " in " + (Time.realtimeSinceStartup - start).ToString("0.0") + "s");
    }

    private static bool BeforeMedallion(List<int> __0)
    {
        if (__0 == null || __0.Count == 0) return true;
        if (Known(__0, out string why)) return true;
        log?.LogWarning("RUN_ANOMALY medallion skipped: " + why);
        return false;
    }

    private static Exception MedallionFailed(Exception __exception)
    {
        if (__exception != null) log?.LogWarning("RUN_ANOMALY medallion failed, the match goes on without it: " + __exception.Message);
        return null;
    }

    private static void Try(Action action)
    {
        try { action(); } catch (Exception error) { log?.LogWarning("RUN_ANOMALY fight banner step failed: " + error.Message); }
    }

    private static bool Try(Func<bool> read)
    {
        try { return read(); } catch (Exception error) { log?.LogWarning("RUN_ANOMALY fight banner step failed: " + error.Message); return false; }
    }
}
