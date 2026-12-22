using System;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace SabberStoneCore.Actions
{
	// In Actions, not Model: a new type in a namespace the snapshot schema scans renumbers the published definition type IDs.
	/// <summary>
	/// "Transform ... into ones that cost (N) more (keeping their original Cost)": the one shape every such card shares. The new
	/// card is picked at the old card's Cost plus N, and the old card's Cost stays on the new one as the transforming card's
	/// "Cost adjusted" enchantment (a Cost set from its script tag, <see cref="Mark"/>), so the client shows it and it goes
	/// with the enchantment. remix 8.39: The Azerite Murloc (DEEP_999t5) left its new minions at their own, higher Cost.
	/// </summary>
	public static class KeptCostTransform
	{
		/// <summary>The Cost the new card is picked at: <paramref name="old"/>'s Cost now, and <paramref name="more"/>.</summary>
		public static int PickCost(IPlayable old, int more) => old.Cost + more;

		/// <summary>The power of a "Cost adjusted" enchantment: the Cost its script tag holds.</summary>
		public static Power Mark() => new Power { Enchant = new Enchant(Effects.SetCost(0)) { UseScriptTag = true } };

		/// <summary>
		/// Transforms <paramref name="old"/> (a minion in play, or a card in hand or deck) into <paramref name="into"/> where it
		/// is, for its owner, and keeps its Cost on the new card with <paramref name="mark"/> (an enchantment made with
		/// <see cref="Mark"/>); with no mark (a card the client has no enchantment for) the Cost is set on the card itself.
		/// Returns the new card, or null when nothing was transformed.
		/// </summary>
		public static IPlayable Transform(Game game, IEntity source, IPlayable old, Card into, string mark)
		{
			int kept = old.Cost;
			var owner = old.Controller;
			var before = old.Card;
			switch (old.Zone)
			{
				case BoardZone _ when old is Minion minion:
					return Keep(game, source, Generic.Transform(owner, into, minion), before, kept, mark);
				case HandZone hand:
					// A Shatter parent splits when this scope closes, so its halves inherit the kept Cost.
					using (hand.BeginCardStateMutation())
						return Keep(game, source, Generic.ChangeEntityBlock(owner, old, into, true), before, kept, mark);
				case DeckZone _:
					return Keep(game, source, Generic.ChangeEntityBlock(owner, old, into, true), before, kept, mark);
				default:
					return null;
			}
		}

		// A refused change (Generic.ChangeEntityBlock hands back the card unchanged) keeps no Cost.
		private static IPlayable Keep(Game game, IEntity source, IPlayable made, Card before, int kept, string mark)
		{
			if (made == null || ReferenceEquals(made.Card, before)) return null;
			if (mark == null) made.Cost = kept;
			else Generic.AddEnchantmentBlock(game, Cards.FromId(mark), (IPlayable)source, made, kept);
			return made;
		}
	}
}
