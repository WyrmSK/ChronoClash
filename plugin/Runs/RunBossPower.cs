using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// "bossPower" (remix 8.19, remix/bosses/boss-power.json; the player, at Ascension 3: after the third boss the bosses had no
// board, no answer to a full board, too few cards in hand and no tempo). Each part is off without its key, and each reads the
// fight's tier round (an elite's or an enhanced boss's is the round above, RunEngine.NextEncounter):
//  - "curveFix": from its round on, the boss's deck keeps at most maxCost7 cards of cost 7 or more and maxCost6 of cost 6 or
//    more; the excess (non-core first, board clears last, the dearest first) is traded for minions of its class or neutral of cost
//    fillMin..fillMax. Then it holds at least earlyMinions minions of cost earlyCost or less, trading its dearest other
//    non-core cards for minions of cost fillMin..earlyCost.
//  - "comeback": from a round on, at least N board clears (the "aoe" cards of "tags") in its deck, of its class or neutral,
//    traded for its cheapest non-core cards. After the curve fix, so the clears stay; the deck match keeps them.
//  - "hand": from a round on, N more cards in hand after the mulligan, taken out of the deck it fights with, on curve: the
//    first one for its first turn's mana (its starting mana + 1), the next for its second turn's, and so on; of that cost or
//    the nearest below it, minions first, then removal or board clears. Never a weapon, a Charge card, a card with a Rush or
//    damage affix, or one that deals damage other than a board clear: none of them can kill the player early.
//  - "manaSpread" (remix 8.23): {"cap": N}: the boss starts with at most N extra mana crystals; what it had above N arrives later,
//    one crystal at the start of each of its own turns from the 3rd on (the same total, only later). The black market's pacts
//    stay on top of the cap, uncapped.
//  - "noHandDiscount" (remix 8.23): a list of cost-lowering affixes ("cost-1", "cost-2", ...): the cards the extra hand places
//    never hold one; each is rerolled to another affix the card may take (the same tier first), so the points stay spent.
//  - "refill" (remix 8.23): {"fromRound": R, "hand": H, "cards": N}: from round R, after its normal draw at the start of its turn,
//    a boss holding H cards or fewer draws N more, never from an empty deck (so never into fatigue).
//  - "treasures": from a round on, N passive treasures of the run's pool in its loadout on top of its relics, never one of
//    "treasureWithheld" (they do not work for the boss, break the fight or play random cards off its plan), a player-only face,
//    the run's own passives or its own relics. remix 8.37: "treasurePrefer" (board presence and resources) are drawn first, and
//    the run's final boss (its real last round, not an elite fighting at that tier) takes "finalTreasures" more. remix 8.39:
//    "treasureSustain" (mostly heal, Health, armor or pure defence): at most one per boss, never drawn as a preferred one; the
//    rest stay threat.
//    remix 8.44: never a class relic ("treasures.classes", RunRelicRules); and "treasureSwarm" {"tags", "withheld", "instead"}:
//    a boss whose deck plays a swarm plan (an active archetype tag of "tags": totems, tokens) never takes "withheld" (Band of
//    Bees: every cheap minion poisonous, the user 13/12), and takes "instead" first (a strong treasure that does not scale with
//    the number of minions).
//  - "plan" (remix 8.37): the weights that say which card a trade takes (RunBossPlan): the curve fix's and the board clears'
//    candidates go on plan and strongest first.
// The swaps use the deck upgrade's pools (RunBossDeckUpgrade.Theme first, then the class's admitted buckets). Every draw is
// seeded by (run seed, boss, round), no step of the run's own sequence; nothing is saved.
public sealed class RunBossPower
{
    // fromRound -> count, rounds going up (RunSchedule).
    public IReadOnlyList<KeyValuePair<int, int>> Hand = new KeyValuePair<int, int>[0], Comeback = new KeyValuePair<int, int>[0],
        Treasures = new KeyValuePair<int, int>[0];
    public IReadOnlyCollection<string> TreasureWithheld = new string[0];
    // remix 8.37: the treasures a boss takes first (in a seeded order among them), and how many more the final boss takes.
    public IReadOnlyCollection<string> TreasurePrefer = new string[0];
    public int FinalTreasures;
    // remix 8.39 (the user: healing is fine while the boss threatens, never a war of attrition): the treasures that mostly heal
    // or add Health or armor, or only defend. A boss takes at most one, never among the preferred ones.
    public IReadOnlyCollection<string> TreasureSustain = new string[0];
    // remix 8.44: a swarm deck's tags (any active one makes the deck a swarm), the treasures it never takes, and the ones it
    // takes first instead (in order).
    public IReadOnlyCollection<string> SwarmTags = new string[0], SwarmWithheld = new string[0];
    public IReadOnlyList<string> SwarmInstead = new string[0];
    // remix 8.49 (the user: Bronze Signet gives a boss too much, every drawn minion copied to its hand): the first round a boss can
    // hold a treasure ("treasureMinRound", boss-power.json "minRound"); before it, the treasure is not in the boss's pool. Only
    // the bosses' draw (TakeTreasures) reads it, never the player's relic offers.
    public IReadOnlyDictionary<string, int> TreasureMinRound = new Dictionary<string, int>();
    // Balance: every relic a boss carries, the ones its own deck gains most from (RunBossTreasureFit); null: the draw above.
    public RunBossTreasureFit Fit;
    // remix 8.37: which card a trade takes (RunBossPlan); null: the trades as before.
    public RunBossPlan Plan;
    public RunBossCurveFix CurveFix;
    // remix 8.23. ManaCap: the most extra starting mana the boss starts with (-1: no cap). NoHandDiscount: the cost-lowering
    // affixes the extra hand never holds (empty: none). Refill: null for off.
    public int ManaCap = -1;
    public IReadOnlyCollection<string> NoHandDiscount = new string[0];
    public RunBossRefill Refill;
    // Card tags of the run's curated pool (remix/pool/picks): "aoe", "removal", "burn", "charge".
    public IReadOnlyDictionary<string, IReadOnlyCollection<string>> Tags = new Dictionary<string, IReadOnlyCollection<string>>();

