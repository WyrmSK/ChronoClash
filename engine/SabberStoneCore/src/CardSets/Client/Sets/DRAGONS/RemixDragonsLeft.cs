using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Descent of Dragons cards the first pass left out.
    internal static class RemixDragonsLeft
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Kobold Stickyfinger.
            R.Card(55432, "DRG_082", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var theirs = controller.Opponent.Hero.Weapon;
                if (theirs == null) return;
                var mine = (Weapon)Entity.FromCard(controller, theirs.Card);
                mine.AttackDamage = theirs.AttackDamage;
                mine[GameTag.DURABILITY] = theirs[GameTag.DURABILITY];
                mine.Damage = theirs.Damage;
                controller.Opponent.Hero.ClearWeapon();
                controller.Opponent.SetasideZone.Add(theirs);
                Equip(controller, mine);
            }) });

            // Grizzled Wizard: the powers go back at the start of its owner's next turn.
            R.Card(55975, "DRG_401", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (SwapPowers(game, controller)) Enchant(game, source, "DRG_401e", controller.Hero);
            }) });
            R.Token(55976, "DRG_401e", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    SwapPowers(game, controller);
                    (source as Enchantment)?.Remove();
                })
            } });

            // Murozond the Infinite.
            R.Card(55438, "DRG_090", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var query = game.HistoryFacts.Query;
                foreach (var play in query.Plays(query.PreviousTurnOf(controller.Opponent.Id))
                    .Where(p => p.ControllerId == controller.Opponent.Id && game.HistoryEntity(p.EntityId) != null).ToArray())
                    Replay(game, controller, source, game.HistoryEntity(play.EntityId).Card, play.EntityId);
            }) });
        }

        // A passive Hero Power keeps its owner: its rules are not moved by a replacement.
        private static bool SwapPowers(Game game, Controller controller)
        {
            var mine = controller.Hero.HeroPower.Card;
            var theirs = controller.Opponent.Hero.HeroPower.Card;
            if (Passive(mine) || Passive(theirs)) return false;
            new ReplaceHeroPower(theirs).Process(game, controller, controller.Hero, null);
            new ReplaceHeroPower(mine).Process(game, controller.Opponent, controller.Opponent.Hero, null);
            return true;
        }

        private static bool Passive(Card power) => power.Power?.Trigger != null || power.Power?.Aura != null;

        // A Choose One card is replayed with the option its owner chose (a random one if none is on record).
        private static void Replay(Game game, Controller controller, IEntity source, Card card, int playedId)
        {
            if (card.Id == "DRG_090") return;
            int option = PlayedOption(controller.Opponent, playedId, out bool both);
            if (card.Type == CardType.SPELL && !card.IsQuest) { CastCopy(game, controller, source, card, option, both); return; }
            if (card.Type == CardType.WEAPON)
            {
                new WeaponTask(card.Id).Process(game, controller, source, null);
                return;
            }
            if (card.Type != CardType.MINION) return;
            var minion = Summon(game, controller, source, card);
            if (minion == null) return;
            // A Choose One minion's Battlecry is its chosen option's (its parent has no power of its own).
            var aimBy = SettleChoice(game, minion, ref option, both);
            bool bothOptions = minion.ChooseOne && Generic.UsesChooseBoth(minion);
            if (!bothOptions && aimBy.Card.Power?.PowerTask == null) return;
            ICharacter aim = null;
            if (aimBy.Card.RequiresTarget || aimBy.Card.RequiresTargetIfAvailable)
            {
                var legal = aimBy.ValidPlayTargets.Where(t => t != minion).ToArray();
                if (legal.Length > 0) aim = Pick(game, legal);
                else if (aimBy.Card.RequiresTarget && !bothOptions) return;
            }
            minion.ActivateTask(PowerActivation.POWER, aim, option);
        }
    }
}
