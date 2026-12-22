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
    // The Darkmoon Races mini-set.
    internal static partial class RemixDarkmoon
    {
        private static void Races(Remix2019Registrar R)
        {
            R.Card(61964, "YOP_026", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("DMF_061t2"));
                foreach (var minion in controller.BoardZone.Interactable.ToArray()) Enchant(game, source, "YOP_026e", minion);
            }) });
            R.Token(63818, "YOP_026e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
            R.Card(61965, "YOP_027", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion middle)) return;
                var beside = middle.GetAdjacentMinions();
                Damage(source, middle, 1, true);
                foreach (var one in beside) Damage(source, one, 2, true);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(61966, "YOP_028", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.BEAST)),
                SingleTask = Run((game, controller, source, target, stack) =>
                    Remix2019.AddRandomToHand(game, controller, source, c => IsMinion(c) && c.IsRace(Race.BEAST)))
            } });
            R.Card(61957, "YOP_019", new Power { PowerTask = new AddCardTo("YOP_019t", EntityType.HAND) });
            R.Card(61980, "YOP_019t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.UsedMana = Math.Max(0, controller.UsedMana - 2);
                if (game.History) game.PowerHistory.Acted();
            }) });
            R.Card(61958, "YOP_020", new Power { Trigger = OnSpellburst((game, controller, holder, spell) =>
            {
                foreach (var foe in new ICharacter[] { controller.Opponent.Hero }
                    .Concat(controller.Opponent.BoardZone.Interactable).Where(c => c.IsFrozen).ToArray())
                    Damage(holder, foe, 3);
            }) });
            // Dreaming Drake.
            R.Card(61963, "YOP_025", Corruptible(new Power(), "YOP_025t"));
            R.Keep(63080, "YOP_025t");
            R.Card(61941, "YOP_003", Corruptible(new Power { PowerTask = Fragments() }, "YOP_003t"));
            R.Card(61976, "YOP_003t", new Power { PowerTask = ComplexTask.Create(Fragments(), new DrawTask()) });
            R.Card(61943, "YOP_005", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Summon(game, controller, source, Cards.FromId("YOP_005t"));
                // untouchable-ok: "your only minion" counts occupied slots.
                if (controller.BoardZone.Count == 1) Summon(game, controller, source, Cards.FromId("YOP_005t"));
            }) });
            R.Keep(62031, "YOP_005t");
            R.Card(61944, "YOP_006", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion mad)) return;
                for (int i = 0; i < 20 && mad.Zone?.Type == Zone.PLAY && mad.Health > 0; i++)
                {
                    var others = AllMinions(game).Where(m => m != mad && m.Health > 0).ToArray();
                    if (others.Length == 0) break;
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(mad, Pick(game, others));
                }
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(61947, "YOP_009", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int cost = 1; cost <= 3; cost++)
                {
                    var dead = Remix2019.FriendlyDead(game, controller).Where(c => c.Cost == cost).ToArray();
                    if (dead.Length > 0) RemixKit.Revive(game, controller, source, Pick(game, dead));
                }
            }) });
            R.Card(61953, "YOP_015", Corruptible(new Power { PowerTask = new AddEnchantmentTask("YOP_015e", EntityType.TARGET) }, "YOP_015t"),
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(62001, "YOP_015t", new Power { PowerTask = ComplexTask.Create(new AddEnchantmentTask("YOP_015e", EntityType.TARGET),
                new AddEnchantmentTask("YOP_015e", EntityType.WEAPON)) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(62002, "YOP_015e", new Power { Enchant = new Enchant(Effects.Attack_N(2)) });
            R.Card(61959, "YOP_021", new Power(), card => card.Dormant = new DormantDefinition(2, "BT_737e"));
            R.Card(61967, "YOP_029", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int left = controller.RemainingMana;
                Discover(game, controller, source, DiscoverPool(game, source, controller.BaseClass, c => c.Cost == left));
            }) });
            R.Card(61968, "YOP_030", new Power { Aura = new Aura(AuraType.HEROPOWER, Effects.ReduceCost(1)) });
            R.Keep(61969, "YOP_031");
            R.Card(61970, "YOP_032", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.GainArmor((IPlayable)source, 4);
                controller.Opponent.Hero.GainArmor((IPlayable)source, 4);
            }) });
            R.Keep(61973, "YOP_035");
            R.Card(61948, "YOP_010", new Power { Trigger = OnSpellburst((game, controller, holder, spell) =>
            {
                foreach (var minion in controller.BoardZone.Interactable.ToArray()) minion.HasDivineShield = true;
            }) }, card => card.Dormant = new DormantDefinition(2, "BT_737e"));
            R.Card(61949, "YOP_011", Corruptible(new Power(), "YOP_011t"));
            R.Keep(61981, "YOP_011t");
            R.Card(61954, "YOP_016", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                // A Secret already in play cannot be cast again, so one of the others is picked (RemixIf.HoldingSecret).
                if (!RemixIf.HoldingSecret(source)) return;
                var secrets = controller.HandZone.OfType<Spell>().Where(s => s.Card.IsSecret
                    && !controller.SecretZone.Any(active => active.Card.IsSameCardAs(s.Card))).ToArray();
                var secret = Pick(game, secrets);
                controller.HandZone.Remove(secret);
                Generic.CastSpell.Invoke(controller, game, secret, null, 0);
                Generic.Draw(controller);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingSecret));
            R.Card(61960, "YOP_022", new Power { PowerTask = new AddEnchantmentTask("YOP_022e", EntityType.TARGET) }, card =>
            {
                card.Overload = 1;
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0))(card);
            });
            R.Token(62958, "YOP_022e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            R.Card(61961, "YOP_023", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int times = RemixIf.Overloaded(source) ? 2 : 1;
                for (int i = 0; i < times; i++)
                {
                    foreach (var foe in controller.Opponent.BoardZone.Interactable.Where(m => m.Health > 0).ToArray())
                        Damage(source, foe, 1, true);
                }
            }) }, RemixKit.GlowsWhen(RemixIf.Overloaded));
            R.Card(61971, "YOP_033", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++) Generic.Draw(controller);
                Damage(source, controller.Hero, 3, true);
            }) });
            R.Card(61951, "YOP_013", new Power { Aura = new Aura(AuraType.WEAPON, "YOP_013e")
                { Condition = new SelfCondition(w => w.Controller.Hero.Armor > 0), Restless = true } });
            R.Token(62004, "YOP_013e", new Power { Enchant = new Enchant(Effects.Attack_N(3)) });
            R.Card(61952, "YOP_014", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HeroHasArmor(source)) Enchant(game, source, "YOP_014e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.HeroHasArmor));
            R.Token(62003, "YOP_014e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
        }

        private static ISimpleTask Fragments() => Run((game, controller, source, target, stack) =>
        {
            for (int i = 0; i < 2; i++)
                Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("SCH_307t")));
        });
    }
}
