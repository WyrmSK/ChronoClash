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

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Remix: Saviors of Uldum neutral minions.
    internal static class RemixUldumNeutrals
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Keywords only (Living Monument, Wasteland Scorpid, Candletaker, Wasteland Assassin, Bone Wraith, Vilefiend,
            // Colossus of the Moon).
            R.Keep(54272, "ULD_193");
            R.Keep(54273, "ULD_194");
            R.Keep(53402, "ULD_205");
            R.Keep(54000, "ULD_274");
            R.Keep(54002, "ULD_275");
            R.Keep(54433, "ULD_450");
            R.Keep(54495, "ULD_721");

            // Questing Explorer: if you control a Quest, draw a card.
            R.Card(53947, "ULD_157", new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
            {
                if (RemixIf.ControlQuest(source))
                    Generic.Draw(controller);
            }) }, RemixKit.GlowsWhen(RemixIf.ControlQuest));

            // Serpent Egg.
            R.Card(54077, "ULD_174", new Power { DeathrattleTask = new SummonTask("ULD_174t", SummonSide.DEATHRATTLE) });

            // Octosari.
            R.Card(54147, "ULD_177", new Power { DeathrattleTask = new DrawTask(8) });

            // Phalanx Commander: your Taunt minions have +2 Attack.
            R.Card(54153, "ULD_179", new Power { Aura = new Aura(AuraType.BOARD, "ULD_179e")
                { Condition = SelfCondition.IsTagValue(GameTag.TAUNT, 1), Restless = true } });
            R.Token(54808, "ULD_179e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Sunstruck Henchman: at the start of your turn, 50% to fall asleep (it cannot attack this turn).
            R.Card(54154, "ULD_180", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                SingleTask = new CustomTask((game, controller, source, target, stack) =>
                {
                    game.OnRandomHappened(true);
                    if (game.Random.Next(2) == 0) ((Minion)source).IsExhausted = true;
                })
            } });

            // Spitting Camel.
            R.Card(54256, "ULD_182", new Power { Trigger = new Trigger(TriggerType.TURN_END)
                { SingleTask = ComplexTask.DamageRandomTargets(1, EntityType.MINIONS_NOSOURCE, 1) } });

            // Anubisath Warbringer.
            R.Card(54257, "ULD_183", new Power { DeathrattleTask = ComplexTask.Create(
                new IncludeTask(EntityType.HAND),
                new FilterStackTask(SelfCondition.IsMinion),
                new AddEnchantmentTask("ULD_183e", EntityType.STACK)) });
            R.Token(54258, "ULD_183e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });

            // Kobold Sandtrooper.
            R.Card(54259, "ULD_184", new Power { DeathrattleTask = new DamageTask(3, EntityType.OP_HERO) });

            // Temple Berserker: Reborn, +2 Attack while damaged.
            R.Card(54260, "ULD_185", new Power { Aura = new EnrageEffect(AuraType.SELF, "ULD_185e") });
            R.Token(54811, "ULD_185e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });

            // Golden Scarab: Discover a 4-Cost card.
            R.Card(54264, "ULD_188", new Power { PowerTask = new DiscoverTask(CardType.INVALID,
                tagValueCriteria: (GameTag.COST, RelaSign.EQ, 4)) });

            // Faceless Lurker: double this minion's Health.
            R.Card(54265, "ULD_189", new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
            {
                var minion = (Minion)source;
                if (minion.Health > 0)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_189e"), (IPlayable)source, minion, minion.Health);
            }) });
            R.Token(54266, "ULD_189e", new Power { Enchant = Enchants.Enchants.AddHealthScriptTag });

            // Pit Crocolisk.
            R.Card(54267, "ULD_190", new Power { PowerTask = new DamageTask(5, EntityType.TARGET) });

            // Neferset Ritualist: restore adjacent minions to full Health.
            R.Card(54276, "ULD_196", new Power { PowerTask = new CustomTask((game, controller, source, target, stack) =>
            {
                int slot = ((Minion)source).ZonePosition;
                foreach (var minion in controller.BoardZone.Interactable)
                    if (Math.Abs(minion.ZonePosition - slot) == 1 && minion.Damage > 0)
                        minion.TakeFullHeal((IPlayable)source);
            }) });

            // Quicksand Elemental: all enemy minions -2 Attack this turn.
            R.Card(54278, "ULD_197", new Power { PowerTask = new AddEnchantmentTask("ULD_197e", EntityType.OP_MINIONS) });
            R.Token(54279, "ULD_197e", new Power { Enchant = new Enchant(Effects.Attack_N(-2)) { IsOneTurnEffect = true } });

            // Conjured Mirage: at the start of your turn, shuffle this into your deck.
            R.Card(54280, "ULD_198", new Power { Trigger = new Trigger(TriggerType.TURN_START)
                { SingleTask = new MoveToDeck(EntityType.SOURCE) } });

            // Khartut Defender.
            R.Card(53409, "ULD_208", new Power { DeathrattleTask = new HealTask(3, EntityType.HERO) });

            // Generous Mummy: your opponent's cards cost (1) less.
            R.Card(53438, "ULD_214", new Power { Aura = new Aura(AuraType.OP_HAND, "ULD_214e") });
            R.Token(54809, "ULD_214e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });

            // Wrapped Golem.
            R.Card(53439, "ULD_215", new Power { Trigger = new Trigger(TriggerType.TURN_END)
                { SingleTask = new SummonTask("ULD_215t", SummonSide.RIGHT) } });

            // Infested Goblin.
            R.Card(53788, "ULD_250", new Power { DeathrattleTask = new AddCardTo("ULD_215t", EntityType.HAND, 2) });

            // Jar Dealer.
            R.Card(54013, "ULD_282", new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) =>
                Remix2019.AddRandomToHand(game, controller, source, c => c.Type == CardType.MINION && c.Cost == 1)) });

            // Fishflinger: a random Murloc to each player's hand.
            R.Card(54191, "ULD_289", new Power { PowerTask = ComplexTask.Create(
                new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.MURLOC),
                new AddStackTo(EntityType.HAND),
                new RandomCardTask(CardType.MINION, CardClass.INVALID, Race.MURLOC, opposite: true),
                new AddStackTo(EntityType.OP_HAND)) });

            // History Buff.
            R.Card(54204, "ULD_290", new Power { Trigger = new Trigger(TriggerType.PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new RandomTask(1, EntityType.STACK),
                    new AddEnchantmentTask("ULD_290e", EntityType.STACK))
            } });
            R.Token(54731, "ULD_290e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Mortuary Machine: after your opponent plays a minion, give it Reborn.
            R.Card(54284, "ULD_702", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new SetGameTagTask(GameTag.REBORN, 1, EntityType.EVENT_SOURCE)
            } });

            // Desert Obelisk: with 3 of these at the end of your turn, 5 damage to a random enemy (once each).
            R.Card(54288, "ULD_703", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                SingleTask = new CustomTask((game, controller, source, target, stack) =>
                {
                    if (controller.BoardZone.CountInteractable(m => m.Card.Id == "ULD_703") < 3) return;
                    ComplexTask.DamageRandomTargets(1, EntityType.ENEMIES, 5)
                        .Process(game, controller, source, null, new TaskStack());
                })
            } });

            // Bug Collector.
            R.Card(54411, "ULD_712", new Power { PowerTask = new SummonTask("ULD_430t", SummonSide.RIGHT) });

            // Desert Hare: two 1/1 Desert Hares, one on each side.
            R.Card(54488, "ULD_719", new Power { PowerTask = ComplexTask.Create(
                new SummonTask("ULD_719", SummonSide.RIGHT),
                new SummonTask("ULD_719", SummonSide.LEFT)) });
        }
    }
}
