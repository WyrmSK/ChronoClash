using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.15: affixes belong to each copy of a card, not to its id (the user: "si uno tiene 1 afijo y la otra copia tiene otro
// afijo, cada una los tiene por separado, pero cuando comprás la 3ª, todos los afijos que tienen se le suman a la carta
// dorada"). One copy of a deck card: its affixes, in the order won, and whether it is the golden copy of a triple merge. A
// golden copy plays each of its affixes in its "+" version (SabberStoneCore RunAffixes.Apply, plus).
public sealed class RunCopy
{
    public List<string> Affixes = new List<string>();
    public bool Golden;

    public bool IsPlain => !Golden && Affixes.Count == 0;

    // Two copies with the same key play the same (the screens show them as one option).
    public string Key => (Golden ? "golden:" : "") + string.Join(",", Affixes);

    public RunCopy Clone() => new RunCopy { Affixes = Affixes.ToList(), Golden = Golden };
}

// The run deck's copies (RunState.Copies): card id -> one RunCopy per occurrence of the id in RunState.Deck, so the k-th
// occurrence of an id in the deck plays its k-th copy. Every change of the run goes through these helpers, and Sync keeps the
// copies in step with the deck after any other change (a card the deck gained gets a plain copy; one it lost drops a plain copy
// first). Client-free and engine-free: the screens read a copy's affixes here (AffixesOf), the match gets them per deck
// position (DeckAffixes, DeckGolden).
public static class RunCopies
{
    // The copies of the card, in step with the deck (empty when the deck has none). The list is the run's own: change it only
    // through these helpers.
    public static List<RunCopy> Of(RunState state, string card)
    {
        if (state == null || card == null) return new List<RunCopy>();
        Sync(state, card);
        return state.Copies.TryGetValue(card, out var copies) ? copies : new List<RunCopy>();
    }

    // "The affixes of this copy", for the screens: the affixes copy `index` of the card holds (empty for a plain copy or an
    // index the deck does not have). index -1: the copy the engine would pick (Pick with no rule).
    public static IReadOnlyList<string> AffixesOf(RunState state, string card, int index = -1)
    {
        var copies = Of(state, card);
        if (index < 0) index = Pick(state, card);
        return index >= 0 && index < copies.Count ? copies[index].Affixes.AsReadOnly() : (IReadOnlyList<string>)new string[0];
    }

    // THE no-repeat rule (remix 8.15, the user: "Dos copias de la misma carta NUNCA tienen el mismo afijo. Cuando una copia tiene
    // un afijo, ese afijo sale del pool de afijos de esa carta, para todas sus copias"): every affix any copy of the card holds.
    // Whatever gives a deck card an affix (draft, loot, shop, events, lab, the copy an affix buys, the triple merge) passes
    // this as RunAffixRules.Allowed/Roll's taken, so no affix is ever on two copies, nor twice on one.
    public static HashSet<string> Taken(RunState state, string card)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (RunCopy copy in Of(state, card)) taken.UnionWith(copy.Affixes);
        return taken;
    }

    public static bool IsGolden(RunState state, string card, int index)
    {
        var copies = Of(state, card);
        return index >= 0 && index < copies.Count && copies[index].Golden;
    }

    // Brings the copies in step with the deck: every card id of the deck has one copy per occurrence; an id the deck lost
    // copies of drops plain copies first (then the copies with the fewest affixes, a golden copy last); an id that left the
    // deck has none. Also refreshes RunRemixState.Golden (card id -> golden copies), which the rest of the run reads.
    public static void Sync(RunState state)
    {
        if (state == null) return;
        var counts = state.Deck.GroupBy(c => c, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
        foreach (string card in state.Copies.Keys.Where(k => !counts.ContainsKey(k)).ToList()) state.Copies.Remove(card);
        foreach (var pair in counts) Fit(state, pair.Key, pair.Value);
        RefreshGolden(state);
    }

    private static void Sync(RunState state, string card)
    {
        int count = state.Deck.Count(c => c == card);
        if (count == 0) state.Copies.Remove(card);
        else Fit(state, card, count);
        RefreshGolden(state);
    }

    private static void Fit(RunState state, string card, int count)
    {
        if (!state.Copies.TryGetValue(card, out var copies)) state.Copies[card] = copies = new List<RunCopy>();
        while (copies.Count < count) copies.Add(new RunCopy());
        while (copies.Count > count) copies.RemoveAt(Spare(copies));
    }

    // The copy a deck change takes when it does not name one: the last plain copy, else the last copy with the fewest
    // affixes that is not golden, else the last golden copy.
    private static int Spare(List<RunCopy> copies)
    {
        int best = -1;
        for (int i = copies.Count - 1; i >= 0; i--)
        {
            if (best < 0 || Rank(copies[i]) < Rank(copies[best])) best = i;
        }
        return best;
    }

    private static int Rank(RunCopy copy) => (copy.Golden ? 1000 : 0) + copy.Affixes.Count;

    private static void RefreshGolden(RunState state)
    {
        state.Remix.Golden.Clear();
        foreach (var pair in state.Copies)
        {
            int golden = pair.Value.Count(c => c.Golden);
            if (golden > 0) state.Remix.Golden[pair.Key] = golden;
        }
    }

    // A new copy joins the deck (at its end) with these affixes, but for one a copy of the card holds already or listed twice
    // (Taken: two copies never share an affix); returns its index among the card's copies.
    public static int Add(RunState state, string card, IEnumerable<string> affixes = null, bool golden = false)
    {
        Sync(state, card);
        var taken = Taken(state, card);
        var copies = Full(state, card, state.Deck.Count(c => c == card));
        state.Deck.Add(card);
        var copy = new RunCopy { Affixes = (affixes ?? Enumerable.Empty<string>()).Where(a => !string.IsNullOrEmpty(a) && taken.Add(a)).ToList(), Golden = golden };
        copies.Add(copy);
        int index = copies.Count - 1;
        Fit(state, card, copies.Count);
        RefreshGolden(state);
        return index;
    }

    // remix 8.43 (the user: "si tiene innate, lightened las debería duplicar con ella"): a new copy joins the deck as a copy of
    // copy `index`: every affix and mark it holds, never golden. The one exception to the no-repeat rule (Taken): the two copies
    // share those affixes. index -1: the copy with the most affixes (the first such). Returns the new copy's index, or -1 when
    // the deck has no copy of the card.
    public static int AddCopyOf(RunState state, string card, int index = -1)
    {
        var copies = Of(state, card);
        if (copies.Count == 0) return -1;
        if (index < 0 || index >= copies.Count)
        {
            index = 0;
            for (int i = 1; i < copies.Count; i++) if (copies[i].Affixes.Count > copies[index].Affixes.Count) index = i;
        }
        var affixes = copies[index].Affixes.ToList();
        var full = Full(state, card, state.Deck.Count(c => c == card));
        state.Deck.Add(card);
        full.Add(new RunCopy { Affixes = affixes });
        int added = full.Count - 1;
        Fit(state, card, full.Count);
        RefreshGolden(state);
        return added;
    }

    // Copy `index` of the card leaves the deck (with one occurrence of the id). index -1: the spare copy (a plain one first).
    // Returns the copy that left, or null when the deck has no such copy.
    public static RunCopy Remove(RunState state, string card, int index = -1)
    {
        Sync(state, card);
        int count = state.Deck.Count(c => c == card);
        if (count == 0) return null;
        var full = Full(state, card, count);
        if (index < 0) index = Spare(full);
        if (index >= full.Count) return null;
        RunCopy gone = full[index];
        full.RemoveAt(index);
        state.Deck.Remove(card);
        if (full.Count == 0) state.Copies.Remove(card);
        RefreshGolden(state);
        return gone;
    }

    // The card's copies as a list the size of its count in the deck (plain copies filled in).
    private static List<RunCopy> Full(RunState state, string card, int count)
    {
        if (!state.Copies.TryGetValue(card, out var copies)) state.Copies[card] = copies = new List<RunCopy>();
        while (copies.Count < count) copies.Add(new RunCopy());
        return copies;
    }

    // Adds the affix to copy `index` when the copy may take it (allowed: the copy's affixes -> whether the affix may join
    // them) and no copy of the card holds it (Taken). Whether it joined.
    public static bool Give(RunState state, string card, int index, string affix, Func<IReadOnlyCollection<string>, bool> allowed)
    {
        Sync(state, card);
        int count = state.Deck.Count(c => c == card);
        if (count == 0 || index < 0 || index >= count || string.IsNullOrEmpty(affix) || Taken(state, card).Contains(affix)) return false;
        var copies = Full(state, card, count);
        if (allowed != null && !allowed(copies[index].Affixes)) return false;
        copies[index].Affixes.Add(affix);
        RefreshGolden(state);
        return true;
    }

    // The copy an affix goes to when the player does not name one (an offer chosen on the client's own screens, an event):
    // among the copies that may take it, a plain non-golden copy first, then the non-golden copy with the fewest affixes,
    // then a golden one; the first such copy in order. -1 when none may.
    public static int Pick(RunState state, string card, Func<IReadOnlyCollection<string>, bool> allowed = null)
    {
        int count = state.Deck.Count(c => c == card);
        if (count == 0) return -1;
        Sync(state, card);
        var copies = Full(state, card, count);
        int best = -1;
        for (int i = 0; i < copies.Count; i++)
        {
            if (allowed != null && !allowed(copies[i].Affixes)) continue;
            if (best < 0 || Rank(copies[i]) < Rank(copies[best])) best = i;
        }
        Fit(state, card, count);
        return best;
    }

    // A copy that is not golden becomes golden (the gambler's prize): the one with the most affixes, the first such. Whether one did.
    public static bool Gild(RunState state, string card)
    {
        var copies = Of(state, card);
        RunCopy best = copies.Where(c => !c.Golden).OrderByDescending(c => c.Affixes.Count).FirstOrDefault();
        if (best == null) return false;
        best.Golden = true;
        RefreshGolden(state);
        return true;
    }

    // remix 8.19, the smithy: copy `index` of the card becomes golden. Whether it did (false: no such copy, or golden already).
    public static bool Gild(RunState state, string card, int index)
    {
        var copies = Of(state, card);
        if (index < 0 || index >= copies.Count || copies[index].Golden) return false;
        copies[index].Golden = true;
        RefreshGolden(state);
        return true;
    }

    // remix 8.19, the smithy: copy `index` of the card takes one of the smithy's marks (RunPlaces.Marks). A mark is no affix of the
    // card's pool: the no-repeat rule (Taken) does not hold it back, so every copy of a card may hold it. Whether it joined
    // (false: no such copy, or the copy holds it already; remix 8.54: "lightened" joins again, one more each time).
    public static bool Mark(RunState state, string card, int index, string mark)
    {
        var copies = Of(state, card);
        if (!RunPlaces.IsMark(mark) || index < 0 || index >= copies.Count || mark != RunPlaces.Lightened && copies[index].Affixes.Contains(mark)) return false;
        copies[index].Affixes.Add(mark);
        return true;
    }

    // remix 8.54: how many times copy `index` of the card was lightened.
    public static int Lightened(RunState state, string card, int index) =>
        index < 0 ? 0 : AffixesOf(state, card, index).Count(a => a == RunPlaces.Lightened);

    // One entry per different copy of each card (same affixes and look: one entry), in the order of `cards`: what a screen that
    // lists deck cards (remove, disenchant, duplicate, the mirror, the fountain) offers, so the player picks the copy.
    public static List<KeyValuePair<string, int>> Kinds(RunState state, IEnumerable<string> cards)
    {
        var kinds = new List<KeyValuePair<string, int>>();
        foreach (string card in cards)
        {
            Sync(state, card);
            var copies = Full(state, card, state.Deck.Count(c => c == card));
            var seen = new HashSet<string>(StringComparer.Ordinal);
            for (int i = 0; i < copies.Count; i++)
                if (seen.Add(copies[i].Key)) kinds.Add(new KeyValuePair<string, int>(card, i));
            Fit(state, card, copies.Count);
        }
        return kinds;
    }

    // The affixes each deck position plays with (RunState.Deck order), for the match; empty lists for plain copies.
    public static List<IReadOnlyList<string>> DeckAffixes(RunState state) => ByPosition(state, c => (IReadOnlyList<string>)c.Affixes.ToList());

    // Whether each deck position is a golden copy, for the match.
    public static List<bool> DeckGolden(RunState state) => ByPosition(state, c => c.Golden);

    private static List<T> ByPosition<T>(RunState state, Func<RunCopy, T> read)
    {
        Sync(state);
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var result = new List<T>();
        foreach (string card in state.Deck)
        {
            seen.TryGetValue(card, out int k);
            seen[card] = k + 1;
            RunCopy copy = state.Copies.TryGetValue(card, out var copies) && k < copies.Count ? copies[k] : new RunCopy();
            result.Add(read(copy));
        }
        return result;
    }

    // Card id -> every affix any copy holds (each once), for looks that are per card id (the deck list's tier look, telemetry).
    public static Dictionary<string, List<string>> Union(RunState state)
    {
        Sync(state);
        return state.Copies.ToDictionary(p => p.Key, p => p.Value.SelectMany(c => c.Affixes).Distinct().ToList(), StringComparer.Ordinal)
            .Where(p => p.Value.Count > 0).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
    }

    // How many deck cards hold at least one affix.
    public static int Affixed(RunState state)
    {
        Sync(state);
        return state.Copies.Values.Sum(list => list.Count(c => c.Affixes.Count > 0));
    }

    // A save from before remix 8.15 (affixes by card id, golden copies by count): the first golden[id] copies are golden, and
    // the id's list goes to ONE copy (the first golden one, else the first), the others stay plain: two copies never share an
    // affix (Taken). The list is kept as it was, numbers stacked on the id included.
    public static Dictionary<string, List<RunCopy>> FromShared(IEnumerable<string> deck, IReadOnlyDictionary<string, List<string>> affixes,
        IReadOnlyDictionary<string, int> golden)
    {
        var copies = new Dictionary<string, List<RunCopy>>(StringComparer.Ordinal);
        foreach (var group in (deck ?? Enumerable.Empty<string>()).GroupBy(c => c, StringComparer.Ordinal))
        {
            List<string> shared = null;
            affixes?.TryGetValue(group.Key, out shared);
            int gold = 0;
            golden?.TryGetValue(group.Key, out gold);
            var list = Enumerable.Range(0, group.Count())
                .Select(i => new RunCopy { Affixes = i == 0 ? (shared ?? new List<string>()).ToList() : new List<string>(), Golden = i < gold }).ToList();
            if (list.Any(c => !c.IsPlain)) copies[group.Key] = list;
        }
        return copies;
    }

    public const int FullMerge = 3;

    // ---- Triple merge (remix.8, "tripleMerge"; remix 8.15: per copy, minions, spells and weapons).

    // Merges every card with `copies` copies that are not golden (again while it has them): those copies leave, one golden
    // copy joins with the sum of their affixes (GoldenAffixes). Returns the ids that merged, in order.
    public static List<string> Merge(RunState state, Func<string, bool> canMerge, Func<string, IReadOnlyCollection<string>, string, bool> canTake,
        int copies = 3, Func<string, IReadOnlyCollection<string>, IReadOnlyCollection<string>, string> topUp = null)
    {
        if (copies < 2) throw new ArgumentOutOfRangeException(nameof(copies));
        Sync(state);
        var merged = new List<string>();
        foreach (string card in state.Deck.Distinct().ToList())
        {
            if (!canMerge(card)) continue;
            while (true)
            {
                var all = Full(state, card, state.Deck.Count(c => c == card));
                var plain = Enumerable.Range(0, all.Count).Where(i => !all[i].Golden).Take(copies).ToList();
                if (plain.Count < copies) { Fit(state, card, all.Count); break; }
                var parts = plain.Select(i => (IReadOnlyList<string>)all[i].Affixes).ToList();
                var golden = new RunCopy { Golden = true, Affixes = GoldenAffixes(parts, (held, affix) => canTake == null || canTake(card, held, affix)) };
                // remix 8.25 (the user: "si se hace dorada con 2 copias, le agregue un afijo hasta llegar a 3"): a golden made of fewer
                // than 3 copies is completed up to 3 affixes with fresh ones (topUp: card, held, taken -> an affix or null).
                if (copies < FullMerge && topUp != null)
                {
                    var taken = new HashSet<string>(all.SelectMany(c => c.Affixes), StringComparer.Ordinal);
                    while (golden.Affixes.Count(a => !RunPlaces.IsMark(a)) < FullMerge)
                    {
                        string extra = topUp(card, golden.Affixes, taken);
                        if (string.IsNullOrEmpty(extra) || !taken.Add(extra)) break;
                        golden.Affixes.Add(extra);
                    }
                }
                foreach (int i in plain.OrderByDescending(i => i)) all.RemoveAt(i);
                for (int i = 1; i < copies; i++) state.Deck.Remove(card);
                all.Add(golden);
                Fit(state, card, all.Count);
                merged.Add(card);
            }
        }
        RefreshGolden(state);
        return merged;
    }

    // THE merge rule, in one place: what the golden copy holds from the copies it merges (the user's rule): the sum of their
    // affixes, in copy order, each played in its "+" version, with no cap (it may hold more than 3). Two copies never share
    // an affix (Taken), so the sum never joins two equal ones; should it meet one held already (a save from before the rule),
    // it is held once. A number one copy holds twice (only an old save's) stays as it was. An affix the card cannot take on top
    // of the ones before it (windfury after mega-windfury) is dropped. remix 8.54: the golden copy is as lightened as the most
    // lightened of them (never their sum: a duplicate carries its lightenings for free).
    public static List<string> GoldenAffixes(IEnumerable<IReadOnlyList<string>> copies, Func<IReadOnlyCollection<string>, string, bool> canTake)
    {
        var held = new List<string>();
        foreach (var copy in copies ?? Enumerable.Empty<IReadOnlyList<string>>())
        {
            var before = new HashSet<string>(held, StringComparer.Ordinal);
            int lightened = 0;
            foreach (string affix in copy ?? (IReadOnlyList<string>)new string[0])
            {
                if (affix == RunPlaces.Lightened)
                {
                    if (++lightened > held.Count(a => a == affix) && (canTake == null || canTake(held, affix))) held.Add(affix);
                    continue;
                }
                if (string.IsNullOrEmpty(affix) || before.Contains(affix)) continue;
                if (held.Contains(affix) && !RunAffixNumbers.Stacks(affix)) continue;
                if (canTake != null && !canTake(held, affix)) continue;
                held.Add(affix);
            }
        }
        return held;
    }
}

// The affixes that stack (a number held twice counts twice), as SabberStoneCore RunAffixes.Stacks says; the run's model has
// no engine types, so it keeps the list (the runs suite checks it against the engine).
public static class RunAffixNumbers
{
    public static readonly IReadOnlyList<string> Stacking = new[] { "spell-damage", "empowered", "cost-1", "cost-2", "durability", "veteran", "reinforced", "sharpened", "lightened" };

    public static bool Stacks(string affix) => Stacking.Contains(affix);
}
