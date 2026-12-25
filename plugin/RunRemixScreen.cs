using System;
using System.Collections.Generic;
using System.Linq;

// remix.8 on the client's own Dungeon Run screen and cards (remix/spikes/client-card-overrides.md, "remix.8"). Client-free
// and engine-free, so native-bindings-logic tests it; NativeRunRemixUI applies it to the client.
//
// - The run's hero power and anomaly go to the display through the client's own save subkeys: DUNGEON_CRAWL_HERO_POWER
//   (the hero power next to the portrait, as Dalaran Heist shows its chosen power) and DUNGEON_CRAWL_IS_ANOMALY_MODE with
//   DUNGEON_CRAWL_CURRENT_ANOMALY_MODE_CARD (the anomaly card at the top of the deck list, as in Dalaran Heist).
// - An offer with fewer than three options (Ascension 6) moves its options to the middle of the three slots and
//   hides the slots left over, instead of an empty crate or a stale card.
// - Ascension: the level a new run starts at cycles through the unlocked ones.
// - Legendary and mythic affixes: the card's Signature or Diamond look where the client has one for that card, and the
//   tier's name in front of the affix's line everywhere (RunAffixDisplay). A triple-merge golden copy stays golden.
// - Each offer kind's title on the treasure screen, which offers the plugin chooses itself (nothing joins the deck as a new
//   card), and the archetypes an offered card shares with the run deck ("Taunt (5), Beast (3)").
internal static class RunRemixScreen
{
    internal const int HeroPowerSubkey = 376, IsAnomalyModeSubkey = 377, AnomalyCardSubkey = 243;

    // Premium values (TAG_PREMIUM) and the quality flags a card has when the client holds that look for it.
    internal const int Normal = 0, Golden = 1, Diamond = 2, Signature = 3;
    internal const int HasDiamondQuality = 1932, HasSignatureQuality = 2589;

    internal const string Legendary = "legendary", Mythic = "mythic";

    // The three subkeys, always all three (an empty value clears what an earlier serve showed). heroPower: the run's
    // power (its own or the class's), null for none; anomaly: the run's current anomaly, null for none. Only an active run
    // shows them.
    internal static IEnumerable<KeyValuePair<int, long[]>> SaveValues(bool active, string heroPower, string anomaly, Func<string, int> dbf)
    {
        long[] One(string id)
        {
            if (!active || string.IsNullOrEmpty(id)) return new long[0];
            int value = dbf(id);
            return value > 0 ? new long[] { value } : new long[0];
        }
        long[] card = One(anomaly);
        yield return new KeyValuePair<int, long[]>(HeroPowerSubkey, One(heroPower));
        yield return new KeyValuePair<int, long[]>(IsAnomalyModeSubkey, new long[] { card.Length > 0 ? 1 : 0 });
        yield return new KeyValuePair<int, long[]>(AnomalyCardSubkey, card);
    }

    // Where each of the three option slots goes when `shown` options are on screen: a position on the slot line (0, 1 and 2
    // are the client's own three places; 0.5 is halfway between the first two) or -1 for a slot to hide. Three or more (or
    // none: nothing to arrange) keeps the client's own layout.
    internal static float[] OfferSlots(int shown)
    {
        switch (shown)
        {
            case 1: return new[] { 1f, -1f, -1f };
            case 2: return new[] { 0.5f, 1.5f, -1f };
            default: return new[] { 0f, 1f, 2f };
        }
    }

    // How many of a loot offer's three bundles hold cards (the client gets [title, cards...] per slot; an empty slot has none).
    internal static int LootShown(params IList<long>[] slots) => slots.Count(s => s != null && s.Count > 1);

    // The level after `current` on the Ascension button: the next unlocked one, back to 0 after the highest.
    internal static int NextAscension(int current, int unlocked) => unlocked <= 0 || current >= unlocked || current < 0 ? 0 : current + 1;

    internal static string AscensionLabel(int level, string locale) =>
        PluginText.IsChinese(locale) ? PluginText.Get(locale, "run.remix.ascension.label", "Ascension {0}", Math.Max(0, level))
        : (IsSpanish(locale) ? "Ascensión " : "Ascension ") + Math.Max(0, level);

