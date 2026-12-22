using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.65 (the user: "six offers of seven had one card that fits and two that do not; the draft plays itself"): the bag. Once the
// deck follows an archetype, each single-card offer (the draft, a loot pick, a card pick) takes three tokens of a shuffled bag
// ("bag", RunOfferRules), which is filled again when it is empty, so there is no pattern to learn and no bad luck either:
//   "archetype"  a card of the archetype: the class's own first; a second one in the same offer does something else;
//   "need"       what the deck lacks (a board clear, RunOfferNeeds), or a tool when it lacks nothing;
//   "alone"      a legendary, epic or rare card that is good in any deck (of no archetype, with no condition: "aloneNot");
//   "any"        any other card; one that needs what the deck has none of comes less.
// Never three of the archetype, nor two offers in a row with none (Fair). The sides (class and neutral slots) stay as the offer's
// mix drew them, and so does the exact type mix. A reroll draws other cards for the same tokens: the bag moves on an answer (NoteEcho).
public sealed partial class RunEngine
{
    public const string BagArchetype = "archetype", BagNeed = "need", BagAlone = "alone", BagAny = "any";
    // Which reroll of its offer is being drawn (Reroll); 0: a new offer.
    private int rerolling;

    // Not in the bag: a token of it becomes this (DealBag), a card of another archetype the class plays.
    private const string BagPath = "path";

    // The order in which a token gives way to one the offer must have.
    private static readonly string[] BagGives = { BagAny, BagAlone, BagNeed, BagPath };

    // The offer's three tokens, still in the bag.
    private List<string> BagTokens(RunState state, Random random)
    {
        if (state.Remix.Bag.Count < RunAdmission.OfferSize)
        {
            List<string> bag;
            int tries = 0;
            do bag = OfferRules.Bag.Select(t => new { t, at = random.Next() }).ToList().OrderBy(p => p.at).Select(p => p.t).ToList();
            while (!Fair(bag) && ++tries < 200);
            state.Remix.Bag = bag;
        }
        return state.Remix.Bag.Take(RunAdmission.OfferSize).ToList();
    }

    // Never three of the archetype in an offer, and the bag's last one has some: then no two in a row have none, across two bags either.
    private static bool Fair(List<string> bag)
    {
        int In(int from) => bag.Skip(from).Take(RunAdmission.OfferSize).Count(t => t == BagArchetype);
        return Enumerable.Range(0, bag.Count / RunAdmission.OfferSize).All(o => In(o * RunAdmission.OfferSize) < RunAdmission.OfferSize)
            && In(bag.Count - RunAdmission.OfferSize) > 0
            && Enumerable.Range(1, Math.Max(0, bag.Count / RunAdmission.OfferSize - 1)).All(o => In(o * RunAdmission.OfferSize) + In((o - 1) * RunAdmission.OfferSize) > 0);
    }

