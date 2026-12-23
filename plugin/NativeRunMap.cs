using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using PegasusLettuce;
using ProtoMap = PegasusLettuce.LettuceMap;

// remix 8.9, stage 1 of the run map (remix/ROADMAP.md): a run played on the client's own Mercenaries map screen. The screen's
// plumbing (answering for the server, the login checks, the village the screen expects) is NativeRunMapProbe's; this class is
// what makes the map the run's: it builds the map of the run (RunEngine.MapLayout, RunMapScreen's node types and texts), and
// answers what the player does on it:
//   - a fight node: the run's own fight starts (NativeRunModes.StartMapFight), as if Play had been pressed on the run screen;
//   - a shop, lab or event node: the visit opens on the run screen (RunEngine.VisitMapNode, then the run screen's own shop);
//   - Retire: the run is given up, as the run screen's Retire does; Back or Escape: back to the run screen.
// Off unless the BepInEx config has Remix.RunMap = true: a run then starts with the map (RunRemixState.Map) and its Play opens it
// instead of the next fight. A run that did not start with the map, and every run with the option off, play as before.
internal static class NativeRunMap
{
    private static ManualLogSource log;

    internal static bool Enabled { get; private set; }

    internal static void Bind(ConfigFile config, ManualLogSource logger)
    {
        log = logger;
        try
        {
            Enabled = config.Bind("Remix", "RunMap", RemixDefaults.On,
                "Remix 8.9: new Dungeon Runs are played on the client's Mercenaries map screen: after the starting draft, Play opens the map (a fight node for each round, and between fights a row of shop, lab and event nodes to choose one from) instead of starting the next fight. Off by default; a run that started without it plays as before.").Value;
        }
        catch (Exception error) { logger.LogWarning("RUNMAP config unavailable, the run map stays off: " + error.Message); }
    }

    // The run's Play opens the map: the run is on the map and between two fights (nothing to choose, no visit open).
    internal static bool Wants(RunState run) =>
        Enabled && run != null && run.Status == RunStatus.Active && run.Remix.Map && run.Offer == null && run.PendingRewards.Count == 0;

    // The run map's own node types in the client's table (RunMapScreen), made or updated now so their texts follow the language:
    // one for every RunMapKind (its coin: RunMapScreen.Coins), and one more for each kind with a route coin.
    private static void EnsureTypes()
    {
        var table = GameDbf.LettuceMapNodeType ?? throw new InvalidOperationException("the client has no node types");
        string locale = LocalNativeText.ClientLocale();
        var types = new List<KeyValuePair<RunMapKind, bool>>();
        foreach (RunMapKind kind in Enum.GetValues(typeof(RunMapKind)))
        {
            types.Add(new KeyValuePair<RunMapKind, bool>(kind, false));
            if (RunMapScreen.HasRoute(kind)) types.Add(new KeyValuePair<RunMapKind, bool>(kind, true));
        }
        foreach (KeyValuePair<RunMapKind, bool> type in types)
        {
            RunMapKind kind = type.Key;
            bool route = type.Value;
            int id = RunMapScreen.TypeId(kind, route);
            LettuceMapNodeTypeDbfRecord record = table.GetRecord(id) as LettuceMapNodeTypeDbfRecord;
            bool created = record == null;
            if (created)
            {
                record = (LettuceMapNodeTypeDbfRecord)table.CreateNewRecord();
                record.SetID(id);
            }
            record.SetVar("NOTE_DESC", "SoloStone run map: " + kind + (route ? " route" : ""));
            record.SetVar("USES_GAMEPLAY_SCENE", RunMapScreen.UsesGameplayScene(kind));
            record.SetVar("BOSS_TYPE", RunMapScreen.BossType(kind));
            record.SetVar("ALWAYS_SHOW_BOSS_PREVIEW", false);
            record.SetVar("HOVER_TOOLTIP_HEADER", Loc(RunMapScreen.Header(kind, locale, route)));
            record.SetVar("HOVER_TOOLTIP_BODY", Loc(RunMapScreen.Body(kind, locale, route)));
            record.SetVar("PLAY_BUTTON_TEXT", Loc(RunMapScreen.Play(kind, locale)));
            record.SetVar("SCENARIO_OVERRIDE", 0);
            record.SetVar("GRANT_MERCENARY", 0);
            record.SetVar("NODE_VISUAL_ID", RunMapScreen.Visual(kind, !route && VisitPortrait(kind) > 0));
            record.SetVar("VISIT_LOGIC", "NONE");
            record.SetVar("REPEATABLE", false);
            record.SetVar("AUTO_PLAY", false);
            if (created) table.AddRecord(record);
        }
    }

    // remix 8.19 coins: the client's id (dbf) of a visit's portrait card when its portrait is ready to show (loaded from the user's
    // client and muted, NativeRunMapProbe.VisitPortraitReady, once per card); 0 otherwise, and for a kind with no portrait: the coin
    // then keeps its borrowed visual. The node type's visual and the node's card both follow it, so they always agree.
    private static int VisitPortrait(RunMapKind kind)
    {
        string card = RunMapScreen.PortraitCard(kind);
        if (card == null) return 0;
        try
        {
            int asset = NativeRunModes.Dbf(card);
            return asset > 0 && NativeRunMapProbe.VisitPortraitReady(asset) ? asset : 0;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUNMAP visit coin of " + kind + " (" + card + ") keeps its borrowed visual: " + error.Message);
            return 0;
        }
    }

