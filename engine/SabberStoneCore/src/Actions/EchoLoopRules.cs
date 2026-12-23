using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Actions
{
    /// <summary>An Echo card that gives its Cost back can be played for ever (The Coin under The Whisperer), and there is nearly always
    /// something that grows with it. The boss AI stops after Limit such plays of one card in a row. Only the AI asks: the card stays
    /// playable, and the player may go on.</summary>
    public static class EchoLoopRules
    {
        public const int Limit = 3;
        // One more than the mana left before each Echo play, by its index in the play history. Private (PayloadRules.IsInternalTag) and
        // kept on the player, so a clone or a search copy counts on from the same plays.
        private const int ManaBefore = 0x48000000;

        // Called before the payment, so the play's own entry is the next one. A Cost paid with Health is never given back.
        internal static void Paying(Controller payer, IPlayable card, bool withMana)
        {
            if (withMana && Repeats(card)) payer[(GameTag)(ManaBefore + payer.PlayHistory.Count)] = payer.RemainingMana + 1;
        }

        private static bool Repeats(IPlayable card) => !(card is HeroPower) && (card.IsEcho || card[GameTag.GHOSTLY] == 1);

        /// <summary>Whether the last Limit plays of this card this turn each left at least as much mana as they found.</summary>
        public static bool Looping(Controller player, IPlayable card)
        {
            if (player.NumCardsPlayedThisTurn < Limit || !Repeats(card)) return false;
            int left = player.RemainingMana, row = 0, first = System.Math.Max(0, player.PlayHistory.Count - player.NumCardsPlayedThisTurn);
            for (int i = player.PlayHistory.Count - 1; i >= first; i--)
            {
                if (!player.PlayHistory[i].SourceCard.IsSameCardAs(card.Card)) continue;
                int before = player[(GameTag)(ManaBefore + i)] - 1;
                if (before < 0 || before > left) return false;
                if (++row == Limit) return true;
                left = before;
            }
            return false;
        }

        /// <summary>The options the AI looks at.</summary>
        public static List<PlayerTask> ForBot(Controller bot, List<PlayerTask> options) =>
            bot.NumCardsPlayedThisTurn < Limit ? options
                : options.Where(task => task.PlayerTaskType != PlayerTaskType.PLAY_CARD || !Looping(bot, task.Source as IPlayable)).ToList();
    }
}
