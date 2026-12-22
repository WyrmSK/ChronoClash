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
    internal static partial class RemixNathria
    {
        // The numbers these cards print (RemixKit.Shows).
        // Sinstone Graveyard's "@/@ Ghost": a 1/1, +1/+1 for each card its owner played this turn.
        private static int GhostSize(IPlayable card) => 1 + card.Controller.NumCardsPlayedThisTurn;
        // Necrolord Draka's "@/3 Dagger": a 1/3, +1 Attack for each other card its owner played this turn, up to 10. In hand the
        // count is every card played; when Draka's Battlecry runs it is one of them.
        private static int DaggerAttack(IPlayable card) => 1 + Math.Min(10, Math.Max(0,
            card.Controller.NumCardsPlayedThisTurn - (card.Zone?.Type == Zone.HAND ? 0 : 1)));

        private static void RogueShaman(Remix2019Registrar R)
        {
            R.Card(82369, "REV_750", Place(LocationTargetKind.None, (game, me, source, target) =>
            {
                var ghost = Summon(game, me, source, Cards.FromId("REV_750t2"));
                if (ghost != null)
                    Buff(game, source, ghost, me.NumCardsPlayedThisTurn, me.NumCardsPlayedThisTurn);
            }), ShowsInPlay(GhostSize));
            R.Keep(82371, "REV_750t2");
            // Double Cross: at the end of the enemy's turn (TURN_END without EitherTurn only sees its owner's turns).
            R.Card(77148, "REV_825", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.ENEMY,
                EitherTurn = true,
                Condition = new SelfCondition(p => p.Controller.Opponent.RemainingMana == 0),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                }))
            } });
            R.Card(77149, "REV_826", new Power
            {
                PowerTask = Do((game, me, source, target) => CastSecrets(game, me, 1)),
                ComboTask = Do((game, me, source, target) => CastSecrets(game, me, 2))
            });
            R.Card(77150, "REV_827", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.ENEMY,
                Condition = new SelfCondition(p => !p.Controller.BoardZone.IsFull),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                    Summon(game, me, source, Cards.FromId("REV_827t"))))
            } });
            R.Keep(77153, "REV_827t");
            R.Card(77557, "REV_939", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 3, true);
                if (minion.Health <= 0) Mark(game, me, source, "REV_939e");
            }), AnyMinion);
            R.Token(77568, "REV_939e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => true),
                    RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => true))
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Do((game, me, source, target) => ((Enchantment)source).Remove())
                }
            });
            R.Card(77558, "REV_940", Cry((game, me, source, target) =>
            {
                new WeaponTask("REV_940t").Process(game, me, source, null);
                if (me.Hero.Weapon is Weapon dagger)
                    Buff(game, source, dagger, DaggerAttack((IPlayable)source) - 1, 0);
            }), Shows(DaggerAttack));
            R.Keep(79769, "REV_940t");
            R.Card(78275, "REV_959", Cry((game, me, source, target) =>
            {
                if (!SecretRules.Controls(me) || me.Opponent.HandZone.Count == 0 || me.Opponent.DeckZone.IsFull) return;
                DiscoverThen(game, me, source, me.Opponent.HandZone.Select(p => p.Card).ToArray(), (g, c, s, chosen) =>
                {
                    var card = c.Opponent.HandZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen));
                    if (card == null || c.Opponent.DeckZone.IsFull) return;
                    c.Opponent.HandZone.Remove(card);
                    c.Opponent.DeckZone.AddAtRandomPosition(card);
                });
            }), SecretRules.GlowsWithSecret);
            // Any minion's death is seen (MINIONS saw only the caster's, so an accused enemy never died); only the caster's
            // enemies count, whichever side was accused.
            Accuse(R, 79608, "MAW_019", 79609, "MAW_019e", () => new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.ALL_MINIONS,
                SingleTask = Do((game, me, source, target) =>
                {
                    // "another enemy minion": enemy of the caster (the mark's controller).
                    var mark = (Enchantment)source;
                    if (mark.Target is Minion accused && target != accused
                        && target?.Controller == mark.Controller.Opponent) accused.Destroy();
                })
            });
            R.Card(79612, "MAW_020", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.NumCardsPlayedThisTurn) });

            R.Card(79531, "REV_517", Cry((game, me, source, target) =>
            {
                if (!(target is Minion suspect)) return;
                for (int i = 0; i < 3; i++) Summon(game, me, source, suspect.Card);
            }), card =>
            {
                Friendly(card);
                card.Overload = 2;
            });
            R.Card(78525, "REV_838", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.Summons().Count(f => p.Game.HistoryEntity(f.EntityId) is Minion m
                    && m.Controller == p.Controller && m.Card.IsRace(Race.TOTEM))) });
            R.Card(76970, "REV_917", After(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) => Totem(game, me, source)));
            Infused(R, 76975, "REV_920", Cry((game, me, source, target) =>
                {
                    if (target is Minion minion) Shift(game, source, minion, 2);
                }), 79460, Cry((game, me, source, target) =>
                {
                    foreach (var minion in Mine(me)) Shift(game, source, minion, 2);
                }));
            R.Card(76977, "REV_921", Cry((game, me, source, target) => Mark(game, me, source, "REV_921e")));
            R.Token(76978, "REV_921e", new Power { Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2))
            {
                Condition = new SelfCondition(p => p.Card.IsRace(Race.TOTEM))
            } });
            R.Card(76981, "REV_923", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (target is Minion minion) Shift(game, source, minion, 1);
            }, friendly: true));
            R.Card(76982, "REV_924", Cry((game, me, source, target) =>
            {
                foreach (var foe in Foes(me)) Shift(game, source, foe, -1);
                foreach (var ally in Mine(me)) Shift(game, source, ally, 1);
            }));
            Infused(R, 77366, "REV_935", EndOfTurn((game, me, source, target) => Totem(game, me, source)),
                78524, EndOfTurn((game, me, source, target) =>
                {
                    Totem(game, me, source);
                    Totem(game, me, source);
                }));
            R.Card(77428, "REV_936", Cry((game, me, source, target) => Summon(game, me, source, Cards.FromId("REV_936t"))));
            R.Keep(79529, "REV_936t");
            string[] basics = { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" };
            Infused(R, 79542, "MAW_003", Cry((game, me, source, target) => Discover(game, me, source,
                    basics.Select(Cards.FromId).ToArray(), ChoiceAction.SUMMON)),
                79545, Cry((game, me, source, target) =>
                {
                    foreach (var totem in basics) Summon(game, me, source, Cards.FromId(totem));
                }));
            R.Card(77033, "MAW_005", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                    Generic.ShuffleIntoDeck(me.Opponent, source,
                        Entity.FromCard(me.Opponent, Cards.FromId("MAW_005t"), creator: source));
            }));
            ISimpleTask framed = Do((game, me, source, target) => Generic.Overload(me, (IPlayable)source, 2));
            R.Card(86229, "MAW_005t", new Power { PowerTask = framed, TopdeckTask = ComplexTask.DrawAfter(framed) }, card => card.Overload = 0);
            R.Card(79774, "MAW_030", Cry((game, me, source, target) =>
            {
                if (!(source is Minion custodian)) return;
                for (int i = Foes(me).Length; i > 0; i--)
                    switch (Pick(game, new[] { 0, 1, 2 }))
                    {
                        case 0: RemixKit.GainRush(custodian); break;
                        case 1: custodian.HasDivineShield = true; break;
                        default: custodian.HasWindfury = true; break;
                    }
            }));
        }

        private static void Totem(Game game, Controller me, IEntity source)
        {
            var missing = new[] { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" }
                .Where(id => !me.BoardZone.Interactable.Any(m => m.Card.IsSameCardAs(Cards.FromId(id)))).ToArray();
            if (missing.Length > 0) Summon(game, me, source, Cards.FromId(Pick(game, missing)));
        }

        private static void CastSecrets(Game game, Controller me, int count)
        {
            for (int i = 0; i < count && !me.SecretZone.IsFull; i++)
            {
                var secrets = me.DeckZone.OfType<Spell>().Where(s => s.Card.IsSecret
                    && !me.SecretZone.Any(o => o.Card.IsSameCardAs(s.Card))).ToArray();
                if (secrets.Length == 0) return;
                var one = Pick(game, secrets);
                me.DeckZone.Remove(one);
                Generic.CastSpell.Invoke(me, game, one, null, 0);
            }
        }

        private static void WarlockWarrior(Remix2019Registrar R)
        {
            R.Card(76922, "REV_239", new Power
            {
                PowerTask = Do((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (foes.Length > 0) Pick(game, foes).Destroy();
            }),
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = Do((game, me, source, target) =>
            {
                var foes = Foes(me);
                if (foes.Length > 0) Pick(game, foes).Destroy();
            })
                }
            });
            Infused(R, 77056, "REV_244", Cry((game, me, source, target) => Summon(game, me, source, ((IPlayable)source).Card)),
                78361, Cry((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) Summon(game, me, source, ((IPlayable)source).Card);
                }));
            R.Card(77055, "REV_245", Cry((game, me, source, target) =>
            {
                for (int i = Mine(me).Count(Imp) + 1; i > 0; i--) Generic.Draw(me);
            }));
            R.Card(79147, "REV_371", Place(LocationTargetKind.Minion, (game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                { int imps = Mine(me).Count(Imp) + 1; Buff(game, source, minion, imps, imps); }
            }, friendly: true));
            R.Card(79108, "REV_372", Cry((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("REV_372t"));
                if (RemixIf.MinionDiedThisTurn(source))
                    Summon(game, me, source, Cards.FromId("REV_372t"));
            }), RemixKit.GlowsWhen(RemixIf.MinionDiedThisTurn));
            R.Keep(79109, "REV_372t");
            R.Card(79142, "REV_374", Rattle((game, me, source, target) =>
            {
                var shadows = me.HandZone.Where(c => c is Spell && School(c.Card, Shadow)).ToArray();
                if (shadows.Length == 0) return;
                var top = Pick(game, shadows.Where(s => s.Cost == shadows.Max(x => x.Cost)).ToArray());
                for (int i = Math.Min(3, top.Cost); i > 0; i--) Enchant(game, source, "AV_114e", top);
            }));
            Infused(R, 78363, "REV_835", Cry((game, me, source, target) =>
                {
                    foreach (var imp in Some(game, DeadImps(game, me), 4)) Summon(game, me, source, imp);
                }), 78367, Cry((game, me, source, target) =>
                {
                    foreach (var imp in Some(game, DeadImps(game, me), 4)) Summon(game, me, source, imp);
                    foreach (var imp in Mine(me).Where(Imp)) Buff(game, source, imp, 2, 2);
                }));
            R.Card(79537, "MAW_000", Cry((game, me, source, target) =>
            {
                if (target is Minion imp && Imp(imp) && source is Minion poser) Transform(poser, imp.Card);
            }), card =>
            {
                card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                    { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DEMON }, { PlayReq.REQ_NONSELF_TARGET, 0 }
                });
                // A friendly Imp, not any Demon.
                card.SourceTargetingPredicate = (_, chosen) => Imp(chosen);
            });
            Accuse(R, 79538, "MAW_001", 79539, "MAW_001e", () => new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Doom
            });
            R.Card(79540, "MAW_002", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.FriendlyDead(game, me).Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                ChoiceAction.SUMMON, Do((g, c, s, raised) =>
                {
                    if (!(raised is Minion corpse)) return;
                    RemixKit.GainRush(corpse);
                    Enchant(g, s, "MAW_002e", corpse);
                }))));
            // Habeas Corpses: "It dies at the end of turn", a plain DestroyTask on the enchanted minion, so the AI's
            // doomed-minion check (DoomedMinions, structural) sees the delayed destroy as it does Nightmare's.
            R.Token(79541, "MAW_002e", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = new DestroyTask(EntityType.TARGET)
            } });

            R.Card(78142, "REV_332", After(TriggerType.TAKE_DAMAGE, TriggerSource.MINIONS, (game, me, source, target) =>
            {
                var hurt = target as Minion ?? game.CurrentEventData?.EventTarget as Minion;
                if (hurt == null || hurt.Controller != me) return;
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, source, Pick(game, held), 1, 1);
            }));
            R.Card(78222, "REV_334", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    Summon(game, me, source, Cards.FromId("REV_334t"),
                        with: born => { if (RemixIf.Health20OrLess(source)) Buff(game, source, born, 1, 1); });
                }
            }), RemixKit.GlowsWhen(RemixIf.Health20OrLess));
            R.Keep(78241, "REV_334t");
            R.Card(77244, "REV_930", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(source is Minion wretch) || wretch.Damage == 0 || wretch[GameTag.TAG_SCRIPT_DATA_NUM_2] != 0) return;
                    wretch[GameTag.TAG_SCRIPT_DATA_NUM_2] = 1;
                    Buff(game, source, wretch, 2, 0);
                    RemixKit.GainCharge(wretch);
                })
            } });
            void Axe(Game game, Controller me, IEntity source, int attack)
            {
                foreach (var hurt in Mine(me).Where(m => m.Damage > 0)) Buff(game, source, hurt, attack, 2);
            }
            Infused(R, 77311, "REV_933", After(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) => Axe(game, me, source, 1)),
                83537, After(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) => Axe(game, me, source, 2)));
            R.Card(77313, "REV_934", Cry((game, me, source, target) =>
            {
                if (!(source is Minion olgra)) return;
                { int hurt = AllMinions(game).Count(m => m != source && m.Damage > 0); Buff(game, source, olgra, hurt, hurt); }
                foreach (var enemy in Enemies(me))
                {
                    if (olgra.Health <= 0 || olgra.ToBeDestroyed) return;
                    if (enemy.Health > 0) Adventures.DungeonRun.BossHelpers.ForcedAttack(olgra, enemy);
                }
            }));
            R.Card(79770, "MAW_027", Cry((game, me, source, target) =>
            {
                var held = me.Opponent.HandZone.OfType<Minion>().ToArray();
                if (held.Length == 0 || me.Opponent.BoardZone.IsFull) return;
                var called = Pick(game, held);
                me.Opponent.HandZone.Remove(called);
                Generic.SummonBlock.Invoke(game, called, -1, source);
            }));
            R.Card(79771, "MAW_028", Cry((game, me, source, target) =>
            {
                if (RemixIf.FourArmor(source)) Buff(game, source, (IPlayable)source, 4, 4);
            }), RemixKit.GlowsWhen(RemixIf.FourArmor));
            R.Card(79772, "MAW_029", Cry((game, me, source, target) =>
            {
                if (RemixIf.WeaponEquipped(source) && me.Hero.Weapon is Weapon weapon) Enchant(game, source, "AV_244e", weapon);
                else Draw(game, me, c => c is Weapon);
            }), RemixKit.GlowsWhen(RemixIf.WeaponEquipped));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(79557, "REV_012", Rattle((game, me, source, target) => Summon(game, me, source, Cards.FromId("REV_012t"))));
            R.Keep(79558, "REV_012t");
            // The Infused Battlecry aims (the facts carry no play requirements for it).
            Infused(R, 79559, "REV_013", new Power(), 79561, Cry((game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 5);
            }), card =>
            {
                if (card.Id == "REV_013t") Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_NONSELF_TARGET, 0))(card);
            });
            R.Card(79562, "REV_014", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE,
                new Effect(GameTag.STEALTH, EffectOperator.SET, 1))
            {
                Condition = new SelfCondition(p => !p.Card.IsSameCardAs(Cards.FromId("REV_014")))
            } });
            R.Card(79563, "REV_015", Rattle((game, me, source, target) =>
            {
                var others = me.DeckZone.Where(c => c is Minion && !c.Card.IsSameCardAs(((IPlayable)source).Card)).ToArray();
                if (others.Length == 0) return;
                Summon(game, me, source, Pick(game, others).Card,
                    with: born => Enchant(game, source, "MAW_009e", born));
            }));
            R.Token(79553, "MAW_009e", new Power { Enchant = new Enchant(Effects.SetAttack(2), Effects.SetMaxHealth(2)) });
            R.Card(79581, "REV_016", EndOfTurn((game, me, source, target) =>
            {
                // Damage you dealt to the enemy hero this turn, Armor included.
                if (game.HistoryFacts.Query.Damage(game.HistoryFacts.Query.ThisTurn).Where(f => f.ControllerId == me.Id
                    && f.VictimType == CardType.HERO && f.VictimControllerId == me.Opponent.Id).Sum(f => f.Amount) >= 3)
                    Generic.Draw(me);
            }));
            void Devour(Game game, Controller me, IEntity source, IPlayable target, bool neighbors)
            {
                if (!(target is Minion prey) || !(source is Minion devourer)) return;
                var eaten = neighbors ? prey.GetAdjacentMinions().Append(prey).ToArray() : new[] { prey };
                foreach (var one in eaten)
                {
                    Buff(game, source, devourer, one.AttackDamage, Math.Max(0, one.Health));
                    one.Destroy();
                }
            }
            Infused(R, 79584, "REV_017", Cry((game, me, source, target) => Devour(game, me, source, target, false)),
                79585, Cry((game, me, source, target) => Devour(game, me, source, target, true)), EnemyIfAny);
            Infused(R, 79932, "REV_019", Cry((game, me, source, target) => Generic.Draw(me)),
                79933, Cry((game, me, source, target) =>
                {
                    for (int i = 0; i < 3; i++) Generic.Draw(me);
                }));
            R.Card(79992, "REV_020", Cry((game, me, source, target) =>
            {
                var found = me.DeckZone.Where(c => c is Minion && c.Cost <= me.RemainingMana).ToArray();
                if (found.Length == 0 || me.BoardZone.IsFull) return;
                var one = (Minion)me.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }));
            R.Card(78373, "REV_338", Cry((game, me, source, target) =>
            {
                foreach (var minion in me.HandZone.Where(c => c is Minion && c != source).ToArray())
                    Buff(game, source, minion, 0, 1);
            }));
            R.Card(78267, "REV_351", Cry((game, me, source, target) =>
            {
                if (target is Minion beast) Buff(game, source, beast, 2, 0);
            }), card => card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.BEAST }
            }));
            R.Card(78547, "REV_370", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.OfType<Minion>().Where(m => m != source).ToArray();
                if (!(target is Minion prey) || held.Length == 0 || me.BoardZone.IsFull) return;
                var thrown = Pick(game, held);
                me.HandZone.Remove(thrown);
                Generic.SummonBlock.Invoke(game, thrown, -1, source);
                if (thrown.Zone == me.BoardZone && prey.Health > 0)
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(thrown, prey);
            }), EnemyIfAny);
            R.Card(79532, "REV_375", Rattle((game, me, source, target) => Summon(game, me, source, Cards.FromId("REV_375t"))));
            R.Keep(79533, "REV_375t");
            R.Card(79784, "REV_378", Cry((game, me, source, target) =>
                new AddEnchantmentTask("REV_378e", EntityType.OP_CONTROLLER).Process(game, me, source, null)));
            R.Token(85056, "REV_378e", OpponentCostsMore(1, SelfCondition.IsMinion));
            R.Card(78133, "REV_837", new Power { Aura = new Aura(AuraType.HANDS, Effects.AddCost(2))
            {
                Condition = new SelfCondition(p => p is Minion)
            } });
            R.Card(78532, "REV_839", EndOfTurn((game, me, source, target) => Buff(game, source, (IPlayable)source, 0, 1)));
            R.Card(79486, "REV_841", Cry((game, me, source, target) => Mark(game, me, source, "REV_841e")));
            R.Token(86904, "REV_841e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(25))
            {
                Condition = new SelfCondition(p => p.Card.IsSecret),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p.Card.IsSecret))
            } });
            R.Card(75868, "REV_900", Cry((game, me, source, target) =>
            {
                if (SecretRules.Controls(me)) Summon(game, me, source, ((IPlayable)source).Card);
            }), SecretRules.GlowsWithSecret);
            void Denathrius(Game game, Controller me, IEntity source, int amount)
            {
                for (int i = 0; i < amount; i++)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 1);
                }
            }
            var denathrius = Cry((game, me, source, target) =>
                Denathrius(game, me, source, 5 + ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1] / 2));
            denathrius.Trigger = Infuses("REV_906t");
            Infused(R, 75881, "REV_906", Cry((game, me, source, target) => Denathrius(game, me, source, 5)), 77222, denathrius);
            R.Card(76968, "REV_916", After(TriggerType.DEATH, TriggerSource.ALL_MINIONS, (game, me, source, target) =>
            {
                if (source is Minion painting && target is Minion dead && dead != source && !painting.ToBeDestroyed
                    && painting.Zone == me.BoardZone) Transform(painting, dead.Card);
            }));
            R.Card(77714, "REV_945", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c.IsSecret && c.Class != me.HeroClass))));
            Infused(R, 78153, "REV_956", new Power(), 78436, new Power());
            Infused(R, 79780, "MAW_033", Cry((game, me, source, target) => (target as Minion)?.Destroy()),
                79781, Cry((game, me, source, target) =>
                {
                    if (target is Minion taken && !me.BoardZone.IsFull)
                        new ControlTask(EntityType.TARGET).Process(game, me, source, taken);
                }), EnemyIfAny);
            R.Card(79546, "MAW_004", Cry((game, me, source, target) =>
            {
                var found = me.Opponent.DeckZone.Where(c => c is Minion).ToArray();
                if (found.Length == 0 || !(source is Minion seeker) || seeker.Zone != me.BoardZone) return;
                var soul = (Minion)me.Opponent.DeckZone.Remove(Pick(game, found));
                Transform(seeker, soul.Card);
            }));
            R.Card(79782, "MAW_034", Cry((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
                if (source is Minion jailer) jailer[GameTag.IMMUNE] = 1;
            }));
        }
    }
}
