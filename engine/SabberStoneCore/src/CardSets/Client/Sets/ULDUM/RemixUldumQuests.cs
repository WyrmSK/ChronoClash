using System;
using System.Collections.Generic;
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

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: the Saviors of Uldum Quests and the cards with rules of their own.
    internal static class RemixUldumQuests
    {
        // Sir Finley of the Sands offers the nine upgraded basic Hero Powers.
        private static readonly string[] UpgradedPowers =
        {
            "AT_132_DRUID", "AT_132_HUNTER", "AT_132_MAGE", "AT_132_PALADIN", "AT_132_PRIEST", "AT_132_ROGUE",
            "AT_132_SHAMAN", "AT_132_WARLOCK", "AT_132_WARRIOR"
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Quests(R);
            Specials(R);
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static void Enchant(Game game, IEntity source, string enchantment, IPlayable target) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, target);

        private static T Pick<T>(Game game, IReadOnlyList<T> from) => RemixKit.Pick(game, from);

        private static List<T> Some<T>(Game game, IEnumerable<T> from, int count)
        {
            var left = from.ToList();
            var chosen = new List<T>();
            while (chosen.Count < count && left.Count > 0)
            {
                var one = Pick(game, left);
                chosen.Add(one);
                left.Remove(one);
            }
            return chosen;
        }

        private static void Summon(Game game, Controller owner, IEntity source, Card card)
        {
            if (owner.BoardZone.IsFull) return;
            Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(owner, card), -1, source);
        }

        private static ISimpleTask Advance => Run((game, controller, source, target, stack) =>
            QuestRules.Advance((Spell)source));

        // A Quest of the given length that replaces the Hero Power when it is done.
        private static void Quest(Remix2019Registrar R, int dbfId, string id, int length, string reward, Trigger trigger) =>
            R.Card(dbfId, id, new Power { Trigger = trigger }, card => QuestDefinition.Register(
                new QuestDefinition(card.AssetId, length, QuestRewardKind.HeroPower, reward)));

        private static Trigger Friendly(TriggerType type, ISimpleTask task, SelfCondition condition = null) =>
            new Trigger(type) { TriggerSource = TriggerSource.FRIENDLY, Condition = condition, SingleTask = task };

        private static void Quests(Remix2019Registrar R)
        {
            // Untapped Potential: end four turns with unspent Mana. Ossirian Tear: Choose One cards have both.
            Quest(R, 53496, "ULD_131", 4, "ULD_131p", Friendly(TriggerType.TURN_END,
                Run((game, controller, source, target, stack) =>
                {
                    if (controller.RemainingMana > 0) QuestRules.Advance((Spell)source);
                })));
            R.Card(53499, "ULD_131p", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.CHOOSE_BOTH, EffectOperator.SET, 1))
            }, PassiveHeroPowerRules.Mark);

            // Supreme Archaeology: draw twenty cards. Tome of Origination: draw a card that costs (0).
            Quest(R, 53739, "ULD_140", 20, "ULD_140p", Friendly(TriggerType.DRAW, Advance));
            R.Token(53740, "ULD_140p", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var drawn = Generic.Draw(controller);
                if (drawn != null && drawn.Zone == controller.HandZone) Enchant(game, source, "ULD_140e", drawn);
            }) });
            R.Token(54432, "ULD_140e", new Power { Enchant = new Enchant(Effects.SetCost(0)) { RemoveWhenPlayed = true } });

            // Corrupt the Waters: play six Battlecry cards. Heart of Vir'naal: Battlecries trigger twice this turn.
            Quest(R, 54369, "ULD_291", 6, "ULD_291p", Friendly(TriggerType.AFTER_PLAY_CARD, Advance,
                new SelfCondition(p => p.Card[GameTag.BATTLECRY] == 1)));
            R.Token(54370, "ULD_291p", new Power
            {
                PowerTask = new AddEnchantmentTask("ULD_291pe", EntityType.CONTROLLER)
            });
            R.Token(54374, "ULD_291pe", new Power { Aura = new Aura(AuraType.CONTROLLER,
                new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
            {
                RemoveTrigger = (TriggerType.TURN_END, null)
            } });

            // Bazaar Burglary: four cards of other classes reach your hand. Ancient Blades: a 3/2 Blade.
            Quest(R, 54311, "ULD_326", 4, "ULD_326p", Friendly(TriggerType.ZONE, Advance,
                new SelfCondition(p => p.Zone == p.Controller.HandZone && p.Card.Class != CardClass.NEUTRAL
                    && p.Card.Class != p.Controller.BaseClass
                    && !p.Game.HistoryFacts.StartedInDeck(p.Id, p.Controller.Id))));
            R.Token(54312, "ULD_326p", new Power { PowerTask = new WeaponTask("ULD_326t") });
            R.Token(54318, "ULD_326t", new Power { Trigger = new Trigger(TriggerType.TARGET)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new AddEnchantmentTask("DS1_188e", EntityType.HERO)
            } });

            // Making Mummies: play five Reborn minions. Emperor Wraps: a 2/2 copy of a friendly minion.
            Quest(R, 53907, "ULD_431", 5, "ULD_431p", Friendly(TriggerType.AFTER_PLAY_MINION, Advance,
                new SelfCondition(p => p.Card[GameTag.REBORN] == 1)));
            R.Card(53908, "ULD_431p", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.BoardZone.IsFull) return;
                Generic.Copy(controller, source, target, Zone.PLAY,
                    initialize: RemixKit.Born(born => Enchant(game, source, "ULD_431e", born)));
            }) }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int>
            {
                { PlayReq.REQ_TARGET_TO_PLAY, 0 }, { PlayReq.REQ_FRIENDLY_TARGET, 0 },
                { PlayReq.REQ_MINION_TARGET, 0 }, { PlayReq.REQ_NUM_MINION_SLOTS, 1 }
            }));
            R.Token(57806, "ULD_431e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(2)) });

            // Raid the Sky Temple: cast ten spells. Ascendant Scroll: a cheaper random Mage spell.
            Quest(R, 53945, "ULD_433", 10, "ULD_433p", Friendly(TriggerType.AFTER_CAST, Advance));
            R.Token(53946, "ULD_433p", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spell = Remix2019.AddRandomToHand(game, controller, source,
                    c => c.Type == CardType.SPELL && c.Class == CardClass.MAGE);
                if (spell != null) Enchant(game, source, "ULD_433e", spell);
            }) });
            R.Token(54036, "ULD_433e", new Power { Enchant = new Enchant(Effects.ReduceCost(2))
            {
                RemoveWhenPlayed = true
            } });

            // Hack the System: attack five times. Anraphet's Core: a Golem, ready again after your hero attacks.
            Quest(R, 54391, "ULD_711", 5, "ULD_711p3", new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Advance
            });
            R.Token(54416, "ULD_711p3", new Power
            {
                PowerTask = new SummonTask("ULD_711t"),
                Trigger = new Trigger(TriggerType.AFTER_ATTACK)
                {
                    TriggerSource = TriggerSource.HERO,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (controller.Hero.HeroPower == source) controller.Hero.HeroPower.IsExhausted = false;
                    })
                }
            });
            R.Keep(54491, "ULD_711t");

            // Activate the Obelisk: restore fifteen Health. Obelisk's Eye: restore 3; a minion also gets +3/+3.
            Quest(R, 54749, "ULD_724", 15, "ULD_724p", new Trigger(TriggerType.HEAL)
            {
                TriggerSource = TriggerSource.ALL,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var healer = game.CurrentEventData?.EventSource as IPlayable;
                    if (healer?.Controller == controller)
                        QuestRules.Advance((Spell)source, game.CurrentEventData.EventNumber);
                })
            });
            R.Card(54750, "ULD_724p", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                new HealTask(3, EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
                if (target is Minion) Enchant(game, source, "ULD_724e", target);
            }) }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } }));
            R.Token(55240, "ULD_724e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
        }

        private static void Specials(Remix2019Registrar R)
        {
            // Restless Mummy.
            R.Keep(53407, "ULD_206");

            // Vulpera Scoundrel: discover a spell, or take the mystery choice.
            R.Card(53413, "ULD_209", new Power { PowerTask = StateTaskList.Suspendable("remix/ULD_209/v1",
                new DiscoverThenContinueTask((game, controller, source, stack) =>
                {
                    var spells = Some(game, Remix2019.Pool(game, source, c => c.Type == CardType.SPELL
                        && (c.Class == controller.BaseClass || c.Class == CardClass.NEUTRAL)), 3);
                    spells.Add(Cards.FromId("ULD_209t"));
                    return spells.ToArray();
                }),
                Run((game, controller, source, target, stack) =>
                {
                    if (stack.Playables.Count == 0 || controller.HandZone.IsFull) return;
                    var chosen = stack.Playables[0].Card;
                    if (chosen.Id == "ULD_209t")
                        Remix2019.AddRandomToHand(game, controller, source, c => c.Type == CardType.SPELL
                            && (c.Class == controller.BaseClass || c.Class == CardClass.NEUTRAL));
                    else
                        Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, chosen,
                            new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
                })) });
            R.Token(53412, "ULD_209t", new Power());

            // Mischief Maker: the top cards of both decks change owners.
            R.Card(53582, "ULD_229", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var opponent = controller.Opponent;
                if (controller.DeckZone.Count == 0 || opponent.DeckZone.Count == 0) return;
                var mine = controller.DeckZone.Remove(controller.DeckZone.TopCard);
                var theirs = opponent.DeckZone.Remove(opponent.DeckZone.TopCard);
                controller.SetasideZone.Add(mine);
                opponent.SetasideZone.Add(theirs);
                Entity.FromCard(controller, theirs.Card, null, controller.DeckZone);
                Entity.FromCard(opponent, mine.Card, null, opponent.DeckZone);
            }) });

            // King Phaoris.
            R.Card(53336, "ULD_304", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var spell in controller.HandZone.Where(c => c is Spell).ToArray())
                {
                    int cost = spell.Cost;
                    var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == cost,
                        PoolDestination.Summon);
                    if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
                }
            }) });

            // Sir Finley of the Sands.
            R.Card(53379, "ULD_500", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoDuplicatesInDeck(source)) return;
                var offer = Some(game, UpgradedPowers.Where(id => !Cards.FromId(id).IsSameCardAs(controller.Hero.HeroPower.Card))
                    .Select(Cards.FromId), 3);
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HEROPOWER,
                    offer.ToArray(), null);
            }) }, RemixKit.GlowsWhen(RemixIf.NoDuplicatesInDeck));

            // Mogu Cultist: seven of them call Highkeeper Ra.
            R.Card(54291, "ULD_705", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.BoardOfMogu(source)) return;
                foreach (var cultist in controller.BoardZone.ToArray()) // untouchable-ok: all are Cultists here
                    controller.GraveyardZone.Add(controller.BoardZone.Remove(cultist));
                Summon(game, controller, source, Cards.FromId("ULD_705t"));
            }) }, RemixKit.GlowsWhen(RemixIf.BoardOfMogu));
            R.Token(54292, "ULD_705t", new Power { Trigger = Friendly(TriggerType.TURN_END,
                new DamageTask(20, EntityType.ENEMIES)) });

            // Blatant Decoy: each player summons the cheapest minion in hand.
            R.Card(54296, "ULD_706", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var player in new[] { controller, controller.Opponent })
                {
                    var minions = player.HandZone.Where(c => c is Minion).ToArray();
                    if (minions.Length == 0 || player.BoardZone.IsFull) continue;
                    int cheapest = minions.Min(c => c.Cost);
                    var chosen = Pick(game, minions.Where(c => c.Cost == cheapest).ToArray());
                    Generic.SummonBlock.Invoke(game, (Minion)player.HandZone.Remove(chosen), -1, source);
                }
            }) });

            // Body Wrapper: a friendly minion that died goes back into your deck.
            R.Card(54783, "ULD_727", new Power { PowerTask = StateTaskList.Suspendable("remix/ULD_727/v1",
                new DiscoverThenContinueTask((game, controller, source, stack) => Some(game,
                    Remix2019.FriendlyDead(game, controller).GroupBy(c => c.Id).Select(g => g.First()), 3).ToArray()),
                Run((game, controller, source, target, stack) =>
                {
                    if (stack.Playables.Count == 0 || controller.DeckZone.IsFull) return;
                    Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, stack.Playables[0].Card,
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
                })) });
        }
    }
}
