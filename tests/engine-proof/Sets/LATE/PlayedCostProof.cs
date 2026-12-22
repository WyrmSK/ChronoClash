using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // remix 8.33: a card counts at the Cost it was played for (CostRules.PlayedCost), not its printed Cost.
    private static void PlayedCost()
    {
        // Puts a card in hand at the Cost it will be played for.
        static IPlayable At(Controller me, string id, int cost)
        {
            var card = Add(me, id);
            CostRules.AddModifier((Playable)card, EffectOperator.SET, cost);
            Check(card.Cost == cost, id + " costs " + cost + " in hand: " + card.Cost);
            return card;
        }
        {
            // Seek Guidance: "Play a 2, 3, and 4-Cost card".
            var game = New(CardClass.PRIEST); var me = game.Player1;
            var quest = (Spell)Play(game, me, "SW_433");
            PlayEntity(game, me, At(me, "CS2_187", 3));
            Check(quest.QuestProgress == 1, "a 5-Cost card played for 3 counts as the 3: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, "CS2_124", 3));
            Check(quest.QuestProgress == 1, "the 3 counts once: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, Raptor, 1));
            Check(quest.QuestProgress == 1, "a 2-Cost card played for 1 does not count as the 2: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, Yeti, 2));
            Check(quest.QuestProgress == 2, "a 4-Cost card played for 2 counts as the 2: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, "CS2_200", 4));
            Check(me.SecretZone.Quest?.Card.Id == "SW_433t" || game.IdEntityDic.Values.OfType<Spell>()
                .Any(s => s.Card.Id == "SW_433t" && s.Controller == me && s.Zone?.Type == Zone.SECRET),
                "a 6-Cost card played for 4 completes the first stage");
        }
        {
            // Rise to the Occasion: "Play 3 different 1-Cost cards".
            var game = New(CardClass.PALADIN); var me = game.Player1;
            var quest = (Spell)Play(game, me, "SW_313");
            PlayEntity(game, me, Add(me, Raptor));
            Check(quest.QuestProgress == 0, "a 2-Cost card is not a 1-Cost card: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, "EX1_008", 0));
            Check(quest.QuestProgress == 0, "a 1-Cost card played for 0 does not count: " + quest.QuestProgress);
            PlayEntity(game, me, At(me, Raptor, 1));
            Check(quest.QuestProgress == 1, "a 2-Cost card played for 1 counts, though played before at 2: "
                + quest.QuestProgress);
            PlayEntity(game, me, At(me, Raptor, 1));
            Check(quest.QuestProgress == 1, "the same card does not count twice: " + quest.QuestProgress);
            PlayEntity(game, me, Add(me, "EX1_008"));
            Check(quest.QuestProgress == 2, "Argent Squire played for 1 counts: " + quest.QuestProgress);
            Check(me.PlayHistory.Last().PaidCost == 1 && CostRules.PlayedCost(me.PlayHistory.First(e => e.SourceCard.Id == "EX1_008")) == 0,
                "the play history keeps the Cost each card was played for");
        }
        {
            // Oracle of Elune: "After you play a minion that costs (2) or less, summon a copy of it."
            var game = New(CardClass.DRUID); var me = game.Player1;
            Mine(game, "SW_419");
            PlayEntity(game, me, At(me, Yeti, 2));
            Check(Count(me, Yeti) == 2, "a Yeti played for 2 is copied: " + Count(me, Yeti));
            PlayEntity(game, me, At(me, Raptor, 3));
            Check(Count(me, Raptor) == 1, "a Raptor played for 3 is not: " + Count(me, Raptor));
        }
        {
            // Raj Naz'jan: "After you cast a spell, deal damage equal to its Cost to the enemy Hero."
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Mine(game, "TSC_073");
            PlayEntity(game, me, At(me, "CS2_023", 1));
            Check(them.Hero.Damage == 1, "Arcane Intellect played for 1 deals 1: " + them.Hero.Damage);
            PlayEntity(game, me, At(me, "CS2_023", 0));
            Check(them.Hero.Damage == 1, "played for 0 it deals none: " + them.Hero.Damage);
        }
        {
            // Learn Draconic: "Spend 8 Mana on spells."
            var game = New(); var me = game.Player1;
            var quest = (Spell)Play(game, me, "DRG_323");
            PlayEntity(game, me, At(me, "CS2_023", 1));
            Check(quest.QuestProgress == 1, "a spell played for 1 spends 1 Mana: " + quest.QuestProgress);
        }
    }
}
