using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets
{
	/// <summary>What each adaptation gives, for AdaptTask.</summary>
	internal static class AdaptCards
	{
		/// <summary>Whether the minion already has the keyword the adaptation grants.</summary>
		internal static bool Has(IPlayable target, string adaptation)
		{
			if (!(target is Minion minion)) return false;
			switch (adaptation)
			{
				case "UNG_999t5": return minion.CantBeTargetedBySpells && minion.CantBeTargetedByHeroPowers;
				case "UNG_999t6": return minion.HasTaunt;
				case "UNG_999t7": return minion.HasWindfury;
				case "UNG_999t8": return minion.HasDivineShield;
				case "UNG_999t10": return minion.HasStealth;
				case "UNG_999t13": return minion.Poisonous;
				default: return false; // Attack, Health and the Plants add up.
			}
		}
	}
}
