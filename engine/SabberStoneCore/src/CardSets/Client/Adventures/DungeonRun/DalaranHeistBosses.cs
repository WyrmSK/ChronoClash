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
    // Dalaran Heist bosses (https://hearthstone.wiki.gg/wiki/Dalaran_Heist), drawn by the SoloStone remix run next to the
    // Dungeon Run ones (remix/bosses/dalaran.md lists which are here and why the others are not). Each hero is plain; the
    // hero power, its tokens and its enchantments follow the text of the card (the facts file), normal mode. Costs, Health
    // and keywords come from the facts tags.
    internal static class DalaranHeistBosses
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Chomper. Chomp (2): Lifesteal. Deal 1 damage to a minion (Lifesteal is the power's own tag).
            register(53750, "DALA_BOSS_01h", DungeonRunCards.Plain);
            register(53751, "DALA_BOSS_01p", card => Targeted(card, new DamageTask(1, EntityType.TARGET), PlayReq.REQ_MINION_TARGET));

            // Awilo, Cooking Trainer. The Feast (passive): After you cast a spell, restore 3 Health to your hero.
            register(53779, "DALA_BOSS_02h", DungeonRunCards.Plain);
            register(53781, "DALA_BOSS_02p", card => PassiveTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new HealTask(3, EntityType.HERO)));

            // Dazzik "Hellscream". "Armor Up" (2): Gain 2 Armor.
            register(53636, "DALA_BOSS_06h", DungeonRunCards.Plain);
            register(53640, "DALA_BOSS_06p", card => Untargeted(card, new ArmorTask(2)));

            // Applebough. Apple Toss (2): Deal 1 damage to the lowest Health enemy. If it dies, repeat this.
            register(53309, "DALA_BOSS_08h", DungeonRunCards.Plain);
            register(53308, "DALA_BOSS_08p", card => Untargeted(card, AppleToss()));

            // Mo Eniwhiskers. Street Smarts (passive): Whenever you play a Coin, draw a card.
            register(53483, "DALA_BOSS_10h", DungeonRunCards.Plain);
            register(53484, "DALA_BOSS_10p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.CAST_SPELL) {
                    TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.Name == "The Coin"),
                    SingleTask = new DrawTask() } };
                DungeonRunCards.Plain(card);
            });

            // Noz Timbertail. Backstabber (passive): Whenever a Stealthed minion is summoned (either side), give it +1 Attack.
            register(53714, "DALA_BOSS_11h", DungeonRunCards.Plain);
            register(53716, "DALA_BOSS_11p", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.SUMMON) {
                    TriggerSource = TriggerSource.ALL_MINIONS,
                    Condition = new SelfCondition(p => p is Minion m && m.HasStealth),
                    SingleTask = new AddEnchantmentTask("DALA_BOSS_11e", EntityType.TARGET) } };
                DungeonRunCards.Plain(card);
            });
            register(53720, "DALA_BOSS_11e", card => Enchantment(card, Effects.Attack_N(1)));

            // Cravitz Lorent. Forbidden Love (2): Destroy a random minion for each player.
            register(53783, "DALA_BOSS_12h", DungeonRunCards.Plain);
            register(53784, "DALA_BOSS_12p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable() || c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    foreach (var side in new[] { controller, controller.Opponent })
                    {
                        var minion = RandomOf(game, side.BoardZone.Interactable.Where(m => !m.ToBeDestroyed));
                        minion?.Destroy();
                    }
                }));
            });

            // Albin Eastoft. Slice and Dice (2): Deal 1-3 damage to three random minions (three different ones, each its own
            // roll).
            register(53734, "DALA_BOSS_13h", DungeonRunCards.Plain);
            register(53735, "DALA_BOSS_13p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable() || c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minions = AllInteractable(controller).ToList();
                    for (int i = 0; i < 3 && minions.Count > 0; i++)
                    {
                        var minion = minions[DungeonRunCards.Pick(game, minions.Count)];
                        minions.Remove(minion);
                        new DamageTask(1, 2, EntityType.TARGET, true).Process(game, controller, source, minion, stack);
                    }
                }));
            });

            // Moon Priestess Nici. Blessing of Elune (passive): All healing is doubled (both players, as written).
            register(53567, "DALA_BOSS_15h", DungeonRunCards.Plain);
            register(54099, "DALA_BOSS_15p", card => PassiveAura(card, AuraType.CONTROLLERS, GameTag.ALL_HEALING_DOUBLE));

            // Tala Stonerage. Twin Paths (passive): Your Choose One cards and powers have both effects combined (as Fandral).
            register(53571, "DALA_BOSS_17h", DungeonRunCards.Plain);
            register(54101, "DALA_BOSS_17p", card => PassiveAura(card, AuraType.CONTROLLER, GameTag.CHOOSE_BOTH));

            // Disidra Stormglory. Totemic Summons (2): Summon ANY random Totem: the collectible ones and the four basic
            // Totems.
            register(53528, "DALA_BOSS_18h", DungeonRunCards.Plain);
            register(53665, "DALA_BOSS_18p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var totems = Totems();
                    if (totems.Count == 0) return;
                    new SummonTask(SummonSide.DEFAULT, totems[DungeonRunCards.Pick(game, totems.Count)])
                        .Process(game, controller, source, null, stack);
                }));
            });

            // Linzi Redgrin. Lil' Eviscerate (1): Deal 1 damage. Combo: 2 instead.
            register(53776, "DALA_BOSS_19h", DungeonRunCards.Plain);
            register(53777, "DALA_BOSS_19p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) =>
                new DamageTask(controller.IsComboActive ? 2 : 1, EntityType.TARGET).Process(game, controller, source, target, stack))));

            // Bookmaster Bae Chao. Shhh! (3): Silence ALL minions.
            register(53538, "DALA_BOSS_22h", DungeonRunCards.Plain);
            register(53539, "DALA_BOSS_22p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.BoardZone.AnyInteractable() || c.Opponent.BoardZone.AnyInteractable();
                Untargeted(card, new SilenceTask(EntityType.ALLMINIONS));
            });

            // Sharky McFin. Sharkbite (2): Destroy a random damaged minion.
            register(53673, "DALA_BOSS_23h", DungeonRunCards.Plain);
            register(53674, "DALA_BOSS_23p", card => {
                card.PlayAvailabilityPredicate = (c, _) => AllInteractable(c).Any(m => m.Damage > 0);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    RandomOf(game, AllInteractable(controller).Where(m => m.Damage > 0 && !m.ToBeDestroyed))?.Destroy()));
            });

            // Rasil Fireborne. Masterpiece! (0): Spend all your Mana. Summon a random minion that costs that much (as Forbidden
            // Shaping).
            register(53599, "DALA_BOSS_27h", DungeonRunCards.Plain);
            register(53600, "DALA_BOSS_27p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, ComplexTask.SpendAllManaTask(ComplexTask.SummonRandomMinionNumberTag(GameTag.COST)));
            });

            // Gold Elemental. Made of Coins (passive): Whenever you take damage, add a Coin to your hand.
            register(53564, "DALA_BOSS_33h", DungeonRunCards.Plain);
            register(53565, "DALA_BOSS_33p", card => PassiveTrigger(card, TriggerType.TAKE_DAMAGE, TriggerSource.HERO,
                new AddCardTo("GAME_005", EntityType.HAND)));

            // Soothsayer Zoie. Healing Hands (passive): At the start of your turn, restore 2 Health to all friendly minions.
            register(53622, "DALA_BOSS_35h", DungeonRunCards.Plain);
            register(53623, "DALA_BOSS_35p", card => PassiveTrigger(card, TriggerType.TURN_START, TriggerSource.FRIENDLY,
                new HealTask(2, EntityType.MINIONS)));

            // Ol' Toomba. Tales of Fortune (1): Shuffle a random old Treasure (the Dungeon Run active treasures) into your deck.
            register(53810, "DALA_BOSS_37h", DungeonRunCards.Plain);
            register(53811, "DALA_BOSS_37p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                var treasures = DungeonRunCards.ActiveTreasures.Select(Cards.FromId).Where(c => c != null && c.Implemented).ToList();
                if (treasures.Count == 0) return;
                new AddCardTo(treasures[DungeonRunCards.Pick(game, treasures.Count)], EntityType.DECK)
                    .Process(game, controller, source, null, stack);
            })));

            // Tipsi Wobblerune. Portal Party (1): Add a random Portal to your hand (the collectible Portals; the Party Portal
            // token is not implemented).
            register(53815, "DALA_BOSS_38h", DungeonRunCards.Plain);
            register(53816, "DALA_BOSS_38p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var portals = Portals.Select(Cards.FromId).Where(c => c != null && c.Implemented).ToList();
                    if (portals.Count == 0) return;
                    new AddCardTo(portals[DungeonRunCards.Pick(game, portals.Count)], EntityType.HAND)
                        .Process(game, controller, source, null, stack);
                }));
            });

            // Aki the Brilliant. For The Light! (2): Give all minions in your hand +1/+1.
            register(53817, "DALA_BOSS_39h", DungeonRunCards.Plain);
            register(53818, "DALA_BOSS_39p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Any(p => p is Minion);
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new AddEnchantmentTask("DALA_BOSS_39e", EntityType.STACK)));
            });
            register(53819, "DALA_BOSS_39e", card => Enchantment(card, Effects.AttackHealth_N(1)));

            // Ungan Oddkind. Summon Companion (2): Summon a random Animal Companion (Misha, Leokk or Huffer).
            register(53870, "DALA_BOSS_41h", DungeonRunCards.Plain);
            register(53871, "DALA_BOSS_41p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    new SummonTask(Companions[DungeonRunCards.Pick(game, Companions.Length)]).Process(game, controller, source, null, stack)));
            });

            // P.O.G.O. Pogoshuffle (1): Choose a minion. Shuffle 3 copies of it into your deck.
            register(53903, "DALA_BOSS_42h", DungeonRunCards.Plain);
            register(53904, "DALA_BOSS_42p", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (target == null) return;
                new AddCardTo(target.Card, EntityType.DECK, 3).Process(game, controller, source, null, stack);
            }), PlayReq.REQ_MINION_TARGET));

            // Erekem. Dark Tidings (1): Reveal a minion from your deck. Give it +2/+2 and put it on top.
            register(54303, "DALA_BOSS_44h", DungeonRunCards.Plain);
            register(54304, "DALA_BOSS_44p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.DeckZone.Any(p => p is Minion);
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var minion = RandomOf(game, controller.DeckZone.Where(p => p is Minion));
                    if (minion == null) return;
                    SabberStoneCore.Actions.Generic.RevealCardBlock((IPlayable)source, minion);
                    controller.DeckZone.Remove(minion);
                    controller.DeckZone.Add(minion);
                    new AddEnchantmentTask("DALA_BOSS_44e", EntityType.TARGET).Process(game, controller, source, minion, stack);
                }));
            });
            register(54305, "DALA_BOSS_44e", card => Enchantment(card, Effects.AttackHealth_N(2)));

            // Moragg. Ray of Suffering (3): Deal @ damage to the enemy hero (1 at first, per the power's script tag; +1 each
            // use).
            register(54293, "DALA_BOSS_45h", DungeonRunCards.Plain);
            register(54294, "DALA_BOSS_45p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                int amount = Math.Max(1, source[GameTag.TAG_SCRIPT_DATA_NUM_1]);
                new DamageTask(amount, EntityType.OP_HERO).Process(game, controller, source, null, stack);
                source[GameTag.TAG_SCRIPT_DATA_NUM_1] = amount + 1;
            })));

            // Ichoron. Protective Bubble (1): Give a friendly minion Divine Shield.
            register(53604, "DALA_BOSS_46h", DungeonRunCards.Plain);
            register(53605, "DALA_BOSS_46p", card => Targeted(card, ComplexTask.DivineShield(EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Lavanthor. Lava Belch (2): Summon a 0/3 Molten Rock (Taunt, per its tags): At the end of your turn, deal 1 damage
            // to all characters.
            register(53597, "DALA_BOSS_47h", DungeonRunCards.Plain);
            register(53598, "DALA_BOSS_47p", card => Summoner(card, "DALA_BOSS_47t"));
            register(54295, "DALA_BOSS_47t", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_END) {
                    SingleTask = new DamageTask(1, EntityType.ALL) } };
                DungeonRunCards.Plain(card);
            });

            // Cyanigosa. Uncontrollable Energy (passive): After you cast a spell, deal 1 damage to all enemies.
            register(53592, "DALA_BOSS_49h", DungeonRunCards.Plain);
            register(53593, "DALA_BOSS_49p", card => PassiveTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new DamageTask(1, EntityType.ENEMIES, true)));

            // Nozari. Sand Breath (2): Deal 2 damage to a random enemy.
            register(54299, "DALA_BOSS_50h", DungeonRunCards.Plain);
            register(54300, "DALA_BOSS_50p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).ToList();
                var enemy = enemies[DungeonRunCards.Pick(game, enemies.Count)];
                new DamageTask(2, EntityType.TARGET, true).Process(game, controller, source, (IPlayable)enemy, stack);
            })));

            // Millificent Manastorm. Tinker (2): Summon a 0/4 Squirrel Bomb (Taunt, per its tags): At the start of your turn,
            // destroy this and deal 2 damage to all enemies.
            register(54306, "DALA_BOSS_51h", DungeonRunCards.Plain);
            register(54307, "DALA_BOSS_51p", card => Summoner(card, "DALA_BOSS_51t"));
            register(54308, "DALA_BOSS_51t", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    SingleTask = ComplexTask.Create(new DestroyTask(EntityType.SOURCE), new DamageTask(2, EntityType.ENEMIES)) } };
                DungeonRunCards.Plain(card);
            });

            // Lieutenant Sinclari. Hold the Gates! (2): Give a minion +2 Health and Taunt.
            register(54334, "DALA_BOSS_52h", DungeonRunCards.Plain);
            register(54335, "DALA_BOSS_52p", card => Targeted(card, new AddEnchantmentTask("DALA_BOSS_52e", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET));
            register(54435, "DALA_BOSS_52e", card => Enchantment(card, Effects.Health_N(2), Effects.TauntEff));

            // Dancin' Deryl. Boogie Woogie (3): Give a friendly minion "Deathrattle: Resummon this minion with 1 Health." (remix 9.2,
            // the user: it came back whole, twice on the same turn. 1 Health on the board it returns to, whatever its auras give it.)
            register(53556, "DALA_BOSS_53h", DungeonRunCards.Plain);
            register(53557, "DALA_BOSS_53p", card => Targeted(card, new AddEnchantmentTask("DALA_BOSS_53e", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            // The Heroic one is the Demon Hunter's training power (remix 9.12), the same for (3); the client shows it as Illidari Rebirth
            // (NativePowerDress). The boss has the normal one.
            register(56032, "DALA_BOSS_53px", card => {
                card.SetPrintedCost(3);
                Targeted(card, new AddEnchantmentTask("DALA_BOSS_53e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
            });
            register(53621, "DALA_BOSS_53e", card => {
                card.Power = new Power { DeathrattleTask = new CustomTask((game, controller, source, target, stack) => {
                    if (!(source is Minion dead) || controller.BoardZone.IsFull) return;
                    Actions.Generic.Copy(controller, source, dead, Zone.PLAY, true, copy => ((Minion)copy).SummonedWith = BossHelpers.OneHealth);
                }) };
                DungeonRunCards.Plain(card);
            });

            // Captain Hannigan. Raise the Alarm (2): Summon a 1/4 Kirin Tor Guard: Has +1 Attack for each other friendly Kirin
            // Tor Guard.
            register(54338, "DALA_BOSS_55h", DungeonRunCards.Plain);
            register(54339, "DALA_BOSS_55p", card => Summoner(card, "DALA_503"));
            register(54399, "DALA_503", card => {
                card.Power = new Power { Aura = new AdaptiveEffect(GameTag.ATK, EffectOperator.ADD, p =>
                    p.Controller.BoardZone.CountInteractable(m => m != p && m.Card.Id == "DALA_503")) };
                DungeonRunCards.Plain(card);
            });

            // Sael'orn. Web Grab (2): Your opponent summons a minion from their hand (as Dirty Rat).
            register(54350, "DALA_BOSS_61h", DungeonRunCards.Plain);
            register(54351, "DALA_BOSS_61p", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.Opponent.BoardZone.IsFull && c.Opponent.HandZone.Any(p => p is Minion);
                Untargeted(card, ComplexTask.Create(
                    new IncludeTask(EntityType.OP_HAND),
                    new FilterStackTask(SelfCondition.IsMinion),
                    new RandomTask(1, EntityType.STACK),
                    new RemoveFromHand(EntityType.STACK),
                    new SummonOpTask()));
            });

            // Dagg Cruelmight. Bully (1): Deal 2 damage to a damaged minion.
            register(54354, "DALA_BOSS_63h", DungeonRunCards.Plain);
            register(54355, "DALA_BOSS_63p", card => Targeted(card, new DamageTask(2, EntityType.TARGET, true),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_DAMAGED_TARGET));

            // Banker Biggs. Invest! (2): Return a friendly minion to your hand. Give it +4/+4.
            register(54356, "DALA_BOSS_64h", DungeonRunCards.Plain);
            register(54357, "DALA_BOSS_64p", card => Targeted(card, ComplexTask.Create(
                new ReturnHandTask(EntityType.TARGET),
                new AddEnchantmentTask("DALA_BOSS_64e", EntityType.TARGET)),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            register(54366, "DALA_BOSS_64e", card => Enchantment(card, Effects.AttackHealth_N(4)));

            // Lilayell Suntear. Mini Portal (passive): After you cast a spell, summon a random 1-Cost minion.
            register(54439, "DALA_BOSS_68h", DungeonRunCards.Plain);
            register(54440, "DALA_BOSS_68p", card => PassiveTrigger(card, TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
                new CustomTask((game, controller, source, target, stack) => SummonRandomOfCost(game, controller, source, 1, stack))));

            // Archmage Kalec. Dragonwrath (2): Give your Hero Spell Damage +1 (it stays; the power counts it for its text).
            register(54362, "DALA_BOSS_69h", DungeonRunCards.Plain);
            register(54363, "DALA_BOSS_69p", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                controller.Hero[GameTag.SPELLPOWER] = controller.Hero[GameTag.SPELLPOWER] + 1;
                source[GameTag.TAG_SCRIPT_DATA_NUM_1] = controller.Hero[GameTag.SPELLPOWER];
            })));

            // Sky Captain Smiggs. Bombardment (2): Deal 2 damage to all minions. Takes 2 turns to reload: after a shot, his
            // next two turns are reloading and it fires again on the third.
            register(54364, "DALA_BOSS_70h", DungeonRunCards.Plain);
            register(54365, "DALA_BOSS_70p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.Hero.HeroPower[GameTag.TAG_SCRIPT_DATA_NUM_2] <= c.Game.Turn;
                Untargeted(card, ComplexTask.Create(
                    new DamageTask(2, EntityType.ALLMINIONS, true),
                    new CustomTask((game, controller, source, target, stack) =>
                        source[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn + 6)));
            });

            // Anarii Duskgrove. Summon Protectors (2): Summon a 2/2 Treant with Taunt.
            register(54441, "DALA_BOSS_71h", DungeonRunCards.Plain);
            register(54442, "DALA_BOSS_71p", card => Summoner(card, "EX1_573t"));

            // Hesutu Stonewind. Earthmother's Rage (2): Give a friendly minion Windfury.
            register(54445, "DALA_BOSS_73h", DungeonRunCards.Plain);
            register(54446, "DALA_BOSS_73p", card => Targeted(card, new AddEnchantmentTask("DALA_BOSS_73e", EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));
            register(57053, "DALA_BOSS_73e", card => Enchantment(card, Effects.Windfury));

            // Kara Stamper. Soul Weave (1): Discard a random card. Summon a random minion of the same Cost.
            register(54447, "DALA_BOSS_74h", DungeonRunCards.Plain);
            register(54448, "DALA_BOSS_74p", card => {
                card.PlayAvailabilityPredicate = (c, _) => c.HandZone.Count > 0 && !c.BoardZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var discarded = RandomOf(game, controller.HandZone);
                    if (discarded == null) return;
                    int cost = discarded.Cost;
                    new DiscardTask(EntityType.TARGET).Process(game, controller, source, discarded, stack);
                    SummonRandomOfCost(game, controller, source, cost, stack);
                }));
            });
        }

        // The Animal Companions (as NEW1_031's entourage).
        private static readonly string[] Companions = { "NEW1_032", "NEW1_033", "NEW1_034" };

        // The Portal spells: Maelstrom, Moonglade, Firelands, Silvermoon, Ironforge and Unstable.
        private static readonly string[] Portals = { "KAR_073", "KAR_075", "KAR_076", "KAR_077", "KAR_091", "GVG_003" };

        // The four basic Totems; "ANY random Totem" adds the collectible ones.
        private static readonly string[] BasicTotems = { "CS2_050", "CS2_051", "CS2_052", "NEW1_009" };

        private static List<Card> Totems() => Cards.All
            .Where(c => c.Implemented && c.Type == CardType.MINION && c.IsRace(Race.TOTEM)
                && (c.Collectible || BasicTotems.Contains(c.Id)))
            .OrderBy(c => c.Id, StringComparer.Ordinal).ToList();

        private static IEnumerable<Minion> AllInteractable(Controller controller) =>
            controller.BoardZone.Interactable.Concat(controller.Opponent.BoardZone.Interactable);

        private static T RandomOf<T>(Game game, IEnumerable<T> items) where T : class => BossHelpers.RandomOf(game, items);

        internal static void SummonRandomOfCost(Game game, Controller controller, IEntity source, int cost, TaskStack stack)
        {
            if (controller.BoardZone.IsFull) return;
            var pool = Cards.RandomPool(game, PoolDestination.Summon, source).MinionsOfCost(cost);
            if (pool.Count == 0) return;
            new SummonTask(SummonSide.DEFAULT, pool[DungeonRunCards.Pick(game, pool.Count)]).Process(game, controller, source, null, stack);
        }

        // Apple Toss: 1 damage to the enemy with the least Health (a random one of the tied), again while the last one
        // died. Stops when no enemy is left or the enemy hero dies.
        private static ISimpleTask AppleToss() => new CustomTask((game, controller, source, target, stack) => {
            for (int guard = 0; guard < 16; guard++)
            {
                var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).Cast<ICharacter>()
                    .Append(controller.Opponent.Hero).Where(c => !c.ToBeDestroyed).ToList();
                if (enemies.Count == 0) return;
                int least = enemies.Min(c => c.Health);
                var tied = enemies.Where(c => c.Health == least).ToList();
                var hit = tied.Count == 1 ? tied[0] : tied[DungeonRunCards.Pick(game, tied.Count)];
                new DamageTask(1, EntityType.TARGET, true).Process(game, controller, source, (IPlayable)hit, stack);
                if (!hit.ToBeDestroyed && hit.Health > 0 || hit is Hero) return;
            }
        });

        private static void Untargeted(Card card, ISimpleTask task)
        {
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }

        private static void Summoner(Card card, string minion)
        {
            card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
            Untargeted(card, new SummonTask(minion));
        }

        private static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements)
        {
            var reqs = new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } };
            foreach (var req in requirements)
                reqs[req] = req == PlayReq.REQ_NUM_MINION_SLOTS ? 1 : 0;
            card.SetPlayRequirements(reqs);
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }

        private static void PassiveAura(Card card, AuraType type, GameTag tag)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power { Aura = new Aura(type, new Effect(tag, EffectOperator.SET, 1)) };
            DungeonRunCards.Plain(card);
        }

        private static void PassiveTrigger(Card card, TriggerType type, TriggerSource source, ISimpleTask task)
        {
            Actions.PassiveHeroPowerRules.Mark(card);
            card.Power = new Power { Trigger = new Trigger(type) { TriggerSource = source, SingleTask = task } };
            DungeonRunCards.Plain(card);
        }

        private static void Enchantment(Card card, params IEffect[] effects)
        {
            card.Power = new Power { Enchant = new Enchant(effects) };
            DungeonRunCards.Plain(card);
        }
    }
}
