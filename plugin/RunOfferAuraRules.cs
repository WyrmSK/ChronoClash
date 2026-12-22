using System;
using System.Collections.Generic;
using System.Linq;

// Which aura each option of a run offer shows behind its card on the Dungeon Run treasure screen. NativeRunOfferAuras draws
// it with the client's own rarity bursts, by the offered card's rarity (the Arena draft's legendary burst for a legendary card). Client-free and
// engine-free, so native-bindings-logic tests it.
internal static class RunOfferAuraRules
{
    // Every option of a card removal: the chosen card leaves the deck.
    internal const string Remove = "remove";

    // The affix tiers, lowest first (RunAffixRules; RunAffixDisplay.TierColor gives their colours).
    private static readonly string[] Tiers = { "common", "rare", "epic", RunRemixScreen.Legendary, RunRemixScreen.Mythic };

    // A card's rarity (TAG_RARITY: 1 common, 2 free, 3 rare, 4 epic, 5 legendary) as an aura tier; null for none. The aura
    // follows the card's rarity, not its affix's tier (remix.8.3.1).
    internal static string RarityTier(int rarity)
    {
        switch (rarity)
        {
            case 1: case 2: return "common";
            case 3: return "rare";
            case 4: return "epic";
            case 5: return RunRemixScreen.Legendary;
            default: return null;
        }
    }

    // A tier's place among the tiers; -1 for none or an unknown one.
    internal static int Rank(string tier) => tier == null ? -1 : Array.IndexOf(Tiers, tier);

    // The highest known tier of `tiers` (nulls and unknown tiers are skipped), or null.
    internal static string Highest(IEnumerable<string> tiers) =>
        (tiers ?? Enumerable.Empty<string>()).Where(t => Rank(t) >= 0).OrderByDescending(Rank).FirstOrDefault();

    // remix 8.43 (the user, 13/12: "al pasar de página las cartas deben aparecer de una"): a visit's page that a tab, a page
    // arrow, a rarity or a deck row turned to shows its cards at once, with no intro and no aura. The first page of a visit
    // keeps the client's intro and the auras (8.39: the user wanted them back; 8.37 had cut them on every page). turnedAgo: the
    // seconds since the visit's last turn (negative: none).
    internal const float TurnWindow = 3f;
    internal static bool PlainIntro(string kind, float turnedAgo) => kind == "Shop" && turnedAgo >= 0f && turnedAgo < TurnWindow;

    // An option's aura. kind: the offer's RunRewardKind by name; tiers: the tiers of the affixes its cards rolled (null for a
    // card without one); shown: the tiers that get an aura. A card removal marks every option; any other offer (a visit's
    // cards too, remix 8.39) marks an option with its highest tier when that tier is shown (a lower tier of the same option
    // does not stand in). Null: none.
    internal static string AuraOf(string kind, IEnumerable<string> tiers, ICollection<string> shown)
    {
        if (kind == "CardRemove") return Remove;
        string top = Highest(tiers);
        return top != null && shown != null && shown.Contains(top) ? top : null;
    }

    // remix 8.44: a relic offer's aura (a passive or active treasure, a boss relic): the relic's run rarity (RunRelicRules),
    // every rarity shown (common white, rare blue, epic purple, legendary gold). Null for other offers or a relic without one.
    internal static string RelicAura(string kind, IEnumerable<string> rarities)
    {
        if (kind != "PassiveTreasure" && kind != "ActiveTreasure" && kind != "BossRelic") return null;
        string top = Highest(rarities);
        return top == RunRemixScreen.Mythic ? null : top;
    }

    // remix 9.8 (the user: the cards "appear out of nowhere"): an offered card or power comes in under its burst. For CoverSeconds only
    // the burst shows; then the card is there, growing to its size over GrowSeconds. EntrySize: its size against the full one, `since`
    // seconds after the intro began; 0 while it is not shown yet.
    internal const float CoverSeconds = 0.12f, GrowSeconds = 0.24f;
    private const float EntryFrom = 0.7f, EntryOver = 1.4f;
    internal static float EntrySize(float since)
    {
        if (since < CoverSeconds) return 0f;
        float left = 1f - (since - CoverSeconds) / GrowSeconds;
        if (left <= 0f) return 1f;
        // Out past the full size and back, a little.
        float way = 1f - left * left * ((EntryOver + 1f) * left - EntryOver);
        return EntryFrom + (1f - EntryFrom) * way;
    }

    // Which of the offer's options (each its card ids) an option slot on screen shows: the slot's own index when that
    // option holds the slot's card (or the card is unknown), else the first option that leads with the card, else the
    // index when it is in range. -1 when nothing fits.
    internal static int OptionIndex(IList<IList<string>> options, int index, string card)
    {
        if (options == null || options.Count == 0) return -1;
        bool inRange = index >= 0 && index < options.Count;
        if (inRange && (string.IsNullOrEmpty(card) || (options[index]?.Contains(card) ?? false))) return index;
        if (!string.IsNullOrEmpty(card))
            for (int i = 0; i < options.Count; i++)
                if (options[i] != null && options[i].Count > 0 && options[i][0] == card) return i;
        return inRange ? index : -1;
    }
}
