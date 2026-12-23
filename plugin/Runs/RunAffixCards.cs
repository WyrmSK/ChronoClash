#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// The engine's answers for run affixes (SabberStoneCore.Actions.RunAffixes), and the run deck as the engine plays it: every
// copy of an affixed card id is the one variant card. Builds against a prebuilt engine have no affixes.
public sealed class RunAffixCards : IRunAffixCards, IRunCardClasses, IRunClassMechanics, IRunCardRarity, IRunCardDeckClass, IRunCardNames, IRunHeroPowers, IRunCardCompanions
{
    public static readonly RunAffixCards Engine = new RunAffixCards();

    private static EngineCard Find(string id)
    {
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    public string TypeOf(string cardId)
    {
        EngineCard card = Find(cardId);
        if (card == null) return null;
        switch (card.Type)
        {
            case CardType.MINION: return "MINION";
            case CardType.WEAPON: return "WEAPON";
            case CardType.SPELL: return "SPELL";
            default: return null;
        }
    }

    public bool Knows(string affix) => RunAffixes.Known.Contains(affix);

    public bool CanTake(string cardId, IReadOnlyCollection<string> held, string affix)
    {
        EngineCard card = Find(cardId);
        return card != null && RunAffixes.CanTake(card, held, affix);
    }

    public IReadOnlyCollection<string> Native(string cardId)
    {
        EngineCard card = Find(cardId);
        return card == null ? (IReadOnlyCollection<string>)new string[0] : RunAffixes.Native(card).ToList();
    }

    public int CostOf(string cardId) => Find(cardId)?.Cost ?? 0;

    public IReadOnlyList<string> CompanionsOf(string cardId) => FabledRules.Bundle(cardId);

    public string TextOf(string cardId) => Find(cardId)?.Text;

    // remix 8.46 (the user, 8.39: Aegis of Light in a Warrior offer, its Imbue did nothing): whether the card's key part works for a
    // hero of the class, for the offers' cards of other classes (RunEngine.OtherClassPool). Not an Imbue card (ImbueRules.IsConsumer)
    // for a class with no Imbue Blessing (ImbueRules.Blessing: Warrior, Warlock, Demon Hunter); not a card that spends or counts
    // Corpses away from the Death Knight, the one class the client shows them for; not a card that names another class's basic
    // Hero Power (Steady Shot, Life Tap...). An unknown card or class: true (OtherClassPool's other rules decide).
    public bool WorksForClass(string cardId, string cls)
    {
        EngineCard card = Find(cardId);
        if (card == null || !Enum.TryParse(cls, out CardClass heroClass)) return true;
        if (ImbueRules.IsConsumer(card) && ImbueRules.Blessing(heroClass) == null) return false;
        string text = card.Text ?? "";
        if (heroClass != CardClass.DEATHKNIGHT && CorpseText.IsMatch(text)) return false;
        foreach (var power in BasicPowers)
            if (power.Key != heroClass && power.Value.IsMatch(text)) return false;
        return true;
    }

    private static readonly System.Text.RegularExpressions.Regex CorpseText = new System.Text.RegularExpressions.Regex(@"\bCorpses?\b");
    private static readonly Dictionary<CardClass, string> BasicPowerNames = new Dictionary<CardClass, string> {
        { CardClass.HUNTER, "Steady Shot" }, { CardClass.MAGE, "Fireblast" }, { CardClass.WARLOCK, "Life Tap" }, { CardClass.SHAMAN, "Totemic Call" },
        { CardClass.DRUID, "Shapeshift" }, { CardClass.ROGUE, "Dagger Mastery" }, { CardClass.WARRIOR, "Armor Up!" }, { CardClass.PALADIN, "Reinforce" },
        { CardClass.PRIEST, "Lesser Heal" }, { CardClass.DEMONHUNTER, "Demon Claws" }, { CardClass.DEATHKNIGHT, "Ghoul Charge" } };
    private static readonly KeyValuePair<CardClass, System.Text.RegularExpressions.Regex>[] BasicPowers = BasicPowerNames
        .Select(p => new KeyValuePair<CardClass, System.Text.RegularExpressions.Regex>(p.Key,
            new System.Text.RegularExpressions.Regex(@"\b" + System.Text.RegularExpressions.Regex.Escape(p.Value) + @"(?!\w)"))).ToArray();

    public string ClassOf(string cardId) => Find(cardId)?.Class.ToString();

    // A Fabled card's companion has no rarity of its own in the card data; it is as legendary as the card that brings it, so the run never
    // duplicates it nor trades it for a "better" common.
    public string RarityOf(string cardId) => FabledRules.IsCompanion(cardId) ? "LEGENDARY" : Find(cardId)?.Rarity.ToString();

    // remix 8.31: archetype rules by name (RunCardRule.Name).
    public string NameOf(string cardId) => Find(cardId)?.Name;

    // remix 8.37: the Hero Power a hero card comes with (its HERO_POWER tag, as Controller.AddHeroAndPower reads it), for the
    // camp's discount (RunEngine.HeroPowerCost).
    public string HeroPowerOf(string heroCardId)
    {
        EngineCard hero = Find(heroCardId);
        int asset = hero == null ? 0 : hero[GameTag.HERO_POWER];
        if (asset <= 0) return null;
        try { return EngineCards.FromAssetId(asset)?.Id; }
        catch (KeyNotFoundException) { return null; }
    }

    // remix 8.19: the engine's own rule (CardClassRules.IsFromAnotherClass), so the black market's cards are the ones the fight
    // counts as from another class.
    public bool FromAnotherClass(string cardId, string heroClass)
    {
        EngineCard card = Find(cardId);
        return card != null && Enum.TryParse(heroClass, out CardClass cls) && CardClassRules.IsFromAnotherClass(card, cls);
    }

    // The deck's cards with each affixed id replaced by its variant (one shared variant per id), with what its persistent
    // affixes grew over the run (growth: card id -> affix -> count), and the first golden[id] copies of an id as its golden
    // copy. Every copy of an id holds the same affixes here: the boss's deck, and older callers. A run deck holds them per
    // copy: the overload with one list per position.
    public static List<EngineCard> Deck(IEnumerable<EngineCard> deck, IReadOnlyDictionary<string, IReadOnlyList<string>> affixes,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth = null, IReadOnlyDictionary<string, int> golden = null,
        int goldenBonus = 0, Action<string> warn = null)
    {
        var cards = deck.ToList();
        bool noAffixes = affixes == null || affixes.Count == 0, noGolden = golden == null || golden.Count == 0;
        if (noAffixes && noGolden) return cards;
        var goldenLeft = noGolden ? new Dictionary<string, int>() : golden.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var copyAffixes = new List<IReadOnlyList<string>>();
        var copyGolden = new List<bool>();
        foreach (EngineCard card in cards)
        {
            IReadOnlyList<string> list = null;
            if (!noAffixes) affixes.TryGetValue(card.Id, out list);
            copyAffixes.Add(list);
            bool gold = goldenLeft.TryGetValue(card.Id, out int left) && left > 0;
            if (gold) goldenLeft[card.Id] = left - 1;
            copyGolden.Add(gold);
        }
        return Deck(cards, copyAffixes, copyGolden, growth, goldenBonus, warn);
    }

    // A run boss's cards as the engine plays them: its deck, and in `hand` its extra starting hand (remix 8.19, EncounterSpec.NpcHand;
    // empty for none), every card with the boss's affixes and golden copies. The run drew its golden copies over hand and deck
    // together (RunEngine.BossGolden), so the hand's copies count first. NativeMatch and the run simulator build the boss so.
    public static List<EngineCard> NpcCards(EncounterSpec setup, out List<EngineCard> hand, Action<string> warn = null)
    {
        var own = (setup.NpcHand ?? (IReadOnlyList<string>)new string[0]).Select(EngineCards.FromId).ToList();
        var all = own.Concat(setup.NpcDeck.Select(EngineCards.FromId)).ToList();
        if (setup.NpcHandAffixes != null && own.Count > 0) all = DeckWithHand(all, own.Count, setup, warn);
        else if (setup.NpcAffixes != null || setup.NpcGolden != null) all = Deck(all, setup.NpcAffixes, golden: setup.NpcGolden, warn: warn);
        hand = all.Take(own.Count).ToList();
        return all.Skip(own.Count).ToList();
    }

    // remix 8.23: as Deck, but the first `handCount` cards (the extra hand) take their affixes from setup.NpcHandAffixes where it lists
    // their id (a hand card never holds a cost-lowering affix); the golden copies are still counted over hand and deck together.
    private static List<EngineCard> DeckWithHand(List<EngineCard> cards, int handCount, EncounterSpec setup, Action<string> warn)
    {
        bool noGolden = setup.NpcGolden == null || setup.NpcGolden.Count == 0;
        var goldenLeft = noGolden ? new Dictionary<string, int>() : setup.NpcGolden.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        var copyAffixes = new List<IReadOnlyList<string>>();
        var copyGolden = new List<bool>();
        for (int i = 0; i < cards.Count; i++)
        {
            IReadOnlyList<string> list = null;
            bool own = i < handCount && setup.NpcHandAffixes.TryGetValue(cards[i].Id, out list);
            if (!own && setup.NpcAffixes != null) setup.NpcAffixes.TryGetValue(cards[i].Id, out list);
            copyAffixes.Add(list);
            bool gold = goldenLeft.TryGetValue(cards[i].Id, out int left) && left > 0;
            if (gold) goldenLeft[cards[i].Id] = left - 1;
            copyGolden.Add(gold);
        }
        return Deck(cards, copyAffixes, copyGolden, warn: warn);
    }

    // The run deck as the engine plays it (remix 8.15: affixes per copy). copyAffixes[i]: the affixes of deck[i] (null or empty:
    // none); copyGolden[i]: deck[i] is the golden copy of a triple merge, which plays its affixes in their "+" version
    // (RunAffixes.PlusRules) and then RunAffixes.Golden (a minion, a spell or a weapon; any other card stays as it is). growth:
    // what the persistent affixes grew, by card id. Copies that hold the same affixes share one variant. An affix the card can
    // no longer take (engine data changed since it was won) is dropped, never a reason to refuse the fight. A variant the
    // engine fails to build (Apply throws) fails soft, per copy: its affixes are dropped one at a time from the last until it
    // builds, else it plays as the plain card, and one RUN_AFFIX_FALLBACK line goes to warn. Only this fight's build drops
    // them: the run keeps its affixes.
    public static List<EngineCard> Deck(IReadOnlyList<EngineCard> deck, IReadOnlyList<IReadOnlyList<string>> copyAffixes,
        IReadOnlyList<bool> copyGolden, IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> growth = null,
        int goldenBonus = 0, Action<string> warn = null, bool echoes = false)
    {
        var built = new Dictionary<string, EngineCard>(StringComparer.Ordinal);
        var result = new List<EngineCard>(deck.Count);
        for (int i = 0; i < deck.Count; i++)
        {
            EngineCard card = deck[i];
            IReadOnlyList<string> list = copyAffixes != null && i < copyAffixes.Count ? copyAffixes[i] : null;
            bool gold = copyGolden != null && i < copyGolden.Count && copyGolden[i] && RunAffixes.CanBeGolden(card);
            // remix 8.29, the Echoes set: a card that is not golden plays its Battlecry and Deathrattle affixes in their "+" version.
            bool echo = echoes && !gold && list != null && list.Any(RunAffixes.EchoAffixes.Contains);
            if ((list == null || list.Count == 0) && !gold) { result.Add(card); continue; }
            string key = card.Id + (gold ? "|golden|" : echo ? "|echo|" : "|") + string.Join("+", list ?? (IReadOnlyList<string>)new string[0]);
            if (!built.TryGetValue(key, out EngineCard variant))
            {
                var kept = new List<string>();
                if (list != null)
                    foreach (string affix in list)
                        if (RunAffixes.CanTake(card, kept, affix)) kept.Add(affix);
                IReadOnlyDictionary<string, int> grown = null;
                growth?.TryGetValue(card.Id, out grown);
                variant = SafeApply(card, kept, grown, gold, warn, echo);
                if (gold)
                {
                    try { variant = RunAffixes.Golden(variant, card.Type == CardType.SPELL ? 0 : goldenBonus); }
                    catch (Exception error)
                    {
                        warn?.Invoke("RUN_AFFIX_FALLBACK card=" + card.Id + " golden=" + goldenBonus + " dropped=golden error=" + OneLine(error));
                    }
                }
                built[key] = variant;
            }
            result.Add(variant);
        }
        return result;
    }

    // How a variant is built: RunAffixes.Apply (plus: the "+" versions, for a golden copy). Tests replace it to force a failure.
    internal static Func<EngineCard, IReadOnlyList<string>, IReadOnlyDictionary<string, int>, bool, EngineCard> Apply =
        (card, affixes, grown, plus) => RunAffixes.Apply(card, affixes, grown, plus);

    // The variant with as many of the affixes as build: the whole list, then without the last, and so on; the plain card
    // when none builds. One warning line names what was dropped and the first error.
    private static EngineCard SafeApply(EngineCard card, List<string> affixes, IReadOnlyDictionary<string, int> grown, bool plus, Action<string> warn, bool echo = false)
    {
        Exception first = null;
        for (int count = affixes.Count; count >= 0; count--)
        {
            var tried = affixes.Take(count).ToList();
            try
            {
                EngineCard built = count == 0 ? card : echo ? RunAffixes.Apply(card, tried, grown, false, true) : Apply(card, tried, grown, plus);
                if (first != null)
                    warn?.Invoke("RUN_AFFIX_FALLBACK card=" + card.Id + " affixes=" + string.Join("+", affixes)
                        + " dropped=" + string.Join("+", affixes.Skip(count)) + " error=" + OneLine(first));
                return built;
            }
            catch (Exception error) { if (first == null) first = error; }
        }
        return card;
    }

    private static string OneLine(Exception error) =>
        (error.GetType().Name + ": " + error.Message).Replace('\r', ' ').Replace('\n', ' ');
}
#endif
