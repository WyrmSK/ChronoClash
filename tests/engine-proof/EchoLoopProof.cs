using System.Text.Json;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// The Whisperer gives Echo to The Coin, which pays for itself: its AI played it until the turn's action budget ran out.
internal static class EchoLoopProof
{
    private const string Whisperer = "GILA_BOSS_50h", Coin = "CFM_630";

    private static List<string> Deck()
    {
        using var file = JsonDocument.Parse(File.ReadAllText("remix/bosses/monster-hunt-bosses.json"));
        List<string> Find(JsonElement at)
        {
            if (at.ValueKind == JsonValueKind.Array) return at.EnumerateArray().Select(Find).FirstOrDefault(found => found != null);
            if (at.ValueKind != JsonValueKind.Object) return null;
            if (at.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.String && id.GetString() == "the-whisperer" && at.TryGetProperty("deck", out var deck))
                return deck.EnumerateArray().SelectMany(row => Enumerable.Repeat(row.GetProperty("id").GetString(), row.GetProperty("count").GetInt32())).ToList();
            return at.EnumerateObject().Select(row => Find(row.Value)).FirstOrDefault(found => found != null);
        }
        return Find(file.RootElement);
    }

    private static Game Turn(List<string> deck, int mana, params string[] hand)
    {
        var game = new Game(new GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Player1HeroClass = CardClass.WARRIOR,
            Player2HeroCard = Cards.FromId(Whisperer), Player2HeroClass = CardClass.ROGUE, History = false, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), Player2Deck = deck.Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        var boss = game.Player2;
        boss.BaseMana = mana - 1;
        Core2026Proof.Check(game.Process(EndTurnTask.Any(game.Player1)), "the boss's turn");
        foreach (var card in boss.HandZone.ToArray()) boss.SetasideZone.Add(boss.HandZone.Remove(card));
        foreach (string id in hand) Add(boss, id);
        game.AuraUpdate();
        return game;
    }

    private static PlayerTask Play(Controller side, string id) =>
        side.Options().FirstOrDefault(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == id);
    private static bool BotMay(Controller side, string id) =>
        EchoLoopRules.ForBot(side, side.Options()).Any(task => task.PlayerTaskType == PlayerTaskType.PLAY_CARD && task.Source.Card.Id == id);

    [GroupProof("echo-loop")]
    internal static void Run()
    {
        var deck = Deck();
        BossTurns(deck);
        var game = Turn(deck, 4, Coin);
        var boss = game.Player2;
        for (int n = 0; n < 6; n++)
        {
            Core2026Proof.Check(Play(boss, Coin) != null, "whoever plays may always go on: " + n);
            Core2026Proof.Check(BotMay(boss, Coin) == n < EchoLoopRules.Limit, "the AI stops after " + EchoLoopRules.Limit + ": " + n);
            if (n == 3) Core2026Proof.Check(!BotMay(game.Clone().Player2, Coin), "a copy of the game counts on");
            Core2026Proof.Check(game.Process(Play(boss, Coin)), "coin " + n);
        }
        Core2026Proof.Check(game.Process(EndTurnTask.Any(boss)) && game.Process(EndTurnTask.Any(game.Player1)), "a round passes");
        Add(boss, Coin); game.AuraUpdate();
        Core2026Proof.Check(BotMay(boss, Coin), "the next turn starts over");

        // An Echo card that costs mana is not a loop, however often it is played.
        game = Turn(deck, 10, "CS2_075"); boss = game.Player2;
        int paid = 0;
        while (paid < 6 && Play(boss, "CS2_075") is PlayerTask strike)
        {
            Core2026Proof.Check(BotMay(boss, "CS2_075"), "a paid Echo is not stopped: " + paid);
            Core2026Proof.Check(game.Process(strike), "strike"); paid++;
        }
        Core2026Proof.Check(paid > EchoLoopRules.Limit, "it was played more than the limit: " + paid);
    }

    private static void BossTurns(List<string> deck)
    {
        // The real boss AI: a few coins, its other play, and the end of the turn.
        var skills = (SkillCatalog)typeof(DungeonRunBossAiProof).GetMethod("ReadSkills", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static).Invoke(null, null);
        foreach (string other in new[] { "EX1_613", "EX1_044" })
        {
            var game = Turn(deck, 4, Coin, other); var boss = game.Player2;
            var pilot = RunBossPilot.Create(new EncounterSpec { NpcHero = Whisperer, NpcDeck = deck, PlayerBossesDefeated = 1 }, 5, "hard", skills, out var profile);
            int decisions = 0, coins = 0; bool played = false;
            while (game.CurrentPlayer == boss && game.State == State.RUNNING && decisions++ < 40)
            {
                int index = decisions;
                var (task, _) = DungeonRunBossAiProof.DecideBoss(game, pilot, (IGoldenPilotHost)pilot, profile, ref index);
                if (task.PlayerTaskType == PlayerTaskType.PLAY_CARD) { if (task.Source.Card.Id == Coin) coins++; else played |= task.Source.Card.Id == other; }
                Core2026Proof.Check(game.Process(task), "the boss's move");
            }
            Console.WriteLine("  Whisperer with " + other + ": coins=" + coins + " decisions=" + decisions + " played=" + played);
            Core2026Proof.Check(coins <= EchoLoopRules.Limit && played && game.CurrentPlayer != boss, "it stops, plays " + other + " and ends its turn: coins=" + coins + " played=" + played);
        }
    }
}
