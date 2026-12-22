using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>Typed card modules keyed by dbfId, applied after legacy definitions are loaded.</summary>
    public static class EffectModules
    {
        private static readonly Dictionary<int, string> Modules = new Dictionary<int, string>();
        private static readonly IReadOnlyDictionary<int, string> Registry = new ReadOnlyDictionary<int, string>(Modules);
        public static IReadOnlyDictionary<int, string> ByDbfId { get { _ = Cards.Count; return Registry; } }
        // remix 9.21: the Monster Hunt cards whose upstream definition never loads, because the remix defines them first.
        private static readonly HashSet<string> RemixShadowed = new HashSet<string>(StringComparer.Ordinal);
        public static bool ShadowedByRemix(string id) { _ = Cards.Count; return id != null && RemixShadowed.Contains(id); }

        internal static void Apply(Dictionary<string, Card> cards)
        {
            void Register(int dbfId, string id, Action<Card> configure = null)
            {
                var card = cards[id];
                if (card.AssetId != dbfId) throw new InvalidOperationException("Effect module identity mismatch: " + id);
                configure?.Invoke(card);
                if (card.Dormant != null) Actions.DormantRules.Validate(card, cards);
                Modules.Add(dbfId, id);
            }
            Register(BuildABeast.DbfId, "ICC_828p", BuildABeast.Configure);

            ClassHeroes.Apply(Register);
            Adventures.DungeonRunCards.Apply(Register);
            // Remix: the remix implemented the Monster Hunt bosses, powers and a few treasures for its own run (DungeonRun/
            // MonsterHuntBosses, AdventureHeroPowers, MonsterHuntTreasures) before upstream added the adventure (#460). Where
            // both define a card (111 GILA_* ids), the remix's definition stays, so the remix's bosses play as before;
            // upstream's modules add only the cards the remix lacks.
            void RegisterUnlessRemix(int dbfId, string id, Action<Card> configure = null)
            {
                // remix 9.21: kept, so upstream's proofs of a card the remix replaces say so instead of failing (RemixShadowed).
                if (Modules.ContainsKey(dbfId)) { RemixShadowed.Add(id); return; }
                Register(dbfId, id, configure);
            }
            Adventures.MonsterHuntCards.Apply(RegisterUnlessRemix);
            Sets.Legacy.LegacyWildCards.Apply(Register);
            Sets.Legacy.LegacyLootCards.Apply(Register);

            Sets.LocationCards.Apply(Register);
            WildModules.Apply(Register);
            // Per-set registries also define the collectible stress corpus.
            void RegisterStandard(int dbfId, string id, Action<Card> configure)
            {
                Register(dbfId, id, configure);
                StandardSets.Record(cards[id]);
            }
            Sets.BECards.Apply(RegisterStandard);
            Sets.CataclysmCards.Apply(RegisterStandard);
            Sets.EmeraldDreamCards.Apply(RegisterStandard);
            Sets.EscapeFromVioletHoldCards.Apply(RegisterStandard);
            Sets.TheLostCityCards.Apply(RegisterStandard);
            Sets.TimeTravelCards.Apply(RegisterStandard);
            // Current CORE cards whose legacy originals are unscripted register like Standard set cards.
            Sets.CoreNeutralACards.Apply(RegisterStandard);
            Sets.CoreNeutralBCards.Apply(RegisterStandard);
            Sets.CorePriestPaladinCards.Apply(RegisterStandard);
            Sets.CoreMageWarriorShamanCards.Apply(RegisterStandard);
            Sets.CoreDemonHunterCards.Apply(RegisterStandard);
            Sets.CoreHunterRogueCards.Apply(RegisterStandard);
            Sets.CoreDruidWarlockCards.Apply(RegisterStandard);
            Sets.CoreDeathKnightCards.Apply(RegisterStandard);

            StandardCardAttribute.Apply(RegisterStandard);

            // Components retain their data and legacy dynamic-card composition, not empty replacement powers.
            foreach (var component in BuildABeast.Components) Register(component.Key, component.Value);
        }
    }
}
