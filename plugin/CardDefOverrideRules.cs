using System;
using System.Collections.Generic;
using System.Linq;

// Remix (remix/spikes/client-card-overrides.md): what a per-card-id override changes in the client's own card definition.
// Client-free, so native-bindings-logic compiles and tests it; CardDefOverrides applies it to the client.
//
// An override is for every copy of a card id (the remix's decision for upgrades and affixes). It sets or shifts cost,
// attack and health, adds keyword tags (their tooltip panels come with the tag) and names them in bold in front of the
// card text, sets other tags quietly, adds text lines in front of or after the card text, or replaces the text for one locale.
// It can also add panels beside the card (CardDefPanel), shown next to the client's keyword panels.
internal sealed class CardDefOverride
{
    internal string CardId;
    internal int? Cost, Attack, Health;
    // Added to the definition's own value (COST, ATK, HEALTH, SPELLPOWER only): an affix's "costs 1 less", "+1 Durability"
    // or "Spell Damage +1" stacked on a printed one.
    internal Dictionary<int, int> TagDeltas = new Dictionary<int, int>();
    // GAME_TAG values (LIFESTEAL 685, TAUNT 190, RUSH 791, ...). Each is set to 1 and named in bold in front of the text.
    internal int[] AddKeywords = new int[0];
    // Text after a keyword's bold name, inside the bold ("Spell Damage +1").
    internal Dictionary<int, string> KeywordSuffix = new Dictionary<int, string>();
    // Tags set to a value without naming them (the second Elusive tag, DEATHRATTLE under a text line of its own).
    internal Dictionary<int, int> SetTags = new Dictionary<int, int>();
    // Lines after the card text, one per entry: locale -> template ("enUS" is the fallback). "{k:217}" is the client's
    // name of keyword tag 217 in the client's language.
    internal List<Dictionary<string, string>> Lines = new List<Dictionary<string, string>>();
    // Lines in front of everything else (the keyword line and the card's own text), one per entry, same templates as
    // Lines: a run's affix names, keyword style.
    internal List<Dictionary<string, string>> Lead = new List<Dictionary<string, string>>();
    // Panels the client shows beside the card next to its keyword panels (title and text per locale, same templates).
    internal List<CardDefPanel> Panels = new List<CardDefPanel>();
    // The run screens' plates (RunAffixPlates), one per affix, in Lead's order: where a card shows them, its text leaves
    // the Lead lines out (Text with plated).
    internal List<CardDefPlate> Plates = new List<CardDefPlate>();
    // Whether the added keywords are named in bold on the keyword line; false when a Lead line already names them.
    internal bool NameKeywords = true;
    // Full replacement text per client locale ("enUS", "esES", ...), in the client's raw markup (<b>, $, #, [x]).
    // A locale with no entry keeps the client's text with the keywords in front and the lines after, unless EnglishElsewhere:
    // the replacement states a changed rule, so it reads the English one.
    internal bool EnglishElsewhere;
    internal Dictionary<string, string> Text = new Dictionary<string, string>(StringComparer.Ordinal);
    // The card's name per client locale ("enUS" is the fallback); empty keeps the client's name.
    internal Dictionary<string, string> Name = new Dictionary<string, string>(StringComparer.Ordinal);
}

// An affix's plate on the run screens: its name per client locale (same templates as Lead, no markup) and its tier.
internal sealed class CardDefPlate
{
    internal Dictionary<string, string> Name = new Dictionary<string, string>(StringComparer.Ordinal);
    internal string Tier;
}

// A panel beside the card, like the client's keyword panels: a title and a text per client locale ("enUS" the fallback).
internal sealed class CardDefPanel
{
    internal Dictionary<string, string> Title = new Dictionary<string, string>(StringComparer.Ordinal);
    internal Dictionary<string, string> Body = new Dictionary<string, string>(StringComparer.Ordinal);
}

