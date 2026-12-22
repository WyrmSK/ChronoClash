using System.Collections.Generic;
using System.Linq;

// remix 8.9: the run map. A run played on the map (RunRemixState.Map) goes through it row by row, and the fights are the run's own
// (the boss is the engine's pick), so the map only orders what the run does anyway. The layout is a pure function of the
// definition, the seed and the layout version (RunRemixState.MapVersion), so a saved run keeps only the visits it made
// (RunRemixState.MapVisits) and the map is built again from them. Node ids rise with the row and left to right, and the last
// fight has the highest id.
//
// Version 1 (remix 8.9 to 8.11, kept for the runs saved with it): a start node, then a row for each fight; what the win of a round
// brings to visit (the shop, the lab, an event) sits in the row of the NEXT fight, beside it, and the fight stays open.
//
// Version 2 (remix 8.12): the path only goes forward. There is no start node: row 0 is the first fight. Each row after it is
// the choice of how to meet that round's boss: the plain fight, or a visit (the shop, the lab or an event of what the round before
// brought) and then the fight. Pick one node, and the next ones are the row ahead; a visit node turns into the round's fight once its
// visit is done. The visits of the round before the final boss, which sits alone on the last row, wait on a row of their own.
//
//   row 0: fight 1   row k (1 to rounds-2): fight k+1, or a visit and then it   [row rounds-1: visits only]   last row: final boss
//
// Version 3 (remix 8.13, "forks"): the map is fixed when the run starts, bosses included (RunMapPlan.cs). Two fight rows come first, each
// with two bosses to pick from; then a choice row (two visits of different kinds and an optional fight) and a fight row alternate, down to
// the final boss alone. One node is taken on each row, always moving to the next row; a fight is never skipped. A fight row may offer an
// elite in place of a boss. Nothing morphs: a node is the boss (or the visit) it was drawn as, wherever the player has been. The map has
// more rows than the client's screen places, so the screen is sent a window of ten of them that follows the row to play.
//
// Version 4 (remix 8.13, "paths"): version 3 with a single boss on the first row, and paths that never cross. A node leads only to the
// nodes of the next row that stand beside it (Joins): from the left boss the left visit or the optional fight, from the optional fight
// either boss, from the left visit only the left boss. What is picked decides what can be picked next, so the way through is planned;
// the nodes of the row to play that the way taken cannot reach are passed. Saved runs of version 3 keep their map.
//
// Version 5 (remix 8.17): version 4's map, for a run started once the events were taken out ("newRuns": false in the definition's
// events, RunEngine.EventsOn): it has no event node. A run saved on versions 1 to 4 keeps the events its map shows.
//
// Version 6 (remix 8.19): version 5's map with the visits rotating: each choice row draws from the run's seed which two of the
// visit kinds the run has it offers, and on which side each one goes (RunEngine.MapVisitKinds, the one list of visit kinds). A
// fight row may offer an enhanced boss (RunMapKind.Enhanced, RunMapRules.EnhancedChance). Saved runs of versions 1 to 5 keep their map.
//
// Version 7 (remix 8.39): version 6's map, and the optional fight is left off the choice rows when the definition's map rules say so
// ("optionalFights": false, RunEngine.OptionalFightsOn; the remix does): a choice row is then its two visits alone, and two rows of
// at most two nodes join every node to every node (two straight lanes would decide the whole way at the first pick). Saved runs of
// versions 1 to 6 keep their map, optional fights included.
//
// Version 8 (remix 8.53): version 7's map, with no elites when the definition's map rules say so ("elites": false; the remix does),
// and with the run's enhanced bosses drawn by count ("enhancedMin" to "enhancedMax" on the whole map) in place of a chance per row.
// Saved runs of versions 1 to 7 keep their map, elites included.
//
// Version 9 (remix 8.56): version 8's map, its choice rows drawn among the visits the definition's map rules name ("visits"; the remix's
// are the shop, the library, the lab and the smithy). Saved runs of versions 1 to 8 keep their map and its campfire, tavern and
// black market, which still open.
//
// Version 11 (remix 9.3): version 10's map with a training row between the first two fights, when the definition has the block
// ("training", RunTrainingOptions): one node alone, where the run may take one of three special Hero Powers of its class
// (RunEngine.TrainingOn). Saved runs of versions 1 to 10 keep their map.
//
// remix 8.39, layouts 4 and up (saved runs too, it only adds edges): a node never leads into a fight row only through an elite or an
// enhanced boss. A node whose edges into a fight row all reach such a boss also leads to the row's nearest plain boss
// (BuildForks), so the plain fight is always a way forward.
//
// The client's map screen (LettuceMapDisplay) bounds what a map can be (layouts 1 and 2; layout 3 gets a window, see WindowStart): its prefab has ten rows with a place of their own (the
// rows after the tenth are drawn on top of it), it centres a single coin in the first two rows and the last one (the other coins
// of those rows stay on top of each other: NativeRunMapProbe spreads them), and it spreads the coins of the other rows side by
// side, left to right in the order of the message. So a map has at most MaxRows rows and the nodes of a row are listed left to
// right, the plain fight in the middle. A coin has four lines, so a node has at most four edges. Edges go only to the next row:
// version 2 joins every node to every node of the next row (any of them can be picked), version 1 as described in Build.
// A new kind goes at the end (the client's node type ids follow the value, RunMapScreen.TypeId). A kind that is no fight (RunMapKinds)
// is a visit: register it in RunEngine.MapVisitKinds and give it a coin in RunMapScreen.Coins.
// remix 8.19: Smithy and Camp, visits of the shop offer of their own (RunEngineSmithy.cs); Market, Library, Tavern and Sanctuary,
// the places (RunPlaces.cs), visits of the run's store. Only a run started with them has them.
// remix 9.3: Training, a visit with a row of its own (version 11); no choice row ever draws it.
public enum RunMapKind { Start, Fight, FinalBoss, Shop, Lab, Event, Elite, Optional, Enhanced, Smithy, Camp, Market, Library, Tavern, Sanctuary, Training }

