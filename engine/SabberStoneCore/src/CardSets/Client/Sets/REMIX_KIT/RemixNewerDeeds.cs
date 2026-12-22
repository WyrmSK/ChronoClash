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
    // Titans, Badlands and Perils: cards the earlier passes left out.
    internal static class RemixNewerDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static IPlayable PlayedEvent(Game game) => game.CurrentEventData?.EventSource as IPlayable;

        // "If you play it this turn": the marker on the player remembers the card and runs once for it.
        private static Power Marker(Action<Game, Controller, Enchantment, IPlayable> kept) => new Power
        {
            Trigger = new MultiTrigger(
                On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    var watch = (Enchantment)source;
                    var played = PlayedEvent(game);
                    if (played == null || played.Id != watch[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    kept(game, me, watch, played);
                    watch.Remove();
                }),
                On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove()))
        };

        private static void Watch(Game game, Controller me, IEntity source, string marker, IPlayable watched)
        {
            var watch = Grant(game, me, source, marker);
            if (watch == null) return;
            watch[GameTag.TAG_SCRIPT_DATA_ENT_1] = watched.Id;
            watch[GameTag.TAG_SCRIPT_DATA_ENT_2] = source.Id;
        }

        private static void NatureLesson(Game game, Controller me, IEntity source)
        {
            var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && School(c, 4));
            Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, found) =>
            {
                if (found != null) Watch(g, c, s, "TTN_317e", found);
            }));
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(96077, "TTN_317", Cry((game, me, source, target) => NatureLesson(game, me, source)));
            R.Token(100100, "TTN_317e", Marker((game, me, watch, played) => NatureLesson(game, me, watch)));

            R.Card(97098, "YOG_082", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, 3, spell: true);
                foreach (var spell in me.HandZone.Where(c => c is Spell).ToArray())
                {
                    spell[GameTag.SPELLPOWER] = spell[GameTag.SPELLPOWER] + 2;
                    spell[GameTag.TAG_SCRIPT_DATA_ENT_2] = source.Id;
                }
                var charge = Grant(game, me, source, "YOG_082e");
                if (charge != null) charge[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Token(101868, "YOG_082e", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                int mark = source[GameTag.TAG_SCRIPT_DATA_ENT_1];
                var cast = PlayedEvent(game);
                if (cast == null || cast.Id == mark) return;
                foreach (var spell in me.HandZone.Where(c => c[GameTag.TAG_SCRIPT_DATA_ENT_2] == mark).ToArray())
                {
                    spell[GameTag.SPELLPOWER] = Math.Max(0, spell[GameTag.SPELLPOWER] - 2);
                    spell[GameTag.TAG_SCRIPT_DATA_ENT_2] = 0;
                }
                ((Enchantment)source).Remove();
            }) });

            // The Staff of the Nine Frogs: each attack brings a bigger one.
            R.Card(99961, "WW_010", Cry((game, me, source, target) =>
            {
                if (RemixKit.StartedUnique(me))
                    Equip(me, (Weapon)Entity.FromCard(me, Cards.FromId("WW_010t"), creator: source));
            }), RemixKit.GlowsWhenStartedUnique);
            R.Card(103489, "WW_010t", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource != me.Hero) return;
                int size = ++source[GameTag.TAG_SCRIPT_DATA_NUM_2];
                Summon(game, me, source, Cards.FromId("WW_010hexfrog"),
                    with: born => { if (size > 1) Buff(game, source, born, size - 1, size - 1); });
            }) });
            R.Keep(109363, "WW_010hexfrog");

            R.Card(100019, "WW_327", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Spell, drawn => Watch(game, me, source, "WW_327e", drawn))));
            R.Token(100020, "WW_327e", Marker((game, me, watch, played) =>
            {
                if (game.IdEntityDic.TryGetValue(watch[GameTag.TAG_SCRIPT_DATA_ENT_2], out var found)
                    && found is Minion cutter && cutter.Zone == me.BoardZone && !cutter.ToBeDestroyed)
                {
                    Buff(game, cutter, cutter, 1, 2);
                    cutter[GameTag.TAUNT] = 1;
                }
            }));
            R.Card(101874, "WW_425", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Spell && School(c.Card, 1), drawn => Watch(game, me, source, "WW_425e", drawn))));
            R.Token(102915, "WW_425e", Marker((game, me, watch, played) => CastCopy(game, me, watch, played.Card)));

            R.Card(101367, "WW_372", Cry((game, me, source, target) =>
            {
                var them = me.Opponent;
                for (int i = 0; i < 3 && !them.DeckZone.IsFull; i++)
                    Generic.InsertIntoDeck(them, Entity.FromCard(them, Cards.FromId("WW_372t"), creator: source), null);
            }));
            R.Card(102028, "WW_372t", new Power
            {
                TopdeckTask = ComplexTask.DrawAfter(Do((game, me, source, target) =>
                {
                    // "(except T.N.T.)": no T.N.T. in hand or deck is picked, not only the one drawn.
                    bool Tnt(IPlayable c) => c.Card.Id == "WW_372t";
                    var held = me.HandZone.Where(c => c != source && !Tnt(c)).ToArray();
                    if (held.Length > 0) me.SetasideZone.Add(me.HandZone.Remove(Pick(game, held)));
                    var stack = me.DeckZone.Where(c => !Tnt(c)).ToArray();
                    if (stack.Length > 0) me.SetasideZone.Add(me.DeckZone.Remove(Pick(game, stack)));
                    var board = Mine(me);
                    if (board.Length > 0) Pick(game, board).Destroy();
                }))
            });
            R.Card(101879, "WW_429", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion m && m.IsRace(Race.ELEMENTAL), drawn =>
                {
                    if (!(drawn is Minion whole)) return;
                    int attack = Math.Max(1, whole.Card.ATK / 2), health = Math.Max(1, whole.Card.Health / 2);
                    int cost = whole.Card.Cost / 2;
                    void Halve(IPlayable half)
                    {
                        half[GameTag.ATK] = attack;
                        half[GameTag.HEALTH] = health;
                        half.Cost = cost;
                    }
                    Halve(whole);
                    if (me.HandZone.IsFull) return;
                    var other = Entity.FromCard(me, whole.Card, creator: source);
                    me.HandZone.Add(other);
                    Halve(other);
                })));

            // Eruptions grow while their source is out.
            R.Card(106301, "VAC_321", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 5 && !me.DeckZone.IsFull; i++)
                        Generic.InsertIntoDeck(me, Entity.FromCard(me, Cards.FromId("VAC_321t"), creator: source), null);
                }),
                Trigger = AtTurnEnd(Do((game, me, source, target) =>
                {
                    foreach (var rock in me.DeckZone.Where(c => c.Card.IsSameCardAs(Cards.FromAssetId(106364))))
                        rock[GameTag.TAG_SCRIPT_DATA_NUM_2] = rock[GameTag.TAG_SCRIPT_DATA_NUM_2] + 1;
                }))
            });
            R.Card(106364, "VAC_321t", new Power
            {
                TopdeckTask = ComplexTask.DrawAfter(Do((game, me, source, target) =>
                {
                    int blast = 2 + source[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    Damage(source, me.Opponent.Hero, blast, spell: true);
                    foreach (var foe in Foes(me)) Damage(source, foe, blast, spell: true);
                }))
            });

            // Locations that reopen: the card drawn, or the Battlecry, is watched by the location itself.
            void Reopen(IEntity place) { if (place is BoardObject location) LocationRules.Reopen(location); } // the cooldown alone left a used location closed
            R.Card(107762, "VAC_334", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = Do((game, me, source, target) =>
                    {
                        source[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                        Draw(game, me, c => true, drawn => source[GameTag.TAG_SCRIPT_DATA_ENT_1] = drawn.Id);
                    })
                },
                Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    if (source[GameTag.TAG_SCRIPT_DATA_NUM_2] != game.Turn
                        || PlayedEvent(game)?.Id != source[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                    source[GameTag.TAG_SCRIPT_DATA_ENT_1] = 0;
                    Reopen(source);
                })
            });
            bool Cries(IPlayable card) => card is Minion && card.Card[GameTag.BATTLECRY] == 1;
            R.Card(106576, "VAC_409", new Power
            {
                LocationActivation = new LocationActivation
                {
                    Target = LocationTargetKind.None,
                    Task = Do((game, me, source, target) => Grant(game, me, source, "VAC_409e"))
                },
                Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                {
                    if (PlayedEvent(game) is IPlayable played && Cries(played)) Reopen(source);
                })
            });
            R.Token(114950, "VAC_409e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(Cries),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(Cries))
            } });

            // A Cheese that gets better each turn it waits.
            R.Card(108346, "VAC_955", Cry((game, me, source, target) =>
                AddToHand(me, source, Cards.FromId("VAC_955t"))));
            R.Card(109395, "VAC_955t", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    int cost = 1 + source[GameTag.TAG_SCRIPT_DATA_NUM_2];
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == cost,
                        SabberStoneCore.Model.PoolDestination.Summon);
                    for (int i = 0; i < 3 && pool.Length > 0; i++) Summon(game, me, source, Pick(game, pool));
                }),
                Trigger = new Trigger(TriggerType.TURN_START)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                        source[GameTag.TAG_SCRIPT_DATA_NUM_2] = Math.Min(9, source[GameTag.TAG_SCRIPT_DATA_NUM_2] + 1))
                }
            });
        }
    }
}
