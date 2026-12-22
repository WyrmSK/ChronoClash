using System.Collections.Generic;
using System.Linq;

// remix 8.34 (the user: "Duplicate es una sola carta y después no te deja más"): after a purchase a visit shows its offer again
// (the shop, the lab, the smithy, the camp, the black market, the tavern, the library, an event; RunRewardKind.Shop). The
// purchase took the options' clicks away (NativeRunRemixUI.Choose: the client's DisableInteraction on every slot, so a second
// click cannot buy twice), and the client's play mat holds its own SelectedOptionClickBlocker up while the new cards come in.
// The client gives the clicks back itself (SetRewardData's EnableInteraction, the blocker dropped at the end of its option
// intro), but nothing of ours checked that it did: a slot left without its clicks, or a blocker left up, made a visit that
// allows many purchases stop at one with no line in the log. NativeRunRemixUI.ReArm reads each slot once the client is done
// (or its time is up) and these rules say what to put back. Client-free, so native-bindings-logic tests it.
internal static class RunOfferRearm
{
    // How long the cards may take to come in, and the client's blocker to drop once they are in, before the slots are re-armed anyway.
    internal const float CardsCap = 6f, BlockerGrace = 1.5f;

    // One of the play mat's option slots as the client left it.
    internal sealed class Slot
    {
        // The option's 1-based number on the page (OptionData.index + 1).
        internal int Number;
        // The slot holds an option of the offer on screen (an offer of fewer than three leaves the last slots empty).
        internal bool Offered;
        internal bool HasCard, CardShown, Active;
        // The card's collider (a click on the card) and the slot's choose button.
        internal bool ColliderOn, ButtonOn;
    }

    internal enum Step { WaitForCards, WaitForBlocker, Act }

    // What the re-arm does now. sinceShown: seconds since the offer was shown; sinceCards: since every offered card was in
    // (negative while one is not).
    internal static Step Next(IEnumerable<Slot> slots, bool blockerUp, float sinceShown, float sinceCards)
    {
        var offered = slots.Where(s => s != null && s.Offered).ToList();
        bool cardsIn = offered.All(s => s.HasCard && s.CardShown);
        if (!cardsIn) return sinceShown < CardsCap ? Step.WaitForCards : Step.Act;
        if (blockerUp && sinceCards >= 0 && sinceCards < BlockerGrace && sinceShown < CardsCap + BlockerGrace) return Step.WaitForBlocker;
        return Step.Act;
    }

    // What is put back, one phrase each (empty: the client gave every click back itself). Only offered slots with a card are
    // touched: an empty slot of a short offer stays as the client left it.
    internal static List<string> Fixes(IEnumerable<Slot> slots, bool blockerUp)
    {
        var fixes = new List<string>();
        foreach (Slot slot in slots.Where(s => s != null && s.Offered && s.HasCard).OrderBy(s => s.Number))
        {
            if (!slot.Active) fixes.Add("option " + slot.Number + " shown");
            if (!slot.ColliderOn || !slot.ButtonOn)
                fixes.Add("option " + slot.Number + " clickable again (" + string.Join(" and ", new[] { slot.ColliderOn ? null : "its card", slot.ButtonOn ? null : "its button" }.Where(p => p != null)) + ")");
        }
        if (blockerUp) fixes.Add("the client's click blocker taken down");
        return fixes;
    }

    // The slots that take a click after the re-arm: offered, with a card, and nothing of the client's in front.
    internal static int Clickable(IEnumerable<Slot> slots, bool blockerUp) =>
        blockerUp ? 0 : slots.Count(s => s != null && s.Offered && s.HasCard && s.Active && s.ColliderOn);
}