    private const long ShapeDraw = 0x53484150, HandDraw = 0x48414E44, TreasureDraw = 0x54524553;
    private static readonly string[] Keys = { "about", "hand", "comeback", "treasures", "treasureWithheld", "curveFix", "tags", "manaSpread", "noHandDiscount", "refill",
        "treasurePrefer", "finalTreasures", "plan", "treasureSustain", "treasureSwarm", "treasureMinRound", "treasureFit" };
    private const long HandAffixDraw = 0x48414658;

    public int HandAt(int round) => RunSchedule.At(Hand, round);
    public int ComebackAt(int round) => RunSchedule.At(Comeback, round);
    public int TreasuresAt(int round) => RunSchedule.At(Treasures, round);
    public bool CurveFixAt(int round) => CurveFix != null && round >= CurveFix.FromRound;
    public int RefillHandAt(int round) => Refill != null && round >= Refill.FromRound ? Refill.Hand : 0;
    public int RefillCardsAt(int round) => Refill != null && round >= Refill.FromRound ? Refill.Cards : 0;

    // The extra starting mana the boss starts with, of `total` (the rest comes later, RunEncounter.BossManaLater).
    public int SpreadStart(int total) => ManaCap < 0 ? total : Math.Min(total, ManaCap);

    // The affixes of the extra hand's cards where they differ from the boss's (null: none differ): every affix of NoHandDiscount is
    // rerolled to another one of the card's type the card may still take, the same tier first, else any tier, else dropped. Seeded by
    // (run seed, boss, round, card): no step of the run's own sequence.
    public Dictionary<string, IReadOnlyList<string>> HandAffixes(RunAffixRules rules, IRunAffixCards cards, IReadOnlyList<string> hand,
        IReadOnlyDictionary<string, IReadOnlyList<string>> affixes, int round, long seed, RunBoss boss)
    {
        if (NoHandDiscount.Count == 0 || rules == null || cards == null || hand == null || hand.Count == 0 || affixes == null || boss == null) return null;
        Dictionary<string, IReadOnlyList<string>> result = null;
        foreach (string id in hand.Distinct())
        {
            if (!affixes.TryGetValue(id, out var held) || !held.Any(NoHandDiscount.Contains)) continue;
            string type = cards.TypeOf(id);
            var random = new Random(StableSeed.Derive(seed, HandAffixDraw, RunRemixOptions.Hash(boss.Id) + round * 7919 + RunRemixOptions.Hash(id)));
            var kept = held.Where(a => !NoHandDiscount.Contains(a)).ToList();
            foreach (string lost in held.Where(NoHandDiscount.Contains))
            {
                string tier = type == null ? null : rules.TierOf(type, lost);
                var candidates = new List<string>();
                if (type != null && rules.Pools.TryGetValue(type, out var tiers))
                    foreach (var group in tiers.OrderBy(t => t.Key == tier ? 0 : 1))
                    {
                        candidates = group.Value.Where(a => !NoHandDiscount.Contains(a) && !kept.Contains(a) && rules.Allowed(cards, id, kept, a)).ToList();
                        if (candidates.Count > 0) break;
                    }
                if (candidates.Count > 0) kept.Add(candidates[random.Next(candidates.Count)]);
            }
            (result = result ?? new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal))[id] = kept;
        }
        return result;
    }

    internal static RunBossPower Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException("bossPower: unknown key \"" + unknown + "\"");
        var power = new RunBossPower {
            Hand = RunSchedule.Parse(row, "hand", "cards", 0, 10, rounds, "bossPower.hand"),
            Comeback = RunSchedule.Parse(row, "comeback", "cards", 0, 10, rounds, "bossPower.comeback"),
            Treasures = RunSchedule.Parse(row, "treasures", "cards", 0, 10, rounds, "bossPower.treasures"),
            TreasureWithheld = new HashSet<string>(NpcWorldJson.Strings(row, "treasureWithheld"), StringComparer.Ordinal),
            TreasurePrefer = new HashSet<string>(NpcWorldJson.Strings(row, "treasurePrefer"), StringComparer.Ordinal),
            TreasureSustain = new HashSet<string>(NpcWorldJson.Strings(row, "treasureSustain"), StringComparer.Ordinal),
            FinalTreasures = row.ContainsKey("finalTreasures") ? RunRemixOptions.Int(row, "finalTreasures", 0, 10, "bossPower") : 0,
        };
        if (row.TryGetValue("plan", out object plan) && plan != null) power.Plan = RunBossPlan.Parse(NpcWorldJson.Object(plan));
        if (row.TryGetValue("treasureFit", out object fit) && fit != null) power.Fit = RunBossTreasureFit.Parse(NpcWorldJson.Object(fit), rounds);
        if (row.TryGetValue("treasureMinRound", out object minRound) && minRound != null)
        {
            var block = NpcWorldJson.Object(minRound);
            power.TreasureMinRound = block.Keys.Where(k => k != "about")
                .ToDictionary(k => k, k => RunRemixOptions.Int(block, k, 1, rounds, "bossPower.treasureMinRound"), StringComparer.Ordinal);
        }
        if (row.TryGetValue("treasureSwarm", out object swarm) && swarm != null)
        {
            var block = NpcWorldJson.Object(swarm);
            string bad = block.Keys.FirstOrDefault(k => k != "about" && k != "tags" && k != "withheld" && k != "instead");
            if (bad != null) throw new InvalidDataException("bossPower.treasureSwarm: unknown key \"" + bad + "\"");
            power.SwarmTags = new HashSet<string>(NpcWorldJson.Strings(block, "tags"), StringComparer.Ordinal);
            power.SwarmWithheld = new HashSet<string>(NpcWorldJson.Strings(block, "withheld"), StringComparer.Ordinal);
            power.SwarmInstead = NpcWorldJson.Strings(block, "instead").Distinct().ToList();
        }
        if (row.TryGetValue("manaSpread", out object spread) && spread != null)
        {
            var block = NpcWorldJson.Object(spread);
            string bad = block.Keys.FirstOrDefault(k => k != "about" && k != "cap");
            if (bad != null) throw new InvalidDataException("bossPower.manaSpread: unknown key \"" + bad + "\"");
            power.ManaCap = RunRemixOptions.Int(block, "cap", 0, 10, "bossPower.manaSpread");
        }
        if (row.TryGetValue("noHandDiscount", out object nodisc) && nodisc != null)
            power.NoHandDiscount = new HashSet<string>(NpcWorldJson.Strings(row, "noHandDiscount"), StringComparer.Ordinal);
        if (row.TryGetValue("refill", out object refill) && refill != null) power.Refill = RunBossRefill.Parse(NpcWorldJson.Object(refill), rounds);
        if (row.TryGetValue("curveFix", out object fix) && fix != null) power.CurveFix = RunBossCurveFix.Parse(NpcWorldJson.Object(fix), rounds);
        if (row.TryGetValue("tags", out object tags) && tags != null)
            power.Tags = NpcWorldJson.Object(tags).ToDictionary(p => p.Key,
                p => (IReadOnlyCollection<string>)new HashSet<string>(NpcWorldJson.Strings(NpcWorldJson.Object(tags), p.Key), StringComparer.Ordinal), StringComparer.Ordinal);
        if (power.Comeback.Any(s => s.Value > 0) && !power.Tags.ContainsKey("aoe"))
            throw new InvalidDataException("bossPower.comeback needs the \"aoe\" cards of \"tags\": they are the board clears it adds.");
        return power;
    }

    private bool Tagged(string id, string tag) => Tags.TryGetValue(tag, out var ids) && ids.Contains(id);

    // A card's rules text without markup, for the Charge and damage checks.
    private static string Plain(IRunAffixCards cards, string id) => Regex.Replace(cards.TextOf(id) ?? "", "<[^>]*>|[$#]", "");

    private bool Charges(IRunAffixCards cards, string id) => Tagged(id, "charge") || Regex.IsMatch(Plain(cards, id), @"\bCharge\b");

    // Puts damage on the player's face before the player can answer it: Charge, Windfury or Stealth. The curve fix and the
    // extra hand never add one, so that the boss's early board does not kill before the player's turn 3 or 4 (sims 8.19).
    private bool Pushes(IRunAffixCards cards, string id) => Charges(cards, id) || Regex.IsMatch(Plain(cards, id), @"\b(Windfury|Stealth)\b");

    // A Taunt minion: board presence that guards the boss rather than races the player; the curve fix and the hand take
    // these first.
    private static bool Guards(IRunAffixCards cards, string id) => Regex.IsMatch(Plain(cards, id), @"\bTaunt\b");

    // Deals damage and is no board clear: burn (a board clear may touch the heroes too, never for much).
    private bool Burns(IRunAffixCards cards, string id) =>
        Tagged(id, "burn") || !Tagged(id, "aoe") && Regex.IsMatch(Plain(cards, id), @"\bdeals?\b[^.]*\bdamage\b", RegexOptions.IgnoreCase);

    // The boss's class for its swaps: its deck's theme's, else its hero's; null for neutral cards only.
    private static string BossClass(RunAdmission admission, RunBoss boss, List<RunBucket> theme)
    {
        if (theme.Count > 0) return theme[0].Class;
        string cls = (admission.AffixCards as IRunCardClasses)?.ClassOf(boss.Hero);
        return cls != null && cls != "NEUTRAL" && RunDefinition.KnownClasses.Contains(cls) ? cls : null;
    }

    private static bool OfClass(RunAdmission admission, string id, string cls)
    {
        if (!(admission.AffixCards is IRunCardClasses classes)) return true;
        string of = classes.ClassOf(id);
        return of == "NEUTRAL" || cls != null && of == cls;
    }

    // An order drawn from the random for the ids (sorted first, so the draw does not depend on where they came from).
    private static Dictionary<string, int> Ranks(IEnumerable<string> ids, Random random)
    {
        var list = ids.Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        for (int i = list.Count - 1; i > 0; i--) { int j = random.Next(i + 1); string s = list[i]; list[i] = list[j]; list[j] = s; }
        return list.Select((id, i) => new { id, i }).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
    }

    // The deck the boss fights with at the round, its curve fixed and its board clears added; null when nothing changes.
    // keep: the board clears the deck match keeps (RunEngine.BossDeck), up to the round's count.
    public List<string> Shape(RunDefinition definition, RunAdmission admission, RunBoss boss, IReadOnlyList<string> deck,
        IReadOnlyList<string> core, int round, long seed, out List<string> keep, int themeBuckets = 2)
    {
        keep = new List<string>();
        IRunAffixCards cards = admission?.AffixCards;
        int comeback = ComebackAt(round);
        bool fix = CurveFixAt(round);
        if ((!fix && comeback == 0) || cards == null || boss == null || deck == null || deck.Count == 0) return null;
        var theme = RunBossDeckUpgrade.Theme(definition, admission, deck, themeBuckets);
        string cls = BossClass(admission, boss, theme);
        var random = new Random(StableSeed.Derive(seed, ShapeDraw, RunRemixOptions.Hash(boss.Id) + round));
        // remix 8.37: what the deck plays for (its plan, from the deck it had before this round's trades).
        RunBossPlan plan = Plan == null ? null : RunBossPlan.Of(Plan, definition, deck, cards);
        var coreSet = new HashSet<string>(core ?? new string[0], StringComparer.Ordinal);
        var board = new HashSet<string>(boss.Board ?? new string[0], StringComparer.Ordinal);
        var result = deck.ToList();
        bool changed = false;
        var rank = Ranks(result, random);
        int Rank(string id) => rank.TryGetValue(id, out int r) ? r : int.MaxValue;
        bool Aoe(string id) => Tagged(id, "aoe");

        // Candidates: the theme's pools, then the class's admitted buckets; each drawn in its own order (guardsFirst: its Taunt
        // minions first, still in that order).
        // remix 9.21: no card that loops on its Deathrattle while the boss's Hero Power doubles them (RunDeathrattleLoops).
        bool doubled = RunDeathrattleLoops.Doubles(new[] { boss.HeroPower });
        List<string> Candidates(Func<string, bool> wanted, bool guardsFirst = false)
        {
            var themed = theme.SelectMany(admission.Pool);
            var classed = cls == null ? Enumerable.Empty<string>() : admission.PickPool(cls);
            var every = definition.Buckets.Where(b => admission.Buckets.Contains(b.Id)).SelectMany(admission.Pool);
            var picked = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var group in new[] { themed, classed, every })
            {
                var ids = group.Distinct().Where(id => !seen.Contains(id) && admission.CanPlay(id) && cards.TypeOf(id) != null
                    && OfClass(admission, id, cls) && wanted(id) && !(doubled && RunDeathrattleLoops.Loops.Contains(id))).OrderBy(id => id, StringComparer.Ordinal).ToList();
                for (int i = ids.Count - 1; i > 0; i--) { int j = random.Next(i + 1); string s = ids[i]; ids[i] = ids[j]; ids[j] = s; }
                picked.AddRange(guardsFirst ? ids.OrderBy(id => Guards(cards, id) ? 0 : 1) : (IEnumerable<string>)ids);
                seen.UnionWith(ids);
            }
            // On plan and strongest first; the seeded order above breaks the ties.
            return plan == null ? picked : plan.Rank(picked);
        }
        // One trade: the first candidate the deck holds fewer than two copies of.
        bool Swap(string card, List<string> candidates)
        {
            string pick = candidates.FirstOrDefault(id => result.Count(c => c == id) < 2);
            if (pick == null) return false;
            result[result.IndexOf(card)] = pick;
            if (result.Count(c => c == pick) >= 2) candidates.Remove(pick);
            changed = true;
            return true;
        }

        RunBossCurveFix curve = CurveFix;
        bool Early(string id) => fix && cards.TypeOf(id) == "MINION" && cards.CostOf(id) <= curve.EarlyCost;
        if (fix)
        {
            var fill = Candidates(id => cards.TypeOf(id) == "MINION" && cards.CostOf(id) >= curve.FillMin && cards.CostOf(id) <= curve.FillMax && !Pushes(cards, id), true);
            void Cap(int cost, int max)
            {
                int excess = result.Count(id => cards.CostOf(id) >= cost) - max;
                var dear = result.Where(id => cards.CostOf(id) >= cost && !board.Contains(id))
                    .OrderBy(id => coreSet.Contains(id) ? 1 : 0).ThenBy(id => Aoe(id) ? 1 : 0).ThenByDescending(cards.CostOf).ThenBy(Rank)
                    .Take(Math.Max(0, excess)).ToList();
                foreach (string card in dear) if (!Swap(card, fill)) break;
            }
            Cap(7, curve.MaxCost7);
            Cap(6, curve.MaxCost6);
            int need = curve.EarlyMinions - result.Count(Early);
            if (need > 0)
            {
                var early = Candidates(id => cards.TypeOf(id) == "MINION" && cards.CostOf(id) >= Math.Min(curve.FillMin, curve.EarlyCost)
                    && cards.CostOf(id) <= curve.EarlyCost && !Pushes(cards, id), true);
                var dearest = result.Where(id => !Early(id) && !coreSet.Contains(id) && !board.Contains(id) && !Aoe(id))
                    .OrderByDescending(cards.CostOf).ThenBy(Rank).Take(need).ToList();
                foreach (string card in dearest) if (!Swap(card, early)) break;
            }
        }
        if (comeback > 0)
        {
            int need = comeback - result.Count(Aoe);
            if (need > 0)
            {
                var clears = Candidates(id => Aoe(id) && !result.Contains(id));
                int earlyFloor = fix ? curve.EarlyMinions : 0;
                for (int i = 0; i < need; i++)
                {
                    // The cheapest non-core card; an early minion only when the curve fix keeps enough of them without it.
                    bool spareEarly = result.Count(Early) > earlyFloor;
                    string weakest = result.Where(id => !coreSet.Contains(id) && !board.Contains(id) && !Aoe(id) && (spareEarly || !Early(id)))
                        .OrderBy(cards.CostOf).ThenBy(Rank).FirstOrDefault();
                    if (weakest == null || !Swap(weakest, clears)) break;
                }
            }
            keep = result.Where(Aoe).Take(comeback).ToList();
        }
        return changed ? result : null;
    }

    // The boss's extra hand at the round, taken out of `deck` (the deck it fights with); empty for none. startingMana: its mana
    // crystals before its first turn. affixes: its deck's affixes (a Rush or damage affix keeps a card out).
    public List<string> TakeHand(IRunAffixCards cards, RunBoss boss, List<string> deck, int startingMana,
        IReadOnlyDictionary<string, IReadOnlyList<string>> affixes, int round, long seed, IEnumerable<string> loadout = null)
    {
        var hand = new List<string>();
        int count = Math.Min(HandAt(round), HandRoom(loadout));
        if (count == 0 || cards == null || boss == null || deck == null) return hand;
        bool Safe(string id)
        {
            string type = cards.TypeOf(id);
            if (type != "MINION" && type != "SPELL") return false;
            if (Pushes(cards, id) || Burns(cards, id)) return false;
            return affixes == null || !affixes.TryGetValue(id, out var held)
                || !held.Any(a => a == "rush" || a == "charge" || a == "windfury" || a == "stealth" || a.Contains("damage"));
        }
        // Minions first, a Taunt one before the others; then removal and board clears.
        int Kind(string id) => cards.TypeOf(id) == "MINION" ? (Guards(cards, id) ? 0 : 1) : Tagged(id, "removal") || Tagged(id, "aoe") ? 2 : 3;
        var rank = Ranks(deck, new Random(StableSeed.Derive(seed, HandDraw, RunRemixOptions.Hash(boss.Id) + round)));
        for (int turn = 1; turn <= count && deck.Count > MinimumDeck; turn++)
        {
            int mana = Math.Min(10, startingMana + turn);
            string pick = deck.Where(id => cards.CostOf(id) <= mana && Safe(id))
                .OrderBy(id => mana - cards.CostOf(id)).ThenBy(Kind).ThenBy(id => rank[id]).FirstOrDefault();
            if (pick == null) break;
            hand.Add(pick);
            deck.Remove(pick);
        }
        return hand;
    }

    // The hand never takes the deck below this.
    public const int MinimumDeck = 10;

    // remix 8.45: the boss burned cards (run:925f Kel'Thuzad 5, run:f1ac Hooktusk 3) because it started with ten: four from the
    // mulligan and the Coin, the extra hand, and its treasures' draws (Small Backpacks). The extra hand fills the opening hand up to
    // OpeningHandCap after its first draw, never past it: second's opening (4 + the Coin) and the first draw are 6, so at most 2
    // cards, minus what its loadout draws at the start. Fewer cards leave the deck too, so the boss also runs out later.
    public const int OpeningHandCap = 8;
    private const int OpeningAndFirstDraw = 6;
    // What a treasure or relic draws (or puts in the hand) at the start of the game.
    private static readonly Dictionary<string, int> StartDraws = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        ["LOOTA_804"] = 2, // Small Backpacks: draw 2 cards.
        // remix 8.44: ULDA_407 (Tracking Device) is Sharpshooter's Scope now (RemixRelics844.cs): it draws nothing.
        ["ULDA_040"] = 10, // Sack of Lamps: fills the hand.
    };

    /// <summary>How many extra hand cards fit (OpeningHandCap) with the loadout's start-of-game draws.</summary>
    public static int HandRoom(IEnumerable<string> loadout) => Math.Max(0, OpeningHandCap - OpeningAndFirstDraw
        - (loadout ?? Array.Empty<string>()).Sum(id => id != null && StartDraws.TryGetValue(id, out int n) ? n : 0));

    // The run's passive treasures the boss starts with at the round, on top of its relics; empty for none. exclude: the run's
    // own passives and the boss's relics.
    // final: the run's last round (the final boss itself; an elite fighting at that tier is not): FinalTreasures more.
    // At most one of TreasureSustain, and it never counts as preferred: the preferred threat ones come first.
    // deck: the deck the boss fights with (for "treasureSwarm"; null: the boss's own deck).
    public List<string> TakeTreasures(RunDefinition definition, RunAdmission admission, RunBoss boss, IEnumerable<string> exclude, int round, long seed,
        bool final = false, IReadOnlyList<string> deck = null)
    {
        if (Fit != null) return Fit.Take(this, definition, admission, boss, round, deck ?? boss?.Deck);
        int count = TreasuresAt(round) + (final ? FinalTreasures : 0);
        if (count == 0 || boss == null) return new List<string>();
        var excluded = new HashSet<string>(exclude ?? new string[0], StringComparer.Ordinal);
        bool swarm = IsSwarm(definition, admission, deck ?? boss.Deck);
        // remix 9.21: no treasure that doubles Deathrattles while the deck holds a card that loops on its own (RunDeathrattleLoops).
        bool loops = RunDeathrattleLoops.HasLoop(deck ?? boss.Deck);
        var pool = definition.PassiveTreasures.Where(id => admission.PassiveTreasures.Contains(id) && admission.CanPlay(id)
            && !TreasureWithheld.Contains(id) && !excluded.Contains(id) && RunRelicFace.PlayerOnlyOf(definition.Remix.RelicFaces, new[] { id }) == null
            && !definition.Relics.IsClassRelic(id) && !(swarm && SwarmWithheld.Contains(id)) && !(loops && RunDeathrattleLoops.Doublers.Contains(id))
            && !(TreasureMinRound.TryGetValue(id, out int from) && round < from))
            .Distinct().ToList();
        var rank = Ranks(pool, new Random(StableSeed.Derive(seed, TreasureDraw, RunRemixOptions.Hash(boss.Id) + round)));
        var taken = new List<string>();
        bool sustain = false;
        int First(string id)
        {
            int instead = swarm ? SwarmInstead.ToList().IndexOf(id) : -1;
            return instead >= 0 ? instead - SwarmInstead.Count : TreasurePrefer.Contains(id) && !TreasureSustain.Contains(id) ? 0 : 1;
        }
        foreach (string id in pool.OrderBy(First).ThenBy(id => rank[id]))
        {
            if (taken.Count == count) break;
            if (TreasureSustain.Contains(id)) { if (sustain) continue; sustain = true; }
            taken.Add(id);
        }
        return taken;
    }

    // remix 8.44: the deck plays a swarm plan (any of SwarmTags among its active archetype tags).
    public bool IsSwarm(RunDefinition definition, RunAdmission admission, IReadOnlyList<string> deck)
    {
        RunArchetypes archetypes = definition?.Remix?.Archetypes;
        if (SwarmTags.Count == 0 || archetypes == null || deck == null || deck.Count == 0) return false;
        return archetypes.Profile(deck, admission.AffixCards).Active.Any(SwarmTags.Contains);
    }
}

