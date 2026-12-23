using System;
using System.Collections.Generic;
using System.Linq;

// remix 8.9: the run map's rules (RunMap.cs). A run started with MapRuns on keeps RunRemixState.Map: after each win the shop,
// the lab and the event of that round are not offered; they wait on the map, in the row of the next fight, and the player picks
// one (VisitMapNode) or none: it opens as the same offer the run would have shown (RunRewardKind.Shop/Lab/Event). The fight is
// open meanwhile (layout version 1) or is the other choice of the row (version 2, remix 8.12: a visit taken turns into the
// round's fight) and, once it is won, the nodes left are passed. The loot and the treasures a win brings are offered as always.
// A run without the flag plays exactly as before.

// remix 8.19: a kind of visit the map can offer (RunEngine.MapVisitKinds): its node kind, the reward it opens when it is visited
// (RunEngine.VisitMapNode puts it first among the run's pending rewards) and whether a run has it at all.
public sealed class RunMapVisitKind
{
    public readonly RunMapKind Kind;
    public readonly RunRewardKind Opens;
    public readonly Func<RunEngine, RunState, bool> Has;

    public RunMapVisitKind(RunMapKind kind, RunRewardKind opens, Func<RunEngine, RunState, bool> has)
    {
        if (!RunMapKinds.IsVisit(kind)) throw new ArgumentException(kind + " is not a visit kind.", nameof(kind));
        Kind = kind;
        Opens = opens;
        Has = has ?? throw new ArgumentNullException(nameof(has));
    }
}

public sealed partial class RunEngine
{
    // remix 8.19: THE VISIT KINDS OF THE MAP, one line each: the kind (a RunMapKind value), the reward a visit opens and whether the run
    // has it. A choice row of layout 6 and up offers two of the ones the run has (layout 9: that the map rules name), drawn from its seed (ChoiceKinds). A new kind: add
    // its RunMapKind value, a line here and its coin (RunMapScreen.Coins). The order here never decides a side.
    public static readonly IReadOnlyList<RunMapVisitKind> MapVisitKinds = new[] {
        new RunMapVisitKind(RunMapKind.Shop, RunRewardKind.Shop, (engine, state) => engine.Definition.Remix.Shop != null),
        new RunMapVisitKind(RunMapKind.Lab, RunRewardKind.Lab, (engine, state) => engine.Definition.Remix.Lab != null),
        new RunMapVisitKind(RunMapKind.Event, RunRewardKind.Event, (engine, state) => engine.EventsOn(state)),
        // The smithy and the camp: only a run started with them has them (RunRemixState.Smithy, Camp; RunEngineSmithy.cs).
        new RunMapVisitKind(RunMapKind.Smithy, RunRewardKind.Smithy, (engine, state) => state.Remix.Smithy),
        new RunMapVisitKind(RunMapKind.Camp, RunRewardKind.Camp, (engine, state) => state.Remix.Camp),
        // The places (RunPlaces.cs): only a run started with them has them (RunRemixState.Places), each the definition has.
        new RunMapVisitKind(RunMapKind.Market, RunRewardKind.Market, (engine, state) => state.Remix.Places && engine.HasPlace(RunPlaceIds.Market)),
        new RunMapVisitKind(RunMapKind.Library, RunRewardKind.Library, (engine, state) => state.Remix.Places && engine.HasPlace(RunPlaceIds.Library)),
        new RunMapVisitKind(RunMapKind.Tavern, RunRewardKind.Tavern, (engine, state) => state.Remix.Places && engine.HasPlace(RunPlaceIds.Tavern)),
        new RunMapVisitKind(RunMapKind.Sanctuary, RunRewardKind.Sanctuary, (engine, state) => state.Remix.Places && engine.HasPlace(RunPlaceIds.Sanctuary)),
        // remix 9.3: the training (RunTrainingOptions), on a row of its own (RunMapLayout.TrainingRound); ChoiceKinds never draws it.
        new RunMapVisitKind(RunMapKind.Training, RunRewardKind.Training, (engine, state) => engine.TrainingOn(state)),
    };

