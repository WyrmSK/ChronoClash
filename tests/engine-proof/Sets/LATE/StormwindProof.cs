using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    private static void Stormwind()
    {
        var g = New(); var p = g.Player1;
        Play(g, p, "SW_320");
        Check(p.BoardZone.Count == 7, "Rats");
        g = New(); p = g.Player1;
        var rat = Mine(g, "SW_455");
        Die(g, rat);
        Check(p.BoardZone.Count == 5, "Rodent Nest");

        g = New(); p = g.Player1;
        var yeti = Mine(g, Yeti);
        Play(g, p, "SW_432", yeti);
        Check(yeti.AttackDamage == 8 && yeti.Health == 7 && yeti.HasDeathrattle, "Kodo Mount " + yeti.AttackDamage + "/" + yeti.Health);
        Die(g, yeti);
        Check(p.BoardZone.Any(m => m.Card.Id == "SW_432t"), "Kodo");
        Play(g, p, "SW_437");
        Play(g, p, "SW_443", p.BoardZone[0]);
        Play(g, p, "SW_316", p.BoardZone[0]);
        Play(g, p, "SW_458", p.BoardZone[0]);
        Play(g, p, "SW_087", p.BoardZone[0]);
        var mount = p.BoardZone[0];
        Die(g, mount);
        Check(p.BoardZone.Count >= 4, "mount deathrattles " + p.BoardZone.Count);
        Play(g, p, "SW_422b");
        g = New(); p = g.Player1;
        var steed = Mine(g, "SW_087t");
        Die(g, steed);
        Pass(g);
        Check(p.BoardZone.Count(m => m.Card.Id == "SW_087t") == 1, "Dreadsteed returns");

        g = New(); p = g.Player1;
        var foe = Theirs(g, Yeti);
        Play(g, p, "SW_108", foe);
        Check(foe.Damage == 2 && p.HandZone.Any(c => c.Card.Id == "SW_108t"), "First Flame");
        Play(g, p, "SW_110", g.Player2.Hero);
        Check(g.Player2.Hero.Damage == 2 && p.DeckZone.Any(c => c.Card.Id == "SW_110"), "Ignite " + g.Player2.Hero.Damage + " " + p.DeckZone.Count(c => c.Card.Id == "SW_110") + " " + p.DeckZone.Count + " " + p.HandZone.Count);
        Add(p, "CS2_029");
        Play(g, p, "SW_462");
        g.DeathProcessingAndAuraUpdate();
        Check(p.HandZone.First(c => c.Card.Id == "CS2_029").Cost == 2, "Hot Streak");
        Play(g, p, "SW_109");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "SW_107");

        g = New(); p = g.Player1;
        Mine(g, "SW_026");
        Play(g, p, "SW_033");
        Check(p.BoardZone.Any(m => m.Card.Id == "EX1_tk11"), "Spirit Alpha");
        Play(g, p, "SW_034");
        g.DeathProcessingAndAuraUpdate();
        Play(g, p, "SW_114", g.Player2.Hero);
        Play(g, p, "SW_035");
        if (p.Choice != null) Answer(g);

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        var bait = Mine(g, "SW_068");
        Play(g, p, "SW_023", bait);
        Check(bait.Damage == 4, "Provoke " + bait.Damage);
        Play(g, p, "SW_027", bait);
        Play(g, p, "SW_094");
        Check(p.Hero.Armor == 8, "Heavy Plate");
        Play(g, p, "SW_085");
        var golem = Mine(g, "SW_097");
        Power(g, golem);
        Check(p.DeckZone.Count(c => c.Card.Id == "SW_097t") == 2, "Golem parts");

        g = New(); p = g.Player1;
        Play(g, p, "SW_012");
        foe = Theirs(g, Yeti);
        Play(g, p, "SW_442", g.Player2.Hero);
        Check(foe.Damage == 1, "Shadowcloth Needle");
        Mine(g, "SW_445");
        Play(g, p, "SW_311");
        Check(g.Player2.Hero.Damage >= 7 && p.DeckZone.Count(c => c.Card.Id == "SW_311t") == 3, "Garrote " + g.Player2.Hero.Damage + " " + p.DeckZone.Count(c => c.Card.Id == "SW_311t"));
        Play(g, p, "SW_441");
        Play(g, p, "SW_444");

        g = New(deck: Enumerable.Repeat(Raptor, 12).ToArray()); p = g.Player1;
        Mine(g, "SW_080");
        int held = p.HandZone.Count;
        End(g);
        int mid = p.HandZone.Count;
        End(g);
        Check(p.HandZone.Count >= held + 4, "Cornelius " + held + " " + mid + " " + p.HandZone.Count + " deck " + p.DeckZone.Count);
        foreach (var id in new[] { "SW_054", "SW_056", "SW_059", "SW_064", "SW_065", "SW_074", "SW_081", "SW_307", "SW_418", "SW_411" })
        {
            var game = New(); var me = game.Player1;
            var beast = Mine(game, Raptor);
            Play(game, me, id, id == "SW_064" ? beast : null);
            if (me.Choice != null) Answer(game);
        }
        g = New(); p = g.Player1;
        Play(g, p, "SW_306");
        foreach (var id in new[] { "SW_006", "SW_036", "SW_057", "SW_060", "SW_063", "SW_069" })
            Mine(g, id);
        Pass(g);
        foreach (var minion in p.BoardZone.ToArray()) if (!minion.ToBeDestroyed) Die(g, minion);

        g = New(); p = g.Player1;
        foe = Theirs(g, Yeti);
        Play(g, p, "DED_517", foe);
        Check(p.BoardZone.Single().Health == 3, "Arcane Overflow");
        foe = Theirs(g, Yeti);
        Play(g, p, "DED_502", foe);
        Check(foe.AttackDamage == 1 && foe.Health == 1, "Righteous Defense " + foe.AttackDamage + "/" + foe.Health);
        Play(g, p, "DED_001a");
        Check(p.BoardZone.Any(m => m.Card.Id == "DED_001at"), "Shark Form");
        foreach (var id in new[] { "DED_006", "DED_007", "DED_008", "DED_521", "DED_524", "DED_500", "DED_504", "DED_005", "DED_512" })
        {
            Play(g, p, id);
            g.DeathProcessingAndAuraUpdate();
            while (p.BoardZone.Count > 4) Die(g, p.BoardZone[0]);
        }
        var shipment = Add(p, "DED_504");
        p.UsedMana = 0;
        g.Process(TradeCardTask.Any(p, shipment));
        Check(shipment[GameTag.TAG_SCRIPT_DATA_NUM_1] == 4, "Wicked Shipment upgrades when traded");
        TradeToUpgrade();
    }

    // remix 8.73 (in game: Wind-Up Musician kept its number after a trade): every card that says a trade upgrades it raises the number
    // it prints, keeps it in the deck and shows it when drawn again, and its effect uses it.
    private static void TradeToUpgrade()
    {
        var upgrading = Cards.All.Where(c => c.Implemented && c.Collectible && c.Text != null && c.Text.Contains("Trade")
            && c.Text.IndexOf("upgrade", System.StringComparison.OrdinalIgnoreCase) >= 0).Select(c => c.Id).OrderBy(id => id, System.StringComparer.Ordinal).ToArray();
        Check(new[] { "DED_504", "DED_512", "TOY_509", "TOY_802", "TOY_880" }.All(upgrading.Contains), "the cards a trade upgrades: " + string.Join(",", upgrading));
        foreach (string id in upgrading)
        {
            var game = New(); var me = game.Player1;
            var card = Add(me, id);
            int printed = card[GameTag.TAG_SCRIPT_DATA_NUM_1], step = id == "DED_504" ? 2 : 1;
            Check(printed > 0, id + " prints its first number");
            for (int trade = 1; trade <= 2; trade++)
            {
                me.UsedMana = 0;
                Check(game.Process(TradeCardTask.Any(me, card)), id + " trades");
                Check(card[GameTag.TAG_SCRIPT_DATA_NUM_1] == printed + step * trade, id + " prints " + (printed + step * trade) + " after trade " + trade + ": " + card[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                if (card.Zone == me.DeckZone) SabberStoneCore.Actions.Generic.Draw(me, card);
                Check(card.Zone == me.HandZone && card[GameTag.TAG_SCRIPT_DATA_NUM_1] == printed + step * trade, id + " keeps it when drawn");
            }
            if (id == "TOY_509")
            {
                var foe = Theirs(game, Yeti);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card)) && foe.Damage == printed + 2, "Wind-Up Musician deals what it prints: " + foe.Damage);
            }
            if (id == "TOY_880")
            {
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card)) && me.BoardZone.Count == printed + 3, "Wind-Up Enforcer summons what it prints: " + me.BoardZone.Count);
            }
            if (id == "TOY_802")
            {
                me.UsedMana = 8;
                Check(game.Process(PlayCardTask.Any(me, card)) && me.UsedMana == 8 + card.Cost - (printed + 2), "Wind-Up Sapling refreshes what it prints: " + printed + " " + me.UsedMana);
            }
        }
    }
}
