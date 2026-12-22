using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Helpers shared by the Saviors of Uldum and Descent of Dragons modules.
    internal static class Remix2019
    {
        // The random pool a generated card comes from: the frozen list of the match's format in a legacy pool, the match's
        // own pool otherwise; the source card never generates itself and Quests are never generated (RandomCardTask).
        // How many cards a lookup found, for the sweep proof: a card whose pool is always empty does nothing.
        internal static Action<int> Probe;

        internal static Card[] Pool(Game game, IEntity source, Func<Card, bool> match, PoolDestination destination = PoolDestination.Hand)
        {
            var pool = Cards.RandomPool(game, destination, source);
            IEnumerable<Card> cards = !pool.Legacy ? pool.All
                : game.FormatType == FormatType.FT_STANDARD ? Cards.AllStandard : Cards.AllWild;
            var found = cards.Where(c => match(c) && !c.IsQuest && c[GameTag.QUEST] == 0).ToArray();
            if (!pool.Legacy) found = pool.WithoutSource(found, source).ToArray();
            // The match's random lists leave out Heroes, Locations and the newest families; when nothing there fits,
            // the card still gets what it names from every playable card.
            if (found.Length == 0 && !pool.Legacy)
            {
                found = Cards.All.Where(c => Cards.IsFormatLegal(c, FormatType.FT_WILD) && match(c) && !c.IsQuest
                    && c[GameTag.QUEST] == 0).ToArray();
                found = pool.WithoutSource(found, source).ToArray();
            }
            Probe?.Invoke(found.Length);
            return found;
        }

        // The definitions of the friendly minions that died this game, one per death.
        internal static Card[] FriendlyDead(Game game, Controller controller) => game.HistoryFacts.Query
            .FriendlyDeaths(controller.Id).Select(death => death.Definition.ReadDefinition()).ToArray();

        internal static IPlayable AddRandomToHand(Game game, Controller controller, IEntity source, Func<Card, bool> match)
        {
            var cards = Pool(game, source, match);
            if (cards.Length == 0 || controller.HandZone.IsFull) return null;
            game.OnRandomHappened(true);
            var card = Entity.FromCard(controller, cards[game.Random.Next(cards.Length)],
                new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
            Generic.AddHandPhase.Invoke(controller, card);
            return card;
        }
    }
}