    // The registered visit kind of a node kind, or null.
    public static RunMapVisitKind MapVisitKind(RunMapKind kind) => MapVisitKinds.FirstOrDefault(v => v.Kind == kind);

    // Set before Start: the new run is played on the map. Never read for a run that exists (its own Remix.Map decides).
    public bool MapRuns { get; set; }

    public bool MapOn(RunState state) => state?.Remix.Map == true;

    // The map of a run: a function of the definition and the seed (RunMapLayout). Throws for a run not played on the map.
    public RunMapLayout MapLayout(RunState state)
    {
        if (!MapOn(state)) throw new InvalidOperationException("The run is not played on the map.");
        if (state.Remix.MapVersion >= 3) return RunMapLayout.BuildForks(MapPlan(state, null), state.Remix.MapVersion);
        return RunMapLayout.Build(Definition.Rounds.Count, round => VisitKinds(state, round), state.Remix.MapVersion);
    }

    // ---- Layout version 3 ("forks", RunMapPlan.cs) ----

    private const long ChoiceDraw = 0x43484F43, RotationDraw = 0x524F5441;

    // The rows of the map with their bosses: a function of the definition and the seed (and the run's Ascension for what its rounds
    // bring to visit). `notes` hears about a round that ran out of bosses.
    private List<RunMapRowPlan> MapPlan(RunState state, Action<string> notes)
    {
        int rounds = Definition.Rounds.Count;
        var rows = RunMapLayout.Shape(rounds, round => ChoiceKinds(state, round), state.Remix.MapVersion);
        var tiers = new Dictionary<int, IReadOnlyList<RunMapBossRef>>();
        RunMapPlan.Draw(rows, rounds, state.Seed, Definition.Remix.Map, round => tiers.TryGetValue(round, out var tier) ? tier : tiers[round] = TierOf(round), notes,
            state.Remix.MapVersion);
        return rows;
    }

    // What the log says about the map's bosses of a run (rounds that borrowed a tier, families that repeat): empty when all went to plan.
    public IReadOnlyList<string> MapNotes(RunState state)
    {
        var notes = new List<string>();
        if (state.Remix.Map && state.Remix.MapVersion >= 3) MapPlan(state, notes.Add);
        return notes;
    }

    private IReadOnlyList<RunMapBossRef> TierOf(int round) =>
        Definition.Bosses.Where(b => b.Rounds.Contains(round) && Admission.Bosses.Contains(b.Id))
            .Select(b => new RunMapBossRef { Id = b.Id, Family = b.Family ?? b.Id, Power = Definition.Remix.Map.PowerGroup(b.HeroPower), Weight = Math.Max(1, b.Weight) }).ToList();

