// Remix 8.9: the run map's node types and their texts (plugin/RunMapScreen.cs) and the plugin's hooks into the client's map screen.
// Client-free.
internal static class RunMapScreenTests
{
    private static void Check(bool ok, string name)
    {
        if (!ok) throw new Exception("run map screen: " + name);
        Console.WriteLine("PASS run map screen: " + name);
    }

    internal static void Run(string root)
    {
        var kinds = Enum.GetValues<RunMapKind>();
        var ids = kinds.Select(k => RunMapScreen.TypeId(k)).Concat(kinds.Where(RunMapScreen.HasRoute).Select(k => RunMapScreen.TypeId(k, true))).ToList();
        Check(ids.Distinct().Count() == ids.Count && ids.All(id => id >= 9000) && ids.Count == kinds.Length + 3, "each kind of node, and each way through a visit, has its own node type id, far from the client's own");
        var visitKinds = new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event };
        Check(kinds.Where(RunMapScreen.HasRoute).SequenceEqual(visitKinds) && visitKinds.All(k => RunMapScreen.TypeId(k, true) == RunMapScreen.TypeId(k) + RunMapScreen.RouteTypeOffset),
            "only the visits have a route type, a fixed step past the plain one");
        Check(visitKinds.All(k => new[] { "enUS", "esES" }.All(l => RunMapScreen.Header(k, l, true) != RunMapScreen.Header(k, l) && RunMapScreen.Body(k, l, true).Length is > 0 and <= 60 && RunMapScreen.Header(k, l, true).Length <= 24))
            && RunMapScreen.Header(RunMapKind.Shop, "esES", true) == "Tienda y combate" && RunMapScreen.Header(RunMapKind.Lab, "enUS", true) == "Lab, then fight", "the ways through a visit say they end in a fight, in both languages");
        Check(kinds.All(k => RunMapScreen.Visual(k).Length > 0 && RunMapScreen.Header(k, "enUS").Length > 0 && RunMapScreen.Body(k, "enUS").Length > 0
            && RunMapScreen.Header(k, "esES").Length > 0 && RunMapScreen.Body(k, "esMX").Length > 0), "every kind has an icon, a header and a body in both languages");
        Check(RunMapScreen.Header(RunMapKind.Shop, "esES") == "Tienda" && RunMapScreen.Header(RunMapKind.Shop, "enUS") == "Shop"
            && RunMapScreen.Header(RunMapKind.Lab, "esMX") == "Laboratorio" && RunMapScreen.Header(RunMapKind.Event, null) == "Event", "headers in Spanish and English");
        Check(RunMapScreen.Play(RunMapKind.Shop, "esES") == "Entrar" && RunMapScreen.Play(RunMapKind.Event, "enUS") == "See"
            && RunMapScreen.Play(RunMapKind.Fight, "esES") == "" && RunMapScreen.Play(RunMapKind.FinalBoss, "enUS") == "", "a visit has a button text; a fight keeps the client's Play");
        Check(RunMapScreen.UsesGameplayScene(RunMapKind.Fight) && RunMapScreen.UsesGameplayScene(RunMapKind.FinalBoss) && !RunMapScreen.UsesGameplayScene(RunMapKind.Shop)
            && RunMapScreen.BossType(RunMapKind.FinalBoss) == "FINAL_BOSS" && RunMapScreen.BossType(RunMapKind.Fight) == "NORMAL_BOSS" && RunMapScreen.BossType(RunMapKind.Lab) == "NONE",
            "only the fights are gameplay nodes, with the client's boss types");
        Check(RunMapScreen.Visual(RunMapKind.FinalBoss) == "FINAL_BOSS" && RunMapScreen.Visual(RunMapKind.Fight) == "BOSS", "fights use the client's boss icons");
        var known = new[] { "BOSS", "FINAL_BOSS", "ELITE_BOSS", "MYSTERY", "CAMPFIRE", "HEALER", "BOSS_RUSH" };
        var visits = new[] { RunMapKind.Shop, RunMapKind.Lab, RunMapKind.Event };
        Check(kinds.All(k => known.Contains(RunMapScreen.Visual(k))) && visits.Select(RunMapScreen.Visual).Distinct().Count() == 3
            && visits.All(k => RunMapScreen.Visual(k) != RunMapScreen.Visual(RunMapKind.Fight)), "the visits have icons of their own, among the visuals the client draws (not its role boons)");
        Check(RunMapScreen.Body(RunMapKind.Shop, "esES").Split(' ').Length <= 8 && kinds.All(k => RunMapScreen.Body(k, "enUS").Length <= 60 && RunMapScreen.Body(k, "esES").Length <= 60),
            "the tooltips are short enough for the client's tooltip box");

