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
    // Single cards of Whizbang's Workshop, The Great Dark Beyond and a few older sets that the set passes left out.
    internal static class RemixLeftovers
    {
        // Shoplifter Goldbeard's copies: summoned Pirates themselves, so they must not be copied again.
        private const GameTag Shoplifted = (GameTag)33339;

        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static bool Demon(IPlayable card) => card is Minion m && m.IsRace(Race.DEMON);

        private static ICharacter[] Enemies(Controller me) => new ICharacter[] { me.Opponent.Hero }
            .Concat(Foes(me).Where(m => !m.ToBeDestroyed)).ToArray();

        private static void Player(Game game, Controller me, IEntity source, string enchantment) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, me);

        private static void Sleep(Minion minion, int turns, IEntity source)
        {
            if (minion != null && !minion.ToBeDestroyed) DormantRules.Make(minion, turns, null, source);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var friendlyMinion = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_FRIENDLY_TARGET, 0));
            var anyMinion = Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0));

            // Demons that did not start in the deck.
            R.Card(111133, "GDB_121", Cry((game, me, source, target) => Player(game, me, source, "GDB_121e")));
            R.Token(114222, "GDB_121e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => Demon(p) && !p.Game.HistoryFacts.StartedInDeck(p.Id, p.Controller.Id))
            } });
            R.Card(111139, "GDB_122", Cry((game, me, source, target) =>
            {
                if (!(target is Minion hit)) return;
                Enchant(game, source, "GDB_122e", hit);
                if (hit.IsRace(Race.DEMON)) Player(game, me, source, "GDB_122e2");
            }), anyMinion);
            R.Token(111274, "GDB_122e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            R.Token(117947, "GDB_122e2", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(Demon),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(Demon))
            } });
            R.Card(111179, "GDB_127", new Power { Trigger = OnSpellburst((game, me, holder, spell) =>
            {
                var foes = Foes(me);
                if (foes.Length == 0 || !(holder is Minion thief)) return;
                Damage(holder, Pick(game, foes), 2);
                Buff(game, holder, thief, 0, 2);
            }, spell => School(spell.Card, Shadow)) });
            R.Card(111653, "GDB_141", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var librams = Remix2019.Pool(game, source,
                    c => c.Type == CardType.SPELL && c.Name.StartsWith("Libram", StringComparison.Ordinal));
                foreach (var libram in Some(game, librams, 3)) AddToHand(me, source, libram);
            }) });
            R.Card(110881, "GDB_448", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
                {
                    Condition = new SelfCondition(p => p is Minion && p.Card[GameTag.BATTLECRY] == 1)
                },
                Trigger = On(TriggerType.AFTER_PLAY_MINION, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion played && played != source
                        && played.Card[GameTag.BATTLECRY] == 1 && !played.ToBeDestroyed) played.Destroy();
                })
            });
            R.Card(110891, "GDB_851", new Power());
            R.Token(113436, "GDB_851a", Cry((game, me, source, target) =>
            {
                foreach (var foe in Some(game, Foes(me), 2)) Damage(source, foe, 2, spell: true);
            }));
            R.Card(114206, "GDB_851b", Cry((game, me, source, target) => Sleep(target as Minion, 2, source)), anyMinion);
            R.Card(111180, "GDB_860", new Power { Trigger = OnSpellburst((game, me, holder, spell) =>
            {
                if (holder is Minion fighter) Buff(game, holder, fighter, fighter.AttackDamage, 0);
            }) });
            R.Card(77488, "MAW_026", Cry((game, me, source, target) => Sleep(target as Minion, 3, source)), anyMinion);
            // remix 8.37: a Location. It picks its damaged minion when activated, never when played (see WW_001t11).
            R.Card(104530, "DEEP_019", new Power { LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.Minion, RequiresFreeSlot = true,
                TargetCondition = (me, target) => target is Minion hurt && hurt.Damage > 0,
                Task = Do((game, me, source, target) =>
                {
                    if (!(target is Minion hurt)) return;
                    Sleep(Summon(game, me, source, hurt.Card), 1, source);
                })
            } });

            // Whizbang's Workshop.
            R.Card(109168, "TOY_103", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (source is Minion me2 && game.CurrentEventData?.EventTarget is Minion beaten
                    && (beaten.ToBeDestroyed || beaten.Health <= 0) && !me2.ToBeDestroyed)
                {
                    me2.IsExhausted = false;
                    me2.NumAttacksThisTurn = Math.Max(0, me2.NumAttacksThisTurn - 1);
                }
            }, TriggerSource.SELF) });
            R.Card(103154, "TOY_354", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 6; i++)
                {
                    if (Summon(game, me, source, Cards.FromId("EX1_538t")) != null) continue;
                    foreach (var friend in Mine(me)) Buff(game, source, friend, 1, 1);
                }
            }));
            // "After you summon a Pirate": played or summoned by an effect (it read only played ones), its own copies excepted.
            R.Card(103343, "TOY_511", new Power { Trigger = On(TriggerType.AFTER_SUMMON, (game, me, source, target) =>
            {
                if (!(target is Minion pirate) || pirate == source || !pirate.IsRace(Race.PIRATE) || pirate[Shoplifted] != 0
                    || me.BoardZone.IsFull || !(source is Minion keeper) || keeper.Zone != me.BoardZone) return;
                var copy = (Minion)Entity.FromCard(me, pirate.Card);
                copy[Shoplifted] = 1;
                Generic.SummonBlock.Invoke(game, copy, -1, source);
                var foes = Enemies(me);
                ForceAttack(copy, Pick(game, foes));
                game.DeathProcessingAndAuraUpdate();
                if (copy.Zone == me.BoardZone) copy.Destroy();
            }) });
            R.Card(104938, "TOY_529", Cry((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
                Player(game, me, source, "TOY_529e1");
                me.AppliedEnchantments.Last()[GameTag.TAG_SCRIPT_DATA_NUM_1] = 5;
            }));
            R.Token(109229, "TOY_529e1", new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var clock = (Enchantment)source;
                if (--clock[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
                me.Opponent.Hero.Destroy();
                clock.Remove();
            }) });
            R.Card(103448, "TOY_651", new Power { Trigger = On(TriggerType.ARMOR, (game, me, source, target) =>
            {
                var patron = (Minion)source;
                if (patron[GameTag.TAG_SCRIPT_DATA_NUM_1] == game.Turn) return;
                patron[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn;
                Summon(game, me, source, patron.Card);
            }) });
            R.Card(105522, "TOY_703", Cry((game, me, source, target) =>
            {
                Draw(game, me, c => c is Minion, drawn =>
                {
                    foreach (var friend in Mine(me).Where(m => m != source).ToArray())
                        Generic.ChangeEntityBlock.Invoke(me, friend, drawn.Card, false);
                });
            }));
            R.Card(105490, "TOY_893", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var gone = (Minion)source;
                if (gone.BaseHealth <= 1) return;
                var back = (Minion)Entity.FromCard(me, gone.Card);
                back[GameTag.ATK] = Math.Max(0, gone[GameTag.ATK] - 1);
                back[GameTag.HEALTH] = gone.BaseHealth - 1;
                if (!me.BoardZone.IsFull) Generic.SummonBlock.Invoke(game, back, -1, source);
            }) });
            R.Card(106697, "TOY_960", Cry((game, me, source, target) =>
            {
                var small = me.PlayHistory.Where(e => e.SourceId != source.Id && e.SourceCard.Type == CardType.MINION
                    && (e.SourceCard.ATK == 1 || e.SourceCard.Health == 1)).Select(e => e.SourceCard).ToArray();
                foreach (var card in small) AddToHand(me, source, card);
            }));
            R.Card(105564, "MIS_105", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || secret.IsCountered) return;
                var kind = played.Card.Type;
                if (kind != CardType.MINION && kind != CardType.SPELL && kind != CardType.WEAPON) return;
                RevealSecret(secret);
                if (kind != CardType.MINION) Draw(game, me, c => c is Minion);
                if (kind != CardType.SPELL) Draw(game, me, c => c is Spell);
                if (kind != CardType.WEAPON) Draw(game, me, c => c is Weapon);
            }, TriggerSource.ENEMY) });
            R.Card(108622, "MIS_305", Cry((game, me, source, target) => Discover(game, me, source,
                DiscoverPool(game, source, me.HeroClass, c => c.Type == CardType.MINION && c.Cost >= 8), ChoiceAction.HAND,
                Do((g, c, s, found) =>
                {
                    if (found == null || found.Zone != c.HandZone || c.BoardZone.IsFull) return;
                    var minion = (Minion)c.HandZone.Remove(found);
                    Generic.SummonBlock.Invoke(g, minion, -1, s);
                    Sleep(minion, 2, s);
                }))));
            R.Card(105516, "MIS_706", new Power
            {
                PowerTask = Do((game, me, source, target) => Junk(game, me, source)),
                DeathrattleTask = Do((game, me, source, target) => Junk(game, me, source))
            });
        }

        private static void Junk(Game game, Controller me, IEntity source) => AddToHand(me, source,
            Cards.FromId(Pick(game, new[] { "GAME_005", "WW_001t", "EX1_014t" })));
    }
}
