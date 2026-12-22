using System.Text.Json;
using System.Text.RegularExpressions;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static Core2026Proof;

// Born from a live bug (8.34): Stargazer Luna ("After you play the right-most card in your hand, draw a card") drew when the
// boss played a card. A play-family trigger with no TriggerSource listens to both players (TriggerSource.ALL), so a card that
// says "you play / you cast / you summon" must take TriggerSource.FRIENDLY (or a narrower friendly source). The sweep found 13
// such cards; the "first card you play each turn" auras (SwitchingAura) had the same hole and are guarded in the aura.
// Every play-family trigger still listening to both players is listed below with its reason; a new one fails until it is.
internal static class PlayTriggerSweepProof
{
    internal static readonly TriggerType[] PlayFamily = {
        TriggerType.PLAY_CARD, TriggerType.AFTER_PLAY_CARD, TriggerType.PLAY_MINION, TriggerType.AFTER_PLAY_MINION,
        TriggerType.CAST_SPELL, TriggerType.AFTER_CAST, TriggerType.SUMMON, TriggerType.AFTER_SUMMON
    };

    private static void Check(bool condition, string message) => Core2026Proof.Check(condition, "play triggers: " + message);

    private const string OpponentSecret = "Secret: reacts to the opponent's play (a Secret sleeps on its owner's turn)";
    private const string StateRefresh = "re-reads its own state after any play; no effect of its own";