        // The plugin's side of the map: what NativeRunMapProbe and NativeRunModes do with it, pinned in the source.
        string probe = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMapProbe.cs"));
        string modes = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunModes.cs"));
        string map = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunMap.cs"));
        Check(map.Contains("\"RunMap\", RemixDefaults.On"), "the run map's default is the product's (Remix.RunMap)");
        string defaults = File.ReadAllText(Path.Combine(root, "plugin", "RemixDefaults.cs")).Replace("\r\n", "\n");
        Check(defaults.Contains("#if CHRONOCLASH\n    internal const bool On = true;\n#else\n    internal const bool On = false;\n#endif"), "only a ChronoClash build starts with the map and the standalone game on");
        Check(probe.Contains("NativeRunMap.Bind(config, logger)") && probe.Contains("if (!enabled && !NativeRunMap.Enabled) return;"), "the map's patches are installed only when the probe or the run map is on");
        Check(modes.Contains("MapRuns = NativeRunMap.Enabled") && modes.Contains("!startingFromMap && NativeRunMap.Wants(run)"),
            "a new run is on the map only with the option on, and its Play opens the map instead of the fight");
        Check(modes.Contains("internal static bool StartMapFight()") && probe.Contains("NativeRunModes.StartMapFight()") && probe.Contains("NativeRunMap.FightOpen("),
            "a fight node starts the run's own fight, and only the open one");
        Check(probe.Contains("EnableRandomCoinPositionsInRow = false") && probe.Contains("\"CreateMapFromProto\""), "the run map's coins sit in the middle of their slot, not at a random place of it");
        string buttons = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunOfferButtons.cs"));
        Check(modes.Contains("internal static bool OpenMapAfterVisit()") && modes.Contains("before.Remix.Map && engine.ShopOpen(before)") && modes.Contains("NativeRunMap.Wants(run)")
            && buttons.Contains("what == \"skip\" && NativeRunModes.OpenMapAfterVisit()"), "leaving a visit of the map (the shop offer, left with Skip) opens the map again, only for a run on the map");
        Check(probe.Contains("\"ApplyMercenaryBossCoinMaterials\"") && probe.Contains("m_MercenaryMapBossCoinPortraitPath") && probe.Contains("var coin = NativeRunMapArt.Dress(cardId, stand, portrait);"),
            "a coin of a card with no map coin of its own shows the card's portrait, not the client's stand-in coin (a murloc)");
        Check(probe.Contains("\"PositionCoinsInRow\"") && probe.Contains("nameof(SpreadSecondToLastRow)") && probe.Contains("data.Rows.Count - 2") && probe.Contains("if (!runMode) return;"),
            "the run map's second to last row is spread side by side, only on the run map");
        Check(map.Contains("RunMapScreen.TypeId(kind, route)") && map.Contains("RunMapKind kind = taken ? RunMapKind.Fight : node.Kind;") && map.Contains("states[node.Id] != RunMapNodeState.Blocked"),
            "a visit on a fight's row is a route node, turns into a fight once made, and a way not taken shows no boss");
        Check(probe.Contains("NativeRunMap.VisitChosen(nodeId)") && probe.Contains("NativeRunModes.RetireFromMap()") && probe.Contains("NativeRunModes.ReturnFromMap()"),
            "visits, Retire and Back go back to the run screen");

