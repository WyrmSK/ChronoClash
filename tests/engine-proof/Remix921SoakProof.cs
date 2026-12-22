using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// The run-sim soak of 2026-12-21: three causes behind the AI pilot's fallbacks (its search threw, so the bot, the boss
// included, took a bounded fallback move instead of its searched one). Each is fixed where every card meets it.
//  - A fair view's hidden card (Entities.Unknown) has card type INVALID. A hand aura with no type condition (Stargazer Luna's
//    right-most hint) reached it, and building its aura slots threw ArgumentOutOfRangeException (seeds 41, 129, 274, 283, 391).
//  - A game clone placed each copied card in its zone through the Zone setter, which runs the zone-move rules: a temporary
//    card waiting in SETASIDE "left the hand" in every clone, and removing its helper enchantment, not yet bound to the copy,
//    threw NullReferenceException (seeds 144, 188).
//  - A fair view's history names a card the viewer cannot see as 0. Card text that indexed IdEntityDic with a fact's entity id
//    threw KeyNotFoundException (seed 20: Toy Box's cost, TOY_519). Every such read now goes through Game.HistoryEntity.
internal static class Remix921SoakProof
{
    internal static void Run()
    {
        HiddenCardTakesAHandAura();
        TemporaryCardInSetasideSurvivesAClone();
        HiddenHistoryEntityIsNone();
        Console.WriteLine("PASS remix 9.21 soak: a hand aura reaches a hidden card, a clone keeps a temporary card in SETASIDE as it was, " +
            "card text reading a redacted history entity finds none");
    }

    private static void HiddenCardTakesAHandAura()
    {
        var g = HistoryFactsProof.Fixture(history: false); var p = g.CurrentPlayer;
        Add(p, "CS2_182");
        var hidden = new Unknown(p, new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = p.PlayerId, [GameTag.ZONE] = (int)Zone.HAND }, g.NextId);
        g.IdEntityDic[hidden.Id] = hidden;
        p.HandZone.Add(hidden);
        Exception error = null;
        try { Summon(p, "BOT_103"); g.AuraUpdate(); }
        catch (Exception e) { error = e; }
        Core2026Proof.Check(error == null, "Stargazer Luna's hand aura reaches a hidden right-most card without throwing: " + error?.GetType().Name + " " + error?.Message);
        Core2026Proof.Check(hidden[GameTag.LUNAHIGHLIGHTHINT] == 1, "the hidden right-most card carries Luna's hint, got " + hidden[GameTag.LUNAHIGHLIGHTHINT]);
    }

    private static void TemporaryCardInSetasideSurvivesAClone()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var card = Entity.FromCard(p, Cards.FromId("CS2_182"), zone: p.SetasideZone);
        TemporaryRules.Make(card);
        Core2026Proof.Check(TemporaryRules.IsTemporary(card) && p.SetasideZone.Contains(card), "a temporary card waits in SETASIDE");
        Game copy = null; Exception error = null;
        try { copy = g.CloneExact(); }
        catch (Exception e) { error = e; }
        Core2026Proof.Check(error == null, "cloning a game with a temporary card in SETASIDE does not throw: " + error?.GetType().Name + " " + error?.Message);
        var cloned = copy?.IdEntityDic[card.Id];
        Core2026Proof.Check(cloned != null && TemporaryRules.IsTemporary(cloned) && cloned.AppliedEnchantments?.Count(e => e.Card.Id == "GBL_999e") == 1,
            "the clone's card is still temporary with its helper: a clone is not a move out of the hand");
        Core2026Proof.Check(TemporaryRules.IsTemporary(card) && card.AppliedEnchantments.Count(e => e.Card.Id == "GBL_999e") == 1,
            "the original is untouched by the clone");
    }

    private static void HiddenHistoryEntityIsNone()
    {
        var g = HistoryFactsProof.Fixture(); var p = g.CurrentPlayer;
        var toy = Add(p, "TOY_519");
        int before = toy.Cost;
        Generic.Draw(p);
        g.AuraUpdate();
        var kinds = string.Join(",", g.HistoryFacts.Query.HandEntries(g.HistoryFacts.Query.ThisTurn).Select(f => f.EntryKind + "#" + f.EntityId));
        Core2026Proof.Check(toy.Cost == before - 1, $"Toy Box costs (1) less for the card drawn this turn, got {toy.Cost} from {before} ({kinds})");
        Core2026Proof.Check(g.HistoryEntity(0) == null && g.HistoryEntity(toy.Id) == toy, "HistoryEntity names no entity for 0, the entity for a held id");
        // The opponent's view: the draw and Toy Box are p's hidden hand, so the projected draw names entity 0.
        var view = g.CloneExact();
        view.ProjectHistoryForFairView(p.Opponent.PlayerId);
        Core2026Proof.Check(view.HistoryFacts.Query.HandEntries(view.HistoryFacts.Query.ThisTurn).Any(f => f.EntityId == 0),
            "the projected history names p's hidden draw as entity 0");
        int viewCost = -1; Exception error = null;
        try { view.AuraUpdate(); viewCost = view.IdEntityDic[toy.Id].Cost; }
        catch (Exception e) { error = e; }
        Core2026Proof.Check(error == null, "Toy Box's cost in the opponent's view does not throw: " + error?.GetType().Name + " " + error?.Message);
    }
}
