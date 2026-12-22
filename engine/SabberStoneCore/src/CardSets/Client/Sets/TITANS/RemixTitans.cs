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
    // Remix: TITANS without Demon Hunter and Death Knight cards, Titans and Forge cards.
    internal static partial class RemixTitans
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
        private static Action<Card> Enemy => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);
        private static Action<Card> FriendIfAny => Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET,
            PlayReq.REQ_FRIENDLY_TARGET, PlayReq.REQ_NONSELF_TARGET);
        private static Action<Card> Choose => card => card.Tags[GameTag.CHOOSE_ONE] = 1;

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static void Hit(IEntity source, IPlayable target, int amount, bool spell = false)
        {
            if (target is ICharacter victim) Damage(source, victim, amount, spell);
        }

        private static Minion Token(Game game, Controller me, IEntity source, string id) =>
            Summon(game, me, source, Cards.FromId(id));

        private static void Missiles(Game game, IEntity source, Func<ICharacter[]> pool, int amount, bool spell = false) =>
            RemixKit.Missiles(game, source, pool, spell && source is Spell cast ? amount + cast.Controller.CurrentSpellPower : amount);

        private static IPlayable Get(Game game, Controller me, IEntity source, Card card, string mark = null, int times = 1)
        {
            if (me.HandZone.IsFull) return null;
            var made = Entity.FromCard(me, card, creator: source);
            Generic.AddHandPhase.Invoke(me, made);
            if (mark != null)
                for (int i = 0; i < times; i++) Enchant(game, source, mark, made);
            return made;
        }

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

        private static readonly GameTag[] Keywords =
        {
            GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.WINDFURY, GameTag.POISONOUS, BonusEffects.Elusive,
            GameTag.REBORN, GameTag.LIFESTEAL, GameTag.STEALTH
        };

        // Magnetic: played to the left of a Mech, it merges into it.
        internal static void Magnetize(Game game, IEntity source)
        {
            if (!(source is Minion part) || part.Zone?.Type != Zone.PLAY) return;
            var me = part.Controller;
            var host = me.BoardZone.Interactable.FirstOrDefault(m => m.ZonePosition == part.ZonePosition + 1);
            if (host == null || !host.IsRace(Race.MECHANICAL)
                && !(RemixCardRules.MagnetizesBeasts(part.Card) && host.IsRace(Race.BEAST))) return;
            Buff(game, source, host, part.AttackDamage, part.BaseHealth);
            foreach (var keyword in Keywords)
                if (part[keyword] > 0) RemixKit.GainKeyword(host, keyword);
            if (part.Card.Id == "TTN_700") Enchant(game, source, "TTN_700e1", host);
            if (part.Card.Id == "TTN_734") Enchant(game, source, "TTN_734e", host);
            if (part.Power?.Trigger != null)
            {
                if (host.ActivatedTrigger != null)
                {
                    var both = new MultiTrigger(host.ActivatedTrigger, part.Power.Trigger);
                    host.ActivatedTrigger.Remove();
                    host.ActivatedTrigger = null;
                    both.Activate(host);
                }
                else part.Power.Trigger.Activate(host);
            }
            if (RemixCardRules.KeepsParts(host))
            {
                Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_330e"), (IPlayable)source, host);
                var kept = host.AppliedEnchantments?.LastOrDefault();
                if (kept != null) kept[GameTag.TAG_SCRIPT_DATA_NUM_1] = part.Card.AssetId;
            }
            RemixCardRules.CheerMagnetized(host, part);
            me.SetasideZone.Add(part.Zone.Remove(part));
        }

        // A Magnetic minion played on its own keeps its Deathrattle; merged, the host gets it as an enchantment.
        private static Power Magnetic(Trigger trigger = null, Act rattle = null) => new Power
        {
            PowerTask = Do((game, me, source, target) => Magnetize(game, source)),
            DeathrattleTask = rattle == null ? null : Do(rattle),
            Trigger = trigger
        };

        private static void Unpack(Game game, Controller me, IEntity source, IPlayable target)
        {
            var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 8);
            if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
        }

        private static void Leap(Game game, Controller me, IEntity source, IPlayable target)
        {
            var mechs = Mine(me).Where(m => m != source && m.IsRace(Race.MECHANICAL) && m.Health > 0).ToArray();
            if (mechs.Length == 0) return;
            var next = Pick(game, mechs);
            Buff(game, source, next, 2, 2);
            Enchant(game, source, "TTN_734e", next);
        }

        private static Card Sparkbot(Game game)
        {
            var bots = new[] { "TTN_719t", "TTN_719t1", "TTN_719t2", "TTN_719t3", "TTN_719t4", "TTN_719t5", "TTN_719t6", "TTN_719t7" };
            return Cards.FromId(Pick(game, bots));
        }

        private static int Summoned(Game game, Controller me, IEntity source, Card card) => game.HistoryFacts.Query.Summons()
            .Select(f => game.HistoryEntity(f.EntityId))
            .Count(m => m != null && m.Id != source.Id && m.Controller == me && m.Card.IsSameCardAs(card));

        private static void Earthen(Game game, Controller me, IEntity source, Minion golem)
        {
            if (golem == null) return;
            for (int i = Summoned(game, me, golem, golem.Card); i > 0; i--) Buff(game, golem, golem, 2, 2);
        }

        // Unchained Gladiator's printed "(@)": the Elementals its owner played last turn.
        private static int ElementalsLastTurn(IPlayable card) => card.Controller.NumElementalsPlayedLastTurn;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Holy(R);
            Fighters(R);
            Neutrals(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(98017, "TTN_926", new Power(), Choose);
            R.Card(98360, "TTN_926a", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Token(game, me, source, "TTN_950t2");
            }));
            R.Card(98362, "TTN_926b", Cry((game, me, source, target) =>
            {
                foreach (var treant in Mine(me).Where(m => m.Card.Name == "Treant"))
                    Generic.TransformBlock.Invoke(me, Cards.FromId("TTN_903t4"), treant);
            }));
            R.Keep(97457, "TTN_903t4");
            R.Keep(99806, "TTN_950t2");
            R.Card(98087, "TTN_927", Cry((game, me, source, target) =>
            {
                if (target is Minion treant && treant.Card.Name == "Treant")
                    Generic.TransformBlock.Invoke(me, Cards.FromId("TTN_903t4"), treant);
            }), FriendIfAny);

            // A seed that blossoms into its stronger self after some of its holder's turns.
            Power Seed(string bloom, int turns, Act act) => new Power
            {
                PowerTask = Do(act),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (!(source is IPlayable held) || held.Zone != me.HandZone) return;
                        if (++held[GameTag.TAG_SCRIPT_DATA_ENT_1] >= turns)
                            Generic.ChangeEntityBlock.Invoke(me, held, Cards.FromId(bloom), false);
                    })
                }
            };
            R.Card(97627, "TTN_930", Seed("TTN_930t", 3, (game, me, source, target) =>
            {
                Generic.Draw(me);
                me.Hero.GainArmor((IPlayable)source, 5);
            }));
            R.Card(97628, "TTN_930t", Cry((game, me, source, target) =>
            {
                Generic.Draw(me);
                Generic.Draw(me);
                me.Hero.GainArmor((IPlayable)source, 10);
            }));
            R.Card(97584, "TTN_950", Seed("TTN_950t3", 2, (game, me, source, target) =>
            {
                Token(game, me, source, "TTN_950t");
                Token(game, me, source, "TTN_950t");
            }));
            R.Keep(97585, "TTN_950t");
            R.Card(100985, "TTN_950t3", Cry((game, me, source, target) =>
            {
                Token(game, me, source, "TTN_950t2");
                Token(game, me, source, "TTN_950t2");
            }));
            R.Card(97629, "TTN_940", new Power(), Choose);
            R.Card(98375, "TTN_940a", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c != source).Select(c => c.Card).ToArray())
                    Get(game, me, source, card);
            }));
            R.Card(98376, "TTN_940b", Cry((game, me, source, target) =>
            {
                var freya = source is Minion self && self.Zone?.Type == Zone.PLAY ? self.Id : -1;
                foreach (var card in Mine(me).Where(m => m.Id != freya && m.Card.Id != "TTN_940").Select(m => m.Card).ToArray())
                    Summon(game, me, source, card);
            }));
            R.Card(98265, "TTN_954", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Summons()
                    .Count(f => p.Game.HistoryEntity(f.EntityId) is Minion m && m.Controller == p.Controller && m.Card.Name == "Treant")),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in Mine(me)) Buff(game, source, minion, 2, 2);
                })
            });
            R.Card(100093, "TTN_955", new Power(), Choose);
            R.Card(100094, "TTN_955A", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && School(c, Nature));
            }));
            R.Card(100095, "TTN_955B", Cry((game, me, source, target) =>
            {
                foreach (var spell in me.HandZone.Where(c => c is Spell).ToArray()) Enchant(game, source, "AV_114e", spell);
            }));

            R.Card(97047, "TTN_078", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (summoned == null || summoned == source || !(source is Minion observer)
                    || summoned.AttackDamage <= observer.AttackDamage) return;
                foreach (var ally in Mine(me)) Buff(game, source, ally, 1, 0);
            }));
            R.Card(97051, "TTN_080", Cry((game, me, source, target) =>
            {
                if (RemixIf.ControlFourAttack(source)) Buff(game, source, (IPlayable)source, 2, 2);
            }), RemixKit.GlowsWhen(RemixIf.ControlFourAttack));
            R.Card(97096, "TTN_081", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Get(game, me, source, Cards.FromId("TTN_081t"));
            }));
            R.Keep(97097, "TTN_081t");
            R.Card(101869, "TTN_504", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion m && m.Controller == p.Controller),
                SingleTask = ComplexTask.Secret(Do((game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion attacked) Buff(game, source, attacked, 3, 3);
                }))
            } });
            R.Card(98560, "TTN_752", Cry((game, me, source, target) => Mark(game, me, source, "TTN_752e")));
            R.Token(98561, "TTN_752e", When(TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var mark = (Enchantment)source;
                if (!(game.CurrentEventData?.EventSource is Minion played) || played.Card.Id == "TTN_752") return;
                Enchant(game, source, "TTN_752e1", played);
                if (++mark[GameTag.TAG_SCRIPT_DATA_ENT_1] >= 3) mark.Remove();
            }));
            R.Token(98562, "TTN_752e1", new Power { Enchant = new Enchant(Effects.SetAttack(8), Effects.SetMaxHealth(8)) });

            int Schools(Game game, Controller me) => SchoolsCast(me);
            R.Card(96875, "TTN_071", new Power
            {
                PowerTask = Do((game, me, source, target) => ((IPlayable)source)[GameTag.SPELLPOWER] = Schools(game, me)),
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => ((IPlayable)source)[GameTag.SPELLPOWER] = Schools(game, me))
                }
            }, ShowsInPlay(SchoolsCast));
            R.Card(97005, "TTN_077", Magnetic(new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventTarget is ICharacter chilled) chilled.IsFrozen = true;
                })
            }));
            R.Card(97132, "TTN_085", new Power
            {
                Aura = new AdaptiveCostEffect(p => Schools(p.Game, p.Controller)),
                PowerTask = Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                })
            });
            R.Card(102040, "TTN_095", Cry((game, me, source, target) => Mark(game, me, source, "TTN_095e")));
            R.Token(102041, "TTN_095e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.ELEMENTAL)),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p is Minion && p.Card.IsRace(Race.ELEMENTAL)))
            } });
            R.Card(98097, "TTN_475", Cry((game, me, source, target) =>
            {
                for (int i = me.NumElementalsPlayedLastTurn; i >= 0; i--) Generic.Draw(me);
            }), Shows(ElementalsLastTurn));
            R.Card(98111, "TTN_476", Cry((game, me, source, target) =>
            {
                var cast = game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Id)
                    .Select(p => game.HistoryEntity(p.EntityId)?.Card).Where(c => c != null && IsSpell(c))
                    .Select(c => c[GameTag.SPELL_SCHOOL]).ToArray();
                Discover(game, me, source, Remix2019.Pool(game, source, c => IsSpell(c) && c[GameTag.SPELL_SCHOOL] != 0
                    && !cast.Contains(c[GameTag.SPELL_SCHOOL])));
            }));
            R.Card(98136, "TTN_478", Cry((game, me, source, target) =>
            {
                int amount = Schools(game, me);
                if (amount == 0) return;
                foreach (var foe in Foes(me)) Damage(source, foe, amount);
            }), Shows(SchoolsCast));
            R.Card(98212, "TTN_480", Cry((game, me, source, target) =>
            {
                for (int i = Schools(game, me); i > 0 && !me.BoardZone.IsFull; i--)
                    Token(game, me, source, Pick(game, new[]
                    {
                        "TTN_480t", "TTN_480t1", "TTN_480t2", "TTN_480t3", "TTN_480t4", "TTN_480t5", "TTN_480t6", "TTN_480t7"
                    }));
            }), Shows(SchoolsCast));
            R.Keep(98357, "TTN_480t"); R.Keep(102137, "TTN_480t1"); R.Keep(102138, "TTN_480t2"); R.Keep(102139, "TTN_480t3");
            R.Keep(102140, "TTN_480t4"); R.Keep(102141, "TTN_480t5"); R.Keep(102142, "TTN_480t6"); R.Keep(102143, "TTN_480t7");
        }

        private static void Holy(Remix2019Registrar R)
        {
            R.Card(98054, "TTN_852", Magnetic(new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    var held = me.HandZone.Where(c => c is Minion).ToArray();
                    if (held.Length > 0) Buff(game, source, Pick(game, held), 1, 1);
                })
            }));
            R.Card(98055, "TTN_853", Cry((game, me, source, target) =>
            {
                if (target is Minion judged) Enchant(game, source, "TTN_853e", judged);
                game.DeathProcessingAndAuraUpdate();
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 1, true);
            }), Enemy);
            R.Token(98068, "TTN_853e", new Power { Enchant = new Enchant(Effects.SetMaxHealth(1)) });

            // Auras that last three of their owner's turns.
            void Lasting(Game game, IEntity source)
            {
                var aura = (Enchantment)source;
                if (++aura[GameTag.TAG_SCRIPT_DATA_ENT_1] >= 3) aura.Remove();
            }
            R.Card(98056, "TTN_854", Cry((game, me, source, target) => Mark(game, me, source, "TTN_854e")));
            R.Token(100983, "TTN_854e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MECHANICAL))
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => Lasting(game, source))
                }
            });
            R.Card(96917, "TTN_908", Cry((game, me, source, target) => Mark(game, me, source, "TTN_908e")));
            R.Token(96918, "TTN_908e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.ATTACK)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion attacker) Buff(game, source, attacker, 2, 1);
                    })
                },
                new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => Lasting(game, source))
                }) });
            R.Card(98058, "TTN_856", EndOfTurn((game, me, source, target) =>
                Earthen(game, me, source, Token(game, me, source, "TTN_900t"))));
            R.Card(95470, "TTN_900", Rattle((game, me, source, target) =>
                Earthen(game, me, source, Token(game, me, source, "TTN_900t"))));
            R.Keep(101547, "TTN_900t");
            R.Card(98059, "TTN_857", Cry((game, me, source, target) =>
            {
                for (int attack = 2; attack <= 4; attack++)
                {
                    int want = attack;
                    var fallen = Remix2019.FriendlyDead(game, me).Where(c => c.ATK == want && c.Class == me.HeroClass).ToArray();
                    if (fallen.Length > 0) RemixKit.Revive(game, me, source, Pick(game, fallen));
                }
            }));

            R.Card(96422, "TTN_401", Cry((game, me, source, target) =>
            {
                for (int i = Summoned(game, me, source, ((IPlayable)source).Card); i > 0; i--)
                    Buff(game, source, (IPlayable)source, 1, 1);
            }));
            R.Card(97207, "TTN_441", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion && c != source).ToArray();
                if (held.Length == 0 || !(source is Minion shapeless)) return;
                int position = shapeless.ZonePosition;
                if (Generic.TransformBlock.Invoke(me, Pick(game, held).Card, shapeless))
                    Enchant(game, source, "TTN_752e1", me.BoardZone[position]); // untouchable-ok: the copy this card just became
            }));
            R.Card(98223, "TTN_481", Rattle((game, me, source, target) =>
            {
                var strangers = game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == me.Id && p.EntityId != source.Id)
                    .Select(p => game.HistoryEntity(p.EntityId))
                    .Where(p => p != null && IsMinion(p.Card) && !game.HistoryFacts.Query.StartedInDeck(p.Id, me.Id) && !p.Card.IsSameCardAs(((IPlayable)source).Card))
                    .Select(p => p.Card).ToArray();
                foreach (var card in strangers) Summon(game, me, source, card);
            }));
            R.Card(98224, "TTN_482", Rattle((game, me, source, target) =>
            {
                if (me.DeckZone.IsFull) return;
                var self = (IPlayable)source;
                var copy = Entity.FromCard(me, self.Card, creator: source);
                copy[GameTag.TAG_SCRIPT_DATA_ENT_1] = self[GameTag.TAG_SCRIPT_DATA_ENT_1] + 3;
                Buff(game, source, copy, copy[GameTag.TAG_SCRIPT_DATA_ENT_1], copy[GameTag.TAG_SCRIPT_DATA_ENT_1]);
                Generic.ShuffleIntoDeck(me, source, copy);
            }));
            R.Card(98248, "TTN_483", Cry((game, me, source, target) =>
            {
                foreach (var foe in Foes(me))
                {
                    Enchant(game, source, "BAR_315e1", foe);
                    Enchant(game, source, "BAR_315e1", foe);
                }
                game.DeathProcessingAndAuraUpdate();
                foreach (var foe in Foes(me).Where(m => m.AttackDamage <= 0).ToArray()) foe.Destroy();
            }));
            R.Card(98252, "TTN_484", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY && c.Class == CardClass.PRIEST))));
            R.Card(98253, "TTN_485", Cry((game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Where(c => c is Minion).ToArray())
                {
                    int bigger = KeptCostTransform.PickCost(held, 3);
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == bigger);
                    if (pool.Length == 0) continue;
                    KeptCostTransform.Transform(game, source, held, Pick(game, pool), "TTN_485e1");
                }
            }));
            R.Token(100166, "TTN_485e1", KeptCostTransform.Mark());
            R.Card(98434, "TTN_745", Cry((game, me, source, target) =>
            {
                int over = Math.Max(0, 8 - me.Hero.Damage);
                me.Hero.TakeHeal((IPlayable)source, 8);
                if (over > 0)
                    Discover(game, me, source, DiscoverPool(game, source, me.HeroClass, c => c.Cost == over));
            }));
        }

        private static void Fighters(Remix2019Registrar R)
        {
            R.Card(97638, "TTN_719", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Get(game, me, source, Sparkbot(game));
            }));
            foreach (var (dbf, id) in new[] { (97630, "TTN_719t"), (97631, "TTN_719t1"), (97632, "TTN_719t2"), (97633, "TTN_719t3"),
                         (97634, "TTN_719t4"), (97635, "TTN_719t5"), (97636, "TTN_719t6"), (97637, "TTN_719t7") })
                R.Token(dbf, id, Magnetic());
            R.Card(97736, "TTN_726", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game)) Enchant(game, source, "TTN_726e", minion);
                foreach (var minion in AllMinions(game)) Damage(source, minion, 1, true);
            }));
            R.Token(97734, "TTN_726e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.ENCHANTMENT_TARGET,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (game.CurrentEventData != null && game.CurrentEventData.EventNumber > 0)
                            game.CurrentEventData.EventNumber *= 2;
                    })
                },
                new Trigger(TriggerType.TURN_END)
                {
                    SingleTask = Do((game, me, source, target) => ((Enchantment)source).Remove())
                }) });
            R.Card(97825, "TTN_728", Cry((game, me, source, target) => DiscoverFromDeck(game, me, source,
                c => c is Minion && c.Card.IsRace(Race.MECHANICAL), (g, c, s, mech) =>
                {
                    if (mech.Zone == c.HandZone) Buff(g, s, mech, 2, 1);
                })));
            R.Card(97109, "TTN_921", Magnetic(new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) => Get(game, me, source, Cards.FromId("GAME_005")))
            }));
            R.Card(97215, "TTN_922", Cry((game, me, source, target) =>
            {
                foreach (var card in me.HandZone.Where(c => c != source).Take(2).ToArray())
                {
                    if (me.DeckZone.IsFull) break;
                    me.HandZone.Remove(card);
                    Generic.ShuffleIntoDeck(me, source, card);
                }
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }));
            R.Card(97318, "TTN_923", Magnetic(new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                // Stealth for one turn: it wears off as your next turn begins.
                SingleTask = Do((game, me, source, target) => { if (source is Minion spider) spider.HasStealth = false; })
            }));
            R.Card(97640, "TTN_925", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsSpell(c) && c.Cost <= 3 && c.Class != me.HeroClass
                    && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER && c.Class != CardClass.DEATHKNIGHT))));

            R.Card(97671, "TTN_722", Cry((game, me, source, target) =>
            {
                HeroAttack(game, me, source, 3);
                Token(game, me, source, "TTN_801t2");
            }), card => card.Overload = 1);
            R.Keep(100099, "TTN_801t2");
            R.Card(97729, "TTN_725", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                if (live.Length == 0) return;
                int low = live.Min(c => c.Health);
                Damage(source, Pick(game, live.Where(c => c.Health == low).ToArray()), 3);
            }));
            R.Card(97738, "TTN_727", When(TriggerType.ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                var prey = game.CurrentEventData?.EventTarget as ICharacter;
                for (int i = 0; i < 2; i++)
                {
                    var whelp = Token(game, me, source, "TTN_727t");
                    if (whelp != null && prey != null && prey.Health > 0 && !prey.ToBeDestroyed)
                        Adventures.DungeonRun.BossHelpers.ForcedAttack(whelp, prey);
                }
            }));
            R.Keep(97737, "TTN_727t");
            R.Card(97354, "TTN_830", Cry((game, me, source, target) =>
            {
                Generic.Draw(me);
                Mark(game, me, source, "TTN_830e");
            }));
            R.Token(97356, "TTN_830e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                {
                    Condition = new SelfCondition(p => p is Spell && School(p.Card, Nature)
                        && p.Controller == p.Game.CurrentPlayer),
                    Restless = true
                },
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        var later = (Enchantment)source;
                        if (++later[GameTag.TAG_SCRIPT_DATA_ENT_1] >= 2) later.Remove();
                    })
                }
            });
            R.Card(97355, "TTN_831", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.ThisTurn)
                    .Count(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is IPlayable played && School(played.Card, Nature))),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var enemy in Enemies(me)) Damage(source, enemy, 3, true);
                })
            });
            R.Card(97473, "TTN_833", EndOfTurn((game, me, source, target) =>
            {
                var heavy = me.HandZone.Where(c => c.Card.Overload > 0).ToArray();
                if (heavy.Length > 0) Enchant(game, source, "AV_114e", Pick(game, heavy));
            }));
            R.Card(97474, "TTN_835", Cry((game, me, source, target) =>
            {
                int locked = UnlockOverload(me);
                for (int i = 0; i < locked; i++) Generic.Draw(me);
            }));

            R.Card(97397, "TTN_456", Cry((game, me, source, target) =>
            {
                var foes = Foes(me).Where(m => m.Health > 0).ToArray();
                if (foes.Length > 0) Damage(source, Pick(game, foes), 2);
            }));
            R.Card(97530, "TTN_460", Cry((game, me, source, target) =>
            {
                var before = Foes(me);
                Missiles(game, source, () => Foes(me).Cast<ICharacter>().ToArray(), 5, true);
                int killed = before.Count(m => m.Health <= 0);
                if (killed > 0) me.Hero.TakeHeal((IPlayable)source, 2 * killed);
            }));
            // (1) less per point of damage your hero took on your own turns, Armor included.
            R.Card(97614, "TTN_462", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Damage()
                .Where(f => f.VictimType == CardType.HERO && f.VictimControllerId == p.Controller.Id && f.ActiveControllerId == p.Controller.Id)
                .Sum(f => f.Amount)) });
            R.Card(97619, "TTN_463", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c != source).ToArray();
                if (held.Length == 0) return;
                int top = held.Max(c => c.Cost);
                Generic.DiscardBlock.Invoke(me, Pick(game, held.Where(c => c.Cost == top).ToArray()));
                if (top > 0)
                    foreach (var minion in AllMinions(game)) Damage(source, minion, top, true);
            }));
            R.Card(97623, "TTN_465", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.Minion,
                TargetCondition = (c, t) => t?.Controller == c,
                Task = Do((game, me, source, target) =>
            {
                if (!(target is Minion model)) return;
                var giant = Token(game, me, source, "TTN_465t");
                if (giant == null) return;
                Buff(game, source, giant, Math.Max(0, model.AttackDamage - 1), Math.Max(0, model.Health - 1));
                RemixKit.GainRush(giant);
            })
            } });
            R.Keep(97624, "TTN_465t");
            R.Card(98278, "TTN_486", Cry((game, me, source, target) =>
            {
                if (target is Minion monster) Enchant(game, source, "TTN_486e", monster);
            }), Friend);
            R.Token(98416, "TTN_486e", new Power
            {
                Enchant = new Enchant(Effects.Attack_N(3), Effects.Health_N(3)),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) => ((Enchantment)source).Remove())
                }
            });
            R.Card(98280, "TTN_487", Cry((game, me, source, target) => DiscoverFromDeck(game, me, source, c => c is Minion,
                (g, c, s, held) =>
                {
                    var tentacle = Token(g, c, s, "TTN_487t");
                    if (tentacle == null) return;
                    Buff(g, s, tentacle, Math.Max(0, held.Card.ATK - 1), Math.Max(0, held.Card.Health - 1));
                    tentacle.HasTaunt = true;
                })));
            R.Keep(100853, "TTN_487t");
            R.Card(98030, "TTN_932", Cry((game, me, source, target) =>
            {
                if (!(target is Minion offered)) return;
                var foes = Foes(me);
                offered.Destroy();
                if (foes.Length > 0) Pick(game, foes).Destroy();
            }), Friend);

            R.Card(97678, "TTN_466", When(TriggerType.DEAL_DAMAGE, TriggerSource.SELF, (game, me, source, target) =>
                me.Hero.GainArmor((IPlayable)source, game.CurrentEventData?.EventNumber ?? 0)));
            R.Card(97680, "TTN_467", When(TriggerType.ATTACK, TriggerSource.HERO, (game, me, source, target) =>
                me.Hero.GainArmor((IPlayable)source, 4)));
            R.Card(97687, "TTN_468", Cry((game, me, source, target) =>
            {
                Draw(game, me, c => c is Spell);
                var fire = me.HandZone.Where(c => c is Spell && School(c.Card, Fire)).ToArray();
                if (fire.Length > 0) Enchant(game, source, "AV_114e", Pick(game, fire));
            }));
            R.Card(97697, "TTN_469", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ArmorChangedThisTurn(source)) return;
                Generic.Draw(me);
                Generic.Draw(me);
            }), RemixKit.GlowsWhen(RemixIf.ArmorChangedThisTurn));
            R.Card(97700, "TTN_470", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 5; i++) Token(game, me, source, "TTN_470t");
            }));
            R.Card(97069, "TTN_470t", Rattle((game, me, source, target) =>
            {
                foreach (var sister in Mine(me).Where(m => m.Card.IsSameCardAs(((IPlayable)source).Card)))
                    Buff(game, source, sister, 1, 1);
            }));
            R.Card(97052, "TTN_803", Cry((game, me, source, target) =>
            {
                void Forge()
                {
                    var held = me.HandZone.Where(c => c is Minion).ToArray();
                    if (held.Length > 0) Buff(game, source, Pick(game, held), 3, 3);
                }
                Forge();
                if (me.Hero.Armor < 3) return;
                me.Hero.Armor -= 3;
                Forge();
            }));
            R.Card(97061, "TTN_811", Cry((game, me, source, target) => Mark(game, me, source, "TTN_811e")));
            R.Token(100872, "TTN_811e", When(TriggerType.ARMOR, TriggerSource.HERO, (game, me, source, target) =>
            {
                var owner = ((Enchantment)source).Target.Controller;
                var last = game.HistoryFacts.Query.ArmorGains().LastOrDefault(f => f.EntityId == owner.Hero.Id);
                if (owner == game.CurrentPlayer && last != null) HeroAttack(game, owner, source, last.Amount);
            }));
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(97099, "TTN_083", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 4 && !me.DeckZone.IsFull; i++)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, Cards.FromId("TTN_083t"), creator: source));
            }));
            R.Token(97529, "TTN_083t", new Power { TopdeckTask = Do((game, me, source, target) =>
            {
                if (source is Minion giant && giant.Zone == me.HandZone && !me.BoardZone.IsFull)
                {
                    me.HandZone.Remove(giant);
                    Generic.SummonBlock.Invoke(game, giant, -1, source);
                }
            }) });
            R.Card(98143, "TTN_479", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var summoned = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (summoned != null && summoned != source && summoned.Card.IsRace(Race.ELEMENTAL))
                    Buff(game, source, summoned, 1, 1);
            }));
            R.Card(97569, "TTN_700", Magnetic(rattle: Unpack));
            Gift(R, 98178, "TTN_700e1", Unpack);
            R.Keep(97570, "TTN_710");
            R.Card(97571, "TTN_711", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                OwnerCondition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget == p),
                SingleTask = Do((game, me, source, target) => Generic.Draw(me))
            } });
            R.Card(97572, "TTN_712", Cry((game, me, source, target) =>
            {
                if (!RemixIf.DeckHasAddedCards(source)) return;
                var made = me.DeckZone.Where(c => !game.HistoryFacts.Query.StartedInDeck(c.Id, me.Id)).ToArray();
                if (made.Length > 0) Generic.Draw(me, Pick(game, made));
            }), RemixKit.GlowsWhen(RemixIf.DeckHasAddedCards));
            R.Card(97573, "TTN_713", new Power { Aura = new Aura(AuraType.SELF, Effects.Attack_N(4))
            {
                Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller),
                Restless = true
            } });
            R.Card(97574, "TTN_714", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON && c.Class != CardClass.DEMONHUNTER
                    && c.Class != CardClass.DEATHKNIGHT))));
            R.Card(97575, "TTN_715", new Power { TopdeckTask = Do((game, me, source, target) =>
                Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.DRAGON))) });
            R.Card(97593, "TTN_716", Cry((game, me, source, target) =>
            {
                var mechs = Remix2019.Pool(game, source, c => IsMinion(c) && c.Modular
                    && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL));
                for (int i = 0; i < 2 && mechs.Length > 0; i++) Get(game, me, source, Pick(game, mechs), "AV_114e", 2);
            }));
            R.Card(97682, "TTN_723", Cry((game, me, source, target) =>
            {
                Draw(game, me, c => c is Minion && c.Card.IsRace(Race.MECHANICAL));
                Mark(game, me, source, "TTN_723e");
            }));
            R.Token(97685, "TTN_723e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MECHANICAL)),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p is Minion && p.Card.IsRace(Race.MECHANICAL)))
            } });
            R.Card(98051, "TTN_733", When(TriggerType.AFTER_ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                if (source is Minion worg && worg.Health > 0 && game.CurrentEventData?.EventTarget is Minion slain
                    && (slain.Health <= 0 || slain.ToBeDestroyed)) worg.Damage = 0;
            }));
            R.Card(98182, "TTN_734", Magnetic(rattle: Leap));
            Gift(R, 105049, "TTN_734e", Leap);
            R.Card(98403, "TTN_742", Cry((game, me, source, target) =>
            {
                if (!(target is Minion projected) || me.HandZone.IsFull) return;
                var copy = Entity.FromCard(me, projected.Card, creator: source);
                TemporaryRules.Make(copy);
                Generic.AddHandPhase.Invoke(me, copy);
            }), FriendIfAny);
            R.Card(98680, "TTN_754", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion meal)) return;
                    ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1] = meal.Id;
                    meal.Destroy();
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    int id = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_ENT_1];
                    if (id > 0) Summon(game, me, source, game.IdEntityDic[id].Card);
                })
            }, FriendIfAny);
            R.Card(97053, "TTN_812", When(TriggerType.AFTER_ATTACK, TriggerSource.SELF, (game, me, source, target) =>
                Get(game, me, source, Cards.FromId("TTN_812t"), RemixKit.CostsOne)));
            R.Keep(97054, "TTN_812t");
            R.Card(97358, "TTN_832", Cry((game, me, source, target) => Damage(source, me.Hero, 4)));
            R.Card(98104, "TTN_859", Rattle((game, me, source, target) =>
            {
                var last = game.HistoryFacts.Query.Plays().LastOrDefault(p => p.ControllerId == me.Opponent.Id);
                if (game.HistoryEntity(last?.EntityId ?? 0) is IPlayable played) Get(game, me, source, played.Card);
            }));
            R.Card(98105, "TTN_860", Cry((game, me, source, target) => Get(game, me, source, Sparkbot(game))));
            R.Card(98029, "TTN_931", new Power(), card => card.SetPrintedCantAttack());

            Yogg(R);
        }

        private static void Yogg(Remix2019Registrar R)
        {
            void Tendril(Game game, Controller me, IEntity source) => Get(game, me, source, Cards.FromId("YOG_514"));

            R.Card(101685, "YOG_403", new Power
            {
                PowerTask = Do((game, me, source, target) => Token(game, me, source, "TTN_950t2")),
                DeathrattleTask = Do((game, me, source, target) => Token(game, me, source, "TTN_950t2"))
            });
            R.Card(101563, "YOG_528", Cry((game, me, source, target) =>
            {
                if (RemixIf.CastFiveSpells(source)) me.UsedMana = Math.Max(0, me.UsedMana - 4);
            }), RemixKit.GlowsWhen(RemixIf.CastFiveSpells, Shows(SpellsCast)));
            R.Card(101566, "YOG_529", new Power(), Choose);
            // remix 8.91: with both effects (Fandral Staghelm, Twin Paths) the Mana is spent once and both count it: the first half
            // leaves the spending to the second, which comes right after it.
            R.Card(101569, "YOG_529a", Cry((game, me, source, target) =>
            {
                int mana = me.RemainingMana;
                if (!(source is IPlayable fruit && fruit.ChooseOne && Generic.UsesChooseBoth(fruit, me))) me.UsedMana += mana;
                HeroAttack(game, me, source, mana);
            }));
            R.Card(101578, "YOG_529b", Cry((game, me, source, target) =>
            {
                int mana = me.RemainingMana;
                me.UsedMana += mana;
                if (mana > 0) me.Hero.GainArmor((IPlayable)source, 2 * mana);
            }));
            R.Card(100989, "YOG_505", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Cast<IPlayable>().Concat(me.HandZone.Where(c => c is Minion))
                    .Concat(me.DeckZone.Where(c => c is Minion)).ToArray()) Buff(game, source, minion, 1, 0);
            }));
            R.Card(100992, "YOG_506", Rattle((game, me, source, target) =>
            {
                int size = Math.Max(1, ((Minion)source).AttackDamage);
                var chimera = Token(game, me, source, "YOG_506t");
                if (chimera != null) Buff(game, source, chimera, size - 1, size - 1);
            }));
            R.Keep(100994, "YOG_506t");
            R.Card(100995, "YOG_507", Cry((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, me.HeroClass, IsSpell), ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    if (found != null && c.RemainingMana >= found.Cost && !found.Card.ChooseOne && !found.Card.IsSecret
                        && !found.Card.IsQuest) CastCopy(g, c, s, found.Card);
                }))));
            R.Card(101075, "YOG_518", Cry((game, me, source, target) =>
            {
                if (!RemixIf.CastFiveSpells(source)) return;
                Generic.Draw(me);
                Generic.Draw(me);
            }), RemixKit.GlowsWhen(RemixIf.CastFiveSpells, Shows(SpellsCast)));
            R.Card(101076, "YOG_519", Cry((game, me, source, target) =>
            {
                if (RemixIf.ElementalLastTurn(source)) Missiles(game, source, () => Enemies(me), 7);
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Card(101698, "YOG_411", Cry((game, me, source, target) =>
            {
                if (!RemixIf.CastFiveSpells(source)) return;
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 2);
            }), RemixKit.GlowsWhen(RemixIf.CastFiveSpells, Shows(SpellsCast)));
            R.Card(101029, "YOG_515", Cry((game, me, source, target) =>
            {
                Tendril(game, me, source);
                Tendril(game, me, source);
            }));
            
            R.Card(101006, "YOG_509", Cry((game, me, source, target) =>
            {
                if (!(target is Minion kept)) return;
                Buff(game, source, kept, 2, 2);
                int amount = kept.AttackDamage;
                foreach (var other in AllMinions(game).Where(m => m != kept)) Damage(source, other, amount, true);
            }), Friend);
            R.Card(101009, "YOG_510", Rattle((game, me, source, target) =>
                Draw(game, me, c => c is Minion && !c.Card.IsSameCardAs(((IPlayable)source).Card),
                    card => Enchant(game, source, "YOG_510e", card))));
            R.Token(101010, "YOG_510e", new Power
            {
                Enchant = new Enchant(Effects.SetAttack(5), Effects.SetMaxHealth(5), Effects.SetCost(5))
            });
            R.Card(101003, "YOG_508", Cry((game, me, source, target) =>
            {
                if (!(target is ICharacter touched)) return;
                if (touched.Controller == me) touched.TakeHeal((IPlayable)source, 6);
                else Damage(source, touched, 3, true);
            }), Anything);
            R.Card(101077, "YOG_520", When(TriggerType.DEATH, TriggerSource.MINIONS_EXCEPT_SELF, (game, me, source, target) =>
            {
                var dead = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (dead == null || !dead.Card.IsRace(Race.UNDEAD)) return;
                Damage(source, me.Opponent.Hero, 2);
                Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && c.Class == CardClass.PRIEST && School(c, Shadow));
            }));
            R.Card(101696, "YOG_410", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.MECHANICAL) && c.Class != me.HeroClass
                    && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER && c.Class != CardClass.DEATHKNIGHT))));
            R.Card(101557, "YOG_526", new Power
            {
                PowerTask = Do((game, me, source, target) => Hit(source, target, 3, true)),
                ComboTask = Do((game, me, source, target) =>
                {
                    Hit(source, target, 3, true);
                    Tendril(game, me, source);
                })
            }, Anything);
            R.Card(101559, "YOG_527", Cry((game, me, source, target) =>
            {
                if (RemixIf.ControlMech(source)) Hit(source, target, 4);
            }), RemixKit.GlowsWhen(RemixIf.ControlMech, Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_NONSELF_TARGET)));
            R.Card(101099, "YOG_523", Rattle((game, me, source, target) =>
            {
                Tendril(game, me, source);
                Tendril(game, me, source);
            }));
            R.Card(101100, "YOG_524", Cry((game, me, source, target) =>
                Remix2019.AddRandomToHand(game, me, source, c => c.Overload > 0)));
            R.Card(101513, "YOG_301", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    foreach (var side in new[] { me, me.Opponent })
                    {
                        side.Hero.Fatigue += 1;
                        Damage(side.Hero, side.Hero, side.Hero.Fatigue);
                    }
            }));
            R.Card(101045, "YOG_517", EndOfTurn((game, me, source, target) => Tendril(game, me, source)));
            R.Card(100870, "YOG_500", new Power
            {
                PowerTask = Do((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 4)),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    if (me.Hero.Armor < 4) return;
                    me.Hero.Armor -= 4;
                    Summon(game, me, source, ((IPlayable)source).Card);
                })
            });
            R.Card(100874, "YOG_501", Cry((game, me, source, target) =>
            {
                if (target is Minion hurt && source is Minion faceless)
                    Generic.TransformBlock.Invoke(me, hurt.Card, faceless);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET,
                PlayReq.REQ_DAMAGED_TARGET));
        }
    }
}
