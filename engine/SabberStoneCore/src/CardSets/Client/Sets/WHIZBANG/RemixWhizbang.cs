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
    // Remix: the simpler cards of Whizbang's Workshop, without Death Knight and Demon Hunter cards.
    internal static partial class RemixWhizbang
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

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static Minion Token(Game game, Controller me, IEntity source, string id) =>
            Summon(game, me, source, Cards.FromId(id));

        private static Minion Random(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var pool = Remix2019.Pool(game, source, match);
            return pool.Length > 0 ? Summon(game, me, source, Pick(game, pool)) : null;
        }

        private static void Cheaper(Game game, IEntity source, IPlayable card, int by)
        {
            for (int i = 0; i < by; i++) Enchant(game, source, "AV_114e", card);
        }

        private static void Mark(Game game, Controller me, IEntity source, string id) =>
            new AddEnchantmentTask(id, EntityType.CONTROLLER).Process(game, me, source, null);

        private static void Growth(Game game, Controller me, IEntity source, int attack, int health)
        {
            foreach (var minion in Mine(me).Cast<IPlayable>().Concat(me.HandZone.Where(c => c is Minion))
                .Concat(me.DeckZone.Where(c => c is Minion)).ToArray()) Buff(game, source, minion, attack, health);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Neutrals(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(104617, "TOY_805", Cry((game, me, source, target) =>
            {
                foreach (var minion in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    Cheaper(game, source, minion, 1);
                    Enchant(game, source, "BAR_315e1", minion);
                }
            }));
            R.Card(103143, "TOY_350", Cry((game, me, source, target) =>
            {
                foreach (var beast in Mine(me).Where(m => m != source && m.IsRace(Race.BEAST)))
                    BonusEffects.GiveRandom(beast, (IPlayable)source, 1);
            }));
            R.Card(103146, "TOY_352", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion, card =>
                {
                    if (card.Card.IsRace(Race.BEAST)) Draw(game, me, c => c is Spell);
                })));
            R.Card(103162, "TOY_356", Rattle((game, me, source, target) =>
            {
                var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                if (live.Length > 0) Damage(source, Pick(game, live), 7);
            }));
            R.Card(103166, "TOY_357", Cry((game, me, source, target) =>
            {
                if (!(source is Minion plush)) return;
                foreach (var minion in AllMinions(game).Where(m => m != plush && m.AttackDamage < plush.AttackDamage))
                {
                    if (!minion.Controller.DeckZone.IsFull) Generic.ReturnToDeckFromBoard(source, minion);
                }
            }));
            R.Card(103186, "TOY_359", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.None,
                Task = Do((game, me, source, target) =>
            {
                for (int i = 1 + Mine(me).Count(m => m.IsRace(Race.BEAST)); i > 0; i--)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 1);
                }
            })
            } });

            R.Card(103266, "TOY_370", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var live = Enemies(me).Where(c => c.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 2);
                }
            }));
            R.Card(103269, "TOY_371", Cry((game, me, source, target) =>
            {
                var drawn = new System.Collections.Generic.List<IPlayable>();
                for (int i = 0; i < 3; i++) Draw(game, me, c => c == me.DeckZone.TopCard, drawn.Add);
                if (!RemixIf.NoMinionsInDeck(source)) return;
                foreach (var card in drawn.Where(c => c.Zone == me.HandZone)) Cheaper(game, source, card, 3);
            }), RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck));

            R.Card(105822, "TOY_716", Cry((game, me, source, target) =>
            {
                Token(game, me, source, "GVG_085");
                foreach (var minion in Mine(me)) Buff(game, source, minion, 1, 2);
            }));
            R.Card(103632, "TOY_810", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Where(c => c is Minion).ToArray()) Buff(game, source, held, 1, 1);
            }), card => card.Tags[GameTag.LIFESTEAL] = 1);
            R.Card(103634, "TOY_812", Rattle((game, me, source, target) =>
            {
                foreach (var keyword in new[] { GameTag.DIVINE_SHIELD, GameTag.RUSH, GameTag.TAUNT })
                {
                    var found = me.DeckZone.Where(c => c is Minion && c.Card[keyword] == 1).ToArray();
                    if (found.Length == 0 || me.BoardZone.IsFull) continue;
                    var one = (Minion)me.DeckZone.Remove(Pick(game, found));
                    Generic.SummonBlock.Invoke(game, one, -1, source);
                }
            }));
            R.Card(104869, "TOY_881", Cry((game, me, source, target) =>
            {
                if (target is Minion wrapped) Buff(game, source, wrapped, 2, 3);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            R.Card(103492, "TOY_381", new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.SetCost(0)) });
            R.Card(108518, "TOY_384", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me))
                {
                    minion.Silence();
                    Buff(game, source, minion, 1, 2);
                }
            }));
            R.Card(103531, "TOY_387", Cry((game, me, source, target) =>
            {
                var dragons = me.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.DRAGON)).ToArray();
                if (dragons.Length == 0) return;
                var low = dragons.OrderBy(c => c.Cost).First();
                var high = dragons.OrderByDescending(c => c.Cost).First(c => c != low || dragons.Length == 1);
                Generic.Draw(me, low);
                if (high != low) Generic.Draw(me, high);
            }));
            R.Card(109662, "TOY_714", Cry((game, me, source, target) =>
            {
                int times = 1 + me.HandZone.Count(c => c is Minion && c.Card.IsRace(Race.DRAGON));
                for (int i = 0; i < times; i++)
                {
                    foreach (var foe in Foes(me)) Damage(source, foe, 1, true);
                    game.DeathProcessingAndAuraUpdate();
                }
            }));

            R.Card(103164, "TOY_505", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var crew = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (crew != null && crew != source && crew.Card.IsRace(Race.PIRATE)) Generic.Draw(me);
            }));
            R.Card(103341, "TOY_510", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion, card =>
                {
                    if (card.Card.IsRace(Race.PIRATE)) AddToHand(me, source, Cards.FromId("GAME_005"));
                })));
            R.Card(103433, "TOY_514", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsSpell(c) && c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL
                    && c.Class != CardClass.DEMONHUNTER && c.Class != CardClass.DEATHKNIGHT), ChoiceAction.HAND,
                Do((g, c, s, found) =>
                {
                    if (found != null) AddToHand(c, s, found.Card);
                }))));
            R.Card(103488, "TOY_516", new Power { ComboTask = Do((game, me, source, target) =>
                Summon(game, me, source, ((IPlayable)source).Card)) });
            R.Card(104864, "TOY_519", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.HandEntries(p.Game.HistoryFacts.Query.ThisTurn)
                    .Count(f => p.Game.HistoryEntity(f.EntityId) is IPlayable card && card.Controller == p.Controller
                        && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw))),
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 2; i++) Random(game, me, source, c => IsMinion(c) && c.Cost == 4);
                })
            });

            R.Card(102463, "TOY_046", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 4), ChoiceAction.HAND,
                Do((g, c, s, found) =>
                {
                    if (found != null) Enchant(g, s, "TOY_046e", found);
                }))));
            R.Token(111669, "TOY_046e", new Power { Enchant = new Enchant(Effects.SetAttack(7), Effects.SetMaxHealth(7)) });
            R.Card(103079, "TOY_500", Cry((game, me, source, target) =>
                Missiles(game, source, () => AllMinions(game).Cast<ICharacter>().ToArray(), 10 + me.CurrentSpellPower)),
                card =>
                {
                    card.Overload = 1;
                    card.Tags[GameTag.LIFESTEAL] = 1;
                });
            R.Card(103119, "TOY_503", Cry((game, me, source, target) =>
                Summon(game, me, source, ((IPlayable)source).Card)));
            R.Card(105473, "TOY_877", Cry((game, me, source, target) => Growth(game, me, source, 2, 3)));

            R.Card(104860, "TOY_526", Cry((game, me, source, target) =>
            {
                if (source is Minion rook) Adventures.DungeonRun.BossHelpers.ForcedAttack(rook, me.Hero);
            }));
            R.Card(105097, "TOY_883", new Power
            {
                Aura = new AdaptiveCostEffect(p => Math.Max(0, p.Controller.HandZone.Count - 1)),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var foe in Foes(me)) Damage(source, foe, 3, true);
                })
            });
            R.Card(105098, "TOY_884", Cry((game, me, source, target) =>
            {
                foreach (var card in Some(game, me.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.DEMON))
                    .Select(c => c.Card).ToArray(), 2)) Summon(game, me, source, card);
            }));
            R.Card(106652, "TOY_886", Cry((game, me, source, target) =>
            {
                var demon = Remix2019.FriendlyDead(game, me).LastOrDefault(c => c.IsRace(Race.DEMON));
                if (demon != null) RemixKit.Revive(game, me, source, demon);
            }));

            R.Card(103439, "TOY_602", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.OfType<Minion>().ToArray();
                if (held.Length == 0 || me.BoardZone.IsFull) return;
                int top = held.Max(m => m.Cost);
                var one = Pick(game, held.Where(m => m.Cost == top).ToArray());
                me.HandZone.Remove(one);
                Generic.SummonBlock.Invoke(game, one, -1, source);
                Damage(source, one, 5, true);
            }));
            R.Card(103441, "TOY_605", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Draw(game, me, c => c is Minion && c.Card[GameTag.TAUNT] == 1);
            }));
            R.Card(103442, "TOY_606", Rattle((game, me, source, target) =>
                Missiles(game, source, () => Foes(me).Cast<ICharacter>().ToArray(), 8)));
            R.Card(102407, "TOY_907", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor == 0 ? p.Card.Cost : 0),
                PowerTask = Do((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 6))
            });
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(102337, "TOY_000", new Power { Aura = new Aura(AuraType.SELF, Effects.Attack_N(2))
            {
                Condition = new SelfCondition(p => p.Game.CurrentPlayer != p.Controller),
                Restless = true
            } });
            R.Card(102347, "TOY_006", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c.Cost == 2 && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL)))));
            R.Card(103509, "TOY_390", Rattle((game, me, source, target) =>
            {
                foreach (var spell in Some(game, me.HandZone.Where(c => c is Spell).ToArray(), 2)) Cheaper(game, source, spell, 1);
            }));
            R.Card(103520, "TOY_391", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card.Cost >= 5)));
            R.Card(103547, "TOY_517", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card[GameTag.RUSH] == 1)));
            R.Card(103548, "TOY_518", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                var crew = target as Minion ?? game.CurrentEventData?.EventSource as Minion;
                if (crew != null && crew != source && crew.Card.IsRace(Race.PIRATE)) Buff(game, source, crew, 1, 0);
            }));
            R.Card(104976, "TOY_530", new Power { Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.HandEntries()
                .Count(f => p.Game.HistoryEntity(f.EntityId) is IPlayable card && card.Controller == p.Controller
                    && (f.EntryKind == HistoryHandEntryKind.Draw || f.EntryKind == HistoryHandEntryKind.TurnStartDraw))) });
            R.Card(104519, "TOY_646", Rattle((game, me, source, target) =>
            {
                foreach (var enemy in Enemies(me)) Damage(source, enemy, 1);
            }));
            R.Card(105112, "TOY_670", Rattle((game, me, source, target) =>
            {
                Token(game, me, source, "GVG_085");
                Token(game, me, source, "GVG_085");
            }));
            R.Card(103628, "TOY_820", EndOfTurn((game, me, source, target) =>
            {
                if (!(source is Minion doll)) return;
                var weaker = AllMinions(game).Where(m => m != doll && m.AttackDamage < doll.AttackDamage).ToArray();
                if (weaker.Length > 0) Pick(game, weaker).Destroy();
            }));
            R.Card(105481, "TOY_878", When(TriggerType.AFTER_PLAY_MINION, TriggerSource.ENEMY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Minion model) || !(source is Minion cosplayer)
                    || model.Zone?.Type != Zone.PLAY || cosplayer.Zone?.Type != Zone.PLAY) return;
                int position = cosplayer.ZonePosition;
                if (Generic.TransformBlock.Invoke(me, model.Card, cosplayer))
                    Enchant(game, source, "TOY_878e", me.BoardZone[position]); // untouchable-ok: the copy this card just became
            }));
            R.Token(105482, "TOY_878e", new Power { Enchant = new Enchant(Effects.SetAttack(3), Effects.SetMaxHealth(4)) });
            R.Card(105489, "TOY_891", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ControlLocation(source)) return;
                Generic.Draw(me);
                Generic.Draw(me);
            }), RemixKit.GlowsWhen(RemixIf.ControlLocation));
            R.Card(105491, "TOY_894", Cry((game, me, source, target) =>
            {
                if (!(target is Minion other) || !(source is Minion frog)) return;
                int mine = frog.AttackDamage, theirs = other.AttackDamage;
                frog[GameTag.ATK] = theirs;
                other[GameTag.ATK] = mine;
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
            R.Card(105493, "TOY_895", Cry((game, me, source, target) =>
            {
                if (!(target is Minion other) || !(source is Minion crane)) return;
                int mine = crane.Health, theirs = other.Health;
                crane[GameTag.HEALTH] = theirs;
                crane.Damage = 0;
                other[GameTag.HEALTH] = mine;
                other.Damage = 0;
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
        }
    }
}
