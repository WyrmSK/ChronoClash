using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using PegasusLettuce;
using UnityEngine;
using ProtoMap = PegasusLettuce.LettuceMap;

// Stage 0 of the run map (remix/ROADMAP.md, "camino con ramas"): a probe that opens the client's own Mercenaries map screen
// (SceneMgr.Mode.LETTUCE_MAP, LettuceMapDisplay) with an invented map of three paths, to learn whether the screen runs
// without a Mercenaries village behind it, which node types and icons the client has, and how a map of ours looks. It plays
// no fight and touches no run: a fight node only logs and counts as won, every other node completes, and the children of a
// completed node open. Everything the screen asks the server for is answered here (the plugin is the server, as for every
// other mode).
//
// remix 8.9 (stage 1) uses the same plumbing for the run map (NativeRunMap, config Remix.RunMap): the screen is then the run's, the
// map is built from its state and a node does what the run says (BeginRun, below); the probe's own map and F9 stay as they were.
//
// Off by default and inert (no patch is installed) unless the BepInEx config has Remix.MapProbe = true or Remix.RunMap = true. With it on, F9 on the
// home or Modes screen opens the map, and the client's Mercenaries tables (node types, bounties) are written to the log once.
internal static class NativeRunMapProbe
{
    private static ManualLogSource log;
    private static bool enabled, dumped;
    // A map is open (or being opened): the patches below answer for the server only while this is set. runMode: it is the run's
    // map (NativeRunMap), not the probe's.
    private static bool active, runMode;
    private static float openedAt;
    private static ProtoMap map;
    private static LettuceMapChooseNodeResponse pending;
    private static float deliverAt;

    // NativeUIProbe.Navigate lets the Mercenaries map scene through only for the probe's own open.
    internal static bool Armed => (enabled || NativeRunMap.Enabled) && active;

    // NativeUIProbe.Preferences: while a probe map is open, the screen asks for the Mercenaries save keys (first seen in game:
    // MERCENARIES). They are answered empty, as an account that never played Mercenaries; any other key still fails.
    internal static bool AnswersKey(GameSaveKeyId key)
    {
        if (!Armed) return false;
        string name = key.ToString();
        bool ours = name.StartsWith("MERCENARIES", StringComparison.Ordinal) || name.StartsWith("LETTUCE", StringComparison.Ordinal);
        log?.LogInfo("MAPPROBE save key " + name + (ours ? " answered empty" : " not ours"));
        return ours;
    }

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        NativeRunMap.Bind(config, logger);
        try
        {
            enabled = config.Bind("Remix", "MapProbe", false,
                "Developer probe: F9 on the home or Modes screen opens the client's Mercenaries map with an invented map of three paths (no fight is played), and the client's Mercenaries node types are written to the log. Off for normal play.").Value;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE config unavailable, the probe stays off: " + error.Message); return; }
        if (!enabled && !NativeRunMap.Enabled) return;
        int installed = 0;
        Hook(harmony, "request map", AccessTools.Method(typeof(Network), "RequestLettuceMap"), nameof(RequestMap), ref installed);
        Hook(harmony, "choose node", AccessTools.Method(typeof(Network), "ChooseLettuceMapNode"), nameof(ChooseNode), ref installed);
        Hook(harmony, "choose response", AccessTools.Method(typeof(Network), "GetLettuceMapChooseNodeResponse"), nameof(ChooseResponse), ref installed);
        Hook(harmony, "retire", AccessTools.Method(typeof(Network), "RetireLettuceMap"), nameof(Retire), ref installed);
        Hook(harmony, "find game", AccessTools.Method(typeof(GameMgr), "FindGame"), nameof(FindGame), ref installed);
        Hook(harmony, "lettuce loaded", AccessTools.Method(typeof(CollectionManager), "IsLettuceLoaded"), nameof(LettuceLoaded), ref installed);
        Hook(harmony, "mercenary load", AccessTools.Method(typeof(CollectionManager), "StartInitialMercenaryLoadIfRequired"), nameof(SkipWhenActive), ref installed);
        Hook(harmony, "village visitor data", AccessTools.PropertyGetter(typeof(LettuceMapDisplay), "LettuceVillageVisitorDataInitialized"), nameof(VillageReady), ref installed);
        Hook(harmony, "team preview", AccessTools.Method(typeof(LettuceMapDisplay), "PopulateTeamPreviewData"), nameof(SkipWhenActive), ref installed);
        Hook(harmony, "village data", AccessTools.Method(typeof(LettuceVillageDataUtil), "InitializeData"), nameof(SkipWhenActive), ref installed);
        Hook(harmony, "village tutorial", AccessTools.Method(typeof(GameUtils), "IsMercenariesVillageTutorialComplete"), nameof(TutorialDone), ref installed);
        Hook(harmony, "tutorial events", AccessTools.Method(typeof(LettuceTutorialUtils), "FireEvent"), nameof(TutorialEvent), ref installed);
        Hook(harmony, "back out", AccessTools.Method(typeof(LettuceMapDisplay), "BackOutOfScene"), nameof(BackOut), ref installed);
        // The run map's coins sit at the middle of their slot in the row, not at a random place of it (LettuceMap draws the coins of
        // a row left to right in zones; its random pick inside a zone can put two coins of a row of three or four on top of each other).
        try
        {
            harmony.Patch(AccessTools.Method(typeof(global::LettuceMap), "CreateMapFromProto") ?? throw new MissingMethodException("LettuceMap", "CreateMapFromProto"),
                postfix: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(CoinsInOrder)));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE coin positions not patched: " + error.Message); }
        // A coin shows its boss through the card's own map coin material, which only Mercenaries boss cards have; for any other card
        // (the run's hero and bosses are Hearthstone heroes) the client draws its stand-in coin, a murloc. The run map's coins get
        // the card's portrait on a copy of that coin instead.
        try
        {
            harmony.Patch(AccessTools.Method(typeof(LettuceVillageDataUtil), "ApplyMercenaryBossCoinMaterials") ?? throw new MissingMethodException("LettuceVillageDataUtil", "ApplyMercenaryBossCoinMaterials"),
                postfix: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(BossCoins)));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE boss coins not patched: " + error.Message); }
        // remix 8.19 coins: a coin with a portrait shows it face up while its node is locked, as the client does for a final boss.
        try
        {
            harmony.Patch(AccessTools.Method(typeof(global::LettuceMap), "GetAdventureMissionStateFromNode") ?? throw new MissingMethodException("LettuceMap", "GetAdventureMissionStateFromNode"),
                postfix: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(FaceUpCoins)));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE face-up coins not patched (locked coins stay as the client turns them): " + error.Message); }
        // remix 8.19 coins: a visit's card is only its coin's art, not a boss: picking the visit shows no boss card and name, as before.
        Hook(harmony, "visit boss panel", AccessTools.Method(typeof(LettuceMapDisplay), "DisplayBossPortraitForCoin"), nameof(NoVisitBoss), ref installed);
        // remix 8.12: the screen puts a single coin at the middle of its first row and of its last two; the run map's second to last
        // row can hold several (the visits before the final boss, or a fight with the visits that lead to it), so those are spread
        // like the rows between.
        try
        {
            harmony.Patch(AccessTools.Method(typeof(global::LettuceMap), "PositionCoinsInRow") ?? throw new MissingMethodException("LettuceMap", "PositionCoinsInRow"),
                postfix: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(SpreadSecondToLastRow)));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE second to last row not patched: " + error.Message); }
        // remix 8.12: the screen draws a stepped line from each coin to each coin of the next row, and a row of four to a row of four
        // is sixteen of them in one corridor, on top of each other. Once it has drawn them, each real edge becomes one straight line
        // from the middle of its coin to the middle of the other, and no other line stays.
        try
        {
            harmony.Patch(AccessTools.Method(typeof(global::LettuceMap), "DrawCoinConnectionLines") ?? throw new MissingMethodException("LettuceMap", "DrawCoinConnectionLines"),
                postfix: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(StraightLines)));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE straight lines not patched: " + error.Message); }
        NativeRunMapArt.Bind(logger);
        try { NativeRunMapPower.Install(harmony, logger); installed++; }
        catch (Exception error) { log.LogWarning("MAPPROBE boss Hero Power cards not patched (the coins keep their texts): " + error.Message); }
        // The screen's own Play, Retire and pick handlers ask Network.IsLoggedIn first and show the "disconnected" popup when it is
        // false (offline it always is): each call site answers true while a probe map is open.
        foreach (string name in new[] { "ExecutePlayLogic", "OnRetireButtonRelease", "OnTreasureChosen", "OnVisitorChosen" })
        {
            try
            {
                harmony.Patch(AccessTools.Method(typeof(LettuceMapDisplay), name) ?? throw new MissingMethodException("LettuceMapDisplay", name),
                    transpiler: new HarmonyMethod(typeof(NativeRunMapProbe), nameof(LoginCheck)));
                installed++;
            }
            catch (Exception error) { log.LogWarning("MAPPROBE login check of '" + name + "' not patched: " + error.Message); }
        }
        log.LogInfo("MAPPROBE on (config Remix.MapProbe=" + enabled + ", Remix.RunMap=" + NativeRunMap.Enabled + "): " + installed + " patches"
            + (enabled ? "; F9 on the home or Modes screen opens the map probe" : ""));
    }

