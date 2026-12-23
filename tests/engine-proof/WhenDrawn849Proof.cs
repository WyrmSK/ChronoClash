using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// remix 8.49 (the user: every card that enters from the deck "when drawn" looked odd; run:5192 three Burrowing Mines, run:df15
// an Illusion). Two shared rules of Draw.CompleteDraw:
//   - A when-drawn card drawn by another when-drawn effect resolves after it, in its own TOPDECK TRIGGER block, never nested
//     in the previous card's block (hearthstone.wiki.gg, Casts When Drawn: the replacement draw still casts itself, after).
//   - A Summoned When Drawn minion goes from the hand straight to the board: no SETASIDE row between its draw and its summon.
internal static class WhenDrawn849Proof
{
    private const string Mine = "GVG_056t", Illusion = "EDR_260t";

    [GroupProof("when-drawn-849")]
    internal static void Run()
    {
        MinesChainInTurn();
        IllusionStraightToBoard();
        System.Console.WriteLine("PASS when-drawn 8.49: chained when-drawn cards resolve one after the other, and a Summoned When Drawn minion goes from hand to board");
    }

    private static (Game, Controller) Fixture(params string[] deck)
    {
        var game = ImbueProof.Make(CardClass.WARRIOR);
        var me = game.Player1;
        foreach (var card in me.DeckZone.ToArray()) me.DeckZone.Remove(card);
        foreach (var card in me.HandZone.ToArray()) me.HandZone.Remove(card);
        foreach (string id in deck) Entity.FromCard(me, Cards.FromId(id), zone: me.DeckZone);
        return (game, me);
    }

    // The TOPDECK TRIGGER blocks after `from`, with the depth of open TOPDECK blocks each one starts inside.
    private static List<(int Source, int Nested)> TopdeckBlocks(Game game, int from)
    {
        var result = new List<(int, int)>();
        var open = new Stack<bool>();
        foreach (var entry in game.PowerHistory.Full.Skip(from))
        {
            if (entry is PowerHistoryBlockStart start)
            {
                bool topdeck = start.BlockType == BlockType.TRIGGER && start.TriggerKeyword == (int)GameTag.TOPDECK;
                if (topdeck) result.Add((start.Source, open.Count(o => o)));
                open.Push(topdeck);
            }
            else if (entry is PowerHistoryBlockEnd && open.Count > 0) open.Pop();
        }
        return result;
    }

    private static void MinesChainInTurn()
    {
        var (game, me) = Fixture(Mine, Mine, Mine);
        me.Hero.Armor = 30;
        int from = game.PowerHistory.Full.Count;
        Generic.Draw(me);
        var mines = game.IdEntityDic.Values.Where(e => e != null && e.Card.Id == Mine).ToList();
        Core2026Proof.Check(mines.Count == 3 && mines.All(m => m.Zone?.Type != Zone.HAND && m.Zone?.Type != Zone.DECK) && me.Hero.Armor == 0 && me.Hero.Health >= 29,
            "three Burrowing Mines drawn in a row are all cast (30 damage, then fatigue 1): " + string.Join(",", mines.Select(m => m.Zone?.Type.ToString() ?? "none"))
            + " armor " + me.Hero.Armor + " health " + me.Hero.Health);
        var blocks = TopdeckBlocks(game, from);
        Core2026Proof.Check(blocks.Count == 3 && blocks.Select(b => b.Source).Distinct().Count() == 3 && blocks.All(b => b.Nested == 0),
            "each Burrowing Mine resolves in its own TOPDECK block, none nested in another (" + string.Join(",", blocks.Select(b => b.Source + "@" + b.Nested)) + ")");
        // The second mine's draw happens inside the first mine's block; its own block starts after that block ends.
        var draws = game.PowerHistory.Full.Skip(from).ToList();
        int firstEnd = -1, depth = 0;
        for (int i = 0; i < draws.Count; i++)
        {
            if (draws[i] is PowerHistoryBlockStart s && (depth > 0 || s.BlockType == BlockType.TRIGGER && s.Source == blocks[0].Source)) depth++;
            else if (draws[i] is PowerHistoryBlockEnd && depth > 0 && --depth == 0) { firstEnd = i; break; }
        }
        int second = draws.FindIndex(e => e is PowerHistoryBlockStart s && s.BlockType == BlockType.TRIGGER && s.Source == blocks[1].Source);
        Core2026Proof.Check(firstEnd >= 0 && second > firstEnd, "the second mine's block starts after the first mine's block ends");
    }

