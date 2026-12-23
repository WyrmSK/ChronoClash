using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Logging;
using HarmonyLib;

// The run's affixes on the client's own card definitions (CardDefOverrides), so the loot and treasure screens, the run deck
// list and the cost colour in a run fight show them (remix/spikes/client-card-overrides.md). RunAffixDisplay decides what
// each affix shows.
//
// Refresh(run) is called where the plugin serves the run to the client (NativeRunModes.Serve): on entering the run screen,
// after every choice, skip and reroll, and before each fight. It shows the affixes the run holds plus, while an offer is
// on screen, the affix each offered card rolled. The table is the client's for every screen, so it is cleared when the
// client leaves for anything but the adventure scene or a run match (SceneMgr.SetNextMode), and the collection, ladder
// and other matches never see it. Back on the run screen, Serve sets it again.
//
// remix.8: tierOf names a legendary or mythic affix's tier on its line, and SetOpponent gives a run fight's boss cards
// their affixes' lines (NativeRunRemixUI.DressFight), cleared with the rest.
internal static class NativeRunAffixDisplay
{
    private static ManualLogSource log;
    private static string shown = "";
    private static bool opponentShown;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        CardDefOverrides.EntityEntry = EntityEntry;
        CardDefOverrides.OpponentEntityEntry = OpponentEntry;
        try
        {
            var setNextMode = typeof(SceneMgr).GetMethods().FirstOrDefault(m => m.Name == "SetNextMode" && m.GetParameters().Length > 0
                && m.GetParameters()[0].ParameterType == typeof(SceneMgr.Mode))
                ?? throw new MissingMethodException("SceneMgr", "SetNextMode");
            harmony.Patch(setNextMode, postfix: new HarmonyMethod(typeof(NativeRunAffixDisplay), nameof(NextMode)));
            log.LogInfo("RUN_AFFIX_DISPLAY hooks installed");
        }
        catch (Exception error) { log.LogWarning("RUN_AFFIX_DISPLAY scene hook unavailable (the table stays until the next refresh): " + error.Message); }
    }

    // extras: the run screen's other card texts (NativeRunRemixUI.Extras: challenges), merged by card id.
    // remix 8.15: the client knows one definition per card id, so the run screens show what every copy of an id holds on
    // the card, and an affix only some copies hold by name with "k/n" (RunAffixDisplay.Summarize); a lone golden copy shows
    // its "+" versions. An offered card is a new copy: it shows the affixes it brings, not what the id's copies hold (a
    // legendary gift goes to a copy the run holds, so it shows on top of them). In a match each copy shows its own
    // (EntityEntry).
    // remix 8.16: while an offer shows a card the deck holds, the deck list's copies of that id show what they hold, not the
    // offer (RunAffixDisplay.DeckEntries; CardDefOverrides gives the deck list its own definition for them).
    internal static void Refresh(RunState run, Func<string, string, string> tierOf = null, IEnumerable<CardDefOverride> extras = null)
    {
        try
        {
            if (run == null || run.Status != RunStatus.Active) { Clear("no active run"); return; }
            var offered = new List<KeyValuePair<string, string>>();
            if (run.Offer != null)
                foreach (RunOption option in run.Offer.Options)
                    for (int i = 0; i < option.Cards.Count; i++)
                        offered.Add(new KeyValuePair<string, string>(option.Cards[i], option.Affixes != null && i < option.Affixes.Count ? option.Affixes[i] : null));
            var copies = Copies(run);
            RunAffixDisplay.Summary deck = RunAffixDisplay.Summarize(copies);
            RunAffixDisplay.Summary summary = RunAffixDisplay.Summarize(copies);
            if (run.Offer != null && run.Offer.Kind != RunRewardKind.LegendaryGift)
                foreach (string card in offered.Where(p => !string.IsNullOrEmpty(p.Value)).Select(p => p.Key).Distinct().ToList())
                {
                    summary.Full.Remove(card);
                    summary.Partial.Remove(card);
                    summary.Plus.Remove(card);
                }
            var root = new Dictionary<string, string>(StringComparer.Ordinal);
            var held = WithForms(summary.Full, root);
            Func<string, string, string> tiers = tierOf == null ? null
                : (card, affix) => tierOf(card != null && root.TryGetValue(card, out string from) ? from : card, affix);
            lastTierOf = tierOf;
            RunAffixDisplay.Result result = RunAffixDisplay.Build(held, offered, tiers, summary.Plus,
                summary.Partial.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal), TypeOf);
            if (result.Unknown.Count > 0) log?.LogWarning("RUN_AFFIX_DISPLAY no display for affix " + string.Join(", ", result.Unknown));
            if (result.Ambiguous.Count > 0) log?.LogInfo("RUN_AFFIX_DISPLAY offered affix not shown (two on one id): " + string.Join(", ", result.Ambiguous));
            RunDefinition definition = RunCatalog.All.FirstOrDefault(d => d.Id == run.Definition);
            IReadOnlyList<RunRelicFace> faces = definition?.Remix.RelicFaces ?? new RunRelicFace[0];
            // remix 8.44: each class relic's frame (RunAffixDisplay.RelicFrame), merged into its face when it has one.
            var frames = (definition?.Relics.Classes ?? new Dictionary<string, IReadOnlyList<string>>())
                .Select(p => RunAffixDisplay.RelicFrame(p.Key, p.Value, run.Class)).Where(f => f != null);
            var extra = (extras ?? Enumerable.Empty<CardDefOverride>()).Concat(faces.Select(Face)).Concat(frames)
                .Concat(definition == null ? Enumerable.Empty<CardDefOverride>() : RunRelicText.Cards.Select(SpellDamageNote))
                .Concat(BossFaces(definition)).ToList();
            string extraSignature = RunRemixScreen.ExtrasSignature(extra);
            string deckSignature = "";
            Dictionary<string, CardDefOverride> deckEntries = run.Offer == null ? new Dictionary<string, CardDefOverride>()
                : RunAffixDisplay.DeckEntries(result, deck, run.Deck, out deckSignature, tiers, TypeOf);
            string signature = (extraSignature.Length == 0 ? result.Signature : result.Signature + "#" + extraSignature)
                + (deckSignature.Length == 0 ? "" : "#deck list " + deckSignature);
            if (signature == shown) return;
            // Before the table's merge, which writes into the first entry of each id (an extra one, for an id with no affix).
            Dictionary<string, CardDefOverride> deckList = DeckListEntries(deckEntries, extra, faces);
            List<CardDefOverride> merged = RunRemixScreen.Merge(result.Entries.Concat(extra));
            KeepLinesUnderFaces(merged, faces);
            CardDefOverrides.Set(merged, deckList);
            shown = signature;
            log?.LogInfo("RUN_AFFIX_DISPLAY " + (shown.Length == 0 ? "cleared" : shown));
        }
        catch (Exception error) { log?.LogWarning("RUN_AFFIX_DISPLAY refresh failed: " + error.Message); }
    }

    // The deck list's own entries (DeckEntries) with the screen's other texts for the same card ids, as the table merges
    // them; null for an id whose deck copies show nothing. Merged into copies: the table merges the same extra entries.
    private static Dictionary<string, CardDefOverride> DeckListEntries(Dictionary<string, CardDefOverride> deckEntries,
        List<CardDefOverride> extra, IReadOnlyList<RunRelicFace> faces)
    {
        var entries = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
        foreach (var pair in deckEntries)
        {
            var own = (pair.Value == null ? Enumerable.Empty<CardDefOverride>() : new[] { pair.Value })
                .Concat(extra.Where(e => e.CardId == pair.Key)).Select(Copy).ToList();
            List<CardDefOverride> merged = own.Count == 0 ? new List<CardDefOverride>() : RunRemixScreen.Merge(own);
            KeepLinesUnderFaces(merged, faces);
            entries[pair.Key] = merged.FirstOrDefault();
        }
        return entries;
    }

    private static CardDefOverride Copy(CardDefOverride entry) => new CardDefOverride
    {
        CardId = entry.CardId, Cost = entry.Cost, Attack = entry.Attack, Health = entry.Health,
        TagDeltas = new Dictionary<int, int>(entry.TagDeltas ?? new Dictionary<int, int>()),
        AddKeywords = (entry.AddKeywords ?? new int[0]).ToArray(),
        KeywordSuffix = new Dictionary<int, string>(entry.KeywordSuffix ?? new Dictionary<int, string>()),
        SetTags = new Dictionary<int, int>(entry.SetTags ?? new Dictionary<int, int>()),
        Lines = (entry.Lines ?? new List<Dictionary<string, string>>()).ToList(),
        Lead = (entry.Lead ?? new List<Dictionary<string, string>>()).ToList(),
        Panels = (entry.Panels ?? new List<CardDefPanel>()).ToList(),
        Plates = (entry.Plates ?? new List<CardDefPlate>()).ToList(),
        NameKeywords = entry.NameKeywords, EnglishElsewhere = entry.EnglishElsewhere,
        Text = new Dictionary<string, string>(entry.Text ?? new Dictionary<string, string>(), StringComparer.Ordinal),
        Name = new Dictionary<string, string>(entry.Name ?? new Dictionary<string, string>(), StringComparer.Ordinal),
    };

    // remix 8.4: a remix treasure's face (RunRelicFace): its name and text over the client card it plays on, no cost shown.
    private static CardDefOverride SpellDamageNote(string card) => new CardDefOverride { CardId = card, Lines = { RunRelicText.Note() } };

    private static CardDefOverride Face(RunRelicFace face) => RunAffixDisplay.RelicFace(face.Card, face.Name, face.Text, face.KeepCost);

    // The boss's cards on the run screen, where its Hero Power is read before the fight: the remix's text there too (the
    // fight's own table, SetOpponent, is only filled when the fight starts). The client's cost stays.
    private static IEnumerable<CardDefOverride> BossFaces(RunDefinition definition) =>
        (definition?.Remix.BossFaces ?? new RunRelicFace[0]).Select(f => RunAffixDisplay.RelicFace(f.Card, f.Name, f.Text, true));

    // A replaced text drops the entry's lines (CardDefOverrideRules.Text), so a face's own lines go into
    // its text, for each locale the face writes.
    private static void KeepLinesUnderFaces(List<CardDefOverride> merged, IReadOnlyList<RunRelicFace> faces)
    {
        foreach (CardDefOverride entry in merged)
        {
            if (entry.Lines == null || entry.Lines.Count == 0 || !faces.Any(f => f.Card == entry.CardId)) continue;
            foreach (string locale in entry.Text.Keys.ToList())
            {
                var lines = entry.Lines.Select(l => CardDefOverrideRules.Line(l, locale, null)).Where(l => !string.IsNullOrEmpty(l)).Distinct().ToList();
                if (lines.Count > 0) entry.Text[locale] = entry.Text[locale] + "\n" + string.Join("\n", lines);
            }
            entry.Lines.Clear();
        }
    }

    // A held card's own forms (an Unidentified item revealed, a hand upgrade) keep its affixes in a fight
    // (RunAffixes.CarryOver), so they name them too: each form gets the affixes it can take, in order. `root` maps a form
    // to the run's card id, for the tier's color.
    private static Dictionary<string, List<string>> WithForms(IReadOnlyDictionary<string, List<string>> held, Dictionary<string, string> root)
    {
        var all = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        if (held == null) return all;
        foreach (var pair in held) if (pair.Value != null) all[pair.Key] = pair.Value;
        foreach (var pair in held.Where(p => p.Value != null && p.Value.Count > 0).ToList())
            foreach (string form in SabberStoneCore.Actions.RunAffixes.OwnForms(pair.Key))
            {
                if (all.ContainsKey(form)) continue;
                var kept = new List<string>();
                foreach (string affix in pair.Value)
                    if (RunAffixCards.Engine.CanTake(form, kept, affix)) kept.Add(affix);
                if (kept.Count == 0) continue;
                all[form] = kept;
                root[form] = pair.Key;
            }
        return all;
    }

    // Card id -> each copy's affixes and whether it is golden.
    private static Dictionary<string, List<KeyValuePair<List<string>, bool>>> Copies(RunState run)
    {
        var copies = new Dictionary<string, List<KeyValuePair<List<string>, bool>>>(StringComparer.Ordinal);
        foreach (string card in run.Deck.Distinct())
            copies[card] = RunCopies.Of(run, card).Select(c => new KeyValuePair<List<string>, bool>(c.Affixes.ToList(), c.Golden)).ToList();
        return copies;
    }

    private static string TypeOf(string card)
    {
        try { return RunAffixCards.Engine.TypeOf(card); } catch (Exception) { return null; }
    }

    private static Func<string, string, string> lastTierOf;
    private static readonly Dictionary<string, CardDefOverride> entityEntries = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);

    // remix 8.15: the affixes of one copy in a live run match, as that copy plays them (the engine's variant: RunAffixes.HeldBy,
    // and its "+" versions for a golden copy), for its text, plates and panels (CardDefOverrides.EntityEntry). Null: the entity
    // is unknown or holds none (the table by card id then answers). One entry per card id, affix list and "+".
    internal static CardDefOverride EntityEntry(int entityId)
    {
        try
        {
            if (!ClientBridge.AffixesOf(entityId, out string card, out IReadOnlyList<string> affixes, out bool plus) || affixes.Count == 0) return null;
            string key = card + (plus ? "+" : "") + ":" + string.Join(",", affixes);
            lock (entityEntries)
            {
                if (entityEntries.TryGetValue(key, out CardDefOverride made)) return made;
                var held = new Dictionary<string, List<string>>(StringComparer.Ordinal) { { card, affixes.ToList() } };
                Func<string, string, string> tierOf = lastTierOf;
                RunAffixDisplay.Result result = RunAffixDisplay.Build(held, null, tierOf == null ? null : (c, a) => tierOf(c, a),
                    plus ? new HashSet<string>(StringComparer.Ordinal) { card } : null, null, TypeOf);
                made = result.Entries.FirstOrDefault();
                entityEntries[key] = made;
                return made;
            }
        }
        catch (Exception) { return null; }
    }

    // remix 8.16: a boss's golden copy plays its affixes in "+" (RunAffixes.IsPlus), unlike its other copies of the id: its own
    // entry (EntityEntry). Null for any other boss entity (the boss's table by card id answers).
    internal static CardDefOverride OpponentEntry(int entityId)
    {
        try { return ClientBridge.AffixesOf(entityId, out _, out _, out bool plus) && plus ? EntityEntry(entityId) : null; }
        catch (Exception) { return null; }
    }

    // The boss's affixes (card id -> affixes) on its own cards in the fight about to start; null clears them. faces: the
    // remix's own text of the boss's cards (RunRemixOptions.BossFaces).
    internal static void SetOpponent(IReadOnlyDictionary<string, IReadOnlyList<string>> affixes, Func<string, string, string> tierOf = null,
        IReadOnlyList<RunRelicFace> faces = null)
    {
        try
        {
            var held = affixes?.Where(p => p.Value != null && p.Value.Count > 0).ToDictionary(p => p.Key, p => p.Value.ToList(), StringComparer.Ordinal);
            RunAffixDisplay.Result result = RunAffixDisplay.Build(held, null, tierOf);
            if (result.Unknown.Count > 0) log?.LogWarning("RUN_AFFIX_DISPLAY no display for boss affix " + string.Join(", ", result.Unknown));
            faces = faces ?? new RunRelicFace[0];
            List<CardDefOverride> entries = RunRemixScreen.Merge(result.Entries.Concat(faces.Select(Face)));
            KeepLinesUnderFaces(entries, faces);
            CardDefOverrides.SetOpponentText(entries);
            opponentShown = entries.Count > 0;
            log?.LogInfo("RUN_AFFIX_DISPLAY boss " + (opponentShown ? result.Signature : "none"));
        }
        catch (Exception error) { log?.LogWarning("RUN_AFFIX_DISPLAY boss affixes not shown: " + error.Message); }
    }

    private static void NextMode(SceneMgr.Mode __0)
    {
        if (__0 == SceneMgr.Mode.ADVENTURE) return;
        // A run fight is staged (NativeRunModes.OwnsMatch) before the client asks for the match scene; any other match
        // (Practice from the same adventure scene, a duel) must not see the run's cards.
        if (__0 == SceneMgr.Mode.GAMEPLAY && NativeRunModes.OwnsMatch) return;
        Clear("leaving for " + __0);
    }

    private static void Clear(string why)
    {
        if (opponentShown)
        {
            try { CardDefOverrides.SetOpponentText(null); } catch (Exception) { }
            opponentShown = false;
        }
        lock (entityEntries) entityEntries.Clear();
        if (shown.Length == 0) return;
        try { CardDefOverrides.Clear(); }
        catch (Exception error) { log?.LogWarning("RUN_AFFIX_DISPLAY clear failed: " + error.Message); }
        shown = "";
        log?.LogInfo("RUN_AFFIX_DISPLAY cleared (" + why + ")");
    }
}