public enum RunMapNodeState { Locked, Unlocked, Complete, Blocked }

// What a kind of node is: a fight (played on the board), one that counts as its round, or a visit (every kind that is neither a
// fight nor the start: an offer opened on the run screen, RunEngine.MapVisitKinds).
public static class RunMapKinds
{
    public static bool IsFight(RunMapKind kind) => kind == RunMapKind.Fight || kind == RunMapKind.FinalBoss || kind == RunMapKind.Elite
        || kind == RunMapKind.Optional || kind == RunMapKind.Enhanced;

    // A fight that counts as its round (the optional one does not).
    public static bool IsRoundFight(RunMapKind kind) => IsFight(kind) && kind != RunMapKind.Optional;

    public static bool IsVisit(RunMapKind kind) => kind != RunMapKind.Start && !IsFight(kind);
}

public sealed class RunMapNode
{
    public int Id, Row;
    public RunMapKind Kind;
    // Version 1: the round of a fight node, or the round a visit node comes after; 0 for the start. Version 2: the round of the
    // fight a node leads to (a visit node: the fight it comes before).
    public int Round;
    // Version 2: a visit on a row of its own, its fight on the row ahead (the visits before the final boss); the others are a way
    // to the fight of their own row.
    public bool Alone;
    public List<int> Children = new List<int>();

    // Version 3: the boss the node is (its fight nodes only; the plan of the run draws it, RunMapPlan.cs).
    public string Boss;

    public bool IsFight => RunMapKinds.IsFight(Kind);
    // A fight that counts as its round (the optional one does not).
    public bool IsRoundFight => RunMapKinds.IsRoundFight(Kind);
    public bool IsVisit => RunMapKinds.IsVisit(Kind);
    // remix 8.19: a place (RunPlaces.cs), a visit of the run's store.
    public static bool IsPlace(RunMapKind kind) => kind >= RunMapKind.Market && kind <= RunMapKind.Sanctuary;
}

