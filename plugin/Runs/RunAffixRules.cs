using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// What the run needs to know about a card to give it an affix (an extra keyword for the rest of the run). The plugin and the
// suites answer from the engine (RunAffixCards); the run rules stay free of engine types.
public interface IRunAffixCards
{
    // The card's type as the definition's pools name it: MINION, WEAPON, SPELL (others never take affixes).
    string TypeOf(string cardId);
    bool Knows(string affix);
    // Whether the card can take the affix on top of the ones it holds: an affix of the card's type, not a keyword printed or
    // held (numbers stack), one that means something for it and is safe (RunAffixes.CanTake).
    bool CanTake(string cardId, IReadOnlyCollection<string> held, string affix);
    // The affixes the card has printed (a Battlecry card counts as having "battlecry-discover").
    IReadOnlyCollection<string> Native(string cardId);
    // The card's printed mana cost (boss affixes give a boss's strongest minions first); 0 for an unknown card.
    int CostOf(string cardId);
    // The card's English rules text, client markup and all; null for an unknown card.
    string TextOf(string cardId);
}

// The card's class as the definition names classes (MAGE, ..., NEUTRAL); null for an unknown card. A run's "classShare"
// (RunRemixOptions.ClassShare) splits its card offers by it. Apart from IRunAffixCards so an answer set without it still builds;
// without it the share is not applied.
public interface IRunCardClasses
{
    string ClassOf(string cardId);
}

// remix 8.46: whether a card's key part works for a hero of the class (RunAffixCards.WorksForClass: Imbue, Corpses, another class's
// Hero Power), for the offers' cards of other classes. Apart from IRunCardClasses, as IRunCardRarity is.
public interface IRunClassMechanics
{
    bool WorksForClass(string cardId, string cls);
}

// remix 8.19: whether a card is "from another class" for a hero of the class (the engine's CardClassRules.IsFromAnotherClass:
// never a neutral card, a multi-class card by its classes), for the black market, the only seller of such cards. Without it the
// run compares IRunCardClasses.ClassOf with the class.
public interface IRunCardDeckClass
{
    bool FromAnotherClass(string cardId, string heroClass);
}

// "affixes" in a run definition: each card a Loot, CardPick or ActiveTreasure offer shows rolls an affix with the round's
// chance, which joins the card id (every copy) when the option is chosen. A card holds at most MaxPerCard affixes; numbers
// stack. The chance and the tier weights can grow with the round ("start mega-vanilla, end cosmic"): the round of an offer is
// the boss just beaten, the rewards' own round.
public sealed class RunAffixRules
{
    public static readonly IReadOnlyList<string> Types = new[] { "MINION", "WEAPON", "SPELL" };

    public int MaxPerCard;
    // "chance": percent of offered cards that roll an affix, one number or one per round (the last one for later rounds).
    public IReadOnlyList<double> Chances;
    // Weighted toward affixes that 3 or more deck cards have printed (a Deathrattle deck rolls "deathrattle-copy" more).
    public bool DeckBias;
    // "draft": the starting draft's picks roll affixes too, at round 1 (remix.7.2); off, a draft rolls none.
    public bool Draft;
    // "tiers": tier names with their weights, in definition order; the weights up to round CurveEarly. "lateTiers": the
    // weights from round CurveLate on (same tiers), linear in between ("curve": { "early": 2, "late": 7 }). No lateTiers:
    // the same weights every round.
    public IReadOnlyList<KeyValuePair<string, double>> Tiers;
    public IReadOnlyList<KeyValuePair<string, double>> LateTiers;
    public int CurveEarly = 1, CurveLate = 1;
    // "foldInto": a tier with no pool for a card's type gives its weight to another tier (remix.7: legendary and mythic go to
    // epic until their pools exist).
    public IReadOnlyDictionary<string, string> FoldInto;
    // "pity": { "tier": "legendary", "round": 6 }: an offer of that tier guaranteed by that round. Data for remix.8; not rolled yet.
    public string PityTier;
    public int PityRound;
    // "uncapped": tiers whose affixes do not count toward MaxPerCard and are given past it (DISENO: a mythic).
    public IReadOnlyList<string> Uncapped = new string[0];
    // Type -> tier -> affix ids.
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>> Pools;

