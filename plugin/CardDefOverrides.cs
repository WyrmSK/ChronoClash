using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;

// Remix spike (remix/spikes/client-card-overrides.md): shows a changed card everywhere the client draws it from its own
// card definition (collection, deck lists, the Dungeon Run loot and treasure screens, the history and the cost colour
// in a match), from a table the plugin controls. CardDefOverrideRules says what an entry changes.
//
// Hooks:
// - DefLoader.LoadAllEntityDefs (postfix): the client builds one EntityDef per card id there and every screen reads or
//   clones that cached object, so the table's tags are written into it after each load. remix 8.19: the meta's cost, attack
//   and health go in first, always (WriteMetaNumbers): the client colours a match card's numbers against its definition.
// - CardTextBuilder.GetRawCardTextInHand(string) (postfix, last): every text builder asks it for a card's raw text, so
//   the added keywords' bold names (or a locale's replacement text) go in there. ClientBridge's prefix on the same
//   method answers in a match; this postfix runs after it either way. In a match the hand card, the big card on hover
//   (hand and board) and the history all reach it: Actor.SetEntity / Actor.GetPowersText / BigCard ->
//   Entity.GetCardTextInHand -> the card's builder (EntityDef.GetCardTextBuilder) -> BuildCardTextInHand(Entity) ->
//   GetCardTextInHandForAssembledMinon -> GetRawCardTextInHand; Entity.GetCardTextInHistory the same way.
// - Entity.GetCardTextInHand(), GetCardTextInHand(bool), GetCardTextInHistory() (prefix and finalizer): note whose text
//   is being built, so the opponent's copy of a card id the table changes keeps its own text (a boss can play a card the
//   player's deck has). The opponent's cards read their own table instead (SetOpponentText: a run boss's affixes, text
//   only: in a match the engine sends their numbers and keywords).
//
// - Actor.GetPowersText also notes the actor: an actor that shows a card's affixes on plates (NativeRunAffixPlates,
//   through Plating; the run screens and, from 8.12, a match's hand and big cards, the boss's included) gets the card's
//   text without the affix names. PlatesFor(actor, card) picks the same table this text does.
// - TooltipPanelManager.SetUpPanels (prefix): the entry's panels (CardDefPanel) beside the card, through the client's
//   own SetupTooltipPanel, before its keyword panels; DeckBigCard.Show (prefix) lets the run's deck list show panels.
// - remix 8.16, the run's deck list beside an offer: the table writes the offered copy into the id's one shared definition,
//   so the deck list gets its own definition for that id (DeckListDef: a clone with the deck's own entry written in, as the
//   client's own CollectionDeckSlot.CreateEntityDefOverride does for a Dungeon Crawl buff). DeckTrayDeckTileVisual.SetUpActor
//   (prefix) puts it on the row's slot (its cost), and the big card on hover reads the row's; DeckBigCard.Show (prefix) swaps
//   it in for a row drawn before the offer. Text, name, plates and panels of that definition read its entry (deckDefs).
//
// The table is global and lives until Clear(): whoever owns it must clear it when the run is left, or the collection
// and ladder show the changed card too. Off unless set: Set() from code, or the Remix/CardDefOverrideDemo flag, which
// sets the one example card at startup.
internal static class CardDefOverrides
{
    private static ManualLogSource log;
    // The entities whose text is being built, innermost last (GetCardTextInHand(true) calls GetCardTextInHand()).
    private static readonly List<Entity> building = new List<Entity>();
    // The actors whose text is being built (Actor.GetPowersText), innermost last.
    private static readonly List<Actor> actors = new List<Actor>();
    // (actor, card id) -> whether that actor shows the card's affixes on plates (NativeRunAffixPlates); its text then
    // leaves the affix names out. Null: no plates anywhere.
    internal static Func<Actor, string, bool> Plating;
    // remix 8.15: the player's own entity's affixes in a live match (NativeRunAffixDisplay.EntityEntry: each copy holds its own),
    // read before the table by card id; null or a null answer: the table by card id.
    internal static Func<int, CardDefOverride> EntityEntry;
    // remix 8.16: a boss entity's own affixes when they differ from the boss's table by card id (its golden copy, in "+";
    // NativeRunAffixDisplay.OpponentEntry); null or a null answer: the boss's table.
    internal static Func<int, CardDefOverride> OpponentEntityEntry;

