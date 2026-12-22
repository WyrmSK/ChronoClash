using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// 8.39 card rules (engine side): every "If you control a Secret" card asks one check (SecretRules), and its Battlecry glows in
// hand on it (Hyena Alpha never glowed); every "transform into ones that cost (N) more (keeping their original Cost)" card
// shares one transform (KeptCostTransform), and The Azerite Murloc's new minions keep the old Costs and stay the player's.
internal static class Remix839RulesProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "839 rules: " + message);

    private static Game Fight(string[] deck = null)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = (deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        return game;
    }

    private static IPlayable Added(Controller player, string id)
    {
        var card = Add(player, id);
        player.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    private const string Counterspell = "EX1_287", NobleSacrifice = "EX1_130", Fireball = "CS2_029";

    // Every "Battlecry: If you control a Secret" card of the client's data (facts, base and overlay), and the end-of-turn ones,
    // which are triggers and have no hand glow.
    private static readonly string[] SecretBattlecries = {
        "DAL_086", "DAL_571", "KAR_037", "KAR_092", "TRL_530", "ULD_154", "ULD_293",
        "AV_335", "BAR_876", "BT_711", "DMF_106", "REV_900", "REV_959" };
    private static readonly string[] SecretEndOfTurn = { "EX1_274", "GVG_089", "REV_513" };

    [GroupProof("remix-839-secret-glow")]
    internal static void SecretGlow()
    {
        foreach (string id in SecretBattlecries)
        {
            Ok(PoweredUp.HasCondition(Cards.FromId(id)), id + " has a glow condition");
            var game = Fight();
            var p = game.Player1;
            var card = Added(p, id);
            Ok(!SecretRules.Controls(p) && !PoweredUp.IsMet(card), id + ": dark with no Secret");
            // The opponent's Secret is not the player's.
            game.Player2.SecretZone.Add((Spell)Entity.FromCard(game.Player2, Cards.FromId(NobleSacrifice)));
            Ok(!SecretRules.Controls(p) && !PoweredUp.IsMet(card), id + ": dark with only an enemy Secret");
            Play(game, p, Counterspell);
            Ok(p.SecretZone.Count == 1 && SecretRules.Controls(p) && PoweredUp.IsMet(card), id + ": glows with a Secret");
            var reloaded = Game.LoadSnapshot(game.SaveSnapshot());
            Ok(PoweredUp.IsMet((IPlayable)reloaded.IdEntityDic[card.Id]), id + ": glows after a snapshot round trip");
        }
        foreach (string id in SecretEndOfTurn)
            Ok(!PoweredUp.HasCondition(Cards.FromId(id)), id + ": an end-of-turn trigger has no hand glow");

        // The effects ask the same check: Hyena Alpha, Occult Conjurer, Ram Tamer, Cloud Prince.
        foreach (bool secret in new[] { false, true })
        {
            var game = Fight();
            var p = game.Player1;
            if (secret) Play(game, p, Counterspell);
            int board = p.BoardZone.Count;
            Play(game, p, "ULD_154");
            int hyenas = p.BoardZone.Count(m => m.Card.Id == "ULD_154t");
            Ok(hyenas == (secret ? 2 : 0) && p.BoardZone.Count == board + 1 + hyenas,
                "Hyena Alpha " + (secret ? "with" : "without") + " a Secret: " + hyenas + " Hyenas");
            Play(game, p, "DMF_106");
            Ok(p.BoardZone.Count(m => m.Card.Id == "DMF_106") == (secret ? 2 : 1), "Occult Conjurer copies itself only with a Secret");
            var ram = (Minion)Play(game, p, "AV_335");
            Ok(ram.AttackDamage == ram.Card.ATK + (secret ? 1 : 0) && ram.HasStealth == secret, "Ram Tamer grows and hides only with a Secret");
            int health = game.Player2.Hero.Health;
            var prince = Add(p, "ULD_293");
            Ok(prince.ValidPlayTargets.Any() == secret, "Cloud Prince asks for a target only with a Secret");
            PlayEntity(game, p, prince, secret ? game.Player2.Hero : null);
            Ok(game.Player2.Hero.Health == health - (secret ? 6 : 0), "Cloud Prince deals 6 only with a Secret");
        }
        System.Console.WriteLine("PASS 839 rules: " + SecretBattlecries.Length
            + " \"If you control a Secret\" Battlecries glow on SecretRules, also after a snapshot; their effects ask the same check");
    }

    [GroupProof("remix-839-kept-cost")]
    internal static void KeptCost()
    {
        // The Azerite Murloc: each other minion becomes one that costs (3) more, keeps the old Cost, and is the player's, in
        // the same place. The opponent's board is not touched.
        foreach (bool reload in new[] { false, true })
        {
            var game = Fight();
            var p = game.Player1;
            var olds = new[] { Summon(p, "CS2_168"), Summon(p, "CS2_120"), Summon(p, "CS2_182") };
            int[] costs = olds.Select(m => m.Cost).ToArray();
            var theirs = Summon(game.Player2, "CS2_120");
            int history = game.PowerHistory.Full.Count;
            var murloc = (Minion)Play(game, p, "DEEP_999t5");
            if (reload)
            {
                game = Game.LoadSnapshot(game.SaveSnapshot());
                p = game.Player1;
                murloc = (Minion)game.IdEntityDic[murloc.Id];
                theirs = (Minion)game.IdEntityDic[theirs.Id];
            }
            var made = p.BoardZone.Where(m => m != murloc).ToArray();
            Ok(made.Length == olds.Length && murloc.Card.Id == "DEEP_999t5", "Azerite Murloc: three other minions on the board");
            for (int i = 0; i < made.Length; i++)
            {
                var minion = made[i];
                string what = "Azerite Murloc: the " + costs[i] + "-Cost minion";
                Ok(minion.Id != olds[i].Id && minion.Card.Type == CardType.MINION && minion.Card.Cost == costs[i] + 3,
                    what + " became a " + (costs[i] + 3) + "-Cost minion (" + minion.Card.Id + ", " + minion.Card.Cost + ")");
                Ok(minion.Cost == costs[i], what + " keeps its Cost (" + minion.Cost + ")");
                Ok(minion.AppliedEnchantments?.Any(e => e.Card.Id == "DEEP_999t5e") == true, what + " carries Azerite Shimmer");
                Ok(minion.Controller == p && minion.Zone == p.BoardZone && minion[GameTag.CONTROLLER] == p.PlayerId
                    && !game.Player2.BoardZone.Contains(minion), what + " is the player's, on the player's board");
                if (!reload)
                {
                    var shown = game.PowerHistory.Full.Skip(history).OfType<PowerHistoryFullEntity>()
                        .Where(e => e.Entity.Id == minion.Id).ToArray();
                    Ok(shown.Length > 0 && shown.All(e => !e.Entity.Tags.TryGetValue(GameTag.CONTROLLER, out int c) || c == p.PlayerId),
                        what + ": its FULL_ENTITY names the player as controller");
                }
            }
            Ok(made.Select(m => m.ZonePosition).SequenceEqual(made.Select(m => m.ZonePosition).OrderBy(x => x))
                && made.Select(m => m.Card.Cost - 3).SequenceEqual(costs), "Azerite Murloc: the new minions stand where the old ones did");
            Ok(game.Player2.BoardZone.Count == 1 && game.Player2.BoardZone.Contains(theirs) && theirs.Card.Id == "CS2_120",
                "Azerite Murloc: the opponent's minion is not transformed");
        }

        // The Stars Align: minions in hand, Fate of the Stars.
        {
            var game = Fight();
            var p = game.Player1;
            var held = new[] { Added(p, "CS2_120"), Added(p, "CS2_182") };
            int[] costs = held.Select(c => c.Cost).ToArray();
            Play(game, p, "TTN_485");
            for (int i = 0; i < held.Length; i++)
                Ok(held[i].Zone == p.HandZone && held[i].Card.Cost == costs[i] + 3 && held[i].Cost == costs[i]
                    && held[i].AppliedEnchantments?.Any(e => e.Card.Id == "TTN_485e1") == true,
                    "The Stars Align: a " + costs[i] + "-Cost minion in hand became a " + held[i].Card.Cost + "-Cost one costing (" + held[i].Cost + ")");
        }

        // Energy Shaper: spells in hand (the client has no enchantment for it: the Cost is set on the card).
        {
            var game = Fight();
            var p = game.Player1;
            var held = Added(p, Fireball);
            Play(game, p, "RLK_545");
            Ok(held.Zone == p.HandZone && held.Card.Cost == 7 && held.Card.Type == CardType.SPELL && held.Cost == 4,
                "Energy Shaper: Fireball became a 7-Cost spell costing (" + held.Cost + ")");
        }

        // Deck of Lunacy: spells in the deck, Sanity Renounced.
        {
            var game = Fight(Enumerable.Repeat(Fireball, 10).ToArray());
            var p = game.Player1;
            var stored = p.DeckZone.ToArray();
            Play(game, p, "DMF_108");
            Ok(stored.All(c => c.Zone == p.DeckZone && c.Card.Cost == 7 && c.Cost == 4
                && c.AppliedEnchantments?.Any(e => e.Card.Id == "DMF_108e") == true),
                "Deck of Lunacy: every Fireball in the deck became a 7-Cost spell costing (4)");
        }
        System.Console.WriteLine("PASS 839 rules: Azerite Murloc, The Stars Align, Energy Shaper and Deck of Lunacy keep the original Costs (KeptCostTransform); the Murloc's minions stay the player's");
    }
}
