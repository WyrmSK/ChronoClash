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
    internal static partial class RemixStormwind
    {
        private static bool IsAgent(Card c) => c.Name != null && c.Name.StartsWith("SI:7", StringComparison.Ordinal);

        private static int AgentsPlayed(IPlayable except) => except.Controller.Game.HistoryFacts.Query.Plays()
            .Count(p => p.ControllerId == except.Controller.Id && p.EntityId != except.Id
                && except.Game.HistoryEntity(p.EntityId) is IPlayable played && IsAgent(played.Card));

        // Charged Call: a 1-Cost minion, 1 more for each Overload card its owner has played this game (up to 10).
        private static int ChargedCallCost(IPlayable card) =>
            Math.Min(10, 1 + Played(card.Controller).Count(p => p.Card[GameTag.OVERLOAD] > 0));

        private static void Rogue(Remix2019Registrar R)
        {
            R.Card(64013, "SW_310", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller).Where(c => c[GameTag.DEATHRATTLE] > 0).ToArray();
                if (dead.Length > 0) AddToHand(controller, source, Pick(game, dead));
            }) });
            R.Card(64014, "SW_311", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Damage(source, controller.Opponent.Hero, 2, true);
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("SW_311t"), creator: source));
            }) });
            R.Card(64015, "SW_311t", new Power
            {
                PowerTask = new DamageTask(2, EntityType.OP_HERO, true),
                TopdeckTask = ComplexTask.DrawAfter(new DamageTask(2, EntityType.OP_HERO, true))
            });
            R.Card(64031, "SW_411", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = AgentsPlayed((IPlayable)source); i > 0; i--) Enchant(game, source, "SW_411e", (IPlayable)source);
            }) });
            R.Token(64032, "SW_411e", new Power { Enchant = Stats(1, 1) });
            R.Card(64033, "SW_412", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_UNDAMAGED_TARGET, 0)));
            R.Card(64034, "SW_413", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion && source is Minion me && me.Health > 0) me.HasStealth = true;
                })
            } });
            R.Card(64163, "SW_417", new Power
            {
                Aura = new AdaptiveCostEffect(p => AgentsPlayed(p)),
                ComboTask = Run((game, controller, source, target, stack) =>
                {
                    if (target is Minion victim) victim.Destroy();
                })
            }, Targets((PlayReq.REQ_TARGET_FOR_COMBO, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(64363, "SW_434", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                    AddToHand(controller.Opponent, source, Cards.FromId("GAME_005"))),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    for (int i = 0; i < 2; i++) AddToHand(controller, source, Cards.FromId("GAME_005"));
                })
            });
        }

        private static void Shaman(Remix2019Registrar R)
        {
            R.Card(64214, "SW_025", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var held = controller.HandZone.Where(c => c is Minion && c.Card[GameTag.BATTLECRY] > 0).ToArray();
                    if (held.Length > 0) Enchant(game, source, "SW_025e", Pick(game, held));
                })
            } });
            R.Token(65725, "SW_025e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            R.Card(64215, "SW_026", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is IPlayable played && played != source && played.Card[GameTag.OVERLOAD] > 0)
                        Summon(game, controller, source, Cards.FromId("EX1_tk11"));
                })
            } });
            R.Card(64320, "SW_032", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var card in controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.ELEMENTAL))
                    .Concat(controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.ELEMENTAL))).ToArray())
                    Enchant(game, source, "SW_025e", card);
            }) });
            R.Card(64321, "SW_033", new Power(), card => card.Overload = 1);
            R.Card(64355, "SW_034", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 5);
                for (int i = 0; i < 4 && pool.Length > 0 && !controller.BoardZone.IsFull; i++)
                {
                    Summon(game, controller, source, Pick(game, pool),
                        with: born => Enchant(game, source, "SW_034e", born));
                }
            }) });
            R.Token(64358, "SW_034e", new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) });
            R.Card(64356, "SW_035", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int cost = ChargedCallCost((IPlayable)source);
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                if (pool.Length > 0) Discover(game, controller, source, pool, ChoiceAction.SUMMON);
            }) }, Shows(ChargedCallCost));
            R.Card(66288, "SW_095", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c.Card[GameTag.OVERLOAD] > 0)) });
            R.Card(64773, "SW_114", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int crystals = UnlockOverload(controller);
                if (crystals > 0 && target is ICharacter victim) Damage(source, victim, crystals, true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
        }

        private static void Warlock(Remix2019Registrar R)
        {
            R.Card(63677, "SW_003", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var rod = (IPlayable)source;
                    if (++rod[GameTag.TAG_SCRIPT_DATA_NUM_1] < 4) return;
                    rod[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                    foreach (var held in controller.HandZone.ToArray()) Enchant(game, source, "SW_025e", held);
                    Wear(controller, source);
                })
            } });
            R.Card(64893, "SW_084", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new DamageTask(2, EntityType.HERO)
            } });
            R.Card(64894, "SW_085", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int size = controller.HandZone.Count;
                var fiend = Summon(game, controller, source, Cards.FromId("SW_085t"));
                if (fiend == null) return;
                if (size == 0) { fiend.Destroy(); return; }
                for (int i = 1; i < size; i++) Enchant(game, source, "SW_048e", fiend);
            }) });
            R.Keep(67810, "SW_085t");
            R.Card(64895, "SW_086", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var demon in Mine(controller).Where(m => m != source && m.IsRace(Race.DEMON)))
                    Enchant(game, source, "SW_086e", demon);
            }) });
            R.Token(64907, "SW_086e", new Power { Enchant = Stats(2, 2) });
            R.Card(64896, "SW_087", new Power { PowerTask = new AddEnchantmentTask("SW_087e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(64908, "SW_087e", Leaves(new SummonTask("SW_087t", SummonSide.DEATHRATTLE), Effects.Attack_N(1), Effects.Health_N(1)));
            // The endless Dreadsteed comes back at the end of the turn it dies in.
            R.Card(71221, "SW_087t", new Power { DeathrattleTask = new AddEnchantmentTask("SW_087e2", EntityType.CONTROLLER) });
            R.Token(71222, "SW_087e2", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.ALL,
                EitherTurn = true,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var mark = (Enchantment)source;
                    var rider = mark.Target.Controller;
                    mark.Remove();
                    Summon(game, rider, rider.Hero, Cards.FromId("SW_087t"));
                })
            } });
            R.Card(64897, "SW_088", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("CS2_065"));
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(64898, "SW_089", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int size = controller.HandZone.Count;
                if (size == 0) return;
                foreach (var minion in AllMinions(game).Where(m => m != source).ToArray()) Damage(source, minion, size);
            }) });
            R.Card(64899, "SW_090", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 2, true);
                if (minion.Health <= 0) controller.Hero.TakeHeal((IPlayable)source, 3);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(64903, "SW_092", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.HandZone.Count >= 10 ? p.Card.Cost - 1 : 0) });
        }

        private static void Warrior(Remix2019Registrar R)
        {
            R.Card(64196, "SW_021", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.DeckZone.Where(c => c is Minion).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }) });
            R.Card(64198, "SW_023", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion bait)) return;
                foreach (var foe in Foes(controller))
                {
                    if (bait.Health <= 0 || bait.ToBeDestroyed) break;
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(foe, bait);
                }
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Card(64199, "SW_024", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var foes = Foes(controller);
                if (foes.Length == 0 || !(source is Minion me)) return;
                var foe = Pick(game, foes);
                Adventures.DungeonRun.BossHelpers.ForcedAttack(me, foe);
                if ((foe.Health <= 0 || foe.ToBeDestroyed) && me.Health > 0) Enchant(game, source, "SW_024e", me);
            })) });
            R.Token(64360, "SW_024e", new Power { Enchant = Stats(3, 3) });
            R.Card(64279, "SW_027", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion)
                    Damage(source, minion, (RemixIf.ControlPirate(source) ? 5 : 2), true);
            }) }, RemixKit.GlowsWhen(RemixIf.ControlPirate, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));
            R.Card(64277, "SW_029", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c.Card.IsRace(Race.PIRATE))) });
            R.Card(64278, "SW_030", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                controller.Hero.GainArmor((IPlayable)source, 3))) });
            R.Card(64975, "SW_093", new Power { PowerTask = new AddEnchantmentTask("SW_093e", EntityType.HERO) });
            R.Token(64976, "SW_093e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } });
            R.Card(65656, "SW_094", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                controller.Hero.GainArmor((IPlayable)source, 8)) });
            R.Card(65693, "SW_097", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = new AddCardTo("SW_097t", EntityType.DECK, 2)
            } });
            R.Card(65694, "SW_097t", new Power
            {
                PowerTask = new SummonTask("skele21"),
                TopdeckTask = ComplexTask.DrawAfter(new SummonTask("skele21"))
            });
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(63712, "SW_006", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 3);
                if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
            }) });
            R.Card(64357, "SW_036", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.ToArray();
                if (held.Length == 0) return;
                var card = Pick(game, held);
                Enchant(game, source, Pick(game, new[] { "SW_025e", "SW_036e2" }), card);
            })) });
            R.Token(76128, "SW_036e2", new Power { Enchant = new Enchant(Effects.AddCost(1)) });
            R.Card(64702, "SW_054", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (source is Minion me)
                    foreach (var beside in me.GetAdjacentMinions()) Enchant(game, source, "SW_054e", beside);
            }) });
            R.Token(64735, "SW_054e", new Power { Enchant = Stats(1, 1) });
            R.Keep(64703, "SW_055");
            R.Card(64704, "SW_056", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                controller.Hero.TakeHeal((IPlayable)source, controller.HandZone.Count)) });
            R.Card(64705, "SW_057", new Power { Aura = new Aura(AuraType.SELF, new Effect(GameTag.CANT_ATTACK, EffectOperator.SET, 0))
            {
                Condition = new SelfCondition(p => p.Controller.HandZone.Count >= 8),
                Restless = true
            } }, card => card.SetPrintedCantAttack());
            R.Card(64707, "SW_059", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, DiscoverPool(game, source, controller.HeroClass, c => IsMinion(c) && c.IsRace(Race.MECHANICAL)),
                    ChoiceAction.HAND, new AddEnchantmentTask("SW_025e", EntityType.TARGET))) });
            R.Card(64708, "SW_060", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.Where(c => School(c.Card, Nature)).ToArray();
                if (held.Length > 0) Enchant(game, source, "SW_025e", Pick(game, held));
            })) });
            R.Card(64709, "SW_061", new Power(), card => card.Tags[GameTag.SPELLPOWER] = 2);
            R.Card(64710, "SW_062", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.HandZone.Count(c => c != p)) });
            R.Card(64711, "SW_063", new Power { Aura = new Aura(AuraType.ADJACENT, new Effect(GameTag.WINDFURY, EffectOperator.SET, 1)) });
            R.Card(64712, "SW_064", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion beast)) return;
                for (int i = 0; i < 3; i++)
                {
                    var copy = Entity.FromCard(controller, beast.Card, creator: source);
                    Enchant(game, source, "SW_064e", copy);
                    Generic.ShuffleIntoDeck(controller, source, copy);
                }
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_TARGET_WITH_RACE, 20)));
            R.Token(66378, "SW_064e", new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(3)) });
            R.Card(64713, "SW_065", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var own = controller.DeckCards;
                Discover(game, controller, source, ClassPool(game, source, controller.HeroClass,
                    c => IsSpell(c) && !own.Any(o => o.IsSameCardAs(c))));
            }) });
            R.Card(64714, "SW_066", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) minion.Silence();
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(64715, "SW_067", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion minion) minion.HasTaunt = true;
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_NONSELF_TARGET, 0)));
            R.Card(64716, "SW_068", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                controller.Hero.GainArmor((IPlayable)source, 8)) });
            R.Card(64717, "SW_069", new Power
            {
                Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                {
                    if (controller.DeckZone.Count == 0) return;
                    var kept = controller.DeckZone.Remove(Pick(game, controller.DeckZone.ToArray()));
                    kept[GameTag.TAG_SCRIPT_DATA_NUM_1] = source.Id;
                    controller.SetasideZone.Add(kept);
                })),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var kept in controller.SetasideZone.Where(c => c[GameTag.TAG_SCRIPT_DATA_NUM_1] == source.Id).ToArray())
                    {
                        if (controller.HandZone.IsFull) return;
                        controller.SetasideZone.Remove(kept);
                        kept[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        Generic.AddHandPhase.Invoke(controller, kept);
                    }
                })
            });
            R.Card(64718, "SW_070", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) => AddToHand(controller, source, Cards.FromId("GAME_005"))),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                    AddToHand(controller.Opponent, source, Cards.FromId("GAME_005")))
            });
            R.Card(64719, "SW_071", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me) || !RemixIf.Health15OrLess(source)) return;
                Enchant(game, source, "SW_071e", me);
                me.HasTaunt = true;
            }) }, RemixKit.GlowsWhen(RemixIf.Health15OrLess));
            R.Token(64771, "SW_071e", new Power { Enchant = Stats(2, 4) });
            R.Card(64721, "SW_073", new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                    int cost = CostRules.PlayedCost(spell);
                    var pool = Remix2019.Pool(game, source, c => IsSpell(c) && c.Cost == cost);
                    if (pool.Length > 0) AddToHand(controller, source, Pick(game, pool));
                })
            } });
            R.Card(64722, "SW_074", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.ToArray();
                if (held.Length > 0 && !controller.HandZone.IsFull) Generic.Copy(controller, source, Pick(game, held), Zone.HAND);
            }) });
            R.Card(64724, "SW_076", new Power { PowerTask = new SummonTask("SW_076t", 2) });
            R.Keep(65549, "SW_076t");
            R.Card(64728, "SW_080", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.ALL, EitherTurn = true, SingleTask = new DrawTask() },
                new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.ALL, EitherTurn = true, SingleTask = new DrawTask() }) });
            R.Card(64729, "SW_081", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me)) return;
                Draw(game, controller, c => c is Minion && c.Card[GameTag.RUSH] > 0, card => RemixKit.GainRush(me));
                Draw(game, controller, c => c is Minion && c.Card[GameTag.TAUNT] > 0, card => me.HasTaunt = true);
                Draw(game, controller, c => c is Minion && c.Card[GameTag.DIVINE_SHIELD] > 0, card => me.HasDivineShield = true);
            }) });
            R.Card(64008, "SW_306", new Power { HandEntryTask = Run((game, controller, source, target, stack) =>
            {
                var mule = (IPlayable)source;
                if (mule[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0) return;
                mule[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                if (controller.HandZone.IsFull) return;
                var copy = Entity.FromCard(controller, mule.Card, creator: source);
                copy[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                Generic.AddHandPhase.Invoke(controller, copy);
            }) });
            R.Card(64010, "SW_307", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me)) return;
                foreach (var other in Mine(controller).Where(m => m != me)) Enchant(game, source, "SW_054e", me);
            }) });
            AtStart(R, 64372, "SW_319", (game, controller, source) => Generic.Draw(controller));
            R.Card(64166, "SW_418", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.DeckZone.Count > 0) Enchant(game, source, "SW_025e", controller.DeckZone.TopCard);
            }) });
        }

        private static void Deadmines(Remix2019Registrar R)
        {
            R.Card(65580, "DED_001", new Power(), card => card.Tags[GameTag.CHOOSE_ONE] = 1);
            R.Card(65581, "DED_001a", new Power { PowerTask = new TransformTask("DED_001at", EntityType.SOURCE) });
            R.Card(65582, "DED_001b", new Power { PowerTask = new TransformTask("DED_001bt", EntityType.SOURCE) });
            R.Keep(65586, "DED_001at");
            R.Keep(65587, "DED_001bt");
            R.Keep(65588, "DED_001c");
            R.Card(65599, "DED_006", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE, new Effect(GameTag.CHARGE, EffectOperator.SET, 1))
                { Condition = SelfCondition.IsRace(Race.PIRATE) } });
            R.Card(65601, "DED_007", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 1 + Mine(controller).Count(m => m != source && m.IsRace(Race.BEAST)); i > 0; i--)
                {
                    var foes = Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();
                    Damage(source, Pick(game, foes), 2);
                }
            }) });
            R.Card(65602, "DED_008", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller).LastOrDefault(c => c[GameTag.DEATHRATTLE] > 0);
                if (dead != null) AddToHand(controller, source, dead);
            }) });
            R.Card(65603, "DED_009", new Power
            {
                PowerTask = new AddEnchantmentTask("DED_009e", EntityType.TARGET),
                Traded = (controller, card) =>
                {
                    var mine = Mine(controller);
                    if (mine.Length > 0) RemixKit.GainRush(Pick(controller.Game, mine));
                }
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(66653, "DED_009e", new Power { Enchant = Stats(2, 3) });
            R.Card(65683, "DED_516", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell, card => controller.Hero.GainArmor((IPlayable)source, card.Cost))) });
            R.Card(65684, "DED_517", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int amount = 8 + controller.CurrentSpellPower, excess = amount - minion.Health;
                Damage(source, minion, amount);
                if (excess <= 0) return;
                var remnant = Summon(game, controller, source, Cards.FromId("DED_517t"));
                for (int i = 1; remnant != null && i < excess; i++) Enchant(game, source, "SW_048e", remnant);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Keep(69499, "DED_517t");
            R.Card(65699, "DED_521", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 12; i++)
                {
                    var others = AllMinions(game).Where(m => m != source && m.Health > 0).Cast<ICharacter>()
                        .Append(controller.Hero).Append(controller.Opponent.Hero).ToArray();
                    Damage(source, Pick(game, others), 1);
                }
            }) });
            R.Card(65702, "DED_523", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion beast)) return;
                beast.Destroy();
                Enchant(game, source, "SW_054e", (IPlayable)source);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, 20)));
            R.Card(65704, "DED_524", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int schools = SchoolsCast(controller);
                for (int i = 0; i < schools; i++) Generic.Draw(controller);
            }) }, Shows(SchoolsCast));
            R.Card(65579, "DED_500", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var all = AllMinions(game);
                if (all.Length < 2) return;
                var high = all.OrderByDescending(m => m.AttackDamage).First();
                var low = all.OrderBy(m => m.AttackDamage).First();
                int top = high.AttackDamage, bottom = low.AttackDamage;
                high.AttackDamage = bottom;
                low.AttackDamage = top;
            }) });
            R.Card(65591, "DED_502", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int attack = Math.Max(0, minion.AttackDamage - 1), health = Math.Max(0, minion.Health - 1);
                Enchant(game, source, "DED_502e", minion);
                var held = controller.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length == 0) return;
                var one = Pick(game, held);
                Buff(game, source, one, attack, health);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(65592, "DED_502e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });
            R.Card(65676, "DED_512", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    int count = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    var dead = Remix2019.FriendlyDead(game, controller).Where(c => c[GameTag.DEATHRATTLE] > 0).ToArray();
                    foreach (var card in Some(game, dead, count)) RemixKit.Revive(game, controller, source, card);
                }),
                Traded = RemixKit.TradeUpgrades()
            });
            R.Card(65677, "DED_513", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim && RemixIf.HoldingShadowSpell(source)) Damage(source, victim, 2);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingShadowSpell, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0))));
            R.Card(65597, "DED_004", new Power { Traded = (controller, card) =>
            {
                var spells = controller.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length > 0) Enchant(controller.Game, card, "SW_025e", Pick(controller.Game, spells));
            } });
            R.Card(65598, "DED_005", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var theirs = controller.Opponent.DeckZone.ToArray();
                if (theirs.Length == 0) return;
                var taken = Pick(game, theirs);
                AddToHand(controller, source, taken.Card);
                controller.Opponent.SetasideZone.Add(controller.Opponent.DeckZone.Remove(taken));
                Generic.ShuffleIntoDeck(controller.Opponent, source,
                    Entity.FromCard(controller.Opponent, ((IPlayable)source).Card, creator: source));
            }) });
            R.Card(65655, "DED_511", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                if (controller.Hero.Weapon == null) return;
                int cost = controller.Hero.Weapon.Card.Cost + 1;
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON && c.Cost == cost);
                if (pool.Length > 0) RemixKit.Equip(controller, (Weapon)Entity.FromCard(controller, Pick(game, pool), creator: source));
            })) });
            R.Card(65700, "DED_522", new Power { DeathrattleTask = new WeaponTask("DED_522t") });
            R.Keep(66679, "DED_522t");
            R.Card(65604, "DED_503", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion victim && RemixIf.HeroDamagedThisTurn(source))
                    Damage(source, victim, game.HistoryFacts.Query.HeroDamageTaken(controller.Id, game.HistoryFacts.Query.ThisTurn));
            }) }, RemixKit.GlowsWhen(RemixIf.HeroDamagedThisTurn, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0))));
            R.Card(65605, "DED_504", new Power
            {
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    for (int i = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1]; i > 0; i--)
                        Summon(game, controller, source, Cards.FromId("EX1_598"));
                }),
                Traded = RemixKit.TradeUpgrades(2)
            });
            Func<ISimpleTask> breaker = () => Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell, card => Damage(source, controller.Hero, card.Cost)));
            R.Card(65606, "DED_505", new Power { PowerTask = breaker(), DeathrattleTask = breaker() });
            R.Card(65691, "DED_518", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion main)) return;
                foreach (var minion in AllMinions(game))
                    Damage(source, minion, (minion == main ? 3 : 1), true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(65692, "DED_519", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    for (int i = 0; i < 2; i++)
                    {
                        var foes = Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();
                        Damage(source, Pick(game, foes), 2);
                    }
                })
            } });
            R.Card(64197, "DED_527", new Power { Traded = (controller, card) => GainDurability(card, 2) });
        }
    }
}
