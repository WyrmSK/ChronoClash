using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.31: the card offers follow the archetype the run deck builds ("archetypes", RunArchetypes.cs). Each card of a card
// offer (the draft, a loot bundle, a loot pick, a card pick, the shop's cards) weighs RunDeckProfile.Weight; a bundle's bucket weighs what its cards weigh on average (with a chosen bucket's chosenWeight). Then the offer is
// steered (Steer): it shows a card supporting each key card the deck holds, while the pool has one, and keeps one option that is
// not of the deck's strongest archetype, so the player can change course. A deck that builds nothing draws exactly as before:
// the same draws from the same Random, nothing steered.
public sealed partial class RunEngine
{
    // What the deck builds, or null when the definition has no "archetypes" or the deck builds nothing yet.
    public RunDeckProfile ArchetypeProfile(RunState state)
    {
        RunArchetypes archetypes = Definition.Remix.Archetypes;
        if (archetypes == null || state == null) return null;
        RunDeckProfile profile = archetypes.Profile(state.Deck, Admission.AffixCards);
        profile.Played = tag => { ArchetypeCards(state.Class, tag, out int own, out _); return own; };
        if (OfferRules != null && OfferRules.FollowMin > 0) profile.Leave(tag => Follows(state.Class, tag));
        return profile.IsEmpty ? null : profile;
    }

    // remix 8.63 (the user: "if a Demon comes up for a Shaman, let it, but do not start pushing Demons: Shaman does not play them"):
    // whether the class plays the archetype, by its own cards of it ("follow", RunOfferRules). Only then do the offers, the echo,
    // the shop and the places lean to it.
    public bool Follows(string cls, string tag)
    {
        if (OfferRules == null || OfferRules.FollowMin <= 0 || tag == null) return true;
        if (OfferRules.FollowOnly.TryGetValue(tag, out var only)) return only.Contains(cls);
        if (OfferRules.FollowAlso.TryGetValue(tag, out var classes) && (classes.Count == 0 || classes.Contains(cls))) return true;
        ArchetypeCards(cls, tag, out int own, out _);
        return own >= OfferRules.FollowMin;
    }

    // A card's weight in a card offer's draw: the deck's leaning; null when it leans nowhere (the plain draw).
    private static Func<string, int> Leaning(RunDeckProfile profile) => profile == null ? null : (Func<string, int>)profile.Weight;

    // remix 8.56 (the user: where the player pays and chooses, push the archetype as hard as possible): `count` different cards of a
    // visit's `pool` (a shop's counter, a rarity of the library). All but one in PushedSurprise are of the archetype the deck builds
    // most while the pool has them, then of its other active archetypes, then what fits the deck some other way, drawn by `push`;
    // the others, by `surprise`, are cards that fit nothing it builds. Either half makes up what the other lacks.
    public const int PushedSurprise = 3;

    private static List<string> Pushed(RunDeckProfile profile, List<string> pool, int count, Func<List<string>, int, List<string>> push,
        Func<List<string>, int, List<string>> surprise)
    {
        var drawn = new List<string>();
        void Draw(int upTo, Func<string, bool> from, Func<List<string>, int, List<string>> draw)
        {
            if (drawn.Count >= upTo) return;
            var left = pool.Where(card => from(card) && !drawn.Contains(card)).Distinct(StringComparer.Ordinal).ToList();
            if (left.Count > 0) drawn.AddRange(draw(left, upTo - drawn.Count));
        }
        bool Any(string card) => profile.InActiveArchetype(card) || profile.Fits(card);
        int pushed = count - count / PushedSurprise;
        Draw(pushed, profile.InDominantArchetype, push);
        Draw(pushed, profile.InActiveArchetype, push);
        Draw(pushed, profile.Fits, push);
        Draw(count, card => !Any(card), surprise);
        Draw(count, card => true, push);
        return drawn;
    }

    // Whether the deck builds an archetype a visit can push (Pushed); without one a visit draws plainly.
    private static bool Pushes(RunDeckProfile profile) => profile != null && profile.Dominant != null;

    // A bucket's weight in a bundle offer: chosenWeight once chosen (RunState.ChosenBuckets), DefaultWeight before; times what its
    // cards weigh on average for the deck (RunArchetypes.Base: no leaning).
    private int BucketWeight(RunBucket bucket, RunState state, RunDeckProfile profile)
    {
        int weight = state.ChosenBuckets.Contains(bucket.Id) ? bucket.ChosenWeight : RunDefinition.DefaultWeight;
        IReadOnlyList<string> pool = profile == null ? null : Admission.Pool(bucket);
        if (pool == null || pool.Count == 0) return weight;
        double lean = pool.Average(card => Math.Max(0, profile.Bonus(card)));
        return Math.Max(1, (int)Math.Round(weight * (RunArchetypes.Base + lean) / RunArchetypes.Base));
    }

    // Up to count different buckets, each drawn by its weight among the ones left; equal weights: the plain Take (the draws as before).
    private List<RunBucket> TakeBuckets(List<RunBucket> buckets, RunState state, Random random, RunDeckProfile profile, int count = RunAdmission.OfferSize)
    {
        var weights = buckets.Select(b => BucketWeight(b, state, profile)).ToList();
        if (weights.Distinct().Count() <= 1) return Take(buckets, count, random);
        var left = buckets.ToList();
        var picked = new List<RunBucket>();
        while (picked.Count < count && left.Count > 0)
        {
            int index = Weighted(weights, random);
            picked.Add(left[index]);
            left.RemoveAt(index);
            weights.RemoveAt(index);
        }
        return picked;
    }

