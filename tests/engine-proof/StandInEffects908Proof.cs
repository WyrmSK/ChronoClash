using System;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 9.8: damage from a card the client has nothing to show for, a deck's effect on the side its cards went to, Health stolen, and a
// card cast as it is drawn. The prefab names given to a card here are invented, as in OwnEffects902Proof.
internal static class StandInEffects908Proof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "stand-in effects: " + message);
    private static string[][] Slots(params string[] sub) => new[] { new[] { "" }, new string[0], new string[0], new string[0], sub };

    private static Game Fight()
    {
        var game = new Game(new GameConfig {
            StartPlayer = 1, Player1HeroClass = CardClass.DEATHKNIGHT, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(),
            Player2Deck = Enumerable.Repeat("CS2_182", 20).Select(Cards.FromId).ToList(), FormatType = FormatType.FT_WILD, FillDecks = false,
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 2012, SkipCoin = true, EnableCorpses = true });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            while (p.HandZone.Count > 0) p.SetasideZone.Add(p.HandZone.Remove(p.HandZone[0]));
            p.BaseMana = 10; p.UsedMana = 0;
        }
        return game;
    }

    private static Minion Put(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static IPlayable Cast(Game game, string id, ICharacter target = null)
    {
        var card = Entity.FromCard(game.CurrentPlayer, Cards.FromId(id), zone: game.CurrentPlayer.HandZone);
        Check(game.Process(PlayCardTask.Any(game.CurrentPlayer, card, target)), id + " is played");
        return card;
    }

    private static PowerHistorySubSpellStart[] Shown(Game game) => game.PowerHistory.Last.OfType<PowerHistorySubSpellStart>().ToArray();

    private static void Balanced(Game game)
    {
        int open = 0;
        foreach (var row in game.PowerHistory.Last)
        { open += row is PowerHistorySubSpellStart ? 1 : row is PowerHistorySubSpellEnd ? -1 : 0; Check(open >= 0 && open <= 1, "scopes do not nest"); }
        Check(open == 0, "every scope ends");
    }

    private static PowerHistorySubSpellStart[] Rime(Func<string, string[][]> client)
    {
        AuthoredSubSpells.Client = client;
        var game = Fight();
        var rime = Put(game.Player1, "RLK_907t");
        game.PowerHistory.Last.Clear();
        Cast(game, "CS2_029", rime);
        var shown = Shown(game).Where(start => start.Source == rime.Id).ToArray();
        Balanced(game);
        if (shown.Length == 1) Check(shown[0].Targets.SequenceEqual(new[] { game.Player2.Hero.Id }), "Rime Elemental's missile goes to the enemy it hits");
        return shown;
    }

    [GroupProof("remix-stand-ins-908")]
    internal static void Run()
    {
        try
        {
            var frost = Rime(id => id == "RLK_907t" ? Slots() : null);
            Check(frost.Length == 1 && AuthoredSubSpells.Name(frost[0].SpellPrefabGuid).Contains("Frost_Missile"), "Rime Elemental's Deathrattle throws one ball of frost: "
                + string.Join(" ", frost.Select(start => start.SpellPrefabGuid)));
            Check(Rime(null).Length == 0 && Rime(id => null).Length == 0, "no stand-in for a card the client did not answer for");
            Check(Rime(id => id != "RLK_907t" ? null : new[] { new[] { "" }, new string[0], new string[0], new[] { "Own_Death_FX.prefab:01" }, new string[0] }).Length == 0,
                "no stand-in beside the effect the client plays by itself");

            // remix 9.12: Armor, with the hero already armored: the shield, once for the Battlecry and once for the death.
            foreach (bool known in new[] { true, false })
            {
                AuthoredSubSpells.Client = id => id != "CORE_RLK_657" ? null : known ? Slots()
                    : new[] { new[] { "Own_Play_FX.prefab:04" }, new string[0], new string[0], new[] { "Own_Death_FX.prefab:05" }, new string[0] };
                var keep = Fight();
                keep.Player1.Hero.GainArmor(keep.Player1.Hero, 3);
                PowerHistorySubSpellStart[] Shields() => Shown(keep).Where(start => start.SpellPrefabGuid == StandInMissiles.Shield).ToArray();
                keep.PowerHistory.Last.Clear();
                var king = (Minion)Cast(keep, "CORE_RLK_657");
                var arrived = Shields(); Balanced(keep);
                keep.PowerHistory.Last.Clear();
                king.Destroy(); keep.DeathProcessingAndAuraUpdate();
                var left = Shields(); Balanced(keep);
                Check(keep.Player1.Hero.Armor == 15 && arrived.Length == (known ? 1 : 0) && left.Length == arrived.Length
                    && arrived.Concat(left).All(start => start.Source == keep.Player1.Hero.Id && start.Targets.SequenceEqual(new[] { keep.Player1.Hero.Id })),
                    "Underking's shield: " + arrived.Length + " on arrival, " + left.Length + " on death");
            }

            // An area effect is one volley, and a Hero Power has none.
            AuthoredSubSpells.Client = id => id == "EX1_249" || id == "HERO_08bp" ? Slots() : null;
            var geddon = Fight();
            var baron = Put(geddon.Player1, "EX1_249");
            foreach (string id in new[] { "CS2_200", "CS2_200", "CS2_182" }) Put(geddon.Player2, id);
            geddon.PowerHistory.Last.Clear();
            Check(geddon.Process(EndTurnTask.Any(geddon.Player1)), "the turn ends");
            var volley = Shown(geddon).Where(start => start.Source == baron.Id).ToArray();
            Check(volley.Length == 1 && volley[0].Targets.Distinct().Count() == volley[0].Targets.Count && volley[0].Targets.Count >= 4, "Baron Geddon's fire is one volley at everyone: "
                + string.Join(" ", volley.Select(start => start.SpellPrefabGuid + "x" + start.Targets.Count)));
            Balanced(geddon);
            geddon.Player2.BaseMana = 10; geddon.Player2.UsedMana = 0;
            Check(geddon.Process(HeroPowerTask.Any(geddon.Player2, geddon.Player1.Hero)) && !Shown(geddon).Any(start => start.Source == geddon.Player2.Hero.Id), "a Hero Power gets none");

            // The Living Plague: its wave over the deck the Blights went to.
            foreach (bool rival in new[] { true, false })
            {
                AuthoredSubSpells.Client = id => id == "JAIL_443" ? Slots("Own_DeckAE_FX.prefab:02") : null;
                var plague = Fight();
                var minion = Put(plague.Player1, "JAIL_443");
                var hit = rival ? plague.Player2.Hero : plague.Player1.Hero;
                plague.PowerHistory.Last.Clear();
                if (rival)
                {
                    minion.IsExhausted = false;
                    Check(plague.Process(MinionAttackTask.Any(plague.Player1, minion, hit)), "The Living Plague attacks");
                    var wave = Shown(plague).Where(start => start.SpellPrefabGuid.StartsWith("Own_DeckAE")).ToArray();
                    Check(wave.Length == 1 && wave[0].Source == plague.Player2.Hero.Id, "The Living Plague's wave is over the opponent's deck");
                    Balanced(plague);
                }
            }

            // G'huun: the Health leaves every minion it marks, into him.
            AuthoredSubSpells.Client = id => id == "BE_287" ? Slots("Own_Absorb_Super.prefab:03") : null;
            var blood = Fight();
            var prey = new[] { "CS2_231", "CS2_182" }.Select(id => Put(blood.Player2, id).Id).ToArray();
            blood.PowerHistory.Last.Clear();
            var ghuun = Cast(blood, "BE_287");
            var drawn = Shown(blood).Where(start => start.SpellPrefabGuid.StartsWith("Own_Absorb")).ToArray();
            Check(drawn.Length == 1 && drawn[0].Source == ghuun.Id && drawn[0].Targets.Count > 0 && drawn[0].Targets.Distinct().Count() == drawn[0].Targets.Count
                && drawn[0].Targets.All(id => prey.Contains(id)) && drawn[0].Targets.Contains(prey[0]), "G'huun drinks from those he steals from: " + string.Join(",", drawn.SelectMany(start => start.Targets)));
            Balanced(blood);

            // Blight: the blow is on the drawn card, before it leaves the hand.
            AuthoredSubSpells.Client = id => id == "JAIL_443t" ? Slots() : null;
            var sick = Fight();
            var blight = Entity.FromCard(sick.Player2, Cards.FromId("JAIL_443t"), zone: sick.Player2.DeckZone);
            while (sick.Player2.DeckZone.Count > 1) sick.Player2.SetasideZone.Add(sick.Player2.DeckZone.Remove(sick.Player2.DeckZone.First(card => card.Id != blight.Id)));
            sick.PowerHistory.Last.Clear();
            Check(sick.Process(EndTurnTask.Any(sick.Player1)), "the turn ends");
            var rows = sick.PowerHistory.Last;
            int cast = rows.FindIndex(row => row is PowerHistoryBlockStart { BlockType: BlockType.TRIGGER } start && start.Source == blight.Id);
            Check(cast >= 0 && rows[cast + 1] is PowerHistorySubSpellStart blow && blow.Source == blight.Id && blow.Targets.SequenceEqual(new[] { sick.Player2.Hero.Id })
                && Shown(sick).Length == 1 && sick.Player2.Hero.Damage > 0, "Blight strikes from the drawn card, once");
            Balanced(sick);
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix stand-in effects: Rime Elemental, Baron Geddon, The Living Plague, G'huun and Blight show what they do");
    }
}
