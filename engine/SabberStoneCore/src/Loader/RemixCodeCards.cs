using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Loader
{
    // Cards the remix defines in code: client cards with no row in the facts file (Duels' PVPDR passive treasures and their
    // enchantments). Each carries the client's card id, so the client draws its own art and text; a synthetic AssetId in the
    // remix's reserved range, because the engine never holds the client's number (the plugin asks the client for it where it
    // needs one, NativeRunModes.Dbf); and only tags the remix chooses: the card type, cost 0 and the class. No name, no text,
    // no other client value. The step is additive and runs after the facts file and the client overlay, before the effect
    // modules (which script these cards like any other, by this AssetId).
    public static class RemixCodeCards
    {
        // Far above any client card number. Append only: an id keeps its number for good.
        public const int FirstAssetId = 900_000_000;

        private static readonly (string Id, CardType Type)[] Definitions = {
            // Duels passive treasures (remix/treasures/passives-inventory.md, "Duels"), each with its player enchantment, then its other enchantments.
            ("PVPDR_SCH_Passive11", CardType.SPELL), ("PVPDR_SCH_Passive11e1", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive11e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive39", CardType.SPELL), ("PVPDR_SCH_Passive39e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive39e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive23", CardType.SPELL), ("PVPDR_SCH_Passive23e", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive14", CardType.SPELL), ("PVPDR_SCH_Passive14e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive04", CardType.SPELL), ("PVPDR_AV_Passive04e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive04e2", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive23", CardType.SPELL), ("PVPDR_AV_Passive23e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive30", CardType.SPELL), ("PVPDR_AV_Passive30e1", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive_03", CardType.SPELL), ("PVPDR_SW_Passive_03e1", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive_03e2", CardType.ENCHANTMENT), ("PVPDR_SW_Passive_03e3", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive_04", CardType.SPELL), ("PVPDR_SW_Passive_04e1", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive_04e2", CardType.ENCHANTMENT), ("PVPDR_SW_Passive_04e3", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive11", CardType.SPELL), ("PVPDR_BAR_Passive11e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive11e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive06", CardType.SPELL), ("PVPDR_BAR_Passive06e1", CardType.ENCHANTMENT),
            ("PVPDR_REV_Passive2", CardType.SPELL), ("PVPDR_REV_Passive2e", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive19", CardType.SPELL), ("PVPDR_SCH_Passive19e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive19e2", CardType.ENCHANTMENT),
            ("PVPDR_TSC_Passive5", CardType.SPELL), ("PVPDR_TSC_Passive5e1", CardType.ENCHANTMENT),
            // Second batch (DuelsPassives.SecondBatch.cs): the easy variants, auras and triggers, and spell schools.
            ("PVPDR_SCH_Passive17", CardType.SPELL), ("PVPDR_SCH_Passive17e", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive10", CardType.SPELL), ("PVPDR_SCH_Passive10e", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive07", CardType.SPELL), ("PVPDR_SCH_Passive07e1", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive07e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive09", CardType.SPELL),
            ("PVPDR_SW_Passive20", CardType.SPELL), ("PVPDR_SW_Passive20e", CardType.ENCHANTMENT),
            ("PVPDR_DMF_Passive02", CardType.SPELL), ("PVPDR_DMF_Passive02e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive03", CardType.SPELL), ("PVPDR_AV_Passive03e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive03e2", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive27", CardType.SPELL), ("PVPDR_AV_Passive27e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive27e2", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive34", CardType.SPELL), ("PVPDR_AV_Passive34e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive34e2", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive37", CardType.SPELL),
            ("PVPDR_SCH_Passive05", CardType.SPELL), ("PVPDR_SCH_Passive05e1", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive08", CardType.SPELL),
            ("PVPDR_SCH_Passive12", CardType.SPELL), ("PVPDR_SCH_Passive12e1", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive12e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive18", CardType.SPELL), ("PVPDR_SCH_Passive18e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive18e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive20", CardType.SPELL), ("PVPDR_SCH_Passive20e", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive21", CardType.SPELL), ("PVPDR_SCH_Passive21e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive21e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive32", CardType.SPELL), ("PVPDR_SCH_Passive32e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive32e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive34", CardType.SPELL), ("PVPDR_SCH_Passive34e", CardType.ENCHANTMENT), ("PVPDR_SCH_Passive34e2", CardType.ENCHANTMENT),
            ("PVPDR_SCH_Passive36", CardType.SPELL), ("PVPDR_SCH_Passive36e", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive01", CardType.SPELL), ("PVPDR_BAR_Passive01e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive01e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive02", CardType.SPELL), ("PVPDR_BAR_Passive02e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive03", CardType.SPELL), ("PVPDR_BAR_Passive03e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive05", CardType.SPELL), ("PVPDR_BAR_Passive05e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive09", CardType.SPELL), ("PVPDR_BAR_Passive09e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive09e2", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive21", CardType.SPELL), ("PVPDR_SW_Passive21e", CardType.ENCHANTMENT), ("PVPDR_SW_Passive21e2", CardType.ENCHANTMENT),
            ("PVPDR_SW_Passive_02", CardType.SPELL), ("PVPDR_SW_Passive_02e1", CardType.ENCHANTMENT), ("PVPDR_SW_Passive_02e2", CardType.ENCHANTMENT),
            ("PVPDR_DMF_Passive01", CardType.SPELL), ("PVPDR_DMF_Passive01e1", CardType.ENCHANTMENT),
            ("PVPDR_TSC_Passive2", CardType.SPELL), ("PVPDR_TSC_Passive2e1", CardType.ENCHANTMENT),
            ("PVPDR_TSC_Passive4", CardType.SPELL), ("PVPDR_TSC_Passive4e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive19", CardType.SPELL), ("PVPDR_AV_Passive19e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive13", CardType.SPELL), ("PVPDR_AV_Passive13e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive16", CardType.SPELL), ("PVPDR_AV_Passive16e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive20", CardType.SPELL), ("PVPDR_AV_Passive20e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive20e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive14", CardType.SPELL), ("PVPDR_BAR_Passive14e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive15", CardType.SPELL), ("PVPDR_BAR_Passive15e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive16", CardType.SPELL), ("PVPDR_BAR_Passive16e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive16e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive17", CardType.SPELL), ("PVPDR_BAR_Passive17e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive18", CardType.SPELL), ("PVPDR_BAR_Passive18e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive18e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive19", CardType.SPELL), ("PVPDR_BAR_Passive19e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive22", CardType.SPELL), ("PVPDR_BAR_Passive22e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive23", CardType.SPELL), ("PVPDR_BAR_Passive23e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive24", CardType.SPELL), ("PVPDR_BAR_Passive24e1", CardType.ENCHANTMENT), ("PVPDR_BAR_Passive24e2", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive25", CardType.SPELL), ("PVPDR_BAR_Passive25e1", CardType.ENCHANTMENT),
            ("PVPDR_BAR_Passive27", CardType.SPELL), ("PVPDR_BAR_Passive27e1", CardType.ENCHANTMENT),
            // The faces of the remix 8.57 relics (RemixRelics857.cs), each with its player enchantment.
            ("PVPDR_AV_Neutralt8", CardType.SPELL), ("PVPDR_AV_Neutralp5e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive31", CardType.SPELL), ("PVPDR_AV_Passive31e1", CardType.ENCHANTMENT),
            ("PVPDR_REV_Passive4", CardType.SPELL), ("PVPDR_REV_Passive4e", CardType.ENCHANTMENT),
            ("PVPDR_TSC_Passive3", CardType.SPELL), ("PVPDR_TSC_Passive3e1", CardType.ENCHANTMENT),
            // remix 8.88, Radiant Aegis (RemixRelics888.cs).
            ("PVPDR_BAR_Passive04", CardType.SPELL), ("PVPDR_BAR_Passive04e1", CardType.ENCHANTMENT),
            // remix 9.00, the faces of the Mage relics of 8.99 (RemixRelics899.cs).
            ("PVPDR_SCH_Passive06", CardType.SPELL), ("PVPDR_BAR_Passive20", CardType.SPELL), ("PVPDR_SCH_Passive28", CardType.SPELL),
            // remix 9.2, the Druid relics Jade Reflection and Ancient Bark (RemixRelics902.cs), and Overtime's enchantment.
            ("PVPDR_AV_Passive35", CardType.SPELL), ("PVPDR_AV_Passive35e1", CardType.ENCHANTMENT),
            ("PVPDR_AV_Passive08", CardType.SPELL), ("PVPDR_AV_Passive08e1", CardType.ENCHANTMENT), ("PVPDR_AV_Passive21e1", CardType.ENCHANTMENT),
        };

        private static readonly Dictionary<string, int> ByIdMap =
            Definitions.Select((d, i) => (d.Id, AssetId: FirstAssetId + i)).ToDictionary(d => d.Id, d => d.AssetId, StringComparer.Ordinal);

        /// <summary>The code-defined card ids, in definition order.</summary>
        public static IReadOnlyList<string> Ids { get; } = Definitions.Select(d => d.Id).ToArray();

        public static bool IsCodeCard(string id) => id != null && ByIdMap.ContainsKey(id);

        public static bool IsCodeAssetId(int assetId) => assetId >= FirstAssetId && assetId < FirstAssetId + Definitions.Length;

        /// <summary>The synthetic AssetId of a code-defined card.</summary>
        public static int AssetId(string id) => ByIdMap[id];

        internal static Card[] AddTo(Card[] cards)
        {
            var ids = new HashSet<string>(cards.Select(c => c.Id), StringComparer.Ordinal);
            if (cards.Any(c => IsCodeAssetId(c.AssetId)))
                throw new InvalidOperationException("A facts card uses the remix code-card AssetId range.");
            var added = new List<Card>(cards.Length + Definitions.Length);
            added.AddRange(cards);
            foreach (var (id, type) in Definitions)
            {
                if (!ids.Add(id)) throw new InvalidOperationException("Code card " + id + " already has a facts row.");
                var card = new Card(id, ByIdMap[id],
                    new[] { new Tag(GameTag.CARDTYPE, (int)type), new Tag(GameTag.CLASS, (int)CardClass.NEUTRAL) },
                    new Dictionary<PlayReq, int>(), Array.Empty<string>(), Array.Empty<Tag>());
                card.Tags[GameTag.COST] = 0;
                added.Add(card);
            }
            return added.ToArray();
        }
    }
}
