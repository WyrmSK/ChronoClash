using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.44, the relic rework (plugin/Runs/RunRelicRules.cs; make_remix.py --relic-list, remix/treasures/relics.json):
//   - Parsing: "rarity" (every treasure one of common, rare, epic, legendary), "rarityOdds" (each row sums to 100, known keys,
//     one row per start round), "classes" (run classes) and "fightsOnly"; a definition without them keeps the plain draw.
//   - Draw: each offered slot's rarity comes from the round's odds (R1-2 65/25/8/2, R3-5 45/30/18/7, R6-8 25/30/28/17); a
//     rarity the pool no longer has gives its weight to the others in proportion; no relic twice.
//   - Class relics: a class relic is offered only to its class (the per-class pools), the neutral ones to every class.
//   - Relics only from fights: with "fightsOnly" the shop, the black market and the events sell or give no relic.
//   - After an elite (the user, 14/12): the passive offer an elite win pays has "guaranteedSlotsAfterElite" slots of
//     "guaranteedRarityAfterElite" (legendary, 3 of 3), the rest by the odds when fewer are left; a plain fight's offer is unchanged.
// Program.Main calls Run and adds the checks to its count.
internal static class RunRelics844Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: relics 8.44: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: relics 8.44: " + message + " (no " + typeof(T).Name + ")");
    }

    private const string Odds = "\"rarityOdds\": [{ \"fromRound\": 1, \"common\": 65, \"rare\": 25, \"epic\": 8, \"legendary\": 2 }, "
        + "{ \"fromRound\": 3, \"common\": 45, \"rare\": 30, \"epic\": 18, \"legendary\": 7 }, "
        + "{ \"fromRound\": 6, \"common\": 25, \"rare\": 30, \"epic\": 28, \"legendary\": 17 }]";
    // The fixture's treasures plus a Mage relic (CS2_127) and a Warrior one (EX1_015); one passive of each rarity.
    private const string Passive = "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\", \"CS2_127\", \"EX1_015\"], "
        + "\"passiveByClass\": { \"MAGE\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\", \"CS2_127\"], "
        + "\"WARRIOR\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\", \"EX1_015\"] }, ";
    private const string Rarity = "\"rarity\": { \"CS2_182\": \"common\", \"CS2_120\": \"rare\", \"CS2_171\": \"epic\", \"CS2_172\": \"legendary\", "
        + "\"CS2_119\": \"common\", \"CS2_127\": \"rare\", \"EX1_015\": \"rare\", \"CS2_022\": \"common\", \"CS2_023\": \"common\", \"CS2_026\": \"rare\", "
        + "\"CS2_027\": \"epic\", \"EX1_279\": \"legendary\" }";
    private const string Elite3 = ", \"guaranteedRarityAfterElite\": \"legendary\", \"guaranteedSlotsAfterElite\": 3";

    private static void Elite(Func<string, string, RunDefinition> def, Func<string, bool> playable, Func<string, bool> labelled,
        Func<string, IEnumerable<string>> classCards)
    {
        // Parsing.
        RunRelicRules three = def(Rarity + ", " + Odds + Elite3, "").Relics;
        Check(three.EliteRarity == "legendary" && three.EliteSlots == 3 && three.EliteActiveSlots == 0, "elite: legendary, 3 passive slots, no active one");
        Check(def(Rarity + ", " + Odds + Elite3 + ", \"guaranteedActiveSlotsAfterElite\": 2", "").Relics.EliteActiveSlots == 2, "elite: the active count parses");
        Check(def(Rarity + ", \"guaranteedRarityAfterElite\": \"epic\"", "").Relics.EliteSlots == 1, "elite: one slot without a count");
        Throws<InvalidDataException>(() => def(Rarity + ", \"guaranteedRarityAfterElite\": \"mythic\"", ""), "elite: an unknown rarity is refused");
        Throws<InvalidDataException>(() => def(Rarity + ", \"guaranteedRarityAfterElite\": \"legendary\", \"guaranteedSlotsAfterElite\": 4", ""),
            "elite: more than 3 slots are refused");
        Throws<InvalidDataException>(() => def("\"guaranteedRarityAfterElite\": \"legendary\"", ""), "elite: no rarities, refused");
        Throws<InvalidDataException>(() => def(Rarity + ", \"guaranteedSlotsAfterElite\": 2", ""), "elite: a count without a rarity is refused");

        // The draw: 3 legendaries when the pool has them; with fewer, the rest by the odds; none asked, the plain draw.
        var rules = def(Rarity + ", " + Odds + Elite3, "").Relics;
        var pool = new List<string> { "CS2_182", "CS2_119", "CS2_120", "CS2_127", "CS2_171", "CS2_172" };
        var random = new Random(14);
        for (int i = 0; i < 2000; i++)
        {
            var offer = rules.Draw(pool, 3, 1, random, "legendary", 3);
            Check(offer.Count == 3 && offer.Distinct().Count() == 3 && offer.Count(id => rules.RarityOf(id) == "legendary") == 1,
                "elite: the one legendary left is offered, the 2 other slots by the odds");
        }
        var richPool = pool.Concat(new[] { "EX1_279", "CS2_022" }).ToList();
        var rich = def(Rarity.Replace("\"CS2_022\": \"common\"", "\"CS2_022\": \"legendary\""), "").Relics;
        for (int i = 0; i < 500; i++)
            Check(rich.Draw(richPool, 3, 1, random, "legendary", 3).All(id => rich.RarityOf(id) == "legendary"),
                "elite: 3 of 3 legendaries when the pool holds 3");
        for (int seed = 0; seed < 200; seed++)
            Check(rules.Draw(pool, 3, 4, new Random(seed)).SequenceEqual(rules.Draw(pool, 3, 4, new Random(seed), null, 3)),
                "elite: a draw that asks for no rarity is the plain draw");

        // In a run on the map: the fixture's Mage pool holds one legendary passive (CS2_172), so the elite win's passive offer
        // has it and 2 options by the odds (3 of 3 is the draw's check above).
        const string Map = "\"map\": { \"eliteChance\": 100 }, ";
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine),
            allowIncomplete: true) { MapRuns = true };
        RunEngine withElite = Engine(def(Rarity + ", " + Odds + Elite3, Map)), without = Engine(def(Rarity + ", " + Odds, Map));
        int eliteOffers = 0, activeOffers = 0;
        for (long seed = 0; seed < 12; seed++)
        {
            // Never take the legendary before the elite, so the pool still holds it.
            void Settle(RunEngine e, RunState s)
            {
                while (s.Offer != null && s.Status == RunStatus.Active)
                {
                    if (s.Offer.Kind == RunRewardKind.Shop) { e.Skip(s); continue; }
                    int pick = s.Offer.Options.FindIndex(o => !o.Cards.Contains("CS2_172"));
                    e.Choose(s, Math.Max(0, pick));
                }
            }
            RunState a = withElite.Start("MAGE", "HERO_08", seed), b = without.Start("MAGE", "HERO_08", seed);
            Settle(withElite, a); Settle(without, b);
            var first = withElite.MapLayout(a).Nodes.First(n => n.Row == 0).Id;
            withElite.SelectMapFight(a, first); without.SelectMapFight(b, first);
            withElite.ResolveFight(a, RunFightResult.Won); without.ResolveFight(b, RunFightResult.Won);
            // A plain fight's offers: the same with and without the elite rule.
            while (a.Offer != null && b.Offer != null && a.Offer.Kind != RunRewardKind.Shop)
            {
                Check(a.Offer.Kind == b.Offer.Kind && a.Offer.Options.Select(o => string.Join(",", o.Cards)).SequenceEqual(b.Offer.Options.Select(o => string.Join(",", o.Cards))),
                    "elite: a plain fight's offer is unchanged by the rule");
                int pick = Math.Max(0, a.Offer.Options.FindIndex(o => !o.Cards.Contains("CS2_172")));
                withElite.Choose(a, pick); without.Choose(b, pick);
            }
            Settle(withElite, a);
            if (a.Passives.Contains("CS2_172")) continue;
            var elite = withElite.MapLayout(a).Nodes.FirstOrDefault(n => n.Row == 1 && n.Kind == RunMapKind.Elite);
            if (elite == null) continue;
            withElite.SelectMapFight(a, elite.Id);
            withElite.ResolveFight(a, RunFightResult.Won);
            while (a.Offer != null && a.Offer.Kind != RunRewardKind.PassiveTreasure && a.Status == RunStatus.Active)
            {
                if (a.Offer.Kind == RunRewardKind.Shop) withElite.Skip(a); else withElite.Choose(a, 0);
            }
            if (a.Offer?.Kind != RunRewardKind.PassiveTreasure) continue;
            eliteOffers++;
            var cards = a.Offer.Options.SelectMany(o => o.Cards).ToList();
            Check(cards.Contains("CS2_172") && cards.Count(id => withElite.Definition.Relics.RarityOf(id) == "legendary") == 1,
                "elite: the elite win's passive offer holds the pool's legendary, the rest by the odds (" + string.Join(",", cards) + ")");
            // Its active offer keeps the round's odds (0 active slots): the same as a run without the rule at that point.
            RunState plainCopy = a.Clone();
            withElite.Choose(a, 0);
            if (a.Offer?.Kind == RunRewardKind.ActiveTreasure)
            {
                activeOffers++;
                var noRule = Engine(def(Rarity + ", " + Odds, Map));
                var other = plainCopy.Clone();
                noRule.Choose(other, 0);
                Check(other.Offer?.Kind == RunRewardKind.ActiveTreasure
                    && other.Offer.Options.Select(o => string.Join(",", o.Cards)).SequenceEqual(a.Offer.Options.Select(o => string.Join(",", o.Cards))),
                    "elite: the elite's active offer draws by the round's odds, as without the rule");
            }
        }
        Check(eliteOffers > 0 && activeOffers > 0, "elite: the runs reached an elite win's passive and active offers (" + eliteOffers + ", " + activeOffers + ")");
    }

    private const string Classes = "\"classes\": { \"CS2_127\": [\"MAGE\"], \"EX1_015\": [\"WARRIOR\"] }";

    internal static int Run(Func<string, bool> playable, Func<string, bool> labelled, Func<string, IEnumerable<string>> classCards)
    {
        checks = 0;
        string fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "complete-run.json"));
        const string fixturePassive = "\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"],";
        if (!fixture.Contains(fixturePassive)) throw new InvalidOperationException("FAIL: relics 8.44: the fixture's passive treasures changed");
        string head = "\"version\": 1, \"tripleMerge\": true, " + Program.LegendaryBlock + " " + Program.ShopBlock + " ";
        RunDefinition Def(string treasures, string extra = "") => RunDefinition.Parse(Program.WithShopRounds(fixture)
            .Replace("\"version\": 1,", head + extra).Replace(fixturePassive, Passive + treasures + ","));
        RunEngine Engine(RunDefinition d) => new RunEngine(RunAdmission.Evaluate(d, playable, labelled, classCards, RunAffixCards.Engine), allowIncomplete: true);

        // ---- Parsing ----
        RunDefinition full = Def(Rarity + ", " + Odds + ", " + Classes + ", \"fightsOnly\": true");
        RunRelicRules rules = full.Relics;
        Check(rules.HasRarity && rules.FightsOnly && rules.RarityOf("CS2_172") == "legendary" && rules.RarityOf("EX1_279") == "legendary",
            "the rarity of every treasure, passive and active, and fightsOnly parse");
        Check(rules.IsClassRelic("CS2_127") && rules.ClassesOf("EX1_015").SequenceEqual(new[] { "WARRIOR" }) && !rules.IsClassRelic("CS2_182"),
            "a class relic has its classes, a neutral one none");
        Check(rules.OddsAt(1).Of("common") == 65 && rules.OddsAt(2).Of("legendary") == 2 && rules.OddsAt(3).Of("epic") == 18
            && rules.OddsAt(5).Of("rare") == 30 && rules.OddsAt(6).Of("legendary") == 17 && rules.OddsAt(8).Of("epic") == 28,
            "the odds of each round come from its band (1-2, 3-5, 6-8)");
        Check(Enumerable.Range(1, 8).All(r => rules.OddsAt(r).Total == 100), "the odds of every round sum to 100");
        RunDefinition plain = Def("\"fightsOnly\": false");
        Check(!plain.Relics.HasRarity && !plain.Relics.FightsOnly && plain.Relics.Odds.Count == 0, "without the keys, no rarity and relics from anywhere");
        Throws<InvalidDataException>(() => Def(Rarity + ", \"rarityOdds\": [{ \"fromRound\": 1, \"common\": 65, \"rare\": 25, \"epic\": 8, \"legendary\": 1 }]"),
            "odds that sum to 99 are refused");
        Throws<InvalidDataException>(() => Def(Rarity + ", \"rarityOdds\": [{ \"fromRound\": 1, \"common\": 100, \"mythic\": 0 }]"), "an unknown rarity in the odds is refused");
        Throws<InvalidDataException>(() => Def(Rarity + ", \"rarityOdds\": [{ \"fromRound\": 0, \"common\": 100 }]"), "odds from round 0 are refused");
        Throws<InvalidDataException>(() => Def(Rarity + ", \"rarityOdds\": [{ \"fromRound\": 1, \"common\": 100 }, { \"fromRound\": 1, \"rare\": 100 }]"),
            "two odds rows of one round are refused");
        Throws<InvalidDataException>(() => Def(Odds), "odds without rarities are refused");
        Throws<InvalidDataException>(() => Def("\"rarity\": { \"CS2_182\": \"common\" }"), "a treasure without a rarity is refused");
        Throws<InvalidDataException>(() => Def(Rarity.Replace("\"CS2_120\": \"rare\"", "\"CS2_120\": \"mythic\"")), "an unknown rarity is refused");
        Throws<InvalidDataException>(() => Def(Rarity.Replace("\"CS2_182\": \"common\"", "\"CS2_182\": \"common\", \"CS2_029\": \"rare\"")),
            "a rarity for a card that is no treasure is refused");
        Throws<InvalidDataException>(() => Def("\"classes\": { \"CS2_127\": [\"BARD\"] }"), "an unknown class is refused");

        // ---- Draw ----
        var pool = new List<string> { "CS2_182", "CS2_119", "CS2_120", "CS2_127", "CS2_171", "CS2_172" };
        var random = new Random(844);
        foreach (int round in new[] { 1, 4, 8 })
        {
            const int draws = 20000;
            var count = RunRelicRules.Rarities.ToDictionary(r => r, r => 0);
            for (int i = 0; i < draws; i++) count[rules.RarityOf(rules.Draw(pool, 1, round, random)[0])]++;
            foreach (string r in RunRelicRules.Rarities)
            {
                double share = 100.0 * count[r] / draws, want = rules.OddsAt(round).Of(r);
                Check(Math.Abs(share - want) < 1.5, "round " + round + ": " + r + " is offered about " + want + " % of the time (" + share.ToString("0.0") + " %)");
            }
        }
        var noLegendary = pool.Where(id => rules.RarityOf(id) != "legendary").ToList();
        int epic = 0;
        for (int i = 0; i < 20000; i++)
        {
            var three = rules.Draw(noLegendary, 3, 1, random);
            Check(three.Count == 3 && three.Distinct().Count() == 3, "three different relics");
            if (rules.RarityOf(rules.Draw(new[] { "CS2_182", "CS2_171" }, 1, 1, random)[0]) == "epic") epic++;
        }
        double epicShare = 100.0 * epic / 20000;
        Check(Math.Abs(epicShare - 800.0 / 73) < 1.5, "a pool of common and epic only: epic gets 8 of 65+8 (" + epicShare.ToString("0.0") + " %)");
        Check(rules.Draw(new[] { "CS2_182" }, 3, 1, random).SequenceEqual(new[] { "CS2_182" }), "a pool smaller than the offer gives what it has");

        // ---- Class relics, in a real run ----
        RunEngine engine = Engine(full);
        var offered = new Dictionary<string, HashSet<string>> { { "MAGE", new HashSet<string>() }, { "WARRIOR", new HashSet<string>() } };
        foreach (string cls in offered.Keys.ToList())
            for (long seed = 0; seed < 60; seed++)
            {
                RunState state = engine.Start(cls, cls == "MAGE" ? "HERO_08" : "HERO_01", seed);
                for (int step = 0; step < 200 && state.Status == RunStatus.Active; step++)
                {
                    if (state.Offer == null) { engine.ResolveFight(state, RunFightResult.Won); continue; }
                    if (state.Offer.Kind == RunRewardKind.PassiveTreasure)
                        foreach (RunOption option in state.Offer.Options) offered[cls].UnionWith(option.Cards);
                    if (state.Offer.Kind == RunRewardKind.Shop)
                    {
                        Check(engine.ShopEntries(state, RunShopTab.Relics).Count == 0 && !engine.ShopTabs(state).Contains(RunShopTab.Relics),
                            "fightsOnly: the shop has no relic tab");
                        engine.Skip(state);
                    }
                    else engine.Choose(state, 0);
                }
            }
        Check(offered["MAGE"].Contains("CS2_127") && !offered["MAGE"].Contains("EX1_015"), "the Mage is offered the Mage relic and never the Warrior one");
        Check(offered["WARRIOR"].Contains("EX1_015") && !offered["WARRIOR"].Contains("CS2_127"), "the Warrior is offered the Warrior relic and never the Mage one");
        Check(offered["MAGE"].Contains("CS2_182") && offered["WARRIOR"].Contains("CS2_182"), "a neutral relic is offered to both");

        // ---- Relics only from fights: the black market and the events ----
        const string Market = "\"market\": {}, ";
        int marketRelics(RunDefinition d)
        {
            RunEngine e = Engine(d);
            int found = 0;
            for (long seed = 0; seed < 6; seed++)
            {
                RunState state = e.Start("MAGE", "HERO_08", seed);
                while (state.Offer != null) e.Choose(state, 0);
                state.Remix.Earn(RunCurrency.Gold, 100);
                e.OpenVisitForTest(state, RunRewardKind.Market);
                found += e.ShopTabs(state).SelectMany(t => e.ShopEntries(state, t)).Count(x => x.Choice == RunPlaceChoices.Relic);
            }
            return found;
        }
        Check(marketRelics(Def(Rarity + ", \"fightsOnly\": false", Market)) > 0, "without fightsOnly the black market sells relics");
        Check(marketRelics(Def(Rarity + ", \"fightsOnly\": true", Market)) == 0, "fightsOnly: the black market sells no relic");
        const string Events = "\"events\": { \"chance\": 100, \"list\": [\"boss\"] }, ";
        // The fixture's boss decks hold only CS2_172, one of the passive treasures: two more cards make the beaten boss's event
        // (as the events test in Program.cs does).
        int eventRelics(bool fightsOnly)
        {
            RunEngine e = Engine(RunDefinition.Parse(Program.WithShopRounds(fixture).Replace("\"version\": 1,", head + Events)
                .Replace(fixturePassive, Passive + Rarity + ", \"fightsOnly\": " + (fightsOnly ? "true" : "false") + ",")
                .Replace("\"deck\": [{ \"id\": \"CS2_172\", \"count\": ", "\"deck\": [{ \"id\": \"CS2_189\", \"count\": 1 }, { \"id\": \"CS2_168\", \"count\": 1 }, { \"id\": \"CS2_172\", \"count\": ")));
            int found = 0;
            for (long seed = 0; seed < 8; seed++)
            {
                RunState state = e.Start("MAGE", "HERO_08", seed);
                while (state.Offer != null) e.Choose(state, 0);
                e.ResolveFight(state, RunFightResult.Won);
                while (state.Offer != null && state.Offer.Kind != RunRewardKind.Shop) e.Choose(state, 0);
                if (e.EventOpen(state)) found += e.ShopPage(state).Count(x => x.Choice == RunEventChoices.Relic);
            }
            return found;
        }
        Check(eventRelics(false) > 0, "without fightsOnly the boss event gives a relic");
        Check(eventRelics(true) == 0, "fightsOnly: no event gives a relic");
        Elite(Def, playable, labelled, classCards);
        return checks;
    }
}