    private static DbfLocValue Loc(string text)
    {
        var value = new DbfLocValue();
        value.SetString(text);
        return value;
    }

    // The Hero Power of the boss each fight node of the map shows, for its coin's card (NativeRunMapPower).
    private static readonly Dictionary<int, string> powers = new Dictionary<int, string>();

    internal static string PowerOf(int nodeId) => powers.TryGetValue(nodeId, out string power) ? power : null;

    // The one it fights with: the engine gives a boss its hero card's own (a run's encounter names no other).
    private static string PowerOf(RunEngine engine, RunBoss boss) =>
        (engine.Admission.AffixCards as IRunHeroPowers)?.HeroPowerOf(boss.Hero) ?? boss.HeroPower;

    // The map of the run as it stands, in the client's own message. Null (with the reason) when it cannot be built.
    internal static ProtoMap Build(RunDefinition definition, RunEngine engine, RunState run, out string why)
    {
        why = null;
        var bounty = GameDbf.LettuceBounty?.GetRecords()?.FirstOrDefault(record => record.BountySetRecord != null && !record.Heroic
            && !LettuceVillageDataUtil.IsBountyTutorial(record) && record.DifficultyMode.ToString() != "MYTHIC");
        if (bounty == null) { why = "the client has no plain bounty to borrow"; return null; }
        EnsureTypes();
        RunMapLayout layout = engine.MapLayout(run);
        Dictionary<int, RunMapNodeState> states = engine.MapStates(run);
        var nodes = new List<LettuceMapNode>();
        powers.Clear();
        // Layout version 3 has more rows than the client's screen places (ten), so the screen is sent a window of them that follows the
        // row to play (RunMapLayout.WindowStart); the nodes keep their ids, and an edge to a row outside the window is left out.
        bool forks = layout.Version >= 3;
        int rowNow = forks ? Math.Max(0, Math.Min(layout.Rows - 1, run.Remix.MapPath.Count - (run.Remix.MapFightNode != 0 ? 1 : 0))) : 0;
        int first = forks ? RunMapLayout.WindowStart(rowNow, layout.Rows) : 0;
        int last = forks ? first + RunMapLayout.MaxRows - 1 : int.MaxValue;
        foreach (RunMapNode node in layout.Nodes)
        {
            if (node.Row < first || node.Row > last) continue;
            // Layout version 2: a visit on the row of a fight is a route (a visit, then the fight); once it is made it is the round's
            // fight, and the coin turns into one. Version 3 has no routes: a visit is a visit, and a fight node is always a fight.
            bool taken = layout.Version == 2 && node.IsVisit && !node.Alone && run.Remix.MapVisits.Contains(node.Id);
            bool route = layout.Version == 2 && node.IsVisit && !node.Alone && !taken;
            RunMapKind kind = taken ? RunMapKind.Fight : node.Kind;
            var proto = new LettuceMapNode {
                NodeId = (uint)node.Id, Row = (uint)(node.Row - first), NodeTypeId = (uint)RunMapScreen.TypeId(kind, route),
                // remix 8.39: a row given back draws the way taken joined to each of its fights (RunEngine.MapEdges).
                ChildNodeIds = engine.MapEdges(run, layout, node).Where(child => layout.ById(child).Row <= last).Select(child => (uint)child).ToList(), NodeState_ = StateOf(states[node.Id]),
            };
            // A fight shows its boss on the coin. Version 3: every fight node of the map is a boss fixed when the run started, so each
            // shows its own (the player picks among them). Before it: the ones beaten and the one the run fights next (later rounds are
            // not drawn yet, and a way not taken is not a fight that was played).
            bool fights = RunMapKinds.IsFight(kind);
            string boss = forks ? (fights ? node.Boss : null)
                : fights && states[node.Id] != RunMapNodeState.Blocked
                    ? node.Round <= run.Defeated.Count ? run.Defeated[node.Round - 1] : node.Round == run.Round ? run.NextBoss : null : null;
            if (boss != null && definition.Boss(boss) is RunBoss against) powers[node.Id] = PowerOf(engine, against);
            string portrait = node.Kind == RunMapKind.Start ? run.Hero : boss != null && definition.Boss(boss) is RunBoss bossRecord ? bossRecord.Hero : null;
            if (portrait != null)
            {
                // The start's coin shows the player's own hero, a fight's the boss it is against (or beat).
                int asset = NativeRunModes.Dbf(portrait);
                if (asset > 0)
                {
                    proto.BossCard = new List<PegasusShared.CardDef> { new PegasusShared.CardDef { Asset = asset } };
                    NativeRunMapProbe.NoteCoin(asset, node.Id, kind);
                }
            }
            else if (!route && RunMapKinds.IsVisit(kind))
            {
                // remix 8.19 coins: a visit with a portrait shows its card (muted; 8.47 again), when it could be loaded; else its borrowed visual.
                int visit = VisitPortrait(kind);
                if (visit > 0)
                {
                    proto.BossCard = new List<PegasusShared.CardDef> { new PegasusShared.CardDef { Asset = visit } };
                    NativeRunMapProbe.NoteCoin(visit, node.Id, kind);
                }
            }
            nodes.Add(proto);
        }
        return new ProtoMap { MapId = 1, BountyId = (uint)bounty.ID, Active = true, MapType = ProtoMap.Type.TYPE_STANDARD, Nodes = nodes };
    }

