using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// "bossDeckUpgrade" (remix 8.9, remix/bosses/boss-deck-upgrade.json): boss decks grow with the round. At a round with swaps,
// the boss trades its cheapest filler cards (loot cards: in an admitted bucket's pool; never its core, its starting board
// or its own adventure cards) for dearer cards of its theme, one copy per swap. Its theme: the admitted buckets that list
// the most cards of its deck, of the class of the best one ("themeBuckets" of them); their pools are the player's loot
// pools. A replacement costs more than the card it replaces, by "costGain" at most, and is not in the deck yet. Seeded by
// (run seed, boss, round); nothing is saved. The upgraded deck is what the boss's affixes roll on and what "bossDeckMatch"
// trims.
// remix 8.37 (provisional rebalance; the user: from round 4 the bosses never make him play his cards): with "bossPower.plan"
// (RunBossPlan) a swap takes the strongest card of the deck's plan (a dearer one, as before), never one off it (a "chaos" card,
// another tribe's), and trades the deck's off-plan and weakest filler first. "planned" bosses (curated decks,
// remix/bosses/archetypes.json) are no longer left alone: from the rounds of "plannedSwaps" they trade that many of their
// non-core cards, at the same cost or up to costGain more, and only for a stronger card of their plan (any, for an off-plan one).
public sealed class RunBossDeckUpgrade
{
    // Index 0 = round 1; a round past a list uses its last value.
    public IReadOnlyList<int> Swaps, CostGain;
    public int ThemeBuckets;
    // "keep" (remix 8.10): bosses whose deck is never upgraded (the midrange finals of remix/bosses/finals.json).
    public IReadOnlyCollection<string> Keep = new string[0];
    // "planned" and "plannedSwaps" (remix 8.37): the curated bosses' rows and their swaps by round (index 0 = round 1).
    public IReadOnlyCollection<string> Planned = new string[0];
    public IReadOnlyList<int> PlannedSwaps = new int[0];
    private const long UpgradeDraw = 0x42555047;
    private static readonly string[] Keys = { "swaps", "costGain", "themeBuckets", "keep", "planned", "plannedSwaps" };

    public int SwapsAt(int round) => At(Swaps, round);
    public int SwapsAt(string boss, int round) => Planned.Contains(boss) ? At(PlannedSwaps, round) : At(Swaps, round);
    public int CostGainAt(int round) => At(CostGain, round);

    private static int At(IReadOnlyList<int> list, int round) => list.Count == 0 ? 0 : list[Math.Min(Math.Max(1, round), list.Count) - 1];