// "bossPower.treasureFit" (Balance, the user 22/12: fewer relics, and each boss the ones that make its own deck stronger, never a
// draw): from a round on, how many relics a boss carries in all ("total"), its own relics among them. Each row is a relic with what it
// gives one card it helps ("value") or the whole deck ("base"); its score is that over the deck, plus "own" when it is one of the boss's
// own relics, plus "powerValue" when the boss's Hero Power reads as "power". The highest scores win, ties by the rows' order, with at
// most "loudMax" of the "loud" rows (they fire effects during play) and one of treasureSustain. The same deck always takes the same.
// The user, 23/12 (the late bosses need more): "extra" is how many more a boss takes on top of those, by round, from the "extra" rows
// (they press the player), best score first and at most "extraLoudMax" loud ones in all, unless nothing else suits its deck. "extraOnly": a row only for that; it starts at
// "fromRound". "notWith": never added beside one of these; "extraNot": nor to a boss whose Hero Power reads so (it gives the same).
public sealed class RunBossTreasureFit
{
    public IReadOnlyList<KeyValuePair<int, int>> Total = new KeyValuePair<int, int>[0];
    public IReadOnlyList<KeyValuePair<int, int>> Extra = new KeyValuePair<int, int>[0], ExtraLoudMax = new KeyValuePair<int, int>[0];
    public int LoudMax = 1, Own;
    public IReadOnlyList<Row> Rows = new Row[0];

