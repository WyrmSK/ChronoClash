using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix.8's optional challenges ("challenges"; remix/desafios-y-sets.md). A run with them starts with an offer of challenges
// (after the hero power, before the draft) on the treasure screen, one client card per challenge whose text the plugin
// replaces (Texts). The run may skip it. A challenge met earns a gift: the next rewards start with 1 of 3 cards of the deck,
// each with an affix of the gift's tier. Failing one costs nothing.
public sealed class RunChallengeOptions
{
    // How many challenges the offer shows (1..3).
    public int Offer = RunAdmission.OfferSize;
    // The affix tier of the gift (RunRewardKind.LegendaryGift).
    public const string Legendary = "legendary";
    public string GiftTier = Legendary;
    public IReadOnlyList<RunChallenge> List = new RunChallenge[0];
    // remix 8.5: a challenge met also brings a relic offer (a passive treasure) after the gift when the run has no shop; with
    // the shop it pays the shop's challenge gold instead ("relic").
    public bool Relic;

    // What a met challenge adds to its gift in this run: the shop's gold, else the relic offer (Texts names it).
    public RunChallengeExtra Extra(RunRemixOptions remix) =>
        remix?.Shop != null && remix.Shop.Challenge > 0 ? new RunChallengeExtra { Gold = remix.Shop.Challenge }
        : new RunChallengeExtra { Relic = remix?.Shop == null && Relic };

    public RunChallenge ById(string id) => id == null ? null : List.FirstOrDefault(c => c.Id == id);
    public RunChallenge ByCard(string card) => card == null ? null : List.FirstOrDefault(c => c.Card == card);

    private static readonly string[] Keys = { "offer", "gift", "list", "relic" };

    internal static RunChallengeOptions Parse(IDictionary<string, object> row, RunDefinition definition, RunRemixOptions options)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException("challenges: unknown key \"" + unknown + "\"");
        var result = new RunChallengeOptions {
            Offer = row.ContainsKey("offer") ? RunRemixOptions.Int(row, "offer", 1, RunAdmission.OfferSize, "challenges") : RunAdmission.OfferSize,
            GiftTier = row.ContainsKey("gift") ? NpcWorldJson.Text(row, "gift") : Legendary,
            Relic = NpcWorldJson.Boolean(row, "relic", false),
        };
        RunAffixRules affixes = definition.Affixes;
        if (affixes == null) throw new InvalidDataException("challenges needs the \"affixes\" block: its gift is an affix.");
        if (!affixes.Pools.Values.Any(t => t.ContainsKey(result.GiftTier))) throw new InvalidDataException("challenges.gift: no affix pool has the tier " + result.GiftTier);
        var list = new List<RunChallenge>();
        foreach (object item in NpcWorldJson.List(row, "list"))
        {
            RunChallenge challenge = RunChallenge.Parse(NpcWorldJson.Object(item), definition, options);
            if (list.Any(c => c.Id == challenge.Id)) throw new InvalidDataException("challenges: " + challenge.Id + " is listed twice.");
            if (list.Any(c => c.Card == challenge.Card)) throw new InvalidDataException("challenges." + challenge.Id + ": card " + challenge.Card + " already shows another challenge.");
            list.Add(challenge);
        }
        if (list.Count == 0) throw new InvalidDataException("challenges: the list is empty.");
        result.List = list;
        return result;
    }
}

// What a met challenge brings besides its affix gift (remix 8.5): the run's gold, or a relic offer.
public sealed class RunChallengeExtra
{
    public int Gold;
    public bool Relic;
}

public sealed class RunChallenge
{
    public string Id;
    // The client card that shows the challenge on the treasure screen (its text replaced; never a card a run offers).
    public string Card;
    // When it is checked: exactly at the win of round AtWin, or at every win up to round ByWin. One of them is set.
    public int AtWin, ByWin;
    // What it asks; exactly one is set.
    public int? DeckAtMost, PassivesAtMost, GoldenAtLeast, AffixedAtLeast;
    // With AffixedAtLeast: only a card holding an affix of this tier or a higher one counts ("affixTier"; null: any affix).
    // Higher is later in the definition's tier list (common, rare, epic, legendary, mythic).
    public string AffixTier;

    // Whether the win that made `wins` defeated bosses checks this challenge.
    public bool Checks(int wins) => AtWin > 0 ? wins == AtWin : wins >= 1 && wins <= ByWin;

