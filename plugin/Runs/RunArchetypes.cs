using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

// remix 8.31 (the user: "que te ofrezca para el arquetipo que estás armando"; "si elijo una carta clave como Galakrond, eso
// debería ser una señal muy clara"): the run's card offers follow the archetype the deck is building. "archetypes" in the run
// definition (remix/pool/archetypes.json and the picks' tags, written by remix/tools/make_remix.py):
//   "cards": { id: [tags] }: the curated cards' archetype tags (remix/pool/picks);
//   "tagWeights": { tag: weight }: how much a deck card of the tag counts toward the archetype (a tribe, Secrets, Jade... 3; a
//     broad one such as Battlecry or Discover 1; a tag not listed counts 0);
//   "minStrength": the strength (deck cards x weight) from which a tag is an archetype of the deck;
//   "tagMinStrength": { tag: strength }: that threshold for one tag (remix 8.48: a tribe 9, three cards of weight 3, now that a
//     minion's tribe tag comes from its race; a card that rewards the tribe weighs the same, so two and a payoff make it);
//   "keys": the key cards ("cartas eje"): a deck holding one (its "key" rules) leans every later offer to its "support" rules,
//     and each offer shows at least one supporting card while the pool has one; a deck with ReverseCards supporting cards leans
//     toward the key card itself.
// A rule names cards by id ("cards"), archetype tag ("tags", any of them), English text or name (regular expressions, markup
// left out), printed "keyword" (battlecry, deathrattle), "type" (MINION, SPELL, WEAPON), printed "costs" or cost "parity"
// (even, odd); every field a rule gives must hold, and a list of rules matches when one of them does. Two more: "fresh" (a card
// the deck does not hold: Reno's no-duplicates) and "ownTags" (the key card's own archetype tags: a quest's requirement).
// remix 8.53: "min" (key rules only): the rule needs that many deck cards of it, copies included (two Evolve cards make Evolve's
// key, one does not). A key card with "weighOnly" leans the draw a little (TagStep) and neither steers an offer nor calls for its
// key card: what rewards Battlecries, spells or a wide board, half the cards of any deck. "offers": the offers' rules (RunOfferRules).
// Weighting only (RunEngineArchetypes.cs): what an offer can show is what it showed before; a deck with no archetype and no key
// card draws exactly as before. Pure rules over the card answers (IRunAffixCards, IRunCardNames); the suite `runs` builds it.
public sealed class RunArchetypes
{
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Cards = new Dictionary<string, IReadOnlyList<string>>();
    public IReadOnlyDictionary<string, int> TagWeights = new Dictionary<string, int>();
    public int MinStrength = DefaultMinStrength;
    public IReadOnlyDictionary<string, int> TagMinStrength = new Dictionary<string, int>();
    public IReadOnlyList<RunKeyCard> Keys = new RunKeyCard[0];
    // remix 8.46 (the user: "a veces es muy difícil que salga" a board clear; "que no sean todos esbirros"): the offers' shape,
    // apart from the deck's archetype (RunEngineArchetypes.cs, SteerShape). "boardClear": { "afterRound": n, "match": rules }:
    // once the player has beaten n bosses and the deck holds no card the rules match, each card offer shows one while its pool
    // has one (an option, never a gift). "typeMix": { "minDeck": n, "share": percent, "chance": percent }: a deck of n cards or
    // more with less than share percent spells, offered only minions, sees one of them traded for a spell in chance percent of
    // the offers (and the reverse for a deck of spells). Absent: off, the offers as before.
    // remix 8.53 (the user: a deck of elementals ended the run with no spell): "exact": true makes it exactly one card of the
    // lacking type in each three cards (a spell too many is traded away as well), and "prefer" are the rules of the class spells
    // the missing one is drawn from first (removal, with the board clears), then a spell of the deck's archetype, then any.
    public RunCardMatch BoardClear, MixPrefer;
    public int BoardClearAfter, MixMinDeck, MixShare, MixChance;
    public bool MixExact;
    // remix 8.89 (the user: a Druid run went by without one ramp card; "progresivo desde el draft hasta la pelea 3 y después bajamos
    // la intensidad"): what a class's deck is built on. "classBase": { "DRUID": { "until": n, "chance": [by bosses beaten, the last
    // one for the rest], "match": rules } }: while the deck holds fewer than `until` cards the rules match, that percent of the card
    // offers shows one (RunEngineArchetypes.cs, SteerBase), an option among three. A class not listed: nothing.
    public IReadOnlyDictionary<string, RunClassBase> ClassBase = new Dictionary<string, RunClassBase>();
    // remix 8.53: the card offers' rules; null: the offers as before.
    public RunOfferRules Offers;
    // remix 8.53: what the offers read that the deck lacks; null: nothing but the board clear and the type mix.
    public RunOfferNeeds Needs;

    // A card's draw weight is Base plus its bonus (RunDeckProfile.Bonus): an archetype tag gives up to TagBonus (growing with the
    // tag's strength, MinStrength gives TagStep), supporting a held key card SupportBonus, a key card whose support the deck holds
    // KeyBonus (ReverseCards supporting cards; twice as many: SupportBonus).
    public const int Base = 4, TagStep = 4, TagBonus = 12, SupportBonus = 20, KeyBonus = 12, ReverseCards = 3, DefaultMinStrength = 9;

    // "asks" (made into "offers.asks"), "tagRules" and "tagCosts" are make_remix.py's (they add the tags to "cards"); a block that still carries it reads as without it.
    private static readonly string[] RootKeys = { "about", "cards", "tagWeights", "minStrength", "tagMinStrength", "keys", "boardClear", "typeMix", "tagRules", "asks", "tagCosts", "offers", "needs", "classBase" };
    private static readonly string[] BoardClearKeys = { "about", "afterRound", "match" }, TypeMixKeys = { "about", "minDeck", "share", "chance", "exact", "prefer" };

