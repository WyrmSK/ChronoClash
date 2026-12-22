using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// The six Un'Goro quests as the 37.0 client defines them (text and progress total; the card file keeps the 38377 rows, held in
// facts/drift as class script). Each case: the quest is still active one step short of the 37.0 total, completes on the total,
// gives its reward once, and an event the quest does not count leaves the progress alone.
internal static class UngoroQuestsProof
{
    [GroupProof("ungoro-quests-37", ProofKind.Cards)]
    internal static void Run()
    {
        JungleGiants();
        OpenTheWaygate();
        TheLastKaleidosaur();
        AwakenTheMakers();
        TheCavernsBelow();
        UniteTheMurlocs();
        Console.WriteLine("PASS ungoro-quests-37; quests=6");
    }

    private static Game NewGame(CardClass heroClass, string deckCard = "CS2_182")
    {
        var game = new Game(new GameConfig { RandomSeed = 37, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.WARRIOR, History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId(deckCard), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray()) { owner.HandZone.Remove(opening); owner.SetasideZone.Add(opening); }
            owner.BaseMana = 10;
        }
        return game;
    }

    private static Spell Install(Game game, Controller p, string questId, int total, string text)
    {
        var card = Cards.FromId(questId);
        Core2026Proof.Check(card.Implemented && card.Text == text && card.Tags[GameTag.QUEST_PROGRESS_TOTAL] == total,
            questId + ": the 37.0 text and progress total " + total);
        var quest = (Spell)Play(game, p, questId);
        Core2026Proof.Check(p.SecretZone.Quest == quest && quest.QuestTotalProgress == total && quest.QuestProgress == 0, questId + " installed");
        return quest;
    }

    private static void Active(Controller p, Spell quest, int progress, string reward, string step)
    {
        Core2026Proof.Check(quest.QuestProgress == progress && p.SecretZone.Quest == quest && p.HandZone.All(c => c.Card.Id != reward),
            quest.Card.Id + " " + step + ": progress " + progress + " and still active (progress is " + quest.QuestProgress + ")");
    }

    private static void Completed(Controller p, Spell quest, int total, string reward)
    {
        Core2026Proof.Check(quest.QuestProgress == total && p.SecretZone.Quest == null && quest.Zone == p.GraveyardZone
            && p.HandZone.Count(c => c.Card.Id == reward) == 1, quest.Card.Id + " completes at " + total + " and gives " + reward + " once");
    }

    // Summon 4 minions with 5 or more Attack (was 5).
    private static void JungleGiants()
    {
        var g = NewGame(CardClass.DRUID); var p = g.Player1;
        var quest = Install(g, p, "UNG_116", 4,
            "[x]<b>Quest:</b> Summon\n4 minions with\n5 or more Attack.\n<b>Reward:</b> Barnabus.");
        Play(g, p, "CS2_182"); // 4 Attack
        Summon(p.Opponent, "CS2_186"); // the opponent's
        Active(p, quest, 0, "UNG_116t", "a 4-Attack minion and an enemy 7-Attack one");
        for (int i = 1; i <= 3; i++) { Play(g, p, "CS2_186"); Active(p, quest, i, "UNG_116t", "War Golem " + i); }
        Play(g, p, "CS2_186");
        Completed(p, quest, 4, "UNG_116t");
    }

    // Cast 8 spells that didn't start in your deck (was 6).
    private static void OpenTheWaygate()
    {
        var g = NewGame(CardClass.MAGE, "CS2_025"); var p = g.Player1;
        var quest = Install(g, p, "UNG_028", 8,
            "[x]<b>Quest:</b> Cast 8 spells that\ndidn't start in your deck.\n<b>Reward:</b> Time Warp.");
        var fromDeck = Generic.Draw(p);
        Core2026Proof.Check(fromDeck?.Card.Id == "CS2_025", "a spell drawn from the starting deck");
        PlayEntity(g, p, fromDeck);
        Active(p, quest, 0, "UNG_028t", "a spell that started in the deck");
        for (int i = 1; i <= 7; i++) { Play(g, p, "CS2_025"); Active(p, quest, i, "UNG_028t", "generated spell " + i); }
        Play(g, p, "CS2_025");
        Completed(p, quest, 8, "UNG_028t");
    }

