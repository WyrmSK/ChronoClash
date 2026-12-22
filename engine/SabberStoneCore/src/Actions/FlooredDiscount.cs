using System;
using System.Collections.Generic;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
	// In Actions, not Auras: a new type in a namespace the snapshot schema scans renumbers the published definition type IDs.
	/// <summary>
	/// "Your X cost (N) less, but not less than (M)" as a hand aura, read on the card's printed Cost (Summoning Portal's
	/// reading): one aura per amount the floor can leave (CostRules.FlooredReduction), the full amount first. A card made
	/// cheaper by something else can still end under the floor.
	/// </summary>
	public static class FlooredDiscount
	{
		/// <param name="which">The cards it discounts.</param>
		/// <param name="restless">Re-evaluate the condition at every aura update (a left-most card, a card's history).</param>
		/// <param name="fullMark">The enchantment the client shows for the full amount, when it has one; the smaller amounts use
		/// a plain cost effect.</param>
		public static IAura Hand(int by, int floor, Func<IPlayable, bool> which, bool restless = false, string fullMark = null)
		{
			var auras = new List<IAura>();
			for (int amount = by; amount > 0; amount--)
			{
				int step = amount;
				var condition = new SelfCondition(p => which(p) && CostRules.FlooredReduction(by, floor, p.Card.Cost) == step);
				auras.Add(step == by && fullMark != null
					? new Aura(AuraType.HAND, fullMark) { Condition = condition, Restless = restless }
					: new Aura(AuraType.HAND, Effects.ReduceCost(step)) { Condition = condition, Restless = restless });
			}
			return auras.Count == 1 ? auras[0] : new MultiAura(auras.ToArray());
		}
	}
}