    // The two visits of the choice row before the fight of `round`, left to right.
    // Layout 6 and up (remix 8.19): drawn from the run's seed and the row among every visit kind the run has (MapVisitKinds), so which
    // two, and which goes on the left, change from row to row and from run to run.
    // Layouts 3 to 5: what the round before brings, then whatever else the run has (a shop, a lab, an event), two different kinds;
    // with more than two, which two turns with the round so the rows differ (and the shop is always left of the lab).
    private IReadOnlyList<RunMapKind> ChoiceKinds(RunState state, int round)
    {
        // Layout 11: the row before the second fight is the training's, when the run has one.
        if (round == RunMapLayout.TrainingRound) return TrainingOn(state) ? new[] { RunMapKind.Training } : new RunMapKind[0];
        if (state.Remix.MapVersion >= RunMapLayout.RotationVersion)
        {
            IReadOnlyList<RunMapKind> named = state.Remix.MapVersion >= RunMapLayout.VisitsVersion ? Definition.Remix.Map.Visits : null;
            var offered = MapVisitKinds.Where(v => v.Kind != RunMapKind.Training && v.Has(this, state) && (named == null || named.Contains(v.Kind))).Select(v => v.Kind).Distinct().ToList();
            var random = new Random(StableSeed.Derive(state.Seed, round, RotationDraw));
            var row = Take(offered, RunMapLayout.VisitsPerChoice, random).ToList();
            // The optional fight's place among the visits is drawn too (RunMapLayout.Shape puts it there): left, middle or right.
            // remix 8.39: a run without optional fights (OptionalFightsOn) has none, the row is its two visits.
            if (OptionalFightsOn(state)) row.Insert(random.Next(row.Count + 1), RunMapKind.Optional);
            return row;
        }
        var kinds = VisitKinds(state, round - 1).ToList();
        if (kinds.Count < RunMapLayout.VisitsPerChoice)
        {
            // A round that brings fewer than two is made up from what the run has (an event only where one can come up).
            if (Definition.Remix.Shop != null && !kinds.Contains(RunMapKind.Shop)) kinds.Add(RunMapKind.Shop);
            if (Definition.Remix.Lab != null && !kinds.Contains(RunMapKind.Lab)) kinds.Add(RunMapKind.Lab);
            if (EventsOn(state) && !kinds.Contains(RunMapKind.Event)) kinds.Add(RunMapKind.Event);
        }
        if (kinds.Count <= RunMapLayout.VisitsPerChoice) return kinds;
        int start = (int)((uint)StableSeed.Derive(state.Seed, round, ChoiceDraw) % (uint)kinds.Count);
        return Enumerable.Range(0, RunMapLayout.VisitsPerChoice).Select(i => kinds[(start + i) % kinds.Count]).ToList();
    }

    // remix 8.39: whether the run's choice rows have an optional fight. A run started on layout 7 or later has them only when the map
    // rules keep them (RunMapRules.OptionalFights; the remix takes them off); a run saved on an older layout keeps the ones it has.
    public bool OptionalFightsOn(RunState state) =>
        state != null && state.Remix.MapVersion < RunMapLayout.OptionalOffVersion || Definition.Remix.Map.OptionalFights;

    // remix 9.3: whether the run's map has the training row: a run started on layout 11 or later with the definition's "training" block.
    public bool TrainingOn(RunState state) => state != null && state.Remix.MapVersion >= RunMapLayout.TrainingVersion && Definition.Remix.Training != null;

    // The boss the run shows while no node is picked: the first boss of the next fight row the way taken can reach (a row given back,
    // MapRowOpen: any of its round fights; an old plan's hole falls back to the draw).
    private string MapDefaultBoss(RunState state)
    {
        RunMapLayout layout = MapLayout(state);
        int row = state.Remix.MapPath.Count;
        HashSet<int> reach = layout.Reachable(state.Remix.MapPath);
        bool given = state.Remix.MapRowOpen;
        RunMapNode node = layout.Nodes.Where(n => n.Row >= row && n.IsRoundFight && n.Boss != null && (reach.Contains(n.Id) || given && n.Row == row) && !state.Remix.LockedNodes.Contains(n.Id))
            .OrderBy(n => n.Row).ThenBy(n => n.Id).FirstOrDefault();
        return node?.Boss ?? PickBoss(state);
    }

    // remix 8.39: the edges the map screen draws from a node: its own, and while a row is given back (MapRowOpen) the node taken last
    // also leads to every round fight of the row to play, so a fight its edges do not reach shows joined to the way taken.
    public IReadOnlyList<int> MapEdges(RunState state, RunMapLayout layout, RunMapNode node)
    {
        var path = state.Remix.MapPath;
        if (!state.Remix.MapRowOpen || layout.Version < 3 || path.Count == 0 || node.Id != path[path.Count - 1]) return node.Children;
        return node.Children.Concat(layout.Nodes.Where(n => n.Row == path.Count && n.IsRoundFight).Select(n => n.Id)).Distinct().OrderBy(id => id).ToList();
    }

