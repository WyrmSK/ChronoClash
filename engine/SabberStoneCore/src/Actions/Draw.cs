#region copyright
// SabberStone, Hearthstone Simulator in C# .NET Core
// Copyright (C) 2017-2019 SabberStone Team, darkfriend77 & rnilva
//
// SabberStone is free software: you can redistribute it and/or modify
// it under the terms of the GNU Affero General Public License as
// published by the Free Software Foundation, either version 3 of the
// License.
// SabberStone is distributed in the hope that it will be useful,
// but WITHOUT ANY WARRANTY; without even the implied warranty of
// MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
// GNU Affero General Public License for more details.
#endregion
using System;
using System.Linq;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    public static partial class Generic
#pragma warning disable CS1591
    {
        private static bool AddDrawnHandPhase(Controller controller, IPlayable card)
        {
            if (card == null) return false;
            using (controller.Game.Facts.HandEntry(card, HistoryHandEntryKind.Draw, Zone.DECK))
                return AddHandPhase(controller, card);
        }

        public static IPlayable DrawCard(Controller controller, Card card) => DrawCardBlock(controller, card);
        public static IPlayable Draw(Controller controller, IPlayable cardToDraw = null) => DrawBlock(controller, cardToDraw);

        public static Func<Controller, Card, IPlayable> DrawCardBlock => (controller, card) =>
        {
            var playable = Entity.FromCard(controller, card);
            AddHandPhase(controller, playable);
            return playable;
        };

        public static Func<Controller, IPlayable, IPlayable> DrawBlock => (controller, selected) =>
        {
            // A boss that draws nothing (Tad, Treasure Vault) draws nothing from any effect either (Coldlight Oracle), and so
            // takes no fatigue from it.
            if (BossRules.DrawsNothing(controller)) return null;
            if (selected != null && selected.Zone != controller.DeckZone)
                return DrawFrom(controller, selected.Controller, selected);
            if (!PreDrawPhase(controller)) return null;
            return CompleteDraw(controller, controller.DeckZone.Draw(selected));
        };

        /// <summary>Draw from a specified deck, using the recipient's counters, hand and reactions.</summary>
        public static IPlayable DrawFrom(Controller recipient, Controller deckOwner, IPlayable selected = null)
        {
            if (recipient.Game != deckOwner.Game || selected != null && selected.Zone != deckOwner.DeckZone)
                throw new ArgumentException("Draw source must be in the specified game's source deck.");
            if (deckOwner.DeckZone.IsEmpty) { PreDrawPhase(recipient, true); return null; }
            var playable = deckOwner.DeckZone.Draw(selected);
            using var transfer=recipient.Game.Facts.CardTransfer(playable,deckOwner.Id,Zone.DECK);
            if (playable.Controller != recipient)
            {
                playable.Controller = recipient;
                playable[GameTag.CONTROLLER] = recipient.PlayerId;
                if (playable.AppliedEnchantments != null)
                    foreach (var effect in playable.AppliedEnchantments)
                    { effect.Controller = recipient; effect[GameTag.CONTROLLER] = recipient.PlayerId; }
            }
            return CompleteDraw(recipient, playable);
        }

        public static IPlayable Draw(Controller controller, int index) => CompleteDraw(controller, controller.DeckZone.Remove(index));

        private static IPlayable CompleteDraw(Controller controller, IPlayable playable)
        {
            using var cardStateEntry = controller.HandZone.DeferCardStateEntry();
            var game = controller.Game;
            game.Log(LogLevel.INFO, BlockType.ACTION, "DrawPhase", !game.Logging ? "" : $"{controller.Name} draws {playable}");
            controller.NumCardsDrawnThisTurn++;
            controller.LastCardDrawn = playable.Id;

            bool entered = !DrawReplacementRules.RetainOverdraw(controller, playable) && AddDrawnHandPhase(controller, playable);
            game.TaskQueue.StartEvent();
            game.TriggerManager.OnDrawTrigger(playable);
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            // A draw reaction can replace the drawn card: Transmogrifier turns a drawn Shred of Time into a Legendary minion,
            // a new entity under the same id. The rest of the draw goes on with the card that id now names, never the one
            // it replaced: the old Shred still cast itself from the hand, took the minion's slot out of it and went to the
            // graveyard, and the hand and the id registry named two entities, so the AI's next clone threw (run-sim seed 250).
            if (game.IdEntityDic.TryGetValue(playable.Id, out IPlayable current) && current != null) playable = current;
            if (!entered) DrawReplacementRules.Overdrawn(playable);
            HandHistoryRules.OnDraw(controller, playable);

            if (entered && playable.Zone == controller.HandZone && playable is Spell granted
                && granted.AppliedEnchantments?.Any(e => e.Card.Id == "BE_143t2e") == true)
            {
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, granted.Id, "", 0, 0));
                using (var cast = game.Facts.Cast(granted, HistoryCastKind.Drawn))
                {
                    cast.AllowBodyClaim = true;
                    new PlayTask(PlayType.SPELL, randTarget: true).Process(game, controller, granted, null,
                        new TaskStack { Playables = new System.Collections.Generic.List<IPlayable> { granted } });
                    cast.Complete();
                }
                Draw(controller);
                if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            }

            var task = entered && playable.Zone == controller.HandZone && WhenDrawnRuns(controller) ? playable.Power?.TopdeckTask : null;
            if (task != null)
            {
                // remix 8.49 (the user: three Burrowing Mines drawn in a row looked wrong): a when-drawn card drawn by another
                // when-drawn effect resolves after it, in a TRIGGER block of its own, as retail queues it (hearthstone.wiki.gg,
                // Casts When Drawn: the replacement draw "will still cast itself" once the first has resolved). Before, each
                // link ran inside the previous card's block, one nested in the other.
                if (_whenDrawnChainOpen) (_pendingWhenDrawn ??= new System.Collections.Generic.List<(Controller, IPlayable)>()).Add((controller, playable));
                else
                {
                    _whenDrawnChain = 0;
                    _whenDrawnChainOpen = true;
                    try
                    {
                        RunWhenDrawn(controller, playable, task);
                        while (_pendingWhenDrawn?.Count > 0)
                        {
                            var (owner, next) = _pendingWhenDrawn[0];
                            _pendingWhenDrawn.RemoveAt(0);
                            var nextTask = next.Zone == owner.HandZone && WhenDrawnRuns(owner) ? next.Power?.TopdeckTask : null;
                            if (nextTask != null) RunWhenDrawn(owner, next, nextTask);
                        }
                    }
                    finally { _pendingWhenDrawn?.Clear(); _whenDrawnChain = 0; _whenDrawnChainOpen = false; }
                }
            }

            QuestRules.SettleHandCountChanges(controller);
            return playable;
        }

        private static void RunWhenDrawn(Controller controller, IPlayable playable, ISimpleTask task)
        {
            var game = controller.Game;
            {
                _whenDrawnDepth++;
                _whenDrawnChain++;
                try
                {
                    bool leaves = LeavesHandWhenDrawn(controller, playable);
                    if (game.History)
                        // Retail: TRIGGER, EffectIndex 0, TriggerKeyword TOPDECK. The keyword is what tells the client (through
                        // NativeMatch's ShowInHistory) that this is a card drawn and cast, so it gets a history tile.
                        // The trigger FX of a Summoned When Drawn minion carries it out of the hand to the board. One that has no
                        // room and stays in the hand plays no FX (-1): it was left invisible in the hand (run:7cca, an Illusion).
                        game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, playable.Id, "", 0, 0,
                            effectIndex: !leaves && playable is Minion && playable.Card[(GameTag)3128] != 0 ? -1 : 0,
                            triggerKeyword: (int)GameTag.TOPDECK));
                    var block = game.History ? game.PowerHistory.CurrentBlock : null;
                    if (leaves)
                    {
                        if (game.History) game.PowerHistory.RevealDrawShow(playable.Id);
                        // remix 8.49: a Summoned When Drawn minion goes from the hand straight to the board (its own task summons it
                        // out of the hand); only a spell cast as it is drawn waits in SETASIDE while it resolves.
                        if (!(playable is Minion)) controller.SetasideZone.Add(controller.HandZone.Remove(playable));
                    }
                    game.Log(LogLevel.INFO, BlockType.TRIGGER, "TOPDECK",
                        !game.Logging ? "" : $"{playable}'s TOPDECK effect is activated.");
                    using (var cast = playable is Spell drawn && Playable.CastsWhenDrawn(drawn.Card)
                        ? game.Facts.Cast(drawn, HistoryCastKind.Drawn) : null)
                    {
                        if (cast != null) cast.AllowBodyClaim = true;
                        task.Process(game, controller, playable, null);
                        cast?.Complete();
                    }
                    if (game.History) game.PowerHistory.DrawnCue(playable, block);
                    if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                }
                finally { _whenDrawnDepth--; }
            }
        }

        // A when-drawn effect that draws (Corrupted Blood: 3 damage to your hero, draw, shuffle two copies) chains while it
        // draws itself. Retail ends it when the hero dies; here the chain ran inside one draw with no Death Phase, so it went
        // on with the hero long dead, the deck growing by one each link (run-sim seed 1104: the AI's search never came back),
        // and an Immune hero would chain for ever. A when-drawn effect does not run once the drawer's hero is dead or the game
        // is over, nor past MaxWhenDrawnDepth links of one chain (remix 8.49: the links run one after the other); the card then
        // stays in the hand as drawn.
        internal const int MaxWhenDrawnDepth = 60;
        [ThreadStatic] private static int _whenDrawnDepth, _whenDrawnChain;
        [ThreadStatic] private static bool _whenDrawnChainOpen;
        [ThreadStatic] private static System.Collections.Generic.List<(Controller, IPlayable)> _pendingWhenDrawn;
        private static bool WhenDrawnRuns(Controller controller) => (!_whenDrawnChainOpen || _whenDrawnChain < MaxWhenDrawnDepth)
            && controller.Game.State != State.COMPLETE && !(controller.Hero is Hero hero && (hero.Health <= 0 || hero.ToBeDestroyed));

        // A when-drawn card leaves the hand for its TOPDECK effect (cast, summoned, or a summon that fails to the
        // graveyard); an Illusion with no room to summon keeps its hand residence. Such a draw is public: its draw SHOW
        // carries REVEALED, as in retail, so the native client shows the drawn card face up (for the opponent too) and
        // holds it there until the TOPDECK block moves it out of the hand. This is the only "leaves the hand" rule and it
        // is read once, after the draw triggers, where the card really moves: a card held in hand is never revealed.
        // A minion whose draw effect does not summon it resolves the effect from its hand.
        internal static bool LeavesHandWhenDrawn(Controller controller, IPlayable playable) =>
            playable.Power?.TopdeckTask != null
            && (!(playable is Minion) || playable.Card[(GameTag)3128] != 0)
            && (playable.Card.Id != "EDR_260t" || !controller.BoardZone.IsFull);

        private static bool PreDrawPhase(Controller controller, bool emptySource = false)
        {
            if (!emptySource && !controller.DeckZone.IsEmpty) return true;
            if (FatigueImmunityRules.Immune(controller)) return false;
            ApplyFatigue(controller.Hero);
            return false;
        }

        internal static void ApplyFatigue(Hero hero)
        {
            var game = hero.Game;
            if (game.History)
                game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.FATIGUE, hero.Id, "", -1, 0));
            // Advance even when damage is prevented or redirected. The hero identifies the
            // victim in history, but its outgoing modifiers and weapon keywords do not apply.
            hero.Fatigue++;
            hero.TakeDamage(hero, hero.Fatigue, fatigue: true);
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }
    }
#pragma warning restore CS1591
}