public sealed class RunMapSlot
{
    public RunMapKind Kind;
    // A fight's boss (RunBoss.Id); null for a visit, and for the shape alone (RunMapLayout.Shape).
    public string Boss;
}

public sealed class RunMapRowPlan
{
    // The round of the fight a row is, or of the fight a choice row comes before.
    public int Round;
    public bool Choice;
    public List<RunMapSlot> Slots = new List<RunMapSlot>();
}

public sealed class RunMapLayout
{
    public IReadOnlyList<RunMapNode> Nodes;

    public int Rows => Nodes.Count == 0 ? 0 : Nodes.Max(n => n.Row) + 1;

    public RunMapNode ById(int id) => Nodes.FirstOrDefault(n => n.Id == id);

    public RunMapNode Fight(int round) => Nodes.FirstOrDefault(n => n.IsFight && n.Round == round);

    // The layout version this was built with (RunRemixState.MapVersion; 0 is read as 1).
    public int Version;

    // Version 1: the visits that come after the fight of `round` (none: that round brings nothing to visit).
    public List<RunMapNode> VisitsAfter(int round) => Nodes.Where(n => n.IsVisit && n.Round == round).ToList();

    // Version 2: the visits that lead to the fight of `round` (none: that round brings nothing to visit before it).
    public List<RunMapNode> VisitsBefore(int round) => Nodes.Where(n => n.IsVisit && n.Round == round).ToList();

    // The most rows a map can have (the client's prefab places ten), and how many rounds fit: the start, a row for each fight and
    // one more row for the visits of the round before the last.
    public const int MaxRows = 10;

    // The newest layout version, the one a new run is started with.
    public const int CurrentVersion = 11;

    // The first layout whose runs get no events when the definition takes them out of new runs (RunEngine.EventsOn).
    public const int NoEventsVersion = 5;

    // The first layout whose choice rows draw their visits (RunEngine.ChoiceKinds) and whose fight rows may hold an enhanced boss.
    public const int RotationVersion = 6;

    // The first layout whose choice rows may have no optional fight (RunMapRules.OptionalFights) and whose rows of at most two nodes
    // join every node of the next.
    public const int OptionalOffVersion = 7;

    // The first layout whose fight rows may have no elite (RunMapRules.Elites) and whose run draws how many enhanced bosses it has
    // (RunMapRules.EnhancedMax).
    public const int ElitesOffVersion = 8;

    // The first layout whose choice rows draw only the visits the map rules name (RunMapRules.Visits).
    public const int VisitsVersion = 9;

    // The first layout whose map never holds two bosses of the same power (RunMapRules.SamePower).
    public const int PowersVersion = 10;

    // The first layout with a training row before the second fight (RunEngine.TrainingOn), and the round of the fight it comes before.
    public const int TrainingVersion = 11, TrainingRound = 2;

    // Version 1 needs the start, a row for each fight and one for the visits before the last; version 2 has no start. Version 3 has
    // no limit of its own: the client shows ten rows at a time (RunMapWindow) however long the map is.
    public static bool Fits(int rounds, int version = 1) => version >= 3 ? rounds >= 1 && rounds <= MaxRounds3 : rounds >= 1 && rounds + (version >= 2 ? 1 : 2) <= MaxRows;

    // The most rounds of a version 3 map (its ids stay under the 1000 the save checks).
    public const int MaxRounds3 = 40;

    // `rounds`: how many fights the run has. visits(round) says what the win of that round brings to visit (never asked for the last).
    // `version`: the layout (0 is read as 1, a run saved before versions). Version 3 built here has no bosses (the engine's plan puts them).
    public static RunMapLayout Build(int rounds, System.Func<int, IReadOnlyList<RunMapKind>> visits, int version = 1)
    {
        if (version == 0) version = 1;
        if (version > CurrentVersion) throw new System.ArgumentOutOfRangeException(nameof(version));
        if (!Fits(rounds, version)) throw new System.ArgumentOutOfRangeException(nameof(rounds), "a map holds at most " + (version >= 3 ? MaxRounds3 : MaxRows - (version >= 2 ? 1 : 2)) + " rounds");
        RunMapLayout layout = version >= 3 ? BuildForks(Shape(rounds, round => visits(round - 1) ?? new RunMapKind[0], version), version) : version >= 2 ? BuildAhead(rounds, visits) : BuildBeside(rounds, visits);
        layout.Version = version;
        return layout;
    }

