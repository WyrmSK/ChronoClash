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
    // Cards that needed a counter or a hook of their own: Barrels of Sludge, the Ogre-Gang, discards, hero Attack and
    // Armor gained, neighbours in hand and attacks that splash. The counters are Actions/HandHistoryRules.
    internal static class RemixCounters
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static int ZokAttack(IPlayable zok) => Cards.FromId("ETC_386t").ATK + Math.Max(0, zok.Controller.Hero[GameTag.ATK]);
        private static int ZokHealth(IPlayable zok) => Cards.FromId("ETC_386t").Health + HandHistoryRules.ArmorThisTurn(zok.Controller);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Action<Card> Cleaves => card => card.Tags[CombatRules.Cleave] = 1;

        private static void SummonSelf(IPlayable card)
        {
            var me = card.Controller;
            Summon(me.Game, me, card, card.Card);
        }

        // $4 to the enemy character with the least Health.
        private static void Sludge(IPlayable barrel)
        {
            var me = barrel.Controller;
            var target = new ICharacter[] { me.Opponent.Hero }.Concat(Foes(me).Where(m => !m.ToBeDestroyed))
                .OrderBy(c => c.Health).First();
            Damage(barrel, target, 4, spell: true);
        }

        private static void Fuel(IPlayable fuel)
        {
            Generic.Draw(fuel.Controller);
            Generic.Draw(fuel.Controller);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Barrels of Sludge and Furnace Fuel work when played, discarded or burned.
            void Volatile(int dbf, string id, Action<IPlayable> run) =>
                R.Card(dbf, id, Cry((game, me, source, target) => run((IPlayable)source)),
                    card => HandHistoryRules.RegisterLost(card.AssetId, run));
            Volatile(100963, "WW_044t", Sludge);
            Volatile(102903, "WW_441", Fuel);

            void Bury(Controller me, IEntity source)
            {
                if (me.DeckZone.IsFull) return;
                Generic.InsertIntoDeck(me, Entity.FromCard(me, Cards.FromId("WW_044t"), creator: source), 0);
            }
            R.Card(101269, "WW_041", new Power
            {
                PowerTask = Do((game, me, source, target) => Bury(me, source)),
                DeathrattleTask = Do((game, me, source, target) => Bury(me, source))
            });
            R.Card(101271, "WW_043", new Power { Trigger = On(TriggerType.TAKE_DAMAGE, (game, me, source, target) =>
            {
                AddToHand(me, source, Cards.FromId("WW_044t"));
                Bury(me, source);
            }, TriggerSource.SELF) });
            R.Card(101272, "WW_044", new Power { DeathrattleTask = Do((game, me, source, target) =>
                AddToHand(me, source, Cards.FromId("WW_044t"))) });
            bool Fel(IPlayable card) => card is Spell && School(card.Card, 7);
            R.Card(102144, "WW_091", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = new SelfCondition(Fel) },
                // Lifesteal is marked on each Fel spell as it is cast.
                Trigger = On(TriggerType.CAST_SPELL, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && Fel(spell)) spell[GameTag.LIFESTEAL] = 1;
                }),
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) AddToHand(me, source, Cards.FromId("WW_044t"));
                })
            });

            // The Ogre-Gang.
            R.Card(101549, "WW_418", new Power { Trigger = ForgetfulRules.Trigger() });
            R.Card(61625, "DMF_068", new Power { Trigger = ForgetfulRules.Trigger() });
            R.Card(101550, "WW_419", new Power { Trigger = On(TriggerType.ATTACK, (game, me, source, target) =>
            {
                game.OnRandomHappened(true);
                if (game.Random.Next(2) == 0 || !(source is Minion rider)) return;
                DeathContextRules.CancelDeclaredAttack(rider);
                rider.IsExhausted = true;
                Enchant(game, rider, "WW_419e", me.Hero);
            }, TriggerSource.SELF) });
            R.Token(101972, "WW_419e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3)) { IsOneTurnEffect = true }
            });
            R.Card(101555, "WW_421", Cry((game, me, source, target) =>
            {
                // The Ogre-Gang minions of yours that died, one of each.
                var gang = Remix2019.FriendlyDead(game, me)
                    .Where(c => c.Name.StartsWith("Ogre-Gang", StringComparison.Ordinal))
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();
                foreach (var fallen in gang)
                {
                    Summon(game, me, source, fallen,
                        with: born => BonusEffects.Give(born, (IPlayable)source, GameTag.WINDFURY));
                }
            }));

            // Discards.
            R.Card(84248, "RLK_532", new Power(), card => HandHistoryRules.RegisterLost(card.AssetId, SummonSelf));
            R.Card(102641, "WON_098", new Power(), card => HandHistoryRules.RegisterLost(card.AssetId, SummonSelf));
            R.Card(86597, "NX2_017", Cry((game, me, source, target) =>
            {
                int amount = RemixIf.DiscardedThisGame(source) ? 3 : 2;
                foreach (var minion in AllMinions(game)) Damage(source, minion, amount, spell: true);
            }), RemixKit.GlowsWhen(RemixIf.DiscardedThisGame));
            R.Card(102648, "WON_105", Cry((game, me, source, target) =>
            {
                var thrown = me.GraveyardZone.Where(p => p[HandHistoryRules.Discarded] == 1).Select(p => p.Card).ToArray();
                foreach (var card in thrown)
                {
                    if (me.HandZone.IsFull) break;
                    AddToHand(me, source, card);
                    Enchant(game, source, "DMF_056e", me.HandZone.Last());
                }
            }));

            // Zok Fogsnout: two {0}/{1} Quilboar: the Fan's own stats plus the Attack and Armor the hero gained this turn.
            // remix 8.45: the Quilboar ARE {0}/{1} (as the text says, and Zok has no enchantment of its own in the client): they
            // enter with those stats instead of one borrowed +0/+1 "Dazed" per point of Armor, and the hand text shows the
            // numbers (Shows/ShowsSecond), which stayed at 1/1.
            R.Keep(97100, "ETC_386t");
            R.Card(94250, "ETC_386", Cry((game, me, source, target) =>
            {
                int attack = ZokAttack((IPlayable)source), health = ZokHealth((IPlayable)source);
                for (int i = 0; i < 2 && !me.BoardZone.IsFull; i++)
                {
                    var boar = (Minion)Entity.FromCard(me, Cards.FromId("ETC_386t"),
                        new EntityData { [GameTag.ATK] = attack, [GameTag.HEALTH] = health, [GameTag.CREATOR] = source.Id });
                    boar.AttackDamage = attack;
                    boar.BaseHealth = health;
                    Generic.SummonBlock(game, boar, -1, (IPlayable)source);
                }
            }), Both(Shows(ZokAttack), ShowsSecond(ZokHealth)));

            // Neighbours in hand.
            R.Card(112062, "GDB_341", new Power
            {
                Aura = new AdaptiveCostEffect(p => p[HandHistoryRules.AdjacentPlays])
            });
            R.Card(110835, "GDB_439", new Power
            {
                Aura = new AdaptiveCostEffect(p => p[HandHistoryRules.AdjacentTurn] == p.Game.Turn ? p.Card.Cost : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is Minion hit) Enchant(game, source, "GDB_439e", hit);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(110836, "GDB_439e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(1), new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1))
            });
            R.Card(111310, "GDB_462", Cry((game, me, source, target) =>
            {
                var card = (IPlayable)source;
                int times = RemixIf.PlayedAdjacentThisTurn(source) ? 2 : 1;
                for (int i = 0; i < times; i++)
                    Discover(game, me, source, Remix2019.Pool(game, source,
                        c => c.Type == CardType.MINION && c.IsRace(Race.DRAENEI)));
            }), RemixKit.GlowsWhen(RemixIf.PlayedAdjacentThisTurn));
            R.Card(111914, "GDB_142", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller[HandHistoryRules.Churn]),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game))
                        if (minion != source) minion.Destroy();
                })
            });

            // Attacks that also hit the neighbours.
            R.Card(59452, "SCH_605", new Power(), Cleaves);
            R.Card(94735, "JAM_004", new Power(), Cleaves);
            R.Card(97739, "TTN_471", new Power { PowerTask = Do((game, me, source, target) =>
                RemixTitans.Magnetize(game, source)) }, Cleaves);
            R.Card(109169, "TOY_100", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                foreach (var foe in Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray())
                    Damage(source, foe, 2);
            }) }, Cleaves);
            RemixNathria.Infused(R, 78268, "REV_352", new Power(), 78269, new Power(), card =>
            {
                if (card.Id == "REV_352t") card.Tags[CombatRules.Cleave] = 1;
            });
            R.Card(109166, "TOY_102", new Power { Aura = new AdjacentAura(
                new Effect(GameTag.IMMUNE_WHILE_ATTACKING, EffectOperator.ADD, 1)) });
            R.Card(110763, "WORK_011", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                if (source is Minion keeper)
                    foreach (var near in keeper.GetAdjacentMinions()) Enchant(game, source, "WORK_011e", near);
            })) });
            R.Token(110764, "WORK_011e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(110783, "WORK_022", Cry((game, me, source, target) => Enchant(game, source, "WORK_022e", me.Hero)));
            R.Token(110784, "WORK_022e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3), new Effect(CombatRules.Cleave, EffectOperator.SET, 1))
                {
                    IsOneTurnEffect = true
                }
            });
        }
    }
}
