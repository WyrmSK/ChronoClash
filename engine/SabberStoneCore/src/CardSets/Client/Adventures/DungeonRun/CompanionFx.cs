using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    /// <summary>What the client shows when a companion acts, by its kind: a missile from its circle to each enemy it strikes, freezes or
    /// weakens; the mark of its help on the friend it helps; a glow on itself when it only looks at or swaps cards. The effects of the
    /// cards whose ids they borrow are not theirs and never play (PlayEffectSlots.None, EffectIndex -1 and PowerHistory.Visual).</summary>
    internal static class CompanionFx
    {
        private static readonly Dictionary<CompanionKind, string> Prefabs = new Dictionary<CompanionKind, string> {
            { CompanionKind.Dragon, "ReuseFX_Fire_Missile_Fireball_Medium_Super_Simultaneous:161d5760bd9de1e41baf4c5611e61eed" },
            { CompanionKind.Elemental, "ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5" },
            { CompanionKind.Demon, "ReuseFX_Fel_Fire_Missile_Small_Super_Quick:c09acf66646f50c4f9396a863c1e8b90" },
            { CompanionKind.Quilboar, "ReuseFX_Physical_Missile_Generic_Super_Simultaneous:6ff0a03c3b353254d887e154c0f94e33" },
            { CompanionKind.Mech, "ReuseFX_BuffImpact_Mech_Gears_ImpactOnly_Super:d1b9562bdb2e2dc429b4eece6c0d95a1" },
            { CompanionKind.Murloc, "ReuseFX_BuffImpact_Nature_Small_Super:1d0b96db4bddf0545b248f78b419d290" },
            { CompanionKind.Undead, "ReuseFX_Necrotic_DeathKnight_BuffImpact_Small_Super:826a514f97c88fd47bc3fb4b526660d2" },
            { CompanionKind.Naga, "ReuseFX_Arcane_BuffImpact_Super:3e2bf9a55255bf54c926f9e6b26f3055" },
            { CompanionKind.Beast, ImbueHistory.Upgrade },
            { CompanionKind.Totem, ImbueHistory.Upgrade },
        };

        /// <summary>The effect over these; what it does to them goes inside, so it lands with it. Null with nothing to show it on.</summary>
        internal static IDisposable Over(CompanionKind kind, IEntity companion, params IEntity[] targets) => Open(Prefabs[kind], companion, targets);

        // Also the reinforcements' (RemixReinforcements).
        internal static IDisposable Open(string prefab, IEntity source, params IEntity[] targets)
        {
            Game game = source.Game;
            return game.History && targets.Length > 0
                ? SubSpellBatch.Open(game.PowerHistory, prefab, source.Id, targets.Select(t => t.Id).ToList()) : null;
        }
    }
}