    public IReadOnlyList<string> TagsOf(string card) =>
        card != null && Cards.TryGetValue(card, out var tags) ? tags : (IReadOnlyList<string>)new string[0];

    // remix 8.71 (the user: Corrupt the Waters taken first, "play 6 Battlecry cards", and what came next was another Quest): the cards
    // of a tag some key cards are a course for (RunKeyCard.Course) are not the ones that carry the tag but the ones the deck's own such
    // card asks for. Any other tag: the cards that carry it.
    public bool IsCourse(string tag) => tag != null && Courses.Contains(tag);
    public bool IsOf(string card, string tag, IReadOnlyList<string> deck, IRunAffixCards cards) =>
        !IsCourse(tag) ? TagsOf(card).Contains(tag) : deck != null && CourseKeys(deck, tag).Any(key => Feeds(key, card, cards));
    internal bool Feeds(RunKeyCard key, string card, IRunAffixCards cards) =>
        card != null && key.Fed.GetOrAdd(card, id => !TagsOf(id).Contains(key.Course) && key.Support.Matches(this, cards, id, null, null));
    private IEnumerable<RunKeyCard> CourseKeys(IReadOnlyList<string> deck, string tag) =>
        deck.Where(card => card != null && courseOf.ContainsKey(card)).SelectMany(card => courseOf[card]).Where(key => key.Course == tag).Distinct();
    // The deck's cards of the tag; a course's: the key cards and what feeds them, 0 without one.
    public int CourseCount(IReadOnlyList<string> deck, string tag, IRunAffixCards cards) => !IsCourse(tag) ? DeckCount(deck, tag)
        : deck.Count(card => card != null && courseOf.TryGetValue(card, out var keys) && keys.Any(key => key.Course == tag)) + deck.Count(card => card != null && IsOf(card, tag, deck, cards));
    // remix 9.01: the courses the deck calls for: it has none yet, and at least Calls cards of what one asks for; the most cards first.
    public List<RunKeyCard> Called(IReadOnlyList<string> deck, IRunAffixCards cards) =>
        deck == null || deck.Any(card => card != null && courseOf.ContainsKey(card)) ? new List<RunKeyCard>()
            : Keys.Where(key => key.Calls > 0).Select(key => new { key, held = deck.Count(card => Feeds(key, card, cards)) })
                .Where(p => p.held >= p.key.Calls).OrderByDescending(p => p.held).Select(p => p.key).ToList();
    private HashSet<string> Courses = new HashSet<string>(StringComparer.Ordinal);
    private Dictionary<string, List<RunKeyCard>> courseOf = new Dictionary<string, List<RunKeyCard>>(StringComparer.Ordinal);
    // The key cards that may be among `cards`: every one that goes by a rule, and of the courses (each names its card) only those named.
    public IEnumerable<RunKeyCard> KeysOf(IEnumerable<string> cards) =>
        plainKeys.Concat(cards.Where(card => card != null && courseOf.ContainsKey(card)).SelectMany(card => courseOf[card]).Distinct());
    private List<RunKeyCard> plainKeys = new List<RunKeyCard>();

    public int WeightOf(string tag) => tag != null && TagWeights.TryGetValue(tag, out int weight) ? weight : 0;

    internal static RunArchetypes Parse(IDictionary<string, object> row)
    {
        string unknown = row.Keys.FirstOrDefault(k => !RootKeys.Contains(k));
        if (unknown != null) throw new InvalidDataException("archetypes: unknown key \"" + unknown + "\"");
        var result = new RunArchetypes();
        var cards = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        if (row.TryGetValue("cards", out object cardRow) && cardRow != null)
        {
            var map = NpcWorldJson.Object(cardRow);
            foreach (string id in map.Keys) cards[id] = NpcWorldJson.Strings(map, id).Distinct().ToList();
        }
        result.Cards = cards;
        var weights = new Dictionary<string, int>(StringComparer.Ordinal);
        if (row.TryGetValue("tagWeights", out object weightRow) && weightRow != null)
        {
            var map = NpcWorldJson.Object(weightRow);
            foreach (string tag in map.Keys) weights[tag] = RunRemixOptions.Int(map, tag, 0, 10, "archetypes.tagWeights");
        }
        result.TagWeights = weights;
        if (row.ContainsKey("minStrength")) result.MinStrength = RunRemixOptions.Int(row, "minStrength", 1, 100, "archetypes");
        var thresholds = new Dictionary<string, int>(StringComparer.Ordinal);
        if (row.TryGetValue("tagMinStrength", out object thresholdRow) && thresholdRow != null)
        {
            var map = NpcWorldJson.Object(thresholdRow);
            foreach (string tag in map.Keys) thresholds[tag] = RunRemixOptions.Int(map, tag, 1, 100, "archetypes.tagMinStrength");
        }
        result.TagMinStrength = thresholds;
        var keys = new List<RunKeyCard>();
        foreach (object item in NpcWorldJson.List(row, "keys", false))
        {
            RunKeyCard key = RunKeyCard.Parse(NpcWorldJson.Object(item));
            if (keys.Any(k => k.Id == key.Id)) throw new InvalidDataException("archetypes.keys: " + key.Id + " is listed twice.");
            keys.Add(key);
        }
        result.Keys = keys;
        result.plainKeys = keys.Where(k => k.Course == null).ToList();
        result.Courses = new HashSet<string>(keys.Where(k => k.Course != null).Select(k => k.Course), StringComparer.Ordinal);
        result.courseOf = keys.Where(k => k.Course != null).SelectMany(k => k.Key.Rules.SelectMany(r => r.Cards).Distinct().Select(card => new { card, k }))
            .GroupBy(p => p.card, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(p => p.k).ToList(), StringComparer.Ordinal);
        if (row.TryGetValue("boardClear", out object clearRow) && clearRow != null)
        {
            var clear = NpcWorldJson.Object(clearRow);
            string bad = clear.Keys.FirstOrDefault(k => !BoardClearKeys.Contains(k));
            if (bad != null) throw new InvalidDataException("archetypes.boardClear: unknown key \"" + bad + "\"");
            result.BoardClearAfter = RunRemixOptions.Int(clear, "afterRound", 0, 20, "archetypes.boardClear");
            result.BoardClear = RunCardMatch.Parse(clear.TryGetValue("match", out object m) ? m : null, "archetypes.boardClear.match");
            if (result.BoardClear.Rules.Any(r => r.Fresh || r.OwnTags)) throw new InvalidDataException("archetypes.boardClear.match: \"fresh\" and \"ownTags\" are support rules.");
        }
        if (row.TryGetValue("typeMix", out object mixRow) && mixRow != null)
        {
            var mix = NpcWorldJson.Object(mixRow);
            string bad = mix.Keys.FirstOrDefault(k => !TypeMixKeys.Contains(k));
            if (bad != null) throw new InvalidDataException("archetypes.typeMix: unknown key \"" + bad + "\"");
            result.MixMinDeck = RunRemixOptions.Int(mix, "minDeck", 1, 60, "archetypes.typeMix");
            result.MixShare = RunRemixOptions.Int(mix, "share", 1, 100, "archetypes.typeMix");
            result.MixChance = RunRemixOptions.Int(mix, "chance", 0, 100, "archetypes.typeMix");
            result.MixExact = NpcWorldJson.Boolean(mix, "exact", false);
            if (mix.TryGetValue("prefer", out object prefer) && prefer != null) result.MixPrefer = RunCardMatch.Parse(prefer, "archetypes.typeMix.prefer");
        }
        if (row.TryGetValue("offers", out object offersRow) && offersRow != null) result.Offers = RunOfferRules.Parse(NpcWorldJson.Object(offersRow));
        if (row.TryGetValue("classBase", out object baseRow) && baseRow != null)
            result.ClassBase = NpcWorldJson.Object(baseRow).Where(p => p.Key != "about")
                .ToDictionary(p => p.Key, p => RunClassBase.Parse(NpcWorldJson.Object(p.Value), "archetypes.classBase." + p.Key), StringComparer.Ordinal);
        if (row.TryGetValue("needs", out object needsRow) && needsRow != null) result.Needs = RunOfferNeeds.Parse(NpcWorldJson.Object(needsRow));
        if (result.Keys.SelectMany(k => k.Support.Rules).Concat(result.BoardClear?.Rules ?? new RunCardRule[0]).Concat(result.MixPrefer?.Rules ?? new RunCardRule[0])
            .Concat(result.ClassBase.Values.SelectMany(b => b.Match.Rules)).Any(r => r.Min > 1))
            throw new InvalidDataException("archetypes: \"min\" is a key rule's.");
        return result;
    }

