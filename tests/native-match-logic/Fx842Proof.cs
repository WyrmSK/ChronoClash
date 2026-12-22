using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.42 "animaciones sin blanco", engine side: every family's FX block names the card its effect lands on, as the client's
// spell reads it (a META_DATA TARGET with Data 0 or the block's source, before the effect), and the header Target the plugin
// sends for a TRIGGER block (TriggerPresentationRules.AimedTarget, the rule NativeMatch applies) is that card, never the
// event's card. Families: random damage (split, per hit, from a trigger), Deathrattles with a target, control steal,
// resurrect and Discover-summon from the dead, a board AoE spell with a follow-up trigger.
internal static class Fx842Proof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("random damage: Tainted Remnant's seven split hits each name their victim", TaintedRemnant),
            ("random damage: Arcane Missiles keeps a TARGET per missile", ArcaneMissiles),
            ("random damage from a trigger: Knife Juggler's knife is aimed at its victim", KnifeJuggler),
            ("AoE spell + trigger: Haleh's hits after Deathborne name their victims and the header is re-aimed", DeathborneHaleh),
            ("Deathrattle with a target: Soldier of Ragnaros killed in combat names its victim", SoldierOfRagnaros),
            ("control steal: Sylvanas's Deathrattle names the stolen minion", SylvanasSpell),
            ("control steal: Sylvanas killed in combat names the stolen minion", SylvanasCombat),
            ("control steal: Mind Control keeps one TARGET", MindControl),
            ("resurrect: Resurrect names the minion it brings back", Resurrect),
            ("Discover + summon from the dead: Eternal Servitude names the minion it summons", EternalServitude) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS FX 8.42: every family's FX block names its target");
    }

    private static Game Fixture() => TransformFxHistoryProof.Fixture();
    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static int Play(Game game, string id, ICharacter target = null)
    {
        var card = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, card, target)), "play " + id);
        return from;
    }

    private static int Attack(Game game, Minion attacker, ICharacter defender)
    {
        attacker.IsExhausted = false;
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(MinionAttackTask.Any(game.Player1, attacker, defender)), "attack with " + attacker.Card.Id);
        return from;
    }

    // The block of `type` from `source` that starts first after `from`: its start, and its own rows (nested blocks left out).
    private static (PowerHistoryBlockStart Start, List<IPowerHistoryEntry> Rows, int At) Block(Game game, BlockType type, int source, int from,
        int? keyword = null)
    {
        var full = game.PowerHistory.Full;
        for (int at = from; at < full.Count; at++)
        {
            if (!(full[at] is PowerHistoryBlockStart start) || start.BlockType != type || start.Source != source
                || keyword.HasValue && start.TriggerKeyword != keyword) continue;
            var rows = new List<IPowerHistoryEntry>();
            for (int next = at + 1, depth = 0; next < full.Count; next++)
            {
                if (full[next] is PowerHistoryBlockStart) { depth++; continue; }
                if (full[next] is PowerHistoryBlockEnd) { if (depth-- == 0) return (start, rows, at); continue; }
                if (depth == 0) rows.Add(full[next]);
            }
            throw new Exception("open " + type + " block of #" + source);
        }
        throw new Exception("no " + type + " block of #" + source);
    }

    // Each DAMAGE of the block is preceded by a TARGET (Data 0 or the source) that names its victim, and the victims are listed.
    private static List<int> TargetedHits(List<IPowerHistoryEntry> rows, int source)
    {
        var victims = new List<int>();
        var named = new List<int>();
        foreach (var row in rows.OfType<PowerHistoryMetaData>())
        {
            if (row.Type == MetaDataType.TARGET && (row.Data == 0 || row.Data == source)) named.AddRange(row.Info);
            else if (row.Type == MetaDataType.DAMAGE)
                foreach (int victim in row.Info)
                {
                    Check(named.Remove(victim), "the hit on #" + victim + " has no TARGET before it");
                    victims.Add(victim);
                }
        }
        return victims;
    }

    private static List<int> Targets(List<IPowerHistoryEntry> rows, int source) => rows.OfType<PowerHistoryMetaData>()
        .Where(m => m.Type == MetaDataType.TARGET && (m.Data == 0 || m.Data == source)).SelectMany(m => m.Info).ToList();

    // The header Target the plugin sends for the TRIGGER block at `at` (NativeMatch.AimUntouchedTriggerTargets' rule).
    private static int SentTarget(Game game, int at)
    {
        var rows = game.PowerHistory.Full.Select(AimRow).ToList();
        return TriggerPresentationRules.AimedTarget(rows, at, id => game.IdEntityDic.TryGetValue(id, out var e) && e is ICharacter);
    }

    private static TriggerPresentationRules.AimRow AimRow(IPowerHistoryEntry entry)
    {
        switch (entry)
        {
            case PowerHistoryBlockStart start: return TriggerPresentationRules.AimRow.BlockStart((int)start.BlockType, start.Source, start.Target);
            case PowerHistoryBlockEnd: return TriggerPresentationRules.AimRow.BlockEnd();
            case PowerHistoryTagChange tag: return new TriggerPresentationRules.AimRow { Entity = tag.EntityId, Tag = (int)tag.Tag };
            case PowerHistoryMetaData meta: return new TriggerPresentationRules.AimRow { MetaType = (int)meta.Type, MetaData = meta.Data, Info = meta.Info.ToArray() };
            case PowerHistoryFullEntity full: return new TriggerPresentationRules.AimRow { Entity = full.Entity.Id, Created = true,
                Attached = full.Entity.Tags.TryGetValue(GameTag.ATTACHED, out int a) ? a : 0 };
            case PowerHistoryShowEntity show: return new TriggerPresentationRules.AimRow { Entity = show.Entity.Id };
            case PowerHistoryChangeEntity change: return new TriggerPresentationRules.AimRow { Entity = change.Entity.Id };
            case PowerHistoryHideEntity hide: return new TriggerPresentationRules.AimRow { Entity = hide.EntityID };
            case PowerHistorySubSpellStart sub: return new TriggerPresentationRules.AimRow { Info = sub.Targets.ToArray() };
            default: return new TriggerPresentationRules.AimRow();
        }
    }

    private static void TaintedRemnant()
    {
        var game = Fixture();
        Summon(game.Player2, "CS2_182");
        game.Player1[GameTag.NUM_ELEMENTAL_PLAYED_LAST_TURN] = 1;
        int from = Play(game, "YOG_519");
        var remnant = game.Player1.BoardZone.Single(m => m.Card.Id == "YOG_519");
        var (_, rows, _) = Block(game, BlockType.POWER, remnant.Id, from);
        Check(TargetedHits(rows, remnant.Id).Count == 7, "seven hits");
    }

    private static void ArcaneMissiles()
    {
        var game = Fixture();
        Summon(game.Player2, "CS2_182");
        int from = Play(game, "EX1_277");
        var missiles = game.Player1.GraveyardZone.Last();
        var (_, rows, _) = Block(game, BlockType.POWER, missiles.Id, from);
        Check(TargetedHits(rows, missiles.Id).Count == 3, "three missiles");
    }

    private static void KnifeJuggler()
    {
        var game = Fixture();
        var juggler = Summon(game.Player1, "NEW1_019");
        int from = Play(game, "CS2_120");
        var (start, rows, at) = Block(game, BlockType.TRIGGER, juggler.Id, from);
        var victims = TargetedHits(rows, juggler.Id);
        Check(victims.Count == 1 && start.Target != victims[0], "the engine heads the knife with the summoned minion");
        Check(SentTarget(game, at) == victims[0], "the knife is sent aimed at its victim");
    }

    private static void DeathbornHalehSetup(out Game game, out Minion haleh, out int from)
    {
        game = Fixture();
        haleh = Summon(game.Player1, "ONY_007");
        Summon(game.Player2, "CS2_120");
        Summon(game.Player2, "CS2_168");
        from = Play(game, "REV_840");
    }

    private static void DeathborneHaleh()
    {
        DeathbornHalehSetup(out var game, out var haleh, out int from);
        var spell = game.Player1.GraveyardZone.First(p => p.Card.Id == "REV_840");
        var (_, aoe, _) = Block(game, BlockType.POWER, spell.Id, from);
        Check(TargetedHits(aoe, spell.Id).Count >= 3, "Deathborne names every minion it hits");
        var (start, rows, at) = Block(game, BlockType.TRIGGER, haleh.Id, from);
        var victims = TargetedHits(rows, haleh.Id);
        Check(victims.Count == 4, victims.Count + " of Haleh's hits name their victim, not four");
        Check(start.Target == spell.Id && SentTarget(game, at) == victims[0], "Haleh's block is sent aimed at its first victim, not at the spell");
    }

    private static void SoldierOfRagnaros()
    {
        var game = Fixture();
        var soldier = Summon(game.Player1, "CATA_580t");
        var ogre = Summon(game.Player2, "CS2_200");
        int from = Attack(game, soldier, ogre);
        var (start, rows, at) = Block(game, BlockType.TRIGGER, soldier.Id, from, (int)GameTag.DEATHRATTLE);
        var victims = TargetedHits(rows, soldier.Id);
        Check(victims.Count == 1, "one hit");
        int sent = SentTarget(game, at);
        Console.WriteLine("  Soldier of Ragnaros Deathrattle header " + start.Target + " sent as " + sent + ", victim " + victims[0]);
        Check(sent == 0 || sent == victims[0], "the Deathrattle is sent aimed at its victim or with the header the client skips (" + start.Target + "->" + sent + ")");
    }

    private static void SylvanasSpell()
    {
        var game = Fixture();
        var sylvanas = Summon(game.Player1, "EX1_016");
        var yeti = Summon(game.Player2, "CS2_182");
        int from = Play(game, "CS2_029", sylvanas);
        var (_, rows, _) = Block(game, BlockType.TRIGGER, sylvanas.Id, from, (int)GameTag.DEATHRATTLE);
        Check(yeti.Controller == game.Player1, "Sylvanas took the Yeti");
        int target = rows.FindIndex(r => r is PowerHistoryMetaData m && m.Type == MetaDataType.TARGET && m.Info.Contains(yeti.Id));
        int control = rows.FindIndex(r => r is PowerHistoryTagChange t && t.EntityId == yeti.Id && t.Tag == GameTag.CONTROLLER);
        Check(target >= 0 && target < control, "a TARGET names the stolen minion before it changes hands");
    }

    private static void SylvanasCombat()
    {
        var game = Fixture();
        var sylvanas = Summon(game.Player1, "EX1_016");
        var ogre = Summon(game.Player2, "CS2_200");
        int from = Attack(game, sylvanas, ogre);
        var (start, rows, at) = Block(game, BlockType.TRIGGER, sylvanas.Id, from, (int)GameTag.DEATHRATTLE);
        Check(ogre.Controller == game.Player1, "Sylvanas took the Ogre");
        Check(Targets(rows, sylvanas.Id).SequenceEqual(new[] { ogre.Id }), "the stolen Ogre is the block's TARGET");
        int sent = SentTarget(game, at);
        Console.WriteLine("  Sylvanas Deathrattle header " + start.Target + " sent as " + sent + ", stolen " + ogre.Id);
        Check(sent == 0 || sent == ogre.Id, "the block is sent aimed at the stolen minion (" + start.Target + "->" + sent + ")");
    }

    private static void MindControl()
    {
        var game = Fixture();
        var yeti = Summon(game.Player2, "CS2_182");
        int from = Play(game, "CS1_113", yeti);
        var spell = game.Player1.GraveyardZone.Last();
        var (_, rows, _) = Block(game, BlockType.POWER, spell.Id, from);
        Check(Targets(rows, spell.Id).SequenceEqual(new[] { yeti.Id }), "Mind Control names its target once");
    }

    private static void Resurrect()
    {
        var game = Fixture();
        var croc = Summon(game.Player1, "CS2_120");
        Play(game, "CS2_029", croc);
        int from = Play(game, "BRM_017");
        var spell = game.Player1.GraveyardZone.Last(p => p.Card.Id == "BRM_017");
        var (_, rows, _) = Block(game, BlockType.POWER, spell.Id, from);
        var revived = game.Player1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        int created = rows.FindIndex(r => r is PowerHistoryFullEntity f && f.Entity.Id == revived.Id);
        int target = rows.FindIndex(r => r is PowerHistoryMetaData m && m.Type == MetaDataType.TARGET && m.Info.Contains(revived.Id));
        Check(created >= 0 && target > created, "a TARGET names the revived minion once it exists");
    }

    private static void EternalServitude()
    {
        var game = Fixture();
        var croc = Summon(game.Player1, "CS2_120");
        Play(game, "CS2_029", croc);
        int from = Play(game, "ICC_213");
        Check(game.Player1.Choice != null, "Eternal Servitude offers a choice");
        game.Process(ChooseTask.Pick(game.Player1, game.Player1.Choice.Choices[0]));
        var spell = game.Player1.GraveyardZone.Last(p => p.Card.Id == "ICC_213");
        var revived = game.Player1.BoardZone.Single(m => m.Card.Id == "CS2_120");
        var full = game.PowerHistory.Full;
        int created = full.FindIndex(from, r => r is PowerHistoryFullEntity f && f.Entity.Id == revived.Id
            || r is PowerHistoryTagChange t && t.EntityId == revived.Id && t.Tag == GameTag.ZONE && t.Value == (int)Zone.PLAY);
        int target = full.FindIndex(from, r => r is PowerHistoryMetaData m && m.Type == MetaDataType.TARGET && m.Info.Contains(revived.Id)
            && (m.Data == 0 || m.Data == spell.Id));
        Check(created >= 0 && target > created, "a TARGET of the spell names the summoned minion once it is on the board");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
