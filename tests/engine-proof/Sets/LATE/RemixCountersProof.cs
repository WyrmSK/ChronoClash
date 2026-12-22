using SabberStoneCore.CardSets.Client;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// 12/12: Commander Sivara never counted down in hand. A remix card that prints a count ("(N left!)", "(@)", "Deal @
// damage", "Infuse (@)") must change the tag the client reads after each action that counts, while it waits in hand. The
// client reads TAG_SCRIPT_DATA_NUM_1 (ENTITY_TAG_THRESHOLD 2459=2 prints goal - count; ScriptDataNum1 prints the number),
// and for PLAYER_TAG_THRESHOLD (1115) the player tag the card names. Every such card is played through here, and every
// registered remix card that prints one must be here.
internal static partial class Remix2019Proof
{
    private const GameTag Shown = GameTag.TAG_SCRIPT_DATA_NUM_1;

    private sealed record CounterCase(string Id, int[] Expected, Action<Game, Controller>[] Steps, Action<Game, Controller> Setup = null);

    private static CounterCase Counts(string id, int[] expected, params Action<Game, Controller>[] steps) => new(id, expected, steps);
    private static CounterCase Counts(string id, Action<Game, Controller> setup, int[] expected, params Action<Game, Controller>[] steps) =>
        new(id, expected, steps, setup);

    private static Action<Game, Controller> PlayIt(string id, bool atOwnHero = false) =>
        (game, me) => Play(game, me, id, atOwnHero ? me.Hero : null);
    private static Action<Game, Controller> AtFoe(string id) => (game, me) => Play(game, me, id, me.Opponent.Hero);
    private static readonly Action<Game, Controller> Arcane = PlayIt("CS2_023");                    // Arcane Intellect (Arcane)
    private static readonly Action<Game, Controller> FireSpell = AtFoe("CS2_029");               // Fireball
    private static readonly Action<Game, Controller> FrostSpell = AtFoe("CS2_024");              // Frostbolt
    private static readonly Action<Game, Controller> Burn = (game, me) => Play(game, me, "CS2_029", me.Hero); // 6 to own hero
    private static readonly Action<Game, Controller> Elemental = PlayIt("UNG_809");                // Fire Fly
    private static readonly Action<Game, Controller> NextTurn = (game, me) => Pass(game);
    private static Action<Game, Controller> Dies(string id) => (game, me) => Kill(game, Summon(me, id));

