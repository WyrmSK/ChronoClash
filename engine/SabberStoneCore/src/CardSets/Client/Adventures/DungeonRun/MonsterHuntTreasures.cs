using System;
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
    // Monster Hunt's passive treasures (GILA_*, https://hearthstone.wiki.gg/wiki/Monster_Hunt) that work outside the hunters'
    // own rules (Houndmaster Shaw's Bloodhounds and Crowley's Cannons stay out), resolved like DalaranHeistTreasures.
    internal static class MonsterHuntTreasures
    {
        private static readonly ISimpleTask PillageWeapon = ComplexTask.Create(new RandomCardTask(CardType.WEAPON, CardClass.INVALID), new WeaponTask());

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Lunar Signet: After you play a minion, trigger its Deathrattle.
            register(49317, "GILA_415", card => Passive(card, s => PlayerEnchant(s, "GILA_415e")));
            register(49316, "GILA_415e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsDeathrattleMinion, SingleTask = new ActivateDeathrattleTask(EntityType.TARGET) } }));

            // First Aid Kit: At the end of your turn, restore 2 Health to all friendly characters.
            register(48495, "GILA_506", card => Passive(card, s => PlayerEnchant(s, "GILA_506e")));
            register(49342, "GILA_506e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = new HealTask(2, EntityType.FRIENDS) } }));

            // Sticky Fingers: Cards that didn't start in your deck cost (1) less (Leyline Manipulator's condition).
            register(49308, "GILA_511", card => Passive(card, s => PlayerEnchant(s, "GILA_511e")));
            register(49309, "GILA_511e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsNotStartInDeck } }));

            // Cult of the Wolf: You can use your Hero Power twice each turn. It costs (1) less (Stargazing's text).
            register(49313, "GILA_513", card => Passive(card, s => PlayerEnchant(s, "GILA_513e")));
            register(49312, "GILA_513e", card => PlayerEnchantment(card, TwiceAndCheaperHeroPower()));

            // Pillage the Fallen: Whenever your weapon is destroyed, equip a random weapon (Blingtron 3000's pool). Only when the
            // hero is left without one: a weapon replaced by a newly equipped one is destroyed too, and equipping on that would
            // replace the new weapon in turn, without end.
            register(47983, "GILA_607", card => Passive(card, s => PlayerEnchant(s, "GILA_607e2")));
            register(47985, "GILA_607e2", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.FRIENDLY, Condition = new SelfCondition(p => p is Weapon),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var held = controller.Hero.Weapon;
                        if (held != null && held != target && !held.ToBeDestroyed) return;
                        game.TaskQueue.Execute(PillageWeapon, controller, (IPlayable)source, null);
                    }) } }));

            // Entrenchment: Your minions have +2 Health.
            register(48357, "GILA_805", card => Passive(card, s => PlayerEnchant(s, "GILA_805e")));
            register(48356, "GILA_805e", card => PlayerEnchantment(card, new Power { Aura = DungeonRun.DungeonRunTreasures.MinionsAnywhere("GILA_805e2") }));
            register(49340, "GILA_805e2", card => Enchantment(card, Effects.Health_N(2)));

            // Expedite: Your minions cost (1) less (an aura on the hand, so a minion drawn or added later is cheaper too).
            register(48372, "GILA_813", card => Passive(card, s => PlayerEnchant(s, "GILA_813e")));
            register(49339, "GILA_813e", card => PlayerEnchantment(card, new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = SelfCondition.IsMinion } }));

            // Caltrops: After your opponent plays a minion, deal 1 damage to it.
            register(48375, "GILA_814", card => Passive(card, s => PlayerEnchant(s, "GILA_814e")));
            register(48374, "GILA_814e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.ENEMY, SingleTask = new DamageTask(1, EntityType.TARGET) } }));

            // Double Time: After you cast your first spell in a turn, cast a copy of it (targets chosen randomly, as Yogg-Saron's
            // casts choose them). The player enchantment keeps the turn it last fired, so the copy's own cast does not fire it.
            register(49322, "GILA_913", card => Passive(card, s => PlayerEnchant(s, "GILA_913e")));
            register(49321, "GILA_913e", card => PlayerEnchantment(card, new Power {
                Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var timer = (Enchantment)source;
                        if (target == null || timer[GameTag.TAG_SCRIPT_DATA_NUM_1] == game.Turn) return;
                        timer[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn;
                        var copy = (Spell)Entity.FromCard(controller, target.Card);
                        new CastRandomSpellTask().Process(game, controller, source, copy);
                    }) } }));
        }
    }
}
