using System;
using System.Collections.Generic;
using System.Linq;

// Strict content admission: a start deck, boss, bucket or treasure is offered only when every card it names is playable
// (implemented by the engine and, in the plugin, known to the client). Blocked entries stay in the data with the cards
// that block them, so the report is the engine work list. A run is ready when every round can find a boss and every
// offer the reward schedule makes can show its options.
public sealed class RunBlocked
{
    public string Kind, Id;
    public IReadOnlyList<string> Missing;
}

public sealed class RunAdmission
{
    // Each offer shows this many options (bundles or treasures).
    public const int OfferSize = 3;

    public RunDefinition Definition { get; private set; }
    public IReadOnlyCollection<string> Classes { get; private set; }
    public IReadOnlyCollection<string> Bosses { get; private set; }
    public IReadOnlyCollection<string> Buckets { get; private set; }
    public IReadOnlyCollection<string> PassiveTreasures { get; private set; }
    public IReadOnlyCollection<string> ActiveTreasures { get; private set; }
    public bool BonusChallengeAdmitted { get; private set; }
    public IReadOnlyList<string> MissingExtraCards { get; private set; }
    public IReadOnlyList<RunBlocked> Blocked { get; private set; }
    private IReadOnlyDictionary<string, IReadOnlyList<string>> pools;
    // What the run asks of a card to give it an affix; null: affixes are never rolled (and a definition with affixes is not ready).
    public IRunAffixCards AffixCards { get; private set; }
    private Func<string, bool> playableCard, labelledCard;

    // Cards a run never offers even though the engine plays them: the Assemble cards (AssembleRules.RecipeIds). The client
    // shows the player's Assemble choice in its own display, which needs one choice of four halves, and this engine asks two
    // choices, so the second never appears and the turn cannot end (remix/ROADMAP.md). A bucket, treasure, start deck or boss
    // that names one is blocked like an unplayable card, a class pool leaves them out, and a fight's deck addition is refused.
    // The runs suite checks this list against the engine's Assemble cards.
    public static readonly IReadOnlyCollection<string> WithheldCards = new HashSet<string>(new[] {
        "BE_004", "BE_044", "BE_045", "BE_087", "BE_114", "BE_229", "BE_257", "BE_262", "BE_553", "BE_571", "BE_702", "BE_740", "BE_851",
    }, StringComparer.Ordinal);

    public bool CanPlay(string id) => !string.IsNullOrEmpty(id) && !WithheldCards.Contains(id) && playableCard(id);
    // Whether the client can show the card (a display-only card: a challenge's, remix.8).
    public bool CanShow(string id) => !string.IsNullOrEmpty(id) && labelledCard(id);

    // The cards a bundle of this bucket draws from: its list, and for a class-pool bucket also every playable Wild collectible
    // card of its class (the classCards source given to Evaluate; none when it was not given).
    public IReadOnlyList<string> Pool(RunBucket bucket) =>
        bucket.ClassPool && pools.TryGetValue(bucket.Id, out var pool) ? pool : bucket.Cards;

    // playable: the engine implements the card and the client can show it. labelled: the client can show the card; used for
    // display-only cards (a loot bucket's title card), which never enter play.
    // classCards: the deckable Wild collectible card ids of a class (CardClass name; the shipped source is
    // RunClassCards.ClassCards), for class-pool buckets.
    public static RunAdmission Evaluate(RunDefinition definition, Func<string, bool> playable, Func<string, bool> labelled,
        Func<string, IEnumerable<string>> classCards = null, IRunAffixCards affixCards = null)
    {
        if (definition == null) throw new ArgumentNullException(nameof(definition));
        if (playable == null) throw new ArgumentNullException(nameof(playable));
        if (labelled == null) throw new ArgumentNullException(nameof(labelled));
        var verdicts = new Dictionary<string, bool>(StringComparer.Ordinal);
        bool Playable(string id)
        {
            bool verdict;
            if (!verdicts.TryGetValue(id, out verdict)) verdicts[id] = verdict = !WithheldCards.Contains(id) && playable(id);
            return verdict;
        }
        var blocked = new List<RunBlocked>();
        HashSet<string> Admit(string kind, IEnumerable<KeyValuePair<string, IEnumerable<string>>> entries, Func<string, string> label = null)
        {
            var admitted = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in entries)
            {
                string title = label == null ? null : label(entry.Key);
                var missing = entry.Value.Where(id => !Playable(id))
                    .Concat(title != null && !labelled(title) ? new[] { title } : new string[0])
                    .Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
                if (missing.Count == 0) admitted.Add(entry.Key);
                else blocked.Add(new RunBlocked { Kind = kind, Id = entry.Key, Missing = missing });
            }
            return admitted;
        }
        KeyValuePair<string, IEnumerable<string>> Entry(string id, IEnumerable<string> cards) =>
            new KeyValuePair<string, IEnumerable<string>>(id, cards);

