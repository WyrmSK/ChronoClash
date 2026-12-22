using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 9.2, the player's reports of 12/18 and 12/19.
internal static partial class Remix2019Proof
{
    private static Minion Put902(Controller side, string id)
    {
        var made = (Minion)Entity.FromCard(side, Cards.FromId(id));
        Generic.SummonBlock(side.Game, made, -1, null);
        side.Game.DeathProcessingAndAuraUpdate();
        return made;
    }

    private static IPlayable Hold902(Controller side, Card card, int cost = 0)
    {
        while (side.HandZone.Count > 8) side.HandZone.Remove(side.HandZone[0]);
        var held = Entity.FromCard(side, card, zone: side.HandZone);
        held.Cost = cost;
        return held;
    }

    // "Summon a copy with X": the copy has it before anything answers the summon, so what transforms it makes a whole new minion.
    [GroupProof("remix-902-summoned-with")]
    private static void SummonedWith902()
    {
        foreach (bool legends in new[] { false, true })
        {
            var game = Stage863();
            var me = game.Player1;
            if (legends) Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_735e"), me.Hero, me);
            Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_BAR_Passive11e1"), me.Hero, me);
            var before = me.BoardZone.ToArray();
            var rider = (Minion)Hold902(me, Cards.All.First(c => c.Type == CardType.MINION && c.Implemented && c.Collectible && c[GameTag.RUSH] == 1
                && c.Health > 2 && c.Rarity == Rarity.COMMON && c.Power?.PowerTask == null && c.Power?.Trigger == null));
            Check(game.Process(PlayCardTask.Any(me, rider)), "902: the Rush minion is played");
            var made = me.BoardZone.Where(m => !before.Contains(m) && m != rider).ToArray();
            Check(made.Length == 1, "902: Special Delivery summons one copy (" + made.Length + ")");
            if (legends) Check(made[0].Card.Rarity == Rarity.LEGENDARY && made[0].Health == made[0].Card.Health && made[0].Damage == 0,
                "902: Call of Legends makes it a whole Legendary (" + made[0].Card.Name + " " + made[0].AttackDamage + "/" + made[0].Health + ")");
            else Check(made[0].Card == rider.Card && made[0].Health == 1, "902: the copy has 1 Health (" + made[0].Health + ")");
        }
        // Faceless Rager's kind from the engine's own sets: Dollmaster Dorian (GIL_620) and Moat Lurker's neighbours keep their stats.
        {
            var game = Stage863();
            var me = game.Player1;
            var ragnaros = Put902(me, "EX1_298");
            var mirage = Hold902(me, Cards.FromId("UNG_022"));
            Check(game.Process(PlayCardTask.Any(me, mirage, ragnaros)), "902: Mirage Caller is played");
            var copy = me.BoardZone.Single(m => m.Card.Id == "EX1_298" && m != ragnaros);
            Check(copy.AttackDamage == 1 && copy.Health == 1, "902: Mirage Caller's copy is 1/1");
        }
        Console.WriteLine("remix 9.2: a copy summoned with X is born with it");
    }