    // Whether the card clears a board (boardClear's rules); false while there are none.
    public bool IsBoardClear(IRunAffixCards cards, string card) => BoardClear != null && BoardClear.Matches(this, cards, card, null, null);

    // Whether an offer to this deck after `beaten` bosses calls for a board clear: boardClear is on, the player has beaten its
    // afterRound bosses, and no deck card is one.
    public bool WantsBoardClear(IReadOnlyList<string> deck, IRunAffixCards cards, int beaten) =>
        BoardClear != null && beaten >= BoardClearAfter && !(deck ?? new string[0]).Any(card => IsBoardClear(cards, card));

    // The card type a deck lacks (typeMix): "SPELL" for a deck of MixMinDeck cards or more with less than MixShare percent spells,
    // "MINION" for one with less than MixShare percent minions; null when typeMix is off or the deck lacks neither.
    public string LackingType(IReadOnlyList<string> deck, IRunAffixCards cards)
    {
        if (MixMinDeck <= 0 || cards == null || deck == null || deck.Count < MixMinDeck) return null;
        int spells = deck.Count(card => cards.TypeOf(card) == "SPELL"), minions = deck.Count(card => cards.TypeOf(card) == "MINION");
        if (spells * 100 < MixShare * deck.Count) return "SPELL";
        if (minions * 100 < MixShare * deck.Count) return "MINION";
        return null;
    }

    // What the deck is building: its tags' strength, its archetypes, the key cards it holds and the ones its cards call for.
    // cards (and names) answer the rules that read a card's text, name, keyword, type or cost; without them those rules match
    // nothing and only ids and tags count.
    // remix 8.48 (the user: no plate in the opening draft; PLACAS-ARQUETIPO: "si nada la empujó, el arquetipo que más cartas
    // comparte con tu mazo"): a card nothing leaned shows its own strongest real archetype tag, a tribe (by race), a mechanic or a
    // remix tag, never a weight-0 generic one (spell, battlecry). Empty: none. remix 8.63 (the user: two Big cards, and the next
    // Big ones were offered as "Elemental" and "Beast"): the one the deck has most of first (cards x weight), then the heaviest.
    // remix 8.64 (the user: "Merithra is Big more than anything, the resurrecting is secondary"): a tie goes to the one the class
    // plays most (`played`: its own cards of the tag), no longer to the alphabet (Voidlord was "Deathrattle" before "Demon").
    public IReadOnlyList<string> OwnArchetypes(string card, IReadOnlyList<string> deck, Func<string, int> played = null)
    {
        if (card == null) return new string[0];
        deck = deck ?? new string[0];
        return TagsOf(card).Where(t => WeightOf(t) > 0).Distinct(StringComparer.Ordinal)
            // remix 8.71: a Quest is a Quest first, whatever its reward is (Corrupt the Waters gives a Hero Power, and asks for none).
            .OrderByDescending(t => courseOf.TryGetValue(card, out var keys) && keys.Any(key => key.Course == t)).ThenByDescending(t => DeckCount(deck, t) * WeightOf(t)).ThenByDescending(WeightOf).ThenByDescending(t => played?.Invoke(t) ?? 0).ThenBy(t => t, StringComparer.Ordinal).ToList();
    }

