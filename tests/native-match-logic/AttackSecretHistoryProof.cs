using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.17. A Freezing Trap returned the attacker to its owner's hand, and the Wandering Monster played after it still
// summoned and redirected that attack onto the card now hidden in the hand; the client then lost the enemy hero and its hero
// power from the board. Retail cancels the attack once the attacker has left play, and the Secrets still waiting stay
// unrevealed (Actions/AttackSecretRules). Also here: the POWER slot a played card's effect is read from (PlayEffectSlots).
internal static class AttackSecretHistoryProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Wandering Monster waits once Freezing Trap returned the attacker", TrapThenMonster),
            ("Wandering Monster alone still redirects the attack", MonsterAlone),
            ("a POWER effect moves to slot 1 only when slot 0 is empty", EffectSlots) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS attack secrets: a cancelled attack leaves the waiting Secrets unrevealed");
    }

    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    // Player 1 sets the given Secrets in order; Player 2's minion then attacks Player 1's hero.
    private static (Game Game, Minion Attacker, IPlayable[] Secrets, int From) AttackInto(params string[] secrets)
    {
        var game = TransformFxHistoryProof.Fixture();
        var played = secrets.Select(id => Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone)).ToArray();
        foreach (var secret in played) Check(game.Process(PlayCardTask.Any(game.Player1, secret)), "set " + secret.Card.Id);
        var attacker = Summon(game.Player2, "CS2_182");
        Check(game.Process(EndTurnTask.Any(game.Player1)), "end the turn");
        attacker.IsExhausted = false;
        int from = game.PowerHistory.Full.Count;
        game.Process(MinionAttackTask.Any(game.Player2, attacker, game.Player1.Hero));
        return (game, attacker, played, from);
    }

    private static void TrapThenMonster()
    {
        var (game, attacker, secrets, from) = AttackInto("EX1_611", "LOOT_079");
        var trap = secrets[0]; var monster = secrets[1];
        Check(attacker.Zone == game.Player2.HandZone, "Freezing Trap returns the attacker to its owner's hand");
        Check(monster.Zone == game.Player1.SecretZone, "Wandering Monster stays set");
        Check(game.Player1.BoardZone.Count == 0, "Wandering Monster summons nothing");
        var history = game.PowerHistory.Full.Skip(from).ToList();
        Check(history.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.TRIGGER && b.Source == trap.Id), "Freezing Trap is revealed");
        Check(!history.OfType<PowerHistoryBlockStart>().Any(b => b.Source == monster.Id), "Wandering Monster publishes no block");
        Check(!history.OfType<PowerHistoryTagChange>().Any(t => t.Tag == GameTag.PROPOSED_DEFENDER && t.Value != 0 && t.Value != game.Player1.Hero.Id),
            "no attack is redirected");
        Check(!history.OfType<PowerHistoryFullEntity>().Any(f => f.Entity.Id != attacker.Id && f.Entity.Tags.TryGetValue(GameTag.ZONE, out int zone)
            && zone == (int)Zone.PLAY), "no minion enters play");
    }

    private static void MonsterAlone()
    {
        var (game, attacker, secrets, from) = AttackInto("LOOT_079");
        var monster = secrets[0];
        Check(monster.Zone != game.Player1.SecretZone, "Wandering Monster is revealed");
        var history = game.PowerHistory.Full.Skip(from).ToList();
        Check(history.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.TRIGGER && b.Source == monster.Id), "Wandering Monster's TRIGGER block");
        Check(history.OfType<PowerHistoryTagChange>().Any(t => t.Tag == GameTag.PROPOSED_DEFENDER && history.OfType<PowerHistoryFullEntity>().Any(f => f.Entity.Id == t.Value && f.Entity.Tags.TryGetValue(GameTag.CONTROLLER, out int owner) && owner == game.Player1.PlayerId)),
            "the attack is redirected onto the summoned minion");
    }

    // The client reads a POWER block's effect from CardDef play effect slot EffectIndex (0: m_PlayEffectDef, n: the n-th
    // additional). Thrall, Deathseer and the other Death Knight heroes keep theirs only in additional slot 1.
    private static void EffectSlots()
    {
        Check(PlayEffectSlots.PowerEffectIndex(0, -1, primarySpell: false, additionalSpell: true) == 1, "slot 0 empty, slot 1 full: 1");
        Check(PlayEffectSlots.PowerEffectIndex(0, -1, primarySpell: true, additionalSpell: true) == 0, "slot 0 full: 0");
        Check(PlayEffectSlots.PowerEffectIndex(0, -1, primarySpell: false, additionalSpell: false) == 0, "both empty: 0");
        Check(PlayEffectSlots.PowerEffectIndex(0, 1, primarySpell: false, additionalSpell: true) == 0, "a sub-option keeps its own effect");
        Check(PlayEffectSlots.PowerEffectIndex(2, -1, primarySpell: false, additionalSpell: true) == 2, "an explicit slot stays");
        var previous = PlayEffectSlots.ClientSlots;
        try
        {
            PlayEffectSlots.ClientSlots = id => id == "ICC_481" ? (false, true) : id == "BAD" ? throw new InvalidOperationException() : null;
            Check(PlayEffectSlots.PowerEffectIndex("ICC_481", 0, -1) == 1, "Thrall, Deathseer plays from slot 1");
            Check(PlayEffectSlots.PowerEffectIndex("CS2_182", 0, -1) == 0, "unknown slots keep 0");
            Check(PlayEffectSlots.PowerEffectIndex("BAD", 0, -1) == 0, "an unreadable CardDef keeps 0");
            Check(PlayEffectSlots.PowerEffectIndex(null, 0, -1) == 0, "no card keeps 0");
            PlayEffectSlots.ClientSlots = null;
            Check(PlayEffectSlots.PowerEffectIndex("ICC_481", 0, -1) == 0, "no client keeps 0");
        }
        finally { PlayEffectSlots.ClientSlots = previous; }
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
