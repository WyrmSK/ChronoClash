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
    // Perils in Paradise: the Drinks and a further set of cards the first two passes left out.
    internal static class RemixPerilsThird
    {
        // Fearless Flamejuggler "(@)": the damage its owner's hero has taken this turn (RemixKit.Shows).
        private static int HurtThisTurn(IPlayable card) => card.Controller.Hero.DamageTakenThisTurn;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Drinks(R);
            Others(R);
        }

        private static Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
        {
            PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
        };

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(me.Opponent.BoardZone.Interactable.Where(m => m.Health > 0)).ToArray();

        // A Drink has three uses: playing one hands its player the next glass.
        private static void Drinks(Remix2019Registrar R)
        {
            void Drink(string id, int[] dbfs, string[] glasses, Action<Game, Controller, IEntity, IPlayable> sip,
                Action<Card> config = null)
            {
                for (int i = 0; i < 3; i++)
                {
                    string next = i < 2 ? glasses[i + 1] : null;
                    R.Card(dbfs[i], glasses[i], Cast((game, me, source, target) =>
                    {
                        sip(game, me, source, target);
                        if (next != null) AddToHand(me, source, Cards.FromId(next));
                    }), config);
                }
            }

            string[] Glasses(string id, string second = "t", string third = "t2") => new[] { id, id + second, id + third };

            Drink("VAC_520", new[] { 106369, 106370, 106371 }, Glasses("VAC_520"), (game, me, source, target) =>
            {
                int damage = 2 + me.CurrentSpellPower;
                for (int i = 0; i < damage; i++)
                {
                    var alive = me.Opponent.BoardZone.Interactable.Where(m => m.Health > 0).ToArray();
                    if (alive.Length == 0) return;
                    Damage(source, Pick(game, alive), 1);
                }
            });
            Drink("VAC_916", new[] { 106433, 107066, 107069 }, Glasses("VAC_916", "t2", "t3"), (game, me, source, target) =>
            {
                if (target != null) target[GameTag.DIVINE_SHIELD] = 1;
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            Drink("VAC_323", new[] { 106532, 108858, 108859 }, Glasses("VAC_323"), (game, me, source, target) =>
            {
                foreach (var foe in Enemies(me)) Damage(source, foe, 1, true);
            });
            Drink("VAC_404", new[] { 106521, 108856, 108857 }, Glasses("VAC_404", "t1", "t2"), (game, me, source, target) =>
            {
                if (target is Minion minion) Damage(source, minion, 2, true);
                Damage(source, me.Hero, 2, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Drink("VAC_951", new[] { 107923, 111600, 111601 }, Glasses("VAC_951"), (game, me, source, target) =>
            {
                if (target is Minion minion) Damage(source, minion, 3, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Drink("VAC_338", new[] { 107767, 110330, 110331 }, Glasses("VAC_338"), (game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, source, Pick(game, held), 2, 1);
            });
        }

        private static void Others(Remix2019Registrar R)
        {
            // A random Drink when it dies.
            R.Card(109334, "VAC_461", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                AddToHand(controller, source, Cards.FromId(Pick(game,
                    new[] { "VAC_520", "VAC_916", "VAC_323", "VAC_404", "VAC_951", "VAC_338" })))) });

            // Every draw has an even chance of bringing one more.
            R.Card(107933, "VAC_441", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.Random.Next(2) == 0 && controller.DeckZone.Count > 0) Generic.Draw(controller);
                })
            } });

            // Raylla, Sand Sculptor.
            R.Card(107187, "VAC_424", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 2);
                    if (pool.Length == 0) return;
                    Summon(game, controller, source, Pick(game, pool),
                        with: born => born.HasDivineShield = true);
                })
            } });

            // Marooned Archmage.
            R.Card(107878, "VAC_435", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p is Spell
                    && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.SPELL))
            } });

            // Bayfin Bodybuilder.
            R.Card(106387, "VAC_531", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentPlayer != controller || !(target is Minion arrival) || arrival.Zone?.Type != Zone.PLAY) return;
                    arrival.Silence();
                    arrival.Destroy();
                })
            } });

            // Coconut Cannoneer.
            R.Card(106388, "VAC_532", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Minion cannon) || !(game.CurrentEventData?.EventSource is Minion attacker)
                        || attacker.Zone != cannon.Zone || Math.Abs(attacker.ZonePosition - cannon.ZonePosition) != 1) return;
                    Damage(source, Pick(game, Enemies(controller)), 1);
                })
            } });

            // Fearless Flamejuggler.
            R.Card(107812, "VAC_942", Cast((game, me, source, target) =>
            {
                int hurt = HurtThisTurn((IPlayable)source);
                if (hurt > 0 && source is Minion juggler) Buff(game, source, juggler, hurt, hurt);
            }), Shows(HurtThisTurn));

            // Cursed Souvenir.
            R.Card(107815, "VAC_944", Cast((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Buff(game, source, minion, 3, 3);
                Enchant(game, source, "VAC_944e", minion);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(107817, "VAC_944e", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (source is Enchantment curse && curse.Target is Minion bearer)
                        Damage(curse.Target as IEntity, bearer.Controller.Hero, 3);
                })
            } });

            // Muensterosity.
            R.Card(107769, "VAC_339", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion cheese)) return;
                var made = Summon(game, controller, source, Cards.FromId("VAC_339t"));
                if (made != null)
                    Buff(game, source, made, Math.Max(0, cheese.AttackDamage - made.AttackDamage),
                        Math.Max(0, cheese.Health - made.Health));
            })) });
            R.Keep(109192, "VAC_339t");

            // Hamm, the Hungry.
            R.Card(107770, "VAC_340", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var food = controller.Opponent.DeckZone.Where(c => c is Minion).ToArray();
                if (food.Length == 0 || !(source is Minion hamm)) return;
                controller.Opponent.SetasideZone.Add(controller.Opponent.DeckZone.Remove(Pick(game, food)));
                Buff(game, source, hamm, 2, 2);
            })) });

            // Felfire Bonfire.
            R.Card(107925, "VAC_952", Cast((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 4, true);
                if (minion.Health <= 0 || minion.ToBeDestroyed)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_952e"), (IPlayable)source, me);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(115824, "VAC_952e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(3))
                {
                    Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle)
                },
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion played && played.HasDeathrattle)
                            (source as Enchantment)?.Remove();
                    })
                }
            });

            // Sea Shanty.
            R.Card(109262, "VAC_558", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.PlayHistory.Count(e => e.SourceCard.Type == CardType.SPELL
                    && e.TargetCard != null)),
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    for (int i = 0; i < 3; i++) Summon(game, controller, source, Cards.FromId("VAC_558t"));
                })
            });
            R.Keep(109261, "VAC_558t");
        }
    }
}
