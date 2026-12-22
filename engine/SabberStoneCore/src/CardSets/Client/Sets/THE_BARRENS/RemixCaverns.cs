using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // The Wailing Caverns mini-set.
    internal static partial class RemixBarrens
    {
        private static Card Adventurer(Game game)
        {
            string[] adventurers = { "WC_034t", "WC_034t2", "WC_034t3", "WC_034t4", "WC_034t5", "WC_034t6", "WC_034t7", "WC_034t8" };
            return Cards.FromId(Pick(game, adventurers));
        }

        private static void Caverns(Remix2019Registrar R)
        {
            foreach (var (dbf, id) in new[] { (63103, "WC_034t"), (63104, "WC_034t2"), (63105, "WC_034t3"), (63106, "WC_034t4"),
                (63107, "WC_034t5"), (63108, "WC_034t6"), (63109, "WC_034t7"), (63110, "WC_034t8") }) R.Keep(dbf, id);
            R.Card(63329, "WC_004", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var beasts = controller.HandZone.Where(c => c is Minion m && m.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length > 0) { var one = Pick(game, beasts); Enchant(game, source, "BAR_536e", one); Enchant(game, source, "BAR_536e", one); }
            }) });
            R.Card(63332, "WC_006", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
                { Condition = new SelfCondition(p => School(p.Card, Nature)) } });
            R.Card(63502, "WC_036", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Nature))
                        Summon(game, controller, source, Cards.FromId("WC_036t1"));
                })
            } });
            R.Keep(63503, "WC_036t1");
            R.Card(63334, "WC_007", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion beast) beast.Poisonous = true;
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_TARGET_WITH_RACE, 20)));
            R.Card(63335, "WC_008", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                for (int i = 0; i < 4; i++) Summon(game, controller, me, Cards.FromId("BAR_035t"));
            }) });
            R.Keep(63632, "WC_037");
            R.Card(63515, "WC_041", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m.IsFrozen)) minion.Destroy();
            }) });
            R.Card(63058, "WC_805", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell, card =>
                {
                    if (!School(card.Card, Frost)) return;
                    for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("BAR_888t"));
                })) });
            R.Card(63520, "WC_806", new Power { Aura = new AdaptiveCostEffect(p =>
                2 * (p.Controller.Opponent.BoardZone.Interactable.Count(m => m.IsFrozen)
                    + (p.Controller.Opponent.Hero.IsFrozen ? 1 : 0))) });
            R.Card(63400, "WC_027", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Summon(game, controller, source, Adventurer(game))) });
            R.Card(63396, "WC_028", new Power { Trigger = AtTurnEnd(Run((game, controller, source, target, stack) =>
                AddToHand(controller, source, Adventurer(game)))) });
            R.Card(63397, "WC_029", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var weapons = controller.DeckZone.OfType<Weapon>().ToArray();
                if (weapons.Length == 0) return;
                var weapon = Pick(game, weapons);
                controller.DeckZone.Remove(weapon);
                RemixKit.Equip(controller, weapon);
            }) });
            R.Card(63398, "WC_030", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var food = controller.Opponent.HandZone.OfType<Minion>().ToArray();
                if (food.Length == 0 || !(source is Minion me)) return;
                var eaten = Pick(game, food);
                int attack = eaten.AttackDamage, health = eaten.Health;
                controller.Opponent.SetasideZone.Add(controller.Opponent.HandZone.Remove(eaten));
                Buff(game, source, me, attack, health);
            }) });
            R.Card(63099, "WC_032", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in Mine(controller)) minion.HasDivineShield = true;
            }) });
            R.Card(62921, "WC_033", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                Condition = new SelfCondition(p => p is Minion),
                SingleTask = ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion attacker) Enchant(game, source, "WC_033e", attacker);
                }))
            } });
            R.Token(63326, "WC_033e", new Power { Enchant = new Enchant(Effects.SetAttack(1), Effects.SetMaxHealth(1)) });
            R.Card(63102, "WC_034", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 5; i++) Summon(game, controller, source, Adventurer(game));
            }) });
            R.Card(63346, "WC_013", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell, card =>
                {
                    if (School(card.Card, Holy)) Enchant(game, source, "WC_013e", card);
                })) });
            R.Token(65611, "WC_013e", new Power { Enchant = new Enchant(Effects.ReduceCost(2)) });
            R.Card(63347, "WC_014", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m.AttackDamage % 2 == 1)) minion.Destroy();
            }) });
            R.Card(63464, "WC_803", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.RestoredHealthThisTurn(source))
                    DiscoverFromDeck(game, controller, source, c => c is Spell);
            }) }, RemixKit.GlowsWhen(RemixIf.RestoredHealthThisTurn));
            R.Card(63357, "WC_015", new Power { Aura = new Aura(AuraType.SELF, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1))
            {
                // untouchable-ok: "no other minions" counts occupied slots.
                Condition = new SelfCondition(p => p.Controller.BoardZone.Count == 1),
                Restless = true
            } });
            R.Card(63331, "WC_005", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Spell, card =>
                {
                    if (School(card.Card, Nature)) Draw(game, controller, c => c.Card.IsRace(Race.ELEMENTAL));
                })) });
            R.Card(63098, "WC_020", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 10; i++)
                {
                    var foes = Foes(controller);
                    if (foes.Length == 0) return;
                    var one = Pick(game, foes);
                    Damage(source, one, 3, true);
                    if (one.Health > 0) return;
                }
            }) }, card => card.Overload = 1);
            R.Card(63073, "WC_042", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p.Card.IsRace(Race.ELEMENTAL)),
                SingleTask = new AddEnchantmentTask("WC_042e", EntityType.SOURCE)
            } });
            R.Card(63368, "WC_021", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int amount = 6 + controller.CurrentSpellPower, excess = amount - minion.Health;
                Damage(source, minion, amount);
                if (excess > 0) Damage(source, controller.Hero, excess);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(63369, "WC_022", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 1, true);
                if (minion.Health <= 0) Summon(game, controller, source, Adventurer(game));
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(63373, "WC_024", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.WeaponEquipped(source)) Enchant(game, source, "BAR_062e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.WeaponEquipped));
            R.Card(63374, "WC_025", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var held = controller.HandZone.Where(c => c is Minion).ToArray();
                    if (held.Length > 0) Enchant(game, source, "BAR_061e", Pick(game, held));
                })
            } });
            R.Card(63375, "WC_026", new Power
            {
                Trigger = Frenzy((game, controller, me) => controller.Hero.GainArmor(me, 8)),
                DeathrattleTask = new WeaponTask("WC_026t")
            });
            R.Keep(63376, "WC_026t");
        }
    }
}
