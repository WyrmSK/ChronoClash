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
using SabberStoneCore.Model.Events;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Exceptions;
using SabberStoneCore.Triggers;

//using TaskInstance = System.ValueTuple<SabberStoneCore.Tasks.ISimpleTask, SabberStoneCore.Model.Entities.Controller, SabberStoneCore.Model.Entities.IEntity, SabberStoneCore.Model.Entities.IEntity>;

namespace SabberStoneCore.Model
{
	public class TaskQueue
	{
		private class TaskInstance
		{
			public readonly ISimpleTask Task;
			public readonly Controller Controller;
			public readonly IEntity Source;
			public readonly IPlayable Target;
            public readonly ShadowResponse Observation;
            public readonly int DeathId;
            public readonly int DeathOrder;
            public readonly bool OrderDeathByPlay;
            public readonly Trigger DeathTrigger;
            public readonly QueuedSpellActivation HistoryCast;
            public readonly bool HistoryTrigger;
            public readonly int? TriggerKeyword;
            public readonly int SubOption;
            // History only: the source's own block that queued this task, which its rows rejoin (PowerHistory.JoinQueuedContinuation).
            public readonly PowerHistoryBlockStart HistoryParent;
            // The running effect this task continues (a queued repeat of its own source); null starts a new effect.
            public readonly HistoryRecorder.ShuffleEffect Effect;

			public TaskInstance(in ISimpleTask task, in Controller controller, in IEntity source, in IPlayable target, ShadowResponse observation,
                int deathId = 0, bool orderDeathByPlay = false, int? deathOrder = null, Trigger deathTrigger = null, QueuedSpellActivation historyCast = null,
                bool historyTrigger = false, int? triggerKeyword = null, int subOption = -1, PowerHistoryBlockStart historyParent = null,
                HistoryRecorder.ShuffleEffect effect = null)
			{
                HistoryParent = historyParent;
                Effect = effect;
				Task = task;
				Controller = controller;
				Source = source;
				Target = target;
                Observation = observation;
                DeathId = deathId;
                DeathOrder = deathOrder ?? (source is IPlayable playable ? playable.OrderOfPlay : 0);
                OrderDeathByPlay = orderDeathByPlay;
                DeathTrigger = deathTrigger;
                HistoryCast=historyCast;
                HistoryTrigger = historyTrigger || triggerKeyword.HasValue || task.IsTrigger;
                TriggerKeyword = triggerKeyword;
                SubOption = subOption;
                if(historyCast!=null) historyCast.Bodies++;
			}

			public static implicit operator (ISimpleTask, Controller, IEntity, IPlayable) (TaskInstance t)
			{
				return (t.Task, t.Controller, t.Source, t.Target);
			}

			public void Deconstruct(out ISimpleTask simpleTask, out Controller controller, out IEntity entity, out IPlayable target)
			{
				simpleTask = Task;
				controller = Controller;
				entity = Source;
				target = Target;
			}
		}

		//private readonly struct Event
		//{
		//	public readonly Queue<TaskInstance> Queue;

		//	public Event(Queue<TaskInstance> newQueue)
		//	{
		//		Queue = newQueue;
		//	}
		//}

		private readonly Game _game;
		private readonly Stack<Queue<TaskInstance>> _eventStack;
		//private readonly Stack<Event> _eventStack;
		private readonly Queue<TaskInstance> _baseQueue;
		private readonly Queue<TaskInstance> _pendingTasks;
		private int _executionDepth;
		// The effect whose task is running, and its source: a same-source enqueue from it continues that effect.
		private HistoryRecorder.ShuffleEffect _runningEffect;
		private IEntity _runningSource;

		public TaskQueue(Game game)
		{
			_game = game;
			_eventStack = new Stack<Queue<TaskInstance>>();
			//_eventStack = new Stack<Event>();
			_baseQueue = new Queue<TaskInstance>();
			CurrentQueue = _baseQueue;
			_pendingTasks = new Queue<TaskInstance>();
		}