    // How many visits a choice row has.
    public const int VisitsPerChoice = 2;

    // The rows of a run of `rounds` fights, bosses not yet drawn. kindsBefore(round) is what leads to the fight of the round (its choice
    // row's visits): at most VisitsPerChoice of them, of different kinds; the optional fight stands between them. `version` 4 has a
    // single boss on the first row (version 3 has two).
    public static List<RunMapRowPlan> Shape(int rounds, System.Func<int, IReadOnlyList<RunMapKind>> kindsBefore, int version = CurrentVersion)
    {
        var rows = new List<RunMapRowPlan>();
        for (int round = 1; round <= rounds; round++)
        {
            bool last = round == rounds;
            // Version 11: the training stands alone on its row (a choice row of one node: nothing to draw, no fight).
            if (version >= TrainingVersion && round == TrainingRound && kindsBefore(round)?.Contains(RunMapKind.Training) == true)
                rows.Add(new RunMapRowPlan { Round = round, Choice = true, Slots = { new RunMapSlot { Kind = RunMapKind.Training } } });
            if (round >= 3)
            {
                var drawn = (kindsBefore(round) ?? new RunMapKind[0]).ToList();
                var kinds = drawn.Where(k => k != RunMapKind.Optional).Distinct().Take(VisitsPerChoice).ToList();
                var choice = new RunMapRowPlan { Round = round, Choice = true };
                foreach (RunMapKind kind in kinds) choice.Slots.Add(new RunMapSlot { Kind = kind });
                // The optional fight stands between the visits; from the rotation version (remix 8.19, the user: "que no siempre la
                // pelea especial esté al medio") where kindsBefore put it, drawn with the visits (RunEngine.ChoiceKinds). From
                // version 7 (remix 8.39) only when kindsBefore names it: a run without optional fights has none.
                if (version < OptionalOffVersion || drawn.Contains(RunMapKind.Optional))
                {
                    int optional = version >= RotationVersion && drawn.Contains(RunMapKind.Optional)
                        ? System.Math.Min(drawn.Where(k => k == RunMapKind.Optional || kinds.Contains(k)).ToList().IndexOf(RunMapKind.Optional), kinds.Count)
                        : System.Math.Min(1, kinds.Count);
                    choice.Slots.Insert(optional, new RunMapSlot { Kind = RunMapKind.Optional });
                }
                rows.Add(choice);
            }
            var fight = new RunMapRowPlan { Round = round };
            if (last) fight.Slots.Add(new RunMapSlot { Kind = RunMapKind.FinalBoss });
            else
            {
                fight.Slots.Add(new RunMapSlot { Kind = RunMapKind.Fight });
                if (round > 1 || version < 4) fight.Slots.Add(new RunMapSlot { Kind = RunMapKind.Fight });
            }
            rows.Add(fight);
        }
        return rows;
    }

    // Version 4: whether node `index` of a row of `count` nodes leads to node `next` of the next row of `nextCount`. Each node is given
    // its share of the width (index/count to (index+1)/count) and leads to the nodes whose share overlaps its own: a single node leads to
    // every node of the next row and every node to a single one, and no two edges ever cross.
    public static bool Joins(int index, int count, int next, int nextCount) =>
        (long)index * nextCount < (long)(next + 1) * count && (long)next * count < (long)(index + 1) * nextCount;