    // Picks a fight node of the row to play (layout version 3): its boss is the fight to play, its row's other nodes are passed.
    public void SelectMapFight(RunState state, int nodeId)
    {
        RequireBetweenFights(state);
        if (!MapOn(state) || state.Remix.MapVersion < 3) throw new InvalidOperationException("The run's map has no fight to pick.");
        RunMapLayout layout = MapLayout(state);
        RunMapNode node = layout.ById(nodeId) ?? throw new InvalidOperationException("No map node " + nodeId);
        if (!node.IsFight) throw new InvalidOperationException("Map node " + nodeId + " is not a fight.");
        if (state.Offer != null || state.PendingRewards.Count > 0) throw new InvalidOperationException("Choose the pending reward before a fight.");
        if (state.Remix.MapFightNode != 0) throw new InvalidOperationException("A fight is picked already: play it.");
        if (MapState(state, layout, node) != RunMapNodeState.Unlocked) throw new InvalidOperationException("Map node " + nodeId + " is not open.");
        string boss = node.Boss ?? PickBoss(state);
        state.Remix.MapPath.Add(nodeId);
        state.Remix.MapFightNode = nodeId;
        state.Remix.MapRowOpen = false;
        // The boss chosen takes the place of the one shown until now (it was added to the fought list when it became the next).
        if (state.BossesFought.Count > 0 && state.BossesFought[state.BossesFought.Count - 1] == state.NextBoss) state.BossesFought[state.BossesFought.Count - 1] = boss;
        else state.BossesFought.Add(boss);
        state.NextBoss = boss;
    }

    // remix 8.37 (the user: an elite can be rematched): a round fight that was not won (a tie, an interrupted fight, a revived defeat)
    // gives its row back. The node is picked no more and every round fight of the row can be picked again, the one just fought and an
    // elite among them; the boss shown is the row's first until one is picked. A row with only that fight to pick (the final boss)
    // plays it again. The optional fight of a choice row stays the fight (its row is the visits'). True when the row was given back.
    // remix 8.39 (live, 8.38: a revive at the elite offered the elite alone, the plain boss was off the way taken): every round fight of
    // the row opens, whether the way taken reaches it or not (RunRemixState.MapRowOpen, until a fight is picked).
    private bool ReopenMapRow(RunState state)
    {
        RunRemixState remix = state.Remix;
        if (!MapOn(state) || remix.MapVersion < 3 || remix.MapFightNode == 0 || state.Status != RunStatus.Active) return false;
        RunMapLayout layout = MapLayout(state);
        RunMapNode fought = layout.ById(remix.MapFightNode);
        if (fought == null || !fought.IsRoundFight) return false;
        string shown = state.NextBoss;
        remix.MapPath.Remove(fought.Id);
        remix.MapFightNode = 0;
        // A save from before 8.37 may hold a fight its revive closed: the row is open again, that one too.
        remix.LockedNodes.Clear();
        remix.MapRowOpen = true;
        bool others = layout.Nodes.Any(n => n.Id != fought.Id && n.IsRoundFight && MapState(state, layout, n) == RunMapNodeState.Unlocked);
        if (!others)
        {
            SelectMapFight(state, fought.Id);
            if (shown != null && state.NextBoss != shown) { state.NextBoss = shown; state.BossesFought[state.BossesFought.Count - 1] = shown; }
            return false;
        }
        state.NextBoss = MapDefaultBoss(state);
        int last = state.BossesFought.Count - 1;
        if (last >= 0 && state.BossesFought[last] == shown) state.BossesFought[last] = state.NextBoss;
        return true;
    }