    private static void IllusionStraightToBoard()
    {
        var (game, me) = Fixture("CS2_182", Illusion);
        int from = game.PowerHistory.Full.Count;
        var illusion = me.DeckZone.First(c => c.Card.Id == Illusion);
        Generic.Draw(me, illusion);
        Core2026Proof.Check(illusion.Zone == me.BoardZone, "the Illusion is summoned when drawn");
        var zones = game.PowerHistory.Full.Skip(from).OfType<PowerHistoryTagChange>()
            .Where(t => t.EntityId == illusion.Id && t.Tag == GameTag.ZONE).Select(t => (Zone)t.Value).ToList();
        Core2026Proof.Check(!zones.Contains(Zone.SETASIDE) && zones.LastOrDefault() == Zone.PLAY,
            "the Illusion goes from the hand straight to the board, no SETASIDE (" + string.Join(",", zones) + ")");
        var blocks = TopdeckBlocks(game, from);
        int summon = game.PowerHistory.Full.Skip(from).ToList().FindIndex(e => e is PowerHistoryTagChange t && t.EntityId == illusion.Id
            && t.Tag == GameTag.ZONE && t.Value == (int)Zone.PLAY);
        Core2026Proof.Check(blocks.Count >= 1 && blocks[0].Source == illusion.Id && summon >= 0, "its summon is a row of its own TOPDECK block");
        // Its draw (the Illusion draws a card) still happens: the Yeti.
        Core2026Proof.Check(me.HandZone.Any(c => c.Card.Id == "CS2_182"), "the Illusion's draw happened");

        Core2026Proof.Check(TopdeckEffect(game, from, illusion.Id) == 0, "a summoned Illusion plays the FX that takes it to the board");

        // A full board keeps it in the hand, as before, and then without that FX, which left it invisible in the hand (run:7cca).
        (game, me) = Fixture("CS2_182", Illusion);
        for (int i = 0; i < 7; i++) Entity.FromCard(me, Cards.FromId("CS2_182"), zone: me.BoardZone);
        var kept = me.DeckZone.First(c => c.Card.Id == Illusion);
        from = game.PowerHistory.Full.Count;
        Generic.Draw(me, kept);
        Core2026Proof.Check(kept.Zone == me.HandZone && me.HandZone.Count == 2, "with a full board the Illusion stays in the hand and still draws");
        Core2026Proof.Check(TopdeckEffect(game, from, kept.Id) == -1, "an Illusion that stays in the hand plays no FX");

        // Any other when-drawn card keeps its FX: a Burrowing Mine is cast with a full board too.
        (game, me) = Fixture(Mine);
        for (int i = 0; i < 7; i++) Entity.FromCard(me, Cards.FromId("CS2_182"), zone: me.BoardZone);
        var mine = me.DeckZone.First();
        from = game.PowerHistory.Full.Count;
        Generic.Draw(me, mine);
        Core2026Proof.Check(TopdeckEffect(game, from, mine.Id) == 0, "a card cast as it is drawn plays its FX");
    }

    private static int? TopdeckEffect(Game game, int from, int source) => game.PowerHistory.Full.Skip(from).OfType<PowerHistoryBlockStart>()
        .Single(b => b.Source == source && b.BlockType == BlockType.TRIGGER && b.TriggerKeyword == (int)GameTag.TOPDECK).EffectIndex;
}