        // remix 8.13: the third layout's screen (elites, the optional fight, the window of rows, the picked fight, the direct return).
        Check(RunMapScreen.Visual(RunMapKind.Elite) == "ELITE_BOSS" && RunMapScreen.Visual(RunMapKind.Optional) == "BOSS" && RunMapScreen.BossType(RunMapKind.Elite) == "ELITE_BOSS"
            && RunMapScreen.BossType(RunMapKind.Optional) == "NORMAL_BOSS" && RunMapScreen.UsesGameplayScene(RunMapKind.Elite) && RunMapScreen.UsesGameplayScene(RunMapKind.Optional)
            && !RunMapScreen.HasRoute(RunMapKind.Elite) && !RunMapScreen.HasRoute(RunMapKind.Optional), "an elite is the client's elite coin and the optional fight a plain boss coin, both gameplay nodes");
        Check(RunMapScreen.Header(RunMapKind.Optional, "esES") == "Pelea opcional" && RunMapScreen.Body(RunMapKind.Optional, "esES").StartsWith("Oro y botín")
            && RunMapScreen.Header(RunMapKind.Elite, "esES") == "Élite" && RunMapScreen.Body(RunMapKind.Elite, "esES").Contains("Paga más") && RunMapScreen.Body(RunMapKind.Elite, "enUS").Contains("Pays more")
            && RunMapScreen.Body(RunMapKind.Elite, "esES").Contains("más duro") == false && RunMapScreen.Body(RunMapKind.Elite, "esES").Contains("Más duro"),
            "the tooltips say an elite is harder and what it pays, and the optional fight pays gold and loot");
        Check(map.Contains("RunMapLayout.WindowStart(rowNow, layout.Rows)") && map.Contains("Row = (uint)(node.Row - first)") && map.Contains("layout.ById(child).Row <= last")
            && map.Contains("forks ? (fights ? node.Boss : null)"), "the third layout is sent as a window of ten rows that follows the row to play, each fight node with its own boss");
        Check(map.Contains("profile.SelectRunFight(engine, (int)nodeId)") && map.Contains("run.Remix.MapFightNode != (int)nodeId"), "a fight node's Play picks it first (saved) unless it was picked already");
        Check(modes.Contains("private static bool OpenMapDirectly(string why)") && modes.Contains("if (reviveRoute == null && OpenMapDirectly(\"fight \" + fightId + \" end screen continued\")) return;")
            && modes.Contains("private static void OpenMapWhenChosen()") && modes.Contains("OpenMapWhenChosen();") && !modes.Contains("run.Remix.MapPath.Count == 0) return;")
            && modes.Contains("if (NativeRunRoute.MapDue)"),
            "after a fight, once its rewards are chosen, after the starting choices and on a resumed run a run on the third layout opens the map with no "
            + "Play press (remix 8.43)");
        // remix 9.4: the next-opponent screen is no stop on the route, and neither is the run screen behind the map.
        string route = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRoute.cs"));
        Check(route.Contains("\"ShowNextBoss\", prefix: nameof(NextBossAsked)") && route.Contains("__instance.ShowEmptyState();") && modes.Contains("NativeRunRoute.ShowSkippedBoss();")
            && !modes.Contains("stayOnRunScreen") && !probe.Contains("LeaveRun(\"back\")"), "the boss card with its Play is skipped, and comes back only if the map cannot open");
        Check(probe.Contains("if (NativeRunRoute.Standalone) line.gameObject.SetActive(false);") && probe.Contains("NativeRunRoute.HideChest(__instance);")
            && route.Contains("if (Standalone && MapChest?.GetValue(map)"), "the standalone game's map has no chest after the last boss, nor the line to it");
        Check(route.Contains("config.Bind(\"Remix\", \"Standalone\", RemixDefaults.On,"), "the standalone game's default is the product's");
        // remix 9.23: the way from the run screen to the map goes behind the loading fade held black, and nothing keeps it down for good.
        string curtain = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunCurtain.cs"));
        Check(probe.Contains("NativeRunCurtain.CloseThen(\"the run's map\", () => NativeUIProbe.Navigate(SceneMgr.Mode.LETTUCE_MAP));")
            && modes.Contains("NativeRunCurtain.Arm(") && modes.Contains("|| NativeRunCurtain.Pending)") && route.Contains("NativeRunCurtain.Update();")
            && route.Contains("NativeRunCurtain.Lift(\"the map did not open: the run screen shows\");") && route.Contains("NativeRunCurtain.Install(harmony, logger);"),
            "the map is asked for behind the curtain, the run screen does not ask twice, and the map's fallback lifts it");
        Check(curtain.Contains("RunRouteRules.CurtainLifts(") && curtain.Contains("catch (Exception error) { Break(\"update failed: \" + error); }")
            && curtain.Contains("if (!patched || broken || scenes == null") && curtain.Contains("if (phase != Phase.Off || !patched || broken) return;")
            && curtain.Contains("__instance.m_Fade = drawnFade;"),
            "the curtain is only drawn while its rules keep it down, a failure takes it away, and the client's own fade value is left as it was");
        Check(curtain.Contains("if (next != Phase.Down) Hurry(false);") && curtain.Contains("phase = Phase.Off;\n        Hurry(false);".Replace("\n", curtain.Contains("\r\n") ? "\r\n" : "\n"))
            && curtain.Contains("on && Time.timeScale != 1f"), "the hidden animations run fast only while all is black, and the game's speed is given back every way out");
        Check(probe.Contains("new[] { 0, data.Rows.Count - 2, data.Rows.Count - 1 }"), "the first, second to last and last rows of the map are spread side by side as well");

