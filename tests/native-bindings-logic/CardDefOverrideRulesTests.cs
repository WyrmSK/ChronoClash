// Remix spike: what a per-card-id override writes into the client's card definition and how it changes the card text.
// Client-free; CardDefOverrides applies these rules to the client (remix/spikes/client-card-overrides.md).
internal static class CardDefOverrideRulesTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("card def override: " + name);
        Console.WriteLine("PASS card def override: " + name);
    }

    private static string Names(int tag) => tag switch { 685 => "Lifesteal", 190 => "Taunt", 791 => "Rush", _ => null };

    internal static void Run()
    {
        CardDefOverride amani = CardDefOverrideRules.Example();
        Check(amani.CardId == "EX1_393" && amani.Cost == 1 && amani.AddKeywords.SequenceEqual(new[] { 685 }), "the example is Amani Berserker at 1 mana with Lifesteal");

        var writes = CardDefOverrideRules.TagWrites(amani);
        Check(writes.Count == 2 && writes[0].Key == 48 && writes[0].Value == 1 && writes[1].Key == 685 && writes[1].Value == 1,
            "the example writes COST 1 then LIFESTEAL 1");
        var stats = new CardDefOverride { CardId = "X", Cost = 3, Attack = 4, Health = 5, AddKeywords = new[] { 190, 190, 791 } };
        Check(string.Join(",", CardDefOverrideRules.TagWrites(stats).Select(w => w.Key + "=" + w.Value)) == "48=3,47=4,45=5,190=1,791=1",
            "writes come cost, attack, health, then each keyword once");

        Check(CardDefOverrideRules.Refusal(amani, CardDefOverrideRules.Minion) == null, "a minion takes cost and a keyword");

        // remix 9.2: a sleeping Shrine says what it will do.
        Check(CardDefOverrideRules.WakesAs("TRLA_170t") == "TRLA_170" && new[] { null, "", "TRLA_170", "TRLA_129s", "TRL_900", "ULDA_170t", "TRLA_17xt" }.All(id => CardDefOverrideRules.WakesAs(id) == null),
            "only a sleeping Shrine wakes as another card");
        Check(CardDefOverrideRules.SleepingText("esES", "<b>Santuario</b>") == "<b>Letargo.</b> Cuando despierte:\n<b>Santuario</b>"
            && CardDefOverrideRules.SleepingText("frFR", "[x]Draw.") == "[x]<b>Dormant.</b> When it awakens:\nDraw." && CardDefOverrideRules.SleepingText("enUS", "") == "",
            "a sleeping Shrine's text is its awake form's, after a line that says it sleeps");

        // remix 8.19: the meta's numbers over the client's definition (Lotus Agents: the meta's 5-mana 5/3, a client whose
        // definition changed the cost and the attack; the client coloured the cost 5 the card never changed).
        var client = new Dictionary<int, int> { { 48, 3 }, { 47, 3 }, { 45, 3 } };
        var lotus = new Dictionary<int, int> { { 48, 5 }, { 47, 5 }, { 45, 3 } };
        string Meta(int type, Dictionary<int, int> meta, Dictionary<int, int> def) => string.Join(",", CardDefOverrideRules.MetaNumberWrites(type,
            tag => meta.TryGetValue(tag, out int v) ? v : (int?)null, tag => def.TryGetValue(tag, out int v) ? v : 0).Select(w => w.Key + "=" + w.Value));
        Check(Meta(CardDefOverrideRules.Minion, lotus, client) == "48=5,47=5", "meta numbers: a drifted minion gets the meta's cost and attack, its equal health stays");
        Check(Meta(CardDefOverrideRules.Minion, lotus, lotus) == "", "meta numbers: a card whose numbers agree writes nothing");
        Check(Meta(CardDefOverrideRules.Spell, lotus, client) == "48=5", "meta numbers: a spell takes only its cost");
        Check(Meta(CardDefOverrideRules.Weapon, new Dictionary<int, int> { { 48, 2 }, { 47, 3 }, { 45, 2 } }, client) == "48=2,45=2", "meta numbers: a weapon its cost and Durability (HEALTH)");
        Check(Meta(CardDefOverrideRules.HeroPower, lotus, client) == "48=5" && Meta(CardDefOverrideRules.Hero, lotus, client) == "48=5", "meta numbers: a hero and a hero power their cost");
        Check(Meta(6, lotus, client) == "", "meta numbers: an enchantment (type 6) is left alone");
        Check(Meta(CardDefOverrideRules.Minion, new Dictionary<int, int> { { 48, 5 } }, client) == "48=5", "meta numbers: a number the meta's card lacks stays the client's");
        // An affix's shift then stands on the meta's number: Lotus Agents' "sharpened" shows 6 attack, as the engine plays it.
        var sharpened = new CardDefOverride { CardId = "CFM_852", TagDeltas = { { 47, 1 } } };
        Check(CardDefOverrideRules.TagWrites(sharpened, tag => lotus[tag]).Single().Value == 6, "meta numbers: an affix shifts the meta's attack (5 -> 6, not the client's 3 -> 4)");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", Cost = 0 }, 5) == null, "a spell takes a cost");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", Attack = 1 }, 5) != null, "a spell refuses attack");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", AddKeywords = new[] { 685 } }, 5) == null, "a spell takes a keyword (Lifesteal, Echo, Twinspell)");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "H", AddKeywords = new[] { 685 } }, 3) != null, "a hero refuses a keyword");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", TagDeltas = { { 45, 1 } } }, 5) != null, "a spell refuses a Health shift");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", TagDeltas = { { 48, -1 } } }, 5) == null, "a spell takes a cost shift");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", TagDeltas = { { 4534, 1 } } }, 4) != null, "only cost, attack, health and spell damage shift");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", TagDeltas = { { 192, 2 } } }, 4) == null, "a minion takes a Spell Damage shift");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "S", TagDeltas = { { 192, 2 } } }, 5) != null, "a spell refuses a Spell Damage shift");
        Check(string.Join(",", CardDefOverrideRules.TagWrites(new CardDefOverride { CardId = "M", AddKeywords = new[] { 192 }, TagDeltas = { { 192, 2 } } }, tag => 1)
            .Select(w => w.Key + "=" + w.Value)) == "192=3", "a shifted SPELLPOWER keeps its amount when it is also a keyword");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", SetTags = { { 217, 1 } } }, 4) == null, "a minion takes a quiet DEATHRATTLE tag");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", SetTags = { { 4534, 1 } } }, 4) != null, "a tag outside the writable lists is refused");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "W", Attack = 3, Health = 2 }, CardDefOverrideRules.Weapon) == null, "a weapon takes attack and durability");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", Health = 0 }, CardDefOverrideRules.Minion) != null, "health 0 is refused");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", Cost = -1 }, CardDefOverrideRules.Minion) != null, "a negative cost is refused");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride { CardId = "M", AddKeywords = new[] { 4534 } }, CardDefOverrideRules.Minion) != null,
            "a tag that is not a known keyword is refused");
        Check(CardDefOverrideRules.Refusal(new CardDefOverride(), CardDefOverrideRules.Minion) != null, "an entry with no id is refused");

        Check(CardDefOverrideRules.Text(amani, null, "Has +3 Attack while damaged.", Names) == "<b>Lifesteal</b>\nHas +3 Attack while damaged.",
            "the keyword goes in bold on its own line in front of the text");
        Check(CardDefOverrideRules.Text(amani, "esES", "", tag => tag == 685 ? "Robavida" : null) == "<b>Robavida</b>",
            "a vanilla card shows only the keyword, in the client's language");
        Check(CardDefOverrideRules.Text(stats, null, "Battlecry: draw a card.", Names) == "<b>Taunt</b>, <b>Rush</b>\nBattlecry: draw a card.",
            "several keywords share one comma-separated line");
        Check(CardDefOverrideRules.Text(amani, null, "<b>Lifesteal</b>\nDeal 2 damage.", Names) == "<b>Lifesteal</b>\nDeal 2 damage.",
            "a keyword the text already names is not added twice");
        Check(CardDefOverrideRules.Text(amani, null, "Text.", tag => "UNKNOWN") == "<b>Lifesteal</b>\nText.", "a keyword the client cannot name takes its English name");
        Check(CardDefOverrideRules.Text(new CardDefOverride { CardId = "X", AddKeywords = new[] { 4534 } }, null, "Text.", tag => null) == "Text.",
            "a keyword with no name at all is left out");
        Check(CardDefOverrideRules.Text(amani, null, null, Names) == "<b>Lifesteal</b>", "no client text is an empty text");
        Check(CardDefOverrideRules.Text(amani, null, "[x]Deal 3 damage\nto a minion.", Names) == "[x]<b>Lifesteal</b>\nDeal 3 damage\nto a minion.",
            "a hand-laid-out text keeps its [x] marker first");

        var replaced = new CardDefOverride { CardId = "EX1_393", Cost = 1 };
        replaced.Text["enUS"] = "Whenever this takes damage, gain +3 Attack.";
        replaced.Text["esES"] = "Cada vez que recibe daño, obtiene +3 p. de ataque.";
        Check(CardDefOverrideRules.Text(replaced, null, "Has +3 Attack while damaged.", Names) == "Whenever this takes damage, gain +3 Attack.",
            "English (null locale) takes the enUS replacement");
        Check(CardDefOverrideRules.Text(replaced, "esES", "Tiene +3 p. de ataque mientras está dañado.", Names) == "Cada vez que recibe daño, obtiene +3 p. de ataque.",
            "a locale takes its own replacement");
        Check(CardDefOverrideRules.Text(replaced, "frFR", "Texte.", Names) == "Texte.", "a locale with no replacement keeps the client text");

        var shifted = new CardDefOverride { CardId = "W", Cost = 2, TagDeltas = { { 48, -1 }, { 45, 1 } }, SetTags = { { 373, 1 } } };
        Check(string.Join(",", CardDefOverrideRules.TagWrites(shifted, tag => tag == 45 ? 2 : 9).Select(w => w.Key + "=" + w.Value)) == "48=1,45=3,373=1",
            "a shift adds to the set value or the definition's own, then quiet tags");
        Check(CardDefOverrideRules.TagWrites(new CardDefOverride { CardId = "Z", TagDeltas = { { 48, -1 } } }, tag => 0)[0].Value == 0, "a cost never goes below 0");
        Check(CardDefOverrideRules.TagWrites(new CardDefOverride { CardId = "Z", TagDeltas = { { 45, -5 } } }, tag => 2)[0].Value == 1, "a Health never goes below 1");
        var lined = new CardDefOverride { CardId = "L", AddKeywords = new[] { 192 }, KeywordSuffix = { { 192, " +1" } } };
        lined.Lines.Add(new Dictionary<string, string> { { "enUS", "<b>{k:217}:</b> Summon a copy of this minion." }, { "esES", "<b>{k:217}:</b> Invoca una copia de este esbirro." } });
        Func<int, string> spanish = tag => tag == 217 ? "Estertor" : tag == 192 ? "Daño de hechizos" : null;
        Check(CardDefOverrideRules.Text(lined, "esES", "Texto.", spanish) == "<b>Daño de hechizos +1</b>\nTexto.\n<b>Estertor:</b> Invoca una copia de este esbirro.",
            "keyword with suffix in front, the locale's line after, keyword names from the client");
        Check(CardDefOverrideRules.Text(lined, "frFR", "", tag => null) == "<b>Spell Damage +1</b>\n<b>Deathrattle:</b> Summon a copy of this minion.",
            "another locale takes the English line and the fallback names");
        Check(CardDefOverrideRules.Text(lined, null, "[x]Text.", tag => null) == "[x]<b>Spell Damage +1</b>\nText.\n<b>Deathrattle:</b> Summon a copy of this minion.",
            "a hand-laid-out text keeps [x] first with lines after");
        Check(CardDefOverrideRules.Text(lined, null, "<b>Deathrattle:</b> Summon a copy of this minion.", tag => null).Split('\n').Length == 3,
            "a line is added even when the text has the same words (a second effect)");
        var twice = new CardDefOverride { CardId = "L" };
        twice.Lines.Add(new Dictionary<string, string> { { "enUS", "Draw a card." } });
        twice.Lines.Add(new Dictionary<string, string> { { "enUS", "Draw a card." } });
        Check(CardDefOverrideRules.Text(twice, null, "", tag => null) == "Draw a card.", "two equal lines of one override are one line");
        var led = new CardDefOverride { CardId = "L", AddKeywords = new[] { 190 }, NameKeywords = false };
        led.Lead.Add(new Dictionary<string, string> { { "enUS", "<b>Guardian:</b> <b>{k:190}</b>" }, { "esES", "<b>Guardián:</b> <b>{k:190}</b>" } });
        led.Lines.Add(new Dictionary<string, string> { { "enUS", "After." } });
        Check(CardDefOverrideRules.Text(led, "esES", "[x]Texto.", tag => tag == 190 ? "Provocar" : null) == "[x]<b>Guardián:</b> <b>Provocar</b>\nTexto.\nAfter.",
            "lead lines first (after [x]), the keyword named only there when NameKeywords is off, the lines after the text");
        led.NameKeywords = true;
        Check(CardDefOverrideRules.Text(led, null, "Text.", tag => null) == "<b>Guardian:</b> <b>Taunt</b>\n<b>Taunt</b>\nText.\nAfter.",
            "with NameKeywords on the keyword line follows the lead lines");
        led.Panels.Add(new CardDefPanel { Title = { { "enUS", "Guardian" }, { "esES", "Guardián" } }, Body = { { "enUS", "Has <b>{k:190}</b>." } } });
        led.Panels.Add(new CardDefPanel { Body = { { "enUS", "no title" } } });
        Check(string.Join("|", CardDefOverrideRules.PanelTexts(led, "esES", tag => tag == 190 ? "Provocar" : null).Select(p => p.Key + "=" + p.Value))
            == "Guardián=Has <b>Provocar</b>.", "a panel: the locale's title, the text's English fallback with the client's keyword; one with no title is left out");
        Check(CardDefOverrideRules.PanelTexts(null, null, tag => null).Count == 0 && CardDefOverrideRules.PanelTexts(new CardDefOverride(), "esES", tag => null).Count == 0,
            "no entry or no panels: none");

        var table = CardDefOverrideRules.Index(new[] { amani, null, new CardDefOverride(), replaced });
        Check(table.Count == 1 && ReferenceEquals(table["EX1_393"], replaced), "the table keeps the last entry per id and drops entries with no id");
        Check(CardDefOverrideRules.Index(null).Count == 0, "no entries is an empty table");
        var demo = CardDefOverrideRules.Examples(" EX1_393, EX1_165;EX1_393  CS2_120 ");
        Check(string.Join(",", demo.Select(e => e.CardId)) == "EX1_393,EX1_165,CS2_120" && demo.All(e => e.Cost == 1 && e.AddKeywords.SequenceEqual(new[] { 685 })),
            "the demo list takes ids split by commas, semicolons or spaces, once each, all at 1 mana with Lifesteal");
        Check(CardDefOverrideRules.Examples("").Count == 0 && CardDefOverrideRules.Examples(null).Count == 0, "an empty demo list changes nothing");
    }
}