    // rules and cards name an affix's tier (AffixTier); without them a tiered count finds nothing.
    public bool Met(RunState state, RunAffixRules rules = null, IRunAffixCards cards = null)
    {
        if (DeckAtMost.HasValue) return state.Deck.Count <= DeckAtMost.Value;
        if (PassivesAtMost.HasValue) return state.Passives.Count <= PassivesAtMost.Value;
        if (GoldenAtLeast.HasValue) return state.Remix.Golden.Values.Sum() >= GoldenAtLeast.Value;
        // remix 8.15: deck copies, each with its own affixes.
        return state.Deck.Distinct().Sum(id => RunCopies.Of(state, id).Count(c => c.Affixes.Any(a => Counts(rules, cards, id, a)))) >= AffixedAtLeast.Value;
    }

    private bool Counts(RunAffixRules rules, IRunAffixCards cards, string card, string affix)
    {
        if (AffixTier == null) return true;
        if (rules == null || cards == null) return false;
        var order = rules.Tiers.Select(t => t.Key).ToList();
        string tier = rules.TierOf(cards.TypeOf(card), affix);
        return tier != null && order.IndexOf(tier) >= order.IndexOf(AffixTier);
    }

    // The card's text in the client's markup, per client locale (enUS, esES, esMX, zhCN), with the gift's tier and what the run adds
    // to it (RunChallengeOptions.Extra; null: nothing).
    public IReadOnlyDictionary<string, string> Texts(string giftTier, RunChallengeExtra extra = null)
    {
        string en = "<b>Challenge:</b> " + (AtWin > 0 ? "After you win round " + AtWin : "After you win any round up to " + ByWin) + ", " + Condition(false)
            + ".\n<b>Reward:</b> " + Article(giftTier) + " " + giftTier + " affix for 1 of 3 cards of your deck"
            + (extra?.Gold > 0 ? " and " + extra.Gold + " gold" : extra?.Relic == true ? ", then a relic" : "") + ".";
        string es = "<b>Desafío:</b> " + (AtWin > 0 ? "Al ganar la ronda " + AtWin : "Al ganar alguna ronda hasta la " + ByWin) + ", " + Condition(true)
            + ".\n<b>Premio:</b> un afijo " + Tier(giftTier) + " para 1 de 3 cartas de tu mazo"
            + (extra?.Gold > 0 ? " y " + extra.Gold + " de oro" : extra?.Relic == true ? ", y después una reliquia" : "") + ".";
        string zh = "<b>挑战：</b>" + (AtWin > 0
                ? PluginText.Get("zhCN", "run.challenge.time.at", "After you win round {0}, ", AtWin)
                : PluginText.Get("zhCN", "run.challenge.time.by", "After you win any round up to {0}, ", ByWin))
            + ConditionZh() + "。\n<b>奖励：</b>"
            + PluginText.Get("zhCN", "run.challenge.reward", "Add a {0} affix to 1 of 3 cards in your deck{1}.", TierZh(giftTier),
                extra?.Gold > 0 ? PluginText.Get("zhCN", "run.challenge.reward.gold", " and {0} gold", extra.Gold)
                : extra?.Relic == true ? PluginText.Get("zhCN", "run.challenge.reward.relic", ", then a relic") : "");
        return new Dictionary<string, string>(StringComparer.Ordinal) { { "enUS", en }, { "esES", es }, { "esMX", es }, { "zhCN", zh } };
    }

    private string ConditionZh()
    {
        if (DeckAtMost.HasValue)
            return PluginText.Get("zhCN", "run.challenge.condition.deck", "have {0} or fewer cards in your deck", DeckAtMost);
        if (PassivesAtMost.HasValue)
            return PassivesAtMost == 0
                ? PluginText.Get("zhCN", "run.challenge.condition.passives.none", "have no passive treasure")
                : PluginText.Get("zhCN", "run.challenge.condition.passives", "have {0} or fewer passive treasures", PassivesAtMost);
        if (GoldenAtLeast.HasValue)
            return GoldenAtLeast == 1
                ? PluginText.Get("zhCN", "run.challenge.condition.golden.one", "have a golden card")
                : PluginText.Get("zhCN", "run.challenge.condition.golden", "have {0} golden cards", GoldenAtLeast);
        if (AffixTier != null)
            return PluginText.Get("zhCN", "run.challenge.condition.affix.tier", "have {0} cards with a {1} or better affix in your deck", AffixedAtLeast, TierZh(AffixTier));
        return PluginText.Get("zhCN", "run.challenge.condition.affix", "have {0} cards with an affix in your deck", AffixedAtLeast);
    }

    private static string TierZh(string tier)
    {
        switch (tier)
        {
            case "common": return PluginText.Get("zhCN", "run.remix.tier.common", "common");
            case "rare": return PluginText.Get("zhCN", "run.remix.tier.rare", "rare");
            case "epic": return PluginText.Get("zhCN", "run.remix.tier.epic", "epic");
            case "legendary": return PluginText.Get("zhCN", "run.remix.tier.legendary", "legendary");
            case "mythic": return PluginText.Get("zhCN", "run.remix.tier.mythic", "mythic");
            default: return tier;
        }
    }