    public sealed class Row
    {
        public string Id;
        public RunCardMatch Match;
        public IReadOnlyList<string> NotWith = new string[0];
        public bool Neutral, Legendary, Loud, OwnOnly, Extra, ExtraOnly;
        public int Value, Base, Min, PowerValue, FromRound;
        public Regex Power, PowerNot, ExtraNot;
    }

    private static readonly string[] Keys = { "about", "total", "loudMax", "extra", "extraLoudMax", "own", "rows" };
    private static readonly string[] RowKeys = { "id", "name", "match", "neutral", "legendary", "loud", "ownOnly", "extra", "extraOnly", "fromRound", "notWith", "extraNot", "value", "base", "min", "power", "powerValue", "powerNot" };

    internal static RunBossTreasureFit Parse(IDictionary<string, object> block, int rounds)
    {
        const string what = "bossPower.treasureFit";
        string unknown = block.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        var rows = new List<Row>();
        foreach (object item in NpcWorldJson.List(block, "rows"))
        {
            var row = NpcWorldJson.Object(item);
            string bad = row.Keys.FirstOrDefault(k => !RowKeys.Contains(k));
            if (bad != null) throw new InvalidDataException(what + ".rows: unknown key \"" + bad + "\"");
            string id = NpcWorldJson.Text(row, "id");
            int Number(string key) => row.ContainsKey(key) ? RunRemixOptions.Int(row, key, 0, 100, what + "." + id) : 0;
            Regex Pattern(string key) => row.ContainsKey(key) ? new Regex(NpcWorldJson.Text(row, key), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant) : null;
            var read = new Row {
                Id = id, Match = row.ContainsKey("match") ? RunCardMatch.Parse(row["match"], what + "." + id) : null,
                Neutral = NpcWorldJson.Boolean(row, "neutral", false), Loud = NpcWorldJson.Boolean(row, "loud", false), OwnOnly = NpcWorldJson.Boolean(row, "ownOnly", false),
                Legendary = NpcWorldJson.Boolean(row, "legendary", false), ExtraOnly = NpcWorldJson.Boolean(row, "extraOnly", false),
                Extra = NpcWorldJson.Boolean(row, "extra", false) || NpcWorldJson.Boolean(row, "extraOnly", false), NotWith = NpcWorldJson.Strings(row, "notWith"),
                FromRound = row.ContainsKey("fromRound") ? RunRemixOptions.Int(row, "fromRound", 1, rounds, what + "." + id) : 1, ExtraNot = Pattern("extraNot"),
                Value = Number("value"), Base = Number("base"), Min = Number("min"), PowerValue = Number("powerValue"), Power = Pattern("power"), PowerNot = Pattern("powerNot"),
            };
            if (read.Value > 0 && read.Match == null) throw new InvalidDataException(what + "." + id + ": \"value\" needs the cards of \"match\"");
            if (rows.Any(r => r.Id == id)) throw new InvalidDataException(what + ": " + id + " is listed twice");
            rows.Add(read);
        }
        return new RunBossTreasureFit {
            Total = RunSchedule.Parse(block, "total", "cards", 0, 10, rounds, what + ".total"), Rows = rows,
            Extra = RunSchedule.Parse(block, "extra", "cards", 0, 10, rounds, what + ".extra"), ExtraLoudMax = RunSchedule.Parse(block, "extraLoudMax", "cards", 0, 10, rounds, what + ".extraLoudMax"),
            LoudMax = block.ContainsKey("loudMax") ? RunRemixOptions.Int(block, "loudMax", 0, 10, what) : 1,
            Own = block.ContainsKey("own") ? RunRemixOptions.Int(block, "own", 0, 100, what) : 0,
        };
    }

