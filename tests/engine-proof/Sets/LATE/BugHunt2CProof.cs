using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // remix 12/12, second bug hunt (reviewed non-reacting cards, part C).
    private static void BugHunt2C()
    {
        static void Settle(Game game, Controller me)
        {
            for (int i = 0; i < 5 && me.Choice != null; i++) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
        }
        static void EmptyDeck(Controller me)
        {
            foreach (var card in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(card));
        }
        {
            var game = New(); var me = game.Player1;
            EmptyDeck(me);
            Play(game, me, "BAR_919");
            End(game);
            var imps = me.BoardZone.Where(m => m.Card.Id != "BAR_919").ToArray();
            Check(imps.Length == 6 && imps.All(m => m.Card.Id == "BAR_914t3" && m.AttackDamage == 3 && m.Health == 2),
                "Neeru Fireblade's portal fills the board with 3/2 Imps: " + string.Join(",", imps.Select(m => m.Card.Id)));
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Theirs(game, Yeti);
            me[(GameTag)32900] = 2;
            Play(game, me, "DEEP_007");
            var murloc = them.BoardZone.Single();
            Check(murloc.Card.IsRace(Race.MURLOC) && murloc.AttackDamage == 1 && murloc.Health == 1,
                "Sir Finley, the Intrepid turns enemies into 1/1 Murlocs: " + murloc.Card.Id);
        }
        {
            var game = New(deck: new[] { Yeti, Raptor }); var me = game.Player1; var them = me.Opponent;
            Started(me);
            var yeti = Theirs(game, Yeti); var raptor = Theirs(game, Raptor);
            var theldurin = (Minion)Play(game, me, "WW_815");
            Check(theldurin.Damage == 0 && yeti.Damage == 3 && raptor.Zone != them.BoardZone && them.Hero.Damage == 3,
                "Theldurin, Immune, attacks each enemy itself: " + theldurin.Damage + " " + yeti.Damage + " " + them.Hero.Damage);
            End(game);
            Check(!theldurin.IsImmune, "Theldurin's Immune lasts the turn");
        }
        {
            var game = New(); var me = game.Player1;
            Entity.FromCard(me, Cards.FromId("CS2_029"), null, me.DeckZone);
            Play(game, me, "TTN_712");
            Check(me.HandZone.Any(c => c.Card.Id == "CS2_029") && me.DeckZone.All(c => c.Card.Id != "CS2_029"),
                "Sharp-Eyed Seeker draws a card put into the deck");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, Raptor);
            var fromDeck = Generic.Draw(me);
            PlayEntity(game, me, fromDeck);
            var raden = Mine(game, "TTN_481");
            Die(game, raden);
            Check(me.BoardZone.Count(m => m.Card.Id == Raptor) == 2 && me.BoardZone.Count(m => m.Card.Id == Yeti) == 1,
                "Ra-den summons the played minion that did not start in the deck, not the deck's one");
        }
        {
            var game = New(); var me = game.Player1;
            me.Hero.Armor = 5;
            Play(game, me, "CS2_029", me.Hero);
            int hand = me.HandZone.Count;
            Play(game, me, "TTN_469");
            Check(me.HandZone.Count == hand + 2, "Stoneskin Armorer counts Armor lost this turn: " + (me.HandZone.Count - hand));
        }
        {
            var game = New(deck: new[] { "CS2_029", Yeti }); var me = game.Player1;
            var yeti = Mine(game, Yeti); yeti.Damage = 3;
            Play(game, me, "CS2_007", yeti);
            Play(game, me, "WC_803");
            Check(me.Choice != null, "healing a minion lets Cleric of An'she Discover");
            Settle(game, me);
            Check(me.HandZone.Count(c => c.Card.Id == "CS2_029") == 1 && me.DeckZone.All(c => c.Card.Id != "CS2_029"),
                "Cleric of An'she draws the spell out of the deck");
        }
        {
            var game = New(deck: new[] { Raptor }); var me = game.Player1;
            Play(game, me, "TTN_487");
            Settle(game, me);
            Check(me.HandZone.Any(c => c.Card.Id == Raptor) && me.DeckZone.Count == 0 && me.BoardZone.Any(m => m.Card.Id == "TTN_487t"),
                "Loken draws the minion it Discovers");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SW_433");
            Check(me.SecretZone.HasQuest, "a Questline is a Quest");
            Play(game, me, "YOD_030");
            Check(me.HandZone.Any(c => c.Card.Id == "GAME_005"), "Licensed Adventurer sees a Questline");
        }
        {
            var game = New(); var me = game.Player1;
            var queen = Add(me, "TSC_641");
            for (int i = 0; i < 3; i++) Play(game, me, "GAME_005");
            PlayEntity(game, me, queen);
            var offer = me.Choice?.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToArray() ?? new string[0];
            Check(offer.Length >= 2 && offer.All(id => id.StartsWith("TSC_641t")), "Queen Azshara offers a choice of Ancient Relics: "
                + string.Join(",", offer));
            int pick = me.Choice.Choices.FirstOrDefault(id => game.IdEntityDic[id].Card.Id == "TSC_641tc");
            if (pick == 0) pick = me.Choice.Choices[0];
            string chosen = game.IdEntityDic[pick].Card.Id;
            game.Process(ChooseTask.Pick(me, pick));
            Check(chosen == "TSC_641tc" ? me.Hero.Weapon?.Card.Id == "TSC_641tc" && me.Hero.Weapon.ActivatedTrigger != null
                : me.HandZone.Any(c => c.Card.Id == chosen), "the chosen relic is equipped or held: " + chosen);
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Play(game, me, "SW_112");
            Play(game, me, "CS2_029", them.Hero);
            Check(them.Hero.Damage == 8, "Prestor's Pyromancer boosts a Fire spell drawn after it: " + them.Hero.Damage);
            Play(game, me, "CS2_029", them.Hero);
            Check(them.Hero.Damage == 14, "only the next Fire spell: " + them.Hero.Damage);
        }
        {
            var game = New(); var me = game.Player1;
            Die(game, (Minion)Play(game, me, "TOY_385"));
            for (int i = 0; i < 8; i++) Die(game, (Minion)Play(game, me, "NEW1_023"));
            Play(game, me, "TOY_385");
            Check(game.HistoryFacts.Query.Events<ExtraTurnGrantedFact>().Count(f => f.ControllerId == me.Id) == 1,
                "a Zarimi played too early does not use up the extra turn");
        }
        {
            var game = New(); var me = game.Player1;
            Die(game, Mine(game, "WW_418"));
            me.GraveyardZone.Add(me.HandZone.Remove(Add(me, "WW_420")));
            Play(game, me, "WW_421");
            Check(me.BoardZone.Any(m => m.Card.Id == "WW_418" && m.HasWindfury) && me.BoardZone.All(m => m.Card.Id != "WW_420"),
                "Kingpin Pud resurrects the Ogre-Gang that died, not one that never did");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "EX1_287");
            Add(me, "EX1_287"); Add(me, "EX1_294");
            Play(game, me, "YOP_016");
            Check(me.SecretZone.Any(s => s.Card.Id == "EX1_294"), "Sparkjoy Cheat casts the Secret that is not already in play");
        }
        {
            var game = New(); var me = game.Player1;
            me.Hero.Armor = 10;
            Play(game, me, "CS2_029", me.Hero);
            Check(me.Hero.Damage == 0, "the Fireball hit only Armor");
            Play(game, me, "WORK_032");
            Check(me.BoardZone.Count(m => m.Card.Id == "WORK_032") == 2, "Job Shadower counts damage that Armor took");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var yeti = Theirs(game, Yeti);
            me.Hero.Armor = 10;
            Play(game, me, "CS2_029", me.Hero);
            Play(game, me, "VAC_414");
            Check(yeti.Damage == 3, "Hot Coals counts damage that Armor took: " + yeti.Damage);
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Mine(game, "REV_016");
            them.Hero.Armor = 10;
            Play(game, me, "CS2_029", them.Hero);
            int hand = me.HandZone.Count;
            End(game);
            Check(me.HandZone.Count == hand + 1, "Crooked Cook counts damage the enemy's Armor took");
        }
        {
            var game = New(); var me = game.Player1;
            me.Hero.Armor = 10;
            Play(game, me, "CS2_029", me.Hero);
            var horror = Add(me, "TTN_462");
            game.AuraUpdate();
            Check(horror.Cost == 9 - 6, "Imprisoned Horror counts each point of damage taken on your turns: " + horror.Cost);
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            me.Hero.Armor = 10;
            End(game);
            Play(game, them, "CS2_029", me.Hero);
            End(game);
            var marshal = Add(me, "AV_135");
            game.AuraUpdate();
            Check(marshal.Cost == 1, "Stormpike Marshal counts damage Armor took on the opponent's turn: " + marshal.Cost);
        }
        {
            var game = New(); var me = game.Player1;
            Add(me, "BT_035");
            Play(game, me, "AV_308");
            Check(me.Choice != null, "Grave Defiler lets the player choose the Fel spell");
            Settle(game, me);
            Check(me.HandZone.Count(c => c.Card.Id == "BT_035") == 2, "Grave Defiler copies the chosen Fel spell");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            for (int i = 0; i < 2; i++)
            {
                Play(game, me, "CS2_029", me.Hero);
                Pass(game);
            }
            Play(game, me, "CS2_029", me.Hero);
            Mine(game, "CS2_142");
            Play(game, me, "SW_113");
            Check(them.Hero.Damage == 21, "Grand Magus Antonidas casts three real Fireballs (Spell Damage applies): " + them.Hero.Damage);
        }
    }
}