    // What the button says when no higher level is unlocked yet.
    internal static string AscensionLockedHint(int unlocked, int max, string locale)
    {
        if (PluginText.IsChinese(locale))
            return unlocked >= max
                ? PluginText.Get(locale, "run.remix.ascension.all-unlocked", "Every Ascension level is unlocked.")
                : PluginText.Get(locale, "run.remix.ascension.unlock", "Win a run at Ascension {0} to unlock Ascension {1}.", unlocked, unlocked + 1);
        if (unlocked >= max)
            return IsSpanish(locale) ? "Todos los niveles de Ascensión están desbloqueados." : "Every Ascension level is unlocked.";
        return IsSpanish(locale)
            ? "Gana una run en Ascensión " + unlocked + " para desbloquear Ascensión " + (unlocked + 1) + "."
            : "Win a run at Ascension " + unlocked + " to unlock Ascension " + (unlocked + 1) + ".";
    }

    // The highest of the tiers that get a look of their own (mythic over legendary), or null.
    internal static string HighestTier(IEnumerable<string> tiers)
    {
        var list = (tiers ?? Enumerable.Empty<string>()).ToList();
        return list.Contains(Mythic) ? Mythic : list.Contains(Legendary) ? Legendary : null;
    }

    // The premium a card with an affix of this tier shows: mythic is Diamond, else Signature; legendary is Signature. Only a
    // look the client has for that card (its quality flags); otherwise Normal, and the tier shows in the text only. Golden
    // is never used here: it means a triple-merge copy.
    internal static int AffixPremium(string tier, bool hasDiamond, bool hasSignature)
    {
        if (tier == Mythic) return hasDiamond ? Diamond : hasSignature ? Signature : Normal;
        if (tier == Legendary) return hasSignature ? Signature : Normal;
        return Normal;
    }

    // The premium of each entry of the run's deck list (database ids, in order): the first `golden[id]` copies of an id are
    // Golden (a triple merge); any other copy gets its tier's look (premiumOf: the card's affix premium, Normal for none).
    internal static int[] DeckPremiums(IList<long> deck, IReadOnlyDictionary<long, int> golden, Func<long, int> premiumOf) =>
        DeckPremiumsByCopy(deck, golden, premiumOf == null ? (Func<long, int, int>)null : (id, copy) => premiumOf(id));

    // remix 8.15: premiumOfCopy (id, n) is the look of the id's n-th copy that is not golden (0-based, in list order), each
    // copy with its own affixes.
    internal static int[] DeckPremiumsByCopy(IList<long> deck, IReadOnlyDictionary<long, int> golden, Func<long, int, int> premiumOfCopy)
    {
        var left = golden == null ? new Dictionary<long, int>() : golden.ToDictionary(p => p.Key, p => p.Value);
        var plain = new Dictionary<long, int>();
        var premiums = new int[deck?.Count ?? 0];
        for (int i = 0; i < premiums.Length; i++)
        {
            long id = deck[i];
            if (left.TryGetValue(id, out int n) && n > 0) { premiums[i] = Golden; left[id] = n - 1; continue; }
            plain.TryGetValue(id, out int copy);
            plain[id] = copy + 1;
            premiums[i] = premiumOfCopy?.Invoke(id, copy) ?? Normal;
        }
        return premiums;
    }

    // The tier's name in front of an affix line, in the line's language.
    internal static string TierLabel(string tier, string locale)
    {
        if (PluginText.IsChinese(locale))
        {
            if (tier == Mythic) return PluginText.Get(locale, "run.remix.tier.mythic", "Mythic");
            if (tier == Legendary) return PluginText.Get(locale, "run.remix.tier.legendary", "Legendary");
            return null;
        }
        bool es = IsSpanish(locale);
        if (tier == Mythic) return es ? "Mítico" : "Mythic";
        if (tier == Legendary) return es ? "Legendario" : "Legendary";
        return null;
    }

    // ---- Challenges (remix.8 item 6).

