#if CLIENT_TRANSPORT
using System.Reflection;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 8.80 (the user: a boss's discounted card showed its full cost): the opponent's card is shown with what was paid for it,
// and on the table it has its own cost again.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-880-boss-cost")]
    private static void BossCost880()
    {
        foreach (int off in new[] { 0, 1, 3, 4 })
        {
            var game = HistoryFactsProof.Fixture();
            var boss = game.Player2;
            while (game.CurrentPlayer != boss) game.Process(EndTurnTask.Any(game.CurrentPlayer));
            boss.BaseMana = 10; boss.UsedMana = 0;
            var card = Entity.FromCard(boss, Cards.FromId("CS2_182"), zone: boss.HandZone);
            if (off > 0) SabberStoneCore.Enchants.Effects.ReduceCost(off).ApplyTo(card);
            PegasusGame.PowerHistory sent = null;
            var match = new NativeMatch((id, message) => sent = message as PegasusGame.PowerHistory ?? sent);
            typeof(NativeMatch).GetProperty("Game").SetValue(match, game);
            void Send(object entries) => typeof(NativeMatch).GetMethod("SendHistory", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(match, new[] { entries });
            Send(game.PowerHistory.Full);
            Check(game.Process(PlayCardTask.Any(boss, card)), "the boss plays it");
            Send(game.PowerHistory.Last);
            int at = sent.List.FindIndex(e => e.HasShowEntity && e.ShowEntity.Entity == card.Id);
            int Cost(PegasusGame.PowerHistoryEntity e) => e.Tags.Single(t => t.Name == (int)GameTag.COST).Value;
            Check(at >= 0 && Cost(sent.List[at].ShowEntity) == 4 - off, "with " + off + " less it shows " + (4 - off) + ", not " + (at < 0 ? "nothing" : Cost(sent.List[at].ShowEntity).ToString()));
            int now = Cost(sent.List[at].ShowEntity);
            foreach (var e in sent.List.Skip(at + 1))
                if (e.HasTagChange && e.TagChange.Entity == card.Id && e.TagChange.Tag == (int)GameTag.COST) now = e.TagChange.Value;
                else if (e.HasShowEntity && e.ShowEntity.Entity == card.Id) now = Cost(e.ShowEntity);
            Check(now == card.Cost, "on the table the client has its cost, " + card.Cost + ", not " + now);
        }
        Console.WriteLine("remix 8.80: the boss's card shows what it paid");
    }
}
#endif
