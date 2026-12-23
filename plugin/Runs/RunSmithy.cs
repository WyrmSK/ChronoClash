using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

// remix 8.19 (remix/ROADMAP.md, "Herrería" and "Campamento"): two visits of the run map, each the run's store (the shop offer,
// RunRewardKind.Shop on screen, the 8.14 screens) with tabs of its own, as the lab's; RunEngineSmithy.cs has the rules. A run
// started on the map with the definition's "smithy" or "camp" block has their nodes (RunRemixState.Smithy, Camp). Pure model:
// no client or engine types.
//
// The smithy: three jobs, each on one copy of a deck card, paid in the run's gold; remix 8.43: each as often as the gold allows
// in a visit (a copy still takes each mark once, and is gilded once):
// - Golden: the copy becomes golden (its affixes in their "+" version); with fewer than GoldenAffixes affixes it rolls more,
//   by the affix rules (RunAffixRules.Roll, the no-repeat rule). The option shows the copy as it will be.
// - Innate: the copy takes the mark "innate": the match deals it in the opening hand (SabberStoneCore Game.InnateOpening). No
//   cap in the deck: with more innate cards than the hand's slots (3 going first, 4 going second), the ones dealt are drawn at
//   random among them and the rest wait on top of the deck (remix 9.12); one sent back in the mulligan goes to a random place of it, as any card.
// - Lighten: every copy of the card in the deck (remix 8.78, the user; before, one) takes the mark "lightened": it costs (1) less (the engine's affix, shown as the cost affixes are).
//   remix 8.54 (the user): again and again while the copy costs (1) or more. The copy lists the mark once per lightening, as it
//   lists a number affix held twice, so the list is the counter (RunCopies.Lightened; a save from before holds it once: 1), and
//   each earlier one on that copy adds LightenStep to its price.
// remix 8.56 (the user: the camp left the map and its discount came here): the Hero Power costs (1) less for the rest of the run, on no
// card, until one more would take it below (1).
// The marks are affixes of the copy (RunCopy.Affixes), so the save, the screens, the match and the triple merge carry them;
// they never count toward the affix cap (RunAffixRules.Allowed) and no pool lists them, so only the smithy gives them.
//
// The camp: one choice, then the visit ends: a copy of a deck card leaves the deck (free, as the card removal reward), or the
// hero power is upgraded (RunCampOptions.Upgrade), or (remix 8.37) the Hero Power costs (1) less for the rest of the run
// (RunRemixState.HeroPowerDiscount). The discount is offered at every camp while the power would still cost (1) or more with
// one more: it never goes below (1) (RunEngine.CampDiscountOffered). No healing (the user, nodos 8.19).
public static class RunPlaces
{
    public const string Smithy = "smithy", Camp = "camp";
    public const string Innate = "innate", Lightened = "lightened";
    public static readonly IReadOnlyList<string> Marks = new[] { Innate, Lightened };
    public static readonly IReadOnlyList<RunShopTab> SmithyTabs = new[] { RunShopTab.Golden, RunShopTab.Innate, RunShopTab.Lighten, RunShopTab.CampDiscount };
    public static readonly IReadOnlyList<RunShopTab> CampTabs = new[] { RunShopTab.CampRemove, RunShopTab.CampPower, RunShopTab.CampDiscount };

    public static bool IsMark(string affix) => affix == Innate || affix == Lightened;

    // The tab's bit in RunShopState.Jobs: set once the visit did that job.
    public static int Bit(RunShopTab tab) => 1 << ((int)tab - (int)RunShopTab.Golden);

    public static bool Done(RunShopState shop, RunShopTab tab) => shop != null && (shop.Jobs & Bit(tab)) != 0;

    // The tabs of a place ("smithy" or "camp"); none for anything else.
    public static IReadOnlyList<RunShopTab> TabsOf(string place) =>
        place == Smithy ? SmithyTabs : place == Camp ? CampTabs : (IReadOnlyList<RunShopTab>)new RunShopTab[0];
}

// remix 8.37: an optional card answer (like IRunCardRarity): the Hero Power a hero card comes with, or null for an unknown card.
// The camp's discount reads its cost (IRunAffixCards.CostOf); without it the hero's own power is taken to cost (2), a basic one's.
public interface IRunHeroPowers
{
    string HeroPowerOf(string heroCardId);
}

// One smithy job's price: Price in Currency, or by the card's rarity when Rarity lists it (RunLabOptions.RarityKey).
public sealed class RunSmithyJob
{
    public string Currency = RunCurrency.Gold;
    public int Price;
    public IReadOnlyDictionary<string, int> Rarity = new Dictionary<string, int>(StringComparer.Ordinal);