    // A fight asked for with none picked on the map's third layout (Play pressed with the map unable to open): the first fight of the
    // row to play. True when it picked one. A row with no round's fight (a choice row) has none to start: the map must open.
    public bool EnsureMapFight(RunState state)
    {
        if (!MapOn(state) || state.Remix.MapVersion < 3 || state.Remix.MapFightNode != 0 || state.Status != RunStatus.Active) return false;
        RunMapLayout layout = MapLayout(state);
        RunMapNode fight = layout.Nodes.Where(n => n.Row == state.Remix.MapPath.Count && n.IsRoundFight && MapState(state, layout, n) == RunMapNodeState.Unlocked).OrderBy(n => n.Id).FirstOrDefault()
            ?? throw new InvalidOperationException("The row to play has no fight: pick a node on the map.");
        SelectMapFight(state, fight.Id);
        return true;
    }

    // The fight node the run is playing (picked, not yet won), or null.
    // remix 8.44: the rewards of an elite win are being taken (no fight picked since; the path's last node is the elite).
    internal bool AfterEliteWin(RunState state) =>
        MapOn(state) && state.Remix.MapVersion >= 3 && state.Remix.MapFightNode == 0 && state.Remix.MapPath.Count > 0
        && MapLayout(state).ById(state.Remix.MapPath[state.Remix.MapPath.Count - 1])?.Kind == RunMapKind.Elite;

    // The same of an enhanced boss (the elite of layout 6).
    internal bool AfterEnhancedWin(RunState state) =>
        MapOn(state) && state.Remix.MapVersion >= 3 && state.Remix.MapFightNode == 0 && state.Remix.MapPath.Count > 0
        && MapLayout(state).ById(state.Remix.MapPath[state.Remix.MapPath.Count - 1])?.Kind == RunMapKind.Enhanced;

    public RunMapNode MapFoughtNode(RunState state) =>
        MapOn(state) && state.Remix.MapVersion >= 3 && state.Remix.MapFightNode != 0 ? MapLayout(state).ById(state.Remix.MapFightNode) : null;

    // The gold a win pays at this point of the run (the shop's gold of the round, a node's share of it); 0 without the shop.
    // The treasures an elite pays: one passive, then one active, in place of any its round offers; the other rewards keep their order.
    internal static void EliteTreasures(List<RunRewardKind> rewards)
    {
        int at = rewards.FindIndex(k => k == RunRewardKind.PassiveTreasure || k == RunRewardKind.ActiveTreasure);
        rewards.RemoveAll(k => k == RunRewardKind.PassiveTreasure || k == RunRewardKind.ActiveTreasure);
        if (at < 0 || at > rewards.Count) at = 0;
        rewards.InsertRange(at, new[] { RunRewardKind.PassiveTreasure, RunRewardKind.ActiveTreasure });
    }

    // remix 9.8 (the user: it "gave me 1 legendary and 2 commons... always 3 legendaries"): the round's own relic offer came first and the
    // enhanced boss's after every other reward. Now its pick is the win's one passive offer, where the round's was, or first.
    // remix 9.16 (the user: the elites should also give active treasures): then one active offer, the win's only one.
    internal static void EnhancedRelic(List<RunRewardKind> rewards, bool extra = true)
    {
        rewards.RemoveAll(k => k == RunRewardKind.ActiveTreasure);
        int at = rewards.IndexOf(RunRewardKind.PassiveTreasure);
        rewards.RemoveAll(k => k == RunRewardKind.PassiveTreasure);
        rewards.InsertRange(Math.Max(0, at), extra || at >= 0 ? new[] { RunRewardKind.BossRelic, RunRewardKind.ActiveTreasure } : new[] { RunRewardKind.ActiveTreasure });
    }

    private int FightGold(RunState state, RunMapNode node)
    {
        if (Definition.Remix.Shop == null) return 0;
        int gold = Definition.Remix.Shop.GoldFor(state.BossesDefeated);
        if (node == null) return gold;
        if (node.Kind == RunMapKind.Elite) return gold * Definition.Remix.Map.EliteGoldPercent / 100;
        if (node.Kind == RunMapKind.Optional) return gold * Definition.Remix.Map.OptionalGoldPercent / 100;
        if (node.Kind == RunMapKind.Enhanced) return gold * Definition.Remix.Map.EnhancedGoldPercent / 100;
        return gold;
    }