        // remix 8.19: one coin entry per kind (RunMapScreen.Coins), a visit's coin with its button; the enhanced boss, an elite coin.
        Check(kinds.All(RunMapScreen.Coins.ContainsKey), "every kind of node has its coin in RunMapScreen.Coins");
        Check(kinds.Where(RunMapKinds.IsVisit).All(k => RunMapScreen.Play(k, "esES").Length > 0 && RunMapScreen.Play(k, "enUS").Length > 0 && RunMapScreen.BossType(k) == "NONE" && !RunMapScreen.UsesGameplayScene(k)),
            "every visit kind has a button and is no gameplay node");
        Check(RunMapScreen.Visual(RunMapKind.Enhanced) == "ELITE_BOSS" && RunMapScreen.BossType(RunMapKind.Enhanced) == "ELITE_BOSS" && RunMapScreen.UsesGameplayScene(RunMapKind.Enhanced)
            && RunMapScreen.Play(RunMapKind.Enhanced, "esES") == "" && RunMapScreen.Header(RunMapKind.Enhanced, "esES") == "Élite" && RunMapScreen.Header(RunMapKind.Enhanced, "enUS") == "Elite"
            && RunMapScreen.Body(RunMapKind.Enhanced, "esES").Contains("reliquia legendaria") && RunMapScreen.Body(RunMapKind.Enhanced, "enUS").Contains("Legendary and an active relic"),
            "the enhanced boss is a gameplay node with the elite coin, and its tooltip says it pays a legendary and an active relic (9.16)");
        try
        {
            RemixMode.Balanced = true;
            foreach (string locale in new[] { "esES", "enUS" })
                Check(RunMapScreen.Body(RunMapKind.Enhanced, locale).Length <= 60 && RunMapScreen.Body(RunMapKind.Lab, locale).Length <= 60
                    && !RunMapScreen.Body(RunMapKind.Lab, locale).Contains("Craft") && !RunMapScreen.Body(RunMapKind.Lab, locale).Contains("Fabric"), "Balance: short texts, and its lab crafts nothing");
            Check(RunMapScreen.Body(RunMapKind.Enhanced, "enUS").Contains("active relic; its relics are Legendary"), "Balance: an elite pays an active relic, and its relics are Legendary");
        }
        finally { RemixMode.Balanced = false; }
        Check(RunMapScreen.RouteTypeOffset > 50 && map.Contains("bool fights = RunMapKinds.IsFight(kind);"), "the route types stay clear of the kinds to come; a fight's coin shows its boss, whatever fight kind it is");
        CoinPortraits(root, kinds, probe, map);
        string ui = File.ReadAllText(Path.Combine(root, "plugin", "NativeRunRemixUI.cs"));
        Check(ui.Contains(".OfferPickTotal(run, kind)") && !ui.Contains("definition.Round(run.BossesDefeated).Rewards.Count(k => k == RunRewardKind.LootPick)"),
            "an offer's \"(2 of 3)\" counts its own batch's picks (RunEngine.OfferPickTotal): an optional fight's single loot pick is no \"3 of 3\"");
    }

    // Remix 8.19 coins: the visits' card portraits (muted), the fights' bosses (full colour), the borrowed visual as the fallback.
    private static void CoinPortraits(string root, RunMapKind[] kinds, string probe, string map)
    {
        var expected = new Dictionary<RunMapKind, (string Id, string Name)> {
            { RunMapKind.Smithy, ("EX1_402", "Armorsmith") }, { RunMapKind.Market, ("TRL_096", "Griftah") },
            { RunMapKind.Tavern, ("EX1_049", "Youthful Brewmaster") },
            { RunMapKind.Library, ("DAL_735", "Dalaran Librarian") }, { RunMapKind.Sanctuary, ("DRG_258", "Sanctuary") },
            { RunMapKind.Lab, ("BOT_288", "Lab Recruiter") }, { RunMapKind.Shop, ("EX1_095", "Gadgetzan Auctioneer") },
            { RunMapKind.Training, ("SCH_507", "Instructor Fireheart") },
        };
        var withPortrait = kinds.Where(k => RunMapScreen.PortraitCard(k) != null).ToList();
        Check(withPortrait.OrderBy(k => k).SequenceEqual(expected.Keys.OrderBy(k => k)) && expected.All(e => RunMapScreen.PortraitCard(e.Key) == e.Value.Id),
            "the smithy, black market, tavern, library, sanctuary, lab, shop and training name their card; no other kind does");
        Check(withPortrait.All(RunMapKinds.IsVisit) && new[] { RunMapKind.Camp, RunMapKind.Event }.All(k => RunMapScreen.PortraitCard(k) == null)
                && RunMapScreen.Visual(RunMapKind.Camp) == "CAMPFIRE",
            "only visits name a portrait card, and the camp (the client's campfire) and the event keep their borrowed visual");

        // Each card id is a card of the card facts, the one the user picked (by its English name).
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (string file in Directory.GetFiles(Path.Combine(root, "facts"), "*.json").Where(f => Path.GetFileNameWithoutExtension(f).Count(c => c == '.') == 0))
        {
            using var facts = System.Text.Json.JsonDocument.Parse(File.ReadAllText(file));
            // The cards of the meta and the rest of the game's, which the facts keep apart ("overlay").
            foreach (var card in facts.RootElement.GetProperty("cards").EnumerateArray()
                .Concat(facts.RootElement.TryGetProperty("overlay", out var overlay) ? overlay.GetProperty("cards").EnumerateArray() : default))
                if (card.TryGetProperty("id", out var id) && card.TryGetProperty("name", out var name)) names[id.GetString()] = name.GetString();
        }
        Check(names.Count > 1000 && withPortrait.All(k => names.TryGetValue(RunMapScreen.PortraitCard(k), out string name) && name == expected[k].Name),
            "every visit's portrait card id is a card of the card facts, the one named for it");

        // The icon: with its portrait a visit is the plain boss coin; without it (the fallback) its borrowed visual, as before.
        Check(withPortrait.All(k => RunMapScreen.Visual(k, true) == RunMapScreen.PortraitVisual && RunMapScreen.Visual(k, false) == RunMapScreen.Visual(k)
                && RunMapScreen.Visual(k) != RunMapScreen.PortraitVisual) && RunMapScreen.PortraitVisual == "BOSS",
            "a visit whose portrait loaded is the boss coin carrying it; one whose portrait could not be loaded shows its borrowed visual");
        Check(kinds.Where(k => RunMapScreen.PortraitCard(k) == null).All(k => RunMapScreen.Visual(k, true) == RunMapScreen.Visual(k) && RunMapScreen.Visual(k, false) == RunMapScreen.Visual(k))
            && RunMapScreen.Visual(RunMapKind.Enhanced, true) == "ELITE_BOSS" && RunMapScreen.Visual(RunMapKind.FinalBoss, true) == "FINAL_BOSS",
            "a fight keeps its own frame (the enhanced boss the elite's) and the camp and event their icon");

        // Every coin with a portrait shows it face up (remix 8.43: and in full colour, fights and visits alike: RunMapCoinArtTests).
        var fights = kinds.Where(RunMapKinds.IsFight).ToList();
        Check(fights.Count == 5, "boss, elite, enhanced, optional and final fights");
        Check(fights.All(RunMapScreen.FaceUp) && withPortrait.All(RunMapScreen.FaceUp) && !RunMapScreen.FaceUp(RunMapKind.Camp) && !RunMapScreen.FaceUp(RunMapKind.Event),
            "a fight's boss and a visit's card show face up while their node is locked");
        Check(kinds.All(k => RunMapScreen.KindOf(RunMapScreen.TypeId(k), out RunMapKind back) && back == k)
            && kinds.Where(RunMapScreen.HasRoute).All(k => RunMapScreen.KindOf(RunMapScreen.TypeId(k, true), out RunMapKind back) && back == k)
            && !RunMapScreen.KindOf(1, out _) && !RunMapScreen.KindOf(RunMapScreen.TypeId(RunMapKind.Smithy, true), out _) && !RunMapScreen.KindOf(RunMapScreen.FirstTypeId + 99, out _),
            "a node type id gives back its kind, and the client's own types none");

        // The plugin's side, pinned in the source: the portrait is loaded from the user's client at run time, the visit muted, and a
        // failure leaves the borrowed visual.
        Check(map.Contains("RunMapScreen.Visual(kind, !route && VisitPortrait(kind) > 0)") && map.Contains("NativeRunMapProbe.VisitPortraitReady(asset) ? asset : 0")
            && map.Contains("int visit = VisitPortrait(kind);"), "a visit's node type and node take its portrait only when it is ready; otherwise its borrowed visual");
        Check(probe.Contains("internal static bool VisitPortraitReady(int cardId)") && probe.Contains("visitWithout.Add(cardId)")
            && probe.Contains("DefLoader.Get()?.GetCardDef(cardId)") && probe.Contains("Texture portrait = LoadPortrait(cardId);"),
            "a visit's card is loaded from the client once; it and a boss show the portrait as it is (remix 8.43: no muted copy)");
        Check(probe.Contains("\"GetAdventureMissionStateFromNode\"") && probe.Contains("nameof(FaceUpCoins)") && probe.Contains("RunMapScreen.FaceUp(kind)) __result = AdventureMissionState.UNLOCKED"),
            "a locked coin with a portrait shows it face up, only on the run map");
        Check(probe.Contains("\"DisplayBossPortraitForCoin\"") && probe.Contains("nameof(NoVisitBoss)") && probe.Contains("RunMapKinds.IsVisit(kind));"),
            "picking a visit shows no boss card or name: its card is only its coin's art");
    }
}
