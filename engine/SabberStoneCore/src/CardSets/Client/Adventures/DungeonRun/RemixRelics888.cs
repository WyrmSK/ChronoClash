using System;
using System.Collections.Generic;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // remix 8.88 (the user: "no me gusta la mecanica de Cloak of Invisibility"): a neutral legendary relic in its place. Stealthed
    // minions cannot be attacked, so the boss hit the hero every turn and Taunt did nothing; a shield protects them and they still
    // stand in front. The face is a Duels treasure no run plays (Avenging Armaments).
    internal static partial class RemixTreasures
    {
        internal const string RadiantAegis = "PVPDR_BAR_Passive04";
        private const string AegisEnchant = "PVPDR_BAR_Passive04e1";

        public static readonly IReadOnlyList<string> RelicIds888 = new[] { RadiantAegis };

        private static void ApplyRelics888(Action<int, string, Action<Card>> register)
        {
            // #163 Radiant Aegis: After you summon a minion, give it Divine Shield.
            Relic(register, RemixCodeCards.AssetId(RadiantAegis), RadiantAegis, RemixCodeCards.AssetId(AegisEnchant), AegisEnchant,
                new Trigger(TriggerType.AFTER_SUMMON) { TriggerSource = TriggerSource.MINIONS,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (target is Minion minion && minion.Zone == controller.BoardZone && !minion.ToBeDestroyed) minion.HasDivineShield = true;
                    }) });
        }
    }
}
