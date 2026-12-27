using System;
using System.Collections.Generic;
using BepInEx.Logging;
using HarmonyLib;

// remix 9.8: a run's hero power that shows another card's name and art, its effect, text and cost its own. The Death Knight's training
// power is the Dalaran Heist's Chomp (Heroic), a sewer crocodile's bite: it goes as Vampiric Bite, the Blood-Queen's (the user: "no es
// muy de death knight"). Only this id: the crocodile boss has the normal one (DALA_BOSS_01p).
// remix 9.12: the Demon Hunter's is Dancin' Deryl's Boogie Woogie (Heroic), a murloc in a top hat: Illidari Rebirth, a name of the
// remix's own (Faces, put on the cards as a relic's face is), with the art of the Dalaran Heist's Immolation Aura, a demon hunter.
//
// - Name: the client's own OVERRIDECARDNAME tag on the card's definition (EntityDef.GetName then reads the other card's, in the
//   client's language), written after each load of the definitions.
// - Art: AliasedAssetResolver.GetCardDefAssetRefFromCardId, the one place every screen asks which prefab a card id has.
internal static class NativePowerDress
{
    private const string Power = "DALA_BOSS_01px", Dress = "ICCA05_002p";
    private const string Rebirth = "DALA_BOSS_53px", RebirthMark = "DALA_BOSS_53e", RebirthArt = "DALA_BOSS_40p";
    private static ManualLogSource log;

    // The run's power as the player's cards show it, and the mark it leaves on a minion: the boss leaves the same mark, so it is only
    // renamed for a player who has the power.
    internal static IEnumerable<CardDefOverride> Faces(RunState run)
    {
        var name = new Dictionary<string, string> {
            { "enUS", "Illidari Rebirth" }, { "esES", "Renacer Illidari" }, { "esMX", "Renacer Illidari" },
            { "zhCN", PluginText.Get("zhCN", "card." + Rebirth + ".name", "Illidari Rebirth") } };
        yield return RunAffixDisplay.RelicFace(Rebirth, name, new Dictionary<string, string> {
            { "enUS", "<b>Hero Power</b>\nGive a friendly minion \"<b>Deathrattle:</b> Resummon this minion with 1 Health.\"" },
            { "esES", "<b>Poder de héroe</b>\nOtorga a un esbirro amistoso: «<b>Último aliento:</b> Vuelve a invocar a este esbirro con 1 p. de salud»." },
            { "esMX", "<b>Poder de héroe</b>\nOtorga a un esbirro aliado: \"<b>Estertor:</b> Vuelve a invocar a este esbirro con 1 de Salud\"." },
            { "zhCN", PluginText.Get("zhCN", "card." + Rebirth + ".text", "<b>Hero Power</b>\nGive a friendly minion \"<b>Deathrattle:</b> Resummon this minion with 1 Health.\"") } }, keepCost: true);
        if (run.Remix.HeroPower == Rebirth)
            yield return RunAffixDisplay.RelicFace(RebirthMark, name, new Dictionary<string, string> {
                { "enUS", "<b>Deathrattle:</b> Resummon this minion with 1 Health." },
                { "esES", "<b>Último aliento:</b> Vuelve a invocar a este esbirro con 1 p. de salud." },
                { "esMX", "<b>Estertor:</b> Vuelve a invocar a este esbirro con 1 de Salud." },
                { "zhCN", PluginText.Get("zhCN", "card." + RebirthMark + ".text", "<b>Deathrattle:</b> Resummon this minion with 1 Health.") } }, keepCost: true);
    }

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            harmony.Patch(AccessTools.Method(typeof(DefLoader), nameof(DefLoader.LoadAllEntityDefs))
                ?? throw new MissingMethodException("DefLoader", "LoadAllEntityDefs"), postfix: new HarmonyMethod(typeof(NativePowerDress), nameof(DefsLoaded)));
            harmony.Patch(AccessTools.Method(typeof(AliasedAssetResolver), "GetCardDefAssetRefFromCardId")
                ?? throw new MissingMethodException("AliasedAssetResolver", "GetCardDefAssetRefFromCardId"), prefix: new HarmonyMethod(typeof(NativePowerDress), nameof(ArtAsked)));
            DefsLoaded();
            log.LogInfo("POWER_DRESS hooks installed");
        }
        catch (Exception error) { log.LogWarning("POWER_DRESS unavailable (" + Power + " keeps its own name and art): " + error.Message); }
    }

    private static void DefsLoaded()
    {
        try
        {
            var defs = DefLoader.Get()?.GetAllEntityDefs();
            if (defs == null || !defs.TryGetValue(Power, out EntityDef power) || !defs.ContainsKey(Dress)) return;
            power.SetTag(GAME_TAG.OVERRIDECARDNAME, GameUtils.TranslateCardIdToDbId(Dress));
        }
        catch (Exception error) { log?.LogWarning("POWER_DRESS name not set: " + error.Message); }
    }

    private static void ArtAsked(ref string __0)
    {
        if (__0 == Power) __0 = Dress;
        else if (__0 == Rebirth) __0 = RebirthArt;
#if ENGINE_SOURCE
        else if (NativeChronos.Look(__0) is string look) __0 = look;
#endif
    }
}