    // Steers an offer of one card per option (the draft, a loot pick, a card pick): for each key card the deck holds, an option
    // supporting it when none does and `pool` has one; then, when every option is of the deck's strongest archetype, one that is
    // not. A replaced card gives way to one of its side (class or neutral, sideOf; null: any) when there is one, drawn by
    // `weight`. At most all but one option are kept for the key cards, so one is always free to vary. remix 8.39: a card of
    // another class ("otherClasses", RunEngineOtherClasses.cs) is a side of its own and gives way only to one of its class (others).
    // remix 8.46: then the offer's shape (SteerShape), with or without an archetype: a board clear once the deck needs one, and now
    // and then a spell among only minions for a deck of minions (or the reverse).
    // remix 8.53: with "exact" the type mix is firm (SteerExact), the change off the archetype keeps it, and classMin is how many
    // class cards the offer's mix has.
    private void SteerPicks(RunState state, RunOffer offer, RunDeckProfile profile, IReadOnlyList<string> pool, Random random, Func<string, int> weight,
        Func<string, int> sideOf, OtherClassDraw others = null, int classMin = 0)
    {
        if (offer.Options.Count == 0) return;
        RunArchetypes rules = Definition.Remix.Archetypes;
        bool clear = rules != null && rules.WantsBoardClear(state.Deck, Admission.AffixCards, state.BossesDefeated);
        string lacking = rules?.LackingType(state.Deck, Admission.AffixCards);
        // remix 8.53: the archetype echo (RunEngineEcho.cs) and, with no board clear nor card type to bring, what the deck lacks most.
        string echo = RollEcho(state, profile, random);
        string need = clear || lacking != null ? null : rules?.Needs?.MostUrgent(rules, Admission.AffixCards, state.Deck, state.BossesDefeated);
        var shown = offer.Options.Select(o => o.Cards[0]).ToList();
        if (profile == null && !clear && lacking == null && echo == null && need == null)
        {
            SteerLast(state, offer.Kind, shown, clear, profile, echo, pool, random, weight, sideOf);
            for (int i = 0; i < shown.Count; i++) offer.Options[i].Cards[0] = shown[i];
            return;
        }
        if (others != null) pool = pool.Concat(others.SameClasses(shown)).ToList();
        // remix 8.65: an offer to a deck that follows an archetype comes from the bag (RunEngineBag.cs).
        if (DealBag(state, shown, profile, pool, random, weight, sideOf, clear, lacking, echo))
        {
            SteerLast(state, offer.Kind, shown, clear, profile, echo, pool, random, weight, sideOf);
            for (int i = 0; i < shown.Count; i++) offer.Options[i].Cards[0] = shown[i];
            NoteEchoShown(state, offer, echo);
            return;
        }
        var kept = new HashSet<int>();
        if (profile != null) SteerNeeded(shown, kept, profile, pool, random, weight, sideOf);
        if (need != null) SteerNeed(shown, need, pool, random, weight, sideOf);
        var needed = new HashSet<int>(kept);
        int ours = SteerClass(shown, kept, profile, profile?.Dominant ?? echo, pool, random, weight, sideOf);
        if (profile != null) SteerKeys(shown, kept, profile, pool, random, weight, sideOf, others);
        SteerEcho(shown, kept, echo, pool, random, weight, sideOf, profile, classMin);
        int typed = SteerShape(shown, kept, clear, lacking, pool, random, weight, sideOf, profile, classMin, echo);
        if (profile != null && shown.Count >= 2 && shown.All(profile.OnArchetype))
        {
            var off = pool.Where(card => !shown.Contains(card) && !profile.OnArchetype(card)).Distinct().ToList();
            // When no free slot's side has another card to show (the neutral ones are all of the archetype), the way out is the second
            // class card, whatever key card wanted it; with a single class card, that one.
            bool Out(int i) => off.Any(card => sideOf(card) == sideOf(shown[i]) && (typed < 0 || Admission.AffixCards.TypeOf(card) != lacking));
            if (ours >= 0 && !Enumerable.Range(0, shown.Count).Any(i => !kept.Contains(i) && Out(i)))
                kept.Remove(kept.Where(i => i != ours && !needed.Contains(i) && sideOf(shown[i]) == ClassSide && Out(i)).DefaultIfEmpty(ours).First());
            if (typed < 0) Replace(shown, kept, off, sideOf, random, weight, otherLast: true);
            // The one card of the lacking type changes for another of its type, when no other slot can change.
            else if (Replace(shown, kept, off.Where(card => Admission.AffixCards.TypeOf(card) != lacking).ToList(), sideOf, random, weight, otherLast: true) < 0)
                Replace(shown, new HashSet<int>(Enumerable.Range(0, shown.Count).Where(i => i != typed)),
                    off.Where(card => Admission.AffixCards.TypeOf(card) == lacking).ToList(), sideOf, random, weight);
        }
        SteerLast(state, offer.Kind, shown, clear, profile, echo, pool, random, weight, sideOf);
        for (int i = 0; i < shown.Count; i++) offer.Options[i].Cards[0] = shown[i];
        NoteEchoShown(state, offer, echo);
    }