internal static class CardDefOverrideRules
{
    internal const int Cost = 48, Attack = 47, Health = 45, SpellPower = 192, CardType = 202;
    internal const int Minion = 4, Spell = 5, Weapon = 7, Location = 39, Hero = 3, HeroPower = 10;
    internal const int MaxValue = 99;
    // HIDE_COST: the card shows no cost gem (a run's relics, which are no card to play). Any card type may take it, as a cost.
    internal const int HideCost = 684;
    // remix 8.44: a relic's class frame (RunAffixDisplay.RelicFrame): CLASS and MULTIPLE_CLASSES, the tags the client draws a
    // card's frame from (two classes: the Scholomance split frame). Any card type may take them.
    internal const int Class = 199, MultipleClasses = 476;

    // remix 8.19 (Lotus Agents' cost 5 shown red): the numbers the game plays are the meta's (facts/, the engine's card), and
    // facts/drift lists the cards whose numbers the client's own definition has changed since (91 costs in the 2026-09 meta).
    // The client colours a hand card's cost, attack and health against its definition, so such a card showed a cost it never
    // changed in red or green, and an affix's shift was drawn on the client's number. What to write over the client's
    // definition so it holds the meta's numbers: (tag, value) for each number of the card's type that differs. `meta` is null
    // for a number the meta's card does not hold; `client` reads the definition.
    internal static List<KeyValuePair<int, int>> MetaNumberWrites(int cardType, Func<int, int?> meta, Func<int, int> client)
    {
        var writes = new List<KeyValuePair<int, int>>();
        void Number(int tag, params int[] types)
        {
            if (Array.IndexOf(types, cardType) < 0 || !(meta(tag) is int value) || value < 0 || value > MaxValue) return;
            if (client(tag) != value) writes.Add(new KeyValuePair<int, int>(tag, value));
        }
        Number(Cost, Hero, Minion, Spell, Weapon, HeroPower, Location);
        Number(Attack, Minion, Weapon);
        Number(Health, Minion, Weapon, Location);
        return writes;
    }

    internal static readonly int[] KnownKeywords = {
        190, // TAUNT
        194, // DIVINE_SHIELD
        197, // CHARGE
        189, // WINDFURY
        191, // STEALTH
        192, // SPELLPOWER
        311, // CANT_BE_TARGETED_BY_SPELLS (Elusive)
        363, // POISONOUS
        685, // LIFESTEAL
        791, // RUSH
        846, // ECHO
        1085, // REBORN
        1193, // TWINSPELL
        1207, // MEGA_WINDFURY
    };

    // Tags SetTags may write: the keywords and the quiet tags the run's affixes need.
    internal static readonly int[] QuietTags = {
        217, // DEATHRATTLE
        218, // BATTLECRY
        332, // CANT_BE_TARGETED_BY_HERO_POWERS
        373, // IMMUNE_WHILE_ATTACKING
    };

    // English names for when the client cannot name a keyword (its KeywordText table has no row: GetKeywordName says UNKNOWN).
    internal static readonly Dictionary<int, string> FallbackNames = new Dictionary<int, string> {
        { 190, "Taunt" }, { 194, "Divine Shield" }, { 197, "Charge" }, { 189, "Windfury" }, { 191, "Stealth" },
        { 192, "Spell Damage" }, { 311, "Elusive" }, { 363, "Poisonous" }, { 685, "Lifesteal" }, { 791, "Rush" },
        { 846, "Echo" }, { 1085, "Reborn" }, { 1193, "Twinspell" }, { 1207, "Mega-Windfury" },
        { 217, "Deathrattle" }, { 218, "Battlecry" }, { 240, "Immune" }, { 415, "Discover" },
    };