    private static void Hook(Harmony harmony, string what, MethodBase original, string prefix, ref int installed)
    {
        try
        {
            if (original == null) throw new MissingMethodException(what);
            harmony.Patch(original, prefix: new HarmonyMethod(typeof(NativeRunMapProbe), prefix));
            installed++;
        }
        catch (Exception error) { log.LogWarning("MAPPROBE patch '" + what + "' not installed: " + error.Message); }
    }

    // Every frame (OfflineProbe.Update).
    internal static void Tick()
    {
        if (!enabled && !NativeRunMap.Enabled) return;
        try
        {
            if (!SceneMgr.IsInitialized()) return;
            SceneMgr scenes = SceneMgr.Get();
            if (enabled && !dumped && GameDbf.IsLoaded && GameDbf.LettuceMapNodeType != null && scenes.GetMode() == SceneMgr.Mode.HUB) Dump();
            if (active && scenes.GetMode() != SceneMgr.Mode.LETTUCE_MAP && !scenes.IsTransitioning() && Time.realtimeSinceStartup - openedAt > 30f)
            {
                active = false;
                runMode = false;
                log.LogWarning("MAPPROBE the map scene never opened; the probe is off again");
            }
            if (pending != null && Time.realtimeSinceStartup >= deliverAt) Deliver();
            if (active && runMode) { NativeRunMapCounters.Tick(); NativeRunMapPower.Tick(); } else { NativeRunMapCounters.Forget(); NativeRunMapPower.Forget(); }
            if (auditCoins != null) AuditCoins();
            if (enabled && InputCollection.GetKeyDown(KeyCode.F9))
            {
                SceneMgr.Mode mode = scenes.GetMode();
                if (!active && (mode == SceneMgr.Mode.HUB || mode == SceneMgr.Mode.GAME_MODE) && NativeUIProbe.SceneSettled) Open();
                else log.LogInfo("MAPPROBE F9 ignored (scene " + mode + ", open=" + active + ")");
            }
        }
        catch (Exception error) { log.LogError("MAPPROBE tick: " + error); }
    }

