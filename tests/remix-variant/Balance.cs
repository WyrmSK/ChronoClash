using System;
using System.Collections.Generic;
using System.Linq;

// Balance (the user, 22/12; remix/bosses/balance.json, balance.py): fewer relics on both sides, each boss the
// ones its own deck gains most from, one loud at most; fewer cards on offer; Ascension 6's rules without its relics as the base.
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
        check(def.Rounds.All(r => r.BossStartingMana == (r.Number >= 7 ? 2 : r.Number >= 3 ? 1 : 0)), "the bosses have 1 more mana from fight 3");
        check(def.Bosses.Where(b => b.Rounds.Contains(8)).All(b => b.Health == 125), "the final bosses have 125 Health");
        check(Enumerable.Range(1, 8).Select(r => RunSchedule.At(fit.Total, r)).SequenceEqual(new[] { 0, 0, 1, 1, 2, 2, 3, 4 }), "a boss carries 0, 0, 1, 1, 2, 2, 3 and 4 relics");
        var bad = new List<string>();
        var count = new Dictionary<string, int>();
        int bosses = 0, loudBosses = 0;
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0).OrderBy(b => b.Rounds[0]))
        {
            int round = boss.Rounds[0];
            var taken = power.TakeTreasures(def, admission, boss, new string[0], round, 3);
            int want = RunSchedule.At(fit.Total, round);
            if (taken.Count != want) bad.Add(boss.Id + ": " + taken.Count + " of " + want);
            if (!taken.SequenceEqual(power.TakeTreasures(def, admission, boss, new string[0], round, 90210))) bad.Add(boss.Id + ": another seed, other relics");
            int loud = taken.Count(id => fit.Rows.First(r => r.Id == id).Loud);
            if (loud > 1 || taken.Count(power.TreasureSustain.Contains) > 1 || taken.Any(Never.Contains) || taken.Distinct().Count() != taken.Count) bad.Add(boss.Id + ": " + string.Join("+", taken));
            if (want == 0) continue;
            bosses++;
            if (loud > 0) loudBosses++;
            foreach (string id in taken) count[id] = count.TryGetValue(id, out int n) ? n + 1 : 1;
            def.Remix.BossRelics.TryGetValue(boss.Id, out var own);
            string Scored(string id) => name(id) + " " + fit.Score(fit.Rows.First(r => r.Id == id), def, admission, boss, boss.Deck, own);
            if (list || round == 8) Console.WriteLine("balance r" + round + " " + boss.Id + ": " + string.Join(", ", taken.Select(Scored))
                + (round == 8 ? "  | next: " + string.Join(", ", fit.Rows.Where(r => admission.CanPlay(r.Id) && !taken.Contains(r.Id) && (!r.OwnOnly || own?.Contains(r.Id) == true)).OrderByDescending(r => fit.Score(r, def, admission, boss, boss.Deck, own)).Take(3).Select(r => Scored(r.Id))) : ""));
        }
        check(bad.Count == 0, "every boss carries its number of relics, always the same, one loud and one sustain at most: " + string.Join("; ", bad.Take(12)));
        Console.WriteLine("balance: " + bosses + " bosses with relics, " + loudBosses + " with a loud one; " + string.Join(", ", count.OrderByDescending(p => p.Value).Select(p => name(p.Key) + " " + p.Value)));

        Places(def, admission, check);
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

            run.PendingRewards.Clear();
            if (run.Offer != null) engine.Skip(run);
            engine.OpenVisitForTest(run, RunRewardKind.Smithy);
            foreach (RunShopTab tab in new[] { RunShopTab.Innate, RunShopTab.Lighten })
            {
                engine.ShopShow(run, tab);
                for (int job = 0; job < 3; job++)
                {
                    var shown = engine.ShopEntries(run, tab).Select(e => e.Card).ToList();
                    check(shown.Count == 3 && shown.Distinct().Count() == 3 && shown.All(run.Deck.Contains) && engine.SmithyDeals(tab), "s" + seed + " " + tab + ": 3 cards of the deck (" + string.Join(",", shown) + ")");
                    engine.Buy(run, 1);
                    check(RunCopies.DeckAffixes(run).Where((held, i) => run.Deck[i] == shown[1]).Any(held => held.Contains(tab == RunShopTab.Innate ? RunPlaces.Innate : RunPlaces.Lightened)), "s" + seed + " " + tab + ": the job is done on the card picked");
                    var next = engine.ShopEntries(run, tab).Select(e => e.Card).ToList();
                    check(next.Count == 3 && !next.Intersect(shown).Any(), "s" + seed + " " + tab + ": then 3 others (" + string.Join(",", next) + ")");
                }
            }
        }
    }
}
