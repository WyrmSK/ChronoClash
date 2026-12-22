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
    // Encores, spellbursts and repeats that the set passes left out.
    internal static class RemixEncoreDeeds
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

        // Discover a spell that costs (1) less; playing it this turn does it all again.
        private static void Recur(Game game, Controller me, IEntity source)
        {
            var pool = ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL);
            Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
            {
                if (found == null) return;
                found.Cost = Math.Max(0, found.Cost - 1);
                var watch = Grant(g, c, s, "GDB_136e");
                if (watch != null) watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = found.Id;
            }));
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(111893, "GDB_136", Cry((game, me, source, target) => Recur(game, me, source)));
            R.Token(114355, "GDB_136e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    var watch = (Enchantment)source;
                    if (game.CurrentEventData?.EventSource?.Id != watch[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    var again = (IEntity)watch;
                    watch.Remove();
                    Recur(game, me, again);
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });
            R.Card(111647, "GDB_138", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion friend)) return;
                    Enchant(game, source, "GDB_138e", friend);
                    if (RemixIf.CostsZero(source))
                        Grant(game, me, source, "GDB_138e2");
                })
            }, RemixKit.GlowsWhen(RemixIf.CostsZero, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));
            R.Token(111649, "GDB_138e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            R.Token(115363, "GDB_138e2", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                AddToHand(me, source, Cards.FromAssetId(111647));
                ((Enchantment)source).Remove();
            }) });
            R.Card(111915, "GDB_143", new Power { Trigger = OnSpellburst((game, me, holder, spell) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, holder, Pick(game, held), 3, 3);
            }) });

            R.Card(95374, "JAM_020", Cry((game, me, source, target) =>
            {
                if (!OutcastRules.PlayedFromEdge((IPlayable)source) || !(target is Minion gone)
                    || gone.Zone != gone.Controller.BoardZone) return;
                Generic.ReturnToHandBlock.Invoke(gone.Controller, gone);
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(95345, "JAM_010", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
                Summon(game, me, source, Cards.FromId("CS2_101t")))) });

            R.Card(103350, "TOY_376", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Spell && School(c.Card, 3), drawn =>
                {
                    var chill = Grant(game, me, source, "TOY_376e1");
                    if (chill != null) chill[GameTag.TAG_SCRIPT_DATA_ENT_1] = drawn.Id;
                })));
            R.Token(106076, "TOY_376e1", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var chill = (Enchantment)source;
                var held = me.HandZone.FirstOrDefault(c => c.Id == chill[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                if (held == null) chill.Remove();
                else held.Cost = Math.Max(0, held.Cost - 1);
            }) });
            R.Card(103566, "TOY_388", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion, drawn =>
                {
                    var pool = Remix2019.Pool(game, source,
                        c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY);
                    if (pool.Length == 0) return;
                    int cost = drawn.Cost, attack = ((Minion)drawn)[GameTag.ATK], health = ((Minion)drawn)[GameTag.HEALTH];
                    var legend = Generic.ChangeEntityBlock.Invoke(me, drawn, Pick(game, pool), false);
                    legend.Cost = cost;
                    legend[GameTag.ATK] = attack;
                    legend[GameTag.HEALTH] = health;
                })));
        }
    }
}