    // The treasure screen's title for each offer kind (RunRewardKind by name), on the play mat's own header; null keeps the
    // client's (a loot bundle offer). pick/of: "(2 of 3)" for a run of picks of the same kind (a round's loot picks, the
    // starting draft); 0 for none.
    internal static string OfferHeader(string kind, string giftTier, string locale, int pick = 0, int of = 0)
    {
        if (PluginText.IsChinese(locale))
        {
            string chineseCount = pick > 0 && of > 1 && pick <= of
                ? PluginText.Get(locale, "run.remix.offer.count", " ({0} of {1})", pick, of) : "";
            switch (kind)
            {
                case "HeroPower": return PluginText.Get(locale, "run.remix.offer.hero-power", "Choose your Hero Power");
                case "Training": return PluginText.Get(locale, "run.remix.offer.training", "Choose a special Hero Power");
                case "Challenge": return PluginText.Get(locale, "run.remix.offer.challenge", "Choose a Challenge");
                case "Anomaly": return PluginText.Get(locale, "run.remix.offer.anomaly", "Choose an Anomaly");
                case "Draft":
                case "LootPick":
                case "CardPick": return PluginText.Get(locale, "run.remix.offer.card", "Choose a card to ADD to your deck") + chineseCount;
                case "PassiveTreasure":
                case "ActiveTreasure": return PluginText.Get(locale, "run.remix.offer.treasure", "Choose a Treasure");
                case "BossRelic": return PluginText.Get(locale, "run.remix.offer.boss-relic", "Choose a Legendary Relic");
                case "CardRemove": return PluginText.Get(locale, "run.remix.offer.card-remove", "Choose a card to REMOVE from your deck");
                case "LegendaryGift":
                    string chineseTier = TierLabel(giftTier == Mythic ? Mythic : Legendary, locale);
                    return PluginText.Get(locale, "run.remix.offer.legendary-gift", "Choose a card to get a {0} affix", chineseTier);
                default: return null;
            }
        }
        bool es = IsSpanish(locale);
        string count = pick > 0 && of > 1 && pick <= of ? (es ? " (" + pick + " de " + of + ")" : " (" + pick + " of " + of + ")") : "";
        switch (kind)
        {
            case "HeroPower": return es ? "Elegí tu poder de héroe" : "Choose your Hero Power";
            case "Training": return es ? "Elegí un poder de héroe especial" : "Choose a special Hero Power";
            case "Challenge": return es ? "Elegí un desafío" : "Choose a Challenge";
            case "Anomaly": return es ? "Elegí una anomalía" : "Choose an Anomaly";
            case "Draft":
            case "LootPick":
            case "CardPick": return (es ? "Elegí una carta para AGREGAR a tu mazo" : "Choose a card to ADD to your deck") + count;
            case "PassiveTreasure":
            case "ActiveTreasure": return es ? "Elegí un tesoro" : "Choose a Treasure";
            case "BossRelic": return es ? "Elegí una reliquia legendaria" : "Choose a Legendary Relic";
            case "CardRemove": return es ? "Elegí una carta para SACAR de tu mazo" : "Choose a card to REMOVE from your deck";
            case "LegendaryGift":
                string tier = TierLabel(giftTier == Mythic ? Mythic : Legendary, locale);
                return es ? "Elegí una carta para darle un afijo " + tier.ToLowerInvariant() : "Choose a card to get a " + tier + " affix";
            default: return null;
        }
    }

    // How many offers of `kind` lead `pending` (the run's rewards still to offer after the current one).
    internal static int LeadingCount(IEnumerable<string> pending, string kind) =>
        (pending ?? Enumerable.Empty<string>()).TakeWhile(k => k == kind).Count();

    // The current pick's number in a run of `total` picks with `remaining` still to come after it; 0 when there is no count
    // to show (a single pick, or numbers that do not add up).
    internal static int PickNumber(int total, int remaining)
    {
        int pick = total - remaining;
        return total > 1 && pick >= 1 && pick <= total ? pick : 0;
    }

