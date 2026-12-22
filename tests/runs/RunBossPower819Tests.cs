using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// remix 8.19, bosses with tempo and answers ("bossPower", plugin/Runs/RunBossPower.cs; make_remix.py --boss-curve-fix,
// --boss-comeback, --boss-hand, --boss-treasures):
//   - Parsing: off unless the definition asks; the schedules and the curve fix's numbers; what is refused.
//   - CurveFix: at most 4 cards of 7+ and 7 of 6+, at least 10 minions of 3 or less, by minions of its class or neutral,
//     Taunt ones first, never Charge, Windfury or Stealth.
//   - Comeback: at least N board clears of its class or neutral, kept by the deck match.
//   - Hand: N cards out of the deck it fights with, on curve (each at most its turn's mana), a Taunt minion before another
//     of its cost, never burn, Charge, Windfury, Stealth or a weapon;
//     they play with the boss's golden copies (RunAffixCards.NpcCards, GameConfig.Player2StartingHandCards).
//   - Treasures: N of the run's passive treasures, never a withheld one, the run's own or the boss's relics.
//   - Elite: an elite fights with the next round's numbers.
//   - Tempo (remix 8.23): manaSpread (a cap on the boss's starting extra mana, the rest later; pacts on top, uncapped), noHandDiscount
//     (the extra hand never holds a cost-lowering affix) and refill; each off without its key.
// Program.Main calls Run with its card lookups and adds the checks to its count.
internal static class RunBossPower819Tests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: boss power 8.19: " + message);
        checks++;
    }

    private static void Throws<T>(Action action, string message) where T : Exception
    {
        try { action(); }
        catch (T) { checks++; return; }
        throw new InvalidOperationException("FAIL: boss power 8.19: " + message + " (no " + typeof(T).Name + ")");
    }

    private static Func<string, bool> playable, labelled;
    private static Func<string, IEnumerable<string>> classCards;

    // Every fixture boss fights with this deck: 24 cards, 7 of cost 7 or more (two Mountain Giants), 9 minions of 3 or less (two
    // of them Charge), one board clear (Flamestrike), burn (Fireball).
    private const string Deck = "\"deck\": [{ \"id\": \"CS2_168\", \"count\": 2 }, { \"id\": \"CS2_172\", \"count\": 2 }, { \"id\": \"CS2_120\", \"count\": 2 }, "
        + "{ \"id\": \"CS2_182\", \"count\": 2 }, { \"id\": \"CS2_119\", \"count\": 2 }, { \"id\": \"CS2_200\", \"count\": 2 }, { \"id\": \"CS2_186\", \"count\": 2 }, "
        + "{ \"id\": \"CS2_201\", \"count\": 2 }, { \"id\": \"EX1_105\", \"count\": 2 }, { \"id\": \"CS2_032\", \"count\": 1 }, { \"id\": \"CS2_029\", \"count\": 2 }, "
        + "{ \"id\": \"CS2_146\", \"count\": 1 }, { \"id\": \"CS2_124\", \"count\": 2 }]";
    // The swaps' pool: Mage and neutral minions of 2..4 (three of them Taunt: CS2_121, CS2_127, CS2_179), a Charge one (CS2_131),
    // a Stealth one (EX1_017) and a Warlock one (CS2_065) that never come.
    private const string CurveBucket = "{ \"id\": \"mage-curve\", \"class\": \"MAGE\", \"title\": \"LOOTA_Mage_25\", \"source\": \"fixture\", \"cards\": "
        + "[\"CS2_172\", \"CS2_120\", \"CS2_182\", \"CS2_119\", \"CS2_121\", \"CS2_127\", \"CS2_179\", \"EX1_015\", \"EX1_582\", \"CS2_142\", \"CS2_118\", \"CS2_131\", \"EX1_017\", \"CS2_065\", \"EX1_312\"] },";
    private static bool Taunt(string id) => Regex.IsMatch(EngineCards.FromId(id)?.Text ?? "", @"\bTaunt\b");
    private const string Tags = "\"tags\": { \"aoe\": [\"CS2_032\", \"CS2_028\", \"EX1_312\"], \"removal\": [\"CS2_022\"], \"burn\": [\"CS2_029\"], \"charge\": [\"CS2_124\"] }";
    private const string Full = "\"curveFix\": { \"fromRound\": 4 }, \"comeback\": [{ \"fromRound\": 4, \"cards\": 1 }, { \"fromRound\": 6, \"cards\": 2 }], "
        + "\"hand\": [{ \"fromRound\": 4, \"cards\": 2 }, { \"fromRound\": 6, \"cards\": 3 }], "
        + "\"treasures\": [{ \"fromRound\": 4, \"cards\": 1 }, { \"fromRound\": 6, \"cards\": 3 }], \"treasureWithheld\": [\"CS2_171\"], " + Tags;
    private static readonly string[] Unsafe = { "CS2_029", "CS2_124", "CS2_146", "CS2_131", "EX1_017" };

    internal static int Run(Func<string, bool> isPlayable, Func<string, bool> isLabelled, Func<string, IEnumerable<string>> cardsOfClass)
    {
        checks = 0;
        playable = isPlayable;
        labelled = isLabelled;
        classCards = cardsOfClass;
        Parsing();
        CurveFixAndComeback();
        Hand();
        StartingHandCards();
        Runs();
        Elite();
        Tempo();
        return checks;
    }

    internal static string Fixture(bool map = false)
    {
        string fixture = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", "complete-run.json"));
        // A boss's deck is a list of { "id", "count" } rows; a class's start deck is a list of ids and stays.
        fixture = Regex.Replace(fixture, "\"deck\": \\[\\{[^\\]]*\\]", m => Deck);
        fixture = fixture.Replace("\"buckets\": [", "\"buckets\": [ " + CurveBucket);
        if (map) fixture = Program.WithLabRounds(Program.WithShopRounds(fixture));
        return fixture;
    }

    private static RunDefinition Def(string power, string more = "", bool map = false)
    {
        string head = "\"version\": 1, " + (map ? Program.ShopBlock + " " + Program.LabBlock + " " : "") + more
            + (power == null ? "" : "\"bossPower\": { " + power + " }, ");
        return RunDefinition.Parse(Fixture(map).Replace("\"version\": 1,", head));
    }

    private static RunAdmission Admit(RunDefinition def) => RunAdmission.Evaluate(def, playable, labelled, classCards, RunAffixCards.Engine);

    private static void Parsing()
    {
        RunDefinition plain = Def(null), full = Def(Full);
        Check(plain.Bosses.Count == 12 && plain.Bosses.All(b => b.Deck.Count == 24) && plain.Classes.All(c => c.Deck.Count == 10),
            "the fixture's twelve bosses fight with the 24-card test deck; the start decks stay");
        Check(plain.Remix.BossPower == null && !plain.Remix.Any, "off unless the definition asks");
        RunBossPower p = full.Remix.BossPower;
        Check(p != null && full.Remix.Any, "the block is read");
        Check(new[] { 1, 2, 3, 4, 5, 6, 7, 8 }.Select(p.HandAt).SequenceEqual(new[] { 0, 0, 0, 2, 2, 3, 3, 3 }), "hand: 0 before round 4, 2 from 4, 3 from 6");
        Check(new[] { 3, 4, 5, 6, 8 }.Select(p.ComebackAt).SequenceEqual(new[] { 0, 1, 1, 2, 2 }), "comeback: 1 from round 4, 2 from 6");
        Check(new[] { 3, 4, 5, 6, 8 }.Select(p.TreasuresAt).SequenceEqual(new[] { 0, 1, 1, 3, 3 }), "treasures: 1 from round 4, 3 from 6");
        Check(!p.CurveFixAt(3) && p.CurveFixAt(4) && p.CurveFixAt(8) && p.CurveFix.MaxCost7 == 4 && p.CurveFix.MaxCost6 == 7 && p.CurveFix.EarlyMinions == 10
            && p.CurveFix.EarlyCost == 3 && p.CurveFix.FillMin == 2 && p.CurveFix.FillMax == 4, "curve fix: from round 4, the default numbers");
        Check(p.TreasureWithheld.Contains("CS2_171") && p.Tags["aoe"].Contains("CS2_032"), "withheld treasures and tags are read");
        void Rejects(string power, string why) => Throws<InvalidDataException>(() => Def(power), why);
        Rejects("\"hands\": []", "an unknown key is refused");
        Rejects("\"hand\": [{ \"fromRound\": 6, \"cards\": 2 }, { \"fromRound\": 4, \"cards\": 1 }]", "steps out of order are refused");
        Rejects("\"hand\": [{ \"fromRound\": 9, \"cards\": 1 }]", "a round past the run's last is refused");
        Rejects("\"treasures\": [{ \"fromRound\": 4, \"cards\": 11 }]", "more than 10 is refused");
        Rejects("\"comeback\": [{ \"fromRound\": 4, \"cards\": 1 }]", "board clears need the aoe tags");
        Rejects("\"curveFix\": { \"fromRound\": 4, \"maxCost7\": 5, \"maxCost6\": 4 }", "maxCost6 below maxCost7 is refused");
        Rejects("\"curveFix\": { \"fromRound\": 4, \"fillMax\": 7 }", "a fill of 6 or more is refused");
        Rejects("\"curveFix\": { \"round\": 4 }", "a curve fix without its round is refused");
        // The shared schedule reader: bossMana and bossGolden read through it too.
        var golden = RunDefinition.Parse(Fixture().Replace("\"version\": 1,", "\"version\": 1, \"bossGolden\": [{ \"fromRound\": 3, \"cards\": 1 }, { \"fromRound\": 6, \"cards\": 4 }], "));
        Check(new[] { 2, 3, 5, 6, 8 }.Select(golden.Remix.BossGoldenAt).SequenceEqual(new[] { 0, 1, 1, 4, 4 }), "bossGolden reads through RunSchedule");
    }

    private static void CurveFixAndComeback()
    {
        RunDefinition def = Def(Full);
        RunAdmission admission = Admit(def);
        IRunAffixCards cards = admission.AffixCards;
        RunBossPower power = def.Remix.BossPower;
        var pool = new HashSet<string>(def.Buckets.SelectMany(b => b.Cards));
        int swapped = 0, guarded = 0, unguarded = 0;
        foreach (RunBoss boss in def.Bosses)
        {
            Check(power.Shape(def, admission, boss, boss.Deck, null, 3, 7, out var none) == null && none.Count == 0, boss.Id + ": nothing before round 4");
            foreach (int round in new[] { 4, 5, 6, 8 })
            {
                string what = boss.Id + " r" + round;
                var shaped = power.Shape(def, admission, boss, boss.Deck, null, round, 7, out var keep);
                Check(shaped != null && shaped.Count == boss.Deck.Count, what + ": a shaped deck of the same size");
                Check(shaped.SequenceEqual(power.Shape(def, admission, boss, boss.Deck, null, round, 7, out _)), what + ": the same for the seed");
                Check(shaped.Count(id => cards.CostOf(id) >= 7) <= 4 && shaped.Count(id => cards.CostOf(id) >= 6) <= 7, what + ": at most 4 cards of 7+ and 7 of 6+");
                Check(shaped.Count(id => cards.TypeOf(id) == "MINION" && cards.CostOf(id) <= 3) >= 10, what + ": at least 10 minions of 3 or less");
                var added = shaped.Where(id => !boss.Deck.Contains(id)).ToList();
                swapped += added.Count;
                Check(added.All(id => !Unsafe.Contains(id) && id != "CS2_065" && id != "EX1_312" && admission.CanPlay(id) && pool.Contains(id)),
                    what + ": the new cards are of the pool, its class or neutral, never Charge or Stealth (" + string.Join(", ", added) + ")");
                guarded += added.Count(Taunt);
                unguarded += added.Count(id => !Taunt(id) && !power.Tags["aoe"].Contains(id));
                Check(added.Where(id => id != "CS2_028").All(id => cards.TypeOf(id) == "MINION" && cards.CostOf(id) >= 2 && cards.CostOf(id) <= 4),
                    what + ": the curve's new cards are minions of 2..4");
                int clears = shaped.Count(power.Tags["aoe"].Contains);
                Check(clears >= power.ComebackAt(round) && keep.Count == power.ComebackAt(round) && keep.All(power.Tags["aoe"].Contains),
                    what + ": " + clears + " board clears, at least " + power.ComebackAt(round) + ", the deck match keeps them");
                if (boss.Board.Count > 0)
                    Check(boss.Board.All(b => shaped.Count(c => c == b) >= boss.Deck.Count(c => c == b)), what + ": its board's cards are never traded");
            }
        }
        Check(swapped > 0, "the curve fix traded cards (" + swapped + ")");
        // The pool's Taunt minions come first in each pool's order: most of the minions traded in guard the boss.
        Check(guarded > unguarded, "the curve fix takes Taunt minions first (" + guarded + " Taunt, " + unguarded + " others)");
        // Core cards go last: the Mountain Giants stay, the other dear cards go.
        RunBoss any = def.Bosses[0];
        var withCore = power.Shape(def, admission, any, any.Deck, new[] { "EX1_105" }, 4, 7, out _);
        Check(withCore.Count(id => id == "EX1_105") == 2 && withCore.Count(id => cards.CostOf(id) >= 7) <= 4, "the core's dear cards stay; the others make room");
        // Off: a block without curve fix or board clears changes nothing.
        RunBossPower handOnly = Def("\"hand\": [{ \"fromRound\": 4, \"cards\": 2 }], " + Tags).Remix.BossPower;
        Check(handOnly.Shape(def, admission, any, any.Deck, null, 8, 7, out _) == null, "without curveFix and comeback the deck is its own");
    }

    private static void Hand()
    {
        RunDefinition def = Def(Full);
        RunAdmission admission = Admit(def);
        IRunAffixCards cards = admission.AffixCards;
        RunBossPower power = def.Remix.BossPower;
        foreach (RunBoss boss in def.Bosses)
            foreach (int round in new[] { 3, 4, 6, 8 })
                foreach (int mana in new[] { 0, 1, 2, 3, 5 })
                {
                    string what = boss.Id + " r" + round + " mana " + mana;
                    var deck = (power.Shape(def, admission, boss, boss.Deck, null, round, 7, out _) ?? boss.Deck).ToList();
                    var rest = deck.ToList();
                    var hand = power.TakeHand(cards, boss, rest, mana, null, round, 11);
                    // remix 8.45: never past the opening hand cap (RunBossPower.HandRoom).
                    int expected = Math.Min(power.HandAt(round), RunBossPower.HandRoom(null));
                    Check(hand.Count == expected, what + ": " + expected + " cards (" + hand.Count + ")");
                    Check(hand.Concat(rest).OrderBy(id => id).SequenceEqual(deck.OrderBy(id => id)), what + ": the hand leaves the deck");
                    // Each card fits the mana of its turn: turn 1 has the starting mana + 1, turn 2 + 2, turn 3 + 3.
                    Check(hand.Select((id, i) => cards.CostOf(id) <= mana + i + 1).All(x => x), what + ": every extra card fits its turn's mana ("
                        + string.Join(", ", hand.Select(id => id + " " + cards.CostOf(id))) + ")");
                    Check(hand.All(id => cards.CostOf(id) <= mana + 3), what + ": no extra card costs more than its third turn's mana");
                    Check(hand.All(id => !Unsafe.Contains(id) && cards.TypeOf(id) != "WEAPON"), what + ": never burn, Charge, Stealth or a weapon");
                    // A minion without Taunt only when no Taunt minion of its cost was left to take.
                    for (int i = 0; i < hand.Count; i++)
                    {
                        string card = hand[i];
                        var left = rest.Concat(hand.Skip(i + 1));
                        if (cards.TypeOf(card) == "MINION" && !Taunt(card))
                            Check(!left.Any(id => cards.TypeOf(id) == "MINION" && Taunt(id) && !Unsafe.Contains(id) && cards.CostOf(id) == cards.CostOf(card)),
                                what + ": a Taunt minion of the same cost goes first (" + card + ")");
                    }
                    var again = deck.ToList();
                    Check(hand.SequenceEqual(power.TakeHand(cards, boss, again, mana, null, round, 11)), what + ": the same for the seed");
                    if (hand.Count > 0 && mana == 0)
                        Check(cards.CostOf(hand[0]) == 1 && cards.TypeOf(hand[0]) == "MINION" && cards.CostOf(hand[1]) == 2,
                            what + ": on curve, a 1-drop minion for turn 1 and a 2-drop for turn 2");
                }
        // A card holding a Rush affix (Charge on its golden copy) never comes.
        RunBoss boss0 = def.Bosses[0];
        var affixes = new Dictionary<string, IReadOnlyList<string>> { { "CS2_168", new[] { "rush" } } };
        Check(!power.TakeHand(cards, boss0, boss0.Deck.ToList(), 0, affixes, 6, 11).Contains("CS2_168"), "a card with a Rush affix stays in the deck");
        // remix 8.45: the boss's start-of-game draws come out of the extra hand (it burned cards with ten in hand).
        Check(RunBossPower.HandRoom(null) == 2 && RunBossPower.HandRoom(new[] { "LOOTA_804" }) == 0,
            "the extra hand leaves room for the opening hand, its first draw and Small Backpacks");
        Check(power.TakeHand(cards, boss0, boss0.Deck.ToList(), 0, null, 8, 11, new[] { "LOOTA_804" }).Count == 0,
            "a boss with Small Backpacks takes no extra hand");
        // The deck never goes below its floor.
        var small = boss0.Deck.Take(RunBossPower.MinimumDeck + 1).ToList();
        Check(power.TakeHand(cards, boss0, small, 0, null, 8, 11).Count <= 1 && small.Count >= RunBossPower.MinimumDeck, "the hand leaves at least " + RunBossPower.MinimumDeck + " cards in the deck");
    }

    // The boss's extra hand plays with its golden copies, through the engine's built starting hand.
    private static void StartingHandCards()
    {
        var spec = new EncounterSpec {
            NpcDeck = Enumerable.Repeat("CS2_182", 10).ToList(), NpcHand = new[] { "CS2_120" },
            NpcGolden = new Dictionary<string, int> { { "CS2_120", 1 } },
        };
        var deck = RunAffixCards.NpcCards(spec, out var hand);
        Check(hand.Count == 1 && hand[0].Id == "CS2_120" && hand[0][GameTag.PREMIUM] == 1 && hand[0][GameTag.ATK] == EngineCards.FromId("CS2_120")[GameTag.ATK]
            && deck.Count == 10 && deck.All(c => c[GameTag.PREMIUM] != 1), "NpcCards: the hand's card takes the golden copy, the deck stays plain");
        Game Start(GameConfig config)
        {
            config.StartPlayer = 1; config.Player1HeroClass = CardClass.MAGE; config.Player2HeroClass = CardClass.WARRIOR;
            config.Player1Deck = Enumerable.Repeat("CS2_182", 10).Select(EngineCards.FromId).ToList();
            config.Player2Deck = deck; config.Shuffle = false; config.SkipMulligan = true; config.History = false; config.RandomSeed = 5;
            var game = new Game(config);
            game.StartGame();
            return game;
        }
        Game built = Start(new GameConfig { Player2StartingHandCards = hand });
        Check(built.Player2.HandZone.Any(c => c.Card == hand[0] && c[GameTag.PREMIUM] == 1), "the engine puts the built card in the boss's hand");
        Game plain = Start(new GameConfig { Player2StartingHand = new[] { "CS2_120" } });
        Check(plain.Player2.HandZone.Any(c => c.Card.Id == "CS2_120" && c[GameTag.PREMIUM] != 1), "the ids still give plain cards");
        Game none = Start(new GameConfig());
        Check(none.Player2.HandZone.All(c => c.Card.Id != "CS2_120"), "no extra hand unless asked");
    }

    // Whole runs: the encounter, the spec and the match agree, round by round, and the knobs are off without the block.
    private static void Runs()
    {
        const string more = "\"bossDeckMatch\": true, \"bossGolden\": [{ \"fromRound\": 4, \"cards\": 3 }], ";
        RunDefinition def = Def(Full, more), plain = Def(null, more);
        RunEngine engine = new RunEngine(Admit(def), allowIncomplete: true), plainEngine = new RunEngine(Admit(plain), allowIncomplete: true);
        RunBossPower power = def.Remix.BossPower;
        int hands = 0, treasures = 0;
        foreach (long seed in new long[] { 42, 43, 44 })
        {
            RunState run = engine.Start("MAGE", "HERO_08", seed), twin = plainEngine.Start("MAGE", "HERO_08", seed);
            for (int round = 1; round <= 8 && run.Status == RunStatus.Active; round++)
            {
                string what = "run " + seed + " r" + round;
                RunEncounter e = engine.NextEncounter(run), p = plainEngine.NextEncounter(twin);
                EncounterSpec spec = e.ToSpec(def), plainSpec = p.ToSpec(plain);
                Check(p.BossHand == null && p.BossTreasures == null && plainSpec.NpcHand == null, what + ": off without the block");
                Check(e.Boss.Id == p.Boss.Id, what + ": the same boss");
                var cards = spec.NpcDeck.Concat(spec.NpcHand ?? new string[0]).ToList();
                if (round < 4)
                    Check(cards.OrderBy(c => c).SequenceEqual(plainSpec.NpcDeck.OrderBy(c => c)) && e.BossHand == null && e.BossTreasures == null && spec.NpcStartingMana == plainSpec.NpcStartingMana,
                        what + ": before round 4 the boss is the same");
                else
                {
                    // remix 8.45: the extra hand leaves room for what the boss's loadout draws at the start (RunBossPower.HandRoom).
                    int extra = Math.Min(power.HandAt(round), RunBossPower.HandRoom(spec.NpcLoadout));
                    Check((e.BossHand?.Count ?? 0) == extra && (spec.NpcHand ?? new string[0]).SequenceEqual(e.BossHand ?? new string[0]),
                        what + ": " + extra + " extra cards in hand, on the spec (" + (e.BossHand?.Count ?? 0) + ")");
                    Check((e.BossHand ?? new List<string>()).Select((id, i) => RunAffixCards.Engine.CostOf(id) <= e.BossStartingMana + i + 1).All(x => x),
                        what + ": the extra cards fit the boss's mana on its turns 1-3");
                    Check(cards.Count(power.Tags["aoe"].Contains) >= power.ComebackAt(round), what + ": the deck it fights with keeps " + power.ComebackAt(round) + " board clears");
                    Check(cards.Count == plainSpec.NpcDeck.Count, what + ": hand and deck hold as many cards as the deck match gives");
                    int golden = e.BossGolden?.Values.Sum() ?? 0;
                    var deck = RunAffixCards.NpcCards(spec, out var hand);
                    Check(deck.Concat(hand).Count(c => c[GameTag.PREMIUM] == 1) == golden && golden == 3, what + ": the golden copies are over hand and deck (" + golden + ")");
                    var pool = def.PassiveTreasures.Where(t => t != "CS2_171" && !run.Passives.Contains(t)).ToList();
                    Check((e.BossTreasures?.Count ?? 0) == Math.Min(power.TreasuresAt(round), pool.Count) && (e.BossTreasures ?? new string[0]).All(pool.Contains),
                        what + ": " + power.TreasuresAt(round) + " of the run's passive treasures, never withheld or the run's own");
                    Check((e.BossTreasures ?? new string[0]).All(spec.NpcLoadout.Contains), what + ": they are the boss's loadout");
                    RunEncounter again = engine.NextEncounter(run);
                    Check((again.BossHand ?? new List<string>()).SequenceEqual(e.BossHand ?? new List<string>()) && (again.BossTreasures ?? new string[0]).SequenceEqual(e.BossTreasures ?? new string[0])
                        && again.ToSpec(def).NpcDeck.SequenceEqual(spec.NpcDeck), what + ": the same seed gives the same boss");
                    hands += e.BossHand?.Count ?? 0;
                    treasures += e.BossTreasures?.Count ?? 0;
                }
                engine.ResolveFight(run, RunFightResult.Won);
                plainEngine.ResolveFight(twin, RunFightResult.Won);
                while (run.Offer != null) engine.Choose(run, 0);
                while (twin.Offer != null) plainEngine.Choose(twin, 0);
            }
        }
        Check(hands > 0 && treasures > 0, "the runs met extra hands (" + hands + ") and boss treasures (" + treasures + ")");
        Console.WriteLine("boss power 8.19: " + hands + " extra hand cards and " + treasures + " boss treasures in 3 runs");
    }

    // remix 8.23: manaSpread, noHandDiscount and refill.
    private static void Tempo()
    {
        const string spread = "\"manaSpread\": { \"cap\": 3 }, \"noHandDiscount\": [\"cost-0\", \"cost-1\", \"cost-2\", \"lightened\"], "
            + "\"refill\": { \"fromRound\": 3, \"hand\": 2, \"cards\": 1 }";
        void Rejects(string power, string why) => Throws<InvalidDataException>(() => Def(power), why);
        Rejects("\"manaSpread\": { \"cap\": 11 }", "a mana cap past 10 is refused");
        Rejects("\"manaSpread\": { \"cap\": 3, \"from\": 3 }", "an unknown manaSpread key is refused");
        Rejects("\"refill\": { \"fromRound\": 3, \"hand\": 2, \"cards\": 0 }", "a refill of no cards is refused");
        Rejects("\"refill\": { \"fromRound\": 9, \"hand\": 2, \"cards\": 1 }", "a refill from a round past the run's last is refused");
        RunBossPower p = Def(spread).Remix.BossPower;
        Check(p.ManaCap == 3 && p.SpreadStart(5) == 3 && p.SpreadStart(2) == 2 && p.NoHandDiscount.Contains("cost-2") && p.RefillHandAt(2) == 0
            && p.RefillHandAt(3) == 2 && p.RefillCardsAt(8) == 1, "tempo: the numbers are read");
        Check(Def("\"hand\": [{ \"fromRound\": 4, \"cards\": 1 }]").Remix.BossPower.SpreadStart(5) == 5, "tempo: without manaSpread nothing is capped");

        // Whole fights: the mana split (4 extra mana from round 3 on, 6 from round 5), the pacts on top, and the refill.
        const string mana = "\"bossMana\": [{ \"fromRound\": 3, \"mana\": 4 }, { \"fromRound\": 5, \"mana\": 6 }], ";
        RunDefinition on = Def(spread, mana), off = Def("\"hand\": [{ \"fromRound\": 4, \"cards\": 1 }]", mana);
        RunEngine engine = new RunEngine(Admit(on), allowIncomplete: true), plainEngine = new RunEngine(Admit(off), allowIncomplete: true);
        RunState run = engine.Start("MAGE", "HERO_08", 77), twin = plainEngine.Start("MAGE", "HERO_08", 77);
        for (int round = 1; round <= 5; round++)
        {
            RunEncounter e = engine.NextEncounter(run), p0 = plainEngine.NextEncounter(twin);
            EncounterSpec spec = e.ToSpec(on), plainSpec = p0.ToSpec(off);
            int total = p0.BossStartingMana;
            Check(plainSpec.NpcManaLater == 0 && plainSpec.NpcRefillHand == 0 && plainSpec.NpcRefillCards == 0 && p0.BossHandAffixes == null, "tempo r" + round + ": off without the keys");
            Check(e.BossStartingMana == Math.Min(total, 3) && spec.NpcStartingMana == e.BossStartingMana && e.BossManaLater == total - e.BossStartingMana
                && spec.NpcManaLater == e.BossManaLater, "tempo r" + round + ": " + total + " mana: starts with " + Math.Min(total, 3) + ", " + (total - Math.Min(total, 3)) + " later");
            Check(spec.NpcRefillHand == (round >= 3 ? 2 : 0) && spec.NpcRefillCards == (round >= 3 ? 1 : 0), "tempo r" + round + ": the refill from round 3");
            Check(engine.NextEncounter(run).BossManaLater == e.BossManaLater, "tempo r" + round + ": the same seed gives the same split");
            run.Remix.Pacts = 2;
            twin.Remix.Pacts = 2;
            RunEncounter paid = engine.NextEncounter(run), paidPlain = plainEngine.NextEncounter(twin);
            Check(paid.BossStartingMana == Math.Min(10, Math.Min(total, 3) + 2) && paid.BossManaLater == e.BossManaLater
                && paidPlain.BossStartingMana == Math.Min(10, total + 2), "tempo r" + round + ": the pacts stay on top of the cap, uncapped");
            run.Remix.Pacts = 0;
            twin.Remix.Pacts = 0;
            engine.ResolveFight(run, RunFightResult.Won);
            plainEngine.ResolveFight(twin, RunFightResult.Won);
            while (run.Offer != null) engine.Choose(run, 0);
            while (twin.Offer != null) plainEngine.Choose(twin, 0);
        }

        // The extra hand's affixes: a cost-lowering one is rerolled to another the card may take; the others stay; same seed, same reroll.
        RunDefinition affixed = RunDefinition.Parse(Fixture().Replace("\"version\": 1,", "\"version\": 1, " + Program.AffixBlock + " \"bossPower\": { " + spread + " }, "));
        RunBossPower rule = affixed.Remix.BossPower;
        RunBoss boss = affixed.Bosses[0];
        var held = new Dictionary<string, IReadOnlyList<string>> { { "CS2_172", new[] { "cost-2", "taunt" } }, { "CS2_182", new[] { "cost-1" } }, { "CS2_120", new[] { "sharpened" } } };
        var hand = new[] { "CS2_172", "CS2_182", "CS2_120" };
        var re = rule.HandAffixes(affixed.Affixes, RunAffixCards.Engine, hand, held, 5, 99, boss);
        Check(re != null && re.Keys.OrderBy(k => k).SequenceEqual(new[] { "CS2_172", "CS2_182" }), "no discount: only the hand cards that held a cost-lowering affix are rewritten");
        Check(re.Values.All(l => l.Count > 0 && !l.Any(rule.NoHandDiscount.Contains)) && re["CS2_172"].Contains("taunt") && re["CS2_172"].Count == 2 && re["CS2_182"].Count == 1,
            "no discount: the affix points stay spent on another affix, the rest are kept");
        var again = rule.HandAffixes(affixed.Affixes, RunAffixCards.Engine, hand, held, 5, 99, boss);
        Check(again.Keys.SequenceEqual(re.Keys) && again.All(pair => pair.Value.SequenceEqual(re[pair.Key])), "no discount: the same seed rerolls the same way");
        Check(rule.HandAffixes(affixed.Affixes, RunAffixCards.Engine, new[] { "CS2_120" }, held, 5, 99, boss) == null, "no discount: nothing to change gives none");
        Check(held["CS2_172"].Contains("cost-2"), "no discount: the boss's own affixes are not touched");
        var spec2 = new EncounterSpec { NpcDeck = new[] { "CS2_172", "CS2_172", "CS2_182" }, NpcHand = new[] { "CS2_172" }, NpcAffixes = held, NpcHandAffixes = re };
        var deck = RunAffixCards.NpcCards(spec2, out var hand2);
        Check(hand2.Count == 1 && deck.Count == 3 && hand2[0].Cost == EngineCards.FromId("CS2_172").Cost && deck[0].Cost < EngineCards.FromId("CS2_172").Cost,
            "no discount: the hand copy costs its printed cost, the deck copies keep their discount");
    }

    // An elite fights with the next round's numbers: from round 3 on, at round 2 only the elite has them.
    private static void Elite()
    {
        string power = "\"hand\": [{ \"fromRound\": 3, \"cards\": 2 }], \"treasures\": [{ \"fromRound\": 3, \"cards\": 2 }], " + Tags;
        RunDefinition def = Def(power, "\"map\": { \"eliteChance\": 100 }, ", map: true);
        var engine = new RunEngine(Admit(def), allowIncomplete: true) { MapRuns = true };
        RunState e = engine.Start("MAGE", "HERO_08", 103);
        while (e.Offer != null) engine.Choose(e, 0);
        engine.SelectMapFight(e, engine.MapLayout(e).Nodes.First(n => n.Row == 0).Id);
        Check(engine.NextEncounter(e).BossHand == null && engine.NextEncounter(e).BossTreasures == null, "elite: round 1 has none");
        engine.ResolveFight(e, RunFightResult.Won);
        while (e.Offer != null) { if (e.Offer.Kind == RunRewardKind.Shop) engine.Skip(e); else engine.Choose(e, 0); }
        RunMapLayout layout = engine.MapLayout(e);
        RunMapNode elite = layout.Nodes.Single(n => n.Row == 1 && n.Kind == RunMapKind.Elite), other = layout.Nodes.Single(n => n.Row == 1 && n.Kind == RunMapKind.Fight);
        RunState plainFight = e.Clone();
        engine.SelectMapFight(plainFight, other.Id);
        RunEncounter plain = engine.NextEncounter(plainFight);
        Check(plain.Round == 2 && plain.BossHand == null && plain.BossTreasures == null, "elite: a plain boss of round 2 has no extra hand or treasures");
        engine.SelectMapFight(e, elite.Id);
        RunEncounter hard = engine.NextEncounter(e);
        Check(hard.Round == 2 && hard.BossHand?.Count == 2 && hard.BossTreasures?.Count == 2, "elite: it fights with round 3's extra hand and treasures");
    }
}
