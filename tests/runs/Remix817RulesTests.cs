using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.17, rules the user reported in a played run (each one the example of a class):
// 1. The hero-power-twice relics (Cult of the Wolf GILA_513, Stargazing DALA_736) with every kind of power.
// 2. The cost treasures (Scepter of Summoning and the rest) on a card that reaches the hand during the fight.
// 3. "If you're holding a card from another class" (Underbelly Fence and the like): neutral cards never count, and the card glows.
// Program.Main calls Run and adds the checks to its count.
internal static class Remix817RulesTests
{
    private static int checks;

    private static void Check(bool condition, string message)
    {
        if (!condition) throw new InvalidOperationException("FAIL: " + message);
        checks++;
    }

    internal static int Run()
    {
        checks = 0;
        HeroPowerTwice();
        CostTreasuresOnHandEntry();
        AnotherClass();
        return checks;
    }

    private static Game Fight(CardClass hero, string[] loadout = null, string power = null, bool history = true, string[] bossLoadout = null)
    {
        var config = new GameConfig {
            StartPlayer = 1, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat("CS2_182", 10).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 10).Select(Cards.FromId).ToList(),
            Shuffle = false, SkipMulligan = true, History = history, RandomSeed = 17, SkipCoin = true,
            Player1Loadout = loadout, Player2Loadout = bossLoadout,
            Player1HeroPowerCard = power == null ? null : Cards.FromId(power),
        };
        var game = new Game(config);
        game.StartGame();
        game.Player1.BaseMana = 10; game.Player1.UsedMana = 0;
        return game;
    }

    private static IPlayable Add(Controller player, string id) => Generic.DrawCard(player, Cards.FromId(id));

    private static Minion Summon(Controller player, string id)
    {
        var minion = (Minion)Entity.FromCard(player, Cards.FromId(id));
        Generic.SummonBlock(player.Game, minion, -1, null);
        player.Game.DeathProcessingAndAuraUpdate();
        return minion;
    }

    // The power's first valid target among the player's minions, then the enemy hero, or none for an untargeted power.
    private static ICharacter Target(Controller p)
    {
        var power = p.Hero.HeroPower;
        if (power.Card.TargetingType == TargetingType.None) return null;
        return p.BoardZone.Cast<ICharacter>().Concat(new ICharacter[] { p.Opponent.Hero, p.Hero })
            .FirstOrDefault(c => power.IsValidPlayTarget(c));
    }

    private static bool Use(Game game)
    {
        var p = game.Player1;
        if (!p.Hero.HeroPower.IsPlayable) return false;
        return game.Process(HeroPowerTask.Any(p, Target(p)));
    }

    // 1. "You can use your Hero Power twice each turn" with the run's powers: the Shaman's Evolution (a targeted transform, the
    // report), an untargeted basic power, a targeted damage power and a Death Knight power. Two uses a turn, never three, and
    // two again next turn. The user's case: Evolution turned the only minion into Evasive Wyrm, which "can't be targeted by
    // spells or Hero Powers", so the second use had no target; that is the card, not the relic.
    private static void HeroPowerTwice()
    {
        foreach (string relic in new[] { "GILA_513", "DALA_736" })
            foreach (var (hero, power) in new[] { (CardClass.SHAMAN, "DALA_Shaman_HP1"), (CardClass.SHAMAN, (string)null),
                (CardClass.MAGE, (string)null), (CardClass.SHAMAN, "ICC_481p"), (CardClass.HUNTER, "DALA_Hunter_HP1") })
            {
                string what = relic + " " + (power ?? hero + " basic");
                Game game = Fight(hero, new[] { relic }, power);
                var p = game.Player1;
                if (power != null && p.Hero.HeroPower.Card.Id != power) { Check(false, what + ": the fight has the power"); continue; }
                Summon(p, "CS2_182"); Summon(p, "CS2_120"); Summon(p, "CS2_200");
                Check(Use(game), what + ": first use");
                Check(Use(game), what + ": second use the same turn");
                Check(!p.Hero.HeroPower.IsPlayable, what + ": no third use");
                game.Process(EndTurnTask.Any(game.CurrentPlayer));
                game.Process(EndTurnTask.Any(game.CurrentPlayer));
                p.BaseMana = 10; p.UsedMana = 0;
                if (p.BoardZone.Count < 2) { Summon(p, "CS2_182"); Summon(p, "CS2_182"); }
                Check(Use(game) && Use(game), what + ": two uses again next turn");
            }
        // No relic: one use a turn.
        Game plain = Fight(CardClass.SHAMAN, null, "DALA_Shaman_HP1");
        Summon(plain.Player1, "CS2_182"); Summon(plain.Player1, "CS2_120");
        Check(Use(plain) && !plain.Player1.Hero.HeroPower.IsPlayable, "no relic: one use a turn");
        // The report's board: Evasive Wyrm can't be targeted by Hero Powers, so the readied power has no target.
        Game wyrm = Fight(CardClass.SHAMAN, new[] { "GILA_513" }, "DALA_Shaman_HP1");
        var only = Summon(wyrm.Player1, "CORE_DRG_079");
        Check(!wyrm.Player1.Hero.HeroPower.IsValidPlayTarget(only), "Evasive Wyrm can't be targeted by a Hero Power");
    }

    // 2. Scepter of Summoning ("your minions that cost more than 5 cost 5"), Khadgar's Scrying Orb, Grommash's Armguards and
    // Glyph of Warding: the cards present at Start of Game and every matching card that reaches the hand later (a Discover
    // adds its pick through the hand too), once each: a card enchanted in the deck and then drawn keeps one enchantment.
    private static void CostTreasuresOnHandEntry()
    {
        foreach (bool history in new[] { true, false })
        {
            string h = history ? "" : " (no history)";
            Game scepter = Fight(CardClass.MAGE, new[] { "LOOTA_803" }, history: history);
            var p = scepter.Player1;
            Check(Add(p, "EX1_562").Cost == 5, "Scepter: Onyxia (9) added later costs 5" + h);
            Check(Add(p, "NEW1_030").Cost == 5, "Scepter: Deathwing (10) added later costs 5" + h);
            Check(Add(p, "CS2_182").Cost == 4, "Scepter: a 4-Cost minion keeps its Cost" + h);
            Check(Add(p, "CS2_032").Cost == 7, "Scepter: a 7-Cost spell keeps its Cost" + h);
            Check(Add(scepter.Player2, "EX1_562").Cost == 9, "Scepter: the boss's Onyxia keeps its Cost" + h);
            // A minion returned to the hand is a new arrival: capped again.
            var big = Summon(p, "EX1_562");
            new SabberStoneCore.Tasks.SimpleTasks.ReturnHandTask(SabberStoneCore.Tasks.SimpleTasks.EntityType.TARGET).Process(scepter, p, big, big);
            Check(big.Zone == p.HandZone && big.Cost == 5, "Scepter: Onyxia returned to the hand costs 5" + h);
            // A discount after the cap (Emperor Thaurissan's) stacks on it: the cap is the enchantment the card took when it arrived.
            var giant = (Playable)Add(p, "NEW1_030");
            Generic.AddEnchantmentBlock(scepter, Cards.FromId("BRM_028e"), p.Hero, giant);
            Check(giant.Cost == 4, "Scepter: a later (1) discount stacks on the cap (" + giant.Cost + ")" + h);

            Game orb = Fight(CardClass.MAGE, new[] { "LOOTA_824" }, history: history);
            var deckFireball = Generic.DrawCard(orb.Player1, Cards.FromId("CS2_029"));
            Check(deckFireball.Cost == 3, "Scrying Orb: a Fireball added later costs 3" + h);
            Check(orb.Player1.HandZone.Concat(orb.Player1.DeckZone).Where(c => c is Spell).All(c => c.Cost == c.Card.Cost - 1),
                "Scrying Orb: every spell (1) less, once" + h);
            Game arms = Fight(CardClass.WARRIOR, new[] { "LOOTA_818" }, history: history);
            Check(Add(arms.Player1, "CS2_106").Cost == 1, "Armguards: Fiery War Axe added later costs 1" + h);
            Game glyph = Fight(CardClass.MAGE, new[] { "LOOTA_831" }, history: history);
            Check(Add(glyph.Player2, "CS2_182").Cost == 5 && Add(glyph.Player1, "CS2_182").Cost == 4,
                "Glyph of Warding: an enemy minion added later costs (1) more, the player's not" + h);
        }
        // Drawn from the deck: enchanted at Start of Game, not again when drawn (Glyph's +1 would stack).
        Game drawn = Fight(CardClass.MAGE, new[] { "LOOTA_831" }, history: false);
        var boss = drawn.Player2;
        drawn.Process(EndTurnTask.Any(drawn.CurrentPlayer));
        Check(boss.HandZone.Where(c => c.Card.Id == "CS2_182").All(c => c.Cost == 5), "Glyph of Warding: a drawn Yeti costs 5, not 6");
        // After a snapshot, a card that arrives still takes it.
        Game reload = Game.LoadSnapshot(Fight(CardClass.MAGE, new[] { "LOOTA_803" }).SaveSnapshot());
        Check(Add(reload.Player1, "EX1_562").Cost == 5, "Scepter: still capped after a snapshot");
        // Without the treasure nothing changes.
        Check(Add(Fight(CardClass.MAGE).Player1, "EX1_562").Cost == 9, "no Scepter: Onyxia costs 9");
    }

    // 3. "A card from another class": a class card the hero's class could not put in its deck. Neutral cards never count
    // (the legacy check compared classes, so any neutral card did), a multi-class card counts only without the hero's class.
    private static void AnotherClass()
    {
        Check(!CardClassRules.IsFromAnotherClass(Cards.FromId("CS2_182"), CardClass.ROGUE), "a neutral card is not from another class");
        Check(!CardClassRules.IsFromAnotherClass(Cards.FromId("CS2_072"), CardClass.ROGUE), "a Rogue card is not, for a Rogue");
        Check(CardClassRules.IsFromAnotherClass(Cards.FromId("CS2_029"), CardClass.ROGUE), "a Mage card is, for a Rogue");
        Check(!CardClassRules.IsFromAnotherClass(Cards.FromId("CFM_852"), CardClass.ROGUE)
            && CardClassRules.IsFromAnotherClass(Cards.FromId("CFM_852"), CardClass.MAGE), "a Jade Lotus card: Rogue's own, a Mage's other");

        foreach (var (held, other, why) in new[] { ("CS2_182", false, "a neutral card"), ("CS2_072", false, "a Rogue card"),
            ("CS2_029", true, "a Mage card"), ("CFM_852", false, "a Jade Lotus card"), ("CFM_621", true, "a Kabal card") })
        {
            Game game = Fight(CardClass.ROGUE);
            var p = game.Player1;
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            Add(p, held);
            var fence = Add(p, "DAL_714");
            var peddler = Add(p, "KAR_070");
            Check(PoweredUp.HasCondition(fence.Card) && PoweredUp.IsMet(fence) == other, "Underbelly Fence glows with " + why + ": " + other);
            Check(PoweredUp.HasCondition(peddler.Card) && PoweredUp.IsMet(peddler) == other, "Ethereal Peddler glows with " + why + ": " + other);
            Check(game.Process(PlayCardTask.Minion(p, fence)), "Underbelly Fence played (" + why + ")");
            var minion = (Minion)fence;
            Check(minion.AttackDamage == (other ? 3 : 2) && minion.IsRush == other, "Underbelly Fence's Battlecry with " + why + ": " + other);
        }
        // Spectral Cutlass: a neutral card played gives no Durability, a card from another class does.
        Game cutlass = Fight(CardClass.ROGUE);
        var c = cutlass.Player1;
        Generic.PlayCard(c, Add(c, "GIL_672"));
        var weapon = c.Hero.Weapon;
        int durability = weapon.Durability;
        cutlass.Process(PlayCardTask.Minion(c, Add(c, "CS2_120")));
        Check(weapon.Durability == durability, "Spectral Cutlass: a neutral card adds nothing");
        c.BaseMana = 10; c.UsedMana = 0;
        cutlass.Process(PlayCardTask.SpellTarget(c, Add(c, "CS2_029"), c.Opponent.Hero));
        Check(weapon.Durability == durability + 1, "Spectral Cutlass: a Mage card adds 1 Durability");
    }
}
