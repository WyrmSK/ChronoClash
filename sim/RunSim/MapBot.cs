using System;
using System.Linq;

// The bot's way through the run map (layout 3): on a fight row it takes the elite (or the enhanced boss) with chance EliteRate when the row has one, else
// a plain boss; on a choice row it takes the optional fight with chance OptionalRate, else a visit (the kinds alternate with the
// row, so the soak sees them all). Each choice is a draw from the run's seed and the row, so a run replays exactly.
namespace RunSim
{
    internal static class MapBot
    {
        private const long BotDraw = 0x4D415042;

        internal static RunMapNode Pick(RunEngine engine, RunState state, SimSettings settings, long seed)
        {
            RunMapLayout layout = engine.MapLayout(state);
            int row = state.Remix.MapPath.Count;
            // Only the nodes the way taken can reach (layout 4 on: a visit leads to the boss on its side only).
            var states = engine.MapStates(state);
            var open = layout.Nodes.Where(n => n.Row == row && states[n.Id] == RunMapNodeState.Unlocked).OrderBy(n => n.Id).ToList();
            if (open.Count == 0) throw new InvalidOperationException("the map has no row " + row);
            var random = new Random(StableSeed.Derive(seed, row, BotDraw));
            double roll = random.NextDouble();
            int turn = random.Next(1000);
            // An enhanced boss (layout 6) is taken as an elite is: a row has one or the other.
            RunMapNode elite = open.FirstOrDefault(n => n.Kind == RunMapKind.Elite || n.Kind == RunMapKind.Enhanced), optional = open.FirstOrDefault(n => n.Kind == RunMapKind.Optional);
            if (elite != null && roll < settings.EliteRate) return elite;
            if (optional != null)
            {
                var visits = open.Where(n => n.IsVisit).ToList();
                if (visits.Count == 0 || roll < settings.OptionalRate) return optional;
                return visits[turn % visits.Count];
            }
            var plain = open.Where(n => n.Kind == RunMapKind.Fight || n.Kind == RunMapKind.FinalBoss).ToList();
            // remix 8.39: a choice row without an optional fight is its visits alone; they alternate as above.
            var visitsOnly = open.Where(n => n.IsVisit).ToList();
            if (plain.Count == 0 && visitsOnly.Count > 0) return visitsOnly[turn % visitsOnly.Count];
            return plain.Count == 0 ? open[0] : plain[turn % plain.Count];
        }
    }
}
