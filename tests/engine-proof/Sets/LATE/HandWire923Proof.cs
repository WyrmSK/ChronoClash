using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix 9.23: a card that changes in the hand is the target of its own effect (Corrupt, Infuse, the ranked spells).
// Also what the client needs to show a volley, a repeated explosion, and whether a card asks for a target.
internal static partial class Remix2019Proof
{
#if CLIENT_TRANSPORT
    private static readonly Dictionary<string, string[][]> Own923 = new Dictionary<string, string[][]>();
    private static void Slots923(string id, string[] trigger, params string[] effects) =>
        Own923[id] = new[] { new[] { "" }, new string[0], new string[0], trigger, effects };
    private static (NativeMatch Match, List<PegasusGame.PowerHistoryData> Rows, Controller Me) Wire923()
    {
        var rows = new List<PegasusGame.PowerHistoryData>();
        var match = new NativeMatch((id, message) => { if (message is PegasusGame.PowerHistory sent) rows.AddRange(sent.List); else last923 = message as PegasusGame.EntityChoices ?? last923; }, "mage", "priest", 73);
        match.Start();
        match.SendChoices(last923.Id, new List<int>());
        for (int guard = 0; guard < 2000 && match.Game.CurrentPlayer != match.Game.Player1; guard++) { System.Threading.Thread.Sleep(5); match.TickNpc(); }
        var me = match.Game.Player1;
        Check(match.Game.CurrentPlayer == me, "the player's turn");
        me.BaseMana = 10; me.UsedMana = 0;
        return (match, rows, me);
    }
    private static PegasusGame.EntityChoices last923;
    private static void Private923(NativeMatch match, string name, object argument) => typeof(NativeMatch).GetMethod(name,
        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).Invoke(match, new[] { argument });
    private static void Send923(NativeMatch match)
    {
        Private923(match, "SendHistory", match.Game.PowerHistory.Last);
        match.Game.PowerHistory.Last.Clear();
    }
    private static void Act923(NativeMatch match, PlayerTask task) { Private923(match, "Process", task); Send923(match); }
    private static List<PegasusGame.PowerHistorySubSpellStart> Cues923(List<PegasusGame.PowerHistoryData> rows) =>
        rows.Where(row => row.HasSubSpellStart).Select(row => row.SubSpellStart).ToList();

