using System;
using BepInEx.Configuration;
using BepInEx.Logging;

// remix 8.32: whether the run makes golden cards (the user: "Las cartas doradas las vamos a sacar; eso quiere decir que no puede
// haber duplicados de LEGENDARIOS en las ofertas"). Off by default: no triple merge, golden shop card, smithy gilding or golden
// gamble, and a legendary is unique in the run deck: no offer, store, event,
// place or duplicate brings a second copy (RunEngine.GoldenCardsOff, MayAddCopy). [Remix] GoldenCards = true gives them back
// exactly as before. Read once at start: a change needs a restart of the game.
internal static class NativeRunGoldenMode
{
    internal static bool On { get; private set; }

    internal static void Bind(ConfigFile config, ManualLogSource logger)
    {
        try
        {
            On = config.Bind("Remix", "GoldenCards", false,
                "Remix 8.32: Dungeon Run cards can become golden (triple merge, golden shop cards, the smithy's Gild, the gamble) and a legendary can be offered or copied again. Off by default: no card becomes golden, and a legendary the run deck holds is never offered, crafted or duplicated again. Golden copies a run already holds stay golden until it ends; the bosses' golden cards stay.").Value;
        }
        catch (Exception error) { logger.LogWarning("RUN_GOLDEN config unavailable, golden cards stay off: " + error.Message); On = false; }
        logger.LogInfo("RUN_GOLDEN run golden cards: " + (On ? "on (GoldenCards = true)" : "off (GoldenCards = false)"));
    }
}
