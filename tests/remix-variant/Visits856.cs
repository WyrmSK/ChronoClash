using System;
using System.Collections.Generic;
using System.Linq;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.56: the library's and the shop's stock on the real variant. Every class's library fills its four pages; a seeded sample
// for a Shaman with Dragon, Spell Damage and Starship decks prints how much of each rarity is of the archetype and how many
// different cards each page draws from. Program.Main calls Run.
internal static class Visits856
{
    private const int Visits = 200;

    private static string ClassOf(string id) => EngineCards.FromId(id).Class.ToString();
    private static string RarityOf(string id) => RunLabOptions.RarityKey(EngineCards.FromId(id).Rarity.ToString());

    private static RunState Open(RunEngine engine, string cls, List<string> deck, long seed, RunRewardKind visit)
    {
        RunState state = engine.Start(cls, "HERO_02", seed);
        state.Deck = deck.ToList();
        state.Copies.Clear();
        RunCopies.Sync(state);
        state.Offer = null;
        state.PendingRewards.Clear();
        state.Remix.Map = false;
        state.BossesDefeated = 3;
        engine.OpenVisitForTest(state, visit);
        return state;
    }

    private static List<string> Sold(RunState state, RunShopTab tab) => state.Remix.Shop.Items.Where(i => i.Tab == tab).Select(i => i.Card).ToList();

    // remix 8.68 (the user: "if I buy in common, a rare moves to common; it should offer another of that rarity"): every card bought
    // leaves its place to a new one of its rarity, and no other card moves.
    private static void Restock(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        foreach (var (visit, tab) in new[] { (RunRewardKind.Shop, RunShopTab.Cards), (RunRewardKind.Library, RunShopTab.Library), (RunRewardKind.Lab, RunShopTab.Craft) })
        {
            int bought = 0, same = 0, moved = 0, again = 0;
            foreach (string cls in engine.Admission.Classes)
                for (long seed = 1; seed <= 6; seed++)
                {
                    RunState state = Open(engine, cls, Offers853.Deck(def, engine, cls, "deathrattle"), seed, visit);
                    state.Remix.Earn(RunCurrency.Gold, 1000);
                    engine.ShopShow(state, tab);
                    var seen = new HashSet<string>(state.Remix.Shop.Items.Where(i => i.Tab == tab).Select(i => i.Card));
                    for (int turn = 0; turn < 4; turn++)
                    {
                        var before = engine.ShopPage(state).Select(e => e.Card).ToList();
                        int at = turn % before.Count;
                        engine.Choose(state, at);
                        engine.ShopShow(state, tab);
                        var after = engine.ShopPage(state).Select(e => e.Card).ToList();
                        bought++;
                        if (after.Count == before.Count && RarityOf(after[at]) == RarityOf(before[at])) same++;
                        if (!seen.Add(after.ElementAtOrDefault(at) ?? before[at])) again++;
                        if (before.Where((c, i) => i != at).Any(c => after.IndexOf(c) != before.IndexOf(c))) moved++;
                    }
                }
            Console.WriteLine("Restock: " + tab + ", " + bought + " bought: " + same + " replaced by the same rarity, " + moved + " moved another card, " + again + " showed one seen before");
            check(same * 100 >= bought * 95 && moved * 100 <= bought * 5 && again * 100 <= bought * 5, tab + ": a bought card gives its place to another of its rarity (" + same + ", " + moved + ", " + again + " of " + bought + ")");
        }
    }

