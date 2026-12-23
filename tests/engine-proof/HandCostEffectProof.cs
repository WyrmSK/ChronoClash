using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// Issue #8: a card whose cost follows the match (The Sunwell, Bloodboil Brute) kept its cost effect running when the Beast companion
// or a Trade put it from the hand into the deck. Drawn again it had two; playing it ended one, and the other then threw at every
// aura update, so the match took no more plays.
internal static class HandCostEffectProof
{
    private static void Check(bool ok, string what) => Core2026Proof.Check(ok, "hand cost: " + what);

    private static Game Start(string companion = null)
    {
        var deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, FormatType = FormatType.FT_WILD,
            Player1Deck = deck, Player2Deck = deck.ToList(),
            Shuffle = false, SkipMulligan = true, SkipCoin = true, History = true, RandomSeed = 7, Player1Companion = companion,
        });
        game.StartGame();
        return game;
    }

    private static IPlayable Hold(Controller c, string id) { var card = Entity.FromCard(c, Cards.FromId(id)); Generic.AddHandPhase(c, card); return card; }
    private static void End(Game g) => Check(g.Process(EndTurnTask.Any(g.CurrentPlayer)), "the turn ends");
    private static IEnumerable<AdaptiveCostEffect> Parts(IAura aura) =>
        aura is AdaptiveCostEffect one ? new[] { one } : aura is MultiAura many ? many.SelectMany(Parts) : Enumerable.Empty<AdaptiveCostEffect>();

    // One running cost effect for each card held, the one the card names, and none for a card that is not.
    private static void Clean(Game g, string when)
    {
        foreach (var aura in g.Auras.Where(a => Parts(a).Any()))
        {
            Check(aura.Owner.Zone?.Type == Zone.HAND, when + ": the cost effect of " + aura.Owner.Card.Id + " runs with the card in " + aura.Owner.Zone?.Type);
            Check(ReferenceEquals(aura.Owner.OngoingEffect, aura), when + ": " + aura.Owner.Card.Id + " has a cost effect it does not know");
        }
    }

    [GroupProof("hand-cost-effect")]
    private static void Run()
    {
        Reported("RLK_590");
        Reported("BT_138");
        int swept = 0;
        foreach (var card in Cards.All.Where(c => c.Implemented && c.Power?.Aura != null && Parts(c.Power.Aura).Any()).OrderBy(c => c.Id, StringComparer.Ordinal).ToArray())
            if (Returns(card)) swept++;
        Check(swept > 80, "the cards with such a cost are held, put back and drawn (" + swept + ")");
        FailedAura();
    }

    // The match of the report: into the deck by the companion twice, drawn each time, then played.
    private static void Reported(string id)
    {
        var g = Start("beast-1");
        Controller me = g.Player1;
        IPlayable card = Hold(me, id);
        g.DeathProcessingAndAuraUpdate();
        for (int time = 1; time <= 2; time++)
        {
            for (int turns = 0; turns < 12 && Option() == null; turns++) End(g);
            foreach (var other in me.HandZone.Where(c => c != card).Skip(3).ToArray()) me.SetasideZone.Add(me.HandZone.Remove(other));
            Check(g.Process(Option()), id + ": the companion is used");
            Check(g.Process(ChooseTask.Pick(me, me.Choice.Choices.Single(c => g.IdEntityDic[c].Card.Id == id))) && card.Zone == me.DeckZone, id + ": it goes into the deck");
            Clean(g, id + " in the deck");
            Check(card.Cost == card.Card.Cost, id + ": it costs " + card.Cost + " in the deck");
            me.DeckZone.PutOnTop(card);
            End(g); End(g);
            Check(card.Zone == me.HandZone, id + ": it is drawn again");
            Clean(g, id + " drawn again");
        }
        PlayerTask Option() => g.CurrentPlayer != me ? null : me.Options().SingleOrDefault(t => t.Source != null && t.Source == RunCompanionRules.Of(me));
        foreach (var other in me.HandZone.Where(c => c != card).ToArray()) me.SetasideZone.Add(me.HandZone.Remove(other));
        IPlayable fresh = Hold(me, id);
        g.DeathProcessingAndAuraUpdate();
        Check(card.Cost == fresh.Cost, id + ": it costs as one never put back (" + card.Cost + " and " + fresh.Cost + ")");
        me.BaseMana = 10; me.UsedMana = 0;
        Check(g.Process(PlayCardTask.Any(me, card)) && card.Zone != me.HandZone, id + ": it is played");
        Clean(g, id + " played");
        End(g); End(g);
        Check(g.State == State.RUNNING && me.Options().Count > 0, id + ": the match goes on");
    }

    // Every card with such a cost, in and out of the hand as a Trade and as the ordinary way.
    private static bool Returns(Card definition)
    {
        var g = Start();
        Controller me = g.Player1;
        me.HandZone.ToList().ForEach(c => me.SetasideZone.Add(me.HandZone.Remove(c)));
        IPlayable card = Hold(me, definition.Id);
        g.DeathProcessingAndAuraUpdate();
        if (card.Zone != me.HandZone || card.Card.Id != definition.Id) return false;
        string id = definition.Id;
        for (int time = 0; time < 2; time++)
        {
            me.DeckZone.Add(me.HandZone.RemoveForTrade(card));
            g.DeathProcessingAndAuraUpdate();
            Clean(g, id + " traded");
            Generic.Draw(me, card);
            g.DeathProcessingAndAuraUpdate();
            Clean(g, id + " traded and drawn");
        }
        if (card.Zone != me.HandZone) return false;
        me.SetasideZone.Add(me.HandZone.Remove(card));
        g.DeathProcessingAndAuraUpdate();
        Clean(g, id + " out of the hand");
        return true;
    }

    private sealed class Broken : IAura
    {
        internal int Updates;
        public IPlayable Owner { get; set; }
        public void Activate(IPlayable owner) { }
        public void Update() { Updates++; throw new InvalidOperationException("broken on purpose"); }
        public void Remove() => Owner.Game.Auras.Remove(this);
        public void Clone(IPlayable clone) { }
    }

    // In a live match an ongoing effect that throws ends, told once, and the play around it goes on.
    private static void FailedAura()
    {
        foreach (bool live in new[] { false, true })
        {
            var g = Start();
            Controller me = g.Player1;
            var failed = new List<string>();
            if (live) g.EffectFailed = (source, error) => failed.Add(((IPlayable)source).Card.Id);
            me.BaseMana = 10; me.UsedMana = 0;
            var broken = new Broken { Owner = Hold(me, "CS2_029") };
            IPlayable spell = Hold(me, "CS2_023");
            g.Auras.Add(broken);
            int hand = me.HandZone.Count;
            if (!live)
            {
                bool threw = false;
                try { g.Process(PlayCardTask.Any(me, spell)); } catch (Exception) { threw = true; }
                Check(threw, "without a live match the failure comes out");
                continue;
            }
            Check(g.Process(PlayCardTask.Any(me, spell)), "the play goes on");
            Check(failed.SequenceEqual(new[] { "CS2_029" }) && broken.Updates == 1 && !g.Auras.Contains(broken), "the broken effect ends, told once (" + failed.Count + ")");
            Check(spell.Zone == me.GraveyardZone && me.HandZone.Count == hand + 1, "the spell does all it does");
            Check(g.PowerHistory.Last.OfType<PowerHistoryBlockStart>().Count() == g.PowerHistory.Last.OfType<PowerHistoryBlockEnd>().Count(), "every block is closed");
            End(g); End(g);
            Check(g.State == State.RUNNING && me.Options().Count > 1 && g.TaskQueue.IsEmpty, "the turns go on");
        }
        Console.WriteLine("hand cost: PASS (one cost effect for each card held; a broken ongoing effect ends and the match goes on)");
    }
}