		//private Queue<TaskInstance> CurrentQueue => _eventStack.Count == 0 ? _baseQueue : _eventStack.Peek();
		private Queue<TaskInstance> CurrentQueue { get; set; }

		// nothing left in current event
		//public bool IsEmpty => _eventFlag || CurrentQueue.Count == 0;
		public bool IsEmpty => CurrentQueue == null || CurrentQueue.Count == 0;

		internal bool IsQuiescent => IsEmpty && _baseQueue.Count == 0 && _pendingTasks.Count == 0 &&
			_eventStack.Count == 0 && CurrentTask == null && !_hasPendingTask && _executionDepth == 0;

		// Tasks queued while no event was open (a Divine Shield lost to combat damage, a card shuffled by a when-drawn effect
		// at turn start) wait in the base queue, which no event drains. Game.ProcessCore drains them as the action's last step.
		internal bool HasStrandedTasks => _baseQueue.Count != 0 && CurrentQueue == _baseQueue && _eventStack.Count == 0
			&& CurrentTask == null && !_hasPendingTask && _pendingTasks.Count == 0 && _executionDepth == 0;

		// What keeps the queue from IsQuiescent, for the snapshot boundary's refusal (read only, diagnostics).
		internal string QuiescenceDetail
		{
			get
			{
				static string Tasks(Queue<TaskInstance> queue) => queue == null ? "" : string.Join(",", queue.Select(t =>
					t.Task.GetType().Name + "@" + (t.Source is IPlayable p ? p.Card.Id : t.Source?.ToString() ?? "-")));
				return $"current=[{Tasks(CurrentQueue)}] base=[{Tasks(_baseQueue)}] pending=[{Tasks(_pendingTasks)}] events={_eventStack.Count} " +
					$"task={CurrentTask?.GetType().Name ?? "-"} hasPending={_hasPendingTask} depth={_executionDepth}";
			}
		}

		public ISimpleTask CurrentTask { get; private set; }
        internal IPlayable CurrentTarget => CurrentTask != null && CurrentQueue?.Count > 0 ? CurrentQueue.Peek().Target : null;

		public void StartEvent()
		{
			//_eventFlag = true;
			//_numEventsStarted++;
			//_eventStack.Push(null);

			_eventStack.Push(CurrentQueue);
			CurrentQueue = null;
		}

		public void EndEvent()
		{



			//if (!_eventFlag)
			//{
			//	if (_eventStack.Count > 0)
			//		_eventStack.Pop();
			//}
			//else
			//{
			//	_eventFlag = false;
			//	_numEventsStarted--;
			//}

			//if (_numEventsStarted > 0)
			//	_eventFlag = true;

			CurrentQueue = _eventStack.Pop();
		}

