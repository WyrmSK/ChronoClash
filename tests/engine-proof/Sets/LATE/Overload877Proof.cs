using System.Text.RegularExpressions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// Remix 8.77 (the user: Guidance showed three spells and its Overload was wrong): two spells and Spirit Path, and one way to Overload.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-877-overload")]
    private static void Overload877()
    {
        // Guidance: two spells and Spirit Path; one spell is free, both cost an Overload of 1.
        foreach (bool both in new[] { false, true })
        {
            var game = Played863("YOP_024");
            var me = game.Player1;
            int held = me.HandZone.Count;
            string[] offer = Picked863(game, both ? "YOP_024t" : null);
            Check(offer.Length == 3 && offer[2] == "YOP_024t" && offer[0] != offer[1] && offer.Take(2).All(id => Cards.FromId(id).Type == CardType.SPELL),
                "877: Guidance shows two spells and Spirit Path (" + string.Join(", ", offer) + ")");
            Check(me.HandZone.Skip(held).Select(c => c.Card.Id).SequenceEqual(offer.Take(both ? 2 : 1)), "877: Guidance gives " + (both ? "both" : "the one picked"));
            Check(me.OverloadOwed == (both ? 1 : 0) && me.OverloadThisGame == (both ? 1 : 0), "877: Guidance Overloads only for both (" + me.OverloadOwed + ")");
        }

        // An effect that Overloads by itself counts as any other: Snowfury Giant costs less. Without it, nobody hears an Overload.
        var cruiser = Stage863();
        var giant = Add(cruiser.Player1, "ICC_090");
        int cost = giant.Cost;
        Play(cruiser, cruiser.Player1, "WW_326", null);
        Console.WriteLine("  Minecart Cruiser: owed " + cruiser.Player1.OverloadOwed + ", game " + cruiser.Player1.OverloadThisGame + ", giant " + cost + " -> " + giant.Cost);
        Check(cruiser.Player1.OverloadOwed == 2 && cruiser.Player1.OverloadThisGame == 2 && giant.Cost == cost - 2, "877: Minecart Cruiser's Overload lowers Snowfury Giant");

        // The number each card Overloads for is the one in its text.
        var wrong = new List<string>();
        int count = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.HasOverload))
        {
            var said = Regex.Match(Plain863(card), @"(?<=^|[.,!:+""\d] ?)Overload:? ?\((\d+)\)");
            if (!said.Success) continue;
            count++;
            // 0: the effect Overloads by itself, in the case its text says.
            if (card.Overload != int.Parse(said.Groups[1].Value) && !(card.Overload == 0 && card.Id is "WW_326" or "SCH_612b" or "MAW_005t")) wrong.Add(card.Id + " " + card.Name + " " + card.Overload + ": " + Plain863(card));
        }
        foreach (string line in wrong) Console.WriteLine("  Overload: " + line);
        Console.WriteLine("  " + count + " cards with an Overload number, " + wrong.Count + " differ from the text");
        Check(count > 50 && wrong.Count == 0, "877: every card Overloads for the number in its text (" + wrong.Count + ")");
        Console.WriteLine("PASS remix 8.77: Guidance, and every Overload counts");
    }
}
