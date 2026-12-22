using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.37, the provisional boss rebalance (remix/README.md):
//   - RunBossPlan: a deck's plan is its specific archetype tags; a "chaos" card, or one of a tribe or mechanic the deck does not
//     play, is off plan; the "power" weights rank the rest, on plan first. Without archetypes every card is on plan.
//   - The curve fix and the board clears (RunBossPower.Shape) and the deck upgrade (RunBossDeckUpgrade) trade only on plan; a
//     curated ("planned") deck trades its weakest non-core cards for stronger ones of its plan, "keep" still keeps a deck.
//   - Treasures: "treasurePrefer" first, the final boss "finalTreasures" more (never an elite: RunEngine passes final).
//   - remix 8.39 (the user: the boss's power must enhance its game, never stall it): remix/bosses/boss-power.json withholds
//     Shadowcasting 101 and Ring of Refreshment, and a boss takes at most one "sustain" treasure (heal, armor, pure defence).
//   - Mana behind: a negative "bossMana" step puts the boss that many crystals behind (RunRound.BossManaBehind, the encounter
//     and its spec, GameConfig.Player2ManaBehind in a real game).
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunBossPlanTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: boss plan 8.37: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: boss plan 8.37: " + message + " (no " + typeof(T).Name + ")");
    }

    private static Func<string, bool> playable, labelled;
    private static Func<string, IEnumerable<string>> classCards;

    // The fixture deck (RunBossPower819Tests) plays Beasts: Bloodfen Raptor, River Crocolisk, Oasis Snapjaw and Core Hound, two
    // of each. The swap pool's Silverback Patriarch is a Beast with Taunt (on plan, the strongest); Magma Rager an Elemental and
    // Dalaran Mage and Kobold Geomancer Spell Damage (off plan); Tinkmaster plays random (chaos).
    private static readonly Dictionary<string, string[]> Tags = new Dictionary<string, string[]> {
        { "CS2_172", new[] { "beast" } }, { "CS2_120", new[] { "beast" } }, { "CS2_119", new[] { "beast" } }, { "CS2_201", new[] { "beast" } },
        { "CS2_121", new[] { "taunt" } }, { "CS2_127", new[] { "beast", "taunt" } }, { "CS2_179", new[] { "taunt" } },
        { "EX1_015", new[] { "draw" } }, { "EX1_582", new[] { "spell-damage" } }, { "CS2_142", new[] { "spell-damage" } },
        { "CS2_118", new[] { "elemental" } }, { "CS2_131", new[] { "charge" } }, { "EX1_017", new[] { "beast", "stealth" } },
        { "CS2_065", new[] { "demon", "taunt" } }, { "EX1_312", new[] { "aoe" } }, { "CS2_032", new[] { "aoe", "spell" } },
        { "EX1_083", new[] { "chaos" } } };
    private const string Plan = "\"plan\": { \"power\": { \"removal\": 3, \"aoe\": 3, \"draw\": 2, \"taunt\": 2, \"chaos\": -4 } }";
    private const string Power = "\"curveFix\": { \"fromRound\": 4 }, \"comeback\": [{ \"fromRound\": 4, \"cards\": 1 }], "
        + "\"treasures\": [{ \"fromRound\": 4, \"cards\": 1 }], \"treasureWithheld\": [\"CS2_171\"], \"treasurePrefer\": [\"CS2_119\"], "
        + "\"finalTreasures\": 2, \"tags\": { \"aoe\": [\"CS2_032\", \"EX1_312\"] }";

    private static string Archetypes()
    {
        var block = (Dictionary<string, object>)MiniJSON.Json.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "remix", "archetypes.json")));
        var cards = new MiniJSON.JsonNode();
        foreach (var row in Tags) { var list = new MiniJSON.JsonList(); list.AddRange(row.Value); cards[row.Key] = list; }
        block["cards"] = cards;
        return "\"archetypes\": " + MiniJSON.Json.Serialize(block) + ", ";
    }

    private static RunDefinition Def(bool archetypes, string power, string more = "") =>
        RunDefinition.Parse(RunBossPower819Tests.Fixture().Replace("\"version\": 1,", "\"version\": 1, " + more
            + (archetypes ? Archetypes() : "") + (power == null ? "" : "\"bossPower\": { " + power + " }, ")));

    private static RunAdmission Admit(RunDefinition def) => RunAdmission.Evaluate(def, playable, labelled, classCards, RunAffixCards.Engine);

    internal static int Run(Func<string, bool> isPlayable, Func<string, bool> isLabelled, Func<string, IEnumerable<string>> cardsOfClass)
    {
        checks = 0;
        playable = isPlayable;
        labelled = isLabelled;
        classCards = cardsOfClass;
        Plans();
        Trades();
        Upgrade();
        Treasures();
        NoStall();
        BronzeSignetLate();
        ManaBehind();
        return checks;
    }

    private static void Plans()
    {
        RunDefinition def = Def(true, Power + ", " + Plan), bare = Def(false, Power);
        RunBossPlan rules = def.Remix.BossPower.Plan;
        Check(rules != null && rules.Power["chaos"] == -4 && bare.Remix.BossPower.Plan == null, "\"plan\" is read, and off without it");
        Throws<InvalidDataException>(() => Def(true, Power + ", \"plan\": { \"weights\": {} }"), "an unknown plan key is refused");
        Throws<InvalidDataException>(() => Def(true, Power + ", \"plan\": { \"power\": { \"aoe\": 11 } }"), "a weight past 10 is refused");
        RunBoss boss = def.Bosses[0];
        IRunAffixCards cards = Admit(def).AffixCards;
        RunBossPlan plan = RunBossPlan.Of(rules, def, boss.Deck, cards);
        Check(plan.Specific.SequenceEqual(new[] { "beast" }), "the fixture deck's plan is Beasts (" + string.Join(",", plan.Specific) + ")");
        Check(plan.OffPlan("CS2_118") && plan.OffPlan("EX1_582") && plan.OffPlan("EX1_083"), "an Elemental, a Spell Damage card and a chaos card are off plan");
        Check(!plan.OffPlan("CS2_121") && !plan.OffPlan("CS2_127") && !plan.OffPlan("EX1_312") && !plan.OffPlan("CS2_168"),
            "a Taunt minion, a Beast, a board clear and an untagged card fit the plan");
        Check(plan.Score("CS2_127") == 2 + RunBossPlan.OnPlanBonus && plan.Score("CS2_121") == 2 && plan.Score("EX1_083") == -4,
            "the score: Taunt 2, +3 on plan; chaos -4");
        var ranked = plan.Rank(new[] { "EX1_083", "CS2_118", "CS2_121", "CS2_127", "CS2_168" });
        Check(ranked.SequenceEqual(new[] { "CS2_127", "CS2_121", "CS2_168", "CS2_118", "EX1_083" }), "ranked: on plan and strongest first, off plan last ("
            + string.Join(",", ranked) + ")");
        RunBossPlan none = RunBossPlan.Of(null, bare, boss.Deck, cards);
        Check(!none.OffPlan("EX1_083") && none.Rank(new[] { "EX1_083", "CS2_118" }).SequenceEqual(new[] { "EX1_083", "CS2_118" }),
            "without archetypes nothing is off plan and the order stays");
    }

    // The curve fix and the board clear take only cards of the plan; without a plan they draw as before (an Elemental can come).
    private static void Trades()
    {
        RunDefinition def = Def(true, Power + ", " + Plan);
        RunAdmission admission = Admit(def);
        RunBossPower power = def.Remix.BossPower;
        int traded = 0;
        foreach (RunBoss boss in def.Bosses)
            foreach (long seed in new long[] { 1, 2, 3 })
            {
                var shaped = power.Shape(def, admission, boss, boss.Deck, null, 4, seed, out _);
                if (shaped == null) continue;
                var plan = RunBossPlan.Of(power.Plan, def, boss.Deck, admission.AffixCards);
                var before = boss.Deck.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
                var added = new List<string>();
                foreach (string c in shaped)
                    if (before.TryGetValue(c, out int n) && n > 0) before[c] = n - 1; else added.Add(c);
                traded += added.Count;
                Check(added.All(c => !plan.OffPlan(c)), boss.Id + " s" + seed + ": no off-plan card comes in (" + string.Join(",", added) + ")");
                Check(added.Contains("CS2_127"), boss.Id + " s" + seed + ": the strongest card of its plan comes first (Silverback Patriarch)");
            }
        Check(traded > 0, "the curve fix traded cards");
    }

    private static void Upgrade()
    {
        RunDefinition fixture = Def(true, Power + ", " + Plan);
        string planned = fixture.Bosses[0].Id, kept = fixture.Bosses[1].Id, plain = fixture.Bosses[2].Id;
        string upgrade = "\"bossDeckUpgrade\": { \"swaps\": [0, 0, 0, 4], \"costGain\": [1, 1, 1, 2], \"themeBuckets\": 2, "
            + "\"plannedSwaps\": [0, 0, 0, 6], \"planned\": [\"" + planned + "\"], \"keep\": [\"" + kept + "\"] }, ";
        RunDefinition def = Def(true, Power + ", " + Plan, upgrade);
        RunAdmission admission = Admit(def);
        RunBossDeckUpgrade up = def.Remix.BossDeckUpgrade;
        Check(up.Planned.Contains(planned) && up.SwapsAt(planned, 4) == 6 && up.SwapsAt(plain, 4) == 4 && up.SwapsAt(planned, 3) == 0,
            "planned decks follow plannedSwaps, the rest swaps");
        Throws<InvalidDataException>(() => Def(true, Power, upgrade.Replace("\"plannedSwaps\"", "\"plannedSwap\"")), "an unknown upgrade key is refused");
        Check(up.Apply(def, admission, def.Boss(kept), null, 4, 5) == null, "a kept deck is never upgraded");
        Check(up.Apply(def, admission, def.Boss(planned), null, 3, 5) == null, "a planned deck before its swaps is unchanged");
        foreach (string id in new[] { planned, plain })
        {
            RunBoss boss = def.Boss(id);
            var plan = RunBossPlan.Of(def.Remix.BossPower.Plan, def, boss.Deck, admission.AffixCards);
            var deck = up.Apply(def, admission, boss, null, 4, 5);
            Check(deck != null && deck.Count == boss.Deck.Count, id + ": upgraded at round 4");
            var before = boss.Deck.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
            var added = new List<string>();
            foreach (string c in deck)
                if (before.TryGetValue(c, out int n) && n > 0) before[c] = n - 1; else added.Add(c);
            var gone = before.Where(kv => kv.Value > 0).SelectMany(kv => Enumerable.Repeat(kv.Key, kv.Value)).ToList();
            Check(added.Count > 0 && added.Count <= up.SwapsAt(id, 4) && added.All(c => !plan.OffPlan(c)),
                id + ": at most its swaps, all on plan (" + string.Join(",", added) + ")");
            if (id == planned)
                Check(gone.Sum(plan.Score) < added.Sum(plan.Score) || gone.Any(plan.OffPlan),
                    id + ": a planned deck trades only for stronger cards (" + string.Join(",", gone) + " -> " + string.Join(",", added) + ")");
        }
    }

    private static void Treasures()
    {
        RunDefinition def = Def(true, Power + ", " + Plan);
        RunAdmission admission = Admit(def);
        RunBossPower power = def.Remix.BossPower;
        Check(power.FinalTreasures == 2 && power.TreasurePrefer.Contains("CS2_119"), "finalTreasures and treasurePrefer are read");
        Throws<InvalidDataException>(() => Def(true, Power.Replace("\"finalTreasures\": 2", "\"finalTreasures\": 11")), "more than 10 final treasures is refused");
        RunBoss boss = def.Bosses.Last();
        foreach (long seed in new long[] { 1, 2, 3, 4 })
        {
            var usual = power.TakeTreasures(def, admission, boss, new string[0], 8, seed);
            var final = power.TakeTreasures(def, admission, boss, new string[0], 8, seed, final: true);
            Check(usual.Count == 1 && usual[0] == "CS2_119", "s" + seed + ": the preferred treasure comes first");
            Check(final.Count == 3 && final[0] == "CS2_119" && !final.Contains("CS2_171"), "s" + seed + ": the final boss takes 2 more, never a withheld one");
        }
        // The run: an 8-round run's last boss is the final and takes its extra treasures (as many as the run has left); a fight
        // before it does not.
        var engine = new RunEngine(admission, allowIncomplete: true);
        RunState run = engine.Start("MAGE", "HERO_08", 42);
        for (int round = 1; round <= 8 && run.Status == RunStatus.Active; round++)
        {
            RunEncounter e = engine.NextEncounter(run);
            int pool = def.PassiveTreasures.Count(t => t != "CS2_171" && !run.Passives.Contains(t));
            int want = Math.Min(power.TreasuresAt(round) + (round == 8 ? power.FinalTreasures : 0), pool);
            Check((e.BossTreasures?.Count ?? 0) == want, "run r" + round + ": " + want + " boss treasures (" + (e.BossTreasures?.Count ?? 0) + ")");
            engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null) engine.Choose(run, 0);
        }
    }

    // remix 8.39 (the user: healing, Reborn or copies are fine while the boss threatens; a war of attrition with no danger is
    // not): Shadowcasting 101 (a 1/1 copy of its big minion costing (1) every turn) and Ring of Refreshment are withheld, never
    // preferred, never given; the "sustain" ones (mostly heal, Health, armor or pure defence) come at most one per boss, never as
    // a preferred one. The real boss-power.json on a pool of the real treasures.
    private static readonly string[] StallTreasures = { "PVPDR_AV_Passive04", "PVPDR_AV_Passive30" };
    private static readonly string[] SustainTreasures = { "DALA_728", "GILA_506", "PVPDR_BAR_Passive24", "ULDA_208", "PVPDR_BAR_Passive06" };

    private static void NoStall()
    {
        var spec = (Dictionary<string, object>)MiniJSON.Json.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "remix", "boss-power.json")));
        var treasures = (Dictionary<string, object>)spec["treasures"];
        List<string> Strings(object list) => ((IEnumerable<object>)list).Select(o => (string)o).ToList();
        List<string> withheld = Strings(treasures["withheld"]), prefer = Strings(treasures["prefer"]), sustain = Strings(treasures["sustain"]);
        var reasons = (Dictionary<string, object>)treasures["reasons"];
        Check(StallTreasures.All(withheld.Contains) && StallTreasures.All(reasons.ContainsKey) && !StallTreasures.Any(prefer.Contains),
            "the stall treasures are withheld with a reason and never preferred: missing " + string.Join(",", StallTreasures.Where(t => !withheld.Contains(t))));
        Check(SustainTreasures.All(sustain.Contains) && !sustain.Any(prefer.Contains) && !sustain.Any(withheld.Contains),
            "the sustain treasures are listed, none preferred or withheld (" + string.Join(",", sustain) + ")");

        // The rule as make_remix.py writes it; the boss asks for every treasure of the pool.
        string Json(IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(id => "\"" + id + "\"")) + "]";
        (RunDefinition, RunAdmission) Pool(List<string> pool)
        {
            string power = "\"treasures\": [{ \"fromRound\": 4, \"cards\": 10 }], \"treasureWithheld\": " + Json(withheld)
                + ", \"treasurePrefer\": " + Json(prefer) + ", \"treasureSustain\": " + Json(sustain)
                + ", \"finalTreasures\": " + Convert.ToInt32(treasures["final"]);
            string fixture = RunBossPower819Tests.Fixture().Replace("\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"]",
                "\"passive\": " + Json(pool));
            RunDefinition def = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossPower\": { " + power + " }, "));
            RunAdmission admission = Admit(def);
            Check(pool.All(admission.PassiveTreasures.Contains), "every treasure of the pool is admitted: "
                + string.Join(",", pool.Where(t => !admission.PassiveTreasures.Contains(t))));
            return (def, admission);
        }
        // Enough preferred ones: only those. Two preferred ones and the rest stall or sustain: the two, then one sustain only.
        var (full, fullAdmission) = Pool(StallTreasures.Concat(sustain).Concat(prefer).Distinct().ToList());
        var (thin, thinAdmission) = Pool(StallTreasures.Concat(sustain).Concat(prefer.Take(2)).Distinct().ToList());
        Check(new HashSet<string>(full.Remix.BossPower.TreasureSustain).SetEquals(sustain), "treasureSustain is read");
        foreach (RunBoss boss in full.Bosses)
            foreach (long seed in new long[] { 1, 2, 3, 4, 5 })
            {
                var given = full.Remix.BossPower.TakeTreasures(full, fullAdmission, boss, new string[0], 8, seed, final: true);
                Check(given.Count > 0 && !given.Any(StallTreasures.Contains) && given.All(prefer.Contains),
                    boss.Id + " s" + seed + ": only preferred treasures, never a stall one (" + string.Join(",", given) + ")");
                var few = thin.Remix.BossPower.TakeTreasures(thin, thinAdmission, boss, new string[0], 8, seed, final: true);
                Check(few.Count == 3 && few.Take(2).All(prefer.Contains) && sustain.Contains(few[2]) && !few.Any(StallTreasures.Contains),
                    boss.Id + " s" + seed + ": the preferred ones first, then one sustain treasure at most (" + string.Join(",", few) + ")");
            }
    }

    // remix 8.49 (the user: Bronze Signet, every drawn minion copied to the boss's hand, gives a boss too much): it is no longer
    // preferred, and a boss holds it only from round 7 on (boss-power.json "minRound", RunBossPower.TreasureMinRound). The real
    // boss-power.json rule on a pool of the preferred treasures plus Bronze Signet, every round asking for the whole pool.
    private const string BronzeSignet = "PVPDR_AV_Passive23";

    private static void BronzeSignetLate()
    {
        var spec = (Dictionary<string, object>)MiniJSON.Json.Deserialize(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "remix", "boss-power.json")));
        var treasures = (Dictionary<string, object>)spec["treasures"];
        List<string> Strings(object list) => ((IEnumerable<object>)list).Select(o => (string)o).ToList();
        List<string> prefer = Strings(treasures["prefer"]);
        var minRound = (Dictionary<string, object>)treasures["minRound"];
        Check(!prefer.Contains(BronzeSignet) && Convert.ToInt32(minRound[BronzeSignet]) == 7,
            "Bronze Signet is not preferred and a boss holds it from round 7 on");
        string Json(IEnumerable<string> ids) => "[" + string.Join(", ", ids.Select(id => "\"" + id + "\"")) + "]";
        var pool = prefer.Take(3).Append(BronzeSignet).ToList();
        string power = "\"treasures\": [{ \"fromRound\": 1, \"cards\": 10 }], \"treasurePrefer\": " + Json(prefer)
            + ", \"treasureMinRound\": { \"" + BronzeSignet + "\": " + Convert.ToInt32(minRound[BronzeSignet]) + " }";
        string fixture = RunBossPower819Tests.Fixture().Replace("\"passive\": [\"CS2_182\", \"CS2_120\", \"CS2_171\", \"CS2_172\", \"CS2_119\"]",
            "\"passive\": " + Json(pool));
        RunDefinition def = RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossPower\": { " + power + " }, "));
        RunAdmission admission = Admit(def);
        Check(admission.PassiveTreasures.Contains(BronzeSignet), "Bronze Signet is an admitted treasure of the pool");
        Check(def.Remix.BossPower.TreasureMinRound.TryGetValue(BronzeSignet, out int from) && from == 7, "treasureMinRound is read");
        Throws<InvalidDataException>(() => RunDefinition.Parse(fixture.Replace("\"version\": 1,", "\"version\": 1, \"bossPower\": { "
            + power.Replace(": 7 }", ": 0 }") + " }, ")), "a minimum round below 1 is refused");
        foreach (RunBoss boss in def.Bosses)
            foreach (long seed in new long[] { 1, 2, 3 })
                for (int round = 1; round <= def.Rounds.Count; round++)
                {
                    var given = def.Remix.BossPower.TakeTreasures(def, admission, boss, new string[0], round, seed, final: round == def.Rounds.Count);
                    Check(given.Contains(BronzeSignet) == (round >= 7), boss.Id + " s" + seed + " r" + round + ": Bronze Signet "
                        + (round >= 7 ? "can be held" : "is never held") + " (" + string.Join(",", given) + ")");
                }
        // The player's relic offers do not read it: the treasure stays in the run's pool.
        Check(def.PassiveTreasures.Contains(BronzeSignet), "Bronze Signet stays in the player's treasure pool");
    }

    private static void ManaBehind()
    {
        RunDefinition def = Def(false, null, "\"bossMana\": [{ \"fromRound\": 1, \"mana\": -1 }, { \"fromRound\": 2, \"mana\": 0 }], ");
        Check(def.Round(1).BossManaBehind == 1 && def.Rounds.Skip(1).All(r => r.BossManaBehind == 0)
            && def.Rounds.All(r => r.BossStartingMana == (r.Number == 8 ? 2 : 0)), "bossMana 1:-1,2:0: the round-1 boss 1 behind, the rest as before");
        Throws<InvalidDataException>(() => Def(false, null, "\"bossMana\": [{ \"fromRound\": 1, \"mana\": -4 }], "), "more than 3 behind is refused");
        var engine = new RunEngine(Admit(def), allowIncomplete: true);
        RunState run = engine.Start("MAGE", "HERO_08", 42);
        for (int round = 1; round <= 2; round++)
        {
            RunEncounter e = engine.NextEncounter(run);
            EncounterSpec spec = e.ToSpec(def);
            int want = round == 1 ? 1 : 0;
            Check(e.BossManaBehind == want && spec.NpcManaBehind == want, "round " + round + ": the boss is " + want + " crystal(s) behind on the spec");
            engine.ResolveFight(run, RunFightResult.Won);
            while (run.Offer != null) engine.Choose(run, 0);
        }
        // In a real game: the player's mana 1, 2, 3 against the boss's 0, 1, 2.
        var game = new Game(new GameConfig {
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, Player2ManaBehind = 1,
            Player1Deck = Enumerable.Repeat("CS2_120", 10).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_120", 10).Select(Cards.FromId).ToList(),
            StartPlayer = 1, Shuffle = false, SkipMulligan = true, SkipCoin = true, History = false, Logging = false, RandomSeed = 7 });
        game.StartGame();
        var player = new List<int>();
        var bossMana = new List<int>();
        for (int turn = 0; turn < 3; turn++)
        {
            player.Add(game.Player1.BaseMana);
            game.Process(EndTurnTask.Any(game.Player1));
            bossMana.Add(game.Player2.BaseMana);
            game.Process(EndTurnTask.Any(game.Player2));
        }
        Check(player.SequenceEqual(new[] { 1, 2, 3 }) && bossMana.SequenceEqual(new[] { 0, 1, 2 }),
            "in a game the boss is 1 crystal behind (" + string.Join(",", player) + " vs " + string.Join(",", bossMana) + ")");
    }
}
