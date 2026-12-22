using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Descent of Dragons: the eight Sidequests, on the engine's quest rules.
    internal static class RemixSidequests
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            void Side(int dbf, string id, int total, TriggerType on, TriggerSource from,
                Action<Game, Controller, Spell, IPlayable> step, Action<Game, Controller, Spell> reward) =>
                R.Card(dbf, id, new Power { Trigger = new Trigger(on)
                {
                    TriggerSource = from,
                    SingleTask = Run((game, controller, source, target, stack) =>
                    {
                        if (source is Spell quest) step(game, controller, quest, target);
                    })
                } }, card => QuestDefinition.Register(new QuestDefinition(dbf, total, QuestRewardKind.Effect, id,
                    effect: quest => reward(quest.Game, quest.Controller, quest))));

            IPlayable Played(Game game) => game.CurrentEventData?.EventSource as IPlayable;

            Side(54924, "DRG_008", 5, TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY,
                (game, me, quest, summoned) => QuestRules.Advance(quest),
                (game, me, quest) => { foreach (var minion in Mine(me)) Buff(game, quest, minion, 1, 1); });
            Side(55262, "DRG_051", 10, TriggerType.AFTER_PLAY_MINION, TriggerSource.FRIENDLY,
                (game, me, quest, target) => QuestRules.Advance(quest, Played(game) is IPlayable spent ? CostRules.PlayedCost(spent) : 0),
                (game, me, quest) =>
                {
                    var held = me.DeckZone.Where(c => c is Minion).ToArray();
                    if (held.Length == 0 || me.BoardZone.IsFull) return;
                    var found = (Minion)me.DeckZone.Remove(Pick(game, held));
                    Generic.SummonBlock.Invoke(game, found, -1, quest);
                });
            Side(55288, "DRG_251", 3, TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY,
                (game, me, quest, summoned) => { if (summoned is Minion m && m.IsRush) QuestRules.Advance(quest); },
                (game, me, quest) => Summon(game, me, quest, Cards.FromId("DRG_251t")));
            Side(55301, "DRG_255", 3, TriggerType.INSPIRE, TriggerSource.FRIENDLY,
                (game, me, quest, target) => QuestRules.Advance(quest),
                (game, me, quest) =>
                {
                    for (int i = 0; i < 3; i++) Summon(game, me, quest, Cards.FromId("DRG_255t2"));
                });
            // remix 8.93 (the user: it was done the turn it was played): only the opponent's turn counts, and the Champion comes as the
            // owner's next turn starts. DamageTakenThisTurn starts over as the owner's turn ends, so by then it holds that turn's damage.
            Side(55342, "DRG_258", 1, TriggerType.TURN_START, TriggerSource.FRIENDLY,
                (game, me, quest, target) => { if (me.Hero.DamageTakenThisTurn == 0) QuestRules.Advance(quest); },
                (game, me, quest) => Summon(game, me, quest, Cards.FromId("DRG_258t")));
            Side(55033, "DRG_317", 2, TriggerType.AFTER_ATTACK, TriggerSource.HERO,
                (game, me, quest, target) => QuestRules.Advance(quest),
                (game, me, quest) =>
                {
                    for (int i = 0; i < 3; i++) AddToHand(me, quest, Cards.FromId("CS2_005"));
                });
            Side(55281, "DRG_323", 8, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                (game, me, quest, target) =>
                {
                    if (Played(game) is Spell cast && cast.Id != quest.Id) QuestRules.Advance(quest, CostRules.PlayedCost(cast));
                },
                (game, me, quest) => Summon(game, me, quest, Cards.FromId("DRG_323t")));
            // Two turns in a row: each turn end either adds one or starts over.
            Side(55283, "DRG_324", 2, TriggerType.TURN_END, TriggerSource.FRIENDLY,
                (game, me, quest, target) =>
                {
                    if (me.CardsPlayedThisTurn.Any(c => c.Type == CardType.MINION && c.IsRace(Race.ELEMENTAL)))
                        QuestRules.Advance(quest);
                    else quest.QuestProgress = 0;
                },
                (game, me, quest) =>
                {
                    for (int i = 0; i < 3; i++) Draw(game, me, c => c is Spell);
                });
            R.Keep(55821, "DRG_251t");
            R.Keep(57937, "DRG_255t2");
            R.Keep(57723, "DRG_258t");
            R.Keep(55282, "DRG_323t");
        }
    }
}
