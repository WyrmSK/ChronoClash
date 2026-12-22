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
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.19, the map's places (plugin/Runs/RunPlaces.cs, RunEnginePlaces.cs): the black market, the forbidden library, the tavern
// and the sanctuary, each a node of the map's choice rows and a visit of the run's store with tabs of its own. Their blocks, the map
// that shows them (new runs only), each place's stock and purchases, the black market's prices (curses, max Health, pacts), the
// sanctuary's blessing on the next fights and the engine's first-minion shield.
// remix 8.56: the library's stock is in RunVisits856Tests.
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunPlacesTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: places: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: places: " + message + " (no " + typeof(T).Name + ")");
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private const string Places = "\"market\": {}, \"library\": {}, \"tavern\": {}, \"sanctuary\": {}, ";

    private static Func<string, bool> playable;

    internal static int Run(Func<string, bool> isPlayable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        playable = isPlayable;
        string fixture = Read("fixtures", "complete-run.json");
        string head = "\"version\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.AffixBlock + " ";
        RunDefinition Def(string extra) => RunDefinition.Parse(Program.WithShopRounds(fixture).Replace("\"version\": 1,", head + extra));
        RunEngine Engine(RunDefinition definition, bool map) => new RunEngine(RunAdmission.Evaluate(definition, isPlayable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { MapRuns = map };

        RunDefinition places = Def(Places), none = Def("");
        Blocks(places, none, Def);
        MapNodes(Engine(places, true), Engine(none, true), Engine(places, false));
        Market(Engine(places, false));
        Tavern(Engine(places, false));
        Sanctuary(Engine(places, false), places);
        FirstMinionShield();
        return checks;
    }

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null) engine.Choose(state, 0);
        return state;
    }

    private static void Leave(RunEngine engine, RunState state)
    {
        while (state.Offer != null && state.Status == RunStatus.Active)
        {
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state);
            else engine.Choose(state, 0);
        }
    }

    // A run off the map, between fights, with gold to spend and the place open.
    private static RunState Open(RunEngine engine, RunRewardKind place, long seed, Action<RunState> before = null)
    {
        RunState state = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
        state.Remix.Earn(RunCurrency.Gold, 100);
        before?.Invoke(state);
        engine.OpenVisitForTest(state, place);
        return state;
    }

    // Buys the first entry of the tab that matches; returns it.
    private static RunShopEntry Buy(RunEngine engine, RunState state, RunShopTab tab, Func<RunShopEntry, bool> match = null)
    {
        var entries = engine.ShopEntries(state, tab);
        int index = entries.FindIndex(e => match == null || match(e));
        if (index < 0) throw new InvalidOperationException("FAIL: places: no entry to buy on " + tab);
        int size = RunShopPages.Size(tab);
        engine.ShopShow(state, tab, index / size);
        RunShopEntry entry = entries[index];
        engine.Buy(state, index % size);
        return entry;
    }

    // The next fight of a copy of the run, its visit left.
    private static RunEncounter Encounter(RunEngine engine, RunState state)
    {
        RunState copy = state.Clone();
        Leave(engine, copy);
        return engine.NextEncounter(copy);
    }

    private static string Signature(RunMapLayout l) => string.Join("|", l.Nodes.Select(n => n.Id + n.Kind.ToString() + n.Boss + string.Join(",", n.Children)));

    private static readonly RunMapKind[] PlaceKinds = { RunMapKind.Market, RunMapKind.Library, RunMapKind.Tavern, RunMapKind.Sanctuary };

    // ---- The blocks ----
    private static void Blocks(RunDefinition places, RunDefinition none, Func<string, RunDefinition> def)
    {
        RunPlaceOptions p = places.Remix.Places;
        Check(p.Any && p.Has("market") && p.Has("library") && p.Has("tavern") && p.Has("sanctuary") && !none.Remix.Places.Any && !none.Remix.Places.Has("market"),
            "a place is on with its block, and none without");
        Check(p.Market.Curses.SequenceEqual(new[] { "LOE_007t" }) && p.Market.MaxCurses == 3 && p.Market.MinHealth == 10 && p.Market.MaxPacts == 1
            && p.Market.CurseCard == 1 && p.Market.HealthCard == 5 && p.Market.PactCard == 1, "the black market's numbers by default");
        Check(p.Library.PerRarity == 3 && p.Library.Affixes == 1 && p.Library.RarityPrice("COMMON") == 5 && p.Library.RarityPrice("RARE") == 7 && p.Library.RarityPrice("EPIC") == 10
            && p.Library.RarityPrice("LEGENDARY") == 20, "the library's numbers by default (its stock: RunVisits856Tests)");
        Check(p.Tavern.Stake == 10 && p.Tavern.Gambler == "EX1_095" && p.Tavern.Trades == 3 && p.Sanctuary.Fights == 3 && p.Sanctuary.Health == 5
            && p.Sanctuary.CardOf("mana") == RunBlessings.Coin && p.Sanctuary.Purify == 10, "the tavern's and the sanctuary's numbers by default");
        RunDefinition tuned = def("\"market\": { \"curses\": [\"LOE_007t\", \"LOE_110t\"], \"maxPacts\": 0, \"healthCard\": 7 }, \"sanctuary\": { \"fights\": 2, \"cards\": { \"shield\": \"CS2_088\" } }, ");
        Check(tuned.Remix.Places.Market.Curses.Count == 2 && tuned.Remix.Places.Market.MaxPacts == 0 && tuned.Remix.Places.Market.HealthCard == 7
            && tuned.Remix.Places.Sanctuary.Fights == 2 && tuned.Remix.Places.Sanctuary.CardOf("shield") == "CS2_088" && tuned.Remix.Places.Sanctuary.CardOf("health") == "CS2_007"
            && !tuned.Remix.Places.Has("library"), "a block changes only what it names");
        Throws<InvalidDataException>(() => def("\"market\": { \"maxCurse\": 2 }, "), "a misspelt key is refused");
        Throws<InvalidDataException>(() => def("\"market\": { \"maxCurses\": 11 }, "), "too many curses are refused");
        Throws<InvalidDataException>(() => def("\"market\": { \"curses\": [] }, "), "a market needs a curse");
        Throws<InvalidDataException>(() => def("\"tavern\": { \"doubleWeight\": 0, \"nothingWeight\": 0, \"goldenWeight\": 0 }, "), "a bet needs an outcome");
        Throws<InvalidDataException>(() => def("\"sanctuary\": { \"cards\": { \"luck\": \"CS2_007\" } }, "), "an unknown blessing is refused");
        Throws<InvalidDataException>(() => def("\"library\": { \"perRarity\": 0 }, "), "a library with no stock is refused");
        Throws<InvalidDataException>(() => def("\"library\": { \"perRarity\": 4 }, "), "a rarity of the library is one page: 3 cards at most");
        Throws<InvalidDataException>(() => def("\"map\": { \"optionalRewards\": [\"Market\"] }, "), "a place is not a reward of a fight");
    }

    // ---- The map ----
    private static void MapNodes(RunEngine engine, RunEngine without, RunEngine offMap)
    {
        RunState started = Settled(engine, engine.Start("MAGE", "HERO_08", 301));
        Check(started.Remix.Places && started.Remix.Map, "a new run on the map gets the places");
        Check(!Settled(without, without.Start("MAGE", "HERO_08", 301)).Remix.Places, "a run without place blocks has none");
        Check(!Settled(offMap, offMap.Start("MAGE", "HERO_08", 301)).Remix.Places, "a run off the map has none");
        var seen = new HashSet<RunMapKind>();
        for (long seed = 300; seed < 340; seed++)
        {
            RunMapLayout layout = engine.MapLayout(Settled(engine, engine.Start("MAGE", "HERO_08", seed)));
            foreach (var row in layout.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
                Check(row.Count() == RunMapLayout.VisitsPerChoice && row.Select(n => n.Kind).Distinct().Count() == row.Count(), "a choice row has two visits of different kinds (seed " + seed + ")");
            foreach (RunMapNode n in layout.Nodes.Where(n => RunMapNode.IsPlace(n.Kind))) seen.Add(n.Kind);
            Check(layout.Nodes.Where(n => RunMapNode.IsPlace(n.Kind)).All(n => n.IsVisit && !n.IsFight && n.Boss == null), "a place is a visit with no boss");
        }
        Check(PlaceKinds.All(seen.Contains), "the four places come up on the maps of new runs");

        // A run saved before the places (no flag) keeps its map: the same nodes as without them.
        RunState old = Settled(engine, engine.Start("MAGE", "HERO_08", 302));
        old.Remix.Places = false;
        Check(Signature(engine.MapLayout(old)) == Signature(without.MapLayout(Settled(without, without.Start("MAGE", "HERO_08", 302)))) && !engine.MapLayout(old).Nodes.Any(n => RunMapNode.IsPlace(n.Kind)),
            "a run saved before the places keeps its map, with none of them");
        Check(Signature(engine.MapLayout(Settled(engine, engine.Start("MAGE", "HERO_08", 302)))) == Signature(engine.MapLayout(Settled(engine, engine.Start("MAGE", "HERO_08", 302)))),
            "the same seed is the same map with places");

        // A walk to a place: its node opens it, and leaving it opens the way on.
        RunState run = null;
        RunMapNode place = null;
        for (long seed = 310; seed < 360 && place == null; seed++)
        {
            run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            for (int step = 0; step < 6 && run.Status == RunStatus.Active && place == null; step++)
            {
                RunMapLayout layout = engine.MapLayout(run);
                var states = engine.MapStates(run);
                var open = layout.Nodes.Where(n => n.Row == run.Remix.MapPath.Count && states[n.Id] == RunMapNodeState.Unlocked).OrderBy(n => n.Id).ToList();
                place = open.FirstOrDefault(n => RunMapNode.IsPlace(n.Kind));
                if (place != null) break;
                RunMapNode fight = open.Where(n => n.IsFight).OrderByDescending(n => n.Children.Any(c => RunMapNode.IsPlace(layout.ById(c).Kind))).FirstOrDefault();
                if (fight == null) { engine.VisitMapNode(run, open[0].Id); Leave(engine, run); continue; }
                engine.SelectMapFight(run, fight.Id);
                engine.ResolveFight(run, RunFightResult.Won);
                Settled(engine, run);
            }
        }
        Check(place != null, "a walk reaches a place");
        engine.VisitMapNode(run, place.Id);
        string id = RunPlaceIds.Of(RunPlaceIds.Reward(place.Kind).Value);
        Check(engine.PlaceOpen(run) && engine.ShopOpen(run) && run.Remix.Shop.Place == id && run.Remix.Shop.NoShop && run.Offer.Kind == RunRewardKind.Shop
            && run.Remix.MapVisits.Contains(place.Id), "a place's node opens the place (" + id + ")");
        Check(engine.ShopTabs(run).Count > 0 && engine.ShopTabs(run).All(t => RunShopTabs.PlaceOf(t) == id), "the place shows its own tabs only");
        Check(engine.RerollsLeft(run) == (id == RunPlaceIds.Library ? 1 : 0), "a place is not rerolled; the library is, once (8.56)");
        engine.Skip(run);
        var after = engine.MapStates(run);
        Check(!engine.PlaceOpen(run) && run.Remix.Shop?.Place == null && engine.MapLayout(run).ById(place.Id).Children.All(c => after[c] == RunMapNodeState.Unlocked),
            "leaving a place closes it and opens the way on");
    }

    // ---- The black market ----
    private static void Market(RunEngine engine)
    {
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        Check(playable("LOE_007t"), "the default curse is a card the engine plays");
        RunState state = Open(engine, RunRewardKind.Market, 401);
        Check(engine.PlaceOpen(state) && state.Remix.Shop.Place == "market", "the black market opens");
        var tabs = engine.ShopTabs(state);
        Check(tabs.SequenceEqual(new[] { RunShopTab.MarketCurse, RunShopTab.MarketBlood, RunShopTab.MarketPact }), "its tabs: curses, blood, pacts");
        Check(engine.ShopEntries(state, RunShopTab.MarketCurse).All(e => e.Currency == RunPlaceCurrency.Curse)
            && engine.ShopEntries(state, RunShopTab.MarketBlood).All(e => e.Currency == RunPlaceCurrency.Health)
            && engine.ShopEntries(state, RunShopTab.MarketPact).All(e => e.Currency == RunPlaceCurrency.Pact), "each tab is paid in its own currency");
        Check(engine.ShopEntries(state, RunShopTab.Cards).Count == 0 && engine.ShopEntries(state, RunShopTab.Relics).Count == 0, "the shop's tabs are not on a place");

        // Its cards: the other classes' (the Warrior's pool here, never a neutral card of it), with affixes.
        var others = engine.OtherClassCards(state);
        Check(others.Count > 0 && others.All(c => deckClass.FromAnotherClass(c, "MAGE")) && !others.Contains("CS2_125") && !others.Contains("EX1_393"),
            "the market's other-class cards are of another class, never neutral");
        var cards = tabs.SelectMany(t => engine.ShopEntries(state, t)).Where(e => e.Choice == RunPlaceChoices.Card).ToList();
        Check(cards.Count >= 3 && cards.All(e => others.Contains(e.Card) || EngineCards.FromId(e.Card).Rarity >= Rarity.EPIC), "every market card is another class's or a strong one");
        Check(cards.Any(e => e.Item.Affixes.Count > 0), "market cards come with affixes");
        Check(tabs.SelectMany(t => engine.ShopEntries(state, t)).Count(e => e.Choice == RunPlaceChoices.Relic) >= 1, "the market sells relics");
        Check(engine.ShopEntries(state, RunShopTab.MarketBlood).Concat(engine.ShopEntries(state, RunShopTab.MarketPact)).Any(e => e.Choice == RunPlaceChoices.Affix && state.Deck.Contains(e.Card)),
            "the market sells upgrades of deck cards");

        // The balances.
        int health = engine.PlayerHealth(state);
        Check(engine.Balance(state, RunPlaceCurrency.Curse) == 3 && engine.Balance(state, RunPlaceCurrency.Pact) == 1 && engine.Balance(state, RunPlaceCurrency.Health) == health - 10,
            "a run can take 3 curses, 1 pact and max Health down to 10");

        // Paid in a curse: the card and the curse join the deck.
        int deck = state.Deck.Count;
        RunShopEntry bought = Buy(engine, state, RunShopTab.MarketCurse, e => e.Choice == RunPlaceChoices.Card);
        Check(state.Deck.Count == deck + 2 && state.Deck.Contains(bought.Card) && engine.Curses(state) == 1 && state.Deck.Count(c => c == "LOE_007t") == 1,
            "a card paid in a curse joins the deck with the curse");
        Check(RunCopies.Of(state, bought.Card).Any(c => c.Affixes.Count == bought.Item.Affixes.Count), "the card keeps its affixes");
        Check(engine.Balance(state, RunPlaceCurrency.Curse) == 2 && engine.IsCurse("LOE_007t") && !engine.IsCurse(bought.Card), "one curse less to take");
        Check(engine.ShopEntries(state, RunShopTab.MarketCurse).All(e => e.Item != bought.Item), "the card sold is gone");

        // Paid in a pact: every boss starts with one more mana crystal.
        int mana = Encounter(engine, state).BossStartingMana;
        Buy(engine, state, RunShopTab.MarketPact);
        Check(state.Remix.Pacts == 1 && Encounter(engine, state).BossStartingMana == Math.Min(10, mana + 1) && engine.Balance(state, RunPlaceCurrency.Pact) == 0,
            "a pact gives every boss one more mana crystal");
        engine.ShopShow(state, RunShopTab.MarketPact);
        Check(engine.ShopEntries(state, RunShopTab.MarketPact).Count == 0 || !engine.CanAfford(state, 0), "one pact a run");

        // Paid in max Health.
        health = engine.PlayerHealth(state);
        RunShopEntry blood = Buy(engine, state, RunShopTab.MarketBlood);
        Check(engine.PlayerHealth(state) == health - blood.Price && state.Remix.Health < 0, "max Health paid is lost for the run");

        // Curses never merge into a golden copy, and the market stops when the deck holds as many as it allows.
        RunCopies.Add(state, "LOE_007t");
        RunCopies.Add(state, "LOE_007t");
        var curseLeft = engine.ShopEntries(state, RunShopTab.MarketCurse);
        Check(engine.Curses(state) == 3 && engine.Balance(state, RunPlaceCurrency.Curse) == 0, "three curses fill the market's room");
        if (curseLeft.Count > 0)
        {
            engine.ShopShow(state, RunShopTab.MarketCurse);
            Check(!engine.CanAfford(state, 0), "a curse price cannot be paid with no room");
            Throws<InvalidOperationException>(() => engine.Buy(state, 0), "and is refused");
        }
        // A purchase merges what it can (RunEngine.Merge): a blood option, with max Health to give.
        state.Remix.Health += 30;
        Buy(engine, state, RunShopTab.MarketBlood, e => e.Price <= engine.Balance(state, RunPlaceCurrency.Health));
        Check(state.Deck.Count(c => c == "LOE_007t") == 3 && !state.Remix.Golden.ContainsKey("LOE_007t"), "curses never merge into a golden copy");

        // Max Health stops at the floor.
        RunState floor = Open(engine, RunRewardKind.Market, 402, s => s.Remix.Health = 10 - engine.PlayerHealth(s));
        Check(engine.PlayerHealth(floor) == 10 && engine.Balance(floor, RunPlaceCurrency.Health) == 0, "at the floor no max Health is left to pay");
        engine.ShopShow(floor, RunShopTab.MarketBlood);
        Throws<InvalidOperationException>(() => engine.Buy(floor, 0), "a max Health price under the floor is refused");
        engine.Skip(floor);
        Check(!engine.PlaceOpen(floor) && floor.Remix.Shop?.Place == null, "leaving the market closes it");
    }

    private static int Rank(string card) => Array.IndexOf(RunLabOptions.Rarities, RunLabOptions.RarityKey(EngineCards.FromId(card).Rarity.ToString()));

    // ---- The tavern ----
    private static void Tavern(RunEngine engine)
    {
        int doubled = 0, lost = 0, won = 0;
        for (long seed = 600; seed < 640; seed++)
        {
            RunState state = Open(engine, RunRewardKind.Tavern, seed, s => { RunCopies.Add(s, "CS2_182"); RunCopies.Add(s, "CS2_182"); });
            var bets = engine.ShopEntries(state, RunShopTab.Gamble);
            Check(bets.Select(b => b.Price).SequenceEqual(new[] { 10, 20 }) && bets.All(b => b.Card == "EX1_095" && b.Currency == RunCurrency.Gold), "the gambler takes the stake or twice it");
            int gold = engine.Balance(state);
            RunShopEntry bet = Buy(engine, state, RunShopTab.Gamble);
            string outcome = bet.Item.Target;
            if (outcome == RunEventChoices.Double) { doubled++; Check(engine.Balance(state) == gold + 10, "a won bet pays the stake doubled"); }
            else
            {
                Check(engine.Balance(state) == gold - 10, "a lost bet keeps the stake");
                // remix 8.39: the third outcome is a card for the deck (rare or better, of the class or neutral), never a golden one.
                if (outcome == RunEventChoices.Prize)
                {
                    won++;
                    Check(state.Deck.Contains(bet.Item.Affix) && engine.Admission.PickPool("MAGE").Contains(bet.Item.Affix) && Rank(bet.Item.Affix) >= 1
                        && !state.Remix.Golden.ContainsKey(bet.Item.Affix), "the card outcome puts a rare or better card of the class's pool in the deck");
                }
                else { lost++; Check(outcome == RunEventChoices.Nothing, "the bet's outcomes: double, nothing or a card"); }
            }
            // remix 8.43 (the user: every visit action is unlimited while the gold lasts): the other bet stays on offer.
            var left = engine.ShopEntries(state, RunShopTab.Gamble);
            Check(left.Count == 1 && left[0].Item != bet.Item && left[0].Price == 20, "the other bet stays on offer, each bet once");
            if (seed > 602) continue;

            // Trades: a deck card for one of its cost and a higher rarity of the class's pool.
            RunState trades = Open(engine, RunRewardKind.Tavern, seed);
            var offers = engine.ShopEntries(trades, RunShopTab.Trade);
            Check(offers.Count <= 3 && offers.All(e => trades.Deck.Contains(e.Item.Target) && EngineCards.FromId(e.Card).Cost == EngineCards.FromId(e.Item.Target).Cost
                && Rank(e.Card) > Rank(e.Item.Target) && engine.Admission.PickPool("MAGE").Contains(e.Card) && e.Price == 6),
                "a trade is a deck card for one of its cost and a higher rarity, for 6 gold");
            if (offers.Count > 0)
            {
                int had = trades.Deck.Count(c => c == offers[0].Item.Target), got = trades.Deck.Count(c => c == offers[0].Card), cash = engine.Balance(trades);
                Buy(engine, trades, RunShopTab.Trade);
                Check(trades.Deck.Count(c => c == offers[0].Item.Target) == had - 1 && trades.Deck.Count(c => c == offers[0].Card) == got + 1 && engine.Balance(trades) == cash - 6,
                    "a trade swaps the cards");
            }
            // The stranger: max Health, or an affix for a deck card.
            int health = engine.PlayerHealth(trades);
            Buy(engine, trades, RunShopTab.Stranger, e => e.Choice == RunPlaceChoices.Health);
            Check(engine.PlayerHealth(trades) == health + 4, "the innkeeper sells 4 max Health");
            Check(engine.ShopEntries(trades, RunShopTab.Stranger).Where(e => e.Choice == RunPlaceChoices.Affix).All(e => trades.Deck.Contains(e.Card) && e.Item.Affix != null && e.Price > 0),
                "the stranger's affixes are for deck cards");
        }
        Check(doubled > 0 && lost > 0 && won > 0, "bets are won and lost (" + doubled + " doubled, " + lost + " lost, " + won + " cards)");
    }

    // ---- The sanctuary ----
    private static void Sanctuary(RunEngine engine, RunDefinition definition)
    {
        RunState state = Open(engine, RunRewardKind.Sanctuary, 701);
        var blessings = engine.ShopEntries(state, RunShopTab.Blessing);
        Check(blessings.Select(b => b.Item.Target).SequenceEqual(RunBlessings.All) && blessings.All(b => b.Price == 0) && blessings.Select(b => b.Card).SequenceEqual(new[] { "CS2_007", "GAME_005", "EX1_008" }),
            "three blessings, free");
        Buy(engine, state, RunShopTab.Blessing, e => e.Item.Target == RunBlessings.Shield);
        Check(state.Remix.Blessing == RunBlessings.Shield && state.Remix.BlessingFights == 3 && engine.Blessing(state) == RunBlessings.Shield && engine.ShopEntries(state, RunShopTab.Blessing).Count == 0,
            "one blessing a visit, for 3 fights");
        Leave(engine, state);
        RunEncounter shield = engine.NextEncounter(state);
        EncounterSpec spec = shield.ToSpec(definition);
        Check(shield.Blessing == RunBlessings.Shield && spec.PlayerFirstMinionShield && (spec.PlayerHand == null || !spec.PlayerHand.Contains(RunBlessings.Coin)), "the shield blessing reaches the fight");

        // The countdown: each won fight uses one, and the third ends it.
        for (int fight = 1; fight <= 3; fight++)
        {
            engine.ResolveFight(state, RunFightResult.Won);
            Leave(engine, state);
            Check(fight < 3 ? state.Remix.BlessingFights == 3 - fight && engine.Blessing(state) == RunBlessings.Shield : state.Remix.Blessing == null && engine.Blessing(state) == null,
                "a won fight uses one of the blessing's fights (" + fight + ")");
        }
        Check(!engine.NextEncounter(state).ToSpec(definition).PlayerFirstMinionShield, "the blessing is gone after its fights");

        // Health and mana.
        RunState mana = Open(engine, RunRewardKind.Sanctuary, 702);
        int health = engine.PlayerHealth(mana);
        Buy(engine, mana, RunShopTab.Blessing, e => e.Item.Target == RunBlessings.Mana);
        Leave(engine, mana);
        EncounterSpec manaSpec = engine.NextEncounter(mana).ToSpec(definition);
        Check(manaSpec.PlayerHand != null && manaSpec.PlayerHand.Count(c => c == RunBlessings.Coin) == 1 && !manaSpec.PlayerFirstMinionShield && engine.PlayerHealth(mana) == health,
            "the mana blessing puts The Coin in the opening hand");
        RunState hp = Open(engine, RunRewardKind.Sanctuary, 703);
        health = engine.PlayerHealth(hp);
        Buy(engine, hp, RunShopTab.Blessing, e => e.Item.Target == RunBlessings.Health);
        Check(engine.PlayerHealth(hp) == health + 5 && Encounter(engine, hp).PlayerHealth == health + 5, "the health blessing adds 5 Health to the fights");
        Check(engine.Balance(hp, RunPlaceCurrency.Health) == health - 10, "the blessing's Health cannot be paid at the black market");

        // Purify: a curse leaves the deck.
        RunState cursed = Open(engine, RunRewardKind.Sanctuary, 704, s => { RunCopies.Add(s, "LOE_007t"); RunCopies.Add(s, "LOE_007t"); });
        var purify = engine.ShopEntries(cursed, RunShopTab.Purify);
        Check(purify.Count >= 1 && purify.All(e => e.Card == "LOE_007t" && e.Price == 10), "the sanctuary lists the deck's curses to purify, for 10 gold");
        int gold = engine.Balance(cursed);
        Buy(engine, cursed, RunShopTab.Purify);
        Check(engine.Curses(cursed) == 1 && engine.Balance(cursed) == gold - 10, "purifying takes one curse out");
        Check(engine.ShopEntries(Open(engine, RunRewardKind.Sanctuary, 705), RunShopTab.Purify).Count == 0, "with no curse there is nothing to purify");

        // Transfer: an affix of a sacrificed copy moves to another deck card (never a treasure: the fixture's Yeti is one).
        RunState moving = Open(engine, RunRewardKind.Sanctuary, 706, s =>
        {
            RunCopies.Add(s, "EX1_608");
            foreach (RunCopy c in RunCopies.Of(s, "CS2_117")) c.Affixes.Clear();
            RunCopies.Of(s, "CS2_117")[0].Affixes.Add("taunt");
        });
        var transfers = engine.ShopEntries(moving, RunShopTab.Transfer);
        Check(transfers.Count >= 1 && transfers.All(e => e.Price == 6 && moving.Deck.Contains(e.Card) && moving.Deck.Contains(e.Item.Target) && e.Card != e.Item.Target),
            "the sanctuary offers transfers between deck cards, for 6 gold");
        RunShopEntry move = transfers.FirstOrDefault(e => e.Item.Target == "CS2_117" && e.Item.Affix == "taunt");
        Check(move != null, "the taunt on the Farseer can move");
        int farseers = moving.Deck.Count(c => c == "CS2_117"), size = moving.Deck.Count;
        Buy(engine, moving, RunShopTab.Transfer, e => e.Item == move.Item);
        Check(moving.Deck.Count(c => c == "CS2_117") == farseers - 1 && moving.Deck.Count == size - 1 && RunCopies.Of(moving, move.Card).Any(c => c.Affixes.Contains("taunt")),
            "the source copy is sacrificed and its affix joins the other card");
        RunState small = Open(engine, RunRewardKind.Sanctuary, 707, s => { RunCopies.Of(s, "CS2_117")[0].Affixes.Clear(); RunCopies.Of(s, "CS2_117")[0].Affixes.Add("taunt"); });
        Check(engine.ShopEntries(small, RunShopTab.Transfer).Count == 0, "no transfer takes the deck under its start size");
    }

    // ---- The engine: Divine Shield on the first minion played ----
    private static void FirstMinionShield()
    {
        foreach (bool on in new[] { true, false })
        {
            var game = new Game(new GameConfig {
                StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
                Player1Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList(),
                Player2Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList(),
                Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 19, SkipCoin = true,
                Player1FirstMinionShield = on,
            });
            game.StartGame();
            Controller p = game.Player1;
            p.BaseMana = 10; p.UsedMana = 0;
            IPlayable first = Generic.DrawCard(p, EngineCards.FromId("CS2_120"));
            IPlayable second = Generic.DrawCard(p, EngineCards.FromId("CS2_120"));
            game.Process(PlayCardTask.Minion(p, first));
            game.Process(PlayCardTask.Minion(p, second));
            Check(((Minion)first).HasDivineShield == on && !((Minion)second).HasDivineShield, "the shield blessing shields the first minion only (" + on + ")");
            Check(!BossRules.IsInternalTag(GameTag.DIVINE_SHIELD) && BossRules.IsInternalTag((GameTag)34704), "the blessing's tag (34704) is internal, never sent to the client");
            // The enemy's minions never take it.
            game.Process(EndTurnTask.Any(p));
            Controller boss = game.Player2;
            boss.BaseMana = 10; boss.UsedMana = 0;
            IPlayable enemy = Generic.DrawCard(boss, EngineCards.FromId("CS2_120"));
            game.Process(PlayCardTask.Minion(boss, enemy));
            Check(!((Minion)enemy).HasDivineShield, "the boss's minion takes no shield");
        }
    }
}
