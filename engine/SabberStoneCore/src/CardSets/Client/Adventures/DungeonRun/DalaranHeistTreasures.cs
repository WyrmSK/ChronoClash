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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Dalaran Heist's passive treasures (DALA_7xx, https://hearthstone.wiki.gg/wiki/Dalaran_Heist), offered by the remix's
    // Dungeon Run as more passive treasures. They resolve like Kobolds & Catacombs' (DungeonRunTreasures): set aside in the
    // loadout, a Start of Game effect after the mulligans. The lasting ones attach the client's own player enchantment
    // (DALA_7xxe), which carries the aura or trigger, as Captured Flag and Cloak of Invisibility do.
    internal static class DalaranHeistTreasures
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Recycling: After a friendly minion dies, gain 2 Armor.
            register(55871, "DALA_728", card => Passive(card, s => PlayerEnchant(s, "DALA_728e")));
            register(55872, "DALA_728e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS, SingleTask = new ArmorTask(2) } }));

            // Rocket Backpacks: Your minions have Rush (a board aura, like Captured Flag's).
            register(54457, "DALA_731", card => Passive(card, s => PlayerEnchant(s, "DALA_731e")));
            register(54458, "DALA_731e", card => PlayerEnchantment(card, new Power { Aura = new Aura(AuraType.BOARD, "DALA_731e2") }));
            register(54459, "DALA_731e2", card => Enchantment(card, Effects.Rush));

            // Emerald Goggles: The left-most card in your hand costs (2) less.
            register(54460, "DALA_733", card => Passive(card, s => PlayerEnchant(s, "DALA_733e")));
            register(54461, "DALA_733e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HAND, "DALA_733e2") {
                    Restless = true, Condition = new SelfCondition(p => p.Controller.HandZone.Count > 0 && p.Controller.HandZone[0] == p) } }));
            register(54462, "DALA_733e2", card => Enchantment(card, Effects.ReduceCost(2)));

            // Stargazing: You can use your Hero Power twice each turn. It costs (1) less.
            register(55869, "DALA_736", card => Passive(card, s => PlayerEnchant(s, "DALA_736e")));
            register(55870, "DALA_736e", card => PlayerEnchantment(card, TwiceAndCheaperHeroPower()));

            // Resourcefulness: At the start of the game, equip a random weapon (Blingtron 3000's pool). Give it +1/+1.
            register(54467, "DALA_737", card => Passive(card, s => s.Game.TaskQueue.Execute(ComplexTask.Create(
                new RandomCardTask(CardType.WEAPON, CardClass.INVALID),
                new WeaponTask(),
                new AddEnchantmentTask("DALA_737e", EntityType.WEAPON)), s.Controller, s, null)));
            register(56500, "DALA_737e", card => Enchantment(card, Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)));

            // A Prince's Ring: Replace your starting Hero Power with a random Death Knight one (the nine Knights of the Frozen
            // Throne hero cards' powers).
            register(54468, "DALA_738", card => Passive(card, PrincesRing));

            // Book of Wonders: At the start of the game, shuffle 10 'Scrolls of Wonder' (LOOT_106t) into your deck.
            register(54469, "DALA_739", card => Passive(card, s => {
                for (int i = 0; i < 10; i++)
                    Generic.ShuffleIntoDeck(s.Controller, s, Entity.FromCard(s.Controller, Cards.FromId("LOOT_106t")));
            }));

            // Togwaggle's Dice: At the end of your turn, randomize the cost of all cards in your hand (0 to 10; the text and
            // the wiki give no range). Each roll replaces the card's earlier one.
            register(54470, "DALA_741", card => Passive(card, s => PlayerEnchant(s, "DALA_741e")));
            register(54471, "DALA_741e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new CustomTask(RollTheDice) } }));
            register(56350, "DALA_741e2", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // Dr. Boom's Remote: At the start of the game, summon three 1/1 Boom Bots.
            register(54474, "DALA_743", card => Passive(card, s => {
                for (int i = 0; i < 3 && !s.Controller.BoardZone.IsFull; i++)
                    Generic.SummonBlock(s.Game, (Minion)Entity.FromCard(s.Controller, Cards.FromId("GVG_110t")), -1, s);
            }));

            // Hagatha's Embrace: At the start of your turn, give a random minion in your hand +1/+1.
            register(54485, "DALA_744", card => Passive(card, s => PlayerEnchant(s, "DALA_744e")));
            register(54486, "DALA_744e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new RandomTask(1, EntityType.STACK),
                    new AddEnchantmentTask("DALA_744e2", EntityType.STACK)) } }));
            register(54487, "DALA_744e2", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // The Hand of Rafaam: At the start of the game, give your opponent two 'Cursed!' cards (LOE_007t).
            register(54476, "DALA_745", card => Passive(card, s => {
                var opponent = s.Controller.Opponent;
                for (int i = 0; i < 2 && !opponent.HandZone.IsFull; i++)
                    Generic.AddHandPhase(opponent, Entity.FromCard(opponent, Cards.FromId("LOE_007t")));
            }));

            // Elixir of Vigor: After you play a minion, shuffle two copies of it into your deck. They cost (1) (the client's
            // generic "Cost = 1" enchantment, GBL_001e).
            register(54479, "DALA_746", card => Passive(card, s => PlayerEnchant(s, "DALA_746e")));
            register(54480, "DALA_746e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target == null) return;
                        for (int i = 0; i < 2; i++)
                        {
                            var copy = Entity.FromCard(controller, target.Card);
                            Generic.ShuffleIntoDeck(controller, source, copy);
                            Generic.AddEnchantmentBlock(game, Cards.FromId("GBL_001e"), (IPlayable)source, copy);
                        }
                    }) } }));
            register(53189, "GBL_001e", card => Enchantment(card, Effects.SetCost(1)));

            // Elixir of Vim: You draw an additional two cards each turn (at the start of your turn). You are Immune to Fatigue.
            register(54481, "DALA_747", card => Passive(card, s => PlayerEnchant(s, "DALA_747e")));
            register(54482, "DALA_747e", card => {
                PlayerEnchantment(card, new Power {
                    Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = new CustomTask((game, controller, source, target, stack) => { Generic.Draw(controller); Generic.Draw(controller); }) } });
                FatigueImmunityRules.Mark(card);
            });

            // Elixir of Vile: Your spells cost Health instead of Mana (Cho'gall's controller aura).
            register(54483, "DALA_748", card => Passive(card, s => PlayerEnchant(s, "DALA_748e")));
            register(54484, "DALA_748e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLS_COST_HEALTH, EffectOperator.SET, 1)) }));
        }

        // A player enchantment's card: the aura or trigger it carries while attached to its player.
        internal static void PlayerEnchantment(Card card, Power power)
        {
            card.Power = power;
            DungeonRunCards.Plain(card);
            RelicFx.Register(card.Id);
        }

        // "You can use your Hero Power twice each turn. It costs (1) less." (Stargazing, Monster Hunt's Cult of the Wolf): after
        // the turn's first use the power is ready again, as Garrison Commander's aura readies it.
        internal static Power TwiceAndCheaperHeroPower() => new Power {
            Aura = new Aura(AuraType.HEROPOWER, Effects.ReduceCost(1)),
            Trigger = new Trigger(TriggerType.INSPIRE) { TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var power = controller.Hero?.HeroPower;
                    if (power != null && !power.IsPassiveHeroPower && power.IsExhausted && controller.HeroPowerActivationsThisTurn == 1)
                        power.ReadyForExtraUse();
                }) }
        };

        private static readonly string[] DeathKnights = { "ICC_481", "ICC_827", "ICC_828", "ICC_829", "ICC_830", "ICC_831", "ICC_832", "ICC_833", "ICC_834" };

        private static void PrincesRing(IPlayable source)
        {
            var c = source.Controller;
            var powers = DeathKnights.Select(id => Cards.FromAssetId(Cards.FromId(id)[GameTag.HERO_POWER]))
                .Where(p => p != null && p.Implemented && !p.IsSameCardAs(c.Hero.HeroPower.Card)).ToList();
            if (powers.Count == 0) return;
            Card power = powers[DungeonRunCards.Pick(c.Game, powers.Count)];
            new ReplaceHeroPower(power).Process(c.Game, c, source, null);
            BasicHeroPowerRules.ActivateGiven(c, c.Hero.HeroPower);
        }

        private static void RollTheDice(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            Card roll = Cards.FromId("DALA_741e2");
            foreach (var card in controller.HandZone.ToList())
            {
                foreach (var old in card.AppliedEnchantments?.Where(e => e.Card == roll).ToList() ?? Enumerable.Empty<Enchantment>().ToList())
                    old.Remove();
                Generic.AddEnchantmentBlock(game, roll, (IPlayable)source, card, DungeonRunCards.Pick(game, 11));
            }
        }
    }
}
