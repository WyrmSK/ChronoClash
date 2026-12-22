using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// 8.25 rules (engine side): Spoils of War's copy costs half the original's Cost, rounded up.
internal static class Remix825RulesProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "825 rules: " + message);

    private static Game Fight(params string[] loadout)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true, Player1Loadout = loadout });
        game.StartGame();
        return game;
    }

    [GroupProof("remix-825-spoils-cost")]
    internal static void SpoilsCost()
    {
        // Cost 6 -> 3, 2 -> 1, 1 -> 1, 0 -> 0 (Wisp).
        foreach (var (id, expect) in new[] { ("CS2_200", 3), ("CS2_120", 1), ("CS2_168", 1), ("CS2_231", 0) })
        {
            var game = Fight(RemixTreasures.Spoils);
            var p = game.Player1;
            var killer = Summon(p, "CS2_182");
            var victim = Summon(game.Player2, id);
            victim.Health = 1;
            Attack(game, killer, victim);
            var copy = p.HandZone.LastOrDefault();
            Ok(copy?.Card.Id == id, id + ": the copy is in hand");
            Ok(copy != null && copy.Cost == expect, id + ": the copy costs " + expect + " (was " + copy?.Cost + ")");
        }
    }

    private static Minion SummonCard(Controller player, Card card)
    {
        var minion = (Minion)Entity.FromCard(player, card);
        Generic.SummonBlock(player.Game, minion, -1, null);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    [GroupProof("remix-825-golden-deathrattle")]
    internal static void GoldenDeathrattle()
    {
        var stooge = Cards.FromId("JAIL_399");
        var variants = new (string Name, Card Card)[] {
            ("plain golden", RunAffixes.Golden(stooge)),
            ("golden with Lifesteal", RunAffixes.Golden(RunAffixes.Apply(stooge, new[] { "lifesteal" }, null, false))),
            ("plus golden with Lifesteal", RunAffixes.Golden(RunAffixes.Apply(stooge, new[] { "lifesteal" }, null, true))),
            ("golden bonus", RunAffixes.Golden(stooge, 2)) };
        foreach (var (name, card) in variants)
        {
            var game = Fight();
            var p = game.Player1;
            var minion = SummonCard(p, card);
            Ok(RunAffixes.IsGolden(minion), name + ": the minion is golden");
            game = Game.LoadSnapshot(game.SaveSnapshot());
            p = game.Player1; minion = p.BoardZone.Single(m => m.Card.Id == "JAIL_399");
            Ok(RunAffixes.IsGolden(minion), name + ": the minion is golden after a snapshot round trip");
            int deck = p.DeckZone.Count;
            Kill(game, minion);
            Ok(p.DeckZone.Count == deck + 4, name + ": the Deathrattle goes off twice (+" + (p.DeckZone.Count - deck) + " cards, wanted +4)");
        }
        var plain = Fight();
        var one = SummonCard(plain.Player1, stooge);
        int before = plain.Player1.DeckZone.Count;
        Kill(plain, one);
        Ok(plain.Player1.DeckZone.Count == before + 2, "a plain Stooge's Deathrattle goes off once");
    }

    [GroupProof("remix-825-generator-pools")]
    internal static void GeneratorPools()
    {
        Ok(Cards.FromId("DRG_010").Power?.PowerTask != null, "Diving Gryphon has its Battlecry");
        // The run's generators draw on the offline pools: none of them lists a card with an effect and no behaviour.
        var game = Fight();
        foreach (var type in new[] { CardType.MINION, CardType.SPELL })
        {
            var past = OfflineCardPools.Candidates(game, CardClass.HUNTER, new OfflinePoolFilter(PoolScope.Past, type: type), 120648);
            Ok(past.Count > 0, "Past " + type + " pool is not empty");
            foreach (var c in past) Ok(!OfflineCardPools.HasUnimplementedEffect(c), "Past pool offers " + c.Id + " " + c.Name + " without behaviour");
        }
    }
}
