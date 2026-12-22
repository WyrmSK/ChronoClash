using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// Remix 8.91 (the user: Caltrops killed Number Cruncher before its "Choose Thrice" was asked): what happens after a card is played
// waits until its player has answered everything its Battlecry asks, whatever the card. And Forbidden Fruit with both effects.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-891-waiting-play")]
    private static void WaitingPlay891()
    {
        Cruncher891();
        Sweep891();
        Fruit891();
        Console.WriteLine("PASS remix 8.91: after-play effects wait for the player's choices, and Forbidden Fruit counts its Mana for both effects");
    }

    // Caltrops on the opponent's side: after this player plays a minion, 1 damage to it.
    private static Game Caltrops891()
    {
        var game = Stage863();
        new AddEnchantmentTask("GILA_814e", EntityType.CONTROLLER).Process(game, game.Player2, game.Player2.Hero, null);
        return game;
    }

    private static void Cruncher891()
    {
        var game = Caltrops891();
        Play(game, game.Player1, "WORK_025", null);
        for (int pick = 0; pick < 3; pick++)
        {
            var waiting = game.Player1.BoardZone.Single(m => m.Card.Id == "WORK_025");
            Check(Generic.HasWaitingPlay(game.Player1) && waiting.Damage == 0 && waiting.Health == 1 + 2 * pick, "891: Caltrops waits for pick " + (pick + 1) + " of Number Cruncher");
            // A copy made while the choice is open (the AI's, a snapshot's) goes on to the same end.
            if (pick == 1) game = game.CloneExact();
            Picked863(game, "WORK_025b");
        }
        var body = game.Player1.BoardZone.Single(m => m.Card.Id == "WORK_025");
        Check(!Generic.HasWaitingPlay(game.Player1) && body.Damage == 1 && body.Health == 6, "891: Number Cruncher has its Health before Caltrops hits it once (" + body.Health + ")");
        Check(game.Player1.IsComboActive, "891: the play ends after the last pick");

        // A minion that asks nothing is hit at once, as before.
        var plain = Caltrops891();
        Play(plain, plain.Player1, Yeti, null);
        Check(plain.Player1.BoardZone.Count(m => m.Damage == 1) == 1 && !Generic.HasWaitingPlay(plain.Player1), "891: a minion with no choice is hit when played");
    }

    // Every minion with a Battlecry the engine plays: while it asks, Caltrops has not hit; when it stops asking, the play is over.
    private static void Sweep891()
    {
        int asked = 0, waited = 0;
        var wrong = new List<string>();
        foreach (var card in Cards.All.Where(c => c.Implemented && c.Collectible && c.Type == CardType.MINION && c[GameTag.BATTLECRY] == 1 && !c.MustHaveTargetToPlay)
                     .OrderBy(c => c.AssetId))
        {
            var game = Caltrops891();
            int before = Hits();
            int Hits() => game.Player1.BoardZone.Concat(game.Player1.GraveyardZone.OfType<Minion>()).Where(m => m.Card.Id == card.Id).Sum(m => m.Damage);
            IPlayable played = Add(game.Player1, card.Id);
            game.Player1.UsedMana = 0;
            if (!game.Process(PlayCardTask.Any(game.Player1, played, null, 0)) || game.Player1.Choice == null) continue;
            // Rewind is asked once the play is over (RewindRules), after-play effects included.
            if (game.Rewind != null && !Generic.HasWaitingPlay(game.Player1)) continue;
            asked++;
            bool ordinary = Generic.HasWaitingPlay(game.Player1);
            if (ordinary) waited++;
            else if (!game.Resolution.HasSuspendedEffect) wrong.Add(card.Id + " asks and does not wait");
            for (int picks = 0; game.Player1.Choice != null && game.State == State.RUNNING && picks < 40; picks++)
            {
                if (ordinary && Generic.HasWaitingPlay(game.Player1) && Hits() != before) { wrong.Add(card.Id + " is hit while it asks"); break; }
                var asks = game.GetPendingDecisions().First(d => d.Kind != SabberStoneCore.Model.Decisions.DecisionKind.Options);
                bool answered = game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(asks.Id, asks.ControllerId, new[] { game.Player1.Choice.Choices[0] }), out _);
                if (!answered) { wrong.Add(card.Id + ": pick refused"); break; }
            }
            if (game.State == State.RUNNING && game.Player1.Choice == null && (Generic.HasWaitingPlay(game.Player1) || Generic.HasDecisionPlay(game.Player1)))
                wrong.Add(card.Id + " still waits with nothing asked");
        }
        Console.WriteLine("  " + asked + " minions ask when played, " + waited + " with an ordinary choice");
        Check(waited > 50 && wrong.Count == 0, "891: every minion that asks is hit only afterwards: " + string.Join(", ", wrong.Take(20)));
    }

    private static void Fruit891()
    {
        foreach (int mode in new[] { 0, 1, 2 })
        {
            var game = Stage863();
            var p = game.Player1;
            if (mode == 0) Mine(game, "CORE_OG_044");
            var fruit = Add(p, "YOG_529");
            var stone = Add(p, "LOOT_051");
            p.UsedMana = p.BaseMana - 8;
            int left = p.RemainingMana - fruit.Cost;
            Check(game.Process(PlayCardTask.Any(p, fruit, null, 0, mode)), "891: Forbidden Fruit is cast");
            Check(p.Hero.TotalAttackDamage == (mode == 2 ? 0 : left) && p.Hero.Armor == (mode == 1 ? 0 : 2 * left) && p.RemainingMana == 0,
                "891: Forbidden Fruit, " + new[] { "both effects", "Attack", "Armor" }[mode] + ", " + left + " Mana: " + p.Hero.TotalAttackDamage + " Attack, " + p.Hero.Armor + " Armor, " + p.RemainingMana + " left");
            Check(stone.Card.Id == (mode == 1 ? "LOOT_051" : "LOOT_051t1"), "891: its Armor upgrades Lesser Jasper Spellstone (" + stone.Card.Id + ")");
        }
    }
}