    // What has the last word on an offer, once every other draw is made: the class's base, the Quest the deck calls for, then a cheap card for a draft short of them (a Quest is one).
    private void SteerLast(RunState state, RunRewardKind kind, List<string> shown, bool clear, RunDeckProfile profile, string echo, IReadOnlyList<string> pool,
        Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        SteerBase(state, shown, clear, profile, echo, pool, random, weight, sideOf);
        SteerQuest(state, shown, clear, profile, echo, pool, random, weight, sideOf);
        SteerCurve(state, kind, shown, clear, profile, echo, pool, random, weight, sideOf);
    }

    // remix 9.01 (the user: a Warlock's deck of cards that hurt him should be offered The Demon Seed): the Quest the deck calls for
    // (RunArchetypes.Called) takes a class slot, an option among three. Once: passed over or rerolled (NoteQuest), it comes by luck
    // as any card. It takes the place of the class card off the deck's archetype, or of one of it when both are, so the class's own
    // card of the archetype stays; of its own type when it can; never of the board clear the deck still needs nor of a key card its
    // cards cannot do without. When what is left is all of the archetype, the card beside it changes for one of its side that is
    // not: the offer keeps its way out. A deck that calls for none draws nothing: its offers are the ones they were.
    private void SteerQuest(RunState state, List<string> shown, bool clear, RunDeckProfile profile, string echo, IReadOnlyList<string> pool,
        Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        if (rules == null) return;
        IRunAffixCards cards = Admission.AffixCards;
        bool Is(RunKeyCard key, string card) => key.Key.Matches(rules, cards, card, null, null);
        foreach (RunKeyCard key in CalledQuests(state))
        {
            if (shown.Any(card => Is(key, card))) return;
            string quest = pool.FirstOrDefault(card => Is(key, card) && (sideOf == null || sideOf(card) == ClassSide));
            if (quest == null) continue;
            bool On(string card) => profile != null && profile.OnArchetype(card) || echo != null && Of(state, card, echo);
            bool Ours(string card) => sideOf == null || sideOf(card) == ClassSide;
            bool Free(int i) => !(clear && rules.IsBoardClear(cards, shown[i])) && profile?.Needed.Any(needed => profile.Is(needed, shown[i])) != true;
            bool many = shown.Count(card => Ours(card) && On(card)) >= 2;
            var slots = Enumerable.Range(0, shown.Count).Where(i => Ours(shown[i]) && Free(i)).Select(i => new { i, at = random.Next() }).ToList()
                .OrderBy(p => On(shown[p.i]) == many ? 0 : 1).ThenBy(p => cards.TypeOf(shown[p.i]) == cards.TypeOf(quest) ? 0 : 1).ThenBy(p => p.at).ToList();
            if (slots.Count == 0) return;
            int slot = slots[0].i;
            shown[slot] = quest;
            if (Enumerable.Range(0, shown.Count).Any(i => i != slot && !On(shown[i]))) return;
            foreach (int i in Enumerable.Range(0, shown.Count).Where(i => i != slot && !Ours(shown[i]) && Free(i)
                && profile?.Held.Any(h => !h.Key.WeighOnly && profile.Supports(h, shown[i]) && shown.Count(card => profile.Supports(h, card)) == 1) != true))
            {
                var off = pool.Where(card => !shown.Contains(card) && !On(card) && sideOf(card) == sideOf(shown[i])).Distinct().ToList();
                var typed = off.Where(card => cards.TypeOf(card) == cards.TypeOf(shown[i])).ToList();
                if (off.Count == 0) continue;
                shown[i] = One(typed.Count > 0 ? typed : off, random, weight);
                return;
            }
            return;
        }
    }

    // The Quests the deck calls for and the run has not passed over, kept with the key cards' passes as "call-<key>".
    private const string CallKey = "call-";
    private List<RunKeyCard> CalledQuests(RunState state) => Definition.Remix.Archetypes == null ? new List<RunKeyCard>()
        : Definition.Remix.Archetypes.Called(state.Deck, Admission.AffixCards).Where(key => !state.Remix.KeyPasses.ContainsKey(CallKey + key.Id)).ToList();

    // A card offer is answered or rerolled, before its card joins the deck: a called Quest it showed was this run's once.
    private void NoteQuest(RunState state, int chosen = -1)
    {
        if (state.Offer == null || !IsCardOffer(state.Offer.Kind)) return;
        RunArchetypes rules = Definition.Remix.Archetypes;
        foreach (RunKeyCard key in CalledQuests(state))
            if (Enumerable.Range(0, state.Offer.Options.Count).Any(i => i != chosen && state.Offer.Options[i].Cards.Any(card => key.Key.Matches(rules, Admission.AffixCards, card, null, null))))
                state.Remix.KeyPasses[CallKey + key.Id] = 1;
    }