    // Deck cards (copies count) that carry the tag.
    public int DeckCount(IReadOnlyList<string> deck, string tag) => tag == null || deck == null ? 0 : deck.Count(c => TagsOf(c).Contains(tag));

    // The strength from which the tag is an archetype of the deck: its own threshold ("tagMinStrength"), else MinStrength.
    public int MinStrengthOf(string tag) => tag != null && TagMinStrength.TryGetValue(tag, out int min) ? min : MinStrength;

    public RunDeckProfile Profile(IReadOnlyList<string> deck, IRunAffixCards cards)
    {
        deck = deck ?? new string[0];
        var profile = new RunDeckProfile(this, cards, deck);
        foreach (string card in deck)
            foreach (string tag in TagsOf(card))
            {
                int weight = WeightOf(tag);
                if (weight <= 0) continue;
                profile.Strength.TryGetValue(tag, out int strength);
                profile.Strength[tag] = strength + weight;
                profile.Count.TryGetValue(tag, out int count);
                profile.Count[tag] = count + 1;
            }
        // A course is as strong as what the deck took for it since its key card: taken first, it leads whatever else those cards are;
        // taken late, it does not turn a deck of Elementals into one of Battlecries. Without its key card it is nothing.
        foreach (string tag in Courses)
        {
            int keys = deck.Count(card => card != null && courseOf.TryGetValue(card, out var mine) && mine.Any(key => key.Course == tag));
            profile.Strength.Remove(tag);
            profile.Count.Remove(tag);
            if (keys == 0) continue;
            profile.Count[tag] = CourseCount(deck, tag, cards);
            int first = Enumerable.Range(0, deck.Count).First(i => deck[i] != null && courseOf.TryGetValue(deck[i], out var mine) && mine.Any(key => key.Course == tag));
            profile.Strength[tag] = WeightOf(tag) * (1 + deck.Skip(first + 1).Count(card => card != null && IsOf(card, tag, deck, cards)));
        }
        profile.Active.AddRange(profile.Strength.Where(p => p.Value >= MinStrengthOf(p.Key)).OrderByDescending(p => p.Value)
            .ThenByDescending(p => IsCourse(p.Key)).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key));
        profile.Dominant = profile.Active.FirstOrDefault();
        foreach (RunKeyCard key in KeysOf(deck))
        {
            var holders = key.Key.Holders(this, cards, deck);
            if (holders.Count > 0)
            {
                // ownTags: the key cards' own archetype tags (never a broad one, never one the key rules name).
                var own = new HashSet<string>((key.Course != null ? new List<string>() : holders).SelectMany(TagsOf).Where(t => WeightOf(t) >= 2 && !key.Key.NamesTag(t)), StringComparer.Ordinal);
                profile.Held.Add(new RunHeldKey { Key = key, Cards = holders, OwnTags = own });
                continue;
            }
            // A Quest does not weigh more for the cards it would ask for: RunEngine.SteerQuest shows it once (RunKeyCard.Calls).
            if (key.Course != null) continue;
            int supporting = deck.Count(card => key.Support.Matches(this, cards, card, deck, null));
            if (key.Needed && supporting > 0) profile.Needed.Add(key);
            if (!key.Broad && supporting >= ReverseCards) profile.Wanted.Add(new KeyValuePair<RunKeyCard, int>(key, supporting));
        }
        return profile;
    }
}

// A key card ("carta eje") and what it pushes: "id", "name" (as the user reads it), "key" and "support" rules (RunCardMatch).
public sealed class RunKeyCard
{
    public string Id, Name;
    public RunCardMatch Key, Support;
    // remix 8.53: it only weighs (RunArchetypes.TagStep): it steers no offer and calls for no key card.
    public bool WeighOnly;
    // remix 8.62: its support does next to nothing without it (an Invoke card without Galakrond): from the first such card in the
    // deck, the offers show the key card until it is taken or passed over for good (RunEngine.SteerNeeded).
    public bool Needed;
    // remix 8.68 (the user: "Big depends a lot on having cards that work with Big"): how many cards of its support the deck wants for
    // each 100 of its key cards, one at least ("ratio"; 0: one is enough).
    public int Ratio;

    // remix 8.71: the tag this key card is a course of ("quest"): the cards of it are the ones the key card asks for (RunArchetypes.IsOf).
    public string Course;
    // remix 9.01 (the user: "if I look for Reborn, Reborn, Reborn as a Paladin, the Reborn Quest should come"): how many deck cards it
    // asks for call it, shown once as an option (RunEngine.SteerQuest); 0: none do (any deck would meet it, or it asks for no card).
    public int Calls;
    // The cards it was asked about already: an offer asks about the whole pool many times (a course's support reads no deck).
    internal readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> Fed = new System.Collections.Concurrent.ConcurrentDictionary<string, bool>(StringComparer.Ordinal);

    // It leans the draw but is no archetype of its own (RunCardMatch.Broad).
    public bool Broad => WeighOnly || Support.Broad;

    private static readonly string[] Fields = { "id", "name", "push", "key", "support", "weighOnly", "needed", "ratio", "course", "calls" };

