using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.6: the lab (remix/ROADMAP.md, "Laboratorio con polvo arcano de la run"). Since 12/12 the run has one currency, its
// gold (the user: "sacar el dust, todo se mueve con oro"): the lab's prices are gold and disenchanting pays gold, at half the
// numbers the run's dust had (DustRate). The run's gold is the shop's (RunShop.cs), so a definition with "lab" needs "shop".
//
// The lab is part of the run's store: the same offer as the shop (RunRewardKind.Shop on screen; "lab" in a round's rewards
// opens it, alone or with the shop's tabs when the round has "shop" too), with three tabs of its own (RunShopTab.Craft,
// Disenchant, Duplicate). Each visit offers 3 cards per rarity of the class's pool (class or neutral) to craft, and any deck
// card to duplicate with its affixes. remix 8.43 (the user, 14/12: every visit action is unlimited while the gold lasts,
// except disenchanting, which pays): crafts and duplicates have no cap per visit (Crafts -1), one disenchant per visit.
// Pure model: no client or engine types.
public sealed class RunLabOptions
{
    // Cards to craft per visit and rarity; crafts and disenchants per visit (Unlimited: no cap, only the gold; remix 8.43 the
    // default for crafts).
    public const int Unlimited = -1;
    public int PerRarity = 3, Crafts = Unlimited, Disenchants = 1;
    public bool CraftsCapped => Crafts >= 0;
    // Balance (the user, 23/12: "como la herrería"): Duplicate offers this many cards of the deck, drawn at random; duplicating one
    // deals others. 0: every card that can be copied.
    public int Offer;
    public bool Deals(RunShopTab tab) => Offer > 0 && tab == RunShopTab.Duplicate;
    // Prices in the run's gold: crafting a card by rarity (duplicating a card costs its craft price, remix 8.15, and once more for each earlier copy, 8.94); what
    // disenchanting pays by rarity, plus Affix for each affix the card held; Tier: an affix by tier (read, no price uses it
    // since 8.15). The dust numbers halved (DustRate), so a lab visit costs what it did against the run's income.
    public IReadOnlyDictionary<string, int> Craft = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "COMMON", 5 }, { "RARE", 10 }, { "EPIC", 20 }, { "LEGENDARY", 40 } };
    public IReadOnlyDictionary<string, int> Disenchant = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "COMMON", 2 }, { "RARE", 3 }, { "EPIC", 6 }, { "LEGENDARY", 13 } };
    public IReadOnlyDictionary<string, int> Tier = new Dictionary<string, int>(StringComparer.Ordinal) {
        { "common", 3 }, { "rare", 4 }, { "epic", 6 }, { "legendary", 10 }, { "mythic", 15 } };
    public int Affix = 1;

    // The run's dust (remix 8.6 to 12/12) in gold: 2 dust are 1 gold, rounded up. A save from before holds dust and lab
    // prices in dust; RunRemixState.DropDust reads them with this.
    public const int DustRate = 2;
    public static int GoldForDust(int dust) => dust <= 0 ? 0 : (dust + DustRate - 1) / DustRate;
    // Affixes a crafted card comes with, rolled as the library's (8.27, the user's rule: crafts are not plain).
    public int CraftAffixes = 1;

    // The rarities the lab crafts, in page order (one rarity per page with PerRarity 3).
    public static readonly string[] Rarities = { "COMMON", "RARE", "EPIC", "LEGENDARY" };

    // FREE (a basic card) counts as COMMON; an unknown rarity too.
    public static string RarityKey(string rarity) => rarity == null || rarity == "FREE" || Array.IndexOf(Rarities, rarity) < 0 ? "COMMON" : rarity;

    public int CraftPrice(string rarity) => Price(Craft, RarityKey(rarity));
    public int DisenchantValue(string rarity, int affixes) => Price(Disenchant, RarityKey(rarity)) + Affix * Math.Max(0, affixes);
    public int TierPrice(string tier) => tier != null && Tier.TryGetValue(tier, out int price) ? price : Price(Tier, "common");

    private static int Price(IReadOnlyDictionary<string, int> table, string key) => table.TryGetValue(key, out int price) ? price : 0;

    internal static RunLabOptions Parse(IDictionary<string, object> row)
    {
        var lab = new RunLabOptions();
        // remix 12/12: the run has no dust; a variant written before (its "dust" block, prices in dust) is made again.
        if (row.ContainsKey("dust"))
            throw new InvalidDataException("lab: \"dust\" is gone (the run pays and earns gold only since 12/12); make the variant again with remix/tools/make_remix.py");
        string unknown = row.Keys.FirstOrDefault(k => k != "stock" && k != "prices");
        if (unknown != null) throw new InvalidDataException("lab: unknown key \"" + unknown + "\"");
        if (row.TryGetValue("stock", out object stock) && stock != null)
        {
            var s = NpcWorldJson.Object(stock);
            lab.PerRarity = Read(s, "perRarity", lab.PerRarity, 0, 6, "lab.stock");
            lab.Crafts = Read(s, "crafts", lab.Crafts, Unlimited, 10, "lab.stock");
            lab.Disenchants = Read(s, "disenchants", lab.Disenchants, 0, 10, "lab.stock");
            lab.Offer = Read(s, "offer", lab.Offer, 0, RunShopPages.PerPage, "lab.stock");
        }
        if (row.TryGetValue("prices", out object prices) && prices != null)
        {
            var p = NpcWorldJson.Object(prices);
            lab.Craft = Table(p, "craft", lab.Craft);
            lab.Disenchant = Table(p, "disenchant", lab.Disenchant);
            lab.Tier = Table(p, "tier", lab.Tier);
            lab.Affix = Read(p, "affix", lab.Affix, 0, 10000, "lab.prices");
        }
        return lab;
    }

    private static int Read(IDictionary<string, object> row, string key, int fallback, int min, int max, string what)
    {
        int value = NpcWorldJson.Integer(row, key, fallback);
        if (value < min || value > max) throw new InvalidDataException(what + "." + key + " must be " + min + ".." + max + ": " + value);
        return value;
    }

    private static IReadOnlyDictionary<string, int> Table(IDictionary<string, object> row, string key, IReadOnlyDictionary<string, int> fallback)
    {
        if (!row.TryGetValue(key, out object value) || value == null) return fallback;
        var table = fallback.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var pair in NpcWorldJson.Object(value))
        {
            int price = Convert.ToInt32(pair.Value, System.Globalization.CultureInfo.InvariantCulture);
            if (price < 0 || price > 10000) throw new InvalidDataException("lab.prices." + key + "." + pair.Key + " must be 0..10000: " + price);
            table[pair.Key] = price;
        }
        return table;
    }
}
