using System;
using BepInEx.Configuration;
using BepInEx.Logging;

// remix 8.32: whether the run lets the player choose a hero power (the user: "los poderes de héroe le sacan la gracia a las
// cartas de héroe; vamos a sacar la elección de poder de héroe y dejar el poder de héroe estándar nomás"). Off by default: no
// pick of 3 at the start, no camp upgrade, and every fight plays the class's own hero power (RunEngine.HeroPowerChoiceOff),
// so a hero card replaces it as in Hearthstone. The bosses keep their powers and the relics stay as they are.
// [Remix] HeroPowerChoice = true gives the choice and the camp's upgrade back exactly as before. Read once at start: a change
// needs a restart of the game.
internal static class NativeRunHeroPowerMode
{
    internal static bool On { get; private set; }

    internal static void Bind(ConfigFile config, ManualLogSource logger)
    {
        try
        {
            On = config.Bind("Remix", "HeroPowerChoice", false,
                "Remix 8.32: a Dungeon Run starts with a choice of hero power and the camp upgrades the basic one. Off by default: the run plays the class's own hero power throughout (a hero card replaces it as usual), a saved run's chosen power included; the camp offers its card removal only. Bosses keep their hero powers.").Value;
        }
        catch (Exception error) { logger.LogWarning("RUN_HERO_POWER config unavailable, the choice stays off: " + error.Message); On = false; }
        logger.LogInfo("RUN_HERO_POWER hero power choice: " + (On ? "on (HeroPowerChoice = true)" : "off (HeroPowerChoice = false), the class's own power"));
    }
}
