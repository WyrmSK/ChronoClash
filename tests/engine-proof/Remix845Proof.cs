using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// 8.45 card fixes (engine side). A buff that grows with a count is ONE enchantment with the totals (RemixKit.Buff), never one
// borrowed +1 enchantment per point; Zok Fogsnout's Quilboar enter as the {0}/{1} its hand text shows, and the text follows.
internal static class Remix845Proof
{
    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "845 cards: " + message);

    private static Game Fight()
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.SHAMAN,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 20).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_120"), 20).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true });
        game.StartGame();
        return game;
    }

    private static (string File, string Text)[] Scripts() => Directory
        .EnumerateFiles("engine/SabberStoneCore/src/CardSets/Client", "*.cs", SearchOption.AllDirectories)
        .Select(f => (f, File.ReadAllText(f))).ToArray();

    [GroupProof("remix-845-zok")]
    internal static void Zok()
    {
        var game = Fight(); var me = game.Player1;
        var zok = Add(me, "ETC_386");
        var fan = Cards.FromId("ETC_386t");
        Ok(zok[GameTag.TAG_SCRIPT_DATA_NUM_1] == fan.ATK && zok[GameTag.TAG_SCRIPT_DATA_NUM_2] == fan.Health,
            "the hand text starts at the Fan's own stats");
        Play(game, me, "EX1_606"); // Shield Block: 5 Armor.
        Ok(zok[GameTag.TAG_SCRIPT_DATA_NUM_2] == fan.Health + 5, "the hand text's Health follows the Armor gained ("
            + zok[GameTag.TAG_SCRIPT_DATA_NUM_2] + ")");
        PlayEntity(game, me, zok);
        var fans = me.BoardZone.Where(m => m.Card.Id == "ETC_386t").ToArray();
        Ok(fans.Length == 2, "two Quilboar");
        foreach (var boar in fans)
        {
            Ok(boar.AttackDamage == fan.ATK && boar.Health == fan.Health + 5, "a Quilboar is " + boar.AttackDamage + "/" + boar.Health);
            Ok(boar.AppliedEnchantments == null || boar.AppliedEnchantments.Count == 0, "a Quilboar carries no borrowed enchantment");
        }
    }

    [GroupProof("remix-845-one-buff")]
    internal static void OneBuff()
    {
        var game = Fight(); var me = game.Player1;
        var yeti = Summon(me, "CS2_182");
        RemixKit.Buff(game, yeti, yeti, 3, 13);
        Ok(yeti.AttackDamage == 7 && yeti.Health == 18, "+3/+13 lands (" + yeti.AttackDamage + "/" + yeti.Health + ")");
        Ok(yeti.AppliedEnchantments.Count == 1 && yeti.AppliedEnchantments[0].Card.Id == RemixKit.Increased,
            "+3/+13 is one enchantment, not sixteen");
        RemixKit.Buff(game, yeti, yeti, 0, 0);
        Ok(yeti.AppliedEnchantments.Count == 1, "+0/+0 adds nothing");
        yeti.Silence();
        Ok(yeti.AttackDamage == 4 && yeti.Health == 5, "Silence takes the buff away");

        // The class: no script applies a stat buff point by point (a loop of Buff(.., 1, 1) or of the borrowed +1 cards).
        var loop = new Regex(@"for\s*\([^)]*\)\s*(Buff\([^;]*,\s*1\s*,\s*[01]\s*\)|Enchant\([^;]*""(BAR_061e|BAR_315e4)"")");
        var found = Scripts().SelectMany(s => loop.Matches(s.Text).Select(m => Path.GetFileName(s.File) + ": " + m.Value)).ToArray();
        Ok(found.Length == 0, "stat buffs applied point by point: " + string.Join("; ", found));
    }

    // Remix cards whose text prints a number ({0}) that grows during the game ("Improved by ...", "(Currently ...)", "this
    // turn", "this game") the remix does not keep up to date in hand, and why. Numbers fixed when a card is made (a Starship,
    // a Sandwich, a Golem) or a counter the script writes into the tag itself (Metrognome, the Frogs) are other mechanisms.
    internal static readonly Dictionary<string, string> NoNumbers = new()
    {
    };

    private static readonly Regex Live = new(@"Improved by|\(Currently|this turn|this game", RegexOptions.IgnoreCase);

    [GroupProof("remix-845-hand-numbers")]
    internal static void HandNumbers()
    {
        var id = new Regex(@"\b\d{4,6}\s*,\s*""([A-Za-z0-9_]+)""");
        var ids = Scripts().Where(s => s.Text.Contains("Remix2019Registrar"))
            .SelectMany(s => id.Matches(s.Text).Select(m => m.Groups[1].Value)).Distinct().ToArray();
        var missing = new List<string>();
        foreach (string cardId in ids)
        {
            Card card;
            try { card = Cards.FromId(cardId); } catch { continue; }
            string text = (card?.Text ?? "").Replace("\n", " ").Replace("_", " ");
            if (card == null || card.Type == CardType.ENCHANTMENT || !text.Contains("{0}") || !Live.IsMatch(text)) continue;
            if (card.HistoryDisplays.Any() || NoNumbers.ContainsKey(cardId)) continue;
            missing.Add(cardId + " (" + card.Name + ")");
        }
        Ok(missing.Count == 0, "remix cards whose text numbers never update: " + string.Join(", ", missing));
    }
    [GroupProof("remix-845-boss-cards")]
    internal static void BossCards()
    {
        Ok(AdventureCardRules.BossOnly(Cards.FromId("KARA_08_04")), "Empowerment is a boss-only card");
        Ok(!AdventureCardRules.BossOnly(Cards.FromId("UNG_032")) && !AdventureCardRules.BossOnly(Cards.FromId("CS2_101t"))
            && !AdventureCardRules.BossOnly(Cards.FromId("KAR_096")), "collectible cards and set tokens are not");

        // Crystalline Oracle copies a card from the opponent's deck: never the boss's Empowerment (blank art in the hand).
        for (int seed = 1; seed <= 12; seed++)
        {
            var game = new Game(new GameConfig {
                StartPlayer = 1, Player1HeroClass = CardClass.PRIEST, Player2HeroClass = CardClass.MAGE,
                Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
                Player2Deck = Enumerable.Repeat(Cards.FromId("KARA_08_04"), 9).Append(Cards.FromId("CS2_120")).ToList(),
                Shuffle = false, SkipMulligan = true, History = true, RandomSeed = seed, SkipCoin = true });
            game.StartGame();
            var me = game.Player1;
            var oracle = Summon(me, "UNG_032");
            int before = me.HandZone.Count;
            Kill(game, oracle);
            Ok(me.HandZone.Count == before + 1 && me.HandZone.Last().Card.Id == "CS2_120",
                "seed " + seed + ": the Oracle copied " + me.HandZone.Last().Card.Id);
        }
    }
    [GroupProof("remix-845-conditions")]
    internal static void Conditions()
    {
        // Spontaneous Combustion: random without an Elemental last turn; with one, the player chooses (here: their own hero,
        // which a random enemy never is), and it glows on the same rule.
        var game = Fight(); var me = game.Player1;
        var spell = Add(me, "GDB_456");
        Ok(!PoweredUp.IsMet(spell), "GDB_456 does not glow without an Elemental last turn");
        Ok(!me.Options().Any(t => t.Source?.Id == spell.Id && t.Target != null), "GDB_456 takes no target without an Elemental last turn");
        PlayEntity(game, me, spell);
        Ok(me.Hero.Damage == 0 && game.Player2.Hero.Damage == 4, "GDB_456 hits a random enemy");

        game = Fight(); me = game.Player1;
        me[GameTag.NUM_ELEMENTAL_PLAYED_LAST_TURN] = 1;
        spell = Add(me, "GDB_456");
        Ok(PoweredUp.IsMet(spell), "GDB_456 glows with an Elemental last turn");
        PlayEntity(game, me, spell, me.Hero);
        Ok(me.Hero.Damage == 4 && game.Player2.Hero.Damage == 0, "GDB_456 hits the chosen target");
    }
    [GroupProof("remix-845-ranked")]
    internal static void Ranked()
    {
        // A ranked spell changes in hand (CHANGE_ENTITY, the client's transform) the turn its owner reaches 5 and 10 crystals.
        var game = Fight(); var me = game.Player1;
        var condemn = Add(me, "BAR_314");
        me.BaseMana = 4;
        End(game); End(game);
        Ok(me.BaseMana == 5 && condemn.Card.Id == "BAR_314t", "rank 2 at 5 crystals (" + me.BaseMana + ", " + condemn.Card.Id + ")");
        Ok(game.PowerHistory.Full.Any(e => e is SabberStoneCore.Kettle.PowerHistoryChangeEntity c && c.Entity.Id == condemn.Id),
            "the rank-up reaches the client as a CHANGE_ENTITY");
        me.BaseMana = 9;
        End(game); End(game);
        Ok(condemn.Card.Id == "BAR_314t2", "rank 3 at 10 crystals (" + condemn.Card.Id + ")");
    }
}