    private static void Open()
    {
        try
        {
            if (!dumped) Dump();
            string why = BuildMap();
            if (why != null) { log.LogWarning("MAPPROBE no map: " + why); return; }
            active = true;
            runMode = false;
            openedAt = Time.realtimeSinceStartup;
            pending = null;
            Seed();
            log.LogInfo("MAPPROBE opening the map scene (" + map.Nodes.Count + " nodes, bounty " + map.BountyId + ")");
            NativeUIProbe.Navigate(SceneMgr.Mode.LETTUCE_MAP);
        }
        catch (Exception error)
        {
            active = false;
            log.LogError("MAPPROBE open failed: " + error);
        }
    }

    // What the client's tables hold, once: the numbers the plan depends on (node types and their icons, bounties, the village
    // state) and the Modes screen's button states (for a menu entry later).
    private static void Dump()
    {
        dumped = true;
        try
        {
            var types = GameDbf.LettuceMapNodeType.GetRecords();
            log.LogInfo("MAPPROBE nodetypes=" + types.Count);
            foreach (var type in types)
                log.LogInfo("MAPPROBE nodetype id=" + type.ID + " visual=" + type.NodeVisualId + " boss=" + type.BossType + " visit=" + type.VisitLogic
                    + " gameplay=" + type.UsesGameplayScene + " repeatable=" + type.Repeatable + " auto=" + type.AutoPlay + " scenario=" + type.ScenarioOverride
                    + " grant=" + type.GrantMercenary + " header='" + Text(type.HoverTooltipHeader) + "' body='" + Text(type.HoverTooltipBody) + "' play='" + Text(type.PlayButtonText) + "'");
            var bounties = GameDbf.LettuceBounty.GetRecords();
            log.LogInfo("MAPPROBE bounties=" + bounties.Count);
            foreach (var bounty in bounties.Take(15))
                log.LogInfo("MAPPROBE bounty id=" + bounty.ID + " set=" + bounty.BountySetId + " difficulty=" + bounty.DifficultyMode + " heroic=" + bounty.Heroic
                    + " enabled=" + bounty.Enabled + " tutorial=" + LettuceVillageDataUtil.IsBountyTutorial(bounty) + " finalBossCard=" + bounty.FinalBossCardId);
            var village = NetCache.Get()?.GetNetObject<NetCache.NetCacheMercenariesVillageInfo>();
            log.LogInfo("MAPPROBE party=" + (PartyManager.Get() != null) + " inParty=" + (PartyManager.Get()?.IsInParty() == true)
                + " villageInfo=" + (village == null ? "null" : "present initialized=" + village.Initialized)
                + " tutorialDone=" + GameUtils.IsMercenariesVillageTutorialComplete());
            if (GameDbf.GameMode != null)
                foreach (var mode in GameDbf.GameMode.GetRecords())
                    log.LogInfo("MAPPROBE gamemode id=" + mode.ID + " buttonState=" + mode.GameModeButtonState);
        }
        catch (Exception error) { log.LogError("MAPPROBE dump failed: " + error); }
    }

    private static string Text(DbfLocValue value)
    {
        try { return value?.GetString() ?? ""; }
        catch { return "?"; }
    }

    // The invented map: three paths of three nodes between a start and a final boss (the client centres the first two rows and
    // the last on one coin each). Types come from the client's own table: the first normal boss and the final boss for fights, an
    // elite, and every other node type with a distinct icon, so the screen shows which icons exist.
    private static string BuildMap()
    {
        var types = GameDbf.LettuceMapNodeType?.GetRecords();
        if (types == null || types.Count == 0) return "the client has no node types";
        var bounty = GameDbf.LettuceBounty?.GetRecords()?.FirstOrDefault(record => record.BountySetRecord != null && !record.Heroic
            && !LettuceVillageDataUtil.IsBountyTutorial(record) && record.DifficultyMode.ToString() != "MYTHIC");
        if (bounty == null) return "the client has no plain bounty to borrow";
        var normal = types.FirstOrDefault(type => type.UsesGameplayScene && type.BossType.ToString() == "NORMAL_BOSS")
            ?? types.FirstOrDefault(type => type.UsesGameplayScene && type.BossType.ToString() == "SIMPLE_BOSS");
        var elite = types.FirstOrDefault(type => type.UsesGameplayScene && type.BossType.ToString() == "ELITE_BOSS") ?? normal;
        var final = types.FirstOrDefault(type => type.UsesGameplayScene && type.BossType.ToString() == "FINAL_BOSS");
        if (normal == null || final == null) return "no normal or final boss node type";
        // Not fights, no mercenary grants, no village task list (it opens a popup of the village).
        var others = types.Where(type => !type.UsesGameplayScene && type.GrantMercenary <= 0 && type.VisitLogic.ToString() != "VIEW_TASK_LIST")
            .GroupBy(type => type.NodeVisualId).Select(group => group.First()).ToList();
        log.LogInfo("MAPPROBE using normal=" + normal.ID + " elite=" + elite.ID + " final=" + final.ID + " others=[" + string.Join(", ", others.Select(type => type.ID + ":" + type.NodeVisualId)) + "]");

        var heroes = new List<int>();
        foreach (string hero in new[] { "HERO_01", "HERO_02", "HERO_03", "HERO_04", "HERO_05", "HERO_06", "HERO_07", "HERO_08", "HERO_09" })
        {
            int id = GameUtils.TranslateCardIdToDbId(hero, false);
            if (id != 0) heroes.Add(id);
        }
        // Row, id, children: row 0 and 1 single, rows 2 to 4 three nodes (paths cross a little), row 5 the final boss.
        // Each entry: node id, row, then its children.
        var shape = new[] {
            new uint[] { 1, 0, 2 },
            new uint[] { 2, 1, 3, 4, 5 },
            new uint[] { 3, 2, 6, 7 }, new uint[] { 4, 2, 7 }, new uint[] { 5, 2, 7, 8 },
            new uint[] { 6, 3, 9, 10 }, new uint[] { 7, 3, 10 }, new uint[] { 8, 3, 10, 11 },
            new uint[] { 9, 4, 12 }, new uint[] { 10, 4, 12 }, new uint[] { 11, 4, 12 },
            new uint[] { 12, 5 },
        };
        // The start is a fight, the second row a non-fight node when there is one (so a path can go on while fights only log), and
        // rows 2 to 4 cycle through every other node type, an elite and a normal fight, so the screen shows which icons exist.
        var cycle = others.Concat(new[] { elite, normal }).ToList();
        var nodes = new List<LettuceMapNode>();
        int pick = 0;
        foreach (uint[] row in shape)
        {
            uint id = row[0];
            var type = id == 12 ? final : id == 1 ? normal : id == 2 && others.Count > 0 ? others[0] : cycle[pick++ % cycle.Count];
            var node = new LettuceMapNode {
                NodeId = id, Row = row[1], NodeTypeId = (uint)type.ID, ChildNodeIds = row.Skip(2).ToList(),
                NodeState_ = id == 1 ? LettuceMapNode.NodeState.UNLOCKED : LettuceMapNode.NodeState.LOCKED,
            };
            if (type.UsesGameplayScene && heroes.Count > 0)
                node.BossCard = new List<PegasusShared.CardDef> { new PegasusShared.CardDef { Asset = heroes[(int)(id % heroes.Count)] } };
            nodes.Add(node);
        }
        map = new ProtoMap { MapId = 1, BountyId = (uint)bounty.ID, Active = true, Seed = 20261206, MapType = ProtoMap.Type.TYPE_STANDARD, Nodes = nodes };
        return null;
    }