    public List<string> Take(RunBossPower power, RunDefinition definition, RunAdmission admission, RunBoss boss, int round, IReadOnlyList<string> deck)
    {
        int count = RunSchedule.At(Total, round);
        if (count == 0 || boss == null || deck == null || deck.Count == 0) return new List<string>();
        definition.Remix.BossRelics.TryGetValue(boss.Id, out var own);
        bool swarm = power.IsSwarm(definition, admission, deck), loops = RunDeathrattleLoops.HasLoop(deck);
        var scored = Rows.Where(r => admission.CanPlay(r.Id) && (!r.OwnOnly || own != null && own.Contains(r.Id))
                && !(swarm && power.SwarmWithheld.Contains(r.Id)) && !(loops && RunDeathrattleLoops.Doublers.Contains(r.Id)))
            .Select(r => new { Row = r, Score = Score(r, definition, admission, boss, deck, own) })
            .Where(x => x.Score > 0).OrderByDescending(x => x.Score).ToList();
        var taken = new List<string>();
        int loud = 0;
        bool sustain = false;
        foreach (var x in scored.Where(x => !x.Row.ExtraOnly))
        {
            if (taken.Count == count) break;
            if (x.Row.Loud && loud == LoudMax || sustain && power.TreasureSustain.Contains(x.Row.Id)) continue;
            if (x.Row.Loud) loud++;
            sustain |= power.TreasureSustain.Contains(x.Row.Id);
            taken.Add(x.Row.Id);
        }
        count = taken.Count + RunSchedule.At(Extra, round);
        int extraLoud = RunSchedule.At(ExtraLoudMax, round);
        string hero = HeroText(admission, boss);
        var extras = scored.Where(x => x.Row.Extra && round >= x.Row.FromRound).ToList();
        foreach (var (x, past) in extras.Select(x => (x, false)).Concat(extras.Select(x => (x, true))))
        {
            if (taken.Count >= count) break;
            if (taken.Contains(x.Row.Id) || !past && x.Row.Loud && loud >= extraLoud || sustain && power.TreasureSustain.Contains(x.Row.Id)
                || x.Row.NotWith.Any(taken.Contains) || x.Row.ExtraNot != null && x.Row.ExtraNot.IsMatch(hero)) continue;
            if (x.Row.Loud) loud++;
            sustain |= power.TreasureSustain.Contains(x.Row.Id);
            taken.Add(x.Row.Id);
        }
        return taken;
    }

