using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using EngineCard = SabberStoneCore.Model.Card;
using EngineCards = SabberStoneCore.Model.Cards;

// The remix.8 run variant, checked statically (no match, no simulated run): make_remix.py builds it with the README's remix.8
// command plus loot picks, a 100 % affix chance and draft affixes into this project's intermediate folder (RemixVariantTests.csproj),
// and this program checks it against the engine's card data and the remix files it was built from:
//   - every card, boss, treasure, bucket, pick, draft entry and affix id resolves, with a name (and a text where the card
//     needs one);
//   - no duplicate ids, no broken reference between the remix files;
//   - no token and no non-collectible card in an offer (bucket, card pick, loot pick, draft);
//   - no withheld Assemble card anywhere (RunAdmission.WithheldCards = make_remix.py WITHHELD = the engine's Assemble cards);
//   - every boss has a deck (none empty since 13/12), a hero power that does not just end the game, and a valid Health.
// Every problem is listed before the program fails, so one run shows all of them. WARN lines are findings outside those rules;
// they never fail the suite.
internal static class Program
{
    private static readonly List<KeyValuePair<string, string>> problems = new List<KeyValuePair<string, string>>();
    private static readonly List<KeyValuePair<string, string>> warnings = new List<KeyValuePair<string, string>>();
    private static int checks;

    private static void Check(bool condition, string area, string message)
    {
        checks++;
        if (!condition) problems.Add(new KeyValuePair<string, string>(area, message));
    }

    private static void Warn(string area, string message) => warnings.Add(new KeyValuePair<string, string>(area, message));

    private static string PathOf(params string[] parts) => Path.Combine(new[] { AppContext.BaseDirectory }.Concat(parts).ToArray());
    private static string Read(params string[] parts) => File.ReadAllText(PathOf(parts));
    private static object Json(params string[] parts) => MiniJSON.Json.Deserialize(Read(parts));