    // The map in the client's cache (NetCache.OnLettuceMapResponse's own last step), as if the server had sent it.
    private static void Seed()
    {
        var cache = NetCache.Get() ?? throw new InvalidOperationException("NetCache unavailable");
        var receive = AccessTools.Method(typeof(NetCache), "OnNetCacheObjReceived")?.MakeGenericMethod(typeof(NetCache.NetCacheLettuceMap))
            ?? throw new MissingMethodException("NetCache", "OnNetCacheObjReceived");
        receive.Invoke(cache, new object[] { new NetCache.NetCacheLettuceMap { Map = map } });
    }

    // A node was chosen (a won fight counts the same): it completes, its row's other open nodes close, its children open.
    private static void Complete(uint id)
    {
        LettuceMapNode node = map.Nodes.FirstOrDefault(candidate => candidate.NodeId == id);
        if (node == null) { log.LogWarning("MAPPROBE node " + id + " is not in the map"); return; }
        foreach (LettuceMapNode sibling in map.Nodes.Where(candidate => candidate.Row == node.Row && candidate.NodeId != id && candidate.NodeState_ == LettuceMapNode.NodeState.UNLOCKED))
            sibling.NodeState_ = LettuceMapNode.NodeState.BLOCKED;
        node.NodeState_ = LettuceMapNode.NodeState.COMPLETE;
        foreach (uint child in node.ChildNodeIds)
        {
            LettuceMapNode next = map.Nodes.FirstOrDefault(candidate => candidate.NodeId == child);
            if (next != null && next.NodeState_ == LettuceMapNode.NodeState.LOCKED) next.NodeState_ = LettuceMapNode.NodeState.UNLOCKED;
        }
        pending = new LettuceMapChooseNodeResponse { Success = true, UpdatedMap = map, ChosenNode = (int)id };
        deliverAt = Time.realtimeSinceStartup + 0.25f;
        log.LogInfo("MAPPROBE node " + id + " completed; open now: " + string.Join(",", map.Nodes.Where(n => n.NodeState_ == LettuceMapNode.NodeState.UNLOCKED).Select(n => n.NodeId)));
    }

    // The screen's own handler for the server's answer.
    private static void Deliver()
    {
        var display = UnityEngine.Object.FindFirstObjectByType<LettuceMapDisplay>();
        if (display == null) { pending = null; return; }
        MethodInfo handler = AccessTools.Method(typeof(LettuceMapDisplay), "OnLettuceMapChooseNodeResponseReceived")
            ?? throw new MissingMethodException("LettuceMapDisplay", "OnLettuceMapChooseNodeResponseReceived");
        handler.Invoke(display, null);
        pending = null;
    }

    // The map's hold on the client ends: its screen no longer listens for the map, and the patches answer for the server no more.
    private static void Release()
    {
        var display = UnityEngine.Object.FindFirstObjectByType<LettuceMapDisplay>();
        try
        {
            if (display != null && NetCache.Get() != null)
                NetCache.Get().RemoveUpdatedListener(typeof(NetCache.NetCacheLettuceMap),
                    (Action)Delegate.CreateDelegate(typeof(Action), display, AccessTools.Method(typeof(LettuceMapDisplay), "OnLettuceMapReceived")));
        }
        catch (Exception error) { log.LogWarning("MAPPROBE map listener not removed: " + error.Message); }
        active = false;
        runMode = false;
        pending = null;
        auditCoins = null;
    }

    private static void Leave(string why)
    {
        log.LogInfo("MAPPROBE leaving the map: " + why);
        Release();
        NativeUIProbe.Navigate(SceneMgr.Mode.HUB);
    }

    // remix 8.9: the run's map is opened (NativeRunMap.Open): the client's map scene, answered with this map.
    internal static void BeginRun(ProtoMap runMap)
    {
        map = runMap;
        active = true;
        runMode = true;
        openedAt = Time.realtimeSinceStartup;
        pending = null;
        Seed();
        // remix 9.23: from the run screen the book fades out behind the curtain first, so its box is never seen closing.
        NativeRunCurtain.CloseThen("the run's map", () => NativeUIProbe.Navigate(SceneMgr.Mode.LETTUCE_MAP));
    }

