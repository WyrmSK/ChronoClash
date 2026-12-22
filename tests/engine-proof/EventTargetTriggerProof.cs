using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// remix 12/12: a death, summon or draw trigger must read the entity its event is about (the trigger's own target). Those
// events do not set Game.CurrentEventData: it is empty, or it still holds the enclosing play or attack, so a trigger that
// read it did nothing or acted on the wrong minion (the card session's RLK_538, ETC_107, WW_383 and others). The same
// read was left in Parade Leader, Bonelord Frostwhisper's helper RLK_824, Yogg's YOG_520 and TOY_512's 4/4 promise.
internal static class EventTargetTriggerProof
{
    [GroupProof("event-target-triggers")]
    internal static void Run()
    {
        // DMF_520 Parade Leader: after you summon a Rush minion, give it +2 Attack (summoned, not played).
        var game = ImbueProof.Make(CardClass.WARRIOR);
        var me = game.Player1;
        Core2026Proof.Summon(me, "DMF_520");
        var rush = Core2026Proof.Summon(me, Vanilla(c => c[GameTag.RUSH] == 1));
        Core2026Proof.Check(rush.AttackDamage == rush.Card.ATK + 2, "Parade Leader buffs a summoned Rush minion (" + rush.AttackDamage + ")");

        // RLK_824: after you summon an Undead, give it +1 Attack.
        game = ImbueProof.Make(CardClass.DEATHKNIGHT);
        me = game.Player1;
        Core2026Proof.Summon(me, "RLK_824");
        var undead = Core2026Proof.Summon(me, Vanilla(c => c.IsRace(Race.UNDEAD)));
        Core2026Proof.Check(undead.AttackDamage == undead.Card.ATK + 1, "RLK_824 buffs a summoned Undead (" + undead.AttackDamage + ")");

        // YOG_520 Soulburner Varia: after a friendly Undead dies, deal 2 damage to the enemy hero. An enemy Yeti kills it in
        // combat: the attack's event holds the attacker, not the Undead that died.
        game = ImbueProof.Make(CardClass.PRIEST);
        me = game.Player1;
        Core2026Proof.Summon(me, "YOG_520");
        var victim = Core2026Proof.Summon(me, Vanilla(c => c.IsRace(Race.UNDEAD) && c.Health <= 4 && c.ATK < 5));
        Core2026Proof.End(game);
        var killer = Core2026Proof.Summon(me.Opponent, "CS2_182");
        int health = me.Opponent.Hero.Health;
        Core2026Proof.Attack(game, killer, victim);
        Core2026Proof.Check(victim.Zone?.Type == Zone.GRAVEYARD && me.Opponent.Hero.Health == health - 2,
            "YOG_520 sees the friendly Undead that died in combat (enemy hero " + health + " -> " + me.Opponent.Hero.Health + ")");

        // TOY_512e: the next minion summoned this turn is a 4/4 (summoned, not played).
        game = ImbueProof.Make(CardClass.MAGE);
        me = game.Player1;
        Generic.AddEnchantmentBlock(game, Cards.FromId("TOY_512e"), me.Hero, me, game.Turn);
        var next = Core2026Proof.Summon(me, "CS2_231");
        Core2026Proof.Check(next.AttackDamage == 4 && next.Health == 4, "TOY_512 makes the next summoned minion a 4/4 (" + next.AttackDamage + "/" + next.Health + ")");

        Console.WriteLine("PASS event target triggers: summon and death triggers read the minion their event is about (DMF_520, RLK_824, YOG_520, TOY_512)");
    }

    private static string Vanilla(Func<Card, bool> also) => Cards.All
        .Where(c => c.Collectible && c.Type == CardType.MINION && c.Implemented && c.Cost <= 4 && c.ATK > 0 && c.Health > 1
            && c.Power?.PowerTask == null && c.Power?.Trigger == null && c.Power?.Aura == null && c.Power?.DeathrattleTask == null
            && c[GameTag.BATTLECRY] == 0 && c[GameTag.DEATHRATTLE] == 0 && c[GameTag.TRIGGER_VISUAL] == 0 && c[GameTag.AURA] == 0
            && c[GameTag.ELITE] == 0 && also(c))
        .OrderBy(c => c.AssetId).First().Id;
}