    // Whether the fight picked on the map (layout 6) is an enhanced boss (RunMapRules: stronger in everything).
    public bool FightingEnhanced(RunState state) => MapFoughtNode(state)?.Kind == RunMapKind.Enhanced;

    // The Health percent the next fight's boss has on top of its own (an enhanced boss's); 0 for any other fight.
    public int BossHealthBonus(RunState state) => state != null && state.Status == RunStatus.Active && FightingEnhanced(state) ? Definition.Remix.Map.EnhancedHealthPercent : 0;

    // How many picks of `kind` the batch of rewards the current offer belongs to holds, for the offer's "(2 of 3)": the starting
    // draft's; an optional fight's own rewards (RunMapRules.OptionalRewards) right after one is won; else the round just won's.
    public int OfferPickTotal(RunState state, RunRewardKind kind)
    {
        if (state == null) return 0;
        if (kind == RunRewardKind.Draft) return Definition.DraftPicks;
        if (AfterOptionalFight(state)) return Definition.Remix.Map.OptionalRewards.Count(k => k == kind);
        if (state.BossesDefeated < 1 || state.BossesDefeated > Definition.Rounds.Count) return 0;
        return Definition.Round(state.BossesDefeated).Rewards.Count(k => k == kind);
    }

    // The relics an enhanced boss's win can pay (RunRewardKind.BossRelic): the admitted bosses' own relics (their "relics"), each
    // once in the definition's boss order, that the engine plays and the run does not hold yet.
    public List<string> BossRelicPool(RunState state) =>
        Definition.Bosses.Where(b => Admission.Bosses.Contains(b.Id))
            .SelectMany(b => Definition.Remix.BossRelics.TryGetValue(b.Id, out var list) ? list : (IEnumerable<string>)new string[0])
            .Distinct().Where(id => Admission.CanPlay(id) && !state.Passives.Contains(id)
                // remix 8.44: with the relic list, only relics of the player's own pool (never a removed one, never another
                // class's relic).
                && (!Definition.Relics.HasRarity || Definition.PassiveTreasuresFor(state.Class).Contains(id))).ToList();

    // The last node taken on the map is an optional fight that was won (its rewards are the ones being offered).
    private bool AfterOptionalFight(RunState state)
    {
        if (!MapOn(state) || state.Remix.MapVersion < 3 || state.Remix.MapFightNode != 0 || state.Remix.MapPath.Count == 0) return false;
        return MapLayout(state).ById(state.Remix.MapPath[state.Remix.MapPath.Count - 1])?.Kind == RunMapKind.Optional;
    }

    // What the win of `round` brings to visit, in the order the run would have offered them: the shop, the lab, an event. An
    // Ascension level that drops a reward drops its node too.
    private IReadOnlyList<RunMapKind> VisitKinds(RunState state, int round)
    {
        var kinds = new List<RunMapKind>();
        IReadOnlyList<RunRewardKind> rewards = Definition.Round(round).Rewards;
        RunAscensionModifiers modifiers = Modifiers(state);
        bool Dropped(RunRewardKind kind) => modifiers.DropRewards.Any(d => d.Key == round && d.Value == kind);
        if (Definition.Remix.Shop != null && rewards.Contains(RunRewardKind.Shop) && !Dropped(RunRewardKind.Shop)) kinds.Add(RunMapKind.Shop);
        if (Definition.Remix.Lab != null && rewards.Contains(RunRewardKind.Lab) && !Dropped(RunRewardKind.Lab)) kinds.Add(RunMapKind.Lab);
        if (EventRolled(state, round)) kinds.Add(RunMapKind.Event);
        return kinds;
    }