        var pools = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (RunBucket bucket in definition.Buckets.Where(b => b.ClassPool))
            pools[bucket.Id] = bucket.Cards.Concat((classCards?.Invoke(bucket.Class) ?? new string[0]).Where(Playable))
                .Distinct(StringComparer.Ordinal).ToList();

        var bonusCards = definition.BonusChallenge == null ? new List<string>()
            : definition.BonusChallenge.AllCards().Where(id => !Playable(id)).Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        if (definition.BonusChallenge != null && bonusCards.Count > 0)
            blocked.Add(new RunBlocked { Kind = "bonus", Id = "bonus", Missing = bonusCards });
        var extraMissing = (definition.ExtraCards ?? Array.Empty<string>()).Where(id => !Playable(id))
            .Distinct().OrderBy(id => id, StringComparer.Ordinal).ToList();
        if (extraMissing.Count > 0)
            blocked.Add(new RunBlocked { Kind = "extra", Id = "extra", Missing = extraMissing });

        return new RunAdmission {
            Definition = definition,
            pools = pools,
            playableCard = playable,
            labelledCard = labelled,
            AffixCards = affixCards,
            Classes = Admit("class", definition.Classes.Select(c => Entry(c.Class, c.AllCards()))),
            Bosses = Admit("boss", definition.Bosses.Select(b => Entry(b.Id, b.AllCards()))),
            Buckets = Admit("bucket", definition.Buckets.Select(b => Entry(b.Id, b.Cards)), id => definition.Bucket(id).Title),
            PassiveTreasures = Admit("passive", definition.PassiveTreasures.Select(t => Entry(t, new[] { t }))),
            ActiveTreasures = Admit("active", definition.ActiveTreasures.Select(t => Entry(t, new[] { t }))),
            BonusChallengeAdmitted = bonusCards.Count == 0,
            MissingExtraCards = extraMissing,
            Blocked = blocked,
        };
    }

    // The cards a single-card pick (RunRewardKind.CardPick) draws from: every card of the class's admitted buckets, once each,
    // in definition order.
    public IReadOnlyList<string> PickPool(string cls) =>
        Definition.Buckets.Where(b => b.Class == cls && Buckets.Contains(b.Id)).SelectMany(Pool).Distinct(StringComparer.Ordinal).ToList();

    // A card removal (RunRewardKind.CardRemove) never takes the deck below the class's start deck: the size the run's first
    // fight was authored for, so every fight has at least that many cards to draw.
    // A drafted start begins the first fight with the draft's size.
    public int MinimumDeck(string cls) => Definition.DraftPicks > 0 ? Definition.DraftPicks : Definition.ClassStart(cls)?.Deck.Count ?? 0;

    // The cards a removal can offer: each different card of the deck once, in deck order, but never a treasure (a passive
    // listed with the deck or an active treasure): treasures are rewards the run keeps.
    public List<string> Removable(IEnumerable<string> deck) =>
        deck.Where(id => !Definition.PassiveTreasures.Contains(id) && !Definition.ActiveTreasures.Contains(id))
            .Distinct(StringComparer.Ordinal).ToList();

    public bool IsReady => Problems().Count == 0;

    // Why the run cannot be offered yet; empty when it can.
    public IReadOnlyList<string> Problems()
    {
        var problems = new List<string>();
        foreach (RunClassStart start in Definition.Classes)
            if (!Classes.Contains(start.Class)) problems.Add("class " + start.Class + ": start deck is not playable");
        foreach (RunRound round in Definition.Rounds)
        {
            if (!Definition.Bosses.Any(b => Bosses.Contains(b.Id) && b.Rounds.Contains(round.Number)))
                problems.Add("round " + round.Number + ": no admitted boss");
            else if (Definition.Bosses.Any(b => b.Classes.Count > 0))
                foreach (RunClassStart start in Definition.Classes)
                    if (!Definition.Bosses.Any(b => Bosses.Contains(b.Id) && b.Rounds.Contains(round.Number) && b.MatchesClass(start.Class)))
                        problems.Add("round " + round.Number + " (" + start.Class + "): no admitted boss");
        }
        var kinds = Definition.Rounds.SelectMany(r => r.Rewards).Distinct().ToList();
        if (kinds.Contains(RunRewardKind.Loot) || kinds.Contains(RunRewardKind.LootPick))
            foreach (RunClassStart start in Definition.Classes)
            {
                int count = Definition.Buckets.Count(b => b.Class == start.Class && Buckets.Contains(b.Id));
                if (count < OfferSize) problems.Add("class " + start.Class + ": " + count + " admitted loot buckets, needs " + OfferSize);
            }
        // A pick never offers a card the deck holds, so each class needs a full offer past every card a run can take.
        // A drafted start draws from the same pool, one card more each pick; a loot pick adds one card at most.
        int picks = Definition.Rounds.Sum(r => r.Rewards.Count(k => k == RunRewardKind.CardPick)) + Definition.DraftPicks;
        if (picks > 0)
            foreach (RunClassStart start in Definition.Classes)
            {
                int needed = OfferSize + MinimumDeck(start.Class)
                    + Definition.Rounds.Sum(r => r.Rewards.Sum(k => k == RunRewardKind.LootPick ? 1 : OfferSize));
                int count = PickPool(start.Class).Count;
                if (count < needed) problems.Add("class " + start.Class + ": " + count + " cards for single picks, needs " + needed);
            }
        // A removal needs the deck above its minimum and three different removable cards, every time the schedule offers one.
        // Walks each class's schedule with the cards a run is sure to have: a bundle adds three, a pick one new card, an
        // active treasure one (not removable); each removal takes one card and, at worst, one different card. A fight's own
        // deck additions only add, so they are left out.
        if (Definition.Rounds.Any(r => r.Rewards.Contains(RunRewardKind.CardRemove)))
            foreach (RunClassStart start in Definition.Classes)
            {
                int size = MinimumDeck(start.Class), floor = size;
                int different = Definition.DraftPicks > 0 ? Definition.DraftPicks : Removable(start.Deck).Count;
                foreach (RunRound round in Definition.Rounds)
                    foreach (RunRewardKind kind in round.Rewards)
                        switch (kind)
                        {
                            case RunRewardKind.Loot: size += OfferSize; break;
                            // A loot pick's card may be one the deck holds: one card more, no different one sure.
                            case RunRewardKind.LootPick: size++; break;
                            case RunRewardKind.CardPick: size++; different++; break;
                            case RunRewardKind.ActiveTreasure: size++; break;
                            case RunRewardKind.CardRemove:
                                if (size <= floor)
                                    problems.Add("class " + start.Class + ": round " + round.Number + " removes a card from a deck of " + size
                                        + ", which must keep " + floor);
                                else if (different < OfferSize)
                                    problems.Add("class " + start.Class + ": round " + round.Number + " removes a card with only " + different
                                        + " different removable cards sure to be in the deck, needs " + OfferSize);
                                size--; different--;
                                break;
                        }
            }
        if (Definition.Affixes != null)
        {
            if (AffixCards == null) problems.Add("affixes: no card answers given to admission");
            else
                foreach (string affix in Definition.Affixes.AllAffixes())
                    if (!AffixCards.Knows(affix)) problems.Add("affixes: unknown affix " + affix);
        }
        // Only a picked, nonrepeatable treasure shrinks its pool. Reserve enough options for the last offer.
        int passiveOffers = Definition.Rounds.Sum(r => r.Rewards.Count(k => k == RunRewardKind.PassiveTreasure));
        int activeOffers = Definition.Rounds.Sum(r => r.Rewards.Count(k => k == RunRewardKind.ActiveTreasure));
        int nonrepeatable = PassiveTreasures.Count(id => !Definition.RepeatablePassives.Contains(id));
        int passiveNeeded = passiveOffers == 0 ? 0 : OfferSize + Math.Min(nonrepeatable, passiveOffers - 1);
        int activeNeeded = activeOffers == 0 ? 0 : OfferSize + activeOffers - 1;
        var locked = new HashSet<string>(Definition.LockedTreasures ?? Array.Empty<string>(), StringComparer.Ordinal);
        if (Definition.PassiveTreasuresByClass == null)
        {
            int unlocked = PassiveTreasures.Count(t => !locked.Contains(t));
            if (unlocked < passiveNeeded) problems.Add(unlocked + " admitted passive treasures, needs " + passiveNeeded);
        }
        else
            foreach (RunClassStart start in Definition.Classes)
            {
                int unlocked = Definition.PassiveTreasuresFor(start.Class).Count(t => PassiveTreasures.Contains(t) && !locked.Contains(t));
                if (unlocked < passiveNeeded) problems.Add("class " + start.Class + ": " + unlocked + " admitted passive treasures, needs " + passiveNeeded);
            }
        if (Definition.ActiveTreasuresByClass == null)
        {
            int unlocked = ActiveTreasures.Count(t => !locked.Contains(t));
            if (unlocked < activeNeeded) problems.Add(unlocked + " admitted active treasures, needs " + activeNeeded);
        }
        else
            foreach (RunClassStart start in Definition.Classes)
            {
                int unlocked = Definition.ActiveTreasuresFor(start.Class).Count(t => ActiveTreasures.Contains(t) && !locked.Contains(t));
                if (unlocked < activeNeeded) problems.Add("class " + start.Class + ": " + unlocked + " admitted active treasures, needs " + activeNeeded);
            }
        if (!BonusChallengeAdmitted) problems.Add("bonus challenge is not playable");
        if (MissingExtraCards.Count > 0) problems.Add("extra cards missing: " + string.Join(", ", MissingExtraCards));
        if (Definition.RequiresFullAdmission)
            foreach (var group in Blocked.Where(entry => entry.Kind == "boss" || entry.Kind == "bucket" ||
                entry.Kind == "passive" || entry.Kind == "active").GroupBy(entry => entry.Kind))
                problems.Add(group.Count() + " blocked " + group.Key + " entries");
        return problems;
    }

    // Human-readable coverage: admitted counts, then each blocked entry with the cards that block it.
    public IReadOnlyList<string> Report()
    {
        var lines = new List<string> {
            Definition.Id + " v" + Definition.Version + ": classes " + Classes.Count + "/" + Definition.Classes.Count
                + ", bosses " + Bosses.Count + "/" + Definition.Bosses.Count + ", buckets " + Buckets.Count + "/" + Definition.Buckets.Count
                + ", passive treasures " + PassiveTreasures.Count + "/" + Definition.PassiveTreasures.Count
                + ", active treasures " + ActiveTreasures.Count + "/" + Definition.ActiveTreasures.Count,
        };
        foreach (RunBlocked entry in Blocked)
            lines.Add("  blocked " + entry.Kind + " " + entry.Id + ": " + string.Join(", ", entry.Missing));
        foreach (string problem in Problems()) lines.Add("  not ready: " + problem);
        return lines;
    }
}
