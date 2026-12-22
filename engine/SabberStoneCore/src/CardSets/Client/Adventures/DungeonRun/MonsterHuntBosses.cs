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

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Monster Hunt bosses (GILA_BOSS_*, https://hearthstone.wiki.gg/wiki/Monster_Hunt), drawn by the SoloStone remix run
    // (remix.9; remix/bosses/monster-hunt.md lists which are here and why the others are not). Each hero is plain; the
    // hero power, its tokens and enchantments follow the card text (the facts file). Costs, Health and keywords come from
    // the facts tags.
    internal static class MonsterHuntBosses
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // A Mangy Wolf. Guttural Howl (1): Give a random minion in your hand +1/+1.
            register(47903, "GILA_BOSS_20h", DungeonRunCards.Plain);
            register(47902, "GILA_BOSS_20p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Any(p => p is Minion);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minion = BossHelpers.RandomOf(game, controller.HandZone.Where(p => p is Minion));
                    if (minion != null) new AddEnchantmentTask("GILA_BOSS_20e", EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });
            register(48883, "GILA_BOSS_20e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Rottooth. Fading Bite (2): Gain +2 Attack this turn.
            register(48046, "GILA_BOSS_21h", DungeonRunCards.Plain);
            register(48057, "GILA_BOSS_21p", card => Untargeted(card, new AddEnchantmentTask("GILA_BOSS_21e", EntityType.HERO)));
            register(48055, "GILA_BOSS_21e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Cutthroat Willie. Shank (2): Deal 1 damage to a minion. Draw a card.
            register(48070, "GILA_BOSS_22h", DungeonRunCards.Plain);
            register(48071, "GILA_BOSS_22p", card => Targeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.TARGET, true), new DrawTask()), PlayReq.REQ_MINION_TARGET));

            // Grubb the Swampdrinker. Chuck (1): Destroy a friendly minion and deal its Attack to the enemy hero.
            register(48144, "GILA_BOSS_23h", DungeonRunCards.Plain);
            register(48143, "GILA_BOSS_23p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                int attack = minion.AttackDamage;
                minion.Destroy();
                if (attack > 0) new DamageTask(attack, EntityType.OP_HERO).Process(game, controller, source, null, stack);
            }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Groddo the Bogwarden. From the Swamp (passive): Whenever an enemy minion dies, raise a 1/3 Bloated Zombie
            // (Deathrattle: Deal 1 damage to all characters).
            register(48151, "GILA_BOSS_24h", DungeonRunCards.Plain);
            register(48150, "GILA_BOSS_24p", card => PassiveTrigger(card, TriggerType.DEATH, TriggerSource.OP_MINIONS,
                new SummonTask("GILA_BOSS_24t")));
            register(48149, "GILA_BOSS_24t", card => {
                card.Power = new Power { DeathrattleTask = new DamageTask(1, EntityType.ALL) };
                DungeonRunCards.Plain(card);
            });

            // Manhunter Ivan. Trap Preparation (2): Put a random Secret from your deck into the battlefield.
            register(48182, "GILA_BOSS_25h", DungeonRunCards.Plain);
            register(48180, "GILA_BOSS_25p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.SecretZone.IsFull && c.DeckZone.Any(p => p.Card.IsSecret);
                Untargeted(card, ComplexTask.PutSecretFromDeck);
            });

            // Experiment 3C. Consume (1): Destroy a friendly minion, then draw 3 cards.
            register(48266, "GILA_BOSS_27h", DungeonRunCards.Plain);
            register(48270, "GILA_BOSS_27p", card => Targeted(card, ComplexTask.Create(
                new DestroyTask(EntityType.TARGET), new DrawTask(3)), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Sazzmi Gentlehorn. Infatuation (1): Gain control of enemy minions with 1 or less Attack (while there is room).
            register(48299, "GILA_BOSS_29h", DungeonRunCards.Plain);
            register(48297, "GILA_BOSS_29p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull && c.Opponent.BoardZone.AnyInteractable(m => m.AttackDamage <= 1);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    foreach (var minion in controller.Opponent.BoardZone.Interactable.Where(m => m.AttackDamage <= 1 && !m.ToBeDestroyed).ToList())
                    {
                        if (controller.BoardZone.IsFull) break;
                        new ControlTask(EntityType.TARGET).Process(game, controller, source, minion, stack);
                    }
                }));
            });

            // Blood Witch Gretta. Blood Red Apple (passive): Your spells cost Health instead of Mana (as Cho'gall's aura).
            register(48301, "GILA_BOSS_30h", DungeonRunCards.Plain);
            register(48302, "GILA_BOSS_30p", card => PassiveAura(card, AuraType.CONTROLLER, GameTag.SPELLS_COST_HEALTH));

            // Gnarlroot. Splinter (1): Take 2 damage. Summon a 2/2 Treant.
            register(48311, "GILA_BOSS_31h", DungeonRunCards.Plain);
            register(48310, "GILA_BOSS_31p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, ComplexTask.Create(new DamageTask(2, EntityType.HERO), new SummonTask("EX1_158t")));
            });

            // Niira the Trickster. Unstable Growth (1): Give all minions +1/+1.
            register(48314, "GILA_BOSS_32h", DungeonRunCards.Plain);
            register(48313, "GILA_BOSS_32p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new AddEnchantmentTask("GILA_BOSS_32e", EntityType.ALLMINIONS));
            });
            register(48312, "GILA_BOSS_32e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // The Scarecrow. Harvest (1): Destroy a friendly minion. Restore 8 Health to your hero.
            register(48315, "GILA_BOSS_33h", DungeonRunCards.Plain);
            register(48316, "GILA_BOSS_33p", card => Targeted(card, ComplexTask.Create(
                new DestroyTask(EntityType.TARGET), new HealTask(8, EntityType.HERO)), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Inquisitor Hav'nixx. Devour Soul (4): Halve the enemy hero's Health (rounded up; Armor untouched).
            register(48324, "GILA_BOSS_34h", DungeonRunCards.Plain);
            register(48323, "GILA_BOSS_34p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                var hero = controller.Opponent.Hero;
                if (hero.Health > 1) hero.Damage += hero.Health / 2;
            })));

            // Chupacabran. Bloodthirst (1): Give a friendly minion Lifesteal.
            register(48328, "GILA_BOSS_35h", DungeonRunCards.Plain);
            register(48327, "GILA_BOSS_35p", card => Targeted(card, new AddEnchantmentTask("GILA_BOSS_35e2", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            register(49266, "GILA_BOSS_35e2", card => Enchantment(card, Effects.Lifesteal));

            // Griselda. Witch's Kiss (2): Transform a random minion into a 0/1 Frog with Taunt.
            register(48337, "GILA_BOSS_36h", DungeonRunCards.Plain);
            register(48336, "GILA_BOSS_36p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minion = BossHelpers.RandomOf(game, BossHelpers.AllInteractable(controller).Where(m => !m.ToBeDestroyed));
                    if (minion != null) new TransformTask("hexfrog", EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });

            // Wharrgarbl. It's Raining Fin (2): Draw 3 Murlocs from your deck.
            register(48332, "GILA_BOSS_37h", DungeonRunCards.Plain);
            register(48331, "GILA_BOSS_37p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.DeckZone.Any(p => p.Card.IsRace(Race.MURLOC));
                Untargeted(card, ComplexTask.DrawFromDeck(3, SelfCondition.IsRace(Race.MURLOC)));
            });

            // Ravencaller Cozzlewurt. Call of the Raven (1): Add a random 1-Cost minion to your hand.
            register(48580, "GILA_BOSS_38h", DungeonRunCards.Plain);
            register(48579, "GILA_BOSS_38p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var pool = Cards.RandomPool(game, PoolDestination.Hand, source).MinionsOfCost(1);
                    if (pool.Count > 0) new AddCardTo(pool[DungeonRunCards.Pick(game, pool.Count)], EntityType.HAND).Process(game, controller, source, null, stack);
                }));
            });

            // Forlorn Lovers. Together Forever (passive): Whenever a friendly minion dies, shuffle a copy into your deck.
            register(48593, "GILA_BOSS_39h", DungeonRunCards.Plain);
            register(48591, "GILA_BOSS_39p", card => PassiveTrigger(card, TriggerType.DEATH, TriggerSource.MINIONS,
                new CustomTask((game, controller, source, target, stack) => {
                    if (target != null) new AddCardTo(target.Card, EntityType.DECK).Process(game, controller, source, null, stack);
                })));

            // Splintergraft. Grafted Bark (2): Choose a minion. Add a 2/2 copy to your hand that costs (2).
            register(48596, "GILA_BOSS_40h", DungeonRunCards.Plain);
            register(48595, "GILA_BOSS_40p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                    if (target == null || controller.HandZone.IsFull) return;
                    new AddCardTo(target.Card, EntityType.HAND).Process(game, controller, source, null, stack);
                    var copy = controller.HandZone[controller.HandZone.Count - 1];
                    new AddEnchantmentTask("GILA_BOSS_40e", EntityType.TARGET).Process(game, controller, source, copy, stack);
                }), PlayReq.REQ_MINION_TARGET);
            });
            register(49350, "GILA_BOSS_40e", card => Enchantment(card, Effects.SetAttack(2), Effects.SetMaxHealth(2), Effects.SetCost(2)));

            // Baran the Blind. Bulldoze (1): Spend all your Armor. Deal that much damage to a random minion.
            register(48601, "GILA_BOSS_42h", DungeonRunCards.Plain);
            register(48603, "GILA_BOSS_42p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Hero.Armor > 0 && BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int armor = controller.Hero.Armor;
                    controller.Hero.Armor = 0;
                    var minion = BossHelpers.RandomOf(game, BossHelpers.AllInteractable(controller).Where(m => !m.ToBeDestroyed));
                    if (minion != null && armor > 0) new DamageTask(armor, EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });

            // Doctor Sezavo. Hollow Needle (2): Deal 1 damage to a minion. If it dies, restore 3 Health to your hero.
            register(48624, "GILA_BOSS_44h", DungeonRunCards.Plain);
            register(48623, "GILA_BOSS_44p", card => Targeted(card, KillThenHeal(1, 3), PlayReq.REQ_MINION_TARGET));

            // Cultist S'thara. Poisoned Drink (passive): Whenever a player draws a card, deal 1 damage to them.
            register(48635, "GILA_BOSS_45h", DungeonRunCards.Plain);
            register(48633, "GILA_BOSS_45p", card => PassiveTrigger(card, TriggerType.DRAW, TriggerSource.ALL,
                new CustomTask((game, controller, source, target, stack) => {
                    if (target != null) new DamageTask(1, EntityType.TARGET).Process(game, controller, source, target.Controller.Hero, stack);
                })));

            // Vitus the Exiled. Monstrous Aura (passive): Your minions have +1/+1.
            register(48730, "GILA_BOSS_46h", DungeonRunCards.Plain);
            register(48729, "GILA_BOSS_46p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Aura = new Aura(AuraType.BOARD, "GILA_BOSS_46e") };
                DungeonRunCards.Plain(card);
            });
            register(48728, "GILA_BOSS_46e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Shudderwock. Frumiousity (passive): All Battlecries trigger twice (both players, as written).
            register(48738, "GILA_BOSS_47h", DungeonRunCards.Plain);
            register(48736, "GILA_BOSS_47p", card => PassiveAura(card, AuraType.CONTROLLERS, GameTag.EXTRA_BATTLECRIES_BASE));

            // Infinite Toki. Chronoacceleration (2): Give a friendly minion Mega-Windfury. At the end of the turn, it dies (as
            // Power Overwhelming).
            register(48766, "GILA_BOSS_48h", DungeonRunCards.Plain);
            register(48763, "GILA_BOSS_48p", card => Targeted(card, new AddEnchantmentTask("GILA_BOSS_48e", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            register(48765, "GILA_BOSS_48e", card => {
                card.Power = new Power {
                    Enchant = new Enchant(Effects.Windfury, new Effect(GameTag.MEGA_WINDFURY, EffectOperator.SET, 1)),
                    Trigger = new Trigger(TriggerType.TURN_END) { EitherTurn = true, SingleTask = new DestroyTask(EntityType.TARGET) }
                };
                DungeonRunCards.Plain(card);
            });

            // Garrow, the Rancorous. Death and Taxes (1): Deal 1 damage to your opponent for each minion they control.
            register(48868, "GILA_BOSS_51h", DungeonRunCards.Plain);
            register(48869, "GILA_BOSS_51p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    int count = controller.Opponent.BoardZone.CountInteractable();
                    if (count > 0) new DamageTask(count, EntityType.OP_HERO).Process(game, controller, source, null, stack);
                }));
            });

            // Crooked Pete. Soot Up (1): Give a friendly minion Stealth until your next turn. (His Beastly Pete form is not here.)
            register(48875, "GILA_BOSS_52h", DungeonRunCards.Plain);
            register(48873, "GILA_BOSS_52p", card => Targeted(card, new AddEnchantmentTask("GILA_BOSS_52e2", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            register(49503, "GILA_BOSS_52e2", card => {
                card.Power = Power.OneTurnStealthEnchantmentPower;
                DungeonRunCards.Plain(card);
            });

            // Cragtorr. One with the Trees (2): Reduce the Cost of minions in your hand by (1).
            register(48934, "GILA_BOSS_54h", DungeonRunCards.Plain);
            register(48935, "GILA_BOSS_54p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Any(p => p is Minion);
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.HAND), new FilterStackTask(SelfCondition.IsMinion),
                    new AddEnchantmentTask("GILA_BOSS_54e", EntityType.STACK)));
            });
            register(49030, "GILA_BOSS_54e", card => Enchantment(card, Effects.ReduceCost(1)));

            // Azalina Soulthief. Unfinished Business (2): Summon three 1/1 Wisps.
            register(48936, "GILA_BOSS_55h", DungeonRunCards.Plain);
            register(48939, "GILA_BOSS_55p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new SummonTask("GILA_BOSS_55t", 3));
            });
            register(48937, "GILA_BOSS_55t", DungeonRunCards.Plain);

            // Face Collector. A New Face (0): Transform a minion into a random one that costs (2) more.
            register(48940, "GILA_BOSS_56h", DungeonRunCards.Plain);
            register(48941, "GILA_BOSS_56p", card => Targeted(card, new TransformMinionTask(EntityType.TARGET, 2), PlayReq.REQ_MINION_TARGET));

            // Raeth Ghostsong. Desecrate (1): Deal 1 damage to all minions. If any die, refresh this.
            register(48942, "GILA_BOSS_57h", DungeonRunCards.Plain);
            register(48943, "GILA_BOSS_57p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    new DamageTask(1, EntityType.ALLMINIONS, true).Process(game, controller, source, null, stack);
                    if (BossHelpers.AllInteractable(controller).Any(m => m.ToBeDestroyed || m.Health <= 0))
                        source[GameTag.TAG_SCRIPT_DATA_NUM_1] = 1;
                }));
                // The refresh: the use exhausts the power after its task, so the Inspire step readies it again. An active
                // power's trigger stands only when marked.
                Actions.BossRules.MarkStandingTrigger(card);
                card.Power.Trigger = new Trigger(TriggerType.INSPIRE) {
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (source[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0) return;
                        source[GameTag.TAG_SCRIPT_DATA_NUM_1] = 0;
                        ((IPlayable)source).IsExhausted = false;
                    })
                };
            });

            // Lord Godfrey. Pistol Barrage (1): Deal 2 damage to a minion and the minions next to it.
            register(48947, "GILA_BOSS_59h", DungeonRunCards.Plain);
            register(48948, "GILA_BOSS_59p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                var hit = new List<Minion> { minion };
                hit.AddRange(minion.GetAdjacentMinions());
                foreach (var m in hit)
                    new DamageTask(2, EntityType.TARGET, true).Process(game, controller, source, m, stack);
            }), PlayReq.REQ_MINION_TARGET));

            // Captain Shivers. Plunder (0): Draw a weapon from your deck.
            register(48951, "GILA_BOSS_60h", DungeonRunCards.Plain);
            register(48952, "GILA_BOSS_60p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.DeckZone.Any(p => p is Weapon);
                Untargeted(card, ComplexTask.DrawFromDeck(1, SelfCondition.IsWeapon));
            });

            // Hagatha the Witch (final boss). Bewitch is GIL_504h, already implemented (Witchwood); the hero is plain.
            register(48954, "GILA_BOSS_61h", DungeonRunCards.Plain);

            // Gustave, the Gutripper. Cull the Meek (1): Destroy a minion with the lowest Attack (a random one of the tied).
            register(48995, "GILA_BOSS_62h", DungeonRunCards.Plain);
            register(48999, "GILA_BOSS_62p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    BossHelpers.Lowest(game, BossHelpers.AllInteractable(controller), m => m.AttackDamage)?.Destroy()));
            });

            // Sephira Dusktalon. Tangled Wrath (passive): Whenever your opponent casts a spell, draw a spell from your deck.
            register(48996, "GILA_BOSS_63h", DungeonRunCards.Plain);
            register(49000, "GILA_BOSS_63p", card => PassiveTrigger(card, TriggerType.CAST_SPELL, TriggerSource.ENEMY,
                ComplexTask.DrawFromDeck(1, SelfCondition.IsSpell)));

            // Winslow Tobtock. Hypnotize (2): Each player shuffles their hand into their deck and draws that many cards.
            register(48997, "GILA_BOSS_64h", DungeonRunCards.Plain);
            // Each hand goes back as one shuffle operation through MoveToDeck, Plot Twist's helper: the cards lose their
            // hand buffs, and a card that finds the deck full goes to the graveyard instead of out of every zone.
            register(49001, "GILA_BOSS_64p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                foreach (bool opponent in new[] { false, true })
                {
                    var side = opponent ? controller.Opponent : controller;
                    int count = side.HandZone.Count;
                    new MoveToDeck(opponent ? EntityType.OP_HAND : EntityType.HAND, opponent).Process(game, controller, source, null, stack);
                    for (int i = 0; i < count; i++) Actions.Generic.Draw(side);
                }
            })));

            // Gobbles. Starving (passive): Whenever a friendly Beast dies, draw a card.
            register(48998, "GILA_BOSS_65h", DungeonRunCards.Plain);
            register(49002, "GILA_BOSS_65p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.MINIONS, Condition = SelfCondition.IsRace(Race.BEAST), SingleTask = new DrawTask() } };
                DungeonRunCards.Plain(card);
            });

            // The Mute. . . . (1): Silence a minion.
            register(49210, "GILA_BOSS_66h", DungeonRunCards.Plain);
            register(49209, "GILA_BOSS_66p", card => Targeted(card, new SilenceTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET));

            // Plaguemaster Rancel. Poison Flask (2): Deal 2 damage to a minion. If it survives, give it Poisonous.
            register(49682, "GILA_BOSS_68h", DungeonRunCards.Plain);
            register(49683, "GILA_BOSS_68p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                new DamageTask(2, EntityType.TARGET, true).Process(game, controller, source, minion, stack);
                if (!minion.ToBeDestroyed && minion.Health > 0)
                    new AddEnchantmentTask("GILA_BOSS_68e", EntityType.TARGET).Process(game, controller, source, minion, stack);
            }), PlayReq.REQ_MINION_TARGET));
            register(49685, "GILA_BOSS_68e", card => Enchantment(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));

            // Second pass (remix.9): the bosses the first pass left out for want of a helper.

            // Gnomenapper. Nab (2): Put an enemy minion into a sack: it turns into a Stuffed Sack (1/3, Deathrattle: Return
            // your stolen minion!; remix 8.68, the user: the printed 0/3 can never be sent to die, so it locked the board) on its owner's board. The sack keeps the minion's card (TAG_SCRIPT_DATA_NUM_1, its dbf id)
            // and summons a fresh copy of it for its owner when it dies.
            register(48196, "GILA_BOSS_26h", DungeonRunCards.Plain);
            register(48194, "GILA_BOSS_26p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion) || minion.Card.Id == "GILA_BOSS_26t") return;
                var owner = minion.Controller;
                int stolen = minion.Card.AssetId, position = minion.ZonePosition;
                if (Actions.Generic.TransformBlock(owner, Cards.FromId("GILA_BOSS_26t"), minion)
                    && owner.BoardZone[position] is Minion sack && sack.Card.Id == "GILA_BOSS_26t") // untouchable-ok: the slot TransformBlock just filled
                {
                    sack[GameTag.TAG_SCRIPT_DATA_NUM_1] = stolen;
                    sack.AttackDamage = 1;
                }
            }), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            register(48188, "GILA_BOSS_26t", card => {
                card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    int stolen = (source as IPlayable)?[GameTag.TAG_SCRIPT_DATA_NUM_1] ?? 0;
                    var back = stolen > 0 ? Cards.FromAssetId(stolen) : null;
                    if (back != null && back.Type == CardType.MINION && !controller.BoardZone.IsFull)
                        new SummonTask(SummonSide.DEATHRATTLE, back).Process(game, controller, source, null, stack);
                }) };
                DungeonRunCards.Plain(card);
            });

            // Brushwood Centurion. Survival of the Fittest (3): All minions attack random enemy minions. In random order (#551),
            // each minion still standing with Attack attacks a random enemy minion still standing.
            register(48600, "GILA_BOSS_41h", DungeonRunCards.Plain);
            register(48597, "GILA_BOSS_41p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable(m => true) && c.Opponent.BoardZone.AnyInteractable(m => true);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    foreach (var attacker in BossHelpers.AllInteractable(controller).OrderBy(m => m.OrderOfPlay).ToArray().Shuffle(game.Random))
                    {
                        if (!BossHelpers.Standing(attacker) || attacker.AttackDamage <= 0) continue;
                        var defender = BossHelpers.RandomOf(game, attacker.Controller.Opponent.BoardZone.Interactable.Where(BossHelpers.Standing));
                        if (defender != null) BossHelpers.ForcedAttack(attacker, defender);
                    }
                }));
            });

            // Gravekeeper Damph. Grave Mistake (3): Trigger all minions' Deathrattles twice (both sides, in order of play).
            register(48611, "GILA_BOSS_43h", DungeonRunCards.Plain);
            register(48610, "GILA_BOSS_43p", card => {
                card.PlayAvailabilityPredicate = (c, _) => BossHelpers.AllInteractable(c).Any(m => m.HasDeathrattle);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minions = BossHelpers.AllInteractable(controller).Where(m => m.HasDeathrattle).OrderBy(m => m.OrderOfPlay).ToList();
                    foreach (var minion in minions)
                        for (int i = 0; i < 2; i++)
                            new ActivateDeathrattleTask(EntityType.TARGET).Process(game, minion.Controller, minion, minion, stack);
                }));
            });

            // Glinda Crowskin. False Heart (passive): While you control a minion, your hero is Immune (No-Face's aura).
            register(48785, "GILA_BOSS_49h", DungeonRunCards.Plain);
            register(48791, "GILA_BOSS_49p", card => BossHelpers.PassiveAura(card, new Aura(AuraType.HERO, Effects.Immune) {
                Restless = true, Condition = new SelfCondition(p => p.Controller.BoardZone.CountExceptUntouchables > 0) }));

            // The Whisperer. Echoes of the Witchwood (passive): All spells have Echo (in both hands).
            register(48814, "GILA_BOSS_50h", DungeonRunCards.Plain);
            register(48813, "GILA_BOSS_50p", card => BossHelpers.PassiveAura(card, new Aura(AuraType.HANDS,
                new Effect(GameTag.ECHO, EffectOperator.SET, 1)) { Condition = SelfCondition.IsSpell }));

            // Grum. Terrify (4): Shuffle a minion into its owner's deck. It costs (4) less. The minion goes back as a fresh
            // card (as Recycle) and the cost enchantment stays on it in the deck.
            register(48945, "GILA_BOSS_58h", DungeonRunCards.Plain);
            register(48946, "GILA_BOSS_58p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (!(target is Minion minion)) return;
                if (Actions.Generic.ReturnToDeckFromBoard(source, minion))
                    Actions.Generic.AddEnchantmentBlock(game, Cards.FromId("GILA_BOSS_58e"), (IPlayable)source, minion);
            }), PlayReq.REQ_MINION_TARGET));
            register(50620, "GILA_BOSS_58e", card => Enchantment(card, Effects.ReduceCost(4)));

            // Ratcatcher Hannigul. Cannibalism (passive): Whenever a minion dies, give the adjacent minions +1 Attack. The
            // trigger runs in the death step itself (FastExecution), while the dying minion still holds its place, so its
            // neighbours are the ones beside it; a neighbour that dies in the same step gets nothing.
            register(49353, "GILA_BOSS_67h", DungeonRunCards.Plain);
            register(49352, "GILA_BOSS_67p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.DEATH) {
                    TriggerSource = TriggerSource.ALL_MINIONS, FastExecution = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (!(target is Minion dead)) return;
                        foreach (var neighbour in BossHelpers.Neighbours(dead).Where(BossHelpers.Standing))
                            Actions.Generic.AddEnchantmentBlock(game, Cards.FromId("GILA_BOSS_67e"), (IPlayable)source, neighbour);
                    }) } };
                DungeonRunCards.Plain(card);
            });
            register(49351, "GILA_BOSS_67e", card => Enchantment(card, Effects.Attack_N(1)));
        }

        // Deal damage to the target; if it dies, restore Health to the hero.
        internal static ISimpleTask KillThenHeal(int damage, int heal) => new CustomTask((game, controller, source, target, stack) => {
            if (!(target is Minion minion)) return;
            new DamageTask(damage, EntityType.TARGET, true).Process(game, controller, source, minion, stack);
            if (minion.ToBeDestroyed || minion.Health <= 0) new HealTask(heal, EntityType.HERO).Process(game, controller, source, null, stack);
        });

        private static void Untargeted(Card card, ISimpleTask task) => BossHelpers.Untargeted(card, task);
        private static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements) => BossHelpers.Targeted(card, task, requirements);
        private static void PassiveAura(Card card, AuraType type, GameTag tag) => BossHelpers.PassiveAura(card, type, tag);
        private static void PassiveTrigger(Card card, TriggerType type, TriggerSource source, ISimpleTask task) => BossHelpers.PassiveTrigger(card, type, source, task);
        private static void Enchantment(Card card, params IEffect[] effects) => BossHelpers.Enchantment(card, effects);
    }

    // Shared by the remix.9 boss modules (Monster Hunt, Tombs of Terror): the hero power shapes of the Dungeon Run ones.
    internal static class BossHelpers
    {
        /// <summary>"... with 1 Health" for a minion that comes back (Minion.SummonedWith): on the board it returns to, auras
        /// there included, as damage, so a heal brings the rest back.</summary>
        internal static void OneHealth(Minion minion)
        {
            minion.Game.AuraUpdate();
            if (minion.Health > 1) minion.Damage += minion.Health - 1;
        }

        internal static IEnumerable<Minion> AllInteractable(Controller controller) =>
            controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable);

        // remix 8.42: a character picked at random is the effect's selected target, so a hit on it from a boss power's or a
        // treasure's TRIGGER publishes its TARGET (RemixKit.Pick does the same for the card sets).
        internal static T RandomOf<T>(Game game, IEnumerable<T> items) where T : class
        {
            var list = items.ToList();
            var one = list.Count == 0 ? null : list[DungeonRunCards.Pick(game, list.Count)];
            if (one is ICharacter picked && game.History) game.PowerHistory.SelectResolvedTarget(picked);
            return one;
        }

        // The minion with the least of `value` (a random one of the tied), or null.
        internal static Minion Lowest(Game game, IEnumerable<Minion> minions, Func<Minion, int> value)
        {
            var list = minions.Where(m => !m.ToBeDestroyed).ToList();
            if (list.Count == 0) return null;
            int least = list.Min(value);
            return RandomOf(game, list.Where(m => value(m) == least));
        }

        internal static void Untargeted(Card card, ISimpleTask task)
        {
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }

        internal static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements)
        {
            var reqs = new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } };
            foreach (var req in requirements)
                reqs[req] = req == PlayReq.REQ_NUM_MINION_SLOTS ? 1 : 0;
            card.SetPlayRequirements(reqs);
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }

        internal static void PassiveAura(Card card, AuraType type, GameTag tag)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power { Aura = new Aura(type, new Effect(tag, EffectOperator.SET, 1)) };
            DungeonRunCards.Plain(card);
        }

        internal static void PassiveAura(Card card, Aura aura)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power { Aura = aura };
            DungeonRunCards.Plain(card);
        }

        // On the board, not dying, not Untouchable.
        internal static bool Standing(Minion minion) =>
            minion.Zone == minion.Controller.BoardZone && !minion.ToBeDestroyed && !minion.Untouchable && minion.Health > 0;

        // The minions beside this one on its board (left, then right). It must still be on the board.
        internal static IEnumerable<Minion> Neighbours(Minion minion)
        {
            // untouchable-ok: adjacency is by slot; an Untouchable neighbour is skipped below.
            var board = minion.Controller.BoardZone;
            if (minion.Zone != board) yield break;
            int pos = minion.ZonePosition;
            if (pos > 0 && board[pos - 1] is Minion left && !left.Untouchable) yield return left;
            if (pos + 1 < board.Count && board[pos + 1] is Minion right && !right.Untouchable) yield return right;
        }

        // A forced attack (no attack cost, no Taunt or exhaustion check), as AttackTask does: the attack does not count as
        // the player's option.
        internal static void ForcedAttack(ICharacter attacker, ICharacter defender)
        {
            if (attacker.IsDead || defender.IsDead) return; // dead (0 Health) but not yet removed: no attack
            var game = attacker.Game;
            var saved = game.CurrentEventData;
            Actions.Generic.AttackBlock.Invoke(attacker.Controller, attacker, defender, true, false);
            attacker.Controller.NumOptionsPlayedThisTurn--;
            game.CurrentEventData = saved;
        }

        internal static void PassiveTrigger(Card card, TriggerType type, TriggerSource source, ISimpleTask task)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power { Trigger = new Trigger(type) { TriggerSource = source, SingleTask = task } };
            DungeonRunCards.Plain(card);
        }

        internal static void Enchantment(Card card, params IEffect[] effects)
        {
            card.Power = new Power { Enchant = new Enchant(effects) };
            DungeonRunCards.Plain(card);
        }
    }
}