    public int PriceOf(string rarity) => Rarity.TryGetValue(RunLabOptions.RarityKey(rarity), out int price) ? price : Price;

    internal static RunSmithyJob Parse(IDictionary<string, object> row, RunSmithyJob fallback, string what)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "currency" && k != "price" && k != "rarity");
        if (unknown != null) throw new InvalidDataException(what + ": unknown key \"" + unknown + "\"");
        var job = new RunSmithyJob { Currency = fallback.Currency, Price = fallback.Price, Rarity = fallback.Rarity };
        if (row.TryGetValue("currency", out object currency) && currency != null)
        {
            job.Currency = NpcWorldJson.Text(row, "currency");
            // remix 12/12: the run has no dust (RunLab.cs); a variant written before is made again.
            if (job.Currency != RunCurrency.Gold)
                throw new InvalidDataException(what + ".currency must be \"gold\" (the run has no dust since 12/12): " + job.Currency);
        }
        job.Price = NpcWorldJson.Integer(row, "price", job.Price);
        if (job.Price < 0 || job.Price > 10000) throw new InvalidDataException(what + ".price must be 0..10000: " + job.Price);
        if (row.TryGetValue("rarity", out object rarity) && rarity != null)
        {
            var table = new Dictionary<string, int>(StringComparer.Ordinal);
            foreach (var pair in NpcWorldJson.Object(rarity))
            {
                if (Array.IndexOf(RunLabOptions.Rarities, pair.Key) < 0) throw new InvalidDataException(what + ".rarity: unknown rarity " + pair.Key);
                int price = Convert.ToInt32(pair.Value, System.Globalization.CultureInfo.InvariantCulture);
                if (price < 0 || price > 10000) throw new InvalidDataException(what + ".rarity." + pair.Key + " must be 0..10000: " + price);
                table[pair.Key] = price;
            }
            job.Rarity = table;
        }
        return job;
    }
}

// "smithy": { "golden": { "currency", "price", "rarity": { RARITY: price } }, "innate": {...}, "lighten": {...}, "discount": {...},
// "goldenAffixes": 3 }. Every number has a default, so "smithy": {} is a working smithy; remix/tools/smithy.py writes them.
// Defaults measured with the simulator (sim/RunSim, remix/tools/smithy.py says how).
public sealed class RunSmithyOptions
{
    // Golden was paid in the run's dust until 12/12 (25/30/40/50 by rarity): the same in gold at RunLabOptions.DustRate.
    public RunSmithyJob Golden = new RunSmithyJob { Currency = RunCurrency.Gold, Price = 15,
        Rarity = new Dictionary<string, int>(StringComparer.Ordinal) { { "COMMON", 13 }, { "RARE", 15 }, { "EPIC", 20 }, { "LEGENDARY", 25 } } };
    public RunSmithyJob Innate = new RunSmithyJob { Currency = RunCurrency.Gold, Price = 10 };
    public RunSmithyJob Lighten = new RunSmithyJob { Currency = RunCurrency.Gold, Price = 12 };
    // remix 8.56: the Hero Power costs (1) less for the rest of the run (RunRemixState.HeroPowerDiscount, as the camp gave it).
    public RunSmithyJob Discount = new RunSmithyJob { Currency = RunCurrency.Gold, Price = 15 };
    // remix 8.54 (the user): what each earlier Lighten on the same copy adds to its next one; another card starts at the price above.
    public const int LightenStep = 3;
    // The affixes (marks aside) a copy made golden reaches, rolling the missing ones.
    public int GoldenAffixes = 3;
    // Balance (the user, 22/12): Innate and Lighten offer this many cards of the deck, drawn at random; doing the job deals others.
    // 0: every card that can take it.
    public int Offer;
    public bool Deals(RunShopTab tab) => Offer > 0 && (tab == RunShopTab.Innate || tab == RunShopTab.Lighten);

    public RunSmithyJob Job(RunShopTab tab) => tab == RunShopTab.Golden ? Golden : tab == RunShopTab.Innate ? Innate : tab == RunShopTab.Lighten ? Lighten
        : tab == RunShopTab.CampDiscount ? Discount : null;

