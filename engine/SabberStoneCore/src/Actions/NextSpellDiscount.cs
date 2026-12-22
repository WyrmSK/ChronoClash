using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
	// In Actions, not Auras: a new type in a namespace the snapshot schema scans renumbers the published definition type IDs.
	/// <summary>
	/// "The next spell you cast [this turn] costs (N) less" (or "costs (0)"), the one shape every such player enchantment
	/// shares: a hand aura on the spells it names only, so a minion or weapon in hand keeps its Cost; spent by casting one of
	/// those spells; and, when the text says "this turn", gone at the end of the turn even if no spell was cast.
	/// remix 8.37: Haunting Visions (TRL_058e) and Inkmaster Solia (CFM_687e) had no spell condition and discounted every card
	/// in hand.
	/// </summary>
	public static class NextSpellDiscount
	{
		/// <summary>The enchantment's power. <paramref name="which"/> narrows the spells (a school, a Secret); null: any spell.</summary>
		public static Power Mark(IEffect cost, bool thisTurn, SelfCondition which = null) => new Power
		{
			Aura = HandAura(cost, which),
			Trigger = thisTurn ? new Trigger(TriggerType.TURN_END) { OwnerCondition = NoOneTurnTag, SingleTask = RemoveEnchantmentTask.Task } : null
		};

		// An enchantment with TAG_ONE_TURN_EFFECT already leaves in the end-of-turn cleanup (Game.MainCleanup); its trigger
		// stays silent, so the game's history is as before.
		private static readonly SelfCondition NoOneTurnTag = new SelfCondition(e => e.Card[GameTag.TAG_ONE_TURN_EFFECT] != 1);

		/// <summary>The hand aura alone, for a holder that brings its own expiry.</summary>
		public static Aura HandAura(IEffect cost, SelfCondition which = null)
		{
			SelfCondition spells = which == null ? SelfCondition.IsSpell : new SelfCondition(p => p is Spell && which.Eval(p));
			return new Aura(AuraType.HAND, cost) { Condition = spells, RemoveTrigger = (TriggerType.CAST_SPELL, spells) };
		}
	}
}