    // remix 8.89 (RunClassBase): the last word on an offer, rolled once every other draw is made, so the rest of the offer is the one
    // it would have been; nothing is drawn for a class without a base or a deck that has enough of it. With no card of the class's base shown, a class slot
    // takes one of its own type, so the offer's class and type mix stay as they were: first a slot off the deck's archetype, never
    // the board clear the deck still needs. The new card stands to the deck's course and archetypes as the old one did (Stands), so
    // the offer keeps its card of the course, its way out of it, and a refused course stays out.
    private void SteerBase(RunState state, List<string> shown, bool clear, RunDeckProfile profile, string echo, IReadOnlyList<string> pool,
        Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        if (rules == null || !rules.ClassBase.TryGetValue(state.Class, out RunClassBase basis)) return;
        IRunAffixCards cards = Admission.AffixCards;
        int percent = basis.ChanceFor(rules, cards, state.Deck, state.BossesDefeated);
        if (percent <= 0 || random.Next(100) >= percent) return;
        if (shown.Any(card => basis.IsBase(rules, cards, card))) return;
        var mine = pool.Where(card => !shown.Contains(card) && (sideOf == null || sideOf(card) == ClassSide) && basis.IsBase(rules, cards, card)).Distinct().ToList();
        bool Stands(string card, string old) => StandsAs(state, profile, echo, card, old);
        foreach (int i in Enumerable.Range(0, shown.Count).Where(i => (sideOf == null || sideOf(shown[i]) == ClassSide) && !(clear && rules.IsBoardClear(cards, shown[i])))
            .OrderBy(i => profile != null && profile.OnArchetype(shown[i]) ? 1 : 0).ThenByDescending(i => i))
        {
            var from = mine.Where(card => cards.TypeOf(card) == cards.TypeOf(shown[i]) && Stands(card, shown[i])).ToList();
            if (from.Count == 0) continue;
            shown[i] = One(from, random, weight);
            return;
        }
    }

    // Whether `card` stands to the deck's course and archetypes as `old` does, so it can take its place in an offer already dealt.
    private bool StandsAs(RunState state, RunDeckProfile profile, string echo, string card, string old) =>
        new[] { profile?.Dominant ?? state.Remix.EchoTag, echo }.Where(tag => tag != null).Distinct().All(tag => Of(state, card, tag) == Of(state, old, tag))
        && (profile == null || profile.OnArchetype(card) == profile.OnArchetype(old))
        && (OwnArchetypes(card, new string[0], state.Class).Count > 0 || OwnArchetypes(old, new string[0], state.Class).Count == 0);

    // The user (the draft left him short of cheap cards; "not EXTREMELY pushy", and later: it starts as it always did, and only a draft that
    // keeps running dear gets an option of 1, 2 or 3 now and then; the offers after the fights stay as they were): a deck short of cheap cards (RunOfferNeeds "fill")
    // shown none is, now and then, shown one: one card, never more, and only the offers that had none. It has the side, the type and
    // the standing of the card it replaces, so the offer keeps its mix, its card of the archetype and its way out. Never in the place of
    // the board clear the deck needs, of a card a key card is there for, nor of the class's base. A deck with enough draws nothing.
    private void SteerCurve(RunState state, RunRewardKind kind, List<string> shown, bool clear, RunDeckProfile profile, string echo, IReadOnlyList<string> pool,
        Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards cards = Admission.AffixCards;
        int percent = rules?.Needs?.FillChance(cards, state.Deck, kind == RunRewardKind.Draft) ?? 0;
        bool Cheap(string card) => rules.Needs.Fills(cards, card);
        if (percent <= 0 || shown.Any(Cheap) || random.Next(100) >= percent) return;
        rules.ClassBase.TryGetValue(state.Class, out RunClassBase basis);
        bool Free(int i) => (sideOf == null || sideOf(shown[i]) < OtherSide) && !(clear && rules.IsBoardClear(cards, shown[i])) && basis?.IsBase(rules, cards, shown[i]) != true
            && profile?.Needed.Any(key => profile.Is(key, shown[i])) != true && profile?.Held.Any(h => !h.Key.WeighOnly && profile.Supports(h, shown[i])) != true;
        // The dearest one first: it is what the deck has least use for.
        foreach (int i in Enumerable.Range(0, shown.Count).Where(Free).OrderByDescending(i => cards.CostOf(shown[i])))
        {
            var from = pool.Where(card => !shown.Contains(card) && Cheap(card) && (sideOf == null || sideOf(card) == sideOf(shown[i]))
                && cards.TypeOf(card) == cards.TypeOf(shown[i]) && StandsAs(state, profile, echo, card, shown[i]) && !Dead(state, card)).Distinct().ToList();
            if (from.Count == 0) continue;
            shown[i] = One(from, random, weight);
            return;
        }
    }

    // remix 8.53 (RunOfferNeeds): one slot, at random, is drawn again from its side with what answers the deck's need weighing more.
    // A push and no promise: the deck's archetype weighs more still, and what follows (key cards, the echo) may take the slot.
    private void SteerNeed(List<string> shown, string need, IReadOnlyList<string> pool, Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        var slots = Enumerable.Range(0, shown.Count).Where(i => sideOf == null || sideOf(shown[i]) < OtherSide).ToList();
        if (slots.Count == 0) return;
        int slot = slots[StableSeed.Index(random.Next(), slots.Count)];
        var from = pool.Where(card => card == shown[slot] || !shown.Contains(card) && (sideOf == null || sideOf(card) == sideOf(shown[slot]))).Distinct().ToList();
        if (from.Count > 0)
            shown[slot] = One(from, random, card => (weight?.Invoke(card) ?? RunArchetypes.Base) + (rules.Needs.Answers(need, rules, Admission.AffixCards, card) ? rules.Needs.Push : 0));
    }