		// History only: separateActivation keeps a queued repeat wave separate even when aura rows precede its DEATHS block.
		public void Enqueue(in ISimpleTask task, in Controller controller, in IEntity source, in IPlayable target,
            int deathId = 0, bool orderDeathByPlay = false, int? deathOrder = null, Trigger deathTrigger = null, QueuedSpellActivation historyCast = null,
            bool historyTrigger = false, int? triggerKeyword = null, int subOption = -1, bool separateActivation = false)
		{
			//if (_eventFlag)	// flag = true means Event starts and no tasks queue yet
			//{
			//	if (CurrentQueue.Count != 0) // Check if an ongoing event exists
			//		_eventStack.Push(new Queue<TaskInstance>());

			//	_eventFlag = false;
			//	_numEventsStarted--;
			//}

			//Stack<Queue<TaskInstance>> stack = _eventStack;
			Queue<TaskInstance> queue = CurrentQueue;
			if (queue == null)
			{
				queue = new Queue<TaskInstance>();
				CurrentQueue = queue;
			}

			var capturedTarget = target ?? Actions.PayloadRules.ExecutionCapture(source);
            int repeats = triggerKeyword == (int)GameTag.DEATHRATTLE ? Actions.DeathrattleRules.Repeats(controller,source) : 1;
            // A task queued by its source's own running effect rejoins that block (PowerHistory.JoinQueuedContinuation): any
            // same-source enqueue while its POWER or TRIGGER block is open (EnqueueTask, EnqueueNumberTask, ActivatePowerTask, a
            // captured Deathrattle, Overkill). Never a PLAY block, whose own lists' card zone changes the client ignores (R7), nor
            // an ATTACK block. A cast-again recast (HistoryCastKind.Repeat) or separateActivation keeps its own activation block.
            PowerHistoryBlockStart historyParent = null;
            if (_game.History && !separateActivation && historyCast?.Kind != HistoryCastKind.Repeat && !historyTrigger && !triggerKeyword.HasValue && !task.IsTrigger
                && _game.PowerHistory.CurrentBlock is PowerHistoryBlockStart open
                && (open.BlockType == BlockType.POWER || open.BlockType == BlockType.TRIGGER) && open.Source == source?.Id)
                historyParent = open;
            // The same continuation rule, with or without history: Academic Espionage's ten queued shuffles are one effect.
            var effect = _runningEffect != null && source != null && ReferenceEquals(source, _runningSource) && !separateActivation
                && historyCast?.Kind != HistoryCastKind.Repeat && !historyTrigger && !triggerKeyword.HasValue && !task.IsTrigger ? _runningEffect : null;
            for (int i = 0; i < repeats; i++)
                queue.Enqueue(new TaskInstance(task, controller, source, capturedTarget, _game.Resolution.Queued(task), deathId, orderDeathByPlay, deathOrder, deathTrigger, historyCast,
                    historyTrigger, triggerKeyword, subOption, historyParent, effect));
		}

		/// <summary>Moves the tasks one card queued for the event about to be processed ahead of the others, each group in its order.</summary>
		internal void OwnTasksFirst(IEntity source)
		{
			if (CurrentQueue == null || CurrentQueue.Count < 2) return;
			var tasks = CurrentQueue.ToArray();
			if (!Array.Exists(tasks, t => t.Source == source)) return;
			CurrentQueue.Clear();
			foreach (var task in tasks.Where(t => t.Source == source)) CurrentQueue.Enqueue(task);
			foreach (var task in tasks.Where(t => t.Source != source)) CurrentQueue.Enqueue(task);
		}

		public void EnqueueBase(in ISimpleTask task, in Controller controller, in IEntity source, in IPlayable target)
		{
			//_baseQueue.Enqueue((task, controller, source, target));
			//if (!_eventFlag && _eventStack.Count == 0)
			//{
			//	_eventStack.Push(new Queue<TaskInstance>(_baseQueue));
			//	_baseQueue.Clear();
			//}

			_baseQueue.Enqueue(new TaskInstance(in task, in controller, in source, in target, _game.Resolution.Queued(task)));

			_game.Log(LogLevel.DEBUG, BlockType.TRIGGER, "TaskQueue",
				!_game.Logging ? "" : $"{task.GetType().Name} is Enqueued in 0th stack");
		}

		/// <summary>
		/// Queue a task that will be processed after a task is queued and processed.
		/// </summary>
		/// <param name="task"></param>
		public void EnqueuePendingTask(in ISimpleTask task, in Controller controller, in IEntity source, in IPlayable target)
		{
			_pendingTasks.Enqueue(new TaskInstance(in task, in controller, in source, in target, _game.Resolution.Queued(task)));
			_hasPendingTask = true;
		}

		private bool _hasPendingTask;

		public void ResumePendingTasks()
		{
			if (!_hasPendingTask) return;
			_hasPendingTask = false;

			do CurrentQueue.Enqueue(_pendingTasks.Dequeue());
			while (_pendingTasks.Count != 0);
		}