    [GroupProof("remix-923-hand-wire")]
    private static void HandWire923()
    {
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        try
        {
            string[] corrupt = { "Own_Corrupt_Impact.prefab:0123" };
            string[] shared = { "Corrupt_Upgrade_Impact.prefab:c53c79d778305e34882d938ef11b46d2" };
            foreach (string id in new[] { "DMF_124", "DMF_054", "YOP_025" }) // a minion, a spell, one whose CardDef names no effect
            {
                bool own = id != "YOP_025";
                Slots923(id, own ? corrupt : new string[0]);
                var (match, rows, me) = Wire923();
                var held = Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone);
                var big = Entity.FromCard(me, Cards.FromId("CS2_186"), zone: me.HandZone);
                Send923(match); rows.Clear();
                Act923(match, PlayCardTask.Any(me, big));
                var cue = Cues923(rows).Single(start => start.SpellPrefabGuid == (own ? corrupt : shared)[0]);
                Check(cue.SourceEntityId == held.Id && cue.TargetEntityIds.SequenceEqual(new[] { held.Id }), id + ": the effect fastens itself to the card");
                int at = rows.FindIndex(row => row.HasSubSpellStart && row.SubSpellStart == cue);
                Check(rows[at - 1].HasPowerStart && rows[at - 1].PowerStart.Source == held.Id && rows[at - 1].PowerStart.EffectIndex == -1,
                    id + ": its block starts no second one");
                Check(rows.Skip(at).TakeWhile(row => !row.HasSubSpellEnd).Any(row => row.HasChangeEntity), id + ": the card changes under it");
            }
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        try
        {
            // Corrupted George dies: the boss card whose picture he wears swaps the hero's portrait for Karl's, and he must not.
            Slots923("TRLA_168", new string[0], "GeorgeAndKarlReunion_SubSpell_FX.prefab:a38fb02597889a442a81f6336d317417");
            var (match, rows, me) = Wire923();
            var foe = me.Opponent;
            var george = RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("TRLA_168"));
            var other = RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("CS2_231"));
            other.HasDivineShield = true;
            var kill = Entity.FromCard(me, Cards.FromId("EX1_309"), zone: me.HandZone);
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, kill, george));
            Check(george.Zone == foe.GraveyardZone && !other.HasDivineShield, "George dies and the shields go");
            Check(!Cues923(rows).Any(start => start.SpellPrefabGuid.StartsWith("GeorgeAndKarl")), "George's death leaves the boss's portrait alone");
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        {
            // A sleeping Dozing Dragon keeps its lightning bolt: the client reads it off the listener attached to it.
            var (match, rows, me) = Wire923();
            var dragon = Entity.FromCard(me, Cards.FromId("VAC_511"), zone: me.HandZone);
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, dragon));
            Act923(match, EndTurnTask.Any(me));
            var sent = rows.SelectMany(row => row.HasFullEntity ? row.FullEntity.Tags.Select(tag => (row.FullEntity.Entity, row.FullEntity.Name, tag.Name, tag.Value))
                : row.HasShowEntity ? row.ShowEntity.Tags.Select(tag => (row.ShowEntity.Entity, row.ShowEntity.Name, tag.Name, tag.Value))
                : row.HasTagChange ? new[] { (row.TagChange.Entity, (string)null, row.TagChange.Tag, row.TagChange.Value) } : new (int, string, int, int)[0]).ToList();
            int listener = sent.First(tag => tag.Item2 == "VAC_511e").Item1;
            Check(((Minion)dragon).IsDormant && sent.Where(tag => tag.Item1 == listener && tag.Item3 == (int)GameTag.TRIGGER_VISUAL).Last().Item4 == 1,
                "VAC_511: the bolt stays on while it sleeps, also after it acted");
        }
        // And one that only waits, by turns or for something to happen, has it from its clock.
        foreach (var (sleeping, clock) in new[] { ("TOY_866", "TOY_866e"), ("SW_077", "SW_077e"), ("YOP_021", "BT_737e"), ("TIME_063", "TIME_063e1") })
        {
            var (match, rows, me) = Wire923();
            var minion = Entity.FromCard(me, Cards.FromId(sleeping), zone: me.HandZone); minion.Cost = 0;
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, minion));
            Act923(match, EndTurnTask.Any(me));
            var sent = rows.SelectMany(row => row.HasFullEntity ? row.FullEntity.Tags.Select(tag => (row.FullEntity.Entity, row.FullEntity.Name, tag.Name, tag.Value))
                : row.HasShowEntity ? row.ShowEntity.Tags.Select(tag => (row.ShowEntity.Entity, row.ShowEntity.Name, tag.Name, tag.Value))
                : row.HasTagChange ? new[] { (row.TagChange.Entity, (string)null, row.TagChange.Tag, row.TagChange.Value) } : new (int, string, int, int)[0]).ToList();
            int helper = sent.First(tag => tag.Item2 == clock).Item1;
            Check(((Minion)minion).IsDormant && sent.Where(tag => tag.Item1 == helper && tag.Item3 == (int)GameTag.TRIGGER_VISUAL).Last().Item4 == 1,
                sleeping + ": the bolt is on while it sleeps");
        }
        AuthoredSubSpells.Client = card => Own923.TryGetValue(card, out var own) ? own : null;
        try
        {
            // Heat Wave: one volley over everything it hits, and with Quickdraw no target.
            Slots923("WW_377", new string[0]);
            var (match, rows, me) = Wire923();
            var foe = me.Opponent;
            var wave = Entity.FromCard(me, Cards.FromId("WW_377"), zone: me.HandZone);
            PlayCardTask[] Plays() => me.Options().OfType<PlayCardTask>().Where(play => play.Source == wave).ToArray();
            Check(Plays().Length == 1 && Plays()[0].Target == null, "Heat Wave with Quickdraw: playable on an empty board, with no target");
            for (int i = 0; i < 4; i++) RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("CS2_182"));
            Check(Plays().Length == 1 && Plays()[0].Target == null, "Heat Wave with Quickdraw: asks for no target");
            Send923(match); rows.Clear();
            Act923(match, Plays()[0]);
            Check(foe.BoardZone.All(minion => minion.Damage == 2) && foe.Hero.Damage == 2, "Heat Wave with Quickdraw: 2 to all enemies");
            Check(Cues923(rows).Count == 1 && Cues923(rows)[0].TargetEntityIds.Count == 5, "Heat Wave: one volley over the five, "
                + string.Join("/", Cues923(rows).Select(cue => cue.TargetEntityIds.Count)));

            wave = Entity.FromCard(me, Cards.FromId("WW_377"), zone: me.HandZone);
            Act923(match, EndTurnTask.Any(me)); Act923(match, EndTurnTask.Any(foe));
            Check(Plays().Length == foe.BoardZone.Count && Plays().All(play => play.Target is Minion), "Heat Wave without Quickdraw: asks for a minion");
            foreach (var minion in foe.BoardZone.ToArray()) minion.Destroy();
            match.Game.DeathProcessingAndAuraUpdate();
            Check(Plays().Length == 0, "Heat Wave without Quickdraw: not playable with no enemy minion");

            // A missile that splits its damage still flies one by one.
            Slots923("BE_258", new string[0]);
            var ox = RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("CS2_182")); ox.BaseHealth = 30;
            me.UsedMana = 0;
            var rain = Entity.FromCard(me, Cards.FromId("BE_258"), zone: me.HandZone);
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, rain));
            Check(Cues923(rows).Count == 5, "Astral Rain: five missiles, " + Cues923(rows).Count);
        }
        finally { AuthoredSubSpells.Client = null; Own923.Clear(); }
        // The explosions of a spell that repeats itself: one EFFECT_TIMING row before the hits of each wave.
        foreach (string id in new[] { "RLK_035", "ICC_041", "GIL_825", "AV_222", "BE_283" })
        {
            var (match, rows, me) = Wire923();
            var foe = me.Opponent;
            int step = id == "GIL_825" ? 2 : 1;
            foreach (int health in new[] { 1, 2, 3 }) RemixKit.Summon(match.Game, foe, foe.Hero, Cards.FromId("CS2_182")).BaseHealth = health * step;
            SabberStoneCore.Actions.CorpseRules.Gain(me, 4);
            me.BaseMana = 10; me.UsedMana = 0;
            var blast = Entity.FromCard(me, Cards.FromId(id), zone: me.HandZone);
            Send923(match); rows.Clear();
            Act923(match, PlayCardTask.Any(me, blast));
            Check(foe.BoardZone.Count == 0, id + " clears the board");
            int waves = 0; bool hit = true; var struck = new List<int>();
            foreach (var meta in rows.Where(row => row.HasMetaData).Select(row => row.MetaData))
                if ((int)meta.Type == (int)MetaDataType.EFFECT_TIMING) { waves++; struck.Add(0); }
                else if ((int)meta.Type == (int)MetaDataType.DAMAGE) { if (waves == 0) hit = false; else struck[waves - 1]++; }
            Check(hit && waves >= 3 && struck.Take(3).All(count => count > 0), id + ": a wave is marked before its hits, " + string.Join("/", struck));
        }
        {
            // "If you control another Murloc, deal 2 damage", and a Battlecry that is all Quickdraw: no arrow unless the text happens.
            var (match, rows, me) = Wire923();
            RemixKit.Summon(match.Game, me.Opponent, me.Opponent.Hero, Cards.FromId("CS2_182"));
            me.BaseMana = 10; me.UsedMana = 0;
            var chief = Entity.FromCard(me, Cards.FromId("BAR_040"), zone: me.HandZone);
            var worm = Entity.FromCard(me, Cards.FromId("DEEP_024"), zone: me.HandZone);
            bool Aims(IPlayable card)
            {
                var plays = me.Options().OfType<PlayCardTask>().Where(play => play.Source == card).ToArray();
                Check(plays.Length > 0 && plays.All(play => play.Target != null) == plays.Any(play => play.Target != null), card.Card.Id + " is playable one way");
                return plays[0].Target != null;
            }
            Check(!Aims(chief) && Aims(worm), "the Chieftain alone asks for nothing; Quickdraw asks");
            RemixKit.Summon(match.Game, me, me.Hero, Cards.FromId("CS2_168"));
            Check(Aims(chief), "with another Murloc the Chieftain asks");
            Act923(match, EndTurnTask.Any(me)); Act923(match, EndTurnTask.Any(me.Opponent));
            Check(!Aims(worm), "Quickdraw gone: the Gyreworm asks for nothing");
        }
        {
            // Pyromaniac and Jan'alai with a Hero Power that aims by itself.
            Game Craft(int murlocs, int before, out Minion pyro, out IPlayable janalai)
            {
                var game = new Game(new SabberStoneCore.Config.GameConfig { StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
                    Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
                    Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 7, SkipCoin = true, Player1HeroPowerCard = Cards.FromId("ULDA_Reno_HP3") });
                game.StartGame();
                var me = game.Player1;
                me.BaseMana = 10; me.UsedMana = 0;
                me.NumHeroPowerDamageThisGame = before;
                pyro = RemixKit.Summon(game, me, me.Hero, Cards.FromId("TRL_315"));
                janalai = Entity.FromCard(me, Cards.FromId("TRL_316"), zone: me.HandZone);
                for (int i = 0; i < murlocs; i++) RemixKit.Summon(game, me.Opponent, me.Opponent.Hero, Cards.FromId("CS2_168")).Health = 1;
                return game;
            }
            int killed = 0;
            foreach (int murlocs in new[] { 0, 3, 5 })
            {
                var game = Craft(murlocs, 0, out _, out _);
                var me = game.Player1;
                int hand = me.HandZone.Count, minions = me.Opponent.BoardZone.Count, life = me.Opponent.Hero.Health;
                Check(game.Process(HeroPowerTask.Any(me)), "Arcane Craftiness used");
                int dead = minions - me.Opponent.BoardZone.Count;
                killed += dead;
                Check(me.HandZone.Count - hand == dead, $"Pyromaniac draws for each kill: {dead} killed, {me.HandZone.Count - hand} drawn");
                Check(me.NumHeroPowerDamageThisGame == dead + life - me.Opponent.Hero.Health, "every missile counts for Jan'alai");
            }
            Check(killed > 1, "the missiles killed several");
            foreach (var (before, comes) in new[] { (7, false), (8, true), (9, true), (14, true) })
            {
                var game = Craft(0, before, out _, out var janalai);
                var me = game.Player1;
                game.DeathProcessingAndAuraUpdate();
                Check(janalai[GameTag.TAG_SCRIPT_DATA_NUM_1] == before, "Jan'alai shows the damage dealt");
                Check(PoweredUp.IsMet(janalai) == comes, $"Jan'alai glows at {before}: {comes}");
                Check(game.Process(PlayCardTask.Any(me, janalai)), "Jan'alai played");
                Check(me.BoardZone.Any(m => m.Card.Id == "TRL_316t") == comes, $"Ragnaros after {before} damage: {comes}");
            }
        }
        Console.WriteLine("remix 9.23: the client is told which card of the hand changes, and when each wave begins");
    }
#endif
}