    // The visit chosen for the fight of `round` (layout version 2), or null: none yet, or the plain fight.
    private static RunMapNode MapRoute(RunState state, RunMapLayout layout, int round) =>
        layout.VisitsBefore(round).FirstOrDefault(visit => state.Remix.MapVisits.Contains(visit.Id));

    public RunMapNodeState MapState(RunState state, RunMapLayout layout, RunMapNode node) =>
        layout.Version >= 3 ? MapStateForks(state, layout, node) : layout.Version >= 2 ? MapStateAhead(state, layout, node) : MapStateBeside(state, layout, node);

    // Versions 3 and 4: one node is taken on each row, in order. The row to play is open until one is taken (version 3: every node of
    // it; version 4: the ones the node taken last leads to, the others are passed); a fight taken stays open (it is the one to play) until
    // it is won, and the nodes taken before it are complete, the others of their rows passed.
    private RunMapNodeState MapStateForks(RunState state, RunMapLayout layout, RunMapNode node)
    {
        var path = state.Remix.MapPath;
        bool active = state.Status == RunStatus.Active;
        if (path.Contains(node.Id))
            return node.Id == state.Remix.MapFightNode ? active ? RunMapNodeState.Unlocked : RunMapNodeState.Blocked : RunMapNodeState.Complete;
        // remix 8.25: the fight that killed a revived player stayed closed while its row's other fight was played (a save from before
        // 8.37; ReopenMapRow no longer closes one).
        if (state.Remix.LockedNodes.Contains(node.Id)) return RunMapNodeState.Blocked;
        if (node.Row < path.Count) return RunMapNodeState.Blocked;
        // remix 8.39: a row given back (MapRowOpen) opens all its round fights, the ones the way taken does not reach too.
        if (node.Row == path.Count && layout.Version >= 4 && path.Count > 0 && layout.ById(path[path.Count - 1])?.Children.Contains(node.Id) != true
            && !(state.Remix.MapRowOpen && node.IsRoundFight))
            return RunMapNodeState.Blocked;
        return active && node.Row == path.Count && state.Remix.MapFightNode == 0 ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
    }

    // Version 2: a row is the way to meet one round's boss. While it is the round to play, every node of the row is open until one is
    // picked: the plain fight is played, a visit is made (and then turns into the round's fight, the only node open). Once the round is
    // won the node taken is complete and the others passed. The visits before the final boss are a row of their own: one is made,
    // then the final boss opens; they are never the fight (a visit there is not turned into one).
    private RunMapNodeState MapStateAhead(RunState state, RunMapLayout layout, RunMapNode node)
    {
        int won = state.BossesDefeated;
        bool active = state.Status == RunStatus.Active;
        bool current = active && node.Round == won + 1;
        RunMapNode route = MapRoute(state, layout, node.Round);
        if (node.Alone)
        {
            // The row before the final boss: done once the final boss is won, whatever was taken.
            if (route != null && route.Id == node.Id) return RunMapNodeState.Complete;
            if (route != null || won >= node.Round) return RunMapNodeState.Blocked;
            return current ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
        }
        if (node.IsFight)
        {
            // The plain fight of the round.
            if (node.Round <= won) return route == null || node.Kind == RunMapKind.FinalBoss ? RunMapNodeState.Complete : RunMapNodeState.Blocked;
            if (!current) return RunMapNodeState.Locked;
            if (node.Kind == RunMapKind.FinalBoss) return layout.VisitsBefore(node.Round).Any(visit => visit.Alone) && MapRoute(state, layout, node.Round) == null ? RunMapNodeState.Locked : RunMapNodeState.Unlocked;
            return route == null ? RunMapNodeState.Unlocked : RunMapNodeState.Blocked;
        }
        if (route != null && route.Id == node.Id) return node.Round <= won ? RunMapNodeState.Complete : active ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
        if (route != null || node.Round <= won) return RunMapNodeState.Blocked;
        return current ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
    }

