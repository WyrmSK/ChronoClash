using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;

// A board transform is a CHANGE_ENTITY. The client never reads a CHANGE_ENTITY as a spell target: Spell.AddMultiplePowerTargets
// (37.0.0.254477) takes the META_DATA TARGET rows of the block whose Data is 0 or the block's source, else TAG_CHANGE rows only.
// Without a TARGET, Evolve's play spell (EvolveGooey_FX, a SuperSpell) had nothing to play on and the minion only swapped its
// art (remix.8.3). Generic.ChangeEntity now publishes the transformed minion as a hit, as damage does (PowerHistory.HitTarget).
internal static class TransformFxHistoryProof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Evolve targets every minion it transforms", Evolve),
            ("Transmute Spirit keeps its one TARGET", TransmuteSpirit),
            ("Master of Evolution keeps its one TARGET", MasterOfEvolution),
            ("Ever-Changing Elixir targets its random pick", EverChangingElixir),
            ("the Evolution relic's transform gets the stand-in swirl", EvolutionRelic),
            ("Lotus Illusionist's self-transform stays untargeted", LotusIllusionist) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS transform FX history: a board transform carries the TARGET the client's spell reads");
    }

    internal static Game Fixture()
    {
        var game = new Game(new GameConfig { RandomSeed = 9, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = CardClass.SHAMAN, Player2HeroClass = CardClass.MAGE, History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    // The entries of one block, nested blocks left out: the task list the client hands to that block's spell.
    internal static List<IPowerHistoryEntry> Own(Game game, BlockType type, int source, int from)
    {
        var result = new List<IPowerHistoryEntry>();
        int depth = 0; bool inside = false;
        foreach (var entry in game.PowerHistory.Full.Skip(from))
        {
            if (!inside)
            {
                if (entry is PowerHistoryBlockStart start && start.BlockType == type && start.Source == source) { inside = true; depth = 1; }
                continue;
            }
            if (entry is PowerHistoryBlockStart) { depth++; continue; }
            if (entry is PowerHistoryBlockEnd && --depth == 0) return result;
            if (depth == 1) result.Add(entry);
        }
        throw new Exception("missing complete " + type + " block of #" + source);
    }

    // Spell.AddMultiplePowerTargets_FromMetaData: every TARGET row with Data 0 or the source, in task order.
    private static List<int> ClientTargets(List<IPowerHistoryEntry> block, int source) => block.OfType<PowerHistoryMetaData>()
        .Where(meta => meta.Type == MetaDataType.TARGET && (meta.Data == 0 || meta.Data == source)).SelectMany(meta => meta.Info).ToList();

    // Each transformed board minion is a target of the block's spell, published before its CHANGE_ENTITY.
    private static void TargetsBeforeTransforms(List<IPowerHistoryEntry> block, int source, params int[] transformed)
    {
        var changes = block.OfType<PowerHistoryChangeEntity>().ToList();
        Check(changes.Select(change => change.Entity.Id).SequenceEqual(transformed),
            "expected CHANGE_ENTITY of [" + string.Join(",", transformed) + "], got [" + string.Join(",", changes.Select(c => c.Entity.Id)) + "]");
        foreach (var change in changes)
        {
            int at = block.IndexOf(change);
            Check(block.Take(at).OfType<PowerHistoryMetaData>().Any(meta => meta.Type == MetaDataType.TARGET
                    && (meta.Data == 0 || meta.Data == source) && meta.Info.Contains(change.Entity.Id)),
                "no TARGET the client reads precedes the CHANGE_ENTITY of #" + change.Entity.Id);
        }
        Check(transformed.All(ClientTargets(block, source).Contains), "the client's spell does not see every transformed minion");
    }

    private static void Evolve()
    {
        var game = Fixture(); var a = Summon(game.Player1, "CS2_182"); var b = Summon(game.Player1, "CS2_120");
        var evolve = Entity.FromCard(game.Player1, Cards.FromId("OG_027"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, evolve)), "play Evolve");
        var power = Own(game, BlockType.POWER, evolve.Id, from);
        TargetsBeforeTransforms(power, evolve.Id, a.Id, b.Id);
        Check(!power.OfType<PowerHistorySubSpellStart>().Any(), "Evolve plays its own spell, no stand-in");
        Check(game.Player1.BoardZone.All(m => m.Card.Cost >= 2), "Evolve still transforms into minions that cost (1) more");
    }

    private static void TransmuteSpirit()
    {
        var game = Fixture();
        new ReplaceHeroPower(Cards.FromId("ICC_481p")).Process(game, game.Player1, game.Player1.Hero, null);
        var target = Summon(game.Player1, "CS2_182");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(HeroPowerTask.Any(game.Player1, target)), "use Transmute Spirit");
        var power = Own(game, BlockType.POWER, game.Player1.Hero.HeroPower.Id, from);
        TargetsBeforeTransforms(power, game.Player1.Hero.HeroPower.Id, target.Id);
        Check(power.OfType<PowerHistoryMetaData>().Count(meta => meta.Type == MetaDataType.TARGET) == 1,
            "the hero power's TARGET is not repeated for its own transform");
    }

    private static void MasterOfEvolution()
    {
        var game = Fixture(); var target = Summon(game.Player1, "CS2_182");
        var master = Entity.FromCard(game.Player1, Cards.FromId("OG_328"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, master, target)), "play Master of Evolution");
        var power = Own(game, BlockType.POWER, master.Id, from);
        TargetsBeforeTransforms(power, master.Id, target.Id);
        Check(power.OfType<PowerHistoryMetaData>().Count(meta => meta.Type == MetaDataType.TARGET) == 1,
            "the battlecry's TARGET is not repeated for its own transform");
    }

    private static void EverChangingElixir()
    {
        var game = Fixture();
        Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_116e"), game.Player1.Hero, game.Player1);
        var elixir = game.IdEntityDic.Values.OfType<Enchantment>().Single(e => e.Card.Id == "ULDA_116e");
        var minion = Summon(game.Player1, "CS2_182");
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(EndTurnTask.Any(game.Player1)), "end the turn");
        var trigger = Own(game, BlockType.TRIGGER, elixir.Id, from);
        TargetsBeforeTransforms(trigger, elixir.Id, minion.Id);
        // ULDA_116e has no CardDef spell: the stand-in swirl (SubSpellRecipes) runs on the minion, from the owner's hero, and holds
        // the CHANGE_ENTITY in its own task list so the art swaps under it, after the TARGET.
        var sub = trigger.OfType<PowerHistorySubSpellStart>().SingleOrDefault();
        Check(sub != null, "the Elixir's transform has no stand-in sub-spell");
        Check(sub.SpellPrefabGuid == "Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01", "unexpected stand-in " + sub.SpellPrefabGuid);
        Check(sub.Source == game.Player1.Hero.Id && sub.Targets.SequenceEqual(new[] { minion.Id }), "stand-in runs from the hero on the minion");
        int target = trigger.FindIndex(e => e is PowerHistoryMetaData meta && meta.Type == MetaDataType.TARGET);
        int start = trigger.IndexOf(sub), change = trigger.FindIndex(e => e is PowerHistoryChangeEntity);
        int end = trigger.FindIndex(e => e is PowerHistorySubSpellEnd);
        Check(target < start && start < change && change < end, "order TARGET, SUB_SPELL_START, CHANGE_ENTITY, SUB_SPELL_END");
    }

    // remix 8.17: the Elixir was one case of a class. Any enchantment's TRIGGER board transform (the Evolution relic's TRLA_808e,
    // Call of Legends' DALA_735e) has no client trigger spell, so it gets the same stand-in without a recipe of its own.
    private static void EvolutionRelic()
    {
        var game = Fixture();
        Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_808e"), game.Player1.Hero, game.Player1);
        var relic = game.IdEntityDic.Values.OfType<Enchantment>().Single(e => e.Card.Id == "TRLA_808e");
        var minion = Entity.FromCard(game.Player1, Cards.FromId("CS2_182"), zone: game.Player1.HandZone);
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(PlayCardTask.Any(game.Player1, minion)), "play a minion");
        var trigger = Own(game, BlockType.TRIGGER, relic.Id, from);
        // The played minion is the trigger's subject, not a pick: per the TRIGGER contract it gets no TARGET row. The stand-in's
        // SUB_SPELL_START names its own target, which is all the sub-spell reads.
        Check(trigger.OfType<PowerHistoryChangeEntity>().Select(c => c.Entity.Id).SequenceEqual(new[] { minion.Id }), "the relic transforms the minion");
        var sub = trigger.OfType<PowerHistorySubSpellStart>().SingleOrDefault();
        Check(sub != null, "the relic's transform has no stand-in sub-spell");
        Check(sub.SpellPrefabGuid == "Evolve_FX_Fast:c06316dde15ea734585e53c772a32e01", "unexpected stand-in " + sub.SpellPrefabGuid);
        Check(sub.Source == game.Player1.Hero.Id && sub.Targets.SequenceEqual(new[] { minion.Id }), "stand-in runs from the hero on the minion");
        int start = trigger.IndexOf(sub), change = trigger.FindIndex(e => e is PowerHistoryChangeEntity);
        Check(start < change && change < trigger.FindIndex(e => e is PowerHistorySubSpellEnd), "the CHANGE_ENTITY sits inside the stand-in");
    }

    private static void LotusIllusionist()
    {
        var game = Fixture(); var lotus = Summon(game.Player1, "CFM_697");
        lotus.IsExhausted = false;
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(MinionAttackTask.Any(game.Player1, lotus, game.Player2.Hero)), "attack the hero");
        var trigger = Own(game, BlockType.TRIGGER, lotus.Id, from);
        Check(trigger.OfType<PowerHistoryChangeEntity>().Count(change => change.Entity.Id == lotus.Id) == 1, "Lotus Illusionist transforms itself");
        // TRIGGER contract (transport-invariants HistoryShape, retail F:7704): only a selected minion gets a TARGET.
        Check(!trigger.OfType<PowerHistoryMetaData>().Any(meta => meta.Type == MetaDataType.TARGET),
            "a TRIGGER's unselected self-transform publishes no TARGET");
    }

    private static void Check(bool value, string message) { if (!value) throw new Exception(message); }
}
