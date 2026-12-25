// ChronoClash's own Simplified Chinese copy: catalog loading/fallback and coverage of the structured text tables.
internal static class PluginTextTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("plugin text: " + name);
        Console.WriteLine("PASS plugin text: " + name);
    }

    // Opens data/localization/<locale>.json for the test process. The production plugin uses its embedded resources.
    internal static void UseRepoCatalog(string root)
    {
        PluginText.Open = name =>
        {
            if (name == null || !name.StartsWith(PluginText.ResourcePrefix, StringComparison.Ordinal) || !name.EndsWith(".json", StringComparison.Ordinal)) return null;
            string locale = name.Substring(PluginText.ResourcePrefix.Length, name.Length - PluginText.ResourcePrefix.Length - ".json".Length);
            string path = Path.Combine(root, "data", "localization", locale + ".json");
            return File.Exists(path) ? File.OpenRead(path) : null;
        };
        PluginText.Reset();
    }

    internal static void Run(string root)
    {
        UseRepoCatalog(root);
        string key = "plugin.test.hello";
        Check(PluginText.Get("enUS", key, "Hello {0} {1}", "A", 2) == "Hello A 2" && PluginText.Get("enGB", "missing.key", "Only {0}", 1) == "Only 1"
            && PluginText.Get("frFR", key, "Fallback") == "Fallback", "English fallback and invariant formatting");
        Check(PluginText.Get("zhCN", "missing.key", "English {0}", 7) == "English 7"
            && PluginText.Pick("esES", "missing.key", "English {0}", "Español {0}", 7) == "Español 7"
            && PluginText.Pick("esMX", "missing.key", "English", "Castellano") == "Castellano", "missing Chinese falls back to English and Spanish stays Spanish");
        Check(PluginText.Format("A {0} and {2}", 1) == "A 1 and {2}" && PluginText.Format("A {0}", (object)null) == "A ", "formatting never throws on missing or null arguments");
        Check(PluginText.Get("zhCN", "run.visit.continue", "Continue") == "继续"
            && PluginText.Pick("esES", "run.visit.continue", "Continue", "Continuar") == "Continuar",
            "the loaded zhCN catalog overrides English only for Chinese");
        bool rejected = false;
        try { PluginText.Parse("{\"schemaVersion\":1,\"locale\":\"zhCN\",\"text\":{\"x\":3}}", "zhCN"); } catch (InvalidDataException) { rejected = true; }
        Check(rejected && PluginText.Get("zhCN", "run.visit.continue", "Continue") == "继续", "a malformed catalog is rejected without clearing a good one");
        var raw = PluginText.Parse(File.ReadAllText(Path.Combine(root, "data", "localization", "zhCN.json")), "zhCN");
        Check(raw.Count > 800 && raw.Values.All(v => !string.IsNullOrWhiteSpace(v)), "zhCN resource loads all texts with no empty values");
        Check(raw.Keys.All(k => System.Text.RegularExpressions.Regex.IsMatch(raw[k], "^[^\\u0000-\\u0008\\u000B\\u000C\\u000E-\\u001F]*$")),
            "zhCN texts contain no control characters other than newlines");
        bool placeholders = raw.Values.All(v => System.Text.RegularExpressions.Regex.Matches(v, @"\{([^{}]+)\}")
            .Cast<System.Text.RegularExpressions.Match>().All(m => System.Text.RegularExpressions.Regex.IsMatch(m.Groups[1].Value, @"^\d+$|^k:\d+$")));
        Check(placeholders, "only numeric placeholders and client keyword tokens remain in translated templates");

        // Every affix has its own Chinese name and every ordinary panel has Chinese text. The client keyword tokens
        // ({k:TAG}) stay tokens: the game supplies the Chinese keyword name, we never hard-code an English one there.
        var missingNames = RunAffixDisplay.KnownAffixes.Where(a =>
        {
            bool keywordOnly = RunAffixDisplay.IsKeywordOnly(a);
            if (keywordOnly) return string.IsNullOrEmpty(RunAffixDisplay.Title(a, 1, "common", "zhCN")) || RunAffixDisplay.Title(a, 1, "common", "zhCN") == a;
            return RunAffixDisplay.Title(a, 1, "common", "zhCN") == RunAffixDisplay.Title(a, 1, "common", "enUS");
        }).ToList();
        Check(missingNames.Count == 0, "every affix has a Chinese name" + (missingNames.Count > 0 ? ": " + string.Join(", ", missingNames) : ""));
        var missingPanels = new List<string>();
        foreach (string affix in RunAffixDisplay.KnownAffixes)
        {
            if (RunAffixDisplay.IsKeywordOnly(affix)) continue; // the client's own localized keyword panel explains these
            var result = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "C", new List<string> { affix } } }, null);
            var entry = result.Entries.FirstOrDefault();
            if (entry == null || !entry.Panels.Any(p => p.Body.TryGetValue("zhCN", out string zh) && !string.IsNullOrWhiteSpace(zh) && zh != p.Body["enUS"]))
                missingPanels.Add(affix);
        }
        Check(missingPanels.Count == 0, "every affix has a Chinese panel body" + (missingPanels.Count > 0 ? ": " + string.Join(", ", missingPanels) : ""));
        var missingPlus = new List<string>();
        foreach (string affix in RunAffixDisplay.KnownAffixes)
        {
            if (!RunAffixDisplay.PlusTitle(affix, 1, "zhCN").EndsWith("+", StringComparison.Ordinal)) missingPlus.Add(affix);
            var plus = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "C", new List<string> { affix } } }, null, plus: new HashSet<string> { "C" });
            var entry = plus.Entries.FirstOrDefault();
            if (entry == null || !entry.Panels.Any(p => p.Title.TryGetValue("zhCN", out string title) && title.EndsWith("+", StringComparison.Ordinal)
                && p.Body.TryGetValue("zhCN", out string body) && !string.IsNullOrWhiteSpace(body))) missingPlus.Add(affix + "+");
        }
        Check(missingPlus.Count == 0, "every affix has a Chinese golden title and panel" + (missingPlus.Count > 0 ? ": " + string.Join(", ", missingPlus) : ""));
        var missingTypedPlus = new List<string>();
        foreach (string affix in RunAffixDisplay.KnownAffixes)
            foreach (string type in new[] { "MINION", "WEAPON", "SPELL" })
                if (RunAffixDisplay.PlusText(affix, type) != null && RunAffixDisplay.PlusZh(affix, type) == null) missingTypedPlus.Add(affix + "/" + type);
        Check(missingTypedPlus.Count == 0, "every weapon/spell/minion variation of a golden affix has a Chinese body" + (missingTypedPlus.Count > 0 ? ": " + string.Join(", ", missingTypedPlus) : ""));
        var folded = RunAffixDisplay.Build(new Dictionary<string, List<string>> { { "C", new List<string> { "cost-1", "cost-1" } } }, null);
        string costZh = CardDefOverrideRules.Text(folded.Entries[0], "zhCN", "抽一张牌。", tag => "关键词" + tag);
        Check(costZh.Contains("廉价 x2") && folded.Entries[0].Panels.Any(p => p.Body.TryGetValue("zhCN", out string body) && body.Contains("法力值消耗减少（2）。")),
            "stacked affixes show their Chinese count and stacked number");
        var faced = RunAffixDisplay.RelicFace("X", new Dictionary<string, string> { { "enUS", "Old" }, { "zhCN", "新名字" } },
            new Dictionary<string, string> { { "enUS", "Old text." }, { "zhCN", "新规则文本。" } });
        Check(CardDefOverrideRules.Text(faced, "zhCN", "客户端的旧文本。", tag => null) == "新规则文本。"
            && CardDefOverrideRules.NameFor(faced, "zhCN") == "新名字", "zhCN card faces override the client text like the other languages");

        var missingArchetypes = RunArchetypePlates.TagLabels.Keys.Where(t => string.IsNullOrWhiteSpace(RunArchetypePlates.Label(t, "zhCN"))
            || RunArchetypePlates.Label(t, "zhCN") == RunArchetypePlates.Label(t, "enUS")).ToList();
        Check(missingArchetypes.Count == 0, "every archetype tag has a Chinese name" + (missingArchetypes.Count > 0 ? ": " + string.Join(", ", missingArchetypes) : ""));

        Check(RunMapScreen.Header(RunMapKind.Shop, "zhCN") == "商店" && RunMapScreen.Play(RunMapKind.Event, "zhCN") == "查看"
            && RunMapScreen.Header(RunMapKind.Shop, "esES") == "Tienda", "map nodes use Chinese while Spanish stays intact");
        Check(RunShopScreen.Gold(1500, "zhCN") == "1,500 金币" && RunShopScreen.TabLabel("Remove", "zhCN") == "移除卡牌"
            && RunShopScreen.BuyLabel("zhCN", "Remove") == "是" && RunShopScreen.TabLabel("Remove", "esES") == "Quitar carta", "shop strings use Chinese");
        Check(RunEventScreen.Title("innkeeper", "zhCN") == "旅店老板" && RunEventScreen.Quote("innkeeper", "zhCN").StartsWith("“")
            && RunEventScreen.Ask("innkeeper", "zhCN") == "做出选择。" && RunEventScreen.AcceptLabel("zhCN") == "接受", "event strings use Chinese");
        Check(RunRemixScreen.OfferHeader("PassiveTreasure", null, "zhCN") == "选择一件宝藏"
            && RunRemixScreen.OfferHeader("LootPick", null, "zhCN", 2, 3).EndsWith("（2/3）", StringComparison.Ordinal)
            && RunRemixScreen.ChallengeName("lean-deck")["zhCN"] == "挑战：精简套牌"
            && RunRemixScreen.TierLabel(RunRemixScreen.Mythic, "zhCN") == "神话", "offer and challenge strings use Chinese");
        Check(RunTipRules.Text(RunTipRules.Companion, "zhCN").Contains("同伴加入了你的旅程") && RunVisitTexts.Received("zhCN") == "你获得了",
            "tips and visit strings use Chinese");
        string[] zhOutputs = {
            RunShopScreen.ConfirmText("Affixes", "样本卡牌", "守护者", 8, 20, "zhCN"),
            RunShopScreen.ConfirmText("Craft", "样本卡牌", null, 8, 20, "zhCN"),
            RunPlaceScreen.ConfirmText("trade", "样本卡牌", "守护者", "代价卡牌", 6, "gold", 20, 0, null, 3, "zhCN"),
            RunPlaceScreen.ConfirmText("transfer", "样本卡牌", "守护者", "代价卡牌", 6, "health", 20, 0, null, 3, "zhCN"),
            RunLabScreen.Hint("Craft", 5, "EPIC", 20, "zhCN"), RunLabScreen.Hint("Duplicate", 5, null, 0, "zhCN"),
            RunEventScreen.ChoiceLabel("ransom", 0, 8, null, null, false, "zhCN"),
            RunShopCounter.Subtitle("Affixes", "zhCN", "守护者", 8), RunShopCounter.ShortPrice(10, 4, "zhCN"),
            RunRemixScreen.AscensionLockedHint(2, 6, "zhCN"), RunRemixScreen.OfferHeader("LegendaryGift", "legendary", "zhCN"),
            RunVisitTexts.Round(3, 8, "zhCN"), RunVisitTexts.Round(3, 0, "zhCN"),
        };
        Check(zhOutputs.All(t => !string.IsNullOrWhiteSpace(t) && !System.Text.RegularExpressions.Regex.IsMatch(t, @"\{\d+\}")),
            "all dynamic shop, place, lab, event and remix templates leave no unresolved numeric placeholder");
        Check(RunShopScreen.ConfirmText("Golden", "样本卡牌", null, 8, 20, "zhCN").StartsWith("花费8 金币将样本卡牌镀金", StringComparison.Ordinal)
            && RunShopScreen.ConfirmText("Golden", "样本卡牌", null, 8, 20, "zhCN").Contains("剩余12 金币"),
            "confirmation inserts the card and formatted price into the Chinese template");
        Check(Enum.GetValues(typeof(RunMapKind)).Cast<RunMapKind>().All(k => RunMapScreen.Header(k, "zhCN") != RunMapScreen.Header(k, "enUS")
            && RunMapScreen.Body(k, "zhCN") != RunMapScreen.Body(k, "enUS") && !string.IsNullOrWhiteSpace(RunMapScreen.Header(k, "zhCN"))),
            "every map node kind has a Chinese title and body");
        Check(RunTipRules.All.All(t => RunTipRules.Text(t.Key, "zhCN") != t.Value && RunTipRules.Text(t.Key, "zhCN").Any(c => c >= '\u4e00' && c <= '\u9fff')),
            "every innkeeper tip has Chinese text");
        Check(LoadingScreenRules.LocalizedDefaultLines("zhCN").Length == LoadingScreenRules.DefaultLines.Length
            && LoadingScreenRules.LocalizedDefaultLines("zhCN").All(l => l.Any(c => c >= '\u4e00' && c <= '\u9fff'))
            && LoadingScreenRules.Lines(new[] { "我的自定义台词" }, 7, "zhCN").SequenceEqual(new[] { "我的自定义台词" }),
            "built-in loading lines are Chinese while a player's own lines.txt is kept verbatim");
        Check(PluginText.LastError(PluginText.Chinese) == null, "the shipped zhCN resource loaded without warnings");
        PluginText.Warn = null;
        PluginText.Reset();
    }
}