    private static string HeroText(RunAdmission admission, RunBoss boss) =>
        boss.HeroPower == null ? "" : Regex.Replace(admission.AffixCards?.TextOf(boss.HeroPower) ?? "", "<[^>]*>|[\\[\\]$#@_]", " ");

    // Hundredths of "value" per card of the deck; 0: the relic does nothing for this boss.
    internal int Score(Row row, RunDefinition definition, RunAdmission admission, RunBoss boss, IReadOnlyList<string> deck, IReadOnlyList<string> own)
    {
        IRunAffixCards cards = admission.AffixCards;
        string hero = HeroText(admission, boss);
        if (row.PowerNot != null && row.PowerNot.IsMatch(hero)) return 0;
        int helped = row.Match == null ? 0 : deck.Count(c => row.Match.Matches(definition.Remix.Archetypes ?? NoArchetypes, cards, c, null, null)
            && (!row.Neutral || (cards as IRunCardClasses)?.ClassOf(c) == "NEUTRAL")
            && (!row.Legendary || (cards as IRunCardRarity)?.RarityOf(c) == "LEGENDARY"));
        if (row.Match != null && helped < Math.Max(1, row.Min)) return 0;
        return row.Base * 100 + row.Value * 100 * helped / deck.Count + (row.Power != null && row.Power.IsMatch(hero) ? row.PowerValue * 100 : 0)
            + (own != null && own.Contains(row.Id) ? Own * 100 : 0);
    }

