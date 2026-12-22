using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// "classMix" (remix 8.17; user: "siempre 2 cartas de tu clase y 1 neutral"): every three-card offer of the run (the draft, a
// loot pick, a loot bundle, a card pick) shows exactly Class cards of the hero's class and Neutral neutral ones. Pools, buckets
// and the deck's archetypes still decide which card fills a slot; the mix decides only its side. remix 8.19 (user: "1ª de clase,
// 2ª de clase, 3ª neutral"): the offer shows them in that order, class cards first (Order), also when a class card took the
// neutral's slot. A side with no card left gives its slot to the other side, and the run's report says so. It
// takes the place of "classShare" for these offers; the shop and the lab keep "classShare". Absent: the offers as before.
public sealed class RunClassMix
{
    public readonly int Class, Neutral;

    public RunClassMix(int classCards, int neutralCards)
    {
        if (classCards < 0 || neutralCards < 0 || classCards + neutralCards != RunAdmission.OfferSize)
            throw new InvalidDataException("classMix: \"class\" and \"neutral\" are 0 or more and add up to " + RunAdmission.OfferSize
                + " (the cards of an offer): " + classCards + " + " + neutralCards);
        Class = classCards; Neutral = neutralCards;
    }

    internal static RunClassMix Parse(IDictionary<string, object> root)
    {
        if (!root.TryGetValue("classMix", out object value) || value == null) return null;
        IDictionary<string, object> mix = NpcWorldJson.Object(value);
        foreach (string key in mix.Keys)
            if (key != "class" && key != "neutral") throw new InvalidDataException("classMix: unknown key " + key);
        return new RunClassMix(NpcWorldJson.Integer(mix, "class", 0), NpcWorldJson.Integer(mix, "neutral", 0));
    }

    // The sides of one offer's slots (true: a class card): the class ones first, as the offer shows them.
    internal Slots Start(Func<string, bool> ofClass, Action<string> report, string where)
    {
        var sides = Enumerable.Repeat(true, Class).Concat(Enumerable.Repeat(false, Neutral)).ToList();
        return new Slots(sides, ofClass, report, where);
    }

    // The order an offer shows (remix 8.19): its class cards first, then its neutral ones, each side in the order drawn. A class
    // card that filled a neutral's slot stands third all the same. Affixes are rolled after it, by position, so they follow.
    internal static void Order<T>(List<T> items, Func<T, string> card, Func<string, bool> ofClass)
    {
        var sorted = items.Where(i => ofClass(card(i))).Concat(items.Where(i => !ofClass(card(i)))).ToList();
        items.Clear();
        items.AddRange(sorted);
    }

    // One offer's slots, filled one after the other.
    internal sealed class Slots
    {
        private readonly List<bool> planned;
        private readonly Func<string, bool> ofClass;
        private readonly Action<string> report;
        private readonly string where;
        private int needClass, needNeutral, next;

        internal Slots(List<bool> sides, Func<string, bool> ofClass, Action<string> report, string where)
        {
            planned = sides; this.ofClass = ofClass; this.report = report; this.where = where;
            needClass = sides.Count(s => s); needNeutral = sides.Count - needClass;
        }

        // The cards of `items` this slot may take: those of its planned side; if there are none, those of the other side
        // while the offer still needs one of it (the mix holds, in another order); else all of them, reported. `later`
        // (loot picks, one bucket per slot): how many of the sources after this one hold a card of a side; when they cannot
        // cover what the offer still needs of the other side, this slot takes it.
        internal List<string> Side(IReadOnlyList<string> items, Func<bool, int> later = null)
        {
            bool want = next < planned.Count ? planned[next] : needClass > 0;
            if (later != null && Need(!want) > 0 && items.Any(id => ofClass(id) != want) && later(!want) < Need(!want)) want = !want;
            var mine = items.Where(id => ofClass(id) == want).ToList();
            if (mine.Count > 0 && Need(want) > 0) return mine;
            var other = items.Where(id => ofClass(id) != want).ToList();
            if (other.Count > 0 && Need(!want) > 0) return other;
            if (items.Count > 0)
            {
                bool missing = Need(want) > 0 ? want : !want;
                report?.Invoke("RUN_CLASS_MIX " + where + ": no " + (missing ? "class" : "neutral") + " card left for slot "
                    + (next + 1) + " of " + planned.Count + "; filled with a " + (missing ? "neutral" : "class") + " card");
            }
            return items.ToList();
        }

        private int Need(bool classCard) => classCard ? needClass : needNeutral;

        // remix 8.39: whether the cards Side gave this slot are the offer's non-class side, one it still needs ("otherClasses":
        // such a slot may take a card of another class, RunEngineOtherClasses.cs).
        internal bool NonClass(IReadOnlyList<string> side) => needNeutral > 0 && side.Count > 0 && side.All(id => !ofClass(id));

        // Whether `items` hold a card of a side the offer still needs.
        internal bool Fits(IReadOnlyList<string> items) => items.Any(id => Need(ofClass(id)) > 0);

        // Records the card the slot took.
        internal void Took(string card)
        {
            if (ofClass(card)) { if (needClass > 0) needClass--; }
            else if (needNeutral > 0) needNeutral--;
            next++;
        }
    }
}
