using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// 8.37 card rules (engine side): "the next spell you cast this turn costs less" discounts spells only, is spent by the cast
// and ends with the turn (Auras/NextSpellDiscount.cs); "costs (N) less, but not less than (M)" shares one clamp
// (CostRules.FlooredReduction); Finale, Manathirst and Quickdraw cards glow in hand when the effect would go off
// (KeywordRules, read by PoweredUp).
internal static class Remix837RulesProof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "837 rules: " + message);

    private static Game Fight(string[] deck = null, string treasure = null)
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroCard = Cards.FromId("LOOTA_BOSS_42h"), Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = (deck ?? Enumerable.Repeat("CS2_182", 20).ToArray()).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true,
            Player1Loadout = treasure == null ? null : new[] { treasure } });
        game.StartGame();
        return game;
    }

    private static IPlayable Added(Controller player, string id)
    {
        var card = Add(player, id);
        player.Game.DeathProcessingAndAuraUpdate();
        return card;
    }

    private static void Grant(Game game, string mark)
    {
        Generic.AddEnchantmentBlock(game, Cards.FromId(mark), game.Player1.Hero, game.Player1);
        game.DeathProcessingAndAuraUpdate();
    }

    private static ICharacter TargetOf(Game game, IPlayable spell) =>
        spell.Card.PlayRequirements?.ContainsKey(PlayReq.REQ_TARGET_TO_PLAY) == true ? game.Player2.Hero : null;

    private const string Fireball = "CS2_029", Frostbolt = "CS2_024", Counterspell = "EX1_287", Consecration = "CS2_093";

    // mark, a spell it discounts, that spell's Cost under it, a spell it leaves alone (null: none), "this turn".
    private static readonly (string Mark, string Spell, int Cost, string Other, bool ThisTurn)[] NextSpell = {
        ("TRL_058e", Fireball, 1, null, true),      // Haunting Visions
        ("EX1_145o", Fireball, 2, null, true),      // Preparation
        ("CFM_687e", Fireball, 0, null, true),      // Inkmaster Solia
        ("DRG_322e", Fireball, 0, null, true),      // Dragoncaster
        ("DMF_057e", Fireball, 2, null, true),      // Lunar Eclipse
        ("SW_462e", Fireball, 2, Frostbolt, true),  // Hot Streak: Fire spells
        ("TSC_936e", Fireball, 0, null, true),      // Swiftscale Trickster
        ("BE_327te", Fireball, 0, null, true),      // Tome Translator
        ("EX1_612o", Counterspell, 0, Fireball, true), // Kirin Tor Mage: Secrets
        ("TSC_823e", Fireball, 3, null, false),     // Murkwater Scribe
        ("ETC_813e", Fireball, 3, null, false),     // Jazz Bass
        ("WW_335e", Consecration, 2, Fireball, false), // Holy Cowboy: Holy spells
    };

    [GroupProof("remix-837-next-spell-discount")]
    internal static void NextSpellDiscounts()
    {
        Ok(Cards.FromId(Fireball)[GameTag.SPELL_SCHOOL] == 2 && Cards.FromId(Consecration)[GameTag.SPELL_SCHOOL] == 5
            && Cards.FromId(Counterspell).IsSecret, "the test spells: Fireball is Fire, Consecration Holy, Counterspell a Secret");
        // Each in the game as it runs and after a snapshot round trip taken with the mark held.
        foreach (var (mark, id, cost, other, thisTurn) in NextSpell)
        foreach (bool reload in new[] { false, true })
        {
            int printed = Cards.FromId(id).Cost;
            var game = Fight();
            var p = game.Player1;
            var minion = p.HandZone.First(c => c is Minion);
            IPlayable first = Added(p, id), second = Added(p, id), off = other == null ? null : Added(p, other);
            Grant(game, mark);
            if (reload)
            {
                game = Game.LoadSnapshot(game.SaveSnapshot());
                p = game.Player1;
                minion = (IPlayable)game.IdEntityDic[minion.Id]; first = (IPlayable)game.IdEntityDic[first.Id];
                second = (IPlayable)game.IdEntityDic[second.Id]; off = off == null ? null : (IPlayable)game.IdEntityDic[off.Id];
            }
            Ok(minion.Cost == minion.Card.Cost, mark + ": a minion in hand keeps its Cost (" + minion.Cost + ")");
            Ok(first.Cost == cost && second.Cost == cost, mark + ": the next spell costs (" + cost + "), " + first.Cost + "/" + second.Cost);
            if (off != null) Ok(off.Cost == off.Card.Cost, mark + ": " + other + " is not the spell it names (" + off.Cost + ")");
            PlayEntity(game, p, first, TargetOf(game, first));
            Ok(second.Cost == printed, mark + ": the second spell costs its own (" + second.Cost + ")");

            // Not spent this turn: gone at its end when the text says "this turn", kept otherwise.
            game = Fight();
            p = game.Player1;
            var held = Added(p, id);
            Grant(game, mark);
            if (reload)
            {
                game = Game.LoadSnapshot(game.SaveSnapshot());
                p = game.Player1;
                held = (IPlayable)game.IdEntityDic[held.Id];
            }
            End(game); End(game);
            Ok(game.CurrentPlayer == p && held.Zone == p.HandZone, mark + ": back to the player's turn with the spell in hand");
            Ok(held.Cost == (thisTurn ? printed : cost), mark + (thisTurn ? ": gone next turn (" : ": kept until a spell is cast (") + held.Cost + ")");
        }
        System.Console.WriteLine("PASS 837 rules: " + NextSpell.Length + " next-spell discounts: spells only, spent by the cast, \"this turn\" ends with it, also after a snapshot");
    }

    [GroupProof("remix-837-cost-floors")]
    internal static void CostFloors()
    {
        Ok(CostRules.FlooredReduction(2, 1, 4) == 2 && CostRules.FlooredReduction(2, 1, 2) == 1 && CostRules.FlooredReduction(2, 1, 1) == 0
            && CostRules.FlooredReduction(2, 1, 0) == 0 && CostRules.FlooredReduction(1, 2, 2) == 0 && CostRules.FlooredReduction(4, 1, 3) == 2,
            "the clamp: (N) less, but not less than (M)");

        // Rally the Troops: the drawn card costs (2) less, but not less than (1).
        foreach (var (deck, drawn) in new[] { ("CS2_182", 2), ("CS2_120", 1), ("CS2_168", 1) })
        {
            var game = Fight(Enumerable.Repeat(deck, 10).ToArray(), "PVPDR_BAR_Passive01");
            var p = game.Player1;
            int hand = p.HandZone.Count;
            Play(game, p, "NEW1_018");
            var card = p.HandZone.Last();
            Ok(p.HandZone.Count == hand + 1 && card.Card.Id == deck && card.Cost == drawn,
                "Rally the Troops: a drawn " + deck + " costs (" + drawn + "), " + card.Cost);
        }

        // Cards that say it on the engine's side, on the same clamp: Arcane Luminary (2, floor 1), Tae'thelan (4, floor 1),
        // Summoning Portal (2, floor 1, minions).
        foreach (var (source, by) in new[] { ("BAR_545", 2), ("WW_430", 4) })
        {
            var game = Fight();
            var p = game.Player1;
            Summon(p, source);
            foreach (var (id, printed) in new[] { ("CS2_182", 4), ("CS2_120", 2), ("CS2_168", 1), ("CS2_200", 6), ("EX1_506", 2) })
            {
                var card = Added(p, id);
                int want = printed - CostRules.FlooredReduction(by, 1, printed);
                Ok(card.Cost == want, source + ": a " + printed + "-Cost card that didn't start in the deck costs (" + want + "), " + card.Cost);
            }
            var fromDeck = p.HandZone.First();
            Ok(fromDeck.Cost == fromDeck.Card.Cost, source + ": a card that started in the deck keeps its Cost (" + fromDeck.Cost + ")");
        }
        {
            var game = Fight();
            var p = game.Player1;
            Summon(p, "EX1_315");
            Ok(Added(p, "CS2_182").Cost == 2 && Added(p, "CS2_120").Cost == 1 && Added(p, "CS2_168").Cost == 1 && Added(p, Fireball).Cost == 4,
                "Summoning Portal: minions (2) less, not below (1); spells untouched");
        }
        System.Console.WriteLine("PASS 837 rules: cost floors (Rally the Troops to (1), Arcane Luminary, Tae'thelan, Summoning Portal)");
    }

    [GroupProof("remix-837-keyword-glow")]
    internal static void KeywordGlow()
    {
        Ok(new[] { "ETC_376", "ETC_099", "JAM_017", "DEEP_029" }.All(id => PoweredUp.HasCondition(Cards.FromId(id))), "Finale cards have a glow condition");
        Ok(new[] { "RLK_843", "NX2_010", "RLK_221" }.All(id => PoweredUp.HasCondition(Cards.FromId(id))), "Manathirst cards have a glow condition");
        Ok(new[] { "WW_434", "WW_325", "DEEP_024" }.All(id => PoweredUp.HasCondition(Cards.FromId(id))), "Quickdraw cards have a glow condition");
        Ok(!PoweredUp.HasCondition(Cards.FromId("CS2_182")) && !PoweredUp.HasCondition(Cards.FromId("TLC_522")),
            "a plain card has none, and Combo stays the client's own glow");

        // Finale: the card's Cost is exactly the Mana left, temporary Mana included; the effect asks the same rule after paying.
        {
            var game = Fight();
            var p = game.Player1;
            var finale = Added(p, "ETC_099");
            int cost = finale.Cost;
            p.BaseMana = 10; p.UsedMana = 10 - cost; p.TemporaryMana = 0; p.OverloadLocked = 0;
            Ok(PoweredUp.IsMet(finale) && KeywordRules.Finale(p, cost), "Finale: glows with exactly its Cost left (" + cost + ")");
            p.UsedMana--;
            Ok(!PoweredUp.IsMet(finale), "Finale: not with one Mana more");
            p.UsedMana += 2;
            Ok(!PoweredUp.IsMet(finale), "Finale: not with one Mana less");
            p.UsedMana--; p.UsedMana++; p.TemporaryMana = 1;
            Ok(PoweredUp.IsMet(finale), "Finale: temporary Mana counts");
            p.UsedMana = 10; p.TemporaryMana = 0;
            Ok(KeywordRules.Finale(p) && !KeywordRules.Finale(p, cost), "Finale: after paying, no Mana is left");
        }

        // Manathirst: the player's Mana Crystals reach the card's number.
        {
            var game = Fight();
            var p = game.Player1;
            var thirst = Added(p, "RLK_843");
            Ok(thirst.Card[KeywordRules.ManathirstTag] == 8, "RLK_843 is Manathirst (8)");
            p.BaseMana = 7;
            Ok(!PoweredUp.IsMet(thirst), "Manathirst: not with 7 crystals");
            p.BaseMana = 8;
            Ok(PoweredUp.IsMet(thirst), "Manathirst: glows with 8");
        }

        // Quickdraw: the card came to the hand this turn.
        {
            var game = Fight();
            var p = game.Player1;
            var quick = Added(p, "WW_434");
            Ok(PoweredUp.IsMet(quick) && KeywordRules.Quickdraw(quick), "Quickdraw: glows the turn it came");
            End(game); End(game);
            Ok(!PoweredUp.IsMet(quick) && !KeywordRules.Quickdraw(quick), "Quickdraw: not the turn after");
        }
        System.Console.WriteLine("PASS 837 rules: Finale, Manathirst and Quickdraw cards glow on their effects' rule");
    }
}