    internal static RunKeyCard Parse(IDictionary<string, object> row)
    {
        string id = NpcWorldJson.Text(row, "id");
        if (string.IsNullOrEmpty(id)) throw new InvalidDataException("archetypes.keys: every key card needs an id.");
        string unknown = row.Keys.FirstOrDefault(f => !Fields.Contains(f));
        if (unknown != null) throw new InvalidDataException("archetypes.keys." + id + ": unknown key \"" + unknown + "\"");
        var key = new RunKeyCard {
            Id = id, Name = row.ContainsKey("name") ? NpcWorldJson.Text(row, "name") : id,
            Key = RunCardMatch.Parse(row.TryGetValue("key", out object k) ? k : null, "archetypes.keys." + id + ".key"),
            Support = RunCardMatch.Parse(row.TryGetValue("support", out object s) ? s : null, "archetypes.keys." + id + ".support"),
            WeighOnly = NpcWorldJson.Boolean(row, "weighOnly", false), Needed = NpcWorldJson.Boolean(row, "needed", false),
            Course = row.ContainsKey("course") ? NpcWorldJson.Text(row, "course") : null,
            Calls = row.ContainsKey("calls") ? RunRemixOptions.Int(row, "calls", 1, 30, "archetypes.keys." + id) : 0,
            Ratio = row.ContainsKey("ratio") ? RunRemixOptions.Int(row, "ratio", 0, 500, "archetypes.keys." + id) : 0,
        };
        if (key.Key.Rules.Any(r => r.Fresh || r.OwnTags)) throw new InvalidDataException("archetypes.keys." + id + ".key: \"fresh\" and \"ownTags\" are support rules.");
        if (key.Calls > 0 && key.Course == null) throw new InvalidDataException("archetypes.keys." + id + ": \"calls\" is a course's.");
        if (key.Course != null && (key.Key.Rules.Any(r => r.Cards.Count == 0) || key.Support.Rules.Any(r => r.Fresh || r.OwnTags)))
            throw new InvalidDataException("archetypes.keys." + id + ": a \"course\" names its cards, and its support reads no deck.");
        return key;
    }
}

// One or more rules (RunCardRule); a card matches when one of them does.
// remix 8.89: one class's row of "classBase" (RunArchetypes.ClassBase).
public sealed class RunClassBase
{
    public int Until;
    public IReadOnlyList<int> Chance = new int[0];
    public RunCardMatch Match;

    private static readonly string[] Fields = { "until", "chance", "match" };

    internal static RunClassBase Parse(IDictionary<string, object> row, string what)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Fields.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        var made = new RunClassBase { Until = RunRemixOptions.Int(row, "until", 1, 30, what), Match = RunCardMatch.Parse(row.TryGetValue("match", out object m) ? m : null, what + ".match"),
            Chance = NpcWorldJson.List(row, "chance").Cast<object>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToList() };
        if (made.Chance.Count == 0 || made.Chance.Any(c => c < 0 || c > 100)) throw new InvalidDataException(what + ".chance must list percents from 0 to 100.");
        if (made.Match.Rules.Any(r => r.Fresh || r.OwnTags)) throw new InvalidDataException(what + ".match: \"fresh\" and \"ownTags\" are support rules.");
        return made;
    }

    public bool IsBase(RunArchetypes rules, IRunAffixCards cards, string card) => Match.Matches(rules, cards, card, null, null);

    // The percent of this deck's offers that show one: 0 once it holds enough.
    public int ChanceFor(RunArchetypes rules, IRunAffixCards cards, IReadOnlyList<string> deck, int beaten) =>
        (deck ?? new string[0]).Count(card => IsBase(rules, cards, card)) >= Until ? 0 : Chance[Math.Min(Math.Max(beaten, 0), Chance.Count - 1)];
}

public sealed class RunCardMatch
{
    public IReadOnlyList<RunCardRule> Rules = new RunCardRule[0];

    // A broad support (a card the deck does not hold, a cost parity) leans the draw but is no archetype of its own: it never
    // counts against the offer's variety (RunEngine.Steer) nor calls for its key card.
    public bool Broad => Rules.Count > 0 && Rules.All(r => r.Fresh || r.Parity != null);

    public bool NamesTag(string tag) => Rules.Any(r => r.Tags.Contains(tag));

    public bool Matches(RunArchetypes archetypes, IRunAffixCards cards, string card, IReadOnlyCollection<string> deck, IReadOnlyCollection<string> ownTags) =>
        card != null && Rules.Any(r => r.Min <= 1 && r.Matches(archetypes, cards, card, deck, ownTags));

    // remix 8.53: the deck's cards these key rules take, each id once, in deck order: a rule with a "min" only when the deck holds
    // that many cards of it. (Matches, about a single card, is false for such a rule.)
    internal List<string> Holders(RunArchetypes archetypes, IRunAffixCards cards, IReadOnlyList<string> deck)
    {
        var held = new HashSet<string>(StringComparer.Ordinal);
        foreach (RunCardRule rule in Rules)
        {
            var mine = deck.Where(card => card != null && rule.Matches(archetypes, cards, card, deck, null)).ToList();
            if (mine.Count >= rule.Min) held.UnionWith(mine);
        }
        return deck.Where(held.Contains).Distinct(StringComparer.Ordinal).ToList();
    }

    internal static RunCardMatch Parse(object value, string what)
    {
        if (value == null) throw new InvalidDataException(what + " is missing.");
        var items = value is System.Collections.IList list ? list.Cast<object>().ToList() : new List<object> { value };
        var rules = items.Select(item => RunCardRule.Parse(NpcWorldJson.Object(item), what)).ToList();
        if (rules.Count == 0) throw new InvalidDataException(what + " has no rule.");
        return new RunCardMatch { Rules = rules };
    }
}

public sealed class RunCardRule
{
    public IReadOnlyList<string> Cards = new string[0], Tags = new string[0];
    public Regex Text, Name;
    public string Keyword, Type, Parity;
    public IReadOnlyList<int> Costs = new int[0];
    public bool Fresh, OwnTags;
    // Key rules only (RunCardMatch.Holders): how many deck cards of the rule it takes.
    public int Min = 1;

    private static readonly string[] Fields = { "min", "cards", "tags", "text", "name", "keyword", "type", "costs", "parity", "fresh", "ownTags" };
    private static readonly Regex Markup = new Regex("<[^>]*>|[\\[\\]$#@_]");

