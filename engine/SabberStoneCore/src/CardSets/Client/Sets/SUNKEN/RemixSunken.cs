using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Voyage to the Sunken City and Throne of the Tides without Demon Hunter cards.
    internal static partial class RemixSunken
    {
        private delegate void Then(Game game, Controller controller, IEntity source);
        private delegate void Aimed(Game game, Controller controller, IEntity source, IPlayable target);

        private static void On(Remix2019Registrar R, int dbf, string id, Then run, Action<Card> more = null) =>
            R.Card(dbf, id, new Power { PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source)) }, more);

        private static void At(Remix2019Registrar R, int dbf, string id, Aimed run, Action<Card> more) =>
            R.Card(dbf, id, new Power { PowerTask = Run((game, controller, source, target, stack) =>
                run(game, controller, source, target)) }, more);

        private static void Rattle(Remix2019Registrar R, int dbf, string id, Then run) =>
            R.Card(dbf, id, new Power { DeathrattleTask = Run((game, controller, source, target, stack) => run(game, controller, source)) });

        // What this player did while holding the card (RemixKit.Holding).
        private static Card[] WhileHeld(Game game, Controller controller, IEntity source) => PlayedWhileHeld((IPlayable)source);

        // A "while holding this" card. One that prints "(N left!)" (ENTITY_TAG_THRESHOLD) shows the spells cast so far.
        private static void Held(Remix2019Registrar R, int dbf, string id, Then run, Action<Card> more = null) =>
            R.Card(dbf, id, Holding(new Power { PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source)) }),
                Both(card => { if (card[(GameTag)2459] == (int)GameTag.TAG_SCRIPT_DATA_NUM_1) Shows(SpellsWhileHeld)(card); }, more));

        // A targeted "while holding this" card ("If you played a Naga while holding this"). remix 8.41: these were At cards, so
        // they counted every Naga of the game, not the ones played while holding them.
        private static void HeldAt(Remix2019Registrar R, int dbf, string id, Aimed run, Action<Card> more) =>
            R.Card(dbf, id, Holding(new Power { PowerTask = Run((game, controller, source, target, stack) =>
                run(game, controller, source, target)) }), more);

        private static int Spells(Game game, Controller controller, IEntity source, int school = 0) =>
            WhileHeld(game, controller, source).Count(c => IsSpell(c) && (school == 0 || School(c, school)));

        // Priestess Valishj "(@)": the spells its owner has cast this turn.
        private static int SpellsThisTurn(IPlayable card)
        {
            var game = card.Game;
            return game.HistoryFacts.Query.Plays(game.HistoryFacts.Query.ThisTurn).Count(p => p.ControllerId == card.Controller.Id
                && game.IdEntityDic.TryGetValue(p.EntityId, out var played) && IsSpell(played.Card));
        }

        private static bool Naga(Game game, Controller controller, IEntity source) =>
            WhileHeld(game, controller, source).Any(c => IsMinion(c) && c.IsRace(Race.NAGA));

        // Dredge: look at the bottom three cards and put one on top.
        internal static void Dredge(Game game, Controller controller, IEntity source, Action<IPlayable> then = null)
        {
            var bottom = controller.DeckZone.Take(3).Select(p => p.Card).ToArray();
            if (bottom.Length == 0) return;
            Discover(game, controller, source, bottom, ChoiceAction.STACK, Run((g, c, s, chosen, stack) =>
            {
                var card = c.DeckZone.Take(3).FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
                if (card == null) return;
                c.DeckZone.PutOnTop(card);
                then?.Invoke(card);
            }));
        }

        private static IPlayable Bottom(Controller controller, IEntity source, string id)
        {
            if (controller.DeckZone.IsFull) return null;
            var card = Entity.FromCard(controller, Cards.FromId(id), creator: source);
            Generic.InsertIntoDeck(controller, card, 0);
            return card;
        }

        private static ICharacter[] Enemies(Controller controller) =>
            Foes(controller).Cast<ICharacter>().Append(controller.Opponent.Hero).ToArray();

        private static void Split(Game game, IEntity source, Func<ICharacter[]> pool, int amount)
        {
            for (int i = 0; i < amount; i++)
            {
                var live = pool().Where(c => c.Health > 0).ToArray();
                if (live.Length == 0) return;
                Damage(source, Pick(game, live), 1);
            }
        }

        private static void Refresh(Controller controller, int mana) =>
            controller.UsedMana -= Math.Max(0, Math.Min(controller.UsedMana, mana));

        // Abyssal Curse: each one a player receives hurts more than the last.
        private static void Curse(Game game, IEntity source, Controller victim)
        {
            if (victim.HandZone.IsFull) return;
            var curse = Entity.FromCard(victim, Cards.FromId("TSC_955t"), creator: source);
            curse[GameTag.TAG_SCRIPT_DATA_NUM_1] = ++victim.Hero[GameTag.TAG_SCRIPT_DATA_NUM_2];
            Generic.AddHandPhase.Invoke(victim, curse);
        }

        private static IPlayable[] Everywhere(Controller controller, Func<IPlayable, bool> match) =>
            controller.HandZone.Concat(controller.DeckZone).Concat(Mine(controller)).Where(match).ToArray();

        private static void Lasting(Remix2019Registrar R, int dbf, string mark, Aura aura) => R.Token(dbf, mark, new Power { Aura = aura });

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            DruidHunter(R);
            MagePaladinPriest(R);
            RogueShaman(R);
            WarlockWarrior(R);
            Neutrals(R);
        }

        private static void DruidHunter(Remix2019Registrar R)
        {
            HeldAt(R, 73464, "TSC_651", (game, controller, source, target) =>
            {
                bool naga = RemixIf.NagaWhileHeld(source);
                if (target is Minion minion) Damage(source, minion, 4, true);
                for (int i = 0; naga && i < 4; i++) Enchant(game, source, "AV_294e", controller.Hero);
            }, RemixKit.GlowsWhen(RemixIf.NagaWhileHeld, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));
            On(R, 73465, "TSC_652", (game, controller, source) => Refresh(controller,
                controller.HandZone.Where(c => c is Spell).Select(c => c.Cost).DefaultIfEmpty(0).Max()));
            Rattle(R, 73466, "TSC_653", (game, controller, source) =>
            {
                var next = Bottom(controller, source, "TSC_653");
                if (next == null) return;
                int bonus = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] + 2;
                next[GameTag.TAG_SCRIPT_DATA_NUM_1] = bonus;
                Buff(game, source, next, bonus, bonus);
            });
            On(R, 73774, "TSC_654", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card.Cost <= controller.RemainingMana) Generic.Draw(controller);
            }));
            Held(R, 73713, "TSC_658", (game, controller, source) =>
            {
                foreach (var spell in WhileHeld(game, controller, source).Where(IsSpell))
                {
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == spell.Cost);
                    if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
                }
            });
            On(R, 72336, "TSC_927", (game, controller, source) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray()) Buff(game, source, minion, 1, 1);
                Bottom(controller, source, "TSC_927t");
            });
            On(R, 72337, "TSC_927t", (game, controller, source) =>
            {
                foreach (var minion in Everywhere(controller, c => c is Minion)) Buff(game, source, minion, 1, 1);
            });
            R.Card(71709, "TSC_023", Holding(new Power { PowerTask = new DecisionSpellTask("client/TSC_023/v1",
                Run((game, controller, source, target, stack) =>
                {
                    if (target is ICharacter first) Damage(source, first, 2, true);
                }),
                EffectSystem.EffectContext.Task(ctx =>
                {
                    bool naga = false;
                    ctx.RunLegacy(Run((game, controller, source, target, stack) => naga = RemixIf.NagaWhileHeld(source)));
                    return naga ? TaskState.COMPLETE : TaskState.STOP;
                }),
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, includeHeroes: true, excludePlayTarget: true)),
                AtChosen((game, controller, source, second) => Damage(source, (ICharacter)second, 2, true))) }), RemixKit.GlowsWhen(RemixIf.NagaWhileHeld, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0))));
            R.Card(74755, "TSC_070", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) => Dredge(game, controller, source, card =>
                {
                    if (card.Card.IsRace(Race.BEAST)) Enchant(game, source, "AV_710e", card);
                }))
            } });
            On(R, 74884, "TSC_072", (game, controller, source) =>
            {
                Draw(game, controller, c => c is Minion && c.Card.IsRace(Race.NAGA));
                Draw(game, controller, c => c is Spell);
            });
            R.Card(74886, "TSC_073", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && CostRules.PlayedCost(spell) > 0)
                        Damage(source, controller.Opponent.Hero, CostRules.PlayedCost(spell));
                })
            } });
            Rattle(R, 72896, "TSC_945", (game, controller, source) => Bottom(controller, source, "TSC_945t"));
            Rattle(R, 78159, "TSC_945t", (game, controller, source) =>
            {
                var beasts = controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, beasts));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            });
            Held(R, 72928, "TSC_947", (game, controller, source) =>
            {
                bool naga = RemixIf.NagaWhileHeld(source);
                for (int i = 0; i < 2; i++)
                {
                    Summon(game, controller, source, Cards.FromId("TSC_947t"),
                        with: born => { if (naga) Buff(game, source, born, 1, 1); });
                }
            }, RemixKit.GlowsWhen(RemixIf.NagaWhileHeld));
            R.Keep(86800, "TSC_947t");
            R.Card(75558, "TID_000", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
            {
                if (controller.RemainingMana > 0) Buff(game, source, (IPlayable)source, 1, 2);
            })) });
            At(R, 76117, "TID_001", (game, controller, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    if (target is ICharacter victim && victim.Health > 0) Damage(source, victim, 1, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            Held(R, 75560, "TID_002", (game, controller, source) =>
            {
                if (!RemixIf.NatureSpellWhileHeld(source)) return;
                foreach (var other in Mine(controller).Where(m => m != source)) Buff(game, source, other, 1, 1);
            }, RemixKit.GlowsWhen(RemixIf.NatureSpellWhileHeld));
            Held(R, 76224, "TID_074", (game, controller, source) =>
            {
                if (RemixIf.ThreeSpellsWhileHeld(source)) Damage(source, Pick(game, Enemies(controller)), 5);
            }, RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld));
            On(R, 76225, "TID_075", (game, controller, source) =>
            {
                for (int amount = 3 + controller.CurrentSpellPower; amount > 0; amount--)
                {
                    var foes = Foes(controller).Where(m => m.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    Damage(source, Pick(game, foes), amount);
                }
            });
            On(R, 76223, "TID_099", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card is Minion small && small.Card.Cost == 1 && !controller.BoardZone.IsFull)
                    Generic.SummonBlock.Invoke(game, (Minion)controller.DeckZone.Remove(small), -1, source);
            }));
        }

        private static void MagePaladinPriest(Remix2019Registrar R)
        {
            R.Card(72649, "TSC_054", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                    if (summoned != null && summoned != source && summoned.Card.IsRace(Race.MECHANICAL))
                        Split(game, source, () => Enemies(controller), 3);
                })
            } });
            On(R, 72650, "TSC_055", (game, controller, source) =>
            {
                Draw(game, controller, c => c is Minion && c.Card.IsRace(Race.MECHANICAL));
                foreach (var mech in controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.MECHANICAL)).ToArray())
                    Enchant(game, source, "AV_114e", mech);
            });
            R.Card(72651, "TSC_056", new Power { PowerTask = new AddEnchantmentTask("TSC_056e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(78671, "TSC_056e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    foreach (var minion in AllMinions(game)) Damage(source, minion, 3);
                })
            });
            Held(R, 77609, "TSC_087", (game, controller, source) =>
            {
                var spells = WhileHeld(game, controller, source).Where(IsSpell).ToArray();
                if (!RemixIf.ThreeSpellsWhileHeld(source)) return;
                foreach (var spell in spells.Take(3)) AddToHand(controller, source, spell);
            }, RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld));
            R.Card(71996, "TSC_620", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var me = (IPlayable)source;
                        if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0 || !(game.CurrentEventData?.EventSource is Minion naga)
                            || naga == source || !naga.Card.IsRace(Race.NAGA)) return;
                        Refresh(controller, 2);
                        me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                    })
                },
                new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        var me = (IPlayable)source;
                        if (me[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0) return;
                        Refresh(controller, 2);
                        me[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                    })
                }) });
            On(R, 72925, "TSC_642", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card.Card.IsRace(Race.MECHANICAL)) Generic.Draw(controller);
            }));
            Held(R, 72924, "TSC_643", (game, controller, source) =>
            {
                if (RemixIf.SpellWhileHeld(source))
                    Discover(game, controller, source, ClassPool(game, source, controller.HeroClass, IsSpell));
            }, RemixKit.GlowsWhen(RemixIf.SpellWhileHeld));
            On(R, 77016, "TSC_776", (game, controller, source) => Bottom(controller, source, "TSC_776t"));
            On(R, 77017, "TSC_776t", (game, controller, source) =>
            {
                var mechs = Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.MECHANICAL));
                for (int i = 0; i < 3 && mechs.Length > 0 && !controller.HandZone.IsFull; i++)
                {
                    var mech = Entity.FromCard(controller, Pick(game, mechs), creator: source);
                    Generic.AddHandPhase.Invoke(controller, mech);
                    Enchant(game, source, "AV_114e", mech);
                }
            });
            Held(R, 72929, "TSC_948", (game, controller, source) =>
            {
                bool naga = RemixIf.NagaWhileHeld(source);
                Generic.Draw(controller);
                if (naga) Generic.Draw(controller);
            }, RemixKit.GlowsWhen(RemixIf.NagaWhileHeld));
            At(R, 75556, "TID_708", (game, controller, source, target) =>
            {
                if (target is Minion minion) Generic.TransformBlock.Invoke(minion.Controller, Cards.FromId("TID_708t"), minion);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Keep(75557, "TID_708t");

            R.Card(73431, "TSC_060", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(source is Minion me) || !RemixIf.HoldingHolySpell(source)) return;
                me.HasTaunt = true;
                me.HasDivineShield = true;
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingHolySpell));
            R.Card(73434, "TSC_061", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                    .Where(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is IPlayable played && School(played.Card, Holy))
                    .Sum(f => f.PaidCost)),
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion minion)) return;
                    Buff(game, source, minion, 4, 4);
                    minion.HasDivineShield = true;
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            On(R, 80112, "TSC_076", (game, controller, source) =>
            {
                foreach (var id in new[] { "TSC_076t3", "TSC_076t2", "TSC_076t" }) Summon(game, controller, source, Cards.FromId(id));
            });
            
            On(R, 76250, "TSC_079", (game, controller, source) =>
            {
                foreach (var mech in controller.DeckZone.Take(5).Where(c => c is Minion && c.Card.IsRace(Race.MECHANICAL)).ToArray())
                    Generic.Draw(controller, mech);
                controller.DeckZone.Shuffle();
            });
            On(R, 77018, "TSC_083", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card is Minion) Buff(game, source, card, ((Minion)source).AttackDamage, ((Minion)source).Health);
            }));
            On(R, 72926, "TSC_644", (game, controller, source) => Bottom(controller, source, "TSC_644t"));
            On(R, 74957, "TSC_644t", (game, controller, source) => Summon(game, controller, source, ((IPlayable)source).Card));
            At(R, 73424, "TSC_952", (game, controller, source, target) => (target as ICharacter)?.TakeHeal((IPlayable)source, 2),
                card =>
                {
                    Targets((PlayReq.REQ_TARGET_TO_PLAY, 0))(card);
                    card.Tags[GameTag.ECHO] = 1;
                });
            R.Card(76258, "TID_077", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId)?.Card.Class == CardClass.PALADIN)) });
            R.Card(73427, "TID_098", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget == source) Generic.Draw(controller);
                })
            } });
            On(R, 80117, "TID_949", (game, controller, source) =>
            {
                for (int i = 0; i < 14 && !controller.BoardZone.IsFull && !controller.Opponent.BoardZone.IsFull; i++)
                {
                    bool any = false;
                    foreach (var side in new[] { controller, controller.Opponent })
                    {
                        var found = side.DeckZone.Where(c => c is Minion).ToArray();
                        if (found.Length == 0 || side.BoardZone.IsFull) continue;
                        Generic.SummonBlock.Invoke(game, (Minion)side.DeckZone.Remove(Pick(game, found)), -1, source);
                        any = true;
                    }
                    if (!any) return;
                }
            });

            On(R, 72481, "TSC_209", (game, controller, source) =>
            {
                var doomed = AllMinions(game).Select(m => m.Card).ToArray();
                foreach (var minion in AllMinions(game)) minion.Destroy();
                foreach (var side in new[] { controller, controller.Opponent })
                {
                    foreach (var copy in side.DeckZone.Where(c => doomed.Any(d => d.IsSameCardAs(c.Card))).ToArray())
                        side.SetasideZone.Add(side.DeckZone.Remove(copy));
                    foreach (var copy in side.HandZone.Where(c => doomed.Any(d => d.IsSameCardAs(c.Card))).ToArray())
                        side.SetasideZone.Add(side.HandZone.Remove(copy));
                }
            });
            On(R, 72482, "TSC_210", (game, controller, source) => Dredge(game, controller, source, card =>
            {
                if (card is Spell)
                    for (int i = 0; i < 3; i++) Enchant(game, source, "AV_114e", card);
            }));
            At(R, 72483, "TSC_211", (game, controller, source, target) =>
            {
                if (!(target is Minion own)) return;
                own.Silence();
                Split(game, source, () => Foes(controller).Cast<ICharacter>().ToArray(), own.AttackDamage);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            Held(R, 72484, "TSC_212", (game, controller, source) =>
            {
                if (RemixIf.ThreeSpellsWhileHeld(source))
                    for (int i = 0; i < 3; i++) Generic.Draw(controller);
            }, RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld));
            On(R, 72485, "TSC_213", (game, controller, source) =>
            {
                int cast = game.HistoryFacts.Query.Plays(game.HistoryFacts.Query.ThisTurn)
                    .Count(p => p.ControllerId == controller.Id && game.HistoryEntity(p.EntityId) is IPlayable played && IsSpell(played.Card));
                Buff(game, source, (IPlayable)source, cast, cast);
            });
            R.Card(72487, "TSC_215", new Power
            {
                HandEntryTask = Run((game, controller, source, target, stack) =>
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] =
                        game.HistoryFacts.Query.Plays().Count(p => p.ControllerId == controller.Id)),
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    bool naga = RemixIf.NagaWhileHeld(source);
                    if (target is Minion minion) Buff(game, source, minion, 1, 2);
                    if (naga) AddToHand(controller, source, ((IPlayable)source).Card);
                })
            }, RemixKit.GlowsWhen(RemixIf.NagaWhileHeld, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0))));
            On(R, 80118, "TSC_702", (game, controller, source) =>
            {
                IPlayable first = null, second = null;
                Draw(game, controller, c => c is Minion, c => first = c);
                Draw(game, controller, c => c is Minion, c => second = c);
                if (first == null || second == null) return;
                int health = first.Card.Health;
                first[GameTag.HEALTH] = second.Card.Health;
                second[GameTag.HEALTH] = health;
            });
            void Ritual(int dbf, string id, int copies, bool sink) => At(R, dbf, id, (game, controller, source, target) =>
            {
                if (target is Minion minion)
                {
                    minion.Silence();
                    for (int i = 0; i < copies; i++) Summon(game, controller, source, minion.Card);
                }
                if (sink) Bottom(controller, source, "TSC_775t");
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Ritual(77374, "TSC_775", 1, true);
            Ritual(77378, "TSC_775t", 2, false);
            On(R, 71945, "TSC_828", (game, controller, source) => Refresh(controller, SpellsThisTurn((IPlayable)source)),
                Shows(SpellsThisTurn));
            Held(R, 76583, "TID_085", (game, controller, source) =>
            {
                if (!RemixIf.HolySpellWhileHeld(source)) return;
                foreach (var ally in Mine(controller).Cast<ICharacter>().Append(controller.Hero)) ally.TakeHeal((IPlayable)source, 6);
            }, RemixKit.GlowsWhen(RemixIf.HolySpellWhileHeld));
            At(R, 80120, "TID_920", (game, controller, source, target) =>
            {
                if (target is Minion drowned && drowned.Zone == drowned.Controller.BoardZone) Generic.PutOnBottomFromBoard(controller, drowned);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
        }
    }
}