		internal void ObserveOrder()
        {
            if (CurrentQueue == null) return;
            OrderDeathResponses();
            ShadowResponse previous = default;
            foreach (var task in CurrentQueue)
            {
                var current = task.Observation;
                if (current.Id == 0 || current.V2Eligible != true) continue;
                _game.Resolution.CompareOrder(previous, current);
                previous = current;
            }
        }

        private void OrderDeathResponses()
        {
            HashSet<int> deaths = null;
            foreach (var task in CurrentQueue)
                if (task.OrderDeathByPlay && task.DeathId != 0)
                    (deaths ??= new HashSet<int>()).Add(task.DeathId);
            if (deaths == null) return;

            // A death's Deathrattles and listeners share play order; separate deaths keep their existing slots.
            // Opt-in preserves historical FIFO for death events with no ordered listener.
            var tasks = CurrentQueue.ToArray();
            foreach (int death in deaths)
            {
                var slots = Enumerable.Range(0, tasks.Length).Where(i => tasks[i].DeathId == death).ToArray();
                var ordered = slots.Select(i => tasks[i]).OrderBy(t => t.DeathOrder).ToArray();
                for (int i = 0; i < slots.Length; i++) tasks[slots[i]] = ordered[i];
            }
            CurrentQueue.Clear();
            foreach (var task in tasks) CurrentQueue.Enqueue(task);
        }

        public TaskState Process() => Process(false);

        internal TaskState Process(bool drainDeathrattleTasks)
        {
            bool deathrattle = drainDeathrattleTasks && CurrentQueue.Peek().TriggerKeyword == (int)GameTag.DEATHRATTLE;
            int siblings = CurrentQueue.Count - 1;
            var result = ProcessNext();
            if (deathrattle && CurrentQueue.Count > siblings)
            {
                // Finish tasks queued by this Deathrattle before the next response in play order.
                var deferred = new TaskInstance[siblings];
                for (int i = 0; i < siblings; i++) deferred[i] = CurrentQueue.Dequeue();
                try { _game.ProcessTasks(); }
                finally { foreach (var task in deferred) CurrentQueue.Enqueue(task); }
            }
            return result;
        }

