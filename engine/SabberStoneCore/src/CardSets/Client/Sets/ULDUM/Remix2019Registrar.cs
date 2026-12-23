using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Saviors of Uldum and Descent of Dragons cards the legacy generator left as stubs. They register as effect
    // modules only, out of the legacy random pools (which are frozen lists) and out of the Standard stress decks.
    internal readonly struct Remix2019Registrar
    {
        private readonly Action<int, string, Action<Card>> _register;
        internal Remix2019Registrar(Action<int, string, Action<Card>> register) => _register = register;

        // A collectible card with the behaviour given here.
        internal void Card(int dbfId, string id, Power power, Action<Card> more = null) => _register(dbfId, id, card =>
        {
            // A Battlecry that asks waits as a decision play: a doubled one asks again after the first answer (Battle Totem),
            // and what happens after the play waits for the last one.
            if (card.Type != CardType.SPELL && power?.PowerTask is SuspendableTask battlecry)
                power.PowerTask = new DecisionBattlecryTask(battlecry);
            card.Power = power;
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
            more?.Invoke(card);
        });

        // A card whose printed keywords are all it does.
        internal void Keep(int dbfId, string id) => _register(dbfId, id, card =>
        {
            card.Implemented = true;
            card.ExcludeFromLegacyRandomPools = true;
        });

        // A token, choice card or enchantment a card above uses.
        internal void Token(int dbfId, string id, Power power) => _register(dbfId, id, card =>
        {
            card.Power = power;
            card.Implemented = true;
        });
    }
}
