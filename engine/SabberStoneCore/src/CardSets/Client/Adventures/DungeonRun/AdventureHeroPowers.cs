using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Alternative hero powers for the run's player (remix/heropowers/inventory.md): the playable heroes' powers of Dalaran
    // Heist, Monster Hunt and Tombs of Terror, and Rumble Run's Steady Throw. A run gives one to the player through
    // GameConfig.PlayerNHeroPowerCard, in place of the hero's own. Each follows the 37.0 client's text.
    internal static class AdventureHeroPowers
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // ---- Dalaran Heist (https://hearthstone.wiki.gg/wiki/Dalaran_Heist), two per class.

            // Lifebloom (2): Restore a minion to full Health.
            register(53275, "DALA_Druid_HP1", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (target is ICharacter c && c.Damage > 0) new HealTask(c.Damage, EntityType.TARGET).Process(game, controller, source, target, stack);
            }), PlayReq.REQ_MINION_TARGET));

            // Touch of Bark (2): Give a minion +1/+1.
            register(53277, "DALA_Druid_HP2", card => Targeted(card, new AddEnchantmentTask("DALA_Druid_HP2e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(53278, "DALA_Druid_HP2e", card => DungeonRunTreasures.Enchantment(card, Effects.AttackHealth_N(1)));

            // Opportunist (2): Give a minion +2 Attack this turn.
            register(53279, "DALA_Hunter_HP1", card => Targeted(card, new AddEnchantmentTask("DALA_Hunter_HP1e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(53280, "DALA_Hunter_HP1e", card => {
                card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(2)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });

            // Pet Training (1): Add a 1/1 Shifting Chameleon to your hand. Each turn it is in your hand it transforms into a
            // random 1-cost minion (Shifter Zerus's way: the new form keeps the Shifting enchantment).
            register(53281, "DALA_Hunter_HP2", card => Untargeted(card, new AddCardTo("DALA_Hunter_HP2t", EntityType.HAND)));
            register(53282, "DALA_Hunter_HP2t", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    TriggerActivation = TriggerActivation.HAND, SingleTask = Shift } };
                DungeonRunCards.Plain(card);
            });
            register(56188, "DALA_Hunter_HP2e", card => {
                card.Power = new Power {
                    Enchant = new Enchant(GameTag.SHIFTING_MINION, EffectOperator.SET, 1) { RemoveWhenPlayed = true },
                    Trigger = new Trigger(TriggerType.TURN_START) { SingleTask = Shift } };
                DungeonRunCards.Plain(card);
            });

            // Chomp, the Heroic one (2 in the remix, the user; the client's costs 3): Lifesteal. Deal 2 damage to a minion. The Death
            // Knight's training power, in place of Vampiric Leech, which is Siphon Life under another name. The boss has the normal one.
            register(55987, "DALA_BOSS_01px", card => {
                card.SetPrintedCost(2);
                Targeted(card, new DamageTask(2, EntityType.TARGET), PlayReq.REQ_MINION_TARGET);
            });

            // Burning Wit (2 in the remix, 9.3, the user; the client's costs 1): Reduce the Cost of a random card in your hand by (2).
            register(53283, "DALA_Mage_HP1", card => {
                card.SetPrintedCost(2);
                Untargeted(card, ComplexTask.Create(
                    new RandomTask(1, EntityType.HAND), new AddEnchantmentTask("DALA_Mage_HP1e", EntityType.STACK)));
            });
            register(53284, "DALA_Mage_HP1e", card => DungeonRunTreasures.Enchantment(card, Effects.ReduceCost(2)));

            // Frostburn (2): Freeze a character. If it's already Frozen, deal 2 damage.
            register(53285, "DALA_Mage_HP2", card => Targeted(card, new CustomTask((game, controller, source, target, stack) => {
                if (target is ICharacter c && c.IsFrozen) new DamageTask(2, EntityType.TARGET).Process(game, controller, source, target, stack);
                if (target is ICharacter alive && !alive.ToBeDestroyed) ComplexTask.Freeze(EntityType.TARGET).Process(game, controller, source, target, stack);
            })));

            // Backup (2): Add three 1/1 Silver Hand Recruits to your hand.
            register(53286, "DALA_Paladin_HP1", card => Untargeted(card, new AddCardTo("CS2_101t", EntityType.HAND, 3)));

            // Boon of Light (2): Give a friendly minion Divine Shield.
            register(53287, "DALA_Paladin_HP2", card => Targeted(card, new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Distort (2): Swap a minion's Attack and Health (Crazed Alchemist's swap).
            register(53288, "DALA_Priest_HP1", card => Targeted(card, new SwapAttackHealthTask(EntityType.TARGET, "DALA_Priest_HP1e"), PlayReq.REQ_MINION_TARGET));
            register(53444, "DALA_Priest_HP1e", card => {
                card.Power = new Power { Enchant = Enchants.Enchants.SetAttackHealthScriptTag };
                DungeonRunCards.Plain(card);
            });

            // Soothe (1): Give a minion -2 Attack until your next turn. The -2 is an attached aura, so it goes with the
            // enchantment; the enchantment goes at the start of its caster's next turn, whichever side the minion is on.
            register(53289, "DALA_Priest_HP2", card => Targeted(card, new AddEnchantmentTask("DALA_Priest_HP2e", EntityType.TARGET), PlayReq.REQ_MINION_TARGET));
            register(53290, "DALA_Priest_HP2e", card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.ATTACHED, Effects.Attack_N(-2)),
                    Trigger = new Trigger(TriggerType.TURN_START) { EitherTurn = true,
                        SingleTask = new CustomTask((game, controller, source, target, stack) => {
                            var soothe = (Enchantment)source;
                            if (game.CurrentPlayer == soothe.Creator?.Controller) soothe.Remove();
                        }) } };
                DungeonRunCards.Plain(card);
            });

            // Yoink! (2): Add a random card to your hand (from another class).
            register(53291, "DALA_Rogue_HP1", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                    var classes = BasicClasses.Where(k => k != controller.HeroClass).ToArray();
                    var cards = RandomCardTask.GetCardList(source, cardClass: classes[DungeonRunCards.Pick(game, classes.Length)]);
                    if (cards.Count == 0) return;
                    Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, cards[DungeonRunCards.Pick(game, cards.Count)]));
                }));
            });

            // Cut-less (2): Deal 2 damage to an undamaged minion.
            register(53293, "DALA_Rogue_HP2", card => Targeted(card, new DamageTask(2, EntityType.TARGET),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_UNDAMAGED_TARGET));

            // Evolution (2): Transform a friendly minion into one that costs (1) more (Transmute Spirit's text).
            register(53294, "DALA_Shaman_HP1", card => Targeted(card, new TransformMinionTask(EntityType.TARGET, 1),
                PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET));

            // Refresh (1): Draw a card. Overload: (1).
            register(53295, "DALA_Shaman_HP2", card => Untargeted(card, ComplexTask.Create(new DrawTask(), Overload(1))));

            // Pain Split (2): Take 2 damage. Deal 2 damage.
            register(53296, "DALA_Warlock_HP1", card => Targeted(card, ComplexTask.Create(
                new DamageTask(2, EntityType.HERO), new DamageTask(2, EntityType.TARGET))));

            // The Pact (2): Take 2 damage. Summon a 2/2 Imp.
            register(53297, "DALA_Warlock_HP2", card => Summoner(card, ComplexTask.Create(
                new DamageTask(2, EntityType.HERO), new SummonTask("DALA_Warlock_HP2t"))));
            register(53298, "DALA_Warlock_HP2t", DungeonRunCards.Plain);

            // Invigorating Brew (2): Deal 1 damage to a minion and give it +2 Attack.
            register(53299, "DALA_Warrior_HP1", card => Targeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.TARGET), new AddEnchantmentTask("DALA_Warrior_HP1e", EntityType.TARGET)), PlayReq.REQ_MINION_TARGET));
            register(53300, "DALA_Warrior_HP1e", card => DungeonRunTreasures.Enchantment(card, Effects.Attack_N(2)));

            // Undermine (2): Shuffle two Explosives into your opponent's deck. Improvised Explosive: Casts When Drawn. Take 3
            // damage (its drawer), and the drawer draws another card, as Boomsday's Bomb (its facts row has TOPDECK).
            register(53301, "DALA_Warrior_HP2", card => Untargeted(card, new AddCardTo("DALA_Warrior_HP2t", EntityType.OP_DECK, 2)));
            register(53307, "DALA_Warrior_HP2t", card => {
                card.Power = new Power {
                    PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.HERO), new DrawTask()),
                    TopdeckTask = ComplexTask.Create(new DamageTask(3, EntityType.HERO), new DrawTask()) };
                DungeonRunCards.Plain(card);
            });

            // ---- Monster Hunt (https://hearthstone.wiki.gg/wiki/Monster_Hunt). Crowley's Fire! needs his Cannons and Toki's
            // Temporal Loop restarts the turn: both stay out.

            // Dog Whistle (2): Summon a 1/1 Bloodhound with Rush.
            register(48419, "GILA_400p", card => Summoner(card, new SummonTask("GILA_400t")));
            register(48418, "GILA_400t", DungeonRunCards.Plain);

            // Scavenge (2): Discover a class spell that has been played this game (by either player).
            register(48590, "GILA_500p2", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull && PlayedClassSpells(c).Count > 0;
                Untargeted(card, new CustomTask((game, controller, source, target, stack) =>
                    Offer(game, controller, source, PlayedClassSpells(controller))));
            });

            // ---- Rumble Run (https://hearthstone.wiki.gg/wiki/Rumble_Run). Steady Throw (2): Deal 2 damage to the enemy hero.
            register(53943, "TRLA_065p", card => Untargeted(card, new DamageTask(2, EntityType.OP_HERO)));

            // ---- Tombs of Terror (https://hearthstone.wiki.gg/wiki/Tombs_of_Terror). Brann's Dino Tracking (Discover the card
            // you draw at the start of your turn) stays out: the turn's draw does not wait for a choice.

            // Spread Shot (2): Deal 1 damage, then deal 1 damage to the enemy hero.
            register(57643, "ULDA_Brann_HP1", card => Targeted(card, ComplexTask.Create(
                new DamageTask(1, EntityType.TARGET), new DamageTask(1, EntityType.OP_HERO))));

            // Well Equipped (2): Equip a random weapon and set its Durability to 1.
            register(57644, "ULDA_Brann_HP2", card => Untargeted(card, ComplexTask.Create(
                new RandomCardTask(CardType.WEAPON, CardClass.INVALID), new WeaponTask(),
                new CustomTask((game, controller, source, target, stack) => {
                    var weapon = controller.Hero.Weapon;
                    if (weapon == null) return;
                    weapon[GameTag.DAMAGE] = 0;
                    weapon.Durability = 1;
                }))));

            // Elise's Might (2): Choose One - +2 Attack this turn (Dire Shapeshift's enchantment); or Gain 2 Armor.
            register(57000, "ULDA_Elise_HP1", DungeonRunCards.Plain);
            register(57003, "ULDA_Elise_HP1a", card => Untargeted(card, new ArmorTask(2)));
            register(57004, "ULDA_Elise_HP1b", card => Untargeted(card, new AddEnchantmentTask("AT_132_DRUIDe", EntityType.HERO)));

            // Druidic Teaching (2): Restore 2 Health to a character. If it's at full Health, draw a card.
            register(57001, "ULDA_Elise_HP2", card => Targeted(card, ComplexTask.Create(
                new HealTask(2, EntityType.TARGET),
                new CustomTask((game, controller, source, target, stack) => {
                    if (target is ICharacter c && c.Damage == 0) new DrawTask().Process(game, controller, source, target, stack);
                }))));

            // Starseeker (passive): After you cast 2 spells in a turn, add a Moonfire to your hand.
            register(57002, "ULDA_Elise_HP3", card => {
                PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Controller.CardsPlayedThisTurn.Count(c => c.Type == CardType.SPELL) == 2),
                    SingleTask = new AddCardTo("CS2_008", EntityType.HAND) } };
                DungeonRunCards.Plain(card);
            });

            // New "Recruits" (2): Summon a 2/2 Amalgam with all minion types (the token's facts row: 2/1).
            register(57649, "ULDA_Finley_HP1", card => Summoner(card, new SummonTask("ULDA_Finley_HP1t")));
            register(57652, "ULDA_Finley_HP1t", DungeonRunCards.Plain);

            // Bubble Blower (1): Discover a Shaman or Paladin Battlecry minion. Overload: (1).
            register(57650, "ULDA_Finley_HP2", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.HandZone.IsFull;
                Untargeted(card, ComplexTask.Create(new CustomTask((game, controller, source, target, stack) => {
                    var pool = new[] { CardClass.SHAMAN, CardClass.PALADIN }
                        .SelectMany(k => RandomCardTask.GetCardList(source, CardType.MINION, k, gameTagFilter: new[] { GameTag.BATTLECRY }))
                        .Distinct(CardIdentity.Comparer).ToList();
                    Offer(game, controller, source, pool);
                }), Overload(1)));
            });

            // Power Up! (2): Give a minion Divine Shield & Windfury.
            register(57651, "ULDA_Finley_HP3", card => Targeted(card, ComplexTask.Create(
                new SetGameTagTask(GameTag.DIVINE_SHIELD, 1, EntityType.TARGET), new SetGameTagTask(GameTag.WINDFURY, 1, EntityType.TARGET)),
                PlayReq.REQ_MINION_TARGET));

            // Amateur Mage (2): Deal 1 damage. Combo: Deal 2 damage instead.
            register(57646, "ULDA_Reno_HP1", card => Targeted(card, new CustomTask((game, controller, source, target, stack) =>
                new DamageTask(controller.IsComboActive ? 2 : 1, EntityType.TARGET).Process(game, controller, source, target, stack))));

            // "Relicologist" (1 in the remix, 9.3, the user; the client's costs 0): Your next spell this turn has Spell Damage +2. A player enchantment whose aura gives the +2;
            // it goes after the next spell is cast or at the end of the turn.
            register(57647, "ULDA_Reno_HP2", card => {
                card.SetPrintedCost(1);
                Untargeted(card, new AddEnchantmentTask("ULDA_Reno_HP2e", EntityType.CONTROLLER));
            });
            register(58063, "ULDA_Reno_HP2e", card => {
                card.Power = new Power {
                    Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)),
                    Trigger = new MultiTrigger(
                        new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = RemoveEnchantmentTask.Task },
                        new Trigger(TriggerType.TURN_END) { SingleTask = RemoveEnchantmentTask.Task }) };
                DungeonRunCards.Plain(card);
            });

            // Arcane Craftiness (2): Fire two missiles at random enemies that each deal 1 damage. If any minion dies, repeat
            // this (at most 16 volleys).
            register(57648, "ULDA_Reno_HP3", card => Untargeted(card, new CustomTask((game, controller, source, target, stack) => {
                for (int volley = 0; volley < 16; volley++)
                {
                    int before = Dead(controller.Opponent);
                    for (int missile = 0; missile < 2; missile++)
                    {
                        var enemies = controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed && m.Health > 0).Cast<ICharacter>()
                            .Append(controller.Opponent.Hero).Where(c => !c.ToBeDestroyed).ToList();
                        if (enemies.Count == 0) return;
                        var hit = enemies[DungeonRunCards.Pick(game, enemies.Count)];
                        new DamageTask(1, EntityType.TARGET).Process(game, controller, source, (IPlayable)hit, stack);
                    }
                    game.DeathProcessingAndAuraUpdate();
                    if (Dead(controller.Opponent) == before) return;
                }
            })));
        }

        private static readonly CardClass[] BasicClasses = {
            CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST,
            CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR };

        // Shifting Chameleon's turn: become a random 1-cost minion that keeps shifting.
        private static readonly ISimpleTask Shift = new CustomTask((game, controller, source, target, stack) => {
            var shifter = source is Enchantment e ? e.Target as IPlayable : source as IPlayable;
            if (shifter == null || shifter.Zone != shifter.Controller.HandZone) return;
            var ones = RandomCardTask.GetCardList(shifter, CardType.MINION).Where(c => c.Cost == 1).ToList();
            if (ones.Count == 0) return;
            new ChangeEntityTask(ones[DungeonRunCards.Pick(game, ones.Count)].Id, EntityType.TARGET, removeEnchantments: true)
                .Process(game, controller, source, shifter, stack);
            Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_Hunter_HP2e"), (IPlayable)source, shifter);
        });

        private static int Dead(Controller side) => side.GraveyardZone.Count(p => p is Minion);

        // Overload: (n), for a hero power (the engine only overloads played cards).
        private static ISimpleTask Overload(int amount) => new CustomTask((game, controller, source, target, stack) =>
            Generic.Overload(controller, (IPlayable)source, amount));

        // Class spells either player has played this game, one of each.
        private static List<Card> PlayedClassSpells(Controller controller) =>
            controller.PlayHistory.Concat(controller.Opponent.PlayHistory)
                .Select(h => h.SourceCard)
                .Where(c => c != null && c.Type == CardType.SPELL && c.Class != CardClass.NEUTRAL && c.Class != CardClass.INVALID)
                .Distinct(CardIdentity.Comparer).ToList();

        // Discover: three different cards of the pool, the chosen one to the hand.
        private static void Offer(Game game, Controller controller, IEntity source, List<Card> pool)
        {
            pool = pool.OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
            var offer = new List<Card>();
            while (offer.Count < 3 && pool.Count > 0)
            {
                int i = DungeonRunCards.Pick(game, pool.Count);
                offer.Add(pool[i]); pool.RemoveAt(i);
            }
            if (offer.Count == 0) return;
            Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offer.ToArray(), null);
        }

        private static void Untargeted(Card card, ISimpleTask task)
        {
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }

        private static void Summoner(Card card, ISimpleTask task)
        {
            card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull;
            Untargeted(card, task);
        }

        private static void Targeted(Card card, ISimpleTask task, params PlayReq[] requirements)
        {
            var reqs = new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } };
            foreach (var req in requirements) reqs[req] = 0;
            card.SetPlayRequirements(reqs);
            card.Power = new Power { PowerTask = task };
            DungeonRunCards.Plain(card);
        }
    }
}
