using System;
using System.Collections.Generic;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // remix 9.2 (the user: three of the six Druid relics asked for Nature spells, and Jade and ramp had none): one for Jade Golems
    // and one for big minions, in the places of Iron Roots and Mending Pools, which still play in saved runs. The faces are Duels'
    // passive treasures Cloak of Emerald Dreams and Natural Force, which no run plays. And Overtime's enchantment (RemixTreasures).
    internal static partial class RemixTreasures
    {
        internal const string JadeReflection = "PVPDR_AV_Passive35", AncientBark = "PVPDR_AV_Passive08";
        private const string JadeEnchant = "PVPDR_AV_Passive35e1", BarkEnchant = "PVPDR_AV_Passive08e1";

        public static readonly IReadOnlyList<string> RelicIds902 = new[] { JadeReflection, AncientBark };

        internal const int BarkCost = 7, BarkArmor = 5;

        private static void ApplyRelics902(Action<int, string, Action<Card>> register)
        {
            // #167 Jade Reflection: The first Jade Golem you summon each turn summons another (the next one, so a bigger one).
            Relic(register, RemixCodeCards.AssetId(JadeReflection), JadeReflection, RemixCodeCards.AssetId(JadeEnchant), JadeEnchant,
                new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.MINIONS,
                    Condition = new SelfCondition(p => ComplexTask.IsJadeGolem(p.Card)
                        && Actor(p.Controller, JadeEnchant) is IPlayable actor && Left(actor, 1)),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (Spend((IPlayable)source, 1)) game.TaskQueue.Execute(ComplexTask.SummonJadeGolem(SummonSide.SPELL), controller, (IPlayable)source, null);
                    }) });

            // #168 Ancient Bark: After you summon a minion that costs (7) or more, gain 5 Armor. The Cost printed on the card, so one
            // made cheaper counts; played and summoned alike, once each (AFTER_SUMMON is one event for both).
            Relic(register, RemixCodeCards.AssetId(AncientBark), AncientBark, RemixCodeCards.AssetId(BarkEnchant), BarkEnchant,
                new Trigger(TriggerType.AFTER_SUMMON) {
                    TriggerSource = TriggerSource.MINIONS, Condition = new SelfCondition(p => p.Card.Cost >= BarkCost),
                    SingleTask = new ArmorTask(BarkArmor) });

            register(RemixCodeCards.AssetId(Actions.AuraSpellRules.Overtime), Actions.AuraSpellRules.Overtime, card => PlayerEnchantment(card, new Power()));
        }
    }
}
