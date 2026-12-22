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
    // Remix: Descent of Dragons neutral minions.
    internal static class RemixDragonsNeutrals
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Keywords(R);
            HandCards(R);
            Board(R);
            Summons(R);
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static void Enchant(Game game, IEntity source, string enchantment, IPlayable target, int number = 0) =>
            Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), (IPlayable)source, target, number);

        private static Minion[] Minions(Controller controller) =>
            controller.BoardZone.Interactable;

        private static void Summon(Game game, Controller owner, IEntity source, Card card)
        {
            if (owner.BoardZone.IsFull) return;
            Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(owner, card), -1, source);
        }

        private static void Keywords(Remix2019Registrar R)
        {
            R.Keep(55406, "DRG_061");
            R.Keep(55415, "DRG_065");
            R.Keep(55161, "DRG_239");

            // Living Dragonbreath: your minions can't be Frozen (the Freeze itself asks, Character.IsFrozen).
            R.Card(55418, "DRG_068", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in Minions(controller)) minion.IsFrozen = false;
            }) });
        }

        private static void HandCards(Remix2019Registrar R)
        {
            // Tasty Flyfish: +2/+2 to a Dragon in your hand.
            R.Card(55208, "DRG_049", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var dragons = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.DRAGON)).ToArray();
                if (dragons.Length == 0) return;
                game.OnRandomHappened(true);
                Enchant(game, source, "DRG_049e", dragons[game.Random.Next(dragons.Length)]);
            }) });
            R.Token(55209, "DRG_049e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Parachute Brigand: after you play a Pirate, summon this from your hand.
            R.Card(55401, "DRG_056", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsRace(Race.PIRATE),
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var brigand = (IPlayable)source;
                    if (brigand.Zone != controller.HandZone || controller.BoardZone.IsFull) return;
                    Generic.SummonBlock.Invoke(game, (Minion)controller.HandZone.Remove(brigand), -1, source);
                })
            } });

            // Wing Commander: +2 Attack for each Dragon in your hand.
            R.Card(55403, "DRG_058", new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                p => 2 * p.Controller.HandZone.Count(c => c.Card.IsRace(Race.DRAGON))) });

            // Fire Hawk: +1 Attack for each card in your opponent's hand.
            R.Card(55405, "DRG_060", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.Opponent.HandZone.Count > 0)
                    Enchant(game, source, "DRG_060e", (IPlayable)source, controller.Opponent.HandZone.Count);
            }) });
            R.Token(55412, "DRG_060e", new Power { Enchant = Enchants.Enchants.AddAttackScriptTag });

            // Wyrmrest Purifier: Neutral cards in your deck become random cards of your class.
            R.Card(55407, "DRG_062", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var mine = Remix2019.Pool(game, source, c => c.Class == controller.BaseClass, PoolDestination.Transform);
                if (mine.Length == 0) return;
                foreach (var card in controller.DeckZone.Where(c => c.Card.Class == CardClass.NEUTRAL).ToArray())
                {
                    game.OnRandomHappened(true);
                    Generic.ChangeEntityBlock.Invoke(controller, card, mine[game.Random.Next(mine.Length)], true);
                }
            }) });

            // Dragon Breeder: a copy of a friendly Dragon.
            R.Card(55420, "DRG_070", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target == null || controller.HandZone.IsFull) return;
                Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, target.Card,
                    new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } }));
            }) }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_TARGET_WITH_RACE, (int)Race.DRAGON } }));

            // Cobalt Spellkin: two 1-Cost spells of your class.
            R.Card(55425, "DRG_075", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.SPELL && c.Cost == 1 && c.Class == controller.BaseClass);
            }) });

            // Utgarde Grapplesniper: both players draw; a Dragon is summoned.
            R.Card(55427, "DRG_077", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var player in new[] { controller, controller.Opponent })
                {
                    var drawn = Generic.Draw(player);
                    if (drawn is Minion dragon && dragon.Card.IsRace(Race.DRAGON) && dragon.Zone == player.HandZone
                        && !player.BoardZone.IsFull)
                        Generic.SummonBlock.Invoke(game, (Minion)player.HandZone.Remove(dragon), -1, source);
                }
            }) });

            // Tentacled Menace: each player draws a card; the two cards swap Costs.
            R.Card(55466, "DRG_084", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var mine = Generic.Draw(controller);
                var theirs = Generic.Draw(controller.Opponent);
                if (mine == null || theirs == null || mine.Zone != controller.HandZone
                    || theirs.Zone != controller.Opponent.HandZone) return;
                int cost = mine.Cost;
                mine.Cost = theirs.Cost;
                theirs.Cost = cost;
            }) });

            // Transmogrifier: a drawn card becomes a random Legendary minion.
            R.Card(55436, "DRG_092", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (target == null || target.Zone != controller.HandZone) return;
                    var legends = Remix2019.Pool(game, source,
                        c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY, PoolDestination.Transform);
                    if (legends.Length == 0) return;
                    game.OnRandomHappened(true);
                    Generic.ChangeEntityBlock.Invoke(controller, target, legends[game.Random.Next(legends.Length)], true);
                })
            } });

            // Frizz Kindleroost: Dragons in your deck cost (2) less.
            R.Card(55304, "DRG_257", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var card in controller.DeckZone.Where(c => c.Card.IsRace(Race.DRAGON)).ToArray())
                    Enchant(game, source, "DRG_257e3", card);
            }) });
            R.Token(55307, "DRG_257e3", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });

            // Sathrovarr: copies of a friendly minion into your hand, deck and battlefield.
            R.Card(56189, "DRG_402", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target == null) return;
                if (!controller.HandZone.IsFull) Generic.Copy(controller, source, target, Zone.HAND);
                if (!controller.DeckZone.IsFull) Generic.Copy(controller, source, target, Zone.DECK);
                if (!controller.BoardZone.IsFull) Generic.Copy(controller, source, target, Zone.PLAY);
            }) });

            // Dragonqueen Alexstrasza, from the facts text (37.0 changed it).
            R.Card(55441, "DRG_089", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoDuplicatesInDeck(source)) return;
                for (int i = 0; i < 2; i++)
                {
                    var dragon = Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON));
                    if (dragon != null && dragon.Zone == controller.HandZone) Enchant(game, source, "DRG_089e", dragon);
                }
            }) }, RemixKit.GlowsWhen(RemixIf.NoDuplicatesInDeck));
            R.Token(56230, "DRG_089e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
        }

        private static void Board(Remix2019Registrar R)
        {
            // Hot Air Balloon.
            R.Card(55402, "DRG_057", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new AddEnchantmentTask("DRG_057e", EntityType.SOURCE)
            } });
            R.Token(55410, "DRG_057e", new Power { Enchant = new Enchant(Effects.Health_N(1)) });

            // Goboglide Tech: with another Mech, +1/+1 and Rush.
            R.Card(55404, "DRG_059", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ControlMech(source))
                    Enchant(game, source, "DRG_059e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.ControlMech));
            R.Token(57215, "DRG_059e", new Power { Enchant = new Enchant(
                Effects.AttackHealth_N(1).Concat(new IEffect[] { new Effect(GameTag.RUSH, EffectOperator.SET, 1) }).ToArray()) });

            // Dragonmaw Poacher: against a Dragon, +4/+4 and Rush.
            R.Card(55408, "DRG_063", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.OpponentDragon(source))
                    Enchant(game, source, "DRG_063e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.OpponentDragon));
            R.Token(55413, "DRG_063e", new Power { Enchant = new Enchant(
                Effects.AttackHealth_N(4).Concat(new IEffect[] { new Effect(GameTag.RUSH, EffectOperator.SET, 1) }).ToArray()) });

            // Troll Batrider and Twin Tyrant.
            R.Card(55417, "DRG_067", new Power { PowerTask = ComplexTask.DamageRandomTargets(1, EntityType.OP_MINIONS, 3) });
            R.Card(54960, "DRG_213", new Power { PowerTask = ComplexTask.DamageRandomTargets(2, EntityType.OP_MINIONS, 4) });

            // Camouflaged Dirigible: your other Mechs are Stealthed until your next turn.
            R.Card(55424, "DRG_074", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var mech in Minions(controller).Where(m => m != source && m.Card.IsRace(Race.MECHANICAL)))
                    Enchant(game, source, "DRG_074e", mech);
            }) });
            R.Token(55344, "DRG_074e", Power.OneTurnStealthEnchantmentPower);

            // Faceless Corruptor: one of your minions becomes a copy of this.
            R.Card(55426, "DRG_076", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion changed) Generic.TransformBlock.Invoke(controller, ((IPlayable)source).Card, changed);
            }) }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_NONSELF_TARGET, 0 } }));

            // Depth Charge.
            R.Card(55428, "DRG_078", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new DamageTask(5, EntityType.ALLMINIONS)
            } });

            // Scalerider: holding a Dragon, 2 damage.
            R.Card(55431, "DRG_081", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null && controller.DragonInHand)
                    new DamageTask(2, EntityType.TARGET).Process(game, controller, source, target, new TaskStack());
            }) }, card => card.SetPlayRequirements(new Dictionary<PlayReq, int> {
                { PlayReq.REQ_TARGET_IF_AVAILABLE_AND_DRAGON_IN_HAND, 0 } }));

            // Hoard Pillager: equip one of your destroyed weapons.
            R.Card(55400, "DRG_055", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var lost = controller.GraveyardZone.Where(c => c is Weapon).Select(c => c.Card).ToArray();
                if (lost.Length == 0) return;
                game.OnRandomHappened(true);
                new WeaponTask(lost[game.Random.Next(lost.Length)].Id)
                    .Process(game, controller, source, null, new TaskStack());
            }) });

            // Dread Raven: +3 Attack for each other Dread Raven.
            R.Card(55446, "DRG_088", new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD,
                p => 3 * p.Controller.BoardZone.CountInteractable(m => m != p && m.Card.Id == "DRG_088")) });
        }

        private static void Summons(Remix2019Registrar R)
        {
            // Zul'Drak Ritualist: three random 1-Cost minions for your opponent.
            R.Card(55414, "DRG_064", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var small = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 1,
                    PoolDestination.Summon);
                for (int i = 0; i < 3 && small.Length > 0; i++)
                {
                    game.OnRandomHappened(true);
                    Summon(game, controller.Opponent, source, small[game.Random.Next(small.Length)]);
                }
            }) });

            // Bad Luck Albatross.
            R.Card(55421, "DRG_071", new Power { DeathrattleTask = new AddCardTo("DRG_071t", EntityType.OP_DECK, 2) });
            R.Keep(55437, "DRG_071t");

            // Skyfin: holding a Dragon, two random Murlocs.
            R.Card(55422, "DRG_072", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.HoldingDragon(source)) return;
                var murlocs = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC),
                    PoolDestination.Summon);
                for (int i = 0; i < 2 && murlocs.Length > 0; i++)
                {
                    game.OnRandomHappened(true);
                    Summon(game, controller, source, murlocs[game.Random.Next(murlocs.Length)]);
                }
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingDragon));

            // Chromatic Egg: secretly Discover a Dragon; the Deathrattle hatches it.
            R.Card(55454, "DRG_086", new Power
            {
                PowerTask = StateTaskList.Suspendable("remix/DRG_086/v1",
                    new DiscoverThenContinueTask((game, controller, source, stack) =>
                    {
                        var left = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON),
                            PoolDestination.Summon).ToList();
                        var offer = new List<Card>();
                        game.OnRandomHappened(true);
                        while (offer.Count < 3 && left.Count > 0)
                        {
                            int pick = game.Random.Next(left.Count);
                            offer.Add(left[pick]);
                            left.RemoveAt(pick);
                        }
                        return offer.ToArray();
                    }),
                    Run((game, controller, source, target, stack) =>
                    {
                        if (stack.Playables.Count > 0)
                            ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = stack.Playables[0].Card.AssetId;
                    })),
                DeathrattleTask = Run((game, controller, source, target, stack) =>
                {
                    int dragon = ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1];
                    if (dragon > 0) Summon(game, controller, source, Cards.FromAssetId(dragon));
                })
            });

            // Shu'ma: fill your board with Tentacles at the end of your turn.
            R.Card(55470, "DRG_091", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    while (!controller.BoardZone.IsFull)
                        Summon(game, controller, source, Cards.FromId("DRG_091t"));
                })
            } });
            R.Keep(55471, "DRG_091t");
        }
    }
}