    private static readonly RunArchetypes NoArchetypes = new RunArchetypes();
}

// "bossPower.refill": from FromRound on, a boss holding Hand cards or fewer after its draw draws Cards more (RunBossPower).
public sealed class RunBossRefill
{
    public int FromRound, Hand, Cards;

    internal static RunBossRefill Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && k != "fromRound" && k != "hand" && k != "cards");
        if (unknown != null) throw new InvalidDataException("bossPower.refill: unknown key \"" + unknown + "\"");
        const string what = "bossPower.refill";
        return new RunBossRefill { FromRound = RunRemixOptions.Int(row, "fromRound", 1, rounds, what), Hand = RunRemixOptions.Int(row, "hand", 0, 9, what),
            Cards = RunRemixOptions.Int(row, "cards", 1, 5, what) };
    }
}

// "bossPower.curveFix": the numbers of the curve fix (RunBossPower).
public sealed class RunBossCurveFix
{
    public int FromRound, MaxCost7 = 4, MaxCost6 = 7, EarlyMinions = 10, EarlyCost = 3, FillMin = 2, FillMax = 4;
    private static readonly string[] Keys = { "about", "fromRound", "maxCost7", "maxCost6", "earlyMinions", "earlyCost", "fillMin", "fillMax" };

    internal static RunBossCurveFix Parse(IDictionary<string, object> row, int rounds)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException("bossPower.curveFix: unknown key \"" + unknown + "\"");
        const string what = "bossPower.curveFix";
        int Optional(string key, int fallback, int min, int max) => row.ContainsKey(key) ? RunRemixOptions.Int(row, key, min, max, what) : fallback;
        var fix = new RunBossCurveFix { FromRound = RunRemixOptions.Int(row, "fromRound", 1, rounds, what) };
        fix.MaxCost7 = Optional("maxCost7", fix.MaxCost7, 0, 30);
        fix.MaxCost6 = Optional("maxCost6", fix.MaxCost6, 0, 30);
        fix.EarlyMinions = Optional("earlyMinions", fix.EarlyMinions, 0, 30);
        fix.EarlyCost = Optional("earlyCost", fix.EarlyCost, 1, 10);
        fix.FillMin = Optional("fillMin", fix.FillMin, 0, 10);
        fix.FillMax = Optional("fillMax", fix.FillMax, 0, 10);
        if (fix.MaxCost6 < fix.MaxCost7) throw new InvalidDataException(what + ": maxCost6 counts the cost-7 cards too, so it cannot be below maxCost7.");
        if (fix.FillMin > fix.FillMax || fix.FillMax >= 6) throw new InvalidDataException(what + ": fillMin..fillMax must go up and stay below 6.");
        return fix;
    }
}