    // Why an override cannot apply to a card of this type, or null when it can. Stats are for minions and weapons (a
    // location's Health is its durability, left out until a card needs it); keywords and quiet tags for a minion, a weapon
    // or a spell; a cost for any card.
    internal static string Refusal(CardDefOverride entry, int cardType)
    {
        if (entry == null || string.IsNullOrEmpty(entry.CardId)) return "no card id";
        if (entry.Cost is int cost && (cost < 0 || cost > MaxValue)) return "cost out of range";
        if (entry.Attack is int attack && (attack < 0 || attack > MaxValue)) return "attack out of range";
        if (entry.Health is int health && (health < 1 || health > MaxValue)) return "health out of range";
        bool body = cardType == Minion || cardType == Weapon;
        bool playable = body || cardType == Spell;
        if ((entry.Attack != null || entry.Health != null) && !body) return "stats on a card that is not a minion or a weapon";
        foreach (var delta in entry.TagDeltas ?? new Dictionary<int, int>())
        {
            if (delta.Key != Cost && delta.Key != Attack && delta.Key != Health && delta.Key != SpellPower)
                return "a shift of tag " + delta.Key + " (only cost, attack, health, spell damage)";
            if ((delta.Key == Attack || delta.Key == Health) && !body) return "stats on a card that is not a minion or a weapon";
            if (delta.Key == SpellPower && cardType != Minion) return "spell damage on a card that is not a minion";
            if (Math.Abs(delta.Value) > MaxValue) return "shift out of range";
        }
        foreach (int keyword in entry.AddKeywords ?? new int[0])
        {
            if (Array.IndexOf(KnownKeywords, keyword) < 0) return "keyword tag " + keyword + " is not in KnownKeywords";
            if (!playable) return "keyword on a card that is not a minion, a weapon or a spell";
        }
        foreach (var tag in entry.SetTags ?? new Dictionary<int, int>())
        {
            if (tag.Key == Class || tag.Key == MultipleClasses)
            {
                if (tag.Value < 0 || tag.Value > (1 << 30)) return "tag value out of range";
                continue;
            }
            if (tag.Key == HideCost)
            {
                if (tag.Value < 0 || tag.Value > 1) return "tag value out of range";
                continue;
            }
            if (Array.IndexOf(KnownKeywords, tag.Key) < 0 && Array.IndexOf(QuietTags, tag.Key) < 0) return "tag " + tag.Key + " is not writable";
            if (!playable) return "tag on a card that is not a minion, a weapon or a spell";
            if (tag.Value < 0 || tag.Value > MaxValue) return "tag value out of range";
        }
        return null;
    }

    // The tag writes an override makes, in a fixed order: cost, attack, health, spell damage (set, or the definition's
    // value `current` gives shifted, never below 0, Health never below 1), then the keywords as listed (set to 1 unless
    // already written: a shifted SPELLPOWER keeps its amount), then the quiet tags by tag number.
    internal static List<KeyValuePair<int, int>> TagWrites(CardDefOverride entry, Func<int, int> current = null)
    {
        var writes = new List<KeyValuePair<int, int>>();
        void Stat(int tag, int? set, int floor)
        {
            int? value = set;
            if (entry.TagDeltas != null && entry.TagDeltas.TryGetValue(tag, out int delta) && delta != 0)
                value = Math.Min(MaxValue, Math.Max(floor, (set ?? current?.Invoke(tag) ?? 0) + delta));
            if (value is int v) writes.Add(new KeyValuePair<int, int>(tag, v));
        }
        Stat(Cost, entry.Cost, 0);
        Stat(Attack, entry.Attack, 0);
        Stat(Health, entry.Health, 1);
        Stat(SpellPower, null, 0);
        foreach (int keyword in (entry.AddKeywords ?? new int[0]).Distinct())
            if (writes.All(w => w.Key != keyword)) writes.Add(new KeyValuePair<int, int>(keyword, 1));
        foreach (var tag in (entry.SetTags ?? new Dictionary<int, int>()).OrderBy(t => t.Key))
            if (writes.All(w => w.Key != tag.Key)) writes.Add(new KeyValuePair<int, int>(tag.Key, tag.Value));
        return writes;
    }

    // A keyword's name: the client's (`keywordName`, in its language), else the English fallback, else null.
    internal static string KeywordName(int tag, Func<int, string> keywordName)
    {
        string name = null;
        try { name = keywordName?.Invoke(tag); } catch (Exception) { name = null; }
        if (string.IsNullOrEmpty(name) || name == "UNKNOWN") FallbackNames.TryGetValue(tag, out name);
        return string.IsNullOrEmpty(name) ? null : name;
    }