    // Offers whose choice the plugin makes itself instead of the client's treasure code (NativeRunRemixUI): nothing of the
    // option goes into the deck as a new card (a hero power, a challenge, an anomaly, an affix on a card the deck holds, a
    // removal), so the client's add-to-deck animation would lie, and its treasure outro breaks on a hero power's actor.
    // remix 8.5: a run shop purchase too (NativeRunShop asks first; the run changes the deck itself).
    internal static bool OwnsChoice(string kind) => kind == "HeroPower" || kind == "Training" || kind == "Challenge" || kind == "Anomaly" || kind == "LegendaryGift"
        || kind == "CardRemove" || kind == "Shop";

    // Whether the run's deck list grew by more cards than the option picked shows. A loot option's first entry is its
    // bucket's title card, which the client does not add.
    internal static bool GainedMoreThanPicked(int before, int after, int optionCards, bool loot) =>
        before >= 0 && after - before > (loot ? Math.Max(0, optionCards - 1) : optionCards);

    // The treasure screen's Skip button on an anomaly offer: declining it plays the run with none.
    internal static string NoAnomalyLabel(string locale) => PluginText.Pick(locale, "run.remix.no-anomaly", "No anomaly", "Sin anomalía");

    // remix 9.3: and on the map's training: leaving it keeps the power the run has.
    internal static string KeepPowerLabel(string locale) => PluginText.Pick(locale, "run.remix.keep-power", "Keep mine", "Dejar el mío");

    // A run fight's anomaly on the game entity (NativeMatch.WithRunAnomaly): GAME_TAG ANOMALY1 holds the entity id of the
    // human's copy. AnomalyFightBanner follows the config flag Remix.AnomalyFightBanner (NativeRunAnomalyDisplay, on by
    // default); AnomalySentCard is the anomaly last sent (null: none), so the banner's texts are the run's.
    internal const int Anomaly1Tag = 3182;
    internal static bool AnomalyFightBanner = true;
    internal static string AnomalySentCard;

    // The mulligan's anomaly banner in a run fight (NativeRunAnomalyDisplay): its headline and, in place of the client's
    // "Random Effect in Play", that the run chose it for every fight.
    internal static string AnomalyBannerHeadline(string locale) => PluginText.Pick(locale, "run.remix.anomaly.headline", "Anomaly", "Anomalía");
    internal static string AnomalyBannerCaption(string locale) => PluginText.Pick(locale, "run.remix.anomaly.caption", "Active for the whole run", "Activa en toda la run");

    // Offers of single cards that join the deck: each option shows its archetypes under the card.
    internal static bool ShowsArchetypes(string kind) => kind == "Draft" || kind == "CardPick" || kind == "LootPick";

    // ---- Archetypes under an offered card (draft and loot picks).

    internal const int CardTypeTag = 202, CardRaceTag = 200, SpellSchoolTag = 1635, SpellType = 5, WeaponType = 7, AllRaces = 26;

    // The keywords that make an archetype, in the order a tag lists them: Taunt, Deathrattle, Battlecry, Divine Shield,
    // Lifesteal, Rush, Charge, Windfury, Poisonous, Stealth, Reborn, Spell Damage, Discover (all named by the client, with
    // CardDefOverrideRules.FallbackNames behind).
    internal static readonly int[] ArchetypeKeywords = { 190, 217, 218, 194, 685, 791, 197, 189, 363, 191, 1085, 192, 415 };

    internal const string KeywordKey = "kw:", RaceKey = "race:", AllRaceKey = "race:26";

