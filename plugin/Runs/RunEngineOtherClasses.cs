using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

// remix 8.39, "otherClasses" (RunRemixOptions.OtherClasses; the user: "le da un poco de sazón a las runs"): the card of a card offer
// that is not of the hero's class (classMix's neutral slot of a loot bundle, a loot pick, a card pick or the draft; a slot
// that classShare drew neutral) is drawn first among neutral and each other class of the run that has a card to give, all
// with the same chance (never the hero's own class there), and then from that side: neutral as before (the deck's leaning), another
// class by the deck's leaning among its cards that fit the deck (RunDeckProfile.Bonus above 0) while it has one, else among all its
// cards. A murloc Shaman that draws Paladin gets a Paladin murloc while the Paladin's pools hold one.
// What another class gives (OtherClassPool): the cards of its admitted pools (RunAdmission.PickPool: its buckets, the remix's pool
// rules) that are of that class and from another class for the hero (the engine's rule, as the black market's), that the engine
// plays, and that work away from their class (WorksAwayFromClass) and for the hero's (WorksForClass, remix 8.46). Nothing else changes: the class slots, how many cards an offer
// shows, the save (a run deck holds cards of other classes since the black market, remix 8.19) and the fights (the engine plays a
// card of another class as any other card). Off, no draw of the run changes.
// remix 8.53 (the user: not to erase the class's identity, nor to lock the player in its archetypes): with the offers' rules
// (RunOfferRules.OtherClass) the free card offers no longer draw a side: another class's card is there only when it is of the
// archetype the deck builds most, in some percent of the offers, at most one an offer and a few in the deck, by how many cards of
// the archetype the hero has without it; every other free slot is neutral.
// remix 8.56: the shop sells none; the library does (RunEnginePlaces.cs), from OtherClassPool too.
public sealed partial class RunEngine
{
    private readonly Dictionary<string, IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>> otherClassPools =
        new Dictionary<string, IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>>>(StringComparer.Ordinal);

    private static readonly string[] GalakrondClasses = { "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR" };
    private static readonly Regex InvokeText = new Regex(@"\bInvok|Galakrond", RegexOptions.CultureInvariant);

    // Whether the run's offers give cards of other classes: the option, and admission's card classes to tell them.
    public bool OtherClassesOn => Definition.Remix.OtherClasses && Admission.AffixCards is IRunCardClasses;

    // Whether the card works in a deck of another class: a minion, spell or weapon (never a hero card, which takes the place of the
    // hero and its Hero Power), and neither a Galakrond nor a card that Invokes or counts Invokes ("If you've Invoked twice"):
    // Invoke calls the hero's own Galakrond, no class but its five has one, and the engine's Invoke does nothing for the others.
    // remix 8.53: so for a hero of those five (`cls`) the Invoke cards work; their Galakronds, hero cards, still do not.
    public bool WorksAwayFromClass(string card, string cls = null)
    {
        IRunAffixCards cards = Admission.AffixCards;
        if (card == null || cards == null || cards.TypeOf(card) == null) return false;
        if (cls != null && GalakrondClasses.Contains(cls)) return true;
        string name = (cards as IRunCardNames)?.NameOf(card) ?? "";
        return !InvokeText.IsMatch(name) && !InvokeText.IsMatch(cards.TextOf(card) ?? "");
    }

    // remix 8.46: whether the card's key part works for a hero of the class (IRunClassMechanics: no Imbue for a Warrior, no Corpses
    // away from the Death Knight...); true when the card answers cannot tell.
    public bool WorksForClass(string card, string cls) =>
        !(Admission.AffixCards is IRunClassMechanics mechanics) || mechanics.WorksForClass(card, cls);

    // The cards each other class of the run gives an offer of the class, classes in name order; a class with none is left out.
    public IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> OtherClassPool(string cls)
    {
        if (cls == null || !(Admission.AffixCards is IRunCardClasses classes)) return new KeyValuePair<string, IReadOnlyList<string>>[0];
        if (otherClassPools.TryGetValue(cls, out var known)) return known;
        var pools = new List<KeyValuePair<string, IReadOnlyList<string>>>();
        foreach (string other in Admission.Classes.Where(c => c != cls).OrderBy(c => c, StringComparer.Ordinal))
        {
            var cards = Admission.PickPool(other).Where(card => classes.ClassOf(card) == other && Admission.CanPlay(card)
                && FromAnotherClass(card, cls) && WorksAwayFromClass(card, cls) && WorksForClass(card, cls)).Distinct(StringComparer.Ordinal).ToList();
            if (cards.Count > 0) pools.Add(new KeyValuePair<string, IReadOnlyList<string>>(other, cards));
        }
        return otherClassPools[cls] = pools;
    }

    // One card offer's draw of other classes' cards, or null while the run gives none. allowed: what the offer may show (a card
    // pick: no card the deck holds); never a legendary the deck holds while the run makes no golden cards (MayAddCopy).
    private OtherClassDraw OtherClasses(RunState state, RunDeckProfile profile, Func<string, bool> allowed = null) =>
        !OtherClassesOn ? null : new OtherClassDraw(OtherClassPool(state.Class), profile,
            card => MayOffer(state, card) && !Resting(state, card) && (allowed == null || allowed(card)));