    // A line template for the locale (else enUS), with each "{k:TAG}" replaced by the keyword's name. Null when it has none.
    internal static string Line(Dictionary<string, string> templates, string locale, Func<int, string> keywordName)
    {
        if (templates == null) return null;
        string key = string.IsNullOrEmpty(locale) ? "enUS" : locale;
        if (!templates.TryGetValue(key, out string template) && !templates.TryGetValue("enUS", out template)) return null;
        if (string.IsNullOrEmpty(template)) return null;
        return System.Text.RegularExpressions.Regex.Replace(template, @"\{k:(\d+)\}",
            m => KeywordName(int.Parse(m.Groups[1].Value), keywordName) ?? "");
    }

    // The raw text the client shows for the card: the locale's replacement when there is one ("enUS" stands for English,
    // which LocalNativeText.ClientLocale reports as null). Else the client's text with the lead lines first, then the added
    // keywords' bold names (one line, comma-separated, as the client writes several keywords; left out when NameKeywords
    // is false), and the override's lines after it, each on its own line. A keyword the text already names in bold is not added again (the card has it printed). A line is
    // always added, even one the card's own text already has ("Draw a card." on a spell that already draws one): it is a
    // second effect. The client hands this method a fresh text on every call (the card record, or in a match
    // ClientBridge.LocalRawCardText's), so the override is never applied on top of itself.
    // plated: the card shows the entry's plates (RunAffixPlates), so the Lead lines, which name the same affixes, are left out.
    /// <summary>remix 9.2 (the user: a sleeping Shrine says nothing of what it does): the Shrine that a Rumble Run boss's sleeping
    /// form (TRLA_170t) wakes up as, or null. The sleeping form has no text in the client.</summary>
    internal static string WakesAs(string cardId) =>
        cardId != null && cardId.Length == 9 && cardId.StartsWith("TRLA_", StringComparison.Ordinal) && cardId[8] == 't'
            && cardId.Skip(5).Take(3).All(char.IsDigit) ? cardId.Substring(0, 8) : null;

    /// <summary>The text of a sleeping form: what it will do, after a line that says it sleeps.</summary>
    internal static string SleepingText(string locale, string awake)
    {
        if (string.IsNullOrEmpty(awake)) return "";
        string line = locale == "esES" ? "<b>Letargo.</b> Cuando despierte:" : locale == "esMX" ? "<b>Dormido.</b> Cuando despierte:" : "<b>Dormant.</b> When it awakens:";
        // "[x]" at the start of a text keeps its own line breaks: it must stay first.
        return awake.StartsWith("[x]", StringComparison.Ordinal) ? "[x]" + line + "\n" + awake.Substring(3) : line + "\n" + awake;
    }

    // Whether a copy that plays the plain card (it holds no affix) shows the entry: only what states a changed rule (EnglishElsewhere, a
    // face), which is true of every copy; an entry of affixes is not.
    internal static bool ShowsOn(CardDefOverride entry, bool plainCopy) => entry != null && (!plainCopy || entry.EnglishElsewhere);

    internal static string Text(CardDefOverride entry, string locale, string clientText, Func<int, string> keywordName, bool plated = false)
    {
        string key = string.IsNullOrEmpty(locale) ? "enUS" : locale;
        if (entry.Text != null && (entry.Text.TryGetValue(key, out string replaced) || entry.EnglishElsewhere && entry.Text.TryGetValue("enUS", out replaced))
            && !string.IsNullOrEmpty(replaced)) return replaced;
        string text = clientText ?? "";
        var names = new List<string>();
        foreach (int keyword in entry.NameKeywords ? (entry.AddKeywords ?? new int[0]).Distinct() : Enumerable.Empty<int>())
        {
            string name = KeywordName(keyword, keywordName);
            if (name == null) continue;
            string suffix = entry.KeywordSuffix != null && entry.KeywordSuffix.TryGetValue(keyword, out string s) ? s : "";
            string bold = "<b>" + name + suffix + "</b>";
            if (text.IndexOf(bold, StringComparison.OrdinalIgnoreCase) >= 0) continue;
            names.Add(bold);
        }
        List<string> Templates(List<Dictionary<string, string>> list)
        {
            var found = new List<string>();
            foreach (var templates in list ?? new List<Dictionary<string, string>>())
            {
                string line = Line(templates, locale, keywordName);
                if (line != null && !found.Contains(line)) found.Add(line);
            }
            return found;
        }
        var lead = plated && entry.Plates != null && entry.Plates.Count > 0 ? new List<string>() : Templates(entry.Lead);
        var lines = Templates(entry.Lines);
        // The client drops every '#' of a text with a $ or # number: CardDefOverrides turns each hex color into a token with
        // no '#' before the client reads the text, and back after (Actor.UpdateText), so the lead keeps its colors here.
        // "[x]" opens a text laid out by hand (its own line breaks): it has to stay the first thing in the text.
        const string ManualLayout = "[x]";
        string marker = "";
        if (text.StartsWith(ManualLayout, StringComparison.Ordinal)) { marker = ManualLayout; text = text.Substring(ManualLayout.Length); }
        var parts = new List<string>(lead);
        if (names.Count > 0) parts.Add(string.Join(", ", names));
        if (text.Length > 0) parts.Add(text);
        parts.AddRange(lines);
        return marker + string.Join("\n", parts);
    }