    internal static RunCardRule Parse(IDictionary<string, object> row, string what)
    {
        string unknown = row.Keys.FirstOrDefault(k => !Fields.Contains(k));
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        Regex Pattern(string key)
        {
            if (!row.ContainsKey(key)) return null;
            try { return new Regex(NpcWorldJson.Text(row, key), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant); }
            catch (ArgumentException error) { throw new InvalidDataException(what + "." + key + ": " + error.Message); }
        }
        var rule = new RunCardRule {
            Cards = NpcWorldJson.Strings(row, "cards"), Tags = NpcWorldJson.Strings(row, "tags"), Text = Pattern("text"), Name = Pattern("name"),
            Keyword = row.ContainsKey("keyword") ? NpcWorldJson.Text(row, "keyword") : null,
            Type = row.ContainsKey("type") ? NpcWorldJson.Text(row, "type") : null,
            Parity = row.ContainsKey("parity") ? NpcWorldJson.Text(row, "parity") : null,
            Costs = NpcWorldJson.List(row, "costs", false).Cast<object>().Select(v => Convert.ToInt32(v, System.Globalization.CultureInfo.InvariantCulture)).ToList(),
            Fresh = NpcWorldJson.Boolean(row, "fresh", false), OwnTags = NpcWorldJson.Boolean(row, "ownTags", false),
            Min = row.ContainsKey("min") ? RunRemixOptions.Int(row, "min", 1, 30, what) : 1,
        };
        if (rule.Keyword != null && rule.Keyword != "battlecry" && rule.Keyword != "deathrattle")
            throw new InvalidDataException(what + ".keyword must be battlecry or deathrattle: " + rule.Keyword);
        if (rule.Type != null && !RunAffixRules.Types.Contains(rule.Type)) throw new InvalidDataException(what + ".type must be MINION, WEAPON or SPELL: " + rule.Type);
        if (rule.Parity != null && rule.Parity != "even" && rule.Parity != "odd") throw new InvalidDataException(what + ".parity must be even or odd: " + rule.Parity);
        if (rule.Cards.Count == 0 && rule.Tags.Count == 0 && rule.Text == null && rule.Name == null && rule.Keyword == null && rule.Type == null
            && rule.Parity == null && rule.Costs.Count == 0 && !rule.Fresh && !rule.OwnTags)
            throw new InvalidDataException(what + ": a rule needs at least one field.");
        return rule;
    }

    // Every field the rule gives holds for the card. A field the card answers cannot give (no card answers: text, name, keyword,
    // type, cost) does not hold.
    public bool Matches(RunArchetypes archetypes, IRunAffixCards cards, string card, IReadOnlyCollection<string> deck, IReadOnlyCollection<string> ownTags)
    {
        if (Cards.Count > 0 && !Cards.Contains(card)) return false;
        var tags = archetypes.TagsOf(card);
        if (Tags.Count > 0 && !Tags.Any(tags.Contains)) return false;
        if (OwnTags && (ownTags == null || !tags.Any(ownTags.Contains))) return false;
        if (Fresh && deck != null && deck.Contains(card)) return false;
        if (Text != null && !Text.IsMatch(Markup.Replace(cards?.TextOf(card) ?? "", " "))) return false;
        if (Name != null && !Name.IsMatch((cards as IRunCardNames)?.NameOf(card) ?? "")) return false;
        if (Type != null && cards?.TypeOf(card) != Type) return false;
        if (Keyword != null && !(tags.Contains(Keyword) || cards != null
            && cards.Native(card).Contains(Keyword == "battlecry" ? "battlecry-discover" : "deathrattle-copy"))) return false;
        if (Parity != null || Costs.Count > 0)
        {
            if (cards == null || cards.TypeOf(card) == null) return false;
            int cost = cards.CostOf(card);
            if (Parity != null && cost % 2 != (Parity == "even" ? 0 : 1)) return false;
            if (Costs.Count > 0 && !Costs.Contains(cost)) return false;
        }
        return true;
    }
}

// The card's English name (archetype rules by name: RunCardRule.Name). Apart from IRunAffixCards, as IRunCardRarity is.
public interface IRunCardNames
{
    string NameOf(string cardId);
}

// A key card the deck holds: which of its cards are key cards, and their own tags (RunCardRule.OwnTags).
public sealed class RunHeldKey
{
    public RunKeyCard Key;
    public IReadOnlyList<string> Cards;
    public IReadOnlyCollection<string> OwnTags;
}

// What the deck is building (RunArchetypes.Profile) and how much each card weighs in its offers.
public sealed class RunDeckProfile
{
    private readonly RunArchetypes archetypes;
    private readonly IRunAffixCards cards;
    private readonly IReadOnlyList<string> deck;
    private readonly Dictionary<string, int> bonuses = new Dictionary<string, int>(StringComparer.Ordinal);

    // Tag -> deck cards of it x its weight; the tags at MinStrength or more, strongest first; the strongest of them.
    public readonly Dictionary<string, int> Strength = new Dictionary<string, int>(StringComparer.Ordinal);
    // Tag -> deck cards of it (copies count; the tags that weigh, as Strength counts them).
    public readonly Dictionary<string, int> Count = new Dictionary<string, int>(StringComparer.Ordinal);
    public readonly List<string> Active = new List<string>();
    public string Dominant;
    // The key cards the deck holds; the ones it does not hold but whose support it holds (key -> supporting deck cards).
    public readonly List<RunHeldKey> Held = new List<RunHeldKey>();
    public readonly List<KeyValuePair<RunKeyCard, int>> Wanted = new List<KeyValuePair<RunKeyCard, int>>();

    // remix 8.62: the key cards the deck lacks and has a card for already (RunKeyCard.Needed).
    public readonly List<RunKeyCard> Needed = new List<RunKeyCard>();

    internal RunDeckProfile(RunArchetypes archetypes, IRunAffixCards cards, IReadOnlyList<string> deck)
    {
        this.archetypes = archetypes; this.cards = cards; this.deck = deck;
    }

    // remix 8.59: forgets the key cards and tags the offers no longer lean to (RunEngine.OfferProfile). Before anything is weighed.
    internal void Cool(Func<RunKeyCard, bool> key, ICollection<string> tags)
    {
        Held.RemoveAll(h => key(h.Key));
        Active.RemoveAll(tags.Contains);
        foreach (string tag in tags) Strength.Remove(tag);
        Dominant = Active.FirstOrDefault();
        bonuses.Clear();
    }

