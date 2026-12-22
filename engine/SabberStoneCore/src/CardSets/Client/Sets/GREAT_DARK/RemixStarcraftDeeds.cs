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
    // Heroes of StarCraft: Zerg and Protoss cards (RemixKit.Zerg/Protoss read the faction tag).
    internal static class RemixStarcraftDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };


        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(112872, "SC_012", Cry((game, me, source, target) =>
            {
                if (RemixIf.ControlZerg(source)) Enchant(game, source, "SC_012e", (IPlayable)source);
            }), RemixKit.GlowsWhen(RemixIf.ControlZerg, card => HandHistoryRules.RegisterDrawn(card.AssetId, drawn =>
                AddToHand(drawn.Controller, drawn, drawn.Card))));
            R.Token(118189, "SC_012e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2))
            });
            R.Card(113671, "SC_021", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) Buff(game, source, minion, Zerg(minion.Card) ? 2 : 1, Zerg(minion.Card) ? 1 : 0);
            }));

            // Protoss discounts, kept on their owner. SC_755e2 ("this turn") carries the client's one-turn tag and ends with
            // the turn; SC_755e is the lasting one of Photon Cannon and Sentry.
            void Discount(int dbf, string id, int amount, Func<IPlayable, bool> kind, TriggerType? spentBy)
            {
                var which = new SelfCondition(p => Protoss(p.Card) && kind(p));
                var aura = new Aura(AuraType.HAND, Effects.ReduceCost(amount)) { Condition = which };
                if (spentBy != null) aura.RemoveTrigger = (spentBy.Value, which);
                R.Token(dbf, id, new Power { Aura = aura });
            }
            void Grant(Game game, Controller me, IEntity source, string id) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            Discount(118197, "SC_755e2", 2, p => true, TriggerType.PLAY_CARD);
            Discount(118216, "SC_759e", 2, p => p is Spell, TriggerType.CAST_SPELL);
            Discount(113235, "SC_755e", 1, p => p is Minion, null);
            Discount(118200, "SC_751e", 3, p => p is Minion, TriggerType.PLAY_CARD);

            R.Card(113164, "SC_751", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = Do((game, me, source, target) =>
                    {
                        Grant(game, me, source, "SC_751e");
                        source[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                    })
                }
            });
            R.Card(113168, "SC_753", Cry((game, me, source, target) =>
            {
                if (!(target is ICharacter hit)) return;
                Damage(source, hit, 3, spell: true);
                if (hit is Minion && (hit.Health <= 0 || hit.ToBeDestroyed)) Grant(game, me, source, "SC_755e");
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(113173, "SC_755", Cry((game, me, source, target) => Grant(game, me, source, "SC_755e2")));
            R.Card(113174, "SC_756", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var drone = Summon(game, me, source, Cards.FromId("SC_756t"));
                    if (drone == null) break;
                    ForceAttack(drone, Pick(game, Enemies(me)));
                    game.DeathProcessingAndAuraUpdate();
                }
            })) });
            R.Keep(113175, "SC_756t");
            R.Card(113178, "SC_759", Cry((game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 6);
                Grant(game, me, source, "SC_759e");
            }));
            R.Card(113192, "SC_761", Cry((game, me, source, target) =>
            {
                bool combo = me.IsComboActive;
                Draw(game, me, c => c is Minion && Protoss(c.Card), drawn =>
                {
                    if (combo) Enchant(game, source, "SW_039t2e", drawn);
                });
            }));
            R.Card(113738, "SC_764", new Power
            {
                DeathrattleTask = Do((game, me, source, target) => Grant(game, me, source, "SC_755e"))
            });
        }
    }
}
