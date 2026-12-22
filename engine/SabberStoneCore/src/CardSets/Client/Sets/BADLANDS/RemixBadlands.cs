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
    // Remix: Showdown in the Badlands and Delve into Deepholm, without Death Knight and Demon Hunter cards.
    internal static partial class RemixBadlands
    {
        // How many times this player has Excavated this game.
        private const GameTag Excavated = RemixIf.Excavated;

        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };
        private static Power Both(Act act) => new Power { PowerTask = Do(act), DeathrattleTask = Do(act) };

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
        private static Action<Card> Enemy => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
        private static Action<Card> Choose => card => card.Tags[GameTag.CHOOSE_ONE] = 1;

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static void Hit(IEntity source, IPlayable target, int amount, bool spell = false)
        {
            if (target is ICharacter victim) Damage(source, victim, amount, spell);
        }

        private static Minion Token(Game game, Controller me, IEntity source, string id) =>
            Summon(game, me, source, Cards.FromId(id));

        private static Minion Random(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var pool = Remix2019.Pool(game, source, match);
            return pool.Length > 0 ? Summon(game, me, source, Pick(game, pool)) : null;
        }

        private static IPlayable Get(Game game, Controller me, IEntity source, Card card, string mark = null, int times = 1)
        {
            if (me.HandZone.IsFull) return null;
            var made = Entity.FromCard(me, card, creator: source);
            Generic.AddHandPhase.Invoke(me, made);
            if (mark != null)
                for (int i = 0; i < times; i++) Enchant(game, source, mark, made);
            return made;
        }

        private static IPlayable Get(Game game, Controller me, IEntity source, string id, string mark = null, int times = 1) =>
            Get(game, me, source, Cards.FromId(id), mark, times);

        private static void HeroAttack(Game game, Controller me, IEntity source, int attack)
        {
            for (int i = 0; i < attack; i++) Enchant(game, source, "AV_294e", me.Hero);
        }

        private static void Mark(Game game, Controller me, IEntity source, string id, EntityType on = EntityType.CONTROLLER) =>
            new AddEnchantmentTask(id, on).Process(game, me, source, null);

        private static void Gift(Remix2019Registrar R, int dbf, string id, Act rattle) => R.Token(dbf, id, new Power
        {
            Enchant = new Enchant(new Effect(GameTag.DEATHRATTLE, EffectOperator.SET, 1)),
            DeathrattleTask = Do(rattle)
        });

        // Quickdraw: the card is played the turn it reached the hand (KeywordRules.Quickdraw, which the hand glow asks too).
        internal static bool Quickdraw(Game game, IEntity source) => KeywordRules.Quickdraw(source);

        // "If your deck started with no duplicates" (RemixKit.StartedUnique): Elise WW_392, WW_815, DEEP_037.
        private static bool Unique(IEntity source) => RemixKit.StartedUnique(source.Controller);

        // Turns in a row, ending with the previous one, in which this player played an Elemental (RemixKit).
        private static int Streak(Game game, Controller me) => ElementalStreak(me);

        private static void Excavate(Game game, Controller me, IEntity source)
        {
            string legend = me.HeroClass switch
            {
                CardClass.MAGE => "WW_001t24",
                CardClass.ROGUE => "WW_001t23",
                CardClass.WARLOCK => "WW_001t25",
                CardClass.WARRIOR => "WW_001t27",
                CardClass.PALADIN => "DEEP_999t4",
                CardClass.SHAMAN => "DEEP_999t5",
                _ => null
            };
            var tiers = new[]
            {
                new[] { "WW_001t", "WW_001t2", "WW_001t18", "WW_001t3", "WW_001t4" },
                new[] { "WW_001t5", "WW_001t7", "WW_001t8", "WW_001t9" },
                new[] { "WW_001t11", "WW_001t12", "WW_001t13", "WW_001t14", "WW_001t16", "WW_001t17" },
                legend == null ? null : new[] { legend }
            };
            int done = me[Excavated];
            me[Excavated] = done + 1;
            Get(game, me, source, Pick(game, tiers[done % (legend == null ? 3 : 4)]));
            // Dormant Excavators (WW_375) wake two turns sooner for each Excavate.
            var buried = Cards.FromAssetId(101454);
            foreach (var minion in me.BoardZone.Where(m => m.IsDormant && m.Card.IsSameCardAs(buried)).ToArray()) // untouchable-ok: dormant minions are the point
                DormantRules.Accelerate(minion, 2);
        }

        private static void FreeCard(Game game, Controller me, IEntity source, int cost) => Discover(game, me, source,
            Remix2019.Pool(game, source, c => c.Cost == cost && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL)),
            ChoiceAction.HAND, Do((g, c, s, found) =>
            {
                if (found != null) Enchant(g, s, "WW_001t14e", found);
            }));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Treasures(R);
            Stragglers(R);
            Classes(R);
            Holy(R);
            Fighters(R);
            Neutrals(R);
            Deepholm(R);
        }

        // Excavate, Quickdraw, Tradeable and Legendary cards.
        private static bool Prized(IPlayable card) => card.Card[(GameTag)3114] == 1 || card.Card[(GameTag)2905] == 1
            || card.Card[GameTag.TRADEABLE] == 1 || card.Card.Rarity == Rarity.LEGENDARY;

        private static void Stragglers(Remix2019Registrar R)
        {
            R.Card(98769, "WW_003", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(Prized)
            } });
            R.Token(103568, "WW_375e", new Power());
            R.Card(101454, "WW_375", new Power(), card => card.Dormant = new DormantDefinition(6, "WW_375e"));
            // The Azerite Hawk, the Mage's legendary treasure.
            R.Card(102027, "WW_001t24", Cry((game, me, source, target) =>
            {
                if (me.HandZone.IsFull) return;
                var titan = Entity.FromCard(me, Cards.FromId(Pick(game, new[] { "TTN_075", "TTN_092", "TTN_415",
                    "TTN_429", "TTN_721", "TTN_800", "TTN_858", "TTN_903", "TTN_960" })));
                Generic.AddHandPhase.Invoke(me, titan);
                Enchant(game, source, "AV_139e", titan);
            }));
        }

        private static void Treasures(Remix2019Registrar R)
        {
            R.Card(98739, "WW_001t2", Cry((game, me, source, target) =>
            {
                me.Hero.TakeHeal((IPlayable)source, 3);
                Generic.Draw(me);
            }));
            R.Card(98859, "WW_001t18", Cry((game, me, source, target) =>
            {
                Get(game, me, source, "GAME_005");
                Get(game, me, source, "GAME_005");
            }));
            R.Card(98740, "WW_001t3", Cry((game, me, source, target) => FreeCard(game, me, source, 2)));
            R.Keep(98741, "WW_001t4");
            R.Card(98742, "WW_001t5", Cry((game, me, source, target) =>
            {
                Hit(source, target, 3, true);
                Damage(source, me.Opponent.Hero, 3, true);
            }), AnyMinion);
            R.Card(98747, "WW_001t7", Cry((game, me, source, target) =>
            {
                if (target is Minion flushed) Generic.ReturnToHandBlock.Invoke(flushed.Controller, flushed);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(98748, "WW_001t8", Cry((game, me, source, target) =>
            {
                if (!(target is Minion centre)) return;
                foreach (var minion in centre.GetAdjacentMinions().Append(centre).ToArray()) Buff(game, source, minion, 1, 2);
            }), AnyMinion);
            R.Card(98749, "WW_001t9", Cry((game, me, source, target) => FreeCard(game, me, source, 3)));
            // remix 8.37: a Location (2 Durability). Its stats are set when it is activated, never when it is played: a
            // targeted play made the client drop it as a targeted spell (no board slot), the play was refused and the hand
            // stayed dead (run:2494).
            R.Card(98755, "WW_001t11", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.Minion,
                Task = Do((game, me, source, target) =>
                {
                    if (target is Minion shaped) Enchant(game, source, "WW_001t11e", shaped);
                })
            } });
            R.Token(98758, "WW_001t11e", new Power { Enchant = new Enchant(Effects.SetAttack(6), Effects.SetMaxHealth(7)) });
            R.Card(98759, "WW_001t12", Cry((game, me, source, target) =>
            {
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 3, true);
            }));
            R.Keep(98760, "WW_001t13");
            R.Card(98761, "WW_001t14", Cry((game, me, source, target) => FreeCard(game, me, source, 5)));
            R.Token(99205, "WW_001t14e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
            R.Card(98744, "WW_001t16", Rattle((game, me, source, target) =>
                Random(game, me, source, c => IsMinion(c) && c.Cost == 2)));
            R.Keep(98857, "WW_001t17");

            R.Card(102067, "WW_001t23", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var spell = Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c));
                    if (spell != null) Enchant(game, source, RemixKit.CostsOne, spell);
                }
            }));
            R.Card(102068, "WW_001t25", Cry((game, me, source, target) =>
            {
                Damage(source, me.Opponent.Hero, 10);
                me.Hero.TakeHeal((IPlayable)source, 10);
            }));
            R.Card(102039, "WW_001t27", Cry((game, me, source, target) =>
            {
                Card[] Giants() => Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 8);
                Discover(game, me, source, Giants(), ChoiceAction.SUMMON,
                    Do((g, c, s, made) => Discover(g, c, s, Giants(), ChoiceAction.SUMMON)));
            }));
            R.Card(104581, "DEEP_999t4", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Cast<IPlayable>().Concat(me.HandZone.Where(c => c is Minion))
                    .Concat(me.DeckZone.Where(c => c is Minion)).Where(c => c != source).ToArray()) Buff(game, source, minion, 2, 2);
            }));
            // "Keeping their original Costs" (KeptCostTransform): each new minion costs what the one it replaced did, and is
            // the player's, in the same place. remix 8.39: they kept their own, higher Cost.
            R.Card(104584, "DEEP_999t5", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Where(m => m != source))
                {
                    int cost = KeptCostTransform.PickCost(minion, 3);
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                    if (pool.Length > 0) KeptCostTransform.Transform(game, source, minion, Pick(game, pool), "DEEP_999t5e");
                }
            }));
            R.Token(109427, "DEEP_999t5e", KeptCostTransform.Mark());
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(101975, "WW_816", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Draw(game, me, c => c is Minion && c.Card.IsRace(Race.DRAGON), card => Buff(game, source, card, 1, 1));
            }));
            R.Card(101976, "WW_818", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 2), ChoiceAction.STACK,
                Do((g, c, s, chosen) =>
                {
                    Summon(g, c, s, chosen.Card,
                        with: born => Enchant(g, s, "WW_818e", born));
                }))));
            R.Token(101983, "WW_818e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(2)) });
            R.Card(101369, "WW_821", new Power(), Choose);
            void Dragons(Game game, Controller me, IEntity source, Func<Card, bool> match)
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.DRAGON) && match(c));
            }
            R.Card(102003, "WW_821t1", Cry((game, me, source, target) => Dragons(game, me, source, c => c.Cost <= 5)));
            R.Card(102004, "WW_821t2", Cry((game, me, source, target) => Dragons(game, me, source, c => c.Cost > 5)));
            R.Card(101053, "WW_822", Cry((game, me, source, target) =>
            {
                int dragons = me.HandZone.Count(c => c is Minion && c != source && c.Card.IsRace(Race.DRAGON));
                for (int i = 0; i < dragons; i++) Summon(game, me, source, ((IPlayable)source).Card);
            }));
            R.Card(101054, "WW_823", Cry((game, me, source, target) =>
            {
                bool quick = Quickdraw(game, source);
                if (target is ICharacter healed) healed.TakeHeal((IPlayable)source, 7);
                if (quick) me.UsedMana = Math.Max(0, me.UsedMana - 2);
            }), Anything);
            R.Card(101057, "WW_825", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                .Count(f => p.Game.HistoryEntity(f.EntityId) is Minion m && m.Controller == p.Controller && m.Card.IsRace(Race.DRAGON))) });

            R.Card(100171, "WW_806", Cry((game, me, source, target) =>
            {
                Token(game, me, source, "WW_806t");
                Token(game, me, source, "WW_806t");
            }));
            R.Keep(100185, "WW_806t");
            R.Card(100191, "WW_807", Rattle((game, me, source, target) =>
            {
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.BEAST));
                foreach (var minion in me.HandZone.Where(c => c is Minion).ToArray()) Buff(game, source, minion, 1, 1);
            }));
            R.Card(100172, "WW_808", Cry((game, me, source, target) =>
            {
                if (Quickdraw(game, source)) Mark(game, me, source, "WW_808e", EntityType.SOURCE);
            }));
            R.Token(101940, "WW_808e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)) { IsOneTurnEffect = true }
            });
            R.Card(100173, "WW_809", Rattle((game, me, source, target) =>
            {
                if (((Minion)source).AttackDamage >= 4) Summon(game, me, source, ((IPlayable)source).Card);
            }));
            R.Card(101950, "WW_811", Cry((game, me, source, target) => Draw(game, me, c => c is Minion, card =>
            {
                Buff(game, source, card, 1, 1);
                Enchant(game, source, "WW_811e", card);
            })));
            Gift(R, 101951, "WW_811e", (game, me, source, target) => Get(game, me, source, "WW_811"));
            R.Card(100178, "WW_812", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) Enchant(game, source, "WW_812e", minion);
            }));
            Gift(R, 100190, "WW_812e", (game, me, source, target) =>
                Random(game, me, source, c => IsMinion(c) && c.IsRace(Race.BEAST) && c.Cost <= 3));
            R.Card(101953, "WW_813", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
                Get(game, me, source, "DS1_185")));
            R.Card(100179, "WW_814", Both((game, me, source, target) =>
            {
                int attack = ((Minion)source).AttackDamage;
                Random(game, me, source, c => IsMinion(c) && c.IsRace(Race.BEAST) && c.Cost == attack);
            }));
            R.Card(100180, "WW_815", Cry((game, me, source, target) =>
            {
                // This minion is Immune this turn and attacks each enemy while it lives.
                if (!Unique(source) || !(source is Minion self)) return;
                Mark(game, me, source, "WW_815e", EntityType.SOURCE);
                foreach (var enemy in Enemies(me))
                {
                    if (self.Zone?.Type != Zone.PLAY || self.ToBeDestroyed) break;
                    if (enemy.ToBeDestroyed || enemy.Health <= 0 || (enemy is Minion foe && foe.Zone?.Type != Zone.PLAY)) continue;
                    ForceAttack(self, enemy);
                }
            }), RemixKit.GlowsWhenStartedUnique);
            R.Token(103446, "WW_815e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.IMMUNE, EffectOperator.SET, 1)) { IsOneTurnEffect = true }
            });

            R.Card(99221, "WW_009", Cry((game, me, source, target) =>
            {
                if (target is ICharacter frozen) frozen.IsFrozen = true;
                Excavate(game, me, source);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_ENEMY_TARGET));
            R.Card(101462, "WW_377", Cry((game, me, source, target) =>
            {
                var struck = Quickdraw(game, source) ? Enemies(me)
                    : target is Minion centre ? centre.GetAdjacentMinions().Append(centre).Cast<ICharacter>().ToArray()
                    : Array.Empty<ICharacter>();
                foreach (var enemy in struck) Damage(source, enemy, 2, true);
            }), RemixKit.AimsUnlessPowered(Enemy));
            R.Card(101849, "WW_422", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.ENEMY,
                // Only a card played on the turn it entered the hand springs it.
                Condition = new SelfCondition(p => KeywordRules.Quickdraw(p)),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is IPlayable played)) return;
                    Get(game, me, source, played.Card, "WW_001t14e");
                }))
            } });
            R.Card(101873, "WW_424", Cry((game, me, source, target) =>
            {
                for (int i = Streak(game, me); i > 0; i--) Summon(game, me, source, ((IPlayable)source).Card);
            }), Shows(ElementalStreak));
            R.Card(101875, "WW_426", Cry((game, me, source, target) =>
            {
                Excavate(game, me, source);
                for (int i = me.HandZone.Count; i > 0; i--)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 1);
                }
            }));
            R.Card(101876, "WW_427", Cry((game, me, source, target) =>
            {
                for (int i = 10 + me.CurrentSpellPower; i > 0; i--)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) break;
                    Damage(source, Pick(game, live), 1);
                }
                Random(game, me, source, c => IsMinion(c) && c.Cost == 10);
            }));
            // Tae'thelan Bloodwatcher: cards that didn't start in your deck cost (4) less (but not less than 1). remix 8.37: a card
            // of (2) to (4) went to (0).
            R.Card(101880, "WW_430", new Power { Aura = FlooredDiscount.Hand(4, 1,
                p => !p.Game.HistoryFacts.Query.StartedInDeck(p.Id, p.Controller.Id), restless: true) });
            R.Card(101939, "WW_432", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ExcavatedTwice(source)) return;
                for (int i = 0; i < 2; i++)
                {
                    var secrets = Remix2019.Pool(game, source, c => c.IsSecret && c.Class == CardClass.MAGE
                        && !me.SecretZone.Any(s => s.Card.IsSameCardAs(c)));
                    if (secrets.Length > 0 && !me.SecretZone.IsFull) CastCopy(game, me, source, Pick(game, secrets));
                }
            }), RemixKit.GlowsWhen(RemixIf.ExcavatedTwice));
        }

        private static void Holy(Remix2019Registrar R)
        {
            R.Card(101109, "WW_051", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var mine = Token(game, me, source, "WW_051t");
                    if (mine != null) RemixKit.GainRush(mine);
                    Token(game, me.Opponent, source, "WW_051t");
                }
            }));
            R.Keep(101431, "WW_051t");
            R.Card(100118, "WW_335", Cry((game, me, source, target) => Mark(game, me, source, "WW_335e")));
            R.Token(100119, "WW_335e", NextSpellDiscount.Mark(Effects.ReduceCost(2), thisTurn: false, new SelfCondition(p => School(p.Card, RemixKit.Holy))));
            R.Card(100121, "WW_336", new Power
            {
                Aura = new AdaptiveCostEffect(p => Foes(p.Controller).Length),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var enemy in Enemies(me)) Damage(source, enemy, 3, true);
                })
            });
            R.Card(100195, "WW_341", Cry((game, me, source, target) => Mark(game, me, source, "WW_341e")));
            R.Token(101931, "WW_341e", new Power
            {
                Aura = new Aura(AuraType.BOARD, Effects.Attack_N(2), new Effect(GameTag.LIFESTEAL, EffectOperator.SET, 1))
                {
                    Condition = new SelfCondition(p => p == p.Controller.BoardZone.Interactable.FirstOrDefault()),
                    Restless = true
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        var aura = (Enchantment)source;
                        if (++aura[GameTag.TAG_SCRIPT_DATA_ENT_1] >= 3) aura.Remove();
                    })
                }
            });
            R.Card(100230, "WW_342", Cry((game, me, source, target) =>
            {
                Buff(game, source, (IPlayable)source, me.HandZone.Count(c => c != source), 0);
            }));
            R.Card(100285, "WW_345", Cry((game, me, source, target) =>
            {
                for (int i = 1; i <= 8; i++)
                {
                    string id = "WW_345t" + i;
                    if (Get(game, me, source, id) == null) Token(game, me, source, id);
                }
            }));
            R.Keep(102920, "WW_345t1"); R.Keep(102921, "WW_345t2"); R.Keep(102922, "WW_345t3"); R.Keep(102924, "WW_345t4");
            R.Keep(102926, "WW_345t5"); R.Keep(102927, "WW_345t6"); R.Keep(102928, "WW_345t7"); R.Keep(102929, "WW_345t8");
            R.Card(101142, "WW_365", Cry((game, me, source, target) =>
            {
                if (!(target is Minion arrested)) return;
                bool quick = Quickdraw(game, source);
                Enchant(game, source, "WW_365e", arrested);
                if (quick) Damage(source, arrested, 1, true);
            }), AnyMinion);
            R.Token(104990, "WW_365e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });
            R.Card(101162, "WW_366", new Power { Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller.HandZone.Count - 1)) });

            void Bottle(Game game, Controller me, IEntity source, string id, int excess)
            {
                if (excess <= 0) return;
                var bottle = Get(game, me, source, id);
                if (bottle == null) return;
                bottle[GameTag.TAG_SCRIPT_DATA_NUM_1] = excess;
            }
            int Held(IEntity source) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
            void Bugs(Game game, Controller me, IEntity source, int amount)
            {
                int summoned = 0;
                while (summoned < amount && !me.BoardZone.IsFull && Token(game, me, source, "WW_052t") != null) summoned++;
                Bottle(game, me, source, "WW_052t2", amount - summoned);
            }
            R.Card(101110, "WW_052", Cry((game, me, source, target) => Bugs(game, me, source, 10)));
            R.Keep(102058, "WW_052t");
            R.Card(102057, "WW_052t2", Cry((game, me, source, target) => Bugs(game, me, source, Held(source))));
            void Leaf(Game game, Controller me, IEntity source, IPlayable target, int amount)
            {
                if (!(target is Minion struck)) return;
                int health = Math.Max(0, struck.Health);
                Damage(source, struck, amount, true);
                Bottle(game, me, source, "WW_393t", amount - health);
            }
            R.Card(102051, "WW_393", Cry((game, me, source, target) => Leaf(game, me, source, target, 10)), Enemy);
            R.Card(102056, "WW_393t", Cry((game, me, source, target) => Leaf(game, me, source, target, Held(source))), Enemy);
            void Water(Game game, Controller me, IEntity source, IPlayable target, int amount)
            {
                if (!(target is ICharacter healed)) return;
                int missing = healed.Damage;
                healed.TakeHeal((IPlayable)source, amount);
                Bottle(game, me, source, "WW_395t", amount - missing);
            }
            var Damaged = Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_DAMAGED_TARGET);
            R.Card(102054, "WW_395", Cry((game, me, source, target) => Water(game, me, source, target, 8)), Damaged);
            R.Card(102055, "WW_395t", Cry((game, me, source, target) => Water(game, me, source, target, Held(source))), Damaged);
            R.Card(101382, "WW_053", Cry((game, me, source, target) =>
            {
                foreach (var card in game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Opponent.Id
                    && p.Turn == game.Turn - 1).Select(p => game.HistoryEntity(p.EntityId)?.Card).Where(c => c != null).ToArray())
                    Get(game, me, source, card);
            }));
            R.Card(101481, "WW_381", Cry((game, me, source, target) =>
            {
                if (source is Minion hauler) Damage(source, hauler, 4);
            }));
            R.Card(101955, "WW_384", Cry((game, me, source, target) =>
            {
                var deck = Quickdraw(game, source) ? me.Opponent.DeckZone : me.DeckZone;
                Discover(game, me, source, deck.Where(c => c is Spell).Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray());
            }));
            R.Card(101958, "WW_387", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                .Count(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId)?.Card.Cost == 1)) });
            R.Card(101989, "WW_392", Cry((game, me, source, target) =>
            {
                if (!Unique(source)) return;
                foreach (var card in Some(game, me.DeckZone.Where(c => c is Minion).Select(c => c.Card).ToArray(), 4))
                {
                    Summon(game, me, source, card,
                        with: born => Enchant(game, source, "WW_392e", born));
                }
            }), RemixKit.GlowsWhenStartedUnique);
            R.Token(101990, "WW_392e", new Power { Enchant = new Enchant(Effects.SetAttack(5), Effects.SetMaxHealth(5)) });
            R.Card(102052, "WW_394", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c != source && c.Cost == 1).Select(c => c.Card).ToArray())
                    Get(game, me, source, card);
            }));
            R.Card(104999, "WW_600", Cry((game, me, source, target) =>
            {
                var held = me.Opponent.HandZone.Where(c => c is Minion).Select(c => c.Card).ToArray();
                if (held.Length == 0) return;
                Summon(game, me, source, Pick(game, held),
                    with: born => Enchant(game, source, "WW_600e", born));
            }));
            R.Token(105000, "WW_600e", new Power { Enchant = new Enchant(Effects.SetAttack(4), Effects.SetMaxHealth(4)) });
        }

        private static void Fighters(Remix2019Registrar R)
        {
            R.Card(99129, "WW_006", Cry((game, me, source, target) =>
            {
                Minion first = null;
                for (int i = 0; i < 2; i++)
                {
                    var foes = Foes(me).Where(m => m.Health > 0).ToArray();
                    if (foes.Length == 0) return;
                    var struck = Pick(game, foes);
                    Damage(source, struck, 2, true);
                    if (struck == first) Get(game, me, source, "GAME_005");
                    first = struck;
                }
            }));
            R.Card(101133, "WW_363", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (Quickdraw(game, source)) Get(game, me, source, "GAME_005");
                }),
                ComboTask = Do((game, me, source, target) => Get(game, me, source, "GAME_005"))
            });
            R.Card(100935, "WW_410", Cry((game, me, source, target) =>
            {
                Hit(source, target, 7, true);
                for (int i = 0; i < 7; i++) Generic.Draw(me);
            }), AnyMinion);
            R.Card(100937, "WW_412", Rattle((game, me, source, target) => Excavate(game, me, source)));
            R.Card(100938, "WW_413", Cry((game, me, source, target) =>
            {
                if (RemixIf.ExcavatedTwice(source) && target is Minion flung) flung.Destroy();
            }), RemixKit.AimsWhen(RemixIf.ExcavatedTwice, Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET)));
            R.Card(100942, "WW_415", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell coin) || coin.Card.Id != "GAME_005") return;
                var legend = Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY
                    && c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER
                    && c.Class != CardClass.DEATHKNIGHT);
                if (legend != null) Enchant(game, source, RemixKit.CostsOne, legend);
            }));
            R.Card(100943, "WW_416", Cry((game, me, source, target) =>
            {
                foreach (var rarity in new[] { Rarity.EPIC, Rarity.RARE, Rarity.COMMON })
                    Remix2019.AddRandomToHand(game, me, source, c => c.Rarity == rarity && c.Class != me.HeroClass
                        && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER && c.Class != CardClass.DEATHKNIGHT);
            }));
            R.Card(100944, "WW_417", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    Excavate(game, me, source);
                    if (Quickdraw(game, source)) Excavate(game, me, source);
                }),
                DeathrattleTask = Do((game, me, source, target) => Excavate(game, me, source))
            });

            R.Card(100286, "WW_024", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ElementalLastTurn(source)) return;
                for (int i = 0; i < 2; i++) Token(game, me, source, "WW_024t");
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Keep(100287, "WW_024t");
            R.Card(100288, "WW_026", Cry((game, me, source, target) =>
            {
                int amount = Streak(game, me);
                if (amount == 0) return;
                foreach (var enemy in Enemies(me)) Damage(source, enemy, amount);
            }), Shows(ElementalStreak));
            R.Card(100291, "WW_027", Cry((game, me, source, target) =>
            {
                if (!(target is Minion pal)) return;
                Buff(game, source, pal, 2, 3);
                var races = pal.Card.Races.Where(r => r != Race.INVALID).ToArray();
                if (races.Length > 0)
                    Draw(game, me, c => c is Minion && races.Any(r => c.Card.IsRace(r)));
            }), AnyMinion);
            R.Card(102061, "WW_080", Cry((game, me, source, target) =>
            {
                if (target is ICharacter healed) healed.TakeHeal((IPlayable)source, 5);
                Discover(game, me, source, ClassPool(game, source, me.HeroClass, IsSpell));
            }), Anything);
            R.Card(102059, "WW_090", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 6, true);
                game.DeathProcessingAndAuraUpdate();
                Token(game, me, source, "WW_090t");
            }));
            R.Keep(102060, "WW_090t");
            R.Card(100015, "WW_325", new Power
            {
                Aura = new AdaptiveCostEffect(p => KeywordRules.Quickdraw(p) ? Math.Max(0, p.Card.Cost - 1) : 0),
                PowerTask = Do((game, me, source, target) => Hit(source, target, 4, true))
            }, AnyMinion);
            R.Card(100016, "WW_326", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ElementalLastTurn(source)) Generic.Overload(me, (IPlayable)source, 2);
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn, card => card.Overload = 0));
            R.Card(101482, "WW_382", new Power(), card => card.Overload = 2);

            R.Card(101270, "WW_042", EndOfTurn((game, me, source, target) =>
            {
                for (int i = 0; i < 3 && me.DeckZone.Count > 0; i++)
                    me.GraveyardZone.Add(me.DeckZone.Remove(me.DeckZone[0]));
            }));
            R.Card(102148, "WW_092", Cry((game, me, source, target) =>
            {
                var bottom = me.DeckZone.Take(3).ToArray();
                if (bottom.Length == 0) return;
                Discover(game, me, source, bottom.Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(), ChoiceAction.STACK,
                    Do((g, c, s, chosen) =>
                    {
                        var kept = false;
                        foreach (var card in bottom)
                        {
                            if (card.Zone != c.DeckZone) continue;
                            if (!kept && card.Card.IsSameCardAs(chosen.Card))
                            {
                                Generic.Draw(c, card);
                                kept = true;
                            }
                            else c.GraveyardZone.Add(c.DeckZone.Remove(card));
                        }
                    }));
            }));
            R.Card(101464, "WW_378", Cry((game, me, source, target) =>
            {
                if (!(target is Minion smoked)) return;
                Damage(source, smoked, 1, true);
                if (smoked.Health <= 0) Excavate(game, me, source);
            }), AnyMinion);
            R.Card(103462, "WW_436", Cry((game, me, source, target) =>
            {
                if (!Quickdraw(game, source))
                {
                    var spells = me.HandZone.Where(c => c is Spell && c != source).ToArray();
                    if (spells.Length > 0)
                    {
                        int low = spells.Min(s => s.Cost);
                        Generic.DiscardBlock.Invoke(me, Pick(game, spells.Where(s => s.Cost == low).ToArray()));
                    }
                }
                for (int i = 0; i < 2; i++)
                {
                    var car = Token(game, me, source, "WW_437t");
                    if (car != null) RemixKit.GainRush(car);
                }
            }));
            R.Keep(103464, "WW_437t");
            R.Card(103463, "WW_437", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ExcavatedTwice(source)) return;
                for (int i = 0; i < 6; i++)
                {
                    var car = Token(game, me, source, "WW_437t");
                    if (car != null) RemixKit.GainRush(car);
                }
            }), RemixKit.GlowsWhen(RemixIf.ExcavatedTwice));
            R.Card(102904, "WW_442", Rattle((game, me, source, target) => Excavate(game, me, source)));

            R.Card(100114, "WW_334", Cry((game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 6);
                Excavate(game, me, source);
            }));
            R.Card(100537, "WW_346", Cry((game, me, source, target) =>
            {
                int attack = source is Minion tortoise ? tortoise.AttackDamage : 0;
                foreach (var foe in Foes(me)) Damage(source, foe, attack);
            }));
            R.Card(100539, "WW_347", When(TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Minion guard && guard.HasTaunt && source is Weapon axe)
                    GainDurability(axe, 1);
            }));
            R.Card(100546, "WW_349", Cry((game, me, source, target) =>
            {
                var all = AllMinions(game);
                if (all.Length < 2) return;
                var winner = RemixIf.ExcavatedTwice(source) ? (Minion)source : Pick(game, all);
                foreach (var loser in all.Where(m => m != winner)) loser.Destroy();
            }), RemixKit.GlowsWhen(RemixIf.ExcavatedTwice));
            R.Card(101480, "WW_380", Cry((game, me, source, target) =>
            {
                if (target is Minion blasted) blasted.Destroy();
                Excavate(game, me, source);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET, PlayReq.REQ_DAMAGED_TARGET));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(98762, "WW_001", Cry((game, me, source, target) => Excavate(game, me, source)));
            R.Card(98768, "WW_002", Cry((game, me, source, target) => Excavate(game, me, source)));
            R.Card(100234, "WW_025", new Power { Aura = new AdaptiveCostEffect(p => Streak(p.Game, p.Controller)) });
            R.Card(98734, "WW_300", When(TriggerType.AFTER_PLAY_MINION, TriggerSource.ENEMY, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Minion prey && source is Minion spider
                    && prey.Zone?.Type == Zone.PLAY && spider.AttackDamage > 0)
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(spider, prey);
            }));
            R.Card(100101, "WW_331", Rattle((game, me, source, target) => Get(game, me, source, "WW_331t")));
            R.Card(100102, "WW_331t", Cry((game, me, source, target) => Hit(source, target, 0, true)), Anything);
            R.Card(100103, "WW_332", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 2 && !me.Opponent.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(me.Opponent, source,
                        Entity.FromCard(me.Opponent, Cards.FromId("WW_331t"), creator: source));
            }));
            R.Card(100113, "WW_333", When(TriggerType.AFTER_PLAY_CARD, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (me.HandZone.Count < 3)
                    Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.MURLOC));
            }));
            R.Card(100553, "WW_351", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.BEAST), card =>
                {
                    for (int i = 0; i < 3; i++) Enchant(game, source, "AV_114e", card);
                })));
            R.Card(101093, "WW_360", Cry((game, me, source, target) =>
            {
                Summon(game, me, source, ((IPlayable)source).Card);
                if (Quickdraw(game, source)) Summon(game, me, source, ((IPlayable)source).Card);
            }));
            R.Keep(101461, "WW_376");
            R.Card(101483, "WW_383", Cry((game, me, source, target) => Mark(game, me, source, "WW_383e")));
            R.Token(103607, "WW_383e", When(TriggerType.DRAW, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(target is Spell drawn)) return;
                Get(game, drawn.Controller, source, drawn.Card);
                ((Enchantment)source).Remove();
            }));
            R.Card(101966, "WW_391", EndOfTurn((game, me, source, target) => Generic.Draw(me)));
            R.Card(102129, "WW_397", Rattle((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m.Controller != me || !m.IsRace(Race.ELEMENTAL)))
                    Damage(source, minion, 2);
            }));
            R.Card(102170, "WW_398", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c != source).ToArray();
                foreach (var card in held)
                {
                    if (me.DeckZone.IsFull) break;
                    me.HandZone.Remove(card);
                    Generic.ShuffleIntoDeck(me, source, card);
                }
                for (int i = 0; i < held.Length; i++) Generic.Draw(me);
            }));
            R.Card(102171, "WW_399", Rattle((game, me, source, target) =>
            {
                var mine = me.DeckZone.TopCard;
                var theirs = me.Opponent.DeckZone.TopCard;
                Generic.Draw(me);
                Generic.Draw(me.Opponent);
                if (mine == null || theirs == null || mine.Card.Cost == theirs.Card.Cost) return;
                var loser = mine.Card.Cost < theirs.Card.Cost ? mine : theirs;
                if (loser.Zone == loser.Controller.HandZone)
                    loser.Controller.GraveyardZone.Add(loser.Controller.HandZone.Remove(loser));
            }));
            R.Card(101871, "WW_423", Cry((game, me, source, target) =>
            {
                if (!(target is Minion served)) return;
                Generic.ReturnToHandBlock.Invoke(me, served);
                if (served.Zone == me.HandZone) Buff(game, source, served, 2, 2);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                PlayReq.REQ_NONSELF_TARGET));
            R.Card(101877, "WW_428", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ElementalLastTurn(source)) return;
                Discover(game, me, source, Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.ELEMENTAL)));
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Card(101881, "WW_431", new Power
            {
                Trigger = AtTurnEnd(Do((game, me, source, target) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1] += 2)),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    for (int i = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1]; i > 0; i--)
                    {
                        var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                        if (live.Length == 0) return;
                        Damage(source, Pick(game, live), 1);
                    }
                })
            });
            // "If you're holding another N-Cost card": the effect and the hand glow read the same RemixIf method.
            void Holding(Remix2019Registrar registrar, int dbf, string id, Func<IPlayable, bool> holding, Act act, Action<Card> more = null) =>
                registrar.Card(dbf, id, Cry((game, me, source, target) =>
                {
                    if (holding((IPlayable)source)) act(game, me, source, target);
                }), RemixKit.GlowsWhen(holding, more));
            Holding(R, 101968, "WW_433", RemixIf.HoldingAnother3Cost, (game, me, source, target) =>
                Random(game, me, source, c => IsMinion(c) && c.Cost == 3));
            Holding(R, 98704, "WW_901", RemixIf.HoldingAnother2Cost, (game, me, source, target) => Get(game, me, source, "GAME_005"));
            Holding(R, 98750, "WW_906", RemixIf.HoldingAnother4Cost, (game, me, source, target) => Hit(source, target, 4),
                Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET));
            R.Card(101971, "WW_435", new Power { Aura = new Aura(AuraType.BOARD_EXCEPT_SOURCE,
                new Effect(GameTag.RUSH, EffectOperator.SET, 1))
            {
                Condition = new SelfCondition(p => p.Card.IsRace(Race.BEAST))
            } });
            R.Card(102902, "WW_440", Rattle((game, me, source, target) =>
            {
                foreach (var race in new[] { Race.ELEMENTAL, Race.BEAST })
                {
                    var found = me.DeckZone.Where(c => c is Minion && c.Card.IsRace(race)).ToArray();
                    if (found.Length == 0 || me.BoardZone.IsFull) continue;
                    var one = (Minion)me.DeckZone.Remove(Pick(game, found));
                    Generic.SummonBlock.Invoke(game, one, -1, source);
                }
            }));
            R.Card(102001, "WW_827", EndOfTurn((game, me, source, target) => Get(game, me, source, "WW_816t")));
            R.Keep(101977, "WW_816t");
            R.Card(98701, "WW_900", Cry((game, me, source, target) =>
            {
                var foes = Foes(me).Where(m => m.Health > 0).ToArray();
                if (foes.Length == 0) return;
                var struck = Pick(game, foes);
                var near = struck.GetAdjacentMinions().ToArray();
                Damage(source, struck, 2);
                if (Quickdraw(game, source) && near.Length > 0) Damage(source, Pick(game, near), 2);
            }));
        }

        private static void Deepholm(Remix2019Registrar R)
        {
            R.Card(102434, "DEEP_029", Cry((game, me, source, target) =>
            {
                if (!KeywordRules.Finale(me)) return;
                for (int i = me.BaseMana; i > 0; i--)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 1);
                }
            }));
            R.Card(102158, "DEEP_003", Cry((game, me, source, target) =>
            {
                Hit(source, target, 1, true);
                int cost = 1 + me.CurrentSpellPower;
                Random(game, me, source, c => IsMinion(c) && c.Cost == cost);
            }), Anything);
            R.Card(102161, "DEEP_005", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Random(game, me, source, c => IsMinion(c) && c[GameTag.DEATHRATTLE] == 1 && c.Cost <= 3);
            }));
            R.Card(102149, "DEEP_000", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    var mine = Mine(me);
                    if (mine.Length == 0) return;
                    int top = mine.Max(m => m.Card.Cost);
                    Summon(game, me, source, Pick(game, mine.Where(m => m.Card.Cost == top).ToArray()).Card);
                }))
            } });
            R.Card(102160, "DEEP_004", new Power
            {
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1]++)
                },
                Aura = new AdaptiveCostEffect(p => p[GameTag.TAG_SCRIPT_DATA_ENT_1])
            });
            R.Card(102732, "DEEP_034", Cry((game, me, source, target) =>
            {
                if (RemixIf.ElementalLastTurn(source)) Generic.Draw(me);
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Card(102733, "DEEP_035", Rattle((game, me, source, target) =>
            {
                foreach (var minion in Mine(me)) BonusEffects.GiveRandom(minion, (IPlayable)source, 1);
            }));
            R.Card(104573, "DEEP_036", Rattle((game, me, source, target) =>
            {
                foreach (var minion in me.HandZone.Concat(me.DeckZone)
                    .Where(c => c is Minion && c.Card.IsRace(Race.ELEMENTAL)).Cast<Minion>().ToArray())
                    Buff(game, source, minion, minion.AttackDamage, minion.BaseHealth);
            }));
            R.Card(102741, "DEEP_037", Cry((game, me, source, target) =>
            {
                if (!Unique(source)) return;
                // Three are shown: the one picked is summoned and the other two go to the hand.
                var offered = Some(game, Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.ELEMENTAL)), 3).ToArray();
                if (offered.Length == 0) return;
                Discover(game, me, source, offered, ChoiceAction.STACK, Do((g, c, s, chosen) =>
                {
                    if (chosen == null) return;
                    Summon(g, c, s, chosen.Card);
                    foreach (var other in offered.Where(card => !card.IsSameCardAs(chosen.Card))) Get(g, c, s, other);
                }));
            }), RemixKit.GlowsWhenStartedUnique);
            R.Card(102163, "DEEP_007", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ExcavatedTwice(source)) return;
                foreach (var foe in Foes(me)) Generic.TransformBlock.Invoke(foe.Controller, Cards.FromId("EX1_506a"), foe);
            }), RemixKit.GlowsWhen(RemixIf.ExcavatedTwice));
            R.Card(104526, "DEEP_018", Cry((game, me, source, target) =>
            {
                if (target is Minion shielded) shielded.HasDivineShield = true;
                Excavate(game, me, source);
            }), AnyMinion);
            R.Card(102728, "DEEP_033", Cry((game, me, source, target) =>
            {
                if (source is Minion fossil) BonusEffects.GiveRandom(fossil, fossil, 2);
                Excavate(game, me, source);
            }));
            R.Card(104537, "DEEP_021", Cry((game, me, source, target) =>
            {
                if (!(target is Minion stolen)) return;
                if (!me.HandZone.IsFull) Generic.TakeToHandFromBoard(me, stolen);
                else stolen.Controller.SetasideZone.Add(stolen.Controller.BoardZone.Remove(stolen));
            }), Enemy);
            R.Card(102422, "DEEP_023", EndOfTurn((game, me, source, target) =>
            {
                foreach (var ally in Mine(me).Cast<ICharacter>().Append(me.Hero)) ally.TakeHeal((IPlayable)source, 2);
            }));
            R.Card(102423, "DEEP_025", Cry((game, me, source, target) =>
            {
                if (!(target is Minion shattered)) return;
                Get(game, me, source, shattered.Card);
                if (!me.DeckZone.IsFull)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, shattered.Card, creator: source));
                Summon(game, me, source, shattered.Card);
            }), AnyMinion);
            R.Card(102426, "DEEP_026", Cry((game, me, source, target) => DiscoverFromDeck(game, me, source, c => c is Minion,
                (g, c, s, chosen) => c.Hero.TakeHeal((IPlayable)s, chosen.Card.Cost))));
            R.Card(102254, "DEEP_014", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
                Generic.Draw(me)));
            R.Card(102421, "DEEP_022", Cry((game, me, source, target) =>
            {
                foreach (var race in new[] { Race.PIRATE, Race.ELEMENTAL })
                    Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(race) && c.Class != me.HeroClass);
            }));
            R.Card(102172, "DEEP_008", EndOfTurn((game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 2);
                Generic.Draw(me);
            }));
            R.Card(102173, "DEEP_009", Cry((game, me, source, target) =>
            {
                Hit(source, target, 8, true);
                Excavate(game, me, source);
            }), AnyMinion);
            R.Card(102435, "DEEP_030", Both((game, me, source, target) =>
            {
                Generic.Draw(me);
                Damage(source, me.Hero, 2);
            }));
            R.Card(102443, "DEEP_031", Cry((game, me, source, target) =>
            {
                Hit(source, target, 6, true);
                Random(game, me, source, c => IsMinion(c) && c.Cost == 6);
                for (int i = 0; i < 6 && me.DeckZone.Count > 0; i++)
                    me.GraveyardZone.Add(me.DeckZone.Remove(me.DeckZone[0]));
            }), Anything);
            R.Card(102724, "DEEP_032", Cry((game, me, source, target) =>
            {
                if (!(target is Minion centre)) return;
                var caught = centre.GetAdjacentMinions().Append(centre).ToArray();
                foreach (var minion in caught) minion.IsFrozen = true;
                Damage(source, me.Hero, caught.Length);
            }), AnyMinion);
            R.Card(102175, "DEEP_010", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays().Any(f => f.ControllerId == p.Controller.Id
                    && f.Turn == p.Game.Turn - 2 && p.Game.HistoryEntity(f.EntityId) is IPlayable played && IsSpell(played.Card)) ? 2 : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 3; i++)
                    {
                        foreach (var minion in AllMinions(game)) Damage(source, minion, 1, true);
                        game.DeathProcessingAndAuraUpdate();
                    }
                })
            });
            R.Card(102249, "DEEP_011", Cry((game, me, source, target) =>
            {
                if (!(target is Minion burned)) return;
                Damage(source, burned, 2, true);
                if (burned.Health > 0 && !burned.ToBeDestroyed) HeroAttack(game, me, source, 3);
            }), AnyMinion);
        }
    }
}