    // remix 8.63: forgets the archetypes the run's class does not play (RunEngine.Follows), with the key cards that push or call for
    // only those. A key card its cards cannot do without (RunKeyCard.Needed) stays.
    internal void Leave(Func<string, bool> follows)
    {
        bool None(RunCardMatch match)
        {
            var tags = match.Rules.SelectMany(r => r.Tags).Where(tag => archetypes.WeightOf(tag) > 0).ToList();
            return tags.Count > 0 && !tags.Any(follows);
        }
        bool Away(RunKeyCard key) => key.Course == null && None(key.Key) || key.Course == null && None(key.Support);
        Held.RemoveAll(h => Away(h.Key));
        Wanted.RemoveAll(w => !w.Key.Needed && Away(w.Key));
        Active.RemoveAll(tag => !follows(tag));
        foreach (string tag in Strength.Keys.Where(tag => !follows(tag)).ToList()) Strength.Remove(tag);
        Dominant = Active.FirstOrDefault();
        bonuses.Clear();
    }

    // Nothing to lean toward: the offers draw as before.
    public bool IsEmpty => Active.Count == 0 && Held.Count == 0 && Wanted.Count == 0 && Needed.Count == 0;

    // Whether the card supports a key card the deck holds (narrow: not a broad support such as Reno's no-duplicates).
    public bool Supports(RunHeldKey held, string card) => held.Key.Course != null ? archetypes.Feeds(held.Key, card, cards) : held.Key.Support.Matches(archetypes, cards, card, deck, held.OwnTags);

    // remix 8.68: how many cards of the key's support are still missing for the deck's key cards (RunKeyCard.Ratio;
    // before the deck has a course, one is enough).
    public int Missing(RunHeldKey held, IEnumerable<string> shown) =>
        Math.Max(1, Active.Count == 0 ? 0 : deck.Count(card => held.Cards.Contains(card)) * held.Key.Ratio / 100) - deck.Concat(shown).Count(card => Supports(held, card));

    // Whether the card is the key card.
    public bool Is(RunKeyCard key, string card) => key.Key.Matches(archetypes, cards, card, deck, null);

    public bool Supports(string card, bool narrowOnly = false) =>
        Held.Any(h => (!narrowOnly || !h.Key.Broad) && Supports(h, card));

    // remix 8.53: whether the card is of one of the deck's active archetypes: it has the tag, or it supports a held key card that
    // pushes that tag (what Evolve wants: minions that leave several bodies).
    public bool InActiveArchetype(string card) => Of(card, Active);

    // remix 8.56: the same for the archetype the deck builds most alone.
    public bool InDominantArchetype(string card) => Dominant != null && Of(card, new[] { Dominant });

    // Whether the card is of the tag, or of the deck's course of that name (RunArchetypes.IsOf).
    public bool IsOf(string card, string tag) => archetypes.IsOf(card, tag, deck, cards);

    private bool Of(string card, IReadOnlyCollection<string> active)
    {
        return active.Any(tag => IsOf(card, tag)) || Held.Any(h => !h.Key.Broad && active.Any(h.Key.Support.NamesTag) && Supports(h, card));
    }

    // Whether the card is of what the deck builds most: its strongest tag, or the narrow support of a key card it holds. An offer
    // keeps one option that is not (RunEngine.Steer).
    public bool OnArchetype(string card) =>
        Dominant != null && IsOf(card, Dominant) || Supports(card, narrowOnly: true);

    // What the card weighs on top of RunArchetypes.Base: the most of its archetype tags' bonus (TagStep per MinStrength of the
    // tag's strength, at most TagBonus), SupportBonus when it supports a held key card (a broad support: TagStep, and a card the
    // deck holds weighs Base less), KeyBonus or SupportBonus when it is a key card the deck's cards call for.
    // remix 8.53: and TagStep when only a key card that weighs (RunKeyCard.WeighOnly) wants it.
    public int Bonus(string card)
    {
        int bonus = FitBonus(card);
        return bonus >= 0 && bonus < RunArchetypes.TagStep && card != null && Held.Any(h => h.Key.WeighOnly && Supports(h, card)) ? RunArchetypes.TagStep : bonus;
    }

    // Whether the card fits what the deck builds: one of its archetypes, or what its key cards want or call for. A key card that
    // only weighs does not count (remix 8.53: every spell would "fit" a deck with one Mana Wyrm).
    public bool Fits(string card) => FitBonus(card) > 0;

    private int FitBonus(string card)
    {
        if (card == null) return 0;
        if (bonuses.TryGetValue(card, out int cached)) return cached;
        int bonus = 0;
        foreach (string tag in archetypes.TagsOf(card).Where(t => !archetypes.IsCourse(t))) bonus = Math.Max(bonus, TagBonus(tag));
        foreach (RunHeldKey held in Held.Where(h => !h.Key.WeighOnly))
        {
            if (Supports(held, card)) bonus = Math.Max(bonus, held.Key.Broad ? RunArchetypes.TagStep : RunArchetypes.SupportBonus);
            else if (held.Key.Support.Rules.Any(r => r.Fresh)) bonus = Math.Min(bonus, 1 - RunArchetypes.Base);
        }
        foreach (var wanted in Wanted)
            if (wanted.Key.Key.Matches(archetypes, cards, card, deck, null))
                bonus = Math.Max(bonus, wanted.Value >= 2 * RunArchetypes.ReverseCards ? RunArchetypes.SupportBonus : RunArchetypes.KeyBonus);
        bonuses[card] = bonus;
        return bonus;
    }

    // What the card weighs in an offer's draw: Base and its Bonus, over one plus the copies of it the deck already holds.
    // remix 8.37: one key card or support weighed so much that it came back offer after offer (five Burrow Busters in an
    // Excavate deck); now the deck still leans to its archetype, with different cards of it.
    public int Weight(string card) => Math.Max(1, Math.Max(1, RunArchetypes.Base + Bonus(card)) / (1 + Copies(card)));

