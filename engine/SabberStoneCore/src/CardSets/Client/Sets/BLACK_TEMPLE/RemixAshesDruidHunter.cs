using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixAshes
    {
        private static void Druid(Remix2019Registrar R)
        {
            // Imprisoned Satyr: on awakening, a random minion in hand costs (5) less.
            R.Card(56676, "BT_127", new Power(), Imprisoned(Run((game, controller, source, target, stack) =>
            {
                var minions = controller.HandZone.Where(c => c is Minion).ToArray();
                if (minions.Length > 0) Enchant(game, source, "BT_127e", Pick(game, minions));
            })));
            R.Token(58993, "BT_127e", new Power { Enchant = new Enchant(Effects.ReduceCost(5)) { RemoveWhenPlayed = true } });

            // Fungal Fortunes.
            R.Card(56677, "BT_128", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var drawn = Generic.Draw(controller);
                    if (drawn is Minion && drawn.Zone == controller.HandZone)
                        Generic.DiscardBlock.Invoke(controller, drawn);
                }
            }) });

            // Germination.
            R.Card(56678, "BT_129", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (controller.BoardZone.IsFull) return;
                Generic.Copy(controller, source, target, Zone.PLAY,
                    initialize: RemixKit.Born(born => Enchant(game, source, "BT_129e", born)));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET,
                PlayReq.REQ_NUM_MINION_SLOTS));
            R.Token(56679, "BT_129e", new Power { Enchant = new Enchant(Effects.TauntEff) });

            // Overgrowth.
            R.Card(56680, "BT_130", new Power { PowerTask = new ManaCrystalEmptyTask(2) });

            // Ysiel Windsinger.
            R.Card(56682, "BT_131", new Power
            {
                PowerTask = new AddEnchantmentTask("BT_131e", EntityType.CONTROLLER)
            });
            R.Token(56683, "BT_131e", new Power { Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
            {
                Condition = SelfCondition.IsSpell,
                RemoveTrigger = (TriggerType.TURN_END, null)
            } });

            // Ironbark and Bogbeam cost (0) with seven Mana Crystals.
            AdaptiveCostEffect FreeAtSeven() => new AdaptiveCostEffect(p => p.Controller.BaseMana >= 7 ? p.Card.Cost : 0);
            R.Card(56684, "BT_132", new Power
            {
                Aura = FreeAtSeven(),
                PowerTask = new AddEnchantmentTask("BT_132e", EntityType.TARGET)
            }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(57976, "BT_132e", new Power { Enchant = new Enchant(
                Effects.Attack_N(1), Effects.Health_N(3), Effects.TauntEff) });

            // Marsh Hydra.
            R.Card(56685, "BT_133", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) => Remix2019.AddRandomToHand(game, controller,
                    source, c => c.Type == CardType.MINION && c.Cost == 8))
            } });

            R.Card(56686, "BT_134", new Power
            {
                Aura = FreeAtSeven(),
                PowerTask = new DamageTask(3, EntityType.TARGET, true)
            }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Glowfly Swarm.
            R.Card(56687, "BT_135", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int spells = controller.HandZone.Count(c => c is Spell);
                for (int i = 0; i < spells; i++) Summon(game, controller, source, Cards.FromId("BT_135t"));
            }) });
            R.Keep(56688, "BT_135t");

            // Archspore Msshi'fn and its Prime.
            R.Card(56689, "BT_136", new Power { DeathrattleTask = new AddCardTo("BT_136t", EntityType.DECK) });
            R.Card(57782, "BT_136t", new Power());
            R.Card(57783, "BT_136ta", new Power { PowerTask = new SummonTask("BT_136tt", SummonSide.SPELL) });
            R.Card(57784, "BT_136tb", new Power { PowerTask = new SummonTask("BT_136tt2", SummonSide.SPELL) });
            R.Keep(57986, "BT_136tt");
            R.Keep(57987, "BT_136tt2");
        }

        private static void Hunter(Remix2019Registrar R)
        {
            // Nagrand Slam: four Clefthoofs that charge at random enemies.
            R.Card(56827, "BT_163", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var hoof = Summon(game, controller, source, Cards.FromId("BT_163t"));
                    if (hoof != null && hoof.Zone == controller.BoardZone)
                        BossHelpers.ForcedAttack(hoof, Pick(game, Enemies(controller)));
                }
            }) });
            R.Keep(57965, "BT_163t");

            // Helboar.
            R.Card(56483, "BT_202", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var beasts = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length > 0) Enchant(game, source, "BT_202e", Pick(game, beasts));
            }) });
            R.Token(56487, "BT_202e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Pack Tactics: a 3/3 copy of the attacked minion.
            R.Card(56484, "BT_203", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                    new FlagTask(true, ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                    {
                        if (!(game.CurrentEventData.EventTarget is Minion attacked)) return;
                        Generic.Copy(controller, source, attacked, Zone.PLAY,
                            initialize: RemixKit.Born(born => Enchant(game, source, "BT_203e", born)));
                    }))))
            } });
            R.Token(61661, "BT_203e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(3)) });

            // Scrap Shot.
            R.Card(56697, "BT_205", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Damage(source, (ICharacter)target, 3, true);
                var beasts = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length > 0) Enchant(game, source, "BT_205e", Pick(game, beasts));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY));
            R.Token(58915, "BT_205e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });

            // Zixor and Zixor Prime.
            R.Card(56451, "BT_210", new Power { DeathrattleTask = new AddCardTo("BT_210t", EntityType.DECK) });
            R.Card(57631, "BT_210t", new Power { PowerTask = ComplexTask.Repeat(
                new SummonCopyTask(EntityType.SOURCE), 3) });

            // Imprisoned Felmaw.
            R.Card(56482, "BT_211", new Power(), Imprisoned(Run((game, controller, source, target, stack) =>
                BossHelpers.ForcedAttack((Minion)source, Pick(game, Enemies(controller))))));

            // Mok'Nathal Lion: gain a friendly minion's Deathrattle.
            R.Card(56694, "BT_212", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null) PayloadRules.GainDeathrattles((IPlayable)source, target, "BT_212e");
            }) }, card =>
            {
                card.SetPlayRequirements(new System.Collections.Generic.Dictionary<PlayReq, int>
                {
                    { PlayReq.REQ_TARGET_IF_AVAILABLE, 0 }, { PlayReq.REQ_MINION_TARGET, 0 },
                    { PlayReq.REQ_FRIENDLY_TARGET, 0 }, { PlayReq.REQ_NONSELF_TARGET, 0 }
                });
                card.SourceTargetingPredicate = (source, chosen) => chosen is Minion m && m.HasDeathRattle();
            });
            R.Token(59529, "BT_212e", new Power());

            // Scavenger's Ingenuity.
            R.Card(56703, "BT_213", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var beasts = controller.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0) return;
                var drawn = Generic.Draw(controller, Pick(game, beasts));
                if (drawn != null && drawn.Zone == controller.HandZone) Enchant(game, source, "BT_213e", drawn);
            }) });
            R.Token(57621, "BT_213e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });

            // Beastmaster Leoroxx.
            R.Card(56758, "BT_214", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3 && !controller.BoardZone.IsFull; i++)
                {
                    var beasts = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                    if (beasts.Length == 0) return;
                    var beast = (Minion)controller.HandZone.Remove(Pick(game, beasts));
                    Generic.SummonBlock.Invoke(game, beast, -1, source);
                }
            }) });
        }

        private static bool HasDeathRattle(this Minion minion) => minion[GameTag.DEATHRATTLE] == 1;
    }
}
