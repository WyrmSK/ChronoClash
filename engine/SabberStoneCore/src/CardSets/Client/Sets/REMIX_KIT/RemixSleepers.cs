using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.EffectSystem;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Effects;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Dormant minions that wake on a condition, and two cards like them.
    internal static class RemixSleepers
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        // The cards this player played after this minion; empty for one that was never played from the hand.
        private static Card[] PlayedSince(IPlayable sleeper)
        {
            var game = sleeper.Game;
            var mine = game.HistoryFacts.Query.Plays().Where(p => p.ControllerId == sleeper.Controller.Id).ToArray();
            int at = Array.FindLastIndex(mine, p => p.EntityId == sleeper.Id);
            return at < 0 ? Array.Empty<Card>()
                : mine.Skip(at + 1).Select(p => game.HistoryEntity(p.EntityId)?.Card).Where(c => c != null).ToArray();
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(64725, "SW_077", new Power(), card => card.Dormant = new DormantDefinition(null, "SW_077e",
                awakenCondition: new SelfCondition(p => PlayedSince(p).Length >= 3)));
            R.Token(71353, "SW_077e", new Power());
            R.Card(73712, "TSC_657", new Power(), card => card.Dormant = new DormantDefinition(null, "TSC_657e",
                awakenCondition: new SelfCondition(p =>
                    PlayedSince(p).Where(c => c.Type == CardType.SPELL).Sum(c => c.Cost) >= 5)));
            R.Token(73717, "TSC_657e", new Power());

            R.Card(63432, "WC_035", new Power(), card => card.Dormant = new DormantDefinition(2, "WC_035e2",
                whileDormantId: "WC_035e"));
            R.Token(74915, "WC_035e2", new Power());
            R.Token(68190, "WC_035e", new Power { Trigger = new Trigger(TriggerType.TURN_END)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) => AddToHand(me, source,
                    Cards.FromId(Pick(game, new[] { "DREAM_01", "DREAM_02", "DREAM_03", "DREAM_04", "DREAM_05" }))))
            } });

            // Battlecries happen twice for the rest of the game, if the deck has no duplicates.
            R.Card(104528, "DEEP_020", new Power { PowerTask = Do((game, me, source, target) =>
            {
                if (RemixKit.StartedUnique(me))
                    Generic.AddEnchantmentBlock(game, Cards.FromId("DEEP_020e"), (IPlayable)source, me);
            }) }, RemixKit.GlowsWhenStartedUnique);
            R.Token(104529, "DEEP_020e", new Power
            {
                Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1))
            });

            // "You pick the targets": the player aims each Murloc in turn. The stack keeps the Murlocs first (Number1 of them), then the picks.
            R.Card(113249, "SC_013", new Power { PowerTask = new DecisionBattlecryTask("client/SC_013/v1", new ISimpleTask[]
            {
                new CustomTask((game, me, source, target, stack) =>
            {
                stack.Number1 = 0;
                var murlocs = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.MURLOC));
                if (murlocs.Length == 0) return;
                var called = new System.Collections.Generic.List<Minion>();
                for (int i = 0; i < 4; i++)
                {
                    var made = Summon(game, me, source, Pick(game, murlocs));
                    if (made != null) called.Add(made);
                }
                stack.Playables = called.Cast<IPlayable>().ToList();
                stack.Number1 = called.Count;
            }) }.Concat(Enumerable.Range(0, 4).SelectMany(shot => new ISimpleTask[]
            {
                new CustomTask((game, me, source, target, stack) => stack.Flag = shot < stack.Number1),
                new FlagTask(false, EffectContext.Task(_ => TaskState.STOP)),
                new SelectEntityThenContinueTask(new SelectorSpec(SelectorSource.Board, SelectorSide.Enemy, cardType: CardType.MINION,
                    ifEmpty: EmptySelectorAction.StopRecipe)),
                new CustomTask((game, me, source, target, stack) =>
                {
                    var murloc = (Minion)stack.Playables[shot];
                    var struck = (Minion)stack.Playables[stack.Playables.Count - 1];
                    if (murloc.Zone != murloc.Controller.BoardZone || murloc.ToBeDestroyed) return;
                    int back = struck.AttackDamage;
                    Damage(murloc, struck, murloc.AttackDamage, spell: false);
                    Damage(struck, murloc, back, spell: false);
                })
            })).ToArray()) });
        }
    }
}
