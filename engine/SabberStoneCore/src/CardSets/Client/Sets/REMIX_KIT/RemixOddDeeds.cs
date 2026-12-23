using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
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
    // One-off cards from many sets.
    internal static class RemixOddDeeds
    {
        // Burning marks a card with the marker that will destroy it; Stashed marks a hand set aside for a while.
        private const GameTag Burning = (GameTag)33333, Stashed = (GameTag)33334, OnLoan = (GameTag)33335;

        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        // The first step of a spell that may ask: true goes on to the questions, false ends it there.
        private static ISimpleTask Either(Func<Game, Controller, IEntity, bool> asks) => EffectContext.Task(ctx =>
        {
            bool on = false;
            ctx.RunLegacy(Do((game, me, source, target) => on = asks(game, me, source)));
            return on ? TaskState.COMPLETE : TaskState.STOP;
        });

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id, Controller on = null)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, on ?? me);
            return (on ?? me).AppliedEnchantments?.LastOrDefault();
        }

        private static IPlayable PlayedEvent(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        private static void Discard(Controller owner, IPlayable card) =>
            owner.SetasideZone.Add(owner.HandZone.Remove(card));

        private static void Secret(Action<int, string, Action<Card>> register, int dbf, string id, Act spring)
        {
            new Remix2019Registrar(register).Card(dbf, id, new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
                {
                    TriggerSource = TriggerSource.ENEMY,
                    Condition = new SelfCondition(p => p is Minion),
                    SingleTask = ComplexTask.Secret(Do(spring))
                }
            });
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(86440, "NX2_003", Cry((game, me, source, target) =>
            {
                var facts = game.HistoryFacts.Query;
                if (!RemixIf.SpellLastTurn(source)) return;
                var pool = ClassPool(game, source, me.HeroClass,
                    c => c.Type == CardType.MINION && c.IsRace(Race.ELEMENTAL));
                Discover(game, me, source, pool, ChoiceAction.HAND);
            }), RemixKit.GlowsWhen(RemixIf.SpellLastTurn));

            R.Card(70015, "AV_284", Cry((game, me, source, target) =>
            {
                if (!(source is Minion self)) return;
                for (int i = 0; i < 2; i++)
                {
                    bool first = i == 0;
                    Draw(game, me, c => c is Spell, spell =>
                    {
                        int cost = spell.Cost, stat = first ? self.AttackDamage : self.Health;
                        spell.Cost = stat;
                        if (first) self.AttackDamage = cost;
                        else self.Health = cost;
                    });
                }
            }));

            R.Card(65705, "DED_525", new Power { PowerTask = AimedHits("client/DED_525/v1", 5, 2, heroes: false, different: false) });

            // Burned cards go at the start of your third turn from now.
            void Fire(int dbf, string id, string marker, Func<Game, Controller, IPlayable[]> burn, bool theirs)
            {
                R.Card(dbf, id, Cry((game, me, source, target) =>
                {
                    var watch = Grant(game, me, source, marker);
                    if (watch == null) return;
                    foreach (var held in burn(game, me)) held[Burning] = watch.Id;
                }));
                R.Token(Cards.FromId(marker).AssetId, marker, new Power { Trigger = On(TriggerType.TURN_START,
                    (game, me, source, target) =>
                    {
                        var watch = (Enchantment)source;
                        if (++watch[GameTag.TAG_SCRIPT_DATA_NUM_1] < 3) return;
                        var owner = theirs ? me.Opponent : me;
                        foreach (var held in owner.HandZone.Where(c => c[Burning] == watch.Id).ToArray())
                            Discard(owner, held);
                        watch.Remove();
                    }) });
            }
            Fire(75637, "TID_718", "TID_718e", (game, me) => me.Opponent.HandZone.ToArray(), true);
            Fire(110795, "WORK_026", "WORK_026e", (game, me) =>
            {
                var drawn = new System.Collections.Generic.List<IPlayable>();
                for (int i = 0; i < 3; i++) Draw(game, me, c => true, drawn.Add);
                return drawn.ToArray();
            }, false);

            // Quickdraw asks for each target in turn, the 3 first; a minion may be chosen again. Otherwise three random ones.
            R.Card(100540, "WW_348", new Power { PowerTask = new DecisionSpellTask("client/WW_348/v1", new ISimpleTask[]
            {
                Either((game, me, source) =>
            {
                if (KeywordRules.Quickdraw(source)) return true;
                var hit = new System.Collections.Generic.List<int>();
                foreach (int amount in new[] { 3, 2, 1 })
                {
                    var all = AllMinions(game).Where(m => !m.ToBeDestroyed && m.Health > 0).ToArray();
                    var fresh = all.Where(m => !hit.Contains(m.Id)).ToArray();
                    if (all.Length == 0) return false;
                    var struck = Pick(game, fresh.Length > 0 ? fresh : all);
                    hit.Add(struck.Id);
                    Damage(source, struck, amount, spell: true);
                }
                return false;
            }) }.Concat(new[] { 3, 2, 1 }.SelectMany(amount => new ISimpleTask[]
            {
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION)),
                EffectContext.Task(ctx =>
                {
                    if (ctx.LastChosenEntityId != 0)
                        ctx.RunLegacy(Do((game, me, source, target) => Damage(source, (ICharacter)target, amount, spell: true)), ctx.LastChosenEntityId);
                    return TaskState.COMPLETE;
                })
            })).ToArray()) });

            // A random Quickdraw card; playing it this turn does it all again.
            void Draw379(Game game, Controller me, IEntity source)
            {
                var pool = Remix2019.Pool(game, source,
                    c => c.Text != null && c.Text.IndexOf("Quickdraw", StringComparison.Ordinal) >= 0);
                if (pool.Length == 0) return;
                var got = Hold(me, source, Pick(game, pool));
                if (got == null) return;
                var watch = Grant(game, me, source, "WW_379e");
                if (watch != null) watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = got.Id;
            }
            R.Card(101476, "WW_379", Cry((game, me, source, target) => Draw379(game, me, source)));
            R.Token(101478, "WW_379e", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    var watch = (Enchantment)source;
                    if (PlayedEvent(game)?.Id != watch[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    var again = (IEntity)watch;
                    watch.Remove();
                    Draw379(game, me, again);
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())) });

            R.Card(110853, "WORK_040", new Power { Trigger = On(TriggerType.DRAW, (game, me, source, target) =>
            {
                if (target is IPlayable drawn && drawn.Zone == drawn.Controller.HandZone)
                    TemporaryRules.Make(drawn);
            }, TriggerSource.ALL) });

            R.Card(105262, "MIS_916", Cry((game, me, source, target) =>
            {
                game.OnRandomHappened(true);
                var winner = game.Random.Next(2) == 0 ? me : me.Opponent;
                Generic.Draw(winner);
                Generic.Draw(winner);
            }));

            R.Card(106548, "VAC_917t", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is Minion tanned) Enchant(game, source, "VAC_917e", tanned);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(110736, "VAC_917e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(2)) });
            R.Card(106444, "VAC_921", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Do((game, me, source, target) => AddToHand(me, source, Cards.FromId("VAC_917t")))
            } });

            // Both players' spells cost (5) until the end of your next turn.
            R.Card(106375, "VAC_524", Cry((game, me, source, target) =>
            {
                Grant(game, me, source, "VAC_524e");
                Grant(game, me, source, "VAC_524e2", me.Opponent);
            }));
            // Both enchantments are the caster's (Generic.AddEnchantmentBlock), so the opponent's reads the opponent's hand
            // (OP_HAND) and both end with the caster's next turn.
            Power FiveMana(AuraType hand) => new Power
            {
                Aura = new Aura(hand, Effects.SetCost(5)) { Condition = new SelfCondition(p => p is Spell) },
                Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
                {
                    var spell = (Enchantment)source;
                    if (++spell[GameTag.TAG_SCRIPT_DATA_NUM_1] >= 2) spell.Remove();
                })
            };
            R.Token(106376, "VAC_524e", FiveMana(AuraType.HAND));
            R.Token(109149, "VAC_524e2", FiveMana(AuraType.OP_HAND));

            R.Card(111303, "GDB_129", Cry((game, me, source, target) =>
            {
                var theirs = me.Opponent.DeckZone;
                if (theirs.Count == 0 || me.HandZone.IsFull) return;
                var taken = theirs.Remove(theirs[theirs.Count - 1]);
                me.Opponent.SetasideZone.Add(taken);
                var loan = Hold(me, source, taken.Card);
                var watch = loan == null ? null : Grant(game, me, source, "GDB_129e");
                if (watch == null) return;
                loan[OnLoan] = watch.Id;
                watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = taken.Id;
            }));
            R.Token(114405, "GDB_129e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
            {
                var watch = (Enchantment)source;
                var loan = me.HandZone.FirstOrDefault(c => c[OnLoan] == watch.Id);
                var owner = me.Opponent;
                if (loan != null && !owner.DeckZone.IsFull
                    && game.IdEntityDic.TryGetValue(watch[GameTag.TAG_SCRIPT_DATA_ENT_1], out var original))
                {
                    Discard(me, loan);
                    owner.DeckZone.Add(owner.SetasideZone.Remove(original), 0);
                }
                watch.Remove();
            }) });

            R.Card(57721, "BT_781", new Power { Trigger = new Trigger(TriggerType.PREDAMAGE)
            {
                TriggerSource = TriggerSource.HERO,
                FastExecution = true,
                Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(source is Weapon bulwark) || bulwark.ToBeDestroyed) return;
                    game.CurrentEventData.EventNumber = 0;
                    bulwark.Damage += 1;
                })
            } });

            // Hands that are set aside and come back.
            void SetAside(Controller me, int marker)
            {
                foreach (var held in me.HandZone.ToArray())
                {
                    held[Stashed] = marker;
                    Discard(me, held);
                }
            }
            void GiveBack(Controller me, Enchantment watch, Action<IPlayable> unused)
            {
                foreach (var loan in me.HandZone.Where(c => c[OnLoan] == watch.Id).ToArray()) unused(loan);
                foreach (var held in me.SetasideZone.Where(c => c[Stashed] == watch.Id).ToArray())
                {
                    held[Stashed] = 0;
                    if (!me.HandZone.IsFull) me.HandZone.Add(me.SetasideZone.Remove(held));
                }
                watch.Remove();
            }
            R.Card(59643, "SCH_159", Cry((game, me, source, target) =>
            {
                var watch = Grant(game, me, source, "SCH_159e");
                if (watch == null) return;
                var copied = me.Opponent.HandZone.Select(c => c.Card).ToArray();
                SetAside(me, watch.Id);
                foreach (var card in copied)
                {
                    var loan = Hold(me, source, card);
                    if (loan != null) loan[OnLoan] = watch.Id;
                }
            }));
            R.Token(59644, "SCH_159e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
                GiveBack(me, (Enchantment)source, loan => Discard(me, loan))) });
            R.Card(58794, "SCH_305", Cry((game, me, source, target) =>
            {
                var watch = Grant(game, me, source, "SCH_305e");
                if (watch == null) return;
                SetAside(me, watch.Id);
                foreach (var card in Some(game, me.DeckZone.ToArray(), 4))
                {
                    if (me.HandZone.IsFull) break;
                    me.HandZone.Add(me.DeckZone.Remove(card));
                    card[OnLoan] = watch.Id;
                }
            }));
            R.Token(58932, "SCH_305e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
                GiveBack(me, (Enchantment)source, loan =>
                {
                    if (me.DeckZone.IsFull) return;
                    loan[OnLoan] = 0;
                    me.DeckZone.Add(me.HandZone.Remove(loan), 0);
                })) });

            // Two 5-Cost minions, both shown first: the one picked is the illusion. Both carry the same enchantment ("this might be an
            // illusion"); which one it is stays in a tag the client is never sent.
            R.Card(59609, "SCH_351", new Power { PowerTask = new DecisionBattlecryTask("client/SCH_351/v1",
                new DiscoverThenContinueTask((game, me, source, stack) =>
                {
                    var shown = Some(game, Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 5), 2);
                    stack.Number = shown.Length > 0 ? shown[0].AssetId : 0;
                    stack.Number1 = shown.Length > 1 ? shown[1].AssetId : 0;
                    return shown;
                }),
                Run((game, me, source, target, stack) =>
                {
                    int picked = stack.Playables.LastOrDefault()?.Card.AssetId ?? 0;
                    foreach (int shown in new[] { stack.Number, stack.Number1 }.Where(id => id != 0))
                    {
                        var made = Summon(game, me, source, Cards.FromAssetId(shown));
                        if (made == null || made.Zone != made.Controller.BoardZone) continue;
                        Enchant(game, source, "SCH_351e", made);
                        if (shown == picked && made.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "SCH_351e") is Enchantment secret)
                            secret[GameTag.HIDDEN_CHOICE] = 1;
                    }
                })) });
            R.Token(59847, "SCH_351e", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (source is Enchantment illusion && illusion[GameTag.HIDDEN_CHOICE] == 1 && illusion.Target is Minion fake) fake.Destroy();
                })
            } });

            Secret(register, 77151, "REV_828", (game, me, source, target) =>
            {
                if (!(PlayedEvent(game) is Minion caught) || caught.Zone != caught.Controller.BoardZone) return;
                // The sack is the secret owner's; a full board leaves the minion where it is.
                if (me.BoardZone.IsFull) return;
                var owner = caught.Controller;
                int held = caught.Card.AssetId;
                owner.SetasideZone.Add(owner.BoardZone.Remove(caught));
                var sack = Summon(game, me, source, Cards.FromId("REV_828t"));
                if (sack == null) return;
                sack[GameTag.TAG_SCRIPT_DATA_NUM_1] = held;
                sack[GameTag.DEATHRATTLE] = 1;
            });
            R.Token(79617, "REV_828t", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                int held = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (held != 0) AddToHand(me.Opponent, source, Cards.FromAssetId(held));
            }) });
            Secret(register, 86567, "NX2_013", (game, me, source, target) =>
            {
                if (!(PlayedEvent(game) is Minion victim)) return;
                for (int i = 0; i < 4; i++)
                {
                    var bee = Summon(game, me, source, Cards.FromId("NX2_013t"));
                    if (bee == null || victim.ToBeDestroyed || victim.Health <= 0) continue;
                    Damage(bee, victim, bee.AttackDamage, spell: false);
                    Damage(victim, bee, victim.AttackDamage, spell: false);
                }
            });
            R.Keep(87277, "NX2_013t");

            R.Card(61956, "YOP_018", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source,
                        c => c.Type == CardType.SPELL
                            && (c[GameTag.MULTIPLE_CLASSES] > 0 || c[GameTag.MULTI_CLASS_GROUP] > 0));
                    if (pool.Length == 0) return;
                    Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                    {
                        if (found != null) s[GameTag.TAG_SCRIPT_DATA_NUM_1] = found.Card.AssetId;
                    }));
                }),
                Trigger = OnSpellburst((game, me, holder, spell) =>
                {
                    int again = holder[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (again != 0) AddToHand(me, holder, Cards.FromAssetId(again));
                })
            });

            R.Card(103354, "TOY_378", Cry((game, me, source, target) =>
            {
                var cast = me.PlayHistory.Where(e => e.SourceCard.Type == CardType.SPELL
                    && !e.SourceCard.IsSameCardAs(((IPlayable)source).Card)).Select(e => e.SourceCard).ToArray();
                foreach (var group in cast.GroupBy(c => c.Cost).OrderBy(g => g.Key).ToArray())
                    CastCopy(game, me, source, Pick(game, group.ToArray()));
            }));

            R.Card(104862, "TOY_527", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is Minion friend) Enchant(game, source, "TOY_527e", friend);
                })
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Token(109227, "TOY_527e", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var echo = Summon(game, me, source, ((IPlayable)source).Card);
                    if (echo != null) DormantRules.Make(echo, 2, null, source);
                }
            }) });

            R.Card(84923, "RLK_927", new Power
            {
                PowerTask = Do((game, me, source, target) => Grant(game, me, source, "RLK_927e"))
            });
            R.Token(90846, "RLK_927e", new Power
            {
                Aura = new Aura(AuraType.HAND, new Effect(GameTag.CARD_COSTS_HEALTH, EffectOperator.SET, 1))
                    { Condition = new SelfCondition(p => p is Minion && p.Card.Class == CardClass.PALADIN) },
                Trigger = new MultiTrigger(
                    On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                    {
                        if (PlayedEvent(game) is Minion paid && paid.Card.Class == CardClass.PALADIN)
                            ((Enchantment)source).Remove();
                    }),
                    On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove()))
            });

            R.Card(108950, "VAC_958", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                if (!(source is Minion slime) || me.DeckZone.IsFull) return;
                var copy = (Minion)Entity.FromCard(me, slime.Card, creator: source);
                copy[GameTag.ATK] = slime[GameTag.ATK];
                copy[GameTag.HEALTH] = slime[GameTag.HEALTH];
                Generic.ShuffleIntoDeck(me, source, copy);
            }) });

            R.Card(74907, "TSC_067", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source,
                    c => c.Type == CardType.MINION && c.ColossalAppendageIds?.Count > 0);
                for (int i = 0; i < 3 && pool.Length > 0 && !me.DeckZone.IsFull; i++)
                    Generic.InsertIntoDeck(me, Entity.FromCard(me, Pick(game, pool), creator: source), 0);
            }));

            R.Card(78113, "TSC_074", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(PlayedEvent(game) is Spell spell) || !School(spell.Card, 5)
                    || game.CurrentEventData?.EventTarget != source) return;
                // A random friendly minion the spell can target (picking first and then checking skipped the recast).
                var again = (Spell)Entity.FromCard(me, spell.Card, creator: source);
                var valid = again.ValidPlayTargets.ToHashSet();
                var others = Mine(me).Where(m => m != source && !m.ToBeDestroyed && valid.Contains(m)).ToArray();
                if (others.Length == 0) return;
                Generic.CastSpell.Invoke(me, game, again, Pick(game, others), 0);
            }) });

            R.Card(76926, "TSC_753", Cry((game, me, source, target) =>
                RemixSunken.Dredge(game, me, source, card =>
                {
                    if (card is Minion fish && fish.IsRace(Race.MURLOC)) Enchant(game, source, "WC_023e", card);
                })));
            R.Card(86619, "NX2_018", Cry((game, me, source, target) =>
                RemixSunken.Dredge(game, me, source, card =>
                {
                    if (card is Minion bones && bones.IsRace(Race.UNDEAD))
                        Damage(source, me.Opponent.Hero, 5, spell: false);
                })));

            R.Card(102152, "DEEP_002", Cry((game, me, source, target) => Summon(game, me, source,
                Cards.FromId(Pick(game, new[] { "DEEP_002t", "DEEP_002t2", "DEEP_002t3" })))));
            R.Card(102153, "DEEP_002t", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = new SelfCondition(p => p is Spell) }
            });
            R.Keep(102154, "DEEP_002t2");
            R.Keep(102155, "DEEP_002t3");
        }
    }
}