    /// <summary>The play-family triggers that listen to both players on purpose, and why.</summary>
    internal static readonly IReadOnlyDictionary<string, string> BothPlayers = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["BRMA14_9"] = "Magmatron: whenever a player plays a card",
        ["CORE_EX1_100"] = "Lorewalker Cho: whenever a player casts a spell",
        ["EX1_100"] = "Lorewalker Cho: whenever a player casts a spell",
        ["EX1_080"] = "Secretkeeper: whenever a Secret is played",
        ["SCH_714"] = "Educated Elekk: whenever a spell is played",
        ["ULDA_BOSS_21p"] = "Staking A Claim: whenever a Discover card is played",
        ["ULDA_BOSS_69p"] = "Mistress of Magic: whenever a player casts their first spell",
        ["ULDA_BOSS_20p"] = "Spectral Swordsman: " + StateRefresh + " (its hero's Stealth)",
        ["TRLA_108"] = "Jan'alai's Mantle: " + StateRefresh + " (its Spell Damage)",
        ["SCH_199t3e"] = "Mark of the Pandaren: " + StateRefresh + " (its Hero Power)",
        ["CFM_620"] = OpponentSecret, ["CORE_EX1_287"] = OpponentSecret, ["CORE_GIL_577"] = OpponentSecret,
        ["CORE_LOOT_101"] = OpponentSecret, ["DAL_570"] = OpponentSecret, ["EX1_287"] = OpponentSecret,
        ["EX1_294"] = OpponentSecret, ["EX1_379"] = OpponentSecret, ["EX1_609"] = OpponentSecret,
        ["GIL_577"] = OpponentSecret, ["GIL_903"] = OpponentSecret, ["ICC_082"] = OpponentSecret,
        ["LOE_027"] = OpponentSecret, ["LOOT_101"] = OpponentSecret, ["UNG_024"] = OpponentSecret,
    };

    internal static string PlainText(Card card) => Regex.Replace(Regex.Replace(card.Text ?? "", "<[^>]+>|\\[x\\]|[$#]", ""), "\\s+", " ").Trim();

    internal static IEnumerable<Card> Universe() => Cards.All.Select(c => c.Id)
        .Concat(OfflinePoolPolicy.Load().Members.Select(m => m.CardId))
        .Concat(EffectModules.ByDbfId.Keys.Select(key => Cards.FromAssetId(key).Id))
        .Concat(LocalCardCatalog.Current.Select(c => c.Id)).Concat(LocalCardCatalog.SupplementalGeneratedIds)
        .Distinct().Order(StringComparer.Ordinal).Select(Cards.FromId).Where(c => c != null);

    private static IEnumerable<(Card Card, Trigger Trigger)> PlayTriggers() => Universe()
        .SelectMany(card => AttackTriggerSweepProof.Triggers(card.Power?.Trigger).Select(trigger => (card, trigger)))
        .Where(entry => PlayFamily.Contains(entry.trigger.Type));

    internal static void Inventory()
    {
        foreach (var (card, trigger) in PlayTriggers())
            Console.WriteLine("PLAY-CARD " + JsonSerializer.Serialize(new { id = card.Id, card.Name, type = trigger.Type.ToString(),
                source = trigger.TriggerSource.ToString(), activation = trigger.TriggerActivation.ToString(), condition = trigger.Condition != null,
                text = PlainText(card) }));
    }

    [GroupProof("play-trigger-sources")]
    internal static void Run()
    {
        var both = PlayTriggers().Where(entry => entry.Trigger.TriggerSource == TriggerSource.ALL)
            .Select(entry => entry.Card.Id).Distinct().Order(StringComparer.Ordinal).ToArray();
        var unlisted = both.Where(id => !BothPlayers.ContainsKey(id)).ToArray();
        Check(unlisted.Length == 0, "play-family triggers listening to both players without a reason (give them TriggerSource.FRIENDLY, or list them): "
            + string.Join(", ", unlisted.Select(id => id + " " + Cards.FromId(id).Name)));
        var stale = BothPlayers.Keys.Where(id => !both.Contains(id)).ToArray();
        Check(stale.Length == 0, "listed as both-player play triggers but no longer are: " + string.Join(", ", stale));

        var failures = new List<string>();
        int count = 0;
        foreach (var (name, scenario) in Scenarios())
        {
            count++;
            try { scenario(); Console.WriteLine("PLAY-TRIGGER " + name + " PASS"); }
            catch (Exception error) { failures.Add(name + ": " + error.Message); Console.WriteLine("PLAY-TRIGGER " + name + " FAIL " + error.Message); }
        }
        Check(failures.Count == 0, string.Join("\n", failures));
        Console.WriteLine($"PASS play trigger sources: {both.Length} both-player cards listed; {count} friendly-only scenarios");
    }

    private static (Game Game, Controller Me, Controller Them) Fresh()
    {
        var game = new Game(new GameConfig { RandomSeed = 7, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR, History = true, Logging = false,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(), FormatType = FormatType.FT_WILD });
        game.StartGame();
        foreach (var player in new[] { game.Player1, game.Player2 })
        {
            EmptyHand(player);
            player.BaseMana = 10;
        }
        return (game, game.Player1, game.Player2);
    }

    private static void EmptyHand(Controller player)
    {
        foreach (var card in player.HandZone.ToArray()) { player.HandZone.Remove(card); player.SetasideZone.Add(card); }
    }

    /// <summary>Hands the turn over and empties the card drawn, so each hand holds only the fixture's cards.</summary>
    private static void Pass(Game game, Controller next)
    {
        End(game);
        Check(game.CurrentPlayer == next, "turn passed");
        EmptyHand(next);
    }

    private static bool Has(IEntity entity, string enchantment) => entity.AppliedEnchantments?.Any(e => e.Card.Id == enchantment) == true;
    private static void Enchant(Game game, Controller owner, string enchantment, IEntity target) =>
        Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), owner.Hero, target);

    private static IEnumerable<(string, Action)> Scenarios()
    {
        yield return ("BOT_103 Stargazer Luna", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "BOT_103");
            foreach (var id in new[] { "CS2_231", "CS2_231", "CS2_231" }) Add(me, id);
            int deck = me.DeckZone.Count;
            PlayEntity(g, me, me.HandZone[0]);
            Check(me.DeckZone.Count == deck && me.HandZone.Count == 2, "the left-most card draws nothing");
            PlayEntity(g, me, me.HandZone[me.HandZone.Count - 1]);
            Check(me.DeckZone.Count == deck - 1 && me.HandZone.Count == 2, "the right-most minion draws one");
            PlayEntity(g, me, Add(me, "GAME_005"));
            Check(me.DeckZone.Count == deck - 2, "the right-most spell draws one");
            var coin = Add(me, "GAME_005"); Add(me, "CS2_231");
            PlayEntity(g, me, coin);
            Check(me.DeckZone.Count == deck - 2, "a spell left of another card draws nothing");
            Pass(g, them);
            deck = me.DeckZone.Count; int hand = me.HandZone.Count;
            Add(them, "CS2_231"); Add(them, "CS2_231");
            PlayEntity(g, them, them.HandZone[them.HandZone.Count - 1]);
            Play(g, them, "GAME_005");
            Check(me.DeckZone.Count == deck && me.HandZone.Count == hand, "the opponent's right-most plays draw nothing for Luna's owner");
        });
        yield return ("TRL_131 Sand Drudge", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "TRL_131");
            Pass(g, them);
            Play(g, them, "GAME_005");
            Check(me.BoardZone.Count == 1, "the opponent's spell summons no Zombie");
            Pass(g, me);
            Play(g, me, "GAME_005");
            Check(me.BoardZone.Count == 2 && me.BoardZone[1].Card.Id == "TRL_131t", "your spell summons a Zombie");
        });
        yield return ("TRL_360 Overlord's Whip", () =>
        {
            var (g, me, them) = Fresh();
            new WeaponTask("TRL_360").Process(g, me, me.Hero, null);
            Pass(g, them);
            var theirs = (Minion)Play(g, them, "CS2_182");
            Check(theirs.Damage == 0, "the opponent's minion is not damaged");
            Pass(g, me);
            var mine = (Minion)Play(g, me, "CS2_182");
            Check(mine.Damage == 1, "your minion takes 1 damage");
        });
        yield return ("DAL_049 Underbelly Angler", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "DAL_049");
            Pass(g, them);
            Play(g, them, "CS2_168");
            Check(me.HandZone.Count == 0, "the opponent's Murloc adds nothing");
            Pass(g, me);
            Play(g, me, "CS2_168");
            Check(me.HandZone.Count == 1 && me.HandZone[0].Card.IsRace(Race.MURLOC), "your Murloc adds a Murloc");
        });
        yield return ("EX1_258 Unbound Elemental", () =>
        {
            var (g, me, them) = Fresh();
            var unbound = Summon(me, "EX1_258");
            Pass(g, them);
            Play(g, them, "EX1_243");
            Check(unbound.AttackDamage == 2 && unbound.Health == 4, "the opponent's Overload card gives nothing");
            Pass(g, me);
            Play(g, me, "EX1_243");
            Check(unbound.AttackDamage == 3 && unbound.Health == 5, "your Overload card gives +1/+1");
        });
        yield return ("OG_310 Steward of Darkshire", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "OG_310");
            Pass(g, them);
            var theirs = (Minion)Play(g, them, "CS2_231");
            Check(!theirs.HasDivineShield, "the opponent's 1-Health minion gets no Divine Shield");
            Pass(g, me);
            var mine = (Minion)Play(g, me, "CS2_231");
            Check(mine.HasDivineShield, "your 1-Health minion gets Divine Shield");
        });
        yield return ("UNG_916e Stampeding", () =>
        {
            var (g, me, them) = Fresh();
            Pass(g, them);
            Enchant(g, me, "UNG_916e", me);
            Play(g, them, "CS2_171");
            Check(me.HandZone.Count == 0 && Has(me, "UNG_916e"), "the opponent's Beast adds nothing");
            Pass(g, me);
            Play(g, me, "UNG_916");
            Play(g, me, "CS2_171");
            Check(me.HandZone.Count == 1 && me.HandZone[0].Card.IsRace(Race.BEAST), "your Beast adds a Beast");
        });
        yield return ("BOT_411e Electric", () =>
        {
            var (g, me, them) = Fresh();
            Pass(g, them);
            Enchant(g, me, "BOT_411e", me);
            Play(g, them, "CS2_029", me.Hero);
            Check(me.Hero.Damage == 6 && them.Hero.Damage == 0 && Has(me, "BOT_411e"), "the opponent's spell is not cast twice and does not spend it");
            Pass(g, me);
            Enchant(g, me, "BOT_411e", me);
            Play(g, me, "CS2_029", them.Hero);
            Check(them.Hero.Damage == 12 && !Has(me, "BOT_411e"), "your next spell casts twice");
        });
        yield return ("BOT_411e2 Electricking", () =>
        {
            var (g, me, them) = Fresh();
            var electra = Summon(me, "BOT_411");
            Pass(g, them);
            Enchant(g, me, "BOT_411e2", electra);
            Play(g, them, "GAME_005");
            Check(Has(electra, "BOT_411e2"), "the opponent's spell does not spend it");
            Pass(g, me);
            Enchant(g, me, "BOT_411e2", electra);
            Play(g, me, "GAME_005");
            Check(!Has(electra, "BOT_411e2"), "your spell spends it");
        });
        yield return ("BOT_531e Celestial Power", () =>
        {
            var (g, me, them) = Fresh();
            Pass(g, them);
            Enchant(g, me, "BOT_531e", me);
            Play(g, them, "GAME_005");
            Check(Has(me, "BOT_531e"), "the opponent's spell does not spend it");
            Pass(g, me);
            Enchant(g, me, "BOT_531e", me);
            Play(g, me, "CS2_029", them.Hero);
            Check(them.Hero.Damage == 8 && !Has(me, "BOT_531e"), "your next spell has Spell Damage +2, then it is spent");
        });
        // Murmuring Elemental puts Murmurs on its controller and Murmuring on itself.
        foreach (var (murmur, onMinion) in new[] { ("LOOT_517e", false), ("LOOT_517e2", true) })
            yield return (murmur + " " + Cards.FromId(murmur).Name, () =>
            {
                var (g, me, them) = Fresh();
                IEntity holder = onMinion ? Summon(me, "LOOT_517") : me;
                Pass(g, them);
                Enchant(g, me, murmur, holder);
                Play(g, them, "EX1_015");
                Check(Has(holder, murmur), "the opponent's Battlecry does not spend it");
                Pass(g, me);
                Enchant(g, me, murmur, holder);
                Play(g, me, "EX1_015");
                Check(!Has(holder, murmur), "your Battlecry spends it");
            });
        yield return ("ICC_827e Shadow Reflection", () =>
        {
            var (g, me, them) = Fresh();
            Pass(g, them);
            var reflection = Add(me, "ICC_827t");
            Enchant(g, me, "ICC_827e", reflection);
            Play(g, them, "CS2_231");
            Check(me.HandZone.Count == 1 && me.HandZone[0].Card.Id == "ICC_827t", "the opponent's play is not copied");
            Pass(g, me);
            reflection = Add(me, "ICC_827t");
            Enchant(g, me, "ICC_827e", reflection);
            Play(g, me, "CS2_231");
            Check(me.HandZone.Count == 1 && me.HandZone[0].Card.Id == "CS2_231", "your play is copied");
        });
        yield return ("EX1_076 Pint-Sized Summoner", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "EX1_076");
            var yeti = Add(me, "CS2_182");
            Pass(g, them);
            Check(yeti.Cost == 3, "the discount is on");
            Play(g, them, "CS2_168");
            Check(yeti.Cost == 3, "the opponent's minion does not spend your first-minion discount");
            End(g);
            Check(yeti.Cost == 3, "your turn starts with the discount");
            Play(g, me, "CS2_168");
            Check(yeti.Cost == 4, "your first minion spends it");
        });
        yield return ("DAL_609 Kalecgos", () =>
        {
            var (g, me, them) = Fresh();
            Summon(me, "DAL_609");
            var fireball = Add(me, "CS2_029");
            Pass(g, them);
            Check(fireball.Cost == 0, "the discount is on");
            Play(g, them, "GAME_005");
            Check(fireball.Cost == 0, "the opponent's spell does not spend your first-spell discount");
            End(g);
            Play(g, me, "GAME_005");
            Check(fireball.Cost == 4, "your first spell spends it");
        });
    }
}
