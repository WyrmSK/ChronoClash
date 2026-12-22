using SabberStoneCore.Actions;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
	/// <summary>Rise of Shadows (Dalaran) effects that the stock tasks cannot express. Kept outside the Tasks namespaces: the snapshot schema numbers every type there (SnapshotSchema), so a new type would renumber historical definition bytes.</summary>
	internal static class WildDalaranTasks
	{
		/// <summary>Conjurer's Calling (DAL_177 and its Twinspell copy DAL_177ts): "Destroy a minion. Summon 2 minions of the same Cost to replace it."
		/// The generated definition read the Cost into the stack and then queued the summons; a queued task starts with an empty stack, so it
		/// looked for 0-Cost minions and summoned none (remix.8.10). The replacements belong to the destroyed minion's owner, in its slot.</summary>
		public static ISimpleTask ConjurersCalling =>
			ComplexTask.Create(
				new CustomTask((g, c, s, t, stack) =>
				{
					if (!(t is Minion target)) return;
					stack.Number = target.Cost;
					stack.Number1 = target.ZonePosition;
				}),
				new DestroyTask(EntityType.TARGET, true),
				new CustomTask((g, c, s, t, stack) =>
				{
					if (!(t is Minion target) || target.Zone?.Type == Enums.Zone.PLAY) return;
					var owner = target.Controller;
					var pool = Cards.RandomPool(g, PoolDestination.Summon, s);
					if (!pool.TryMinionsOfCost(stack.Number, out var bucket)) return;
					var eligible = pool.WithoutSource(bucket, s);
					if (eligible.Count == 0) return;
					for (int i = 0; i < 2 && !owner.BoardZone.IsFull; i++)
					{
						var minion = (Minion)Entity.FromCard(owner, eligible[g.Random.Next(eligible.Count)]);
						g.OnRandomHappened(true);
						// untouchable-ok: occupancy and the slot to fill, not a target read.
						Generic.SummonBlock(g, minion, System.Math.Min(stack.Number1 + i, owner.BoardZone.Count), s);
					}
				}));
	}
}