        private TaskState ProcessNext()
        {
            var observation = CurrentQueue.Peek().Observation;
            using var resolution = _game.Resolution.Enter(observation.Id != 0 ? ResolutionKind.TriggerResolution : ResolutionKind.TaskResolution,
                CurrentQueue.Peek().Source?.Id ?? 0);
            using var callback = _game.Resolution.Suspend();
            // An opted-in listener removed by an earlier death response must not resolve its queued effect.
            if (CurrentQueue.Peek().DeathTrigger?.IsActive == false)
            {
                CurrentQueue.Dequeue();
                _game.Resolution.Resolved(observation);
                return TaskState.COMPLETE;
            }
			(ISimpleTask task, Controller controller, IEntity source, IPlayable target) = CurrentQueue.Peek();
			using var historyExecution = _game.Facts.Executing(source);
            using var effect = RunEffect(CurrentQueue.Peek().Effect, source);
            using var historyCast = _game.Facts.QueuedCast(CurrentQueue.Peek().HistoryCast);
			if(CurrentQueue.Peek().TriggerKeyword==(int)GameTag.DEATHRATTLE)
			{
				// Negative ids are explicit activations; positive ids link actual deaths.
				int deathId = CurrentQueue.Peek().DeathId;
				_game.Facts.DeathrattleResolved(deathId > 0 ? deathId : deathId < 0 ? -deathId : source?.Id ?? 0, source, controller, deathId <= 0);
			}
            ISimpleTask temp = CurrentTask;
			CurrentTask = task;

			//if (currentTask is StateTaskList tasks)
			//	tasks.Stack = new TaskStack(_game);

			_game.Log(LogLevel.VERBOSE, BlockType.TRIGGER, "TaskQueue", !_game.Logging ? "" : $"LazyTask[{source}]: '{CurrentTask.GetType().Name}' is processed!" +
			                                                                                $"'{source.Card.Text?.Replace("\n", " ")}'");
            bool spellBody = _game.History && !CurrentQueue.Peek().HistoryTrigger
                && Actions.Generic.IsTrackedSpellBody(_game, source) && !_game.PowerHistory.HasPowerAncestor(source.Id);
            bool historyTrigger = CurrentQueue.Peek().HistoryTrigger;
            var historyParent = CurrentQueue.Peek().HistoryParent;
            // The card that acts, not what it may become meanwhile (The Nameless One).
            string actingCard = source?.Card?.Id;
            PowerHistoryBlockStart historyStart = null;
            bool parentHadEffects = false;
			if (_game.History)
            {
                parentHadEffects = _game.PowerHistory.CurrentBlockHasEffects;
                if (!CurrentQueue.Peek().HistoryTrigger) _game.PowerHistory.ChosenCopyCue(source, target);
				historyStart = PowerHistoryBuilder.BlockStart(CurrentQueue.Peek().HistoryTrigger ? BlockType.TRIGGER : BlockType.POWER, source.Id, "", CurrentQueue.Peek().HistoryTrigger ? -1 : CurrentQueue.Peek().SubOption, target?.Id ?? 0,
                    effectIndex: CurrentQueue.Peek().HistoryTrigger ? Actions.RunAffixes.TriggerEffectIndex(task) : null,
                    triggerKeyword: CurrentQueue.Peek().TriggerKeyword);
				_game.PowerHistory.Add(historyStart);
                if (!CurrentQueue.Peek().HistoryTrigger) _game.PowerHistory.TargetHeader(source, target);
            }

			TaskState success;
            var before = Enter(historyStart);
			try
			{
                // A granted Deathrattle runs as the recipient's own block with the enchantment as target; presentation recipes need it.
                if (_game.History) _game.PowerHistory.GrantedDeathrattle = CurrentQueue.Peek().TriggerKeyword == (int)GameTag.DEATHRATTLE ? target as Enchantment : null;
                bool previousFromDeath = _game.History && _game.PowerHistory.DeathrattleFromDeath;
                if (_game.History) _game.PowerHistory.DeathrattleFromDeath = CurrentQueue.Peek().TriggerKeyword == (int)GameTag.DEATHRATTLE && CurrentQueue.Peek().DeathId > 0;
                try
                {
				using (_game.History ? _game.PowerHistory.Visual(_game, Presentation.VisualPhase.BoardBuff) : null)
                    success = task.Process(in _game, in controller, in source, in target);
                }
                finally { if (_game.History) { _game.PowerHistory.GrantedDeathrattle = null; _game.PowerHistory.DeathrattleFromDeath = previousFromDeath; } }
			}
            catch (Exception e) when (_game.EffectFailed != null)
            {
                Abandon(before, source, e);
                success = TaskState.STOP;
            }
#if DEBUG
			catch (Exception e)
			{
				throw new TaskException(
					$"Exception occurs during processing a task.\nTask:{task}, Source:{source}, Target:{target}", e);
			}
#endif

			historyCast?.Complete();
            // A human choice suspends this activation's history, not the invocation-local task queue.
            if (_game.History && !(spellBody && Actions.Generic.SpellBodyPending(_game))
                && !DiscardUnfiredSecret(historyTrigger, source, historyStart, parentHadEffects) && !historyStart.ClosedEarly)
            {
                _game.PowerHistory.OpeningCue(_game, source, historyStart, actingCard);
                _game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                if (historyParent != null)
                    _game.PowerHistory.JoinQueuedContinuation(historyStart, historyParent);
            }

			// reset between task execution
			//_game.TaskStack.Reset();

			CurrentQueue.Dequeue();
			CurrentTask = temp;

			_game.Resolution.Resolved(observation);
            // The recipe owns its remaining work; the surrounding legacy queue still finishes atomically.
            return success == TaskState.SUSPENDED && _game.Resolution.HasSuspendedEffect ? TaskState.COMPLETE : success;
		}