    // Versions 3 and 4: see the header and RunMapPlan. Ids rise with the row and left to right; version 3 joins every node to every node
    // of the next row, version 4 only to the ones beside it (Joins).
    internal static RunMapLayout BuildForks(IReadOnlyList<RunMapRowPlan> plan, int version = CurrentVersion)
    {
        var rows = new List<List<RunMapNode>>();
        int id = 1;
        for (int r = 0; r < plan.Count; r++)
        {
            var row = new List<RunMapNode>();
            foreach (RunMapSlot slot in plan[r].Slots)
                row.Add(new RunMapNode { Id = id++, Row = r, Kind = slot.Kind, Round = plan[r].Round, Boss = slot.Boss });
            rows.Add(row);
        }
        for (int r = 0; r + 1 < rows.Count; r++)
        {
            int count = rows[r].Count, nextCount = rows[r + 1].Count;
            // Version 7: two rows of at most two nodes join every node to every node (remix 8.39, no optional fight: two lanes).
            bool all = version < 4 || version >= OptionalOffVersion && count <= 2 && nextCount <= 2;
            for (int i = 0; i < count; i++)
                for (int j = 0; j < nextCount; j++)
                    if (all || Joins(i, count, j, nextCount)) rows[r][i].Children.Add(rows[r + 1][j].Id);
            if (version >= 4) PlainWayOn(rows[r], rows[r + 1]);
        }
        return new RunMapLayout { Nodes = rows.SelectMany(row => row).ToList(), Version = version };
    }

    // A plain boss: a fight of its round that is neither an elite nor an enhanced boss (the final boss too).
    public static bool IsPlainFight(RunMapKind kind) => kind == RunMapKind.Fight || kind == RunMapKind.FinalBoss;

    // remix 8.39 (live, 8.38: a visit led only to the elite, so the elite was the only way on, and again after the revive): a node whose
    // edges into a fight row reach only elites or enhanced bosses also leads to the row's plain boss nearest to it (by their places in
    // their rows; the left one on a tie). Ids stay in order. A row that is no fight row, or has no plain boss, is left alone.
    private static void PlainWayOn(IReadOnlyList<RunMapNode> here, IReadOnlyList<RunMapNode> next)
    {
        if (next.Count == 0 || !next.All(n => n.IsRoundFight)) return;
        var plain = Enumerable.Range(0, next.Count).Where(j => IsPlainFight(next[j].Kind)).ToList();
        if (plain.Count == 0) return;
        for (int i = 0; i < here.Count; i++)
        {
            RunMapNode node = here[i];
            if (node.Children.Count == 0 || plain.Any(j => node.Children.Contains(next[j].Id))) continue;
            // The centre of node i of `here` against the centre of node j of `next`, both scaled to here.Count * next.Count.
            int nearest = plain.OrderBy(j => System.Math.Abs((2 * i + 1) * next.Count - (2 * j + 1) * here.Count)).ThenBy(j => j).First();
            node.Children.Add(next[nearest].Id);
            node.Children.Sort();
        }
    }

    // Version 4: the nodes the way taken can still reach (every node of the first row while nothing is taken), the node it stands on
    // included. Version 3 reaches every node of the rows ahead.
    public HashSet<int> Reachable(IReadOnlyList<int> path)
    {
        var reach = new HashSet<int>();
        int row = path?.Count ?? 0;
        if (Version < 4 || row == 0)
        {
            foreach (RunMapNode node in Nodes.Where(n => n.Row >= row)) reach.Add(node.Id);
            if (row > 0) reach.Add(path[row - 1]);
            return reach;
        }
        var frontier = new Queue<int>();
        frontier.Enqueue(path[row - 1]);
        reach.Add(path[row - 1]);
        while (frontier.Count > 0)
            foreach (int child in ById(frontier.Dequeue())?.Children ?? new List<int>())
                if (reach.Add(child)) frontier.Enqueue(child);
        return reach;
    }

    // The first row of the ten the client shows when `row` is the one to play: the one before it stays in sight, and the window never
    // runs past the map's ends.
    public static int WindowStart(int row, int rows, int size = MaxRows)
    {
        if (rows <= size) return 0;
        return System.Math.Max(0, System.Math.Min(rows - size, row - 1));
    }

