using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.58: the history shape of the second animations batch. Only the shape is proved here; whether the animation looks
// right is for the live game.
internal static class Fx858Proof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Starship: on its pad it has its numbers, its Launch card and one card per piece aboard", ShipOnPad),
            ("Starship: launching puts the pad out, then each piece acts in a block with the launch keyword", ShipLaunch),
            ("Starship: the launch upgrades show on the board and in hand", ShipUpgrades),
            ("Icons: a Spellburst and a Frenzy go out inside their own activation, once", SpentIcons),
            ("Icons: every tag the client draws an icon from is sent when it changes", IconTags),
            ("Icons: a rule that acts for a card with a trigger icon does it in that card's activation", RuleActivations),
            ("Shuffle into the deck: the cards fly in face up when the card's text names them", DeckSpawns),
            ("Locations: an activation the client has nothing for shows something", PlaceCues),
            ("The cards the first batch left show what they do", LeftoverCues),
            ("Hunter shots: the three the plugin keeps off their own missile shoot an arrow", HunterShots),
            ("Spells the client gives only a voice, or nothing: each one shows what it hits or destroys", SilentSpells),
            ("Deathrattles: one the client has nothing for shoots what it hits or destroys", LastShots),
            ("A minion Ohn'ahra plays lands before a relic changes it", LandsFirst) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS FX 8.58: history shape per family");
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    private static Minion Summon(Controller owner, string id) => Fx855Proof.Summon(owner, id);
    private static string Rows(Game game, int from) => Fx855Proof.Rows(game, from);

    // A ship carrying these pieces, each from a minion that died.
    private static (Game Game, Minion Ship) Pad(params string[] pieces)
    {
        var game = Fx855Proof.Fixture();
        foreach (string id in pieces)
        {
            var piece = Summon(game.Player1, id);
            piece.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }
        return (game, game.Player1.BoardZone.Single(StarshipRules.IsShip));
    }

    private static void ShipOnPad()
    {
        var (game, ship) = Pad("SC_409", "SC_403d");
        Check(ship[(GameTag)3563] == 1 && ship[(GameTag)3471] == 0 && ship[(GameTag)3472] == 0, "the ship is on its pad with its numbers shown");
        var panel = game.IdEntityDic.Values.Where(p => p[GameTag.PARENT_CARD] == ship.Id).Select(p => p.Card.Id).ToArray();
        Check(panel.SequenceEqual(new[] { "GDB_905", "SC_409", "SC_403d" }), "the panel lists " + string.Join(",", panel));
        var missiles = game.PowerHistory.Full.OfType<PowerHistorySubSpellStart>().Where(cue => cue.Targets.Contains(ship.Id))
            .Select(cue => cue.SpellPrefabGuid.Split(':')[0]).ToArray();
        Check(missiles.SequenceEqual(new[] { "GDBFX_Starship_Piece_Missile_Overridespawn_Super", "GDBFX_Starship_Piece_Missile_Buff_Super" }),
            "each piece flies to the ship: " + string.Join(",", missiles));
        var option = PowerOptionsBuilder.AllOptions(game, game.Player1.Options()).PowerOptionList.Single(o => o.MainOption?.EntityId == ship.Id);
        Check(option.SubOptions.Count == 1 && game.IdEntityDic[option.SubOptions[0].EntityId].Card.Id == "GDB_905", "the ship launches by its Launch card");
        StarshipRules.CheaperLaunch(game.Player1, 2);
        Check(game.Player1[(GameTag)3640] == 2, "the client is told the discount");
    }

    private static void ShipLaunch()
    {
        var (game, ship) = Pad("SC_409", "SC_403d", "SC_406");
        Summon(game.Player2, "CS2_182"); Summon(game.Player2, "CS2_182");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(new ActivateLocationTask(game.Player1, ship)), "the ship launches");
        var rows = game.PowerHistory.Full.Skip(from).ToList();
        int off = rows.FindIndex(r => r is PowerHistoryTagChange t && t.EntityId == ship.Id && t.Tag == (GameTag)3563 && t.Value == 0);
        int first = rows.FindIndex(r => r is PowerHistoryBlockStart b && b.TriggerKeyword == 4013);
        Check(off >= 0 && first > off, "the pad goes out before a piece acts: " + Rows(game, from));
        var acting = rows.OfType<PowerHistoryBlockStart>().Where(b => b.TriggerKeyword == 4013).ToArray();
        Check(acting.Select(b => b.EffectCardId).SequenceEqual(new[] { "SC_409", "SC_403d", "SC_406" }) && acting.All(b => b.Source == ship.Id), "one block per piece");
        Check(acting[1].EffectIndex == 1, "the Banshee's own missile");
        int cannons = rows.OfType<PowerHistorySubSpellStart>().Count(cue => cue.Source == ship.Id);
        Check(cannons >= 2, "the Missile Pod and the Yamato Cannon fire from the ship: " + Rows(game, from));
        Check(ship[(GameTag)955] == 1 && ship[GameTag.TAG_SCRIPT_DATA_NUM_1] == 3, "the ship's text counts its pieces");
    }

    // The one block that spends this keyword on its source, as NativeMatch.MarkTriggerKeyword looks for it.
    private static bool Spends(Game game, int from, int source, GameTag keyword)
    {
        var open = new Stack<PowerHistoryBlockStart>();
        bool spent = false;
        foreach (var row in game.PowerHistory.Full.Skip(from))
            if (row is PowerHistoryBlockStart start) open.Push(start);
            else if (row is PowerHistoryBlockEnd) open.Pop();
            else if (row is PowerHistoryTagChange tag && tag.EntityId == source && tag.Tag == keyword && tag.Value == 0)
                spent |= open.Count > 0 && open.Peek().BlockType == BlockType.TRIGGER && open.Peek().Source == source;
        return spent;
    }

    private static int Cast(Game game, string id)
    {
        int from = game.PowerHistory.Full.Count;
        var spell = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
        Check(game.Process(new PlayCardTask(game.Player1, spell)), id + " is cast");
        return from;
    }

    private static void SpentIcons()
    {
        const GameTag Spellburst = (GameTag)1427, Frenzy = (GameTag)1637;
        var game = Fx855Proof.Fixture();
        var burst = Summon(game.Player1, "SCH_231");
        int from = Cast(game, "GAME_005");
        Check(Spends(game, from, burst.Id, Spellburst), "the Spellburst goes out in its own block: " + Rows(game, from));
        from = Cast(game, "GAME_005");
        Check(!Spends(game, from, burst.Id, Spellburst), "and only once");
        var mad = Summon(game.Player1, "BAR_020");
        from = game.PowerHistory.Full.Count;
        Generic.DamageCharFunc(game.Player2.Hero, mad, 1, false);
        game.DeathProcessingAndAuraUpdate();
        Check(Spends(game, from, mad.Id, Frenzy), "the Frenzy goes out in its own block: " + Rows(game, from));
        var (sky, ship) = Pad("GDB_104");
        Summon(sky.Player2, "CS2_182");
        sky.Process(new ActivateLocationTask(sky.Player1, ship));
        Check(ship[Spellburst] == 1, "a launched ship shows its piece's Spellburst");
        var copy = StarshipRules.Copy(ship, ship);
        from = Cast(sky, "GAME_005");
        foreach (int spender in new[] { ship.Id, copy.Id })
            Check(Spends(sky, from, spender, Spellburst), "it and its copy spend it: " + Rows(sky, from));
    }

    private static void IconTags()
    {
        var game = Fx855Proof.Fixture();
        var body = Summon(game.Player1, "CS2_182");
        foreach (int icon in new[] { 32, 217, 363, 403, 685, 923, 1427, 1637, 1920, 1944, 2129, 2672, 2821, 2853, 3744, 4414 })
        {
            int from = game.PowerHistory.Full.Count;
            body[(GameTag)icon] = 1; body[(GameTag)icon] = 0;
            Check(game.PowerHistory.Full.Skip(from).OfType<PowerHistoryTagChange>().Count(t => (int)t.Tag == icon) == 2, "tag " + icon + " comes on and goes out");
        }
    }

    private static void DeckSpawns()
    {
        // Three Asteroids in one generic flight; Boomboss's TNT in the enemy's deck; Incindius's Eruptions through its own effect.
        foreach (var (id, token, count, generic) in new[] { ("GDB_435", "GDB_430", 3, true), ("WW_372", "WW_372t", 3, true), ("VAC_321", "VAC_321t", 5, false) })
        {
            var game = Fx855Proof.Fixture();
            int from = Cast(game, id);
            var rows = game.PowerHistory.Full.Skip(from).ToList();
            int flights = rows.OfType<PowerHistorySubSpellStart>().Count(cue => cue.SpellPrefabGuid == PowerHistory.GeneratedShufflePrefab);
            Check(flights == (generic ? 1 : 0), id + " flies its cards together: " + Rows(game, from));
            var made = rows.OfType<PowerHistoryFullEntity>().Where(full => Fx855Proof.Tag(full.Entity, GameTag.ZONE) == (int)Zone.DECK).Select(full => full.Entity.Id).ToArray();
            Check(made.Length == count && made.All(card => rows.OfType<PowerHistoryShowEntity>().Any(show => show.Entity.Id == card && show.Entity.Name == token))
                && made.All(card => rows.OfType<PowerHistoryHideEntity>().Any(hide => hide.EntityID == card)), id + " shows each card, then hides it: " + Rows(game, from));
        }
        // A random card stays face down.
        var sealedGame = Fx855Proof.Fixture();
        var random = Entity.FromCard(sealedGame.Player1, Cards.FromId("CS2_182"));
        int at = sealedGame.PowerHistory.Full.Count;
        Generic.ShuffleIntoDeck(sealedGame.Player1, sealedGame.Player1.Hero, random);
        Check(!sealedGame.PowerHistory.Full.Skip(at).OfType<PowerHistoryShowEntity>().Any(), "a card no text names is not shown");
    }

    private static void LeftoverCues()
    {
        foreach (var (id, aimed, cues) in new (string, bool, (string Prefab, int Count)[])[] {
            ("DRG_037", true, new[] { ("FlikSkyshiv_Battlecry_Primary", 1), ("FlikSkyshiv_Battlecry_Secondary", 3) }),
            ("ULD_717", false, new[] { ("PlagueofFlames_AE_Fullboard", 1), ("PlagueofFlames_Missile", 2) }),
            ("DMF_701t", true, new[] { ("Rock_Missile", 1), ("DunkTank", 1) }),
            ("REV_017t", true, new[] { ("Gigafin_Swallow", 2) }),
            ("RLK_911", false, new[] { ("OverrideSpawn_FromGround", 1) }),
            ("TSC_962", false, new[] { ("Gigafin_Battlecry", 1) }),
            ("YOP_027", true, new[] { ("Physical_Impact_Slam", 2) }) })
        {
            var game = Fx855Proof.Fixture();
            foreach (var controller in new[] { game.Player1, game.Player2 })
            {
                while (controller.BoardZone.Count < 2) Summon(controller, "CS2_182");
                while (controller.HandZone.Count > 0) controller.SetasideZone.Add(controller.HandZone.Remove(controller.HandZone[0]));
            }
            if (id == "RLK_911") Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), zone: game.Player1.HandZone);
            var card = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
            var target = game.Player2.BoardZone[0];
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(new PlayCardTask(game.Player1, card, aimed ? target : null)), id + " is played");
            var sent = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().Select(cue => cue.SpellPrefabGuid).ToArray();
            foreach (var (prefab, count) in cues)
                Check(sent.Count(cue => cue.Contains(prefab)) == count, id + " shows " + prefab + " " + count + " time(s): " + Rows(game, from));
        }
        // Primordial Bulwark's answer to a lethal hit, from its player's portrait.
        var bulwark = Fx855Proof.Fixture();
        var treasure = Entity.FromCard(bulwark.Player1, Cards.FromId("ULDA_045"), zone: bulwark.Player1.SetasideZone);
        treasure.Power.Trigger.Activate(treasure);
        int at = bulwark.PowerHistory.Full.Count;
        Generic.DamageCharFunc(bulwark.Player2.Hero, bulwark.Player1.Hero, 100, false);
        Check(bulwark.Player2.Hero.Damage == 20 && bulwark.PowerHistory.Full.Skip(at).OfType<PowerHistorySubSpellStart>()
            .Any(cue => cue.Source == bulwark.Player1.Hero.Id && cue.Targets.Contains(bulwark.Player2.Hero.Id)), "the 20 damage flies: " + Rows(bulwark, at));
    }

    // remix 8.75: every spell of the 8.75 rows, played: one shot for each hit, or at least one effect when it only destroys.
    private static void SilentSpells()
    {
        var wrong = new List<string>();
        foreach (string id in ("TRL_127 JAM_013 VAC_952 WC_020 DEEP_011 TTN_753 VAC_526 BE_302 AV_224 ONY_010 SW_321 RLK_804 DEEP_003 RLK_843 DED_517 VAC_915 SC_411 "
            + "SCH_514 BE_223 BE_877 VAC_951 MIS_707 TSC_211 RLK_570t3t SW_311 SW_412 TSC_932 TSC_651 DEEP_009 VAC_460 REV_939 REV_307 TIME_619t2 TOY_602 WW_044t "
            + "WC_014 REV_252 JAIL_433 BE_325 CAP_403 CATA_EVENT_402 TLC_235 RLK_537 TTN_932 EDR_531 RLK_570t2 VAC_939").Split(' '))
        {
            var game = Fx855Proof.Fixture();
            foreach (var controller in new[] { game.Player1, game.Player2 })
            {
                while (controller.HandZone.Count > 0) controller.SetasideZone.Add(controller.HandZone.Remove(controller.HandZone[0]));
                foreach (string body in new[] { "EX1_506", "CS2_171", "CS2_182" }) if (!controller.BoardZone.IsFull) Summon(controller, body);
            }
            var friend = Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), zone: game.Player1.HandZone);
            var spell = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
            var plays = game.Player1.Options().Where(t => t is PlayCardTask && t.Source.Id == spell.Id).ToArray();
            if (plays.Length == 0) { wrong.Add(id + " cannot be played"); continue; }
            var play = plays.FirstOrDefault(t => t.Target is Minion m && m.Controller == game.Player2) ?? plays[0];
            int from = game.PowerHistory.Full.Count;
            if (!game.Process(play)) { wrong.Add(id + " is not played"); continue; }
            var rows = game.PowerHistory.Full.Skip(from).ToArray();
            int hits = rows.OfType<PowerHistoryMetaData>().Count(meta => meta.Type == MetaDataType.DAMAGE);
            var cues = rows.OfType<PowerHistorySubSpellStart>().ToArray();
            // A volley is one cue over everything it hits.
            int shots = cues.Where(cue => cue.SpellPrefabGuid.Contains("Missile") || cue.SpellPrefabGuid.Contains("Impact_Small_Green")).Sum(cue => cue.Targets.Count);
            if (hits > 0 && shots != hits) wrong.Add(id + " hits " + hits + " time(s) and shows " + shots);
            if (cues.Length == 0) wrong.Add(id + " shows nothing: " + Rows(game, from));
        }
        Check(wrong.Count == 0, string.Join(Environment.NewLine, wrong));
    }

    private static void HunterShots()
    {
        foreach (string id in new[] { "EX1_617", "OG_061", "LOOT_077" })
        {
            var game = Fx855Proof.Fixture();
            var prey = Summon(game.Player2, "CS2_182");
            var shot = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(game.Player1.Options().First(t => t is PlayCardTask && t.Source.Id == shot.Id && (t.Target == null || t.Target.Id == prey.Id))), id + " is played");
            var cues = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().Where(cue => cue.SpellPrefabGuid.Contains("Missile_Arrow")).ToArray();
            Check(cues.Length == 1 && cues[0].Source == game.Player1.Hero.Id && cues[0].Targets.SequenceEqual(new[] { prey.Id }),
                id + " shoots its target once, from the hero: " + Rows(game, from));
        }
    }

    // remix 8.69: with Call of Legends, the pause comes before the change, and only for a minion an effect plays.
    private static void LandsFirst()
    {
        var game = Fx855Proof.Fixture();
        var me = game.CurrentPlayer;
        Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_735e"), me.Hero, me);
        var source = Summon(me, "CS2_182");
        foreach (bool played in new[] { true, false })
        {
            var minion = (Minion)Entity.FromCard(me, Cards.FromId("CS2_182"), zone: played ? me.DeckZone : null);
            int from = game.PowerHistory.Full.Count;
            if (played) AutoPlayRules.Play(minion, source, drawWhenFull: true);
            else Generic.SummonBlock(game, minion, -1, source);
            var sent = game.PowerHistory.Full.Skip(from).ToList();
            int change = sent.FindIndex(h => h is PowerHistoryChangeEntity), pause = sent.FindIndex(h => h is PowerHistoryMetaData meta && meta.Type == MetaDataType.ARTIFICIAL_PAUSE);
            Check(change > 0 && (played ? pause >= 0 && pause < change : pause < 0), "played " + played + ": " + Rows(game, from));
        }
    }

    // remix 8.68: Humongous Owl and the others.
    private static void LastShots()
    {
        foreach (string id in new[] { "AV_704", "TOY_356", "RLK_029", "BE_550", "RLK_551", "TSC_001", "TIME_603", "REV_251" })
        {
            var game = Fx855Proof.Fixture();
            Summon(game.Player2, "CS2_182");
            var dying = Summon(game.Player1, id);
            int from = game.PowerHistory.Full.Count;
            dying.Destroy();
            game.DeathProcessingAndAuraUpdate();
            var cues = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().ToArray();
            Check(cues.Length == 1 && cues[0].Source == dying.Id && cues[0].Targets.Count == 1, id + " shoots once, from itself: " + Rows(game, from));
        }
    }

    private static void PlaceCues()
    {
        // A card made in hand, a buff, a hit on every enemy, a change nobody sees, and a place whose CardDef names its own spawn.
        foreach (var (id, prefab, count) in new[] { ("JAIL_987", "Lightning_SpawnToHand", 1), ("SC_000", "SpawnToHand_Beast_Paw", 1), ("JAM_009", "BuffImpact_Musical", 2),
            ("SC_019", "AcidGlob", 3), ("SC_751", "Arcane_BuffImpact", 1), ("CATA_301", "BuffImpact_Shadow", 1), ("TIME_890t2", "KarazhantheSanctum_OverrideSpawn", 2) })
        {
            var game = Fx855Proof.Fixture();
            foreach (var controller in new[] { game.Player1, game.Player2 })
                while (controller.BoardZone.Count < 2) Summon(controller, "CS2_182");
            var place = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.BoardZone);
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(game.Player1.Options().First(t => t is ActivateLocationTask && t.Source.Id == place.Id)), id + " is used");
            var cues = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().ToArray();
            Check(cues.Count(cue => cue.Source == place.Id && cue.SpellPrefabGuid.Contains(prefab)) == count, id + " shows from its own place: " + Rows(game, from));
        }
    }

    private static void RuleActivations()
    {
        var game = Fx855Proof.Fixture();
        var keeper = Summon(game.Player1, "VAC_956");
        var place = Entity.FromCard(game.Player1, Cards.FromId("JAIL_987"), zone: game.Player1.BoardZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(game.Player1.Options().First(t => t is ActivateLocationTask && t.Source.Id == place.Id)), "the location is used");
        Check(game.Player1.Hero.Armor == 3 && game.PowerHistory.Full.Skip(from).OfType<PowerHistoryBlockStart>()
            .Any(b => b.Source == keeper.Id && b.TriggerKeyword == (int)GameTag.TRIGGER_VISUAL), "the Housekeeper acts in its own block: " + Rows(game, from));
    }

    private static void ShipUpgrades()
    {
        var (game, ship) = Pad("SC_409");
        var board = Summon(game.Player1, "SC_413");
        var hand = Entity.FromCard(game.Player1, Cards.FromId("SC_413"), zone: game.Player1.HandZone);
        Entity.FromCard(game.Player1, Cards.FromId("SC_413"), zone: game.Player1.DeckZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(new ActivateLocationTask(game.Player1, ship)), "the ship launches");
        Check(board.Card.Id == "SC_413t" && hand.Card.Id == "SC_413t" && game.Player1.DeckZone.All(c => c.Card.Id != "SC_413"), "all three changed");
        foreach (var card in new IPlayable[] { board, hand })
            Check(game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().Any(cue => cue.Targets.Contains(card.Id)
                && cue.SpellPrefabGuid.Contains("Transform")), "the change shows: " + Rows(game, from));
    }
}