    // The entry a boss entity shows for the card: its own (OpponentEntityEntry), else the boss's table by card id.
    private static bool OpponentEntry(Entity entity, string cardId, out CardDefOverride entry)
    {
        entry = entity != null && OpponentEntityEntry?.Invoke(entity.GetEntityId()) is CardDefOverride own && own.CardId == cardId ? own : null;
        return entry != null || !string.IsNullOrEmpty(cardId) && opponent.TryGetValue(cardId, out entry);
    }
    private static Dictionary<string, CardDefOverride> table = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
    // The opponent's side of a match: card id -> the lines its copies show (never written into the definitions).
    private static Dictionary<string, CardDefOverride> opponent = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
    // Entries written into the loaded definitions, with the values they replaced, so Clear and Set can put them back.
    private static readonly Dictionary<string, Written> written = new Dictionary<string, Written>(StringComparer.Ordinal);
    // remix 8.16: card id -> what the run's deck list shows for it while the table shows an offered copy (null: plain); its
    // definitions made for this table (null: could not be made), and every such definition -> its entry.
    private static Dictionary<string, CardDefOverride> deckList = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
    private static readonly Dictionary<string, EntityDef> deckDefsById = new Dictionary<string, EntityDef>(StringComparer.Ordinal);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<EntityDef, DeckDef> deckDefs =
        new System.Runtime.CompilerServices.ConditionalWeakTable<EntityDef, DeckDef>();
    // remix 9.13: cards whose name and text are the remix's own on every screen, for both sides, whatever the run (NativeChronos).
    internal static IReadOnlyDictionary<string, CardDefOverride> Standing = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
    internal static bool Installed { get; private set; }

    private sealed class DeckDef
    {
        internal string CardId;
        internal CardDefOverride Entry;
    }

    private sealed class Written
    {
        internal EntityDef Def;
        internal CardDefOverride Entry;
        internal List<KeyValuePair<int, int>> Before = new List<KeyValuePair<int, int>>();
    }