    public const int DefaultMaxPerCard = 3, BiasWeight = 2, BiasCards = 3;
    public const double DefaultChance = 100;

    public IEnumerable<string> AllAffixes() => Pools.Values.SelectMany(t => t.Values).SelectMany(a => a).Distinct();

    // The chance (percent) for an offer of the round.
    public double ChanceAt(int round) => Chances[Math.Max(0, Math.Min(Chances.Count, Math.Max(1, round)) - 1)];

    // Every tier's weight at the round, before folding (the curve between the early and the late weights).
    public IReadOnlyList<KeyValuePair<string, double>> WeightsAt(int round)
    {
        if (LateTiers == null || round <= CurveEarly) return Tiers;
        if (round >= CurveLate) return LateTiers;
        double t = (round - CurveEarly) / (double)(CurveLate - CurveEarly);
        return Tiers.Select((p, i) => new KeyValuePair<string, double>(p.Key, p.Value + (LateTiers[i].Value - p.Value) * t)).ToList();
    }

    // The tier weights a card type rolls with at the round: a tier with no pool for the type folds into its FoldInto tier.
    public IReadOnlyList<KeyValuePair<string, double>> TypeWeightsAt(string type, int round)
    {
        if (type == null || !Pools.TryGetValue(type, out var tiers)) return new KeyValuePair<string, double>[0];
        var weights = WeightsAt(round).ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var pair in WeightsAt(round))
            if (!tiers.ContainsKey(pair.Key) && FoldInto != null && FoldInto.TryGetValue(pair.Key, out string target) && tiers.ContainsKey(target))
                weights[target] += pair.Value;
        return Tiers.Where(p => tiers.ContainsKey(p.Key)).Select(p => new KeyValuePair<string, double>(p.Key, weights[p.Key])).ToList();
    }

    // The affix's tier for the card type, or null when no pool of the type lists it.
    public string TierOf(string type, string affix) =>
        type != null && Pools.TryGetValue(type, out var tiers) ? tiers.FirstOrDefault(t => t.Value.Contains(affix)).Key : null;

    // Whether the card can take the affix on top of what it holds: below the cap (affixes of an Uncapped tier neither count
    // nor wait for it) and takeable (RunAffixes.CanTake). taken: affixes out of the card's pool whatever the copy holds (a run
    // deck card: every affix any of its copies holds, RunCopies.Taken; remix 8.15, two copies never share an affix).
    public bool Allowed(IRunAffixCards cards, string cardId, IReadOnlyCollection<string> held, string affix, IReadOnlyCollection<string> taken = null)
    {
        if (taken != null && taken.Contains(affix)) return false;
        held = held ?? new string[0];
        string type = Uncapped.Count == 0 ? null : cards.TypeOf(cardId);
        // remix 8.19: the smithy's marks (RunPlaces.Marks) never count toward the cap either.
        bool Free(string a) => RunPlaces.IsMark(a) || type != null && Uncapped.Contains(TierOf(type, a));
        return (Free(affix) || held.Count(a => !Free(a)) < MaxPerCard) && cards.CanTake(cardId, held, affix);
    }

    // One affix for the card at the round, or null: the chance roll failed, the card is at the cap, its type has no pool, or
    // nothing is left to give. The chance roll is drawn first, always. A tier is then drawn by the round's weight among the
    // tiers that still have an affix for the card (only onlyTier when given), then an affix of that tier.
    // force: skips the chance roll (the pity rule's guaranteed affix). chanceBonus: points on top of the round's chance;
    // biasWeight: the deck bias weight in place of BiasWeight (0 keeps it). taken: affixes
    // out of the card's pool (Allowed).
    public string Roll(IRunAffixCards cards, string cardId, IReadOnlyCollection<string> held, IEnumerable<string> deck, Random random,
        int round = 1, string onlyTier = null, bool force = false, double chanceBonus = 0, int biasWeight = 0, IReadOnlyCollection<string> taken = null)
    {
        if (cards == null || random == null) throw new ArgumentNullException(cards == null ? nameof(cards) : nameof(random));
        if (!force && random.NextDouble() * 100 >= ChanceAt(round) + chanceBonus) return null;
        string type = cards.TypeOf(cardId);
        if (type == null || !Pools.TryGetValue(type, out var tiers)) return null;
        // One tier asked for: its weight this round does not matter.
        var open = TypeWeightsAt(type, round).Where(t => onlyTier == null ? t.Value > 0 : t.Key == onlyTier)
            .Select(t => new { Weight = onlyTier == null ? t.Value : 1, Affixes = tiers[t.Key].Where(a => Allowed(cards, cardId, held, a, taken)).ToList() })
            .Where(t => t.Affixes.Count > 0).ToList();
        if (open.Count == 0) return null;
        double roll = random.NextDouble() * open.Sum(t => t.Weight);
        var tier = (open.FirstOrDefault(t => (roll -= t.Weight) < 0) ?? open[open.Count - 1]).Affixes;
        if (!DeckBias) return tier[random.Next(tier.Count)];
        var printed = (deck ?? new string[0]).SelectMany(cards.Native).GroupBy(a => a).ToDictionary(g => g.Key, g => g.Count());
        int weight = biasWeight > 0 ? biasWeight : BiasWeight;
        var weights = tier.Select(a => printed.TryGetValue(a, out int n) && n >= BiasCards ? weight : 1).ToList();
        int pick = random.Next(weights.Sum());
        for (int i = 0; i < tier.Count; i++)
            if ((pick -= weights[i]) < 0) return tier[i];
        return tier[tier.Count - 1];
    }

    // Adds the affix to the card's list when still allowed (a bundle can show a card twice, the second over the cap).
    public bool Merge(IRunAffixCards cards, IDictionary<string, List<string>> map, string cardId, string affix)
    {
        map.TryGetValue(cardId, out var held);
        if (!Allowed(cards, cardId, held, affix)) return false;
        if (held == null) map[cardId] = held = new List<string>();
        held.Add(affix);
        return true;
    }

    internal static RunAffixRules Parse(IDictionary<string, object> row)
    {
        var rules = new RunAffixRules {
            MaxPerCard = NpcWorldJson.Integer(row, "maxPerCard", DefaultMaxPerCard),
            DeckBias = NpcWorldJson.Boolean(row, "deckBias", true),
            Draft = NpcWorldJson.Boolean(row, "draft", false),
        };
        if (rules.MaxPerCard < 1 || rules.MaxPerCard > 10) throw new InvalidDataException("affixes.maxPerCard must be 1..10: " + rules.MaxPerCard);
        if (row.ContainsKey("exclusive")) throw new InvalidDataException("affixes.exclusive is gone: affixes have no families.");
        // "chance": one number, or one per round.
        var chances = row.TryGetValue("chance", out object c) && c is System.Collections.IList list
            ? list.Cast<object>().Select((v, i) => NpcWorldJson.Number(new Dictionary<string, object> { { "c", v } }, "c")).ToList()
            : new List<double> { NpcWorldJson.Number(row, "chance", DefaultChance) };
        if (chances.Count == 0 || chances.Any(x => !(x >= 0 && x <= 100)) || chances.All(x => x == 0))
            throw new InvalidDataException("affixes.chance must be 0..100 (one number or one per round), not all 0.");
        rules.Chances = chances;
        rules.Tiers = Weights(row, "tiers", true);
        rules.LateTiers = Weights(row, "lateTiers", false);
        if (rules.LateTiers != null)
        {
            if (!rules.LateTiers.Select(p => p.Key).SequenceEqual(rules.Tiers.Select(p => p.Key)))
                throw new InvalidDataException("affixes.lateTiers must list the same tiers as affixes.tiers, in the same order.");
            var curve = NpcWorldJson.Object(row.TryGetValue("curve", out object cv) ? cv : null);
            rules.CurveEarly = NpcWorldJson.Integer(curve, "early");
            rules.CurveLate = NpcWorldJson.Integer(curve, "late");
            if (rules.CurveEarly < 1 || rules.CurveLate <= rules.CurveEarly)
                throw new InvalidDataException("affixes.curve needs 1 <= early < late: " + rules.CurveEarly + ", " + rules.CurveLate);
        }
        else if (row.ContainsKey("curve")) throw new InvalidDataException("affixes.curve needs affixes.lateTiers.");
        bool Tier(string id) => rules.Tiers.Any(p => p.Key == id);
        var fold = new Dictionary<string, string>(StringComparer.Ordinal);
        if (row.TryGetValue("foldInto", out object f))
            foreach (var pair in NpcWorldJson.Object(f))
            {
                string target = pair.Value as string;
                if (!Tier(pair.Key) || target == null || !Tier(target) || target == pair.Key)
                    throw new InvalidDataException("affixes.foldInto." + pair.Key + " must name two different tiers.");
                fold[pair.Key] = target;
            }
        rules.FoldInto = fold;
        if (row.TryGetValue("pity", out object pity))
        {
            var pityRow = NpcWorldJson.Object(pity);
            rules.PityTier = NpcWorldJson.Text(pityRow, "tier");
            rules.PityRound = NpcWorldJson.Integer(pityRow, "round");
            if (!Tier(rules.PityTier) || rules.PityRound < 1) throw new InvalidDataException("affixes.pity needs a known tier and a round from 1.");
        }
        var tiers = rules.Tiers;
        rules.Uncapped = NpcWorldJson.Strings(row, "uncapped");
        if (rules.Uncapped.Any(u => !Tier(u))) throw new InvalidDataException("affixes.uncapped names an unknown tier.");
        var pools = new Dictionary<string, IReadOnlyDictionary<string, IReadOnlyList<string>>>(StringComparer.Ordinal);
        foreach (var pair in NpcWorldJson.Object(row.TryGetValue("pools", out object p) ? p : null))
        {
            if (!Types.Contains(pair.Key)) throw new InvalidDataException("affixes.pools: unknown card type " + pair.Key);
            var byTier = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
            var typeRow = NpcWorldJson.Object(pair.Value);
            foreach (string tier in typeRow.Keys)
            {
                if (tiers.All(x => x.Key != tier)) throw new InvalidDataException("affixes.pools." + pair.Key + ": unknown tier " + tier);
                var ids = NpcWorldJson.Strings(typeRow, tier).Select(id => Id(id, "affixes.pools." + pair.Key + "." + tier)).ToList();
                if (ids.Distinct().Count() != ids.Count) throw new InvalidDataException("affixes.pools." + pair.Key + "." + tier + " lists an affix twice.");
                byTier[tier] = ids;
            }
            var all = byTier.Values.SelectMany(a => a).ToList();
            if (all.Distinct().Count() != all.Count) throw new InvalidDataException("affixes.pools." + pair.Key + ": an affix is in two tiers.");
            pools[pair.Key] = byTier;
        }
        if (pools.Count == 0) throw new InvalidDataException("affixes.pools is empty.");
        rules.Pools = pools;
        return rules;
    }

    private static List<KeyValuePair<string, double>> Weights(IDictionary<string, object> row, string key, bool required)
    {
        if (!row.TryGetValue(key, out object value))
        {
            if (required) throw new InvalidDataException("affixes." + key + " is missing.");
            return null;
        }
        var weights = new List<KeyValuePair<string, double>>();
        foreach (var pair in NpcWorldJson.Object(value))
        {
            double weight = NpcWorldJson.Number(new Dictionary<string, object> { { "w", pair.Value } }, "w");
            if (!(weight >= 0 && weight <= 1000)) throw new InvalidDataException("affixes." + key + "." + pair.Key + " must be 0..1000: " + weight);
            weights.Add(new KeyValuePair<string, double>(Id(pair.Key, "affixes." + key), weight));
        }
        if (weights.Sum(p => p.Value) == 0) throw new InvalidDataException("affixes." + key + " needs a positive weight.");
        return weights;
    }

    private static string Id(string id, string owner)
    {
        if (string.IsNullOrEmpty(id) || id.Length > 32 || id.Any(c => !(char.IsLower(c) || char.IsDigit(c) || c == '-')))
            throw new InvalidDataException(owner + ": ids are lower-case letters, digits and '-': '" + id + "'");
        return id;
    }
}
