using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // remix 8.23, a run boss's tempo rules (GameConfig.Player2ManaLater, Player2RefillHand/Cards). Both are off unless a run mode
    // asks, and then live as private tags on the controller (BossRules' internal range, never sent to the client), so a snapshot
    // or a search copy carries them with the player; a game that asks for neither never writes them.
    //  - Mana later: crystals the boss gets one at a time at the start of its 3rd, 4th, 5th... own turns, on top of the usual one
    //    (the same total as a bigger starting mana, only later). A crystal that would go past 10 is lost.
    //  - Refill: after its normal draw, a boss holding RefillHand cards or fewer draws RefillCards more (an ordinary draw), never
    //    from an empty deck, so never into fatigue.
    //  - Mana behind (remix 8.37): the boss's first N own turns add no crystal (the turn's crystal is taken back), so it plays N
    //    mana behind the player for the whole fight (a round-1 boss with 0 crystals on its first turn, 1 on its second...).
    public static class RunBossTempoRules
    {
        internal const GameTag ManaLater = (GameTag)34705, OwnTurns = (GameTag)34706, RefillHandPlusOne = (GameTag)34707, RefillCards = (GameTag)34708,
            ManaBehind = (GameTag)34712;
        public const int FirstLaterTurn = 3;

        internal static void Apply(Controller owner, int manaLater, int refillHand, int refillCards, int manaBehind = 0)
        {
            if (manaLater > 0) owner[ManaLater] = manaLater;
            if (manaBehind > 0) owner[ManaBehind] = manaBehind;
            if (refillHand > 0 && refillCards > 0)
            {
                owner[RefillHandPlusOne] = refillHand + 1;
                owner[RefillCards] = refillCards;
            }
        }

        // MainRessources, right after the turn's own crystal.
        internal static void TurnStart(Controller c)
        {
            int behind = c[ManaBehind];
            if (behind > 0)
            {
                c[ManaBehind] = behind - 1;
                if (c.BaseMana > 0) c.BaseMana -= 1;
            }
            int pending = c[ManaLater];
            if (pending <= 0) return;
            int turns = c[OwnTurns] + 1;
            c[OwnTurns] = turns;
            if (turns < FirstLaterTurn) return;
            c[ManaLater] = pending - 1;
            if (c.BaseMana < Controller.MaxResources) Generic.ChangeManaCrystal.Invoke(c, 1, false);
        }

        // MainDraw, after the normal draw.
        internal static void AfterDraw(Controller c)
        {
            int threshold = c[RefillHandPlusOne] - 1;
            if (threshold < 0 || c.HandZone.Count > threshold || BossRules.DrawsNothing(c)) return;
            for (int i = c[RefillCards]; i > 0 && !c.DeckZone.IsEmpty && !c.HandZone.IsFull; i--) Generic.Draw(c);
        }
    }
}
