using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.53 (the user: offers that read what the deck lacks), "needs" in the "archetypes" block next to "boardClear"
// (remix/pool/archetypes.json): card draw, single-target removal, healing or Armor, and a curve with too few cheap cards or too
// many dear ones. RunEngineArchetypes.SteerNeed gives the most urgent one a push in one slot's draw: the cards that answer it
// weigh "push" more there, less than a card of the deck's archetype does (RunArchetypes.TagBonus, SupportBonus), so it never takes
// the archetype's place. One option an offer at most is there for a need: none while the deck needs a board clear or lacks a card
// type (typeMix), which have a slot of their own. Absent: the offers as before.
//   "push", "minDeck"   the extra weight, and the deck size from which a deck is judged;
//   "removal", "draw", "heal": { "match": rules, "want": [ { "afterRound", "cards" } ], "notAggro": bool }  after that many bosses
//                       the deck wants that many cards of the rules (the last row that applies); not an aggressive deck;
//   "curve": { "low", "lowShare", "high", "highShare" }  under lowShare percent of the deck costs low or less, or over highShare
//                       percent costs high or more: the cards that cost low or less answer it;
//      "fill": { "from", "share", "cost", "draft", "after" }  RunEngineArchetypes.SteerCurve: a deck of "from" cards or more with under "share"
//                       percent of cards that cost "cost" or less (absent: low), shown none, is shown one in "draft" percent of the draft's
//                       offers and "after" percent of the others;
//   "aggro": { "cost", "tags", "share" }  an aggressive deck: its cards cost no more than cost on average, or share percent of
//                       them have one of the tags.
public sealed class RunOfferNeeds
{
    public int Push, MinDeck;
    // In the order that breaks a tie of urgency.
    public IReadOnlyList<RunOfferNeed> Cards = new RunOfferNeed[0];
    // Low -1: no curve rule.
    public int Low = -1, LowShare, High, HighShare;
    // FillFrom 0: no fill.
    public int FillFrom, FillShare, FillCost, FillDraft, FillAfter;
    public double AggroCost;
    public IReadOnlyList<string> AggroTags = new string[0];
    public int AggroShare = 101;

    public const string Curve = "curve";
    private static readonly string[] Ids = { "removal", "draw", "heal" };
    private static readonly string[] Keys = { "about", "push", "minDeck", "removal", "draw", "heal", "curve", "aggro" };

    internal static RunOfferNeeds Parse(IDictionary<string, object> row)
    {
        const string what = "archetypes.needs";
        Known(row, Keys, what);
        var needs = new RunOfferNeeds { Push = RunRemixOptions.Int(row, "push", 0, 100, what), MinDeck = RunRemixOptions.Int(row, "minDeck", 1, 60, what) };
        var cards = new List<RunOfferNeed>();
        foreach (string id in Ids)
        {
            if (!row.TryGetValue(id, out object value) || value == null) continue;
            string where = what + "." + id;
            var need = NpcWorldJson.Object(value);
            Known(need, new[] { "match", "want", "notAggro" }, where);
            var want = new List<KeyValuePair<int, int>>();
            foreach (object item in NpcWorldJson.List(need, "want"))
            {
                var step = NpcWorldJson.Object(item);
                Known(step, new[] { "afterRound", "cards" }, where + ".want");
                want.Add(new KeyValuePair<int, int>(RunRemixOptions.Int(step, "afterRound", 0, 20, where), RunRemixOptions.Int(step, "cards", 0, 60, where)));
            }
            var match = RunCardMatch.Parse(need.TryGetValue("match", out object m) ? m : null, where + ".match");
            if (match.Rules.Any(r => r.Fresh || r.OwnTags || r.Min > 1)) throw new InvalidDataException(where + ".match: \"fresh\", \"ownTags\" and \"min\" are not for a need.");
            cards.Add(new RunOfferNeed { Id = id, Match = match, Want = want.OrderBy(w => w.Key).ToList(), NotAggro = NpcWorldJson.Boolean(need, "notAggro", false) });
        }
        needs.Cards = cards;
        if (row.TryGetValue("curve", out object curveRow) && curveRow != null)
        {
            var curve = NpcWorldJson.Object(curveRow);
            Known(curve, new[] { "low", "lowShare", "high", "highShare", "fill" }, what + ".curve");
            needs.Low = RunRemixOptions.Int(curve, "low", 0, 10, what + ".curve");
            needs.LowShare = RunRemixOptions.Int(curve, "lowShare", 0, 100, what + ".curve");
            needs.High = RunRemixOptions.Int(curve, "high", 0, 30, what + ".curve");
            needs.HighShare = RunRemixOptions.Int(curve, "highShare", 1, 100, what + ".curve");
            if (curve.TryGetValue("fill", out object fillRow) && fillRow != null)
            {
                const string where = what + ".curve.fill";
                var fill = NpcWorldJson.Object(fillRow);
                Known(fill, new[] { "from", "share", "cost", "draft", "after" }, where);
                needs.FillFrom = RunRemixOptions.Int(fill, "from", 1, 60, where);
                needs.FillShare = RunRemixOptions.Int(fill, "share", 1, 100, where);
                needs.FillCost = fill.ContainsKey("cost") ? RunRemixOptions.Int(fill, "cost", 0, 10, where) : needs.Low;
                needs.FillDraft = RunRemixOptions.Int(fill, "draft", 0, 100, where);
                needs.FillAfter = RunRemixOptions.Int(fill, "after", 0, 100, where);
            }
        }
        if (row.TryGetValue("aggro", out object aggroRow) && aggroRow != null)
        {
            var aggro = NpcWorldJson.Object(aggroRow);
            Known(aggro, new[] { "cost", "tags", "share" }, what + ".aggro");
            needs.AggroCost = NpcWorldJson.Number(aggro, "cost");
            if (!(needs.AggroCost >= 0 && needs.AggroCost <= 10)) throw new InvalidDataException(what + ".aggro: \"cost\" must be 0..10.");
            needs.AggroTags = NpcWorldJson.Strings(aggro, "tags").ToList();
            needs.AggroShare = RunRemixOptions.Int(aggro, "share", 1, 101, what + ".aggro");
        }
        return needs;
    }

