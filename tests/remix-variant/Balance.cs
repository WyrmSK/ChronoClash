using System;
using System.Collections.Generic;
using System.Linq;

// Balance (the user, 22/12; remix/bosses/balance.json, balance.py): fewer relics on both sides, each boss the
// ones its own deck gains most from, one loud at most, and from fight 6 one more that presses the player (23/12); fewer cards on offer; Ascension 6's rules without its relics as the base.
internal static class Balance
{
    private static readonly string[] Never = { "GILA_415", "ULDA_005", "DALA_722", "GILA_814", "PVPDR_BAR_Passive01", "PVPDR_REV_Passive2" };

    internal static void Run(RunDefinition def, RunAdmission admission, Func<string, string> name, Action<bool, string> check, bool list)
    {
        check(def.Id == "balance" && def.ResourceName == "SoloStone.Runs.balance-v1.json", "a definition of its own, so a saved run of its own");
        RunBossPower power = def.Remix.BossPower;
        RunBossTreasureFit fit = power?.Fit;
        check(fit != null, "bossPower.treasureFit is on");
        if (fit == null) return;
        check(def.Rounds.Where(r => r.Rewards.Contains(RunRewardKind.PassiveTreasure)).Select(r => r.Number).SequenceEqual(new[] { 1, 3, 5, 7 }), "the player picks a relic after fights 1, 3, 5 and 7");
        check(!def.Round(3).Rewards.Contains(RunRewardKind.ActiveTreasure) && def.Remix.MaxAscension == 0, "Ascension 6's dropped active treasure is the base, and there is no Ascension table");
        check(def.Rounds.All(r => r.BossStartingMana == (r.Number >= 7 ? 2 : r.Number >= 4 ? 1 : 0)), "the bosses have 1 more mana from fight 4");
        check(def.Bosses.Where(b => b.Rounds.Contains(8)).All(b => b.Health == 125), "the final bosses have 125 Health");
        check(Enumerable.Range(1, 8).Select(r => RunSchedule.At(fit.Total, r)).SequenceEqual(new[] { 0, 0, 1, 2, 2, 3, 3, 4 }), "a boss carries 0, 0, 1, 2, 2, 3, 3 and 4 relics: from fight 3, as many as the player");
        check(Enumerable.Range(1, 8).Select(r => RunSchedule.At(fit.Extra, r)).SequenceEqual(new[] { 0, 0, 0, 0, 0, 1, 1, 1 }), "and one more in fights 6, 7 and 8");
        check(!fit.Rows.Any(r => power.TreasureWithheld.Contains(r.Id) && !r.OwnOnly || Never.Contains(r.Id)), "no withheld relic in the list, but a boss's own");
        var bad = new List<string>();
        var count = new Dictionary<string, int>();
        int bosses = 0, loudBosses = 0;
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0).OrderBy(b => b.Rounds[0]))
        {
            int round = boss.Rounds[0];
            var taken = power.TakeTreasures(def, admission, boss, new string[0], round, 3);
            int want = RunSchedule.At(fit.Total, round) + RunSchedule.At(fit.Extra, round);
            if (taken.Count != want) bad.Add(boss.Id + ": " + taken.Count + " of " + want);
            if (!taken.SequenceEqual(power.TakeTreasures(def, admission, boss, new string[0], round, 90210))) bad.Add(boss.Id + ": another seed, other relics");
            int loud = taken.Count(id => fit.Rows.First(r => r.Id == id).Loud);
            if (loud > (round == 8 ? 2 : 1) || taken.Count(power.TreasureSustain.Contains) > 1 || taken.Any(Never.Contains) || taken.Distinct().Count() != taken.Count) bad.Add(boss.Id + ": " + string.Join("+", taken));
            if (want == 0) continue;
            Added(def, admission, fit, boss, round, boss.Deck, taken, bad, boss.Id);
            bosses++;
            if (loud > 0) loudBosses++;
            foreach (string id in taken) count[id] = count.TryGetValue(id, out int n) ? n + 1 : 1;
            def.Remix.BossRelics.TryGetValue(boss.Id, out var own);
            string Scored(string id) => name(id) + " " + fit.Score(fit.Rows.First(r => r.Id == id), def, admission, boss, boss.Deck, own);
            if (list || round == 8) Console.WriteLine("balance r" + round + " " + boss.Id + ": " + string.Join(", ", taken.Select(Scored))
                + (round == 8 ? "  | next: " + string.Join(", ", fit.Rows.Where(r => admission.CanPlay(r.Id) && !taken.Contains(r.Id) && (!r.OwnOnly || own?.Contains(r.Id) == true)).OrderByDescending(r => fit.Score(r, def, admission, boss, boss.Deck, own)).Take(3).Select(r => Scored(r.Id))) : ""));
        }
        check(bad.Count == 0, "every boss carries its number of relics, always the same, one loud (two in the final) and one sustain at most: " + string.Join("; ", bad.Take(12)));
        Console.WriteLine("balance: " + bosses + " bosses with relics, " + loudBosses + " with a loud one; " + string.Join(", ", count.OrderByDescending(p => p.Value).Select(p => name(p.Key) + " " + p.Value)));

        InTheRun(def, admission, fit, check);
        Places(def, admission, check);
    }

    // Beside the relics the boss carried before "extra" (all of them, in their order), one that does something for its deck.
    private static void Added(RunDefinition def, RunAdmission admission, RunBossTreasureFit fit, RunBoss boss, int round, IReadOnlyList<string> deck,
        IReadOnlyList<string> taken, List<string> bad, string where)
    {
        var extra = fit.Extra;
        List<string> before;
        try { fit.Extra = new KeyValuePair<int, int>[0]; before = fit.Take(def.Remix.BossPower, def, admission, boss, round, deck); }
        finally { fit.Extra = extra; }
        if (before.Count != RunSchedule.At(fit.Total, round) || !taken.Take(before.Count).SequenceEqual(before)) bad.Add(where + ": other relics than before the extra one");
        def.Remix.BossRelics.TryGetValue(boss.Id, out var own);
        foreach (var row in taken.Skip(before.Count).Select(id => fit.Rows.First(r => r.Id == id)))
            if (!row.Extra || round < row.FromRound || row.NotWith.Any(before.Contains) || fit.Score(row, def, admission, boss, deck, own) <= 0) bad.Add(where + ": " + row.Id + " added");
    }

    // The same in real runs, where a boss's deck is reshaped to the run before its relics are picked.
    private static void InTheRun(RunDefinition def, RunAdmission admission, RunBossTreasureFit fit, Action<bool, string> check)
    {
        var engine = new RunEngine(admission, allowIncomplete: false) { MapRuns = false, AffixesOff = true, GoldenCardsOff = true, HeroPowerChoiceOff = true };
        var bad = new List<string>();
        int fights = 0;
        foreach (long seed in new long[] { 5, 6, 7 })
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            for (int guard = 0; guard < 400 && run.Status == RunStatus.Active; guard++)
            {
                if (run.Offer?.Kind == RunRewardKind.Shop) { engine.Skip(run); continue; }
                if (run.Offer != null) { engine.Choose(run, 0); continue; }
                foreach (RunBoss boss in def.Bosses.Where(b => run.Round >= 6 && b.Rounds.Contains(run.Round) && admission.Bosses.Contains(b.Id) && b.Deck.Count > 0))
                {
                    RunState fight = run.Clone();
                    fight.NextBoss = boss.Id;
                    RunEncounter e = engine.NextEncounter(fight);
                    fights++;
                    int want = RunSchedule.At(fit.Total, run.Round) + 1;
                    if ((e.BossTreasures?.Count ?? 0) != want || e.ToSpec(def).NpcLoadout.Count != want) { bad.Add(boss.Id + " s" + seed + ": " + (e.BossTreasures?.Count ?? 0) + " relics"); continue; }
                    Added(def, admission, fit, boss, run.Round, (e.BossDeck ?? boss.Deck).Concat(e.BossHand ?? new string[0]).ToList(), e.BossTreasures, bad, boss.Id + " s" + seed);
                }
                engine.ResolveFight(run, RunFightResult.Won);
            }
        }
        check(fights > 300 && bad.Count == 0, "fights 6 to 8 of 3 runs, every boss (" + fights + "): " + string.Join("; ", bad.Take(12)));
    }

    private static void Places(RunDefinition def, RunAdmission admission, Action<bool, string> check)
    {
        var engine = new RunEngine(admission, allowIncomplete: false) { MapRuns = false, AffixesOff = true, GoldenCardsOff = true, HeroPowerChoiceOff = true };
        check(engine.LibraryMixed && !engine.LabCrafts && def.Remix.Smithy.Offer == 3 && def.Remix.Smithy.Discount.Price == 30, "library mixed, lab without crafting, smithy of 3, Hero Power at 30");
        foreach (long seed in new long[] { 5, 6, 7 })
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed);
            for (int guard = 0; guard < 200 && run.BossesDefeated < 3; guard++)
                if (run.Offer?.Kind == RunRewardKind.Shop) engine.Skip(run); else if (run.Offer != null) engine.Choose(run, 0); else engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null && run.Offer.Kind != RunRewardKind.Shop) engine.Choose(run, 0);
            run.Remix.Earn(RunCurrency.Gold, 500);
            run.PendingRewards.Clear();
            if (run.Offer != null) engine.Skip(run);
            engine.OpenVisitForTest(run, RunRewardKind.Library);
            var library = engine.ShopEntries(run, RunShopTab.Library).Select(e => e.Card).ToList();
            check(library.Count == 6 && library.Distinct().Count() == 6 && engine.ShopPages(run) == (RunShopPages.Size(RunShopTab.Library) == 3 ? 2 : 1), "s" + seed + ": the library shows 6 cards in 2 pages (" + library.Count + ")");
            engine.Reroll(run);
            var again = engine.ShopEntries(run, RunShopTab.Library).Select(e => e.Card).ToList();
            check(again.Count == 6 && !again.Intersect(library).Any() && engine.RerollsLeft(run) == 0, "s" + seed + ": its one reroll shows 6 others");
            engine.Buy(run, 0);
            check(run.Deck.Contains(again[0]) && engine.ShopEntries(run, RunShopTab.Library).Count == 6, "s" + seed + ": a bought card joins the deck and another takes its place");

            run.PendingRewards.Clear();
            if (run.Offer != null) engine.Skip(run);
            engine.OpenVisitForTest(run, RunRewardKind.Lab);
            check(engine.ShopTabs(run).SequenceEqual(new[] { RunShopTab.Disenchant, RunShopTab.Duplicate }), "s" + seed + ": the lab only disenchants and duplicates (" + string.Join(",", engine.ShopTabs(run)) + ")");
            check(!engine.VisitRerolls(run), "s" + seed + ": disenchanting lists the deck, nothing to reroll");
            Reroll(engine, run, check, "s" + seed, RunShopTab.Duplicate);
            engine.ShopShow(run, RunShopTab.Duplicate);
            for (int time = 0; time < 3; time++)
            {
                var shown = engine.ShopEntries(run, RunShopTab.Duplicate).Select(e => e.Card).ToList();
                check(shown.Count == 3 && shown.Distinct().Count() == 3 && shown.All(run.Deck.Contains) && engine.VisitDeals(RunShopTab.Duplicate), "s" + seed + " Duplicate: 3 cards of the deck (" + string.Join(",", shown) + ")");
                int held = run.Deck.Count(c => c == shown[1]), size = run.Deck.Count;
                int wide = RunShopPages.Size(RunShopTab.Duplicate);
                engine.ShopShow(run, RunShopTab.Duplicate, 1 / wide);
                engine.Buy(run, 1 % wide);
                check(run.Deck.Count == size + 1 && run.Deck.Count(c => c == shown[1]) == held + 1, "s" + seed + " Duplicate: one more copy of the card");
                var next = engine.ShopEntries(run, RunShopTab.Duplicate).Select(e => e.Card).ToList();
                check(next.Count == 3 && !next.Intersect(shown).Any(), "s" + seed + " Duplicate: then 3 others (" + string.Join(",", next) + ")");
            }

            run.PendingRewards.Clear();
            if (run.Offer != null) engine.Skip(run);
            engine.OpenVisitForTest(run, RunRewardKind.Smithy);
            Reroll(engine, run, check, "s" + seed, seed % 2 == 0 ? RunShopTab.Lighten : RunShopTab.Innate, seed % 2 == 0 ? RunShopTab.Innate : RunShopTab.Lighten);
            engine.ShopShow(run, RunShopTab.CampDiscount);
            check(!engine.VisitRerolls(run), "s" + seed + ": the Hero Power's discount has nothing to reroll");
            foreach (RunShopTab tab in new[] { RunShopTab.Innate, RunShopTab.Lighten })
            {
                engine.ShopShow(run, tab);
                for (int job = 0; job < 3; job++)
                {
                    var shown = engine.ShopEntries(run, tab).Select(e => e.Card).ToList();
                    check(shown.Count == 3 && shown.Distinct().Count() == 3 && shown.All(run.Deck.Contains) && engine.VisitDeals(tab), "s" + seed + " " + tab + ": 3 cards of the deck (" + string.Join(",", shown) + ")");
                    engine.Buy(run, 1);
                    check(RunCopies.DeckAffixes(run).Where((held, i) => run.Deck[i] == shown[1]).Any(held => held.Contains(tab == RunShopTab.Innate ? RunPlaces.Innate : RunPlaces.Lightened)), "s" + seed + " " + tab + ": the job is done on the card picked");
                    var next = engine.ShopEntries(run, tab).Select(e => e.Card).ToList();
                    check(next.Count == 3 && !next.Intersect(shown).Any(), "s" + seed + " " + tab + ": then 3 others (" + string.Join(",", next) + ")");
                    check(engine.RerollsLeft(run) == 0, "s" + seed + " " + tab + ": a job done does not give the reroll back");
                }
            }
        }
    }

    // The user (23/12): the places that deal 3 of the deck's cards have one free reroll per visit, as the shop: 3 others on every such tab.
    private static void Reroll(RunEngine engine, RunState run, Action<bool, string> check, string seed, params RunShopTab[] tabs)
    {
        List<string> Dealt(RunShopTab tab) => engine.ShopEntries(run, tab).Select(e => e.Card).ToList();
        var before = tabs.ToDictionary(tab => tab, Dealt);
        engine.ShopShow(run, tabs[0]);
        int gold = engine.Balance(run);
        // A deck with nothing else to deal has no reroll: it would show the same cards.
        RunState small = run.Clone();
        foreach (string card in small.Deck.Where(c => !before[tabs[0]].Contains(c)).ToList()) RunCopies.Remove(small, card, 0);
        check(!engine.VisitRerolls(small) && engine.RerollsLeft(small) == 0, seed + " " + tabs[0] + ": no reroll without other cards");
        check(engine.VisitRerolls(run) && engine.RerollsLeft(run) == 1, seed + " " + tabs[0] + ": the visit has one reroll");
        engine.Reroll(run);
        foreach (RunShopTab tab in tabs)
            check(Dealt(tab).Count == 3 && !Dealt(tab).Intersect(before[tab]).Any(), seed + " " + tab + ": the reroll shows 3 others (" + string.Join(",", before[tab]) + " -> " + string.Join(",", Dealt(tab)) + ")");
        check(engine.ShopOpen(run) && run.Remix.Shop.Tab == tabs[0] && engine.Balance(run) == gold, seed + " " + tabs[0] + ": free, on the same tab");
        foreach (RunShopTab tab in tabs)
        {
            engine.ShopShow(run, tab);
            bool refused = false;
            try { engine.Reroll(run); } catch (InvalidOperationException) { refused = true; }
            check(engine.RerollsLeft(run) == 0 && refused, seed + " " + tab + ": one per visit");
        }
    }
}