    // Version 1: the start is done; a visit comes after the fight of its round and is open until the next fight is won; one per
    // row, or none.
    private RunMapNodeState MapStateBeside(RunState state, RunMapLayout layout, RunMapNode node)
    {
        int won = state.BossesDefeated;
        bool active = state.Status == RunStatus.Active;
        switch (node.Kind)
        {
            case RunMapKind.Start:
                return RunMapNodeState.Complete;
            case RunMapKind.Fight:
            case RunMapKind.FinalBoss:
                if (node.Round <= won) return RunMapNodeState.Complete;
                return active && node.Round == won + 1 ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
            default:
                if (state.Remix.MapVisits.Contains(node.Id)) return RunMapNodeState.Complete;
                if (layout.VisitsAfter(node.Round).Any(sibling => state.Remix.MapVisits.Contains(sibling.Id)) || won > node.Round) return RunMapNodeState.Blocked;
                return active && won == node.Round ? RunMapNodeState.Unlocked : RunMapNodeState.Locked;
        }
    }

    public Dictionary<int, RunMapNodeState> MapStates(RunState state)
    {
        RunMapLayout layout = MapLayout(state);
        return layout.Nodes.ToDictionary(node => node.Id, node => MapState(state, layout, node));
    }

    // The node the run fights next (done or not, locked or not): the fight of the round, or in layout version 2 the visit taken in
    // its place (a visit node turns into the round's fight once it is made).
    public RunMapNode MapFight(RunState state)
    {
        RunMapLayout layout = MapLayout(state);
        if (layout.Version >= 3) return state.Remix.MapFightNode == 0 ? null : layout.ById(state.Remix.MapFightNode);
        int round = Math.Min(state.Round, Definition.Rounds.Count);
        return layout.Version >= 2 && MapRoute(state, layout, round) is RunMapNode route && !route.Alone ? route : layout.Fight(round);
    }

    // The next fight can be started from the map: its node is open (version 1: a visit does not have to be made first).
    public bool MapFightOpen(RunState state)
    {
        if (!MapOn(state) || state.Status != RunStatus.Active || state.Offer != null || state.PendingRewards.Count > 0) return false;
        RunMapLayout layout = MapLayout(state);
        RunMapNode fight = MapFight(state);
        if (layout.Version >= 3) return fight != null;
        return fight != null && fight.Round == state.Round && MapState(state, layout, fight) == RunMapNodeState.Unlocked;
    }

    // Visits a node of the row of the round to play: the offer it stands for opens (a shop or a lab visit on the run's store, or an
    // event) and the node counts as chosen, its row's others as passed.
    public void VisitMapNode(RunState state, int nodeId)
    {
        RequireBetweenFights(state);
        RunMapLayout layout = MapLayout(state);
        RunMapNode node = layout.ById(nodeId) ?? throw new InvalidOperationException("No map node " + nodeId);
        if (!node.IsVisit) throw new InvalidOperationException("Map node " + nodeId + " is not a visit.");
        if (state.Offer != null || state.PendingRewards.Count > 0) throw new InvalidOperationException("Choose the pending reward before a visit.");
        if (state.Remix.MapVisits.Contains(nodeId)) throw new InvalidOperationException("Map node " + nodeId + " was already visited.");
        if (MapState(state, layout, node) != RunMapNodeState.Unlocked) throw new InvalidOperationException("Map node " + nodeId + " is not open.");
        RunMapVisitKind visit = MapVisitKind(node.Kind) ?? throw new InvalidOperationException("Map node " + nodeId + " is a " + node.Kind + ", which no visit kind opens.");
        state.Remix.MapVisits.Add(nodeId);
        if (layout.Version >= 3) state.Remix.MapPath.Add(nodeId);
        state.PendingRewards.Add(visit.Opens);
        Advance(state);
    }
}
