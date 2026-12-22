using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Presentation;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// remix 9.2 (the user: E.T.C., The Demon Seed, Winslow and many more show nothing): the sub-spell a card's CardDef names is shown by one
// rule (AuthoredSubSpells). The prefab names here are invented: the real ones are read from the client by the plugin.
internal static partial class Remix2019Proof
{
    // Drown, Gone Fishin': the minion itself goes to the bottom of the deck, clean, with no other card made.
    [GroupProof("remix-902-bottom-of-deck")]
    private static void BottomOfDeck902()
    {
        var game = Stage863();
        var me = game.Player1; var foe = game.Player2;
        Entity.FromCard(me, Cards.FromId("CS2_231"), zone: me.DeckZone);
        var caught = Put902(foe, "CS2_182");
        caught.TakeDamage(foe.Hero, 2);
        int deck = me.DeckZone.Count, made = game.IdEntityDic.Count;
        var drown = Hold902(me, Cards.FromId("TID_920"));
        made++;
        Check(game.Process(PlayCardTask.Any(me, drown, caught)), "Drown is played on an enemy minion");
        Check(caught.Zone == me.DeckZone && caught.Controller == me && me.DeckZone.Count == deck + 1 && me.DeckZone[0] == caught && caught.Damage == 0
            && !foe.BoardZone.Contains(caught) && game.IdEntityDic.Count == made, "the same minion is on the bottom of the caster's deck, undamaged");
        var rows = game.PowerHistory.Last;
        int hide = rows.FindIndex(e => e is PowerHistoryHideEntity hidden && hidden.EntityID == caught.Id),
            moved = rows.FindIndex(e => e is PowerHistoryTagChange tag && tag.EntityId == caught.Id && tag.Tag == GameTag.ZONE && tag.Value == (int)Zone.DECK);
        Check(hide >= 0 && moved > hide, "the client hides it, then flies it to the deck");

        // remix 9.12 (the user: the minion Terrify sends off is gone before its card flies): the same for a deck's shuffle and for a hand.
        foreach (string id in new[] { "TOY_357", "DEEP_021", "BAR_080" })
        {
            game = Stage863();
            me = game.Player1; foe = game.Player2;
            caught = Put902(foe, "CS2_182");
            caught.TakeDamage(foe.Hero, 2);
            var held = Hold902(me, Cards.FromId(id));
            if (id == "BAR_080") Hold902(foe, Cards.FromId("CS2_231"));
            made = game.IdEntityDic.Count;
            Check(game.Process(PlayCardTask.Any(me, held, id == "TOY_357" ? null : caught)), id + " is played");
            var to = id == "TOY_357" ? foe.DeckZone : id == "DEEP_021" ? me.HandZone : (SabberStoneCore.Model.Zones.IZone)foe.HandZone;
            Check(caught.Zone == to && caught.Damage == 0 && !foe.BoardZone.Contains(caught) && game.IdEntityDic.Count == made, id + " moves the minion itself, with no other card made");
        }
        Console.WriteLine("remix 9.2: a drowned minion goes to the deck itself");
    }