    // remix 8.15 (NativeRunPauseRetire): the run's map is up, and the Game Menu's Retire gives the run up as the map's own Retire.
    internal static bool RunMapOpen => active && runMode;
    internal static void RetireFromMenu()
    {
        if (!RunMapOpen) return;
        try { NativeRunModes.RetireFromMap(); }
        catch (Exception error) { log.LogError("RUNMAP retire failed: " + error); }
        LeaveRun("retire (Game Menu)");
    }

    // The run's map is left for the run screen (a visit chosen, Retire, Back): the screen reads the run's save again.
    private static void LeaveRun(string why)
    {
        log.LogInfo("RUNMAP leaving the map: " + why);
        Release();
        NativeRunModes.ReturnFromMap();
    }

    // Prefixes: each answers for the server while a probe map is open and leaves the client alone otherwise.
    private static bool RequestMap()
    {
        if (!active) return true;
        if (runMode) map = NativeRunMap.Refresh() ?? map;
        Seed();
        return false;
    }

    private static bool ChooseNode(uint nodeId)
    {
        if (!active) return true;
        if (runMode)
        {
            if (NativeRunMap.VisitChosen(nodeId)) LeaveRun("visit of node " + nodeId);
            return false;
        }
        Complete(nodeId);
        return false;
    }

    private static bool ChooseResponse(ref LettuceMapChooseNodeResponse __result)
    {
        if (!active || pending == null) return true;
        __result = pending;
        return false;
    }

    private static bool Retire()
    {
        if (!active) return true;
        if (runMode)
        {
            try { NativeRunModes.RetireFromMap(); }
            catch (Exception error) { log.LogError("RUNMAP retire failed: " + error); }
            LeaveRun("retire");
            return false;
        }
        Leave("retire");
        return false;
    }

    // A fight node's Play: nothing is played; the node counts as won.
    private static bool FindGame(PegasusShared.GameType gameType, int? lettuceMapNodeId)
    {
        if (!active || gameType != PegasusShared.GameType.GT_MERCENARIES_PVE || !lettuceMapNodeId.HasValue) return true;
        if (runMode)
        {
            if (!NativeRunMap.FightOpen((uint)lettuceMapNodeId.Value)) { log.LogWarning("RUNMAP fight node " + lettuceMapNodeId.Value + " is not the open one"); return false; }
            // The map's hold on the client ends before the fight is staged: the game scene it starts is the run's own.
            Release();
            if (NativeRunModes.StartMapFight()) log.LogInfo("RUNMAP fight node " + lettuceMapNodeId.Value + ": the run's fight started");
            else NativeRunModes.ReturnFromMap();
            return false;
        }
        log.LogInfo("MAPPROBE fight node " + lettuceMapNodeId.Value + " played: nothing starts, the node counts as won");
        Complete((uint)lettuceMapNodeId.Value);
        return false;
    }

    private static bool LettuceLoaded(ref bool __result)
    {
        if (!active) return true;
        __result = true;
        return false;
    }

    private static bool VillageReady(ref bool __result)
    {
        if (!active) return true;
        __result = true;
        return false;
    }

    private static bool TutorialDone(ref bool __result)
    {
        if (!active) return true;
        __result = true;
        return false;
    }

    private static bool TutorialEvent(Action onComplete, ref bool __result)
    {
        if (!active) return true;
        __result = false;
        onComplete?.Invoke();
        return false;
    }

    private static bool SkipWhenActive() => !active;

    private static readonly Dictionary<int, Material> coinMaterials = new Dictionary<int, Material>();
    private static readonly List<object> coinHandles = new List<object>();
    private static readonly List<DefLoader.DisposableCardDef> coinDefs = new List<DefLoader.DisposableCardDef>();
    private static readonly HashSet<int> coinWithout = new HashSet<int>();

    // After the client set a coin's portrait materials (up to two): a boss card with no coin material of its own got the stand-in, so
    // its slot takes a copy of the stand-in carrying the card's portrait. Only while the run map is open.
    private static void BossCoins(Hearthstone.DataModels.AdventureMissionDataModel dataModel, IEnumerable<int> bossCardIds)
    {
        if (!runMode || dataModel == null || bossCardIds == null) return;
        try
        {
            int slot = 0;
            foreach (int id in bossCardIds)
            {
                if (slot > 1) break;
                Material stand = slot == 0 ? dataModel.CoinPortraitMaterial : dataModel.SecondaryCoinPortraitMaterial;
                Material own = id == 0 || stand == null ? null : CoinWithPortrait(id, stand);
                if (own != null)
                {
                    if (slot == 0) dataModel.CoinPortraitMaterial = own;
                    else dataModel.SecondaryCoinPortraitMaterial = own;
                }
                slot++;
            }
        }
        catch (Exception error) { log.LogWarning("MAPPROBE boss coin art unavailable: " + error.Message); }
    }

    private static Material CoinWithPortrait(int cardId, Material stand)
    {
        // remix 8.47: the look follows the node the card is on (NoteCoin; RunMapCoinArt.LookOf), one material per card and look.
        RunMapCoinArt.CoinLook look = coinLooks.TryGetValue(cardId, out RunMapCoinArt.CoinLook noted) ? noted : RunMapCoinArt.CoinLook.FullColour;
        int key = CoinKey(cardId, look);
        if (coinMaterials.TryGetValue(key, out Material known)) { if (known != null) return known; coinMaterials.Remove(key); }
        // remix 8.43 (the user: the circles look whitish, he wants them in proper colour): the start and the plain fights show the
        // portrait as it is, in full colour. remix 8.47: the special nodes as before 8.43: a visit's card (made ready by
        // VisitPortraitReady when the map was built) its muted copy, the optional fight 8.20's colour (remix 8.68: the elites are in full colour too).
        Texture portrait = look == RunMapCoinArt.CoinLook.Muted && mutedPortraits.TryGetValue(cardId, out Texture muted) && muted != null ? muted : LoadPortrait(cardId);
        if (portrait == null) return null;
        // The art is laid out in the stand-in's own layout (a disc on a transparent texture), or framed on its own when the stand-in is a
        // framed portrait; never put on the stand-in's frame as it is (too big for the circle, off its middle).
        var coin = NativeRunMapArt.Dress(cardId, stand, portrait);
        // remix 8.20: the coin's shader washes its art into gold; a fight's coin is shown in its look's colour (a muted visit keeps the gold).
        NativeRunMapArt.FullColour(cardId, coin, look);
        coinMaterials[key] = coin;
        log.LogInfo("RUNMAP boss coin art: card " + cardId + " (" + look + ") on the stand-in coin " + stand.name);
        return coin;
    }

