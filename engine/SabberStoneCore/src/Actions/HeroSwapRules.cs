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

		// What an enchantment or an effect sets on a hero, besides Attack (below) and Health and Armor (the new hero takes the old
		// one's). Read from the hero and not from its enchantments: without history a plain buff leaves no enchantment entity.
		private static readonly GameTag[] CarriedSwitches = { GameTag.WINDFURY, GameTag.MEGA_WINDFURY, GameTag.LIFESTEAL,
			GameTag.POISONOUS, GameTag.DIVINE_SHIELD, GameTag.IMMUNE_WHILE_ATTACKING, GameTag.CANT_ATTACK, GameTag.CANNOT_ATTACK_HEROES, CombatRules.Cleave };
		private static readonly GameTag[] CarriedAmounts = { GameTag.SPELLPOWER, GameTag.HEROPOWER_DAMAGE };

		/// <summary>A played hero card keeps what the old hero had been given: Attack and the like this turn, with their end-of-turn
		/// expiry, and lasting enchantments. ReplaceHeroTask does not: Lord Jaraxxus and Majordomo Executus destroy the old hero's.
		/// Runs after the swap, when the old hero power's own grants and the "your hero" auras have left the old hero.</summary>
		internal static void CarryEnchantments(Hero oldHero, Hero hero)
		{
			var game = hero.Game;
			var moved = oldHero.AppliedEnchantments?.ToArray() ?? System.Array.Empty<Enchantment>();
			var ids = moved.Select(e => e.Id).ToHashSet();
			foreach (var s in oldHero.Events.GetSubscriptions(default(AfterAttackEvent).Channel).Where(s => s.Owner is Trigger t
				&& t.TriggerSource == TriggerSource.ENCHANTMENT_TARGET && ids.Contains(t.SourceId)).ToArray())
			{
				oldHero.AfterAttackTrigger -= s.Handler;
				hero.AfterAttackTrigger += s.Handler;
			}
			foreach (var enchantment in moved)
			{
				oldHero.AppliedEnchantments.Remove(enchantment);
				(hero.AppliedEnchantments ??= new System.Collections.Generic.List<Enchantment>()).Add(enchantment);
				enchantment.RebindTarget(hero);
				// The client moves the attachment from the old hero to the new one on this row.
				enchantment[GameTag.ATTACHED] = hero.Id;
			}
			foreach (var aura in game.Auras.OfType<Aura>().Where(a => a.Type == AuraType.ATTACHED && ids.Contains(a.Owner.Id)).ToArray())
			{
				aura.DeApply(oldHero);
				aura.EntityAdded(hero);
			}
			if (oldHero.OngoingEffect is Enchants.OngoingEnchant ongoing && hero.OngoingEffect == null)
			{
				oldHero.OngoingEffect = null;
				ongoing.Target = hero;
				hero.OngoingEffect = ongoing;
			}

			// The state moves as it stands and is not applied again; each pending expiry then takes it back from the new hero, once.
			int attack = (oldHero._modifiedATK ?? oldHero.Card.ATK) - oldHero.Card.ATK;
			if (attack != 0)
			{
				hero.AttackDamage = AttributeArithmetic.Apply(hero._modifiedATK ?? hero.Card.ATK, Enchants.EffectOperator.ADD, attack);
				oldHero.AttackDamage = oldHero.Card.ATK;
			}
			foreach (var tag in CarriedSwitches) Carry(tag, amount: false);
			foreach (var tag in CarriedAmounts) Carry(tag, amount: true);
			if (oldHero._modifiedImmune == true) { hero.IsImmune = true; oldHero.IsImmune = false; }
			if (oldHero._modifiedStealth == true) { hero.HasStealth = true; oldHero.HasStealth = false; }
			if (oldHero._modifiedTaunt == true) { hero.HasTaunt = true; oldHero.HasTaunt = false; }
			if (oldHero._modifiedCantBeTargetedBySpells == true) { hero.CantBeTargetedBySpells = true; oldHero.CantBeTargetedBySpells = false; }

			for (int i = 0; i < game.OneTurnEffects.Count; i++)
				if (game.OneTurnEffects[i].entityId == oldHero.Id)
					game.OneTurnEffects[i] = (hero.Id, game.OneTurnEffects[i].effect);

			void Carry(GameTag tag, bool amount)
			{
				int printed = oldHero.Card[tag];
				int given = oldHero.NativeTags.TryGetValue(tag, out int value) ? value - printed : 0;
				if (given == 0 || !amount && given < 0) return;
				int own = hero.NativeTags.TryGetValue(tag, out int held) ? held : hero.Card[tag];
				hero[tag] = own + given;
				oldHero[tag] = printed;
			}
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