    // remix 8.64 (the user: an Undead Shaman's ten offers had no Undead of the Shaman's): the free slots looked for the archetype
    // among its neutral cards while a class slot drew from the whole class (9 Undead in 355 cards). One class slot now shows a class
    // card of the archetype (the deck's strongest; before it has one, the echo's), the same for every class and archetype. The
    // other slots stay as they are: the second class card is there to change course, the free one for the neutral cards.
    // Returns the slot it keeps, or -1.
    private int SteerClass(List<string> shown, HashSet<int> kept, RunDeckProfile profile, string tag, IReadOnlyList<string> pool, Random random, Func<string, int> weight, Func<string, int> sideOf)
    {
        if (tag == null || sideOf == null || OfferRules?.ClassFirst != true) return -1;
        bool Wanted(string card) => sideOf(card) == ClassSide && Of(profile, card, tag);
        int slot = shown.FindIndex(Wanted);
        if (slot < 0)
        {
            // Either class slot, by chance (the user: always the first one, and the player would click it without reading).
            var free = Enumerable.Range(0, shown.Count).Where(i => !kept.Contains(i) && sideOf(shown[i]) == ClassSide).ToList();
            slot = free.Count == 0 ? -1 : free[StableSeed.Index(random.Next(), free.Count)];
            var from = pool.Where(card => Wanted(card) && !shown.Contains(card)).Distinct().ToList();
            if (slot < 0 || from.Count == 0) return -1;
            shown[slot] = One(from, random, weight);
        }
        kept.Add(slot);
        return slot;
    }

    // remix 8.62 (the user: five Invoke cards and no Galakrond offered): the key card the deck's cards need, in every offer while the
    // pool has it. Passed over, it rests and then goes as any other card (RunOfferRules.IgnoredRest, IgnoredOut).
    private void SteerNeeded(List<string> shown, HashSet<int> kept, RunDeckProfile profile, IReadOnlyList<string> pool, Random random,
        Func<string, int> weight, Func<string, int> sideOf)
    {
        foreach (RunKeyCard key in profile.Needed)
        {
            if (kept.Count >= shown.Count - 1) break;
            int slot = shown.FindIndex(card => profile.Is(key, card));
            if (slot < 0) slot = Replace(shown, kept, pool.Where(card => profile.Is(key, card)).Distinct().ToList(), sideOf, random, weight);
            if (slot >= 0) kept.Add(slot);
        }
    }

    // The key cards' part of SteerPicks: an option supporting each held key card, at most all but one option.
    private void SteerKeys(List<string> shown, HashSet<int> kept, RunDeckProfile profile, IReadOnlyList<string> pool, Random random,
        Func<string, int> weight, Func<string, int> sideOf, OtherClassDraw others)
    {
        foreach (RunHeldKey held in profile.Held.Where(h => !h.Key.WeighOnly).OrderBy(h => h.Key.Broad ? 1 : 0))
        {
            if (kept.Count >= shown.Count - 1) break;
            // remix 8.39: a card of another class that supports it is the one kept, so the change below goes to a class or neutral slot.
            int has = shown.FindIndex(card => profile.Supports(held, card));
            int other = others == null ? -1 : Enumerable.Range(0, shown.Count)
                .Where(i => sideOf(shown[i]) >= OtherSide && !kept.Contains(i) && profile.Supports(held, shown[i])).DefaultIfEmpty(-1).First();
            if (other >= 0) has = other;
            if (has >= 0) { kept.Add(has); continue; }
            var candidates = pool.Where(card => !shown.Contains(card) && profile.Supports(held, card)).Distinct().ToList();
            int slot = Replace(shown, kept, candidates, sideOf, random, weight);
            if (slot >= 0) kept.Add(slot);
        }
    }

