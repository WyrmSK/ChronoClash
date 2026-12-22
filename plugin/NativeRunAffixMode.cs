using System;
using BepInEx.Configuration;
using BepInEx.Logging;

// remix 8.31: whether the run gives affixes (the user: "por ahora vamos a empezar sacando los afijos y de ahí vemos"). Off by
// default: no card offer, shop, place, smithy gilding or boss rolls an affix (RunEngine.AffixesOff), the smithy's Innate and
// Lighten marks stay (golden Innate+ too). [Remix] Affixes = true gives
// them back exactly as before. Read once at start: a change needs a restart of the game.
internal static class NativeRunAffixMode
{
    internal static bool On { get; private set; }

    internal static void Bind(ConfigFile config, ManualLogSource logger)
    {
        try
        {
            On = config.Bind("Remix", "Affixes", false,
                "Remix 8.31: Dungeon Run cards, shop items and bosses roll affixes. Off by default: no affix is rolled or given (the smithy's Innate and Lighten stay, and golden cards still play twice). A run's affixes from before stay on its cards.").Value;
        }
        catch (Exception error) { logger.LogWarning("RUN_AFFIXES config unavailable, affixes stay off: " + error.Message); On = false; }
        logger.LogInfo("RUN_AFFIXES run affixes: " + (On ? "on (Affixes = true)" : "off (Affixes = false)"));
    }
}
