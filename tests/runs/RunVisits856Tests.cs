using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.56, the map's visits (the user: the offers protect the class's identity; where the player pays and chooses, the archetype is
// pushed as hard as possible), on the shipped Dungeon Run with the remix's archetypes file, classMix 2:1, otherClasses and every
// visit: the visits a new run's map draws and the ones a saved run keeps; the library (other classes' cards, a page per rarity,
// pushed to the archetype, one free reroll of the shown rarity, no card twice); the shop (the class's and neutral cards only, pushed
// too); the smithy's Hero Power discount. Program.Main calls Run.
internal static class RunVisits856Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: visits 8.56: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: visits 8.56: " + message + " (no " + typeof(T).Name + ")");
    }

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static string ClassOf(string id) => Find(id)?.Class.ToString();
    private static bool Dragon(string id) => Find(id)?.Type == CardType.MINION && Find(id).IsRace(Race.DRAGON);
    private static string RarityOf(string id) => RunLabOptions.RarityKey(Find(id).Rarity.ToString());

    private static readonly RunMapKind[] Named = { RunMapKind.Shop, RunMapKind.Library, RunMapKind.Lab, RunMapKind.Smithy };
    private static readonly RunMapKind[] Retired = { RunMapKind.Camp, RunMapKind.Tavern, RunMapKind.Market, RunMapKind.Sanctuary };

    private static RunDefinition Definition(Action<Dictionary<string, object>> change = null) => RunArchetypeTests.Definition(true, root =>
    {
        // remix 8.65: this fixture's classes have few cards, and these checks are of the pages without the offers' bag; the remix-variant
        // suite has the class's archetypes ("follow") and the bag's pages with the whole pool.
        var offers = (Dictionary<string, object>)((Dictionary<string, object>)root["archetypes"])["offers"];
        offers.Remove("follow");
        offers.Remove("bag");
        root["classMix"] = new MiniJSON.JsonNode { { "class", 2L }, { "neutral", 1L } };
        root["classShare"] = 0.66;
        root["otherClasses"] = true;
        root["shop"] = MiniJSON.Json.Deserialize("{ \"gold\": { \"start\": 5 }, \"stock\": { \"cards\": 6, \"affixes\": 0, \"relics\": 0, \"golden\": 0 } }");
        foreach (string block in new[] { "lab", "smithy", "camp", "market", "library", "tavern", "sanctuary" }) root[block] = new MiniJSON.JsonNode();
        root["map"] = MiniJSON.Json.Deserialize("{ \"optionalFights\": false, \"visits\": [\"shop\", \"library\", \"lab\", \"smithy\"] }");
        change?.Invoke(root);
    }, offerRules: true);

    private static void Visits(Dictionary<string, object> root, string json) =>
        ((Dictionary<string, object>)root["map"])["visits"] = ((Dictionary<string, object>)MiniJSON.Json.Deserialize("{ \"v\": " + json + " }"))["v"];

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        RunEngine Engine(RunDefinition d, bool map = false) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true)
            { GoldenCardsOff = true, MapRuns = map };
        RunDefinition definition = Definition();
        Map(Engine(definition, true), Engine(Definition(r => ((Dictionary<string, object>)r["map"]).Remove("visits")), true));
        RunEngine engine = Engine(definition);
        string library = Library(engine);
        string shop = Shop(engine);
        Smithy(engine);
        Console.WriteLine("visits 8.56: " + library + "; " + shop);
        return checks;
    }

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null && state.Status == RunStatus.Active)
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state); else engine.Choose(state, 0);
        return state;
    }

    private static string Signature(RunMapLayout map) => string.Join("|", map.Nodes.Select(n => n.Id + ":" + n.Kind + ":" + n.Boss + ":" + string.Join(",", n.Children)));

    // ---- The map: new runs draw the named visits; a run saved before keeps its nodes, and they open ----
    private static void Map(RunEngine engine, RunEngine before)
    {
        Check(engine.Definition.Remix.Map.Visits.SequenceEqual(Named) && before.Definition.Remix.Map.Visits == null && RunMapLayout.VisitsVersion == 9
            && RunMapLayout.CurrentVersion >= RunMapLayout.VisitsVersion, "\"visits\" names the map's visits; absent, every one the run has");
        Throws<InvalidDataException>(() => Definition(r => Visits(r, "[\"shop\", \"inn\"]")), "an unknown visit is refused");
        Throws<InvalidDataException>(() => Definition(r => Visits(r, "[\"shop\", \"fight\"]")), "a fight is no visit");
        Throws<InvalidDataException>(() => Definition(r => Visits(r, "[\"shop\"]")), "a choice row needs two kinds");
        Throws<InvalidDataException>(() => Definition(r => Visits(r, "[\"shop\", \"shop\"]")), "a visit is named once");
        var seen = new HashSet<RunMapKind>();
        var opened = new HashSet<RunMapKind>();
        for (long seed = 1; seed <= 60; seed++)
        {
            RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = engine.MapLayout(run);
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
                Check(row.Count() == 2 && row.Select(n => n.Kind).Distinct().Count() == 2 && row.All(n => Named.Contains(n.Kind)),
                    "a new run's choice row is two of the four visits (seed " + seed + ": " + string.Join(",", row.Select(n => n.Kind)) + ")");
            foreach (RunMapNode n in map.Nodes.Where(n => n.IsVisit)) seen.Add(n.Kind);

            // The same run saved on layout 8: the map the definition without the list gives it, its old nodes open and the run plays on.
            run.Remix.MapVersion = 8;
            RunState twin = Settled(before, before.Start("MAGE", "HERO_08", seed));
            twin.Remix.MapVersion = 8;
            map = engine.MapLayout(run);
            Check(Signature(map) == Signature(before.MapLayout(twin)), "a run saved on layout 8 keeps its map (seed " + seed + ")");
            if (seed > 25) continue;
            while (run.Status == RunStatus.Active)
            {
                var open = engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => map.ById(p.Key))
                    .OrderBy(n => Retired.Contains(n.Kind) && !opened.Contains(n.Kind) ? 0 : 1).ThenBy(n => n.Id).ToList();
                if (open[0].IsVisit)
                {
                    engine.VisitMapNode(run, open[0].Id);
                    if (Retired.Contains(open[0].Kind))
                    {
                        Check(engine.PlaceOpen(run) && engine.ShopTabs(run).Count > 0 && engine.ShopPage(run).Count > 0, "a saved run's " + open[0].Kind + " opens with something to take");
                        if (open[0].Kind == RunMapKind.Camp)
                        {
                            RunState saved = run.Clone();
                            engine.Buy(saved, 0);
                            Check(!engine.ShopOpen(saved), "the saved camp still gives its one choice");
                        }
                        opened.Add(open[0].Kind);
                    }
                }
                else
                {
                    engine.SelectMapFight(run, open[0].Id);
                    engine.ResolveFight(run, RunFightResult.Won);
                }
                Settled(engine, run);
            }
            Check(run.Status == RunStatus.Won, "and is played to its end (seed " + seed + ")");
        }
        Check(Named.All(seen.Contains) && seen.Count == 4, "the four visits all come up (" + string.Join(",", seen) + ")");
        Check(Retired.All(opened.Contains), "saved runs open the camp, the tavern, the black market and the sanctuary (" + string.Join(",", opened) + ")");
    }

    // A run off the map with the deck, gold and the visit open.
    private static RunState Open(RunEngine engine, string cls, IEnumerable<string> deck, long seed, RunRewardKind visit, Action<RunState> change = null)
    {
        RunState state = engine.Start(cls, "HERO_08", seed);
        state.Deck = deck.ToList();
        state.Copies.Clear();
        RunCopies.Sync(state);
        state.Offer = null;
        state.PendingRewards.Clear();
        state.BossesDefeated = 3;
        state.Remix.Earn(RunCurrency.Gold, 1000);
        change?.Invoke(state);
        engine.OpenVisitForTest(state, visit);
        return state;
    }

    private static List<string> Items(RunState state, RunShopTab tab) => state.Remix.Shop.Items.Where(i => i.Tab == tab).Select(i => i.Card).ToList();

    // The class whose pool holds the most dragons.
    private static string DragonClass(RunEngine engine) => engine.Admission.Classes.OrderByDescending(c => engine.Admission.PickPool(c).Count(Dragon)).First();

    private static List<string> DragonDeck(RunEngine engine, string cls)
    {
        var pool = engine.Admission.PickPool(cls).Where(id => Find(id) != null && !engine.IsLegendary(id)).ToList();
        return pool.Where(Dragon).Take(5).Concat(pool.Where(id => RunArchetypeTests.TagsOf(Find(id)).Count == 0).Take(6)).ToList();
    }

    // ---- The library ----
    private static string Library(RunEngine engine)
    {
        string cls = DragonClass(engine);
        var works = engine.OtherClassPool(cls).SelectMany(p => p.Value).ToList();
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        RunLibraryOptions numbers = engine.Definition.Remix.Places.Library;
        var deck = DragonDeck(engine, cls);
        RunState first = Open(engine, cls, deck, 1, RunRewardKind.Library);
        RunDeckProfile profile = engine.ArchetypeProfile(first);
        Check(profile?.Dominant == "dragon", "the deck builds Dragon (" + cls + ", " + deck.Count(Dragon) + " dragons: " + profile?.Dominant + ")");
        int pushed = 0, places = 0, surprises = 0, visits = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            string at = " (seed " + seed + ")";
            RunState state = Open(engine, cls, deck, seed, RunRewardKind.Library);
            var entries = engine.ShopEntries(state, RunShopTab.Library);
            Check(engine.ShopTabs(state).SequenceEqual(new[] { RunShopTab.Library }) && entries.Select(e => e.Card).Distinct().Count() == entries.Count, "no card twice in a visit" + at);
            Check(entries.All(e => ClassOf(e.Card) != "NEUTRAL" && ClassOf(e.Card) != cls && deckClass.FromAnotherClass(e.Card, cls) && works.Contains(e.Card)),
                "only other classes' cards that work for the run's class" + at);
            Check(entries.All(e => e.Currency == RunCurrency.Gold && e.Price >= numbers.RarityPrice(RarityOf(e.Card))), "the library's price by rarity, plus the card's affixes" + at);

            // A page per rarity, common to legendary, and its buttons lead there.
            var rarities = engine.LabRarities(state, RunShopTab.Library);
            Check(rarities.Select(r => r.Rarity).SequenceEqual(RunLabOptions.Rarities) && rarities.Select(r => r.Page).SequenceEqual(new[] { 0, 1, 2, 3 })
                && rarities.All(r => r.Cards == numbers.PerRarity) && engine.ShopPages(state) == 4, "four pages of " + numbers.PerRarity + ", one per rarity" + at);
            foreach (RunLabRarity rarity in rarities)
            {
                engine.ShopShow(state, RunShopTab.Library, rarity.Page);
                var page = engine.ShopPage(state).Select(e => e.Card).ToList();
                Check(page.Count == 3 && page.All(c => RarityOf(c) == rarity.Rarity), rarity.Rarity + "'s page shows its cards alone" + at);
                var pool = engine.LibraryCards(state).Where(c => RarityOf(c) == rarity.Rarity).ToList();
                int there = pool.Count(profile.InDominantArchetype), on = page.Count(profile.InDominantArchetype);
                Check(on >= Math.Min(2, there), rarity.Rarity + ": most of the page is of the archetype while the pool has it (" + on + " of " + there + ")" + at);
                bool off = pool.Any(c => !profile.InActiveArchetype(c) && !profile.Fits(c));
                int surprise = page.Count(c => !profile.InActiveArchetype(c) && !profile.Fits(c));
                Check(!off || surprise >= 1, rarity.Rarity + ": one card is a surprise" + at);
                pushed += on; places += page.Count; surprises += surprise;
            }
            visits++;
        }

        // The free reroll: every rarity's cards (remix 8.79, the user), none of them shown before, once a visit.
        for (long seed = 1; seed <= 20; seed++)
        {
            RunState state = Open(engine, cls, deck, seed, RunRewardKind.Library);
            int spent = state.Rerolls - state.OfferRerolls;
            engine.ShopShow(state, RunShopTab.Library, 2);
            var was = Items(state, RunShopTab.Library);
            Check(engine.RerollsLeft(state) == 1 && engine.VisitRerolls(state), "the library has one reroll of its own");
            engine.Reroll(state);
            var now = Items(state, RunShopTab.Library);
            Check(now.Select(RarityOf).SequenceEqual(was.Select(RarityOf)) && !now.Any(was.Contains), "a reroll draws every rarity again, with cards not shown yet (seed " + seed + ")");
            Check(engine.ShopPage(state).All(e => RarityOf(e.Card) == "EPIC") && state.Remix.Shop.Page == 2 && engine.RerollsLeft(state) == 0 && state.Rerolls - state.OfferRerolls == spent,
                "the page stays on its rarity, the visit's reroll is used and the run's stay");
        }

        // A purchase: the card joins the deck for its price, its page keeps to its rarity, and the other-class count of the offers stays.
        {
            RunState state = Open(engine, cls, deck, 5, RunRewardKind.Library);
            engine.ShopShow(state, RunShopTab.Library, 1);
            RunShopEntry entry = engine.ShopPage(state)[1];
            int gold = engine.Balance(state), held = engine.OtherClassHeld(state);
            engine.Buy(state, 1);
            Check(state.Deck.Contains(entry.Card) && engine.Balance(state) == gold - entry.Price, "a library card joins the deck for its price");
            Check(held == 0 && engine.OtherClassHeld(state) == 0 && state.Remix.OtherClass.Count == 0, "a card bought here does not count toward the offers' cap of other classes' cards");
            var rarities = engine.LabRarities(state, RunShopTab.Library);
            Check(engine.ShopPage(state).Count == 3 && engine.ShopPage(state)[1].Card != entry.Card && engine.ShopPage(state).All(e => RarityOf(e.Card) == "RARE") && rarities.Select(r => r.Page).SequenceEqual(new[] { 0, 1, 2, 3 }),
                "remix 8.68: a card sold gives its place to another of its rarity");
            var entries = engine.ShopEntries(state, RunShopTab.Library);
            for (int i = 0; i < entries.Count; i++)
            {
                int slot = engine.ShopShowEntry(state, RunShopTab.Library, i);
                Check(engine.ShopPage(state)[slot].Card == entries[i].Card, "an entry's page and its place there (" + i + ")");
            }
            state.Remix.Earn(RunCurrency.Gold, 1000);
            for (int i = 0; i < 12; i++)
            {
                engine.ShopShow(state, RunShopTab.Library, i % 4);
                engine.Buy(state, 0);
            }
            var left = engine.ShopEntries(state, RunShopTab.Library);
            Check(left.Select(e => e.Card).Distinct().Count() == 12 && left.GroupBy(e => RarityOf(e.Card)).All(g => g.Count() == 3), "remix 8.68: twelve bought, and the shelves are still full");
        }

        // The copies' cap, a legendary held and the ignored list.
        {
            var two = works.Where(c => !engine.IsLegendary(c)).Where((c, i) => i % 2 == 0).ToList();
            var legends = works.Where(engine.IsLegendary).Where((c, i) => i % 2 == 0).ToList();
            var rest = works.Where(c => !two.Contains(c) && !legends.Contains(c)).Where((c, i) => i % 3 == 0).ToList();
            for (long seed = 1; seed <= 20; seed++)
            {
                RunState state = Open(engine, cls, two.Concat(two).Concat(legends), seed, RunRewardKind.Library, s =>
                {
                    foreach (string card in rest) s.Remix.Ignored[card] = new RunIgnoredCard { Times = 2 };
                });
                Check(!Items(state, RunShopTab.Library).Any(c => two.Contains(c) || legends.Contains(c) || rest.Contains(c)), "no card past its copies, no legendary held, no card passed over (seed " + seed + ")");
            }
        }

        // Without an archetype: spread over the classes, as before.
        for (long seed = 1; seed <= 20; seed++)
        {
            RunState state = Open(engine, cls, new string[0], seed, RunRewardKind.Library);
            Check(Items(state, RunShopTab.Library).GroupBy(RarityOf).All(g => g.Count() == 3 && g.Select(ClassOf).Distinct().Count() == 3), "a deck that builds nothing gets three classes a page (seed " + seed + ")");
        }
        return cls + " library " + visits + " visits, " + (100 * pushed / places) + " % dragons, " + (100 * surprises / places) + " % surprises";
    }

    // ---- The shop: no other class's card; with an archetype, its neutral cards are the archetype's and most of the counter is ----
    private static string Shop(RunEngine engine)
    {
        string cls = DragonClass(engine);
        var deck = DragonDeck(engine, cls);
        RunDeckProfile profile = engine.ArchetypeProfile(Open(engine, cls, deck, 1, RunRewardKind.Shop));
        int dragons = 0, plain = 0, cards = 0;
        for (long seed = 1; seed <= 60; seed++)
        {
            var sold = Items(Open(engine, cls, deck, seed, RunRewardKind.Shop), RunShopTab.Cards);
            Check(sold.Count == 6 && sold.Distinct().Count() == 6 && sold.All(c => ClassOf(c) == cls || ClassOf(c) == "NEUTRAL"), "six different cards of the class or neutral (seed " + seed + ")");
            Check(sold.Where(c => ClassOf(c) == "NEUTRAL").All(profile.InDominantArchetype), "a neutral card of the counter is of the archetype (seed " + seed + ")");
            Check(sold.Count(profile.InDominantArchetype) >= 4, "four of the six at least are of the archetype (seed " + seed + ": " + sold.Count(profile.InDominantArchetype) + ")");
            dragons += sold.Count(Dragon);
            cards += sold.Count;
            plain += Items(Open(engine, cls, new string[0], seed, RunRewardKind.Shop), RunShopTab.Cards).Count(Dragon);
        }
        Check(dragons > plain * 3, "a Dragon deck sees far more dragons than one that builds nothing (" + dragons + " and " + plain + ")");
        return "shop " + (100 * dragons / cards) + " % dragons (" + (100 * plain / cards) + " % without an archetype)";
    }

    // ---- The smithy: the Hero Power costs (1) less, for gold, never below (1); the engine agrees when the power changes ----
    private static void Smithy(RunEngine engine)
    {
        RunSmithyJob job = engine.Definition.Remix.Smithy.Discount;
        Check(job.Price == 15 && job.Currency == RunCurrency.Gold && RunPlaces.SmithyTabs.Contains(RunShopTab.CampDiscount), "the smithy's discount costs 15 gold");
        Check(Definition(r => r["smithy"] = MiniJSON.Json.Deserialize("{ \"discount\": { \"price\": 9 } }")).Remix.Smithy.Discount.Price == 9, "its price is the block's");
        RunState state = Open(engine, "WARRIOR", engine.Admission.PickPool("WARRIOR").Take(10), 3, RunRewardKind.Smithy);
        RunShopEntry entry = engine.ShopEntries(state, RunShopTab.CampDiscount).Single();
        Check(engine.ShopTabs(state).Contains(RunShopTab.CampDiscount) && entry.Price == 15 && entry.Currency == RunCurrency.Gold && engine.HeroPowerCost(state) == 2, "it shows the run's power with its price");
        RunState poor = Open(engine, "WARRIOR", engine.Admission.PickPool("WARRIOR").Take(10), 3, RunRewardKind.Smithy, s => s.Remix.Wallet[RunCurrency.Gold] = 14);
        Check(engine.Balance(poor) == 14, "a run with 14 gold");
        engine.ShopShow(poor, RunShopTab.CampDiscount);
        Throws<InvalidOperationException>(() => engine.Buy(poor, 0), "it is not given for 14 gold");
        int gold = engine.Balance(state);
        engine.ShopShow(state, RunShopTab.CampDiscount);
        engine.Buy(state, 0);
        Check(state.Remix.HeroPowerDiscount == 1 && engine.Balance(state) == gold - 15 && engine.ShopOpen(state), "it costs 15 gold and the smithy stays open");
        Check(!engine.ShopTabs(state).Contains(RunShopTab.CampDiscount) && engine.ShopEntries(state, RunShopTab.CampDiscount).Count == 0, "a power at (1) is discounted no more: the job is hidden");
        engine.Skip(state);
        engine.OpenVisitForTest(state, RunRewardKind.Smithy);
        Check(!engine.ShopTabs(state).Contains(RunShopTab.CampDiscount), "nor in a later smithy");
        engine.Skip(state);

        // The fight: the class's power at (1), and so the one Galakrond puts in its place (the engine keeps the discount for the player).
        int discount = engine.NextEncounter(state).HeroPowerDiscount;
        Check(discount == 1 && engine.CampHeroPowerDiscount(state) == 1, "the fights get the discount");
        var game = new Game(new GameConfig {
            Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.MAGE, FillDecks = true, StartPlayer = 1, SkipMulligan = true, Shuffle = false,
            RandomSeed = 3, History = false, Logging = false, Player1HeroPowerDiscount = discount,
        });
        game.StartGame();
        var me = game.CurrentPlayer;
        Check(me.Hero.HeroPower.Cost == 1, "the class's power costs (1)");
        EngineCard galakrond = EngineCards.All.First(c => c.Type == CardType.HERO && c.Class == CardClass.WARRIOR && c.Collectible && c.Name.StartsWith("Galakrond", StringComparison.Ordinal));
        string basic = me.Hero.HeroPower.Card.Id;
        me.BaseMana = 10;
        game.Process(PlayCardTask.Any(me, SabberStoneCore.Actions.Generic.DrawCard(me, galakrond)));
        Check(me.Hero.HeroPower.Card.Id != basic && me.Hero.HeroPower.Card.Cost == 2 && me.Hero.HeroPower.Cost == 1, "Galakrond's power, (2) as the class's, costs (1) too: the run's cap and the engine's floor agree");
    }
}
