using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.18: the run the visit test opens (NativeRunVisitTest): an in-memory run, never saved, built so a shop or lab visit
// shows what it can: fifteen cards (ten kinds, five of them twice), affixes on some copies (a pair whose copies hold
// different ones), a golden copy, gold to spend (the shop's and the lab's), two relics, after two bosses. Client-free: the plugin passes the
// cards to draw the deck from; the engine's own rules give the affixes and open the visit.
public static class RunVisitSample
{
    public const long Seed = 818018;
    public const int Kinds = 10, Pairs = 5, Gold = 170, Bosses = 2, Relics = 2;

    // pool: the class's cards the deck is drawn from, in order (the class's start deck first). Null when the pool has too few.
    public static RunState Build(RunEngine engine, string cls, string hero, IEnumerable<string> pool, bool lab)
    {
        if (engine == null) throw new ArgumentNullException(nameof(engine));
        var kinds = (pool ?? Enumerable.Empty<string>()).Where(c => !string.IsNullOrEmpty(c)).Distinct(StringComparer.Ordinal).Take(Kinds).ToList();
        if (kinds.Count < Pairs) return null;
        RunState state = engine.Start(cls, hero, Seed);
        // The opening choices (hero power, anomaly, challenge, draft) and the map are not the visit's: none of them.
        state.Offer = null;
        state.PendingRewards.Clear();
        state.Remix.Map = false;
        state.Remix.MapVersion = 0;
        state.Deck.Clear();
        state.Copies.Clear();
        foreach (string card in kinds) RunCopies.Add(state, card);
        foreach (string card in kinds.Take(Pairs)) RunCopies.Add(state, card);
        // Affixes: each copy of the pairs takes a different one where the rules allow, so the two copies show apart.
        RunAffixRules rules = engine.AffixRules;
        if (rules != null && engine.Admission.AffixCards != null)
        {
            List<string> affixes = rules.AllAffixes().OrderBy(a => a, StringComparer.Ordinal).ToList();
            int next = 0;
            foreach (string card in kinds.Take(Pairs))
                for (int copy = 0; copy < 2; copy++)
                    for (int tries = 0; tries < affixes.Count; tries++)
                    {
                        string affix = affixes[next++ % affixes.Count];
                        if (engine.GiveAffix(state, card, copy, affix)) break;
                    }
        }
        // remix 8.32: a golden copy only while the run makes golden cards (RunEngine.GoldenCardsOff).
        if (!engine.GoldenCardsOff) RunCopies.Gild(state, kinds[Pairs - 1]);
        state.BossesDefeated = Bosses;
        state.Remix.Earn(RunCurrency.Gold, Gold);
        foreach (string relic in (engine.Definition.PassiveTreasures ?? new string[0]).Take(Relics)) state.Passives.Add(relic);
        engine.OpenVisitForTest(state, lab ? RunRewardKind.Lab : RunRewardKind.Shop);
        return state;
    }
}
