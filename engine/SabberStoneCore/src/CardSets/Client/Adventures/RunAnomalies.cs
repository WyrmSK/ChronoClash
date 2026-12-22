using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client.Adventures
{
    /// <summary>
    /// Run anomalies (Dalaran Heist's and Tombs of Terror's): one rule for a whole match that applies to both players.
    /// The run rolls one per run and passes it to <see cref="Apply"/> while it builds the match's <see cref="GameConfig"/>.
    /// The anomaly card goes into both players' loadouts: each player resolves its own copy as Start of Game, after the
    /// mulligans, and gets the client's player enchantment with the rule as it applies to that player. See
    /// remix/anomalies/inventory.md for the list and what each one does.
    /// </summary>
    public static class RunAnomalies
    {
        /// <summary>Every anomaly <see cref="Apply"/> accepts: Dalaran Heist's 18, then Tombs of Terror's 16.</summary>
        public static IReadOnlyList<string> All { get; } = DungeonRun.DalaranAnomalies.Ids.Concat(DungeonRun.TombsOfTerrorAnomalies.Ids).ToArray();

        /// <summary>Anomalies whose rule belongs to the run, not the match (Battle Scars: start with 100 Health and no healing
        /// between fights; Multiclassing: loot from any class). The match only shows them; the run applies the rule.</summary>
        public static IReadOnlyList<string> RunLevel { get; } = DungeonRun.TombsOfTerrorAnomalies.RunLevel;

        public static bool IsAnomaly(string cardId) => cardId != null && All.Contains(cardId, StringComparer.Ordinal);

        /// <summary>Adds the anomaly to both players' loadouts (<see cref="GameConfig.Player1Loadout"/> and
        /// <see cref="GameConfig.Player2Loadout"/>), keeping what they already hold. Call it before <c>new Game(config)</c>.
        /// Throws for a card that is not an anomaly.</summary>
        public static void Apply(GameConfig config, string anomalyId)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!IsAnomaly(anomalyId)) throw new ArgumentException("Not a run anomaly: " + anomalyId, nameof(anomalyId));
            config.Player1Loadout = With(config.Player1Loadout, anomalyId);
            config.Player2Loadout = With(config.Player2Loadout, anomalyId);
        }

        private static IReadOnlyList<string> With(IReadOnlyList<string> loadout, string id) =>
            (loadout ?? Array.Empty<string>()).Concat(new[] { id }).ToArray();

        internal static void Register(Action<int, string, Action<Card>> register)
        {
            DungeonRun.DalaranAnomalies.Apply(register);
            DungeonRun.TombsOfTerrorAnomalies.Apply(register);
        }
    }
}
