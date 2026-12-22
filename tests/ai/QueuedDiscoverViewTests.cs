using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// Archivist Elysiana queues four more Discovers behind the open one. A queued Discover holds its card sets and builds its
// options only when it opens, so its Choices are still null: the fair view's masking read them and threw
// ArgumentNullException ('other'), and the AI fell back to its plain policy for the turn (run-sim, 5 fallbacks).
internal static class QueuedDiscoverViewTests
{
    internal static void Run()
    {
        foreach (int seat in new[] { 1, 2 })
        {
            var game = DriverTests.Fixture(1);
            var player = game.Player1;
            var archivist = Entity.FromCard(player, Cards.FromId("DAL_736"), zone: player.HandZone);
            game.Process(PlayCardTask.Any(player, archivist));
            DriverTests.Check(player.Choice?.NextChoice != null && player.Choice.NextChoice.Choices == null,
                "Archivist Elysiana must leave a queued Discover whose options are not built yet");
            var before = game.SaveSnapshot();
            var view = FairBotState.Create(game, seat, 89, DeckStyle.Tempo);
            DriverTests.Check(view != null, "fair view of a queued Discover");
            DriverTests.Check(before.SequenceEqual(game.SaveSnapshot()), "fair view of a queued Discover changed authority");
        }
        Console.WriteLine("PASS queued Discover: the fair view masks a game whose queued Discover has no options yet, both seats");
    }
}
