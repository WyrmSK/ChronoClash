using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // More of the Wild cards that were still out.
    internal static class RemixSixthOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Trigger InHand(TriggerType type, Act act) => new Trigger(type)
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
            owner.HandZone.Add(made);
            return made;
        }

        private static bool Spell(Card card) => card.Type == CardType.SPELL && !card.IsQuest && card[GameTag.QUEST] == 0;

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        private static void SummonOne(Game game, Controller me, IEntity source, Card[] pool)
        {
            if (pool.Length > 0 && !me.BoardZone.IsFull) Summon(game, me, source, Pick(game, pool));
        }

        private static Action<Card> AimCharacter => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0));
        private static Action<Card> AimMinion => Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

        // A card that keeps changing in hand: the marker on it changes it again.
        private static void Shift(Game game, Controller me, IEntity source, IPlayable held, Card into, string marker)
        {
            if (into == null || held.Zone != me.HandZone) return;
            var next = Generic.ChangeEntityBlock.Invoke(me, held, into, true) ?? held;
            Enchant(game, next, marker, next);
        }

        // Concoctions: each card is a list of effects; holding two plain ones mixes them.
        private static readonly (int Dbf, string Id, string Effects)[] Concoctions =
        {
            (86115, "RLK_570t1", "S"), (86117, "RLK_570t2", "D"), (86156, "RLK_570t3", "X"),
            (86157, "RLK_570t4", "C"), (86162, "RLK_570t5", "W"),
            (88178, "RLK_570t1t4", "SS"), (86173, "RLK_570t1t2", "SD"), (86174, "RLK_570t1t3", "SX"),
            (86172, "RLK_570t1t1", "SC"), (86158, "RLK_570tt1", "SW"), (88179, "RLK_570t2t2", "DD"),
            (86182, "RLK_570t2t1", "DX"), (86179, "RLK_570t4t1", "DC"), (86161, "RLK_570tt4", "DW"),
            (88177, "RLK_570t3t", "XX"), (86180, "RLK_570t4t2", "XC"), (86159, "RLK_570tt2", "XW"),
            (88180, "RLK_570t4t3", "CC"), (86160, "RLK_570tt3", "CW"), (88181, "RLK_570tt5", "WW"),
        };

        private static bool Same(string a, string b) =>
            new string(a.OrderBy(c => c).ToArray()) == new string(b.OrderBy(c => c).ToArray());

        // Number Cruncher's "Choose Thrice".
        private static void Crunch(Game game, Controller me, IEntity source, int times)
        {
            if (times == 0) return;
            Choose(game, me, source, new[] { Cards.FromId("WORK_025a"), Cards.FromId("WORK_025b") }, (g, c, s, chosen) =>
            {
                bool attack = chosen.Id == "WORK_025a";
                if (s is Minion self && self.Zone == c.BoardZone) Buff(g, s, self, attack ? 2 : 0, attack ? 0 : 2);
                Crunch(g, c, s, times - 1);
            });
        }

        private static void Brew(Game game, Controller me, IEntity source) =>
            Brew(me, source, Concoctions[Pick(game, new[] { 0, 1, 2, 3, 4 })].Id);

        private static void Brew(Controller me, IEntity source, string brewed)
        {
            var fresh = Concoctions.First(p => p.Id == brewed);
            var held = me.HandZone.FirstOrDefault(c => Concoctions.Take(5).Any(p => c.Card.IsSameCardAs(Cards.FromId(p.Id))));
            if (held == null) { Hold(me, source, Cards.FromId(fresh.Id)); return; }
            string pair = Concoctions.First(p => held.Card.IsSameCardAs(Cards.FromId(p.Id))).Effects + fresh.Effects;
            var mixed = Concoctions.Skip(5).FirstOrDefault(p => Same(p.Effects, pair));
            if (mixed.Id != null) Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId(mixed.Id), false);
        }

        private static void Drink(Game game, Controller me, IEntity source, IPlayable target, string effects)
        {
            foreach (var effect in effects)
                switch (effect)
                {
                    case 'S':
                        SummonOne(game, me, source,
                            Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 3));
                        break;
                    case 'D':
                        var foes = Foes(me).Where(m => !m.ToBeDestroyed).ToArray();
                        if (foes.Length > 0) Pick(game, foes).Destroy();
                        break;
                    case 'X':
                        if (target is ICharacter hit) Damage(source, hit, 3, spell: true);
                        break;
                    case 'C':
                        var others = Remix2019.Pool(game, source, c =>
                            c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL && c.Type != CardType.HERO);
                        if (others.Length == 0) break;
                        var made = Hold(me, source, Pick(game, others));
                        if (made != null) made.Cost = Math.Max(0, made.Cost - 3);
                        break;
                    default:
                        Generic.Draw(me);
                        Generic.Draw(me);
                        break;
                }
        }

        // Mordresh Fire Eye: the damage its owner's Hero Power has dealt this game (the engine keeps it on the player, tag 1025,
        // which the card's PLAYER_TAG_THRESHOLD names).
        private static int HeroPowerDamageDealt(IPlayable card) => card.Controller.NumHeroPowerDamageThisGame;
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        private static bool TenHeroPowerDamage(IEntity source) => HeroPowerDamageDealt((IPlayable)source) >= 10;
        // Jan'alai, the Dragonhawk: the same count, 8 or more.
        private static bool EightHeroPowerDamage(IEntity source) => HeroPowerDamageDealt((IPlayable)source) >= 8;
        // Colossus: "Deal @ damage", 1 and 1 more for each Protoss spell its owner has cast this game.
        private static int ColossusDamage(IPlayable card) => 1 + Played(card.Controller).Count(p => IsSpell(p.Card) && Protoss(p.Card));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            foreach (var (dbf, id, effects) in Concoctions)
                R.Card(dbf, id, Cry((game, me, source, target) => Drink(game, me, source, target, effects)),
                    effects.Contains('X') ? AimCharacter : null);
            R.Card(86112, "RLK_568", Cry((game, me, source, target) => Brew(game, me, source)));
            R.Card(86111, "RLK_569", Cry((game, me, source, target) =>
            {
                var brews = Concoctions.Take(5).Select(p => Cards.FromId(p.Id)).ToArray();
                DiscoverThen(game, me, source, brews, (g, c, s, first) =>
                {
                    Brew(c, s, first.Id);
                    DiscoverThen(g, c, s, brews, (g2, c2, s2, second) => Brew(c2, s2, second.Id));
                });
            }));
            R.Card(86109, "RLK_570", Cry((game, me, source, target) => Grant(game, me, source, "RLK_570e")));
            R.Token(86110, "RLK_570e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(99))
                {
                    Condition = new SelfCondition(p => p.Card.Id.StartsWith("RLK_570t", StringComparison.Ordinal)),
                    RemoveTrigger = (TriggerType.PLAY_CARD,
                        new SelfCondition(p => p.Card.Id.StartsWith("RLK_570t", StringComparison.Ordinal)))
                }
            });
            R.Card(86119, "RLK_571", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) => Brew(game, me, source))) });
            R.Card(86120, "RLK_572", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.ALL,
                Condition = new SelfCondition(p => p is Minion),
                SingleTask = Do((game, me, source, target) => Brew(game, me, source))
            } });

            R.Card(61649, "DMF_075", Cry((game, me, source, target) =>
            {
                var drawn = Generic.Draw(me);
                if (drawn == null || me.DeckZone.Count == 0) return;
                int cost = drawn.Card.Cost;
                Choose(game, me, source, new[] { Cards.FromId("DMF_075a"), Cards.FromId("DMF_075a2") }, (g, c, s, guess) =>
                {
                    if (c.DeckZone.Count == 0) return;
                    int next = c.DeckZone.TopCard.Card.Cost;
                    if (guess.Id == "DMF_075a" ? next > cost : next < cost) Generic.Draw(c);
                });
            }));

            R.Card(61942, "YOP_004", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var primes = new[] { "BT_019t", "BT_028t", "BT_109t", "BT_123t", "BT_136t", "BT_197t", "BT_210t",
                    "BT_309t", "BT_713t" };
                foreach (var id in Some(game, primes, 3))
                    if (!me.DeckZone.IsFull)
                        Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, Cards.FromId(id), creator: source));
            }) });

            // Shenanigans: the opponent's second card of a turn becomes a Banana.
            R.Card(61955, "YOP_017", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    var them = me.Opponent;
                    if (game.CurrentPlayer != them || them.NumCardsDrawnThisTurn != 2 || target.Zone != them.HandZone) return;
                    Generic.ChangeEntityBlock.Invoke(them, target, Cards.FromId("EX1_014t"), false);
                }))
            } });

            // Oh My Yogg!: their spell becomes another of the same Cost.
            R.Card(61187, "DMF_236", new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || spell[GameTag.CANT_PLAY] == 1) return;
                    spell[GameTag.CANT_PLAY] = 1;
                    int cost = CostRules.PlayedCost(spell);
                    var pool = Remix2019.Pool(game, source, c => Spell(c) && c.Cost == cost && !c.IsSecret);
                    if (pool.Length > 0) CastCopy(game, me.Opponent, source, Pick(game, pool));
                }))
            } });

            // Hero Power cards.
            R.Card(63059, "BAR_544", Cry((game, me, source, target) =>
            {
                var power = me.Hero.HeroPower;
                var task = power?.Card.Power?.PowerTask;
                if (task == null) return;
                // Retail fires once for each enemy in play, targeting it if the Hero Power can choose targets; an
                // untargeted power (Blessing of the Wisp) still runs once per enemy, with no target argument.
                var targets = Enemies(me);
                // A Hero Power for a minion hits the enemy minions, a friendly one's too, but never the hero (it transformed him).
                bool minionsOnly = power.Card.TargetingType is TargetingType.AllMinions or TargetingType.FriendlyMinions or TargetingType.EnemyMinions;
                foreach (var enemy in targets.Where(t => !(minionsOnly && t is Hero)))
                    task.Process(game, me, power, power.Card.RequiresTarget ? enemy : null, new TaskStack());
            }));
            R.Card(63064, "BAR_547", Cry((game, me, source, target) =>
            {
                if (!TenHeroPowerDamage(source)) return;
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 10);
            }), RemixKit.GlowsWhen(TenHeroPowerDamage, ShowsPlayerCount(HeroPowerDamageDealt)));
            R.Card(50088, "TRL_316", Cry((game, me, source, target) =>
            {
                if (EightHeroPowerDamage(source)) Summon(game, me, source, Cards.FromId("TRL_316t"));
            }), RemixKit.GlowsWhen(EightHeroPowerDamage, ShowsPlayerCount(HeroPowerDamageDealt)));
            R.Card(67873, "AV_115", Cry((game, me, source, target) =>
            {
                me.Hero.HeroPower.Cost = 0;
                Grant(game, me, source, "AV_115e5");
            }));
            R.Token(75840, "AV_115e5", new Power { Trigger = On(TriggerType.INSPIRE, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventTarget is ICharacter frozen) frozen.IsFrozen = true;
                me.Hero.HeroPower.Cost = me.Hero.HeroPower.Card.Cost;
                ((Enchantment)source).Remove();
            }) });
            void Forever(int dbf, string id, int enchantDbf, string enchant, Act gain)
            {
                R.Card(dbf, id, new Power
                {
                    PowerTask = Do((game, me, source, target) => Grant(game, me, source, enchant)),
                    DeathrattleTask = Do((game, me, source, target) => Grant(game, me, source, enchant))
                });
                R.Token(enchantDbf, enchant, new Power { Trigger = On(TriggerType.INSPIRE, gain) });
            }
            Forever(94218, "ETC_382", 92036, "ETC_312e", (game, me, source, target) =>
                me.Hero.GainArmor(me.Hero, 1));
            // One more Attack this turn per Hero Power (Claws); Hero.AttackDamage's setter kept it for good.
            Forever(94249, "ETC_385", 101728, "RLK_659e2", (game, me, source, target) => Enchant(game, me.Hero, "CS2_017o", me.Hero));
            R.Card(104866, "TOY_528", new Power { Trigger = On(TriggerType.INSPIRE, (game, me, source, ignored) =>
            {
                var power = me.Hero.HeroPower;
                var task = power?.Card.Power?.PowerTask;
                var aim = game.CurrentEventData?.EventTarget as ICharacter;
                if (task != null && (aim == null || !aim.ToBeDestroyed))
                    task.Process(game, me, power, aim, new TaskStack());
            }) });

            R.Card(64429, "SW_446", new Power { Trigger = new Trigger(TriggerType.TAKE_DAMAGE)
            {
                TriggerSource = TriggerSource.ALL,
                Condition = new SelfCondition(p => p is Hero),
                SingleTask = Do((game, me, source, target) =>
                {
                    // Written straight on the hero, so the extra point does not set this off again.
                    if (!(game.CurrentEventData?.EventTarget is Hero hero) || game.CurrentEventData.EventNumber <= 0) return;
                    if (hero.Armor > 0) hero.Armor -= 1;
                    else hero.Damage += 1;
                })
            } });

            // Cast When Drawn: each marker catches one spell.
            void CastOnDraw(int enchantDbf, string enchant) => R.Token(enchantDbf, enchant, new Power
            {
                Trigger = On(TriggerType.DRAW, (game, me, source, drawn) =>
                {
                    if (!(drawn is Spell spell) || spell.Zone != me.HandZone || !Spell(spell.Card)) return;
                    var card = spell.Card;
                    me.SetasideZone.Add(me.HandZone.Remove(spell));
                    ((Enchantment)source).Remove();
                    CastCopy(game, me, source, card);
                    Generic.Draw(me);
                })
            });
            CastOnDraw(64440, "SW_447e");
            CastOnDraw(109394, "VAC_443e");
            R.Card(64439, "SW_447", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Grant(game, me, source, "SW_447e");
            }));
            R.Card(108348, "VAC_443", Cry((game, me, source, target) => Grant(game, me, source, "VAC_443e")));

            // Beaststalker Tavish's Beast keeps the hunt going while it kills.
            void Hunt(Game game, Controller me, IEntity source)
            {
                if (me.BoardZone.IsFull) return;
                var beasts = me.DeckZone.OfType<Minion>().Where(m => m.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0) return;
                var beast = Pick(game, beasts);
                me.DeckZone.Remove(beast);
                Generic.SummonBlock.Invoke(game, beast, -1, source);
                GainRush(beast);
                Enchant(game, source, "AV_336e", beast);
            }
            R.Card(70106, "AV_336", Cry((game, me, source, target) => Hunt(game, me, source)));
            R.Token(70112, "AV_336e", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion hit
                        && (hit.ToBeDestroyed || hit.Zone != hit.Controller.BoardZone))
                        Hunt(game, me, source);
                })
            } });

            // Cards that keep changing in the hand.
            R.Card(86092, "RLK_567", new Power { Trigger = InHand(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell)
                    Shift(game, me, source, (IPlayable)source, spell.Card, "DMF_236t");
            }) });
            R.Token(67182, "DMF_236t", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && ((Enchantment)source).Target is IPlayable held)
                    Shift(game, me, source, held, spell.Card, "DMF_236t");
            }) });
            // remix 8.45: never a card only an adventure boss plays (Actions.AdventureCardRules).
            Card Theirs(Game game, Controller me)
            {
                var theirs = me.Opponent.DeckZone.Where(c => !AdventureCardRules.BossOnly(c.Card)).ToArray();
                return theirs.Length == 0 ? null : Pick(game, theirs).Card;
            }
            R.Card(98389, "TTN_741", new Power { Trigger = InHand(TriggerType.TURN_START, (game, me, source, target) =>
                Shift(game, me, source, (IPlayable)source, Theirs(game, me), "TTN_741e")) });
            R.Token(104876, "TTN_741e", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                if (((Enchantment)source).Target is IPlayable held)
                    Shift(game, me, source, held, Theirs(game, me), "TTN_741e");
            }) });
            Trigger Reshape() => InHand(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell) || !(source is IPlayable held)
                    || held.Zone != me.HandZone) return;
                string into = School(spell.Card, 2) ? "TID_709t2" : School(spell.Card, 3) ? "TID_709t3"
                    : School(spell.Card, 1) ? "TID_709t" : null;
                if (into != null && !held.Card.IsSameCardAs(Cards.FromId(into)))
                    Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId(into), false);
            });
            R.Card(72024, "TID_709", new Power { Trigger = Reshape() });
            R.Card(72032, "TID_709t", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var spell in me.HandZone.OfType<Spell>()) spell.Cost = Math.Max(0, spell.Cost - 1);
                }),
                Trigger = Reshape()
            });
            R.Card(72033, "TID_709t2", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion hit)) return;
                    var beside = hit.Controller.BoardZone.Interactable
                        .Where(m => Math.Abs(m.ZonePosition - hit.ZonePosition) == 1).ToArray();
                    Damage(source, hit, 5);
                    foreach (var minion in beside) Damage(source, minion, 2);
                }),
                Trigger = Reshape()
            }, Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(72034, "TID_709t3", new Power
            {
                PowerTask = Do((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 8)),
                Trigger = Reshape()
            });

            R.Card(97406, "TTN_090", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Character,
                    Task = Do((game, me, source, target) =>
                    {
                        var pool = Remix2019.Pool(game, source, Spell);
                        for (int i = 0; i < 4 && pool.Length > 0 && game.State != State.COMPLETE; i++)
                        {
                            // At the chosen character when the spell (or its Choose One option) can aim there.
                            var aim = target as ICharacter;
                            CastCopy(game, me, source, Pick(game, pool), prefer: aim != null && !aim.ToBeDestroyed ? aim : null);
                        }
                    })
                }
            });

            // Wisdomball: a helpful spell at the end of each of your turns.
            R.Card(108515, "TOY_373", Cry((game, me, source, target) =>
                Equip(me, (Weapon)Entity.FromCard(me, Cards.FromId("TOY_373t"), creator: source))));
            R.Card(103271, "TOY_373t", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                if (!(source is Weapon ball)) return;
                var helpful = new[] { "CS2_023", "CS2_025", "CS2_024", "CS2_029", "CS2_027", "EX1_277" };
                CastCopy(game, me, source, Cards.FromId(Pick(game, helpful)));
                ball.Damage += 1;
                if (ball.Durability <= 0) ball.ToBeDestroyed = true;
            })) });

            // Sleepers.
            static Minion Sleeper(IEntity helper) => ((Enchantment)helper).Target as Minion;
            static Action<Card> Clock(int turns) => card =>
            {
                card.Tags[GameTag.DORMANT_AWAKEN_CONDITION_ENCHANT] = 1;
                if (turns > 0) card.Tags[(GameTag)451] = turns;
            };
            R.Card(105101, "TOY_866e", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.ALL,
                Condition = new SelfCondition(p => p is Minion),
                SingleTask = Do((game, me, source, target) =>
                {
                    int fallen = ++((Enchantment)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    DormantRules.Count(source, fallen);
                    if (fallen >= 7) Sleeper(source)?.Awaken();
                })
            } }, Clock(0));
            R.Card(105100, "TOY_866", new Power(), card => card.Dormant = new DormantDefinition(null, "TOY_866e"));
            R.Card(108946, "VAC_511e2", new Power(), Clock(2));
            R.Token(105811, "VAC_511e", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
                Summon(game, me, Sleeper(source) ?? source, Cards.FromId("VAC_511t")))) });
            R.Card(105810, "VAC_511", new Power(), card => card.Dormant = new DormantDefinition(2, "VAC_511e2", "VAC_511e"));
            R.Card(108947, "VAC_511t", new Power(), card => card.Tags[GameTag.TAUNT] = 1);
            R.Card(114227, "GDB_842e2", new Power(), Clock(5));
            R.Token(114229, "GDB_842e3", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                var sleeper = Sleeper(source);
                if (sleeper == null) return;
                var right = me.BoardZone.Where(m => m.ZonePosition > sleeper.ZonePosition && !m.ToBeDestroyed // untouchable-ok: the next minion over
                    && !m.Untouchable).OrderBy(m => m.ZonePosition).FirstOrDefault();
                if (right == null) return;
                right.Destroy();
                DormantRules.Accelerate(sleeper, 2);
            })) });
            R.Card(110870, "GDB_842", new Power(), card => card.Dormant = new DormantDefinition(5, "GDB_842e2", "GDB_842e3"));

            // Lifesaving Aura: a Sunscreen at the end of your next turns.
            R.Card(106446, "VAC_922", Cry((game, me, source, target) =>
            {
                var aura = Grant(game, me, source, "VAC_443e2");
                if (aura != null) aura[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;
            }));
            R.Token(108349, "VAC_443e2", new Power { Trigger = AtTurnEnd(Do((game, me, source, target) =>
            {
                var aura = (Enchantment)source;
                Hold(me, source, Cards.FromId("VAC_917t"));
                if (--aura[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) aura.Remove();
            })) });

            // Sanc'Azel: a minion that attacks becomes a location, and back again.
            R.Card(106449, "VAC_923", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (!(source is Minion hunter) || hunter.Zone != me.BoardZone || hunter.ToBeDestroyed) return;
                me.SetasideZone.Add(me.BoardZone.Remove(hunter));
                Generic.PlayLocation(me, game, (BoardObject)Entity.FromCard(me, Cards.FromId("VAC_923t"), creator: source),
                    -1, true);
            }, TriggerSource.SELF) }, card => card.Tags[GameTag.RUSH] = 1);
            R.Card(106450, "VAC_923t", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.Minion,
                    Task = Do((game, me, source, target) =>
                    {
                        if (!(target is Minion friend) || friend.Controller != me) return;
                        friend.AttackDamage += 3;
                        GainRush(friend);
                        var sanctum = (BoardObject)source;
                        if (sanctum.Zone == me.BoardZone) me.SetasideZone.Add(me.BoardZone.Remove(sanctum));
                        Summon(game, me, source, Cards.FromId("VAC_923"));
                    })
                }
            });

            R.Card(106718, "VAC_936", new Power { Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    // The other seven eighths land straight on the minion.
                    if (game.CurrentEventData?.EventTarget is Minion hit && game.CurrentEventData.EventNumber > 0)
                        hit.Damage += 7 * game.CurrentEventData.EventNumber;
                })
            } });

            // Velarok shows its true form after a card of another class.
            R.Card(101134, "WW_364", new Power { Trigger = InHand(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || !(source is IPlayable held)
                    || held.Zone != me.HandZone || played.Card.Class == me.HeroClass
                    || played.Card.Class == CardClass.NEUTRAL) return;
                Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId("WW_364t"), false);
            }) });
            R.Card(101135, "WW_364t", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL
                    && c.Type != CardType.HERO);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    var card = c.HandZone.LastOrDefault();
                    if (card != null) card.Cost = Math.Max(0, card.Cost - 3);
                }));
            }, TriggerSource.SELF) }, card => card.Tags[GameTag.CHARGE] = 1);

            // +3/+3, a random bonus, and a Chameleon with that bonus when it dies.
            var bonuses = new (int Dbf, string Id, int EnchantDbf, GameTag Tag)[]
            {
                (100175, "WW_810t1", 100187, GameTag.DIVINE_SHIELD), (100176, "WW_810t2", 100188, GameTag.TAUNT),
                (100177, "WW_810t3", 100189, GameTag.RUSH), (100183, "WW_810t4", 101942, GameTag.WINDFURY),
                (100184, "WW_810t5", 101943, GameTag.CANT_BE_TARGETED_BY_SPELLS),
                (101944, "WW_810t6", 101947, GameTag.POISONOUS), (101945, "WW_810t7", 101948, GameTag.LIFESTEAL),
                (101946, "WW_810t8", 101949, GameTag.REBORN),
            };
            foreach (var bonus in bonuses)
            {
                var (dbf, id, enchantDbf, tag) = bonus;
                R.Card(dbf, id, new Power(), card => card.Tags[tag] = 1);
                R.Token(enchantDbf, id + "e1", new Power
                {
                    Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3), new Effect(tag, EffectOperator.SET, 1)),
                    DeathrattleTask = Do((game, me, source, target) => Summon(game, me, source, Cards.FromId(id)))
                });
            }
            R.Card(100174, "WW_810", Cry((game, me, source, target) =>
            {
                if (target is Minion minion) Enchant(game, source, Pick(game, bonuses).Id + "e1", minion);
            }), AimMinion);

            // Siphon the location.
            R.Card(113667, "SC_020", Cry((game, me, source, target) =>
            {
                var location = me.BoardZone.GetLocations().FirstOrDefault(l => l.Durability > 0 && !l.ToBeDestroyed);
                if (location == null) return;
                location[GameTag.DAMAGE]++;
                if (location.Durability <= 0) location.Destroy();
                me.Hero.TakeHeal((IPlayable)source, Math.Min(8, me.Hero.BaseHealth - me.Hero.Health));
            }));
            R.Card(113177, "SC_758", Cry((game, me, source, target) =>
            {
                int amount = ColossusDamage((IPlayable)source);
                for (int i = 0; i < 2; i++)
                    foreach (var enemy in Enemies(me)) Damage(source, enemy, amount);
            }), Shows(ColossusDamage));

            // For three turns, a minion alone on your side is a 10/10. The marker remembers what it added.
            static void Shed(Minion minion)
            {
                foreach (var old in minion.AppliedEnchantments?.Where(e => e.Card.Id == "GDB_140e").ToArray()
                             ?? Array.Empty<Enchantment>())
                {
                    minion.AttackDamage -= old[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    minion.BaseHealth -= old[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    old.Remove();
                }
            }
            void Aspect(Game game, Controller me)
            {
                // untouchable-ok: alone means nothing else holds a slot
                var alone = me.BoardZone.Count == 1 ? me.BoardZone.First() : null;
                foreach (var minion in me.BoardZone.Where(m => m != alone).ToArray()) // untouchable-ok: taking the aura back
                    Shed(minion);
                if (alone == null || alone.ToBeDestroyed
                    || (alone.AppliedEnchantments?.Any(e => e.Card.Id == "GDB_140e") ?? false)) return;
                int attack = 10 - alone.AttackDamage, health = 10 - alone.Health;
                Enchant(game, alone, "GDB_140e", alone);
                var mark = alone.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "GDB_140e");
                if (mark == null) return;
                mark[GameTag.TAG_SCRIPT_DATA_NUM_1] = attack;
                mark[GameTag.TAG_SCRIPT_DATA_NUM_2] = health;
                alone.AttackDamage += attack;
                alone.BaseHealth += health;
            }
            R.Card(111651, "GDB_140", Cry((game, me, source, target) =>
            {
                var aura = Grant(game, me, source, "GDB_103e2");
                if (aura != null) aura[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;
                Aspect(game, me);
            }));
            R.Token(117898, "GDB_140e", new Power());
            R.Token(117863, "GDB_103e2", new Power { Trigger = new MultiTrigger(
                On(TriggerType.AFTER_SUMMON, (game, me, source, target) => Aspect(game, me)),
                On(TriggerType.AFTER_ATTACK, (game, me, source, target) => Aspect(game, me)),
                On(TriggerType.AFTER_CAST, (game, me, source, target) => Aspect(game, me)),
                AtTurnEnd(Do((game, me, source, target) =>
                {
                    Aspect(game, me);
                    var aura = (Enchantment)source;
                    if (--aura[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
                    foreach (var minion in me.BoardZone.ToArray()) // untouchable-ok: taking the aura back
                        Shed(minion);
                    aura.Remove();
                }))) });

            R.Card(111074, "GDB_846", Cry((game, me, source, target) =>
                new ReplaceHeroPower(Cards.FromId("GDB_846hp")).Process(game, me, (IPlayable)source, null)));
            R.Token(114016, "GDB_846hp", new Power { PowerTask = Do((game, me, source, target) =>
                DiscoverFromDeck(game, me, source, c => true)) });

            R.Card(110789, "WORK_025", Cry((game, me, source, target) =>
            {
                if (source is Minion) Crunch(game, me, source, 3);
            }), card => { card.Tags[GameTag.RUSH] = 1; card.Tags[GameTag.TAUNT] = 1; });

            R.Card(105260, "MIS_914", Cry((game, me, source, target) =>
            {
                var waiting = me.SecretZone.Select(s => s.Card.Id).ToArray();
                foreach (var card in RevealedSecrets(me).Select(s => s.Card)
                             .Where(c => !waiting.Contains(c.Id)).Distinct(CardIdentity.Comparer).ToArray())
                    CastCopy(game, me, source, card);
            }));

            R.Card(106542, "VAC_406", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m != source)) minion.IsFrozen = true;
            }) }, card => card.Tags[GameTag.TAUNT] = 1);

            R.Card(106385, "VAC_529", Cry((game, me, source, target) =>
            {
                var location = me.BoardZone.GetLocations().FirstOrDefault(l => !l.ToBeDestroyed);
                if (location == null || me.BoardZone.IsFull) return;
                Generic.PlayLocation(me, game, (BoardObject)Entity.FromCard(me, location.Card, creator: source), -1, true);
            }));

            R.Card(101055, "WW_824", Cry((game, me, source, target) =>
            {
                if (RemixKit.StartedUnique(me))
                    Summon(game, me, source, Cards.FromId("WW_824t"));
            }), RemixKit.GlowsWhenStartedUnique);
            R.Card(101056, "WW_824t", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON));
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, t) =>
                {
                    var card = c.HandZone.LastOrDefault();
                    if (card != null) card.Cost = Math.Max(0, card.Cost - 4);
                }));
            }) });

            // Sphere of Sapience: a card too dear for the turn goes to the bottom.
            R.Card(59151, "SCH_259", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                if (me.DeckZone.Count < 2 || !(source is Weapon sphere)) return;
                var top = me.DeckZone.TopCard;
                if (top.Cost <= me.BaseMana) return;
                me.DeckZone.Remove(top);
                me.DeckZone.Add(top, 0);
                sphere.Damage += 1;
                if (sphere.Durability <= 0) sphere.ToBeDestroyed = true;
            }) });
        }
    }
}
