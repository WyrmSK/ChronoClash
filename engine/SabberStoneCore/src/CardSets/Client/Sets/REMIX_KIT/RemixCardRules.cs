using System.Linq;
using SabberStoneCore.Identity;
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

        /// <summary>With the trade-watcher in play, the card drawn for a trade is the dearest of three.</summary>
        internal static bool DrawsForTrade(Controller controller, IPlayable traded)
        {
            var watcher = First(controller, "SW_045");
            if (watcher == null) return false;
            var cards = controller.DeckZone.Where(card => card != traded).ToList();
            if (cards.Count == 0) return false;
            var game = controller.Game;
            IPlayable best = null;
            for (int i = 0; i < 3 && cards.Count > 0; i++)
            {
                game.OnRandomHappened(true);
                var seen = cards[game.Random.Next(cards.Count)];
                cards.Remove(seen);
                if (best == null || seen.Cost > best.Cost) best = seen;
            }
            HandHistoryRules.Activation(watcher, () => Generic.Draw(controller, best));
            return true;
        }
    }
}