    // A card's archetype keys from its tags (the client's definition, affixes included): "kw:<tag>" per keyword, "race:<race>"
    // per minion type (each of a dual-type minion's; an "All" minion is "race:26" alone, every type at once), "type:5" for a
    // spell with "school:<school>" when it has one, "type:7" for a weapon, and "thief" for a Thief card (ThiefCards).
    internal static List<string> ArchetypeKeys(Func<int, int> tag, IEnumerable<int> races, string cardId = null)
    {
        var keys = new List<string>();
        if (tag == null) return keys;
        if (cardId != null && ThiefCards.Contains(cardId)) keys.Add(ThiefKey);
        foreach (int keyword in ArchetypeKeywords) if (tag(keyword) > 0) keys.Add(KeywordKey + keyword);
        var types = (races ?? Enumerable.Empty<int>()).Where(r => r > 0).Distinct().ToList();
        if (types.Contains(AllRaces)) keys.Add(AllRaceKey);
        else foreach (int race in types) keys.Add(RaceKey + race);
        int type = tag(CardTypeTag);
        if (type == SpellType)
        {
            keys.Add("type:" + SpellType);
            int school = tag(SpellSchoolTag);
            if (school > 0) keys.Add("school:" + school);
        }
        else if (type == WeaponType) keys.Add("type:" + WeaponType);
        return keys;
    }

    // Thief (remix): the Rogue archetype that gets, copies or steals cards from another class or from the opponent. No client
    // tag marks it, so it is a list: the Rogue and neutral picks tagged "steal" in remix/pool/picks (RunRemixScreenTests keeps
    // the two equal). Its key goes first: it is the card's archetype before its keywords.
    internal const string ThiefKey = "thief";
    internal static readonly HashSet<string> ThiefCards = new HashSet<string>(StringComparer.Ordinal) {
        "AT_033", "AT_098", "BE_702", "BOT_087", "BOT_280", "BRM_030", "CATA_154", "CATA_202", "CATA_786", "CORE_CFM_781", "CORE_EX1_100",
        "CORE_KAR_069", "CORE_SCH_717", "CORE_TID_931", "DAL_416", "DAL_714", "DAL_716", "DINO_407", "DINO_427", "EDR_521",
        "EDR_522", "EDR_524", "EDR_527", "EDR_528", "EX1_182", "GIL_198", "GIL_598", "GIL_672", "GIL_696", "GIL_827", "GVG_028", "ICC_811",
        "JAIL_205", "JAIL_502", "JAIL_852", "KAR_070", "LOOT_541", "TIME_036", "TIME_039", "TIME_876", "TLC_247", "TLC_516", "OG_330",
        "TRL_156", "TRL_527", "UNG_061", "UNG_856" };

    // The Thief archetype's name in the client's language.
    internal static string ThiefName(string locale) => PluginText.Pick(locale, "run.remix.thief", "Thief", "Ladrón");

    // The archetypes an offered card shares with the deck: each of its keys with how many deck cards (copies count) have it,
    // the biggest first (ties keep the card's own order), at most `max`; keys no deck card has are left out. An "All" minion
    // counts for every minion type, and "All" counts every minion with a type.
    internal static List<KeyValuePair<string, int>> Archetypes(IEnumerable<string> offered, IEnumerable<IEnumerable<string>> deck, int max = 3)
    {
        var cards = (deck ?? Enumerable.Empty<IEnumerable<string>>()).Select(k => new HashSet<string>(k ?? Enumerable.Empty<string>(), StringComparer.Ordinal)).ToList();
        return (offered ?? Enumerable.Empty<string>()).Distinct()
            .Select((key, order) => new { key, order, count = cards.Count(c => Counts(c, key)) })
            .Where(a => a.count > 0).OrderByDescending(a => a.count).ThenBy(a => a.order).Take(Math.Max(0, max))
            .Select(a => new KeyValuePair<string, int>(a.key, a.count)).ToList();
    }

    private static bool Counts(HashSet<string> card, string key)
    {
        if (card.Contains(key)) return true;
        if (!key.StartsWith(RaceKey, StringComparison.Ordinal)) return false;
        return key == AllRaceKey ? card.Any(k => k.StartsWith(RaceKey, StringComparison.Ordinal)) : card.Contains(AllRaceKey);
    }

