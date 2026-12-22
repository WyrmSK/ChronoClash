using System.Linq;

// remix 8.16 (the user: "cuando sale una carta o segunda o tercera copia, debería salir un aura ... la 2da y la tercera
// tienen que ser diferentes"): the mark an offered card shows when choosing it brings another copy of a card the deck
// holds. Client-free: the engine says which options bring a copy (RunEngine.CopyMark), NativeRunCopyMarks draws the mark as a
// glow on the card (second: cold; third: golden; triple: the golden copy a triple merge makes, golden and stronger).
public static class RunCopyMarks
{
    public const string Second = "second", Third = "third", Triple = "triple";

    // held: copies of the card the deck holds; plain: those that are not golden; golden: the offered copy is golden (a golden
    // shop card); merges: the run merges this card ("tripleMerge" on, a minion, spell or weapon, not a treasure), mergeCopies
    // copies of it (3). Null: no mark (the deck holds none). The copy that makes the merge is Triple,
    // whatever its number; otherwise the 2nd copy is Second and any later one Third.
    public static string Of(int held, int plain, bool golden, bool merges, int mergeCopies)
    {
        if (held < 1) return null;
        if (merges && !golden && mergeCopies > 1 && plain + 1 >= mergeCopies) return Triple;
        return held == 1 ? Second : Third;
    }

    // Whether choosing an option of an offer of `kind` brings a new copy of the card it shows. A visit's option is its page
    // entry: a card sold, an affix on a new copy of a deck card, a craft, a duplicate; an event's card, swap or duplicate.
    // Not a removal, a disenchant, a treasure, a legendary gift (it goes to a copy the deck holds) or a loot crate (no card
    // of its own on screen).
    public static bool AddsCopy(RunRewardKind kind, RunShopEntry entry)
    {
        switch (kind)
        {
            case RunRewardKind.CardPick:
            case RunRewardKind.Draft:
            case RunRewardKind.LootPick:
                return true;
            case RunRewardKind.Shop:
            case RunRewardKind.Lab:
            case RunRewardKind.Event:
                if (entry == null || string.IsNullOrEmpty(entry.Card)) return false;
                // remix 8.19: a place's card and the tavern's trade too.
                if (entry.Choice != null) return new[] { RunEventChoices.Card, RunEventChoices.Swap, RunEventChoices.Duplicate, "trade" }.Contains(entry.Choice);
                return entry.Tab == RunShopTab.Cards || entry.Tab == RunShopTab.Affixes || entry.Tab == RunShopTab.Craft || entry.Tab == RunShopTab.Duplicate;
            default:
                return false;
        }
    }
}
