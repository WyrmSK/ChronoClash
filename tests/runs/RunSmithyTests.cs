using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.19, the map's smithy and camp (plugin/Runs/RunSmithy.cs, RunEngineSmithy.cs) and the smithy's marks in the engine
// ("innate" in the opening hand, Game.InnateOpening; "lightened" one less cost, RunAffixes). Program.Main calls Run with its card
// lookups and adds the checks to its count.
internal static class RunSmithyTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: smithy and camp: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: smithy and camp: " + message + " (no " + typeof(T).Name + ")");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.LabBlock + " ";
        RunDefinition Def(string extra) => RunDefinition.Parse(Program.WithLabRounds(Program.WithShopRounds(fixture)).Replace("\"version\": 1,", head + extra));
        RunEngine Engine(RunDefinition definition) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { MapRuns = true };

        // ---- The blocks ----
        RunDefinition plain = Def(""), both = Def("\"smithy\": {}, \"camp\": {}, ");
        RunSmithyOptions smithy = both.Remix.Smithy;
        Check(plain.Remix.Smithy == null && plain.Remix.Camp == null && smithy != null && both.Remix.Camp != null && both.Remix.Any, "the smithy and the camp are on only with their blocks");
        Check(smithy.Golden.Currency == RunCurrency.Gold && smithy.Golden.PriceOf("COMMON") == 13 && smithy.Golden.PriceOf("LEGENDARY") == 25 && smithy.Golden.PriceOf("FREE") == 13
            && smithy.Innate.Currency == RunCurrency.Gold && smithy.Innate.PriceOf("EPIC") == 10 && smithy.Lighten.PriceOf(null) == 12 && smithy.GoldenAffixes == 3,
            "the smithy's defaults: gilding by rarity, innate and lighten, all in gold (gilding's old dust prices at 2 dust to 1 gold)");
        RunSmithyOptions priced = Def("\"smithy\": { \"innate\": { \"currency\": \"gold\", \"price\": 4 }, \"golden\": { \"rarity\": { \"EPIC\": 9 } }, \"goldenAffixes\": 2 }, ").Remix.Smithy;
        Check(priced.Innate.Currency == RunCurrency.Gold && priced.Innate.Price == 4 && priced.Golden.PriceOf("EPIC") == 9 && priced.Golden.PriceOf("RARE") == 15 && priced.GoldenAffixes == 2,
            "a smithy block changes only what it names");
        Throws<InvalidDataException>(() => Def("\"smithy\": { \"golde\": {} }, "), "a misspelt smithy key is refused");
        Throws<InvalidDataException>(() => Def("\"smithy\": { \"innate\": { \"currency\": \"gems\" } }, "), "a currency the run has not is refused");
        Throws<InvalidDataException>(() => Def("\"smithy\": { \"golden\": { \"currency\": \"dust\" } }, "), "an older variant's gilding in dust is refused (the run has no dust)");
        Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"smithy\": {}, ")),
            "the smithy needs the shop's block (its jobs are paid in the run's gold)");
        Check(RunDefinition.Parse(Program.WithShopRounds(fixture).Replace("\"version\": 1,", "\"version\": 1, " + Program.ShopBlock + " \"smithy\": {}, ")).Remix.Smithy != null,
            "the smithy needs no lab (gilding is paid in gold)");
        Throws<InvalidDataException>(() => Def("\"camp\": { \"remove\": false, \"heroPower\": false, \"discount\": false }, "), "a camp that offers nothing is refused");
        Check(both.Remix.Camp.Discount && !Def("\"camp\": { \"discount\": false }, ").Remix.Camp.Discount
            && Def("\"camp\": { \"remove\": false, \"heroPower\": false }, ").Remix.Camp.Discount,
            "the camp's Hero Power discount is on by default, off with \"discount\": false, and enough for a camp on its own (remix 8.37)");
        Throws<InvalidDataException>(() => Def("\"camp\": { \"upgrades\": { \"BARD\": \"X\" } }, "), "an upgrade of an unknown class is refused");
        Throws<InvalidDataException>(() => Def("\"map\": { \"optionalRewards\": [\"Smithy\"] }, "), "the smithy is no reward of a fight");
        Check(both.Remix.Camp.Upgrade("MAGE", null) == "AT_132_MAGE" && both.Remix.Camp.Upgrade("MAGE", "DALA_Mage_HP1") == null && both.Remix.Camp.Upgrade("DEMONHUNTER", null) == "HERO_10bp2"
            && both.Remix.Camp.Upgrade("DEATHKNIGHT", null) == "HERO_11bp2" && both.Remix.Camp.Upgrade("NEUTRAL", null) == null,
            "the camp upgrades the basic hero power to its Justicar form, and nothing else");

        // ---- The map ----
        RunEngine off = Engine(plain), on = Engine(both);
        Func<RunMapLayout, string> signature = l => string.Join(";", l.Nodes.Select(n => n.Id + ":" + n.Kind + ":" + n.Row + ":" + n.Boss + ":" + string.Join(",", n.Children)));
        int smithyNodes = 0, campNodes = 0;
        for (long seed = 300; seed < 330; seed++)
        {
            RunState fresh = Settled(on, on.Start("MAGE", "HERO_08", seed));
            Check(fresh.Remix.Smithy && fresh.Remix.Camp && fresh.Remix.MapVersion >= 3, "a new run on the map has the smithy and the camp (seed " + seed + ")");
            RunMapLayout map = on.MapLayout(fresh);
            smithyNodes += map.Nodes.Count(n => n.Kind == RunMapKind.Smithy);
            campNodes += map.Nodes.Count(n => n.Kind == RunMapKind.Camp);
            Check(map.Nodes.Where(n => n.Kind == RunMapKind.Smithy || n.Kind == RunMapKind.Camp).All(n => n.IsVisit && !n.IsFight), "the smithy and the camp are visits");
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
                Check(row.Count() == RunMapLayout.VisitsPerChoice && row.Select(n => n.Kind).Distinct().Count() == row.Count(), "a choice row keeps two visits of different kinds");
            // A run saved before (no flags) keeps its own map on the new definition.
            RunState before = fresh.Clone();
            before.Remix.Smithy = before.Remix.Camp = false;
            Check(signature(on.MapLayout(before)) == signature(off.MapLayout(Settled(off, off.Start("MAGE", "HERO_08", seed)))), "a run started before keeps its map (seed " + seed + ")");
        }
        Check(smithyNodes > 0 && campNodes > 0, "the maps show smithies and camps (" + smithyNodes + " and " + campNodes + " in 30 runs)");
        RunEngine offMap = new RunEngine(RunAdmission.Evaluate(both, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);
        RunState noMap = Settled(offMap, offMap.Start("MAGE", "HERO_08", 340));
        Check(!noMap.Remix.Smithy && !noMap.Remix.Camp, "a run off the map has neither");

        // ---- The smithy ----
        RunState run = Settled(on, on.Start("MAGE", "HERO_08", 350));
        run.Remix.Earn(RunCurrency.Gold, 1000);
        // A copy with one affix to gild, a cheap card to make innate.
        string affixed = run.Deck.First(c => on.Admission.AffixCards.TypeOf(c) == "MINION");
        on.GiveAffix(run, affixed, 0, both.Affixes.Pools["MINION"].Values.SelectMany(a => a).First(a => both.Affixes.Allowed(on.Admission.AffixCards, affixed, new string[0], a)));
        on.OpenVisitForTest(run, RunRewardKind.Smithy);
        Check(on.ShopOpen(run) && on.PlaceOpen(run) && run.Remix.Shop.Place == RunPlaces.Smithy && on.RerollsLeft(run) == 0, "the smithy opens on the run's store, with no reroll");
        Check(on.ShopTabs(run).SequenceEqual(new[] { RunShopTab.Golden, RunShopTab.Innate, RunShopTab.Lighten, RunShopTab.CampDiscount }) && run.Remix.Shop.Tab == RunShopTab.Golden,
            "the smithy shows its four jobs and nothing of the shop or the lab");
        List<RunShopEntry> golden = on.ShopEntries(run, RunShopTab.Golden);
        Check(golden.Count == RunCopies.Kinds(run, on.Admission.Removable(run.Deck)).Count(k => on.Admission.AffixCards.TypeOf(k.Key) != null),
            "one gild per different copy of a minion, spell or weapon");
        RunShopEntry gild = golden.First(e => e.Card == affixed);
        IReadOnlyList<string> shown = RunEngine.EntryAffixes(run, gild);
        Check(RunEngine.EntryGolden(run, gild) && gild.Currency == RunCurrency.Gold && shown.Count == 3 && shown[0] == RunCopies.AffixesOf(run, affixed, gild.Copy)[0]
            && shown.Distinct().Count() == 3, "the gild shows the copy golden, its affix and two rolled ones (" + string.Join(",", shown) + ")");
        Check(RunEngine.EntryAffixes(run, on.ShopEntries(run, RunShopTab.Golden).First(e => e.Card == affixed)).SequenceEqual(shown), "the rolls shown stay the same while the visit lasts");
        int paid = run.Remix.Balance(RunCurrency.Gold);
        on.ShopShow(run, RunShopTab.Golden, golden.IndexOf(gild) / RunShopPages.Size(RunShopTab.Golden));
        on.Buy(run, golden.IndexOf(gild) % RunShopPages.Size(RunShopTab.Golden));
        Check(RunCopies.IsGolden(run, affixed, gild.Copy) && RunCopies.AffixesOf(run, affixed, gild.Copy).SequenceEqual(shown) && run.Remix.Balance(RunCurrency.Gold) == paid - gild.Price,
            "gilding makes the copy golden with what the option showed, for its gold");
        // remix 8.43 (the user: every visit action is unlimited while the gold lasts): the gild stays on offer for the other copies.
        Check(on.ShopTabs(run).Contains(RunShopTab.Golden) && RunPlaces.Done(run.Remix.Shop, RunShopTab.Golden)
            && on.ShopEntries(run, RunShopTab.Golden).All(e => !RunCopies.IsGolden(run, e.Card, e.Copy)) && on.ShopEntries(run, RunShopTab.Golden).Count > 0,
            "after a gild the smithy offers it again, on the copies still plain");
        on.ShopShow(run, RunShopTab.Innate);

        List<RunShopEntry> innate = on.ShopEntries(run, RunShopTab.Innate);
        RunShopEntry mark = innate.OrderBy(e => on.Admission.AffixCards.CostOf(e.Card)).First(e => !RunCopies.IsGolden(run, e.Card, e.Copy));
        Check(RunEngine.EntryAffixes(run, mark).Last() == RunPlaces.Innate, "the innate option shows its mark on the card");
        int gold = run.Remix.Balance(RunCurrency.Gold);
        on.ShopShow(run, RunShopTab.Innate, innate.IndexOf(mark) / RunShopPages.Size(RunShopTab.Innate));
        on.Buy(run, innate.IndexOf(mark) % RunShopPages.Size(RunShopTab.Innate));
        Check(RunCopies.AffixesOf(run, mark.Card, mark.Copy).Contains(RunPlaces.Innate) && run.Remix.Balance(RunCurrency.Gold) == gold - smithy.Innate.Price,
            "the innate job marks the copy, for its gold");
        Check(RunCopies.DeckAffixes(run).Count(a => a.Contains(RunPlaces.Innate)) == 1, "the match gets the mark on that deck position only");

        List<RunShopEntry> lighten = on.ShopEntries(run, RunShopTab.Lighten);
        Check(lighten.All(e => on.Admission.AffixCards.CostOf(e.Card) >= 1), "only a card that costs (1) or more is lightened");
        RunShopEntry light = lighten.OrderByDescending(e => on.Admission.AffixCards.CostOf(e.Card)).First();
        on.ShopShow(run, RunShopTab.Lighten, lighten.IndexOf(light) / RunShopPages.Size(RunShopTab.Lighten));
        on.Buy(run, lighten.IndexOf(light) % RunShopPages.Size(RunShopTab.Lighten));
        EngineCard lightCard = EngineCards.FromId(light.Card);
        var lightHeld = RunCopies.AffixesOf(run, light.Card, light.Copy).ToList();
        Check(lightHeld.Contains(RunPlaces.Lightened) && RunAffixes.EffectiveCost(lightCard, lightHeld) == RunAffixes.EffectiveCost(lightCard, lightHeld.Where(a => a != RunPlaces.Lightened).ToList()) - 1,
            "the lighten job takes (1) off the copy's cost");
        Check(on.ShopOpen(run) && on.ShopTabs(run).SequenceEqual(new[] { RunShopTab.Golden, RunShopTab.Innate, RunShopTab.Lighten, RunShopTab.CampDiscount }),
            "with each job done once the smithy stays open, its jobs on offer while the gold lasts");
        // A second innate mark in the same visit, on another copy, paid again.
        List<RunShopEntry> again = on.ShopEntries(run, RunShopTab.Innate);
        RunShopEntry second = again.First(e => !(e.Card == mark.Card && e.Copy == mark.Copy));
        gold = run.Remix.Balance(RunCurrency.Gold);
        on.ShopShow(run, RunShopTab.Innate, again.IndexOf(second) / RunShopPages.Size(RunShopTab.Innate));
        on.Buy(run, again.IndexOf(second) % RunShopPages.Size(RunShopTab.Innate));
        Check(RunCopies.AffixesOf(run, second.Card, second.Copy).Contains(RunPlaces.Innate) && run.Remix.Balance(RunCurrency.Gold) == gold - smithy.Innate.Price
            && on.ShopEntries(run, RunShopTab.Innate).All(e => !RunCopies.AffixesOf(run, e.Card, e.Copy).Contains(RunPlaces.Innate)),
            "a job a second time in one visit, on another copy, for its gold; a copy takes a mark once");
        on.Skip(run);
        Check(run.Remix.Shop == null || run.Remix.Shop.Place == null, "leaving the smithy closes the visit");
        LightenStacks(on, Settled(on, on.Start("MAGE", "HERO_08", 352)), smithy);

        // The marks never count toward the cap, and the engine plays them.
        RunAffixRules rules = both.Affixes;
        string minion = "CS2_120";
        var three = rules.Pools["MINION"].Values.SelectMany(a => a).Where(a => !RunAffixes.Stacks(a)).Take(4).ToList();
        var full = three.Take(rules.MaxPerCard).ToList();
        Check(!rules.Allowed(RunAffixCards.Engine, minion, full, three[3]) && rules.Allowed(RunAffixCards.Engine, minion, full.Take(rules.MaxPerCard - 1).Concat(RunPlaces.Marks).ToList(), three[3]),
            "the smithy's marks do not count toward the affix cap");
        EngineCard river = EngineCards.FromId(minion);
        EngineCard lightened = RunAffixes.Apply(river, new[] { RunPlaces.Lightened });
        Check(lightened.Cost == river.Cost - 1 && RunAffixes.Apply(river, new[] { RunPlaces.Lightened }, null, true).Cost == river.Cost - 1 && !RunAffixes.IsInnate(lightened),
            "lightened costs (1) less, and a golden copy's \"+\" does not double it");
        EngineCard free = EngineCards.All.First(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c.Cost == 0);
        Check(!RunAffixes.CanTake(free, new string[0], RunPlaces.Lightened) && RunAffixes.CanTake(free, new string[0], RunPlaces.Innate), "a card that costs (0) is not lightened, and can be innate");
        Check(RunAffixes.IsInnate(RunAffixes.Golden(RunAffixes.Apply(river, new[] { RunPlaces.Innate }, null, true))), "a golden copy keeps its innate mark");
        // remix 9.23 (the user: "no me deja hacer lighten a cariel"): a hero card and a location take the marks too, and nothing else.
        foreach (CardType type in new[] { CardType.HERO, CardType.LOCATION })
        {
            EngineCard other = type == CardType.HERO ? EngineCards.FromId("AV_206") : EngineCards.FromId("REV_983");
            Check(other.Type == type, other.Id + " is a " + type);
            Check(RunPlaces.Marks.All(m => RunAffixCards.Engine.CanTake(other.Id, new string[0], m)) && !RunAffixes.CanTake(other, new string[0], "cost-1"), type + " takes the marks, not the affixes");
            EngineCard eased = RunAffixes.Apply(other, new[] { RunPlaces.Lightened, RunPlaces.Lightened });
            Check(eased.Cost == other.Cost - 2 && eased.Type == type && RunAffixes.IsInnate(RunAffixes.Apply(other, new[] { RunPlaces.Innate })), type + " costs (1) less per lightening, and can be innate");
        }

        // ---- Leaving the smithy ----
        RunState leave = Settled(on, on.Start("MAGE", "HERO_08", 351));
        on.OpenVisitForTest(leave, RunRewardKind.Smithy);
        RunState saved = leave.Clone();
        Check(saved.Remix.Shop.Place == RunPlaces.Smithy && saved.Remix.Shop.Jobs == 0, "a copy of the run keeps the smithy's visit");
        on.Skip(leave);
        Check(leave.Remix.Shop == null || leave.Remix.Shop.Place == null && leave.Remix.Shop.Jobs == 0, "leaving the smithy closes the visit");

        // ---- The camp ----
        RunState camp = Settled(on, on.Start("MAGE", "HERO_08", 360));
        // Two cards above the minimum, each a new id (a third copy would merge into a golden one, "tripleMerge").
        foreach (string extra in classCards("MAGE").Where(c => playable(c) && !camp.Deck.Contains(c) && on.Admission.AffixCards.TypeOf(c) == "MINION").Take(2).ToList())
            RunCopies.Add(camp, extra);
        on.OpenVisitForTest(camp, RunRewardKind.Camp);
        Check(on.PlaceOpen(camp) && on.ShopTabs(camp).SequenceEqual(new[] { RunShopTab.CampRemove, RunShopTab.CampPower, RunShopTab.CampDiscount }) && on.RerollsLeft(camp) == 0,
            "the camp shows the removal, the hero power and its discount, with no reroll");
        List<RunShopEntry> cheaper = on.ShopEntries(camp, RunShopTab.CampDiscount);
        Check(cheaper.Count == 1 && cheaper[0].Card == "CS2_034" && cheaper[0].Price == 0 && on.HeroPowerCost(camp) == 2 && on.CampHeroPowerDiscount(camp) == 0,
            "the discount shows the power the fights play (the hero's own, (2)), free");
        List<RunShopEntry> power = on.ShopEntries(camp, RunShopTab.CampPower);
        Check(power.Count == 1 && power[0].Card == "AT_132_MAGE" && power[0].Price == 0 && on.ShopEntries(camp, RunShopTab.CampRemove).All(e => e.Price == 0),
            "the camp's choices are free; the power is the basic one's upgrade");
        on.ShopShow(camp, RunShopTab.CampPower);
        on.Buy(camp, 0);
        Check(camp.Remix.HeroPower == "AT_132_MAGE" && on.NextEncounter(camp).HeroPower == "AT_132_MAGE" && !on.ShopOpen(camp), "upgrading the power is the camp's one choice; the fights play it");
        on.OpenVisitForTest(camp, RunRewardKind.Camp);
        Check(on.ShopTabs(camp).SequenceEqual(new[] { RunShopTab.CampRemove, RunShopTab.CampDiscount }), "an upgraded power upgrades no further");
        Check(on.ShopEntries(camp, RunShopTab.CampDiscount).Single().Card == "AT_132_MAGE", "the discount shows the upgraded power once the run plays it");
        // remix 8.37: the camp's Hero Power discount, (1) per camp, never below (1).
        RunState cheap = camp.Clone();
        on.ShopShow(cheap, RunShopTab.CampDiscount);
        on.Buy(cheap, 0);
        RunEncounter cheapFight = on.NextEncounter(cheap);
        Check(cheap.Remix.HeroPowerDiscount == 1 && on.CampHeroPowerDiscount(cheap) == 1 && cheapFight.HeroPowerDiscount == 1 && !on.ShopOpen(cheap)
            && cheapFight.ToSpec(on.Definition).PlayerHeroPowerDiscount == 1 && on.CampHeroPowerDiscount(camp) == 0,
            "the discount is the camp's one choice; the fights' Hero Power costs (1) less");
        Check(cheap.Clone().Remix.HeroPowerDiscount == 1, "a copy of the run keeps the discount");
        RunState over = cheap.Clone();
        over.Remix.HeroPowerDiscount = 4;
        Check(on.CampHeroPowerDiscount(over) == 1 && on.NextEncounter(over).HeroPowerDiscount == 1, "a discount above the power's cost stops at (1)");
        on.OpenVisitForTest(cheap, RunRewardKind.Camp);
        Check(on.ShopTabs(cheap).SequenceEqual(new[] { RunShopTab.CampRemove }) && !on.CampDiscountOffered(cheap), "a (2) power at (1) is not discounted again: it never goes below (1)");
        RunDefinition noDiscount = Def("\"smithy\": {}, \"camp\": { \"discount\": false }, ");
        RunEngine offDiscount = Engine(noDiscount);
        RunState plainCamp = Settled(offDiscount, offDiscount.Start("MAGE", "HERO_08", 360));
        offDiscount.OpenVisitForTest(plainCamp, RunRewardKind.Camp);
        Check(!offDiscount.ShopTabs(plainCamp).Contains(RunShopTab.CampDiscount) && !offDiscount.CampDiscountOffered(plainCamp), "a camp with \"discount\": false offers none");
        int size = camp.Deck.Count;
        on.Buy(camp, 0);
        Check(camp.Deck.Count == size - 1 && !on.ShopOpen(camp), "a removal is the camp's one choice");
        RunState small = Settled(on, on.Start("MAGE", "HERO_08", 361));
        while (small.Deck.Count > on.Admission.MinimumDeck("MAGE")) RunCopies.Remove(small, small.Deck[0]);
        on.OpenVisitForTest(small, RunRewardKind.Camp);
        Check(on.ShopTabs(small).SequenceEqual(new[] { RunShopTab.CampPower, RunShopTab.CampDiscount }), "a deck at its minimum offers no removal");

        OpeningHand();
        return checks;
    }

    // ---- The engine: the innate cards are dealt first ----
    private static void OpeningHand()
    {
        EngineCard filler = EngineCards.FromId("CS2_120"), other = EngineCards.FromId("CS2_172");
        EngineCard innateRiver = RunAffixes.Apply(filler, new[] { RunPlaces.Innate });
        EngineCard innateRaptor = RunAffixes.Apply(other, new[] { RunPlaces.Innate });
        Game Make(List<EngineCard> p1, List<EngineCard> p2, int seed, bool mulligan = false)
        {
            var game = new Game(new GameConfig {
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player1Deck = p1, Player2Deck = p2,
                StartPlayer = 1, Shuffle = true, SkipMulligan = !mulligan, RandomSeed = seed, History = false, Logging = false,
            });
            game.StartGame();
            return game;
        }
        List<EngineCard> Deck(int innate, EngineCard withMark) =>
            Enumerable.Repeat(filler, 20 - innate).Concat(Enumerable.Repeat(withMark, innate)).ToList();
        bool everyTime = true, alsoSecond = true;
        for (int seed = 1; seed <= 40; seed++)
        {
            Game two = Make(Deck(0, filler).Take(18).Concat(new[] { innateRiver, innateRaptor }).ToList(), Deck(1, innateRaptor), seed);
            everyTime &= two.Player1.HandZone.Count(p => RunAffixes.IsInnate(p.Card)) == 2 && two.Player1.HandZone.Take(3).Count(p => RunAffixes.IsInnate(p.Card)) == 2;
            alsoSecond &= two.Player2.HandZone.Count(p => RunAffixes.IsInnate(p.Card)) == 1 && two.Player2.HandZone.Count == 5;
        }
        Check(everyTime, "the innate cards are in the opening hand, every seed (going first)");
        Check(alsoSecond, "going second too, the Coin besides");
        // More innate cards than slots: the hand is innate cards only, drawn among them.
        var firsts = new HashSet<int>();
        bool allInnate = true, secondFour = true, onTop = true, afterMulligan = true;
        for (int seed = 1; seed <= 40; seed++)
        {
            var many = Enumerable.Repeat(filler, 14).Concat(Enumerable.Range(0, 6).Select(i => i % 2 == 0 ? innateRiver : innateRaptor)).ToList();
            Game game = Make(many, Enumerable.Repeat(filler, 14).Concat(Enumerable.Repeat(innateRaptor, 6)).ToList(), seed);
            allInnate &= game.Player1.HandZone.Take(3).All(p => RunAffixes.IsInnate(p.Card));
            secondFour &= game.Player2.HandZone.Count(p => RunAffixes.IsInnate(p.Card)) == 4;
            firsts.Add(game.Player1.HandZone.Count(p => p.Card.Id == other.Id));
            // remix 9.12: player 1 already drew its first card of the turn, a fourth one; the last two are the next draws.
            onTop &= game.Player1.HandZone.Count(p => RunAffixes.IsInnate(p.Card)) == 4 && game.Player1.DeckZone.TakeLast(2).All(p => RunAffixes.IsInnate(p.Card))
                && game.Player2.DeckZone.TakeLast(2).All(p => RunAffixes.IsInnate(p.Card));
            // Two cards sent back: two more innate ones come, the last is still on top, whatever place the returned ones took.
            Game sent = Make(many, Enumerable.Repeat(filler, 20).ToList(), seed, mulligan: true);
            var back = sent.Player1.HandZone.Take(2).ToList();
            sent.Process(ChooseTask.Mulligan(sent.Player1, sent.Player1.HandZone.Except(back).Select(p => p.Id).ToList()));
            afterMulligan &= sent.Player1.HandZone.Count == 3 && sent.Player1.HandZone.All(p => RunAffixes.IsInnate(p.Card) && !back.Contains(p))
                && RunAffixes.IsInnate(sent.Player1.DeckZone.TopCard.Card) && !back.Contains(sent.Player1.DeckZone.TopCard);
        }
        Check(onTop, "the innate cards with no room in the opening hand are the next draws");
        Check(afterMulligan, "a mulligan deals the next innate cards and leaves the others on top");
        Check(allInnate && secondFour, "with more innate cards than slots, every slot is an innate card (3 going first, 4 going second)");
        Check(firsts.Count > 1, "which innate cards are dealt changes with the draw");
        // The mulligan sends an innate card back like any card: it goes into the deck.
        Game mull = Make(Deck(0, filler).Take(19).Concat(new[] { innateRaptor }).ToList(), Deck(0, filler), 5, mulligan: true);
        IPlayable marked = mull.Player1.HandZone.First(p => RunAffixes.IsInnate(p.Card));
        mull.Process(ChooseTask.Mulligan(mull.Player1, mull.Player1.HandZone.Where(p => p != marked).Select(p => p.Id).ToList()));
        Check(mull.Player1.DeckZone.Contains(marked) && !mull.Player1.HandZone.Contains(marked) && mull.Player1.HandZone.Count == 3,
            "a mulligan sends the innate card back into the deck, and a card comes in its place");
        // A quest marked innate is dealt once, as the quest, and the other innate card still gets its slot. It used to be
        // queued as an innate card as well, dealt a second time from the hand, and the fight could not start.
        EngineCard innateQuest = RunAffixes.Apply(EngineCards.FromId("TLC_513"), new[] { RunPlaces.Innate });
        bool questOnce = true;
        for (int seed = 1; seed <= 20; seed++)
        {
            try
            {
                Game quest = Make(Deck(0, filler).Take(18).Concat(new[] { innateQuest, innateRaptor }).ToList(), Deck(0, filler), seed);
                questOnce &= quest.Player1.HandZone.Count == 4 && quest.Player1.HandZone[0].Card == innateQuest
                    && quest.Player1.HandZone.Take(3).Count(p => RunAffixes.IsInnate(p.Card)) == 2;
            }
            catch (ArgumentException) { questOnce = false; }
        }
        Check(questOnce, "a quest marked innate is dealt once, as the quest, and the other innate card still comes");
    }

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null) engine.Choose(state, 0);
        return state;
    }

    // remix 8.54 (the user): the same copy is lightened again while it costs (1) or more, 3 gold dearer for each earlier time.
    private static void LightenStacks(RunEngine on, RunState run, RunSmithyOptions smithy)
    {
        run.Remix.Earn(RunCurrency.Gold, 1000);
        on.OpenVisitForTest(run, RunRewardKind.Smithy);
        List<RunShopEntry> Entries() => on.ShopEntries(run, RunShopTab.Lighten);
        string card = Entries().OrderByDescending(e => on.Admission.AffixCards.CostOf(e.Card)).First(e => on.Admission.AffixCards.TypeOf(e.Card) == "MINION").Card;
        EngineCard plain = EngineCards.FromId(card);
        // The copy under test: the one lightened so far (copy 0 before the first).
        RunShopEntry Next() => Entries().Where(e => e.Card == card).OrderByDescending(e => RunCopies.Lightened(run, card, e.Copy)).FirstOrDefault();
        var others = Entries().Where(e => e.Card != card).ToDictionary(e => e.Card + "#" + e.Copy, e => e.Price);
        int start = plain.Cost, copy = Next().Copy;
        for (int times = 0; times < start; times++)
        {
            RunShopEntry entry = Next();
            int gold = run.Remix.Balance(RunCurrency.Gold), index = Entries().FindIndex(e => e.Card == entry.Card && e.Copy == entry.Copy);
            Check(entry.Copy == copy && entry.Price == smithy.Lighten.Price + 3 * times && RunEngine.EntryAffixes(run, entry).Count(a => a == RunPlaces.Lightened) == times + 1,
                "lighten number " + (times + 1) + " of a copy costs " + entry.Price + " and shows the mark x" + (times + 1));
            on.ShopShow(run, RunShopTab.Lighten, index / RunShopPages.Size(RunShopTab.Lighten));
            on.Buy(run, index % RunShopPages.Size(RunShopTab.Lighten));
            Check(RunCopies.Lightened(run, card, copy) == times + 1 && run.Remix.Balance(RunCurrency.Gold) == gold - entry.Price
                && RunAffixes.Apply(plain, RunCopies.AffixesOf(run, card, copy)).Cost == start - times - 1, "the fight plays the copy at (" + (start - times - 1) + ")");
        }
        Check(Entries().All(e => e.Card != card || e.Copy != copy), "a copy at (0) is lightened no more");
        Check(others.Count > 0 && others.All(o => Entries().Any(e => e.Card + "#" + e.Copy == o.Key && e.Price == o.Value)), "the other cards' first Lighten keeps its price");
        Check(RunCopies.DeckAffixes(run).Count(a => a.Count(m => m == RunPlaces.Lightened) == start) == RunCopies.Of(run, card).Count, "the match gets every lightening, on every copy of the card only");
        Check(RunCopies.Lightened(run.Clone(), card, copy) == start, "a copy of the run keeps the count");

        // A save from before holds the mark once: 1. A duplicate carries the count, and its next Lighten pays for it.
        string old = Entries().First(e => e.Card != card && e.Copy == 0 && on.Admission.AffixCards.CostOf(e.Card) >= 4).Card;
        Check(RunCopies.Mark(run, old, 0, RunPlaces.Lightened) && RunCopies.Lightened(run, old, 0) == 1
            && Entries().First(e => e.Card == old && e.Copy == 0).Price == smithy.Lighten.Price + 3, "one mark counts as one Lighten");
        RunCopies.Mark(run, old, 0, RunPlaces.Lightened);
        RunCopies.AddCopyOf(run, old, 0);
        Check(Enumerable.Range(0, RunCopies.Of(run, old).Count).Count(i => RunCopies.Lightened(run, old, i) == 2) == 2, "a duplicate is as lightened as its copy");
        // remix 8.78 (the user: "lighten debería afectar a todas las copias"): one option per card and one price, and every copy costs (1) less.
        RunCopies.Mark(run, old, 0, RunPlaces.Lightened);
        var before = Enumerable.Range(0, RunCopies.Of(run, old).Count).Select(i => RunCopies.Lightened(run, old, i)).ToList();
        var takes = before.Select((n, i) => on.Admission.AffixCards.CanTake(old, RunCopies.AffixesOf(run, old, i).ToList(), RunPlaces.Lightened)).ToList();
        if (takes.Any(t => t))
        {
            int most = before.Where((n, i) => takes[i]).Max(), at = Entries().FindIndex(e => e.Card == old), purse = run.Remix.Balance(RunCurrency.Gold);
            Check(Entries().Count(e => e.Card == old) == 1 && Entries()[at].Price == smithy.Lighten.Price + 3 * most, "one Lighten option for the card, priced by its most lightened copy");
            on.ShopShow(run, RunShopTab.Lighten, at / RunShopPages.Size(RunShopTab.Lighten));
            on.Buy(run, at % RunShopPages.Size(RunShopTab.Lighten));
            Check(Enumerable.Range(0, before.Count).All(i => RunCopies.Lightened(run, old, i) == before[i] + (takes[i] ? 1 : 0))
                && run.Remix.Balance(RunCurrency.Gold) == purse - smithy.Lighten.Price - 3 * most, "one Lighten takes (1) off every copy, paid once (" + string.Join(",", before) + " -> " + string.Join(",", Enumerable.Range(0, RunCopies.Of(run, old).Count).Select(i => RunCopies.Lightened(run, old, i))) + " of " + string.Join(",", takes) + "; " + purse + " -> " + run.Remix.Balance(RunCurrency.Gold) + ", " + most + ")");
        }
        Check(takes.Count(t => t) >= 2, "two copies or more took that Lighten");
        Check(!RunCopies.Mark(run, old, 0, RunPlaces.Innate) || !RunCopies.Mark(run, old, 0, RunPlaces.Innate), "innate is still taken once");
        // A triple merge keeps the most lightened copy's count, never the sum.
        var two = new[] { RunPlaces.Lightened, RunPlaces.Lightened };
        Check(RunCopies.GoldenAffixes(new IReadOnlyList<string>[] { new[] { RunPlaces.Lightened }, two, two }, null).Count == 2, "a golden copy is as lightened as the most lightened of the three");
        // Echo stops at (1).
        EngineCard echo = EngineCards.All.FirstOrDefault(c => c.Collectible && c.Implemented && c.Type == CardType.MINION && c.Cost == 3 && c[SabberStoneCore.Enums.GameTag.ECHO] == 1);
        if (echo != null) Check(RunAffixes.CanTake(echo, new[] { RunPlaces.Lightened }, RunPlaces.Lightened) && !RunAffixes.CanTake(echo, two, RunPlaces.Lightened), "an Echo card stops at (1)");
        // A hero card and a location of the deck are offered and marked as any other card (remix 9.23).
        foreach (string id in new[] { "AV_206", "REV_983" })
        {
            Check(on.Admission.CanPlay(id), id + " is a card the run plays");
            RunCopies.Add(run, id);
            foreach (var (tab, mark) in new[] { (RunShopTab.Lighten, RunPlaces.Lightened), (RunShopTab.Innate, RunPlaces.Innate) })
            {
                int at = on.ShopEntries(run, tab).FindIndex(e => e.Card == id);
                Check(at >= 0, id + " can take " + mark + " at the smithy");
                on.ShopShow(run, tab, at / RunShopPages.Size(tab));
                on.Buy(run, at % RunShopPages.Size(tab));
                Check(RunCopies.AffixesOf(run, id, 0).Contains(mark), id + " is marked " + mark);
            }
        }
    }
}