    private static int CoinKey(int cardId, RunMapCoinArt.CoinLook look) => cardId * 4 + (int)look;

    private static readonly Dictionary<int, Texture> portraits = new Dictionary<int, Texture>();
    private static readonly Dictionary<int, Texture> mutedPortraits = new Dictionary<int, Texture>();
    private static readonly HashSet<int> visitWithout = new HashSet<int>();
    private static readonly Dictionary<int, RunMapCoinArt.CoinLook> coinLooks = new Dictionary<int, RunMapCoinArt.CoinLook>();

    // remix 8.47: the map's builder (NativeRunMap.Build) says which kind of node shows each card, so its coin takes that kind's look
    // (RunMapCoinArt.LookOf). Logged when a card's look is first set or changes.
    internal static void NoteCoin(int cardId, int nodeId, RunMapKind kind)
    {
        if (cardId <= 0) return;
        RunMapCoinArt.CoinLook look = RunMapCoinArt.LookOf(kind);
        if (coinLooks.TryGetValue(cardId, out RunMapCoinArt.CoinLook was) && was == look) return;
        coinLooks[cardId] = look;
        log?.LogInfo("RUNMAP coin look: node " + nodeId + " (" + kind + ") card " + cardId + " -> " + look
            + (look == RunMapCoinArt.CoinLook.FullColour ? " (8.43 full colour)" : look == RunMapCoinArt.CoinLook.Fight820 ? " (8.20 fight colour, as before 8.43)" : " (8.19 muted copy, as before 8.43)"));
    }

    // A card's portrait from the user's own client, through the card's def as the game loads a card's art (nothing is extracted), kept
    // for the session. Null when the card, its def or its portrait cannot be loaded, and for a card with a map coin of its own (the
    // client's is right).
    private static Texture LoadPortrait(int cardId)
    {
        if (portraits.TryGetValue(cardId, out Texture known)) { if (known != null) return known; portraits.Remove(cardId); }
        // A card already found to have no portrait is not loaded again on every refresh (it would add a def and a handle each time).
        if (coinWithout.Contains(cardId)) return null;
        var def = DefLoader.Get()?.GetCardDef(cardId);
        if (def?.CardDef == null) { def?.Dispose(); coinWithout.Add(cardId); return null; }
        if (!string.IsNullOrEmpty(def.CardDef.m_MercenaryMapBossCoinPortraitPath)) { def.Dispose(); coinWithout.Add(cardId); return null; }   // its own coin: the client's is right
        // AssetHandle<Texture> lives in an assembly the plugin does not reference, so the handle is read by reflection.
        object handle = def.CardDef.PortraitTexture(TAG_PREMIUM.NORMAL);
        Texture portrait = handle?.GetType().GetProperty("Asset", BindingFlags.Public | BindingFlags.Instance)?.GetValue(handle, null) as Texture;
        if (portrait == null)
        {
            (handle as IDisposable)?.Dispose();
            def.Dispose();
            coinWithout.Add(cardId);
            log.LogWarning("MAPPROBE boss coin: card " + cardId + " has no portrait texture");
            return null;
        }
        coinDefs.Add(def);
        coinHandles.Add(handle);
        portraits[cardId] = portrait;
        return portrait;
    }

    // remix 8.19 coins: whether a visit's card can show on its coin: its portrait loaded from the user's client and its muted copy
    // made, once per card (8.43 showed it in full colour; 8.47 brought the muted copy back). False when it fails (missing in the client, a load that failed): the
    // visit's node type then keeps its borrowed visual and its node no card (NativeRunMap). Never throws.
    internal static bool VisitPortraitReady(int cardId)
    {
        if (cardId <= 0 || visitWithout.Contains(cardId)) return false;
        if (mutedPortraits.TryGetValue(cardId, out Texture ready) && ready != null) return true;
        try
        {
            Texture portrait = LoadPortrait(cardId);
            Texture muted = portrait == null ? null : NativeRunMapArt.Mute(cardId, portrait);
            if (muted == null)
            {
                visitWithout.Add(cardId);
                log?.LogWarning("RUNMAP visit coin: card " + cardId + " has no portrait to show, the coin keeps its borrowed visual");
                return false;
            }
            mutedPortraits[cardId] = muted;
            coinMaterials.Remove(CoinKey(cardId, RunMapCoinArt.CoinLook.Muted));
            return true;
        }
        catch (Exception error)
        {
            visitWithout.Add(cardId);
            log?.LogWarning("RUNMAP visit coin: card " + cardId + " not loaded, the coin keeps its borrowed visual: " + error.Message);
            return false;
        }
    }

