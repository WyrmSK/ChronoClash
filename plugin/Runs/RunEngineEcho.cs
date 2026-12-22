using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.53: the archetype echo and the first draft offer (RunOfferRules "echo" and "opening"). A real archetype is a tag that
// weighs (RunArchetypes.WeightOf over 0), the one a card's plate names (PlateTag); nothing here puts a word on the screen.
//
// The first draft offer: three cards of three different real archetypes of the class's pool; a reroll shows three others.
//
// The echo (the user: the first Dragon taken should already call for more): from the first card of a real archetype taken from an
// offer, while the deck is short of that archetype's strength, each card offer has EchoChance percent to show one option of it.
// Passing over that option halves the chance, and the last time (EchoPasses) turns it off for a few offers (RestOffers); taking a card of the archetype turns it
// back on whole. It follows the archetype the deck has most of, the one taken last in a tie, and stops once the archetype is active, when the offers' own leaning does it.
public sealed partial class RunEngine
{
    // The archetype the card's plate names: what leans the offer to it, else its own heaviest; null without a real one.
    public string PlateTag(string card, RunDeckProfile profile, IReadOnlyList<string> deck, string cls = null)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        return archetypes == null ? null : LeaningPlates(card, profile, deck, cls).FirstOrDefault(t => archetypes.WeightOf(t) > 0) ?? OwnArchetypes(card, deck, cls).FirstOrDefault();
    }

    // The tags that lean the offer to the card and its plate may name (remix 8.67): as OwnArchetypes, only what the class plays, or what the
    // deck has ForeignPlate cards of (a Warlock's "Hero Power (1)").
    public IEnumerable<string> LeaningPlates(string card, RunDeckProfile profile, IReadOnlyList<string> deck, string cls) =>
        (profile?.LeaningTags(card) ?? new List<string>()).Where(t => cls == null || Follows(cls, t) || Definition.Remix.Archetypes.DeckCount(deck, t) >= ForeignPlate);

    // The card's own archetypes as a hero of the class reads them (RunArchetypes.OwnArchetypes): a tie goes to what the class plays most.
    // remix 8.66 (the user: Restless Mummy said "Undead" to a Warrior, who plays no Undead; "Rush" I would believe): only the archetypes
    // the class plays (Follows), besides one the deck has ForeignPlate cards of all the same.
    private const int ForeignPlate = 3;
    public IReadOnlyList<string> OwnArchetypes(string card, IReadOnlyList<string> deck, string cls)
    {
        int Played(string tag) { ArchetypeCards(cls, tag, out int count, out _); return count; }
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        var own = archetypes.OwnArchetypes(card, deck, cls == null ? null : (Func<string, int>)Played);
        if (cls == null) return own;
        var plays = own.Where(tag => Follows(cls, tag)).ToList();
        return plays.Count > 0 ? plays : own.Where(tag => archetypes.DeckCount(deck, tag) >= ForeignPlate).ToList();
    }

    // ---- The first draft offer ----

    // The offer is the draft's first pick (its rerolls too).
    private bool OpeningOffer(RunState state, RunRewardKind kind) => OfferRules != null && OfferRules.OpeningCards > 0 && kind == RunRewardKind.Draft
        && Definition.DraftPicks > 1 && state.PendingRewards.Count(k => k == RunRewardKind.Draft) == Definition.DraftPicks - 1;

    // The real archetypes of the class's pool: the tags that OpeningCards or more of its own cards have.
    public List<string> RealArchetypes(string cls)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        var classes = Admission.AffixCards as IRunCardClasses;
        if (archetypes == null || classes == null) return new List<string>();
        return Admission.PickPool(cls).Where(card => classes.ClassOf(card) == cls && Admission.CanPlay(card)).SelectMany(card => archetypes.TagsOf(card).Distinct())
            .Where(tag => archetypes.WeightOf(tag) > 0).GroupBy(tag => tag).Where(g => g.Count() >= Math.Max(1, OfferRules?.OpeningCards ?? 1) && Follows(cls, g.Key))
            .Select(g => g.Key).OrderBy(tag => tag, StringComparer.Ordinal).ToList();
    }

    // Up to three cards of the first draft offer, each of another real archetype (PlateTag), the class and neutral cards as the
    // mix says; an archetype shown before (RunRemixState.Opening) only once the others are used up. A slot no archetype is left
    // for stays out: the caller fills it as any draft offer.
    private List<string> OpeningCards(RunState state, List<string> picks, Random random, Func<string, bool> classOf, RunClassMix mix)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        var real = new HashSet<string>(RealArchetypes(state.Class), StringComparer.Ordinal);
        var byTag = picks.Select(card => new KeyValuePair<string, string>(PlateTag(card, null, state.Deck, state.Class), card)).Where(p => p.Key != null && real.Contains(p.Key)).ToList();
        var used = new List<string>();
        var taken = new List<string>();
        // The neutral slots first: fewer archetypes have neutral cards.
        for (int slot = RunAdmission.OfferSize - 1; slot >= 0; slot--)
        {
            bool wantClass = mix != null && slot < mix.Class;
            var mine = byTag.Where(p => !used.Contains(p.Key) && (mix == null || classOf(p.Value) == wantClass)).ToList();
            // With no new archetype on this side, one of a class card: the reroll still shows another archetype.
            var fresh = mine.Where(p => !state.Remix.Opening.Contains(p.Key)).ToList();
            if (fresh.Count == 0) fresh = byTag.Where(p => !used.Contains(p.Key) && !state.Remix.Opening.Contains(p.Key) && classOf?.Invoke(p.Value) != false).ToList();
            if (fresh.Count > 0) mine = fresh;
            if (mine.Count == 0) continue;
            var tags = mine.Select(p => p.Key).Distinct().OrderBy(t => t, StringComparer.Ordinal).ToList();
            string tag = One(tags, random, archetypes.WeightOf);
            used.Add(tag);
            taken.Add(One(mine.Where(p => p.Key == tag).Select(p => p.Value).ToList(), random, null));
        }
        state.Remix.Opening.AddRange(used.Where(t => !state.Remix.Opening.Contains(t)));
        return taken;
    }

    // ---- The echo ----

    // The echo's percent in the run's next card offer; 0: none.
    public int EchoChance(RunState state, RunDeckProfile profile)
    {
        string tag = state.Remix.EchoTag;
        if (OfferRules == null || tag == null || state.Remix.EchoPasses >= OfferRules.EchoPasses || profile?.Active.Contains(tag) == true || CooledTags(state).Contains(tag)
            || !Follows(state.Class, tag)) return 0;
        return OfferRules.EchoChance >> state.Remix.EchoPasses;
    }

    // The archetype this offer echoes, or null: one roll an offer.
    private string RollEcho(RunState state, RunDeckProfile profile, Random random)
    {
        state.Remix.EchoShown = false;
        int chance = EchoChance(state, profile);
        return chance > 0 && StableSeed.Index(random.Next(), 100) < chance ? state.Remix.EchoTag : null;
    }

    // Whether the card is of the archetype, a Quest's being what it asks for (RunArchetypes.IsOf).
    private bool Of(RunState state, string card, string tag) => Definition.Remix.Archetypes.IsOf(card, tag, state.Deck, Admission.AffixCards);
    private bool Of(RunDeckProfile profile, string card, string tag) => profile?.IsOf(card, tag) ?? Definition.Remix.Archetypes.IsOf(card, tag, null, Admission.AffixCards);

    // Makes one card of `shown` be of the echo's archetype, and keeps it: one it has already, else one of the pool's in the place of
    // a card no key card holds (Place: off the deck's archetype first; the offer's class and neutral cards stay as its mix says).
    private void SteerEcho(List<string> shown, HashSet<int> kept, string echo, IReadOnlyList<string> pool, Random random, Func<string, int> weight,
        Func<string, int> sideOf, RunDeckProfile profile, int classMin)
    {
        if (echo == null) return;
        bool Echoes(string card) => Of(profile, card, echo);
        int slot = shown.FindIndex(Echoes);
        if (slot < 0)
            slot = Place(shown, kept, -1, pool.Where(card => !shown.Contains(card) && Echoes(card)
                && (sideOf == null || sideOf(card) < OtherSide)).Distinct().ToList(), random, weight, sideOf, profile, classMin, free: true);
        if (slot >= 0) kept.Add(slot);
    }

    // The offer as it is shown: whether it has the echo's option.
    private void NoteEchoShown(RunState state, RunOffer offer, string echo)
    {
        if (echo != null) state.Remix.EchoShown = offer.Options.Any(o => o.Cards.Any(card => Of(state, card, echo)));
    }

    // A card offer was answered (before its cards join the deck): a card of a real archetype taken starts the echo over on it; else
    // the echo's option, when the offer had one, was passed over (chosen -1: a skip). A reroll answers nothing.
    private void NoteEcho(RunState state, int chosen = -1)
    {
        if (OfferRules == null || state.Offer == null || !IsCardOffer(state.Offer.Kind)) return;
        state.Remix.Bag = state.Remix.Bag.Skip(RunAdmission.OfferSize).ToList();
        NoteKeys(state, chosen);
        NoteCourse(state, chosen >= 0 ? state.Offer.Options[chosen].Cards : new List<string>());
        RunRemixState remix = state.Remix;
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        bool shown = remix.EchoShown;
        remix.EchoShown = false;
        if (chosen >= 0) remix.Opening.Clear();
        var taken = chosen >= 0 ? state.Offer.Options[chosen].Cards : new List<string>();
        if (remix.EchoTag != null && taken.Any(card => Of(state, card, remix.EchoTag))) { remix.EchoPasses = 0; return; }
        // A tool does not move the course; with none yet there is nothing to move, and the card's plate is the choice (remix 8.66, the
        // user: the first pick was The Great Dracorex, a Dragon that clears the board, and no Dragon came after it).
        if (remix.EchoTag != null && taken.Count > 0 && taken.All(IsTool)) return;
        RunDeckProfile profile = taken.Count == 0 ? null : ArchetypeProfile(state);
        string Echoed(string card)
        {
            string plate = PlateTag(card, profile, state.Deck, state.Class);
            return plate == null || Follows(state.Class, plate) ? plate : OwnArchetypes(card, state.Deck, state.Class).FirstOrDefault(t => Follows(state.Class, t));
        }
        string tag = taken.Select(Echoed).LastOrDefault(t => t != null);
        // remix 8.63 (the user: two Big cards and no more): one card of something else is no change of plan. The echo moves once the
        // deck has as many cards of the new archetype as of the one it follows.
        if (tag != null && (remix.EchoTag == null || archetypes.CourseCount(state.Deck, tag, Admission.AffixCards) + 1 >= archetypes.CourseCount(state.Deck, remix.EchoTag, Admission.AffixCards)))
        {
            remix.EchoTag = tag;
            remix.EchoPasses = 0;
        }
        else if (shown) remix.EchoPasses++;
        else if (remix.EchoTag != null) remix.EchoPasses = Rested(remix.EchoPasses, OfferRules.EchoPasses);
    }

    // remix 8.64 (the user: "I play Elementals and look for a board clear; its tag must not send me off that way because I needed a
    // tool"): whether the card is taken for what it does: a board clear, a spell or weapon that removes or draws, or (remix 8.65) a minion that silences or destroys
    // one ("tech"). Three of one
    // archetype are still that archetype, by the deck's own strength.
    public bool IsTool(string card)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        if (archetypes == null || OfferRules == null || OfferRules.Tools.Count == 0) return false;
        string type = Admission.AffixCards.TypeOf(card);
        return archetypes.IsBoardClear(Admission.AffixCards, card) || (type == "SPELL" || type == "WEAPON") && archetypes.TagsOf(card).Any(OfferRules.Tools.Contains)
            || OfferRules.Tech?.Matches(archetypes, Admission.AffixCards, card, null, null) == true;
    }

    // ---- The held key cards the player no longer feeds (remix 8.59) ----

    // A held key card (Galakrond) puts an option of it in every offer. A deck that has enough of it passes them over: KeyPasses
    // offers in a row, none taken, and the key card steers no more; taking a card of it, wherever the offers still show one, counts
    // from zero again. An offer whose taken card feeds another key card counts for neither.
    // remix 8.63 (the user: one Evolve card passed over and the train was gone): it rests, it does not go. After RestOffers card
    // offers it steers once more, and one more pass sends it back to rest. The echo does the same.
    private const int RestOffers = 3;

    // The passes after one more offer at rest: unchanged while it still steers, one short of the limit once it has rested.
    private static int Rested(int passes, int limit) => passes < limit || limit <= 0 ? passes : passes + 1 < limit + RestOffers ? passes + 1 : limit - 1;

    private void NoteKeys(RunState state, int chosen)
    {
        RunDeckProfile profile = ArchetypeProfile(state);
        if (profile == null) return;
        var taken = chosen >= 0 ? state.Offer.Options[chosen].Cards : new List<string>();
        var held = profile.Held.Where(h => !h.Key.Broad).ToList();
        bool fed = held.Any(h => taken.Any(card => profile.Supports(h, card))) || taken.Count > 0 && taken.All(IsTool);
        foreach (RunHeldKey key in held)
        {
            if (taken.Any(card => profile.Supports(key, card))) state.Remix.KeyPasses.Remove(key.Key.Id);
            else if (Cooled(state, key.Key)) state.Remix.KeyPasses[key.Key.Id] = Rested(state.Remix.KeyPasses[key.Key.Id], OfferRules.KeyPasses);
            else if (!fed && state.Offer.Options.Any(o => o.Cards.Any(card => profile.Supports(key, card))))
                state.Remix.KeyPasses[key.Key.Id] = (state.Remix.KeyPasses.TryGetValue(key.Key.Id, out int passes) ? passes : 0) + 1;
        }
    }

    private bool Cooled(RunState state, RunKeyCard key) => OfferRules != null && OfferRules.KeyPasses > 0
        && state.Remix.KeyPasses.TryGetValue(key.Id, out int passes) && passes >= OfferRules.KeyPasses;

    // The archetypes that go with the cooled key cards: the tags their support is (Invoke for Galakrond), only where the hero has
    // few cards of it. A tribe has many, and not taking two Dragons is no reason to lean the offers away from them.
    private HashSet<string> CooledTags(RunState state)
    {
        var tags = new HashSet<string>(StringComparer.Ordinal);
        if (OfferRules == null || state.Remix.KeyPasses.Count == 0 || Definition.Remix.Archetypes == null) return tags;
        foreach (RunKeyCard key in Definition.Remix.Archetypes.Keys.Where(k => Cooled(state, k)))
            foreach (string tag in key.Support.Rules.Where(r => r.Type == null).SelectMany(r => r.Tags))
            {
                ArchetypeCards(state.Class, tag, out _, out int all);
                if (all < FewCards) tags.Add(tag);
            }
        return tags;
    }

    private const int FewCards = 20;

    // What the deck builds, as the card offers lean to it: without the cooled key cards and their archetypes. The shop, the places
    // and the plates read the whole one (ArchetypeProfile).
    public RunDeckProfile OfferProfile(RunState state)
    {
        RunDeckProfile profile = ArchetypeProfile(state);
        if (profile == null || OfferRules == null || state.Remix.KeyPasses.Count == 0) return profile;
        profile.Cool(key => Cooled(state, key), CooledTags(state));
        return profile.IsEmpty ? null : profile;
    }
}
