using System;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix 9.3 (the user: Misfire drawn and played in the same turn still hit at random; Afflicted Devastator's shadow wave).
internal static partial class Remix2019Proof
{
    [GroupProof("remix-903-misfire")]
    private static void Misfire903()
    {
        (Game Game, Minion Mine, Minion One, Minion Two, IPlayable Card) Table(bool drawnNow)
        {
            var game = Stage863();
            var me = game.Player1; var foe = game.Player2;
            foreach (var side in new[] { me, foe })
                foreach (var old in side.BoardZone.ToArray()) side.SetasideZone.Add(side.BoardZone.Remove(old));
            for (int i = 0; i < 5; i++) { Entity.FromCard(me, Cards.FromId("CS2_231"), zone: me.DeckZone); Entity.FromCard(foe, Cards.FromId("CS2_231"), zone: foe.DeckZone); }
            IPlayable DrawNow()
            {
                var top = Entity.FromCard(me, Cards.FromId("WW_348"), zone: me.DeckZone); top.Cost = 0;
                return SabberStoneCore.Actions.Generic.DrawBlock.Invoke(me, top);
            }
            var card = drawnNow ? null : Hold902(me, Cards.FromId("WW_348"));
            if (!drawnNow) { game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(foe)); }
            return (game, Put902(me, "CS2_186"), Put902(foe, "CS2_186"), Put902(foe, "CS2_186"), card ?? DrawNow());
        }

        var t = Table(true);
        var me = t.Game.Player1;
        Check(t.Game.Process(PlayCardTask.Any(me, t.Card)), "Misfire is played the turn it was drawn");
        Check(me.Choice != null && me.Choice.ChoiceType == ChoiceType.TARGET
            && me.Choice.Choices.OrderBy(id => id).SequenceEqual(new[] { t.Mine.Id, t.One.Id, t.Two.Id }.OrderBy(id => id)), "it asks, over every minion");
        // The question lives through a save in the middle.
        var copy = Game.LoadSnapshot(t.Game.SaveSnapshot());
        foreach (var game in new[] { t.Game, copy })
        {
            PlayerDecisionProof.Answer(game, t.Two.Id);
            Check(((Minion)game.IdEntityDic[t.Two.Id]).Damage == 3 && game.Player1.Choice != null, "the 3 goes to the first one chosen");
            PlayerDecisionProof.Answer(game, t.One.Id);
            Check(((Minion)game.IdEntityDic[t.One.Id]).Damage == 2 && game.Player1.Choice != null, "then the 2");
            PlayerDecisionProof.Answer(game, t.Two.Id);
            Check(((Minion)game.IdEntityDic[t.Two.Id]).Damage == 4 && ((Minion)game.IdEntityDic[t.Mine.Id]).Damage == 0 && game.Player1.Choice == null,
                "then the 1, on the same minion again if the player wants; nobody else is hit");
            Check(game.IdEntityDic[t.Card.Id].Zone == game.Player1.GraveyardZone, "and the spell is over");
        }

        // A minion the 3 kills is not offered for the 2.
        t = Table(true); me = t.Game.Player1; t.Two.Damage = t.Two.BaseHealth - 3;
        t.Game.Process(PlayCardTask.Any(me, t.Card));
        PlayerDecisionProof.Answer(t.Game, t.Two.Id);
        Check(me.Choice != null && !me.Choice.Choices.Contains(t.Two.Id), "a minion just killed is not offered again");

        // With no minion there is nothing to ask.
        t = Table(true); me = t.Game.Player1;
        foreach (var minion in new[] { t.Mine, t.One, t.Two }) minion.Controller.SetasideZone.Add(minion.Controller.BoardZone.Remove(minion));
        t.Game.Process(PlayCardTask.Any(me, t.Card));
        Check(me.Choice == null && t.Game.SpellCompletion == null, "an empty board asks nothing");

        t = Table(false); me = t.Game.Player1;
        Check(t.Game.Process(PlayCardTask.Any(me, t.Card)) && me.Choice == null, "held from an earlier turn it asks nothing");
        Check(new[] { t.Mine.Damage, t.One.Damage, t.Two.Damage }.OrderBy(d => d).SequenceEqual(new[] { 1, 2, 3 }), "and hits three random minions");

        var quick = Cards.All.Where(c => c.Collectible && c[SabberStoneCore.Actions.KeywordRules.QuickdrawTag] == 1).ToArray();
        Console.WriteLine("Quickdraw cards: " + quick.Length + "; not playable here: " + string.Join(" ", quick.Where(c => !c.Implemented).Select(c => c.Id)));
        Console.WriteLine("remix 9.3: Misfire asks for its targets the turn it is drawn");
    }

    // Grunty: "You pick the targets!" It hit at random too.
    [GroupProof("remix-903-grunty")]
    private static void Grunty903()
    {
        Game Table(int room, params string[] foes)
        {
            var game = Stage863();
            foreach (var side in new[] { game.Player1, game.Player2 })
                foreach (var old in side.BoardZone.ToArray()) side.SetasideZone.Add(side.BoardZone.Remove(old));
            for (int i = 0; i < room; i++) Put902(game.Player1, "CS2_182");
            foreach (string foe in foes) Put902(game.Player2, foe);
            Check(game.Process(PlayCardTask.Any(game.Player1, Hold902(game.Player1, Cards.FromId("SC_013")))), "Grunty is played");
            return game;
        }
        foreach (int room in new[] { 0, 4 })
        {
            var game = Table(room, "EX1_016", "EX1_016");
            var me = game.Player1; var foe = game.Player2;
            foreach (var m in foe.BoardZone) m.BaseHealth = 200;
            var aimed = foe.BoardZone[1]; int calls = room == 0 ? 4 : 2, asked = 0;
            var murlocs = me.BoardZone.Where(m => m.Card.Id != "SC_013" && m.Card.Id != "CS2_182").ToArray();
            Check(murlocs.Length >= calls, "Murlocs are there before the first question: " + murlocs.Length);
            while (me.Choice != null && asked < 10)
            {
                Check(me.Choice.ChoiceType == ChoiceType.TARGET && me.Choice.Choices.All(id => foe.BoardZone.Any(m => m.Id == id)), "only enemy minions are offered");
                game = Game.LoadSnapshot(game.SaveSnapshot()); me = game.Player1; foe = game.Player2;
                PlayerDecisionProof.Answer(game, aimed.Id); asked++;
            }
            Check(asked == calls, "one question per Murloc that came: " + asked);
            Check(foe.BoardZone[0].Damage == 0 && foe.BoardZone[1].Damage > 0, "every shot went where the player aimed");
        }
        var empty = Table(0);
        Check(empty.Player1.Choice == null && empty.Player1.BoardZone.Count >= 5, "with no enemy minion they only come");
        Console.WriteLine("remix 9.3: Grunty's Murlocs go where the player aims");
    }

    [GroupProof("remix-903-devastator-wave")]
    private static void DevastatorWave903()
    {
        var game = Stage863();
        var me = game.Player1; var foe = game.Player2;
        var mine = Put902(me, "CS2_186"); var theirs = Put902(foe, "CS2_186");
        int from = game.PowerHistory.Full.Count;
        PowerHistorySubSpellStart[] Waves() => game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().ToArray();
        var card = Hold902(me, Cards.FromId("EDR_459"));
        Check(game.Process(PlayCardTask.Any(me, card)) && mine.Damage == 3 && theirs.Damage == 0, "the Battlecry hits its own side");
        var waves = Waves();
        Check(waves.Length == 1 && waves[0].SpellPrefabGuid.Contains("OpponentSide") && waves[0].Source == foe.Hero.Id && waves[0].Targets.Count == 0,
            "one wave, over the player's own side: " + string.Join(" ", waves.Select(w => w.SpellPrefabGuid + "@" + w.Source)));
        from = game.PowerHistory.Full.Count;
        Kill(game, (Minion)card);
        waves = Waves();
        Check(theirs.Damage == 3 && mine.Damage == 3 && waves.Length == 1 && game.IdEntityDic[waves[0].Source].Controller == me && waves[0].SpellPrefabGuid.Contains("OpponentSide"),
            "the Deathrattle's wave crosses the other side: " + string.Join(" ", waves.Select(w => w.SpellPrefabGuid + "@" + w.Source)));
        Console.WriteLine("remix 9.3: Afflicted Devastator's shadow crosses the side it hits");
    }
}
