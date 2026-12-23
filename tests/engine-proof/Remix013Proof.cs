using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Kettle;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// ChronoClash 0.1.3, players' reports.
internal static class Remix013Proof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "0.1.3: " + message);

    // "Vulpera hasn't battlecry with relic for double battle cry": with Battle Totem she asks twice and gives two cards.
    [GroupProof("remix-013-vulpera")]
    internal static void Vulpera()
    {
        foreach (bool totem in new[] { false, true })
            foreach (bool saved in new[] { false, true })
            {
                var game = new Game(new GameConfig {
                    StartPlayer = 1, Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.MAGE,
                    Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
                    Player1Loadout = totem ? new[] { "LOOTA_846" } : null,
                    Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
                game.StartGame();
                game.Player1.BaseMana = 10;
                var vulpera = Generic.DrawCard(game.Player1, Cards.FromId("ULD_209"));
                int hand = game.Player1.HandZone.Count - 1, asked = 0;
                Ok(game.Process(game.Player1.Options().First(t => t is PlayCardTask && t.Source == vulpera)), "Vulpera is played");
                while (game.Player1.Choice != null && asked < 5)
                {
                    asked++;
                    if (saved) game = Game.LoadSnapshot(game.SaveSnapshot());
                    Ok(game.Player1.Choice.Choices.Count == 4, "three spells and the mystery choice");
                    // The first time a spell, the second the mystery choice.
                    PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[asked == 1 ? 0 : 3]);
                }
                int times = totem ? 2 : 1;
                Ok(asked == times && game.Player1.HandZone.Count == hand + times,
                    "Vulpera asks " + times + " time(s): asked " + asked + ", cards " + (game.Player1.HandZone.Count - hand) + (saved ? ", saved" : ""));
            }
    }

    private static Game Stage(string relic = null, bool history = true)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.WARLOCK, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player1Loadout = relic == null ? null : new[] { relic },
            Shuffle = false, SkipMulligan = true, History = history, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static IPlayable Play(Game game, Card card)
    {
        var played = Generic.DrawCard(game.Player1, card);
        game.Player1.UsedMana = 0;
        Ok(game.Process(PlayCardTask.Any(game.Player1, played, null, 0)), card.Id + " is played");
        return played;
    }

    private static bool Asks(ISimpleTask task) => task is SuspendableTask;

    private const string Totem = "LOOTA_846", Yeti = "CS2_182";

    // Every Battlecry that asks through a recipe, doubled: each activation asks after the other's answer, and the play ends with the last.
    [GroupProof("remix-013-double-battlecry")]
    internal static void DoubleBattlecry()
    {
        // A bare recipe has no second activation; on a card that is played it must be a decision Battlecry.
        var bare = Cards.All.Where(c => c.Type == CardType.MINION || c.Type == CardType.HERO || c.Type == CardType.WEAPON)
            .Where(c => Asks(c.Power?.PowerTask) || Asks(c.Power?.ComboTask)).Select(c => c.Id).ToArray();
        Ok(bare.Length == 0, "played cards with a bare recipe: " + string.Join(", ", bare));

        foreach (string id in new[] { "ULD_209", "DRG_306", "DRG_086", "ULD_727", "CORE_WON_096" })
            foreach (string way in new[] { "once", "totem", "golden", "totem saved", "totem copied" })
            {
                bool twice = way != "once";
                var game = Stage(way.StartsWith("totem") ? Totem : null);
                Generic.DrawCard(game.Player2, Cards.FromId("EX1_277"));
                Dead(game, Yeti); Dead(game, "CS2_172");
                var caltrops = new AddEnchantmentTask("GILA_814e", EntityType.CONTROLLER);
                caltrops.Process(game, game.Player2, game.Player2.Hero, null);
                int hand = game.Player1.HandZone.Count, deck = game.Player1.DeckZone.Count, asked = 0;
                int source = Play(game, way == "golden" ? RunAffixes.Golden(Cards.FromId(id)) : Cards.FromId(id)).Id;
                while (game.Player1.Choice != null && asked < 5)
                {
                    asked++;
                    Ok(((Minion)game.IdEntityDic[source]).Damage == 0, id + " " + way + ": what happens after the play waits");
                    if (way == "totem saved") game = Game.LoadSnapshot(game.SaveSnapshot());
                    if (way == "totem copied") game = game.CloneExact();
                    int pick = id == "DRG_306"
                        ? game.Player1.Choice.Choices.First(i => game.Player2.HandZone.Any(c => c.Card.Id == game.IdEntityDic[i].Card.Id))
                        : game.Player1.Choice.Choices[asked - 1];
                    PlayerDecisionProof.Answer(game, pick);
                }
                int times = twice ? 2 : 1;
                Ok(asked == times, id + " " + way + ": asked " + asked);
                var p = game.Player1;
                if (id == "ULD_727") Ok(p.DeckZone.Count == deck + times, id + " " + way + ": shuffled " + (p.DeckZone.Count - deck));
                else if (id != "DRG_086") Ok(p.HandZone.Count == hand + times, id + " " + way + ": cards " + (p.HandZone.Count - hand));
                Ok(!Generic.HasDecisionPlay(p) && !game.Resolution.HasSuspendedEffect && p.IsComboActive
                    && ((Minion)game.IdEntityDic[source]).Damage == 1, id + " " + way + ": the play ends once, after the last answer");
            }

        // The source leaves between the two: an ordinary doubled Battlecry goes off twice all the same.
        {
            var game = Stage(Totem);
            int hand = game.Player1.HandZone.Count;
            var vulpera = (Minion)Play(game, Cards.FromId("ULD_209"));
            vulpera.Destroy();
            PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[0]);
            Ok(game.Player1.Choice != null, "a dying Vulpera asks again");
            PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[0]);
            Ok(game.Player1.HandZone.Count == hand + 2 && vulpera.Zone == game.Player1.GraveyardZone, "and dies after the second answer");
        }

        // Conceding drops both.
        {
            var game = Stage(Totem);
            Play(game, Cards.FromId("ULD_209"));
            game.Process(ConcedeTask.Any(game.Player1));
            Ok(game.State == State.COMPLETE && game.Player1.Choice == null && !Generic.HasDecisionPlay(game.Player1)
                && !game.Resolution.HasSuspendedEffect, "conceding drops the waiting Battlecry");
        }

        // Murozond repeats two of them in one play; nobody chooses for a repeat, so neither can wait over the other.
        {
            var game = Stage();
            for (int i = 0; i < 2; i++)
            {
                Play(game, Cards.FromId("ULD_209"));
                PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[0]);
            }
            Ok(game.Process(EndTurnTask.Any(game.Player1)), "the turn ends");
            var p = game.Player2; p.BaseMana = 10;
            int hand = p.HandZone.Count;
            var murozond = Generic.DrawCard(p, Cards.FromId("DRG_090"));
            Ok(game.Process(PlayCardTask.Any(p, murozond, null, 0)) && p.Choice == null && p.HandZone.Count == hand + 2,
                "Murozond repeats two Vulperas: " + (p.HandZone.Count - hand));
        }
    }

    // The blocks each packet of a doubled play sends, by who opens them. A recipe's first prompt closes the play's block and the
    // second comes in the answer's own; the client knows both from the Discovers it has always played (Dark Peddler).
    [GroupProof("remix-013-double-battlecry-history")]
    internal static void History()
    {
        string known = Shape("CORE_WON_096", Totem), once = Shape("ULD_209", null);
        foreach (string id in new[] { "ULD_209", "DRG_086" })
            Ok(Shape(id, Totem) == known, id + " doubled sends Dark Peddler's blocks: " + Shape(id, Totem) + " / " + known);
        Console.WriteLine("  once " + once + "\n  doubled " + known + "\n  ordinary Discover doubled " + Shape("LOE_003", Totem));
    }

    private static string Shape(string id, string relic)
    {
        var game = Stage(relic);
        int source = Play(game, Cards.FromId(id)).Id;
        var packets = new List<string> { Blocks() };
        while (game.Player1.Choice != null)
        {
            PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[0]);
            packets.Add(Blocks());
        }
        return string.Join(" | ", packets);

        string Blocks()
        {
            var text = new System.Text.StringBuilder();
            int depth = 0;
            foreach (var entry in game.PowerHistory.Last)
                if (entry is PowerHistoryBlockStart start)
                {
                    depth++;
                    if (start.Source == source) text.Append(start.BlockType).Append('(');
                    else text.Append("other(");
                }
                else if (entry is PowerHistoryBlockEnd) { depth--; text.Append(')'); }
            Ok(depth == 0, id + ": every block of a packet closes");
            return text.ToString();
        }
    }

    private static void Dead(Game game, string id)
    {
        var minion = (Minion)Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.BoardZone);
        minion.Destroy();
        game.DeathProcessingAndAuraUpdate();
    }

    // Every other Battlecry that stops for a choice, with the totem: it never throws and always ends.
    [GroupProof("remix-013-double-battlecry-sweep")]
    internal static void Sweep()
    {
        int swept = 0, again = 0;
        var wrong = new List<string>();
        foreach (var card in Cards.All.Where(c => c.Implemented && c.Collectible && !c.MustHaveTargetToPlay && c[GameTag.BATTLECRY] == 1
                     && (c.Type == CardType.MINION || c.Type == CardType.HERO || c.Type == CardType.WEAPON)).OrderBy(c => c.AssetId))
        {
            int[] asks = new int[2];
            bool recipe = false;
            for (int run = 0; run < 2; run++)
            {
                var game = Stage(run == 1 ? Totem : null, history: false);
                try
                {
                    var played = Generic.DrawCard(game.Player1, card);
                    game.Player1.UsedMana = 0;
                    if (!game.Process(PlayCardTask.Any(game.Player1, played, null, 0, card[GameTag.CHOOSE_ONE] == 1 ? 1 : 0))) break;
                    while (game.Player1.Choice != null && game.State == State.RUNNING && asks[run]++ < 40)
                    {
                        recipe |= game.Resolution.HasSuspendedEffect;
                        int pick = game.Player1.Choice.Choices.First(i => !game.Resolution.HasSuspendedEffect || game.Resolution.ValidateSelection(game, i));
                        PlayerDecisionProof.Answer(game, pick);
                    }
                    if (game.Player1.Choice != null || Generic.HasDecisionPlay(game.Player1) || Generic.HasWaitingPlay(game.Player1)) wrong.Add(card.Id + " never ends");
                }
                catch (Exception e) { wrong.Add(card.Id + (run == 1 ? " doubled: " : ": ") + e.GetBaseException().Message.Split('\n')[0]); }
            }
            if (!recipe) continue;
            swept++;
            if (asks[1] > asks[0]) again++;
            else Console.WriteLine("  " + card.Id + " asks " + asks[0] + ", with the totem " + asks[1]);
        }
        Console.WriteLine("PASS 0.1.3: recipe Battlecries " + swept + ", asked again with the totem " + again);
        Ok(swept > 20 && wrong.Count == 0, "doubled Battlecries: " + string.Join("; ", wrong));
    }
}