    internal static void Initialize(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        var demo = config.Bind("Remix", "CardDefOverrideDemo", false,
            "Spike: show the CardDefOverrideDemoCards minions as 1-mana cards with Lifesteal, outside and inside matches. The engine still plays the real cards.");
        var demoCards = config.Bind("Remix", "CardDefOverrideDemoCards", "EX1_393",
            "Spike: the minion card ids CardDefOverrideDemo changes, separated by commas (EX1_393 = Amani Berserker).");
        try
        {
            harmony.Patch(AccessTools.Method(typeof(DefLoader), nameof(DefLoader.LoadAllEntityDefs))
                ?? throw new MissingMethodException("DefLoader", "LoadAllEntityDefs"),
                postfix: new HarmonyMethod(typeof(CardDefOverrides), nameof(AfterLoadAll)));
            harmony.Patch(AccessTools.Method(typeof(CardTextBuilder), nameof(CardTextBuilder.GetRawCardTextInHand), new[] { typeof(string) })
                ?? throw new MissingMethodException("CardTextBuilder", "GetRawCardTextInHand"),
                postfix: new HarmonyMethod(typeof(CardDefOverrides), nameof(AfterRawText)) { priority = Priority.Last });
            Installed = true;
            log.LogInfo("CARD_DEF_OVERRIDE hooks installed");
        }
        catch (Exception error) { Installed = false; log.LogWarning("CARD_DEF_OVERRIDE hooks unavailable: " + error.Message); }
        try
        {
            // Names: every name the client builds starts from CardTextBuilder.GetRawCardName(EntityDef); EntityDef.GetName
            // caches it, so a written or reverted name also clears that cache (ForgetName).
            harmony.Patch(AccessTools.Method(typeof(CardTextBuilder), nameof(CardTextBuilder.GetRawCardName), new[] { typeof(EntityDef) })
                ?? throw new MissingMethodException("CardTextBuilder", "GetRawCardName"),
                postfix: new HarmonyMethod(typeof(CardDefOverrides), nameof(AfterRawName)) { priority = Priority.Last });
            log.LogInfo("CARD_DEF_OVERRIDE name hook installed");
        }
        catch (Exception error) { log.LogWarning("CARD_DEF_OVERRIDE name hook unavailable (names stay the client's): " + error.Message); }
        try
        {
            // Panels: every keyword help the client shows beside a card (hand, board, history, Discover, the deck list's
            // big card, the loot crate's cards, the treasure choices) is built by TooltipPanelManager.SetUpPanels from
            // the card's tags; the table's panels go in first through the client's own SetupTooltipPanel(headline, text).
            setupPanel = AccessTools.Method(typeof(TooltipPanelManager), "SetupTooltipPanel", new[] { typeof(string), typeof(string) })
                ?? throw new MissingMethodException("TooltipPanelManager", "SetupTooltipPanel");
            harmony.Patch(AccessTools.Method(typeof(TooltipPanelManager), "SetUpPanels")
                ?? throw new MissingMethodException("TooltipPanelManager", "SetUpPanels"),
                prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforePanels)));
            // The run's deck list (DeckBigCard) shows keyword panels only when its prefab asks for them
            // (m_showTooltipsForAdventure, which the loot crates' deck lists set): asked for while the table has entries.
            harmony.Patch(typeof(DeckBigCard).GetMethods().FirstOrDefault(m => m.Name == nameof(DeckBigCard.Show) && m.GetParameters().Length >= 6
                    && m.GetParameters()[0].ParameterType == typeof(EntityDef))
                ?? throw new MissingMethodException("DeckBigCard", "Show(EntityDef, ...)"),
                prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforeDeckBigCard)));
            log.LogInfo("CARD_DEF_OVERRIDE panel hooks installed");
        }
        catch (Exception error) { setupPanel = null; log.LogWarning("CARD_DEF_OVERRIDE panel hooks unavailable (no panels beside the cards): " + error.Message); }
        try
        {
            tileSlot = AccessTools.Field(typeof(DeckTrayDeckTileVisual), "m_slot") ?? throw new MissingFieldException("DeckTrayDeckTileVisual", "m_slot");
            slotOverride = AccessTools.Field(typeof(CollectionDeckSlot), "m_entityDefOverride") ?? throw new MissingFieldException("CollectionDeckSlot", "m_entityDefOverride");
            harmony.Patch(AccessTools.Method(typeof(DeckTrayDeckTileVisual), "SetUpActor", Type.EmptyTypes)
                ?? throw new MissingMethodException("DeckTrayDeckTileVisual", "SetUpActor"),
                prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforeDeckTile)));
            log.LogInfo("CARD_DEF_OVERRIDE deck list row hook installed");
        }
        catch (Exception error) { tileSlot = null; slotOverride = null; log.LogWarning("CARD_DEF_OVERRIDE deck list row hook unavailable (beside an offer, a row shows the offered copy's numbers; its big card does not): " + error.Message); }
        try
        {
            int owners = 0;
            foreach (var method in typeof(Entity).GetMethods().Where(m => m.DeclaringType == typeof(Entity)
                && (m.Name == nameof(Entity.GetCardTextInHand) || m.Name == nameof(Entity.GetCardTextInHistory))))
            {
                harmony.Patch(method, prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforeEntityText)),
                    finalizer: new HarmonyMethod(typeof(CardDefOverrides), nameof(AfterEntityText)));
                owners++;
            }
            if (owners == 0) throw new MissingMethodException("Entity", "GetCardTextInHand");
            log.LogInfo("CARD_DEF_OVERRIDE match text owner hooks installed (" + owners + ")");
        }
        catch (Exception error) { log.LogWarning("CARD_DEF_OVERRIDE match text owner hooks unavailable (the opponent's copies show the table too): " + error.Message); }
        try
        {
            var powers = typeof(Actor).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .FirstOrDefault(m => m.Name == "GetPowersText" && m.DeclaringType == typeof(Actor) && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsByRef)
                ?? throw new MissingMethodException("Actor", "GetPowersText(out bool)");
            harmony.Patch(powers, prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforePowersText)),
                finalizer: new HarmonyMethod(typeof(CardDefOverrides), nameof(AfterPowersText)));
            log.LogInfo("CARD_DEF_OVERRIDE actor text owner hook installed");
        }
        catch (Exception error) { log.LogWarning("CARD_DEF_OVERRIDE actor text owner hook unavailable (a boss's plain cards may show no affixes): " + error.Message); }
        try
        {
            powersText = AccessTools.Field(typeof(Actor), "m_powersTextMesh") ?? throw new MissingFieldException("Actor", "m_powersTextMesh");
            textColor = powersText.FieldType.GetProperty("TextColor") ?? throw new MissingMemberException(powersText.FieldType.Name, "TextColor");
            if (textColor.PropertyType != typeof(UnityEngine.Color) || !textColor.CanWrite) throw new MissingMemberException(powersText.FieldType.Name, "TextColor (Color, settable)");
            var update = typeof(Actor).GetMethods(System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic)
                .FirstOrDefault(m => m.Name == "UpdateText" && m.DeclaringType == typeof(Actor) && m.GetParameters().Length == 2
                    && m.GetParameters()[0].ParameterType == powersText.FieldType && m.GetParameters()[1].ParameterType == typeof(string))
                ?? throw new MissingMethodException("Actor", "UpdateText(UberText, string)");
            harmony.Patch(update, prefix: new HarmonyMethod(typeof(CardDefOverrides), nameof(BeforeUpdateText)));
            colorHook = true;
            log.LogInfo("CARD_DEF_OVERRIDE affix color hook installed");
        }
        catch (Exception error) { colorHook = false; log.LogWarning("CARD_DEF_OVERRIDE affix color hook unavailable (affix names stay bold, no color): " + error.Message); }
        if (Installed) WriteMetaNumbers();
        if (Installed && demo.Value) Set(CardDefOverrideRules.Examples(demoCards.Value));
    }

    // Replaces the whole table. What the old table wrote is put back first; the new one is written now if the client's
    // definitions are loaded, else when they load. Screens already drawn keep what they drew until they draw again.
    // remix 8.16: deckListEntries, card id -> what the run's deck list shows for an id whose table entry shows an offered
    // copy (null: the deck's copies show nothing); see DeckListDef.
    internal static void Set(IEnumerable<CardDefOverride> entries, IReadOnlyDictionary<string, CardDefOverride> deckListEntries = null)
    {
        Revert();
        table = CardDefOverrideRules.Index(entries);
        deckList = deckListEntries == null ? new Dictionary<string, CardDefOverride>(StringComparer.Ordinal)
            : deckListEntries.Where(p => !string.IsNullOrEmpty(p.Key)).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        deckDefsById.Clear();
        Apply();
    }

    internal static void Clear() => Set(null);

    // Replaces the opponent's table (null or empty clears it). Read only while the text of a card the opposing side controls
    // is built, so it needs no definition writes and nothing to put back.
    internal static void SetOpponentText(IEnumerable<CardDefOverride> entries) => opponent = CardDefOverrideRules.Index(entries);

    internal static bool HasOpponentText => opponent.Count > 0;

    internal static IReadOnlyCollection<string> ActiveIds => written.Keys;

    private static void AfterLoadAll()
    {
        // A reload builds new definition objects: what was written went with the old ones.
        written.Clear();
        deckDefsById.Clear();
        WriteMetaNumbers();
        Apply();
    }

    // remix 8.19 (CardDefOverrideRules.MetaNumberWrites): every definition gets the meta's cost, attack and health where the
    // client's differ, before the table's entries (which then shift the meta's numbers, and put them back on Revert). Never
    // reverted: it is what every match plays. Must never throw into the client.
    private static void WriteMetaNumbers()
    {
        try
        {
            DefLoader loader = DefLoader.Get();
            if (loader == null || !loader.HasLoadedEntityDefs()) return;
            Dictionary<string, EntityDef> defs = loader.GetAllEntityDefs();
            if (defs == null) return;
            var changed = new List<string>();
            foreach (SabberStoneCore.Model.Card card in SabberStoneCore.Model.Cards.All)
            {
                if (card?.Id == null || !defs.TryGetValue(card.Id, out EntityDef def) || def == null) continue;
                int? Meta(int tag)
                {
                    if (tag == CardDefOverrideRules.Cost) return card.Cost;
                    if (tag == CardDefOverrideRules.Attack) return card.ATK;
                    if (card.Tags.TryGetValue((SabberStoneCore.Enums.GameTag)tag, out int value)) return value;
                    // A weapon's Durability (the client keeps it in HEALTH).
                    return card.Tags.TryGetValue(SabberStoneCore.Enums.GameTag.DURABILITY, out int durability) ? durability : card.Health;
                }
                var writes = CardDefOverrideRules.MetaNumberWrites(def.GetTag(CardDefOverrideRules.CardType), Meta, tag => def.GetTag(tag));
                if (writes.Count == 0) continue;
                var change = new List<string>();
                foreach (var write in writes)
                {
                    change.Add(write.Key + ":" + def.GetTag(write.Key) + "->" + write.Value);
                    def.SetTag(write.Key, write.Value);
                }
                changed.Add(card.Id + " " + string.Join(" ", change));
            }
            log?.LogInfo("CARD_DEF_META " + changed.Count + " definition(s) hold the meta's numbers" + (changed.Count == 0 ? "" : ": " + string.Join(", ", changed)));
        }
        catch (Exception error) { log?.LogWarning("CARD_DEF_META the client's numbers stay: " + error.Message); }
    }

    private static void Apply()
    {
        if (table.Count == 0) return;
        Dictionary<string, EntityDef> defs;
        try
        {
            DefLoader loader = DefLoader.Get();
            if (loader == null || !loader.HasLoadedEntityDefs()) return;
            defs = loader.GetAllEntityDefs();
        }
        catch (Exception error) { log?.LogWarning("CARD_DEF_OVERRIDE definitions unavailable: " + error.Message); return; }
        foreach (CardDefOverride entry in table.Values)
        {
            try
            {
                // The cache, not GetEntityDef: that raises a client fatal error for an unknown id.
                if (defs == null || !defs.TryGetValue(entry.CardId, out EntityDef def) || def == null)
                {
                    log?.LogWarning("CARD_DEF_OVERRIDE " + entry.CardId + " skipped: the client has no such card");
                    continue;
                }
                string refusal = CardDefOverrideRules.Refusal(entry, def.GetTag(CardDefOverrideRules.CardType));
                if (refusal != null) { log?.LogWarning("CARD_DEF_OVERRIDE " + entry.CardId + " skipped: " + refusal); continue; }
                var record = new Written { Def = def, Entry = entry };
                var changes = new List<string>();
                foreach (var write in CardDefOverrideRules.TagWrites(entry, tag => def.GetTag(tag)))
                {
                    int before = def.GetTag(write.Key);
                    record.Before.Add(new KeyValuePair<int, int>(write.Key, before));
                    def.SetTag(write.Key, write.Value);
                    changes.Add(write.Key + ":" + before + "->" + write.Value);
                }
                written[entry.CardId] = record;
                if (entry.Name != null && entry.Name.Count > 0) { ForgetName(def); changes.Add("name"); }
                log?.LogInfo("CARD_DEF_OVERRIDE " + entry.CardId + " applied " + string.Join(" ", changes));
            }
            catch (Exception error) { log?.LogWarning("CARD_DEF_OVERRIDE " + entry.CardId + " failed: " + error.Message); }
        }
    }

    private static void Revert()
    {
        Dictionary<string, EntityDef> defs = null;
        try { defs = DefLoader.Get()?.GetAllEntityDefs(); } catch (Exception) { }
        foreach (var pair in written)
        {
            // Only the definition that was written: after a reload the cache holds a fresh, unchanged one.
            if (defs == null || !defs.TryGetValue(pair.Key, out EntityDef def) || !ReferenceEquals(def, pair.Value.Def)) continue;
            try
            {
                for (int i = pair.Value.Before.Count - 1; i >= 0; i--) def.SetTag(pair.Value.Before[i].Key, pair.Value.Before[i].Value);
                if (pair.Value.Entry.Name != null && pair.Value.Entry.Name.Count > 0) ForgetName(def);
                log?.LogInfo("CARD_DEF_OVERRIDE " + pair.Key + " reverted");
            }
            catch (Exception error) { log?.LogWarning("CARD_DEF_OVERRIDE " + pair.Key + " revert failed: " + error.Message); }
        }
        written.Clear();
    }

    // Must never throw into the client's text build: any doubt leaves the text as it was.
    private static void AfterRawText(string __0, ref string __result)
    {
        if (string.IsNullOrEmpty(__result) && CardDefOverrideRules.WakesAs(__0) is string awake)
        {
            // The awake card's own text, with whatever the remix says of it (this method runs for it too).
            try { __result = CardDefOverrideRules.SleepingText(LocalNativeText.ClientLocale(), CardTextBuilder.GetRawCardTextInHand(awake)); }
            catch (Exception) { }
            return;
        }
        if (__0 != null && Standing.TryGetValue(__0, out CardDefOverride standing))
        {
            string language = LocalNativeText.ClientLocale();
            __result = CardDefOverrideRules.Text(standing, standing.Text.ContainsKey(language ?? "") ? language : "enUS", __result, KeywordName);
            return;
        }
        if ((written.Count == 0 && opponent.Count == 0 && deckList.Count == 0) || __0 == null) return;
        try
        {
            CardDefOverride entry;
            // remix 8.8: a match entity that plays the plain card (a Twinspell's copy, a copy another effect made) shows no
            // affixes, though its card id has some: the table is per id, the engine's affixes are per entity.
            // The user (23/12): a boss's Hero Power holds none either, so Azari's changed rule never showed in a fight (ShowsOn).
            bool plain = building.Count > 0 && building[building.Count - 1] is Entity built && ClientBridge.PlaysPlainCard(built.GetEntityId());
            if (building.Count > 0 && building[building.Count - 1] is Entity owner && owner.IsControlledByOpposingSidePlayer())
            {
                if (!OpponentEntry(owner, __0, out entry) || !CardDefOverrideRules.ShowsOn(entry, plain)) return;
                if (Plated(entry, __0))
                {
                    __result = AffixColors(CardDefOverrideRules.Text(entry, LocalNativeText.ClientLocale(), __result, KeywordName, plated: true));
                    return;
                }
            }
            // remix 8.16: the run's deck list beside an offer shows what the deck's copies hold (its own definition), maybe nothing.
            else if (DeckListEntry(__0, out entry))
            {
                if (entry == null || !CardDefOverrideRules.ShowsOn(entry, plain)) return;
                if (Plated(entry, __0))
                {
                    __result = AffixColors(CardDefOverrideRules.Text(entry, LocalNativeText.ClientLocale(), __result, KeywordName, plated: true));
                    return;
                }
            }
            // remix 8.15: the player's entity in a match shows its own copy's affixes (Own); otherwise the table by card id.
            else if ((entry = Own(__0) ?? (written.TryGetValue(__0, out Written record) ? record.Entry : null)) != null)
            {
                if (!CardDefOverrideRules.ShowsOn(entry, plain)) return;
                // An actor that shows this card's affixes on plates (the run screens; from 8.12 a match's cards too) leaves
                // their names out of its text.
                if (Plated(entry, __0))
                {
                    __result = AffixColors(CardDefOverrideRules.Text(entry, LocalNativeText.ClientLocale(), __result, KeywordName, plated: true));
                    return;
                }
            }
            // remix.8.2 in game: a boss's affixes did not show. Some text builds (the board actor, the big card) reach this
            // with no entity noted, so the owner is unknown: a card id only the boss's table knows is the boss's.
            else if (building.Count == 0 && opponent.TryGetValue(__0, out entry)) { }
            else return;
            __result = AffixColors(CardDefOverrideRules.Text(entry, LocalNativeText.ClientLocale(), __result, KeywordName));
        }
        catch (Exception) { }
    }

    // Whether the actor whose text is being built shows the deck list's own definition of this card id (DeckListDef), and
    // its entry (null: plain).
    private static bool DeckListEntry(string cardId, out CardDefOverride entry)
    {
        entry = null;
        Actor actor = actors.Count > 0 ? actors[actors.Count - 1] : null;
        return actor != null && DeckListEntry(actor.GetEntityDef(), cardId, out entry);
    }

    private static bool DeckListEntry(EntityDef def, string cardId, out CardDefOverride entry)
    {
        entry = null;
        if (def == null || !deckDefs.TryGetValue(def, out DeckDef own) || own.CardId != cardId) return false;
        entry = own.Entry;
        return true;
    }

    // remix 8.16: the definition the run's deck list shows for `def`: its own (DeckListClone) while the table shows an offered
    // copy of the id; the shared one again for a definition of an earlier table; any other (the client's own copy for a
    // Dungeon Crawl buff) as it is.
    private static EntityDef DeckListDef(EntityDef def)
    {
        if (def == null) return null;
        string cardId = def.GetCardId();
        if (string.IsNullOrEmpty(cardId)) return def;
        bool own = deckDefs.TryGetValue(def, out _);
        EntityDef shared = Shared(cardId);
        if (!own && !ReferenceEquals(def, shared)) return def;
        if (deckList.ContainsKey(cardId)) return DeckListClone(cardId) ?? shared ?? def;
        return own ? shared ?? def : def;
    }

    private static EntityDef Shared(string cardId)
    {
        try
        {
            DefLoader loader = DefLoader.Get();
            if (loader == null || !loader.HasLoadedEntityDefs()) return null;
            Dictionary<string, EntityDef> defs = loader.GetAllEntityDefs();
            return defs != null && defs.TryGetValue(cardId, out EntityDef def) ? def : null;
        }
        catch (Exception) { return null; }
    }

    // The deck list's own definition of a card id in deckList: a clone of the shared one with the table's writes put back and
    // the deck's entry written in. One per id for each table (Set); null if it cannot be made.
    private static EntityDef DeckListClone(string cardId)
    {
        if (string.IsNullOrEmpty(cardId) || !deckList.TryGetValue(cardId, out CardDefOverride entry)) return null;
        if (deckDefsById.TryGetValue(cardId, out EntityDef made)) return made;
        EntityDef clone = null;
        try
        {
            EntityDef shared = Shared(cardId);
            if (shared != null)
            {
                clone = shared.Clone();
                if (written.TryGetValue(cardId, out Written record) && ReferenceEquals(record.Def, shared))
                    for (int i = record.Before.Count - 1; i >= 0; i--) clone.SetTag(record.Before[i].Key, record.Before[i].Value);
                var changes = new List<string>();
                string refusal = entry == null ? null : CardDefOverrideRules.Refusal(entry, clone.GetTag(CardDefOverrideRules.CardType));
                if (refusal != null) { log?.LogWarning("CARD_DEF_OVERRIDE deck list " + cardId + " shown plain: " + refusal); entry = null; }
                if (entry != null)
                    foreach (var write in CardDefOverrideRules.TagWrites(entry, tag => clone.GetTag(tag)))
                    {
                        changes.Add(write.Key + ":" + clone.GetTag(write.Key) + "->" + write.Value);
                        clone.SetTag(write.Key, write.Value);
                    }
                deckDefs.Add(clone, new DeckDef { CardId = cardId, Entry = entry });
                log?.LogInfo("CARD_DEF_OVERRIDE deck list uses the held entry for " + cardId
                    + (entry == null ? " (plain)" : changes.Count == 0 ? "" : " " + string.Join(" ", changes)));
            }
        }
        catch (Exception error) { clone = null; log?.LogWarning("CARD_DEF_OVERRIDE deck list " + cardId + " shows the table's entry: " + error.Message); }
        deckDefsById[cardId] = clone;
        return clone;
    }

    // The entity whose text is being built, when it is the player's and holds affixes of its own (EntityEntry) for this card id.
    private static CardDefOverride Own(string cardId)
    {
        if (EntityEntry == null || building.Count == 0 || !(building[building.Count - 1] is Entity entity)) return null;
        return EntityEntry(entity.GetEntityId()) is CardDefOverride own && own.CardId == cardId ? own : null;
    }

    // Affix name colors in the card text box (remix.8.3; client research: remix-affix-color-research.md). The text shaders
    // multiply each tag's color by the text box's own TextColor, which is black on cards, and TextUtils.TransformCardText
    // drops every '#' of a text with a $ or # number. So the raw text carries each color as a token with no '#'
    // ("<color=remix0F6E0F>"), and Actor.UpdateText, after the transform, turns the tokens back into hex, sets that text
    // box's TextColor to white and wraps the whole text in its old color: plain words keep their color, affix names get
    // theirs. Without that hook the names stay bold with no color.
    private static readonly System.Text.RegularExpressions.Regex HexColor =
        new System.Text.RegularExpressions.Regex("<color=#([0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?)>(.*?)</color>", System.Text.RegularExpressions.RegexOptions.Singleline);
    private static readonly System.Text.RegularExpressions.Regex ColorToken =
        new System.Text.RegularExpressions.Regex("<color=remix([0-9A-Fa-f]{6}(?:[0-9A-Fa-f]{2})?)>");
    private static bool colorHook;
    private static System.Reflection.FieldInfo powersText;
    private static System.Reflection.PropertyInfo textColor;
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<object, object> originalColor =
        new System.Runtime.CompilerServices.ConditionalWeakTable<object, object>();

    private static string AffixColors(string text) =>
        text == null ? null : HexColor.Replace(text, m => colorHook ? "<color=remix" + m.Groups[1].Value + ">" + m.Groups[2].Value + "</color>" : m.Groups[2].Value);

    // Actor.UpdateText(UberText, string), prefix. Must never throw into the client.
    private static void BeforeUpdateText(Actor __instance, object __0, ref string __1)
    {
        try
        {
            if (__0 == null || !ReferenceEquals(__0, powersText.GetValue(__instance))) return;
            if (__1 != null && ColorToken.IsMatch(__1))
            {
                if (!originalColor.TryGetValue(__0, out object before))
                {
                    before = textColor.GetValue(__0);
                    originalColor.Add(__0, before);
                }
                textColor.SetValue(__0, UnityEngine.Color.white);
                __1 = "<color=#" + Hex((UnityEngine.Color)before) + ">"
                    + ColorToken.Replace(__1, m => "<color=#" + m.Groups[1].Value + ">") + "</color>";
            }
            // Actors are reused (big card, history, deck list): a text with no affix gets the box's own color back.
            else if (originalColor.TryGetValue(__0, out object before))
            {
                textColor.SetValue(__0, before);
                originalColor.Remove(__0);
            }
        }
        catch (Exception) { }
    }

    private static string Hex(UnityEngine.Color c)
    {
        int B(float v) => Math.Max(0, Math.Min(255, (int)Math.Round(v * 255f)));
        return B(c.r).ToString("X2") + B(c.g).ToString("X2") + B(c.b).ToString("X2") + B(c.a).ToString("X2");
    }

    // Actor.GetPowersText(out bool), prefix and finalizer: the client builds a plain card's text from its EntityDef, so the
    // Entity hooks never see whose card it is; the actor knows (null outside a match).
    private static void BeforePowersText(Actor __instance)
    {
        Entity entity = null;
        try { entity = __instance?.GetEntity(); } catch (Exception) { }
        building.Add(entity);
        actors.Add(__instance);
    }

    private static void AfterPowersText()
    {
        AfterEntityText();
        if (actors.Count > 0) actors.RemoveAt(actors.Count - 1);
    }

    // Whether the actor whose text is being built shows `entry`'s affixes on plates (Plating), so its text leaves them out.
    private static bool Plated(CardDefOverride entry, string cardId)
    {
        Actor actor = actors.Count > 0 ? actors[actors.Count - 1] : null;
        return actor != null && entry.Plates.Count > 0 && Plating != null && Plating(actor, cardId);
    }

    // The plates of a card of the player's (the run's table) in the client's language: (name, tier), in order; empty
    // for a card with none.
    internal static List<KeyValuePair<string, string>> PlatesFor(string cardId)
    {
        if (string.IsNullOrEmpty(cardId) || !written.TryGetValue(cardId, out Written record) || record.Entry.Plates.Count == 0)
            return new List<KeyValuePair<string, string>>();
        return CardDefOverrideRules.PlateTexts(record.Entry, LocalNativeText.ClientLocale(), KeywordName);
    }

    // The plates `actor` shows for `cardId`, from the table its text reads (AfterRawText): none for a match entity that
    // plays the plain card; the boss's table for the opponent's entities; the run's otherwise (the run screens, the player's
    // cards in a match). Never throws.
    internal static List<KeyValuePair<string, string>> PlatesFor(Actor actor, string cardId)
    {
        var none = new List<KeyValuePair<string, string>>();
        try
        {
            Entity entity = actor?.GetEntity();
            if (entity == null && actor != null && DeckListEntry(actor.GetEntityDef(), cardId, out CardDefOverride listed))
                return listed == null || listed.Plates.Count == 0 ? none : CardDefOverrideRules.PlateTexts(listed, LocalNativeText.ClientLocale(), KeywordName);
            if (entity == null) return PlatesFor(cardId);
            if (ClientBridge.PlaysPlainCard(entity.GetEntityId())) return none;
            if (!entity.IsControlledByOpposingSidePlayer())
                return EntityEntry?.Invoke(entity.GetEntityId()) is CardDefOverride own && own.CardId == cardId && own.Plates.Count > 0
                    ? CardDefOverrideRules.PlateTexts(own, LocalNativeText.ClientLocale(), KeywordName) : PlatesFor(cardId);
            if (string.IsNullOrEmpty(cardId) || !OpponentEntry(entity, cardId, out CardDefOverride entry) || entry.Plates.Count == 0) return none;
            return CardDefOverrideRules.PlateTexts(entry, LocalNativeText.ClientLocale(), KeywordName);
        }
        catch (Exception) { return none; }
    }

    private static void AfterRawName(EntityDef __0, ref string __result)
    {
        if (__0 != null && __0.GetCardId() is string standingId && Standing.TryGetValue(standingId, out CardDefOverride standing))
        {
            __result = CardDefOverrideRules.NameFor(standing, LocalNativeText.ClientLocale()) ?? __result;
            return;
        }
        if ((written.Count == 0 && deckList.Count == 0) || __0 == null) return;
        try
        {
            if (DeckListEntry(__0, __0.GetCardId(), out CardDefOverride listed))
            {
                if (listed != null && CardDefOverrideRules.NameFor(listed, LocalNativeText.ClientLocale()) is string own) __result = own;
                return;
            }
            if (written.TryGetValue(__0.GetCardId(), out Written record) && CardDefOverrideRules.NameFor(record.Entry, LocalNativeText.ClientLocale()) is string name)
                __result = name;
        }
        catch (Exception) { }
    }

    // EntityDef keeps the name it built (m_cachedEntityName, rebuilt when its card id or OVERRIDECARDNAME changes): clear it so
    // the next GetName asks GetRawCardName again.
    private static readonly System.Reflection.FieldInfo CachedName = AccessTools.Field(typeof(EntityDef), "m_cachedEntityName");

    private static void ForgetName(EntityDef def)
    {
        try
        {
            object cached = CachedName?.GetValue(def);
            System.Reflection.FieldInfo name = cached?.GetType().GetField("Name");
            if (name == null) return;
            name.SetValue(cached, null);
            CachedName.SetValue(def, cached);
        }
        catch (Exception error) { log?.LogWarning("CARD_DEF_OVERRIDE name cache not cleared: " + error.Message); }
    }

    private static System.Reflection.MethodInfo setupPanel;

    // TooltipPanelManager.SetUpPanels(EntityBase main, List<EntityBase> additional): the entry's panels for the main
    // card, before the client's keyword panels. The opponent's copies read the opponent's table.
    private static void BeforePanels(TooltipPanelManager __instance, EntityBase __0)
    {
        if (setupPanel == null || (written.Count == 0 && opponent.Count == 0 && deckList.Count == 0) || __0 == null) return;
        try
        {
            string cardId = __0.GetCardId();
            if (string.IsNullOrEmpty(cardId)) return;
            CardDefOverride entry;
            if (__0 is Entity entity && entity.IsControlledByOpposingSidePlayer())
            {
                if (!OpponentEntry(entity, cardId, out entry)) return;
            }
            else if (__0 is Entity mine && EntityEntry?.Invoke(mine.GetEntityId()) is CardDefOverride own && own.CardId == cardId) entry = own;
            else if (__0 is EntityDef def && DeckListEntry(def, cardId, out CardDefOverride listed))
            {
                if (listed == null) return;
                entry = listed;
            }
            else if (written.TryGetValue(cardId, out Written record)) entry = record.Entry;
            else return;
            foreach (var panel in CardDefOverrideRules.PanelTexts(entry, LocalNativeText.ClientLocale(), KeywordName))
                setupPanel.Invoke(__instance, new object[] { panel.Key, panel.Value });
        }
        catch (Exception error) { log?.LogWarning("CARD_DEF_OVERRIDE panels not shown: " + error.Message); }
    }

    // DeckBigCard.Show(EntityDef, ...), prefix: panels while the table has entries; the deck list's own definition beside an
    // offer (DeckListDef). The card on hover is the row's definition, already its own when the row was drawn with the offer up.
    private static void BeforeDeckBigCard(DeckBigCard __instance, ref EntityDef __0)
    {
        if (__instance == null) return;
        if (written.Count > 0 || deckList.Count > 0) __instance.m_showTooltipsForAdventure = true;
        try { __0 = DeckListDef(__0); } catch (Exception) { }
    }

    private static System.Reflection.FieldInfo tileSlot, slotOverride;

    // DeckTrayDeckTileVisual.SetUpActor(), prefix: the row's slot reads its definition from CollectionDeckSlot.GetEntityDef,
    // the slot's own copy if it has one. Beside an offer, a row of an offered id gets the deck list's own (DeckListDef);
    // without one, a row back to the shared definition. Never touches a copy the client made (a Dungeon Crawl buff).
    private static void BeforeDeckTile(DeckTrayDeckTileVisual __instance)
    {
        if (tileSlot == null || slotOverride == null || __instance == null) return;
        try
        {
            if (!(tileSlot.GetValue(__instance) is CollectionDeckSlot slot) || string.IsNullOrEmpty(slot.CardID)) return;
            EntityDef current = slotOverride.GetValue(slot) as EntityDef;
            if (current == null && deckList.Count == 0) return;
            if (current != null && !deckDefs.TryGetValue(current, out _)) return;
            EntityDef wanted = deckList.ContainsKey(slot.CardID) ? DeckListClone(slot.CardID) : null;
            if (!ReferenceEquals(wanted, current)) slotOverride.SetValue(slot, wanted);
        }
        catch (Exception) { }
    }

    private static void BeforeEntityText(Entity __instance) => building.Add(__instance);

    private static void AfterEntityText()
    {
        if (building.Count > 0) building.RemoveAt(building.Count - 1);
    }

    private static string KeywordName(int tag)
    {
        try { return GameStrings.GetKeywordName((GAME_TAG)tag); }
        catch (Exception) { return null; }
    }
}
