using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// A minion an effect summons from hand is revealed once, on its way out of HAND, and that reveal carries the summoner in
// 1254, as retail's reveals do (34104_subspell.power.log:38863-38885). A second SHOW_ENTITY once it was in PLAY made
// the client run its entity change again mid hand-to-play: Fel Lord Betrug, summoned by Skull of the Man'ari under
// Siegebreaker's aura, kept its hand card drawn over its board actor (remix 8.7). PowerHistory.CompleteSummonReveal.
internal static class HandSummonRevealProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Skull of the Man'ari reveals Fel Lord Betrug once, with its summoner", SkullBetrug),
            ("Skull of the Man'ari reveals an unbuffed demon once", SkullSiegebreaker),
            ("Voidcaller's Deathrattle reveals the demon once", Voidcaller),
            ("Control: a deck summon keeps its reveal in PLAY", CallToArms) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS hand summons: one reveal, with the summoner, and the client's tags match the engine");
    }

    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);
    private static IPlayable Hand(Controller owner, string id) => Entity.FromCard(owner, Cards.FromId(id), zone: owner.HandZone);

    // The reveals of the summoned minion in the history from `from`, and what the client knows of it at the end: the
    // reveal's tags, then every TAG_CHANGE and SHOW_ENTITY of it in order.
    private static void CheckOneReveal(Game game, int from, IPlayable summoned, int summoner)
    {
        var history = game.PowerHistory.Full.Skip(from).ToList();
        var shows = history.OfType<PowerHistoryShowEntity>().Where(show => show.Entity.Id == summoned.Id).ToList();
        Check(shows.Count == 1, shows.Count + " SHOW_ENTITYs of the summoned minion, not one");
        var reveal = shows[0];
        Check(reveal.Entity.Tags.TryGetValue(GameTag.ZONE, out int zone) && zone == (int)Zone.HAND, "the reveal is not made from HAND");
        Check(reveal.Entity.Tags.TryGetValue(PowerHistoryBuilder.SummonSourceTag, out int source) && source == summoner,
            "the reveal does not carry the summoner in 1254");
        int at = history.IndexOf(reveal);
        Check(history.Skip(at + 1).OfType<PowerHistoryTagChange>().Any(tag => tag.EntityId == summoned.Id && tag.Tag == GameTag.ZONE
            && tag.Value == (int)Zone.PLAY), "no ZONE=PLAY follows the reveal");
        var known = new Dictionary<GameTag, int>(reveal.Entity.Tags);
        foreach (var entry in history.Skip(at + 1))
            if (entry is PowerHistoryTagChange tag && tag.EntityId == summoned.Id) known[tag.Tag] = tag.Value;
        foreach (var tag in PowerHistoryBuilder.ShowEntity(summoned).Entity.Tags)
            Check(known.TryGetValue(tag.Key, out int value) ? value == tag.Value : tag.Value == 0,
                "the client ends with " + tag.Key + "=" + (known.TryGetValue(tag.Key, out int had) ? had : 0) + ", the engine has " + tag.Value);
    }

    private static void SkullBetrug()
    {
        var game = TransformFxHistoryProof.Fixture();
        var skull = Hand(game.Player1, "LOOT_420");
        Check(game.Process(PlayCardTask.Any(game.Player1, skull)), "equip Skull of the Man'ari");
        Summon(game.Player1, "EX1_185");
        var betrug = Hand(game.Player1, "DAL_607");
        game.Process(EndTurnTask.Any(game.Player1));
        int from = game.PowerHistory.Full.Count;
        game.Process(EndTurnTask.Any(game.Player2));
        Check(betrug.Zone == game.Player1.BoardZone, "Skull of the Man'ari did not summon Fel Lord Betrug");
        Check(((Minion)betrug).AttackDamage == 6, "Fel Lord Betrug did not get Siegebreaker's +1 Attack");
        CheckOneReveal(game, from, betrug, skull.Id);
    }

    private static void SkullSiegebreaker()
    {
        var game = TransformFxHistoryProof.Fixture();
        var skull = Hand(game.Player1, "LOOT_420");
        Check(game.Process(PlayCardTask.Any(game.Player1, skull)), "equip Skull of the Man'ari");
        var siegebreaker = Hand(game.Player1, "EX1_185");
        game.Process(EndTurnTask.Any(game.Player1));
        int from = game.PowerHistory.Full.Count;
        game.Process(EndTurnTask.Any(game.Player2));
        Check(siegebreaker.Zone == game.Player1.BoardZone, "Skull of the Man'ari did not summon Siegebreaker");
        CheckOneReveal(game, from, siegebreaker, skull.Id);
    }

    private static void Voidcaller()
    {
        var game = TransformFxHistoryProof.Fixture();
        var voidcaller = Summon(game.Player1, "FP1_022");
        var demon = Hand(game.Player1, "CS2_065");
        var attacker = Summon(game.Player2, "CS2_182");
        voidcaller.Damage = 3;
        game.Process(EndTurnTask.Any(game.Player1));
        attacker.IsExhausted = false;
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(MinionAttackTask.Any(game.Player2, attacker, voidcaller)), "attack Voidcaller");
        Check(demon.Zone == game.Player1.BoardZone, "Voidcaller did not summon the demon");
        CheckOneReveal(game, from, demon, voidcaller.Id);
    }

    // Control: deck summons are out of scope. Varian Wrynn's proof (WildY0bM3DProof) pins their SHOW_ENTITY in PLAY.
    private static void CallToArms()
    {
        var game = TransformFxHistoryProof.Fixture();
        var cheap = Entity.FromCard(game.Player1, Cards.FromId("CS2_120"), zone: game.Player1.DeckZone);
        var spell = Hand(game.Player1, "LOOT_093");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, spell)), "play Call to Arms");
        Check(cheap.Zone == game.Player1.BoardZone, "Call to Arms did not summon the deck minion");
        Check(game.PowerHistory.Full.Skip(from).OfType<PowerHistoryShowEntity>().Any(show => show.Entity.Id == cheap.Id
            && show.Entity.Tags.TryGetValue(GameTag.ZONE, out int zone) && zone == (int)Zone.PLAY
            && show.Entity.Tags.TryGetValue(PowerHistoryBuilder.SummonSourceTag, out int source) && source == spell.Id),
            "the deck minion has no SHOW_ENTITY in PLAY naming Call to Arms");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