		public void Execute(in ISimpleTask task, in Controller controller, in IPlayable source, in IPlayable target, int number = 0,
            bool historyTrigger = false, int subOption = -1, int? triggerKeyword = null)
		{
            var observation = _game.Resolution.Queued(task);
            using var resolution = _game.Resolution.Enter(observation.Id != 0 ? ResolutionKind.TriggerResolution : ResolutionKind.TaskResolution, source?.Id ?? 0);
            using var callback = _game.Resolution.Suspend();

			_game.Log(LogLevel.VERBOSE, BlockType.TRIGGER, "TaskQueue", !_game.Logging ? "" : $"PriorityTask[{source}]: '{task.GetType().Name}' is processed!" +
			                                                                                $"'{source.Card.Text?.Replace("\n", " ")}'");

			// power block
            // The card that acts, not what it may become meanwhile (The Nameless One).
            string actingCard = source?.Card?.Id;
            PowerHistoryBlockStart historyStart = null;
            bool parentHadEffects = false;
			if (controller.Game.History)
            {
                parentHadEffects = _game.PowerHistory.CurrentBlockHasEffects;
                if (!historyTrigger && !task.IsTrigger) _game.PowerHistory.ChosenCopyCue(source, target);
				historyStart = PowerHistoryBuilder.BlockStart(historyTrigger || task.IsTrigger ? BlockType.TRIGGER : BlockType.POWER, source.Id, "", historyTrigger || task.IsTrigger ? -1 : subOption, target?.Id ?? 0,
                    effectIndex: historyTrigger || task.IsTrigger ? Actions.RunAffixes.TriggerEffectIndex(task) : null,
                    triggerKeyword: triggerKeyword);
				controller.Game.PowerHistory.Add(historyStart);
                if (!historyTrigger && !task.IsTrigger) _game.PowerHistory.TargetHeader(source, target);
            }

			_executionDepth++;
            var before = Enter(historyStart);
            using var effect = RunEffect(null, source);
			try
            {
                using var visual = _game.History ? _game.PowerHistory.Visual(_game, Presentation.VisualPhase.BoardBuff) : null;
                task.Process(in _game, in controller, source, target);
            }
            catch (Exception e) when (_game.EffectFailed != null) { Abandon(before, source, e); }
			finally { _executionDepth--; }
            _game.Resolution.Resolved(observation);

			if (controller.Game.History && !DiscardUnfiredSecret(historyTrigger || task.IsTrigger, source, historyStart, parentHadEffects)
                && !historyStart.ClosedEarly)
			{
				controller.Game.PowerHistory.OpeningCue(controller.Game, source, historyStart, actingCard);
				controller.Game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
			}

			//_game.TaskStack.Reset();
		}

        // What an effect found when it started, so one that fails half way can be left (Game.EffectFailed).
        private readonly struct Entry
        {
            internal readonly PowerHistoryBlockStart Block;
            internal readonly Queue<TaskInstance> Queue;
            internal readonly int Events;
            internal readonly ISimpleTask Task;
            internal readonly EventMetaData EventData;
            internal Entry(PowerHistoryBlockStart block, Queue<TaskInstance> queue, int events, ISimpleTask task, EventMetaData eventData)
            { Block = block; Queue = queue; Events = events; Task = task; EventData = eventData; }
        }

        private Entry Enter(PowerHistoryBlockStart block) =>
            new Entry(block, CurrentQueue, _eventStack.Count, CurrentTask, _game.CurrentEventData);

