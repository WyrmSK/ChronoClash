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
    // March of the Lich King: cards the earlier pass left out.
    internal static class RemixLichDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static bool Arcane(IPlayable card) => card is Spell && School(card.Card, 1);

        private static void Sharpen(IPlayable spell) => spell[GameTag.SPELLPOWER] = spell[GameTag.SPELLPOWER] + 1;

        // The controller enchantment just granted, which holds what the card must remember.
        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(77525, "REV_310", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Power?.DeathrattleTask != null,
                    drawn => PayloadRules.GainDeathrattles((IPlayable)source, drawn, "DRG_031e"))));
            R.Card(84290, "RLK_538", new Power { Trigger = On(TriggerType.DEATH, (game, me, source, target) =>
            {
                if (target is Minion dead && dead != source)
                    PayloadRules.GainDeathrattles((IPlayable)source, dead, "DRG_031e");
            }) });

            R.Card(84752, "RLK_546", Cry((game, me, source, target) =>
            {
                var pool = ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL && c.Cost <= 3);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, first) =>
                {
                    if (first == null) return;
                    s[GameTag.TAG_SCRIPT_DATA_ENT_1] = first.Id;
                    Discover(g, c, s, pool, ChoiceAction.HAND, Do((g2, c2, s2, second) =>
                    {
                        if (second == null || !g2.IdEntityDic.TryGetValue(s2[GameTag.TAG_SCRIPT_DATA_ENT_1], out var other))
                            return;
                        int mine = second.Cost, theirs = other.Cost;
                        second.Cost = theirs;
                        other.Cost = mine;
                    }));
                }));
            }));
            R.Card(84237, "RLK_817", Cry((game, me, source, target) =>
            {
                var held = me.DeckZone.Where(c => c is Spell).ToArray();
                if (held.Length == 0) return;
                var choices = Some(game, held, 3).Select(c => c.Card).ToArray();
                Discover(game, me, source, choices, ChoiceAction.HAND, Do((g, c, s, shown) =>
                {
                    if (shown == null) return;
                    var real = c.DeckZone.FirstOrDefault(d => d.Card == shown.Card);
                    if (shown.Zone == c.HandZone) c.GraveyardZone.Add(c.HandZone.Remove(shown));
                    if (real == null) return;
                    if (Arcane(real)) Sharpen(real);
                    if (!c.HandZone.IsFull) c.HandZone.Add(c.DeckZone.Remove(real));
                }));
            }));
            R.Card(84272, "RLK_820", Cry((game, me, source, target) =>
            {
                foreach (var spell in me.HandZone.Concat(me.DeckZone).Where(Arcane).ToArray()) Sharpen(spell);
            }));
            R.Card(84393, "RLK_826", Cry((game, me, source, target) =>
            {
                foreach (var spell in me.HandZone.Where(Arcane).ToArray()) Sharpen(spell);
            }));

            R.Card(83089, "RLK_527", Cry((game, me, source, target) =>
            {
                var call = Grant(game, me, source, "RLK_527e2");
                if (call != null) call[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2;
            }));
            R.Token(83097, "RLK_527e2", new Power { Trigger = new MultiTrigger(
                On(TriggerType.SUMMON, (game, me, source, target) =>
                {
                    if (!(target is Minion dragon) || !dragon.IsRace(Race.DRAGON)) return;
                    dragon[GameTag.TAUNT] = 1;
                    dragon[GameTag.DIVINE_SHIELD] = 1;
                }),
                On(TriggerType.TURN_END, (game, me, source, target) =>
                {
                    var call = (Enchantment)source;
                    if (--call[GameTag.TAG_SCRIPT_DATA_NUM_1] <= 0) call.Remove();
                })) });

            R.Card(84003, "RLK_803", Cry((game, me, source, target) =>
            {
                if (me.PlayHistory.Any(e => e.SourceId != source.Id && e.SourceCard.IsSameCardAs(((IPlayable)source).Card)))
                    return;
                var spells = me.PlayHistory.Where(e => e.SourceCard.Type == CardType.SPELL
                    && !game.HistoryFacts.StartedInDeck(e.SourceId, me.Id)).Select(e => e.SourceCard).ToArray();
                foreach (var spell in spells)
                {
                    if (game.State != State.RUNNING || me.Choice != null) break;
                    CastCopy(game, me, source, spell);
                }
            }));
            R.Card(84399, "RLK_919", Cry((game, me, source, target) =>
            {
                foreach (var other in AllMinions(game).Where(m => m != source && !m.ToBeDestroyed).ToArray())
                    DormantRules.Make(other, 2, null, source);
            }));
            R.Card(84358, "RLK_822", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var plain = me.HandZone.ToArray();
                if (plain.Length == 0) return;
                var haunted = Pick(game, plain);
                var ghost = Grant(game, me, source, "RLK_822e");
                if (ghost != null) ghost[GameTag.TAG_SCRIPT_DATA_ENT_1] = haunted.Id;
            }) });
            R.Token(86739, "RLK_822e", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                var ghost = (Enchantment)source;
                if (game.CurrentEventData?.EventSource?.Id != ghost[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                Summon(game, me, source, Cards.FromId("RLK_822t"));
                ghost.Remove();
            }) });
            R.Keep(93125, "RLK_822t");
            // The doubled damage of these two is CombatRules.Doubled.
            R.Card(85621, "RLK_952", new Power());
            R.Card(111925, "GDB_472", new Power { ComboTask = Do((game, me, source, target) =>
                AddToHand(me, source, Cards.FromId("CS2_072"))) });
            R.Card(86317, "RLK_591", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var bargain = Grant(game, me, source, "RLK_591e");
                if (bargain != null) bargain[GameTag.TAG_SCRIPT_DATA_NUM_1] = 3;
            }) });
            R.Token(86615, "RLK_591e", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(0))
                {
                    Condition = new SelfCondition(p => p.Controller.NumCardsPlayedThisTurn == 0)
                },
                Trigger = new MultiTrigger(
                    On(TriggerType.PLAY_CARD, (game, me, source, target) => game.AuraUpdate()),
                    On(TriggerType.TURN_START, (game, me, source, target) =>
                    {
                        var clock = (Enchantment)source;
                        if (--clock[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
                        clock.Remove();
                        me.Hero.Destroy();
                    }))
            });
        }
    }
}