    // The tag under an offered card: only the archetypes it shares with the deck (Archetypes: the deck's strongest first), at
    // most `max`. Nothing for what the card would start: the user wants synergy with the deck, not "Dragon (new)" (remix.8.3).
    // name: the client's names; a key it cannot name is left out before counting places.
    internal static List<KeyValuePair<string, int>> OfferArchetypes(IEnumerable<string> offered, IEnumerable<IEnumerable<string>> deck,
        Func<string, string> name = null, int max = 3)
    {
        var keys = (offered ?? Enumerable.Empty<string>()).Where(k => k != null && (name == null || !string.IsNullOrEmpty(SafeName(name, k))))
            .Distinct().ToList();
        return Archetypes(keys, deck, max);
    }

    // Each archetype's label: "Taunt (5)"; one with a count of 0 shows its name, or "Dragon (word)" when `fresh` is given. A key
    // the client cannot name is left out.
    internal static List<KeyValuePair<string, string>> ArchetypeLabels(IEnumerable<KeyValuePair<string, int>> archetypes, Func<string, string> name,
        string fresh = null) =>
        (archetypes ?? Enumerable.Empty<KeyValuePair<string, int>>())
            .Select(a => new { a.Key, label = SafeName(name, a.Key), a.Value }).Where(a => !string.IsNullOrEmpty(a.label))
            .Select(a => new KeyValuePair<string, string>(a.Key, a.Value > 0 ? a.label + " (" + a.Value + ")" : fresh == null ? a.label : a.label + " (" + fresh + ")"))
            .ToList();

    // The line under the card: "Taunt (5), Beast (3), Dragon (new)"; a key the client cannot name is left out. Empty for none.
    internal static string ArchetypeLine(IEnumerable<KeyValuePair<string, int>> archetypes, Func<string, string> name, string fresh = null) =>
        string.Join(", ", ArchetypeLabels(archetypes, name, fresh).Select(a => a.Value));

    // What kind of archetype a key is, for its ribbon's colour: "race" (a minion type), "kw" (a keyword) or "other" (Spell,
    // Weapon, a spell school).
    // remix 8.5: a run shop option's price ribbon (NativeRunShop.PriceLabels) is "price" (gold).
    internal const string PriceKey = "price";
    // remix 8.11: a shop price the run cannot pay (NativeRunShop.PriceLabels): its own kind, a red ribbon.
    internal const string PriceShortKey = "price-short";
    internal static string ArchetypeKind(string key) =>
        key == PriceKey ? PriceKey : key == PriceShortKey ? PriceShortKey : key == null ? "other" : key.StartsWith(RaceKey, StringComparison.Ordinal) ? "race" : key.StartsWith(KeywordKey, StringComparison.Ordinal) ? "kw" : "other";

    private static string SafeName(Func<string, string> name, string key)
    {
        try { return name?.Invoke(key); }
        catch (Exception) { return null; }
    }

    private static readonly Dictionary<string, string[]> ChallengeNames = new Dictionary<string, string[]>(StringComparer.Ordinal) {
        { "lean-deck", new[] { "Lean Deck", "Mazo liviano" } },
        { "no-treasure", new[] { "No Treasure", "Sin tesoros" } },
        { "golden-pair", new[] { "Golden Copy", "Copia dorada" } },
        { "affix-hoarder", new[] { "Affix Hoarder", "Coleccionista de afijos" } },
    };

    // A challenge card's name: "Challenge: Lean Deck" / "Desafío: Mazo liviano"; an id with no name of its own is spelled out.
    internal static Dictionary<string, string> ChallengeName(string id)
    {
        string[] names = id != null && ChallengeNames.TryGetValue(id, out var known) ? known
            : new[] { Spelled(id), Spelled(id) };
        string zhName = PluginText.Get("zhCN", "run.challenge.name." + id, Spelled(id));
        return new Dictionary<string, string>(StringComparer.Ordinal) {
            { "enUS", "Challenge: " + names[0] }, { "esES", "Desafío: " + names[1] }, { "esMX", "Desafío: " + names[1] },
            { "zhCN", "挑战：" + zhName } };
    }

    private static string Spelled(string id) => string.Join(" ", (id ?? "").Split('-').Where(w => w.Length > 0)
        .Select(w => char.ToUpperInvariant(w[0]) + w.Substring(1)));

