using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Actions
{
    // remix, a side's reinforcement (RemixReinforcements; GameConfig.Player1Reinforcement, Player2Reinforcement): an entity of the Hero
    // Power type in a slot of its own, beside the weapon's place, as a companion's (RunCompanionRules): not one of Controller.HeroPowers,
    // so nothing discounts, refreshes or counts it. Its side pays its Cost and calls it once a fight; then it stays exhausted, which the
    // client shows face down. The boss calls its own at the start of a turn, when it can pay and needs it (RemixReinforcements.Needed).
    public static class RunReinforcementRules
    {
        // On the controller, private (BossRules' internal range): the entity's id, and the turn it was called in.
        internal const GameTag Slot = (GameTag)34724, Called = (GameTag)34725;
        // The client's Hero Power places: 0 and 1 are its own, 2 the companion's.
        public const int SlotIndex = 3;

        internal static bool IsInternalTag(GameTag tag) => tag == Slot || tag == Called;

        public static HeroPower Of(Controller c) =>
            c[Slot] != 0 && c.Game.IdEntityDic.TryGetValue(c[Slot], out var entity) ? entity as HeroPower : null;

        /// <summary>The turn a side called its reinforcement in this fight, or 0.</summary>
        public static int CalledIn(Controller c) => c[Called];

        // "jaina" (RemixReinforcements.Named): the run's names.
        internal static void Apply(Controller owner, string key)
        {
            if (!(RemixReinforcements.Named(key) is ReinforcementKind kind)) return;
            var call = (HeroPower)Entity.FromCard(owner, Cards.FromId(RemixReinforcements.Call(kind)), new EntityData {
                [GameTag.CREATOR] = owner.Hero.Id, [BasicHeroPowerRules.SecondaryIndex] = SlotIndex
            });
            owner[Slot] = call.Id;
        }

        public static bool CanCall(Controller c) => Of(c) is HeroPower call && c[Called] == 0 && c.Choice == null && !c.BoardZone.IsFull
            && c.RemainingMana >= call.Card.Cost;

        internal static void AddOptions(Controller c, List<PlayerTask> options)
        {
            // A search's copy does not know the cards some of them draw or copy.
            if (c[Slot] == 0 || c == c.Game.Player2 || c.Game.HistoryFacts.IsProjected || !CanCall(c)) return;
            ICharacter[] targets = Targets(c);
            if (targets == null) options.Add(HeroPowerTask.Any(c, skipPrePhase: true, heroPowerId: c[Slot]));
            else foreach (ICharacter target in targets) options.Add(HeroPowerTask.Any(c, target, skipPrePhase: true, heroPowerId: c[Slot]));
        }

        private static ICharacter[] Targets(Controller c) =>
            RemixReinforcements.IsCall(Of(c).Card, out ReinforcementKind kind) ? RemixReinforcements.Targets(kind, c) : null;

        internal static bool Use(Controller c, ICharacter target = null)
        {
            if (!CanCall(c)) return false;
            Game game = c.Game;
            HeroPower call = Of(c);
            ICharacter[] targets = Targets(c);
            if (targets == null) target = null;
            else if (!targets.Contains(target)) return false;
            c[Called] = game.Turn;
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.PLAY, call.Id, "", -1, target?.Id ?? 0));
            Generic.SpendMana(c, call, call.Card.Cost, HistoryPaymentKind.Other);
            call.IsExhausted = true;
            game.TaskQueue.StartEvent();
            call.ActivateTask(PowerActivation.POWER, target);
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            game.DeathProcessingAndAuraUpdate();
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return true;
        }

        // MainStart, after the companion. The boss calls it when it needs it; with a third of its Health left, whenever it would do
        // something, and with a quarter it no longer waits at all. It never calls in the turn its chrono came.
        internal static void TurnStart(Controller c)
        {
            if (c[Slot] == 0 || c != c.Game.Player2 || !CanCall(c) || !RemixReinforcements.IsCall(Of(c).Card, out ReinforcementKind kind)) return;
            if (c.BoardZone.Any(m => m.IsExhausted && RemixChronos.IsGuardian(m.Card))) return;
            if (c.Hero.Health * 4 <= c.Hero.BaseHealth || c.Hero.Health * 3 <= c.Hero.BaseHealth && RemixReinforcements.Worth(kind, c)
                || RemixReinforcements.Needed(kind, c)) Use(c);
        }
    }
}
