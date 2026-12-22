using System;
using System.Collections.Generic;
using System.Linq;
using PegasusGame;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using EngineZone = SabberStoneCore.Enums.Zone;

internal static partial class Program
{
    // remix 8.22 (bug list entry 3): every Secret a run boss set showed the purple Mage Secret. The client colours a Secret
    // by the entity's own CLASS tag (ActorNames.GetZoneActor, GetHistorySecretActor: Entity.GetClass reads the tag for a
    // Secret), and the nameless Secret carried none, so it fell back to Mage. Retail tags the hidden Secret with its card's
    // class and still never names the card. Covered: a Secret the boss plays from hand (PLAY block) and one put into play
    // from its deck (Mad Scientist: no PLAY, a bare move into the SECRET zone).
    private static void BossSecretClassHistory()
    {
        foreach (var (secretId, cardClass) in new[] { ("EX1_611", CardClass.HUNTER), ("EX1_130", CardClass.PALADIN),
            ("LOOT_204", CardClass.ROGUE) })
        {
            var (capture, match) = BossSecretMatch();
            var game = match.Game; var boss = game.Player2;
            // The Giant Rat boss is itself a Hunter: the Paladin and Rogue Secrets show the colour comes from the card.
            Check(Cards.FromId(secretId).Class == cardClass && boss.Hero.Card.Class == CardClass.HUNTER, "fixture: a " + cardClass + " Secret held by the Hunter boss");
            Check(game.Process(EndTurnTask.Any(game.Player1)), "pass to the boss's turn");
            boss.BaseMana = 10; boss.UsedMana = 0;
            var secret = Generic.DrawCard(boss, Cards.FromId(secretId));
            FlushFieldHistory(match);
            int cursor = capture.Packets.Count;
            Check(game.Process(PlayCardTask.Any(boss, secret)), "the boss plays " + secretId);
            FlushFieldHistory(match);
            Check(secret.Zone == boss.SecretZone, secretId + " is set");
            int play = AssertHiddenSecretPlay(capture, cursor, secret.Id, (int)cardClass);
            AssertHiddenSecretClass(History(capture, cursor), secret.Id, cardClass, play, secretId + " played from hand");
            capture.SerializeAll();
        }

        {
            var (capture, match) = BossSecretMatch();
            var game = match.Game; var boss = game.Player2;
            var trap = SabberStoneCore.Model.Entities.Entity.FromCard(boss, Cards.FromId("EX1_130"), zone: boss.DeckZone);
            var scientist = (Minion)SabberStoneCore.Model.Entities.Entity.FromCard(boss, Cards.FromId("FP1_004"), zone: boss.BoardZone);
            FlushFieldHistory(match);
            int cursor = capture.Packets.Count;
            scientist.ToBeDestroyed = true;
            game.DeathProcessingAndAuraUpdate();
            FlushFieldHistory(match);
            Check(trap.Zone == boss.SecretZone, "Mad Scientist puts the boss's Noble Sacrifice into play");
            var history = History(capture, cursor);
            Check(!history.Any(e => e.HasPowerStart && e.PowerStart.Source == trap.Id && e.PowerStart.Type == HistoryBlock.Type.PLAY),
                "a Secret put into play from the deck has no PLAY block");
            AssertHiddenSecretClass(history, trap.Id, CardClass.PALADIN, history.Count, "Noble Sacrifice from the deck");
            capture.SerializeAll();
        }
        Console.WriteLine("PASS boss Secret class: a hidden boss Secret carries its own card's CLASS, played or put into play, and stays nameless");
    }

    // A Giant Rat run fight (DebugScenarioTests.RunEncounterMatch's encounter), past the mulligan, on the player's turn.
    private static (Capture, NativeMatch) BossSecretMatch()
    {
        var encounter = new EncounterSpec {
            PlayerHero = "HERO_08", PlayerDeck = MageRunDeck.Split(','), PlayerStartingHealth = 15,
            NpcHero = "LOOTA_BOSS_18h", NpcDeck = GiantRatDeck.Split(','), NpcName = "Giant Rat", NpcCoin = false,
            FirstPlayer = 1, MissionId = 2663,
        };
        var capture = new Capture();
        var match = new NativeMatch(capture.Send, "mage", "warrior", 4242) { Encounter = encounter, BotTrace = _ => { } };
        match.Start();
        match.SendChoices(capture.Last<EntityChoices>(17).Id, new List<int>());
        Check(match.Game.Player2.Hero.Card.Id == "LOOTA_BOSS_18h", "the boss fight is staged");
        return (capture, match);
    }

    // The CLASS reaches the nameless actor before the move into the SECRET zone (ZoneMgr binds the Secret actor there) and,
    // when there is one, before the PLAY block (the opponent's big card and history tile); the card is never named.
    private static void AssertHiddenSecretClass(List<PowerHistoryData> history, int id, CardClass cardClass, int before, string label)
    {
        int install = history.FindIndex(e => e.HasTagChange && e.TagChange.Entity == id
            && e.TagChange.Tag == (int)GameTag.ZONE && e.TagChange.Value == (int)EngineZone.SECRET);
        Check(install >= 0, label + ": the Secret moves into the SECRET zone");
        int limit = Math.Min(before, install);
        Check(history.Take(limit).Any(e => e.HasTagChange && e.TagChange.Entity == id
            && e.TagChange.Tag == (int)GameTag.CLASS && e.TagChange.Value == (int)cardClass),
            label + ": the hidden Secret carries CLASS " + cardClass + " before it is shown");
        Check(history.Take(limit).Any(e => e.HasTagChange && e.TagChange.Entity == id
            && e.TagChange.Tag == (int)GameTag.SECRET && e.TagChange.Value == 1), label + ": SECRET before the move");
        Check(!history.Any(e => (e.HasTagChange && e.TagChange.Entity == id && e.TagChange.Tag == (int)GameTag.CLASS
            && e.TagChange.Value != (int)cardClass) || SnapshotEntity(e) == id && SnapshotTag(e, GameTag.CLASS) != 0
            && SnapshotTag(e, GameTag.CLASS) != (int)cardClass), label + ": no other class is sent for the Secret");
        Check(!history.Any(e => SnapshotEntity(e) == id && !string.IsNullOrEmpty(SnapshotName(e))),
            label + ": the Secret's card is never named");
    }
}