    // remix 8.80 (the user: they may come, but not guaranteed, so a run is not always the same): 45 and 25 in 100, where 8.68 had 80 and 40.
    // remix 8.68 (the user, with an Elemental deck): its relics come often once the deck is made, less after one was passed over, not in
    // the first offer, and one that does nothing in the deck never.
    private static void Relics(RunDefinition def, RunEngine engine, Action<bool, string> check)
    {
        check(def.Relics.Suits.Count >= 60 && def.Relics.Suits.Keys.All(def.PassiveTreasures.Contains), "the relics say what they reward (" + def.Relics.Suits.Count + ")");
        foreach (var (cls, tag) in new[] { ("SHAMAN", "elemental"), ("PALADIN", "murloc"), ("PRIEST", "undead"), ("WARLOCK", "demon"), ("HUNTER", "beast"), ("ROGUE", "deathrattle"), ("WARRIOR", "big"), ("MAGE", "spell-damage") })
        {
            var deck = Offers853.Deck(def, engine, cls, tag);
            double Share(int beaten, bool passed)
            {
                int with = 0;
                for (long seed = 1; seed <= 200; seed++)
                {
                    RunState state = engine.Start(cls, "HERO_02", seed);
                    state.Deck = deck.ToList();
                    state.Copies.Clear();
                    RunCopies.Sync(state);
                    state.BossesDefeated = beaten;
                    state.Remix.Map = false;
                    if (passed) state.Remix.KeyPasses["relic"] = 1;
                    state.PendingRewards = new List<RunRewardKind> { RunRewardKind.PassiveTreasure, RunRewardKind.PassiveTreasure };
                    state.Offer = new RunOffer { Kind = RunRewardKind.LootPick };
                    engine.Skip(state);
                    var shown = state.Offer.Options.Select(o => o.Cards[0]).ToList();
                    check(shown.Distinct().Count() == 3 && !shown.Any(r => engine.IdleRelic(state, r)), cls + ": three relics, none idle (" + string.Join(",", shown) + ")");
                    if (shown.Any(r => engine.Suits(state, r))) with++;
                    int other = shown.FindIndex(r => !engine.Suits(state, r));
                    if (beaten > 0 && !passed && other >= 0 && shown.Any(r => engine.Suits(state, r)))
                    {
                        engine.Choose(state, other);
                        check(state.Remix.KeyPasses.ContainsKey("relic"), cls + ": a relic passed over is remembered");
                    }
                }
                return with / 2.0;
            }
            double first = Share(0, false), often = Share(3, false), after = Share(3, true);
            Console.WriteLine("Relics: " + cls + " " + tag + ": one that suits the deck in " + first + " % of the first offers, " + often + " % later, " + after + " % after passing one over");
            check(often >= 40 && often <= 75 && after < often && first < often, cls + " " + tag + ": its relics come in about half the offers, never for sure, less at first and after one was passed over (" + first + ", " + often + ", " + after + ")");
        }
        check(engine.IdleRelic(new RunState { Class = "SHAMAN", Deck = new List<string> { "EX1_298" } }, "DALA_716"), "no Starship, no Starship Hangar");
    }

