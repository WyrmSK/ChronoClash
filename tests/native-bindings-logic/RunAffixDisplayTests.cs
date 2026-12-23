// Remix: how a run's affixes show on the client's card definitions, in and out of a match (RunAffixDisplay). Client-free.
internal static class RunAffixDisplayTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run affix display: " + name);
        Console.WriteLine("PASS run affix display: " + name);
    }

    private static KeyValuePair<string, string> Offer(string card, string affix) => new KeyValuePair<string, string>(card, affix);

    private static CardDefOverride One(params string[] affixes) =>
        RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "C", affixes.ToList() } }, null).Entries.Single();

    // An affix's name as the card shows it, in the common color (no tiers given).
    private static string N(string name, string color = "#0F6E0F") => "<color=" + color + "><b>" + name + ".</b></color>";

    // The entry's panels as "title: text | title: text".
    private static string Panels(CardDefOverride entry, string locale, Func<int, string> keywordName) =>
        string.Join(" | ", CardDefOverrideRules.PanelTexts(entry, locale, keywordName).Select(p => p.Key + ": " + p.Value));

    private static string Writes(CardDefOverride entry, Func<int, int> current) =>
        string.Join(",", CardDefOverrideRules.TagWrites(entry, current).Select(w => w.Key + "=" + w.Value));

    internal static void Run(string root)
    {
        // A relic's face shows no cost (remix 8.40: the Mutation relic on Gnomish Army Knife showed "0" in the deck list), on
        // any card type its client card has, and keeps its name and text.
        var face = RunAffixDisplay.RelicFace("DALA_702", new Dictionary<string, string> { { "enUS", "Mutation" } },
            new Dictionary<string, string> { { "enUS", "<b>Passive</b>" } });
        Check(face.Cost == 0 && face.SetTags.TryGetValue(CardDefOverrideRules.HideCost, out int hidden) && hidden == 1
            && face.Name["enUS"] == "Mutation" && face.Text["enUS"] == "<b>Passive</b>", "a relic face hides its cost");
        foreach (int type in new[] { CardDefOverrideRules.Spell, CardDefOverrideRules.Minion, CardDefOverrideRules.Weapon,
            CardDefOverrideRules.Hero, CardDefOverrideRules.HeroPower, CardDefOverrideRules.Location })
            Check(CardDefOverrideRules.Refusal(face, type) == null, "a relic face applies to card type " + type);
        Check(CardDefOverrideRules.TagWrites(face).Any(w => w.Key == CardDefOverrideRules.HideCost && w.Value == 1),
            "a relic face writes HIDE_COST");
        // remix 8.44: Mirror Legion (an active relic) keeps its client cost; a passive hides it.
        var active = RunAffixDisplay.RelicFace("DALA_721", new Dictionary<string, string> { { "enUS", "Mirror Legion" } },
            new Dictionary<string, string> { { "enUS", "Summon a copy of each friendly minion." } }, keepCost: true);
        Check(active.Cost == null && !active.SetTags.ContainsKey(CardDefOverrideRules.HideCost), "an active relic face keeps its cost");
        // A face states what the card does here: a language it has no text for reads the English one, never the client's old rule.
        var devour = RunAffixDisplay.RelicFace("LOOTA_BOSS_34p", null, new Dictionary<string, string> { { "enUS", "New rule." }, { "esES", "Regla nueva." } }, keepCost: true);
        Check(CardDefOverrideRules.Text(devour, "esES", "Regla vieja.", tag => null) == "Regla nueva."
            && CardDefOverrideRules.Text(devour, "frFR", "Ancienne règle.", tag => null) == "New rule.", "a face reads English where it has no text of its own");
        var plain = new CardDefOverride { CardId = "LOOTA_BOSS_34p" };
        Check(CardDefOverrideRules.Text(RunRemixScreen.Merge(new[] { plain, devour }).Single(), "frFR", "Ancienne règle.", tag => null) == "New rule.",
            "and still does after the table's merge");
        var affixes = new CardDefOverride { CardId = "EX1_066" };
        // The user (23/12): in a fight Azari's Hero Power, which holds no affix, kept the client's old rule.
        Check(CardDefOverrideRules.ShowsOn(devour, plainCopy: true) && CardDefOverrideRules.ShowsOn(RunRemixScreen.Merge(new[] { plain, devour }).Single(), true),
            "a changed rule shows on a copy with no affixes");
        Check(!CardDefOverrideRules.ShowsOn(affixes, plainCopy: true) && CardDefOverrideRules.ShowsOn(affixes, plainCopy: false) && !CardDefOverrideRules.ShowsOn(null, false),
            "affixes show only on the copies that hold them");
        // remix 8.44: the class frame. One class: that class's frame; two: the client's split frame (MULTIPLE_CLASSES); three or
        // more: the frame of the class the player plays; neutral: untouched.
        var one = RunAffixDisplay.RelicFrame("ULDA_036", new[] { "SHAMAN" }, "SHAMAN");
        Check(one.SetTags[CardDefOverrideRules.Class] == 8 && one.SetTags[CardDefOverrideRules.MultipleClasses] == 0, "a one-class relic has its class frame");
        var two = RunAffixDisplay.RelicFrame("DALA_708", new[] { "PALADIN", "PRIEST" }, "PRIEST");
        Check(two.SetTags[CardDefOverrideRules.Class] == 6 && two.SetTags[CardDefOverrideRules.MultipleClasses] == (1 << 4 | 1 << 5),
            "a two-class relic has the split frame of both classes");
        var three = RunAffixDisplay.RelicFrame("X", new[] { "MAGE", "ROGUE", "WARLOCK" }, "ROGUE");
        Check(three.SetTags[CardDefOverrideRules.Class] == 7 && three.SetTags[CardDefOverrideRules.MultipleClasses] == 0,
            "a relic of three classes has the frame of the player's class");
        Check(RunAffixDisplay.RelicFrame("X", new string[0], "MAGE") == null && RunAffixDisplay.RelicFrame("X", null, "MAGE") == null,
            "a neutral relic keeps its own frame");
        foreach (int type in new[] { CardDefOverrideRules.Spell, CardDefOverrideRules.Minion, CardDefOverrideRules.Weapon })
            Check(CardDefOverrideRules.Refusal(two, type) == null, "a relic frame applies to card type " + type);

        // The engine's catalog, read from its source: id, whether it stacks, the card types it goes on. A new engine affix
        // with no display, or a display for an affix the engine dropped, fails here.
        string engine = File.ReadAllText(Path.Combine(root, "engine/SabberStoneCore/src/Actions/RunAffixes.cs"));
        var catalog = System.Text.RegularExpressions.Regex.Matches(engine, @"new Affix\(""([a-z0-9-]+)"", (true|false), ((?:[MWS]|CardType\.HERO|CardType\.LOCATION)(?:, (?:[MWS]|CardType\.HERO|CardType\.LOCATION))*)\)")
            .Select(m => (Id: m.Groups[1].Value, Stacks: m.Groups[2].Value == "true", Types: m.Groups[3].Value.Split(", ")))
            .ToList();
        Check(catalog.Count > 0 && catalog.Select(a => a.Id).OrderBy(a => a).SequenceEqual(RunAffixDisplay.KnownAffixes.OrderBy(a => a)),
            "the display knows exactly the engine's affixes (" + catalog.Count + ")");
        Check(catalog.All(a => a.Stacks == RunAffixDisplay.Stacks(a.Id)), "the display stacks exactly the affixes the engine stacks");
        foreach (var affix in catalog)
            foreach (string type in affix.Types)
            {
                int cardType = type == "M" ? CardDefOverrideRules.Minion : type == "W" ? CardDefOverrideRules.Weapon : type == "CardType.HERO" ? CardDefOverrideRules.Hero
                    : type == "CardType.LOCATION" ? CardDefOverrideRules.Location : CardDefOverrideRules.Spell;
                string refusal = CardDefOverrideRules.Refusal(One(affix.Id), cardType);
                Check(refusal == null, affix.Id + " applies to a " + type + (refusal == null ? "" : " (" + refusal + ")"));
            }

        // Affixes read like the client's keywords: on the card, only their names, bold, on the first line of the text;
        // beside it, one panel per affix with its name and what it does. Every affix has both, in English and Spanish.
        // No '#' or '$' in either: the client reads those as a damage or healing number (TextUtils.TransformCardText) and
        // drops every '#' of such a text.
        foreach (var affix in catalog)
        {
            Check(RunAffixDisplay.HasName(affix.Id), affix.Id + " has a name");
            CardDefOverride entry = One(affix.Id);
            string en = CardDefOverrideRules.Text(entry, null, "Draw a card.", tag => null);
            string es = CardDefOverrideRules.Text(entry, "esES", "Draw a card.", tag => null);
            var panelEn = CardDefOverrideRules.PanelTexts(entry, null, tag => null);
            var panelEs = CardDefOverrideRules.PanelTexts(entry, "esMX", tag => null);
            string lead = en.Substring(0, Math.Max(0, en.IndexOf("\nDraw a card.", StringComparison.Ordinal)));
            Check(lead.StartsWith("<color=#0F6E0F><b>") && lead.EndsWith(".</b></color>") && lead.IndexOf('\n') < 0 && es.StartsWith("<color=#0F6E0F><b>")
                && en.EndsWith("\nDraw a card.") && (en != es || RunAffixDisplay.IsKeywordOnly(affix.Id)) && entry.Lead.Count == 1 && !entry.NameKeywords
                && lead.IndexOf('$') < 0, affix.Id + " names itself on the card (" + lead + ")");
            // A keyword-only affix is named by the client's keyword and explained by the client's own keyword panel.
            if (RunAffixDisplay.IsKeywordOnly(affix.Id))
            {
                Check(panelEn.Count == 0 && panelEs.Count == 0 && (entry.AddKeywords.Length > 0 || entry.TagDeltas.ContainsKey(192)),
                    affix.Id + " is a keyword: no panel of its own, the client's keyword panel from the tag");
                continue;
            }
            Check(panelEn.Count == 1 && panelEs.Count == 1 && panelEn[0].Value.Length > 0 && panelEs[0].Value.Length > 0
                && panelEn[0].Key != panelEs[0].Key && (panelEn[0].Key + panelEn[0].Value + panelEs[0].Value).IndexOfAny(new[] { '#', '$' }) < 0
                && !panelEn[0].Key.Contains("<") && lead.Contains(panelEn[0].Key + "."),
                affix.Id + " has its panel (" + panelEn[0].Key + ": " + panelEn[0].Value + " / " + panelEs[0].Key + ": " + panelEs[0].Value + ")");
        }
        Check(RunAffixDisplay.TierColor("common") == "#0F6E0F" && RunAffixDisplay.TierColor("rare") == "#0A4FB4" && RunAffixDisplay.TierColor("epic") == "#7B1FA2"
            && RunAffixDisplay.TierColor("legendary") == "#B04A00" && RunAffixDisplay.TierColor("mythic") == "#B00000" && RunAffixDisplay.TierColor(null) == "#0F6E0F",
            "the name's color by tier, in hex: green, light blue, purple, copper, red; no tier is green");
        Check(new[] { "common", "rare", "epic", "legendary", "mythic", null }.All(t => new[] { "yellow", "orange", "gold" }.All(c => RunAffixDisplay.TierColor(t) != c)),
            "no affix color reads as gold (Golden means a triple merge)");
        Check(RunAffixDisplay.Header("apprentice", 1, "rare", "esMX") == "<color=#0A4FB4><b>Aprendiz.</b></color>"
            && RunAffixDisplay.Header("cost-1", 2, "epic", null) == "<color=#7B1FA2><b>Cheap x2.</b></color>"
            && RunAffixDisplay.Header("eternal", 1, "legendary", "esES") == "<color=#B04A00><b>Eterno.</b></color>"
            && RunAffixDisplay.Title("eternal", 1, "legendary", "esES") == "Eterno",
            "a name: bold with a period in its tier's color, x2 when stacked, the tier's name after a legendary one; the panel's title the same, plain");
        var apprentice = One("apprentice", "fortified");
        string damage = CardDefOverrideRules.Text(apprentice, "esES", "Inflige $3 de daño.", tag => null);
        Check(damage.StartsWith(N("Aprendiz") + " " + N("Fortificado")) && damage.Contains("$3"),
            "on a card with a $ or # number the names keep their color (CardDefOverrides tokenizes it before the client's number pass): " + damage);
        Check(CardDefOverrideRules.Text(apprentice, "esES", "Roba una carta.", tag => tag == 217 ? "Último aliento" : null)
            == N("Aprendiz") + " " + N("Fortificado") + "\nRoba una carta.", "Apprentice and Fortified: their names on one line, nothing else added");
        Check(Panels(apprentice, "esES", tag => tag == 217 ? "Último aliento" : null)
            == "Aprendiz: <b>Último aliento:</b> Añade una Moneda a tu mano. | Fortificado: Al jugarla, obtienes 2 de Armadura.",
            "their panels explain them, with the client's keyword word");
        Check(CardDefOverrideRules.Text(One("cost-1"), null, "[x]Deal $6\ndamage.", tag => null) == "[x]" + N("Cheap") + "\nDeal $6\ndamage.",
            "a hand-laid text keeps its [x] first, the names after it");

        var held = new Dictionary<string, List<string>> {
            { "EX1_393", new List<string> { "lifesteal", "taunt" } },
            { "CS2_106", new List<string> { "durability" } },
            { "CS2_029", new List<string> { "cost-1" } },
            { "EMPTY", new List<string>() },
        };
        var result = RunAffixDisplay.Build(held, null);
        Check(result.Entries.Count == 3 && result.Unknown.Count == 0 && result.Ambiguous.Count == 0, "one entry per affixed id, none for an id with no affix");
        var amani = result.Entries.Single(e => e.CardId == "EX1_393");
        Check(amani.AddKeywords.SequenceEqual(new[] { 685, 190 }), "keywords in the order won");
        Check(CardDefOverrideRules.Text(amani, null, "Has +3 Attack while damaged.", tag => null)
            == N("Lifesteal") + " " + N("Taunt") + "\nHas +3 Attack while damaged.", "keyword affixes show the client's keyword, in their tier's color");
        Check(Panels(amani, null, tag => null) == "",
            "keyword affixes have no panel of their own (the client adds its keyword panel from the tag)");
        var axe = result.Entries.Single(e => e.CardId == "CS2_106");
        Check(string.Join(",", CardDefOverrideRules.TagWrites(axe, tag => tag == 45 ? 2 : 0).Select(w => w.Key + "=" + w.Value)) == "45=3",
            "durability adds 1 to the weapon's HEALTH (its Durability on the client)");
        var fireball = result.Entries.Single(e => e.CardId == "CS2_029");
        Check(CardDefOverrideRules.TagWrites(fireball, tag => 4)[0].Value == 3 && CardDefOverrideRules.Refusal(fireball, CardDefOverrideRules.Spell) == null,
            "cost-1 makes a 4-mana spell cost 3");
        Check(CardDefOverrideRules.Text(fireball, null, "Deal $6 damage.", tag => null) == N("Cheap") + "\nDeal $6 damage."
            && Panels(fireball, null, tag => null) == "Cheap: Costs (1) less.", "a cost affix: its name on the card, the amount on its panel");

        // Numbers stack; everything else shows once, as the engine applies it.
        var stacked = One("cost-1", "cost-1", "cost-2", "taunt", "taunt", "veteran", "reinforced", "sharpened");
        Check(Writes(stacked, tag => tag == 48 ? 6 : tag == 47 ? 2 : tag == 45 ? 3 : 0) == "48=2,47=4,45=6,190=1",
            "cost-1 twice and cost-2 take 4 off, veteran+sharpened add 2 Attack, veteran+reinforced 3 Health, Taunt once");
        Check(CardDefOverrideRules.Text(stacked, null, "", tag => null)
            == string.Join(" ", N("Cheap x2"), N("Bargain"), N("Taunt"), N("Veteran"), N("Reinforced"), N("Sharpened")),
            "a stacked number is one name with its count; a held keyword is named once");
        Check(Panels(stacked, null, tag => null) == "Cheap x2: Costs (2) less. | Bargain: Costs (2) less. | Veteran: +1/+1. | "
            + "Reinforced: +2 Health. | Sharpened: +1 Attack.", "each affix's panel, a stacked one with its total");
        var power = One("spell-damage", "empowered", "spell-damage");
        Check(Writes(power, tag => tag == 192 ? 1 : 0) == "192=5", "Spell Damage stacks on the printed amount (1 + 1 + 2 + 1)");
        Check(CardDefOverrideRules.Text(power, null, "", tag => null) == N("Spell Damage +2") + " " + N("Spell Damage +2")
            && Panels(power, null, tag => null) == "", "each Spell Damage affix shows the client's keyword with its own amount, no panel of its own");
        Check(One("sharpened").TagDeltas[47] == 1 && CardDefOverrideRules.Refusal(One("sharpened"), CardDefOverrideRules.Weapon) == null,
            "sharpened adds Attack to a weapon too");

        // Effects: the name on the card, in hand and in the match (same raw text), the effect on the panel.
        var forged = One("spellforged", "taunt");
        Check(CardDefOverrideRules.Text(forged, "esMX", "Texto.", tag => tag == 190 ? "Provocar" : null) == N("Forjado en hechizos") + " " + N("Provocar") + "\nTexto."
            && Panels(forged, "esMX", tag => tag == 190 ? "Provocar" : null)
            == "Forjado en hechizos: Cada vez que lanzas un hechizo, obtiene +1/+1.", "Spellforged in Spanish, in the order won; Taunt in the client's word");
        Check(Panels(One("resourceful"), null, tag => null) == "Resourceful: Draw a card.", "Resourceful's panel");
        Check(Panels(One("potent", "overcharged"), null, tag => null)
            == "Potent: <b>Spell Damage +1</b> for this spell only. | Overcharged: <b>Spell Damage +3</b> for this spell only.", "Potent and Overcharged each on their panel");
        Check(Panels(One("scholar", "last-gift"), null, tag => null)
            == "Scholar: <b>Battlecry:</b> Draw a card. | Last Gift: <b>Deathrattle:</b> Restore 2 Health to your hero.", "Battlecry and Deathrattle effects");
        Check(Writes(One("scholar", "apprentice"), tag => 0) == "217=1,218=1", "Battlecry and Deathrattle effects set their tags quietly (the client's panel too)");
        Check(One("vengeance").AddKeywords.Length == 0 && One("vengeance").SetTags.Count == 0 && One("vengeance").Lines.Count == 0,
            "a trigger effect is a name and a panel only");

        var deathrattle = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "D", new List<string> { "deathrattle-copy", "spell-damage", "elusive" } } }, null).Entries.Single();
        Check(CardDefOverrideRules.Text(deathrattle, null, "", tag => null) == N("Mirrored") + " " + N("Spell Damage +1") + " " + N("Elusive"), "names in the order won");
        Check(Panels(deathrattle, "esMX", tag => tag == 217 ? "Último aliento" : null) == "Reflejado: <b>Último aliento:</b> Invoca una copia normal de este esbirro (sin afijos).",
            "Spanish panel with the client's keyword word");
        Check(string.Join(",", CardDefOverrideRules.TagWrites(deathrattle, tag => 0).Select(w => w.Key + "=" + w.Value)) == "192=1,311=1,217=1,332=1",
            "the tags: SPELLPOWER, CANT_BE_TARGETED_BY_SPELLS, then DEATHRATTLE and CANT_BE_TARGETED_BY_HERO_POWERS");
        var discover = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "B", new List<string> { "battlecry-discover" } } }, null).Entries.Single();
        Check(Panels(discover, null, tag => null) == "Curious: <b>Battlecry:</b> <b>Discover</b> a card.", "Battlecry: Discover a card.");

        // Offered cards: their rolled affix shows on top of what the id holds, while the offer is on screen.
        var offer = RunAffixDisplay.Build(held, new[] {
            Offer("EX1_393", "rush"), Offer("NEW1", "divine-shield"), Offer("PLAIN", null), Offer("PLAIN2", ""),
            Offer("TWICE", "taunt"), Offer("TWICE", "stealth"), Offer("SAME", "rush"), Offer("SAME", "rush"), Offer("EX1_393", "lifesteal") });
        Check(offer.Entries.Single(e => e.CardId == "EX1_393").AddKeywords.SequenceEqual(new[] { 685, 190, 791 }),
            "an offered affix joins what the id holds; one it holds already is not shown twice");
        Check(offer.Entries.Single(e => e.CardId == "NEW1").AddKeywords.SequenceEqual(new[] { 194 }), "an offered card with no affix yet shows its rolled one");
        Check(offer.Entries.All(e => e.CardId != "PLAIN" && e.CardId != "PLAIN2"), "an offered card that rolled nothing shows nothing");
        Check(offer.Ambiguous.SequenceEqual(new[] { "TWICE" }) && offer.Entries.All(e => e.CardId != "TWICE"),
            "an id offered with two different new affixes shows none of them and is reported");
        Check(offer.Entries.Single(e => e.CardId == "SAME").AddKeywords.SequenceEqual(new[] { 791 }), "the same affix offered twice is one affix");
        Check(offer.Signature != result.Signature && RunAffixDisplay.Build(held, null).Signature == result.Signature,
            "the signature changes with the offer and repeats for the same table");

        var unknown = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "U", new List<string> { "future-affix", "taunt" } } }, null);
        Check(unknown.Unknown.SequenceEqual(new[] { "future-affix" }) && unknown.Entries.Single().AddKeywords.SequenceEqual(new[] { 190 }),
            "an affix the display does not know is reported and left out, the rest still shows");
        Check(RunAffixDisplay.Build(null, null).Entries.Count == 0 && RunAffixDisplay.Build(null, null).Signature == "", "no run state is an empty table");

        // remix 8.15: per copy. One definition per id: what every copy holds shows on the card; what only some hold shows by
        // name with "k/n", with its panel, and no keyword or number.
        KeyValuePair<List<string>, bool> Copy(bool golden, params string[] affixes) => new KeyValuePair<List<string>, bool>(affixes.ToList(), golden);
        var summary = RunAffixDisplay.Summarize(new Dictionary<string, List<KeyValuePair<List<string>, bool>>> {
            { "C", new List<KeyValuePair<List<string>, bool>> { Copy(false, "taunt", "cost-1"), Copy(false, "taunt", "rush"), Copy(false, "taunt") } },
            { "G", new List<KeyValuePair<List<string>, bool>> { Copy(true, "taunt", "potent") } },
            { "P", new List<KeyValuePair<List<string>, bool>> { Copy(false), Copy(false) } } });
        Check(summary.Full["C"].SequenceEqual(new[] { "taunt" }) && summary.Partial["C"]["cost-1"] == "1/3" && summary.Partial["C"]["rush"] == "1/3"
            && summary.Plus.SetEquals(new[] { "G" }) && !summary.Full.ContainsKey("P") && !summary.Partial.ContainsKey("P"),
            "per copy: Taunt on every copy is the card's, Cheap and Rush are 1 of 3; a lone golden copy shows its +");
        var perCopy = RunAffixDisplay.Build(summary.Full, null, null, summary.Plus, summary.Partial.ToDictionary(p => p.Key, p => p.Value),
            id => id == "G" ? "SPELL" : "MINION");
        CardDefOverride c = perCopy.Entries.Single(e => e.CardId == "C");
        Check(c.AddKeywords.SequenceEqual(new[] { 190 }) && !c.TagDeltas.ContainsKey(CardDefOverrideRules.Cost)
            && c.Plates.Select(p => p.Name["esES"]).SequenceEqual(new[] { "{k:190}", "Barato (1/3)", "{k:791} (1/3)" }),
            "per copy: the card has Taunt; Cheap and Rush show by name with 1/3 and change nothing ("
            + string.Join(", ", c.Plates.Select(p => p.Name["esES"])) + ")");
        Check(Panels(c, "esES", k => "kw" + k).Contains("Barato (1/3): Cuesta (1) menos."), "per copy: a partial affix still has its panel");
        CardDefOverride g = perCopy.Entries.Single(e => e.CardId == "G");
        Check(g.Plates.Select(p => p.Name["enUS"]).SequenceEqual(new[] { "Guardian+", "Potent+" })
            && Panels(g, "enUS", k => "kw" + k).Contains("Guardian+: Has <b>kw190</b>, <b>kw194</b>.")
            && Panels(g, "enUS", k => "kw" + k).Contains("Potent+: <b>kw192 +2</b> for this spell only."),
            "golden +: the names get a + and the panels say what the + does (" + Panels(g, "enUS", k => "kw" + k) + ")");
        Check(perCopy.Signature.Contains("G+:") && perCopy.Signature.Contains("cost-1=1/3"), "per copy: the signature changes with + and the shares");
        Check(RunAffixDisplay.KnownAffixes.All(a => RunAffixDisplay.HasName(a)), "golden +: every affix has a name for its +");
        Check(RunAffixDisplay.PlusText("windfury", "MINION")[0].Contains("{k:1207}") && RunAffixDisplay.PlusText("windfury", "WEAPON")[0].Contains("+1 Attack")
            && RunAffixDisplay.PlusText("windfury", "SPELL")[1].Contains("Cuesta (1) menos") && RunAffixDisplay.PlusText("veteran", "MINION") == null,
            "golden +: a keyword steps up on a minion, a weapon gains Attack, a spell costs less; what golden doubles stays");

        DeckListBesideAnOffer();
    }

    // remix 8.16 (in game: the deck list's Nascent Bolt showed the offered copy's Lifesteal). The client knows one definition
    // per card id and the table shows the offered copy on it; the deck list gets its own entry for an offered id the deck
    // holds (RunAffixDisplay.DeckEntries), so each shows its own affixes.
    private static void DeckListBesideAnOffer()
    {
        KeyValuePair<List<string>, bool> Copy(params string[] affixes) => new KeyValuePair<List<string>, bool>(affixes.ToList(), false);
        var copies = new Dictionary<string, List<KeyValuePair<List<string>, bool>>> {
            { "BOLT", new List<KeyValuePair<List<string>, bool>> { Copy("refund") } },
            { "WALL", new List<KeyValuePair<List<string>, bool>> { Copy("taunt"), Copy("taunt") } },
            { "AXE", new List<KeyValuePair<List<string>, bool>> { Copy("durability") } },
            { "PLAIN", new List<KeyValuePair<List<string>, bool>> { Copy() } },
            { "OTHER", new List<KeyValuePair<List<string>, bool>> { Copy("rush") } } };
        var deckIds = copies.Keys.ToList();
        // What NativeRunAffixDisplay.Refresh shows: an offered card is a new copy (its id's held summary is dropped), a
        // legendary gift goes on top of the copies.
        RunAffixDisplay.Result Shown(bool gift, params KeyValuePair<string, string>[] offer)
        {
            var summary = RunAffixDisplay.Summarize(copies);
            if (!gift)
                foreach (string card in offer.Where(o => !string.IsNullOrEmpty(o.Value)).Select(o => o.Key).Distinct().ToList())
                { summary.Full.Remove(card); summary.Partial.Remove(card); summary.Plus.Remove(card); }
            return RunAffixDisplay.Build(summary.Full, offer, null, summary.Plus, summary.Partial.ToDictionary(p => p.Key, p => p.Value));
        }
        Dictionary<string, CardDefOverride> DeckList(RunAffixDisplay.Result shown, out string signature) =>
            RunAffixDisplay.DeckEntries(shown, RunAffixDisplay.Summarize(copies), deckIds, out signature);
        string Plates(CardDefOverride entry) => entry == null ? "(plain)" : string.Join(", ", entry.Plates.Select(p => p.Name["enUS"]));

        // Loot: the deck holds Bolt with Refund, the offer shows Bolt with Lifesteal.
        var loot = Shown(false, Offer("BOLT", "lifesteal"), Offer("OTHER", null));
        var lootList = DeckList(loot, out string lootSignature);
        CardDefOverride offered = loot.Entries.Single(e => e.CardId == "BOLT");
        Check(offered.AddKeywords.Contains(685) && !Plates(offered).Contains("Refund"), "deck list: the table keeps the offered copy's affix for the offer (" + Plates(offered) + ")");
        Check(lootList.Keys.SequenceEqual(new[] { "BOLT" }) && lootList["BOLT"] != null && !lootList["BOLT"].AddKeywords.Contains(685)
            && Plates(lootList["BOLT"]) == Plates(One("refund")),
            "deck list: beside a loot offer of Bolt with Lifesteal, the deck's Bolt shows its Refund (" + Plates(lootList["BOLT"]) + ")");
        Check(lootSignature.StartsWith("BOLT:") && lootSignature.Contains("refund"), "deck list: its signature names the id and what the deck shows (" + lootSignature + ")");
        Check(!lootList.ContainsKey("OTHER") && !lootList.ContainsKey("WALL"), "deck list: an id offered with no affix, and an id not offered, read the table");

        // An offered affix on a card whose deck copies hold none: the deck list's copies show plain.
        var plain = DeckList(Shown(false, Offer("PLAIN", "taunt")), out _);
        Check(plain.ContainsKey("PLAIN") && plain["PLAIN"] == null, "deck list: a plain deck card offered with Taunt shows plain in the deck list");

        // A legendary gift shows on top of the copies; the deck list shows the copies without it.
        var giftShown = Shown(true, Offer("WALL", "rush"));
        var gift = DeckList(giftShown, out _);
        Check(giftShown.Entries.Single(e => e.CardId == "WALL").AddKeywords.SequenceEqual(new[] { 190, 791 })
            && gift["WALL"] != null && gift["WALL"].AddKeywords.SequenceEqual(new[] { 190 }),
            "deck list: a legendary gift's Rush shows on the offer, the deck's copies keep Taunt alone (" + Plates(gift["WALL"]) + ")");

        // Shop, lab and event pages pack up to three affixes in one slot; numbers an affix writes (cost, Durability) follow.
        var shop = Shown(false, Offer("AXE", "cost-1|reinforced"), Offer("BOLT", "taunt"));
        var shopList = DeckList(shop, out _);
        Func<int, int> printed = tag => tag == CardDefOverrideRules.Cost ? 3 : tag == CardDefOverrideRules.Health ? 2 : 0;
        string shopWrites = Writes(shop.Entries.Single(e => e.CardId == "AXE"), printed), deckWrites = Writes(shopList["AXE"], printed);
        Check(shopWrites.Contains(CardDefOverrideRules.Cost + "=2") && shopWrites.Contains(CardDefOverrideRules.Health + "=4")
            && !deckWrites.Contains(CardDefOverrideRules.Cost + "=") && deckWrites.Contains(CardDefOverrideRules.Health + "=3")
            && shopList.ContainsKey("BOLT") && Plates(shopList["BOLT"]) == Plates(One("refund")),
            "deck list: a shop slot's Cheap and Reinforced change the offer's numbers, the deck's Axe keeps its own Durability +1 ("
            + shopWrites + " / " + deckWrites + ")");

        // No offer, or an offer that shows nothing new: the table is the deck list's.
        var none = DeckList(Shown(false), out string noneSignature);
        Check(none.Count == 0 && noneSignature == "", "deck list: with no offer the deck list reads the table");
        var same = DeckList(Shown(true, Offer("WALL", "taunt")), out _);
        Check(same.Count == 0, "deck list: a gift of an affix the copies hold changes nothing");
    }
}
