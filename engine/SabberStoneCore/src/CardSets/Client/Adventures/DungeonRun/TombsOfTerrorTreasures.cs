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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Tombs of Terror's passive treasures (ULDA_*, https://hearthstone.wiki.gg/wiki/Tombs_of_Terror) that work outside the
    // adventure's own rules (VIP Membership upgrades its taverns, so it stays out), resolved like DalaranHeistTreasures.
    internal static class TombsOfTerrorTreasures
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Mummy Magic: After you play a Deathrattle minion, give it Reborn. Every one: the remix shows the facts row's text,
            // which has no limit (patch 26.0.4 added "first ... each turn" to the live card; remix 8.40 dropped that limit, which
            // left the second and third Deathrattle minion of a turn without Reborn).
            register(57830, "ULDA_005", card => Passive(card, s => PlayerEnchant(s, "ULDA_005e")));
            register(57831, "ULDA_005e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p is Minion m && m.HasDeathrattle),
                    SingleTask = new SetGameTagTask(GameTag.REBORN, 1, EntityType.TARGET) } }));

            // Crook and Flail: After you cast a spell, put a minion from your deck into the battlefield.
            register(57840, "ULDA_007", card => Passive(card, s => PlayerEnchant(s, "ULDA_007e2")));
            register(59463, "ULDA_007e2", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new RecruitTask(1) } }));

            // Unlocked Potential: At the start of the game, set the Attack of each of your minions (hand and deck) equal to its
            // Health.
            register(58062, "ULDA_009", card => Passive(card, s => {
                Card enchantment = Cards.FromId("ULDA_009e");
                foreach (var minion in s.Controller.HandZone.Concat(s.Controller.DeckZone).OfType<Minion>().ToList())
                    Generic.AddEnchantmentBlock(s.Game, enchantment, s, minion, minion.Health);
            }));
            register(58511, "ULDA_009e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetAttack(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // Disks of Legend: After you play a Legendary minion, summon a copy of it.
            register(58031, "ULDA_014", card => Passive(card, s => PlayerEnchant(s, "ULDA_014e")));
            register(58032, "ULDA_014e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.Rarity == Rarity.LEGENDARY), SingleTask = new SummonCopyTask(EntityType.TARGET) } }));

            // Darklight Torch: After you play an even-Cost card (the cost it was played for), refresh your Hero Power. It costs
            // (0) this turn.
            register(57834, "ULDA_042", card => Passive(card, s => PlayerEnchant(s, "ULDA_042e")));
            register(57835, "ULDA_042e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => CostRules.PlayedCost(p) % 2 == 0),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var power = controller.Hero?.HeroPower;
                        if (power == null || power.IsPassiveHeroPower) return;
                        power.IsExhausted = false;
                        Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_042e2"), (IPlayable)source, power);
                    }) } }));
            register(57836, "ULDA_042e2", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Primordial Bulwark: Block lethal damage and deal 20 damage to the enemy hero (once per game): Ice Block's moment,
            // the damage prevented instead of an Immune turn. The client's secret form (ULDA_045t) would be exhausted on the
            // player's own turn, so the set-aside treasure keeps the trigger itself, as Battle Totem keeps its aura.
            register(57845, "ULDA_045", card => {
                Passive(card, s => s.Card.Power.Trigger.Activate(s));
                card.Power.Trigger = new Trigger(TriggerType.PREDAMAGE) {
                    TriggerSource = TriggerSource.HERO, Condition = SelfCondition.IsHeroLethalPreDamaged, FastExecution = true, RemoveAfterTriggered = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        game.CurrentEventData.EventNumber = 0;
                        Generic.DamageCharFunc((IPlayable)source, controller.Opponent.Hero, 20, true);
                    }) };
            });

            // Band of Bees: Your minions that cost (2) or less have Poisonous.
            register(57816, "ULDA_046", card => Passive(card, s => PlayerEnchant(s, "ULDA_046e")));
            register(57817, "ULDA_046e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.BOARD, "ULDA_046e2") { Restless = true, Condition = new SelfCondition(p => p.Cost <= 2) } }));
            register(57819, "ULDA_046e2", card => Enchantment(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));

            // Band of Scarabs: Enemy minions have -1 Attack.
            register(57814, "ULDA_101", card => Passive(card, s => PlayerEnchant(s, "ULDA_101e")));
            register(57815, "ULDA_101e", card => PlayerEnchantment(card, new Power { Aura = new Aura(AuraType.OP_BOARD, "ULDA_101e2") }));
            register(58529, "ULDA_101e2", card => Enchantment(card, Effects.Attack_N(-1)));

            // Alchemist's Stone: After you play an odd-Cost card (the cost it was played for), reduce the Cost of cards in your
            // hand by (1).
            register(57832, "ULDA_103", card => Passive(card, s => PlayerEnchant(s, "ULDA_103e")));
            register(57833, "ULDA_103e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => CostRules.PlayedCost(p) % 2 == 1), SingleTask = new AddEnchantmentTask("ULDA_103e2", EntityType.HAND) } }));
            register(58030, "ULDA_103e2", card => Enchantment(card, Effects.ReduceCost(1)));

            // Ever-Changing Elixir: At the end of your turn, transform a random friendly minion into one that costs (1) more.
            register(58114, "ULDA_116", card => Passive(card, s => PlayerEnchant(s, "ULDA_116e")));
            register(58115, "ULDA_116e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(
                    new RandomTask(1, EntityType.MINIONS), new TransformMinionTask(EntityType.STACK, 1)) } }));

            // Scroll of Nonsense: Spell Damage +10. At the end of your turn, this loses 1 Spell Damage (down to none). The
            // player enchantment counts the points left (its script data, as the client shows it) and takes one off each time.
            register(58116, "ULDA_117", card => Passive(card, s => Generic.AddEnchantmentBlock(s.Game, Cards.FromId("ULDA_117e"), s, s.Controller, 10)));
            register(58117, "ULDA_117e", card => PlayerEnchantment(card, new Power {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 0)) { UseScriptTag = true },
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var scroll = (Enchantment)source;
                        int left = scroll[GameTag.TAG_SCRIPT_DATA_NUM_1];
                        if (left <= 0) return;
                        new Effect(GameTag.SPELLPOWER, EffectOperator.SUB, 1).ApplyTo(controller);
                        scroll[GameTag.TAG_SCRIPT_DATA_NUM_1] = left - 1;
                        if (left == 1) scroll.Remove();
                    }) } }));

            // Titanic Ring: Your minions have +1 Health and Taunt.
            register(57824, "ULDA_208", card => Passive(card, s => PlayerEnchant(s, "ULDA_208e")));
            register(57825, "ULDA_208e", card => PlayerEnchantment(card, new Power { Aura = MinionsAnywhere("ULDA_208e2") }));
            register(57826, "ULDA_208e2", card => Enchantment(card, Effects.Health_N(1), Effects.TauntEff));

            // Robes of Diminishing: After you draw a spell, reduce its Cost to (0) this turn.
            register(57851, "ULDA_508", card => Passive(card, s => PlayerEnchant(s, "ULDA_508e")));
            register(57852, "ULDA_508e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DRAW) { TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsSpell,
                    SingleTask = new AddEnchantmentTask("ULDA_508e2", EntityType.TARGET) } }));
            register(57854, "ULDA_508e2", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });
        }
    }
}