    internal static void Run(RunDefinition def, RunAdmission admission, Action<bool, string> check)
    {
        var engine = new RunEngine(admission, allowIncomplete: true) { GoldenCardsOff = true };
        check(def.Remix.Map.Visits != null && def.Remix.Map.Visits.SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Library, RunMapKind.Lab, RunMapKind.Smithy }),
            "the map's visits are the shop, the library, the lab and the smithy");
        check(def.Remix.Camp != null && def.Remix.Places.Market != null && def.Remix.Places.Tavern != null && def.Remix.Places.Sanctuary != null,
            "the visits that left the map keep their blocks for the runs saved before");
        check(def.Remix.Smithy?.Discount.Price == 10, "the smithy's Hero Power discount costs 10 gold");
        RunLibraryOptions library = def.Remix.Places.Library;
        check(library.PerRarity == 3 && RunLabOptions.Rarities.Select(library.RarityPrice).SequenceEqual(new[] { 6, 9, 14, 30 }), "the library shows 3 cards of each rarity at 6/9/14/30 gold");

        foreach (string cls in engine.Admission.Classes)
            for (long seed = 1; seed <= 5; seed++)
            {
                var cards = Sold(Open(engine, cls, new List<string>(), seed, RunRewardKind.Library), RunShopTab.Library);
                check(cards.Distinct().Count() == 12 && cards.GroupBy(RarityOf).All(g => g.Count() == 3) && cards.All(c => ClassOf(c) != cls && ClassOf(c) != "NEUTRAL"),
                    cls + " seed " + seed + ": the library's four pages are full, with other classes' cards (" + string.Join(",", cards) + ")");
            }

        Restock(def, engine, check);
        Relics(def, engine, check);

        foreach (string tag in new[] { "murloc", "spell-damage", "starship" })
        {
            List<string> deck = Offers853.Deck(def, engine, "SHAMAN", tag);
            RunState state = Open(engine, "SHAMAN", deck, 1, RunRewardKind.Library);
            RunDeckProfile profile = engine.ArchetypeProfile(state);
            check(profile?.Dominant == tag, "the Shaman's deck builds " + tag + " (" + profile?.Dominant + ")");
            if (profile == null) continue;
            var pool = engine.LibraryCards(state).ToLookup(RarityOf);
            var books = new List<string>();
            var counter = new List<string>();
            for (long seed = 1; seed <= Visits; seed++)
            {
                books.AddRange(Sold(Open(engine, "SHAMAN", deck, seed, RunRewardKind.Library), RunShopTab.Library));
                counter.AddRange(Sold(Open(engine, "SHAMAN", deck, seed, RunRewardKind.Shop), RunShopTab.Cards));
            }
            string Share(IReadOnlyCollection<string> cards) => cards.Count == 0 ? "none" : (100 * cards.Count(profile.InDominantArchetype) / cards.Count) + " %";
            Console.WriteLine("visits-856 SHAMAN " + tag + ", " + Visits + " visits; library (on archetype; different cards seen; pool, of it on archetype): "
                + string.Join(", ", RunLabOptions.Rarities.Select(r =>
                {
                    var page = books.Where(c => RarityOf(c) == r).ToList();
                    return r + " " + Share(page) + "; " + page.Distinct().Count() + "; " + pool[r].Count() + ", " + pool[r].Count(profile.InDominantArchetype);
                })));
            Console.WriteLine("visits-856 SHAMAN " + tag + ", shop (on archetype; different cards seen): all " + Share(counter) + "; " + counter.Distinct().Count() + ", "
                + string.Join(", ", RunLabOptions.Rarities.Select(r => r + " " + Share(counter.Where(c => RarityOf(c) == r).ToList()) + "; " + counter.Where(c => RarityOf(c) == r).Distinct().Count()))
                + "; class cards " + (100 * counter.Count(c => ClassOf(c) == "SHAMAN") / counter.Count) + " %");
            foreach (string r in RunLabOptions.Rarities)
            {
                var page = books.Where(c => RarityOf(c) == r).ToList();
                int most = Math.Min(1, pool[r].Count(profile.InDominantArchetype));
                check(page.Count == 3 * Visits && page.Count(profile.InDominantArchetype) >= most * Visits, tag + ": " + r + " keeps " + most + " cards of the archetype a page (" + Share(page) + ")");
                // remix 8.65: and something for what the deck lacks, or a tool.
                var lacks = def.Remix.Archetypes.Needs.Lacking(def.Remix.Archetypes, engine.Admission.AffixCards, state.Deck, state.BossesDefeated);
                int useful = Enumerable.Range(0, page.Count / 3).Count(v => page.Skip(v * 3).Take(3).Any(c => !profile.InDominantArchetype(c) && (engine.IsTool(c) || engine.IsAlone(c)
                    || lacks.Any(n => def.Remix.Archetypes.Needs.Answers(n, def.Remix.Archetypes, engine.Admission.AffixCards, c)))));
                check(useful * 100 >= Visits * 80, tag + ": " + r + ", a page with a tool, what the deck lacks or a card good alone (" + useful + " of " + Visits + ")");
                check(page.Distinct().Count() >= 12, tag + ": " + r + ", the pages change from visit to visit (" + page.Distinct().Count() + " different)");
            }
            check(counter.All(c => ClassOf(c) == "SHAMAN" || ClassOf(c) == "NEUTRAL" && profile.InDominantArchetype(c)), tag + ": the shop sells class cards and neutral cards of the archetype");
        }
    }
}
