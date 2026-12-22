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
    // Wild cards that were still out. Random picks stand in for the choices a few of them offer.
    internal static class RemixFifthOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Trigger InHand(Act act) => new Trigger(TriggerType.TURN_START)
            { TriggerSource = TriggerSource.FRIENDLY, TriggerActivation = TriggerActivation.HAND, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            using (owner.Game.History ? owner.Game.PowerHistory.Visual(owner.Game, Presentation.VisualPhase.Create, target: made) : null)
                owner.HandZone.Add(made);
            return made;
        }

        private static void Become(Controller me, IEntity source, string id)
        {
            var held = (IPlayable)source;
            if (held.Zone == me.HandZone) Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId(id), false);
        }

        private static bool Spell(Card card) => card.Type == CardType.SPELL && !card.IsQuest && card[GameTag.QUEST] == 0;

        private static Action<Card> AimMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

        private static Minion[] Neighbours(Minion minion) => minion.Controller.BoardZone.Interactable
            .Where(m => Math.Abs(m.ZonePosition - minion.ZonePosition) == 1).ToArray();

        // Each turn in hand the card turns into its other side.
        private static void Flipping(Remix2019Registrar R, int dbf, string id, int otherDbf, string other,
            Act first, Act second, Action<Card> more = null)
        {
            R.Card(dbf, id, new Power { PowerTask = Do(first), Trigger = InHand((game, me, source, target) =>
                Become(me, source, other)) }, more);
            R.Card(otherDbf, other, new Power { PowerTask = Do(second), Trigger = InHand((game, me, source, target) =>
                Become(me, source, id)) }, more);
        }

        // Each turn in hand the card turns into another of its extra effects.
        private static void Remixed(Remix2019Registrar R, int dbf, string id, (int Dbf, string Id, Power Power)[] sides)
        {
            Trigger Shuffle() => InHand((game, me, source, target) => Become(me, source,
                Pick(game, sides.Where(s => s.Id != ((IPlayable)source).Card.Id).Select(s => s.Id).ToArray())));
            R.Card(dbf, id, new Power { Trigger = Shuffle() });
            foreach (var side in sides)
            {
                side.Power.Trigger = side.Power.Trigger ?? Shuffle();
                R.Card(side.Dbf, side.Id, side.Power);
            }
        }

        // Yogg-Saron, Master of Fate: the spells its owner has cast this game, as the engine counts them on the player
        // (NUM_SPELLS_PLAYED_THIS_GAME); the card's PLAYER_TAG_THRESHOLD (tag 1780) shows them (RemixKit.ShowsPlayerCount).
        private static int SpellsCastCounted(IPlayable card) => card.Controller.NumSpellsPlayedThisGame;
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        private static bool TenSpellsCast(IEntity source) => SpellsCastCounted((IPlayable)source) >= 10;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Yogg-Saron, Master of Fate: the Wheel of Yogg-Saron after ten spells.
            R.Card(60445, "DMF_004", Cry((game, me, source, target) =>
            {
                if (!TenSpellsCast(source)) return;
                switch (Pick(game, new[] { 0, 1, 2, 3, 4, 5 }))
                {
                    case 0: // Mysterybox
                        for (int i = 0, n = Math.Min(30, me.NumSpellsPlayedThisGame); i < n && game.State != State.COMPLETE; i++)
                        {
                            var pool = Remix2019.Pool(game, source, Spell);
                            if (pool.Length > 0) CastCopy(game, me, source, Pick(game, pool));
                        }
                        break;
                    case 1: // Hand of Fate
                        var spells = Remix2019.Pool(game, source, Spell);
                        while (!me.HandZone.IsFull && spells.Length > 0)
                            Hold(me, source, Pick(game, spells))[GameTag.COST] = 0;
                        break;
                    case 2: // Curse of Flesh
                        var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION);
                        while (!me.BoardZone.IsFull && minions.Length > 0) Summon(game, me, source, Pick(game, minions));
                        foreach (var minion in Mine(me)) GainRush(minion);
                        break;
                    case 3: // Mindflayer Goggles
                        foreach (var foe in Some(game, Foes(me).ToArray(), 3))
                        {
                            if (me.BoardZone.IsFull) break;
                            var stack = new TaskStack();
                            var control = new ControlTask(EntityType.TARGET);
                            control.Process(game, me, source, foe, stack);
                        }
                        break;
                    case 4: // Devouring Hunger
                        var others = AllMinions(game).Where(m => m != source && !m.ToBeDestroyed).ToArray();
                        int attack = others.Sum(m => m.AttackDamage), health = others.Sum(m => m.Health);
                        foreach (var minion in others) minion.Destroy();
                        if (source is Minion yogg) Buff(game, source, yogg, attack, health);
                        break;
                    default: // Rod of Roasting
                        var pyro = Cards.FromId("EX1_279");
                        for (int i = 0; i < 40 && game.State != State.COMPLETE && me.Hero.Health > 0
                             && me.Opponent.Hero.Health > 0; i++)
                            CastCopy(game, me, source, pyro);
                        break;
                }
            }), RemixKit.GlowsWhen(TenSpellsCast, ShowsPlayerCount(SpellsCastCounted)));

            // The brochures that flip each turn.
            Flipping(R, 110771, "WORK_017", 112379, "WORK_017t",
                (game, me, source, target) =>
                {
                    if (!(target is Minion friend)) return;
                    Enchant(game, source, "WORK_017e", friend);
                    Enchant(game, source, "WORK_017e2", friend);
                },
                (game, me, source, target) =>
                {
                    if (!(target is Minion foe)) return;
                    foe.Silence();
                    Enchant(game, source, "WORK_017te", foe);
                }, AimMinion);
            R.Token(110770, "WORK_017e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)) { IsOneTurnEffect = true }
            });
            R.Token(112378, "WORK_017e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Token(112380, "WORK_017te", new Power { Enchant = new Enchant(Effects.AttackHealth_N(-2)) });
            Flipping(R, 110848, "WORK_030", 110847, "WORK_030t",
                (game, me, source, target) =>
                {
                    if (!(target is Minion hit)) return;
                    var beside = Neighbours(hit);
                    Damage(source, hit, 3, spell: true);
                    foreach (var minion in beside) minion.IsFrozen = true;
                },
                (game, me, source, target) =>
                {
                    if (!(target is Minion hit)) return;
                    var beside = Neighbours(hit);
                    Damage(source, hit, 3, spell: true);
                    foreach (var minion in beside) Damage(source, minion, 1, spell: true);
                }, AimMinion);
            Flipping(R, 110882, "WORK_050", 112389, "WORK_050t",
                (game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++)
                        Draw(game, me, c => c is Minion, drawn => Enchant(game, source, "WORK_050e", drawn));
                },
                (game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++)
                        Draw(game, me, c => c.Card.Type == CardType.SPELL, drawn => drawn.Cost = Math.Max(0, drawn.Cost - 1));
                });
            R.Token(112388, "WORK_050e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // The Remixed minions.
            void Get(Game game, Controller me, IEntity source, Func<Card, bool> match)
            {
                var pool = Remix2019.Pool(game, source, match);
                for (int i = 0; i < 2 && pool.Length > 0; i++) Hold(me, source, Pick(game, pool));
            }
            Remixed(R, 94727, "JAM_000", new[]
            {
                (94728, "JAM_000t", Cry((game, me, source, target) =>
                    Get(game, me, source, c => Spell(c) && School(c, Frost)))), // "two random Frost spells" (2 is Fire)
                (94729, "JAM_000t2", Cry((game, me, source, target) =>
                    Get(game, me, source, c => c.Type == CardType.MINION && c.IsRace(Race.MECHANICAL)))),
                (94730, "JAM_000t3", Cry((game, me, source, target) =>
                {
                    Hold(me, source, Cards.FromId("GAME_005"));
                    Hold(me, source, Cards.FromId("GAME_005"));
                })),
            });
            void Totem(Game game, Controller me, IEntity source, string id) => Summon(game, me, source, Cards.FromId(id));
            Remixed(R, 95454, "JAM_012", new[]
            {
                (95455, "JAM_012t", Cry((game, me, source, target) => Totem(game, me, source, "ETC_105"))),
                (95826, "JAM_012t2", Cry((game, me, source, target) => Totem(game, me, source, "EX1_575"))),
                (95827, "JAM_012t3", Cry((game, me, source, target) => Totem(game, me, source, "EX1_565"))),
                (95828, "JAM_012t4", Cry((game, me, source, target) => Totem(game, me, source, "JAM_010"))),
            });
            Remixed(R, 95408, "JAM_015", new[]
            {
                // The weapon gains the Attack: Hero.AttackDamage's setter wrote the hero's own Attack for good.
                (95409, "JAM_015t", Cry((game, me, source, target) => { if (source is Weapon fork) fork[GameTag.ATK] += 2; })),
                (95410, "JAM_015t2", Cry((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 5))),
                (95412, "JAM_015t4", Cry((game, me, source, target) =>
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c[GameTag.TAUNT] == 1);
                    Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, t) => { }));
                })),
            });
            R.Card(95464, "JAM_033", new Power { Trigger = InHand((game, me, source, target) =>
                Become(me, source, Pick(game, new[] { "JAM_033t", "JAM_033t2", "JAM_033t3", "JAM_033t4" }))) });
            foreach (var (dbf, id) in new[] { (95465, "JAM_033t"), (95466, "JAM_033t2"), (95467, "JAM_033t3"), (95468, "JAM_033t4") })
                R.Card(dbf, id, new Power { Trigger = InHand((game, me, source, target) =>
                {
                    var others = new[] { "JAM_033t", "JAM_033t2", "JAM_033t3", "JAM_033t4" }
                        .Where(o => o != ((IPlayable)source).Card.Id).ToArray();
                    Become(me, source, Pick(game, others));
                }) });

            // Remornia: after it attacks, it is your weapon.
            R.Card(77704, "REV_316", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (!(source is Minion blade) || blade.Zone != me.BoardZone || blade.ToBeDestroyed) return;
                me.SetasideZone.Add(me.BoardZone.Remove(blade));
                Equip(me, (Weapon)Entity.FromCard(me, Cards.FromId("REV_316t"), creator: source));
            }, TriggerSource.SELF) });
            R.Card(77705, "REV_316t", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (me.BoardZone.IsFull || !(source is Weapon blade)) return;
                Summon(game, me, source, Cards.FromId("REV_316"));
                blade.ToBeDestroyed = true;
            }, TriggerSource.HERO) });

            // The spell a minion learned is cast by its Battlecry.
            Minion Teach(Controller me, IEntity source, string student, Card spell)
            {
                var pupil = Hold(me, source, Cards.FromId(student)) as Minion;
                if (pupil != null) pupil[GameTag.TAG_SCRIPT_DATA_NUM_1] = spell.AssetId;
                return pupil;
            }
            Power Learned() => Cry((game, me, source, target) =>
            {
                int spell = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (spell != 0) CastCopy(game, me, source, Cards.FromAssetId(spell));
            });
            R.Card(72598, "TSC_052", Cry((game, me, source, target) =>
            {
                var pool = ClassPool(game, source, me.HeroClass, c => Spell(c) && c.Cost <= 3);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found == null) return;
                    var lesson = found.Card;
                    if (found.Zone == c.HandZone) c.SetasideZone.Add(c.HandZone.Remove(found));
                    Teach(c, s, "TSC_052t", lesson);
                }));
            }));
            R.Card(72597, "TSC_052t", Learned());
            R.Card(103124, "TOY_504", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Draw(game, me, c => c.Card.Type == CardType.SPELL && c.Cost >= 5, drawn =>
                    {
                        if (drawn.Zone != me.HandZone) return;
                        var lesson = drawn.Card;
                        me.SetasideZone.Add(me.HandZone.Remove(drawn));
                        Teach(me, source, "TOY_504t", lesson);
                    });
            }));
            R.Card(103125, "TOY_504t", Learned());

            // StarCraft.
            R.Card(113163, "SC_750", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Draw(game, me, c => Protoss(c.Card));
                Summon(game, me, source, Cards.FromId("SC_751t"));
            }));
            R.Card(113732, "SC_751t", new Power(), card => card.Tags[GameTag.CHARGE] = 1);
            R.Card(113176, "SC_757", Cry((game, me, source, target) =>
            {
                if (!(target is Minion original)) return;
                Generic.Copy(me, source, original, Zone.PLAY, initialize: Born(born => Enchant(game, source, "SC_757e", born)));
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Token(113737, "SC_757e", new Power { Trigger = new Trigger(TriggerType.PREDAMAGE)
            {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 0),
                SingleTask = Do((game, me, source, target) => game.CurrentEventData.EventNumber *= 2)
            } });
            // A second Templar merges the two into an Archon.
            void Merge(Game game, Controller me, IEntity source)
            {
                var other = Mine(me).FirstOrDefault(m => m != source && !m.ToBeDestroyed
                    && (m.Card.Id == "SC_752" || m.Card.Id == "SC_765"));
                if (other == null || !(source is Minion self)) return;
                me.SetasideZone.Add(me.BoardZone.Remove(other));
                me.SetasideZone.Add(me.BoardZone.Remove(self));
                Summon(game, me, source, Cards.FromId("SC_671t1"));
            }
            R.Card(113165, "SC_752", new Power { PowerTask = Do((game, me, source, target) =>
            {
                if (target is Minion gone) gone.Destroy();
                Merge(game, me, source);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(113739, "SC_765", Cry((game, me, source, target) =>
            {
                foreach (var foe in Foes(me).ToArray()) Damage(source, foe, 2);
                Damage(source, me.Opponent.Hero, 2);
                Merge(game, me, source);
            }));
            R.Token(113202, "SC_671t1", new Power());

            R.Card(112799, "SC_000", new Power
            {
                LocationActivation = new LocationActivation { Task = Do((game, me, source, target) =>
                    Hold(me, source, Cards.FromId("SC_010"))) },
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in Mine(me).Where(m => Zerg(m.Card))) GainRush(minion);
                })
            });
            R.Card(113664, "SC_019", new Power
            {
                LocationActivation = new LocationActivation { Task = Do((game, me, source, target) =>
                {
                    foreach (var foe in Foes(me).ToArray()) Damage(source, foe, 1);
                    Damage(source, me.Opponent.Hero, 1);
                }) },
                DeathrattleTask = Do((game, me, source, target) => Summon(game, me, source, Cards.FromId("SC_006")))
            });
            R.Card(112834, "SC_003", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
                Hold(me, source, Cards.FromId("SC_003t")))) });
            void Molt(Game game, Controller me, IEntity source, IPlayable held)
            {
                var pool = Cards.All.Where(c => c.Type == CardType.MINION && c.Implemented && c.Collectible && Zerg(c)).ToArray();
                if (pool.Length == 0 || held.Zone != me.HandZone) return;
                var next = Generic.ChangeEntityBlock.Invoke(me, held, Pick(game, pool), true) ?? held;
                Enchant(game, next, "SC_003te", next);
            }
            R.Card(113569, "SC_003t", new Power { Trigger = InHand((game, me, source, target) =>
                Molt(game, me, source, (IPlayable)source)) });
            R.Token(113571, "SC_003te", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                if (((Enchantment)source).Target is IPlayable held) Molt(game, me, source, held);
            }) });

            // Locations.
            void Place(Game game, Controller me, IEntity source, Card card)
            {
                if (me.BoardZone.IsFull) return;
                Generic.PlayLocation(me, game, (BoardObject)Entity.FromCard(me, card, creator: source), -1, true);
            }
            R.Card(105546, "VAC_506", Cry((game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.LOCATION);
                for (int i = 0; i < 2 && pool.Length > 0; i++) Place(game, me, source, Pick(game, pool));
            }));

            // Jade Display: every Display grows with each one that breaks.
            R.Card(104598, "TOY_803", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                // untouchable-ok: growing its own copies wherever they are
                foreach (var display in me.HandZone.Concat(me.DeckZone).Concat(me.BoardZone)
                             .Where(c => c.Card.Id == "TOY_803").ToArray())
                    Enchant(game, source, "TOY_803e2", display);
                Grant(game, me, source, "TOY_803e");
                int sales = me.AppliedEnchantments.Count(e => e.Card.Id == "TOY_803e");
                for (int i = 0; i < 2 && !me.DeckZone.IsFull; i++)
                {
                    var display = Entity.FromCard(me, Cards.FromId("TOY_803"), creator: source);
                    Generic.ShuffleIntoDeck(me, source, display);
                    for (int n = 0; n < sales; n++) Enchant(game, source, "TOY_803e2", display);
                }
            }) });
            R.Token(111518, "TOY_803e", new Power());
            R.Token(111519, "TOY_803e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Thori'belore goes Dormant on the board until its owner casts a Fire spell.
            R.Card(93881, "RLK_604", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var sleeper = Summon(game, me, source, Cards.FromId("RLK_604t"));
                if (sleeper != null) DormantRules.Make(sleeper, null, "TOY_647e2", sleeper);
            }) }, card => card.Tags[GameTag.RUSH] = 1);
            R.Card(84295, "RLK_604t", new Power());
            R.Card(104968, "TOY_647e2", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(((Enchantment)source).Target is Minion sleeper) || sleeper.Zone != me.BoardZone
                    || !(game.CurrentEventData?.EventSource is Spell spell) || !School(spell.Card, 2)) return;
                me.SetasideZone.Add(me.BoardZone.Remove(sleeper));
                Summon(game, me, source, Cards.FromId("RLK_604"));
            }) }, card => card.Tags[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] = 1);

            // Jerry Rig Carpenter: both halves of a Choose One spell.
            R.Card(65584, "DED_003", Cry((game, me, source, target) =>
                Draw(game, me, c => c.Card.Type == CardType.SPELL && c.Card.ChooseOne, drawn =>
                {
                    if (drawn.Zone != me.HandZone) return;
                    var whole = drawn.Card;
                    me.SetasideZone.Add(me.HandZone.Remove(drawn));
                    foreach (var half in new[] { "a", "b" })
                        if (Cards.Find(whole.Id + half) is Card side) Hold(me, source, side);
                })));
        }
    }
}
