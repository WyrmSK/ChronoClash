using System;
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
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Cards that needed a hook: costing Health, acting after a Discover, casting twice, both Choose One effects.
    internal static class RemixHookDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static IPlayable PlayedEvent(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Costing Health.
            var costsHealth = new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1);
            R.Card(94798, "JAM_028", new Power(), card => card.HealthCostCondition = p => true);
            R.Card(63370, "WC_023", new Power { Trigger = On(TriggerType.DRAW, (game, me, source, target) =>
            {
                if (source[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn || !(target is IPlayable drawn)) return;
                source[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                Enchant(game, source, "WC_023e", drawn);
            }) });
            R.Token(68233, "WC_023e", new Power { Enchant = new Enchant(costsHealth) });
            // "Your opponent's cards cost Health next turn": the enchantment sits on the opponent but is owned by the caster
            // (its creator's controller), so the aura covers the opponent's hand (OP_HAND) and ends with the opponent's turn,
            // as Boompistol Bully's does. A HAND aura here made the caster's own cards cost Health for the rest of the turn.
            void Debt(int dbf, string id, int enchantDbf, string enchantId, Func<IPlayable, bool> which)
            {
                R.Card(dbf, id, Cry((game, me, source, target) =>
                    Generic.AddEnchantmentBlock(game, Cards.FromId(enchantId), (IPlayable)source, me.Opponent)));
                R.Token(enchantDbf, enchantId, new Power
                {
                    Aura = new Aura(AuraType.OP_HAND, costsHealth)
                    {
                        Condition = new SelfCondition(which),
                        RemoveTrigger = (TriggerType.TURN_END, SelfCondition.IsOpTurn)
                    }
                });
            }
            Debt(75639, "TID_719", 75640, "TID_719e", p => true);
            Debt(100887, "YOG_503", 101512, "YOG_503e1", p => p is Minion);

            // After a Discover.
            R.Card(110869, "GDB_841", new Power(), card => HandHistoryRules.RegisterAfterDiscover(card.AssetId,
                (Minion keeper, IPlayable picked) => AddToHand(keeper.Controller, keeper, picked.Card)));
            // Both of its effects last until the turn ends; one marker on the player undoes whichever it stands for.
            void Until(Game game, Controller me, IEntity source, Weapon blade)
            {
                var marker = Grant(game, me, source, "GDB_843e2");
                if (marker != null) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = blade?.Id ?? 0;
            }
            void Edge(Game game, Weapon blade)
            {
                if (blade[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn) return;
                blade[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                blade.AttackDamage += 2;
                Until(game, blade.Controller, blade, blade);
            }
            R.Card(111068, "GDB_843", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (me[HandHistoryRules.DiscoveredTurn] == game.Turn && source is Weapon blade) Edge(game, blade);
                }),
                Trigger = OnSpellburst((game, me, holder, spell) =>
                {
                    me.Hero[GameTag.IMMUNE] = 1;
                    Until(game, me, holder, null);
                })
            }, card => HandHistoryRules.RegisterAfterDiscover(card.AssetId, (Weapon blade) => Edge(blade.Game, blade)));
            R.Token(116252, "GDB_843e2", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                var marker = (Enchantment)source;
                int weapon = marker[GameTag.TAG_SCRIPT_DATA_ENT_1];
                if (weapon == 0) me.Hero[GameTag.IMMUNE] = 0;
                else if (me.Hero.Weapon != null && me.Hero.Weapon.Id == weapon)
                    me.Hero.Weapon.AttackDamage = Math.Max(0, me.Hero.Weapon.AttackDamage - 2);
                marker.Remove();
            }) });

            // Spells that are cast twice: the second cast picks its own target.
            R.Card(84390, "RLK_541", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (PlayedEvent(game) is Spell spell && School(spell.Card, 1)) CastCopy(game, me, source, spell.Card);
            }) });
            // Twinbow Terrorcoil: only if a spell was cast while holding it (remix 8.45: it always granted the echo).
            R.Card(74881, "TSC_071", Holding(Cry((game, me, source, target) =>
            {
                if (!RemixIf.SpellWhileHeld(source)) return;
                var echo = Grant(game, me, source, "TSC_071e");
                if (echo != null) echo[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
            })), RemixKit.GlowsWhen(RemixIf.SpellWhileHeld));
            R.Token(74883, "TSC_071e", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(PlayedEvent(game) is Spell spell)) return;
                var card = spell.Card;
                ((Enchantment)source).Remove();
                CastCopy(game, me, spell, card);
            }) });

            // Both Choose One effects on the next Choose One card or Hero Power, drawn later or not: the player's Choose Both
            // flag (read by Generic.UsesChooseBoth, counted like Fandral Staghelm's aura) until the first one is used.
            R.Card(98328, "TTN_503", Cry((game, me, source, target) => Grant(game, me, source, "TTN_503e")));
            R.Token(98329, "TTN_503e", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.ADD, 1)),
                Trigger = new MultiTrigger(
                    On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                    {
                        if (target is IPlayable played && played.ChooseOne) ((Enchantment)source).Remove();
                    }),
                    On(TriggerType.INSPIRE, (game, me, source, target) =>
                    {
                        if (target is HeroPower power && power.ChooseOne) ((Enchantment)source).Remove();
                    }))
            });
        }
    }
}