    // A free card offer's draw (remix 8.53), by the offers' rules: only cards of the deck's strongest archetype, in the step's
    // percent of offers, none without an archetype or with the deck at the step's cap. Without the rules, the draw above.
    private OtherClassDraw OfferOthers(RunState state, RunDeckProfile profile, Func<string, bool> allowed)
    {
        if (!OtherClassesOn || OfferRules == null) return OtherClasses(state, profile, allowed);
        string tag = profile?.Dominant;
        if (tag == null || CourseRefused(state, tag) > 0) return null;
        CourseCards(state, tag, out _, out int all);
        RunOtherClassStep step = OfferRules.StepFor(all);
        if (step == null || OtherClassHeld(state) >= step.Max) return null;
        var pools = OtherClassPool(state.Class).Select(p => new KeyValuePair<string, IReadOnlyList<string>>(p.Key,
            p.Value.Where(card => Of(state, card, tag)).ToList())).Where(p => p.Value.Count > 0).ToList();
        return new OtherClassDraw(pools, profile, card => MayOffer(state, card) && !Resting(state, card) && !Unanswered(state, card, otherClass: true) && (allowed == null || allowed(card)), step.Chance);
    }

    // The side of a card in an offer, for its steering (RunEngineArchetypes.cs: a replaced card gives way to one of its side): the
    // hero's class (ClassSide), neutral (NeutralSide), or another class (OtherSide and up, one per class), so a card of another
    // class only ever gives way to one of the same class and never takes a class or neutral slot. Without other classes, class or
    // neutral as before.
    private const int NeutralSide = 0, ClassSide = 1, OtherSide = 2;

    private static Func<string, int> Sides(Func<string, bool> classOf, OtherClassDraw others) =>
        classOf == null ? null : (Func<string, int>)(card => classOf(card) ? ClassSide : others?.SideOf(card) ?? NeutralSide);

    private sealed class OtherClassDraw
    {
        private readonly IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> pools;
        private readonly RunDeckProfile profile;
        private readonly Func<string, bool> allowed;
        // remix 8.53: the percent of offers with one card of another class; null: each slot draws its side.
        private readonly int? chance;
        private bool rolled;
        private readonly HashSet<string> drawn = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, int> sides = new Dictionary<string, int>(StringComparer.Ordinal);

        internal OtherClassDraw(IReadOnlyList<KeyValuePair<string, IReadOnlyList<string>>> pools, RunDeckProfile profile, Func<string, bool> allowed, int? chance = null)
        {
            this.pools = pools; this.profile = profile; this.allowed = allowed; this.chance = chance;
            for (int i = 0; i < pools.Count; i++)
                foreach (string card in pools[i].Value) sides[card] = OtherSide + i;
        }

        // The steering side of a card of another class (OtherSide and up, one per class), or null for the class's and neutral cards.
        internal int? SideOf(string card) => card != null && sides.TryGetValue(card, out int side) ? side : (int?)null;

        // The cards the offer may still show of the classes the shown cards of another class are of: what steering may put in
        // place of one of them (RunEngineArchetypes.cs), so that it stays of its class.
        internal IEnumerable<string> SameClasses(IEnumerable<string> shown)
        {
            var classes = new HashSet<int>(shown.Select(SideOf).Where(s => s.HasValue).Select(s => s.Value - OtherSide));
            return classes.OrderBy(i => i).SelectMany(i => pools[i].Value.Where(card => !drawn.Contains(card) && allowed(card)));
        }

        // A non-class slot's card: neutral (one of `neutral`, the slot's own cards) or another class's, each side with the same
        // chance; a side with no card left is no side. Null when no side has a card.
        internal string Draw(IReadOnlyList<string> neutral, Random random, Func<string, int> weight)
        {
            if (chance.HasValue)
            {
                // One roll for the whole offer, at its first free slot.
                if (rolled) return neutral.Count > 0 ? One(neutral, random, weight) : null;
                rolled = true;
                // StableSeed.Index, as the sides below: Random's own Next leans at this point of an offer's draws.
                bool one = StableSeed.Index(random.Next(), 100) < chance.Value;
                var fitting = one ? pools.SelectMany(p => p.Value).Where(card => !drawn.Contains(card) && allowed(card)).ToList() : new List<string>();
                if (fitting.Count == 0) return neutral.Count > 0 ? One(neutral, random, weight) : null;
                string foreign = One(fitting, random, weight);
                drawn.Add(foreign);
                return foreign;
            }
            var sides = new List<IReadOnlyList<string>>();
            if (neutral.Count > 0) sides.Add(neutral);
            foreach (var pool in pools)
            {
                var left = pool.Value.Where(card => !drawn.Contains(card) && allowed(card)).ToList();
                if (left.Count > 0) sides.Add(left);
            }
            if (sides.Count == 0) return null;
            // The side from a SplitMix index of the offer's Random: the legacy Random's own Next(9) at this point of an offer's draws
            // leaned to some sides over many seeds (a chi-square of 28 over 3600 card picks); this one is even (RunOtherClassesTests).
            int side = StableSeed.Index(random.Next(), sides.Count);
            if (neutral.Count > 0 && side == 0) return One(neutral, random, weight);
            IReadOnlyList<string> cards = sides[side];
            var fit = profile == null ? new List<string>() : cards.Where(profile.Fits).ToList();
            string drawnCard = One(fit.Count > 0 ? fit : cards, random, weight);
            drawn.Add(drawnCard);
            return drawnCard;
        }
    }
}