    // remix 8.19 coins: the client shows a locked node's coin face down unless its node type always shows its boss (a final boss);
    // on the run map every coin with a portrait (RunMapScreen.FaceUp: a fight's boss, a visit's card) shows it, the client's own
    // "always show the boss" state. A node that is open still flips face up as the screen turns it; a way not taken stays down.
    private static void FaceUpCoins(LettuceMapNode node, ref AdventureMissionState __result)
    {
        if (!runMode || node == null || __result != AdventureMissionState.LOCKED || node.NodeState_ != LettuceMapNode.NodeState.LOCKED) return;
        if (node.BossCard == null || node.BossCard.Count == 0) return;
        if (RunMapScreen.KindOf((int)node.NodeTypeId, out RunMapKind kind) && RunMapScreen.FaceUp(kind)) __result = AdventureMissionState.UNLOCKED;
    }

    // The screen shows the picked coin's boss card and name; a visit's coin card is no boss, so a visit shows none, as when it had
    // no card (the screen's own early return).
    private static bool NoVisitBoss(Hearthstone.DataModels.LettuceMapCoinDataModel selectedCoin) =>
        !(runMode && selectedCoin != null && RunMapScreen.KindOf(selectedCoin.NodeTypeId, out RunMapKind kind) && RunMapKinds.IsVisit(kind));

    private static void CoinsInOrder(global::LettuceMap __instance)
    {
        if (runMode) __instance.EnableRandomCoinPositionsInRow = false;
    }

    private static MethodInfo mapDataModel;

    // The rows the screen leaves with all their coins on top of each other (it centres only the first coin of the top row, the second to
    // last and the last; the rows between are spread across the width) are spread side by side as the others are. Layouts before the
    // third had one node in the first and the last row, so only the second to last needed it; the third has up to three in each.
    private static void SpreadSecondToLastRow(global::LettuceMap __instance, Dictionary<Hearthstone.DataModels.LettuceMapCoinDataModel, global::LettuceMapCoin> ___m_lettuceCoinsByDataModel)
    {
        if (!runMode) return;
        try
        {
            mapDataModel = mapDataModel ?? AccessTools.Method(typeof(global::LettuceMap), "GetLettuceMapDataModel");
            var data = (Hearthstone.DataModels.LettuceMapDataModel)mapDataModel.Invoke(__instance, null);
            foreach (int index in new[] { 0, data.Rows.Count - 2, data.Rows.Count - 1 }.Where(i => i >= 0 && i < data.Rows.Count).Distinct())
            {
                var coins = data.Rows[index].Coins;
                int count = coins.Count;
                if (count < 2) continue;
                float left = __instance.MapBoundsLeftBone.position.x;
                float width = __instance.MapBoundsRightBone.position.x - left;
                for (int i = 0; i < count; i++)
                {
                    global::LettuceMapCoin coin = ___m_lettuceCoinsByDataModel[coins[i]];
                    float slot = width / count;
                    float x = left + slot * i + 7.5f + (slot - 15f) / 2f;
                    coin.transform.position = new Vector3(x, coin.transform.position.y, coin.transform.position.z);
                }
            }
        }
        catch (Exception error) { log.LogWarning("RUNMAP the rows stay as the screen put them: " + error.Message); }
    }

    private static List<global::LettuceMapCoin> auditCoins;
    private static readonly HashSet<int> audited = new HashSet<int>();
    private static int auditExpected;
    private static float auditUntil;

    private static long EdgeKey(int from, int to) => ((long)from << 32) | (uint)to;

