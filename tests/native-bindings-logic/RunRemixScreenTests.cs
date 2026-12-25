// Remix: remix.8 on the client's Dungeon Run screen and cards (plugin/RunRemixScreen.cs): the save subkeys for the run's hero
// power and anomaly, offers with fewer than three options, the Ascension button, the legendary and mythic looks and the tier's
// name on the affix line (RunAffixDisplay). Client-free.
internal static class RunRemixScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run remix screen: " + name);
        Console.WriteLine("PASS run remix screen: " + name);
    }

    private static string Values(IEnumerable<KeyValuePair<int, long[]>> values) =>
        string.Join(" ", values.Select(p => p.Key + "=" + string.Join(",", p.Value)));

    internal static void Run()
    {
        // Save subkeys: DUNGEON_CRAWL_HERO_POWER, DUNGEON_CRAWL_IS_ANOMALY_MODE, DUNGEON_CRAWL_CURRENT_ANOMALY_MODE_CARD.
        Func<string, int> dbf = id => id == "HP" ? 100 : id == "DALA_852" ? 200 : 0;
        Check(!RunRemixScreen.GainedMoreThanPicked(10, 13, 4, true) && RunRemixScreen.GainedMoreThanPicked(10, 15, 4, true)
            && !RunRemixScreen.GainedMoreThanPicked(10, 11, 1, false) && RunRemixScreen.GainedMoreThanPicked(10, 13, 1, false)
            && !RunRemixScreen.GainedMoreThanPicked(10, 9, 1, false) && !RunRemixScreen.GainedMoreThanPicked(-1, 13, 1, false),
            "the deck list is rebuilt when a pick brought more cards than its own (a loot bucket's title is no card)");
        Check(Values(RunRemixScreen.SaveValues(true, "HP", "DALA_852", dbf)) == "376=100 377=1 243=200",
            "an active run shows its hero power and its anomaly");
        Check(Values(RunRemixScreen.SaveValues(true, null, null, dbf)) == "376= 377=0 243=",
            "no power and no anomaly: the three subkeys are sent empty, so nothing stale stays");
        Check(Values(RunRemixScreen.SaveValues(false, "HP", "DALA_852", dbf)) == "376= 377=0 243=", "no active run shows neither");
        Check(Values(RunRemixScreen.SaveValues(true, "UNKNOWN", "UNKNOWN", dbf)) == "376= 377=0 243=",
            "a card the client has no id for is not sent (no anomaly mode without its card)");

        // Offers with fewer than three options.
        Check(RunRemixScreen.OfferSlots(3).SequenceEqual(new[] { 0f, 1f, 2f }) && RunRemixScreen.OfferSlots(0).SequenceEqual(new[] { 0f, 1f, 2f }),
            "three options (or none) keep the client's own layout");
        Check(RunRemixScreen.OfferSlots(2).SequenceEqual(new[] { 0.5f, 1.5f, -1f }), "two options sit between the three places; the third slot hides");
        Check(RunRemixScreen.OfferSlots(1).SequenceEqual(new[] { 1f, -1f, -1f }), "one option takes the middle place");
        Check(RunRemixScreen.LootShown(new List<long> { 1, 2, 3 }, new List<long> { 4, 5 }, new List<long>()) == 2
            && RunRemixScreen.LootShown(new List<long> { 0, 2 }, null, new List<long> { 7 }) == 1,
            "a loot slot counts when it has cards after its title");

        // Ascension.
        Check(RunRemixScreen.NextAscension(0, 0) == 0, "nothing unlocked: the button stays at 0");
        Check(RunRemixScreen.NextAscension(0, 3) == 1 && RunRemixScreen.NextAscension(2, 3) == 3 && RunRemixScreen.NextAscension(3, 3) == 0,
            "a press moves to the next unlocked level and back to 0 after the highest");
        Check(RunRemixScreen.NextAscension(7, 3) == 0, "a level above the unlocked ones goes back to 0");
        Check(RunRemixScreen.AscensionLabel(4, "enUS") == "Ascension 4" && RunRemixScreen.AscensionLabel(4, "esMX") == "Ascensión 4",
            "the button names the level in the client's language");
        Check(RunRemixScreen.AscensionLockedHint(0, 10, "enUS") == "Win a run at Ascension 0 to unlock Ascension 1."
            && RunRemixScreen.AscensionLockedHint(10, 10, "esES").StartsWith("Todos"), "the hint says how to unlock the next level");

        // Looks.
        Check(RunRemixScreen.HighestTier(new[] { "common", "legendary", null }) == "legendary"
            && RunRemixScreen.HighestTier(new[] { "legendary", "mythic" }) == "mythic" && RunRemixScreen.HighestTier(new[] { "epic" }) == null,
            "mythic beats legendary; the other tiers have no look");
        Check(RunRemixScreen.AffixPremium("mythic", true, true) == RunRemixScreen.Diamond
            && RunRemixScreen.AffixPremium("mythic", false, true) == RunRemixScreen.Signature
            && RunRemixScreen.AffixPremium("mythic", false, false) == RunRemixScreen.Normal,
            "mythic shows Diamond, else Signature, else Normal");
        Check(RunRemixScreen.AffixPremium("legendary", true, true) == RunRemixScreen.Signature
            && RunRemixScreen.AffixPremium("legendary", true, false) == RunRemixScreen.Normal,
            "legendary shows Signature only");
        Check(new[] { "mythic", "legendary", "epic", null }.All(t => new[] { true, false }.All(d => new[] { true, false }
            .All(s => RunRemixScreen.AffixPremium(t, d, s) != RunRemixScreen.Golden))), "no affix look is Golden (Golden means a triple merge)");
        var deck = new List<long> { 5, 7, 5, 5, 9 };
        Check(RunRemixScreen.DeckPremiums(deck, new Dictionary<long, int> { { 5, 1 } }, id => id == 7 ? RunRemixScreen.Signature : 0)
            .SequenceEqual(new[] { 1, 3, 0, 0, 0 }), "the deck list: one golden copy of 5, the legendary look on 7, the rest Normal");
        Check(RunRemixScreen.DeckPremiums(deck, null, null).All(p => p == 0), "no golden copies and no looks: all Normal");

        // The tier's color on the affix's name and, for legendary and mythic, the tier's name after it (card and panel).
        Func<string, string, string> tiers = (card, affix) => affix == "multiplier" || affix == "legacy" ? "legendary" : affix == "cost-0" ? "mythic" : "common";
        string PanelsOf(CardDefOverride entry, string locale, Func<int, string> keywordName) =>
            string.Join(" | ", CardDefOverrideRules.PanelTexts(entry, locale, keywordName).Select(p => p.Key + ": " + p.Value));
        var legendary = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "M", new List<string> { "taunt", "multiplier" } } }, null, tiers).Entries.Single();
        Check(CardDefOverrideRules.Text(legendary, null, "", tag => null)
            == "<color=#0F6E0F><b>Taunt.</b></color> <color=#B04A00><b>Multiplier.</b></color>"
            && PanelsOf(legendary, null, tag => null) == "Multiplier: Whenever this attacks, summon a plain copy of it (no affixes).",
            "a legendary affix's name carries its tier, in the legendary color, on the card and on its panel");
        Check(CardDefOverrideRules.Text(legendary, "esES", "", tag => tag == 190 ? "Provocar" : null)
            == "<color=#0F6E0F><b>Provocar.</b></color> <color=#B04A00><b>Multiplicador.</b></color>"
            && PanelsOf(legendary, "esES", tag => tag == 190 ? "Provocar" : null)
            == "Multiplicador: Cada vez que ataca, invoca una copia normal de sí mismo (sin afijos).", "the tier in Spanish");
        var deathrattle = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "M", new List<string> { "legacy" } } }, null, tiers).Entries.Single();
        Check(PanelsOf(deathrattle, null, tag => null) == "Legacy: <b>Deathrattle:</b> Shuffle 3 golden copies of this (no affixes) into your deck.",
            "a legendary Deathrattle's panel");
        var mythic = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "S", new List<string> { "cost-0" } } }, null, tiers).Entries.Single();
        Check(mythic.Cost == 0 && CardDefOverrideRules.Text(mythic, null, "Draw a card.", tag => null) == "<color=#B00000><b>Free.</b></color>\nDraw a card."
            && PanelsOf(mythic, null, tag => null) == "Free: Costs (0).", "a mythic number affix: its name in the mythic color, the cost on its panel");
        var untiered = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "M", new List<string> { "multiplier" } } }, null).Entries.Single();
        Check(CardDefOverrideRules.Text(untiered, null, "", tag => null) == "<color=#0F6E0F><b>Multiplier.</b></color>"
            && PanelsOf(untiered, null, tag => null) == "Multiplier: Whenever this attacks, summon a plain copy of it (no affixes).",
            "without tiers the name is in the common color, with no tier name");

        // Challenges: the card's name, its text once accepted, and the treasure screen's title.
        var lean = RunRemixScreen.ChallengeName("lean-deck");
        Check(lean["enUS"] == "Challenge: Lean Deck" && lean["esMX"] == "Desafío: Mazo liviano"
            && RunRemixScreen.ChallengeName("some-new-one")["enUS"] == "Challenge: Some New One", "a challenge card is named after its challenge");
        var named = new CardDefOverride { CardId = "DAL_366t1", Cost = 0, Name = lean };
        Check(CardDefOverrideRules.NameFor(named, "esES") == "Desafío: Mazo liviano" && CardDefOverrideRules.NameFor(named, "frFR") == "Challenge: Lean Deck"
            && CardDefOverrideRules.NameFor(named, null) == "Challenge: Lean Deck" && CardDefOverrideRules.NameFor(new CardDefOverride { CardId = "X" }, "enUS") == null,
            "a written name per locale, English for any other, none without a name");
        var texts = new Dictionary<string, string> { { "enUS", "<b>Challenge:</b> x." }, { "esES", "<b>Desafío:</b> x." } };
        Check(RunRemixScreen.AcceptedChallengeText(texts, false)["enUS"] == "<b>Challenge:</b> x.\n<i>Accepted: in progress.</i>"
            && RunRemixScreen.AcceptedChallengeText(texts, true)["esES"].EndsWith("<b>¡Cumplido!</b> El premio ya te tocó."),
            "the accepted challenge says whether it is met");
        // The treasure screen's title names each offer kind, in the client's language (es* is Spanish).
        Check(RunRemixScreen.OfferHeader("HeroPower", null, "esES") == "Elegí tu poder de héroe"
            && RunRemixScreen.OfferHeader("Challenge", "legendary", "esMX") == "Elegí un desafío"
            && RunRemixScreen.OfferHeader("Challenge", "legendary", "enUS") == "Choose a Challenge"
            && RunRemixScreen.OfferHeader("PassiveTreasure", null, "esES") == "Elegí un tesoro"
            && RunRemixScreen.OfferHeader("ActiveTreasure", null, "enUS") == "Choose a Treasure"
            && RunRemixScreen.OfferHeader("CardRemove", null, "esMX") == "Elegí una carta para SACAR de tu mazo"
            && RunRemixScreen.OfferHeader("CardRemove", null, "frFR") == "Choose a card to REMOVE from your deck",
            "hero power, challenge, treasure and removal titles");
        Check(RunRemixScreen.OfferHeader("LootPick", null, "esES", 2, 3) == "Elegí una carta para AGREGAR a tu mazo (2 de 3)"
            && RunRemixScreen.OfferHeader("Draft", null, "enUS", 4, 10) == "Choose a card to ADD to your deck (4 of 10)"
            && RunRemixScreen.OfferHeader("CardPick", null, "esMX") == "Elegí una carta para AGREGAR a tu mazo"
            && RunRemixScreen.OfferHeader("LootPick", null, "esES", 0, 3) == "Elegí una carta para AGREGAR a tu mazo",
            "a card that joins the deck says ADD, with the pick's number when there is a run of picks");
        Check(RunRemixScreen.OfferHeader("LegendaryGift", "legendary", "esMX") == "Elegí una carta para darle un afijo legendario"
            && RunRemixScreen.OfferHeader("LegendaryGift", null, "esES") == "Elegí una carta para darle un afijo legendario"
            && RunRemixScreen.OfferHeader("LegendaryGift", "mythic", "enUS") == "Choose a card to get a Mythic affix"
            && RunRemixScreen.OfferHeader("Loot", null, "enUS") == null, "the gift's title names its tier; a loot bundle offer keeps the client's");
        Check(RunRemixScreen.LeadingCount(new[] { "LootPick", "LootPick", "CardRemove", "LootPick" }, "LootPick") == 2
            && RunRemixScreen.LeadingCount(new[] { "CardPick" }, "LootPick") == 0 && RunRemixScreen.LeadingCount(null, "Draft") == 0
            && RunRemixScreen.PickNumber(3, 2) == 1 && RunRemixScreen.PickNumber(3, 0) == 3 && RunRemixScreen.PickNumber(1, 0) == 0
            && RunRemixScreen.PickNumber(3, 3) == 0 && RunRemixScreen.PickNumber(0, 0) == 0,
            "the pick's number: the run's picks of that kind still to come after this one");
        Check(RunRemixScreen.OfferHeader("BossRelic", null, "esES") == "Elegí una reliquia legendaria" && RunRemixScreen.OfferHeader("BossRelic", null, "enUS") == "Choose a Legendary Relic"
            && !RunRemixScreen.OwnsChoice("BossRelic"), "remix 8.19: an enhanced boss's relic pick has its title; the client's treasure screen takes it as a treasure");

        Check(RunRemixScreen.OfferHeader("Training", null, "esES") == "Elegí un poder de héroe especial" && RunRemixScreen.OfferHeader("Training", null, "enUS") == "Choose a special Hero Power"
            && RunRemixScreen.KeepPowerLabel("esMX") == "Dejar el mío" && RunRemixScreen.KeepPowerLabel("enUS") == "Keep mine" && RunRemixScreen.OwnsChoice("Training"),
            "remix 9.3: the training has its title, and Skip says it keeps the run's power; the power flies to the portrait, not into the deck");

        // Who makes the choice: the plugin for offers where nothing joins the deck as a new card, the client otherwise.
        Check(new[] { "HeroPower", "Challenge", "Anomaly", "LegendaryGift", "CardRemove" }.All(RunRemixScreen.OwnsChoice)
            && !new[] { "Loot", "LootPick", "CardPick", "Draft", "PassiveTreasure", "ActiveTreasure" }.Any(RunRemixScreen.OwnsChoice),
            "hero power, challenge, anomaly, gift and removal skip the client's treasure code (no card flies into the deck)");
        // The anomaly choice (remix.8.3): its title, and Skip names what declining does.
        Check(RunRemixScreen.OfferHeader("Anomaly", null, "esES") == "Elegí una anomalía" && RunRemixScreen.OfferHeader("Anomaly", null, "enUS") == "Choose an Anomaly"
            && RunRemixScreen.NoAnomalyLabel("esMX") == "Sin anomalía" && RunRemixScreen.NoAnomalyLabel("enUS") == "No anomaly"
            && RunRemixScreen.AnomalyBannerHeadline("esES") == "Anomalía" && RunRemixScreen.AnomalyBannerCaption("enUS") == "Active for the whole run",
            "the anomaly offer's title and its Skip label, in the client's language");
        Check(new[] { "Draft", "CardPick", "LootPick" }.All(RunRemixScreen.ShowsArchetypes)
            && !new[] { "Loot", "CardRemove", "HeroPower", "PassiveTreasure" }.Any(RunRemixScreen.ShowsArchetypes),
            "archetype lines show on single cards that join the deck");

        // Archetypes: the card's own tags, counted in the deck.
        Func<Dictionary<int, int>, Func<int, int>> tags = map => t => map.TryGetValue(t, out int v) ? v : 0;
        var tauntBeast = RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 190, 1 }, { 217, 1 }, { 202, 4 } }), new[] { 20 });
        Check(tauntBeast.SequenceEqual(new[] { "kw:190", "kw:217", "race:20" }), "a minion: its keywords, then its minion type");
        Check(RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 5 }, { 1635, 2 }, { 685, 1 } }), null)
            .SequenceEqual(new[] { "kw:685", "type:5", "school:2" }), "a spell: its keywords, Spell and its school");
        Check(RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 7 } }), null).SequenceEqual(new[] { "type:7" })
            && RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 4 } }), new[] { 26, 0 }).SequenceEqual(new[] { "race:26" })
            && RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 4 } }), new[] { 20, 26, 14 }).SequenceEqual(new[] { "race:26" })
            && RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 4 }, { 192, 1 } }), new[] { 24, 14 })
                .SequenceEqual(new[] { "kw:192", "race:24", "race:14" }),
            "a weapon; an 'All' minion is 'All' alone (whatever else the client lists); two types count as both");
        var deckKeys = new List<IEnumerable<string>> {
            new[] { "kw:190" }, new[] { "kw:190", "race:20" }, new[] { "kw:190" }, new[] { "race:20" }, new[] { "type:5" }, new string[0] };
        var shared = RunRemixScreen.Archetypes(tauntBeast, deckKeys);
        Check(shared.Select(p => p.Key + "=" + p.Value).SequenceEqual(new[] { "kw:190=3", "race:20=2" }),
            "the archetypes the card shares with the deck, the biggest first; Deathrattle (none in the deck) is left out");
        Check(RunRemixScreen.Archetypes(new[] { "a", "b", "c", "d" }, new List<IEnumerable<string>> { new[] { "a", "b", "c", "d" } }).Count == 3
            && RunRemixScreen.Archetypes(new[] { "a", "b" }, new List<IEnumerable<string>> { new[] { "b" }, new[] { "a" } })
                .Select(p => p.Key).SequenceEqual(new[] { "a", "b" })
            && RunRemixScreen.Archetypes(tauntBeast, null).Count == 0, "at most three; a tie keeps the card's order; an empty deck shares nothing");
        Func<string, string> names = key => key == "kw:190" ? "Provocar" : key == "race:20" ? "Bestia" : key == "boom" ? throw new Exception("x") : null;
        Check(RunRemixScreen.ArchetypeLine(shared, names) == "Provocar (3), Bestia (2)"
            && RunRemixScreen.ArchetypeLine(new[] { new KeyValuePair<string, int>("type:99", 4), new KeyValuePair<string, int>("boom", 1) }, names) == ""
            && RunRemixScreen.ArchetypeLine(null, names) == "", "the line under the card, in the client's words; a key with no name is left out");

        // Only what the card shares with the deck: tribes and keywords the deck does not have yet are not shown (remix.8.3).
        Func<string, string> words = key => key == "kw:190" ? "Taunt" : key == "kw:217" ? "Deathrattle" : key == "kw:218" ? "Battlecry"
            : key == "kw:415" ? "Discover" : key == "race:20" ? "Beast" : key == "race:24" ? "Dragon" : key == "race:14" ? "Murloc"
            : key == "race:26" ? "All" : key == "type:5" ? "Spell" : null;
        var dragon = RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 218, 1 }, { 415, 1 }, { 202, 4 } }), new[] { 24 });
        Check(RunRemixScreen.OfferArchetypes(dragon, deckKeys, words).Count == 0,
            "a Battlecry Discover Dragon in a deck with neither: no tag (nothing shared, nothing marked new)");
        Check(RunRemixScreen.ArchetypeLine(RunRemixScreen.OfferArchetypes(tauntBeast, deckKeys, words), words) == "Taunt (3), Beast (2)",
            "a Taunt Beast in a Taunt and Beast deck: the shared ones");
        var murlocBeast = RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 190, 1 }, { 217, 1 }, { 202, 4 } }), new[] { 20, 14 });
        var threeShared = new List<IEnumerable<string>> { new[] { "kw:190", "kw:217", "race:20" }, new[] { "kw:190", "kw:217" }, new[] { "kw:190" } };
        Check(RunRemixScreen.ArchetypeLine(RunRemixScreen.OfferArchetypes(murlocBeast, threeShared, words), words) == "Taunt (3), Deathrattle (2), Beast (1)",
            "three places, all shared: the Murloc the deck lacks is not shown");
        Check(RunRemixScreen.OfferArchetypes(dragon, null, words).Count == 0 && RunRemixScreen.OfferArchetypes(null, deckKeys, words).Count == 0
            && RunRemixScreen.OfferArchetypes(new[] { "race:99", "kw:190" }, new List<IEnumerable<string>> { new[] { "race:99", "kw:190" } }, words)
                .Select(p => p.Key).SequenceEqual(new[] { "kw:190" }),
            "an empty deck: no tag; a type the client cannot name takes no place");
        // "All" (Amalgam-like minions): counts for every type, and every typed minion counts for it.
        var allDeck = new List<IEnumerable<string>> { new[] { "race:26" }, new[] { "race:20" }, new[] { "race:14", "race:20" }, new[] { "kw:190" } };
        Check(RunRemixScreen.Archetypes(new[] { "race:24" }, allDeck).Select(p => p.Key + "=" + p.Value).SequenceEqual(new[] { "race:24=1" })
            && RunRemixScreen.Archetypes(new[] { "race:20" }, allDeck).Select(p => p.Key + "=" + p.Value).SequenceEqual(new[] { "race:20=3" })
            && RunRemixScreen.Archetypes(new[] { "race:26" }, allDeck).Select(p => p.Key + "=" + p.Value).SequenceEqual(new[] { "race:26=3" })
            && RunRemixScreen.ArchetypeLine(RunRemixScreen.OfferArchetypes(new[] { "race:26" }, new List<IEnumerable<string>> { new[] { "kw:190" } }, words), words) == "",
            "'All' counts for every minion type and every typed minion counts for 'All'");
        Check(RunRemixScreen.ArchetypeKind("race:24") == "race" && RunRemixScreen.ArchetypeKind("kw:415") == "kw"
            && RunRemixScreen.ArchetypeKind("type:5") == "other" && RunRemixScreen.ArchetypeKind("school:2") == "other",
            "a ribbon's kind: tribe, keyword or other");

        // Thief (remix): a list of cards, named by the remix; it counts like any archetype.
        var burglar = RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 218, 1 }, { 415, 1 }, { 202, 4 } }), new[] { 23 }, "DAL_416");
        Check(burglar.SequenceEqual(new[] { "thief", "kw:218", "kw:415", "race:23" })
            && !RunRemixScreen.ArchetypeKeys(tags(new Dictionary<int, int> { { 202, 4 } }), null, "CS2_182").Contains("thief")
            && RunRemixScreen.ArchetypeKind("thief") == "other"
            && RunRemixScreen.ThiefName("esMX") == "Ladrón" && RunRemixScreen.ThiefName("enUS") == "Thief",
            "a Thief card's key comes first; any other card has none; the name in the client's language");
        Func<string, string> thiefWords = key => key == "thief" ? "Thief" : words(key);
        var thiefDeck = new List<IEnumerable<string>> { new[] { "thief" }, new[] { "thief", "kw:218" }, new[] { "kw:190" } };
        Check(RunRemixScreen.ArchetypeLine(RunRemixScreen.OfferArchetypes(burglar, thiefDeck, thiefWords), thiefWords) == "Thief (2), Battlecry (1)",
            "a Thief card offered to a deck with two: Thief (2)");
        // The list is the Rogue and neutral picks tagged "steal" (remix/pool/picks), no more and no less.
        string root = RepoRoot.Find("remix/pool/picks/rogue.json");
        Check(root != null, "remix/pool/picks found");
        var tagged = new SortedSet<string>(StringComparer.Ordinal);
        foreach (string file in new[] { "rogue", "neutral-std", "neutral-wild" })
            using (var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "remix", "pool", "picks", file + ".json"))))
                foreach (var pick in doc.RootElement.GetProperty("picks").EnumerateArray())
                    if (pick.GetProperty("tags").EnumerateArray().Any(t => t.GetString() == "steal")) tagged.Add(pick.GetProperty("id").GetString());
        var listed = new SortedSet<string>(RunRemixScreen.ThiefCards, StringComparer.Ordinal);
        Check(tagged.SetEquals(listed), "ThiefCards is the Rogue and neutral picks tagged steal (missing: "
            + string.Join(" ", tagged.Except(listed)) + "; extra: " + string.Join(" ", listed.Except(tagged)) + ")");

        // Extra entries merged with the affix entries of the same card, and their refresh signature.
        var affixed = new CardDefOverride { CardId = "A", Cost = 1 };
        affixed.Lead.Add(new Dictionary<string, string> { { "enUS", "<b>Guardian.</b>" } });
        affixed.Panels.Add(new CardDefPanel { Title = { { "enUS", "Guardian" } }, Body = { { "enUS", "Has <b>Taunt</b>." } } });
        affixed.Lines.Add(new Dictionary<string, string> { { "enUS", "<b>Taunt</b>" } });
        var setEntry = new CardDefOverride { CardId = "A" };
        setEntry.Lines.Add(new Dictionary<string, string> { { "enUS", "set" } });
        var merged = RunRemixScreen.Merge(new[] { affixed, setEntry, named });
        Check(merged.Count == 2 && merged[0].Cost == 1 && merged[0].Lines.Count == 2 && merged[0].Lead.Count == 1 && merged[0].Panels.Count == 1 && merged[1].Name.Count == 4,
            "entries of one card become one with both lines and the affix's names and panel (four display locales)");
        Check(RunRemixScreen.ExtrasSignature(new[] { named }) == RunRemixScreen.ExtrasSignature(new[] { new CardDefOverride { CardId = "DAL_366t1", Cost = 0, Name = RunRemixScreen.ChallengeName("lean-deck") } })
            && RunRemixScreen.ExtrasSignature(new[] { named }) != RunRemixScreen.ExtrasSignature(new[] { new CardDefOverride { CardId = "DAL_366t1", Cost = 0, Name = RunRemixScreen.ChallengeName("no-treasure") } })
            && RunRemixScreen.ExtrasSignature(null) == "", "the signature changes with what is shown and only then");
    }
}
