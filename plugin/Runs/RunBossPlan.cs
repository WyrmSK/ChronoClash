using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.37 (provisional boss rebalance; the user: the bosses' plays lack strength, and Ragnaros played "una ensalada sin plan":
// Shadow Bolt, Jade Spirit, Unexpected Results, Snake Trap...). The one place that says which card a boss's deck should take
// when a rule trades cards into it: the round's deck upgrade (RunBossDeckUpgrade) and the curve fix and board clears
// (RunBossPower.Shape) both ask it.
//
// The deck's plan is what its cards' archetype tags say (the run's "archetypes" block, the curated pool's tags: RunArchetypes.
// Profile, the same reading the player's offers use). Its specific tags are the active ones that name a plan (weight 3 or more:
// a tribe, Secrets, Jade, Spell Damage, Deathrattle...).
//  - Off plan: a card tagged "chaos" (it plays random cards: Unexpected Results, Mysterious Tome's kind), or a card with a
//    specific tag of its own when none of its specific tags is the deck's (Jade Spirit in an Elemental deck). A card with no
//    specific tag (removal, a Taunt minion, card draw) fits any plan. A deck with no specific tag finds only "chaos" off plan.
//  - Strength: the "power" weights of "bossPower.plan" over the card's tags (removal, board clears, card draw, Taunt, Divine
//    Shield, Deathrattle...), plus OnPlanBonus when it shares a specific tag with the deck.
// Without the "archetypes" block or a "plan" block every card is on plan and weighs 0: the rules trade as they did before.
public sealed class RunBossPlan
{
    // "bossPower.plan": { "power": { tag: weight } } (remix/bosses/boss-power.json). Weights -10..10; a negative one marks a
    // card weaker (chaos).
    public IReadOnlyDictionary<string, int> Power = new Dictionary<string, int>(StringComparer.Ordinal);
    public const int OnPlanBonus = 3, SpecificWeight = 3;
    public const string Chaos = "chaos";

    private readonly RunArchetypes archetypes;
    private readonly HashSet<string> specific = new HashSet<string>(StringComparer.Ordinal);

    public RunBossPlan() { }

    private RunBossPlan(RunBossPlan rules, RunArchetypes archetypes, IReadOnlyList<string> deck, IRunAffixCards cards)
    {
        Power = rules?.Power ?? Power;
        this.archetypes = archetypes;
        if (archetypes == null || deck == null) return;
        RunDeckProfile profile = archetypes.Profile(deck, cards);
        specific.UnionWith(profile.Active.Where(t => archetypes.WeightOf(t) >= SpecificWeight));
    }

    // The plan of a boss deck under these rules (rules may be null: no weights, the plan's on/off-plan reading only).
    public static RunBossPlan Of(RunBossPlan rules, RunDefinition definition, IReadOnlyList<string> deck, IRunAffixCards cards) =>
        new RunBossPlan(rules, definition?.Remix?.Archetypes, deck, cards);

    // The deck's specific tags (empty: no plan beyond "no chaos").
    public IReadOnlyCollection<string> Specific => specific;

    private IReadOnlyList<string> TagsOf(string card) => archetypes?.TagsOf(card) ?? (IReadOnlyList<string>)new string[0];

    public bool OffPlan(string card)
    {
        if (archetypes == null) return false;
        var tags = TagsOf(card);
        if (tags.Contains(Chaos)) return true;
        if (specific.Count == 0) return false;
        var own = tags.Where(t => archetypes.WeightOf(t) >= SpecificWeight).ToList();
        return own.Count > 0 && !own.Any(specific.Contains);
    }

    public bool SharesPlan(string card) => specific.Count > 0 && TagsOf(card).Any(specific.Contains);

    // How strong the card is for this deck: its tags' power, OnPlanBonus when it shares the plan.
    public int Score(string card)
    {
        int score = 0;
        foreach (string tag in TagsOf(card))
            if (Power.TryGetValue(tag, out int weight)) score += weight;
        return score + (SharesPlan(card) ? OnPlanBonus : 0);
    }

    // The candidates in the order a trade should take them: on plan before off plan, then the strongest first; ties keep the
    // order they came in (the caller's seeded order). With no archetypes and no weights, the order is the caller's.
    public List<string> Rank(IEnumerable<string> candidates) =>
        candidates.OrderBy(id => OffPlan(id) ? 1 : 0).ThenByDescending(Score).ToList();

    internal static RunBossPlan Parse(IDictionary<string, object> row)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "about" && k != "power");
        if (unknown != null) throw new InvalidDataException("bossPower.plan: unknown key \"" + unknown + "\"");
        var power = new Dictionary<string, int>(StringComparer.Ordinal);
        if (row.TryGetValue("power", out object value) && value != null)
        {
            var map = NpcWorldJson.Object(value);
            foreach (string tag in map.Keys) power[tag] = RunRemixOptions.Int(map, tag, -10, 10, "bossPower.plan.power");
        }
        return new RunBossPlan { Power = power };
    }
}
