using System.Collections.Generic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
	// In Actions, not Model or Conditions: a new type in a namespace the snapshot schema scans renumbers the published
	// definition type IDs.
	/// <summary>
	/// "If you control a Secret": the one check the effect, the targeting and the hand glow (Model.PoweredUp) of every such
	/// card ask, so they never disagree (AGENTS.md: shared helpers). A Secret is one in the secret zone's own list; a Quest,
	/// Sigil or Objective beside it is not one. remix 8.39: Hyena Alpha and the other remix "Battlecry: If you control a
	/// Secret" cards never glowed in hand, and each card wrote out the check itself.
	/// </summary>
	public static class SecretRules
	{
		/// <summary>The player controls at least one Secret.</summary>
		public static bool Controls(Controller me) => me.SecretZone.Count > 0;

		/// <summary>The hand glow of a "Battlecry: If you control a Secret" card: its owner controls one.</summary>
		public static bool ControlsSecret(IPlayable card) => Controls(card.Controller);

		/// <summary>Card setup: the card glows in hand while its owner controls a Secret.</summary>
		public static void GlowsWithSecret(Card card) => card.PoweredUpWhen(ControlsSecret);

		/// <summary>
		/// Retail: a Secret fires once; it is revealed and gone the moment it triggers, before its effect. Here it leaves the
		/// secret zone only at the end of its effect (ComplexTask.Secret), so an event that the effect itself causes found it
		/// still waiting and fired it again, inside the first firing. Eye for an Eye's hit on a High Priestess Jeklik with
		/// Hir'eek's Hunger came back to the Paladin's hero, fired Eye for an Eye again, and so on until the process ran out
		/// of stack (run-sim seed 345). While its effect runs, a Secret does not answer anything.
		/// </summary>
		internal static bool Firing(IEntity secret) => secret.Game.FiringSecrets?.Contains(secret.Id) == true;

		/// <summary>The Secret's effect, marked as firing while it runs (<see cref="Firing"/>).</summary>
		internal static ISimpleTask Once(ISimpleTask effect) => new OnceTask(effect);

		/// <summary>The task <see cref="Once"/> wrapped, or the task itself.</summary>
		internal static ISimpleTask Unwrap(ISimpleTask task) => task is OnceTask once ? once.Effect : task;

		private sealed class OnceTask : SimpleTask
		{
			private readonly ISimpleTask _effect;
			internal ISimpleTask Effect => _effect;

			internal OnceTask(ISimpleTask effect)
			{
				_effect = effect;
				IsTrigger = effect.IsTrigger;
			}

			public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
				in TaskStack stack = null)
			{
				var firing = game.FiringSecrets ??= new HashSet<int>();
				if (!firing.Add(source.Id)) return TaskState.COMPLETE;
				try { return _effect.Process(in game, in controller, in source, in target, in stack); }
				finally { firing.Remove(source.Id); }
			}

			public override string ToString() => $"[SecretOnce][{_effect}]";
		}
	}
}