// A "from this round on" schedule: [{ "fromRound": R, "<value>": N }, ...], rounds going up, each step until the next one
// ("bossMana", "bossGolden", "bossPower"'s). Absent: empty.
public static class RunSchedule
{
    public static IReadOnlyList<KeyValuePair<int, int>> Parse(IDictionary<string, object> root, string key, string valueKey, int min, int max, int rounds, string what = null)
    {
        what = what ?? key;
        var steps = new List<KeyValuePair<int, int>>();
        if (!root.TryGetValue(key, out object value) || value == null) return steps;
        foreach (object item in NpcWorldJson.Array(value))
        {
            var row = NpcWorldJson.Object(item);
            int from = RunRemixOptions.Int(row, "fromRound", 1, rounds, what), n = RunRemixOptions.Int(row, valueKey, min, max, what);
            if (steps.Count > 0 && from <= steps[steps.Count - 1].Key) throw new InvalidDataException(what + " rounds must go up: " + from);
            steps.Add(new KeyValuePair<int, int>(from, n));
        }
        return steps;
    }

    // The value at the round: the last step that started by then; 0 before the first.
    public static int At(IReadOnlyList<KeyValuePair<int, int>> steps, int round) =>
        steps.Where(s => s.Key <= round).Select(s => s.Value).DefaultIfEmpty(0).Last();
}