    // Version 2: see the header. visits(round - 1) is what leads to the fight of `round`.
    private static RunMapLayout BuildAhead(int rounds, System.Func<int, IReadOnlyList<RunMapKind>> visits)
    {
        var rows = new List<List<RunMapNode>>();
        RunMapNode Make(RunMapKind kind, int round, bool alone = false) => new RunMapNode { Kind = kind, Round = round, Alone = alone };
        for (int round = 1; round <= rounds; round++)
        {
            bool last = round == rounds;
            RunMapNode fight = Make(last ? RunMapKind.FinalBoss : RunMapKind.Fight, round);
            IReadOnlyList<RunMapKind> kinds = round == 1 ? new RunMapKind[0] : visits(round - 1) ?? new RunMapKind[0];
            if (last)
            {
                // The final boss is alone on the last row; the visits before it have a row of their own.
                if (kinds.Count > 0) rows.Add(kinds.Select(kind => Make(kind, round, alone: true)).ToList());
                rows.Add(new List<RunMapNode> { fight });
            }
            else
            {
                var row = kinds.Select(kind => Make(kind, round)).ToList();
                row.Insert((row.Count + 1) / 2, fight);
                rows.Add(row);
            }
        }
        var nodes = new List<RunMapNode>();
        int id = 1;
        for (int r = 0; r < rows.Count; r++)
            foreach (RunMapNode node in rows[r])
            {
                node.Id = id++;
                node.Row = r;
                nodes.Add(node);
            }
        // Whatever is picked on a row, any node of the next row can be picked after it.
        for (int r = 0; r + 1 < rows.Count; r++)
            foreach (RunMapNode node in rows[r])
                foreach (RunMapNode next in rows[r + 1]) node.Children.Add(next.Id);
        return new RunMapLayout { Nodes = nodes };
    }

    // Version 1: see the header. visits(round) is what the win of `round` brings, beside the fight of the next round.
    private static RunMapLayout BuildBeside(int rounds, System.Func<int, IReadOnlyList<RunMapKind>> visits)
    {
        var nodes = new List<RunMapNode>();
        var rows = new List<List<RunMapNode>>();
        int id = 1;
        RunMapNode Make(RunMapKind kind, int round) => new RunMapNode { Kind = kind, Round = round };
        rows.Add(new List<RunMapNode> { Make(RunMapKind.Start, 0) });
        for (int round = 1; round <= rounds; round++)
        {
            bool last = round == rounds;
            RunMapNode fight = Make(last ? RunMapKind.FinalBoss : RunMapKind.Fight, round);
            IReadOnlyList<RunMapKind> kinds = round == 1 ? new RunMapKind[0] : visits(round - 1) ?? new RunMapKind[0];
            var row = kinds.Select(kind => Make(kind, round - 1)).ToList();
            if (last)
            {
                // The final boss is alone on the last row; what the round before brings waits on a row of its own.
                if (row.Count > 0) rows.Add(row);
                rows.Add(new List<RunMapNode> { fight });
            }
            else
            {
                row.Insert((row.Count + 1) / 2, fight);
                rows.Add(row);
            }
        }
        for (int r = 0; r < rows.Count; r++)
            foreach (RunMapNode node in rows[r])
            {
                node.Id = id++;
                node.Row = r;
                nodes.Add(node);
            }
        for (int r = 0; r + 1 < rows.Count; r++)
        {
            RunMapNode fight = rows[r].FirstOrDefault(n => n.IsFight || n.Kind == RunMapKind.Start);
            RunMapNode nextFight = rows[r + 1].FirstOrDefault(n => n.IsFight);
            if (fight != null) foreach (RunMapNode node in rows[r + 1]) fight.Children.Add(node.Id);
            // A visit leads on to the next fight; when the next row holds only visits (the one before the final boss) to all of them.
            foreach (RunMapNode visit in rows[r].Where(n => n.IsVisit))
                if (nextFight != null) visit.Children.Add(nextFight.Id);
                else foreach (RunMapNode node in rows[r + 1]) visit.Children.Add(node.Id);
        }
        return new RunMapLayout { Nodes = nodes };
    }
}
