using System.Linq;
using SabberStoneCore.Identity;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Single cards that bend a rule of the engine. They are asked by card identity, not by a new Power field:
    /// a definition's fields are numbered in saved games.</summary>
    internal static class RemixCardRules
    {
        private static bool Is(Card card, string id) => card.IsSameCardAs(Cards.FromId(id));

        private static bool Stands(Minion minion, string id) => !minion.IsSilenced && Is(minion.Card, id);

        private static Minion First(Controller side, string id)
        {
            foreach (var minion in side.BoardZone.Interactable)
                if (Stands(minion, id)) return minion;
            return null;
        }

        /// <summary>Tight-Lipped Witness: no Secret triggers while one is in play.</summary>
        internal static bool SecretsHeld(Game game) =>
            First(game.Player1, "MAW_032") != null || First(game.Player2, "MAW_032") != null;

        /// <summary>The Immovable Object: its wielder takes half damage, rounded up.</summary>
        internal static bool HalvesHeroDamage(Hero hero) => hero.Weapon != null && Is(hero.Weapon.Card, "AV_146");

        /// <summary>This Magnetic minion also merges into Beasts.</summary>
        internal static bool MagnetizesBeasts(Card part) => Is(part, "TTN_087");

        /// <summary>A minion that gets a Magnetic part gets +1/+1 from each of these.</summary>
        internal static bool CheersMagnetism(Minion minion) => Stands(minion, "TTN_732");

        /// <summary>Gives the Magnetized minion +1/+1 per Invent-o-matic on its side; both Magnetic paths call it (the
        /// Boomsday MagneticTask and RemixTitans.Magnetize).</summary>
        internal static void CheerMagnetized(Minion host, Minion part)
        {
            foreach (var cheer in host.Controller.BoardZone.Interactable.Where(m => m != part && CheersMagnetism(m)).ToArray())
                HandHistoryRules.Activation(cheer, () => CardSets.Client.Sets.RemixKit.Buff(host.Game, cheer, host, 1, 1));
        }

        /// <summary>This minion remembers the Magnetic parts it received.</summary>
        internal static bool KeepsParts(Minion minion) => Stands(minion, "TTN_906");

        /// <summary>A Deathrattle given to this minion runs a second time.</summary>
        internal static bool RepeatsGivenDeathrattles(Minion minion) => Stands(minion, "RLK_912");

        // Never the traded card: it still carries IS_USING_TRADE_OPTION while the offers are picked (DiscoverRealRules.Sample).
        private static readonly Tasks.SuspendableTask TradeDiscover = Tasks.StateTaskList.Suspendable("client/SW_045/v1",
            new Tasks.SimpleTasks.DiscoverThenContinueTask(DiscoverEntitySource.Deck, DiscoverEntityAction.Draw));

        // With the cards, so that a game restored in a fresh process finds the recipe.
        internal static void RegisterTradeDiscover() => _ = TradeDiscover;

        /// <summary>Auctioneer Jaxon: the card drawn for a trade is one its owner Discovers from the deck.</summary>
        internal static bool DrawsForTrade(Controller controller, IPlayable traded)
        {
            var watcher = First(controller, "SW_045");
            if (watcher == null) return false;
            if (controller.DeckZone.All(card => card == traded)) return false;
            controller.Game.OnRandomHappened(true);
            traded[GameTag.IS_USING_TRADE_OPTION] = 1;
            HandHistoryRules.Activation(watcher, () => TradeDiscover.Process(controller.Game, controller, watcher, null));
            traded[GameTag.IS_USING_TRADE_OPTION] = 0;
            return true;
        }
    }
}
