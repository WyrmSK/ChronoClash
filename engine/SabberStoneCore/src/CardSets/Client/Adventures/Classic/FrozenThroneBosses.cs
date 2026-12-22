using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Adventures.Classic.NaxxramasBosses;

namespace SabberStoneCore.CardSets.Client.Adventures.Classic
{
    // Knights of the Frozen Throne missions (ICCA*), as run bosses (remix.9, R9; https://hearthstone.wiki.gg/wiki/The_Lich_King_(boss)
    // and its sibling pages). Names, Health, costs and text come from the facts file; this module adds the behaviour of each
    // Hero Power and of the boss cards their run decks use. Only each boss's first form is used: the Armor phases of Putricide,
    // the Frostmourne phase of the Lich King, Deathwhisper's Armor and Valithria, and the class challenge spells are left out.
    // Marrowgar and Saurfang are implemented but kept out of the run (their fights need a one-turn kill or weapons). The
    // inventory and the reasons are in remix/bosses/icc.md. Growing Ooze (ICCA07_004) is already in DungeonRunRounds6To7.
    internal static class FrozenThroneBosses
    {
        internal const string BlockOfIce = "ICCA04_004", Ghoul = "ICCA08_002t";
        internal const string FrostBreath20 = "ICCA04_009p", FrostBreath10 = "ICCA04_010p", IceClaw = "ICCA04_011p";
        internal const string BloodRune = "ICCA09_001p";

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Lady Deathwhisper. Whisper of Death (0): Damage all enemy minions until they have 1 Health.
            register(45320, "ICCA10_009", Plain);
            register(45605, "ICCA10_009p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable(m => m.Health > 1);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    foreach (var minion in controller.Opponent.BoardZone.Interactable.Where(m => m.Health > 1).ToList())
                        new DamageTask(minion.Health - 1, EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });

            // Blood-Queen Lana'thel. Vampiric Leech (2): Lifesteal. Deal 3 damage (the power carries LIFESTEAL). Sleeping Acolyte
            // is a 0/10 with no text.
            register(42862, "ICCA05_001", Plain);
            register(43194, "ICCA05_004p", card => Targeted(card, new DamageTask(3, EntityType.TARGET)));
            register(45540, "ICCA05_003", Plain);

            // Professor Putricide, first form. Mad Science (passive): All Secrets cost (0), in both hands.
            register(42877, "ICCA07_001", Plain);
            register(42876, "ICCA07_002p", card => MonsterHuntPassiveAura(card,
                new Aura(AuraType.HANDS, Effects.SetCost(0)) { Condition = SelfCondition.IsSecret }));

            // Sindragosa. Frost Breath (passive): at 20 Health, transform all enemy minions into Blocks of Ice (0/7, Untouchable);
            // the second Frost Breath does it again at 10 Health, and then Ice Claw (2): Deal 2 damage. A hit that crosses both
            // marks goes straight to Ice Claw.
            register(42433, "ICCA04_001", Plain);
            register(45627, FrostBreath20, card => FrostBreath(card, 20));
            register(45628, FrostBreath10, card => FrostBreath(card, 10));
            register(45629, IceClaw, card => Targeted(card, new DamageTask(2, EntityType.TARGET)));
            register(43221, BlockOfIce, Plain);
            // Unchained Magic (1): Deal 3 damage to the enemy hero for each spell in their hand.
            register(45577, "ICCA04_002", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                int spells = controller.Opponent.HandZone.Count(p => p.Card.Type == CardType.SPELL);
                if (spells > 0) new DamageTask(3 * spells, EntityType.OP_HERO, true).Process(game, controller, source, null, stack);
            })));

            // The Lich King, first form. The Scourge (2): Summon a 2/2 Ghoul. Val'kyr Shadowguard: at the start of your turn,
            // destroy a random enemy minion and this one.
            register(42458, "ICCA08_001", Plain);
            register(42457, "ICCA08_002p", card => Summoner(card, new SummonTask(Ghoul)));
            register(45697, Ghoul, Plain);
            register(45230, "ICCA08_017", card => {
                card.Power = new Power {
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var victim = DungeonRun.BossHelpers.RandomOf(game, controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed));
                        if (victim != null) victim.Destroy();
                        if (source is Minion self) self.Destroy();
                    }) }
                };
                Plain(card);
            });

            // Lord Marrowgar (engine only). Skeletal Reconstruction (0): Restore your hero to full Health. Bone Spike: at the start
            // of your turn, deal 15 damage to the enemy hero. Bone Storm (2): 1 damage to all enemies, draw a card. Bryn'troll is
            // a 3/6 Windfury weapon.
            register(42448, "ICCA06_001", Plain);
            register(42447, "ICCA06_002p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Hero.Damage > 0;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (controller.Hero.Damage > 0) new HealTask(controller.Hero.Damage, EntityType.HERO).Process(game, controller, source, null, stack);
                }));
            });
            register(42451, "ICCA06_005", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new DamageTask(15, EntityType.OP_HERO) } };
                Plain(card);
            });
            register(42452, "ICCA06_004", card => Untargeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.ENEMIES, true),
                new DrawTask())));
            register(42453, "ICCA06_003", Plain);

            // Deathbringer Saurfang (engine only). Blood Rune (passive): Can only take damage from weapons (the rule is
            // Actions.CombatRules.PreventsHeroDamage). Blood Beast: at the start of your turn, restore 3 Health to your hero.
            register(42386, "ICCA09_002", Plain);
            register(43038, BloodRune, card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                Plain(card);
            });
            register(43037, "ICCA09_001t1", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = new HealTask(3, EntityType.HERO) } };
                Plain(card);
            });
        }

        private static void MonsterHuntPassiveAura(Card card, Aura aura) => DungeonRun.BossHelpers.PassiveAura(card, aura);

        // Frost Breath at `mark` Health: once the boss's hero is at or below the mark, every enemy minion turns into a Block of
        // Ice and the power moves on (to the 10 Health one, or to Ice Claw when the hero is already at 10 or less).
        private static void FrostBreath(Card card, int mark)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power {
                Trigger = new Trigger(TriggerType.TAKE_DAMAGE) {
                    TriggerSource = TriggerSource.HERO,
                    FastExecution = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var hero = controller.Hero;
                        if (hero.Health > mark || hero.HeroPower != source) return;
                        foreach (var minion in controller.Opponent.BoardZone.Interactable.ToList())
                            new TransformTask(Cards.FromId(BlockOfIce), EntityType.TARGET).Process(game, controller, source, minion, stack);
                        string next = mark > 10 && hero.Health > 10 ? FrostBreath10 : IceClaw;
                        new ReplaceHeroPower(Cards.FromId(next)).Process(game, controller, source, null, stack);
                        // ReplaceHeroPower turns on the triggers of only a few powers: switch this one off and the next one on.
                        if (source is HeroPower old) old.ActivatedTrigger?.Remove();
                        var power = controller.Hero.HeroPower;
                        if (power.ActivatedTrigger == null) power.Power?.Trigger?.Activate(power);
                    })
                }
            };
            Plain(card);
        }

        // Blood Rune: the hero takes damage only from a weapon, or from its own hero attacking with one. Fatigue (the hero as its
        // own source) still counts, so the fight can end.
        internal static bool HasBloodRune(Hero hero) =>
            hero?.HeroPower != null && hero.HeroPower.Card.IsSameCardAs(Cards.FromId(BloodRune));

        internal static bool BloodRuneBlocks(Hero target, IPlayable source) =>
            HasBloodRune(target) && source != target && !(source is Weapon) && !(source is Hero h && h.Weapon != null);
    }
}
