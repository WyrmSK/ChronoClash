using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Scholomance Academy, without the Demon Hunter cards (dual-class ones included). Everything added for the set
    // lives in RemixScholomance*.cs (plus one line in WildModules), so it can be dropped if upstream ships its own.
    internal static partial class RemixScholomance
    {
        private const GameTag Spellburst = (GameTag)1427;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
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

        private static T[] Some<T>(Game game, IEnumerable<T> from, int count)
        {
            var left = from.ToList();
            var chosen = new List<T>();
            while (chosen.Count < count && left.Count > 0)
            {
                var one = Pick(game, left);
                chosen.Add(one);
                left.Remove(one);
            }
            return chosen.ToArray();
        }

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

        private static Minion[] AllMinions(Game game) => game.CurrentPlayer.BoardZone.Interactable
            .Concat(game.CurrentPlayer.Opponent.BoardZone.Interactable).ToArray();

        private static Action<Card> Needs(params PlayReq[] requirements) => card =>
            card.SetPlayRequirements(requirements.ToDictionary(r => r, _ => 0));

        // Spellburst: the shared helper, which spends SPELLBURST inside its own activation (the transport heads that block
        // SPELLBURST, so the client plays the burst).
        private static Trigger OnSpellburst(Action<Game, Controller, IPlayable, Spell> run) => RemixKit.OnSpellburst(run);

        private static Card[] ClassPool(Game game, IEntity source, CardClass cardClass, Func<Card, bool> match) =>
            RemixKit.ClassPool(game, source, cardClass, match);
    }
}