    private static EngineCard Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        try { return EngineCards.FromId(id); }
        catch (KeyNotFoundException) { return null; }
    }

    private static bool Playable(string id) { EngineCard card = Find(id); return card != null && card.Implemented; }
    private static bool Labelled(string id) => Find(id) != null;

    private static IEnumerable<string> ClassCards(string cardClass) =>
        EngineCards.All.Where(c => c.Collectible && c.Class.ToString() == cardClass)
            .GroupBy(c => c.Name).Select(g => g.Select(c => c.Id).OrderBy(id => id, StringComparer.Ordinal).First())
            .OrderBy(id => id, StringComparer.Ordinal).ToList();

    // remix 8.44 (--relic-list): the treasures of remix/treasures (passives.json, the relics of remix-treasures.json) that are
    // not in the decided relic list (remix/treasures/relics.json) are out of the variant's pools.
    private static List<string> DropPassives()
    {
        var listed = new HashSet<string>(RelicListRows().Select(r => r["id"] as string), StringComparer.Ordinal);
        var extra = Rows(Obj(Json("remix", "treasures", "passives.json")), "passive")
            .Concat(Rows(Obj(Json("remix", "treasures", "remix-treasures.json")), "relics"))
            .Where(r => !(r.TryGetValue("textOnly", out object t) && t is bool b && b))
            .Select(r => r["id"] as string);
        return extra.Where(id => !listed.Contains(id)).Distinct().ToList();
    }

    private static List<IDictionary<string, object>> Rows(IDictionary<string, object> spec, string key) =>
        ((spec.TryGetValue(key, out object list) ? list as IList : null) ?? new List<object>()).Cast<object>().Select(Obj).ToList();

    private static List<IDictionary<string, object>> RelicListRows() => Rows(Obj(Json("remix", "treasures", "relics.json")), "relics");

    private static string Short(IEnumerable<string> ids, int max = 12)
    {
        var list = ids.ToList();
        return string.Join(", ", list.Take(max)) + (list.Count > max ? " (+" + (list.Count - max) + " more)" : "");
    }

    // A card id the run shows or plays: it resolves, has a name, and (needsText) a text; playable: the engine implements it.
    private static void Card(string area, string owner, string id, bool needsText, bool playable, CardType? type = null)
    {
        EngineCard card = Find(id);
        Check(card != null, area, owner + ": " + id + " is not in the engine's card data");
        if (card == null) return;
        // A remix code card (RemixCodeCards: Duels' treasures) carries no name or text of its own: the client draws both from
        // its own card. It must be one the engine defines in code, and the rest is checked as for any card.
        bool code = SabberStoneCore.Loader.RemixCodeCards.IsCodeCard(id);
        if (!code) Check(!string.IsNullOrWhiteSpace(card.Name), area, owner + ": " + id + " has no name");
        // A relic whose face is a client card with no text (remix 8.99: the Mage loot buckets) shows the remix's, checked in "remix-files".
        if (needsText && !code && !FacedRelics.Value.Contains(id)) Check(!string.IsNullOrWhiteSpace(card.Text), area, owner + ": " + id + " (" + card.Name + ") has no text");
        if (playable) Check(card.Implemented, area, owner + ": " + id + " (" + card.Name + ") is not implemented by the engine");
        if (type.HasValue) Check(card.Type == type.Value, area, owner + ": " + id + " (" + card.Name + ") is a " + card.Type + ", not a " + type.Value);
    }

    private static readonly Lazy<HashSet<string>> FacedRelics = new Lazy<HashSet<string>>(() => new HashSet<string>(
        ((IList)Obj(Json("remix", "treasures", "remix-treasures.json"))["relics"]).Cast<object>().Select(Obj)
            .Where(r => r.TryGetValue("text", out object text) && Obj(text).TryGetValue("enUS", out object enUS) && !string.IsNullOrWhiteSpace(enUS as string))
            .Select(r => r["id"] as string), StringComparer.Ordinal));

    // Minions, weapons and heroes may have no text (a vanilla minion, Fiery War Axe, retail's Blade of Quel'Delar); every other
    // card a run offers (spells, locations, treasures that are spells, hero powers) needs one.
    private static bool NeedsText(string id)
    {
        EngineCard card = Find(id);
        return card != null && card.Type != CardType.MINION && card.Type != CardType.WEAPON && card.Type != CardType.HERO;
    }

    private static List<string> Strings(object value) =>
        value is IList list ? list.Cast<object>().Select(o => o as string).Where(s => s != null).ToList() : new List<string>();

    private static IDictionary<string, object> Obj(object value) => value as IDictionary<string, object> ?? new Dictionary<string, object>();

    private static IEnumerable<string> Duplicates(IEnumerable<string> ids) =>
        ids.GroupBy(id => id, StringComparer.Ordinal).Where(g => g.Count() > 1).Select(g => g.Key);

    // Every string in a JSON value (for the withheld-card sweep).
    private static IEnumerable<string> AllStrings(object value)
    {
        if (value is string s) { yield return s; yield break; }
        if (value is IDictionary<string, object> map) { foreach (var v in map.Values) foreach (var x in AllStrings(v)) yield return x; yield break; }
        if (value is IList list) foreach (var v in list) foreach (var x in AllStrings(v)) yield return x;
    }

    private static int Main(string[] args)
    {
        NpcWorldJson.Parser = json => MiniJSON.Json.Deserialize(json);
        string variantPath = PathOf("variant", "loot-v1.remix8.json");
        if (!File.Exists(variantPath))
        {
            Console.WriteLine("FAIL remix-variant: the build did not write " + variantPath + " (make_remix.py)");
            return 1;
        }
        string text = File.ReadAllText(variantPath);
        RunDefinition def;
        try { def = RunDefinition.Parse(text); }
        catch (Exception e)
        {
            Console.WriteLine("FAIL remix-variant: the remix.8 variant does not parse: " + e.Message);
            return 1;
        }
        var raw = Obj(MiniJSON.Json.Deserialize(text));
        RunAdmission admission = RunAdmission.Evaluate(def, Playable, Labelled, ClassCards, RunAffixCards.Engine);

        // --offers-only: Offers853's checks alone.
        if (args.Contains("--offers-only"))
        {
            Offers853.Run(def, admission, (condition, message) => Check(condition, "offers-853", message));
            foreach (var p in problems) Console.WriteLine("PROBLEM [" + p.Key + "] " + p.Value);
            return problems.Count == 0 ? 0 : 1;
        }

        // --balance-only: its check alone, with every boss's relics.
        bool only = args.Contains("--balance-only");
        RunDefinition balance = RunDefinition.Parse(File.ReadAllText(PathOf("variant", "balance.json")));
        Balance.Run(balance, RunAdmission.Evaluate(balance, Playable, Labelled, ClassCards, RunAffixCards.Engine), id => Find(id)?.Name ?? id, (condition, message) => Check(condition, "balance", message), only);
        if (only)
        {
            foreach (var p in problems) Console.WriteLine("PROBLEM [" + p.Key + "] " + p.Value);
            return problems.Count == 0 ? 0 : 1;
        }
        Options(def, raw);
        Withheld(def, raw, admission);
        Admission(def, admission);
        Offers(def, admission);
        Treasures(def);
        Bosses(def, raw, admission);
        Finals(def, admission);
        FinalFight.Run(def, admission, balance, RunAdmission.Evaluate(balance, Playable, Labelled, ClassCards, RunAffixCards.Engine), (condition, message) => Check(condition, "final-fight", message));
        BossRebalance(def, admission);
        foreach (RunDefinition mode in new[] { def, balance })
            BossCore.Run(mode, RunAdmission.Evaluate(mode, Playable, Labelled, ClassCards, RunAffixCards.Engine), id => Find(id) is EngineCard card && (card.IsQuest || card[QuestRules.QuestlineTag] != 0),
                (condition, message) => Check(condition, "boss-core " + mode.Id, message));
        Archetypes847(def, admission);
        Archetypes848(def, admission);
        HeroPowers(def);
        Anomalies(def);
        RelicSets(raw);
        RelicList(def, raw, text, admission);
        PlayerRelics015(def, admission);
        ClassRelics015(def, admission);
        PlayerRelics015(balance, RunAdmission.Evaluate(balance, Playable, Labelled, ClassCards, RunAffixCards.Engine));
        ClassRelics015(balance, RunAdmission.Evaluate(balance, Playable, Labelled, ClassCards, RunAffixCards.Engine));
        Challenges(def);
        Lab(def, admission);
        Places(def, admission);
        OtherClasses(def, admission);
        Offers853.Run(def, admission, (condition, message) => Check(condition, "offers-853", message));
        Visits856.Run(def, admission, (condition, message) => Check(condition, "visits-856", message));
        Events(def, admission);
        SmithyCamp(def, admission);
        Affixes(def, admission);
        RemixFiles(def);

        foreach (var w in warnings.GroupBy(p => p.Key))
            foreach (var p in w) Console.WriteLine("WARN [" + p.Key + "] " + p.Value);
        if (problems.Count > 0)
        {
            foreach (var p in problems) Console.WriteLine("PROBLEM [" + p.Key + "] " + p.Value);
            Console.WriteLine("FAIL remix-variant: " + problems.Count + " problem(s) in " + checks + " checks ("
                + string.Join(", ", problems.GroupBy(p => p.Key).Select(g => g.Key + " " + g.Count())) + "); " + warnings.Count + " warning(s)");
            return 1;
        }
        Console.WriteLine("PASS remix-variant (" + checks + " checks, " + warnings.Count + " warning(s))");
        return 0;
    }

    // remix 8.47 (the user, live on 8.46: a deck of eight Starship pieces, no plate under any offered card): the curation tagged the
    // pieces only "battlecry", which 8.46 made weigh 0, and nothing gave them "starship". archetypes.json's tagRules now give every
    // curated card whose text names a Starship, an Excavate or a Libram that tag, and the user's deck of that run makes an offered
    // piece show "Starship".
    private static void Archetypes847(RunDefinition def, RunAdmission admission)
    {
        const string area = "archetypes-847";
        RunArchetypes archetypes = def.Remix.Archetypes;
        if (archetypes == null) { Check(false, area, "the archetypes block is there"); return; }
        IRunAffixCards cards = admission.AffixCards;
        // remix 9.12 (the user: a deck of Void Soul cards should be offered more of them, "and the other archetypes of every class").
        foreach (var rule in new[] { ("starship", "Starship"), ("excavate", "Excavate"), ("outcast", "Outcast"), ("void-soul", "Void Souls?"), ("treant", "Treants?"),
            ("silver-hand", "Silver Hand Recruits?"), ("soul-fragment", "Soul Fragments?"), ("abyssal-curse", "Abyssal Curses?"), ("volatile-skeleton", "Volatile Skeletons?") })
        {
            var pattern = new System.Text.RegularExpressions.Regex("\\b" + rule.Item2.Replace(" ", "\\s+") + "\\b");
            var untagged = archetypes.Cards.Keys.Where(id => pattern.IsMatch(cards.TextOf(id) ?? "") && !archetypes.TagsOf(id).Contains(rule.Item1)).ToList();
            int tagged = archetypes.Cards.Keys.Count(id => archetypes.TagsOf(id).Contains(rule.Item1));
            Check(tagged > 0 && untagged.Count == 0, area, tagged + " curated cards carry \"" + rule.Item1 + "\"; every card whose text names it does"
                + (untagged.Count == 0 ? "" : ", not: " + string.Join(", ", untagged.Take(12))));
        }
        var deck = new List<string> { "SW_115", "VAC_301", "SC_413", "GDB_466", "SC_407", "GDB_104", "SC_406", "GDB_845", "SC_409", "GDB_107" };
        RunDeckProfile profile = archetypes.Profile(deck, cards);
        Check(profile.Active.Contains("starship") && profile.LeaningTags("GDB_101").FirstOrDefault() == "starship" && profile.CountOf("starship") >= 6,
            area, "the user's Starship deck builds Starship (" + string.Join(", ", profile.Active) + "; Starship " + profile.CountOf("starship")
            + "), and an offered piece leans on it (" + string.Join(", ", profile.LeaningTags("GDB_101")) + ")");
    }

    // remix 8.48 (the user, live: Carefree Cookie VAC_450, a "Demon Hunter Tourist", offered under "Demon (1)"; Bad Omen GDB_124,
    // which only summons two Demons, held as the key "demon-payoff"): a tag comes from what a card plays, never from a word it
    // only names. make_remix.py gives tribe tags from the card's race and from payoff words, and drops a rule's match that is a
    // class name, the enemy's, made without a reward (summon, discover, add, get, random, transform, copy, cast) or a cost
    // condition. One check per pattern, over every curated card, so a later card cannot bring the false positive back: a card
    // that carries a tag, is not of that race, and whose every mention of the word is of one kind fails.
    private static void Archetypes848(RunDefinition def, RunAdmission admission)
    {
        const string area = "archetypes-848";
        RunArchetypes archetypes = def.Remix.Archetypes;
        if (archetypes == null) { Check(false, area, "the archetypes block is there"); return; }
        IRunAffixCards cards = admission.AffixCards;
        Check(!archetypes.TagsOf("VAC_450").Contains("demon"), area, "Carefree Cookie (Demon Hunter Tourist) is not a Demon card");
        RunKeyCard demonKey = archetypes.Keys.FirstOrDefault(k => k.Id == "demon-payoff");
        Check(demonKey != null && !archetypes.TagsOf("GDB_124").Contains("demon") && !demonKey.Key.Matches(archetypes, cards, "GDB_124", new string[0], null),
            area, "Bad Omen (summons two Demons) is neither a Demon card nor the demon-payoff key");
        Check(demonKey != null && demonKey.Key.Matches(archetypes, cards, "CORE_EX1_310", new string[0], null) == false, area, "a Demon that rewards no Demon (Doomguard) is no demon-payoff key");

        var words = new Dictionary<string, string>
        {
            ["beast"] = "Beasts?", ["dragon"] = "Dragons?", ["murloc"] = "Murlocs?", ["pirate"] = "Pirates?", ["demon"] = "Demons?",
            ["elemental"] = "Elementals?", ["mech"] = "Mechs?", ["totem"] = "Totems?", ["undead"] = "Undead", ["naga"] = "Nagas?", ["draenei"] = "Draenei",
            ["lifesteal"] = "Lifesteal", ["stealth"] = "Stealth", ["divine-shield"] = "Divine\\s+Shield", ["deathrattle"] = "Deathrattles?",
            ["secret"] = "Secrets?", ["freeze"] = "Freezes?|Frozen", ["overload"] = "Overload(?:ed)?", ["spell-damage"] = "Spell\\s+Damage",
            ["hero-power"] = "Hero\\s+Power", ["discard"] = "[Dd]iscard(?:s|ed)?",
        };
        var races = new Dictionary<string, Race>
        {
            ["beast"] = Race.BEAST, ["dragon"] = Race.DRAGON, ["murloc"] = Race.MURLOC, ["pirate"] = Race.PIRATE, ["demon"] = Race.DEMON,
            ["elemental"] = Race.ELEMENTAL, ["mech"] = Race.MECHANICAL, ["totem"] = Race.TOTEM, ["undead"] = Race.UNDEAD, ["naga"] = Race.NAGA, ["draenei"] = Race.DRAENEI,
        };
        var classNames = new Regex("\\b(?:Demon\\s+Hunters?|Death\\s+Knights?)\\b");
        var enemy = new Regex("\\b(?:enem(?:y|ies)|opponent(?:'s)?)\\b", RegexOptions.IgnoreCase);
        var makes = new Regex("\\b(?:summons?|summoned|discovers?|adds?|gets?|random|transforms?|copy|copies|equips?)\\b", RegexOptions.IgnoreCase);
        var payoff = new Regex("\\b(?:after|whenever|when|if|each\\s+time|for\\s+each)\\b[^.;:\\n]*\\byou(?:'re)?\\b", RegexOptions.IgnoreCase);
        var own = new Regex("\\b(?:your|friendly)\\s*$", RegexOptions.IgnoreCase);
        var yours = new Regex("\\b(?:in|from)\\s+your\\s+(?:hand|deck)\\b", RegexOptions.IgnoreCase);
        var cost = new Regex("\\bcosts?\\s+\\(\\d+\\)\\s+(?:less|more)\\b", RegexOptions.IgnoreCase);
        var forEach = new Regex("\\bfor\\s+each\\b", RegexOptions.IgnoreCase);
        var markup = new Regex("<[^>]*>|[\\[\\]$#@_]");
        // Each mention's kind: "class", "enemy", "makes", "cost", or "plays" (it counts).
        string KindOf(string tag, string text, Match m)
        {
            if (classNames.Matches(text).Cast<Match>().Any(c => c.Index <= m.Index && m.Index < c.Index + c.Length)) return "class";
            string clause = text.Substring(0, m.Index);
            int end = clause.LastIndexOfAny(new[] { '.', ';', ':', '\n' });
            clause = clause.Substring(end + 1);
            string near = string.Join(" ", clause.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Reverse().Take(5).Reverse());
            if (enemy.IsMatch(near)) return "enemy";
            string after = text.Substring(m.Index, Math.Min(text.Length - m.Index, m.Length + 24));
            // make_remix.py MAKES_ARE_THE_TAG: a Hero Power or a discard is what such a card does.
            if (tag != "hero-power" && tag != "discard" && makes.IsMatch(near) && !payoff.IsMatch(clause + m.Value) && !own.IsMatch(clause) && !yours.IsMatch(after)) return "makes";
            if (cost.IsMatch(clause) && !forEach.IsMatch(clause)) return "cost";
            return "plays";
        }
        // The curation's own tags (remix/pool/picks/*.json) are a person's call, not a rule's: only the tags the rules add are checked.
        var curated = new HashSet<string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(PathOf("source", "picks"), "*.json"))
            foreach (object row in (Obj(MiniJSON.Json.Deserialize(File.ReadAllText(file)))["picks"] as IList) ?? new List<object>())
                foreach (string tag in Strings(Obj(row).TryGetValue("tags", out object t) ? t : null))
                    curated.Add(Obj(row)["id"] + " " + tag);
        Check(curated.Count > 0, area, "the curation's tags are read (" + curated.Count + ")");
        // remix 8.48 (the user approved): a tribe needs 3 cards now that its tag also comes from race (tribes weigh 2, the
        // threshold stays 6): 2 Beasts alone do not lean Beast, 3 do, and 2 Beasts plus a card that rewards Beasts do.
        var beasts = archetypes.Cards.Keys.Where(id => archetypes.TagsOf(id).Contains("beast") && Find(id) is EngineCard b && b.Races.Contains(Race.BEAST)
            && archetypes.TagsOf(id).All(t => t == "beast" || archetypes.WeightOf(t) < 2)).Take(3).ToList();
        string beastPayoff = archetypes.Cards.Keys.FirstOrDefault(id => archetypes.TagsOf(id).Contains("beast") && Find(id) is EngineCard p && !p.Races.Contains(Race.BEAST)
            && Regex.IsMatch(markup.Replace(cards.TextOf(id) ?? "", " "), "\\b(?:friendly|your)\\s+Beasts?\\b"));
        Check(archetypes.WeightOf("beast") * 3 >= archetypes.MinStrengthOf("beast") && archetypes.WeightOf("beast") * 2 < archetypes.MinStrengthOf("beast")
            && archetypes.MinStrength == 6 && archetypes.MinStrengthOf("deathrattle") == 6, area,
            "a tribe needs 3 cards (beast " + archetypes.WeightOf("beast") + " a card, threshold " + archetypes.MinStrengthOf("beast")
            + "); mechanics and key cards keep 6 (" + archetypes.MinStrengthOf("deathrattle") + ")");
        Check(new[] { "beast", "dragon", "murloc", "pirate", "demon", "elemental", "mech", "totem", "undead", "naga", "draenei" }
            .All(t => archetypes.MinStrengthOf(t) == 3 * archetypes.WeightOf(t)), area, "every tribe needs three of its cards");
        if (beasts.Count == 3 && beastPayoff != null)
        {
            bool Leans(params string[] deck) => archetypes.Profile(deck, cards).Active.Contains("beast");
            Check(!Leans(beasts[0], beasts[1]) && Leans(beasts[0], beasts[1], beasts[2]) && Leans(beasts[0], beasts[1], beastPayoff), area,
                "2 Beasts (" + beasts[0] + ", " + beasts[1] + ") do not lean Beast, 3 do (+" + beasts[2] + "), 2 and a Beast payoff do (+" + beastPayoff + ")");
        }
        else Check(false, area, "found 3 plain Beasts (" + beasts.Count + ") and a Beast payoff (" + (beastPayoff ?? "none") + ") among the curated cards");

        // remix 8.48 (the user: no plate ever in the opening draft): a card nothing leaned shows its own strongest real archetype,
        // a Dragon its Dragon with an empty deck; a spell with no real tag none; never a weight-0 tag (spell, battlecry).
        string dragon = archetypes.Cards.Keys.FirstOrDefault(id => Find(id) is EngineCard d && d.Races.Contains(Race.DRAGON)
            && archetypes.OwnArchetypes(id, new string[0]).FirstOrDefault() == "dragon");
        Check(dragon != null, area, "an offered Dragon (" + (dragon ?? "none") + ") shows Dragon in an opening draft");
        Check(archetypes.Cards.Keys.All(id => archetypes.OwnArchetypes(id, new string[0]).All(t => archetypes.WeightOf(t) > 0)), area,
            "no card's own archetype is a weight-0 tag (spell, battlecry)");
        string vanilla = EngineCards.All.FirstOrDefault(c => c.Collectible && c.Type == CardType.SPELL && !archetypes.Cards.ContainsKey(c.Id))?.Id;
        Check(vanilla != null && archetypes.OwnArchetypes(vanilla, new string[0]).Count == 0, area, "a spell with no archetype tag (" + vanilla + ") shows nothing");
        Check(archetypes.DeckCount(new[] { dragon, dragon }, "dragon") == 2, area, "a plate counts the deck's copies that share the tag");

        foreach (string kind in new[] { "class", "enemy", "makes", "cost" })
        {
            var wrong = new List<string>();
            foreach (var pair in archetypes.Cards)
                foreach (string tag in pair.Value)
                {
                    if (!words.TryGetValue(tag, out string word) || curated.Contains(pair.Key + " " + tag)) continue;
                    if (races.TryGetValue(tag, out Race race) && Find(pair.Key) is EngineCard engine && engine.Races.Contains(race)) continue;
                    // A card printed with the keyword says it first, in a clause of its own: that mention plays it.
                    string text = markup.Replace(cards.TextOf(pair.Key) ?? "", " ");
                    var mentions = new Regex("\\b(?:" + word + ")\\b").Matches(text).Cast<Match>().ToList();
                    if (mentions.Count > 0 && mentions.All(m => KindOf(tag, text, m) == kind)) wrong.Add(pair.Key + " " + tag);
                }
            Check(wrong.Count == 0, area, "no curated card carries a tag only because its text " + (kind == "class" ? "names a class (Demon Hunter, Death Knight)"
                : kind == "enemy" ? "names the enemy's (an enemy Beast, your opponent's Secrets)" : kind == "makes" ? "makes it without a reward (summon, discover, get a Dragon)"
                : "puts it in a cost condition (Costs less if you have Spell Damage)") + (wrong.Count == 0 ? "" : ": " + string.Join(", ", wrong.Take(16))));
        }
    }

    // The variant is the remix.8 one: the options the README command asks for are on.
    private static void Options(RunDefinition def, IDictionary<string, object> raw)
    {
        const string area = "options";
        Check(def.DraftPicks == 10, area, "draftStart is 10 (" + def.DraftPicks + ")");
        Check(def.Affixes != null && def.Affixes.Chances.All(c => c >= 100), area, "every offered card rolls an affix: chance 100 in every round");
        Check(def.Affixes != null && def.Affixes.Draft, area, "the draft rolls affixes (affixes.draft)");
        Check(def.Rounds.Take(def.Rounds.Count - 1).All(r => r.Rewards.Count(k => k == RunRewardKind.LootPick) == 3 && !r.Rewards.Contains(RunRewardKind.Loot)),
            area, "every round but the last offers 3 loot picks and no bundle");
        var r8 = def.Remix;
        Check(r8.TripleMerge && r8.Anomalies != null && r8.HeroPowers != null && r8.HeroPowers.Choose && r8.BossAffixes != null
            && r8.MaxAscension == 6 && r8.BossRelicRounds.Count > 0,
            area, "remix.8: triple merge, anomalies, hero power pick, boss affixes, Ascension and boss relics are on");
        // remix 8.72 (the user: six levels, none that does nothing): each level changes something; a save of the old scale reads as the same one.
        var levels = Enumerable.Range(0, r8.MaxAscension + 1).Select(r8.Modifiers).Select(m => string.Join("|", string.Join(",", m.BossRelicRounds), m.FinalBossRelics, m.DropRewards.Count,
            m.BossHealthPercent, m.BossManaBonus, m.TreasureOptions)).ToList();
        Check(levels.Distinct().Count() == levels.Count, area, "every Ascension level changes something, with no affixes nor anomalies (" + string.Join(" / ", levels) + ")");
        Check(new[] { 0, 5, 6, 7, 8, 9, 10, 20 }.Select(r8.AscensionOf).SequenceEqual(new[] { 0, 5, 6, 4, 5, 6, 6, 6 }), area, "an old save's level 7, 8, 9 or 10 is 4, 5, 6 or 6");
        // remix 8.77 (the user did not like two treasures): every level shows three.
        Check(Enumerable.Range(0, r8.MaxAscension + 1).All(level => r8.Modifiers(level).TreasureOptions == 3 && r8.Modifiers(level).LootOptions == 3), area, "no Ascension level shows fewer options");
        // remix 8.16: the boss's golden cards by round (--boss-golden; 3:1,4:2,5:3,6:4,7:5,8:6 since remix 8.19).
        string Steps(IEnumerable<KeyValuePair<int, int>> steps) => string.Join(",", steps.Select(p => p.Key + ":" + p.Value));
        Check(Steps(r8.BossGolden) == "3:1,4:2,5:3,6:4,7:5,8:6", area, "remix 8.19: bossGolden is 3:1,4:2,5:3,6:4,7:5,8:6 (" + Steps(r8.BossGolden) + ")");
        // remix 8.34: no extra boss mana; the user chose even mana after removing affixes, chosen hero powers and golden cards.
        // remix 8.37: the round-1 boss plays 1 crystal behind (the user: an easy first fight); from round 2 on, even.
        // remix 8.80 (the user: "a los últimos 3 bosses le ponemos 1 maná más"): 1 crystal ahead in rounds 6 to 8; remix 8.81 (the user: round 6 was too steep, "lo que hay es el tempo"): from round 7.
        Check(Steps(def.BossManaSchedule) == "1:-1,2:0,7:1" && def.Round(1).BossManaBehind == 1
            && def.Rounds.Skip(1).All(r => r.BossManaBehind == 0), area,
            "remix 8.81: bossMana is 1:-1,2:0,7:1, the round-1 boss 1 crystal behind and no round after it (" + Steps(def.BossManaSchedule) + ")");
        // remix 8.76 (the user: "igualemos las condiciones"): no boss has more mana than the player below the last Ascension level,
        // but for remix 8.80's crystal in the last three rounds.
        Check(def.Rounds.All(r => r.BossStartingMana == (r.Number >= 7 ? 1 : 0)) && r8.Map.EnhancedMana == 0 && Enumerable.Range(0, r8.MaxAscension).All(level => r8.Modifiers(level).BossManaBonus == 0)
            && r8.Modifiers(r8.MaxAscension).BossManaBonus == 1 && !r8.BossDeckMatch && r8.BossDeckSize.SequenceEqual(new[] { 10, 14, 18, 22, 26 }), area, "remix 8.76: even mana up to round 5 (remix 8.81: 1 more from round 7); remix 8.90: 10, 14, 18, 22 and 26 cards, then the whole deck");
        Check(r8.Chronos != null && r8.Chronos.FromRound == 5 && r8.Chronos.PerRun == 2, area, "remix 9.13: chronos from round 5, two a side in the run");
        Check(r8.Companions != null && r8.Companions.Player.SequenceEqual(new[] { 2, 5, 7 }) && r8.Companions.Boss.SequenceEqual(new[] { 2, 5, 7 }), area, "remix 9.14: each side's companion from fight 2, its next forms from 5 and 7");
        Check(r8.Reinforcements != null && r8.Reinforcements.Player == 3 && r8.Reinforcements.Boss == 3, area, "remix 9.17: each side's reinforcement from fight 3");
        // remix 8.19 ("bossPower"): the curve fix from round 4, board clears, extra hand cards and the run's passive treasures.
        RunBossPower power = r8.BossPower;
        Check(power != null && power.CurveFixAt(4) && !power.CurveFixAt(3) && Steps(power.Comeback) == "4:1,6:2" && power.Hand.Count == 0
            && Steps(power.Treasures) == "3:1,4:3,5:4,6:5,7:6", area,
            "remix 8.19: bossPower is curve fix 4, comeback 4:1,6:2, no extra hand (remix 8.76); since 26/12, treasures 3:1,4:3,5:4,6:5,7:6");
        Check(power != null && new[] { "aoe", "removal", "burn", "charge" }.All(t => power.Tags.TryGetValue(t, out var ids) && ids.Count > 0), area,
            "remix 8.19: bossPower carries the pool's aoe, removal, burn and charge tags");
        Check(power != null && new[] { "GILA_852b", "TRLA_807", "DALA_738", "GILA_901", "ULDA_045", "LOOTA_800", "DALA_748", "LOOTA_802",
                "LOOTA_801", "LOOTA_803", "GILA_813", "ULDA_103", "ULDA_508", "ULDA_042", "DALA_736" }.All(power.TreasureWithheld.Contains), area,
            "remix 8.19: the treasures that do not work for a boss, cheat mana on top of --boss-mana or repeat its hero power are withheld ("
            + string.Join(",", power?.TreasureWithheld ?? new string[0]) + ")");
        // remix 8.14: the challenges are off (the user's decision): the run starts with no challenge to pick.
        Check(r8.Challenges == null, area, "remix 8.14: no challenges");
        // remix.8.3: two of three offered cards of the hero's class (--class-share 0.66, the user's example number).
        Check(r8.ClassShare == 0.66, area, "remix.8.3: classShare is 0.66 (" + (r8.ClassShare?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "off") + ")");
        // remix 8.17: every three-card offer is 2 class cards and 1 neutral (--class-mix 2:1, the user's rule).
        Check(r8.ClassMix != null && r8.ClassMix.Class == 2 && r8.ClassMix.Neutral == 1, area,
            "remix 8.17: classMix is 2 class + 1 neutral (" + (r8.ClassMix == null ? "off" : r8.ClassMix.Class + "+" + r8.ClassMix.Neutral) + ")");
        // remix 8.39: the non-class card may be of another class (--other-classes); 8.53: in the free offers only by RunOfferRules.
        Check(r8.OtherClasses, area, "remix 8.39: otherClasses is on");
        // remix 8.19: the map's enhanced boss is on (--map-enhanced): it shows up, pays a boss relic, and the bosses have relics to pay.
        Check(r8.MapRules != null && r8.Map.EnhancedChance > 0 && r8.Map.EnhancedRelic && r8.Map.EnhancedHealthPercent > 0 && r8.BossRelics.Count > 0, area,
            "remix 8.19: the enhanced boss is on (" + r8.Map.EnhancedChance + " %), with relics of its own (" + r8.BossRelics.Count + " bosses with relics)");
        // remix 8.53 (the user): no elites, one or two enhanced bosses a run that pay three legendary relics to pick from, and less gold.
        Check(r8.Map != null && !r8.Map.Elites && r8.Map.EnhancedMin == 1 && r8.Map.EnhancedMax == 2 && r8.Map.EnhancedFirstRound == 3 && r8.Map.EnhancedRarity == "legendary"
            && r8.Map.EnhancedGoldPercent == 150 && r8.Map.EliteChance == 33, area, "remix 8.53: no elites; 1 or 2 enhanced bosses from round 3, 150 % of the gold and a legendary relic (the numbers of saved maps stay)");
        Check(r8.Shop != null && r8.Shop.Win == 18 && r8.Shop.PerRound == 2, area, "remix 8.82 (the user: bosses are hard, the player should be stronger): a win pays 18 gold and 2 per round, as the first gold runs (" + r8.Shop?.Win + " + " + r8.Shop?.PerRound + ")");
        // remix 8.39 (the user: the optional fights are never picked): --map-rules takes them off the map (remix/tools/map.py).
        Check(r8.MapRules != null && !r8.Map.OptionalFights, area, "remix 8.39: the map has no optional fights (map.optionalFights false)");
        Console.WriteLine("variant: " + def.Bosses.Count + " boss entries, " + def.Buckets.Count + " buckets, " + def.PassiveTreasures.Count
            + " passive and " + def.ActiveTreasures.Count + " active treasures, " + def.Rounds.Count + " rounds");
    }

    // The Assemble cards stay out of the run: three lists agree, and no id of the variant names one.
    private static void Withheld(RunDefinition def, IDictionary<string, object> raw, RunAdmission admission)
    {
        const string area = "withheld";
        var engine = AssembleRules.RecipeIds.OrderBy(id => id, StringComparer.Ordinal).ToList();
        var plugin = RunAdmission.WithheldCards.OrderBy(id => id, StringComparer.Ordinal).ToList();
        Match m = Regex.Match(Read("source", "make_remix.py"), @"WITHHELD\s*=\s*\{([^}]*)\}", RegexOptions.Singleline);
        var tool = m.Success ? Regex.Matches(m.Groups[1].Value, "\"([A-Za-z0-9_]+)\"").Cast<Match>().Select(x => x.Groups[1].Value)
            .OrderBy(id => id, StringComparer.Ordinal).ToList() : new List<string>();
        Check(m.Success && tool.Count > 0, area, "make_remix.py has a WITHHELD set");
        Check(plugin.SequenceEqual(engine), area, "RunAdmission.WithheldCards (" + Short(plugin, 20) + ") is the engine's Assemble cards (" + Short(engine, 20) + ")");
        Check(tool.SequenceEqual(plugin), area, "make_remix.py WITHHELD (" + Short(tool, 20) + ") is RunAdmission.WithheldCards (" + Short(plugin, 20) + ")");
        var named = AllStrings(raw).Where(s => plugin.Contains(s) || engine.Contains(s)).Distinct().ToList();
        Check(named.Count == 0, area, "the variant names withheld Assemble cards: " + Short(named));
        Check(!engine.Any(admission.CanPlay), area, "the admission can play no Assemble card");
    }

    // The engine admits the whole variant: nothing blocked, ready to start.
    private static void Admission(RunDefinition def, RunAdmission admission)
    {
        const string area = "admission";
        foreach (RunBlocked b in admission.Blocked)
            Check(false, area, b.Kind + " " + b.Id + " is blocked by " + string.Join(", ", b.Missing));
        foreach (string problem in admission.Problems())
            Check(false, area, problem);
        for (int round = 1; round <= def.Rounds.Count; round++)
        {
            int r = round;
            var bosses = def.Bosses.Where(b => b.Rounds.Contains(r) && admission.Bosses.Contains(b.Id)).ToList();
            Check(bosses.Count > 0, area, "round " + r + " has an admitted boss");
        }
    }

    // What the player is offered: buckets (their titles are display cards), and the pick pool every loot pick, card pick and
    // draft pick draws from.
    private static void Offers(RunDefinition def, RunAdmission admission)
    {
        const string area = "offers";
        foreach (RunBucket bucket in def.Buckets)
        {
            Card(area, "bucket " + bucket.Id + " title", bucket.Title, false, false);
            var dup = Duplicates(bucket.Cards).ToList();
            Check(dup.Count == 0, area, "bucket " + bucket.Id + " lists a card twice: " + Short(dup));
            Check(bucket.Cards.Count >= 6, area, "bucket " + bucket.Id + " has 6 or more cards (" + bucket.Cards.Count + ")");
        }
        var titlesByClass = def.Buckets.GroupBy(b => b.Class).Where(g => g.Select(b => b.Title).Distinct().Count() != g.Count()).Select(g => g.Key).ToList();
        Check(titlesByClass.Count == 0, area, "a class repeats a bucket title card: " + Short(titlesByClass));

        var seen = new HashSet<string>(StringComparer.Ordinal);
        int vanilla = 0;
        foreach (RunClassStart start in def.Classes)
        {
            CardClass cls = (CardClass)Enum.Parse(typeof(CardClass), start.Class);
            var pool = admission.PickPool(start.Class);
            Check(pool.Count >= 3 * Math.Max(1, def.DraftPicks), area, start.Class + ": the pick pool has enough cards for a draft of " + def.DraftPicks + " (" + pool.Count + ")");
            // The draft, card picks and loot picks all draw from the class's admitted buckets.
            var tokens = new List<string>();
            foreach (string id in pool)
            {
                EngineCard card = Find(id);
                if (!seen.Add(start.Class + "/" + id)) continue;
                Card(area, start.Class + " pick pool", id, NeedsText(id), true);
                if (card == null) continue;
                if (!card.Collectible) tokens.Add(id + " (" + card.Name + ", " + card.Type + ")");
                Check(card.Class == cls || card.Class == CardClass.NEUTRAL, area, start.Class + " pick pool: " + id + " (" + card.Name + ") is a " + card.Class + " card");
                if (card.Type == CardType.MINION && string.IsNullOrWhiteSpace(card.Text)) vanilla++;
            }
            Check(tokens.Count == 0, area, start.Class + ": the draft and loot offer tokens or non-collectible cards: " + Short(tokens, 30));
            // The class share has both sides to draw from: class cards and neutral ones, as the engine's card classes say.
            int own = pool.Count(id => RunAffixCards.Engine.ClassOf(id) == start.Class), neutral = pool.Count(id => RunAffixCards.Engine.ClassOf(id) == "NEUTRAL");
            Check(own >= 3 * Math.Max(1, def.DraftPicks) && neutral >= 3, area, start.Class + ": the pick pool has class and neutral cards for the class share (" + own + " class, " + neutral + " neutral)");
            // The fixed start deck is not used with a draft, but it must still name real cards.
            foreach (string id in start.Deck.Distinct()) Card(area, start.Class + " start deck", id, false, true);
        }
        Console.WriteLine("offers: " + seen.Count + " class/card pairs in the pick pools (" + vanilla + " vanilla minions without text)");
    }

    private static void Treasures(RunDefinition def)
    {
        const string area = "treasures";
        foreach (string id in def.PassiveTreasures) Card(area, "passive treasure", id, true, true);
        foreach (string id in def.ActiveTreasures) Card(area, "active treasure", id, NeedsText(id), true);
        var both = def.PassiveTreasures.Intersect(def.ActiveTreasures).ToList();
        Check(both.Count == 0, area, "a treasure is both passive and active: " + Short(both));
        var inBuckets = def.Buckets.SelectMany(b => b.Cards).Intersect(def.PassiveTreasures.Concat(def.ActiveTreasures)).Distinct().ToList();
        Check(inBuckets.Count == 0, area, "a bucket offers a treasure as a card: " + Short(inBuckets));
    }

    // Hero powers that end the game: the known ones (Treasure Vault's Doors Are Closing) and any whose text says so. The check
    // finds the known one by its text too, so a renamed text cannot hide it.
    private static readonly string[] GameEnders = { "LOOTA_BOSS_52p" };
    private static readonly Regex GameEnderText = new Regex(@"\b(end|win|lose) the game\b", RegexOptions.IgnoreCase);

    private static bool EndsTheGame(string heroPower) =>
        GameEnders.Contains(heroPower) || GameEnderText.IsMatch(Regex.Replace(Find(heroPower)?.Text ?? "", "<[^>]+>", ""));

    private static void Bosses(RunDefinition def, IDictionary<string, object> raw, RunAdmission admission)
    {
        Check(GameEnders.All(id => GameEnderText.IsMatch(Regex.Replace(Find(id)?.Text ?? "", "<[^>]+>", ""))), "bosses",
            "the game-ender check reads Doors Are Closing's text (" + Find("LOOTA_BOSS_52p")?.Text + ")");
        const string area = "bosses";
        var rawBosses = (raw.TryGetValue("bosses", out object list) ? list as IList : null)?.Cast<object>().Select(Obj).ToList() ?? new List<IDictionary<string, object>>();
        var families = new Dictionary<string, List<RunBoss>>(StringComparer.Ordinal);
        foreach (RunBoss boss in def.Bosses)
        {
            string who = "boss " + boss.Id;
            Card(area, who + " hero", boss.Hero, false, true, CardType.HERO);
            Card(area, who + " hero power", boss.HeroPower, true, true, CardType.HERO_POWER);
            EngineCard hero = Find(boss.Hero);
            if (hero != null)
            {
                EngineCard own = EngineCards.FromAssetId(hero[GameTag.HERO_POWER]);
                if (own == null || own.Id != boss.HeroPower)
                    Warn(area, who + ": hero power " + boss.HeroPower + " is not its hero " + boss.Hero + "'s own (" + (own?.Id ?? "none") + ")");
                int health = boss.Health > 0 ? boss.Health : hero[GameTag.HEALTH];
                Check(health >= 1 && health <= 1000, area, who + ": a valid Health 1..1000 (" + health + (boss.Health > 0 ? "" : " from its hero") + ")");
            }
            // 13/12: no gag encounter (Treasure Vault, dropped by bosses.json "drop"): every boss has a deck, and no hero power
            // only ends the game.
            Check(boss.Deck.Count > 0, area, who + ": has a deck (no empty-deck boss since 13/12)");
            Check(!EndsTheGame(boss.HeroPower), area, who + ": its hero power " + boss.HeroPower + " (" + Find(boss.HeroPower)?.Name + ") ends the game");
            if (boss.Deck.Count > 0 && boss.Deck.Count < 15) Warn(area, who + ": a deck of only " + boss.Deck.Count + " cards");
            if (boss.Deck.Count > 40) Warn(area, who + ": a deck of " + boss.Deck.Count + " cards");
            foreach (string id in boss.Deck.Concat(boss.Board).Concat(boss.PlayerHand).Distinct())
                Card(area, who + " deck/board/hand", id, false, true);
            if (!families.TryGetValue(boss.Family, out var members)) families[boss.Family] = members = new List<RunBoss>();
            members.Add(boss);
        }
        // No boss card replaces or changes a hero power: a boss keeps its signature power (Highlord Omokk lost ME SMASH to Sir
        // Finley), and the player keeps the run's. Found by playing each card on the engine (HeroPowerChange), not by a list.
        var changers = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (RunBoss boss in def.Bosses)
            foreach (string id in boss.Deck.Concat(boss.Board).Distinct())
            {
                if (!changers.TryGetValue(id, out string why)) changers[id] = why = HeroPowerChange(id);
                Check(why == null, area, "boss " + boss.Id + ": " + id + " (" + Find(id)?.Name + ") changes a hero power: " + why);
            }
        Console.WriteLine("bosses: " + changers.Count + " distinct deck and board cards played for hero power changes");
        // The check itself sees the known kinds: a Discover (Sir Finley), a replacement (Justicar, Shadowform, Vilefin
        // Inquisitor), a Deathrattle hero (Majordomo), a cost change (Raza) and a hero card; and not a plain minion or spell.
        foreach (var known in new[] { ("LOE_076", true), ("AT_132", true), ("EX1_625", true), ("OG_006", true), ("BRM_027", true),
            ("CFM_020", true), ("CORE_EX1_323", true), ("CS2_120", false), ("CS2_029", false), ("EX1_066", false) })
            Check((HeroPowerChange(known.Item1) != null) == known.Item2, area, "the hero power check " + (known.Item2 ? "finds " : "passes ")
                + known.Item1 + " (" + Find(known.Item1)?.Name + "): " + (HeroPowerChange(known.Item1) ?? "no change"));
        // make_bosses.py leaves them out of the decks it generates (HERO_POWER_CHANGERS, and every hero card): each id it lists
        // really changes a hero power.
        Match listed = Regex.Match(Read("source", "make_bosses.py"), @"HERO_POWER_CHANGERS\s*=\s*\{([^}]*)\}", RegexOptions.Singleline);
        var generatorIds = listed.Success ? Regex.Matches(listed.Groups[1].Value, "\"([A-Za-z0-9_]+)\"").Cast<Match>().Select(x => x.Groups[1].Value).ToList() : new List<string>();
        Check(generatorIds.Count > 0, area, "make_bosses.py has a HERO_POWER_CHANGERS set");
        foreach (string id in generatorIds) Check(HeroPowerChange(id) != null, area, "make_bosses.py HERO_POWER_CHANGERS: " + id + " changes a hero power");        foreach (var family in families.Where(f => f.Value.Count > 1))
        {
            var rounds = family.Value.SelectMany(b => b.Rounds).ToList();
            Check(Duplicates(rounds.Select(r => r.ToString())).Count() == 0, area, "family " + family.Key + ": one form per round (" + string.Join(",", rounds) + ")");
        }
        // Boss relics: passive treasures the engine implements, on bosses that exist.
        foreach (var pair in def.Remix.BossRelics)
        {
            Check(def.Boss(pair.Key) != null, area, "relics of an unknown boss " + pair.Key);
            foreach (string id in pair.Value) Card(area, "boss " + pair.Key + " relic", id, true, true);
        }
        foreach (var pair in def.Remix.BossCore)
            Check(def.Boss(pair.Key) != null && pair.Value.All(def.Boss(pair.Key).Deck.Contains), area, "boss " + pair.Key + ": core cards are deck cards");
        // Boss affixes: every tier the budget buys has a pool, the budget grows with the round, and each boss's draw at its
        // rounds (on its core, as the run passes it) spends the points on valid affixes.
        RunBossAffixRules bossAffixes = def.Remix.BossAffixes;
        if (bossAffixes != null && def.Affixes != null)
        {
            var tiers = new HashSet<string>(def.Affixes.Pools.Values.SelectMany(t => t.Keys));
            foreach (string tier in bossAffixes.Points.Keys)
                Check(tier == RunBossAffixRules.Legendary || tiers.Contains(tier), area, "bossAffixes.points: tier " + tier + " has an affix pool");
            foreach (string tier in bossAffixes.LegendaryTiers)
                Check(tiers.Contains(tier), area, "bossAffixes.legendary: tier " + tier + " has an affix pool");
            for (int round = 2; round <= def.Rounds.Count; round++)
                Check(bossAffixes.BudgetAt(round) >= bossAffixes.BudgetAt(round - 1), area, "bossAffixes.budget: round " + round + " has at least round " + (round - 1) + "'s points");
            IRunAffixCards cards = RunAffixCards.Engine;
            // A floor entry (remix 8.9, bossAffixes.floor) is free: it is not paid from the budget.
            int Cost(string tier) => tier == RunBossAffixRules.Floor ? 0 : bossAffixes.Points[tier];
            var byRound = new SortedDictionary<int, List<string>>();
            foreach (RunBoss boss in def.Bosses.Where(b => b.Deck.Count > 0))
            {
                def.Remix.BossCore.TryGetValue(boss.Id, out var core);
                foreach (int round in boss.Rounds)
                {
                    var draw = bossAffixes.Draw(def.Affixes, cards, boss, core, round, 1);
                    Check(draw.Spent <= draw.Budget && draw.Spent == draw.Tiers.Values.Sum(Cost), area,
                        "boss " + boss.Id + " r" + round + ": spends " + draw.Spent + " of " + draw.Budget + " boss-affix points");
                    foreach (var pair in draw.Affixes)
                    {
                        var held = new List<string>();
                        foreach (string affix in pair.Value)
                        {
                            Check(cards.CanTake(pair.Key, held, affix), area, "boss " + boss.Id + " r" + round + ": " + pair.Key + " can take " + affix);
                            held.Add(affix);
                        }
                    }
                    // remix 8.16: any of its cards may be golden from round 3 (bossGolden): each one builds golden with its
                    // affixes in "+", none dropped.
                    if (def.Remix.BossGoldenAt(round) > 0)
                    {
                        var warnings = new List<string>();
                        var goldenAll = boss.Deck.Distinct().Where(id => Find(id) != null && RunAffixRules.Types.Contains(cards.TypeOf(id))).ToDictionary(id => id, id => 1);
                        var built = RunAffixCards.Deck(boss.Deck.Where(id => Find(id) != null).Select(id => Find(id)),
                            draw.Affixes.ToDictionary(p => p.Key, p => (IReadOnlyList<string>)p.Value), golden: goldenAll, warn: warnings.Add);
                        Check(warnings.Count == 0 && built.Count(c => c[GameTag.PREMIUM] == 1) == goldenAll.Count, area,
                            "boss " + boss.Id + " r" + round + ": every card builds golden with its affixes in \"+\" (" + string.Join("; ", warnings) + ")");
                    }
                    if (!byRound.TryGetValue(round, out var lines)) byRound[round] = lines = new List<string>();
                    lines.Add(boss.Id + " " + draw.Spent + "/" + draw.Budget + ": " + string.Join(", ", draw.Tiers.Where(p => p.Value != RunBossAffixRules.Floor).OrderByDescending(p => Cost(p.Value))
                        .Select(p => p.Value + " " + (Find(p.Key)?.Name ?? p.Key) + " [" + string.Join("+", draw.Affixes[p.Key]) + "]")) + " +" + draw.Tiers.Count(p => p.Value == RunBossAffixRules.Floor) + " floor");
                }
            }
            foreach (int round in new[] { 5, 8 }.Where(byRound.ContainsKey))
                Console.WriteLine("boss affixes r" + round + " (seed 1): " + string.Join(" | ", byRound[round].Take(3)));
        }
        // Which adventures the bosses come from (the wiki page names it).
        var sources = def.Bosses.GroupBy(b => Regex.Match(b.Source ?? "", @"wiki/([^#/]+)").Groups[1].Value).OrderByDescending(g => g.Count())
            .Select(g => g.Key + " " + g.Count()).ToList();
        Console.WriteLine("bosses by source page: " + Short(sources, 40));
        Console.WriteLine("bosses: " + def.Bosses.Count + " entries, " + admission.Bosses.Count + " admitted, " + families.Count + " families");
    }

    // remix 8.10 (--midrange-finals, remix/bosses/finals.json): round 8 holds the seven midrange finals (Azari came back
    // with his 9.2 power and a deck of his own) and nothing else, no
    // Kobolds final is anywhere in the run, every final is admitted with its own hero power and signature cards, its deck is
    // left out of the 8.9 deck upgrade, and no final's deck has a board wipe, heal or armor stall, mill or steal card.
    private static readonly string[] MidrangeFinals = { "the-lich-king", "ragnaros-the-firelord", "nefarian", "prince-malchezaar",
        "general-husam", "captain-hooktusk-pirates-mark", "azari-the-devourer" };
    private static readonly string[] KoboldsFinals = { "king-togwaggle", "the-darkness", "vustrasz-the-ancient", "xol-the-unscathed" };
    // Board wipes and stall cards a final never plays (by id), on top of the text patterns below.
    private static readonly string[] FinalDenyCards = { "CS2_032", "CS2_028", "EX1_312", "NEW1_021", "CS2_062", "EX1_407", "EX1_619",
        "CS2_093", "CS1_112", "EX1_303", "GVG_008", "NEW1_030", "CFM_662", "LOE_111", "EX1_400", "BRM_015", "OG_149", "BRMA17_4",
        "KARA_13_12", "CS1_113", "EX1_091", "EX1_334", "GVG_069", "LOE_011" };
    private static readonly string[] FinalDenyText = { "all minions", "all other minions", "all enemy minions", "all characters",
        "restore", "armor", "take control", "gain control", "your opponent draws", "both players draw" };

    private static string Plain(string id) => Regex.Replace(Regex.Replace(Find(id)?.Text ?? "", @"<[^>]+>|\[x\]|[$#@]", "").Replace('_', ' '), @"\s+", " ").Trim();

    // Madness (the user, 27/12): from the fourth fight a boss carries as many passives as the player, its own relic included, and before it 0, 0
    // and 1; an enhanced one,
    // as many or more. Runs on the map, the enhanced fight of a row first in half of them.
    private static void Parity(RunDefinition def, RunAdmission admission, int last)
    {
        const string area = "boss-relics-parity";
        var bad = new List<string>();
        var seen = new SortedDictionary<string, SortedDictionary<string, int>>(StringComparer.Ordinal);
        for (long seed = 1; seed <= 60; seed++)
        {
            var engine = new RunEngine(admission, allowIncomplete: false) { MapRuns = true, AffixesOff = true, GoldenCardsOff = true, HeroPowerChoiceOff = true };
            void Leave(RunState s) { while (s.Offer != null) { if (s.Offer.Kind == RunRewardKind.Shop) engine.Skip(s); else engine.Choose(s, 0); } }
            RunState run = engine.Start(new[] { "MAGE", "WARRIOR", "DRUID" }[seed % 3], new[] { "HERO_08", "HERO_01", "HERO_06" }[seed % 3], seed);
            Leave(run);
            RunMapLayout map = engine.MapLayout(run);
            for (int guard = 0; guard < 60 && run.Status == RunStatus.Active; guard++)
            {
                var open = engine.MapStates(run).Where(p => p.Value == RunMapNodeState.Unlocked).Select(p => map.ById(p.Key)).ToList();
                RunMapNode pick = open.FirstOrDefault(n => n.IsFight && (n.Kind == RunMapKind.Enhanced) == (seed % 2 == 0)) ?? open.FirstOrDefault(n => n.IsFight) ?? open.First();
                if (pick.IsVisit) { engine.VisitMapNode(run, pick.Id); Leave(run); continue; }
                engine.SelectMapFight(run, pick.Id);
                RunEncounter e = engine.NextEncounter(run);
                bool enhanced = pick.Kind == RunMapKind.Enhanced;
                int has = (e.BossRelics?.Count ?? 0) + (e.BossTreasures?.Count ?? 0);
                // Before the last fight an enhanced boss without a relic of its own ties with the plain ones.
                if (enhanced ? has < Math.Min(run.Round, last - 2) || has > last - 1 : has != (run.Round < 4 ? Math.Max(0, run.Round - 2) : run.Round - 1))
                    bad.Add(e.Boss.Id + " s" + seed + " r" + run.Round + (enhanced ? " enhanced: " : ": ") + has);
                string row = "fight " + run.Round + (enhanced ? " enhanced" : ""), cell = has + " against " + run.Passives.Count;
                if (!seen.TryGetValue(row, out var cells)) seen[row] = cells = new SortedDictionary<string, int>(StringComparer.Ordinal);
                cells[cell] = cells.TryGetValue(cell, out int times) ? times + 1 : 1;
                engine.ResolveFight(run, RunFightResult.Won);
                Leave(run);
            }
        }
        foreach (var row in seen) Console.WriteLine("boss relics against the player's, " + row.Key + ": " + string.Join(", ", row.Value.Select(c => c.Key + " x" + c.Value)));
        Check(seen.Count(r => r.Key.EndsWith("enhanced")) >= 4 && bad.Count == 0, area, "none in the first two fights, one in the third, then as many as the player; an enhanced boss never fewer than the player: " + string.Join("; ", bad.Take(12)));
    }

    // Madness (the user, 26/12: relics that go with the boss's deck): never one that does nothing for the deck, more
    // often the ones that do most, and not always the same.
    private static void Suits(RunDefinition def, RunAdmission admission, RunBossPower power, int last)
    {
        const string area = "boss-relics-suit";
        Check(power.Suit != null && power.Fit == null, area, "Madness draws a boss's treasures by its deck");
        if (power.Suit == null) return;
        // The user, 26/12: +10 Spell Damage killed on turn 1. The player keeps it.
        const string scroll = "ULDA_117";
        Check(power.TreasureWithheld.Contains(scroll) && def.Remix.BossRelics.Values.All(own => !own.Contains(scroll)) && def.PassiveTreasures.Contains(scroll), area,
            "no Madness boss holds Scroll of Nonsense");
        Check(power.Suit.Rows.All(r => def.PassiveTreasures.Contains(r.Id) && !power.TreasureWithheld.Contains(r.Id) && !def.Relics.IsClassRelic(r.Id)), area,
            "every row is a treasure a boss may take: " + string.Join(", ", power.Suit.Rows.Where(r => !def.PassiveTreasures.Contains(r.Id) || power.TreasureWithheld.Contains(r.Id) || def.Relics.IsClassRelic(r.Id)).Select(r => r.Id)));
        var bad = new List<string>();
        int all = 0, suiting = 0, bosses = 0, varied = 0, fixedOne = 0, none = 0;
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0 && b.Rounds.Any(r => r >= 2)))
            foreach (int round in boss.Rounds.Where(r => r >= 2))
            {
                var score = power.Suit.Scores(def, admission, boss, boss.Deck);
                int count = power.TreasuresAt(round) + (round == last ? power.FinalTreasures : 0);
                var draws = Enumerable.Range(1, 30).Select(seed => power.TakeTreasures(def, admission, boss, new string[0], round, seed, round == last)).ToList();
                if (count == 0)
                {
                    none++;
                    if (round != 2 || draws.Any(d => d.Count > 0)) bad.Add(boss.Id + " r" + round + ": not the none of fight 2");
                    continue;
                }
                bosses++;
                // With one treasure to take (fight 3), a swarm deck with enough spells always takes the one that replaces Band of Bees.
                if (draws.Select(d => string.Join(",", d.OrderBy(t => t))).Distinct().Count() > 1) varied++;
                else if (count == 1 && draws.All(d => power.SwarmInstead.Contains(d.Single())) && power.IsSwarm(def, admission, boss.Deck)) fixedOne++;
                all += draws.Sum(d => d.Count);
                suiting += draws.Sum(d => d.Count(t => score.TryGetValue(t, out int s) && s > 0));
                foreach (var taken in draws)
                    if (taken.Count != count || taken.Distinct().Count() != count || taken.Any(t => score.TryGetValue(t, out int s) && s <= 0)) { bad.Add(boss.Id + " r" + round + ": " + string.Join("+", taken)); break; }
                if (round == last)
                    Console.WriteLine("suit " + boss.Id + ": " + string.Join(", ", draws.SelectMany(d => d).GroupBy(t => t).OrderByDescending(g => g.Count()).Take(12)
                        .Select(g => (power.Suit.Rows.FirstOrDefault(r => r.Id == g.Key) == null ? "(" + g.Key + ")" : g.Key + " " + score[g.Key]) + " x" + g.Count())));
            }
        foreach (string id in new[] { "the-lich-king", "nefarian" })
        {
            RunBoss tokens = def.Bosses.First(b => b.Id == id);
            Check(power.Suit.Scores(def, admission, tokens, tokens.Deck)["ULDA_046"] == 0, area, id + ": no Band of Bees beside a Hero Power that summons small minions");
        }
        Check(bad.Count == 0, area, "as many as the round gives, and none that does nothing for the deck: " + string.Join("; ", bad.Take(8)));
        Check(varied + fixedOne == bosses, area, "a boss's treasures change from run to run (" + varied + " and " + fixedOne + " swarm decks of fight 3, of " + bosses + ")");
        Check(suiting * 10 >= all * 9, area, "nine in ten do something for the deck (" + suiting + " of " + all + ")");
        Console.WriteLine("boss relics that suit: " + suiting + " of " + all + " in " + bosses + " bosses; " + fixedOne + " swarm decks of fight 3 always take the same one; " + none + " bosses of fight 2 take none");
    }

    private static void Finals(RunDefinition def, RunAdmission admission)
    {
        const string area = "finals";
        var round8 = def.Bosses.Where(b => b.Rounds.Contains(8)).Select(b => b.Id).ToList();
        Check(new HashSet<string>(round8).SetEquals(MidrangeFinals), area, "round 8 holds exactly the seven midrange finals: " + string.Join(", ", round8));
        foreach (RunBoss boss in def.Bosses)
            Check(!KoboldsFinals.Any(k => boss.Id == k || boss.Id.StartsWith(k + "-r", StringComparison.Ordinal) || boss.Family == k), area,
                boss.Id + ": no Kobolds final in the run");
        var signature = new Dictionary<string, string[]> { { "the-lich-king", new[] { "ICCA08_017" } }, { "nefarian", new[] { "BRMA17_7" } },
            { "prince-malchezaar", new[] { "KARA_13_11" } }, { "captain-hooktusk-pirates-mark", new[] { "TRLA_187t" } } };
        var powers = new Dictionary<string, string> { { "the-lich-king", "ICCA08_002p" }, { "ragnaros-the-firelord", "BRM_027p" },
            { "nefarian", "BRMA17_5" }, { "prince-malchezaar", "KARA_13_13" }, { "general-husam", "ULDA_BOSS_73p" },
            { "captain-hooktusk-pirates-mark", "CS2_083b" }, { "azari-the-devourer", "LOOTA_BOSS_34p" } };
        foreach (string id in MidrangeFinals)
        {
            RunBoss boss = def.Boss(id);
            if (boss == null) { Check(false, area, id + ": in the variant"); continue; }
            Check(boss.Rounds.SequenceEqual(new[] { 8 }), area, id + ": round 8 only");
            Check(admission.Bosses.Contains(id), area, id + ": admitted");
            Check(boss.HeroPower == powers[id] && Playable(boss.HeroPower) && Labelled(boss.Hero), area, id + ": its own hero and hero power " + boss.HeroPower);
            Check(boss.Deck.Count == 30 && boss.Deck.All(Playable), area, id + ": 30 playable cards");
            Check(boss.Health >= 60 && boss.Health <= 150, area, id + ": final Health " + boss.Health);
            if (signature.TryGetValue(id, out var own))
                Check(own.All(c => boss.Deck.Contains(c) || (boss.Board ?? new string[0]).Contains(c)), area, id + ": keeps " + string.Join(", ", own));
            Check(def.Remix.BossDeckUpgrade == null || def.Remix.BossDeckUpgrade.Keep.Contains(id), area, id + ": left out of the deck upgrade");
            // Madness' finals wipe on purpose since 26/12 (the user): only the cards finals.json's "madness" brings in may.
            foreach (string card in boss.Deck.Distinct().Where(c => !FinalFight.Brings(id, c)))
            {
                string text = Regex.Replace(Find(card)?.Text ?? "", @"<[^>]+>|\[x\]|[$#@]", "").Replace('_', ' ').Replace('\n', ' ').ToLowerInvariant();
                string hit = FinalDenyText.FirstOrDefault(text.Contains);
                Check(!FinalDenyCards.Contains(card) && hit == null, area, id + ": " + card + " (" + Find(card)?.Name + ") is a wipe or stall card" + (hit == null ? "" : " (\"" + hit + "\")"));
            }
        }
        // remix 8.80 (the user: General Husam gives all his minions Rush and played a Rush deck, so his passive did nothing): a boss
        // whose passive gives every minion a keyword plays minions that did not have it, or the gift is wasted.
        int gifts = 0;
        foreach (RunBoss boss in def.Bosses)
            foreach (Match gift in Regex.Matches(Plain(boss.HeroPower), @"your minions have ([A-Z][a-z]+(?: [A-Z][a-z]+)?)"))
            {
                string keyword = gift.Groups[1].Value;
                int own = boss.Deck.Count(c => Regex.IsMatch(Plain(c), @"(?:^|[.,] ?)" + keyword + @"\b(?! minion)"));
                gifts++;
                Check(own <= 2, area, boss.Id + ": its passive gives " + keyword + " and " + own + " of its cards already have it");
            }
        Check(gifts > 0, area, "some boss gives its minions a keyword");
        Console.WriteLine("finals (round 8): " + string.Join(", ", MidrangeFinals.Select(def.Boss).Where(b => b != null)
            .Select(b => b.Id + " " + b.Health + " hp, avg cost " + b.Deck.Average(c => Find(c)?.Cost ?? 0).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture))));
    }

    // remix 8.37, the provisional boss rebalance (remix/README.md): the trades into a boss deck stay on its plan, the late
    // bosses carry more treasures and the final the most, and the Rastakhan Shrines start Dormant for 3 of the boss's turns.
    private static readonly string[] OffPlanTreasures = { "LOOTA_833", "DALA_712", "GILA_910", "DALA_701", "DALA_720", "PVPDR_SW_Passive20",
        "PVPDR_AV_Passive03", "DALA_737", "GILA_607", "PVPDR_TSC_Passive2", "PVPDR_TSC_Passive4" };
    // remix 8.39 (the user: healing, Reborn or copies are fine while the boss threatens; a war of attrition with no danger is
    // not): Shadowcasting 101 and Ring of Refreshment are never a boss's; of the sustain ones (heal, armor, defence) a boss
    // takes one at most.
    internal static readonly string[] StallTreasures = { "PVPDR_AV_Passive04", "PVPDR_AV_Passive30" };
    internal static readonly string[] SustainTreasures = { "DALA_728", "GILA_506", "ULDA_208", "PVPDR_BAR_Passive06" };

    private static void BossRebalance(RunDefinition def, RunAdmission admission)
    {
        const string area = "boss-rebalance";
        RunBossPower power = def.Remix.BossPower;
        RunBossDeckUpgrade upgrade = def.Remix.BossDeckUpgrade;
        if (power == null || upgrade == null) { Check(false, area, "bossPower and bossDeckUpgrade are on"); return; }
        Check(power.Plan != null && power.Plan.Power.Count > 0 && power.Plan.Power.TryGetValue(RunBossPlan.Chaos, out int chaos) && chaos < 0,
            area, "bossPower.plan weighs the tags, chaos below 0");
        Check(def.Remix.Archetypes != null, area, "the archetypes block is there: the plan reads a deck's tags");

        // Treasures (the user, 26/12): as many as the player's passives at the fight; the final's are RunFinalFight's (FinalFight.cs).
        Check(power.FinalTreasures == 2, area, "without its fixed relics the final boss takes 2 more treasures (" + power.FinalTreasures + ")");
        Check(power.TreasurePrefer.Count > 0 && !power.TreasurePrefer.Any(power.TreasureWithheld.Contains)
            && power.TreasurePrefer.All(def.PassiveTreasures.Contains), area,
            "the preferred treasures are passive treasures of the run and none is withheld");
        Check(OffPlanTreasures.All(power.TreasureWithheld.Contains), area, "the treasures that play random off-plan cards are withheld");
        Check(StallTreasures.All(power.TreasureWithheld.Contains) && !StallTreasures.Any(power.TreasurePrefer.Contains), area,
            "the stall treasures are withheld and none is preferred: " + string.Join(", ", StallTreasures.Where(t => !power.TreasureWithheld.Contains(t))));
        Check(power.TreasurePrefer.Count(admission.PassiveTreasures.Contains) >= power.TreasuresAt(def.Rounds.Count) + power.FinalTreasures, area,
            "enough preferred treasures for the final boss (" + power.TreasurePrefer.Count(admission.PassiveTreasures.Contains) + ")");
        Check(SustainTreasures.All(power.TreasureSustain.Contains) && !power.TreasureSustain.Any(power.TreasurePrefer.Contains), area,
            "the sustain treasures are listed and none is preferred (" + string.Join(", ", power.TreasureSustain) + ")");
        int last = def.Rounds.Count;
        // No boss of rounds 2 to 8, the final included, ever takes a stall treasure or two sustain ones (a few seeds; the run's
        // own passives none).
        int given = 0;
        var stalls = new List<string>();
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id)))
            foreach (int round in Enumerable.Range(2, last - 1))
                foreach (long seed in new long[] { 3, 77, 2027, 90210 })
                    foreach (bool isFinal in round == last ? new[] { false, true } : new[] { false })
                    {
                        var taken = power.TakeTreasures(def, admission, boss, new string[0], round, seed, isFinal);
                        given += taken.Count;
                        stalls.AddRange(taken.Where(StallTreasures.Contains).Select(t => boss.Id + " r" + round + ": " + t));
                        if (taken.Count(power.TreasureSustain.Contains) > 1)
                            stalls.Add(boss.Id + " r" + round + ": " + string.Join("+", taken.Where(power.TreasureSustain.Contains)));
                    }
        Check(given > 0 && stalls.Count == 0, area, given + " boss treasures of rounds 2-8, none a stall one, one sustain at most" + (stalls.Count == 0 ? "" : ": " + string.Join("; ", stalls.Take(12))));
        Check(Enumerable.Range(1, last - 1).Select(power.TreasuresAt).SequenceEqual(new[] { 0, 0, 1, 3, 4, 5, 6 }), area, "a boss takes no treasure in fights 1 and 2, one in the third, then as many as the player");
        Console.WriteLine("boss treasures by round: " + string.Join(", ", Enumerable.Range(1, last).Select(r => r + ":" + power.TreasuresAt(r))));
        Parity(def, admission, last);

        Suits(def, admission, power, last);

        // Trades stay on plan: every boss of rounds 4 to 8, at its rounds and its elite tier, a few seeds.
        IRunAffixCards cards = admission.AffixCards;
        int trades = 0, offPlan = 0;
        var leaks = new List<string>();
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0))
        {
            def.Remix.BossCore.TryGetValue(boss.Id, out var core);
            foreach (int round in boss.Rounds.SelectMany(r => new[] { r, r + 1 }).Where(r => r >= 4 && r <= last).Distinct())
                foreach (long seed in new long[] { 11, 2027, 90210 })
                {
                    var upgraded = upgrade.Apply(def, admission, boss, core, round, seed);
                    var shaped = power.Shape(def, admission, boss, upgraded ?? boss.Deck, core, round, seed, out _, upgrade.ThemeBuckets);
                    // Each rule reads the plan of the deck it trades into: the upgrade the boss's deck, the curve fix and the
                    // board clears the upgraded one.
                    foreach (var (from, to, rule) in new[] { (boss.Deck, upgraded, "upgrade"), (upgraded ?? boss.Deck, shaped, "curve/clears") })
                    {
                        if (to == null) continue;
                        var plan = RunBossPlan.Of(power.Plan, def, from, cards);
                        var before = from.GroupBy(c => c).ToDictionary(g => g.Key, g => g.Count());
                        foreach (string card in to)
                        {
                            if (before.TryGetValue(card, out int n) && n > 0) { before[card] = n - 1; continue; }
                            trades++;
                            if (!plan.OffPlan(card)) continue;
                            offPlan++;
                            if (leaks.Count < 12) leaks.Add(boss.Id + " r" + round + " " + rule + ": " + card + " (" + Find(card)?.Name + ")");
                        }
                    }
                }
        }
        // Ragnaros took Tar Creeper, Dragon's Fury and a random-spell deck before remix 8.37: now no trade brings a card off
        // the plan of the deck it goes into ("chaos", or a tribe or mechanic the deck does not play).
        Check(trades > 0 && offPlan == 0, area, offPlan + " off-plan cards in " + trades + " trades into boss decks of rounds 4-8"
            + (leaks.Count == 0 ? "" : ": " + string.Join("; ", leaks)));
        Console.WriteLine("boss trades of rounds 4-8: " + trades + ", off plan " + offPlan);

        // remix 8.90: the smaller deck has the round's number of cards and the whole deck's curve; only its core and its board clears
        // can put a tier over its share.
        var runs = new RunEngine(admission, allowIncomplete: true);
        RunState fight = runs.Start("MAGE", "HERO_08", 890);
        int small = 0, uneven = 0, fewest = int.MaxValue;
        var bad = new List<string>();
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0))
        {
            def.Remix.BossCore.TryGetValue(boss.Id, out var core);
            foreach (int round in boss.Rounds)
                foreach (long seed in new long[] { 11, 2027, 90210 })
                {
                    var upgraded = upgrade.Apply(def, admission, boss, core, round, seed);
                    var whole = power.Shape(def, admission, boss, upgraded ?? boss.Deck, core, round, seed, out var clears, upgrade.ThemeBuckets) ?? upgraded ?? boss.Deck;
                    fight.BossesDefeated = round - 1;
                    fight.Seed = seed;
                    var deck = runs.BossDeck(fight, new RunBoss { Id = boss.Id, Hero = boss.Hero, Deck = whole }, core, null, clears);
                    int size = round > def.Remix.BossDeckSize.Count ? whole.Count : Math.Min(whole.Count, Math.Max(fight.Deck.Count, def.Remix.BossDeckSize[round - 1]));
                    if ((deck ?? whole).Count != size) bad.Add(boss.Id + " r" + round + ": " + (deck ?? whole).Count + " cards");
                    if (deck == null) continue;
                    small++;
                    var curve = runs.BossDeckCurve(whole, size);
                    var held = Enumerable.Range(0, 3).Select(t => deck.Count(c => runs.BossCostTier(c) == t)).ToArray();
                    fewest = Math.Min(fewest, held[0] * 100 / size);
                    if (held.SequenceEqual(curve)) continue;
                    uneven++;
                    int forced(int t) => deck.Count(c => runs.BossCostTier(c) == t && (core?.Contains(c) == true || clears?.Contains(c) == true));
                    if (Enumerable.Range(0, 3).Any(t => held[t] > curve[t] && held[t] > forced(t))) bad.Add(boss.Id + " r" + round + ": " + string.Join("/", held) + " for " + string.Join("/", curve));
                }
        }
        Check(small > 100 && bad.Count == 0, area, "a smaller boss deck keeps its round's size and its curve: " + string.Join("; ", bad.Take(12)));
        Console.WriteLine("smaller boss decks: " + small + ", " + uneven + " with a core over its share of the curve; cards of 3 or less, at least " + fewest + " %");

        // The Rastakhan Shrines on the boss side start as their sleeping form: Dormant, 3 turns, waking into the Shrine at the
        // start of the boss's third own turn (remix 8.51, the user's decision of 15/12: back from 8.49's 4, as a Shrine that dies).
        // Its counter is its printed ENCHANTMENT_BANNER_TEXT, the client's "Turns until this revives: N" string N: 3, 2, 1.
        var shrines = def.Bosses.SelectMany(b => (b.Board ?? new string[0]).Where(c => c.StartsWith("TRLA_", StringComparison.Ordinal)).Select(c => (b.Id, c)))
            .ToList();
        Check(shrines.Count >= 26, area, shrines.Count + " Rastakhan boss boards");
        foreach (var (id, card) in shrines.GroupBy(x => x.c).Select(g => g.First()))
        {
            string woke = ShrineWakes(card, out string why);
            Check(woke == card.Substring(0, card.Length - 1) && card.EndsWith("t", StringComparison.Ordinal), area,
                id + ": its Shrine " + card + " starts Dormant 3 turns and wakes on the boss's third turn (" + why + ")");
        }
    }

    // The card a boss-side starting board card turns into: it must be Dormant with 3 turns at the start, still Dormant at the
    // end of the boss's second turn, and awake at the start of its third. Null and why, otherwise.
    private static string ShrineWakes(string card, out string why)
    {
        string[] deck = { "CS2_120", "CS2_189", "CS2_172", "CS2_186", "CS2_168", "CS2_171", "CS2_182", "CS2_200" };
        SabberStoneCore.Model.Game game;
        try
        {
            game = new SabberStoneCore.Model.Game(new SabberStoneCore.Config.GameConfig {
                Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, FormatType = FormatType.FT_WILD,
                PoolFormat = SabberStoneCore.Config.GenerationFormat.Wild,
                Player1Deck = deck.Select(EngineCards.FromId).ToList(), Player2Deck = deck.Select(EngineCards.FromId).ToList(),
                Player2StartingBoard = new[] { card },
                StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 7, History = false, Logging = false });
            game.StartGame();
        }
        catch (Exception e) { why = "no game: " + e.Message; return null; }
        SabberStoneCore.Model.Entities.Minion Shrine() => game.Player2.BoardZone.FirstOrDefault();
        var m = Shrine();
        if (m == null || !m.IsDormant || DormantRules.TurnsRemaining(m) != 3 || m[GameTag.ENCHANTMENT_BANNER_TEXT] != 3)
        {
            why = m == null ? "not on the board" : "Dormant " + m.IsDormant + ", " + DormantRules.TurnsRemaining(m) + " turns, banner "
                + m[GameTag.ENCHANTMENT_BANNER_TEXT];
            return null;
        }
        int bossTurns = 0;
        for (int i = 0; i < 8 && game.State == State.RUNNING; i++)
        {
            game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(game.CurrentPlayer));
            if (game.CurrentPlayer != game.Player2) continue;
            bossTurns++;
            m = Shrine();
            if (bossTurns < 3 && (m == null || !m.IsDormant)) { why = "awake on the boss's turn " + bossTurns; return null; }
            if (bossTurns < 3 && m[GameTag.ENCHANTMENT_BANNER_TEXT] != 3 - bossTurns)
            {
                why = "banner " + m[GameTag.ENCHANTMENT_BANNER_TEXT] + " on the boss's turn " + bossTurns + ", not " + (3 - bossTurns);
                return null;
            }
            if (bossTurns == 3)
            {
                why = m == null ? "gone" : m.Card.Id + (m.IsDormant ? " still Dormant" : " awake");
                return m == null || m.IsDormant ? null : m.Card.Id;
            }
        }
        why = "the game ended";
        return null;
    }

    // Whether playing the card replaces or changes a hero power, either player's, on the engine: a hero card always does (it
    // brings its own); any other card is played in a small game (each of its first play options: targets, Choose One branches),
    // its choices answered with the first card (Sir Finley's Discover), its minions and weapon destroyed (a Deathrattle such
    // as Majordomo's or Charged Hammer's) and two turns ended (turn triggers). A change of the hero power's card or entity, of its
    // Cost (Raza), or of the hero counts. Null: no change seen; otherwise what changed.
    private static string HeroPowerChange(string id)
    {
        EngineCard card = Find(id);
        if (card == null || !card.Implemented) return null;
        if (card.Type == CardType.HERO) return "a hero card (brings its own hero power)";
        if (card.Type != CardType.MINION && card.Type != CardType.SPELL && card.Type != CardType.WEAPON && card.Type != CardType.LOCATION) return null;
        var classes = new[] { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST, CardClass.ROGUE,
            CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR, CardClass.DEMONHUNTER, CardClass.DEATHKNIGHT };
        CardClass cls = classes.Contains(card.Class) ? card.Class : CardClass.MAGE;
        // A deck without duplicates (Raza, Reno-style conditions hold).
        string[] deck = { "CS2_120", "CS2_189", "CS2_172", "CS2_186", "CS2_168", "CS2_171", "CS2_182", "CS2_200" };
        for (int option = 0; option < 4; option++)
        {
            SabberStoneCore.Model.Game game;
            try
            {
                game = new SabberStoneCore.Model.Game(new SabberStoneCore.Config.GameConfig {
                    Player1HeroClass = cls, Player2HeroClass = CardClass.WARRIOR, FormatType = FormatType.FT_WILD,
                    PoolFormat = SabberStoneCore.Config.GenerationFormat.Wild,
                    Player1Deck = deck.Select(EngineCards.FromId).ToList(), Player2Deck = deck.Select(EngineCards.FromId).ToList(),
                    StartPlayer = 1, Shuffle = false, SkipMulligan = true, RandomSeed = 11 + option, History = false, Logging = false });
                game.StartGame();
            }
            catch (Exception) { return null; }
            var p1 = game.Player1;
            p1.BaseMana = 10; p1.UsedMana = 0;
            var before = new[] { game.Player1, game.Player2 }.Select(p => (p.Hero.Card, p.Hero.HeroPower, p.Hero.HeroPower?.Card, p.Hero.HeroPower?.Cost ?? -1)).ToArray();
            SabberStoneCore.Model.Entities.IPlayable played;
            try
            {
                foreach (string minion in new[] { "CS2_186", "CS2_120" })
                {
                    SabberStoneCore.Model.Entities.Entity.FromCard(game.Player2, EngineCards.FromId(minion), zone: game.Player2.BoardZone);
                    SabberStoneCore.Model.Entities.Entity.FromCard(p1, EngineCards.FromId(minion), zone: p1.BoardZone);
                }
                played = SabberStoneCore.Model.Entities.Entity.FromCard(p1, card, zone: p1.HandZone);
            }
            catch (Exception) { return null; }
            var plays = p1.Options().Where(t => t is SabberStoneCore.Tasks.PlayerTasks.PlayCardTask && t.Source == played).ToList();
            if (option >= plays.Count) break;
            try
            {
                void Answer()
                {
                    for (int i = 0; i < 6 && game.State == State.RUNNING; i++)
                    {
                        var chooser = game.Player1.Choice != null ? game.Player1 : game.Player2.Choice != null ? game.Player2 : null;
                        if (chooser == null || chooser.Choice.Choices.Count == 0) return;
                        game.Process(SabberStoneCore.Tasks.PlayerTasks.ChooseTask.Pick(chooser, chooser.Choice.Choices[0]));
                    }
                }
                game.Process(plays[option]);
                Answer();
                foreach (var m in p1.BoardZone.ToList()) m.ToBeDestroyed = true;
                if (p1.Hero.Weapon != null) p1.Hero.Weapon.ToBeDestroyed = true;
                game.DeathProcessingAndAuraUpdate();
                Answer();
                for (int turn = 0; turn < 2 && game.State == State.RUNNING; turn++)
                {
                    game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(game.CurrentPlayer));
                    Answer();
                }
            }
            catch (Exception) { }
            var players = new[] { game.Player1, game.Player2 };
            for (int i = 0; i < 2; i++)
            {
                var p = players[i];
                string who = i == 0 ? "its player's" : "the opponent's";
                if (p.Hero.Card != before[i].Item1) return who + " hero becomes " + p.Hero.Card.Id;
                if (p.Hero.HeroPower?.Card != before[i].Item3 || !ReferenceEquals(p.Hero.HeroPower, before[i].Item2))
                    return who + " hero power becomes " + p.Hero.HeroPower?.Card?.Id;
                if ((p.Hero.HeroPower?.Cost ?? -1) != before[i].Item4) return who + " hero power costs " + p.Hero.HeroPower?.Cost;
            }
        }
        return null;
    }

    private static void HeroPowers(RunDefinition def)
    {
        const string area = "hero-powers";
        RunHeroPowerOptions hp = def.Remix.HeroPowers;
        if (hp == null) return;
        var expectedBasic = new Dictionary<string, string> { { "DRUID", "CS2_017" }, { "HUNTER", "DS1h_292" }, { "MAGE", "CS2_034" },
            { "PALADIN", "CS2_101" }, { "PRIEST", "CS1h_001" }, { "ROGUE", "CS2_083b" }, { "SHAMAN", "CS2_049" }, { "WARLOCK", "CS2_056" }, { "WARRIOR", "CS2_102" },
            { "DEMONHUNTER", "HERO_10bp" }, { "DEATHKNIGHT", "HERO_11bp" } };
        foreach (RunClassStart start in def.Classes)
        {
            CardClass cls = (CardClass)Enum.Parse(typeof(CardClass), start.Class);
            Check(hp.Basic.TryGetValue(start.Class, out string basic) && expectedBasic.TryGetValue(start.Class, out string want) && basic == want,
                area, start.Class + ": basic power is the class's own (" + basic + ")");
            if (hp.ByClass.TryGetValue(start.Class, out var own))
            {
                var dup = Duplicates(own).ToList();
                Check(dup.Count == 0, area, start.Class + ": a power is listed twice: " + Short(dup));
                foreach (string id in own)
                {
                    Card(area, start.Class + " hero power", id, true, true, CardType.HERO_POWER);
                    EngineCard card = Find(id);
                    if (card != null && card.Class != cls && card.Class != CardClass.NEUTRAL)
                        Warn(area, start.Class + ": hero power " + id + " (" + card.Name + ") is a " + card.Class + " card");
                }
            }
            var pool = hp.Pool(start.Class, Playable);
            Check(pool.Count >= RunAdmission.OfferSize, area, start.Class + ": the pick shows 3 different powers (" + pool.Count + " playable)");
        }
        // remix 9.3: the training's three powers of each class, with the cost the user set or the card prints; none of a hero card,
        // none a basic power's upgrade.
        var costs = new Dictionary<string, int> { { "ULDA_Elise_HP3", 0 }, { "DALA_Hunter_HP2", 1 }, { "ULDA_Reno_HP2", 1 }, { "DALA_Shaman_HP2", 1 }, { "ULDA_Finley_HP2", 1 }, { "DALA_BOSS_53px", 3 }, { "JAIL_EVENT_101hp", 1 } };
        RunTrainingOptions training = def.Remix.Training;
        Check(training != null, area, "the map has its training");
        foreach (RunClassStart start in training == null ? new RunClassStart[0] : def.Classes)
        {
            var three = training.Powers(start.Class);
            Check(three.Count == RunAdmission.OfferSize && three.All(id => !id.StartsWith("ICC_") && !id.StartsWith("AT_132") && !hp.IsBasic(start.Class, id)), area,
                start.Class + ": three special training powers (" + string.Join(", ", three) + ")");
            foreach (string id in three)
            {
                Card(area, start.Class + " training power", id, true, true, CardType.HERO_POWER);
                int want = costs.TryGetValue(id, out int special) ? special : 2;
                Check(Find(id)?.Cost == want, area, start.Class + ": " + id + " costs (" + want + "), not (" + Find(id)?.Cost + ")");
            }
        }
        foreach (string id in hp.Any) Card(area, "hero power for every class", id, true, true, CardType.HERO_POWER);
        Check(Duplicates(hp.Any).Count() == 0, area, "the powers for every class are listed once each");
        foreach (var pair in hp.Basic) Card(area, pair.Key + " basic hero power", pair.Value, true, true, CardType.HERO_POWER);
    }

    private static void Anomalies(RunDefinition def)
    {
        const string area = "anomalies";
        RunAnomalyOptions a = def.Remix.Anomalies;
        if (a == null) return;
        foreach (string id in a.Pool) Card(area, "anomaly", id, true, true);
        Check(Duplicates(a.Pool).Count() == 0 && Duplicates(a.Hostile).Count() == 0, area, "anomalies are listed once each");
        Check(a.Hostile.All(a.Pool.Contains), area, "hostile anomalies are in the pool");
        Check(!a.Pool.Any(RunAnomalyOptions.RunLevel.Contains), area, "no run-level anomaly in the pool");
        // remix.8.3 (--anomaly-choose): the run starts with a choice of 3 or none, for the whole run; a choice needs 3 to show.
        Check(a.Choose && a.Every == 0 && a.Pool.Count >= 3 && (a.Hostile.Count == 0 || a.Hostile.Count >= 3), area,
            "the run chooses its anomaly (1 of 3, or none) for the whole run, from pools of at least 3");
    }

    // remix 8.37 (the user: "vamos a sacar los sets también de las reliquias"): relics belong to no set any more; the variant
    // has no "relicSets" block and make_remix.py no --relic-sets flag.
    private static void RelicSets(IDictionary<string, object> raw)
    {
        const string area = "relic-sets";
        Check(!raw.ContainsKey("relicSets"), area, "remix 8.37: the variant has no relic sets");
    }

    // remix 8.44 (--relic-list, remix/treasures/relics.json): the decided relic list. The pools are exactly the list, every relic
    // is a card the engine plays, the 18 removed relics (and Party Portal's active) are nowhere, a class relic is only in its
    // class's pool and never a boss's, each class has 6 with an epic and no legendary, the rarity odds of every round sum to 100,
    // and relics come only from fights (no shop stock; the engine skips the shop, the market and the events with "fightsOnly").
    internal static readonly string[] RemovedRelics844 = { "DALA_741", "PVPDR_AV_Passive19", "PVPDR_BAR_Passive27", "LOOTA_822",
        "PVPDR_SCH_Passive14", "PVPDR_DMF_Passive01", "PVPDR_AV_Passive37", "PVPDR_SCH_Passive08", "PVPDR_SCH_Passive17",
        "PVPDR_SCH_Passive11", "PVPDR_SCH_Passive12", "DALA_744", "PVPDR_DMF_Passive02", "ULDA_116", "GILA_513",
        "PVPDR_SCH_Passive09", "PVPDR_SCH_Passive07", "PVPDR_SCH_Passive05", "LOOTA_816",
        "PVPDR_SCH_Passive21", "PVPDR_BAR_Passive19", // remix 8.57
        "DALA_903", // remix 8.83: Lucky Pouch
        "LOOTA_832", // remix 8.88: Cloak of Invisibility
        "PVPDR_BAR_Passive17", "PVPDR_BAR_Passive16", "PVPDR_BAR_Passive23", "PVPDR_AV_Passive16", // remix 8.99: the Mage's
        "PVPDR_AV_Passive20", "PVPDR_BAR_Passive14", "DALA_745" }; // remix 9.2: Iron Roots, Mending Pools, The Hand of Rafaam

    private static void RelicList(RunDefinition def, IDictionary<string, object> raw, string text, RunAdmission admission)
    {
        const string area = "relic-list";
        var rows = RelicListRows();
        Func<IDictionary<string, object>, string> kind = r => r["kind"] as string;
        var passive = rows.Where(r => kind(r) == "passive").Select(r => r["id"] as string).ToList();
        var active = rows.Where(r => kind(r) == "active").Select(r => r["id"] as string).ToList();
        Check(rows.Count == 180 && passive.Count == 150 && active.Count == 30, area,
            "relics.json: 180 relics (150 passive, nine of them not the player's any more, and 30 active): " + rows.Count + " (" + passive.Count + ", " + active.Count + ")");
        Check(def.PassiveTreasures.SequenceEqual(passive), area, "the variant's passive pool is the list's passives, in order");
        Check(def.ActiveTreasures.SequenceEqual(active), area, "the variant's active pool is the list's actives, in order");
        foreach (string id in passive.Concat(active))
        {
            Card(area, "relics.json", id, NeedsText(id), true);
            Check(admission.CanPlay(id), area, "relic " + id + " is admitted (the engine plays it)");
        }
        var removed = RemovedRelics844.Where(id => text.Contains("\"" + id + "\"")).ToList();
        Check(removed.Count == 0, area, "no removed relic anywhere in the variant (pools, boss relics, boss treasures): " + Short(removed));
        foreach (var pair in def.Remix.BossRelics)
            foreach (string id in pair.Value)
                Check(!RemovedRelics844.Contains(id), area, "boss " + pair.Key + " holds removed relic " + id);

        RunRelicRules relics = def.Relics;
        Check(relics.FightsOnly, area, "relics come only from fights (\"fightsOnly\")");
        Check(relics.EliteRarity == "legendary" && relics.EliteSlots == 3 && relics.EliteActiveSlots == 0, area,
            "an elite win's passive offer is 3 legendaries, its active offer the round's odds (the user, 14/12)");
        Check(def.Remix.Shop != null && def.Remix.Shop.Relics == 0, area, "the shop sells no relic");
        Check(passive.Concat(active).All(id => relics.RarityOf(id) != null), area, "every relic has a rarity");
        Check(active.All(id => !relics.IsClassRelic(id)), area, "every active relic is neutral");
        for (int round = 1; round <= def.Rounds.Count; round++)
        {
            RunRelicOdds odds = relics.OddsAt(round);
            Check(odds != null && odds.Total == 100, area, "the rarity odds of round " + round + " sum to 100");
        }
        Check(relics.OddsAt(1).Of("common") == 65 && relics.OddsAt(3).Of("legendary") == 7 && relics.OddsAt(8).Of("epic") == 28, area,
            "the decided odds: R1-2 65/25/8/2, R3-5 45/30/18/7, R6-8 25/30/28/17");
        var bossOnly = rows.Where(r => r.TryGetValue("bossOnly", out object b) && b is bool on && on).Select(r => r["id"] as string).ToList();
        foreach (RunClassStart c in def.Classes)
        {
            var own = passive.Where(id => relics.ClassesOf(id).Contains(c.Class)).ToList();
            // Warrior has a place the user left free (0.1.5).
            Check(own.Count == (c.Class == "WARRIOR" ? 5 : 6), area, c.Class + " has 6 class relics, Warrior 5: " + own.Count);
            Check(own.Any(id => relics.RarityOf(id) == "epic"), area, c.Class + " has an epic class relic");
            Check(own.All(id => relics.RarityOf(id) != "legendary"), area, c.Class + " has no legendary class relic");
            var pool = def.PassiveTreasuresFor(c.Class);
            var foreign = pool.Where(id => relics.IsClassRelic(id) && !relics.ClassesOf(id).Contains(c.Class)).ToList();
            Check(foreign.Count == 0, area, c.Class + "'s pool holds no other class's relic: " + Short(foreign));
            Check(own.All(pool.Contains) && passive.Where(id => !relics.IsClassRelic(id) && !bossOnly.Contains(id)).All(pool.Contains), area,
                c.Class + "'s pool is the neutral relics and its own");
            Check(!pool.Any(bossOnly.Contains), area, c.Class + "'s pool holds no relic that is only the bosses': " + Short(pool.Where(bossOnly.Contains)));
        }
        // remix 8.57: a run saved with a relic that left the list keeps it: the next fight starts with it, beside the new ones.
        string[] left = { "PVPDR_SCH_Passive21", "PVPDR_BAR_Passive19" }, added = { "PVPDR_REV_Passive4", "DALA_716" };
        var engine = new RunEngine(admission, allowIncomplete: true);
        // remix 9.2: every power group is of bosses the run has, and no map of a new run has two of one.
        foreach (var group in def.Remix.Map.SamePower)
            Check(group.Count(p => def.Bosses.Any(b => b.HeroPower == p)) >= 2, "map", "samePower: fewer than two bosses have " + string.Join(", ", group));
        Check(def.Remix.Map.SamePower.Count == 4, "map", "samePower: " + def.Remix.Map.SamePower.Count + " groups");
        var onMap = new RunEngine(admission, allowIncomplete: true) { MapRuns = true };
        for (long seed = 0; seed < 200; seed++)
        {
            RunState drawn = onMap.Start("MAGE", "HERO_08", seed);
            var powers = onMap.MapLayout(drawn).Nodes.Where(n => n.Boss != null).Select(n => def.Remix.Map.PowerGroup(def.Boss(n.Boss).HeroPower)).Where(g => g != null).ToList();
            Check(powers.Distinct().Count() == powers.Count, "map", "seed " + seed + ": two bosses with the Hero Power of " + string.Join(", ", powers));
        }
        RunState saved = engine.Start("WARLOCK", "HERO_07", 857);
        saved.Offer = null;
        saved.PendingRewards.Clear();
        saved.Passives.AddRange(left.Concat(added));
        var loadout = engine.NextEncounter(saved).ToSpec(def).PlayerLoadout;
        Check(loadout != null && left.Concat(added).All(loadout.Contains), area, "a saved run's removed relics still enter its next fight: " + Short(loadout ?? new List<string>()));
        Check(left.All(id => admission.CanPlay(id) && relics.RarityOf(id) == null && !relics.IsClassRelic(id)), area, "the engine still plays the removed relics, with no rarity or class of the list");
        Check(relics.ClassesOf("PVPDR_REV_Passive4").SequenceEqual(new[] { "PRIEST", "WARLOCK", "DEATHKNIGHT" }), area, "Restless Bones is a Priest, Warlock and Death Knight relic");
        // remix 8.83 (the user: Sticky Fingers suits the Rogue thief, Lucky Pouch goes): Sticky Fingers is a Rogue relic, the thief's.
        Check(relics.ClassesOf("GILA_511").SequenceEqual(new[] { "ROGUE" }) && relics.RarityOf("DALA_903") == null && admission.CanPlay("DALA_903"), area,
            "Sticky Fingers is a Rogue relic and Lucky Pouch left the list (a saved run still plays it)");
        Check(new[] { "PVPDR_TSC_Passive3", "DALA_716" }.All(id => def.Remix.BossPower.TreasureWithheld.Contains(id)), area, "no boss takes Salvage Kit or Starship Hangar");
        // remix 8.88: Radiant Aegis takes the place of Cloak of Invisibility, for the player only.
        Check(relics.RarityOf("PVPDR_BAR_Passive04") == "legendary" && !relics.IsClassRelic("PVPDR_BAR_Passive04") && admission.CanPlay("LOOTA_832")
            && relics.RarityOf("LOOTA_832") == null && def.Remix.BossPower.TreasureWithheld.Contains("PVPDR_BAR_Passive04"), area,
            "Radiant Aegis is a neutral legendary no boss takes, and Cloak of Invisibility left the list (a saved run still plays it)");
        // remix 8.99 (the user: the Mage relics covered two archetypes): one each for Fire, Arcane, Elementals, Secrets, Freeze and big
        // spells; a saved run still plays those that left.
        Check(passive.Where(id => relics.ClassesOf(id).Contains("MAGE")).ToHashSet().SetEquals(new[] { "PVPDR_BAR_Passive22", "PVPDR_AV_Passive13",
            "PVPDR_AV_Neutralt8", "PVPDR_SCH_Passive06", "PVPDR_BAR_Passive20", "PVPDR_SCH_Passive28" }) && relics.ClassesOf("PVPDR_AV_Neutralt8").Contains("SHAMAN"), area, "the six Mage relics");
        Check(new[] { "PVPDR_BAR_Passive17", "PVPDR_BAR_Passive16", "PVPDR_BAR_Passive23", "PVPDR_AV_Passive16" }.All(id => admission.CanPlay(id)
            && relics.RarityOf(id) == null), area, "the four Mage relics that left still play in a saved run");
        // Band of Bees: legendary, a boss treasure kept first, but never a swarm boss's (Disidra Stormglory: totems).
        Check(relics.RarityOf("ULDA_046") == "legendary", area, "Band of Bees is legendary");
        RunBossPower power = def.Remix.BossPower;
        Check(power != null && power.SwarmWithheld.Contains("ULDA_046") && power.SwarmInstead.All(id => def.PassiveTreasures.Contains(id)
            && !power.TreasureWithheld.Contains(id) && !relics.IsClassRelic(id)), area, "treasureSwarm withholds Band of Bees, its other treasure is a neutral one of the pool");
        RunBoss disidra = def.Bosses.FirstOrDefault(b => b.Id.StartsWith("disidra-stormglory", StringComparison.Ordinal) && b.Deck.Count > 0);
        Check(power != null && disidra != null && power.IsSwarm(def, admission, disidra.Deck), area, "Disidra Stormglory plays a swarm deck");
        if (power != null && disidra != null)
            for (int round = 4; round <= def.Rounds.Count; round++)
            {
                var taken = power.TakeTreasures(def, admission, disidra, new string[0], round, 1234 + round, round == def.Rounds.Count);
                Check(!taken.Contains("ULDA_046"), area, "Disidra Stormglory never takes Band of Bees (round " + round + ")");
                // Since 26/12 a relic has to suit the deck: her three spells are too few for it, eight more bring it first again.
                Check(!taken.Contains("LOOTA_824"), area, "Disidra Stormglory has too few spells for Khadgar's Scrying Orb (round " + round + ")");
                var spells = disidra.Deck.Concat(Enumerable.Repeat("CS2_045", 8)).ToList();
                taken = power.TakeTreasures(def, admission, disidra, new string[0], round, 1234 + round, round == def.Rounds.Count, spells);
                Check(power.IsSwarm(def, admission, spells) && taken.Count > 0 && taken[0] == "LOOTA_824", area, "with spells she takes Khadgar's Scrying Orb first (round " + round + ")");
                Check(!taken.Any(relics.IsClassRelic), area, "a boss takes no class relic (round " + round + ")");
            }
        // remix 9.21 (the user: Greybough with Totem of the Dead made Chronomancer Inara's board endless): never both a Deathrattle
        // doubler and a card that loops on its Deathrattle (RunDeathrattleLoops).
        RunBoss inara = def.Bosses.FirstOrDefault(b => b.Id == "chronomancer-inara" && b.Deck.Count > 0);
        Check(power != null && inara != null, area, "Chronomancer Inara is in the variant");
        if (power != null && inara != null)
        {
            // A deck of Deathrattles: with none, no boss draws Totem of the Dead (26/12, "treasureSuit").
            var rattles = def.Bosses.First(b => b.Id == "the-lich-king").Deck;
            var looping = rattles.Concat(new[] { "DMF_734" }).ToList();
            int plain = 0;
            for (int round = 4; round <= def.Rounds.Count; round++)
                for (long seed = 1; seed <= 60; seed++)
                {
                    Check(!power.TakeTreasures(def, admission, inara, new string[0], round, seed, round == def.Rounds.Count, looping).Contains("LOOTA_845"),
                        area, "a deck with Greybough takes no Totem of the Dead (round " + round + ", seed " + seed + ")");
                    if (power.TakeTreasures(def, admission, inara, new string[0], round, seed, round == def.Rounds.Count, rattles).Contains("LOOTA_845")) plain++;
                }
            Check(plain > 0, area, "without Greybough the same draws do give Totem of the Dead sometimes (" + plain + ")");
        }
        foreach (RunBoss boss in def.Bosses.Where(b => RunDeathrattleLoops.Doubles(new[] { b.HeroPower })))
        {
            Check(!RunDeathrattleLoops.HasLoop(boss.Deck), area, boss.Id + "'s Hero Power doubles Deathrattles: its deck has no card that loops on its own");
            def.Remix.BossCore.TryGetValue(boss.Id, out var core);
            for (int round = 1; round <= def.Rounds.Count; round++)
                for (long seed = 1; seed <= 20; seed++)
                {
                    var upgraded = def.Remix.BossDeckUpgrade?.Apply(def, admission, boss, core, round, seed);
                    var shaped = power?.Shape(def, admission, boss, upgraded ?? boss.Deck, core, round, seed, out _, def.Remix.BossDeckUpgrade?.ThemeBuckets ?? 2);
                    Check(!RunDeathrattleLoops.HasLoop(upgraded) && !RunDeathrattleLoops.HasLoop(shaped), area,
                        boss.Id + " takes no looping card into its deck (round " + round + ", seed " + seed + ")");
                }
        }
    }

    // 0.1.5 (the user, 26/12: neutral relics that do nothing): Resourcefulness and Meek Mastery are no longer offered to the player and
    // Party Replacement is, in both modes. The bosses keep Meek Mastery and never get Party Replacement. A run saved with either of
    // the two, held or in the offer on screen, plays on with it.
    private static void PlayerRelics015(RunDefinition def, RunAdmission admission)
    {
        string area = "relics-0.1.5 " + def.Id;
        const string weapon = "DALA_737", meek = "PVPDR_SW_Passive_04", party = "PVPDR_SW_Passive_01";
        string[] gone = { weapon, meek };
        Check(def.Relics.RarityOf(party) == "rare" && !def.Relics.IsClassRelic(party) && admission.PassiveTreasures.Contains(party), area, "Party Replacement is a neutral rare relic");
        Check(def.PassiveTreasures.Contains(meek) && !def.PassiveTreasures.Contains(weapon), area, "Meek Mastery stays in the bosses' pool; Resourcefulness, which no boss ever took, left it");

        var engine = new RunEngine(admission, allowIncomplete: true) { MapRuns = false, AffixesOff = true, GoldenCardsOff = true, HeroPowerChoiceOff = true };
        int offers = 0, shown = 0;
        var bad = new List<string>();
        foreach (RunClassStart c in def.Classes)
        {
            Check(!def.PassiveTreasuresFor(c.Class).Any(gone.Contains) && def.PassiveTreasuresFor(c.Class).Contains(party), area, c.Class + "'s pool: Party Replacement in, the two others out");
            for (long seed = 1; seed <= 25; seed++)
            {
                RunState run = engine.Start(c.Class, c.Hero ?? "HERO_08", seed);
                for (int guard = 0; guard < 400 && run.Status == RunStatus.Active && run.BossesDefeated < 7; guard++)
                {
                    if (run.Offer?.Kind == RunRewardKind.Shop) { engine.Skip(run); continue; }
                    if (run.Offer == null) { engine.ResolveFight(run, RunFightResult.Won); continue; }
                    if (run.Offer.Kind == RunRewardKind.PassiveTreasure || run.Offer.Kind == RunRewardKind.BossRelic)
                    {
                        var ids = run.Offer.Options.SelectMany(o => o.Cards).ToList();
                        offers++;
                        if (ids.Contains(party)) shown++;
                        if (ids.Any(gone.Contains)) bad.Add(c.Class + " seed " + seed);
                    }
                    engine.Choose(run, 0);
                }
            }
        }
        Check(offers > 500 && shown > 0 && bad.Count == 0, area, offers + " relic offers, " + shown + " with Party Replacement, none with the two that left: " + Short(bad));

        RunBossPower power = def.Remix.BossPower;
        int meeks = 0, parties = 0;
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0))
            foreach (int round in boss.Rounds)
                for (long seed = 1; seed <= 10; seed++)
                {
                    var taken = power.TakeTreasures(def, admission, boss, new string[0], round, seed, round == def.Rounds.Count);
                    if (taken.Contains(meek)) meeks++;
                    if (taken.Contains(party) || taken.Contains(weapon)) parties++;
                }
        Check(meeks > 0 && parties == 0 && !def.Remix.BossRelics.Values.Any(r => r.Contains(party)), area,
            "the bosses still take Meek Mastery (" + meeks + ") and never Party Replacement (" + parties + ")");

        foreach (string id in gone)
        {
            RunState saved = engine.Start("MAGE", "HERO_08", 15);
            saved.PendingRewards.Clear();
            saved.Offer = new RunOffer { Kind = RunRewardKind.PassiveTreasure, Options = new List<RunOption> { new RunOption { Cards = new List<string> { id } } } };
            engine.Choose(saved, 0);
            saved.Offer = null;
            saved.PendingRewards.Clear();
            Check(admission.CanPlay(id) && saved.Passives.Contains(id) && engine.NextEncounter(saved).ToSpec(def).PlayerLoadout.Contains(id), area,
                id + ": taken from an offer saved before, it enters the next fight");
            for (int guard = 0; guard < 400 && saved.Status == RunStatus.Active; guard++)
                if (saved.Offer?.Kind == RunRewardKind.Shop) engine.Skip(saved); else if (saved.Offer != null) engine.Choose(saved, 0); else engine.ResolveFight(saved, RunFightResult.Won);
            Check(saved.Status == RunStatus.Won && saved.Passives.Contains(id), area, id + ": the saved run goes on to its end with it (" + saved.Status + ")");
        }
    }

    // 0.1.5 (the user, 26/12: the class relics gone over class by class): twelve new relics for the player only; eight are offered no
    // more, and the bosses have and draw what they did.
    private static void ClassRelics015(RunDefinition def, RunAdmission admission)
    {
        string area = "class-relics-0.1.5 " + def.Id;
        const string forms = "PVPDR_AV_Passive21", starving = "PVPDR_SCH_Passive22", banner = "TOY_400t3";
        var added = new Dictionary<string, string[]> {
            { "PVPDR_SCH_Passive16", new[] { "ROGUE", "WARRIOR" } }, { "BRMC_95h", new[] { "HUNTER" } }, { "FB_Champs_LOOT_333", new[] { "PALADIN" } },
            { "PVPDR_AV_Passive15", new[] { "PALADIN" } }, { "BCON_016", new[] { "ROGUE" } }, { "TB_SPT_DPromoSpell1", new[] { "SHAMAN" } },
            { "PVPDR_AV_Passive17", new[] { "WARLOCK" } }, { "PVPDR_AV_Passive33", new[] { "WARRIOR" } }, { forms, new string[0] },
            { starving, new[] { "DRUID", "HUNTER" } }, { "PVPDR_SCH_Passive24", new string[0] }, { "PVPDR_BAR_Passive07", new string[0] } };
        // Of the ones that left: the three every boss may still draw, and the ones none draws (they were class relics). Balance fits its
        // bosses with a list of its own, which has two of the latter and none of the former.
        string[] drawn = { "PVPDR_SCH_Passive19", "PVPDR_SCH_Passive34", "PVPDR_SCH_Passive10" },
            kept = { "LOOTA_818", "GILA_607", "PVPDR_SCH_Passive36", "PVPDR_BAR_Passive24", "DALA_706" };
        foreach (var pair in added)
        {
            Check(admission.PassiveTreasures.Contains(pair.Key) && def.Relics.ClassesOf(pair.Key).OrderBy(c => c).SequenceEqual(pair.Value), area, pair.Key + ": admitted, for " + string.Join(", ", pair.Value));
            Check(def.Remix.RelicFaces.Any(f => f.Card == pair.Key && f.PlayerOnly && f.Name != null && f.Text != null), area, pair.Key + ": its own name and text, the player's only");
        }
        Check(def.Relics.ClassesOf("RLK_214t").SequenceEqual(new[] { "DEMONHUNTER", "HUNTER" }) && def.Relics.ClassesOf("ICCA08_022").SequenceEqual(new[] { "DEATHKNIGHT", "ROGUE" })
            && def.Relics.RarityOf(banner) == "epic" && def.Relics.ClassesOf(banner).SequenceEqual(new[] { "DEMONHUNTER" }), area, "Soul Cage and Grave Whispers are shared, Illidari Banner is epic");
        foreach (RunClassStart c in def.Classes)
        {
            var pool = def.PassiveTreasuresFor(c.Class);
            Check(!drawn.Concat(kept).Any(pool.Contains) && added.All(a => pool.Contains(a.Key) == (a.Value.Length == 0 || a.Value.Contains(c.Class))), area, c.Class + "'s pool");
        }

        RunBossPower power = def.Remix.BossPower;
        var taken = new HashSet<string>();
        foreach (RunBoss boss in def.Bosses.Where(b => admission.Bosses.Contains(b.Id) && b.Deck.Count > 0))
            foreach (int round in boss.Rounds)
                for (long seed = 1; seed <= 10; seed++)
                    taken.UnionWith(power.TakeTreasures(def, admission, boss, new string[0], round, seed, round == def.Rounds.Count));
        Check((power.Fit != null ? taken.Overlaps(new[] { "LOOTA_818", "PVPDR_SCH_Passive36" }) && !taken.Overlaps(drawn) : taken.Overlaps(drawn) && !taken.Overlaps(kept)) && !taken.Overlaps(added.Keys) && !def.Remix.BossRelics.Values.Any(r => r.Any(added.ContainsKey)), area,
            "the bosses draw the old ones they drew and none of the player's (" + string.Join(", ", taken.Intersect(drawn.Concat(kept))) + ")");

        // Every type: only with a card or a relic that asks for one.
        var engine = new RunEngine(admission, allowIncomplete: true);
        bool Idle(string[] deck, params string[] relics) => engine.IdleRelic(new RunState { Class = "MAGE", Deck = deck.ToList(), Passives = relics.ToList() }, forms);
        Check(Idle(new[] { "CS2_182", "CS2_029", "CS2_172" }), area, "Elixir of Many Forms: not for a deck that asks for no type, a plain Beast in it");
        Check(!Idle(new[] { "CS2_182", "EX1_507" }), area, "Elixir of Many Forms: for a deck with Murloc Warleader");
        Check(!Idle(new[] { "CS2_182" }, starving) && Idle(new[] { "CS2_182" }, banner), area, "Elixir of Many Forms: for whoever holds a relic of a type");

        var runs = new RunEngine(admission, allowIncomplete: true) { MapRuns = false, AffixesOff = true, GoldenCardsOff = true, HeroPowerChoiceOff = true };
        foreach (string id in drawn.Concat(kept))
        {
            RunState saved = runs.Start("WARRIOR", "HERO_01", 15);
            saved.PendingRewards.Clear();
            saved.Offer = new RunOffer { Kind = RunRewardKind.PassiveTreasure, Options = new List<RunOption> { new RunOption { Cards = new List<string> { id } } } };
            runs.Choose(saved, 0);
            saved.Offer = null;
            saved.PendingRewards.Clear();
            Check(admission.CanPlay(id) && saved.Passives.Contains(id) && runs.NextEncounter(saved).ToSpec(def).PlayerLoadout.Contains(id), area, id + ": a saved run plays on with it");
        }
    }

    // remix 8.6: the lab (--lab): it opens after every round but the last, and every class has cards of each rarity to craft.
    // remix 8.7: the random events. Every character is a card the client can show, and the devil's curse is playable.
    private static void Events(RunDefinition def, RunAdmission admission)
    {
        const string area = "events";
        RunEventOptions events = def.Remix.Events;
        Check(events != null, area, "the variant has the random events (--events)");
        if (events == null) return;
        Check(events.Chance > 0 && events.Chance < 100 && events.List.Count == RunEventIds.All.Length, area, "all nine events, sometimes (" + events.Chance + " %)");
        // remix 8.17 (--events-retired): a new run gets no event; the block stays for the runs saved with events.
        Check(!events.NewRuns, area, "remix 8.17: new runs get no event (\"newRuns\": false), the block serves saved runs");
        foreach (string id in events.List.Where(id => id != RunEventIds.Boss))
        {
            Card(area, id + "'s character", events.CharacterOf(id), false, false);
            Check(admission.CanShow(events.CharacterOf(id)), area, id + ": the client shows its character " + events.CharacterOf(id));
        }
        Card(area, "the devil's curse", events.Curse, true, true);
        Check(admission.CanPlay(events.Curse), area, "the devil's curse " + events.Curse + " is playable");
        Check(def.Remix.Shop != null, area, "the gambler and the thief's ransom have the run's gold (--shop)");
    }

    // remix 8.19 (--places): the map's four places. Every card they show is one the client can show, the curses and the blessings'
    // cards are playable. The library's and the shop's stock: Visits856.cs.
    private static void Places(RunDefinition def, RunAdmission admission)
    {
        const string area = "places";
        RunPlaceOptions places = def.Remix.Places;
        Check(places.Market != null && places.Library != null && places.Tavern != null && places.Sanctuary != null, area, "the variant has the four places (--places)");
        Check(def.Remix.Shop != null, area, "the places are paid with the run's gold (--shop)");
        if (places.Market != null)
            foreach (string curse in places.Market.Curses)
            {
                Card(area, "the black market's curse", curse, true, true);
                Check(admission.CanPlay(curse), area, "the curse " + curse + " is playable");
            }
        if (places.Tavern != null)
            foreach (string id in new[] { places.Tavern.Gambler, places.Tavern.Innkeeper })
            {
                Card(area, "the tavern's character", id, false, false);
                Check(admission.CanShow(id), area, "the client shows the tavern's " + id);
            }
        if (places.Sanctuary != null)
            foreach (string blessing in RunBlessings.All)
            {
                string id = places.Sanctuary.CardOf(blessing);
                Card(area, "the " + blessing + " blessing's card", id, false, false);
                Check(admission.CanShow(id), area, "the client shows the " + blessing + " blessing's " + id);
            }
    }

    // remix 8.39 ("otherClasses"): every class's offers can draw from every other class (so neutral and each of the 8 get a ninth
    // of the non-class cards), and what another class gives is its own collectible cards from another class, never a hero card,
    // a Galakrond or an Invoke card.
    private static readonly string[] Galakronds = { "PRIEST", "ROGUE", "SHAMAN", "WARLOCK", "WARRIOR" };

    private static void OtherClasses(RunDefinition def, RunAdmission admission)
    {
        const string area = "other classes";
        var engine = new RunEngine(admission, allowIncomplete: true);
        var deckClass = (IRunCardDeckClass)RunAffixCards.Engine;
        Check(engine.OtherClassesOn, area, "the run gives cards of other classes");
        foreach (RunClassStart start in def.Classes)
        {
            var pools = engine.OtherClassPool(start.Class);
            Check(pools.Count == def.Classes.Count - 1 && pools.All(p => p.Key != start.Class && p.Value.Count >= 20), area,
                start.Class + " draws from every other class (" + string.Join(", ", pools.Select(p => p.Key + " " + p.Value.Count)) + ")");
            foreach (var pool in pools)
                foreach (string id in pool.Value)
                {
                    EngineCard card = Find(id);
                    Check(card != null && card.Collectible && card.Implemented && card.Class.ToString() == pool.Key && deckClass.FromAnotherClass(id, start.Class)
                        // remix 8.53: Invoke cards work for the five classes with a Galakrond.
                        && card.Type != CardType.HERO && (Galakronds.Contains(start.Class)
                            || !(card.Text ?? "").Contains("Invok") && !(card.Text ?? "").Contains("Galakrond") && !card.Name.Contains("Galakrond")), area,
                        start.Class + ": " + id + " (" + card?.Name + ") is a collectible " + pool.Key + " card that works away from its class");
                }
        }
    }

    private static void Lab(RunDefinition def, RunAdmission admission)
    {
        const string area = "lab";
        RunLabOptions lab = def.Remix.Lab;
        Check(lab != null, area, "the variant has the lab (--lab)");
        if (lab == null) return;
        Check(def.Rounds.Take(def.Rounds.Count - 1).All(r => r.Rewards.Contains(RunRewardKind.Lab)) && !def.Rounds.Last().Rewards.Contains(RunRewardKind.Lab),
            area, "every round but the last opens the lab");
        Check(lab.CraftPrice("COMMON") < lab.CraftPrice("RARE") && lab.CraftPrice("RARE") < lab.CraftPrice("EPIC") && lab.CraftPrice("EPIC") < lab.CraftPrice("LEGENDARY")
            && RunLabOptions.Rarities.All(r => lab.DisenchantValue(r, 0) < lab.CraftPrice(r)), area, "crafting costs more by rarity, and more than disenchanting pays");
        Check(def.Remix.Shop != null, area, "the lab is paid in the shop's gold (12/12: the run has no dust)");
        Check(def.Remix.Shop != null && RunLabOptions.Rarities.All(r => lab.DisenchantValue(r, 0) < def.Remix.Shop.RarityPrice(r)), area,
            "disenchanting pays less than the shop asks for the card");
        var rarity = (IRunCardRarity)RunAffixCards.Engine;
        foreach (RunClassStart start in def.Classes)
        {
            var pool = admission.PickPool(start.Class).Where(admission.CanPlay).ToList();
            foreach (string r in RunLabOptions.Rarities)
                Check(pool.Count(id => RunLabOptions.RarityKey(rarity.RarityOf(id)) == r) >= lab.PerRarity, area,
                    start.Class + ": " + lab.PerRarity + " or more " + r + " cards to craft (" + pool.Count(id => RunLabOptions.RarityKey(rarity.RarityOf(id)) == r) + ")");
        }
    }

    // remix 8.19 (--smithy --camp): the map's smithy and camp, their jobs priced in a currency the run earns, and every class's
    // basic hero power upgrading to a power the run can play.
    private static void SmithyCamp(RunDefinition def, RunAdmission admission)
    {
        const string area = "smithy";
        RunSmithyOptions smithy = def.Remix.Smithy;
        RunCampOptions camp = def.Remix.Camp;
        Check(smithy != null && camp != null && camp.Remove && camp.HeroPower, area, "the variant has the smithy and the camp with both choices (--smithy --camp)");
        if (smithy == null || camp == null) return;
        Check(smithy.Golden.Currency == RunCurrency.Gold && smithy.Innate.Currency == RunCurrency.Gold && smithy.Lighten.Currency == RunCurrency.Gold
            && def.Remix.Shop != null, area, "every job is paid in the shop's gold (12/12: the run has no dust)");
        Check(RunLabOptions.Rarities.All(r => smithy.Golden.PriceOf(r) > 0 && smithy.Golden.PriceOf(r) <= def.Remix.Shop.GoldFor(1) * 3), area,
            "gilding costs some gold, never more than three (8.53: a win pays less) first-round wins pay (" + string.Join("/", RunLabOptions.Rarities.Select(smithy.Golden.PriceOf)) + ")");
        foreach (RunClassStart start in def.Classes)
        {
            string up = camp.Upgrade(start.Class, null);
            Check(up != null && admission.CanPlay(up), area, start.Class + ": the camp upgrades the basic hero power to one the run plays (" + (up ?? "none") + ")");
        }
    }

    private static void Challenges(RunDefinition def)
    {
        const string area = "challenges";
        RunChallengeOptions c = def.Remix.Challenges;
        if (c == null) return;
        Check(c.List.Count >= c.Offer, area, "the list has the " + c.Offer + " challenges an offer shows (" + c.List.Count + ")");
        // remix 8.5's easier targets and bigger reward (remix/desafios-y-sets.md): the variant is built with them.
        RunChallenge lean = c.ById("lean-deck"), bare = c.ById("no-treasure"), pair = c.ById("golden-pair"), hoard = c.ById("affix-hoarder");
        Check(lean?.DeckAtMost == 20 && bare?.PassivesAtMost == 2 && (pair == null || pair.GoldenAtLeast == 1)
            && hoard != null && hoard.AffixedAtLeast <= (hoard.AffixTier != null && def.Affixes.Draft ? 7 : 4),
            area, "the 8.5 targets: a deck of 20, 2 passive treasures, 1 golden copy, 4 affixed cards (7 with the draft at 100 %)");
        RunChallengeExtra extra = c.Extra(def.Remix);
        Check(c.Relic && (def.Remix.Shop != null ? extra.Gold == 30 && !extra.Relic : extra.Relic), area,
            "a met challenge pays " + (def.Remix.Shop != null ? "30 of the run's gold" : "a relic offer") + " besides its affix");
        foreach (RunChallenge ch in c.List)
        {
            Card(area, "challenge " + ch.Id + " card", ch.Card, false, false);
            foreach (var t in ch.Texts(c.GiftTier, c.Extra(def.Remix))) Check(!string.IsNullOrWhiteSpace(t.Value), area, "challenge " + ch.Id + ": a " + t.Key + " text");
            Check(!def.Buckets.Any(b => b.Cards.Contains(ch.Card)) && !def.PassiveTreasures.Contains(ch.Card) && !def.ActiveTreasures.Contains(ch.Card),
                area, "challenge " + ch.Id + ": its card " + ch.Card + " is never a card the run offers");
            // Met before it can matter: the draft alone (with draft affixes at 100 %) fills the affixed-card count.
            if (ch.AffixedAtLeast.HasValue && ch.AffixTier == null && def.Affixes != null && def.Affixes.Draft && def.Affixes.ChanceAt(1) >= 100 && def.DraftPicks >= ch.AffixedAtLeast.Value)
                Check(false, area, "challenge " + ch.Id + " (" + ch.AffixedAtLeast + " affixed cards by win " + ch.ByWin + ") is met by the first win: the draft gives "
                    + def.DraftPicks + " cards that all roll an affix");
        }
    }

    // Affix ids: the engine knows each one, the client display has its name and text, and an offered card of its type can take it.
    private static void Affixes(RunDefinition def, RunAdmission admission)
    {
        const string area = "affixes";
        RunAffixRules rules = def.Affixes;
        if (rules == null) return;
        string display = Read("source", "RunAffixDisplay.cs.txt");
        var names = BlockKeys(display, "Names");
        var effects = BlockKeys(display, "Affixes");
        Check(names.Count > 0 && effects.Count > 0, area, "RunAffixDisplay.cs has its Names and Affixes tables");
        foreach (var type in rules.Pools)
        {
            var dup = Duplicates(type.Value.SelectMany(t => t.Value)).ToList();
            Check(dup.Count == 0, area, type.Key + ": an affix is in two tiers or twice in one: " + Short(dup));
        }
        IRunAffixCards cards = RunAffixCards.Engine;
        var offered = def.Classes.SelectMany(c => admission.PickPool(c.Class)).Distinct().ToList();
        foreach (string affix in rules.AllAffixes().OrderBy(a => a, StringComparer.Ordinal))
        {
            Check(RunAffixes.Known.Contains(affix), area, affix + ": the engine knows it (RunAffixes.Known)");
            Check(names.Contains(affix), area, affix + ": the client display has its name (RunAffixDisplay Names)");
            Check(effects.Contains(affix), area, affix + ": the client display has its text (RunAffixDisplay Affixes)");
            foreach (var type in rules.Pools.Where(t => t.Value.Values.Any(l => l.Contains(affix))))
            {
                bool any = offered.Any(id => cards.TypeOf(id) == type.Key && rules.Allowed(cards, id, new string[0], affix));
                if (!any) Warn(area, affix + " (" + type.Key + ", " + rules.TierOf(type.Key, affix) + "): no offered " + type.Key + " card can take it; it never rolls");
            }
        }
        var unused = RunAffixes.Known.Except(rules.AllAffixes()).ToList();
        if (unused.Count > 0) Console.WriteLine("affixes the engine knows but no pool lists: " + Short(unused, 30));
        // "Every offered card has an affix": a card that can take no affix of its type is offered bare.
        var bare = offered.Where(id => cards.TypeOf(id) == null || !rules.AllAffixes().Any(a => rules.Allowed(cards, id, new string[0], a)))
            .Select(id => id + " (" + Find(id)?.Name + ", " + Find(id)?.Type + ")").ToList();
        if (bare.Count > 0) Warn(area, bare.Count + " offered card(s) can take no affix and are always offered without one: " + Short(bare, 40));
    }

    // The keys of a `Dictionary<string, ...> Name = new ... { { "key", ... }, ... };` table in a C# source text.
    private static HashSet<string> BlockKeys(string source, string table)
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        Match start = Regex.Match(source, @"\b" + table + @"\s*=\s*new\s+Dictionary<[^\n]*\n\s*\{");
        if (!start.Success) return keys;
        int depth = 1, i = start.Index + start.Length;
        int begin = i;
        for (; i < source.Length && depth > 0; i++)
        {
            if (source[i] == '{') depth++;
            else if (source[i] == '}') depth--;
        }
        foreach (Match m in Regex.Matches(source.Substring(begin, i - begin), @"(?m)^\s*\{\s*""([a-z0-9\-]+)"""))
            keys.Add(m.Groups[1].Value);
        return keys;
    }

    // The remix files the variant is built from: ids resolve, no duplicates, references point at things that exist.
    private static void RemixFiles(RunDefinition def)
    {
        const string area = "remix-files";
        var bossIds = new HashSet<string>(def.Bosses.Select(b => b.Id), StringComparer.Ordinal);
        var bucketIds = new HashSet<string>(def.Buckets.Select(b => b.Id), StringComparer.Ordinal);
        var retail = Obj(Json("data", "runs", "loot-v1.json"));
        var retailBosses = new HashSet<string>(((IList)retail["bosses"]).Cast<object>().Select(o => (string)Obj(o)["id"]), StringComparer.Ordinal);

        // remix/bosses/*-bosses.json: every adventure file, also the ones remix.8 leaves out.
        var adventureIds = new List<string>();
        var included = new List<string>();
        foreach (string file in Directory.GetFiles(PathOf("remix", "bosses"), "*-bosses.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            string name = Path.GetFileName(file);
            var spec = Obj(MiniJSON.Json.Deserialize(File.ReadAllText(file)));
            var rows = (spec.TryGetValue("bosses", out object b) ? b as IList : null)?.Cast<object>().Select(Obj).ToList() ?? new List<IDictionary<string, object>>();
            Check(rows.Count > 0, area, name + ": lists bosses");
            var baseHealth = Obj(spec.TryGetValue("baseHealth", out object bh) ? bh : null);
            int inVariant = 0;
            foreach (var row in rows)
            {
                string id = row.TryGetValue("id", out object v) ? v as string : null;
                string who = name + " " + id;
                Check(!string.IsNullOrEmpty(id), area, name + ": a boss without an id");
                if (string.IsNullOrEmpty(id)) continue;
                adventureIds.Add(id);
                if (bossIds.Contains(id)) inVariant++;
                Check(!retailBosses.Contains(id), area, who + ": the id is a loot-v1 boss's too");
                string heroId = row.TryGetValue("hero", out object h) ? h as string : null;
                Card(area, who + " hero", heroId, false, true, CardType.HERO);
                string power = row.TryGetValue("heroPower", out object p) ? p as string : null;
                EngineCard hero = Find(heroId);
                if (power == null && hero != null) power = EngineCards.FromAssetId(hero[GameTag.HERO_POWER])?.Id;
                Check(power != null, area, who + ": has a hero power");
                if (power != null) Card(area, who + " hero power", power, true, true, CardType.HERO_POWER);
                var deck = (row.TryGetValue("deck", out object d) ? d as IList : null)?.Cast<object>().Select(Obj).ToList() ?? new List<IDictionary<string, object>>();
                Check(deck.Count > 0, area, who + ": has a deck");
                var deckIds = deck.Select(e => e.TryGetValue("id", out object x) ? x as string : null).ToList();
                Check(Duplicates(deckIds.Where(x => x != null)).Count() == 0, area, who + ": a deck card is listed twice");
                foreach (string card in deckIds.Distinct()) Card(area, who + " deck", card, false, true);
                // remix 8.52: the one card of every boss deck the client has no art for (an offline read of its card data): blank in the game.
                Check(!deckIds.Contains("KARA_08_04"), area, who + ": no Empowerment (KARA_08_04), the client has no art for it");
                foreach (string card in Strings(row.TryGetValue("board", out object bo) ? bo : null).Concat(Strings(row.TryGetValue("playerHand", out object ph) ? ph : null)))
                    Card(area, who + " board/hand", card, false, true);
                var rounds = (row.TryGetValue("rounds", out object r) ? r as IList : null)?.Cast<object>().Select(Convert.ToInt32).ToList() ?? new List<int>();
                Check(rounds.Count > 0 && rounds.All(x => x >= 1 && x <= def.Rounds.Count), area, who + ": rounds within 1.." + def.Rounds.Count);
                int health = row.TryGetValue("health", out object hv) && hv != null ? Convert.ToInt32(hv)
                    : rounds.Count > 0 && baseHealth.TryGetValue(rounds.Min().ToString(), out object bv) ? Convert.ToInt32(bv) : 0;
                Check(health >= 1 && health <= 1000, area, who + ": a valid Health 1..1000 (" + health + ")");
                Check(row.TryGetValue("source", out object s) && !string.IsNullOrWhiteSpace(s as string), area, who + ": names its source");
            }
            if (inVariant > 0) included.Add(name);
            // remix.8 plays every boss adventure.
            Check(inVariant == rows.Count, area, name + ": all " + rows.Count + " of its bosses are in the remix.8 variant (" + inVariant + ")");
        }
        var dupBosses = Duplicates(adventureIds).ToList();
        Check(dupBosses.Count == 0, area, "remix/bosses/*-bosses.json: boss ids used twice: " + Short(dupBosses));
        Console.WriteLine("adventure boss files in the variant: " + string.Join(", ", included));

        // finals.json (remix 8.10) takes the Kobolds finals out of the run: the other files may still name them, as retail bosses.
        var finalsSpec = Obj(Json("remix", "bosses", "finals.json"));
        var droppedFinals = new HashSet<string>(Strings(finalsSpec.TryGetValue("drop", out object dr) ? dr : null), StringComparer.Ordinal);
        foreach (string id in droppedFinals)
            Check(retailBosses.Contains(id) && !bossIds.Contains(id), area, "finals.json drop: " + id + " is a retail boss the variant leaves out");
        foreach (object row in (finalsSpec.TryGetValue("bosses", out object fb) ? fb as IList : null) ?? new List<object>())
            foreach (string id in Strings(Obj(row).TryGetValue("relics", out object fr) ? fr : null)) Card(area, "finals.json relics", id, true, true);
        bossIds.UnionWith(droppedFinals);
        // bosses.json, relics.json, boss-decks.json name bosses (and buckets) that exist.
        var bossesSpec = Obj(Json("remix", "bosses", "bosses.json"));
        foreach (var pair in Obj(bossesSpec.TryGetValue("decks", out object dk) ? dk : null))
        {
            Check(bossIds.Contains(pair.Key), area, "bosses.json decks: unknown boss " + pair.Key);
            foreach (object swap in (Obj(pair.Value).TryGetValue("swap", out object sw) ? sw as IList : null) ?? new List<object>())
                foreach (string id in Strings(swap)) Card(area, "bosses.json " + pair.Key + " swap", id, false, true);
        }
        var relics = Obj(Json("remix", "bosses", "relics.json"));
        foreach (var pair in Obj(relics.TryGetValue("bosses", out object rb) ? rb : null))
        {
            Check(bossIds.Contains(pair.Key), area, "relics.json: unknown boss " + pair.Key);
            foreach (string id in Strings(pair.Value)) Card(area, "relics.json " + pair.Key, id, true, true);
        }
        var decks = Obj(Json("remix", "bosses", "boss-decks.json"));
        foreach (var pair in Obj(decks.TryGetValue("bosses", out object db) ? db : null))
        {
            Check(bossIds.Contains(pair.Key), area, "boss-decks.json: unknown boss " + pair.Key);
            foreach (string bucket in Strings(Obj(pair.Value).TryGetValue("pool", out object pl) ? pl : null))
                Check(bucketIds.Contains(bucket), area, "boss-decks.json " + pair.Key + ": unknown bucket " + bucket);
        }
        var boards = Obj(Json("remix", "bosses", "boards.json"));
        foreach (var pair in Obj(boards.TryGetValue("byBoss", out object bb) ? bb : null))
            Check(bossIds.Contains(pair.Key), area, "boards.json byBoss: unknown boss " + pair.Key);
        var voices = Obj(Json("remix", "bosses", "boss-voices.json"));
        foreach (var pair in Obj(voices.TryGetValue("byHero", out object vh) ? vh : null))
            Check(Find(pair.Key)?.Type == CardType.HERO, area, "boss-voices.json byHero: " + pair.Key + " is a hero card");

        // Treasures added from remix/treasures: real, implemented passives with text, listed once.
        foreach (string file in new[] { "passives.json", "remix-treasures.json" })
        {
            var rows = ((Obj(Json("remix", "treasures", file)).TryGetValue("passive", out object ps) ? ps as IList : null) ?? new List<object>()).Cast<object>().Select(Obj).ToList();
            var ids = rows.Select(x => x.TryGetValue("id", out object v) ? v as string : null).ToList();
            Check(Duplicates(ids.Where(x => x != null)).Count() == 0, area, file + ": a treasure is listed twice");
            foreach (string id in ids) Card(area, file, id, true, true);
            if (file == "passives.json")
            {
                // Less the ones the command drops (--drop-passives, RemixDropPassives in the project), which must be gone.
                var dropped = DropPassives();
                var missing = ids.Where(id => id != null && !def.PassiveTreasures.Contains(id) && !dropped.Contains(id)).ToList();
                Check(missing.Count == 0, area, "passives.json treasures are in the variant's passive list: missing " + Short(missing));
                var kept = dropped.Where(def.PassiveTreasures.Contains).ToList();
                Check(kept.Count == 0, area, "the dropped passive treasures are out of the variant: still in " + Short(kept));
            }
        }

        // remix 8.4 relics ("relics" of remix-treasures.json, --remix-relics in the command): real cards, in the variant's pool
        // and in a relic set, each with its face (the remix's name and text in the three locales the remix writes); a
        // player-only relic is marked on its face and no boss lists it.
        var treasureSpec = Obj(Json("remix", "treasures", "remix-treasures.json"));
        var relicRows = ((treasureSpec.TryGetValue("relics", out object rr) ? rr as IList : null) ?? new List<object>()).Cast<object>().Select(Obj).ToList();
        var relicIds = relicRows.Select(x => x.TryGetValue("id", out object v) ? v as string : null).ToList();
        Check(relicRows.Count == 77, area, "remix-treasures.json lists the 13 relics of remix 8.4 (remix 9.21: Grave Echoes), the 31 of remix 8.44, the 5 of remix 8.57, Radiant Aegis, the 3 of remix 8.99, the 2 of remix 9.2 with Overtime, the 9 of Demon Hunter and Death Knight, and the 12 of 0.1.5: " + relicRows.Count);
        Check(Duplicates(relicIds.Where(x => x != null)).Count() == 0, area, "remix-treasures.json: a relic is listed twice");
        var passiveIds = ((treasureSpec.TryGetValue("passive", out object mp) ? mp as IList : null) ?? new List<object>()).Cast<object>()
            .Select(o => Obj(o).TryGetValue("id", out object v) ? v as string : null).ToList();
        Check(!relicIds.Intersect(passiveIds).Any(), area, "remix-treasures.json: a relic is also a multiplier");
        // remix 8.86: the War Drum's own text, on the boss's side.
        Check(def.Remix.BossFaces.Any(f => f.Card == "TRLA_170" && f.Text.ContainsKey("esMX")), area, "Akali's War Drum has the remix's text (bossFaces)");
        Check(def.Remix.BossFaces.Any(f => f.Card == "ULDA_BOSS_60p" && f.Text["enUS"].Contains("resets after use")), area, "Zaraam's hero power says it resets (bossFaces)");
        Check(def.Remix.BossFaces.Any(f => f.Card == "KARA_04_02hp" && f.Text["enUS"].Contains("Deal 20 damage")), area, "the Crone's hero power says 20 (bossFaces)");
        Check(def.Remix.BossFaces.All(f => f.Text.TryGetValue("zhCN", out string bossZh) && !string.IsNullOrWhiteSpace(bossZh)),
            area, "every remix boss face has its Simplified Chinese text");
        // remix 9.2: every boss power the remix changed says what it does, with the mark it leaves on a minion.
        foreach (string id in new[] { "DALA_BOSS_53p", "DALA_BOSS_53e", "ULDA_BOSS_65p", "LOOTA_BOSS_30p", "LOOTA_BOSS_30e", "LOOTA_BOSS_34p" })
            Check(def.Bosses.All(b => b.HeroPower != id.Substring(0, id.Length - 1) + "p") || def.Remix.BossFaces.Any(f => f.Card == id && new[] { "enUS", "esES", "esMX", "zhCN" }.All(f.Text.ContainsKey)), area, id + " has the remix's text (bossFaces)");
        // remix 9.2 (the user: "the prices are different in different places... all of them 30"): a Legendary costs the same everywhere.
        Check(def.Remix.Shop.RarityPrice("LEGENDARY") == 30 && def.Remix.Lab.CraftPrice("LEGENDARY") == 30
            && def.Remix.Places.Library.RarityPrice("LEGENDARY") == 30, area, "a Legendary costs 30 in the shop, the library and the lab");
        Check(new[] { "PVPDR_AV_Passive20", "PVPDR_BAR_Passive14", "DALA_745" }.All(id => Playable(id) && def.Relics.RarityOf(id) == null), area,
            "Iron Roots, Mending Pools and The Hand of Rafaam are out of the offers and still play in a saved run");
        var faces = def.Remix.RelicFaces;
        foreach (var row in relicRows)
        {
            string id = row.TryGetValue("id", out object v) ? v as string : null;
            Card(area, "remix-treasures.json relics", id, true, true);
            // remix 8.23: a relic the command drops (--drop-passives: Pact with the Loa, Fortified Spirit, Victorious Rally) is out of
            // the pool; a boss or a saved run may still hold it.
            bool relicDropped = DropPassives().Contains(id);
            bool active = row.TryGetValue("active", out object ac) && ac is bool isActive && isActive;
            Check((active ? def.ActiveTreasures : def.PassiveTreasures).Contains(id) != relicDropped, area, "relic " + id + (relicDropped ? " is out of" : " is in")
                + " the variant's " + (active ? "active" : "passive") + " list");
            RunRelicFace face = faces.FirstOrDefault(f => f.Card == id);
            // A face is only written for a relic in the pool (RunRelicFace.ParseAll): a dropped one is shown with the card's own text.
            Check((face != null) != relicDropped, area, "relic " + id + (relicDropped ? " has no face (it is out of the pool)" : " has its face (relicFaces)"));
            if (face == null) continue;
            foreach (string locale in new[] { "enUS", "esES", "esMX", "zhCN" })
            {
                Check(face.Name.TryGetValue(locale, out string name) && name.Length > 0, area, "relic " + id + " has a " + locale + " name");
                Check(face.Text.TryGetValue(locale, out string text) && text.Length > 0, area, "relic " + id + " has a " + locale + " text");
            }
            bool playerOnly = row.TryGetValue("playerOnly", out object po) && po is bool b && b;
            Check(face.PlayerOnly == playerOnly, area, "relic " + id + ": the face's playerOnly matches remix-treasures.json");
        }
        Check(relicRows.Count(r => r.TryGetValue("playerOnly", out object po) && po is bool b && b) == 14, area, "fourteen player-only relics (War Echoes, Grave Echoes and the 12 of 0.1.5)");
        Check(faces.All(f => relicIds.Contains(f.Card) || passiveIds.Contains(f.Card)), area, "every face is a remix treasure's");
        foreach (var pair in def.Remix.BossRelics)
            Check(RunRelicFace.PlayerOnlyOf(faces, pair.Value) == null, area, "boss " + pair.Key + " holds no player-only relic");

        // The hero power file is what the variant carries.
        var powers = Obj(Json("remix", "heropowers", "heropowers.json"));
        var classes = Obj(powers.TryGetValue("byClass", out object bc) ? bc : null);
        Check(classes.Keys.All(k => def.Classes.Any(c => c.Class == k)), area, "heropowers.json: only run classes");

        // Curated picks: real cards, one entry per card and class file.
        foreach (string file in Directory.GetFiles(PathOf("remix", "pool", "picks"), "*.json").OrderBy(f => f, StringComparer.Ordinal))
        {
            var spec = Obj(MiniJSON.Json.Deserialize(File.ReadAllText(file)));
            var ids = ((spec.TryGetValue("picks", out object pk) ? pk as IList : null) ?? new List<object>()).Cast<object>()
                .Select(o => Obj(o).TryGetValue("id", out object v) ? v as string : null).ToList();
            string name = Path.GetFileName(file);
            var dup = Duplicates(ids.Where(x => x != null)).ToList();
            Check(dup.Count == 0, area, "pool/picks/" + name + ": listed twice: " + Short(dup));
            foreach (string id in ids)
            {
                EngineCard card = Find(id);
                Check(card != null, area, "pool/picks/" + name + ": " + id + " is not in the engine's card data");
                if (card != null && !card.Collectible) Check(false, area, "pool/picks/" + name + ": " + id + " (" + card.Name + ") is not collectible");
            }
        }
    }
}
