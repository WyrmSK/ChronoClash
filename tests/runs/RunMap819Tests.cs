using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// remix 8.19, the map's part of the special nodes (plugin/Runs/RunEngineMap.cs, RunMap.cs, RunMapPlan.cs, RunMapRules.cs):
//   - Rotation: on layout 6 each choice row draws which two of the run's visit kinds it offers, and their sides (MapVisitKinds);
//     older layouts keep their maps.
//   - EnhancedBoss: a fight node with a boss stronger in everything that pays a boss relic (RunRewardKind.BossRelic).
//   - OfferPicks: an offer's "(2 of 3)" counts its own batch's picks (RunEngine.OfferPickTotal): an optional fight's single loot pick.
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunMap819Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: run map 8.19: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: run map 8.19: " + message + " (no " + typeof(T).Name + ")");
    }

    // Passive treasures the engine implements, the bosses' own relics of remix/bosses/relics.json.
    private static readonly string[] Relics = { "LOOTA_803", "LOOTA_801", "ULDA_116", "ULDA_208", "DALA_728", "GILA_813", "LOOTA_824", "ULDA_103", "GILA_415", "GILA_511" };

    private static Func<string, bool> playable, labelled;
    private static Func<string, IEnumerable<string>> classCards;

    internal static int Run(Func<string, bool> isPlayable, Func<string, bool> isLabelled, Func<string, IEnumerable<string>> cardsOfClass)
    {
        checks = 0;
        playable = isPlayable;
        labelled = isLabelled;
        classCards = cardsOfClass;
        Registry();
        Rotation();
        EnhancedBoss();
        OfferPicks();
        return checks;
    }

    // The fixture with the shop and the lab in every round, the blocks given, and (relics) a relic of its own for every boss.
    private static RunDefinition Def(string blocks, bool relics = false, bool lootPicks = false)
    {
        string fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "complete-run.json"));
        if (lootPicks) fixture = fixture.Replace("\"loot\"]", "\"lootPick\", \"lootPick\", \"lootPick\"]");
        if (relics)
        {
            int next = 0;
            fixture = Regex.Replace(fixture, "\\{ \"id\": \"([a-z0-9-]+)\",", m => m.Value + " \"relics\": [\"" + Relics[next++ % Relics.Length] + "\"],");
        }
        string head = "\"version\": 1, \"rerollsPerOffer\": 1, " + Program.ShopBlock + " " + Program.LabBlock + " ";
        return RunDefinition.Parse(Program.WithLabRounds(Program.WithShopRounds(fixture)).Replace("\"version\": 1,", head + blocks));
    }

    private static RunEngine Engine(RunDefinition definition) =>
        new RunEngine(RunAdmission.Evaluate(definition, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true) { MapRuns = true };

    private static RunState Settled(RunEngine engine, RunState state)
    {
        while (state.Offer != null && state.Status == RunStatus.Active)
        {
            if (state.Offer.Kind == RunRewardKind.Shop) engine.Skip(state);
            else engine.Choose(state, 0);
        }
        return state;
    }

    private static string Signature(RunMapLayout l) => string.Join("|", l.Nodes.Select(n => n.Id + n.Kind.ToString() + n.Boss + string.Join(",", n.Children)));

    // ---- The one list of visit kinds ----
    private static void Registry()
    {
        var kinds = RunEngine.MapVisitKinds.Select(v => v.Kind).ToList();
        Check(kinds.Take(3).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event }) && kinds.All(RunMapKinds.IsVisit)
            && kinds.Distinct().Count() == kinds.Count && kinds.Contains(RunMapKind.Smithy) && kinds.Contains(RunMapKind.Camp)
            && RunEngine.MapVisitKind(RunMapKind.Lab).Opens == RunRewardKind.Lab && RunEngine.MapVisitKind(RunMapKind.Smithy).Opens == RunRewardKind.Smithy
            && RunEngine.MapVisitKind(RunMapKind.Fight) == null,
            "registry: the shop, the lab, the event and the 8.19 places are the visit kinds, each with the reward it opens");
        var all = (RunMapKind[])Enum.GetValues(typeof(RunMapKind));
        Check(all.Where(RunMapKinds.IsVisit).All(k => RunEngine.MapVisitKind(k) != null), "registry: every visit kind of RunMapKind is registered");
        Check(RunMapKinds.IsFight(RunMapKind.Enhanced) && RunMapKinds.IsRoundFight(RunMapKind.Enhanced) && !RunMapKinds.IsVisit(RunMapKind.Enhanced)
            && !RunMapKinds.IsRoundFight(RunMapKind.Optional) && !RunMapKinds.IsVisit(RunMapKind.Start), "registry: the enhanced boss is a fight that counts as its round");
        Throws<ArgumentException>(() => new RunMapVisitKind(RunMapKind.Elite, RunRewardKind.Shop, (e, s) => true), "registry: a fight kind is no visit");
    }

    // ---- The visits rotate (layout 6) ----
    private static void Rotation()
    {
        RunEngine engine = Engine(Def("\"events\": { \"chance\": 100, \"newRuns\": false }, "));
        int rows = 0, shopLeft = 0, flips = 0;
        var optionalAt = new int[3];
        for (long seed = 1; seed <= 80; seed++)
        {
            RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            RunMapLayout map = engine.MapLayout(run);
            Check(run.Remix.MapVersion == RunMapLayout.CurrentVersion && map.Version >= RunMapLayout.RotationVersion, "rotation: a new run is on the newest layout, 6 or later (seed " + seed + ")");
            string order = "";
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
            {
                var visits = row.OrderBy(n => n.Id).ToList();
                Check(visits.Count == 2 && visits.Select(n => n.Kind).OrderBy(k => k).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab }),
                    "rotation: with the shop and the lab every choice row offers both (seed " + seed + ")");
                var line = map.Nodes.Where(n => n.Row == row.Key).OrderBy(n => n.Id).Select(n => n.Kind).ToList();
                Check(line.Count == 3 && line.Count(k => k == RunMapKind.Optional) == 1, "rotation: a choice row has two visits and the optional fight (seed " + seed + ")");
                optionalAt[line.IndexOf(RunMapKind.Optional)]++;
                rows++;
                if (visits[0].Kind == RunMapKind.Shop) shopLeft++;
                order += visits[0].Kind == RunMapKind.Shop ? "S" : "L";
            }
            if (order.Contains("S") && order.Contains("L")) flips++;
            Check(Signature(engine.MapLayout(Settled(engine, engine.Start("MAGE", "HERO_08", seed)))) == Signature(map), "rotation: the same seed draws the same rows (seed " + seed + ")");
        }
        double share = shopLeft / (double)rows;
        Check(share > 0.38 && share < 0.62, "rotation: the shop is on the left about half the time, never always (" + share.ToString("0.00") + ")");
        Check(flips > 60, "rotation: within a run the sides change from row to row (" + flips + " of 80 runs)");
        // The user (8.19): the optional fight is not always in the middle either; it stands left, middle or right, each about a third.
        Check(optionalAt.All(n => n > rows / 5), "rotation: the optional fight stands on every side of its row (" + string.Join("/", optionalAt) + " of " + rows + ")");

        // With three kinds (the events on) each row offers two of them, every kind on either side.
        RunEngine three = Engine(Def("\"events\": { \"chance\": 100 }, "));
        var pairs = new HashSet<string>();
        var left = new HashSet<RunMapKind>();
        var right = new HashSet<RunMapKind>();
        for (long seed = 1; seed <= 40; seed++)
        {
            RunMapLayout map = three.MapLayout(Settled(three, three.Start("MAGE", "HERO_08", seed)));
            foreach (var row in map.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row))
            {
                var visits = row.OrderBy(n => n.Id).ToList();
                Check(visits.Count == 2 && visits[0].Kind != visits[1].Kind, "rotation: two different kinds of three (seed " + seed + ")");
                pairs.Add(string.Join("+", visits.Select(n => n.Kind).OrderBy(k => k)));
                left.Add(visits[0].Kind);
                right.Add(visits[1].Kind);
            }
        }
        Check(pairs.Count == 3 && left.Count == 3 && right.Count == 3, "rotation: every pair of the three kinds comes up, and every kind on both sides");

        // A visit opens what its kind registered; the lab visit is the lab on the store.
        RunState lab = Settled(engine, engine.Start("MAGE", "HERO_08", 7));
        while (lab.Remix.MapPath.Count < 2)
        {
            RunMapLayout l = engine.MapLayout(lab);
            engine.SelectMapFight(lab, l.Nodes.First(n => n.Row == lab.Remix.MapPath.Count && engine.MapStates(lab)[n.Id] == RunMapNodeState.Unlocked).Id);
            engine.ResolveFight(lab, RunFightResult.Won);
            Settled(engine, lab);
        }
        RunMapNode labNode = engine.MapLayout(lab).Nodes.FirstOrDefault(n => n.Row == 2 && n.Kind == RunMapKind.Lab && engine.MapStates(lab)[n.Id] == RunMapNodeState.Unlocked);
        if (labNode != null)
        {
            engine.VisitMapNode(lab, labNode.Id);
            Check(lab.Offer?.Kind == RunRewardKind.Shop && lab.Remix.Shop != null && lab.Remix.Shop.Lab && lab.Remix.Shop.NoShop, "rotation: a lab node opens the lab");
        }

        // Older layouts keep their maps: version 5 has the shop left of the lab on every row, and the same fights as version 6.
        int sameFights = 0;
        for (long seed = 1; seed <= 20; seed++)
        {
            RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            RunMapLayout six = engine.MapLayout(run);
            RunState old = run.Clone();
            old.Remix.MapVersion = 5;
            RunMapLayout five = engine.MapLayout(old);
            Check(five.Version == 5 && five.Nodes.Where(n => n.IsVisit).GroupBy(n => n.Row).All(row => row.OrderBy(n => n.Id).Select(n => n.Kind).SequenceEqual(new[] { RunMapKind.Shop, RunMapKind.Lab })),
                "rotation: a run saved on layout 5 keeps its rows, the shop left of the lab (seed " + seed + ")");
            // By row, not by id: the optional fight's place in its row moves on layout 6.
            if (five.Nodes.Where(n => n.IsFight).Select(n => n.Row + n.Kind.ToString() + n.Boss).OrderBy(s => s, StringComparer.Ordinal)
                .SequenceEqual(six.Nodes.Where(n => n.IsFight).Select(n => n.Row + n.Kind.ToString() + n.Boss).OrderBy(s => s, StringComparer.Ordinal))) sameFights++;
        }
        Check(sameFights == 20, "rotation: layout 6 draws the same fights and bosses as layout 5 (no enhanced boss asked)");
    }

    // ---- The enhanced boss ----
    private static void EnhancedBoss()
    {
        var plainRules = new RunMapRules();
        Check(plainRules.EnhancedChance == 0 && plainRules.EnhancedRelic && plainRules.EnhancedFirstRound == 3, "enhanced: off unless the data asks (chance 0 by default)");
        Throws<InvalidDataException>(() => Def("\"map\": { \"enhancedChance\": 101 }, "), "enhanced: a chance over 100 is refused");
        Throws<InvalidDataException>(() => Def("\"map\": { \"enhancedRelic\": 1 }, "), "enhanced: enhancedRelic is a boolean");
        RunDefinition def = Def("\"map\": { \"eliteChance\": 0, \"enhancedChance\": 100, \"enhancedHealthPercent\": 50, \"enhancedMana\": 1, \"enhancedGoldPercent\": 150 }, ", relics: true);
        Check(def.Remix.Map.EnhancedChance == 100 && def.Remix.Map.EnhancedAffixPoints == 4 && def.Remix.BossRelics.Count > 0, "enhanced: the map block names its numbers; the bosses have relics");
        RunEngine engine = Engine(def);
        int rounds = def.Rounds.Count;

        // Every fight row from round 3 to the one before the final has one enhanced boss (no elite here), of its own tier.
        RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", 301));
        RunMapLayout map = engine.MapLayout(run);
        foreach (var row in map.Nodes.Where(n => n.IsRoundFight).GroupBy(n => n.Row))
        {
            int round = row.First().Round;
            int count = row.Count(n => n.Kind == RunMapKind.Enhanced);
            Check(round >= 3 && round < rounds ? count == 1 && row.Count() == 2 : count == 0, "enhanced: round " + round + " has " + count + " enhanced boss(es)");
            foreach (RunMapNode node in row.Where(n => n.Kind == RunMapKind.Enhanced))
                Check(def.Boss(node.Boss) != null && row.Count(n => n.Boss == node.Boss) == 1, "enhanced: a boss of the definition, not its row's other one");
        }
        // Not on older layouts, and not with the elite's chance taking the row.
        RunState old = run.Clone();
        old.Remix.MapVersion = 5;
        Check(engine.MapLayout(old).Nodes.All(n => n.Kind != RunMapKind.Enhanced), "enhanced: a run saved on layout 5 has none");
        RunEngine both = Engine(Def("\"map\": { \"eliteChance\": 100, \"enhancedChance\": 100 }, ", relics: true));
        RunMapLayout bothMap = both.MapLayout(Settled(both, both.Start("MAGE", "HERO_08", 301)));
        Check(bothMap.Nodes.Where(n => n.IsRoundFight).GroupBy(n => n.Row).All(row => row.Count(n => n.Kind == RunMapKind.Elite || n.Kind == RunMapKind.Enhanced) <= 1)
            && bothMap.Nodes.Any(n => n.Kind == RunMapKind.Elite) && bothMap.Nodes.All(n => n.Kind != RunMapKind.Enhanced), "enhanced: a row has an elite or an enhanced boss, never both");

        // Play to the row of round 3 through the optional fight, on a run whose optional fight of row 2 stands in the middle of its row
        // (the optional fight moves within its row: only in the middle does it lead to both bosses of the next one).
        for (int seed = 301; seed < 401; seed++)
        {
            run = Settled(engine, engine.Start("MAGE", "HERO_08", seed));
            map = engine.MapLayout(run);
            if (map.Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional).Children.Count == map.Nodes.Count(n => n.Row == 3)) break;
        }
        RunMapNode optional = map.Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional);
        Check(optional.Children.Count == map.Nodes.Count(n => n.Row == 3), "enhanced: a run whose optional fight leads to both bosses of round 3");
        for (int guard = 0; guard < 10 && run.Remix.MapPath.Count < 2; guard++)
        {
            engine.SelectMapFight(run, map.Nodes.First(n => n.Row == run.Remix.MapPath.Count && engine.MapStates(run)[n.Id] == RunMapNodeState.Unlocked
                && n.IsFight && map.Reachable(new[] { n.Id }).Contains(optional.Id)).Id);
            engine.ResolveFight(run, RunFightResult.Won);
            Settled(engine, run);
        }
        engine.SelectMapFight(run, optional.Id);
        engine.ResolveFight(run, RunFightResult.Won);
        Settled(engine, run);
        RunMapNode enhanced = map.Nodes.Single(n => n.Row == 3 && n.Kind == RunMapKind.Enhanced);
        RunMapNode plain = map.Nodes.Single(n => n.Row == 3 && n.Kind == RunMapKind.Fight);
        RunState plainRun = run.Clone();
        engine.SelectMapFight(plainRun, plain.Id);
        RunEncounter plainFight = engine.NextEncounter(plainRun);
        engine.SelectMapFight(run, enhanced.Id);
        Check(engine.FightingEnhanced(run) && engine.BossHealthBonus(run) == 50 && engine.BossHealthBonus(plainRun) == 0, "enhanced: the run knows it fights an enhanced boss");
        RunEncounter fight = engine.NextEncounter(run);
        string ownRelic = def.Remix.BossRelics[enhanced.Boss][0];
        Check(fight.Boss.Id == enhanced.Boss && fight.Round == 3 && fight.BossHealthBonus == 50 && plainFight.BossHealthBonus == 0, "enhanced: the encounter is its boss, in its own round, with its Health bonus");
        int baseHealth = fight.Boss.Health > 0 ? fight.Boss.Health : 30;
        int expected = (int)Math.Round(baseHealth * 1.5 / 5, MidpointRounding.AwayFromZero) * 5;
        Check(fight.ToSpec(def, id => 30).NpcStartingHealth == expected && plainFight.ToSpec(def, id => 30).NpcStartingHealth == plainFight.Boss.Health,
            "enhanced: 50 % more Health on the board (" + baseHealth + " is " + expected + "), the plain boss its own");
        Check(fight.BossStartingMana == def.Round(4).BossStartingMana + 1 && plainFight.BossStartingMana == def.Round(3).BossStartingMana, "enhanced: the next round's mana and one more");
        Check(fight.BossRelics.SequenceEqual(new[] { ownRelic }) && plainFight.BossRelics.Count == 0 && fight.ToSpec(def).NpcLoadout.SequenceEqual(new[] { ownRelic }),
            "enhanced: it starts with its own relic, the plain boss with none");
        var projected = RunSaveData.Project(def, run, null, engine.PlayerHealth(run), id => 1, c => 1, id => 30, null, engine.BossHealthBonus(run));
        Check(projected[RunSaveData.NextBossHealth][0] == expected, "enhanced: the run screen shows its Health with the bonus");

        // The win: its round, more gold, and a boss relic pick (its own relic first, three different ones the run does not hold).
        int gold = run.Remix.Balance(RunCurrency.Gold);
        engine.ResolveFight(run, RunFightResult.Won);
        Check(run.BossesDefeated == 3 && run.Defeated.Last() == enhanced.Boss && run.Remix.Balance(RunCurrency.Gold) == gold + def.Remix.Shop.GoldFor(3) * 150 / 100,
            "enhanced: a win counts as its round and pays 150 % of its gold");
        Check(run.Offer != null && (run.Offer.Kind == RunRewardKind.BossRelic || run.PendingRewards.Contains(RunRewardKind.BossRelic)), "enhanced: a boss relic pick follows");
        Check(engine.AfterEnhancedWin(run), "enhanced: the run knows its last win was one");
        // remix 9.8: its pick is the win's one relic offer, where the round's own was; remix 9.16: then one active.
        foreach (var (round, want) in new[] { ("PassiveTreasure,LootPick,LootPick", "BossRelic,ActiveTreasure,LootPick,LootPick"), ("LootPick,PassiveTreasure", "LootPick,BossRelic,ActiveTreasure"),
            ("LootPick,ActiveTreasure", "BossRelic,ActiveTreasure,LootPick"), ("ActiveTreasure,PassiveTreasure", "BossRelic,ActiveTreasure"), ("", "BossRelic,ActiveTreasure") })
        {
            var rewards = round.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(Enum.Parse<RunRewardKind>).ToList();
            RunEngine.EnhancedRelic(rewards);
            Check(string.Join(",", rewards) == want, "enhanced: the rewards of " + round + " are " + string.Join(",", rewards));
        }
        while (run.Offer != null && run.Offer.Kind != RunRewardKind.BossRelic) { if (run.Offer.Kind == RunRewardKind.Shop) engine.Skip(run); else engine.Choose(run, 0); }
        RunOffer offer = run.Offer;
        var pool = def.Remix.BossRelics.Values.SelectMany(v => v).Distinct().ToList();
        Check(offer != null && offer.Kind == RunRewardKind.BossRelic && offer.Options.Count == 3 && offer.Options[0].Cards.SequenceEqual(new[] { ownRelic })
            && offer.Options.Select(o => o.Cards[0]).Distinct().Count() == 3 && offer.Options.All(o => pool.Contains(o.Cards[0]) && !run.Passives.Contains(o.Cards[0]) && o.Affixes == null),
            "enhanced: three different boss relics, the beaten boss's own first");
        engine.Reroll(run);
        Check(run.Offer.Kind == RunRewardKind.BossRelic && run.Offer.Options.All(o => pool.Contains(o.Cards[0])), "enhanced: a reroll draws boss relics again");
        string picked = run.Offer.Options[1].Cards[0];
        engine.Choose(run, 1);
        Check(run.Passives.Contains(picked) && engine.BossRelicPool(run).All(r => r != picked), "enhanced: the relic chosen joins the run's passives and leaves the pool");
        Settled(engine, run);

        // A whole run through the enhanced bosses is won with a fight for each round.
        RunState full = Settled(engine, engine.Start("MAGE", "HERO_08", 302));
        RunMapLayout fl = engine.MapLayout(full);
        int enhancedWon = 0;
        // The way through with the most enhanced bosses (nodes move within their rows, so the way is planned, through a visit if need be).
        var most = new Dictionary<int, int>();
        foreach (RunMapNode node in fl.Nodes.OrderByDescending(n => n.Row))
            most[node.Id] = (node.Kind == RunMapKind.Enhanced ? 1 : 0) + node.Children.Select(c => most[c]).DefaultIfEmpty(0).Max();
        while (full.Status == RunStatus.Active)
        {
            var open = engine.MapStates(full).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => fl.ById(p.Key)).OrderByDescending(n => most[n.Id]).ThenBy(n => n.IsFight ? 0 : 1).ThenBy(n => n.Id).ToList();
            RunMapNode pick = open.First();
            if (!pick.IsFight)
            {
                engine.VisitMapNode(full, pick.Id);
                Settled(engine, full);
                continue;
            }
            engine.SelectMapFight(full, pick.Id);
            engine.NextEncounter(full);
            engine.ResolveFight(full, RunFightResult.Won);
            if (pick.Kind == RunMapKind.Enhanced) enhancedWon++;
            Settled(engine, full);
        }
        Check(full.Status == RunStatus.Won && full.BossesDefeated == rounds && enhancedWon >= 3 && full.Passives.Count(pool.Contains) == enhancedWon,
            "enhanced: a run won through " + enhancedWon + " enhanced bosses took a boss relic from each");
    }

    // ---- "Add 3 of 3": an offer counts its own batch's picks ----
    private static void OfferPicks()
    {
        RunDefinition def = Def("", lootPicks: true);
        RunEngine engine = Engine(def);
        RunState run = Settled(engine, engine.Start("MAGE", "HERO_08", 401));
        RunMapLayout map = engine.MapLayout(run);
        for (int guard = 0; guard < 10 && run.BossesDefeated < 2; guard++)
        {
            engine.SelectMapFight(run, map.Nodes.First(n => n.Row == run.Remix.MapPath.Count && engine.MapStates(run)[n.Id] == RunMapNodeState.Unlocked).Id);
            engine.ResolveFight(run, RunFightResult.Won);
            if (run.BossesDefeated == 2)
            {
                while (run.Offer != null && run.Offer.Kind != RunRewardKind.LootPick) engine.Choose(run, 0);
                Check(run.Offer?.Kind == RunRewardKind.LootPick && engine.OfferPickTotal(run, RunRewardKind.LootPick) == 3, "picks: a round's loot picks are three");
            }
            Settled(engine, run);
        }
        engine.SelectMapFight(run, map.Nodes.Single(n => n.Row == 2 && n.Kind == RunMapKind.Optional).Id);
        Check(engine.OfferPickTotal(run, RunRewardKind.LootPick) == 3, "picks: with the optional fight picked, not yet won, the round's batch still counts");
        engine.ResolveFight(run, RunFightResult.Won);
        Check(run.Offer?.Kind == RunRewardKind.LootPick && run.PendingRewards.Count(k => k == RunRewardKind.LootPick) == 0, "picks: the optional fight pays a single loot pick");
        Check(engine.OfferPickTotal(run, RunRewardKind.LootPick) == 1 && def.Round(run.BossesDefeated).Rewards.Count(k => k == RunRewardKind.LootPick) == 3,
            "picks: its counter counts that offer's own pick (1), not the round's three (no \"3 of 3\")");
        Settled(engine, run);
        engine.SelectMapFight(run, map.Nodes.First(n => n.Row == 3 && engine.MapStates(run)[n.Id] == RunMapNodeState.Unlocked).Id);
        engine.ResolveFight(run, RunFightResult.Won);
        while (run.Offer != null && run.Offer.Kind != RunRewardKind.LootPick) engine.Choose(run, 0);
        Check(run.Offer?.Kind == RunRewardKind.LootPick && engine.OfferPickTotal(run, RunRewardKind.LootPick) == 3, "picks: the next round's win counts its three again");
        Check(engine.OfferPickTotal(run, RunRewardKind.Draft) == def.DraftPicks, "picks: the draft counts the definition's draft picks");
    }
}
