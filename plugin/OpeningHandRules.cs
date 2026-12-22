using System;
using System.Collections.Generic;

// remix 8.39: the run's Mana blessing gave a player who goes first The Coin, and the client never showed it (an invisible card,
// a gap in the hand). The engine stages every card given to the starting hand (a run's blessing Coin, a boss's extra hand,
// Luminous Candles) set aside and moves it to the hand in MAIN_BEGIN, after the mulligans and before STEP=MAIN_READY. The
// pinned client (37.0) still runs its opening there: Card.OnActorChanged hides a Coin that reaches the hand while the mulligan
// is pending and waits for MulliganManager.HandleCoinCard to summon it in, which it does only for a player who goes second.
// So every row of a staged starting-hand card that would reach the client before the opening STEP=MAIN_READY is held and
// sent right after it, where the card joins the hand like the turn's first draw. Rows of other entities keep their place;
// a card's creation (FULL_ENTITY) stays where it is. A packet without the opening STEP=MAIN_READY keeps its held rows for
// the next one. Client-free and generic over the row type: NativeMatch applies it to each packet (SendPowerHistory) and
// native-bindings-logic tests it.
internal static class OpeningHandRules
{
    // Rewrites `rows` in place. `staged` is emptied once the opening STEP=MAIN_READY has been sent; `held` carries rows over to
    // the next packet until then. Returns how many held rows were released in this packet.
    internal static int Defer<T>(List<T> rows, ISet<int> staged, List<T> held, Func<T, int> entity, Func<T, bool> creation,
        Func<T, bool> openingReady)
    {
        if (staged.Count == 0 && held.Count == 0) return 0;
        int ready = rows.FindIndex(row => openingReady(row));
        int end = ready < 0 ? rows.Count : ready;
        for (int i = 0; i < end; i++)
        {
            var row = rows[i];
            if (creation(row) || !staged.Contains(entity(row))) continue;
            held.Add(row);
            rows.RemoveAt(i);
            i--; end--;
        }
        if (end == rows.Count) return 0;
        int released = held.Count;
        rows.InsertRange(end + 1, held);
        held.Clear();
        staged.Clear();
        return released;
    }
}
