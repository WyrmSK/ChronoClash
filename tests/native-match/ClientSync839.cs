using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineEntity = SabberStoneCore.Model.Entities.Entity;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static partial class Program
{
    // remix 8.39 client sync, through real SendHistory:
    // - The Azerite Murloc's transforms (Generic.TransformBlock: a new entity takes the minion's slot) showed up on the
    //   opponent's board. The engine created each new minion with no zone and moved it to PLAY by tag changes, after the old
    //   minion jumped to slot 1. A minion now reaches the board the way a summon does: one FULL_ENTITY with ZONE=PLAY, its
    //   controller and its slot, and the minion it replaces leaves from its own slot.
    // - Knife Juggler's knife (any trigger whose effect lands elsewhere) flew to the event's card: the client's moving FX aims
    //   at the TRIGGER block's Target before META_DATA TARGET. A trigger that never touches its Target sends none.
    // - The Mana blessing's Coin for a player going first reached the hand before the opening MAIN_READY and the client hid it
    //   for the mulligan; a staged starting-hand card joins the hand after MAIN_READY.
    private static void ClientSync839()
    {
        foreach (bool bot in new[] { false, true }) AzeriteMurlocTransformHistory(bot);
        KnifeJugglerTriggerTarget();
        StartingHandCoinAfterMainReady();
        Console.WriteLine("PASS client sync 8.39: transforms placed like summons, untouched trigger targets cleared, starting-hand Coin after MAIN_READY");
    }

    private static int SnapshotTag(PowerHistoryEntity entity, GameTag tag) =>
        entity.Tags.Where(t => t.Name == (int)tag).Select(t => t.Value).DefaultIfEmpty(-1).Last();

    private static int HistoryEntityOf(PowerHistoryData row) => row.HasFullEntity ? row.FullEntity.Entity : row.HasShowEntity ? row.ShowEntity.Entity
        : row.HasChangeEntity ? row.ChangeEntity.Entity : row.HasHideEntity ? row.HideEntity.Entity : row.HasTagChange ? row.TagChange.Entity : 0;

    private static void AzeriteMurlocTransformHistory(bool bot)
    {
        string side = bot ? "the NPC's" : "the human's";
        var (match, capture) = AnimationMatch(botTurn: bot);
        var game = match.Game; var owner = game.CurrentPlayer;
        while (owner.HandZone.Count > 0) owner.SetasideZone.Add(owner.HandZone.Remove(owner.HandZone[0]));
        var first = (Minion)EngineEntity.FromCard(owner, Cards.FromId("CS2_120"), zone: owner.BoardZone);
        var second = (Minion)EngineEntity.FromCard(owner, Cards.FromId("CS2_182"), zone: owner.BoardZone);
        EngineEntity.FromCard(owner.Opponent, Cards.FromId("CS2_182"), zone: owner.Opponent.BoardZone);
        var murloc = (IPlayable)EngineEntity.FromCard(owner, Cards.FromId("DEEP_999t5"), zone: owner.HandZone);
        FlushFieldHistory(match);
        int cursor = capture.Packets.Count;
        if (bot)
        {
            InvokeProcess(match, PlayCardTask.Any(owner, murloc, null, zonePosition: 0));
            FlushHistory(match);
        }
        else
        {
            // The human drags it: a predicted drop at the left-most slot.
            typeof(NativeMatch).GetMethod("SendHumanOptions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(match, null);
            var options = capture.Last<AllOptions>(14);
            int play = options.Options.FindIndex(option => option.MainOption?.Id == murloc.Id);
            Check(play >= 0, "the option set offers the Azerite Murloc");
            cursor = capture.Packets.Count;
            match.SendOption(options.Id, play, 0, -1, 1);
        }
        Check(murloc.Zone == owner.BoardZone, side + " Azerite Murloc was played");
        var made = owner.BoardZone.Where(m => m != murloc).ToList();
        Check(made.Count == 2 && !made.Contains(first) && !made.Contains(second), side + " other minions were transformed");
        var history = NativeHistory(capture, cursor);
        foreach (var minion in made)
        {
            var full = history.Where(row => row.HasFullEntity && row.FullEntity.Entity == minion.Id).Select(row => row.FullEntity).ToList();
            Check(full.Count == 1, side + " transformed minion has one FULL_ENTITY");
            Check(SnapshotTag(full[0], GameTag.ZONE) == (int)EngineZone.PLAY, side + " transformed minion is created in PLAY, not without a zone");
            Check(SnapshotTag(full[0], GameTag.CONTROLLER) == owner.PlayerId, side + " transformed minion is created on its owner's side");
            Check(SnapshotTag(full[0], GameTag.ZONE_POSITION) == minion.ZonePosition + 1, side + " transformed minion is created in its slot");
            Check(!history.Any(row => row.HasTagChange && row.TagChange.Entity == minion.Id
                && row.TagChange.Tag is (int)GameTag.ZONE or (int)GameTag.ZONE_POSITION), side + " transformed minion is not moved again by tag changes");
        }
        foreach (var old in new[] { first, second })
        {
            int exit = history.FindIndex(row => row.HasTagChange && row.TagChange.Entity == old.Id && row.TagChange.Tag == (int)GameTag.ZONE
                && row.TagChange.Value != (int)EngineZone.PLAY);
            Check(exit > 0, side + " replaced minion leaves PLAY");
            var before = history[exit - 1];
            Check(!(before.HasTagChange && before.TagChange.Entity == old.Id && before.TagChange.Tag == (int)GameTag.ZONE_POSITION),
                side + " replaced minion does not jump to another slot as it leaves");
        }
        if (!bot)
        {
            var faults = NativeAdmission.Validate(History(capture, 0)).Where(fault => fault.Rule == "R7").ToList();
            Check(faults.Count == 0, "R7 admission holds for the dragged Azerite Murloc: " + string.Join("; ", faults));
        }
    }

    private static void KnifeJugglerTriggerTarget()
    {
        var (match, capture) = AnimationMatch();
        var game = match.Game; var owner = game.CurrentPlayer;
        var juggler = EngineEntity.FromCard(owner, Cards.FromId("NEW1_019"), zone: owner.BoardZone);
        var enemy = EngineEntity.FromCard(owner.Opponent, Cards.FromId("CS2_182"), zone: owner.Opponent.BoardZone);
        var played = (IPlayable)EngineEntity.FromCard(owner, Cards.FromId("CS2_182"), zone: owner.HandZone);
        owner.Opponent.Hero.IsImmune = true;
        FlushFieldHistory(match);
        int cursor = capture.Packets.Count;
        InvokeProcess(match, PlayCardTask.Any(owner, played, null, zonePosition: 0));
        FlushHistory(match);
        var history = NativeHistory(capture, cursor);
        int start = history.FindIndex(row => row.HasPowerStart && (int)row.PowerStart.Type == (int)BlockType.TRIGGER && row.PowerStart.Source == juggler.Id);
        Check(start >= 0, "Knife Juggler's trigger was sent");
        Check(history[start].PowerStart.Target == 0, "Knife Juggler's trigger names no Target (it was the summoned minion, which the knife never hits)");
        Check(history.Skip(start + 1).TakeWhile(row => !row.HasPowerEnd).Any(row => row.HasMetaData
            && row.MetaData.Type == HistoryMeta.Type.TARGET && row.MetaData.Info.Contains(enemy.Id)),
            "the knife's target is still named by META_DATA TARGET");
    }

    private static void StartingHandCoinAfterMainReady()
    {
        var encounter = new EncounterSpec {
            PlayerHero = "HERO_08", PlayerDeck = MageRunDeck.Split(','), PlayerStartingHealth = 30, PlayerHand = new[] { "GAME_005" },
            NpcHero = "LOOTA_BOSS_18h", NpcDeck = GiantRatDeck.Split(','), NpcCoin = false, FirstPlayer = 1, MissionId = 2663,
        };
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, "warrior", "warrior", 4242) {
            Encounter = encounter, DebugScenario = DebugScenario.Parse("humanSeat=first"), BotTrace = _ => { },
        };
        match.Start();
        match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
        var game = match.Game;
        Check(game.CurrentPlayer == game.Player1, "the human goes first");
        var coins = game.Player1.HandZone.Where(card => card.Card.Id == "GAME_005").ToList();
        Check(coins.Count == 1, "the Mana blessing's Coin is in the human's hand");
        var history = NativeHistory(capture);
        int ready = history.FindIndex(row => row.HasTagChange && row.TagChange.Entity == game.Id && row.TagChange.Tag == (int)GameTag.STEP
            && row.TagChange.Value == (int)Step.MAIN_READY);
        Check(ready >= 0, "the opening MAIN_READY was sent");
        int hand = history.FindIndex(row => HistoryEntityOf(row) == coins[0].Id && (row.HasTagChange && row.TagChange.Tag == (int)GameTag.ZONE
            && row.TagChange.Value == (int)EngineZone.HAND || (row.ShowEntity ?? row.FullEntity) is { } shown && SnapshotTag(shown, GameTag.ZONE) == (int)EngineZone.HAND));
        Check(hand > ready, "the Coin joins the hand after the opening MAIN_READY (row " + hand + ", MAIN_READY " + ready + ")");
    }
}
