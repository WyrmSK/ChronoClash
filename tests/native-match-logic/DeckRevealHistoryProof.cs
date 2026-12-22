using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.37: "Reveal a spell from your deck" never showed the spell; Dragon's Fury only dealt its damage. The client shows a
// revealed deck card only from a REVEAL_CARD block that names it as its Target and holds its SHOW and then its HIDE back to
// DECK (RevealCardSpellController). Every card that reveals a card it selected from the deck builds that block with the shared
// Generic.RevealCardBlock, and the Jousts go through RevealTask's JOUST block.
internal static class DeckRevealHistoryProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Dragon's Fury reveals the spell, then deals its Cost", DragonsFury),
            ("Dragon's Fury with no spell in the deck reveals nothing and deals nothing", DragonsFuryNoSpell),
            ("Deadly Arsenal reveals the weapon", DeadlyArsenal),
            ("Spiteful Summoner reveals the spell", SpitefulSummoner) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS deck reveals: one REVEAL_CARD block with the card's SHOW and its HIDE back to DECK");
    }

    private static IPlayable Hand(Controller owner, string id) => Entity.FromCard(owner, Cards.FromId(id), zone: owner.HandZone);
    private static IPlayable Deck(Controller owner, string id) => Entity.FromCard(owner, Cards.FromId(id), zone: owner.DeckZone);

    // The REVEAL_CARD blocks after `from`, and the shape of each: Target, its SHOW with REVEALED=1, then its HIDE to DECK.
    private static void CheckReveal(Game game, int from, IPlayable source, IPlayable revealed)
    {
        var history = game.PowerHistory.Full.Skip(from).ToList();
        var blocks = history.OfType<PowerHistoryBlockStart>().Where(block => block.BlockType == BlockType.REVEAL_CARD).ToList();
        Check(blocks.Count == 1, blocks.Count + " REVEAL_CARD blocks, not one");
        Check(blocks[0].Source == source.Id && blocks[0].Target == revealed.Id, "the REVEAL_CARD block does not name the card as its Target");
        var own = TransformFxHistoryProof.Own(game, BlockType.REVEAL_CARD, source.Id, from);
        int show = own.FindIndex(entry => entry is PowerHistoryShowEntity s && s.Entity.Id == revealed.Id
            && s.Entity.Tags.TryGetValue(GameTag.REVEALED, out int value) && value == 1 && s.Entity.Name == revealed.Card.Id);
        int hide = own.FindIndex(entry => entry is PowerHistoryHideEntity h && h.EntityID == revealed.Id && h.Zone == Zone.DECK);
        Check(show >= 0, "the block has no SHOW_ENTITY of the card with REVEALED=1");
        Check(hide > show, "the block has no HIDE_ENTITY back to DECK after the SHOW");
        Check(revealed.Zone?.Type == Zone.DECK, "the revealed card left the deck");
        Check(history.OfType<PowerHistoryShowEntity>().All(s => s.Entity.Id == revealed.Id
            || !(game.IdEntityDic.TryGetValue(s.Entity.Id, out var other) && other.Zone?.Type == Zone.DECK)),
            "another deck card was shown");
    }

    private static void DragonsFury()
    {
        var game = TransformFxHistoryProof.Fixture();
        var fireball = Deck(game.Player1, "CS2_029");
        var target = Entity.FromCard(game.Player2, Cards.FromId("CS2_200"), zone: game.Player2.BoardZone);
        var fury = Hand(game.Player1, "LOOT_172");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, fury)), "play Dragon's Fury");
        CheckReveal(game, from, fury, fireball);
        Check(((Minion)target).Damage == 4, "Boulderfist Ogre took " + ((Minion)target).Damage + " damage, not Fireball's Cost 4");
        int reveal = game.PowerHistory.Full.Skip(from).ToList().FindIndex(entry => entry is PowerHistoryBlockStart b && b.BlockType == BlockType.REVEAL_CARD);
        int damage = game.PowerHistory.Full.Skip(from).ToList().FindIndex(entry => entry is PowerHistoryTagChange t && t.EntityId == target.Id && t.Tag == GameTag.DAMAGE);
        Check(reveal >= 0 && damage > reveal, "the damage comes before the reveal");
    }

    private static void DragonsFuryNoSpell()
    {
        var game = TransformFxHistoryProof.Fixture();
        var target = Entity.FromCard(game.Player2, Cards.FromId("CS2_200"), zone: game.Player2.BoardZone);
        var fury = Hand(game.Player1, "LOOT_172");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, fury)), "play Dragon's Fury");
        Check(!game.PowerHistory.Full.Skip(from).OfType<PowerHistoryBlockStart>().Any(block => block.BlockType == BlockType.REVEAL_CARD),
            "a REVEAL_CARD block with no spell in the deck");
        Check(((Minion)target).Damage == 0, "damage with no spell in the deck");
    }

    private static void DeadlyArsenal()
    {
        var game = TransformFxHistoryProof.Fixture();
        var axe = Deck(game.Player1, "CS2_106");
        var arsenal = Hand(game.Player1, "GIL_537");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, arsenal)), "play Deadly Arsenal");
        CheckReveal(game, from, arsenal, axe);
    }

    private static void SpitefulSummoner()
    {
        var game = TransformFxHistoryProof.Fixture();
        var fireball = Deck(game.Player1, "CS2_029");
        var summoner = Hand(game.Player1, "LOOT_539");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, summoner, zonePosition: 0)), "play Spiteful Summoner");
        CheckReveal(game, from, summoner, fireball);
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