    // shop: the definition has the shop (the run's gold); without it no job could ever be paid.
    internal static RunSmithyOptions Parse(IDictionary<string, object> row, bool shop)
    {
        var smithy = new RunSmithyOptions();
        string unknown = row.Keys.FirstOrDefault(k => k != "golden" && k != "innate" && k != "lighten" && k != "discount" && k != "goldenAffixes" && k != "offer");
        if (unknown != null) throw new InvalidDataException("smithy: unknown key \"" + unknown + "\"");
        RunSmithyJob Read(string key, RunSmithyJob fallback) =>
            row.TryGetValue(key, out object value) && value != null ? RunSmithyJob.Parse(NpcWorldJson.Object(value), fallback, "smithy." + key) : fallback;
        smithy.Golden = Read("golden", smithy.Golden);
        smithy.Innate = Read("innate", smithy.Innate);
        smithy.Lighten = Read("lighten", smithy.Lighten);
        smithy.Discount = Read("discount", smithy.Discount);
        smithy.GoldenAffixes = NpcWorldJson.Integer(row, "goldenAffixes", smithy.GoldenAffixes);
        smithy.Offer = row.ContainsKey("offer") ? RunRemixOptions.Int(row, "offer", 0, RunShopPages.PerPage, "smithy") : 0;
        if (smithy.GoldenAffixes < 0 || smithy.GoldenAffixes > 10) throw new InvalidDataException("smithy.goldenAffixes must be 0..10: " + smithy.GoldenAffixes);
        void Paid(string key, RunSmithyJob job)
        {
            if (!shop) throw new InvalidDataException("smithy." + key + " is paid in gold, but the definition has no \"shop\" block (the run's gold).");
        }
        Paid("golden", smithy.Golden);
        Paid("innate", smithy.Innate);
        Paid("lighten", smithy.Lighten);
        Paid("discount", smithy.Discount);
        return smithy;
    }
}

// "camp": { "remove": true, "heroPower": true, "discount": true, "upgrades": { CLASS: hero power id } }. Defaults: every choice
// (remix 8.37: "discount", the Hero Power costs (1) less, any power; see RunPlaces), and each class's
// basic hero power upgrades to its Justicar Trueheart form (AT_132_*: Dagger Mastery to Poisoned Daggers, Fireblast to
// Fireblast Rank 2...). Why that upgrade: the AT_132 powers are the client's own upgraded basic powers, the engine plays them,
// and the run already serves a chosen power through RunRemixState.HeroPower (the match's Player1HeroPowerCard, the portrait), so
// the upgrade needs no new engine rule and no new screen. The remix's other powers (DALA, ULDA, ICC, and the AT_132 ones) have
// no upgraded form in the client: on a run that plays one, the camp offers no upgrade.
public sealed class RunCampOptions
{
    public bool Remove = true, HeroPower = true, Discount = true;
    public IReadOnlyDictionary<string, string> Upgrades = DefaultUpgrades;

    public static readonly IReadOnlyDictionary<string, string> DefaultUpgrades = new Dictionary<string, string>(StringComparer.Ordinal) {
        { "DRUID", "AT_132_DRUID" }, { "HUNTER", "AT_132_HUNTER" }, { "MAGE", "AT_132_MAGE" }, { "PALADIN", "AT_132_PALADIN" },
        { "PRIEST", "AT_132_PRIEST" }, { "ROGUE", "AT_132_ROGUE" }, { "SHAMAN", "AT_132_SHAMAN" }, { "WARLOCK", "AT_132_WARLOCK" },
        { "WARRIOR", "AT_132_WARRIOR" }, { "DEMONHUNTER", "HERO_10bp2" }, { "DEATHKNIGHT", "HERO_11bp2" } };

    // The power the run's hero power upgrades to, or null: only the class's basic power upgrades (heroPower: the run's chosen
    // power, RunRemixState.HeroPower; null is the hero's own, the basic one).
    public string Upgrade(string cls, string heroPower) =>
        HeroPower && heroPower == null && cls != null && Upgrades.TryGetValue(cls, out string up) ? up : null;

    internal static RunCampOptions Parse(IDictionary<string, object> row)
    {
        string unknown = row.Keys.FirstOrDefault(k => k != "remove" && k != "heroPower" && k != "discount" && k != "upgrades");
        if (unknown != null) throw new InvalidDataException("camp: unknown key \"" + unknown + "\"");
        var camp = new RunCampOptions { Remove = NpcWorldJson.Boolean(row, "remove", true), HeroPower = NpcWorldJson.Boolean(row, "heroPower", true),
            Discount = NpcWorldJson.Boolean(row, "discount", true) };
        if (row.TryGetValue("upgrades", out object upgrades) && upgrades != null)
        {
            var table = NpcWorldJson.Object(upgrades);
            string bad = table.Keys.FirstOrDefault(k => !RunDefinition.KnownClasses.Contains(k));
            if (bad != null) throw new InvalidDataException("camp.upgrades: unknown class " + bad);
            camp.Upgrades = table.ToDictionary(p => p.Key, p => NpcWorldJson.Text(table, p.Key), StringComparer.Ordinal);
        }
        if (!camp.Remove && !camp.HeroPower && !camp.Discount)
            throw new InvalidDataException("camp: \"remove\", \"heroPower\" and \"discount\" are all off; the camp would offer nothing.");
        return camp;
    }
}
