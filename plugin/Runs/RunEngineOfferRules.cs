using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.53: the rules of the card offers (RunOfferRules, "offers" in the definition's "archetypes"): which cards an offer may
// show the run. Every filter here draws nothing, so a definition without the block draws its offers as before.
public sealed partial class RunEngine
{
    private RunOfferRules OfferRules => Definition.Remix.Archetypes?.Offers;

    // The offers that show the player cards to join the deck for free, one option taken: what the ignored memory counts.
    private static bool IsCardOffer(RunRewardKind kind) =>
        kind == RunRewardKind.Loot || kind == RunRewardKind.LootPick || kind == RunRewardKind.CardPick || kind == RunRewardKind.Draft;

    // ---- The copy cap ----

    // How many more copies of the card an offer may bring (`with`: the cards that come along with it): up to the rules' "copies",
    // a legendary never a second one (MayAddCopy). No cap of copies while the run makes golden cards: three of them merge.
    // The lab's Duplicate does not ask it.
    private int CopiesLeft(RunState state, string card, IReadOnlyCollection<string> with = null)
    {
        if (!GoldenCardsOff) return int.MaxValue;
        if (IsLegendary(card)) return MayAddCopy(state, card, with) ? 1 : 0;
        if (OfferRules == null) return int.MaxValue;
        return Math.Max(0, OfferRules.Copies - state.Deck.Count(c => c == card) - (with?.Count(c => c == card) ?? 0));
    }

    public bool MayOffer(RunState state, string card, IReadOnlyCollection<string> with = null) => CopiesLeft(state, card, with) > 0;

    // A loot bundle of `slots` cards, drawn with replacement, can be filled from the pool.
    private bool CanFillBundle(RunState state, IReadOnlyList<string> pool, int slots) =>
        !GoldenCardsOff || pool.Distinct().Sum(card => (long)CopiesLeft(state, card)) >= slots;

    // ---- The ignored cards ----

    // Whether the card sits out the next offer: it was shown and not taken lately, or as often as the rules allow (Gone).
    private bool Resting(RunState state, string card) =>
        OfferRules != null && state.Remix.Ignored.TryGetValue(card, out RunIgnoredCard ignored) && (ignored.Rest > 0 || ignored.Times >= OfferRules.IgnoredOut);

    private bool Gone(RunState state, string card) =>
        OfferRules != null && state.Remix.Ignored.TryGetValue(card, out RunIgnoredCard ignored) && ignored.Times >= OfferRules.IgnoredOut;

    // The offer on screen goes away: every card of it but the option taken (`chosen`; -1: a skip or a reroll, none) was ignored.
    private void NoteIgnored(RunState state, int chosen = -1)
    {
        RunOffer offer = state.Offer;
        if (OfferRules == null || offer == null || !IsCardOffer(offer.Kind)) return;
        var taken = chosen >= 0 ? offer.Options[chosen].Cards : new List<string>();
        foreach (string card in offer.Options.SelectMany(o => o.Cards).Distinct().Where(c => !taken.Contains(c)).ToList())
        {
            if (!state.Remix.Ignored.TryGetValue(card, out RunIgnoredCard ignored)) state.Remix.Ignored[card] = ignored = new RunIgnoredCard();
            ignored.Times++;
            ignored.Rest = OfferRules.IgnoredRest;
        }
    }

    // A card offer was drawn and shown: the cards that sat it out have one offer less to wait.
    private void TickIgnored(RunState state, RunOffer offer)
    {
        if (OfferRules == null || !IsCardOffer(offer.Kind) || offer.Options.Count == 0) return;
        foreach (RunIgnoredCard ignored in state.Remix.Ignored.Values) if (ignored.Rest > 0) ignored.Rest--;
    }

    // ---- The pool of an offer ----

    // The cards of `pool` an offer may show the run: never past the copy cap (MayOffer), and without the ignored ones. Each side
    // (the class's cards, the others; classOf null: one side) keeps at least `need` cards where it has them: the ignored cards
    // come back when the rest is not enough, the ones gone for the run last. Never relaxes the cap.
    private List<string> OfferPool(RunState state, IReadOnlyList<string> pool, Func<string, bool> classOf, IReadOnlyCollection<string> with = null,
        int need = RunAdmission.OfferSize)
    {
        // Without the rules, Addable's cards.
        if (OfferRules == null) return Addable(state, pool, with).ToList();
        // The class's neutral cards hold some of two classes, neither of them the hero's (Potion of Illusion for a Shaman): those are
        // other classes' cards, which only OfferOthers brings.
        var allowed = pool.Where(card => MayOffer(state, card, with) && !Foreign(card, state.Class)).ToList();
        // remix 8.67: nothing that asks for what neither the deck nor the class has (Unanswered), while the class's cards and the neutral ones have others.
        if (OfferRules.Asks.Count > 0)
        {
            var dead = new HashSet<string>(allowed.Where(card => (with == null || !with.Contains(card)) && Unanswered(state, card)), StringComparer.Ordinal);
            foreach (var side in allowed.GroupBy(card => classOf != null && classOf(card)))
                if (side.Where(card => !dead.Contains(card)).Distinct().Count() < need) dead.ExceptWith(side);
            allowed = allowed.Where(card => !dead.Contains(card)).ToList();
        }
        if (state.Remix.Ignored.Count == 0) return allowed;
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var side in allowed.GroupBy(card => classOf != null && classOf(card)))
        {
            var cards = side.Distinct().ToList();
            var from = cards.Where(card => !Resting(state, card)).ToList();
            if (from.Count < need) from = cards.Where(card => !Gone(state, card)).ToList();
            kept.UnionWith(from.Count < need ? cards : from);
        }
        return allowed.Where(kept.Contains).ToList();
    }

    // The cards of the class's buckets (and the open neutral ones) a loot offer may show; empty without the rules.
    private HashSet<string> Visible(RunState state, List<string> open, Func<string, bool> classOf) =>
        OfferRules == null ? new HashSet<string>() : new HashSet<string>(OfferPool(state,
            With(Definition.Buckets.Where(b => b.Class == state.Class && Admission.Buckets.Contains(b.Id)).SelectMany(b => Admission.Pool(b)).Distinct().ToList(), open), classOf), StringComparer.Ordinal);

    private readonly Dictionary<string, bool> foreign = new Dictionary<string, bool>(StringComparer.Ordinal);

    // FromAnotherClass, remembered: the offers ask it of whole pools.
    private bool Foreign(string card, string cls)
    {
        string key = cls + "|" + card;
        if (!foreign.TryGetValue(key, out bool other)) foreign[key] = other = FromAnotherClass(card, cls);
        return other;
    }

    // ---- The archetype's cards ----

    private readonly Dictionary<string, IReadOnlyList<string>> neutralPools = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);

    // Every neutral card of the definition (each one is loaded in the buckets of a few classes only) that the engine plays and
    // that works for the class. A card of two classes answers "NEUTRAL" too: out, unless one of them is the hero's.
    private IReadOnlyList<string> AllNeutrals(string cls)
    {
        if (neutralPools.TryGetValue(cls, out var known)) return known;
        var classes = Admission.AffixCards as IRunCardClasses;
        return neutralPools[cls] = classes == null ? new string[0]
            : (IReadOnlyList<string>)Admission.Classes.OrderBy(c => c, StringComparer.Ordinal).SelectMany(c => Admission.PickPool(c)).Distinct(StringComparer.Ordinal)
                .Where(card => classes.ClassOf(card) == "NEUTRAL" && !Foreign(card, cls) && Admission.CanPlay(card) && WorksForClass(card, cls)).ToList();
    }

    // The neutral cards of the deck's active archetypes the class's own pools may lack; none without an active archetype.
    private List<string> OpenNeutrals(RunState state, RunDeckProfile profile) =>
        OfferRules?.OpenNeutrals == true && profile != null && profile.Active.Count > 0
            ? AllNeutrals(state.Class).Where(profile.InActiveArchetype).ToList() : new List<string>();

    private static IReadOnlyList<string> With(IReadOnlyList<string> pool, List<string> open) =>
        open.Count == 0 ? pool : pool.Concat(open).Distinct(StringComparer.Ordinal).ToList();

    private readonly Dictionary<string, int[]> archetypeCards = new Dictionary<string, int[]>(StringComparer.Ordinal);

    // How many cards of an archetype tag the class has to be offered, whatever the deck holds: its own, and with the neutral ones.
    public void ArchetypeCards(string cls, string tag, out int own, out int all)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        var classes = Admission.AffixCards as IRunCardClasses;
        if (archetypes == null || classes == null || tag == null) { own = all = 0; return; }
        string key = cls + "|" + tag;
        if (archetypeCards.TryGetValue(key, out int[] known)) { own = known[0]; all = known[1]; return; }
        bool Of(string card) => archetypes.TagsOf(card).Contains(tag);
        var mine = Admission.PickPool(cls).Where(card => Of(card) && Admission.CanPlay(card)).ToList();
        own = mine.Count(card => classes.ClassOf(card) == cls);
        all = own + (OfferRules?.OpenNeutrals == true ? AllNeutrals(cls).Count(Of) : mine.Count(card => classes.ClassOf(card) == "NEUTRAL"));
        archetypeCards[key] = new[] { own, all };
    }

    // The same for what the run's deck follows: a Quest's cards are the ones it asks for, not the class's Quests (RunArchetypes.IsOf).
    private void CourseCards(RunState state, string tag, out int own, out int all)
    {
        if (!Definition.Remix.Archetypes.IsCourse(tag)) { ArchetypeCards(state.Class, tag, out own, out all); return; }
        var classes = (IRunCardClasses)Admission.AffixCards;
        own = Admission.PickPool(state.Class).Count(card => classes.ClassOf(card) == state.Class && Admission.CanPlay(card) && Of(state, card, tag));
        all = own + AllNeutrals(state.Class).Count(card => Of(state, card, tag));
    }

    // The mix of an offer's class and free slots: the definition's, with one class slot less (never the last one) while the
    // class has few cards of its own of the archetype the deck builds most.
    private RunClassMix MixFor(RunState state, RunDeckProfile profile, RunClassMix mix)
    {
        if (OfferRules == null || mix == null || mix.Class < 2 || profile?.Dominant == null) return mix;
        CourseCards(state, profile.Dominant, out int own, out _);
        return own < OfferRules.OwnClassMin ? new RunClassMix(mix.Class - 1, mix.Neutral + 1) : mix;
    }

    // The deck's cards of other classes that came from a card offer, for the cap: what the run noted (RunRemixState.OtherClass),
    // as far as the deck still holds it. Cards bought on a visit or added by a fight are not noted.
    public int OtherClassHeld(RunState state) =>
        state.Remix.OtherClass.GroupBy(card => card).Sum(g => Math.Min(g.Count(), state.Deck.Count(card => card == g.Key)));

    private void NoteOtherClass(RunState state, RunRewardKind kind, string card)
    {
        if (OfferRules != null && IsCardOffer(kind) && FromAnotherClass(card, state.Class)) state.Remix.OtherClass.Add(card);
    }
}
