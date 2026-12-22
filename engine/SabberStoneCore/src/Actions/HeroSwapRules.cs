using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Events;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.Actions
{
	/// <summary>What a hero replacement does after the new hero and its hero power are in place. One helper for PlayCard.PlayHeroCore (a hero
	/// card played from hand) and ReplaceHeroTask (Lord Jaraxxus, Majordomo Executus), so the two paths cannot drift.</summary>
	internal static class HeroSwapRules
	{
		/// <summary>The new hero power's own trigger.</summary>
		internal static void ActivateHeroPowerTrigger(Hero hero) => hero.HeroPower.Power?.Trigger?.Activate(hero.HeroPower);

		/// <summary>Moves the controller's "your hero" triggers and hero-targeted auras to the new hero (AdaptiveEffect.RebindHero, HERO
		/// auras), then activates the new hero's own trigger.</summary>
		internal static void RebindAuras(Controller c, Hero oldHero, Hero hero)
		{
			RebindTriggers(oldHero, hero);
			void Rebind(IAura aura)
			{
				if (aura is MultiAura multiple)
					foreach (var child in multiple) Rebind(child);
				if (aura is AdaptiveEffect adaptive) adaptive.RebindHero(oldHero, hero);
				if (aura is Aura fixedAura && fixedAura.Type == AuraType.HERO && fixedAura.Owner.Controller == c)
				{
					fixedAura.DeApply(oldHero);
					fixedAura.EntityAdded(hero);
				}
			}
			foreach (var aura in c.Game.Auras.ToArray()) Rebind(aura);
			hero.Power?.Trigger?.Activate(hero);
		}

		/// <summary>Trigger.Activate subscribes TriggerSource.HERO triggers (Eyemaul's "after your hero attacks", "whenever your hero takes
		/// damage") to the hero entity itself. Without this they stay on the old hero in the setaside zone and never fire again, although the
		/// weapon or minion that owns them is still in play. The old hero's and its hero power's own triggers leave play with them.</summary>
		private static void RebindTriggers(Hero oldHero, Hero hero)
		{
			bool Moves(GameEventSubscription s) => s.Owner is Trigger t && t.TriggerSource == TriggerSource.HERO
				&& t.SourceId != oldHero.Id && t.SourceId != oldHero.HeroPower?.Id;
			foreach (var s in oldHero.Events.GetSubscriptions(default(AfterAttackEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.AfterAttackTrigger -= s.Handler;
				hero.AfterAttackTrigger += s.Handler;
			}
			foreach (var s in oldHero.Events.GetSubscriptions(default(TakeDamageEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.TakeDamageTrigger -= s.Handler;
				hero.TakeDamageTrigger += s.Handler;
			}
			foreach (var s in oldHero.Events.GetSubscriptions(default(PreDamageEvent).Channel).Where(Moves).ToArray())
			{
				oldHero.PreDamageTrigger -= s.Handler;
				hero.PreDamageTrigger += s.Handler;
			}
		}
	}
}
