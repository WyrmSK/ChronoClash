using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BepInEx.Logging;
using SabberStoneCore.Presentation;

// The running client's answer for PlayEffectSlots (remix 8.17): whether a card's CardDef has a spell in its play effect slot 0
// and in its first additional play effect slot. Read once per card on the main thread and cached; off the main thread, or when
// the CardDef cannot be read, it answers null and the history keeps the engine's slot.
internal static class NativePlayEffectSlots
{
    private static readonly Dictionary<string, (bool Primary, bool Additional)?> cache = new Dictionary<string, (bool, bool)?>();
    private static readonly Dictionary<string, string[][]> effects = new Dictionary<string, string[][]>();
    private static int mainThread;
    private static ManualLogSource log;

    internal static void Install(ManualLogSource logger)
    {
        log = logger;
        mainThread = Thread.CurrentThread.ManagedThreadId;
        PlayEffectSlots.ClientSlots = Slots;
        AuthoredSubSpells.Client = Effects;
    }

    // remix 9.2: the same answer for AuthoredSubSpells: every effect prefab the card's CardDef names, by its slots.
    private static string[][] Effects(string cardId)
    {
        if (Thread.CurrentThread.ManagedThreadId != mainThread) return null;
        if (effects.TryGetValue(cardId, out var known)) return known;
        string[][] read = null;
        try
        {
            var loader = DefLoader.Get();
            if (loader != null && loader.GetAllEntityDefs()?.ContainsKey(cardId) == true)
                using (var def = loader.GetCardDef(cardId))
                {
                    var card = def?.CardDef;
                    string[] Paths(List<CardEffectDef> list) => list == null ? Array.Empty<string>() : list.Select(effect => effect?.m_SpellPath ?? "").ToArray();
                    if (card != null)
                        read = new[] { new[] { card.m_PlayEffectDef?.m_SpellPath ?? "" }, Paths(card.m_AdditionalPlayEffectDefs), Paths(card.m_SubOptionEffectDefs),
                            Paths(card.m_TriggerEffectDefs), Paths(card.m_SubSpellEffectDefs) };
                }
        }
        catch (Exception error) { log?.LogWarning("CARD_EFFECTS " + cardId + " unreadable: " + error.Message); }
        effects[cardId] = read;
        return read;
    }

    private static (bool Primary, bool Additional)? Slots(string cardId)
    {
        if (Thread.CurrentThread.ManagedThreadId != mainThread) return null;
        if (cache.TryGetValue(cardId, out var known)) return known;
        (bool Primary, bool Additional)? slots = null;
        try
        {
            var loader = DefLoader.Get();
            if (loader != null && loader.GetAllEntityDefs()?.ContainsKey(cardId) == true)
                using (var def = loader.GetCardDef(cardId))
                {
                    var card = def?.CardDef;
                    if (card != null)
                        slots = (!string.IsNullOrEmpty(card.m_PlayEffectDef?.m_SpellPath),
                            card.m_AdditionalPlayEffectDefs != null && card.m_AdditionalPlayEffectDefs.Count > 0
                                && !string.IsNullOrEmpty(card.m_AdditionalPlayEffectDefs[0]?.m_SpellPath));
                }
        }
        catch (Exception error) { log?.LogWarning("PLAY_EFFECT_SLOT " + cardId + " unreadable: " + error.Message); }
        cache[cardId] = slots;
        if (slots.HasValue && PlayEffectSlots.PowerEffectIndex(0, -1, slots.Value.Primary, slots.Value.Additional) == 1)
            log?.LogInfo("PLAY_EFFECT_SLOT " + cardId + " plays its POWER effect from additional slot 1");
        return slots;
    }
}
