using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    // A last handful from Darkmoon, Great Dark Beyond and Whizbang's Workshop.
    internal static class RemixFinalDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(61587, "DMF_108", Cry((game, me, source, target) =>
            {
                foreach (var stored in me.DeckZone.Where(c => c is Spell).ToArray())
                {
                    int cost = KeptCostTransform.PickCost(stored, 3);
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && c.Cost == cost);
                    if (pool.Length == 0) continue;
                    KeptCostTransform.Transform(game, source, stored, Pick(game, pool), "DMF_108e");
                }
            }));
            R.Token(61588, "DMF_108e", KeptCostTransform.Mark());
            R.Card(61885, "DMF_534", Cry((game, me, source, target) =>
            {
                foreach (var stored in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    int cost = stored.Cost, attack = ((Minion)stored)[GameTag.ATK];
                    stored.Cost = attack;
                    stored[GameTag.ATK] = cost;
                }
            }));

            // Great Dark Beyond.
            R.Card(112045, "GDB_237", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("GDB_237t"));
                }),
                // HandHistoryRules counts the Discovers while this card is in hand or deck.
                Aura = new AdaptiveCostEffect(p => p.Controller[HandHistoryRules.DiscoverCount])
            });
            R.Keep(112046, "GDB_237t");
            // Spontaneous Combustion: 4 damage to a random enemy; with an Elemental played last turn the player chooses the target
            // (remix 8.45: the conditional target the client offers, and the glow on the same rule; it was always random).
            R.Card(111067, "GDB_456", Cry((game, me, source, target) =>
            {
                if (target is ICharacter chosen && RemixIf.ElementalLastTurn(source)) { Damage(source, chosen, 4, spell: true); return; }
                var foes = new ICharacter[] { me.Opponent.Hero }.Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();
                Damage(source, Pick(game, foes), 4, spell: true);
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn, Targets((PlayReq.REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN, 0))));

            // Whizbang's Workshop.
            var musician = Cry((game, me, source, target) =>
            {
                int blast = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                foreach (var foe in Foes(me)) Damage(source, foe, blast);
            });
            musician.Traded = RemixKit.TradeUpgrades();
            R.Card(103340, "TOY_509", musician);
            var enforcer = Cry((game, me, source, target) =>
            {
                int copies = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                for (int i = 0; i < copies; i++) Summon(game, me, source, ((IPlayable)source).Card);
            });
            enforcer.Traded = RemixKit.TradeUpgrades();
            R.Card(104796, "TOY_880", enforcer);
            R.Card(104870, "TOY_882", Cry((game, me, source, target) =>
            {
                Draw(game, me, c => c is Minion m && m.Card[GameTag.DIVINE_SHIELD] == 1);
                Draw(game, me, c => c is Spell s && s.Card.Name.IndexOf("Aura", StringComparison.Ordinal) >= 0);
            }));
            R.Card(102405, "TOY_906", new Power { Trigger = On(TriggerType.TAKE_DAMAGE, (game, me, source, target) =>
            {
                // The Minis are the 1-Cost copies the Miniaturize cards give.
                var minis = Cards.All.Where(c => c.Type == CardType.MINION && c.Cost == 1 && c.Implemented && c.Text != null
                    && c.Text.Replace("[x]", "").StartsWith("<b>Mini</b>", StringComparison.Ordinal)).ToArray();
                for (int i = 0; i < 2 && minis.Length > 0; i++) Hold(me, source, Pick(game, minis));
            }, TriggerSource.SELF) });
            R.Card(103549, "TOY_520", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2 && !me.SecretZone.IsFull; i++)
                {
                    var pool = Remix2019.Pool(game, source, c => c.IsSecret
                        && !me.SecretZone.Any(s => s.Card.IsSameCardAs(c)));
                    if (pool.Length > 0) CastCopy(game, me, source, Pick(game, pool));
                }
            }));
        }
    }
}