    // remix 8.46, the offer's shape (RunArchetypes "boardClear" and "typeMix"): when the deck needs a board clear and no option is
    // one, a free option (not kept for a key card) becomes one of the pool's, drawn by the deck's leaning, and is kept; when the
    // deck lacks a card type (LackingType) and every option is of the other, in MixChance percent of the offers a free option
    // becomes one of the lacking type (by the deck's leaning: a spell that fits the archetype first). The Random is drawn only
    // when a rule applies, so an offer no rule touches draws as before. With the mix exact (remix 8.53), the slot of the offer's one
    // card of the lacking type; -1 otherwise.
    private int SteerShape(List<string> shown, HashSet<int> kept, bool clear, string lacking, IReadOnlyList<string> pool, Random random,
        Func<string, int> weight, Func<string, int> sideOf, RunDeckProfile profile, int classMin, string echo = null)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards cards = Admission.AffixCards;
        int cleared = -1;
        if (clear)
        {
            // A board clear the offer already shows stays (kept), so the type mix below never trades it away.
            int has = shown.FindIndex(card => rules.IsBoardClear(cards, card));
            int slot = has;
            if (slot < 0)
            {
                var clears = pool.Where(card => !shown.Contains(card) && rules.IsBoardClear(cards, card)).Distinct().ToList();
                // The exact mix: a clear of the type the offer still lacks is both.
                var both = rules.MixExact && lacking != null && shown.All(card => cards.TypeOf(card) != lacking)
                    ? clears.Where(card => cards.TypeOf(card) == lacking).ToList() : new List<string>();
                // One option an offer at most is there for what the deck lacks: with none that is both, the type mix has it.
                bool mixAlone = both.Count == 0 && rules.Needs != null && rules.MixExact && lacking != null && shown.All(card => cards.TypeOf(card) != lacking);
                slot = mixAlone ? -1 : Replace(shown, kept, both.Count > 0 ? both : clears, sideOf, random, weight);
            }
            if (slot >= 0) kept.Add(slot);
            cleared = slot;
        }
        if (lacking != null && rules.MixExact)
            return shown.Count >= 2 && random.Next(100) < rules.MixChance ? SteerExact(shown, kept, cleared, lacking, pool, random, weight, sideOf, profile, classMin, echo) : -1;
        if (lacking != null && shown.Count >= 2 && shown.All(card => cards.TypeOf(card) != lacking && cards.TypeOf(card) != null)
            && random.Next(100) < rules.MixChance)
        {
            int slot = Replace(shown, kept, pool.Where(card => !shown.Contains(card) && cards.TypeOf(card) == lacking).Distinct().ToList(), sideOf, random, weight);
            if (slot >= 0) kept.Add(slot);
        }
        return -1;
    }

    // remix 8.53 (the user: "typeMix firme"): `shown` gets exactly one card of the lacking type. With none, a slot takes one: a
    // spell first among the class's removal and board clears (MixPrefer, IsBoardClear), then one that fits the deck, then any; a
    // minion the same without the removal. With more than one, the others give way to cards of another type of their side.
    // `locked` (a board clear the deck needs, a bundle's guaranteed card; -1: none) never gives way; what a key card asked for
    // (kept) does last. The slot of that one card, kept; -1 when the pool has none.
    private int SteerExact(List<string> shown, HashSet<int> kept, int locked, string lacking, IReadOnlyList<string> pool, Random random,
        Func<string, int> weight, Func<string, int> sideOf, RunDeckProfile profile, int classMin, string echo = null)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards cards = Admission.AffixCards;
        bool Lacking(string card) => cards.TypeOf(card) == lacking;
        bool Fits(string card) => profile != null && (profile.OnArchetype(card) || profile.Fits(card)) || echo != null && Of(profile, card, echo);
        bool Other(string card) => sideOf != null && sideOf(card) >= OtherSide;
        int Rank(string card) => lacking == "SPELL" && (sideOf == null || sideOf(card) == ClassSide)
            && (rules.MixPrefer?.Matches(rules, cards, card, null, null) == true || rules.IsBoardClear(cards, card)) ? 0 : Fits(card) ? 1 : 2;
        var have = Enumerable.Range(0, shown.Count).Where(i => Lacking(shown[i])).ToList();
        if (have.Count == 0)
        {
            foreach (var tier in pool.Where(card => Lacking(card) && !shown.Contains(card)).Distinct().GroupBy(Rank).OrderBy(g => g.Key).ToList())
            {
                int slot = Place(shown, kept, locked, tier.ToList(), random, weight, sideOf, profile, classMin);
                if (slot < 0) continue;
                kept.Add(slot);
                return slot;
            }
            return -1;
        }
        // The cards that may take slot i's place: of its side; with none (few neutral spells), of another the offer's mix allows.
        List<string> Instead(int i)
        {
            var rest = pool.Where(card => !Lacking(card) && !shown.Contains(card)).Distinct().ToList();
            if (sideOf == null) return rest;
            var same = rest.Where(card => sideOf(card) == sideOf(shown[i])).ToList();
            if (same.Count == 0 && Other(shown[i])) same = rest.Where(card => sideOf(card) == NeutralSide).ToList();
            int classes = shown.Count(card => sideOf(card) == ClassSide);
            if (same.Count == 0 && sideOf(shown[i]) != ClassSide && classes < RunAdmission.OfferSize - 1) same = rest.Where(card => sideOf(card) == ClassSide).ToList();
            if (same.Count == 0 && sideOf(shown[i]) == ClassSide && classes > Math.Max(classMin, 1)) same = rest.Where(card => sideOf(card) == NeutralSide).ToList();
            return same;
        }
        int one = have.OrderBy(i => i == locked ? 0 : 1).ThenBy(i => have.Count > 1 && Instead(i).Count == 0 ? 0 : 1).ThenBy(i => kept.Contains(i) ? 0 : 1)
            .ThenBy(i => Other(shown[i]) ? 0 : 1).ThenBy(i => Rank(shown[i])).First();
        foreach (int i in have.Where(i => i != one))
        {
            var side = Instead(i);
            if (kept.Contains(i) && profile != null && side.Any(card => profile.Supports(card, narrowOnly: true)))
                side = side.Where(card => profile.Supports(card, narrowOnly: true)).ToList();
            if (side.Count > 0) shown[i] = One(side, random, weight);
        }
        kept.Add(one);
        return one;
    }

    // Puts a card of `candidates` in a slot of `shown` and returns the slot, or -1. First the slots no key card holds, of the
    // class's and the neutral cards, off the deck's archetype, whose side has a candidate, the last one among equals. A class card
    // may take a free slot while the offer has fewer than two, and a neutral one a class slot past the mix's (classMin).
    // free: only a slot no key card holds.
    private static int Place(List<string> shown, HashSet<int> kept, int locked, List<string> candidates, Random random, Func<string, int> weight,
        Func<string, int> sideOf, RunDeckProfile profile, int classMin, bool free = false)
    {
        int classes = sideOf == null ? 0 : shown.Count(card => sideOf(card) == ClassSide);
        bool Same(int i) => sideOf == null || candidates.Any(card => sideOf(card) == sideOf(shown[i]));
        bool On(int i) => profile != null && profile.OnArchetype(shown[i]);
        bool MayTake(string card, int i)
        {
            if (sideOf == null || sideOf(card) == sideOf(shown[i])) return true;
            if (sideOf(card) == ClassSide) return classes < Math.Max(classMin, RunAdmission.OfferSize - 1);
            return sideOf(card) == NeutralSide && (sideOf(shown[i]) != ClassSide || classes > classMin);
        }
        foreach (int i in Enumerable.Range(0, shown.Count).Where(i => i != locked && !(free && kept.Contains(i))).OrderBy(i => kept.Contains(i) ? 1 : 0)
            .ThenBy(i => sideOf != null && sideOf(shown[i]) >= OtherSide ? 1 : 0).ThenBy(i => On(i) ? 1 : 0).ThenBy(i => On(i) || Same(i) ? 0 : 1).ThenByDescending(i => i).ToList())
        {
            var from = candidates.Where(card => MayTake(card, i)).ToList();
            if (from.Count == 0) continue;
            shown[i] = One(from, random, weight);
            return i;
        }
        return -1;
    }

    // Puts a card of `candidates` in place of one of `shown` (the last one not kept whose side has a candidate; else the last one
    // not kept, with a class or neutral candidate: a card of another class never takes another side's slot). The slot it took,
    // or -1 when there is no candidate or no free slot. remix 8.39: otherLast (the change off the deck's archetype), a card of
    // another class gives way last, so it keeps fitting the deck while a class or neutral slot can take the change.
    private static int Replace(List<string> shown, HashSet<int> kept, List<string> candidates, Func<string, int> sideOf, Random random, Func<string, int> weight,
        bool otherLast = false)
    {
        if (candidates.Count == 0) return -1;
        int slot = -1;
        List<string> from = candidates;
        foreach (bool other in otherLast ? new[] { false, true } : new[] { false })
            for (int i = shown.Count - 1; i >= 0 && slot < 0; i--)
            {
                if (kept.Contains(i) || otherLast && (sideOf != null && sideOf(shown[i]) >= OtherSide) != other) continue;
                var side = sideOf == null ? candidates : candidates.Where(card => sideOf(card) == sideOf(shown[i])).ToList();
                if (side.Count > 0) { slot = i; from = side; }
            }
        if (slot < 0)
        {
            if (sideOf != null) from = candidates.Where(card => sideOf(card) < OtherSide).ToList();
            // remix 8.53: the offer's only class card gives way to a class card alone (which the loop above would have found).
            bool Last(int i) => sideOf != null && sideOf(shown[i]) == ClassSide && shown.Count(card => sideOf(card) == ClassSide) == 1;
            // remix 8.64: nor does a neutral slot become the offer's third class card.
            bool Full(int i) => sideOf != null && sideOf(shown[i]) != ClassSide && shown.Count == RunAdmission.OfferSize
                && shown.Count(card => sideOf(card) == ClassSide) >= RunAdmission.OfferSize - 1;
            for (int i = shown.Count - 1; i >= 0 && slot < 0 && from.Count > 0; i--)
                if (!kept.Contains(i) && !Last(i) && (!Full(i) || from.Any(card => sideOf(card) != ClassSide))) slot = i;
            if (slot >= 0 && Full(slot)) from = from.Where(card => sideOf(card) != ClassSide).ToList();
        }
        if (slot < 0) return -1;
        shown[slot] = One(from, random, weight);
        return slot;
    }

    // Steers a loot bundle offer as SteerPicks does, card by card: a bundle shows a card supporting each held key card (its own
    // bucket's when it has one, else the class's), and when every bundle is of the deck's strongest archetype (two of its three
    // cards or more), the last free one trades those cards for others.
    private void SteerBundles(RunState state, RunOffer offer, RunDeckProfile profile, Random random, Func<string, int> weight, Func<string, int> sideOf,
        OtherClassDraw others = null, Func<string, bool> classOf = null, List<string> open = null, int classMin = 0)
    {
        if (offer.Options.Count == 0) return;
        // remix 8.46: the offer's shape as SteerPicks's (SteerShape), a bundle's card at a time.
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards affixCards = Admission.AffixCards;
        bool clear = rules != null && rules.WantsBoardClear(state.Deck, affixCards, state.BossesDefeated);
        string lacking = rules?.LackingType(state.Deck, affixCards);
        // remix 8.53: the echo (RunEngineEcho.cs), in one bundle.
        string echo = RollEcho(state, profile, random);
        if (profile == null && !clear && lacking == null && echo == null) return;
        // remix 8.32: never a legendary the deck holds while the run makes no golden cards (Addable).
        // remix 8.53: what the offers' rules let an offer show (OfferPool), the open neutral cards (OpenNeutrals) among it.
        open = open ?? new List<string>();
        var classPool = OfferPool(state, With(Admission.PickPool(state.Class), open), classOf);
        IReadOnlyList<string> PoolOf(RunOption option)
        {
            RunBucket bucket = option.BucketId == null ? null : Definition.Buckets.FirstOrDefault(b => b.Id == option.BucketId && b.Class == state.Class);
            return bucket != null ? OfferPool(state, With(Admission.Pool(bucket), open), classOf, need: 0) : classPool;
        }
        // A card the bundle must keep: its bucket's guaranteed card (C'Thun's bundle).
        bool Fixed(RunOption option, int i) =>
            Definition.Buckets.FirstOrDefault(b => b.Id == option.BucketId)?.GuaranteedCard is string guaranteed && option.Cards[i] == guaranteed;
        var kept = new HashSet<int>();
        bool TradeLast(int o, Func<string, bool> wanted)
        {
            RunOption option = offer.Options[o];
            // remix 8.39: and the cards of the classes the bundle's cards of other classes are of, to stand in for them.
            foreach (IReadOnlyList<string> pool in new[] { PoolOf(option), classPool, others == null ? new List<string>() : others.SameClasses(option.Cards).ToList() })
            {
                var candidates = pool.Where(card => wanted(card) && !option.Cards.Contains(card)).Distinct().ToList();
                for (int i = option.Cards.Count - 1; i >= 0 && candidates.Count > 0; i--)
                {
                    if (Fixed(option, i)) continue;
                    var side = sideOf == null ? candidates : candidates.Where(card => sideOf(card) == sideOf(option.Cards[i])).ToList();
                    if (side.Count == 0) continue;
                    option.Cards[i] = One(side, random, weight);
                    return true;
                }
            }
            return false;
        }
        foreach (RunHeldKey held in profile == null ? new List<RunHeldKey>() : profile.Held.Where(h => !h.Key.WeighOnly).OrderBy(h => h.Key.Broad ? 1 : 0).ToList())
        {
            if (kept.Count >= offer.Options.Count - 1) break;
            int has = offer.Options.FindIndex(o => o.Cards.Any(card => profile.Supports(held, card)));
            if (has >= 0) { kept.Add(has); continue; }
            // The bundle whose bucket holds the most support, the last one first among equals.
            var order = Enumerable.Range(0, offer.Options.Count).Where(o => !kept.Contains(o))
                .OrderByDescending(o => PoolOf(offer.Options[o]).Count(card => profile.Supports(held, card))).ThenByDescending(o => o).ToList();
            foreach (int o in order)
                if (TradeLast(o, card => profile.Supports(held, card))) { kept.Add(o); break; }
        }
        if (echo != null)
        {
            bool Echoes(string card) => Of(profile, card, echo);
            int has = offer.Options.FindIndex(o => o.Cards.Any(Echoes));
            if (has >= 0) kept.Add(has);
            else foreach (int o in Enumerable.Range(0, offer.Options.Count).Reverse().Where(o => !kept.Contains(o)))
                if (TradeLast(o, Echoes)) { kept.Add(o); break; }
        }
        // The last bundle not kept for a key card trades its last card that may go for one `wanted`; that bundle is kept.
        void Shape(Func<string, bool> wanted)
        {
            foreach (int o in Enumerable.Range(0, offer.Options.Count).Reverse().Where(o => !kept.Contains(o)))
                if (TradeLast(o, wanted)) { kept.Add(o); return; }
        }
        if (clear)
        {
            int has = offer.Options.FindIndex(o => o.Cards.Any(card => rules.IsBoardClear(affixCards, card)));
            if (has >= 0) kept.Add(has);
            else Shape(card => rules.IsBoardClear(affixCards, card));
        }
        // remix 8.53: the exact mix, in each bundle's three cards.
        bool exact = lacking != null && rules.MixExact && random.Next(100) < rules.MixChance;
        if (exact)
            foreach (RunOption option in offer.Options)
            {
                var own = new HashSet<int>(Enumerable.Range(0, option.Cards.Count).Where(i => clear && rules.IsBoardClear(affixCards, option.Cards[i])
                    || profile != null && profile.Supports(option.Cards[i], narrowOnly: true) || echo != null && Of(profile, option.Cards[i], echo)));
                SteerExact(option.Cards, own, Enumerable.Range(0, option.Cards.Count).Where(i => Fixed(option, i)).DefaultIfEmpty(-1).First(), lacking,
                    PoolOf(option).Concat(classPool).Concat(others == null ? Enumerable.Empty<string>() : others.SameClasses(option.Cards)).Distinct().ToList(),
                    random, weight, sideOf, profile, classMin, echo);
            }
        else if (lacking != null && !rules.MixExact && offer.Options.Count >= 2
            && offer.Options.All(o => o.Cards.All(card => affixCards.TypeOf(card) != lacking && affixCards.TypeOf(card) != null))
            && random.Next(100) < rules.MixChance)
            Shape(card => affixCards.TypeOf(card) == lacking);
        NoteEchoShown(state, offer, echo);
        if (profile == null) return;
        bool OnArchetype(RunOption option) => option.Cards.Count(profile.OnArchetype) * 2 > option.Cards.Count;
        if (offer.Options.Count >= 2 && offer.Options.All(OnArchetype))
        {
            // remix 8.46: every bundle kept (key cards and a board clear): none trades.
            int free = Enumerable.Range(0, offer.Options.Count).Reverse().Where(o => !kept.Contains(o)).DefaultIfEmpty(-1).First();
            for (int tries = 0; free >= 0 && tries < RunAdmission.OfferSize && OnArchetype(offer.Options[free]); tries++)
                if (!TradeLastOn(offer.Options[free])) break;
        }
        bool TradeLastOn(RunOption option)
        {
            var candidates = PoolOf(option).Concat(classPool).Concat(others == null ? Enumerable.Empty<string>() : others.SameClasses(option.Cards))
                .Where(card => !profile.OnArchetype(card) && !option.Cards.Contains(card)).Distinct().ToList();
            // remix 8.39: a card of another class last, as SteerPicks's Replace.
            foreach (int i in Enumerable.Range(0, option.Cards.Count).Reverse().OrderBy(i => sideOf != null && sideOf(option.Cards[i]) >= OtherSide ? 1 : 0).ToList())
            {
                if (!profile.OnArchetype(option.Cards[i]) || Fixed(option, i)) continue;
                var side = sideOf == null ? candidates : candidates.Where(card => sideOf(card) == sideOf(option.Cards[i])).ToList();
                if (exact) side = side.Where(card => (affixCards.TypeOf(card) == lacking) == (affixCards.TypeOf(option.Cards[i]) == lacking)).ToList();
                if (side.Count == 0) continue;
                option.Cards[i] = One(side, random, weight);
                return true;
            }
            return false;
        }
    }
}
