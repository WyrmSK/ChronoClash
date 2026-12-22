using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    // Perils in Paradise: the Tourists. A run draws from every class, so the deckbuilding half of the keyword
    // changes nothing here; these are their own effects.
    internal static class RemixTourists
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Power When(TriggerType type, Act act) => new Power { Trigger = new Trigger(type)
        {
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Do(act)
        } };

        private static SelectEntityThenContinueTask Choose() => new SelectEntityThenContinueTask(new SelectorSpec(
            SelectorSource.Board, SelectorSide.Both, cardType: CardType.MINION, excludePlayTarget: true,
            groupKey: "vac957", excludeEarlierPicks: true));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Discover a Hero card from the past, from another class.
            R.Card(107764, "VAC_336", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c.Type == CardType.HERO && c.Class != me.HeroClass
                    && c.Class != CardClass.DEATHKNIGHT && c.Class != CardClass.DEMONHUNTER && c.Implemented))));

            var crocodiles = AtTurnEnd(Do((game, me, source, target) => AddToHand(me, source, Cards.FromId("VAC_413t"))));
            R.Card(106638, "VAC_413", new Power
            {
                Trigger = crocodiles,
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in me.HandZone.Where(p => p is Minion).ToArray())
                        Enchant(game, source, "VAC_413e3", minion);
                })
            });
            R.Keep(113343, "VAC_413t");
            R.Token(111676, "VAC_413e3", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(3)) });

            // After a friendly minion dies, summon a random minion that costs (1) more.
            R.Card(108965, "VAC_450", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (!(target is Minion dead) || dead.Id == source.Id) return;
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == dead.Card.Cost + 1,
                        SabberStoneCore.Model.PoolDestination.Summon);
                    if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
                })
            } });

            // Your Deathrattles trigger twice; a Deathrattle minion you play is destroyed.
            R.Card(105543, "VAC_503", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_BASE, EffectOperator.SET, 1)),
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = Do((game, me, source, target) =>
                    {
                        if (game.CurrentEventData?.EventSource is Minion played && played.Id != source.Id
                            && played.HasDeathrattle && played.Zone == me.BoardZone)
                            played.Destroy();
                    })
                }
            });

            // Your spells that cost (2) or less cast twice.
            R.Card(105682, "VAC_507", When(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell) || CostRules.PlayedCost(spell) > 2 || spell.Card.IsQuest
                    || spell.Card.IsSecret) return;
                var aim = game.CurrentEventData.EventTarget as ICharacter;
                if (aim != null && (aim.ToBeDestroyed || aim.Zone?.Type != Zone.PLAY)) aim = null;
                int option = PlayedOption(me, spell.Id, out bool both);
                CastCopy(game, me, source, spell.Card, option, both, aim);
            }));

            // In 3 turns, replay every spell you've cast between now and then.
            R.Card(105893, "VAC_519", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_507e"), (IPlayable)source, me,
                    me.PlayHistory.Count, game.Turn)));
            R.Token(105683, "VAC_507e", When(TriggerType.TURN_START, (game, me, source, target) =>
            {
                if (!(source is Enchantment vista) || game.Turn < vista[GameTag.TAG_SCRIPT_DATA_NUM_2] + 6) return;
                var spells = me.PlayHistory.Skip(vista[GameTag.TAG_SCRIPT_DATA_NUM_1])
                    .Select(entry => entry.SourceCard).Where(c => c.Type == CardType.SPELL && !c.IsQuest).ToArray();
                vista.Remove();
                foreach (var spell in spells)
                    if (game.State == State.RUNNING) CastCopy(game, me, me.Hero, spell);
            }));

            // Choose 2 minions. Swap their stats.
            R.Card(108887, "VAC_957", new Power { PowerTask = new DecisionBattlecryTask("remix/tourist/vac957/v1",
                Choose(), Choose(), new CustomTask((game, me, source, target, stack) =>
                {
                    var two = stack.Playables.OfType<Minion>().Distinct().ToArray();
                    if (two.Length != 2) return;
                    int attack = two[0].AttackDamage, health = two[0].Health,
                        otherAttack = two[1].AttackDamage, otherHealth = two[1].Health;
                    Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_957e"), (IPlayable)source, two[0], otherAttack, otherHealth);
                    Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_957e"), (IPlayable)source, two[1], attack, health);
                })) });
            R.Token(116212, "VAC_957e", new Power { Enchant = new Enchant(Effects.SetAttack(0), Effects.SetMaxHealth(0))
                { UseScriptTag = true } });

            // +1/+1 to all other Battlecry minions in your hand, deck, and battlefield.
            R.Card(110765, "WORK_013", Cry((game, me, source, target) =>
            {
                foreach (var minion in me.HandZone.Concat(me.DeckZone).Concat(Mine(me))
                    .Where(p => p is Minion && p.Id != source.Id && p.Card[GameTag.BATTLECRY] == 1).ToArray())
                    Enchant(game, source, "WORK_013e", minion);
            }));
            R.Token(110766, "WORK_013e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Swap the Costs of the lowest and highest Cost spells in your hand.
            R.Card(110965, "WORK_063", Cry((game, me, source, target) =>
            {
                var spells = me.HandZone.Where(p => p is Spell).ToArray();
                if (spells.Length < 2) return;
                var low = spells.OrderBy(p => p.Cost).First();
                var high = spells.Last(p => p.Cost == spells.Max(s => s.Cost));
                int small = low.Cost, big = high.Cost;
                if (small == big) return;
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_063e"), (IPlayable)source, low, big);
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_063e"), (IPlayable)source, high, small);
            }));
            R.Token(113336, "WORK_063e", new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } });
        }
    }
}