    private string Condition(bool spanish)
    {
        if (DeckAtMost.HasValue) return spanish ? "ten " + DeckAtMost + " cartas o menos en tu mazo" : "have " + DeckAtMost + " or fewer cards in your deck";
        if (PassivesAtMost.HasValue)
            return PassivesAtMost == 0 ? (spanish ? "no tengas tesoros pasivos" : "have no passive treasure")
                : spanish ? "ten " + PassivesAtMost + " tesoros pasivos o menos" : "have " + PassivesAtMost + " or fewer passive treasures";
        if (GoldenAtLeast.HasValue)
            return GoldenAtLeast == 1 ? (spanish ? "ten una carta dorada" : "have a golden card")
                : spanish ? "ten " + GoldenAtLeast + " cartas doradas" : "have " + GoldenAtLeast + " golden cards";
        if (AffixTier != null)
            return spanish ? "ten " + AffixedAtLeast + " cartas con un afijo " + Tier(AffixTier) + " o mejor en tu mazo"
                : "have " + AffixedAtLeast + " cards with " + Article(AffixTier) + " " + AffixTier + " or better affix in your deck";
        return spanish ? "ten " + AffixedAtLeast + " cartas con afijo en tu mazo" : "have " + AffixedAtLeast + " cards with an affix in your deck";
    }

    private static string Article(string tier) => "aeiou".IndexOf(char.ToLowerInvariant(tier[0])) >= 0 ? "an" : "a";

    private static string Tier(string tier)
    {
        switch (tier)
        {
            case "common": return "común";
            case "rare": return "raro";
            case "epic": return "épico";
            case "legendary": return "legendario";
            case "mythic": return "mítico";
            default: return tier;
        }
    }

    private static readonly string[] Keys = { "id", "card", "atWin", "byWin", "deckAtMost", "passivesAtMost", "goldenAtLeast", "affixedAtLeast", "affixTier" };

    internal static RunChallenge Parse(IDictionary<string, object> row, RunDefinition definition, RunRemixOptions options)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Keys.Contains(k));
        if (unknown != null) throw new InvalidDataException("challenges: unknown key \"" + unknown + "\"");
        var challenge = new RunChallenge { Id = NpcWorldJson.Text(row, "id"), Card = NpcWorldJson.Text(row, "card") };
        if (string.IsNullOrEmpty(challenge.Id) || challenge.Id.Length > 32 || string.IsNullOrEmpty(challenge.Card))
            throw new InvalidDataException("challenges: every challenge needs an id (up to 32 characters) and a card.");
        string what = "challenges." + challenge.Id;
        // The gift is the next round's first reward, so the last round's win cannot check a challenge.
        int last = definition.Rounds.Count - 1;
        if (last < 1) throw new InvalidDataException(what + ": a run needs 2 rounds or more for a challenge.");
        if (row.ContainsKey("atWin") == row.ContainsKey("byWin")) throw new InvalidDataException(what + ": give exactly one of atWin and byWin.");
        if (row.ContainsKey("atWin")) challenge.AtWin = RunRemixOptions.Int(row, "atWin", 1, last, what);
        else challenge.ByWin = RunRemixOptions.Int(row, "byWin", 1, last, what);
        int? Optional(string key, int min, int max) => row.ContainsKey(key) ? RunRemixOptions.Int(row, key, min, max, what) : (int?)null;
        challenge.DeckAtMost = Optional("deckAtMost", 1, 100);
        challenge.PassivesAtMost = Optional("passivesAtMost", 0, 20);
        challenge.GoldenAtLeast = Optional("goldenAtLeast", 1, 30);
        challenge.AffixedAtLeast = Optional("affixedAtLeast", 1, 100);
        int asks = new[] { challenge.DeckAtMost, challenge.PassivesAtMost, challenge.GoldenAtLeast, challenge.AffixedAtLeast }.Count(v => v.HasValue);
        if (asks != 1) throw new InvalidDataException(what + ": give exactly one of deckAtMost, passivesAtMost, goldenAtLeast and affixedAtLeast.");
        if (challenge.GoldenAtLeast.HasValue && !options.TripleMerge) throw new InvalidDataException(what + ": goldenAtLeast needs \"tripleMerge\".");
        if (row.ContainsKey("affixTier"))
        {
            challenge.AffixTier = NpcWorldJson.Text(row, "affixTier");
            if (!challenge.AffixedAtLeast.HasValue) throw new InvalidDataException(what + ": affixTier goes with affixedAtLeast.");
            if (definition.Affixes == null || !definition.Affixes.Tiers.Any(t => t.Key == challenge.AffixTier))
                throw new InvalidDataException(what + ": affixTier " + challenge.AffixTier + " is not a tier of the affixes.");
        }
        return challenge;
    }
}