    private static CounterCase[] CounterCases() => new[]
    {
        // "(N left!)": the spells cast while holding it (one cast before it was drawn does not count).
        Counts("TSC_087", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        Counts("TID_074", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        Counts("TSC_212", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        Counts("TSC_064", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        Counts("VAC_304", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        Counts("TSC_641", (g, me) => Arcane(g, me), new[] { 0, 1, 2, 3 }, Arcane, Arcane, Arcane),
        // "(N left!)": this game.
        Counts("YOG_411", new[] { 0, 1, 2 }, Arcane, Arcane),
        Counts("YOG_518", new[] { 0, 1, 2 }, Arcane, Arcane),
        Counts("YOG_528", new[] { 0, 1, 2 }, Arcane, Arcane),
        Counts("ONY_005", new[] { 0, 1, 2 }, PlayIt("NEW1_023"), PlayIt("NEW1_023")),
        Counts("TOY_385", new[] { 0, 1, 2 }, PlayIt("NEW1_023"), PlayIt("NEW1_023")),
        Counts("TSC_934", new[] { 0, 1, 2 }, (g, me) => Summon(me, "CS2_146"), (g, me) => Summon(me, "CS2_146")),
        Counts("VAC_449", new[] { 0, 1 }, FireSpell),
        Counts("VAC_945", new[] { 0, 6 }, Burn),
        // "(N left!)" on the player (PLAYER_TAG_THRESHOLD).
        Counts("AV_145", new[] { 0, 5, 10 }, PlayIt("EX1_606"), PlayIt("EX1_606")),
        Counts("BAR_547", new[] { 0, 1 }, (g, me) => { me.Hero.HeroPower.IsExhausted = false; me.UsedMana = 0;
            Check(g.Process(HeroPowerTask.Any(me, me.Opponent.Hero)), "Hero Power accepted"); }),
        Counts("DMF_004", new[] { 0, 1, 2 }, Arcane, Arcane),
        // "(@)": a running count.
        Counts("AV_257", new[] { 0, 1 }, FrostSpell),
        Counts("DED_524", new[] { 0, 1, 1, 2 }, FireSpell, FireSpell, FrostSpell),
        Counts("TTN_480", new[] { 0, 1, 1, 2 }, FireSpell, FireSpell, FrostSpell),
        Counts("VAC_301", new[] { 0, 1, 1, 2 }, FireSpell, FireSpell, FrostSpell),
        Counts("ETC_073", new[] { 0, 1 }, PlayIt("EX1_131")),
        Counts("ETC_336", new[] { 0, 1 }, PlayIt("ETC_336")),
        Counts("ETC_408", new[] { 0, 1, 1, 2 }, PlayIt("CS2_172"), PlayIt("CS2_172"), PlayIt("NEW1_023")),
        Counts("ETC_409", new[] { 0, 1, 1, 2 }, PlayIt("CS2_172"), PlayIt("CS2_172"), PlayIt("NEW1_023")),
        Counts("GDB_125", new[] { 0, 6 }, Burn),
        Counts("VAC_942", new[] { 0, 6 }, Burn),
        Counts("SCH_703", new[] { 0, 1 }, (g, me) => Entity.FromCard(me, Cards.FromId("SCH_307t"), zone: me.DeckZone)),
        Counts("SW_075", new[] { 0, 1 }, Dies("SW_075")),
        Counts("REV_514", new[] { 0, 1 }, Dies("REV_845")),
        Counts("SW_113", new[] { 0, 1, 1, 2 }, FireSpell, NextTurn, FireSpell),
        Counts("TSC_828", new[] { 0, 1, 0 }, Arcane, NextTurn),
        Counts("TTN_475", new[] { 0, 0, 1 }, Elemental, NextTurn),
        Counts("WW_424", new[] { 0, 0, 1 }, Elemental, NextTurn),
        Counts("DMF_254t3", new[] { 0, 1 }, PlayIt("DMF_254t4")),
        // "Deal @ damage" and the like: the number the effect will use.
        Counts("TTN_478", new[] { 0, 1, 2 }, FireSpell, FrostSpell),
        Counts("TTN_071", new[] { 0, 1, 2 }, FireSpell, FrostSpell),
        Counts("WW_026", new[] { 0, 0, 1 }, Elemental, NextTurn),
        Counts("VAC_442", new[] { 1, 1, 2 }, Elemental, NextTurn),
        Counts("ONY_006", new[] { 1, 2 }, (g, me) => Add(me, "CS2_029")),
        Counts("ONY_030", new[] { 1, 2 }, PlayIt("SW_418")),
        Counts("SW_035", new[] { 1, 2 }, PlayIt("EX1_259")),
        Counts("SC_758", new[] { 1, 2 }, PlayIt("SC_750")),
        Counts("RLK_825", new[] { 1, 2 }, (g, me) => { Play(g, me, "CS2_106"); me.Hero.IsExhausted = false;
            Check(g.Process(HeroAttackTask.Any(me, me.Opponent.Hero)), "hero attack accepted"); }),
        Counts("DMF_109", new[] { 1, 2 }, (g, me) => { var secret = Entity.FromCard(me, Cards.FromId("EX1_130"), zone: me.GraveyardZone);
            secret[GameTag.REVEALED] = 1; }),
        Counts("REV_750", new[] { 1, 2 }, Arcane),
        Counts("REV_940", new[] { 1, 2 }, Arcane),
        // Galakrond's "(Invoke twice/once to upgrade.)": the invocations toward its next form; the second one upgrades it in hand.
        Counts("DRG_600", new[] { 0, 1, 0, 1 }, PlayIt("DRG_021"), PlayIt("DRG_021"), PlayIt("DRG_021")),
        // "Infuse (@)": the friendly deaths still needed.
        Counts("REV_350", new[] { 3, 2, 1 }, Dies("CS2_172"), Dies("CS2_182")),
        Counts("MAW_009", new[] { 3, 3, 2 }, Dies("CS2_182"), Dies("CS2_172")),
        Counts("REV_843", new[] { 3, 2, 1 }, Dies("CS2_172"), Dies("CS2_182")),
        // Gargon Companions Infuse twice: at 4 it turns REV_353t, which counts on to 8.
        Counts("REV_353", new[] { 4, 3, 2, 1, 4, 3 }, Dies("CS2_172"), Dies("CS2_172"), Dies("CS2_172"), Dies("CS2_172"), Dies("CS2_172")),
    };

    // Cards whose printed count the battery above cannot reach in a few actions; their display is still registered.
    // The other Galakronds share DRG_600's display.
    private static readonly string[] CountersNotPlayed = { "SC_414t", "DRG_600t2", "DRG_610", "DRG_610t2", "DRG_620", "DRG_620t2",
        "DRG_650", "DRG_650t2", "DRG_660", "DRG_660t2" };

    internal static void CounterDisplays()
    {
        var cases = CounterCases();
        foreach (var c in cases) RunCounter(c);

        // "{0}"/"{1}" text: Gargon Companions' second Infuse counts down in TAG_SCRIPT_DATA_NUM_2; Bonecaller's Manathirst stays.
        {
            var game = New(mine: CardClass.HUNTER);
            var me = game.Player1;
            var gargons = Add(me, "REV_353");
            var bonecaller = Add(me, "NX2_005");
            game.DeathProcessingAndAuraUpdate();
            Dies("CS2_172")(game, me);
            Check(gargons[Shown] == 3 && gargons[GameTag.TAG_SCRIPT_DATA_NUM_2] == 7, "REV_353 prints 3 and 7 after a death: "
                + gargons[Shown] + "/" + gargons[GameTag.TAG_SCRIPT_DATA_NUM_2]);
            Check(bonecaller[Shown] == bonecaller.Card[Shown] - 1 && bonecaller[GameTag.TAG_SCRIPT_DATA_NUM_2] == 8,
                "NX2_005 counts its Infuse and keeps Manathirst (8): " + bonecaller[Shown] + "/" + bonecaller[GameTag.TAG_SCRIPT_DATA_NUM_2]);
        }

        // Every registered remix card that prints a count has a display, and is played above (or listed as not played).
        var played = cases.Select(c => c.Id).Concat(CountersNotPlayed).ToHashSet();
        var missing = new List<string>();
        foreach (var id in WildModules.Registered.Distinct())
        {
            var card = Cards.FromId(id);
            if (card == null || !PrintsCount(card)) continue;
            bool shown = card.HistoryDisplays.Any(d => d.Tag == Shown);
            bool covered = played.Contains(id) || card.Id.StartsWith("DMF_254t") || Infuses(card);
            if (!shown || !covered) missing.Add(id + (shown ? " (not played here)" : " (no display)"));
        }
        Check(missing.Count == 0, "remix cards that print a count without a live display: " + string.Join(", ", missing));
        Console.WriteLine($"PASS remix printed counters ({cases.Length} cards played)");
    }

    // 12/12: Wildfire (BAR_546, "Your Hero Power deals 1 more damage this game") left the Hero Power text at "Deal 1 damage".
    // The bonus is an aura on the hero (HEROPOWER_DAMAGE); the client's Entity.GetDamageBonus reads the player's
    // CURRENT_HEROPOWER_DAMAGE_BONUS (395), which the transport now sends from PowerHistoryBuilder.HeroPowerDamageBonus and
    // a reset snapshot carries. The damage itself is +1.
    internal static void HeroPowerBonusShown()
    {
        var game = New(mine: CardClass.MAGE);
        var me = game.Player1;
        Check(SabberStoneCore.Kettle.PowerHistoryBuilder.HeroPowerDamageBonus(me) == 0, "no Hero Power bonus before Wildfire");
        Play(game, me, "BAR_546");
        Check(me.Hero.HeroPowerDamage == 1 && SabberStoneCore.Kettle.PowerHistoryBuilder.HeroPowerDamageBonus(me) == 1,
            "Wildfire: the hero's Hero Power damage is +1");
        int before = me.Opponent.Hero.Health;
        me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
        Check(game.Process(HeroPowerTask.Any(me, me.Opponent.Hero)), "Fireblast accepted");
        Check(me.Opponent.Hero.Health == before - 2, "Wildfire: Fireblast deals 2: " + (before - me.Opponent.Hero.Health));
        var player = SabberStoneCore.Kettle.PowerHistoryBuilder.ResetGame(game).CreateGame.Players.Single(p => p.PowerEntity.Id == me.Id);
        Check(player.PowerEntity.Tags.TryGetValue(GameTag.CURRENT_HEROPOWER_DAMAGE_BONUS, out int shown) && shown == 1,
            "a reset snapshot carries the player's Hero Power bonus (395)");
        Pass(game);
        Check(SabberStoneCore.Kettle.PowerHistoryBuilder.HeroPowerDamageBonus(me) == 1, "the bonus lasts the game");
        Console.WriteLine("PASS Wildfire Hero Power bonus: damage and the player tag the client reads");
    }

    // The count the client prints from the card's own tags while it is held: a threshold count, or an "(@)" count.
    private static bool PrintsCount(Card card)
    {
        string text = card.Text ?? "";
        if (card[(GameTag)2459] == (int)Shown && text.Contains('@')) return true;
        if (card[GameTag.PLAYER_TAG_THRESHOLD_TAG_ID] != 0 && text.Contains('@')) return true;
        return text.Contains("<i>(@)</i>") || text.Contains("(@/") || Infuses(card);
    }

    // Infuse cards share one display (RemixNathria's Infused), played above through two of them.
    private static bool Infuses(Card card) => (card.Text ?? "").Contains("Infuse (@");

    private static void RunCounter(CounterCase c)
    {
        var card = Cards.FromId(c.Id);
        var mine = card.Class is CardClass.NEUTRAL or CardClass.INVALID or CardClass.DREAM ? CardClass.MAGE : card.Class;
        var game = New(mine: mine);
        var me = game.Player1;
        Mine(game, Yeti);                    // a friendly minion, a target
        Theirs(game, Yeti);
        c.Setup?.Invoke(game, me);
        var held = Add(me, c.Id);
        game.DeathProcessingAndAuraUpdate();
        int playerTag = card[GameTag.PLAYER_TAG_THRESHOLD_TAG_ID];
        void Expect(int step)
        {
            Check(held.Zone == me.HandZone, c.Id + " is still held at step " + step);
            Check(held[Shown] == c.Expected[step],
                $"{c.Id} prints {held[Shown]} after step {step}, expected {c.Expected[step]} (now {held.Card.Id}, souls {held[GameTag.TAG_SCRIPT_DATA_ENT_1]})");
            if (playerTag != 0)
                Check(me[(GameTag)playerTag] == c.Expected[step], $"{c.Id} player tag {playerTag} = {me[(GameTag)playerTag]} at step {step}");
        }
        Expect(0);
        for (int i = 0; i < c.Steps.Length; i++)
        {
            c.Steps[i](game, me);
            if (game.CurrentPlayer != me) End(game);
            game.DeathProcessingAndAuraUpdate();
            Expect(i + 1);
        }
    }
}
