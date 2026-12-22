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
    // Remix: March of the Lich King without Death Knight and Demon Hunter cards.
    internal static partial class RemixLichKing
    {
        private const int Arcane = 1;

        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };

        private static Power When(TriggerType type, TriggerSource who, Act act) => new Power { Trigger = new Trigger(type)
        {
            TriggerSource = who,
            SingleTask = Do(act)
        } };

        private static Power EndOfTurn(Act act) => new Power { Trigger = AtTurnEnd(Do(act)) };

        private static Action<Card> Aim(params PlayReq[] requirements) =>
            Targets(requirements.Select(r => (r, 0)).ToArray());

        private static Action<Card> Anything => Aim(PlayReq.REQ_TARGET_TO_PLAY);
        private static Action<Card> AnyMinion => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
        private static Action<Card> Friend => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
        private static Action<Card> FriendIfAny => Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET,
            PlayReq.REQ_FRIENDLY_TARGET, PlayReq.REQ_NONSELF_TARGET);
        private static Action<Card> FoeIfAny => Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static bool Manathirst(Controller me, int crystals) => KeywordRules.Manathirst(me, crystals);

        private static void Hit(IEntity source, IPlayable target, int amount, bool spell = false)
        {
            if (target is ICharacter victim) Damage(source, victim, amount, spell);
        }

        private static void Token(Game game, Controller me, IEntity source, string id, int count = 1)
        {
            for (int i = 0; i < count; i++) Summon(game, me, source, Cards.FromId(id));
        }

        // Undead of this player that died since their previous turn ended.
        private static bool UndeadFell(Game game, Controller me) => RemixIf.UndeadFell(me);

        private static Card[] Fallen(Game game, Controller me, Func<Card, bool> match) =>
            Remix2019.FriendlyDead(game, me).Where(match).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray();

        private static void Mark(Game game, Controller me, IEntity source, string id, EntityType on = EntityType.CONTROLLER) =>
            new AddEnchantmentTask(id, on).Process(game, me, source, null);

        private static void Grant(Game game, IEntity source, Minion minion, string mark) => Enchant(game, source, mark, minion);

        // A granted Deathrattle.
        private static void Gift(Remix2019Registrar R, int dbf, string id, Act rattle) => R.Token(dbf, id, new Power
        {
            Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
            DeathrattleTask = Do(rattle)
        });

        private static void Gain(Game game, Controller me, IEntity source, int attack)
        {
            for (int i = 0; i < attack; i++) Enchant(game, source, "AV_294e", me.Hero);
        }

        // Shockspitter's "Deal @ damage": 1, and 1 more for each attack its owner's hero has made this game (RemixKit.Shows).
        private static int ShockspitterDamage(IPlayable card) =>
            1 + card.Game.HistoryFacts.Query.AttacksStarted().Count(f => f.AttackerId == card.Controller.Hero.Id);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Casters(R);
            Fighters(R);
            Neutrals(R);
            Naxxramas(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(85041, "RLK_650", Rattle((game, me, source, target) => Token(game, me, source, "RLK_650t")));
            R.Card(85043, "RLK_650t", Rattle((game, me, source, target) => Token(game, me, source, "RLK_650t2")));
            R.Keep(85045, "RLK_650t2");
            R.Card(85047, "RLK_652", Cry((game, me, source, target) =>
            {
                foreach (var card in Remix2019.FriendlyDead(game, me).Where(c => c.Cost <= 2).ToArray())
                {
                    if (me.BoardZone.IsFull) return;
                    RemixKit.Revive(game, me, source, card);
                }
            }));
            R.Card(85049, "RLK_654", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(86224, "RLK_654a", Cry((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 12)));
            R.Card(86225, "RLK_654b", Cry((game, me, source, target) => Token(game, me, source, "RLK_654t", 2)));
            R.Keep(86175, "RLK_654t");
            R.Card(85050, "RLK_655", Cry((game, me, source, target) =>
            {
                if (!(target is Minion prey)) return;
                foreach (var undead in Mine(me).Where(m => m != prey && m.IsRace(Race.UNDEAD)))
                {
                    if (prey.Health <= 0) return;
                    if (prey.AttackDamage > 0) Enchant(game, source, "BAR_315e1", prey);
                    Enchant(game, source, "RLK_655e2", prey);
                    Buff(game, source, undead, 1, 1);
                    game.DeathProcessingAndAuraUpdate();
                }
            }), AnyMinion);
            R.Token(96181, "RLK_655e2", new Power { Enchant = new Enchant(Effects.Health_N(-1)) });
            R.Card(85051, "RLK_656", Cry((game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 4);
                Mark(game, me, source, "RLK_656e");
            }));
            R.Token(86212, "RLK_656e", When(TriggerType.TURN_START, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var later = (Enchantment)source;
                later.Target.Controller.Hero.GainArmor((IPlayable)later.Target.Controller.Hero, 4);
                later.Remove();
            }));
            R.Card(85649, "RLK_956", Cry((game, me, source, target) =>
            {
                if (RemixIf.UndeadDiedSinceLastTurn(source)) Token(game, me, source, "RLK_956t");
            }), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn));
            R.Keep(85650, "RLK_956t");

            R.Card(84007, "RLK_804", Cry((game, me, source, target) =>
            {
                Hit(source, target, 2, true);
                if (Manathirst(me, 6))
                    for (int i = 2 + me.CurrentSpellPower; i > 0; i--) Generic.Draw(me);
            }), AnyMinion);
            R.Card(84250, "RLK_818", Cry((game, me, source, target) =>
            {
                foreach (var enemy in Some(game, Enemies(me), 3)) Damage(source, enemy, 1, true);
            }));
            R.Card(84266, "RLK_819", Cry((game, me, source, target) =>
                Token(game, me, source, "RLK_819t", 1 + me.CurrentSpellPower)));
            R.Keep(84730, "RLK_819t");
            R.Card(84392, "RLK_825", Cry((game, me, source, target) => Hit(source, target, ShockspitterDamage((IPlayable)source))),
                Both(Aim(PlayReq.REQ_TARGET_IF_AVAILABLE), Shows(ShockspitterDamage)));
            R.Card(84398, "RLK_827", When(TriggerType.ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventTarget is Minion spotted && spotted.Health > 1)
                    Enchant(game, source, "RLK_827e", spotted);
            }));
            R.Token(95150, "RLK_827e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });
            R.Card(84400, "RLK_828", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Cast<IPlayable>().Concat(me.HandZone.Where(c => c is Minion))
                    .Concat(me.DeckZone.Where(c => c is Minion)).ToArray()) Buff(game, source, minion, 1, 1);
            }));

            R.Card(84421, "RLK_542", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(me, source, Cards.FromId("RLK_843"));
            }));
            R.Card(84426, "RLK_543", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => p is Spell && School(p.Card, Arcane))
            } });
            R.Card(84428, "RLK_544", Cry((game, me, source, target) => Token(game, me, source, "RLK_544t", 2)));
            R.Keep(84427, "RLK_544t");
            R.Card(84736, "RLK_545", Cry((game, me, source, target) =>
            {
                // The client has no "Cost adjusted" enchantment for Energy Shaper: the kept Cost is set on the card.
                foreach (var held in me.HandZone.Where(c => c is Spell).ToArray())
                {
                    int cost = KeptCostTransform.PickCost(held, 3);
                    var pool = ClassPool(game, source, me.HeroClass, c => IsSpell(c) && c.Cost == cost);
                    if (pool.Length == 0) continue;
                    KeptCostTransform.Transform(game, source, held, Pick(game, pool), null);
                }
            }));
            R.Card(85034, "RLK_547", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, IsSpell), ChoiceAction.HAND, Do((g, c, s, found) => Enchant(g, s, "AV_114e", found)))));
            R.Card(85035, "RLK_548", Cry((game, me, source, target) => AddToHand(me, source, Cards.FromId("RLK_843"))));
            R.Card(86274, "RLK_843", Cry((game, me, source, target) => Hit(source, target, Manathirst(me, 8) ? 3 : 2, true)), Anything);

            R.Card(84391, "RLK_917", Cry((game, me, source, target) =>
            {
                Discover(game, me, source, Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.DRAGON)));
                if (Manathirst(me, 7)) Token(game, me, source, "RLK_917t");
            }));
            R.Keep(87295, "RLK_917t");
            R.Card(84395, "RLK_918", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Buff(game, source, minion, 3, 0);
                Gain(game, me, source, 2);
            }), Friend);
            R.Card(84737, "RLK_921", Cry((game, me, source, target) => Damage(source, me.Hero, 2)));
            R.Card(84739, "RLK_922", Cry((game, me, source, target) =>
            {
                if (target is Minion minion)
                {
                    Buff(game, source, minion, 3, 3);
                    minion.HasDivineShield = true;
                }
                Damage(source, me.Hero, 3, true);
            }), AnyMinion);
            R.Card(84749, "RLK_923", Cry((game, me, source, target) =>
            {
                Gain(game, me, source, 3);
                if (Manathirst(me, 4)) Enchant(game, source, "AV_338e2", me.Hero);
            }));
            R.Card(84740, "RLK_924", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (summoned == null || summoned == source || !(source is Minion liadrin)
                    || summoned.AttackDamage >= liadrin.AttackDamage) return;
                summoned.HasDivineShield = true;
                RemixKit.GainRush(summoned);
            }));
        }

        private static void Casters(Remix2019Registrar R)
        {
            R.Card(84132, "RLK_812", Cry((game, me, source, target) =>
            {
                var fallen = Fallen(game, me, c => c.Cost <= 3);
                if (fallen.Length > 0) Summon(game, me, source, Pick(game, fallen));
            }));
            R.Card(84133, "RLK_813", Rattle((game, me, source, target) =>
            {
                var fallen = Fallen(game, me, c => c.IsRace(Race.UNDEAD) && !c.IsSameCardAs(((IPlayable)source).Card));
                if (fallen.Length > 0) Summon(game, me, source, Pick(game, fallen));
            }));
            R.Card(84206, "RLK_815", Cry((game, me, source, target) =>
            {
                int amount = RemixIf.UndeadDiedSinceLastTurn(source) ? 4 : 2;
                foreach (var enemy in Enemies(me)) Damage(source, enemy, amount, true);
            }), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn));
            R.Card(84361, "RLK_823", Cry((game, me, source, target) => Mark(game, me, source, "RLK_823e")));
            R.Token(84369, "RLK_823e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion played && played.Card.IsRace(Race.UNDEAD))
                            played[GameTag.REBORN] = 1;
                    })
                },
                new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Do((game, me, source, target) => ((Enchantment)source).Remove())
                }) });
            R.Card(84586, "RLK_829", new Power
            {
                Aura = new AdaptiveCostEffect(p => UndeadFell(p.Game, p.Controller) ? p.Card.Cost - 1 : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                })
            });
            R.Card(84857, "RLK_832", Cry((game, me, source, target) =>
            {
                var recent = game.HistoryFacts.Query.Deaths().Where(f => f.Turn >= game.Turn - 1)
                    .Select(f => game.HistoryEntity(f.EntityId)).OfType<Minion>()
                    .Where(m => m.Controller == me && m.Card.IsRace(Race.UNDEAD)).Select(m => m.Card).ToArray();
                foreach (var card in recent) Summon(game, me, source, card);
            }));

            R.Card(84385, "RLK_217", Rattle((game, me, source, target) =>
            {
                var others = me.DeckZone.Where(c => c is Minion && c.Card[GameTag.DEATHRATTLE] == 1
                    && !c.Card.IsSameCardAs(((IPlayable)source).Card)).ToArray();
                if (others.Length == 0 || me.HandZone.IsFull) return;
                var copy = Entity.FromCard(me, Pick(game, others).Card, creator: source);
                Generic.AddHandPhase.Invoke(me, copy);
                Enchant(game, source, "RLK_217e", copy);
            }));
            R.Token(84386, "RLK_217e", new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) });
            R.Card(83942, "RLK_529", Cry((game, me, source, target) =>
            {
                if (RemixIf.UndeadDiedSinceLastTurn(source)) Hit(source, target, 1);
            }), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn, card =>
            {
                // A minion, and only once a friendly Undead died: no target is asked for otherwise.
                Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET)(card);
                card.TargetingAvailabilityPredicate = (c, _) => UndeadFell(c.Game, c);
            }));
            R.Card(86209, "RLK_573", new Power
            {
                PowerTask = Do((game, me, source, target) => Hit(source, target, 1, true)),
                ComboTask = Do((game, me, source, target) =>
                {
                    Hit(source, target, 1, true);
                    Generic.Draw(me);
                })
            }, Anything);

            R.Card(86132, "RLK_550", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Where(m => m != source)) Grant(game, source, minion, "RLK_550e");
            }));
            Gift(R, 86133, "RLK_550e", (game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) Buff(game, source, minion, 1, 1);
            });
            R.Card(86147, "RLK_552", Cry((game, me, source, target) =>
            {
                if (RemixIf.UndeadDiedSinceLastTurn(source)) Token(game, me, source, "RLK_909t", 2);
            }), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn));
            R.Keep(84211, "RLK_909t");
            R.Card(86150, "RLK_553", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Draw(game, me, c => c is Minion, card =>
                    {
                        if (card.Card.Cost >= 5) Token(game, me, source, "RLK_553t");
                    });
            }));
            R.Keep(86140, "RLK_553t");
            R.Card(86186, "RLK_554", Rattle((game, me, source, target) => Token(game, me, source, "RLK_554t")));
            R.Keep(90202, "RLK_554t");
            R.Card(84209, "RLK_909", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Grant(game, source, minion, "RLK_909e");
            }), card =>
            {
                AnyMinion(card);
                card.Overload = 1;
            });
            Gift(R, 84210, "RLK_909e", (game, me, source, target) => Token(game, me, source, "RLK_909t", 2));
            R.Card(84212, "RLK_910", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) Grant(game, source, minion, "RLK_910e");
            }));
            Gift(R, 84218, "RLK_910e", (game, me, source, target) =>
            {
                var foes = Enemies(me).Where(c => c.Health > 0).ToArray();
                if (foes.Length > 0) Damage(source, Pick(game, foes), 3);
            });
            R.Card(84219, "RLK_911", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c is Minion).Select(c => c.Card).ToArray())
                {
                    var copy = Summon(game, me, source, card);
                    if (copy == null) return;
                    var foes = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (foes.Length > 0) Adventures.DungeonRun.BossHelpers.ForcedAttack(copy, Pick(game, foes));
                    if (copy.Zone == me.BoardZone) copy.Destroy();
                    game.DeathProcessingAndAuraUpdate();
                }
            }));
            R.Card(84234, "RLK_913", When(TriggerType.AFTER_ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventTarget is Minion slain && (slain.Health <= 0 || slain.ToBeDestroyed))
                    Summon(game, me, source, slain.Card);
            }));

            R.Card(84238, "RLK_531", Cry((game, me, source, target) =>
            {
                var fallen = Fallen(game, me, c => c.IsRace(Race.UNDEAD));
                if (fallen.Length == 0) return;
                Summon(game, me, source, Pick(game, fallen),
                    with: born => born[GameTag.REBORN] = 1);
            }));
            R.Card(84261, "RLK_533", Cry((game, me, source, target) =>
            {
                var drawn = new System.Collections.Generic.List<IPlayable>();
                for (int i = 0; i < 3; i++) Draw(game, me, c => c == me.DeckZone.TopCard, drawn.Add);
                var held = drawn.Where(c => c.Zone == me.HandZone).Select(c => c.Card).ToArray();
                if (held.Length == 0) return;
                Discover(game, me, source, held.Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                    ChoiceAction.STACK, Do((g, c, s, chosen) =>
                    {
                        var out_ = c.HandZone.LastOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
                        if (out_ != null) Generic.DiscardBlock.Invoke(c, out_);
                    }));
            }));
            R.Card(84267, "RLK_534", new Power
            {
                PowerTask = Do((game, me, source, target) =>
            {
                for (int i = 5 + me.CurrentSpellPower; i > 0; i--)
                {
                    var foes = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            }),
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = Do((game, me, source, target) =>
            {
                for (int i = 5 + me.CurrentSpellPower; i > 0; i--)
                {
                    var foes = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), 1);
                }
            })
                }
            });
            R.Card(84288, "RLK_536", Cry((game, me, source, target) =>
            {
                if (!(target is Minion buried)) return;
                new ActivateDeathrattleTask(EntityType.TARGET).Process(game, me, source, buried);
                buried.Destroy();
            }), Friend);
            R.Card(84289, "RLK_537", Cry((game, me, source, target) =>
            {
                if (!(target is Minion bound)) return;
                int attack = Math.Max(0, bound.AttackDamage), health = Math.Max(0, bound.Health);
                bound.Destroy();
                var undead = me.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.UNDEAD)).ToArray();
                if (undead.Length > 0) Buff(game, source, Pick(game, undead), attack, health);
            }), AnyMinion);
            R.Card(84302, "RLK_539", EndOfTurn((game, me, source, target) => Damage(source, me.Opponent.Hero, 6)));
            R.Card(84357, "RLK_540", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    var undead = me.HandZone.Where(c => c is Minion && c != source && c.Card.IsRace(Race.UNDEAD)).ToArray();
                    if (undead.Length == 0) return;
                    var eaten = Pick(game, undead);
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1] = eaten.Id;
                    Generic.DiscardBlock.Invoke(me, eaten);
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    int id = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1];
                    if (id > 0) Summon(game, me, source, game.IdEntityDic[id].Card);
                })
            });
        }

        private static void Fighters(Remix2019Registrar R)
        {
            R.Card(84291, "RLK_600", Cry((game, me, source, target) =>
            {
                new WeaponTask("RLK_600t").Process(game, me, source, null);
                var minions = me.HandZone.Where(c => c is Minion).ToArray();
                if (minions.Length > 0) Buff(game, source, Pick(game, minions), 4, 2);
            }));
            R.Keep(86415, "RLK_600t");
            R.Card(84292, "RLK_601", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card[GameTag.TAUNT] == 1, card =>
                {
                    if (Manathirst(me, 7)) Buff(game, source, card, card.Card.ATK, card.Card.Health);
                })));
            R.Keep(84293, "RLK_602");
            R.Card(84623, "RLK_603", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable.Count(m => m.Damage > 0)
                    + (p.Controller.Hero.Damage > 0 ? 1 : 0)),
                PowerTask = Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                })
            });
            R.Card(84296, "RLK_605", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                int times = 1 + Mine(me).Count(m => m.Damage > 0) + (me.Hero.Damage > 0 ? 1 : 0);
                Buff(game, source, minion, times, times);
            }), AnyMinion);
            R.Card(84299, "RLK_607", EndOfTurn((game, me, source, target) =>
            {
                var spells = me.Opponent.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) Generic.DiscardBlock.Invoke(me.Opponent, Pick(game, spells));
            }));
            R.Card(84300, "RLK_608", Cry((game, me, source, target) =>
            {
                var last = game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Opponent.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card)
                    .LastOrDefault(c => c != null && IsSpell(c) && !c.IsSecret && !c.ChooseOne && !c.IsQuest);
                if (last != null) CastCopy(game, me, source, last);
            }));
            R.Card(84301, "RLK_609", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Fire))
                    foreach (var minion in AllMinions(game)) Damage(source, minion, 1);
            }));
            R.Card(86417, "RLK_960", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    Summon(game, me, source, Cards.FromId("RLK_960t"),
                        with: born => { if (Manathirst(me, 6)) Buff(game, source, born, 1, 2); });
                }
            }));
            R.Keep(90849, "RLK_960t");
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(78607, "RLK_070", Rattle((game, me, source, target) => Token(game, me, source, "RLK_070t")));
            R.Keep(78608, "RLK_070t");
            R.Card(79790, "RLK_104", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != source)) Damage(source, minion, 2);
            }));
            R.Card(80091, "RLK_123", Cry((game, me, source, target) =>
            {
                if (RemixIf.UndeadDiedSinceLastTurn(source)) Hit(source, target, 2);
            }), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn, Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET)));
            R.Card(86572, "RLK_220", When(TriggerType.ATTACK, TriggerSource.SELF, (game, me, source, target) =>
                Damage(source, me.Opponent.Hero, 2)));
            R.Card(86573, "RLK_221", Cry((game, me, source, target) =>
            {
                void Random(int cost)
                {
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                    if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
                }
                if (Manathirst(me, 5)) Random(3);
                if (Manathirst(me, 10)) Random(8);
            }));
            R.Card(82689, "RLK_518", Cry((game, me, source, target) =>
            {
                if (!(source is Minion sentinel) || !Manathirst(me, sentinel[GameTag.TAG_SCRIPT_DATA_NUM_1])) return;
                Buff(game, source, sentinel, 2, 2);
                sentinel.HasDivineShield = true;
            }));
            R.Card(85640, "RLK_955", Cry((game, me, source, target) =>
            {
                if (source is Minion armorer && Manathirst(me, armorer[GameTag.TAG_SCRIPT_DATA_NUM_1]))
                    Buff(game, source, armorer, 2, 2);
            }));
            R.Card(86228, "RLK_590", new Power
            {
                Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller.HandZone.Count - 1)),
                PowerTask = Do((game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source, IsSpell);
                    while (!me.HandZone.IsFull && pool.Length > 0) AddToHand(me, source, Pick(game, pool));
                })
            });
            void Invincible(Game game, Controller me, IEntity source)
            {
                var others = Mine(me).Where(m => m != source && m.IsRace(Race.UNDEAD)).ToArray();
                if (others.Length == 0) return;
                var one = Pick(game, others);
                Buff(game, source, one, 5, 5);
                one.HasTaunt = true;
            }
            R.Card(86367, "RLK_592", new Power
            {
                PowerTask = Do((game, me, source, target) => Invincible(game, me, source)),
                DeathrattleTask = Do((game, me, source, target) => Invincible(game, me, source))
            });
            R.Card(86383, "RLK_593", Cry((game, me, source, target) =>
            {
                foreach (var minion in me.DeckZone.Where(c => c is Minion).ToArray())
                    Buff(game, source, minion, minion.Card.ATK, minion.Card.Health);
            }));
            R.Card(85048, "RLK_653", Rattle((game, me, source, target) =>
            {
                var mine = Mine(me);
                if (mine.Length > 0) Enchant(game, source, "RLK_653e", Pick(game, mine));
            }));
            Gift(R, 86167, "RLK_653e", (game, me, source, target) => Token(game, me, source, "RLK_653"));
            R.Card(84692, "RLK_830", Rattle((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.UNDEAD)
                    && !c.Card.IsSameCardAs(((IPlayable)source).Card), card => Summon(game, me, source, card.Card))));
            R.Card(85154, "RLK_834", Cry((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, me.HeroClass, IsSpell), ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (RemixIf.UndeadDiedSinceLastTurn(s)) Enchant(g, s, "AV_114e", found);
                }))), RemixKit.GlowsWhen(RemixIf.UndeadDiedSinceLastTurn));
            R.Card(90850, "RLK_867", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Enchant(game, source, "RLK_867e", minion);
            }), FriendIfAny);
            Gift(R, 96192, "RLK_867e", (game, me, source, target) => Token(game, me, source, "RLK_018t"));
            R.Card(84765, "RLK_926", EndOfTurn((game, me, source, target) => Damage(source, me.Hero, 2)));
            R.Card(85597, "RLK_950", Cry((game, me, source, target) =>
            {
                if (!(target is Minion moved)) return;
                var owner = moved.Controller;
                var other = owner.DeckZone.Where(c => c is Minion).ToArray();
                if (other.Length == 0 || owner.DeckZone.IsFull) return;
                var swap = (Minion)owner.DeckZone.Remove(Pick(game, other));
                var card = moved.Card;
                Generic.TransformBlock.Invoke(owner, swap.Card, moved);
                Generic.ShuffleIntoDeck(owner, source, Entity.FromCard(owner, card, creator: source));
            }), FoeIfAny);
            R.Card(85604, "RLK_951", Cry((game, me, source, target) =>
            {
                if (!(target is Minion victim)) return;
                if (Manathirst(me, 6)) victim.Silence();
                victim.IsFrozen = true;
            }), FoeIfAny);
            R.Card(87301, "RLK_970", When(TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Minion rider) || rider == source) return;
                Buff(game, source, rider, 1, 1);
                Enchant(game, source, "RLK_970e", rider);
            }));
            Gift(R, 87302, "RLK_970e", (game, me, source, target) => Token(game, me, source, "RLK_970t"));
            R.Keep(87303, "RLK_970t");
        }
    }
}
