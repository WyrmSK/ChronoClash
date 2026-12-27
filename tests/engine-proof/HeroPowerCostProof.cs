using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// Hero Power cost reductions must stack and the controller's lasting relics must survive installing another power.
internal static class HeroPowerCostProof
{
    private static Game NewGame(int rings = 0)
    {
        var deck = Enumerable.Repeat("CS2_182", 10).Select(Cards.FromId).ToList();
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = deck, Player2Deck = deck.ToList(), Shuffle = false, SkipMulligan = true, SkipCoin = true,
            History = true, RandomSeed = 11,
            Player1Loadout = rings > 0 ? Enumerable.Repeat("LOOTA_802", rings).ToArray() : null,
        });
        game.StartGame();
        return game;
    }

    [GroupProof("hero-power-cost")]
    internal static void Run()
    {
        int wispCost = Cards.FromId("EDR_851p").Cost;
        Game stacks = NewGame();
        Controller me = stacks.Player1;
        Core2026Proof.Check(me.Hero.HeroPower.Cost == 2, "a plain Fireblast costs (2)");
        Core2026Proof.Summon(me, "YOP_030");
        Core2026Proof.Check(me.Hero.HeroPower.Cost == 1, "one Felfire Deadeye makes the power cost (1)");
        Core2026Proof.Summon(me, "YOP_030");
        Core2026Proof.Check(me.Hero.HeroPower.Cost == 0, "two Felfire Deadeyes stack to make the power cost (0), got " + me.Hero.HeroPower.Cost);
        ImbueRules.Imbue(me, me.Hero);
        stacks.AuraUpdate();
        int twoFelfireCost = System.Math.Max(0, wispCost - 2);
        Core2026Proof.Check(me.Hero.HeroPower.Card.Id == "EDR_851p" && me.Hero.HeroPower.Cost == twoFelfireCost,
            "two Felfire Deadeyes keep their stacked reduction after Imbue: want (" + twoFelfireCost + "), got (" + me.Hero.HeroPower.Cost + ")");

        Game fresh = NewGame();
        Controller freshMage = fresh.Player1;
        ImbueRules.Imbue(freshMage, freshMage.Hero);
        fresh.AuraUpdate();
        Core2026Proof.Summon(freshMage, "YOP_030");
        Core2026Proof.Summon(freshMage, "YOP_030");
        Core2026Proof.Check(freshMage.Hero.HeroPower.Cost == twoFelfireCost,
            "two Felfire Deadeyes summoned after Imbue stack on the new power: want (" + twoFelfireCost + "), got (" + freshMage.Hero.HeroPower.Cost + ")");

        Game imbued = NewGame(rings: 1);
        Controller mage = imbued.Player1;
        Core2026Proof.Check(mage.Hero.HeroPower.Cost == 1, "Justicar's Ring takes the starting power from (2) to (1), got " + mage.Hero.HeroPower.Cost);
        ImbueRules.Imbue(mage, mage.Hero);
        imbued.AuraUpdate();
        Core2026Proof.Check(mage.Hero.HeroPower.Card.Id == "EDR_851p", "Imbue installs Blessing of the Wisp");
        int want = System.Math.Max(0, wispCost - 1);
        Core2026Proof.Check(mage.Hero.HeroPower.Cost == want,
            "Justicar's Ring still reduces the Imbued power to (" + want + "), got (" + mage.Hero.HeroPower.Cost + ")");
        Core2026Proof.Summon(mage, "YOP_030");
        Core2026Proof.Check(mage.Hero.HeroPower.Cost == twoFelfireCost,
            "Justicar's Ring and Felfire Deadeye stack after Imbue: want (" + twoFelfireCost + "), got (" + mage.Hero.HeroPower.Cost + ")");

        Game twoRings = NewGame(rings: 2);
        Controller ringed = twoRings.Player1;
        Core2026Proof.Check(ringed.Hero.HeroPower.Cost == 0,
            "two Justicar's Rings make the power cost (0), got (" + ringed.Hero.HeroPower.Cost + ")");
        ImbueRules.Imbue(ringed, ringed.Hero);
        twoRings.AuraUpdate();
        Core2026Proof.Check(ringed.Hero.HeroPower.Cost == twoFelfireCost,
            "two Justicar's Rings still give their stacked discount after Imbue: want (" + twoFelfireCost + "), got (" + ringed.Hero.HeroPower.Cost + ")");
        System.Console.WriteLine("PASS hero-power cost: Felfire stack, Justicar's Ring after Imbue, and both together");
    }
}