    internal static RunBossDeckUpgrade Parse(IDictionary<string, object> row)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException("bossDeckUpgrade: unknown key \"" + unknown + "\"");
        List<int> Ints(string key, int min)
        {
            if (!row.TryGetValue(key, out object value) || value == null) throw new InvalidDataException("bossDeckUpgrade needs \"" + key + "\".");
            var list = NpcWorldJson.List(row, key).Cast<object>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToList();
            if (list.Count == 0 || list.Any(n => n < min || n > 30))
                throw new InvalidDataException("bossDeckUpgrade." + key + ": one value per round (" + min + "..30), at least one.");
            return list;
        }
        var upgrade = new RunBossDeckUpgrade { Swaps = Ints("swaps", 0), CostGain = Ints("costGain", 1),
            ThemeBuckets = NpcWorldJson.Integer(row, "themeBuckets", 2), Keep = new HashSet<string>(NpcWorldJson.Strings(row, "keep"), StringComparer.Ordinal),
            Planned = new HashSet<string>(NpcWorldJson.Strings(row, "planned"), StringComparer.Ordinal),
            PlannedSwaps = row.ContainsKey("plannedSwaps") ? Ints("plannedSwaps", 0) : new List<int>() };
        if (upgrade.ThemeBuckets < 1 || upgrade.ThemeBuckets > 10) throw new InvalidDataException("bossDeckUpgrade.themeBuckets: 1..10.");
        return upgrade;
    }

    // The boss's deck at the round, upgraded; null when nothing changes (no swaps at the round, no theme, no candidate).
    public List<string> Apply(RunDefinition definition, RunAdmission admission, RunBoss boss, IReadOnlyList<string> core, int round, long seed)
    {
        IRunAffixCards cards = admission?.AffixCards;
        if (definition == null || cards == null || boss == null || boss.Deck.Count == 0 || Keep.Contains(boss.Id)) return null;
        bool planned = Planned.Contains(boss.Id);
        int swaps = SwapsAt(boss.Id, round);
        if (swaps == 0) return null;
        var buckets = definition.Buckets.Where(b => admission.Buckets.Contains(b.Id)).ToList();
        var deckIds = new HashSet<string>(boss.Deck, StringComparer.Ordinal);
        var theme = Theme(definition, admission, boss.Deck, ThemeBuckets);
        if (theme.Count == 0) return null;
        var filler = new HashSet<string>(buckets.SelectMany(admission.Pool), StringComparer.Ordinal);
        var kept = new HashSet<string>((core ?? new string[0]).Concat(boss.Board ?? new string[0]), StringComparer.Ordinal);
        // remix 9.21: no card that loops on its Deathrattle while the boss's Hero Power doubles them (RunDeathrattleLoops).
        bool doubled = RunDeathrattleLoops.Doubles(new[] { boss.HeroPower });
        var candidates = theme.SelectMany(admission.Pool).Distinct().Where(id => !deckIds.Contains(id) && admission.CanPlay(id) && cards.TypeOf(id) != null
            && !(doubled && RunDeathrattleLoops.Loops.Contains(id))).ToList();
        // remix 8.37: the deck's plan (RunBossPlan) when the run gives its weights; a planned deck trades any non-core card.
        RunBossPlan rules = definition.Remix?.BossPower?.Plan;
        RunBossPlan plan = rules == null ? null : RunBossPlan.Of(rules, definition, boss.Deck, cards);
        var tradable = boss.Deck.Where(id => (planned || filler.Contains(id)) && !kept.Contains(id));
        // With a plan the weakest cards come first (off plan, then the lowest score, then the cheapest), and a card with no
        // stronger option is passed over for the next one until `swaps` trades are made; without a plan, the `swaps` cheapest.
        var weakest = (plan == null ? tradable.OrderBy(cards.CostOf)
                : tradable.OrderBy(id => plan.OffPlan(id) ? 0 : 1).ThenBy(plan.Score).ThenBy(cards.CostOf))
            .ThenBy(id => id, StringComparer.Ordinal).Take(plan == null ? swaps : int.MaxValue).ToList();
        int made = 0;
        int gain = CostGainAt(round);
        var random = new Random(StableSeed.Derive(seed, UpgradeDraw, RunRemixOptions.Hash(boss.Id) + round));
        var deck = boss.Deck.ToList();
        bool changed = false;
        foreach (string card in weakest)
        {
            if (made == swaps) break;
            int cost = cards.CostOf(card);
            var options = candidates.Where(id => (planned ? cards.CostOf(id) >= cost : cards.CostOf(id) > cost) && cards.CostOf(id) <= cost + gain).ToList();
            if (plan != null)
            {
                // Never off plan; the strongest of the rest (then the dearest). A planned deck's card goes only for a stronger one
                // (or a dearer one as strong), unless it was off plan.
                options = options.Where(id => !plan.OffPlan(id)).ToList();
                if (options.Count == 0) continue;
                int best = options.Max(plan.Score);
                options = options.Where(id => plan.Score(id) == best).ToList();
                int dearest = options.Max(cards.CostOf);
                if (planned && !plan.OffPlan(card) && (best < plan.Score(card) || best == plan.Score(card) && dearest <= cost)) continue;
                if (planned) options = options.Where(id => cards.CostOf(id) == dearest).ToList();
            }
            if (options.Count == 0) continue;
            string pick = options[random.Next(options.Count)];
            deck[deck.IndexOf(card)] = pick;
            candidates.Remove(pick);
            changed = true;
            made++;
        }
        return changed ? deck : null;
    }

    // A boss deck's theme: the admitted buckets that list the most of its cards (their own lists, not a class pool's whole
    // class), of the class of the best one, `count` of them at most; empty when no bucket lists any. The class is the first
    // bucket's. RunBossPower's curve fix and comeback cards draw from the same pools.
    internal static List<RunBucket> Theme(RunDefinition definition, RunAdmission admission, IEnumerable<string> deck, int count)
    {
        var deckIds = new HashSet<string>(deck, StringComparer.Ordinal);
        var ranked = definition.Buckets.Where(b => admission.Buckets.Contains(b.Id))
            .Select(b => new { Bucket = b, Overlap = b.Cards.Count(deckIds.Contains) }).Where(x => x.Overlap > 0)
            .OrderByDescending(x => x.Overlap).ThenBy(x => x.Bucket.Id, StringComparer.Ordinal).ToList();
        if (ranked.Count == 0) return new List<RunBucket>();
        string cls = ranked[0].Bucket.Class;
        return ranked.Where(x => x.Bucket.Class == cls).Take(count).Select(x => x.Bucket).ToList();
    }
}
