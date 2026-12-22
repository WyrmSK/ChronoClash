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

// remix 9.3 (the second pass over the silent cards): the situations where a card did something and its own sub-spell was never named.
// The prefab names here are invented, as in OwnEffects902Proof.
internal static partial class Remix2019Proof
{
    [GroupProof("remix-903-own-effects")]
    private static void OwnEffects903()
    {
        (Game Game, Controller Me, Controller Foe) Table(string id, params string[] effects)
        {
            var game = Stage863();
            foreach (var side in new[] { game.Player1, game.Player2 })
            {
                foreach (var old in side.BoardZone.ToArray()) side.SetasideZone.Add(side.BoardZone.Remove(old));
                foreach (var old in side.HandZone.ToArray()) side.SetasideZone.Add(side.HandZone.Remove(old));
                for (int i = 0; i < 5; i++) Entity.FromCard(side, Cards.FromId("CS2_231"), zone: side.DeckZone);
            }
            AuthoredSubSpells.Client = card => card == id
                ? new[] { new[] { "" }, new string[0], new string[0], new string[0], effects.Select(name => name + ".prefab:0123").ToArray() } : null;
            return (game, game.Player1, game.Player2);
        }
        List<PowerHistorySubSpellStart> Own(Game game) => game.PowerHistory.Last.OfType<PowerHistorySubSpellStart>()
            .Where(start => AuthoredSubSpells.Name(start.SpellPrefabGuid).StartsWith("Own_", StringComparison.Ordinal)).ToList();
        string Seen(Game game) => string.Join(" ", Own(game).Select(start => AuthoredSubSpells.Name(start.SpellPrefabGuid)));
        void Cast((Game Game, Controller Me, Controller Foe) t, string id, ICharacter aim = null) =>
            Check(t.Game.Process(PlayCardTask.Any(t.Me, Hold902(t.Me, Cards.FromId(id)), aim)), id + " is played");
        void Die(Game game, Minion minion) { minion.ToBeDestroyed = true; game.ProcessTasks(); game.DeathProcessingAndAuraUpdate(); }
        void Balanced(Game game)
        {
            int open = 0;
            foreach (var row in game.PowerHistory.Last) { open += row is PowerHistorySubSpellStart ? 1 : row is PowerHistorySubSpellEnd ? -1 : 0; Check(open >= 0, "a scope ends after it begins"); }
            Check(open == 0, "every scope ends");
        }
        try
        {
            var t = Table("CFM_753", "Own_HandBuff_ScaleUp_Super");
            var held = new[] { Hold902(t.Me, Cards.FromId("CS2_182"), 4), Hold902(t.Me, Cards.FromId("CS2_182"), 4) };
            Cast(t, "CFM_753");
            Check(Own(t.Game).Count == 1 && Own(t.Game)[0].Targets.OrderBy(id => id).SequenceEqual(held.Select(card => card.Id).OrderBy(id => id)),
                "a hand is raised with the card's own effect, once and on every card: " + Seen(t.Game));
            Balanced(t.Game);
            t = Table("CFM_753", "Own_HandBuff_Red_Super", "Own_HandBuff_Blue_Super");
            Hold902(t.Me, Cards.FromId("CS2_182"), 4); Cast(t, "CFM_753");
            Check(Own(t.Game).Count == 0 && t.Game.PowerHistory.Last.OfType<PowerHistorySubSpellStart>().Any(), "between two of its own the plain one stays");

            t = Table("RLK_605", "Own_Missile_Super");
            var friend = Put902(t.Me, "CS2_182"); Cast(t, "RLK_605", friend);
            Check(Seen(t.Game) == "Own_Missile_Super" && Own(t.Game)[0].Targets.SequenceEqual(new[] { friend.Id }), "a buff may fly as the card's only missile: " + Seen(t.Game));

            t = Table("SW_087t", "Own_OverrideSpawn_Super");
            Die(t.Game, Put902(t.Me, "SW_087t"));
            Check(t.Game.Process(EndTurnTask.Any(t.Me)) && t.Me.BoardZone.Any(m => m.Card.Id == "SW_087t"), "the Dreadsteed is back");
            Check(Seen(t.Game) == "Own_OverrideSpawn_Super", "what a timer brings arrives by the effect of the card that left the timer: " + Seen(t.Game));
            Balanced(t.Game);

            t = Table("EDR_818", "Own_Death_Impact_Super", "Own_OverrideCustomSpawn");
            Die(t.Game, Put902(t.Me, "EDR_818"));
            Check(Seen(t.Game) == "Own_Death_Impact_Super", "a Deathrattle opens with the effect named for it, beside one that waits: " + Seen(t.Game));

            t = Table("TLC_433t", "Own_TyraxBoneTerror_OverrideSpawn", "Own_TerrorsGrave_OverrideSpawn");
            Die(t.Game, Put902(t.Me, "TLC_433t"));
            Check(Seen(t.Game) == "Own_TerrorsGrave_OverrideSpawn", "a location arrives like a minion, by the spawn named after it: " + Seen(t.Game));

            t = Table("EDR_846", "Own_CardsInHand_OverrideSpawn");
            Cast(t, "EDR_846");
            Check(Own(t.Game).Count > 0 && Own(t.Game).All(start => start.Targets.Count == 0), "a spawn named for the hand shows the cards made in it: " + Seen(t.Game));
            Balanced(t.Game);

            t = Table("DMF_116", "Own_Impact_Copy_Super");
            Cast(t, "DMF_116", Put902(t.Foe, "CS2_182"));
            Check(Seen(t.Game) == "Own_Impact_Copy_Super", "a minion that becomes another still shows its own: " + Seen(t.Game));

            t = Table("DMF_195", "Own_Throw_FX");
            t.Me.Hero.Damage = 10; Cast(t, "DMF_195");
            Check(t.Me.Choice != null && Own(t.Game).Count == 0, "a spell that asks shows nothing while it waits");
            PlayerDecisionProof.Answer(t.Game, t.Me.Choice.Choices[0]);
            Check(Seen(t.Game) == "Own_Throw_FX", "and shows its effect with the answer: " + Seen(t.Game));
            Balanced(t.Game);

            t = Table("SC_003t", "Own_Impact_Transform_CardInHand_Super");
            var larva = Hold902(t.Me, Cards.FromId("SC_003t"));
            for (int turn = 0; turn < 2; turn++)
            {
                t.Game.Process(EndTurnTask.Any(t.Me)); t.Game.Process(EndTurnTask.Any(t.Foe));
                Check(t.Me.HandZone.Any(card => card.Id == larva.Id && card.Card.Id != "SC_003t") && Own(t.Game).Count == 1 && Own(t.Game)[0].Targets.SequenceEqual(new[] { larva.Id }),
                    "a card that changes in the hand shows it there, its first form and the next: " + Seen(t.Game));
            }

            t = Table("BE_055", "Own_CardInHand_Transform_Super");
            Cast(t, "BE_055");
            Check(t.Me.Choice != null && Own(t.Game).Count == 0, "a Battlecry that asks shows nothing while it waits");
            PlayerDecisionProof.Answer(t.Game, t.Me.Choice.Choices[0]);
            Check(Seen(t.Game) == "Own_CardInHand_Transform_Super", "and what the answer did shows with it: " + Seen(t.Game));
            Balanced(t.Game);

            t = Table("BE_728", "Own_DeckAE_Super", "Own_Hand_AE_Super");
            Hold902(t.Me, Cards.FromId("CS2_182"), 4); Cast(t, "BE_728");
            Check(Seen(t.Game) == "Own_DeckAE_Super", "a change no row tells still opens its play: " + Seen(t.Game));

            t = Table("DMF_709", "Own_Battlecry_DeckBoosh_Super");
            Put902(t.Me, "DMF_709"); Entity.FromCard(t.Me, Cards.FromId("CS2_050"), zone: t.Me.DeckZone);
            t.Game.Process(EndTurnTask.Any(t.Me));
            Check(Seen(t.Game) == "Own_Battlecry_DeckBoosh_Super", "a card with no Battlecry means its trigger by that name: " + Seen(t.Game));

            Check(AuthoredSubSpells.GiverOf("RLK_706e3") == "RLK_706" && AuthoredSubSpells.GiverOf("CS2_182") == "CS2_182", "an enchantment's id names its card");
        }
        finally { AuthoredSubSpells.Client = null; }
        Console.WriteLine("remix 9.3: the situations that were silent show the card's own effect");
    }
}