    // Whether the card needs something the deck has none of: a key card (RunKeyCard) with nothing that supports it.
    private bool Dead(RunState state, string card)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        return Unanswered(state, card) || rules.KeysOf(new[] { card }).Any(k => !k.Broad && k.Key.Matches(rules, Admission.AffixCards, card, state.Deck, null)
            && !state.Deck.Any(d => k.Support.Matches(rules, Admission.AffixCards, d, state.Deck, rules.TagsOf(card).ToList())));
    }

    // remix 8.67 (the user: a Shaman's Planetary Navigator, "the next Draenei you play"): the card asks for things the deck has none of
    // and the class does not play. A card of another class comes for what it does now, so there the class's word is not enough (Captain
    // Hooktusk to a Warrior with no Pirate). No offer shows one (OfferPool, OfferOthers).
    public bool Unanswered(RunState state, string card, bool otherClass = false)
    {
        if (OfferRules == null || OfferRules.Asks.Count == 0) return false;
        if (asksOf == null)
            asksOf = OfferRules.Asks.SelectMany(a => a.Cards.Select(id => new { id, a })).GroupBy(p => p.id, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(p => p.a).ToList(), StringComparer.Ordinal);
        return asksOf.TryGetValue(card, out var asks)
            && asks.All(a => !a.Always.Contains(state.Class) && (otherClass || !a.Classes.Contains(state.Class)) && !state.Deck.Any(a.Gives.Contains));
    }
    private Dictionary<string, List<RunAsk>> asksOf;

    // ---- An archetype refused (remix 8.67) ----

    // The user: three rerolls and six Lifesteals passed over, "never a way out"; and "I refused it once and you offer me two again, is that
    // not forcing me? Offer it again, but less, and other archetypes: do you want it or not?". The archetype the offers follow, shown and
    // not taken once: the next offer has one card of it and one of another archetype. Twice: the next has none. Then it asks once more,
    // with one card; taking one, wherever, is a yes, and the bag deals as ever. Kept with the key cards' passes, as "course-<tag>".
    private const int CoursePasses = 2;
    private const string CourseKey = "course-";

    private int CourseRefused(RunState state, string tag) => tag != null && OfferRules != null && OfferRules.Bag.Count > 0
        && state.Remix.KeyPasses.TryGetValue(CourseKey + tag, out int passes) ? passes : 0;
    private bool CourseRests(RunState state, string tag) => CourseRefused(state, tag) >= CoursePasses;

    private void NoteCourse(RunState state, IReadOnlyCollection<string> taken)
    {
        if (OfferRules == null || OfferRules.Bag.Count == 0) return;
        string tag = OfferProfile(state)?.Dominant ?? state.Remix.EchoTag;
        var passes = state.Remix.KeyPasses;
        foreach (string old in passes.Keys.Where(k => k.StartsWith(CourseKey, StringComparison.Ordinal) && k != CourseKey + tag).ToList()) passes.Remove(old);
        if (tag == null) return;
        bool OfIt(string card) => Of(state, card, tag);
        if (taken.Any(OfIt)) passes.Remove(CourseKey + tag);
        else if (CourseRests(state, tag)) passes[CourseKey + tag] = CoursePasses - 1;
        else if (state.Offer.Options.Any(o => o.Cards.Any(OfIt))) passes[CourseKey + tag] = (passes.TryGetValue(CourseKey + tag, out int n) ? n : 0) + 1;
    }

    // A card that is good in any deck.
    public bool IsAlone(string card)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        string rarity = RarityOf(card);
        return (rarity == "LEGENDARY" || rarity == "EPIC" || rarity == "RARE") && !rules.TagsOf(card).Any(t => rules.WeightOf(t) > 0)
            && OfferRules.AloneNot?.Matches(rules, Admission.AffixCards, card, null, null) != true;
    }

    // What the deck lacks, the first first: the other half of its plan (two big minions and nothing that plays them early), a board
    // clear, then RunOfferNeeds. `used`: the cards the offer shows already.
    private List<Func<string, bool>> Lacks(RunState state, RunDeckProfile profile, IEnumerable<string> used, bool clear, Random random)
    {
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards cards = Admission.AffixCards;
        var needs = new List<Func<string, bool>>();
        var halves = profile == null ? new List<RunHeldKey>() : profile.Held.Where(h => !h.Key.WeighOnly && !h.Key.Broad && profile.Missing(h, used) > 0).ToList();
        // A half with nothing yet comes before one that is only short.
        if (halves.Any(h => !state.Deck.Concat(used).Any(card => profile.Supports(h, card)))) halves.RemoveAll(h => state.Deck.Concat(used).Any(card => profile.Supports(h, card)));
        if (halves.Count > 0)
        {
            RunHeldKey half = halves[StableSeed.Index(random.Next(), halves.Count)];
            needs.Add(card => profile.Supports(half, card));
        }
        if (clear) needs.Add(card => rules.IsBoardClear(cards, card));
        if (rules.Needs != null)
            foreach (string need in rules.Needs.Lacking(rules, cards, state.Deck, state.BossesDefeated)) needs.Add(card => rules.Needs.Answers(need, rules, cards, card));
        return needs;
    }

    // The library's pages by the same idea (the user: "I used to go to see if anything was of use; now I go to see what breaks the
    // game, being of other classes"): of each rarity's `count` cards one is of the archetype, one is what the deck lacks or a tool,
    // and the others are good alone. null: no bag, or no archetype to follow.
    private Func<List<string>, int, List<string>> LibraryPages(RunState state, RunDeckProfile profile, Random random)
    {
        if (OfferRules == null || OfferRules.Bag.Count == 0 || !Pushes(profile)) return null;
        RunArchetypes rules = Definition.Remix.Archetypes;
        var needs = Lacks(state, profile, new string[0], rules.WantsBoardClear(state.Deck, Admission.AffixCards, state.BossesDefeated), random);
        return (pool, count) =>
        {
            var page = new List<string>();
            void Draw(Func<string, int> by, params Func<string, bool>[] tiers)
            {
                if (page.Count >= count) return;
                foreach (var tier in tiers)
                {
                    var from = pool.Where(card => !page.Contains(card) && tier(card)).Distinct().ToList();
                    if (from.Count == 0) continue;
                    page.Add(One(from, random, by));
                    return;
                }
            }
            bool Off(string card) => !profile.OnArchetype(card) && !Dead(state, card);
            Draw(Leaning(profile), profile.InDominantArchetype, profile.InActiveArchetype, profile.Fits, card => true);
            Draw(null, needs.Select(need => (Func<string, bool>)(card => Off(card) && need(card))).Concat(new Func<string, bool>[] { card => Off(card) && IsTool(card), Off, card => true }).ToArray());
            needs.RemoveAll(need => page.Any(need));
            while (page.Count < count && pool.Any(card => !page.Contains(card))) Draw(null, card => Off(card) && IsAlone(card), Off, card => true);
            return page;
        };
    }

    // Draws `shown` again by the bag's tokens; false: no bag, or no archetype to follow (the offer is steered as before).
    private bool DealBag(RunState state, List<string> shown, RunDeckProfile profile, IReadOnlyList<string> pool, Random random, Func<string, int> weight,
        Func<string, int> sideOf, bool clear, string lacking, string echo)
    {
        string course = profile?.Dominant ?? state.Remix.EchoTag;
        bool rests = CourseRests(state, course), asks = !rests && CourseRefused(state, course) > 0;
        string tag = profile?.Dominant ?? echo ?? (rests || asks ? course : null);
        if (OfferRules == null || OfferRules.Bag.Count == 0 || tag == null || sideOf == null || shown.Count != RunAdmission.OfferSize) return false;
        RunArchetypes rules = Definition.Remix.Archetypes;
        IRunAffixCards cards = Admission.AffixCards;
        var tokens = BagTokens(state, random);

        // What no draw may leave out: the key card the deck's cards need and what a held one of those calls for (Galakrond and Invoke),
        // and, until the deck has the archetype's strength, a card of the one just taken (the echo).
        var must = new List<Func<string, bool>>();
        if (profile != null)
        {
            foreach (RunKeyCard key in profile.Needed) must.Add(card => profile.Is(key, card));
            foreach (RunHeldKey held in profile.Held.Where(h => h.Key.Needed)) must.Add(card => profile.Supports(held, card));
        }
        must = must.Where(m => pool.Any(card => sideOf(card) < OtherSide && m(card))).Take(RunAdmission.OfferSize - 1).ToList();
        bool early = profile?.Dominant == null;
        // The key card and a card of the archetype are two (an Invoke card that is a Dragon calls for Galakrond and for Dragons).
        int least = !early || echo == null || rerolling >= 2 ? must.Count : Math.Min(must.Count + 1, RunAdmission.OfferSize - 1);
        if (rests) least = must.Count;
        else if (asks) least = Math.Max(must.Count, rerolling >= 2 ? 0 : 1);
        while (tokens.Count(t => t == BagArchetype) < least) tokens[tokens.IndexOf(BagGives.First(tokens.Contains))] = BagArchetype;

        // remix 8.66 (the user: one Lifesteal taken because it was good, two more in each offer and each reroll, "never a way out"): a
        // single card is no course yet. Until the deck has the archetype's strength an offer has one card of it and one of another
        // the class plays; a second reroll of that offer has none of it. After that, a rerolled offer has one.
        int most = early || rests || asks ? least : Math.Max(must.Count, rerolling >= 1 ? 1 : RunAdmission.OfferSize - 1);
        while (tokens.Count(t => t == BagArchetype) > most) tokens[tokens.IndexOf(BagArchetype)] = BagPath;
        if ((early || rests || asks) && !tokens.Contains(BagPath) && tokens.Any(t => t != BagArchetype)) tokens[tokens.IndexOf(BagGives.First(tokens.Contains))] = BagPath;

        // A card of another class is of the archetype already and keeps its slot: one token less, and at most one more of the archetype.
        var free = Enumerable.Range(0, shown.Count).Where(i => sideOf(shown[i]) < OtherSide).ToList();
        while (free.Count < shown.Count && tokens.Count(t => t == BagArchetype) > Math.Max(must.Count, 1)) tokens[tokens.IndexOf(BagArchetype)] = BagNeed;
        while (tokens.Count > free.Count) tokens.Remove(BagGives.FirstOrDefault(tokens.Contains) ?? BagArchetype);
        var old = shown.ToList();
        var used = new HashSet<string>(Enumerable.Range(0, shown.Count).Except(free).Select(i => shown[i]), StringComparer.Ordinal);
        bool Lacking(string card) => cards.TypeOf(card) == lacking;
        bool exact = lacking != null && rules.MixExact && random.Next(100) < rules.MixChance;
        bool typed = !exact || used.Any(Lacking);
        bool On(string card) => Of(state, card, tag);
        bool OnDeck(string card) => On(card) || profile != null && profile.OnArchetype(card);
        List<string> Side(int side) => pool.Where(card => sideOf(card) == side && !used.Contains(card)).Distinct().ToList();

        // The first of `tiers` with cards; of the type the offer still lacks or may not repeat, when it can be.
        List<string> First(List<string> from, bool want, params Func<string, bool>[] tiers)
        {
            var typedFrom = !exact ? from : from.Where(card => Lacking(card) == want).ToList();
            foreach (var source in new[] { typedFrom, want ? new List<string>() : from })
                foreach (var tier in tiers)
                {
                    var found = source.Where(tier).ToList();
                    if (found.Count > 0) return found;
                }
            return new List<string>();
        }

        // Which token brings the one card of the lacking type: what the deck lacks, then the others, the archetype's last.
        string bringer = typed ? null : new[] { BagNeed, BagAny, BagPath, BagAlone, BagArchetype }.First(tokens.Contains);
        bool Bring(string token)
        {
            if (typed || token != bringer || token == BagArchetype && tokens.Count(t => t == BagArchetype) > 1 && used.Count == shown.Count - free.Count) return false;
            return true;
        }
        void Show(int slot, List<string> from, Func<string, int> by)
        {
            shown[slot] = One(from, random, by);
            used.Add(shown[slot]);
            free.Remove(slot);
            if (exact && Lacking(shown[slot])) typed = true;
        }

        string first = null;
        foreach (string token in tokens.Where(t => t == BagArchetype).ToList())
        {
            bool want = Bring(token);
            // The held key cards nothing in the offer supports yet, one of them at random.
            var keys = profile == null ? new List<RunHeldKey>() : profile.Held.Where(h => !h.Key.WeighOnly && !h.Key.Broad && !used.Any(card => profile.Supports(h, card))
                && pool.Any(card => sideOf(card) < OtherSide && !used.Contains(card) && profile.Supports(h, card))).ToList();
            // remix 8.68: the half the deck is short of first.
            if (keys.Any(h => h.Key.Ratio > 0 && profile.Missing(h, used) > 0)) keys.RemoveAll(h => h.Key.Ratio == 0 || profile.Missing(h, used) <= 0);
            RunHeldKey key = keys.Count == 0 ? null : keys[StableSeed.Index(random.Next(), keys.Count)];
            Func<string, bool> asked = must.FirstOrDefault(m => !used.Any(m));
            string other = first;
            // A second one does something else than the first: of another type, or of another part of the curve.
            bool Differs(string card) => other == null || cards.TypeOf(card) != cards.TypeOf(other) || Math.Abs(cards.CostOf(card) - cards.CostOf(other)) >= 3;
            var tiers = new List<Func<string, bool>>();
            if (asked != null) tiers.Add(asked);
            else if (first == null)
            {
                // The class's own card of it, one a key card wants when there is one.
                if (key != null) tiers.Add(card => sideOf(card) == ClassSide && On(card) && profile.Supports(key, card));
                tiers.Add(card => sideOf(card) == ClassSide && On(card));
            }
            else if (key != null)
            {
                tiers.Add(card => On(card) && profile.Supports(key, card) && Differs(card));
                tiers.Add(card => profile.Supports(key, card));
            }
            tiers.Add(card => On(card) && Differs(card));
            tiers.Add(On);
            if (key != null) tiers.Add(card => profile.Supports(key, card));
            // The class's slot first, while the class has a card for it; the second one wherever there is one.
            var order = free.Select(i => new { i, at = random.Next() }).ToList().OrderBy(p => first == null && sideOf(old[p.i]) != ClassSide ? 1 : 0).ThenBy(p => p.at).Select(p => p.i).ToList();
            int slot = -1;
            List<string> from = null;
            foreach (var tier in tiers)
            {
                foreach (int i in order)
                {
                    from = First(Side(sideOf(old[i])), want, tier);
                    if (from.Count > 0) { slot = i; break; }
                }
                if (slot >= 0) break;
            }
            // The archetype has no card left for the offer's slots: the token is any other card's.
            if (slot < 0) { tokens[tokens.IndexOf(token)] = BagAny; continue; }
            Show(slot, from, weight);
            first = first ?? shown[slot];
        }

        List<Func<string, bool>> needs = Lacks(state, profile, used, clear, random);
        foreach (string token in tokens.Where(t => t != BagArchetype).OrderBy(t => t == BagNeed ? 0 : t == BagPath ? 1 : t == BagAlone ? 2 : 3).ToList())
        {
            if (free.Count == 0) break;
            bool want = Bring(token);
            var order = free.Select(i => new { i, at = random.Next() }).ToList().OrderBy(p => p.at).Select(p => p.i).ToList();
            var tiers = new List<Func<string, bool>>();
            if (token == BagNeed)
            {
                // Off the archetype first, so the choice is between the plan and what it lacks.
                foreach (Func<string, bool> need in needs) { tiers.Add(card => !OnDeck(card) && need(card)); if (!rests && !asks && shown.Where(used.Contains).Count(OnDeck) < 2) tiers.Add(need); }
                if (rests || asks) tiers.Add(card => !On(card) && IsTool(card));
                tiers.Add(card => !OnDeck(card) && IsTool(card));
            }
            if (token == BagPath) tiers.Add(card => !OnDeck(card) && !Dead(state, card) && OwnArchetypes(card, new string[0], state.Class).Count > 0);
            if (token == BagAlone) tiers.Add(card => !OnDeck(card) && IsAlone(card) && !Dead(state, card));
            tiers.Add(card => !OnDeck(card));
            if (rests || asks) tiers.Add(card => !On(card));
            tiers.Add(card => true);
            int slot = -1;
            List<string> from = null;
            foreach (var tier in tiers)
            {
                foreach (int i in order)
                {
                    from = First(Side(sideOf(old[i])), want, tier);
                    if (from.Count > 0) { slot = i; break; }
                }
                if (slot >= 0) break;
            }
            if (slot < 0) continue;
            Show(slot, from, card => Dead(state, card) ? 1 : RunArchetypes.Base);
            if (token == BagNeed) needs.RemoveAll(need => need(shown[slot]));
        }
        return true;
    }

    // remix 8.68 (the user, playing Elementals: "would it be good to offer that relic? not at first, but with high chances"): once the
    // deck plays what a relic rewards (RunRelicSuit), one of the offer's options is very likely one of those, of the rarity it
    // replaces while there is one. Passing it over lowers the chance. The draw's other options stay as they came.
    private const string RelicKey = "relic";

    private List<string> LeanRelics(RunState state, List<string> drawn, List<string> pool, Random random, string guaranteed)
    {
        RunRelicRules rules = Definition.Relics;
        if (rules.SuitChance == 0 || state.BossesDefeated == 0 || drawn.Count == 0) return drawn;
        var suiting = pool.Where(id => !drawn.Contains(id) && Suits(state, id)).ToList();
        int chance = state.Remix.KeyPasses.ContainsKey(RelicKey) ? rules.SuitPassed : rules.SuitChance;
        if (random.Next(100) >= chance || suiting.Count == 0 || drawn.Any(id => Suits(state, id))) return drawn;
        int slot = random.Next(drawn.Count);
        var same = suiting.Where(id => rules.RarityOf(id) == rules.RarityOf(drawn[slot])).ToList();
        if (same.Count > 0) drawn[slot] = same[random.Next(same.Count)];
        else if (guaranteed == null) drawn[slot] = rules.Draw(suiting, 1, Math.Max(1, state.BossesDefeated), random)[0];
        return drawn;
    }

    private int SuitCount(RunState state, RunRelicSuit suit) => state.Deck.Count(card => suit.Match.Matches(Definition.Remix.Archetypes ?? new RunArchetypes(), Admission.AffixCards, card, state.Deck, null));

    public bool Suits(RunState state, string relic) => Definition.Relics.Suits.TryGetValue(relic, out RunRelicSuit suit)
        && SuitCount(state, suit) >= Math.Max(3, (state.Deck.Count * suit.Share + 99) / 100);

    // A relic that would do nothing: the deck has none of what it asks for (a Starship's discount without Starships).
    public bool IdleRelic(RunState state, string relic) => Definition.Relics.Suits.TryGetValue(relic, out RunRelicSuit suit)
        && suit.Must && !suit.Always.Contains(state.Class) && SuitCount(state, suit) == 0;

    private void NoteRelics(RunState state, RunOffer offer, RunOption taken)
    {
        if (Definition.Relics.SuitChance == 0 || !offer.Options.Any(o => Suits(state, o.Cards[0]))) return;
        if (Suits(state, taken.Cards[0])) state.Remix.KeyPasses.Remove(RelicKey);
        else state.Remix.KeyPasses[RelicKey] = 1;
    }
}