    // Cast 5 spells on your minions (was 6).
    private static void TheLastKaleidosaur()
    {
        var g = NewGame(CardClass.PALADIN); var p = g.Player1;
        var quest = Install(g, p, "UNG_954", 5, "<b>Quest:</b> Cast 5 spells\non your minions.\n<b>Reward:</b> Galvadon.");
        var own = (Minion)Play(g, p, "CS2_182");
        var enemy = Summon(p.Opponent, "CS2_182");
        Play(g, p, "CS2_087", enemy); // Blessing of Might on an enemy minion
        Play(g, p, "CS2_025"); // a spell with no target
        Active(p, quest, 0, "UNG_954t1", "a spell on an enemy minion and an untargeted spell");
        for (int i = 1; i <= 4; i++) { Play(g, p, "CS2_087", own); Active(p, quest, i, "UNG_954t1", "Blessing of Might " + i); }
        Play(g, p, "CS2_087", own);
        Completed(p, quest, 5, "UNG_954t1");
    }

    // Summon 6 Deathrattle minions (was 7).
    private static void AwakenTheMakers()
    {
        var g = NewGame(CardClass.PRIEST); var p = g.Player1;
        var quest = Install(g, p, "UNG_940", 6,
            "<b>Quest:</b> Summon\n6 <b>Deathrattle</b> minions.<b>\nReward:</b> Amara, Warden of Hope.");
        Play(g, p, "CS2_182");
        Summon(p.Opponent, "FP1_007"); // the opponent's Deathrattle minion
        Active(p, quest, 0, "UNG_940t8", "a minion without Deathrattle and an enemy Deathrattle minion");
        for (int i = 1; i <= 5; i++) { Play(g, p, "FP1_007"); Active(p, quest, i, "UNG_940t8", "Nerubian Egg " + i); }
        Play(g, p, "FP1_007");
        Completed(p, quest, 6, "UNG_940t8");
    }

    // Play four minions with the same name (was five).
    private static void TheCavernsBelow()
    {
        var g = NewGame(CardClass.ROGUE); var p = g.Player1;
        var quest = Install(g, p, "UNG_067", 4,
            "[x]<b>Quest:</b> Play four minions\nwith the same name.\n<b>Reward:</b> Crystal Core.");
        for (int i = 1; i <= 3; i++) { Play(g, p, "CS2_182"); Active(p, quest, i, "UNG_067t1", "Chillwind Yeti " + i); }
        Play(g, p, "CS2_120");
        Summon(p, "CS2_182"); // summoned, not played
        Active(p, quest, 3, "UNG_067t1", "a minion of another name and a summoned (not played) Yeti");
        Play(g, p, "CS2_182");
        Completed(p, quest, 4, "UNG_067t1");
    }

    // Summon 8 Murlocs (was 10).
    private static void UniteTheMurlocs()
    {
        var g = NewGame(CardClass.SHAMAN); var p = g.Player1;
        var quest = Install(g, p, "UNG_942", 8, "[x]<b>Quest:</b> Summon\n8 Murlocs.\n<b>Reward:</b> Megafin.");
        Play(g, p, "CS2_182");
        Summon(p.Opponent, "CS2_168"); // the opponent's Murloc
        Active(p, quest, 0, "UNG_942t", "a minion that is no Murloc and an enemy Murloc");
        var murlocs = new List<Minion>();
        for (int i = 1; i <= 6; i++) { murlocs.Add((Minion)Play(g, p, "CS2_168")); Active(p, quest, i, "UNG_942t", "Murloc Raider " + i); }
        foreach (var murloc in murlocs) Kill(g, murloc); // room on the board
        Play(g, p, "CS2_168");
        Active(p, quest, 7, "UNG_942t", "Murloc Raider 7");
        Play(g, p, "CS2_168");
        Completed(p, quest, 8, "UNG_942t");
    }
}