    // The accepted challenge in the run's deck list: its text, with how it stands at the end.
    internal static Dictionary<string, string> AcceptedChallengeText(IReadOnlyDictionary<string, string> texts, bool done)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var text in texts ?? new Dictionary<string, string>())
            result[text.Key] = text.Value + "\n" + (PluginText.IsChinese(text.Key)
                ? (done ? PluginText.Get(text.Key, "run.remix.challenge.done", "<b>Done!</b> The reward was yours.")
                    : PluginText.Get(text.Key, "run.remix.challenge.accepted", "<i>Accepted: in progress.</i>"))
                : IsSpanish(text.Key)
                    ? (done ? "<b>¡Cumplido!</b> El premio ya te tocó." : "<i>Aceptado: en curso.</i>")
                    : (done ? "<b>Done!</b> The reward was yours." : "<i>Accepted: in progress.</i>"));
        return result;
    }

    // Entries for the same card id become one: tags and numbers of the first, the lines of both, a name or text if any has one.
    internal static List<CardDefOverride> Merge(IEnumerable<CardDefOverride> entries)
    {
        var merged = new List<CardDefOverride>();
        var byId = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
        foreach (CardDefOverride entry in entries ?? Enumerable.Empty<CardDefOverride>())
        {
            if (entry == null || string.IsNullOrEmpty(entry.CardId)) continue;
            if (!byId.TryGetValue(entry.CardId, out CardDefOverride into)) { byId[entry.CardId] = entry; merged.Add(entry); continue; }
            into.Lead.AddRange(entry.Lead ?? new List<Dictionary<string, string>>());
            into.Panels.AddRange(entry.Panels ?? new List<CardDefPanel>());
            into.Plates.AddRange(entry.Plates ?? new List<CardDefPlate>());
            into.Lines.AddRange(entry.Lines ?? new List<Dictionary<string, string>>());
            foreach (var text in entry.Text ?? new Dictionary<string, string>()) if (!into.Text.ContainsKey(text.Key)) into.Text[text.Key] = text.Value;
            foreach (var name in entry.Name ?? new Dictionary<string, string>()) if (!into.Name.ContainsKey(name.Key)) into.Name[name.Key] = name.Value;
            if (into.Cost == null) into.Cost = entry.Cost;
            into.EnglishElsewhere |= entry.EnglishElsewhere;
            // remix 8.44: a relic's frame tags join its face (the first entry's tags stay).
            foreach (var tag in entry.SetTags ?? new Dictionary<int, int>()) if (!into.SetTags.ContainsKey(tag.Key)) into.SetTags[tag.Key] = tag.Value;
        }
        return merged;
    }

    // Stable text of extra entries for the display's refresh signature.
    internal static string ExtrasSignature(IEnumerable<CardDefOverride> entries) => string.Join(";", (entries ?? Enumerable.Empty<CardDefOverride>())
        .Where(e => e != null).OrderBy(e => e.CardId, StringComparer.Ordinal)
        .Select(e => e.CardId + "|" + e.Cost + "|" + string.Join("/", (e.Name ?? new Dictionary<string, string>()).OrderBy(p => p.Key).Select(p => p.Value))
            + "|" + string.Join("/", (e.Text ?? new Dictionary<string, string>()).OrderBy(p => p.Key).Select(p => p.Value))
            + "|" + string.Join("/", (e.Lead ?? new List<Dictionary<string, string>>()).SelectMany(l => l.OrderBy(p => p.Key).Select(p => p.Value)))
            + "|" + string.Join("/", (e.Panels ?? new List<CardDefPanel>()).SelectMany(l => l.Title.Concat(l.Body).OrderBy(p => p.Key).Select(p => p.Value)))
            + "|" + string.Join("/", (e.Lines ?? new List<Dictionary<string, string>>()).SelectMany(l => l.OrderBy(p => p.Key).Select(p => p.Value)))
            + "|" + string.Join("/", (e.SetTags ?? new Dictionary<int, int>()).OrderBy(p => p.Key).Select(p => p.Key + "=" + p.Value))));

    private static bool IsSpanish(string locale) => locale != null && locale.StartsWith("es", StringComparison.Ordinal);
}
