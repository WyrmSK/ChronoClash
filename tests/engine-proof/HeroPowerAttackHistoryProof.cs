using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// A Hero Power whose effect makes characters fight sends its POWER block closed before the first attack: the ATTACK and DEATHS
// blocks follow in the Hero Power's PLAY block. The client plays a POWER block's card effect once per task list of the block, and
// a nested ATTACK or DEATHS block cut it into more task lists: Ilza's Arena Expert played again after its fight (13/12, 21/12).
// PowerHistory.EndHeroPowerEffectBeforeAttack. Rules are untouched: the same fights and deaths happen in the same order.
internal static class HeroPowerAttackHistoryProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "hero power attack history: " + message);

    [GroupProof("hero-power-attack-history")]
    internal static void Run()
    {
        // Ilza Grimdrum, Arena Expert: a minion from each deck, hers attacks (TombsOfTerrorBosses ULDA_BOSS_48p).
        Game ilza = Boss("ULDA_BOSS_48h");
        var power = Use(ilza);
        var croc = ilza.Player2.GraveyardZone.Concat(ilza.Player2.BoardZone).FirstOrDefault(p => p.Card.Id == "CS2_120") as Minion;
        var yeti = ilza.Player1.BoardZone.FirstOrDefault(m => m.Card.Id == "CS2_182");
        Check(croc != null && croc.IsDead && yeti != null && yeti.Damage == 2, "Arena Expert: the Crocolisk still fights the Yeti");
        var shape = Shape(ilza, power, attacks: 1);
        Check(shape.PowerRows.Count(e => e is PowerHistoryTagChange { Tag: GameTag.ZONE, Value: (int)Zone.PLAY }) == 2,
            "Arena Expert: both summons stay in the POWER block, where the power's effect shows them");
        Check(shape.After.OfType<PowerHistoryBlockStart>().Any(b => b.BlockType == BlockType.DEATHS),
            "Arena Expert: the Crocolisk's death follows in the PLAY block");

        // Brushwood Centurion, Survival of the Fittest: every friendly minion attacks; the block is empty before the first attack.
        Game brush = Boss("GILA_BOSS_41h");
        Core2026Proof.Summon(brush.Player2, "CS2_182");
        Core2026Proof.Summon(brush.Player2, "CS2_182");
        Core2026Proof.Summon(brush.Player1, "CS2_120");
        Core2026Proof.Summon(brush.Player1, "CS2_120");
        Shape(brush, Use(brush), attacks: 2);

        // Gravekeeper Damph, Grave Mistake: an enchantment on the hero, then the hero attacks up to three minions.
        Game damph = Boss("ULDA_BOSS_36h");
        Core2026Proof.Summon(damph.Player1, "CS2_231");
        Core2026Proof.Summon(damph.Player1, "CS2_231");
        var graveShape = Shape(damph, Use(damph), attacks: 2);
        Check(graveShape.PowerRows.OfType<PowerHistoryFullEntity>().Any(), "Grave Mistake: its enchantment stays in the POWER block");

        // A Hero Power that forces no attack keeps its one POWER block as before (Giant Rat's Rat Race: two Rats).
        Game rat = DungeonRunRound1Proof.Fight("LOOTA_BOSS_18h");
        Core2026Proof.End(rat);
        Mana(rat);
        Shape(rat, Use(rat), attacks: 0);
    }

    private static Game Boss(string hero)
    {
        Game game = DungeonRunRound1Proof.Fight(hero);
        Core2026Proof.End(game);
        Mana(game);
        return game;
    }

    private static void Mana(Game game) { game.Player2.BaseMana = 10; game.Player2.UsedMana = 0; }

    private static (HeroPower Power, int From) Use(Game game)
    {
        int from = game.PowerHistory.Full.Count;
        var task = game.Player2.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(task != null && game.Process(task), "hero power accepted: " + game.Player2.Hero.HeroPower.Card.Id);
        return (game.Player2.Hero.HeroPower, from);
    }

    // The power's PLAY block: one POWER block of the power with no block inside it, then the attacks (each one ATTACK block) and
    // the rest of the effect, balanced.
    private static (List<IPowerHistoryEntry> PowerRows, List<IPowerHistoryEntry> After) Shape(Game game, (HeroPower Power, int From) use,
        int attacks)
    {
        string id = use.Power.Card.Id;
        var entries = game.PowerHistory.Full.Skip(use.From).ToList();
        int play = entries.FindIndex(e => e is PowerHistoryBlockStart { BlockType: BlockType.PLAY } b && b.Source == use.Power.Id);
        Check(play >= 0, id + ": a PLAY block of the power");
        int depth = 0, end = -1;
        for (int i = play; i < entries.Count && end < 0; i++)
        {
            if (entries[i] is PowerHistoryBlockStart) depth++;
            else if (entries[i] is PowerHistoryBlockEnd && --depth == 0) end = i;
        }
        Check(end > play, id + ": the PLAY block closes");
        var inside = entries.GetRange(play + 1, end - play - 1);
        var powers = inside.Select((e, i) => (e, i)).Where(x => x.e is PowerHistoryBlockStart { BlockType: BlockType.POWER } b
            && b.Source == use.Power.Id).Select(x => x.i).ToArray();
        Check(powers.Length == 1, id + ": one POWER block of the power, not " + powers.Length);
        int start = powers[0], close = inside.FindIndex(start + 1, e => e is PowerHistoryBlockStart || e is PowerHistoryBlockEnd);
        Check(close > start && inside[close] is PowerHistoryBlockEnd,
            id + ": no block inside the power's POWER block (it would play the power's effect again after it)");
        var rest = inside.Skip(close + 1).ToList();
        Check(rest.Count(e => e is PowerHistoryBlockStart { BlockType: BlockType.ATTACK }) == attacks,
            id + ": " + attacks + " ATTACK block(s) after the POWER block, inside the PLAY block");
        Check(rest.Count(e => e is PowerHistoryBlockStart) == rest.Count(e => e is PowerHistoryBlockEnd),
            id + ": the blocks after the POWER block are balanced");
        Console.WriteLine("PASS hero power attack history " + id);
        return (inside.GetRange(start + 1, close - start - 1), rest);
    }
}
