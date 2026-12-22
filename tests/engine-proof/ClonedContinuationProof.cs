using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// run-sim seed 1133 (remix, 12/12): a card script may hand a choice a continuation that captured the game, the source or
// other entities when it was built (Seafloor Savior's Dredge: "if it's a minion, give it this minion's stats"). A cloned
// game shares that continuation, so the AI's search resolving the choice in its copy buffed the copy's card with the real
// game's enchantment: the real game then held an enchantment on a minion of the search's game, and its next snapshot
// failed (and the Game copy of a fair view threw KeyNotFound). A continuation resolved in a clone works on the clone.
internal static class ClonedContinuationProof
{
    [GroupProof("cloned-continuation")]
    internal static void Run()
    {
        foreach (string dredger in new[] { "TSC_083", "TSC_942" })
        {
            var game = ImbueProof.Make(CardClass.PALADIN);
            var p = game.Player1;
            // Dredge looks at the bottom three cards: make them all Chillwind Yetis (no others below).
            foreach (var card in p.DeckZone.ToArray()) p.DeckZone.Remove(card);
            for (int i = 0; i < 3; i++) Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.DeckZone);
            var source = Core2026Proof.Add(p, dredger);
            Core2026Proof.PlayEntity(game, p, source);
            Core2026Proof.Check(p.Choice != null, dredger + ": the Dredge choice is open");
            int enchantments = game.IdEntityDic.Values.Count(e => e is Enchantment);

            // The search resolves the choice in a copy; the real game must not change.
            var copy = game.CloneExact(history: true);
            Core2026Proof.Check(copy.Process(ChooseTask.Pick(copy.Player1, copy.Player1.Choice.Choices[0])), dredger + ": the copy takes the pick");
            var buffed = copy.Player1.DeckZone.Last();
            Core2026Proof.Check(buffed.Game == copy && buffed.AppliedEnchantments?.Count > 0, dredger + ": the copy's dredged card is buffed in the copy");
            Core2026Proof.Check(buffed.AppliedEnchantments.All(e => e.Game == copy && e.Creator.Game == copy), dredger + ": the copy's buff belongs to the copy");
            Core2026Proof.Check(game.IdEntityDic.Values.Count(e => e is Enchantment) == enchantments, dredger + ": the real game gained no enchantment");
            Core2026Proof.Check(game.IdEntityDic.Values.All(e => e.Game == game), dredger + ": the real game holds only its own entities");
            Game.LoadSnapshot(game.SaveSnapshot());

            // The real game resolves its own choice as before.
            Core2026Proof.Check(game.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), dredger + ": the real game takes the pick");
            Core2026Proof.Check(p.DeckZone.Last().AppliedEnchantments?.Count > 0, dredger + ": the real game's dredged card is buffed");
            Game.LoadSnapshot(game.SaveSnapshot());
        }
        Console.WriteLine("PASS cloned continuation: a Dredge choice resolved in a copy of the game buffs the copy's card, never the real game");
    }
}