    [GroupProof("remix-902-own-effects")]
    private static void OwnEffects902()
    {
        string Fx(string name) => name + ".prefab:0123";
        List<(string Name, int Targets, int Rows)> Play(string id, string[] effects, string play = "", Func<Game, ICharacter> aim = null)
        {
            var game = Stage863();
            var me = game.Player1; var foe = game.Player2;
            Put902(me, "CS2_231"); Put902(foe, "CS2_182"); Put902(foe, "CS2_182");
            Entity.FromCard(me, Cards.FromId("CS2_231"), zone: me.DeckZone);
            AuthoredSubSpells.Client = card => card == id ? new[] { new[] { play }, new string[0], new string[0], new string[0], effects.Select(Fx).ToArray() } : null;
            Check(game.Process(PlayCardTask.Any(me, Hold902(me, Cards.FromId(id)), aim?.Invoke(game))), id + " is played");
            var shown = new List<(string, int, int)>();
            var open = new Stack<(PowerHistorySubSpellStart Start, int At)>();
            var rows = game.PowerHistory.Last;
            for (int at = 0; at < rows.Count; at++)
            {
                if (rows[at] is PowerHistorySubSpellStart start) open.Push((start, at));
                if (!(rows[at] is PowerHistorySubSpellEnd)) continue;
                Check(open.Count > 0, id + ": every scope that ends had begun");
                var scope = open.Pop();
                string name = AuthoredSubSpells.Name(scope.Start.SpellPrefabGuid);
                if (effects.Contains(name)) shown.Add((name, scope.Start.Targets.Count, at - scope.At - 1));
            }
            Check(open.Count == 0, id + ": every scope ends");
            return shown;
        }
        string Seen(List<(string Name, int Targets, int Rows)> shown) => string.Join(" ", shown.Select(s => s.Name + "/" + s.Targets));
        Func<Game, ICharacter> first = game => game.Player2.BoardZone[0];
        try
        {
            string seen = Seen(Play("CS2_150", new[] { "Own_Missile_Super" }, aim: first));
            Check(seen == "Own_Missile_Super/1", "a Battlecry's damage flies as the card's own missile: " + seen);
            seen = Seen(Play("CS2_150", new[] { "Own_Missile_Super" }, play: Fx("Own_PlayEffect"), aim: first));
            Check(seen == "", "a card whose play effect the client starts by itself gets nothing more: " + seen);
            seen = Seen(Play("CS2_150", new[] { "Own_Missile_Super" }, play: Fx("Own_Cast_IdleOnly"), aim: first));
            Check(seen == "Own_Missile_Super/1", "a play effect that only charges up does not count: " + seen);
            seen = Seen(Play("CS2_150", new[] { "Own_DrawAndHold_Super", "Own_Deathrattle_Missile" }, aim: first));
            Check(seen == "", "an effect that waits for something else, or for the death, is not shown: " + seen);
            var area = Play("EX1_400", new[] { "Own_AE_BothSides_Super" });
            Check(area.Count == 1 && area[0].Targets == 0, "damage to every minion is one effect, not one for each hit: " + Seen(area));
            seen = Seen(Play("CS2_196", new[] { "Own_OverrideSpawn" }));
            Check(seen == "Own_OverrideSpawn/0", "a summon arrives by the card's own spawn: " + seen);
            seen = Seen(Play("EX1_015", new[] { "Own_Battlecry_FX" }));
            Check(seen == "Own_Battlecry_FX/1", "a Battlecry that shows nothing else opens with the card's own effect: " + seen);
            seen = Seen(Play("EX1_015", new[] { "Own_OnHero_Super" }));
            Check(seen == "Own_OnHero_Super/1", "an effect for the hero lands on it: " + seen);
            seen = Seen(Play("CS2_182", new[] { "Own_Battlecry_FX" }));
            Check(seen == "", "a minion that did nothing shows nothing: " + seen);

            AuthoredSubSpells.Client = card => new[] { new string[0], new string[0], new string[0], new[] { "", Fx("Own_Upgrade") }, new string[0] };
            Check(AuthoredSubSpells.HandUpgrade("X", 1) == Fx("Own_Upgrade") && AuthoredSubSpells.HandUpgrade("X", 0) == null
                && AuthoredSubSpells.HandUpgrade("X", 2) == null && AuthoredSubSpells.HandUpgrade("X", -1) == null, "a card in the hand shows its own trigger slot, when it has one");
            string[][] Option(string play) => new[] { new[] { Fx(play) }, new string[0], new string[0], new string[0], new string[0] };
            string[][] Chooser(params string[] subs) => new[] { new[] { "" }, new string[0], subs.Select(Fx).ToArray(), new string[0], new string[0] };
            AuthoredSubSpells.Client = card => card == "Xa" ? Option("One") : card == "Xb" ? Option("Two") : card == "Crossed" || card == "X" ? Chooser("Two", "One") : null;
            Check(AuthoredSubSpells.ChosenSlot("X", 0) == 1 && AuthoredSubSpells.ChosenSlot("X", 1) == 0 && AuthoredSubSpells.ChosenSlot("CORE_X", 0) == 0
                && AuthoredSubSpells.ChosenSlot("Crossed", 0) == 0 && AuthoredSubSpells.ChosenSlot("X", -1) == -1, "crossed options are told by their own cards; unknown ones stay");
            AuthoredSubSpells.Client = card => card == "Xa" ? Option("One") : card == "Xb" ? Option("Two") : Chooser("One", "Two");
            Check(AuthoredSubSpells.ChosenSlot("X", 0) == 0 && AuthoredSubSpells.ChosenSlot("X", 1) == 1, "options in order stay");
            AuthoredSubSpells.Client = card => throw new InvalidOperationException();
            Check(AuthoredSubSpells.HandUpgrade("X", 1) == null, "a client that cannot answer changes nothing");
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix 9.2: a card's own sub-spell is shown by one rule");
    }
}
