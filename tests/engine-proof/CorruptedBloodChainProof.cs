using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// run-sim seed 1104 (remix, 12/12): Hakkar's Corrupted Blood (TRL_541t, Casts When Drawn: deal 3 damage to your hero, draw,
// shuffle two copies) leaves the hand as it is drawn and grows the deck by one each time. Bag of Stuffing ("draw cards until
// your hand is full") then never ended: the hand never filled and the deck never emptied, and the chain went on long after
// the hero was dead because a draw has no Death Phase. The AI's search played the Bag and never came back. A when-drawn
// effect does not run once the drawer's hero is dead (the card stays in the hand), and an Immune hero's chain stops after
// Generic.MaxWhenDrawnDepth nested links.
internal static class CorruptedBloodChainProof
{
    [GroupProof("corrupted-blood-chain")]
    internal static void Run()
    {
        // One draw into a deck of Corrupted Blood: ten links take the hero from 30 to 0; the eleventh stays in the hand.
        var (game, me) = Fixture(40, immune: false);
        Generic.Draw(me);
        int links = Cast(game);
        Core2026Proof.Check(links == 10 && me.Hero.Health == 0 && me.HandZone.Count == 1 && me.HandZone[0].Card.Id == "TRL_541t",
            "Corrupted Blood stops chaining when the hero dies (" + links + " links, Health " + me.Hero.Health + ", hand " + me.HandZone.Count + ")");
        game.DeathProcessingAndAuraUpdate();
        Core2026Proof.Check(me.Hero.ToBeDestroyed || game.State == State.COMPLETE, "the hero Corrupted Blood killed dies");

        // Bag of Stuffing into five Corrupted Blood ends: the hero dies and the blood that stays fills the hand.
        (game, me) = Fixture(5, immune: false);
        Core2026Proof.Play(game, me, "LOOTA_823");
        Core2026Proof.Check(me.Hero.Health <= 0 && (me.HandZone.IsFull || me.DeckZone.IsEmpty),
            "Bag of Stuffing into Corrupted Blood ends (Health " + me.Hero.Health + ", hand " + me.HandZone.Count + ", deck " + me.DeckZone.Count + ")");

        // An Immune hero takes no damage: the chain stops after MaxWhenDrawnDepth links.
        (game, me) = Fixture(80, immune: true);
        Generic.Draw(me);
        links = Cast(game);
        Core2026Proof.Check(me.Hero.Health == 30 && links == Generic.MaxWhenDrawnDepth && me.HandZone.Count == 1,
            "an Immune hero's Corrupted Blood chain stops after " + Generic.MaxWhenDrawnDepth + " links (" + links + ")");

        Console.WriteLine("PASS Corrupted Blood chain: it stops when the hero dies, Bag of Stuffing ends, and an Immune hero's stops after "
            + Generic.MaxWhenDrawnDepth + " links");
    }

    // Corrupted Blood that was cast: drawn and gone from the hand (it never returns to the deck).
    private static int Cast(Game game) => game.IdEntityDic.Values.Count(e => e != null && e.Card.Id == "TRL_541t"
        && e.Zone?.Type != Zone.DECK && e.Zone?.Type != Zone.HAND);

    private static (Game, Controller) Fixture(int blood, bool immune)
    {
        var game = ImbueProof.Make(CardClass.SHAMAN);
        var me = game.Player1;
        foreach (var card in me.DeckZone.ToArray()) me.DeckZone.Remove(card);
        foreach (var card in me.HandZone.ToArray()) me.HandZone.Remove(card);
        for (int i = 0; i < blood; i++) Entity.FromCard(me, Cards.FromId("TRL_541t"), zone: me.DeckZone);
        if (immune) me.Hero[GameTag.IMMUNE] = 1;
        Core2026Proof.Check(me.Hero.Health == 30, "fixture hero at 30");
        return (game, me);
    }
}
