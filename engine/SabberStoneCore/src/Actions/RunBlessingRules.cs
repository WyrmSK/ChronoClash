using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // remix 8.19, the sanctuary's blessing (GameConfig.Player1FirstMinionShield): the first minion its player plays this game
    // gets Divine Shield, once it is on the board and before its after-play triggers. The pending blessing is a private tag on
    // the player (BossRules' internal range, never sent to the client); the shield is an ordinary DIVINE_SHIELD change.
    public static class RunBlessingRules
    {
        internal const GameTag FirstMinionShield = (GameTag)34704;

        internal static void Apply(Controller owner, bool shield)
        {
            if (shield) owner[FirstMinionShield] = 1;
        }

        // PlayCard: a minion played from the hand is on the board.
        internal static void MinionPlayed(Minion minion)
        {
            Controller owner = minion?.Controller;
            if (owner == null || owner[FirstMinionShield] == 0) return;
            owner[FirstMinionShield] = 0;
            if (minion.Zone == owner.BoardZone && !minion.ToBeDestroyed && !minion.HasDivineShield) minion.HasDivineShield = true;
        }
    }
}
