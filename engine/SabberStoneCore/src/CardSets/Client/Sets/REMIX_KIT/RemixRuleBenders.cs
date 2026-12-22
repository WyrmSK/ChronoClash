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
    // Cards that bend a rule while they are around.
    internal static class RemixRuleBenders
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        // Timewinder Zarimi: "Once per game, if you've played 8 other Dragons": its effect and its hand glow. Only a Zarimi that really
        // gave an extra turn uses it up.
        private static bool ExtraTurnReady(IEntity source)
        {
            var game = source.Game; var card = ((IPlayable)source).Card;
            bool used = game.HistoryFacts.Query.Events<ExtraTurnGrantedFact>().Any(f => f.ControllerId == source.Controller.Id
                && game.IdEntityDic.TryGetValue(f.SourceId, out var giver) && giver.Card.IsSameCardAs(card));
            return OtherDragonsPlayed((IPlayable)source) >= 8 && !used;
        }

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // The rule itself lives in CostRules, CombatRules and SpellDamageRules.
            R.Card(97352, "TTN_924", new Power());
            R.Card(61950, "YOP_012", new Power());
            R.Card(104619, "TOY_807", new Power());
            R.Card(72423, "TSC_635", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                    { Condition = new SelfCondition(p => p is Spell && School(p.Card, 4)) },
                Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
                {
                    if (target is Spell spell && School(spell.Card, 3)) me.Hero.GainArmor((IPlayable)source, 3); // gained: Armor triggers see it
                })
            });
            R.Card(111938, "GDB_304", new Power { PowerTask = Do((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.Where(c => c is Minion m && m.IsRace(Race.ELEMENTAL)).ToArray())
                    card[SpellDamageRules.FireSpellPower]++;
            }) });

            // Spells cast for the rest of the turn are Poisonous.
            R.Card(72897, "TSC_946", new Power
            {
                PowerTask = Do((game, me, source, target) => Grant(game, me, source, "TSC_946e"))
            });
            R.Token(74878, "TSC_946e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                {
                    if (target is Spell spell) spell[GameTag.POISONOUS] = 1;
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });

            // After a hero takes damage, it is Immune until the turn ends.
            R.Card(111918, "GDB_144", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.ALL,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(target is Hero hurt) || hurt.IsImmune) return;
                    hurt.IsImmune = true;
                    var marker = Grant(game, me, source, "GDB_144e");
                    if (marker != null) marker[GameTag.TAG_SCRIPT_DATA_ENT_1] = hurt.Id;
                })
            } });
            R.Token(114644, "GDB_144e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                var marker = (Enchantment)source;
                foreach (var hero in new[] { me.Hero, me.Opponent.Hero })
                    if (hero.Id == marker[GameTag.TAG_SCRIPT_DATA_ENT_1]) hero.IsImmune = false;
                marker.Remove();
            }) });

            // Once per game, with eight other Dragons played.
            R.Card(103529, "TOY_385", new Power { PowerTask = Do((game, me, source, target) =>
            {
                if (!ExtraTurnReady(source)) return;
                new ExtraTurnEffectTask().Process(game, me, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(ExtraTurnReady, Shows(OtherDragonsPlayed)));
        }
    }
}