    internal static bool HasNumberToken(string text) =>
        text != null && System.Text.RegularExpressions.Regex.IsMatch(text, @"[$#]\d");

    internal static string StripColor(string line) =>
        line == null ? null : System.Text.RegularExpressions.Regex.Replace(line, @"</?color(=[^>]*)?>", "");

    // The panels for the card in this locale, in order: (title, text), with "{k:TAG}" named. A panel with no title is left out.
    internal static List<KeyValuePair<string, string>> PanelTexts(CardDefOverride entry, string locale, Func<int, string> keywordName)
    {
        var panels = new List<KeyValuePair<string, string>>();
        foreach (CardDefPanel panel in entry?.Panels ?? new List<CardDefPanel>())
        {
            string title = Line(panel?.Title, locale, keywordName);
            if (title == null) continue;
            panels.Add(new KeyValuePair<string, string>(title, Line(panel.Body, locale, keywordName) ?? ""));
        }
        return panels;
    }

    // The plates for the card in this locale, in order: (name, tier), with "{k:TAG}" named. A plate with no name is left out.
    internal static List<KeyValuePair<string, string>> PlateTexts(CardDefOverride entry, string locale, Func<int, string> keywordName)
    {
        var plates = new List<KeyValuePair<string, string>>();
        foreach (CardDefPlate plate in entry?.Plates ?? new List<CardDefPlate>())
        {
            string name = Line(plate?.Name, locale, keywordName);
            if (!string.IsNullOrEmpty(name)) plates.Add(new KeyValuePair<string, string>(name, plate.Tier));
        }
        return plates;
    }

    // The name the client shows for the card in this locale, or null to keep the client's own.
    internal static string NameFor(CardDefOverride entry, string locale)
    {
        if (entry?.Name == null || entry.Name.Count == 0) return null;
        string key = string.IsNullOrEmpty(locale) ? "enUS" : locale;
        if (!entry.Name.TryGetValue(key, out string name) && !entry.Name.TryGetValue("enUS", out name)) return null;
        return string.IsNullOrEmpty(name) ? null : name;
    }

    // The table by card id. A later entry for the same id replaces an earlier one; entries with no id are dropped.
    internal static Dictionary<string, CardDefOverride> Index(IEnumerable<CardDefOverride> entries)
    {
        var table = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
        foreach (CardDefOverride entry in entries ?? Enumerable.Empty<CardDefOverride>())
            if (entry != null && !string.IsNullOrEmpty(entry.CardId)) table[entry.CardId] = entry;
        return table;
    }

    // The spike's example: Amani Berserker (EX1_393, 2 mana 2/3) costs 1 and has Lifesteal. Any other minion id gets the same.
    internal static CardDefOverride Example(string cardId = "EX1_393") => new CardDefOverride { CardId = cardId, Cost = 1, AddKeywords = new[] { 685 } };

    // The demo's card list from its config value: ids separated by commas or spaces, each once, in order.
    internal static List<CardDefOverride> Examples(string ids) =>
        (ids ?? "").Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim()).Where(id => id.Length > 0)
            .Distinct(StringComparer.Ordinal).Select(id => Example(id)).ToList();
}
