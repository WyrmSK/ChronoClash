#if ENGINE_SOURCE
using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using UnityEngine;

// remix 9.22 (the user: the reinforcements appear "así de la nada"), and 9.24 (the user: "entran así de arriba, horrible; ya existe una
// animación que entran de costado los minions, esa quiero"). Only how the client shows the body coming in changes, not what the engine
// sends: the body still enters the board from nowhere, but instead of the client's summon flash (Card.ActivateMinionSpawnEffects →
// FRIENDLY/OPPONENT_SPAWN_MINION_OR_LOCATION) it wears the client's Noble Sacrifice entrance, which On the Hunt's Mastiff
// and others have: it flies in tilted from off the right edge of the screen, skids into its place in a cloud of dust and settles, in a second.
//  - The client does all of it: the spell is set as the card's spawn override (Card.OverrideCustomSpawnSpell), as the client's own
//    OverrideCustomSpawnSpell and Rafaam's staff do, and its ActivateMinionSpawnEffects plays it, shows the body and cleans up.
//  - It moves the body from its own place, so both sides come from the right, the player's and the boss's.
//  - A body whose card has a spawn entrance of its own and Baz'hial coming back (Risen, Reborn) keep it. None of today's has one: those of
//    Illidan, Hagatha, Lana'thel and Arch-Villain Rafaam are summon entrances, which the client plays only from the hand.
//  - Should the spell never finish, the spawn is finished after Watch seconds, so the game never waits on it; on any error, the flash.
//  - [Remix] ReinforcementDrop = false: the flash, as before. (The key keeps its name, so that a choice already made holds.)
internal static class NativeReinforcementDrop
{
    private const string Entrance = "NobleSacrifice_CustomSpawn.prefab:8afc09855672550429b7dabddc4736d1";
    private const float Watch = 2.5f;
    private static ManualLogSource log;
    private static ConfigEntry<bool> on;
    private static MethodInfo manager, load, wear, finish, best;
    private static FieldInfo ready;
    private static bool failed;

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        on = config.Bind("Remix", "ReinforcementDrop", true,
            "A reinforcement comes onto the board from the right side of the screen, with the client's Noble Sacrifice entrance. Off: it appears with the summon flash.");
        try
        {
            // A Spell is of an assembly the plugin is not built against (Blizzard.T5.Game): by reflection.
            manager = Need(AccessTools.Method(typeof(SpellManager), "Get"), "SpellManager.Get");
            load = Need(AccessTools.Method(typeof(SpellManager), "GetSpell", new[] { typeof(string) }), "SpellManager.GetSpell(string)");
            wear = Need(AccessTools.Method(typeof(Card), "OverrideCustomSpawnSpell"), "Card.OverrideCustomSpawnSpell");
            finish = Need(AccessTools.Method(typeof(Card), "OnSpellFinished_CustomSpawnMinion"), "Card.OnSpellFinished_CustomSpawnMinion");
            best = Need(typeof(Card).GetMethod("GetBestSpawnSpell", new[] { typeof(bool).MakeByRefType() }), "Card.GetBestSpawnSpell(out bool)");
            ready = AccessTools.Field(typeof(Card), "m_actorReady") ?? throw new MissingFieldException("Card", "m_actorReady");
            harmony.Patch(Need(AccessTools.Method(typeof(Card), nameof(Card.ActivateMinionSpawnEffects)), "Card.ActivateMinionSpawnEffects"),
                prefix: new HarmonyMethod(typeof(NativeReinforcementDrop), nameof(Spawn)));
        }
        catch (Exception error) { failed = true; log?.LogWarning("REINFORCEMENTS side entrance off, the summon flash: " + error.Message); }
    }

    private static MethodInfo Need(MethodInfo method, string name) => method ?? throw new MissingMethodException(name);

    // A reinforcement's body (George's twin Karl too); not Baz'hial coming back.
    internal static bool Enters(string cardId) => cardId != null && (cardId == RemixReinforcements.Karl
        || Enumerable.Range(0, RemixReinforcements.Kinds).Any(k => RemixReinforcements.Body((ReinforcementKind)k) == cardId));

    // Puts the entrance on the card just before the client picks its spawn spell; without one, the client's own pick is the flash.
    private static void Spawn(Card __instance)
    {
        if (failed || on == null || !on.Value) return;
        Component spell = null;
        try
        {
            string id = __instance.GetEntity()?.GetCardId();
            if (!Enters(id) || __instance.GetActor() == null) return;
            var asked = new object[] { false };
            best.Invoke(__instance, asked);
            if (!(asked[0] is bool standard) || !standard) return; // its own entrance, or Reborn
            object spells = manager.Invoke(null, null);
            spell = spells == null ? null : load.Invoke(spells, new object[] { Entrance }) as Component;
            if (spell == null) { log?.LogWarning("REINFORCEMENTS no side entrance in this client, the summon flash"); return; }
            __instance.StartCoroutine(Finish(__instance));
            wear.Invoke(__instance, new object[] { spell });
            log?.LogInfo("REINFORCEMENTS " + id + " comes in from the right (NobleSacrifice_CustomSpawn)");
        }
        catch (Exception error)
        {
            if (spell != null) UnityEngine.Object.Destroy(spell.gameObject);
            log?.LogWarning("REINFORCEMENTS side entrance not shown, the summon flash: " + (error.InnerException ?? error).Message);
        }
    }

    // Should the spell not have finished the spawn by then, finishes it as the client would, with the body in its place; the client's own
    // finish also removes the spell, so it cannot finish twice.
    private static IEnumerator Finish(Card card)
    {
        yield return new WaitForSeconds(Watch);
        if (card == null || ready.GetValue(card) is bool done && done) yield break;
        try
        {
            Actor actor = card.GetActor();
            if (actor == null) yield break;
            actor.transform.localPosition = Vector3.zero;
            actor.transform.localRotation = Quaternion.identity;
            finish.Invoke(card, new object[] { null, null });
            log?.LogWarning("REINFORCEMENTS the side entrance did not finish: finished it");
        }
        catch (Exception error) { log?.LogWarning("REINFORCEMENTS side entrance not finished: " + (error.InnerException ?? error).Message); }
    }
}
#endif