    // The copies of the card the deck holds.
    public int Copies(string card)
    {
        if (card == null) return 0;
        if (copies == null)
        {
            copies = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (string held in deck) if (held != null) copies[held] = copies.TryGetValue(held, out int n) ? n + 1 : 1;
        }
        return copies.TryGetValue(card, out int count) ? count : 0;
    }

    private Dictionary<string, int> copies;

    // What a tag of the deck's archetypes gives a card of it: TagStep per MinStrength of its strength, at most TagBonus; 0 below
    // MinStrength.
    private int TagBonus(string tag) => tag != null && Strength.TryGetValue(tag, out int strength) && strength >= archetypes.MinStrengthOf(tag)
        ? Math.Min(RunArchetypes.TagBonus, RunArchetypes.TagStep * strength / archetypes.MinStrengthOf(tag)) : 0;

    // remix 8.34 (the user, 8.33: the offers leaned to healing and the plate said "Deathrattle (1)"): the card's archetype tags
    // that lean the offers toward it, the one that leans it most first, as Bonus weighs them: a tag a held key card's narrow
    // support asks for (the key card's own tags, its support rules' tags) SupportBonus; a tag a wanted key card's rules name,
    // KeyBonus or SupportBonus; a tag of the deck's archetypes its TagBonus. Ties: the stronger in the deck, then by name. What
    // leans the card through no tag of its own (a rule by cost or name; Reno's no-duplicates) is not listed. remix 8.47 (the
    // user: no plate under any offer of a deck of eight Starship pieces): a card a held key card's narrow support takes by its
    // text or name, with none of the tags that support names, leans on those tags (the ones that weigh): a Starship piece the
    // curation tagged only "battlecry" is still "Starship", as the draw already weighs it. The plate under an offered card shows
    // the first (RunArchetypePlates.Plate). remix 8.64: between two as strong in the deck, the one the class plays most (Played).
    public Func<string, int> Played;
    public List<string> LeaningTags(string card)
    {
        var lean = new Dictionary<string, int>(StringComparer.Ordinal);
        if (card == null) return new List<string>();
        var tags = archetypes.TagsOf(card);
        void Lean(string tag, int bonus) { if (bonus > 0 && (!lean.TryGetValue(tag, out int was) || bonus > was)) lean[tag] = bonus; }
        foreach (string tag in tags) Lean(tag, TagBonus(tag));
        foreach (RunHeldKey held in Held)
            if (!held.Key.Broad && Supports(held, card))
            {
                // remix 8.71: what a Quest asks for says so ("Quest (3)"), after the name of what was asked (a Murloc).
                if (held.Key.Course != null)
                {
                    foreach (string tag in tags.Where(held.Key.Support.NamesTag)) if (archetypes.WeightOf(tag) > 0) Lean(tag, RunArchetypes.SupportBonus);
                    Lean(held.Key.Course, RunArchetypes.SupportBonus - 1);
                    continue;
                }
                // remix 8.63 (the user: "Nithogg is a Dragon's card when you come with Dragons and an Evolve card when you come with
                // Evolve"): a card the key card's archetype wants without being of it is named after that archetype, not after
                // the tag it was wanted for (Evolve's tokens). With no such name, as before.
                var named = NamedTags(held.Key.Key).ToList();
                if (named.Count > 0 && !tags.Any(tag => named.Contains(tag) || held.OwnTags.Contains(tag)))
                {
                    string most = named.OrderByDescending(tag => Strength.TryGetValue(tag, out int s) ? s : 0).First();
                    if (Strength.ContainsKey(most)) { Lean(most, RunArchetypes.SupportBonus); continue; }
                }
                foreach (string tag in tags)
                    if (held.OwnTags.Contains(tag) || held.Key.Support.NamesTag(tag)) Lean(tag, RunArchetypes.SupportBonus);
                if (!tags.Any(held.Key.Support.NamesTag))
                    foreach (string tag in NamedTags(held.Key.Support)) Lean(tag, RunArchetypes.SupportBonus);
            }
        foreach (var wanted in Wanted)
            if (wanted.Key.Key.Matches(archetypes, cards, card, deck, null))
                foreach (string tag in tags)
                    if (wanted.Key.Key.NamesTag(tag))
                        Lean(tag, wanted.Value >= 2 * RunArchetypes.ReverseCards ? RunArchetypes.SupportBonus : RunArchetypes.KeyBonus);
        // remix 8.64: what the deck has most of, before what weighs most in the draw: four Deathrattles and two Demons, one of them a
        // card that rewards Demons, are a Deathrattle deck.
        return lean.OrderByDescending(p => Strength.TryGetValue(p.Key, out int s) ? s : 0).ThenByDescending(p => p.Value)
            .ThenByDescending(p => Played?.Invoke(p.Key) ?? 0).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Key).ToList();
    }

    // The tags a key card's rules name that weigh (RunArchetypes.WeightOf), in the rules' order.
    private IEnumerable<string> NamedTags(RunCardMatch match) =>
        match.Rules.SelectMany(r => r.Tags).Where(t => archetypes.WeightOf(t) > 0).Distinct(StringComparer.Ordinal);

    // remix 8.47: the number a plate shows for a tag (RunArchetypePlates.Plate): the deck cards of it (Count); for a tag no deck
    // card carries, the deck cards a held key card naming it holds or supports (eight untagged Starship pieces: "Starship (8)").
    public int CountOf(string tag)
    {
        if (tag == null) return 0;
        if (Count.TryGetValue(tag, out int count) && count > 0) return count;
        int most = 0;
        foreach (RunHeldKey held in Held)
        {
            if (held.Key.Broad || !held.Key.Support.NamesTag(tag) && !held.Key.Key.NamesTag(tag)) continue;
            most = Math.Max(most, deck.Count(card => card != null && (held.Cards.Contains(card) || Supports(held, card))));
        }
        return most;
    }
}