    private static LettuceMapNode.NodeState StateOf(RunMapNodeState state)
    {
        switch (state)
        {
            case RunMapNodeState.Unlocked: return LettuceMapNode.NodeState.UNLOCKED;
            case RunMapNodeState.Complete: return LettuceMapNode.NodeState.COMPLETE;
            case RunMapNodeState.Blocked: return LettuceMapNode.NodeState.BLOCKED;
            default: return LettuceMapNode.NodeState.LOCKED;
        }
    }

    // The map is opened for the run mode's run: its map is built and the client's map scene asked for (NativeRunMapProbe answers
    // for the server while it is up). False (with the reason logged) when it cannot be: the run then goes on as without the map.
    internal static bool Open(RunDefinition definition, RunEngine engine, RunState run)
    {
        try
        {
            ProtoMap map = Build(definition, engine, run, out string why);
            if (map == null) { log?.LogWarning("RUNMAP no map: " + why); return false; }
            log?.LogInfo("RUNMAP opening the map of " + definition.Id + ": round " + run.Round + ", " + map.Nodes.Count + " nodes, open: "
                + string.Join(",", map.Nodes.Where(n => n.NodeState_ == LettuceMapNode.NodeState.UNLOCKED).Select(n => n.NodeId)));
            NativeRunMapProbe.BeginRun(map);
            return true;
        }
        catch (Exception error)
        {
            log?.LogError("RUNMAP open failed: " + error);
            return false;
        }
    }

    // The client asked for the map again (its own refresh): the map as the run stands now.
    internal static ProtoMap Refresh()
    {
        RunDefinition definition = NativeRunModes.Current;
        RunState run = definition == null ? null : LocalLadder.Profile?.RunOf(definition);
        if (run == null || !run.Remix.Map) return null;
        return Build(definition, NativeRunModes.RunEngineOf(definition), run, out _);
    }

    // A node was chosen on the map screen (a visit: a fight starts through FightChosen).
    internal static bool VisitChosen(uint nodeId)
    {
        RunDefinition definition = NativeRunModes.Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null ? null : profile?.RunOf(definition);
        if (run == null) return false;
        try
        {
            RunEngine engine = NativeRunModes.RunEngineOf(definition);
            RunMapNode node = engine.MapLayout(run).ById((int)nodeId);
            if (node == null || !node.IsVisit || engine.MapState(run, engine.MapLayout(run), node) != RunMapNodeState.Unlocked) { log?.LogWarning("RUNMAP node " + nodeId + " is no open visit"); return false; }
            profile.VisitRunNode(engine, (int)nodeId);
            log?.LogInfo("RUNMAP visit " + node.Kind + " (node " + nodeId + ") of round " + node.Round + ": the run screen shows it");
            return true;
        }
        catch (Exception error)
        {
            log?.LogWarning("RUNMAP visit of node " + nodeId + " refused: " + error.Message);
            return false;
        }
    }

    // A fight node's Play: only the node of the run's next fight, and only when it is open. Layout version 3: any fight node of the
    // row to play (the player picks among them), which is picked now (RunEngine.SelectMapFight, saved) unless it was picked before
    // (a fight the game closed in, or one that did not start).
    internal static bool FightOpen(uint nodeId)
    {
        RunDefinition definition = NativeRunModes.Current;
        LocalProfile profile = LocalLadder.Profile;
        RunState run = definition == null ? null : profile?.RunOf(definition);
        if (run == null) return false;
        RunEngine engine = NativeRunModes.RunEngineOf(definition);
        if (run.Remix.Map && run.Remix.MapVersion >= 3 && run.Remix.MapFightNode != (int)nodeId)
        {
            try
            {
                RunMapLayout layout = engine.MapLayout(run);
                RunMapNode node = layout.ById((int)nodeId);
                if (node == null || !node.IsFight || run.Remix.MapFightNode != 0 || run.Offer != null || run.PendingRewards.Count > 0
                    || engine.MapState(run, layout, node) != RunMapNodeState.Unlocked) return false;
                run = profile.SelectRunFight(engine, (int)nodeId);
                log?.LogInfo("RUNMAP picked " + node.Kind + " node " + nodeId + " of round " + node.Round + ": boss " + node.Boss);
            }
            catch (Exception error)
            {
                log?.LogWarning("RUNMAP fight node " + nodeId + " refused: " + error.Message);
                return false;
            }
        }
        if (!engine.MapFightOpen(run)) return false;
        RunMapNode fight = engine.MapFight(run);
        return fight != null && fight.Id == (int)nodeId;
    }
}