    private static void Known(IDictionary<string, object> row, string[] keys, string what)
    {
        string unknown = row.Keys.FirstOrDefault(k => !keys.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
    }

    // Whether the deck is an aggressive one, which wants no healing.
    public bool Aggressive(RunArchetypes archetypes, IRunAffixCards cards, IReadOnlyList<string> deck) =>
        deck.Count > 0 && (deck.Average(card => cards.CostOf(card)) <= AggroCost
            || deck.Count(card => archetypes.TagsOf(card).Any(AggroTags.Contains)) * 100 >= AggroShare * deck.Count);

    // The percent of the offers that show a cheap card to this deck when none of their own is; 0: the deck has enough, or is too small.
    public int FillChance(IRunAffixCards cards, IReadOnlyList<string> deck, bool draft) =>
        FillFrom == 0 || cards == null || deck.Count < FillFrom || deck.Count(card => cards.CostOf(card) <= FillCost) * 100 >= FillShare * deck.Count ? 0
        : draft ? FillDraft : FillAfter;

    // A cheap card of any type, a Location (which has no type here) too.
    public bool Fills(IRunAffixCards cards, string card) => cards.CostOf(card) <= FillCost;

    // Whether the card answers the need. A board clear is no single-target removal.
    public bool Answers(string need, RunArchetypes archetypes, IRunAffixCards cards, string card)
    {
        if (need == Curve) return cards.TypeOf(card) != null && cards.CostOf(card) <= Low;
        return Cards.FirstOrDefault(n => n.Id == need)?.Match.Matches(archetypes, cards, card, null, null) == true
            && !(need == "removal" && archetypes.IsBoardClear(cards, card));
    }

    // What the deck lacks most after `beaten` bosses: the need with the largest part of it missing; null when it lacks nothing.
    public string MostUrgent(RunArchetypes archetypes, IRunAffixCards cards, IReadOnlyList<string> deck, int beaten) =>
        Lacking(archetypes, cards, deck, beaten).FirstOrDefault();

    // Everything the deck lacks, the most urgent first.
    public List<string> Lacking(RunArchetypes archetypes, IRunAffixCards cards, IReadOnlyList<string> deck, int beaten)
    {
        var lacking = new List<KeyValuePair<string, double>>();
        if (cards == null || deck == null || deck.Count < MinDeck) return new List<string>();
        foreach (RunOfferNeed need in Cards)
        {
            int want = need.Want.Where(w => w.Key <= beaten).Select(w => w.Value).DefaultIfEmpty(0).Last();
            if (want == 0 || need.NotAggro && Aggressive(archetypes, cards, deck)) continue;
            double missing = (want - deck.Count(card => Answers(need.Id, archetypes, cards, card))) / (double)want;
            lacking.Add(new KeyValuePair<string, double>(need.Id, missing));
        }
        if (Low >= 0)
        {
            double low = 100.0 * deck.Count(card => cards.CostOf(card) <= Low) / deck.Count;
            double high = 100.0 * deck.Count(card => cards.CostOf(card) >= High) / deck.Count;
            lacking.Add(new KeyValuePair<string, double>(Curve, Math.Max(LowShare == 0 ? 0 : (LowShare - low) / LowShare, (high - HighShare) / HighShare)));
        }
        return lacking.Where(n => n.Value > 0).OrderByDescending(n => n.Value).Select(n => n.Key).ToList();
    }
}

// A need the deck's cards answer (RunOfferNeeds): how many cards of Match it wants, from how many bosses beaten (Want).
public sealed class RunOfferNeed
{
    public string Id;
    public RunCardMatch Match;
    public IReadOnlyList<KeyValuePair<int, int>> Want;
    public bool NotAggro;
}
