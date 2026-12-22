using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Decisions;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 8.80 (the user: "a Titan's power cannot be cancelled, right click should do it"): an ability is taken back, with no trace,
// while it asks which one or whom it hits; once it did something it is not.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-880-ability-cancel")]
    private static void AbilityCancel880()
    {
        int targeted = 0;
        foreach (string id in new[] { "TTN_075", "TTN_092", "TTN_415", "TTN_429", "TTN_721", "TTN_800", "TTN_858", "TTN_903", "TTN_960", "YOG_516",
            "BE_009", "BE_013", "BE_017", "BE_784" })
            for (int pick = 0; pick < OldGodRules.Catalog(id).Length; pick++)
            {
                var game = HistoryFactsProof.Fixture();
                var p = game.CurrentPlayer;
                var body = (Minion)Entity.FromCard(p, Cards.FromId(id), zone: p.BoardZone);
                foreach (var side in new[] { p, p.Opponent }) Entity.FromCard(side, Cards.FromId("CS2_182"), zone: side.BoardZone);
                string what = id + " ability " + pick;
                string State() => string.Join(",", OldGodRules.UsedAbilities(body), body.NumAttacksThisTurn, body.IsExhausted, p.NumOptionsPlayedThisTurn,
                    body[(GameTag)3140], body[(GameTag)3141], body[(GameTag)3142], body[(GameTag)4790], p.HandZone.Count, p.BoardZone.Count, p.Opponent.BoardZone.Count);
                string before = State();
                DecisionAnswer Answer(params int[] picks) { var d = game.GetPendingDecisions().Single(x => x.ControllerId == p.Id); return new DecisionAnswer(d.Id, p.Id, picks); }
                bool Cancel() => game.TryAnswer(Answer(), out _);
                void Taken(string when) => Check(p.Choice == null && !game.Resolution.HasSuspendedEffect && State() == before && OldGodRules.CanActivate(p, body)
                    && p.Options().OfType<ActivateOldGodTask>().Any(t => t.Source == body), what + " " + when + ": " + before + " -> " + State());

                Check(!OldGodRules.CanWithdraw(p) && !Cancel(), what + ": nothing to take back yet");
                Check(game.Process(new ActivateOldGodTask(p, body)) && OldGodRules.CanWithdraw(p) && Cancel(), what + ": taken back while it asks which");
                Taken("after the first question");
                Check(game.Process(new ActivateOldGodTask(p, body)), what + ": used again");
                int option = p.Choice.Choices.FirstOrDefault(c => game.IdEntityDic[c].Card.Id == OldGodRules.Catalog(id)[pick]);
                if (option == 0) continue;
                Check(game.TryAnswer(Answer(option), out string error), what + ": " + error);
                if (p.Choice?.ChoiceType == ChoiceType.TARGET && OldGodRules.CanWithdraw(p))
                {
                    targeted++;
                    Check(Cancel(), what + ": taken back while it asks whom");
                    Taken("after the target question");
                    Check(game.Process(new ActivateOldGodTask(p, body)), what + ": used a third time");
                    option = p.Choice.Choices.First(c => game.IdEntityDic[c].Card.Id == OldGodRules.Catalog(id)[pick]);
                    Check(game.TryAnswer(Answer(option), out error), what + ": " + error);
                }
                for (int guard = 0; guard < 10 && p.Choice != null; guard++) Check(game.TryAnswer(Answer(p.Choice.Choices[0]), out error), what + ": " + error);
                Check(!OldGodRules.CanWithdraw(p) && (OldGodRules.UsedAbilities(body) == 1 << pick || body.Zone != p.BoardZone || body.IsSilenced),
                    what + ": then it is used for good, " + OldGodRules.UsedAbilities(body));
            }
        Check(targeted >= 4, "the target question is taken back too (" + targeted + " abilities)");
        Console.WriteLine("remix 8.80: every ability of 14 Titans and Old Gods is taken back while it asks (" + targeted + " of them at their target)");
    }

#if CLIENT_TRANSPORT
    [GroupProof("remix-880-right-click")]
    private static void RightClick880()
    {
        var packets = new List<object>();
        var match = new NativeMatch((id, message) => packets.Add(message), "mage", "priest", 73);
        match.Start();
        PegasusGame.EntityChoices Asked() => packets.OfType<PegasusGame.EntityChoices>().Last(c => c.PlayerId == match.Game.Player1.PlayerId);
        match.SendChoices(Asked().Id, new List<int>());
        for (int guard = 0; guard < 2000 && match.Game.CurrentPlayer != match.Game.Player1; guard++) { System.Threading.Thread.Sleep(5); match.TickNpc(); }
        var p = match.Game.Player1;
        Check(match.Game.CurrentPlayer == p, "the player's turn");
        var titan = (Minion)Entity.FromCard(p, Cards.FromId("TTN_800"), zone: p.BoardZone);
        Entity.FromCard(p.Opponent, Cards.FromId("CS2_182"), zone: p.Opponent.BoardZone);
        typeof(NativeMatch).GetMethod("SendHumanOptions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(match, null);
        for (int deep = 0; deep < 2; deep++)
        {
            var options = packets.OfType<PegasusGame.AllOptions>().Last();
            int index = options.Options.FindIndex(o => o.MainOption != null && o.MainOption.Id == titan.Id);
            Check(index >= 0, "the Titan's ability is offered");
            match.SendOption(options.Id, index, 0, -1, 0);
            if (deep == 1)
                match.SendChoices(Asked().Id, new List<int> { Asked().Entities.First(e => match.Game.IdEntityDic[e].Card.Id == "TTN_800t2") });
            var open = Asked();
            Check(!match.CancelHumanAbility(open.Id + 1) && match.CancelHumanAbility(open.Id), "the right click takes it back, question " + (deep + 1));
            var chosen = packets.OfType<PegasusGame.EntitiesChosen>().Last();
            Check(chosen.ChooseEntities.Id == open.Id && chosen.ChooseEntities.Entities.Count == 0, "the client closes it with nothing chosen");
            var again = packets.Last() as PegasusGame.AllOptions;
            Check(again != null && again.Id != options.Id && again.Options.Any(o => o.MainOption?.Id == titan.Id), "the Titan can use it again");
            Check(!match.CancelHumanAbility(open.Id), "nothing left to take back");
        }
        Console.WriteLine("remix 8.80: the right click takes a Titan's ability back at both questions");
    }
#endif
}
