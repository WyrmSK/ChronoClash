using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.32 (the user: "Las cartas doradas las vamos a sacar; eso quiere decir que no puede haber duplicados de LEGENDARIOS en
// las ofertas", and "las legendarias tampoco se podrían duplicar"): the option that turns the run's golden cards off
// (RunEngine.GoldenCardsOff, the plugin's [Remix] GoldenCards). Off: no card becomes golden (no triple merge, golden shop card,
// smithy gilding or golden gamble), no challenge asks for one, and a legendary
// is unique in the run deck: no offer, store, event, place, duplicate or fight addition brings a second copy (MayAddCopy).
// On (the engine's default): the run as before. Program.Main calls Run and adds the checks to its count.
internal static class RunGoldenOffTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: golden off: " + message);
        checks++;
    }

    private static string Read(params string[] parts) => File.ReadAllText(Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray()));

    private static readonly Dictionary<string, string> ClassHero = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "WARRIOR", "HERO_01" }, { "SHAMAN", "HERO_02" }, { "ROGUE", "HERO_03" }, { "PALADIN", "HERO_04" }, { "HUNTER", "HERO_05" },
        { "DRUID", "HERO_06" }, { "WARLOCK", "HERO_07" }, { "MAGE", "HERO_08" }, { "PRIEST", "HERO_09" } };

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        Rules(playable, labelled, classCards);
        Sweep(playable, labelled, classCards);
        return checks;
    }

    // ---- The rules one by one, on the test fixture ----
    private static void Rules(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        string fixture = Program.WithLabRounds(Program.WithShopRounds(Read("fixtures", "complete-run.json"))).Replace(
            "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"]",
            "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_179\", \"CS2_119\", \"CS2_118\"]");
        const string challenges = "\"challenges\": { \"offer\": 3, \"list\": [ { \"id\": \"lean-deck\", \"card\": \"DAL_366t1\", \"atWin\": 5, \"deckAtMost\": 15 }, "
            + "{ \"id\": \"golden-pair\", \"card\": \"DAL_366t3\", \"byWin\": 6, \"goldenAtLeast\": 1 } ] }, ";
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " " + Program.LabBlock + " "
            + challenges + "\"smithy\": {}, ";
        RunDefinition definition = RunDefinition.Parse(fixture.Replace("\"version\": 1,", head));
        RunEngine Engine(bool goldenOff) => new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { GoldenCardsOff = goldenOff };
        RunEngine on = Engine(false), off = Engine(true);
        Check(!new RunEngine(on.Admission, allowIncomplete: true).GoldenCardsOff, "the engine makes golden cards unless it is told not to");

        // The challenges: never one that asks for a golden card.
        bool onGolden = false;
        for (long seed = 1; seed <= 10; seed++)
        {
            RunState a = on.Start("MAGE", "HERO_08", seed), b = off.Start("MAGE", "HERO_08", seed);
            onGolden |= a.Offer?.Kind == RunRewardKind.Challenge && a.Offer.Options.Any(o => o.Cards[0] == "DAL_366t3");
            Check(b.Offer?.Kind != RunRewardKind.Challenge || b.Offer.Options.All(o => o.Cards[0] != "DAL_366t3"), "no golden challenge is offered (seed " + seed + ")");
        }
        Check(onGolden, "with golden cards the golden challenge is offered");

        // Cards to play with: a legendary minion and a plain minion of the Mage's, out of its start deck.
        var cards = off.Admission.AffixCards;
        var start = definition.ClassStart("MAGE").Deck;
        var mage = off.Admission.PickPool("MAGE").Concat(classCards("MAGE")).Distinct().ToList();
        string legendary = mage.First(c => off.IsLegendary(c) && cards.TypeOf(c) == "MINION" && playable(c) && !start.Contains(c));
        string plain = mage.First(c => !off.IsLegendary(c) && cards.TypeOf(c) == "MINION" && playable(c) && !start.Contains(c));
        Check(off.IsLegendary(legendary) && !off.IsLegendary(plain), "the rarity comes from the card answers");

        RunState Settled(RunEngine engine, long seed)
        {
            RunState state = engine.Start("MAGE", "HERO_08", seed);
            while (state.Offer != null) { if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state); else engine.Choose(state, 0); }
            return state;
        }

        // The triple merge: three plain copies stay three plain copies.
        foreach (bool goldenOff in new[] { false, true })
        {
            RunEngine engine = goldenOff ? off : on;
            RunState state = Settled(engine, 7);
            engine.ResolveFight(state, RunFightResult.Won, new[] { plain, plain, plain });
            Check(goldenOff ? RunCopies.Of(state, plain).Count == 3 && state.Remix.Golden.Count == 0 && !RunCopies.DeckGolden(state).Contains(true)
                : RunCopies.Of(state, plain).Count == 1 && RunCopies.Of(state, plain)[0].Golden,
                goldenOff ? "without golden cards three copies do not merge" : "with golden cards three copies merge into a golden one");
        }

        // The fight's "add it to your Dungeon Deck": never a second copy of a legendary.
        RunState fought = Settled(off, 8);
        off.ResolveFight(fought, RunFightResult.Won, new[] { legendary, legendary, plain });
        Check(fought.Deck.Count(c => c == legendary) == 1 && fought.Deck.Contains(plain), "a fight adds one copy of a legendary at most");
        fought = Settled(on, 8);
        on.ResolveFight(fought, RunFightResult.Won, new[] { legendary, legendary });
        Check(fought.Deck.Count(c => c == legendary) == 2, "with golden cards a fight adds every copy it made");

        // The rule itself, and the lab's duplicate.
        RunState lab = Settled(off, 9);
        RunCopies.Add(lab, legendary);
        RunCopies.Add(lab, plain);
        Check(!off.MayAddCopy(lab, legendary) && off.MayAddCopy(lab, plain) && on.MayAddCopy(lab, legendary), "a legendary the deck holds may not join again");
        Check(off.MayAddCopy(Settled(off, 9), legendary) && !off.MayAddCopy(Settled(off, 9), legendary, new[] { legendary }),
            "a legendary the deck lacks may join once, never twice in one option");
        Check(!off.CanDuplicate(lab, legendary) && off.CanDuplicate(lab, plain) && on.CanDuplicate(lab, legendary), "the lab never duplicates a legendary");
        Check(off.Addable(lab, new List<string> { legendary, plain }).SequenceEqual(new[] { plain }), "a pool loses the legendaries the deck holds");

        // The shop and the lab on one visit: no golden card, no entry that brings a legendary back, no Duplicate of one.
        foreach (bool goldenOff in new[] { false, true })
        {
            RunEngine engine = goldenOff ? off : on;
            RunState state = Settled(engine, 11);
            RunCopies.Add(state, legendary);
            state.Remix.Earn(RunCurrency.Gold, 500);
            state.Remix.Earn(RunCurrency.Gold, 500);
            engine.OpenVisitForTest(state, RunRewardKind.Shop);
            state.Remix.Shop.Lab = true;
            // A stock drawn before the deck took the legendary (or a save): its card and craft entries for it are gone.
            state.Remix.Shop.Items.Add(new RunShopItem { Tab = RunShopTab.Cards, Card = legendary, Golden = true, Price = 1 });
            state.Remix.Shop.Items.Add(new RunShopItem { Tab = RunShopTab.Craft, Card = legendary, Currency = RunCurrency.Gold, Price = 1 });
            var entries = engine.ShopTabs(state).SelectMany(t => engine.ShopEntries(state, t)).ToList();
            bool brings = entries.Any(e => e.Card == legendary && (e.Tab == RunShopTab.Cards || e.Tab == RunShopTab.Craft || e.Tab == RunShopTab.Duplicate));
            Check(goldenOff ? !brings : brings, goldenOff ? "the store hides every entry that brings the legendary back" : "with golden cards the store sells it again");
            if (!goldenOff) continue;
            Check(state.Remix.Shop.Items.Where(i => i.Tab == RunShopTab.Cards).All(i => !i.Golden || i.Card == legendary), "the shop draws no golden card");
            // A golden item saved before: bought plain.
            var savedGolden = new RunShopItem { Tab = RunShopTab.Cards, Card = plain, Golden = true, Price = 1 };
            state.Remix.Shop.Items.Insert(0, savedGolden);
            engine.ShopShow(state, RunShopTab.Cards);
            int at = engine.ShopPage(state).FindIndex(e => e.Item == savedGolden);
            engine.Buy(state, at);
            Check(RunCopies.Of(state, plain).All(c => !c.Golden), "a golden card a save still sells comes plain");
        }

        // The smithy: no Gild tab.
        foreach (bool goldenOff in new[] { false, true })
        {
            RunEngine engine = goldenOff ? off : on;
            RunState state = Settled(engine, 12);
            state.Remix.Earn(RunCurrency.Gold, 500);
            state.Remix.Earn(RunCurrency.Gold, 500);
            engine.OpenVisitForTest(state, RunRewardKind.Smithy);
            var tabs = engine.ShopTabs(state);
            Check(goldenOff ? !tabs.Contains(RunShopTab.Golden) && tabs.Contains(RunShopTab.Innate) && engine.ShopEntries(state, RunShopTab.Golden).Count == 0
                : tabs.Contains(RunShopTab.Golden), goldenOff ? "the smithy shows no Gild job, its others stay" : "with golden cards the smithy gilds");
        }

        // A saved run with a golden copy: it stays golden until the run ends, and plays so.
        RunState saved = Settled(on, 13);
        RunCopies.Add(saved, plain);
        Check(RunCopies.Gild(saved, plain), "the save holds a golden copy");
        RunState loaded = saved.Clone();
        RunEncounter encounter = off.NextEncounter(loaded);
        int position = loaded.Deck.IndexOf(plain);
        Check(encounter.DeckGolden[position] && encounter.Golden != null && encounter.Golden[plain] == 1, "a golden copy a run already holds stays golden");
        off.ResolveFight(loaded, RunFightResult.Won);
        Check(RunCopies.IsGolden(loaded, plain, 0), "and it keeps it through the run");
    }

    // ---- Whole runs of every class: no golden card, no second copy of a legendary, anywhere ----
    private sealed class Totals
    {
        public int Runs, Offers, Entries, Buys, Duplicates, LegendariesTaken, Golden, Doubled;
    }

    private static void Sweep(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        // The shipped Dungeon Run (nine classes, its bundles), drafted from scratch, every reward kind that brings cards each round,
        // a shop that makes every minion golden, the lab, the events at every win, the smithy, the black market and the tavern.
        string loot = System.Text.RegularExpressions.Regex.Replace(Read("data", "runs", "loot-v1.json"), "(\"rewards\": \\[)([^\\]]+)\\]",
            m => m.Groups[1].Value + m.Groups[2].Value + ", \"lootPick\", \"cardPick\", \"shop\", \"lab\"]");
        string head = "\"version\": 1, \"draftStart\": 10, \"rerollsPerOffer\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " "
            + Program.ShopBlock.Replace("\"golden\": 10", "\"golden\": 100") + " " + Program.LabBlock + " "
            + "\"events\": { \"chance\": 100 }, \"smithy\": {}, \"market\": {}, \"tavern\": {}, ";
        RunDefinition definition = RunDefinition.Parse(loot.Replace("\"version\": 1,", head));
        RunAdmission admission = RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine);
        var on = new RunEngine(admission, allowIncomplete: true);
        var off = new RunEngine(admission, allowIncomplete: true) { GoldenCardsOff = true };
        Check(definition.Classes.Count == 9, "the sweep plays all nine classes");
        Totals onTotals = new Totals(), offTotals = new Totals();
        foreach (string cls in definition.Classes.Select(c => c.Class))
            for (long seed = 1; seed <= 3; seed++)
            {
                // With golden cards one run per class shows what the rule keeps out.
                if (seed == 1) Play(on, cls, seed, onTotals, false);
                Play(off, cls, seed, offTotals, true);
            }
        Check(onTotals.Doubled > 0 && onTotals.Golden > 0, "with golden cards the same runs make golden cards (" + onTotals.Golden + ") and repeat legendaries (" + onTotals.Doubled + ")");
        Check(offTotals.Runs == 27 && offTotals.Offers > 1000 && offTotals.Entries > 1000 && offTotals.Buys > 200 && offTotals.LegendariesTaken > 50 && offTotals.Duplicates > 20,
            "without golden cards the runs went through " + offTotals.Offers + " offers, " + offTotals.Entries + " store entries, " + offTotals.Buys + " purchases, "
            + offTotals.Duplicates + " duplicates and took " + offTotals.LegendariesTaken + " legendaries");
        Console.WriteLine("golden off 8.32: 27 runs of 9 classes, " + offTotals.Offers + " offers, " + offTotals.Entries + " store entries, " + offTotals.Buys
            + " purchases (" + offTotals.Duplicates + " duplicates), " + offTotals.LegendariesTaken + " legendaries taken, none twice and none golden; on, " + onTotals.Golden + " golden copies and "
            + onTotals.Doubled + " repeated legendaries");
    }

    // The card an entry brings to the deck, written out apart from the engine's own (RunEngine.AddedCard), or null.
    private static string Brings(RunShopEntry e)
    {
        switch (e.Tab)
        {
            case RunShopTab.Cards: case RunShopTab.Craft: case RunShopTab.Affixes: case RunShopTab.Duplicate: return e.Card;
        }
        if (e.Choice == RunEventChoices.Card || e.Choice == RunEventChoices.Swap || e.Choice == RunEventChoices.Duplicate) return e.Item?.Card ?? e.Card;
        if (e.Choice == RunEventChoices.Transform || e.Choice == RunEventChoices.Relic) return e.Item?.Target;
        if (e.Choice == RunPlaceChoices.Trade) return e.Item?.Card;
        return null;
    }

    private static void Play(RunEngine engine, string cls, long seed, Totals totals, bool off)
    {
        string where = cls + " seed " + seed;
        bool Legendary(string card) => engine.IsLegendary(card);
        RunState run = engine.Start(cls, ClassHero[cls], seed);
        totals.Runs++;
        void Invariants(string step)
        {
            var doubled = run.Deck.Where(Legendary).GroupBy(c => c).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            int golden = RunCopies.DeckGolden(run).Count(g => g);
            if (!off) { totals.Doubled += doubled.Count; totals.Golden += golden; return; }
            Check(doubled.Count == 0, "no legendary twice in the deck (" + where + ", " + step + ": " + string.Join(",", doubled) + ")");
            Check(golden == 0 && run.Remix.Golden.Count == 0, "no golden copy in the deck (" + where + ", " + step + ")");
        }
        // A store visit: every entry checked, then the ones that bring cards bought (legendaries first) while they can be.
        void Visit(string what)
        {
            for (int buys = 0; buys < 8 && engine.ShopOpen(run); buys++)
            {
                RunShopEntry pick = null;
                int pickAt = -1;
                foreach (RunShopTab tab in engine.ShopTabs(run))
                {
                    List<RunShopEntry> entries = engine.ShopEntries(run, tab);
                    for (int i = 0; i < entries.Count; i++)
                    {
                        RunShopEntry e = entries[i];
                        string card = Brings(e);
                        if (off)
                        {
                            totals.Entries++;
                            Check(card == null || !Legendary(card) || !run.Deck.Contains(card), what + " brings a legendary the deck holds (" + where + ", " + tab + " " + card + ")");
                            Check(tab != RunShopTab.Golden && !RunEngine.EntryGolden(run, e), what + " offers nothing golden (" + where + ", " + tab + ")");
                            Check(tab != RunShopTab.Duplicate && e.Choice != RunEventChoices.Duplicate || !Legendary(e.Card), what + " never duplicates a legendary (" + where + ")");
                        }
                        if (card == null && tab != RunShopTab.Golden && e.Choice != RunEventChoices.Gamble) continue;
                        if (!e.Earn && engine.Balance(run, e.Currency) < e.Price) continue;
                        bool better = pick == null || card != null && Legendary(card) && !(Brings(pick) is string had && Legendary(had));
                        if (better) { pick = e; pickAt = i; }
                    }
                }
                if (pick == null) break;
                // The entries of a tab are rebuilt the same from the run, so the pick keeps its index.
                int index = pickAt;
                int place = engine.ShopShowEntry(run, pick.Tab, index);
                bool legendary = Brings(pick) is string brought && Legendary(brought);
                if (pick.Tab == RunShopTab.Duplicate || pick.Choice == RunEventChoices.Duplicate) totals.Duplicates++;
                engine.Buy(run, place);
                totals.Buys++;
                if (legendary) totals.LegendariesTaken++;
                Invariants(what + " " + pick.Tab);
            }
            if (engine.ShopOpen(run)) engine.Skip(run);
        }
        for (int guard = 0; guard < 600 && run.Status == RunStatus.Active; guard++)
        {
            Invariants("step " + guard);
            if (run.Offer == null)
            {
                run.Remix.Earn(RunCurrency.Gold, 200);
                run.Remix.Earn(RunCurrency.Gold, 200);
                foreach (RunRewardKind kind in new[] { RunRewardKind.Smithy, RunRewardKind.Market, RunRewardKind.Tavern })
                {
                    engine.OpenVisitForTest(run, kind);
                    if (run.Offer != null) Visit(kind.ToString());
                    run.Offer = null;
                }
                RunEncounter encounter = engine.NextEncounter(run);
                if (off) Check(!encounter.DeckGolden.Contains(true) && encounter.Golden == null, "the deck fights with no golden copy (" + where + ")");
                // The fight adds a copy of a legendary the deck holds ("Add it to your Dungeon Deck"), which only golden cards allow.
                string held = run.Deck.FirstOrDefault(Legendary);
                engine.ResolveFight(run, RunFightResult.Won, held == null ? null : new[] { held });
                continue;
            }
            if (run.Offer.Kind == RunRewardKind.Shop) { Visit("the store"); continue; }
            RunOffer offer = run.Offer;
            int choice = 0, best = -1;
            for (int o = 0; o < offer.Options.Count; o++)
            {
                var shown = offer.Options[o].Cards;
                if (off)
                {
                    totals.Offers++;
                    if (offer.Kind != RunRewardKind.CardRemove && offer.Kind != RunRewardKind.LegendaryGift && offer.Kind != RunRewardKind.PassiveTreasure)
                    {
                        Check(shown.Where(Legendary).All(c => !run.Deck.Contains(c)), offer.Kind + " offers a legendary the deck holds (" + where + ")");
                        Check(shown.Where(Legendary).GroupBy(c => c).All(g => g.Count() == 1), offer.Kind + " offers a legendary twice in one option (" + where + ")");
                    }
                }
                int score = shown.Count(Legendary) * 10 + shown.Count(run.Deck.Contains);
                if (score > best) { best = score; choice = o; }
            }
            totals.LegendariesTaken += off && offer.Kind != RunRewardKind.CardRemove ? offer.Options[choice].Cards.Count(Legendary) : 0;
            engine.Choose(run, choice);
        }
        Invariants("the end");
        Check(run.Status != RunStatus.Active, "the run ends (" + where + ", " + run.Status + ")");
    }
}