    [GroupProof("remix-902-spellburst-kept")]
    private static void SpellburstKept902()
    {
        foreach (var (id, keeps) in new[] { ("GDB_127", "Shadow"), ("GDB_442", "Holy") })
        {
            var game = Stage863();
            var me = game.Player1;
            var star = Put902(me, id);
            int school = keeps == "Shadow" ? 6 : 5;
            var same = Cards.All.First(c => c.Type == CardType.SPELL && c.Implemented && c.Collectible && c[GameTag.SPELL_SCHOOL] == school
                && !c.IsSecret && !c.IsQuest && c.PlayRequirements.Count == 0 && c.Text != null && c.Text.StartsWith("Draw"));
            var other = Cards.FromId("CS2_023");
            for (int i = 0; i < 2; i++)
            {
                Check(game.Process(PlayCardTask.Any(me, Hold902(me, same))), "902: " + same.Name + " is cast");
                Check(star[(GameTag)1427] == 1, "902: " + star.Card.Name + " keeps its Spellburst after " + keeps + " spell " + (i + 1));
                Check(!game.PowerHistory.Last.OfType<PowerHistoryTagChange>().Any(c => c.EntityId == star.Id && c.Tag == (GameTag)1427),
                    "902: its icon never goes out");
            }
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, other))), "902: Arcane Intellect is cast");
            Check(star[(GameTag)1427] == 0, "902: another school spends it");
        }
        Console.WriteLine("remix 9.2: K'ara and her sister keep their Spellburst with their own school");
    }

    [GroupProof("remix-902-demon-seed")]
    private static void DemonSeed902()
    {
        foreach (int armor in new[] { 0, 10 })
        {
            var game = Stage863();
            var me = game.Player1;
            me.Hero.Armor = 0;
            game.Player2.Hero.Armor = armor;
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId("SW_091")))), "902: The Demon Seed starts");
            for (int stage = 0; stage < 2; stage++)
            {
                me.Hero.Damage = 5;
                int life = me.Hero.Health, theirs = game.Player2.Hero.Health + game.Player2.Hero.Armor;
                // Each stage asks for 12 damage on your turns.
                Generic.DamageCharFunc(me.Hero, me.Hero, 12, false);
                game.ProcessTasks(); game.DeathProcessingAndAuraUpdate();
                int dealt = theirs - game.Player2.Hero.Health - game.Player2.Hero.Armor;
                Check(dealt == 3, "902: stage " + (stage + 1) + " deals 3 (" + dealt + ")");
                Check(me.Hero.Health == life - 12 + 3, "902: stage " + (stage + 1) + " heals 3 (" + (me.Hero.Health - life + 12) + "), armor " + armor);
            }
        }
        // A minion that hits my hero back on my turn counts too.
        {
            var game = Stage863();
            var me = game.Player1;
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId("SW_091")))), "902: The Demon Seed starts again");
            var quest = me.SecretZone.ModernQuests.First();
            int before = quest.QuestProgress;
            Generic.DamageCharFunc(game.Player2.BoardZone[0], me.Hero, 4, false);
            game.ProcessTasks();
            Check(quest.QuestProgress == before + 4, "902: damage by an enemy minion on my turn counts (" + (quest.QuestProgress - before) + ")");
            End(game);
            before = quest.QuestProgress;
            Generic.DamageCharFunc(game.Player2.BoardZone[0], me.Hero, 4, false);
            game.ProcessTasks();
            Check(quest.QuestProgress == before, "902: damage on the enemy's turn does not");
        }
        Console.WriteLine("remix 9.2: The Demon Seed heals what it deals and counts every damage on your turn");
    }

    // A spell cast twice whose first cast killed the target, and an effect that throws: the game goes on.
    [GroupProof("remix-902-failed-effect")]
    private static void FailedEffect902()
    {
        {
            var game = Stage863();
            var me = game.Player1;
            var scout = Put902(game.Player2, "EX1_506a");
            var star = Hold902(me, RunAffixes.Golden(Cards.FromId("BOT_453")));
            Check(game.Process(PlayCardTask.Any(me, star, scout)), "902: a golden Shooting Star is cast");
            Check(scout.Zone != game.Player2.BoardZone && star.Zone == me.GraveyardZone, "902: it kills its target and its second cast finds nobody");
            End(game);
        }
        var broken = Cards.FromId("CS2_023").Clone();
        broken.Power = new SabberStoneCore.Enchants.Power { PowerTask = new SabberStoneCore.Tasks.SimpleTasks.CustomTask((g, c, s, t, stack) => {
            Generic.Draw(c);
            g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, s.Id, "", -1, 0));
            g.TaskQueue.StartEvent();
            throw new InvalidOperationException("broken on purpose");
        }) };
        foreach (bool live in new[] { false, true })
        {
            var game = Stage863();
            var me = game.Player1;
            var failed = new List<string>();
            if (live) game.EffectFailed = (source, error) => failed.Add(((IPlayable)source).Card.Id);
            var spell = Hold902(me, broken);
            int hand = me.HandZone.Count;
            if (!live)
            {
                bool threw = false;
                try { game.Process(PlayCardTask.Any(me, spell)); } catch (Exception) { threw = true; }
                Check(threw, "902: without a live match the failure comes out");
                continue;
            }
            Check(game.Process(PlayCardTask.Any(me, spell)), "902: the play goes on");
            Check(failed.Count == 1 && failed[0] == "CS2_023", "902: the failure is reported once");
            Check(spell.Zone == me.GraveyardZone && me.HandZone.Count == hand, "902: the spell is spent and what it did stays");
            int depth = 0;
            foreach (var row in game.PowerHistory.Last)
            {
                if (row is PowerHistoryBlockStart) depth++;
                if (row is PowerHistoryBlockEnd) depth--;
                Check(depth >= 0, "902: no block ends twice");
            }
            Check(depth == 0, "902: every block is closed (" + depth + ")");
            Check(me.Options().Count > 1, "902: there are plays left");
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId("CS2_182")))), "902: the next card plays");
            End(game); End(game);
            Check(game.State == State.RUNNING && game.TaskQueue.IsEmpty, "902: the turns go on");
        }
        Console.WriteLine("remix 9.2: a card that fails stops itself and the game goes on");
    }

    // A whole new deck comes in with no card flying: no spawn scope, every replacement hidden.
    [GroupProof("remix-902-new-deck")]
    private static void NewDeck902()
    {
        var game = Stage863();
        var me = game.Player1;
        int deck = me.DeckZone.Count;
        Check(deck > 5 && game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId("TIME_707")))), "902: Alternate Reality is cast");
        Check(me.DeckZone.Count == deck, "902: the deck keeps its size");
        Check(!game.PowerHistory.Last.Any(row => row is PowerHistorySubSpellStart start && start.SpellPrefabGuid.Contains("Deck")), "902: nothing flies in");
        foreach (var card in me.DeckZone)
            Check(game.PowerHistory.Last.Any(row => row is PowerHistoryFullEntity full && full.Entity.Id == card.Id && full.Entity.Name == ""
                && full.Entity.Tags[GameTag.ZONE] == (int)Zone.DECK), "902: the client gets " + card.Id + " hidden in the deck");
        Console.WriteLine("remix 9.2: Alternate Reality's new deck is there with no card in the air");
    }

    [GroupProof("remix-902-discover-neutrals")]
    private static void DiscoverNeutrals902()
    {
        var seen = new HashSet<string>();
        for (int i = 0; i < 12; i++)
        {
            var game = Stage863();
            var me = game.Player1;
            for (int burn = 0; burn < i * 3; burn++) game.Random.Next(7);
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId("SCH_237")))), "902: Athletic Studies is cast");
            var offer = me.Choice.Choices.Select(id => game.IdEntityDic[id].Card).ToArray();
            Check(offer.Length == 3 && offer.All(c => c[GameTag.RUSH] == 1 && (c.Class == me.BaseClass || c.Class == CardClass.NEUTRAL)),
                "902: three Rush minions of the class or neutral: " + string.Join(", ", offer.Select(c => c.Name)));
            foreach (var card in offer) seen.Add(card.Id);
        }
        Check(seen.Count > 6, "902: the offers vary (" + seen.Count + ")");
        Console.WriteLine("remix 9.2: Athletic Studies offered " + seen.Count + " different minions in 12 casts");
    }
}
