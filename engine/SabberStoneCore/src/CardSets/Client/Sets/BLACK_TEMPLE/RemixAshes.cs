using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using SabberStoneCore.Conditions;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Ashes of Outland, without the Demon Hunter cards. Everything of the set lives in this folder (plus one line
    // in WildModules), so it can be dropped if upstream ships its own.
    internal static partial class RemixAshes
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            // "Imprisoned" shows the turns left until the minion awakens.
            R.Token(60595, "BT_737e", new Power());
            Neutrals(R);
            Druid(R);
            Hunter(R);
            Mage(R);
            Paladin(R);
            Priest(R);
            Rogue(R);
            Shaman(R);
            Warlock(R);
            Warrior(R);
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static void Enchant(Game game, IEntity source, string enchantment, IPlayable target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, target);

        private static T Pick<T>(Game game, IReadOnlyList<T> from) => RemixKit.Pick(game, from);

        private static Minion Summon(Game game, Controller owner, IEntity source, Card card, Action<Minion> with = null)
        {
            if (owner.BoardZone.IsFull) return null;
            var minion = (Minion)Entity.FromCard(owner, card);
            minion.SummonedWith = with;
            Generic.SummonBlock.Invoke(game, minion, -1, source);
            return minion;
        }

        private static void Damage(IEntity source, ICharacter target, int amount, bool spell = false) =>
            Generic.DamageCharFunc.Invoke((IPlayable)source, target, amount, spell);

        private static void AddToHand(Controller controller, IEntity source, Card card)
        {
            if (controller.HandZone.IsFull) return;
            Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, card,
                new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
        }

        // Every living character of the other side, the hero included.
        private static ICharacter[] Enemies(Controller controller) => controller.Opponent.BoardZone.Interactable
            .Where(m => m.Health > 0 && !m.ToBeDestroyed).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();

        private static Action<Card> Needs(params PlayReq[] requirements) => card =>
            card.SetPlayRequirements(requirements.ToDictionary(r => r, _ => 0));

        // A minion that enters play Dormant for two turns.
        private static Action<Card> Imprisoned(ISimpleTask onAwaken = null) => card =>
            card.Dormant = new DormantDefinition(2, "BT_737e", onAwaken: onAwaken);

        private static Trigger OnSelfDamaged(ISimpleTask task) => new Trigger(TriggerType.TAKE_DAMAGE)
        {
            TriggerSource = TriggerSource.SELF,
            SingleTask = task
        };

        private static Trigger AtTurnEnd(ISimpleTask task) => new Trigger(TriggerType.TURN_END)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = task
        };
    }
}
