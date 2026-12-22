using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.Actions
{
    /// <summary>Retail: Secrets that answer an attack all see the same proposal, but each resolves in turn, and once the attacker
    /// has left play or is about to die (Freezing Trap returned it, Explosive Trap or Vaporize killed it) the attack is cancelled
    /// and the Secrets still waiting do nothing: they stay unrevealed in the SECRET zone. The engine queued them all at the
    /// proposal, so without this Wandering Monster still summoned and redirected an attack whose attacker was already back in
    /// its owner's hand, and the native client, told to redirect onto a hidden hand card, lost the enemy hero from the board
    /// (remix 8.17). An unfired Secret's empty TRIGGER block is dropped by TaskQueue.DiscardUnfiredSecret.</summary>
    public static class AttackSecretRules
    {
        /// <summary>Whether a Secret answering this attacker may still resolve. An unknown attacker leaves it as it was.</summary>
        public static bool AttackStands(IPlayable attacker) =>
            !(attacker is ICharacter character) || !character.ToBeDestroyed
            // A hero has no zone of its own while it is its controller's hero (Attack.HeroLost): a weapon attack stands too.
            && (character is Hero hero ? hero.Controller.Hero == hero && (hero.Zone == null || hero.Zone.Type == Zone.PLAY)
                : character.Zone?.Type == Zone.PLAY);

        /// <summary>The Secret's effect, run only while the attack it answers still stands.</summary>
        internal static ISimpleTask Guard(ISimpleTask effect) => new GuardTask(effect);

        private sealed class GuardTask : SimpleTask
        {
            private readonly ISimpleTask _effect;

            internal GuardTask(ISimpleTask effect)
            {
                _effect = effect;
                IsTrigger = effect.IsTrigger;
            }

            public override TaskState Process(in Game game, in Controller controller, in IEntity source, in IPlayable target,
                in TaskStack stack = null)
            {
                if (!AttackStands(target)) return TaskState.COMPLETE;
                return _effect.Process(in game, in controller, in source, in target, in stack);
            }

            public override string ToString() => $"[AttackSecretGuard][{_effect}]";
        }
    }
}
