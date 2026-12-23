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
    // Remix: Festival of Legends without Demon Hunter and Death Knight cards.
    internal static partial class RemixFestival
    {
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
        private static Action<Card> OtherIfAny => Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET);

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        // Finale: the card took the last of this turn's mana (KeywordRules.Finale, which the hand glow asks too).
        private static bool Finale(Controller me) => KeywordRules.Finale(me);

        private static void Hit(IEntity source, IPlayable target, int amount, bool spell = false)
        {
            if (target is ICharacter victim) Damage(source, victim, amount, spell);
        }

        private static Minion Token(Game game, Controller me, IEntity source, string id) =>
            Summon(game, me, source, Cards.FromId(id));

        private static void Random(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var pool = Remix2019.Pool(game, source, match);
            if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
        }

        // "Swaps each turn": the card in hand turns into its other song.
        private static Trigger Swaps(string song) => new Trigger(TriggerType.TURN_START)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Do((game, me, source, target) =>
            {
                var held = (IPlayable)source;
                if (held.Zone != me.HandZone) return;
                var other = Cards.FromId(held.Card.Id.EndsWith("t") ? song : song + "t");
                var changed = Generic.ChangeEntityBlock.Invoke(me, held, other, false);
                changed.ActivatedTrigger?.Remove();
                changed.Power?.Trigger?.Activate(changed, TriggerActivation.HAND);
            })
        };

        private static Power Song(string song, Power power)
        {
            power.Trigger = Swaps(song);
            return power;
        }

        private static void Weapon(Game game, Controller me, IEntity source, int attack)
        {
            if (me.Hero.Weapon is Weapon held)
                Buff(game, source, held, attack, 0);
        }

        private static void HeroAttack(Game game, Controller me, IEntity source, int attack)
        {
            for (int i = 0; i < attack; i++) Enchant(game, source, "AV_294e", me.Hero);
        }

        private static int Tired(Game game, Controller me)
        {
            me.Hero.Fatigue += 1;
            int amount = me.Hero.Fatigue;
            Damage(me.Hero, me.Hero, amount);
            return amount;
        }

        private static void Put(Game game, Controller me, IEntity source, Card card, string mark, int times = 1)
        {
            if (me.HandZone.IsFull) return;
            var made = Entity.FromCard(me, card, creator: source);
            Generic.AddHandPhase.Invoke(me, made);
            for (int i = 0; i < times; i++) Enchant(game, source, mark, made);
        }

        // The counts these cards print "(@)" for and act on (RemixKit.Shows).
        // Rhyme Spinner: other Combo cards its owner has played this game.
        private static int OtherCombosPlayed(IPlayable card) =>
            Played(card.Controller).Count(p => p.EntityId != card.Id && p.Card[GameTag.COMBO] == 1);
        // Freebird: other copies of itself its owner has played this game.
        private static int OtherCopiesPlayed(IPlayable card) =>
            Played(card.Controller).Count(p => p.EntityId != card.Id && p.Card.IsSameCardAs(card.Card));
        // Power Slider: minions of a different type its owner has played this game (each counts once, for a new type).
        private static int MinionTypesPlayed(IPlayable card)
        {
            var seen = new System.Collections.Generic.HashSet<Race>();
            return Played(card.Controller).Where(p => p.EntityId != card.Id).Select(p => p.Card)
                .Count(c => IsMinion(c) && c.Races.Where(r => r != Race.INVALID).Any(seen.Add));
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Holy(R);
            Fighters(R);
            Neutrals(R);
            Audiopocalypse(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(94205, "ETC_376", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                for (int i = 0; i < 2; i++)
                    Draw(game, me, c => c.Card.Cost >= 6, card =>
                    {
                        if (finale) Enchant(game, source, "AV_114e", card);
                    });
            }));
            R.Card(94225, "ETC_384", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.AttackDamage),
                PowerTask = Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                })
            });
            R.Card(87642, "ETC_028", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoOtherMinions(source) || me.SecretZone.IsFull) return;
                Discover(game, me, source, ClassPool(game, source, me.HeroClass, c => c.IsSecret
                    && !me.SecretZone.Any(s => s.Card.IsSameCardAs(c))), ChoiceAction.CAST);
            }), RemixKit.GlowsWhen(RemixIf.NoOtherMinions));
            R.Card(97363, "ETC_208", Cry((game, me, source, target) =>
            {
                foreach (var beast in Remix2019.FriendlyDead(game, me).Where(c => c.IsRace(Race.BEAST) && c.Cost >= 5).ToArray())
                {
                    if (me.BoardZone.IsFull) return;
                    RemixKit.Revive(game, me, source, beast);
                }
            }));
            R.Card(91494, "ETC_831", Cry((game, me, source, target) =>
            {
                if (Finale(me)) new AddEnchantmentTask("ETC_831e", EntityType.CONTROLLER).Process(game, me, source, null);
            }));
            R.Token(91501, "ETC_831e", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (summoned == null || !summoned.Card.IsRace(Race.BEAST)) return;
                Buff(game, summoned, summoned, 1, 1);
                ((Enchantment)source).Remove();
            }));
            R.Card(91496, "ETC_833", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                if (live.Length == 0) return;
                int low = live.Min(c => c.Health);
                Damage(source, Pick(game, live.Where(c => c.Health == low).ToArray()), 1);
            }));
            R.Card(91498, "ETC_836", Cry((game, me, source, target) =>
            {
                while (!me.Opponent.HandZone.IsFull)
                    AddToHand(me.Opponent, source, Cards.FromId("EX1_014t"));
            }));
            R.Card(92296, "ETC_838", Cry((game, me, source, target) =>
            {
                var beasts = me.HandZone.OfType<Minion>().Where(m => m.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0 || me.BoardZone.IsFull) return;
                int top = beasts.Max(m => m.Cost);
                var one = Pick(game, beasts.Where(m => m.Cost == top).ToArray());
                me.HandZone.Remove(one);
                DormantRules.MarkPending(one, 2, "BT_737e");
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }));
            R.Card(92328, "ETC_840", When(TriggerType.ATTACK, TriggerSource.SELF, (game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.BEAST), card =>
                    Buff(game, source, (IPlayable)source, card.Card.ATK, card.Card.Health))));

            R.Card(87648, "ETC_029", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoOtherMinions(source)) return;
                Token(game, me, source, "ETC_029t");
                Token(game, me, source, "ETC_029t");
            }), RemixKit.GlowsWhen(RemixIf.NoOtherMinions));
            R.Keep(87653, "ETC_029t");
            R.Card(97360, "ETC_205", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                var drawn = new System.Collections.Generic.List<Card>();
                for (int i = 0; i < 3; i++) Draw(game, me, c => c is Spell, c => drawn.Add(c.Card));
                if (finale && drawn.Count > 0)
                    Discover(game, me, source, drawn.Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray());
            }));
            // Harmonic Mood swaps its two numbers each turn.
            R.Card(94210, "ETC_379", Song("ETC_379", Cry((game, me, source, target) =>
            {
                HeroAttack(game, me, source, 2);
                me.Hero.GainArmor((IPlayable)source, 4);
            })));
            R.Card(94211, "ETC_379t", Song("ETC_379", Cry((game, me, source, target) =>
            {
                HeroAttack(game, me, source, 4);
                me.Hero.GainArmor((IPlayable)source, 2);
            })));

            // Bunch of Bananas: three uses.
            foreach (var (dbf, glass, next) in new[] { (96996, "ETC_201", "ETC_201t"), (97434, "ETC_201t", "ETC_201t2"),
                (97435, "ETC_201t2", (string)null) })
            {
                var following = next;
                R.Card(dbf, glass, Cry((game, me, source, target) =>
                {
                    if (target is Minion minion) Buff(game, source, minion, 1, 1);
                    if (following != null) AddToHand(me, source, Cards.FromId(following));
                }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            }

            R.Card(97361, "ETC_206", Cry((game, me, source, target) =>
            {
                if (Finale(me)) Enchant(game, source, "ETC_206e", me.Hero);
                Discover(game, me, source, ClassPool(game, source, me.HeroClass, IsSpell), ChoiceAction.HAND,
                    Do((g, c, s, found) => Enchant(g, s, "AV_114e", found)));
            }));
            R.Token(97845, "ETC_206e", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    AddToHand(me, source, Cards.FromId("ETC_206"));
                    (source as Enchantment)?.Remove();
                })
            } });
            R.Card(90368, "ETC_521", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell) || !(source is Weapon keys)) return;
                var made = Token(game, me, source, "ETC_521t");
                if (made == null) return;
                int stats = Math.Max(0, CostRules.PlayedCost(spell) - 1);
                Buff(game, source, made, stats, stats);
                keys[GameTag.DAMAGE]++;
                if (keys.Durability <= 0) keys.ToBeDestroyed = true;
            }));
            R.Keep(90542, "ETC_521t");
            R.Card(90534, "ETC_528", Cry((game, me, source, target) =>
            {
                int beams = 1 + game.HistoryFacts.Query.Plays().Count(p => p.ControllerId == me.Id && p.EntityId != source.Id
                    && game.HistoryEntity(p.EntityId)?.Card.IsSameCardAs(((IPlayable)source).Card) == true);
                for (int i = 0; i < beams; i++)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 2, true);
                }
            }));
            R.Card(90592, "ETC_532", Cry((game, me, source, target) => Discover(game, me, source,
                game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Id && p.EntityId != source.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card)
                    .Where(c => c != null && IsSpell(c) && !c.IsSameCardAs(((IPlayable)source).Card))
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray())));
            R.Card(90671, "ETC_534", When(TriggerType.TAKE_DAMAGE, TriggerSource.ALL_MINIONS, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventNumber != 1) return;
                var hurt = target as Minion ?? game.CurrentEventData?.EventTarget as Minion;
                hurt?.Destroy();
            }));
            R.Card(90738, "ETC_535", Cry((game, me, source, target) =>
            {
                for (int cost = 1; cost <= 3; cost++)
                {
                    int want = cost;
                    Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.ELEMENTAL) && c.Cost == want);
                }
            }));
            R.Card(90856, "ETC_536", Rattle((game, me, source, target) =>
            {
                var spells = me.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length == 0) return;
                int top = spells.Max(s => s.Cost);
                AddToHand(me, source, Pick(game, spells.Where(s => s.Cost == top).ToArray()).Card);
            }));
        }

        private static void Holy(Remix2019Registrar R)
        {
            R.Card(90688, "ETC_317", new Power
            {
                DeathrattleTask = Do((game, me, source, target) =>
            {
                var mine = Mine(me);
                if (mine.Length == 0) return;
                int size = 1 + ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2];
                Buff(game, source, Pick(game, mine), size, size);
            }),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2]++)
                }
            });
            R.Card(90689, "ETC_318", Cry((game, me, source, target) =>
            {
                for (int i = Finale(me) ? 3 : 2; i > 0; i--)
                {
                    var found = me.DeckZone.Where(c => c is Minion && c.Card.Cost == 1).ToArray();
                    if (found.Length == 0 || me.BoardZone.IsFull) return;
                    var one = (Minion)me.DeckZone.Remove(Pick(game, found));
                    Generic.SummonBlock.Invoke(game, one, -1, source);
                }
            }));
            R.Card(90694, "ETC_320", Cry((game, me, source, target) =>
            {
                if (!(target is Minion shining) || !shining.HasDivineShield) return;
                shining.HasDivineShield = false;
                Token(game, me, source, "ETC_320t");
            }), Friend);
            R.Keep(94029, "ETC_320t");
            R.Card(90695, "ETC_321", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Token(game, me, source, "GVG_085");
            }));
            R.Card(90698, "ETC_324", When(TriggerType.LOSE_DIVINE_SHIELD, TriggerSource.FRIENDLY, (game, me, source, target) =>
                Generic.Draw(me)));
            R.Card(90941, "ETC_328", Rattle((game, me, source, target) =>
            {
                int attack = ((Minion)source).AttackDamage;
                var found = me.DeckZone.Where(c => c is Minion && c.Card.ATK < attack).ToArray();
                if (found.Length == 0 || me.BoardZone.IsFull) return;
                var one = (Minion)me.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }));
            R.Card(90944, "ETC_329", Rattle((game, me, source, target) =>
            {
                var held = me.HandZone.OfType<Minion>().ToArray();
                if (held.Length == 0 || me.BoardZone.IsFull) return;
                var one = Pick(game, held);
                me.HandZone.Remove(one);
                Generic.SummonBlock.Invoke(game, one, -1, source);
                one.HasLifeSteal = true;
                if (!me.HandZone.IsFull) AddToHand(me, source, ((IPlayable)source).Card);
            }));
            R.Card(90945, "ETC_330", Cry((game, me, source, target) =>
            {
                me.Hero.HasDivineShield = true;
                new AddEnchantmentTask("ETC_035e", EntityType.CONTROLLER).Process(game, me, source, null);
            }));
            R.Token(87683, "ETC_035e", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, RemixKit.Holy))
                    ((Enchantment)source).Target.Controller.Hero.HasDivineShield = true;
            }));
            R.Card(91066, "ETC_337", new Power { Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2))
            {
                Condition = new SelfCondition(p => p is Minion m && m.HasDivineShield),
                Restless = true
            } });
            foreach (var (dbf, id, cost, gain) in new[] { (88580, "ETC_506", 5, 1), (88555, "ETC_506t", 1, 5) })
            {
                int size = cost, extra = gain;
                R.Card(dbf, id, Song("ETC_506", Cry((game, me, source, target) => Discover(game, me, source,
                    Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == size), ChoiceAction.SUMMON,
                    Do((g, c, s, made) =>
                    {
                        if (made is Minion minion) Buff(g, s, minion, extra, extra);
                    })))));
            }

            R.Card(90366, "ETC_305", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                // remix 8.45: its own "Distorted" (-5/-5) once, not five -0/-1 plus five borrowed "Flurry of Talons".
                Enchant(game, source, "ETC_305e", minion);
                game.DeathProcessingAndAuraUpdate();
                if (minion.Zone?.Type == Zone.PLAY && minion.AttackDamage <= 0) minion.Destroy();
            }), AnyMinion);
            R.Token(94198, "ETC_305e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(-5)) });
            R.Card(90681, "ETC_312", new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)), Trigger = new Trigger(TriggerType.INSPIRE)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(source is Weapon idol)) return;
                    idol[GameTag.DAMAGE]++;
                    if (idol.Durability <= 0) idol.ToBeDestroyed = true;
                })
            } });
            foreach (var (dbf, id, harm, size) in new[] { (90683, "ETC_314", 3, 6), (97461, "ETC_314t", 6, 3) })
            {
                int damage = harm, stats = size;
                R.Card(dbf, id, Song("ETC_314", Cry((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game)) Damage(source, minion, damage, true);
                    game.DeathProcessingAndAuraUpdate();
                    var star = Token(game, me, source, "ETC_314t2");
                    if (star != null) Buff(game, source, star, stats - 1, stats - 1);
                })));
            }
            R.Keep(97459, "ETC_314t2");
            // The play's target is the first fighter; the player then aims at the second.
            R.Card(90687, "ETC_316", new Power { PowerTask = new DecisionSpellTask("client/ETC_316/v1",
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, cardType: CardType.MINION,
                    excludePlayTarget: true, ifEmpty: EmptySelectorAction.StopRecipe)),
                Run((game, me, source, target, stack) =>
            {
                if (!(target is Minion first) || !(stack.Playables.LastOrDefault() is Minion second)) return;
                Damage(first, second, first.AttackDamage);
                Damage(second, first, second.AttackDamage);
                foreach (var fighter in new[] { first, second })
                    if (fighter.Health <= 0) AddToHand(me, source, fighter.Card);
            })) }, Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(90952, "ETC_332", Cry((game, me, source, target) =>
            {
                int full = 0;
                foreach (var ally in Mine(me).Where(m => m != source))
                {
                    if (ally.Damage < 3) full++;
                    ally.TakeHeal((IPlayable)source, 3);
                }
                Buff(game, source, (IPlayable)source, full, full);
            }));
            R.Card(90959, "ETC_335", Cry((game, me, source, target) =>
                new AddEnchantmentTask("ETC_335e", EntityType.CONTROLLER).Process(game, me, source, null)));
            R.Token(90960, "ETC_335e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                {
                    Condition = new SelfCondition(p => p is Spell && !p.Game.HistoryFacts.Query
                        .Plays(p.Game.HistoryFacts.Query.ThisTurn)
                        .Any(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is Spell)),
                    Restless = true
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        var song = (Enchantment)source;
                        int owner = song.Target.Controller.Id;
                        if (!game.HistoryFacts.Query.Plays(game.HistoryFacts.Query.ThisTurn)
                                .Any(f => f.ControllerId == owner && game.HistoryEntity(f.EntityId) is Spell)) song.Remove();
                    })
                }
            });
            R.Card(91067, "ETC_338", Cry((game, me, source, target) =>
            {
                if (!(target is Minion copied) || me.HandZone.IsFull) return;
                bool finale = Finale(me);
                var copy = Entity.FromCard(me, copied.Card, creator: source);
                Generic.AddHandPhase.Invoke(me, copy);
                if (!finale) return;
                Buff(game, source, copied, 1, 2);
                Buff(game, source, copy, 1, 2);
            }), AnyMinion);
            R.Card(97403, "ETC_449", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.None,
                Task = Do((game, me, source, target) =>
            {
                foreach (var ally in Mine(me).Cast<ICharacter>().Append(me.Hero)) ally.TakeHeal((IPlayable)source, 3);
            })
            } });
        }

        private static void Fighters(Remix2019Registrar R)
        {
            R.Card(90561, "ETC_072", new Power { ComboTask = Do((game, me, source, target) =>
                Missiles(game, source, () => Enemies(me), 4)) });
            R.Card(90572, "ETC_073", new Power { ComboTask = Do((game, me, source, target) =>
            {
                int combos = OtherCombosPlayed((IPlayable)source);
                Buff(game, source, (IPlayable)source, combos, combos);
            }) }, Shows(OtherCombosPlayed));
            R.Card(90583, "ETC_074", Cry((game, me, source, target) => Discover(game, me, source,
                game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Opponent.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card).Where(c => c != null && c.Type != CardType.HERO)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray())));
            R.Card(90586, "ETC_075", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                Generic.Draw(me);
                Generic.Draw(me);
                if (finale) Weapon(game, me, source, 2);
            }));
            R.Card(90591, "ETC_076", Cry((game, me, source, target) =>
            {
                if (!(target is Minion dancer)) return;
                int attack = dancer.AttackDamage, health = Math.Max(1, dancer.Health);
                Generic.ReturnToHandBlock.Invoke(me, dancer);
                var stand = Token(game, me, source, "ETC_076t");
                if (stand == null) return;
                Buff(game, source, stand, Math.Max(0, attack - 1), health - 1);
                RemixKit.GainRush(stand);
            }), Friend);
            R.Keep(90593, "ETC_076t");
            R.Card(90600, "ETC_077", new Power { ComboTask = Do((game, me, source, target) =>
                Remix2019.AddRandomToHand(game, me, source, c => c[GameTag.COMBO] == 1)) });
            R.Card(90603, "ETC_078", Cry((game, me, source, target) =>
            {
                foreach (var side in new[] { me, me.Opponent })
                {
                    var mic = (Weapon)Entity.FromCard(side, Cards.FromId(side == me ? "ETC_078t2" : "ETC_078t"), creator: source);
                    Equip(side, mic);
                }
            }));
            R.Keep(96957, "ETC_078t2");
            R.Token(94858, "ETC_078t", When(TriggerType.PREDAMAGE, TriggerSource.HERO, (game, me, source, target) =>
            {
                if (game.CurrentEventData != null && game.CurrentEventData.EventNumber > 0) game.CurrentEventData.EventNumber++;
            }));
            R.Card(90606, "ETC_079", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me))
                {
                    Generic.ReturnToHandBlock.Invoke(me, minion);
                    if (minion.Zone == me.HandZone) Enchant(game, source, "DMF_071e", minion);
                }
            }));
            R.Token(90983, "ETC_079e", new Power { Enchant = new Enchant(Effects.SetCost(1)) });
            foreach (var (dbf, id, harm, edge) in new[] { (88403, "ETC_717", 1, 3), (90921, "ETC_717t", 3, 1) })
            {
                int damage = harm, attack = edge;
                R.Card(dbf, id, Song("ETC_717", Cry((game, me, source, target) =>
                {
                    Hit(source, target, damage, true);
                    Weapon(game, me, source, attack);
                })), Anything);
            }

            R.Card(92222, "ETC_356", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.OverloadLocked > 0 || p.Controller.OverloadOwed > 0 ? 3 : 0),
                PowerTask = Do((game, me, source, target) => Hit(source, target, 6, true))
            }, AnyMinion);
            R.Keep(92225, "ETC_357");
            R.Card(92227, "ETC_358", Cry((game, me, source, target) =>
            {
                if (RemixIf.NoOtherMinions(source)) AddToHand(me, source, ((IPlayable)source).Card);
            }), RemixKit.GlowsWhen(RemixIf.NoOtherMinions));
            R.Card(92228, "ETC_359", Cry((game, me, source, target) =>
            {
                if (!RemixIf.Overloaded(source)) return;
                DiscoverFromDeck(game, me, source, c => c is Spell);
            }), RemixKit.GlowsWhen(RemixIf.Overloaded));
            R.Card(92232, "ETC_362", Cry((game, me, source, target) =>
            {
                if (target is Minion minion)
                    Generic.TransformBlock.Invoke(minion.Controller, Cards.FromId("EX1_298"), minion);
            }), card =>
            {
                AnyMinion(card);
                card.Overload = 2;
            });
            R.Card(92276, "ETC_367", Cry((game, me, source, target) =>
                new AddEnchantmentTask("ETC_367e", EntityType.CONTROLLER).Process(game, me, source, null)));
            R.Token(94806, "ETC_367e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => Remix2019.AddRandomToHand(game, me, source,
                        c => IsSpell(c) && c.Class == CardClass.SHAMAN))
                },
                new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Do((game, me, source, target) => ((Enchantment)source).Remove())
                }) });
            R.Card(92325, "ETC_369", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                me.Hero.TakeHeal((IPlayable)source, 8);
                if (finale) Token(game, me, source, "ETC_369t");
            }));
            R.Keep(97075, "ETC_369t");
            R.Card(92335, "ETC_370", Cry((game, me, source, target) =>
            {
                for (int cost = 6; cost >= 3; cost--)
                {
                    int want = cost;
                    Random(game, me, source, c => IsMinion(c) && c.Cost == want);
                }
            }), card => card.Overload = 2);
            R.Card(92338, "ETC_371", Cry((game, me, source, target) =>
                new AddEnchantmentTask("ETC_068e", EntityType.CONTROLLER).Process(game, me, source, null)));
            R.Token(90986, "ETC_068e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => p.Card.Overload > 0)
            } });

            R.Card(87681, "ETC_034", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoOtherMinions(source)) return;
                foreach (var foe in Foes(me)) Damage(source, foe, 3);
            }), RemixKit.GlowsWhen(RemixIf.NoOtherMinions));
            R.Card(90439, "ETC_068", Cry((game, me, source, target) =>
            {
                int amount = Tired(game, me);
                Buff(game, source, (IPlayable)source, amount, amount);
            }));
            R.Card(90440, "ETC_069", Cry((game, me, source, target) =>
            {
                int amount = Tired(game, me);
                foreach (var enemy in Enemies(me)) Damage(source, enemy, amount, true);
            }));
            R.Card(90461, "ETC_070", Cry((game, me, source, target) =>
            {
                int amount = Tired(game, me);
                for (int i = 0; i < amount && !me.BoardZone.IsFull; i++) Token(game, me, source, "ETC_070t");
            }));
            R.Keep(90988, "ETC_070t");
            R.Card(90463, "ETC_071", Rattle((game, me, source, target) =>
            {
                foreach (var side in new[] { me, me.Opponent })
                {
                    Generic.Draw(side);
                    Generic.Draw(side);
                    for (int i = 0; i < 2 && side.HandZone.Count > 0; i++)
                        Generic.DiscardBlock.Invoke(side, Pick(game, side.HandZone.ToArray()));
                    for (int i = 0; i < 2 && side.DeckZone.Count > 0; i++)
                        side.GraveyardZone.Add(side.DeckZone.Remove(side.DeckZone.TopCard));
                }
            }));
            R.Card(90854, "ETC_081", new Power { Aura = new Aura(AuraType.HERO, new Effect(GameTag.IMMUNE, EffectOperator.SET, 1))
            {
                Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller),
                Restless = true
            } });
            R.Card(90993, "ETC_082", Cry((game, me, source, target) =>
            {
                if (!(target is ICharacter victim)) return;
                Damage(source, victim, 3, true);
                if (victim.Health > 0) return;
                var demons = me.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.DEMON)).ToArray();
                if (demons.Length == 0 || me.BoardZone.IsFull) return;
                var one = (Minion)me.DeckZone.Remove(Pick(game, demons));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }), Anything);
            R.Card(90994, "ETC_083", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                Card[] Demons() => Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.DEMON)
                    && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL));
                void Grow(Game g, IEntity s, IPlayable found)
                {
                    if (finale) Buff(g, s, found, 1, 2);
                }
                Discover(game, me, source, Demons(), ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    Grow(g, s, found);
                    Discover(g, c, s, Demons(), ChoiceAction.HAND, Do((g2, c2, s2, second) => Grow(g2, s2, second)));
                }));
            }));
            R.Card(90996, "ETC_084", When(TriggerType.PREDAMAGE, TriggerSource.HERO, (game, me, source, target) =>
            {
                if (game.CurrentPlayer != me || !(source is Weapon harp) || game.CurrentEventData == null
                    || game.CurrentEventData.EventNumber <= 0) return;
                game.CurrentEventData.EventNumber = 0;
                me.Hero.TakeHeal((IPlayable)source, 2);
                harp[GameTag.DAMAGE]++;
                if (harp.Durability <= 0) harp.ToBeDestroyed = true;
            }));

            R.Card(87682, "ETC_035", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoOtherMinions(source) || !(source is Minion drummer)) return;
                Buff(game, source, drummer, 2, 2);
                RemixKit.GainRush(drummer);
            }), RemixKit.GlowsWhen(RemixIf.NoOtherMinions));
            R.Card(94248, "ETC_121", Cry((game, me, source, target) =>
            {
                var seen = new System.Collections.Generic.HashSet<Race>();
                foreach (var held in me.HandZone.Where(c => c is Minion && c != source).Select(c => c.Card).ToArray())
                    if (held.Races.Where(r => r != Race.INVALID).Any(seen.Add)) AddToHand(me, source, held);
            }));
            R.Card(91888, "ETC_355", When(TriggerType.ARMOR, TriggerSource.HERO, (game, me, source, target) =>
                me.Hero.Armor += 2));
            void Riff(Game game, Controller me, IEntity source, Card card)
            {
                if (card.Id == "ETC_363")
                {
                    HeroAttack(game, me, source, 2);
                    me.Hero.GainArmor((IPlayable)source, 2);
                }
                else if (card.Id == "ETC_364")
                    Draw(game, me, c => c is Minion, c => Buff(game, source, c, 3, 3));
                else
                {
                    Token(game, me, source, "ETC_365t");
                    Token(game, me, source, "ETC_365t2");
                }
            }
            void Verse(int dbf, string id) => R.Card(dbf, id, Cry((game, me, source, target) =>
            {
                var card = ((IPlayable)source).Card;
                var last = !Finale(me) ? null : game.HistoryFacts.Query.Plays()
                    .Where(p => p.ControllerId == me.Id && p.EntityId != source.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card)
                    .LastOrDefault(c => c?.Name != null && c.Name.EndsWith(" Riff", StringComparison.Ordinal));
                Riff(game, me, source, card);
                if (last != null) Riff(game, me, source, last);
            }));
            Verse(92266, "ETC_363");
            Verse(92267, "ETC_364");
            Verse(92268, "ETC_365");
            R.Keep(92271, "ETC_365t"); R.Keep(92270, "ETC_365t2");
            R.Card(92340, "ETC_372", Cry((game, me, source, target) =>
            {
                var seen = new System.Collections.Generic.HashSet<Race>();
                int types = Mine(me).Count(m => m.Card.Races.Where(r => r != Race.INVALID).Any(seen.Add));
                for (int i = 0; i <= types; i++) Generic.Draw(me);
            }));
            R.Card(90541, "ETC_408", Cry((game, me, source, target) =>
            {
                int types = MinionTypesPlayed((IPlayable)source);
                Buff(game, source, (IPlayable)source, types, types);
            }), Shows(MinionTypesPlayed));
            R.Card(90678, "ETC_417", Cry((game, me, source, target) =>
            {
                foreach (var minion in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    int cost = minion.Card.Cost;
                    minion[GameTag.ATK] = cost;
                    minion[GameTag.HEALTH] = cost;
                }
            }));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(91076, "ETC_086", Rattle((game, me, source, target) =>
            {
                foreach (var foe in Foes(me)) Damage(source, foe, 3);
            }));
            R.Card(91175, "ETC_089", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.ALL,
                EitherTurn = true,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (source is Minion wave)
                        Enchant(game, source, Pick(game, new[] { 0, 1 }) == 0 && wave.AttackDamage > 0 ? "BAR_315e1" : "ETC_305e", wave);
                })
            } });
            R.Card(91885, "ETC_101", Cry((game, me, source, target) =>
            {
                if (RemixIf.NoOtherMinions(source)) Hit(source, target, 2);
            }), RemixKit.AimsWhen(RemixIf.NoOtherMinions, Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET)));
            R.Card(91986, "ETC_102", Cry((game, me, source, target) =>
            {
                GainDurability(me.Hero.Weapon, 1);
            }));
            R.Card(91989, "ETC_103", Cry((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, me.Opponent.HeroClass,
                    c => IsSpell(c) && !me.Opponent.DeckZone.Any(d => d.Card.IsSameCardAs(c))))));
            R.Card(92243, "ETC_104", Rattle((game, me, source, target) => Surf(game, me, source)));
            R.Token(92244, "ETC_104e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1),
                    Effects.Attack_N(1), Effects.Health_N(1)),
                DeathrattleTask = Do((game, me, source, target) => Surf(game, me, source))
            });
            R.Card(92246, "ETC_105", EndOfTurn((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, source, Pick(game, held), 2, 2);
            }));
            R.Card(92249, "ETC_106", Cry((game, me, source, target) =>
                new AddEnchantmentTask("ETC_106e", EntityType.CONTROLLER).Process(game, me, source, null)));
            R.Token(95141, "ETC_106e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MECHANICAL)),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MECHANICAL)))
            } });
            R.Card(92256, "ETC_110", Cry((game, me, source, target) =>
            {
                if (!(target is Minion idol) || !(source is Minion artist)) return;
                int position = artist.ZonePosition;
                if (Generic.TransformBlock.Invoke(me, idol.Card, artist))
                    Enchant(game, me.BoardZone[position], "ETC_110e", me.BoardZone[position]); // untouchable-ok: the copy this card just became
            }), OtherIfAny);
            R.Token(92257, "ETC_110e", new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(3)) });
            R.Card(92258, "ETC_111", EndOfTurn((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, IsSpell);
                if (pool.Length == 0 || me.Opponent.DeckZone.IsFull) return;
                Generic.InsertIntoDeck(me.Opponent, Entity.FromCard(me.Opponent, Pick(game, pool), creator: source), -1);
            }));
            R.Card(90699, "ETC_325", Cry((game, me, source, target) =>
            {
                if (Finale(me) && source is Minion medic) medic.HasLifeSteal = true;
            }));
            R.Card(90700, "ETC_326", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY
                    && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL)))));
            R.Card(90972, "ETC_336", Cry((game, me, source, target) =>
            {
                int birds = OtherCopiesPlayed((IPlayable)source);
                Buff(game, source, (IPlayable)source, birds, birds);
            }), Shows(OtherCopiesPlayed));
            R.Card(91874, "ETC_350", Cry((game, me, source, target) =>
            {
                var seen = new System.Collections.Generic.HashSet<Race>();
                foreach (var held in me.HandZone.Where(c => c is Minion && c != source).ToArray())
                    if (held.Card.Races.Where(r => r != Race.INVALID).Any(seen.Add)) Buff(game, source, held, 1, 1);
            }));
            R.Card(90808, "ETC_418", Cry((game, me, source, target) => Draw(game, me, c => c is Weapon)));
            R.Card(90966, "ETC_419", When(TriggerType.AFTER_ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                if (!(source is Minion mosher) || mosher.Health <= 0 || mosher.ToBeDestroyed
                    || mosher[GameTag.TAG_SCRIPT_DATA_ENT_1] != 0) return;
                Buff(game, source, mosher, 1, 0);
                var foes = Foes(me).Where(m => m.Health > 0).ToArray();
                if (foes.Length == 0) return;
                mosher[GameTag.TAG_SCRIPT_DATA_ENT_1] = 1;
                Adventures.DungeonRun.BossHelpers.ForcedAttack(mosher, Pick(game, foes));
                mosher[GameTag.TAG_SCRIPT_DATA_ENT_1] = 0;
            }));
            R.Card(90968, "ETC_420", Cry((game, me, source, target) =>
            {
                if (target is Minion dressed && source is Minion tailor)
                    Buff(game, source, dressed, tailor.AttackDamage, tailor.Health);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                PlayReq.REQ_NONSELF_TARGET));
            R.Card(91252, "ETC_425", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) AddToHand(me.Opponent, source, Cards.FromId("ETC_425t"));
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) Token(game, me, source, "ETC_425t");
                })
            });
            R.Keep(92238, "ETC_425t");
            R.Card(92235, "ETC_540", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
                Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && School(c, Fire))));
            R.Card(92237, "ETC_541", Cry((game, me, source, target) =>
            {
                bool finale = Finale(me);
                var theirs = me.Opponent.DeckZone.Select(c => c.Card).ToArray();
                foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
                foreach (var card in theirs) Generic.InsertIntoDeck(me, Entity.FromCard(me, card, creator: source), -1, replaces: true);
                if (finale) Generic.Draw(me);
            }));
            R.Card(92240, "ETC_542", Cry((game, me, source, target) =>
            {
                if (!Finale(me) || !(source is Minion guard)) return;
                foreach (var foe in Foes(me))
                {
                    if (guard.Health <= 0 || guard.ToBeDestroyed) return;
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(foe, guard);
                }
            }));
            R.Card(92242, "ETC_543", Cry((game, me, source, target) =>
            {
                if (!Finale(me) || !(source is Minion raiser)) return;
                foreach (var near in raiser.GetAdjacentMinions()) near.HasDivineShield = true;
            }));
            R.Card(88982, "ETC_742", Cry((game, me, source, target) =>
            {
                if (RemixIf.LastCardCostOne(source)) Buff(game, source, (IPlayable)source, 1, 1);
            }), RemixKit.GlowsWhen(RemixIf.LastCardCostOne));
        }

        private static void Surf(Game game, Controller me, IEntity source)
        {
            var others = AllMinions(game).Where(m => m != source && m.Health > 0).ToArray();
            if (others.Length > 0) Enchant(game, source, "ETC_104e", Pick(game, others));
        }
    }
}