        // The failed effect stops where it was: what it did stays done, the blocks and events it opened close, and the rest of the
        // action goes on.
        private void Abandon(Entry entry, IEntity source, Exception error)
        {
            while (_eventStack.Count > entry.Events) _eventStack.Pop();
            CurrentQueue = entry.Queue;
            CurrentTask = entry.Task;
            _game.CurrentEventData = entry.EventData;
            if (_game.History) _game.PowerHistory.CloseTo(entry.Block);
            _game.EffectFailed(source, error);
        }

        // The same for an action that failed outside any effect: nothing of it is left to run.
        internal void AbandonAction()
        {
            _eventStack.Clear();
            _baseQueue.Clear();
            _pendingTasks.Clear();
            _hasPendingTask = false;
            CurrentQueue = _baseQueue;
            CurrentTask = null;
            _executionDepth = 0;
            if (_game.History) _game.PowerHistory.CloseTo(null);
        }

        // One running effect: its shuffles share one operation, and its same-source enqueues continue it (Enqueue).
        private RunningEffect RunEffect(HistoryRecorder.ShuffleEffect continued, IEntity source)
        {
            var effect = continued ?? new HistoryRecorder.ShuffleEffect();
            var running = new RunningEffect(this, _runningEffect, _runningSource, _game.Facts.SwapEffect(effect));
            _runningEffect = effect; _runningSource = source;
            return running;
        }

        private readonly struct RunningEffect : IDisposable
        {
            private readonly TaskQueue _queue;
            private readonly HistoryRecorder.ShuffleEffect _effect, _factsEffect;
            private readonly IEntity _source;
            internal RunningEffect(TaskQueue queue, HistoryRecorder.ShuffleEffect effect, IEntity source, HistoryRecorder.ShuffleEffect factsEffect)
            { _queue = queue; _effect = effect; _source = source; _factsEffect = factsEffect; }
            public void Dispose()
            {
                _queue._game.Facts.SwapEffect(_factsEffect);
                _queue._runningEffect = _effect; _queue._runningSource = _source;
            }
        }

        // Retail: a Secret whose event happens but whose effect cannot take place (Mirror Entity or Noble Sacrifice on a
        // full board, Mirror Entity on a mortally wounded minion) simply stays in place, unrevealed. The engine already
        // keeps such a Secret; its queued activation must not publish a TRIGGER block either, because the native client
        // plays the Secret reveal for any TRIGGER sourced by a Secret. History-only: no state, RNG or HistoryFacts change.
        // The same holds for a quest (or any other card in the SECRET zone) whose listener runs but does not count: Lie in
        // Wait hears every card shuffled into its owner's deck and counts only the owner's own operations, once each. Its
        // empty TRIGGER blocks split the shuffling effect into one task list per card, so the client flew a hand put
        // back into the deck one card at a time and played the quest's trigger FX for each (Hypnotize, 7/12 playtest).
        private bool DiscardUnfiredSecret(bool historyTrigger, IEntity source, PowerHistoryBlockStart start, bool parentHadEffects) =>
            historyTrigger && source is Spell secret && secret.Zone?.Type == Zone.SECRET
            && _game.PowerHistory.DiscardEmptyBlock(start, parentHadEffects);

		public void ClearCurrentEvent()
		{
			CurrentQueue.Clear();
		}

		public void Clone()
		{
			//return new TaskQueue();
		}
	}


	internal class EventMetaData
	{
		public IPlayable EventSource { get; set; }
		public IPlayable EventTarget { get; set; }
		public int EventNumber { get; set; }
		internal bool IsFatigue { get; set; }
		// A single attack uses this flag to recheck Secrets before combat. It never spans a decision boundary.
		[field: NonSerialized]
		internal bool ForgetfulRedirected { get; set; }

		public EventMetaData(IPlayable source, IPlayable target, int number = 0)
		{
			EventSource = source;
			EventTarget = target;
			EventNumber = number;
		}
	}
}
