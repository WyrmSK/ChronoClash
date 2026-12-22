using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 8.63 (the user: Dreamplanner Zephrys picked its tour by itself): a card that says Discover or Choose asks the player.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-863-choices")]
    private static void ChoicesProof() { Choices863(); Console.WriteLine("PASS remix 8.63: the cards that chose for the player ask"); }
    [GroupProof("remix-863-discovers")]
    private static void DiscoversProof() { Discovers863(); }

    private static readonly string[] Filler863 = { "CS2_029", "CS2_024", "EX1_238", "CS2_182", "CS2_172", "EX1_295", "EX1_506", "CS2_106", "EX1_556", "EX1_610" };

    // A game where every Discover has something to show: both hands and decks hold spells, minions, a weapon and Secrets.
    private static Game Stage863()
    {
        var game = New();
        foreach (var side in new[] { game.Player1, game.Player2 })
        {
            foreach (string id in Filler863.Take(4)) Add(side, id);
            foreach (string id in Filler863) Entity.FromCard(side, Cards.FromId(id), zone: side.DeckZone);
        }
        Mine(game, Yeti);
        Theirs(game, Yeti);
        game.Player1.UsedMana = 0;
        return game;
    }

    // The cards offered now; picks the given one (the first without one) and returns the offer.
    private static string[] Picked863(Game game, string pick = null)
    {
        var choice = game.Player1.Choice;
        Check(choice != null, "863: the player is asked" + (pick == null ? "" : " for " + pick));
        var offer = choice.Choices.Select(id => game.IdEntityDic[id]).ToArray();
        var chosen = pick == null ? offer[0] : offer.First(card => card.Card.Id == pick);
        Check(game.Process(ChooseTask.Pick(game.Player1, chosen.Id)), "863: the choice is made");
        return offer.Select(card => card.Card.Id).ToArray();
    }

    private static Game Played863(string id)
    {
        var game = Stage863();
        Play(game, game.Player1, id, null);
        return game;
    }

    private static void Choices863()
    {
        foreach (string tour in new[] { "WORK_027t1", "WORK_027t2", "WORK_027t3" })
        {
            var trip = Played863("WORK_027");
            int held = trip.Player1.HandZone.Count;
            Check(Picked863(trip, tour).SequenceEqual(new[] { "WORK_027t1", "WORK_027t2", "WORK_027t3" }), "863: Zephrys shows the three tours");
            var got = trip.Player1.HandZone.Skip(held).Select(c => c.Card).ToArray();
            Check(got.Length == 2 && trip.Player1.Choice == null, "863: " + tour + " gives two cards");
            Console.WriteLine("  " + tour + ": " + string.Join(" / ", got.Select(c => c.Name + " (" + c.Cost + ")")));
            if (tour == "WORK_027t2") Check(got.All(c => c.Cost >= 7), "863: the Extravagant Tour spends a lot of Mana");
        }

        var marin = Played863("VAC_702");
        int deck = marin.Player1.DeckZone.Count;
        Check(Picked863(marin, "VAC_702t3").Length == 4 && marin.Player1.HandZone.Any(c => c.Card.Id == "VAC_702t3"), "863: Marin shows four treasures and gives the one picked");
        Check(marin.Player1.DeckZone.Count == deck + 3 && marin.Player1.DeckZone.All(c => c.Card.Id != "VAC_702t3"), "863: the other three go into the deck");

        var vendor = Played863("VAC_959");
        string amulet = Picked863(vendor)[0];
        Check(vendor.Player1.HandZone.Any(c => c.Card.Id == amulet), "863: Griftah gives the Amulet picked");

        var yoink = Played863("BAR_323");
        string power = Picked863(yoink)[0];
        Check(yoink.Player1.Hero.HeroPower.Card.Id == power && yoink.Player1.Hero.HeroPower.Cost == 0, "863: Yoink! gives the Hero Power picked");

        foreach (var (pick, kept) in new[] { ("TSC_032t", "ONY_019e"), ("TSC_032t2", "TSC_032e3") })
        {
            var okani = Played863("TSC_032");
            Check(Picked863(okani, pick).Length == 2 && okani.Player1.AppliedEnchantments.Any(e => e.Card.Id == kept), "863: Okani counters what was picked");
        }

        var duke = Played863("REV_238");
        string given = Picked863(duke)[0], taken = Picked863(duke)[0];
        Check(duke.Player1.HandZone.Any(c => c.Card.Id == taken) && duke.Player2.HandZone.Any(c => c.Card.Id == given) && duke.Player1.Choice == null, "863: Theotar swaps the two picked");

        var snake = Played863("TID_744");
        string locked = Picked863(snake)[0];
        Check(snake.Player2.HandZone.Count(c => c.Cost >= 20) == 1 && snake.Player2.HandZone.Single(c => c.Cost >= 20).Card.Id == locked, "863: the Constrictor locks the card picked");

        var sins = Played863("ETC_085");
        deck = sins.Player1.DeckZone.Count;
        Check(Picked863(sins, null).Length == 3 && sins.Player1.Choice == null, "863: Symphony of Sins offers three Movements");

        var cruncher = Played863("WORK_025");
        Picked863(cruncher, "WORK_025a"); Picked863(cruncher, "WORK_025a"); Picked863(cruncher, "WORK_025b");
        var body = cruncher.Player1.BoardZone.Single(m => m.Card.Id == "WORK_025");
        Check(body.AttackDamage == body.Card.ATK + 4 && body.Health == body.Card.Health + 2 && cruncher.Player1.Choice == null, "863: the Cruncher chooses three times");

        foreach (var (path, wait) in new[] { ("SW_079t", 1), ("SW_079t3", 5) })
        {
            var flight = Played863("SW_079");
            Picked863(flight, path);
            Check(flight.Player1.BoardZone.Single(m => m.Card.Id == "SW_079").IsDormant, "863: Dungar flies the path picked");
            var marker = flight.Player1.AppliedEnchantments.Single(e => e.Card.Id.StartsWith("SW_079e"));
            var counted = new List<int>();
            for (int turn = 0; turn < 2 * wait; turn++) Check(flight.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(flight.CurrentPlayer)), "863: the turn ends");
            foreach (var entry in flight.PowerHistory.Full)
                if (entry is SabberStoneCore.Kettle.PowerHistoryTagChange t && t.EntityId == marker.Id && t.Tag == GameTag.SCORE_VALUE_2 && t.Value > 0) counted.Add(t.Value);
            Check(counted.SequenceEqual(Enumerable.Range(1, wait)) && !flight.Player1.BoardZone.Single(m => m.Card.Id == "SW_079").IsDormant,
                "863: his counter goes up each turn until he lands (" + string.Join(",", counted) + ")");
        }

        var belt = Played863("RLK_569");
        Picked863(belt); Picked863(belt);
        Check(belt.Player1.HandZone.Any(c => c.Card.Id.StartsWith("RLK_570t")) && belt.Player1.Choice == null, "863: Potion Belt asks twice");

        var pocket = Played863("GDB_133");
        var seen = new HashSet<string>();
        bool twice = false;
        for (int i = 0; i < 12 && pocket.Player1.Choice != null; i++) foreach (string id in Picked863(pocket)) twice |= !seen.Add(id);
        Check(pocket.Player1.Choice == null && (twice || pocket.Player1.HandZone.IsFull), "863: Pocket Dimension repeats until a spell comes back");

        var weight = Played863("DMF_075");
        Check(Picked863(weight).SequenceEqual(new[] { "DMF_075a", "DMF_075a2" }), "863: Guess the Weight asks for the guess");

        var pilgrim = Played863("ULD_236");
        Picked863(pilgrim);
        Check(pilgrim.Player1.Choice == null, "863: the Pilgrim casts the spell picked");

        // The choice also works in a copy of the game and after a save.
        var copy = Game.LoadSnapshot(Played863("VAC_702").SaveSnapshot());
        Check(copy.Player1.Choice != null && copy.Player1.Choice.Choices.Count == 4, "863: the choice survives a save");
    }

    private static string Plain863(Card card) => Regex.Replace(Regex.Replace(card.Text ?? "", @"<[^>]*>|\[x\]", ""), @"[\s_]+", " ").Trim();

    // Every card whose Battlecry or spell opens with a Discover offers one.
    private static void Discovers863()
    {
        var silent = new List<string>();
        int count = 0;
        foreach (var card in Cards.All.Where(c => c.Collectible && c.Implemented && c.Type is CardType.MINION or CardType.SPELL or CardType.WEAPON
            && c.Id != "ETC_074" // Mixtape: the opponent has played nothing here.
            && Regex.IsMatch(Plain863(c), @"^((Rush|Taunt|Lifesteal|Tradeable|Twinspell|Stealth|Divine Shield|Elusive|Miniaturize)[.,]? )*(Battlecry: )?(Discover|Secretly Discover)\b")).OrderBy(c => c.Id, StringComparer.Ordinal))
        {
            count++;
            try
            {
                var game = Stage863();
                // A graveyard to look into, a spell cast before, and one Mana Crystal short of Omega Assembly's bonus.
                foreach (string dead in new[] { "EX1_534", "NEW1_023" }) Kill(game, Mine(game, dead));
                foreach (var left in game.Player1.BoardZone.Where(m => m.Card.Id != Yeti).ToArray()) Kill(game, left);
                Play(game, game.Player1, "GAME_005");
                game.Player1.UsedMana = 0;
                game.Player1.BaseMana = 9;
                var held = Add(game.Player1, card.Id);
                held.Cost = 0;
                var play = game.Player1.Options().OfType<PlayCardTask>().FirstOrDefault(t => t.Source == held);
                if (play == null) { silent.Add(card.Id + " " + card.Name + " (cannot be played)"); continue; }
                game.Process(play);
                if (game.Player1.Choice == null) silent.Add(card.Id + " " + card.Name + ": " + Plain863(card));
            }
            catch (Exception error) { silent.Add(card.Id + " " + card.Name + " THROWS " + error.Message); }
        }
        foreach (string line in silent) Console.WriteLine("  no Discover: " + line);
        Console.WriteLine("  " + count + " cards open with a Discover, " + silent.Count + " offer nothing");
        Check(silent.Count == 0, "863: every Discover asks (" + silent.Count + ")");
    }
}
