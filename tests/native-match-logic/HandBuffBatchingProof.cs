using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// The client plays each SUB_SPELL as its own task list and waits for it to finish (SubSpellController, 37.0.0.254477).
// One hand-buff scope per card made The Mistcaller's "+1/+1 to your hand and deck" animate the hand one card at a time
// (remix.8.3). One effect's hand buffs now share one ReuseFX_Generic_HandBuff scope that targets every card, so they play at once.
internal static class HandBuffBatchingProof
{
    private const string HandBuff = "ReuseFX_Generic_HandBuff_ScaleUp_OpponentAE_Gold_Super:2fb243a4d1ef3324fa09d018ce3f4418";

    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("The Mistcaller buffs the whole hand in one scope", Mistcaller),
            ("Don Han'Cho's single hand buff keeps its own scope", DonHanCho),
            ("Two effects keep two scopes", TwoEffects) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS hand buff batching: one effect's hand buffs play as one sub-spell");
    }

    private static List<IPlayable> HandMinions(Game game, IPlayable except) =>
        game.Player1.HandZone.Where(card => card is Minion && card != except).Cast<IPlayable>().ToList();

    private static void Mistcaller()
    {
        var game = TransformFxHistoryProof.Fixture();
        var mistcaller = Entity.FromCard(game.Player1, Cards.FromId("AT_054"), zone: game.Player1.HandZone);
        var hand = HandMinions(game, mistcaller);
        Check(hand.Count >= 3, "fixture needs several minions in hand, got " + hand.Count);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, mistcaller)), "play The Mistcaller");
        var power = TransformFxHistoryProof.Own(game, BlockType.POWER, mistcaller.Id, from);
        var scopes = power.OfType<PowerHistorySubSpellStart>().Where(s => s.SpellPrefabGuid == HandBuff).ToList();
        Check(scopes.Count == 1, "expected one hand-buff scope, got " + scopes.Count);
        Check(scopes[0].Source == game.Player1.Hero.Id, "the scope runs from the hero");
        Check(scopes[0].Targets.OrderBy(id => id).SequenceEqual(hand.Select(card => card.Id).OrderBy(id => id)),
            "the scope targets [" + string.Join(",", scopes[0].Targets) + "], the hand is [" + string.Join(",", hand.Select(c => c.Id)) + "]");
        Check(power.OfType<PowerHistorySubSpellEnd>().Count() == 1, "one SUB_SPELL_END closes the one scope");
        int start = power.IndexOf(scopes[0]), end = power.FindIndex(e => e is PowerHistorySubSpellEnd);
        // Every hand card's new stats ride inside the scope, so they change under the one animation.
        foreach (var card in hand)
        {
            int atk = power.FindIndex(e => e is PowerHistoryTagChange tag && tag.EntityId == card.Id && tag.Tag == GameTag.ATK);
            Check(start < atk && atk < end, "the ATK change of #" + card.Id + " is not inside the scope");
        }
        Check(hand.All(card => card[GameTag.ATK] == card.Card.ATK + 1), "every hand minion got +1 Attack");
        Check(game.Player1.DeckZone.All(card => card[GameTag.ATK] == card.Card.ATK + 1), "the deck is still buffed");
    }

    private static void DonHanCho()
    {
        var game = TransformFxHistoryProof.Fixture();
        var don = Entity.FromCard(game.Player1, Cards.FromId("CFM_685"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, don)), "play Don Han'Cho");
        var power = TransformFxHistoryProof.Own(game, BlockType.POWER, don.Id, from);
        var scopes = power.OfType<PowerHistorySubSpellStart>().Where(s => s.SpellPrefabGuid == HandBuff).ToList();
        Check(scopes.Count == 1 && scopes[0].Targets.Count == 1, "expected one scope with one target");
        Check(HandMinions(game, don).Single(card => card.Id == scopes[0].Targets[0]) is var buffed && buffed[GameTag.ATK] == buffed.Card.ATK + 5, "the target got +5 Attack");
    }

    // Separate POWER blocks are separate spells: the second never joins the first one's scope.
    private static void TwoEffects()
    {
        var game = TransformFxHistoryProof.Fixture();
        var first = Entity.FromCard(game.Player1, Cards.FromId("CFM_685"), zone: game.Player1.HandZone);
        var second = Entity.FromCard(game.Player1, Cards.FromId("CFM_685"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, first)), "play the first Don Han'Cho");
        game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
        Check(game.Process(PlayCardTask.Any(game.Player1, second)), "play the second Don Han'Cho");
        foreach (var don in new[] { first, second })
        {
            var scopes = TransformFxHistoryProof.Own(game, BlockType.POWER, don.Id, from).OfType<PowerHistorySubSpellStart>()
                .Where(s => s.SpellPrefabGuid == HandBuff).ToList();
            Check(scopes.Count == 1 && scopes[0].Targets.Count == 1, "#" + don.Id + " has its own one-target scope");
        }
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