    // The run map's lines (after the screen drew them): one straight line for each edge of the map's layout, from the middle of its
    // coin to the middle of the other (a line drawn with the SAME_ROW kind is exactly that: its start and end, nothing between). A
    // line the layout has no edge for, a second line for an edge, and any other active line of the map are switched off. The log says
    // how many edges the layout has, how many lines were made, and what was switched off.
    private static void StraightLines(global::LettuceMap __instance, Dictionary<Hearthstone.DataModels.LettuceMapCoinDataModel, global::LettuceMapCoin> ___m_lettuceCoinsByDataModel)
    {
        if (!runMode) return;
        try
        {
            var nodes = __instance.NodeData ?? new List<LettuceMapNode>();
            var ids = new HashSet<int>(nodes.Select(node => (int)node.NodeId));
            var rowOf = nodes.ToDictionary(node => (int)node.NodeId, node => (int)node.Row);
            var expected = new HashSet<long>();
            foreach (LettuceMapNode node in nodes)
                foreach (uint child in node.ChildNodeIds)
                    if (ids.Contains((int)child)) expected.Add(EdgeKey((int)node.NodeId, (int)child));
            var drawn = new HashSet<long>();
            var owned = new HashSet<global::LettuceMapLine>();
            var byGap = new SortedDictionary<int, List<string>>();
            int straight = 0, doubled = 0, strayEdge = 0, chest = 0, orphans = 0;
            // A coin's node is its data model's id: the coin learns its NodeId only in its own Start, and the first row's coin still
            // reads 0 when the lines are drawn (its two lines to the second row were then taken for edges the layout lacks).
            var idOf = new Dictionary<global::LettuceMapCoin, int>();
            foreach (var pair in ___m_lettuceCoinsByDataModel)
                if (pair.Key != null && pair.Value != null) idOf[pair.Value] = pair.Key.Id;
            int IdOf(global::LettuceMapCoin coin) => coin == null ? 0 : idOf.TryGetValue(coin, out int id) ? id : coin.NodeId;
            foreach (global::LettuceMapCoin coin in ___m_lettuceCoinsByDataModel.Values)
            {
                if (coin == null || coin.m_ConnectionLines == null) continue;
                foreach (global::LettuceMapLine line in coin.m_ConnectionLines)
                {
                    if (line == null) continue;
                    owned.Add(line);
                    if (!line.gameObject.activeSelf) continue;
                    if (line.m_ConnectionType == global::LettuceMapLine.ConnectionType.SAME_ROW)   // the final boss coin's line to its chest: the screen's own
                    {
                        chest++;
                        if (NativeRunRoute.Standalone) line.gameObject.SetActive(false);
                        continue;
                    }
                    global::LettuceMapCoin from = line.m_StartBone != null ? line.m_StartBone.GetComponent<global::LettuceMapCoin>() : null;
                    global::LettuceMapCoin to = line.m_EndBone != null ? line.m_EndBone.GetComponent<global::LettuceMapCoin>() : null;
                    int fromId = IdOf(from), toId = IdOf(to);
                    long key = from == null || to == null ? 0 : EdgeKey(fromId, toId);
                    if (key == 0 || !expected.Contains(key)) { line.gameObject.SetActive(false); strayEdge++; log.LogWarning("RUNMAP line switched off: no edge " + (from == null ? "?" : fromId.ToString()) + ">" + (to == null ? "?" : toId.ToString()) + " in the layout"); continue; }
                    if (!drawn.Add(key)) { line.gameObject.SetActive(false); doubled++; log.LogWarning("RUNMAP line switched off: edge " + fromId + ">" + toId + " drawn twice"); continue; }
                    line.m_ConnectionType = global::LettuceMapLine.ConnectionType.SAME_ROW;
                    line.RefreshLine();
                    straight++;
                    int gap = rowOf.TryGetValue(fromId, out int row) ? row : -1;
                    if (!byGap.TryGetValue(gap, out List<string> list)) byGap[gap] = list = new List<string>();
                    list.Add(fromId + "(" + from.transform.position.x.ToString("0.#") + ")>" + toId + "(" + to.transform.position.x.ToString("0.#") + ")");
                }
            }
            foreach (global::LettuceMapLine line in __instance.GetComponentsInChildren<global::LettuceMapLine>(true))
            {
                if (owned.Contains(line) || !line.gameObject.activeSelf) continue;
                line.gameObject.SetActive(false);
                orphans++;
                log.LogWarning("RUNMAP line switched off: '" + line.gameObject.name + "' belongs to no coin");
            }
            NativeRunRoute.HideChest(__instance);
            foreach (KeyValuePair<int, List<string>> gap in byGap)
                log.LogInfo("RUNMAP edges row " + gap.Key + ">" + (gap.Key + 1) + " (" + gap.Value.Count + "): " + string.Join(" ", gap.Value));
            int missing = expected.Count - drawn.Count;
            string summary = "RUNMAP lines: " + expected.Count + " edges in the layout, " + straight + " straight lines drawn, " + chest + " chest line(s) left to the screen, "
                + (strayEdge + doubled + orphans) + " switched off (" + strayEdge + " without an edge, " + doubled + " doubled, " + orphans + " of no coin)" + (missing > 0 ? ", " + missing + " edges WITHOUT a line" : "");
            if (missing > 0) log.LogWarning(summary); else log.LogInfo(summary);
            // What the coins show is looked at once the screen has put its art on them (a few frames on).
            auditCoins = ___m_lettuceCoinsByDataModel.Values.Where(coin => coin != null).ToList();
            auditExpected = nodes.Count(node => node.BossCard != null && node.BossCard.Count > 0);
            audited.Clear();
            auditUntil = Time.realtimeSinceStartup + 8f;
        }
        catch (Exception error) { log.LogWarning("RUNMAP the lines stay as the screen drew them: " + error.Message); }
    }

    // Every frame while the map has just opened: a coin showing the art made for it logs how big it is next to the coin.
    private static void AuditCoins()
    {
        try
        {
            foreach (global::LettuceMapCoin coin in auditCoins)
                if (coin != null && !audited.Contains(coin.NodeId) && NativeRunMapArt.Audit(coin, coin.NodeId)) audited.Add(coin.NodeId);
            if (audited.Count >= auditExpected || Time.realtimeSinceStartup > auditUntil)
            {
                log.LogInfo("RUNMAP coin art on screen: " + audited.Count + " of " + auditExpected + " coins with a boss showed the art made for them"
                    + (audited.Count < auditExpected ? " (the rest showed the client's own coin, the portrait as it is, or no art: see the 'coin art of card' lines)" : ""));
                auditCoins = null;
            }
        }
        catch (Exception error)
        {
            log.LogWarning("RUNMAP coin art audit stopped: " + error.Message);
            auditCoins = null;
        }
    }

    // Back and Escape: the screen would go to the village or the bounty board.
    private static bool BackOut()
    {
        if (!active) return true;
        // remix 9.4: the run's map goes back to the Modes screen (the run screen behind it is no stop of its own); the standalone game
        // has no way back: its map has no Back button, and what else asks for it changes nothing.
        if (runMode && NativeRunRoute.HomeMenu)
        {
            log.LogInfo("RUNMAP leaving the map: home");
            Release();
            NativeUIProbe.Navigate(SceneMgr.Mode.HUB);
            return false;
        }
        if (runMode && NativeRunRoute.Standalone) { log.LogInfo("RUNMAP back: the standalone game stays on the map"); return false; }
        if (runMode)
        {
            log.LogInfo("RUNMAP leaving the map: back");
            Release();
            NativeModesMenu.Open();
        }
        else Leave("back");
        return false;
    }

    private static IEnumerable<CodeInstruction> LoginCheck(IEnumerable<CodeInstruction> instructions, MethodBase __originalMethod)
    {
        var code = instructions.ToList();
        MethodInfo original = AccessTools.Method(typeof(Network), "IsLoggedIn");
        MethodInfo replacement = AccessTools.Method(typeof(NativeRunMapProbe), nameof(LoggedIn));
        int replaced = 0;
        foreach (CodeInstruction instruction in code)
        {
            if (!instruction.Calls(original)) continue;
            instruction.opcode = OpCodes.Call;
            instruction.operand = replacement;
            replaced++;
        }
        if (replaced != 1) throw new InvalidOperationException("login call sites of " + __originalMethod.Name + " changed: " + replaced);
        return code;
    }

    private static bool LoggedIn() => Armed || Network.IsLoggedIn();
}
