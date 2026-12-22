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
using SabberStoneCore.Model.Entities;
using System.Text;

namespace SabberStoneCore.Model
{
	public readonly struct PlayHistoryEntry
	{
		public readonly int SourceController;
		public readonly int TargetController;
		public readonly Card SourceCard;
		public readonly Card TargetCard;
		public readonly int SubOption;
		public readonly int SourceId;
        public readonly int HandPosition;
        public readonly int HandCount;
        // The Cost the card was played for (CostRules.PlayedCost): what was paid, discounts included.
        public readonly int PaidCost;

		public PlayHistoryEntry(in IPlayable source, in IPlayable target = null, in int chooseOne = -1)
		{
			HandPosition = source.Zone == source.Controller.HandZone ? source.ZonePosition : -1;
            HandCount = source.Zone == source.Controller.HandZone ? source.Controller.HandZone.Count : 0;
            SourceController = source.Controller.PlayerId;
			TargetController = target?.Controller.PlayerId ?? 0;
			SourceCard = source.Card;
			TargetCard = target?.Card;
			SubOption = chooseOne;
			SourceId = source.Id;
			PaidCost = source.Cost;
		}

		private PlayHistoryEntry(in PlayHistoryEntry entry, int paidCost)
		{
			this = entry;
			PaidCost = paidCost;
		}

		// The entry is made before the payment; the play records it once paid.
		internal PlayHistoryEntry Paid(int paidCost) => new PlayHistoryEntry(in this, paidCost);

        /// <summary>Played from the left-most slot of its controller's hand.</summary>
        public bool FromLeftMostOfHand => HandPosition == 0;

        /// <summary>Played from the right-most slot of its controller's hand (HandCount counted the played card).</summary>
        public bool FromRightMostOfHand => HandPosition >= 0 && HandPosition == HandCount - 1;

		public PlayHistoryEntry(in Card srcCard)
		{
			SourceCard = srcCard;
            HandPosition = -1;
            HandCount = 0;

			SourceController = 0;
			TargetController = 0;
			TargetCard = null;
			SubOption = 0;
			SourceId = 0;
			PaidCost = srcCard.Cost;
		}

		public override string ToString()
		{
			StringBuilder sb = new StringBuilder($"[P{SourceController}]");
			sb.Append($"[{SourceCard}]");
			if (SubOption > 0)
				sb.Append($"[SubOption:{SubOption}]");
			if (TargetController != 0)
			{
				sb.Append("=>");
				sb.Append($"[P{TargetController}]");
				sb.Append($"[{TargetCard}]");
			}
			return sb.ToString();
		}
	}
}

namespace SabberStoneCore.Actions
{
    // In Actions, not Model: a new type in a snapshot-discovered namespace renumbers the published definition type IDs.
    public static class PlayHistoryQueries
    {
        /// <summary>The latest play of this entity in its controller's play history, or default (null SourceCard).</summary>
        public static Model.PlayHistoryEntry LatestPlayOf(this System.Collections.Generic.List<Model.PlayHistoryEntry> history, IPlayable played)
        {
            for (int i = history.Count - 1; i >= 0; i--)
                if (history[i].SourceId == played.Id) return history[i];
            return default;
        }
    }
}

namespace SabberStoneCore.Actions
{
    public static class CopyPlayHistory
    {
        // Controller tags keep immutable per-play witnesses without allocating native entities.
        internal const int TagBase = 0x40000000;
        internal static void Record(Controller owner, IPlayable source)
        {
            if ((owner.Game[PayloadRules.Tracking] & 2) == 0) return;
            int origin = source[PayloadRules.CopySourceController];
            if (origin != 0) owner[(Enums.GameTag)(TagBase + owner.PlayHistory.Count - 1)] = origin;
        }
        public static int SourceControllerAt(Controller owner, int playIndex)
        {
            if (playIndex < 0 || playIndex >= owner.PlayHistory.Count) throw new System.ArgumentOutOfRangeException(nameof(playIndex));
            return owner[(Enums.GameTag)(TagBase + playIndex)];
        }
    }
}
