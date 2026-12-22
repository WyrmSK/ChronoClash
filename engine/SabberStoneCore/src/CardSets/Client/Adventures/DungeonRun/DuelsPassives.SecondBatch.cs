using System;
using System.Collections.Generic;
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
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DalaranHeistTreasures;
using static SabberStoneCore.CardSets.Client.Adventures.DungeonRun.DungeonRunTreasures;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Duels' passive treasures, second batch (remix/treasures/passives-inventory.md, "Duels"): the easy ones, variants of
    // treasures the engine has, auras and triggers on helpers it has, and the spell-school ones. Same route as the first.
    internal static partial class DuelsPassives
    {
        // The client's spell schools (tag 1635).
        private const int Arcane = 1, Fire = 2, Nature = 4, Holy = 5, Shadow = 6, Fel = 7;

        private static bool SpellOf(Card c, int school) => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] == school;

        private static void ApplySecondBatch(Action<int, string, Action<Card>> register)
        {
            void Treasure(string id, string enchantment) => Register(register, id, card => Passive(card, s => PlayerEnchant(s, enchantment)));
            void Holder(string id, Power power) => Register(register, id, card => PlayerEnchantment(card, power));
            void Buff(string id, params IEffect[] effects) => Register(register, id, card => Enchantment(card, effects));
            void OneTurnBuff(string id, params IEffect[] effects) => Register(register, id, card => {
                Enchantment(card, effects);
                card.Power.Enchant.IsOneTurnEffect = true;
            });
            // A cost reduction whose amount the effect gives (its floor depends on the card's cost then).
            void CostBy(string id) => Register(register, id, card => {
                card.Power = new Power { Enchant = new Enchant(Effects.ReduceCost(0)) { UseScriptTag = true } };
                DungeonRunCards.Plain(card);
            });

            // ---- Variants of treasures the engine has ----

            // Recycling: After a friendly minion dies, gain 1 Armor (DALA_728 gives 2).
            Treasure("PVPDR_SCH_Passive17", "PVPDR_SCH_Passive17e");
            Holder("PVPDR_SCH_Passive17e", new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.MINIONS, SingleTask = new ArmorTask(1) } });

            // Lunar Band: The first Deathrattle minion you play each turn triggers its effect.
            Treasure("PVPDR_SCH_Passive10", "PVPDR_SCH_Passive10e");
            Holder("PVPDR_SCH_Passive10e", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION && c[GameTag.DEATHRATTLE] == 1,
                    new CustomTask((game, controller, source, target, stack) => {
                        if (target is Minion m && m.Zone == controller.BoardZone && m.HasDeathrattle) m.ActivateTask(PowerActivation.DEATHRATTLE);
                    })) });

            // Robes of Shrinking: After you draw a spell, reduce its Cost by (1) this turn.
            Treasure("PVPDR_SCH_Passive07", "PVPDR_SCH_Passive07e1");
            Holder("PVPDR_SCH_Passive07e1", new Power {
                Trigger = new Trigger(TriggerType.DRAW) { TriggerSource = TriggerSource.FRIENDLY, Condition = SelfCondition.IsSpell,
                    SingleTask = new AddEnchantmentTask("PVPDR_SCH_Passive07e2", EntityType.TARGET) } });
            OneTurnBuff("PVPDR_SCH_Passive07e2", Effects.ReduceCost(1));

            // Robe of the Apprentice: Spell Damage +1 (a controller aura on the set-aside treasure; the client has no
            // player enchantment for it).
            Register(register, "PVPDR_SCH_Passive09", card => {
                Passive(card, s => s.Card.Power.Aura.Activate(s));
                card.Power.Aura = new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 1));
            });

            // Ever-Changing Elixir: At the end of your turn, transform a friendly minion into one that costs (2) more.
            Treasure("PVPDR_SW_Passive20", "PVPDR_SW_Passive20e");
            Holder("PVPDR_SW_Passive20e", new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.MINIONS), new RandomTask(1, EntityType.STACK), new TransformMinionTask(EntityType.STACK, 2)) } });

            // Sticky Fingers: Cards that didn't start in your deck cost (1) less, but not less than (1) (GILA_511's condition).
            Treasure("PVPDR_DMF_Passive02", "PVPDR_DMF_Passive02e1");
            Holder("PVPDR_DMF_Passive02e1", new Power { Aura = FlooredDiscount.Hand(1, 1, p => SelfCondition.IsNotStartInDeck.Eval(p)) });

            // ---- Auras and triggers ----

            // Ring of Phaseshifting: After you play a Legendary minion, add a random Legendary minion to your hand. It costs (1) less.
            Treasure("PVPDR_AV_Passive03", "PVPDR_AV_Passive03e1");
            Holder("PVPDR_AV_Passive03e1", new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.Rarity == Rarity.LEGENDARY),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        var added = AddRandom(controller, source, c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY);
                        if (added != null) Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_AV_Passive03e2"), (IPlayable)source, added);
                    }) } });
            Buff("PVPDR_AV_Passive03e2", Effects.ReduceCost(1));

            // Battle Stance: Your hero has +2 Attack on your turn.
            Treasure("PVPDR_AV_Passive27", "PVPDR_AV_Passive27e1");
            Holder("PVPDR_AV_Passive27e1", new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new AddEnchantmentTask("PVPDR_AV_Passive27e2", EntityType.HERO) } });
            OneTurnBuff("PVPDR_AV_Passive27e2", Effects.Attack_N(2));

            // Sunstrider's Crown: Every third spell you cast each turn costs (1).
            Treasure("PVPDR_AV_Passive34", "PVPDR_AV_Passive34e1");
            Holder("PVPDR_AV_Passive34e1", new Power {
                Aura = new Aura(AuraType.HAND, "PVPDR_AV_Passive34e2") { Restless = true,
                    Condition = new SelfCondition(p => p is Spell && p.Controller.CardsPlayedThisTurn.Count(c => c.Type == CardType.SPELL) % 3 == 2) } });
            Buff("PVPDR_AV_Passive34e2", Effects.SetCost(1));

            // Small Backpacks: At the start of the game, draw 2 cards. Small Pouches: draw 1.
            Register(register, "PVPDR_AV_Passive37", card => Passive(card, s => { Generic.Draw(s.Controller); Generic.Draw(s.Controller); }));
            Register(register, "PVPDR_SCH_Passive08", card => Passive(card, s => Generic.Draw(s.Controller)));

            // Rhonin's Scrying Orb: The first spell you cast each turn costs (1) less.
            Treasure("PVPDR_SCH_Passive05", "PVPDR_SCH_Passive05e1");
            Holder("PVPDR_SCH_Passive05e1", new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Restless = true,
                    Condition = new SelfCondition(p => p is Spell && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.SPELL)) } });

            // Emerald Goggles: The left-most card in your hand costs (2) less, but not less than (1) (DALA_733 has no floor).
            Treasure("PVPDR_SCH_Passive12", "PVPDR_SCH_Passive12e1");
            Holder("PVPDR_SCH_Passive12e1", new Power { Aura = FlooredDiscount.Hand(2, 1, LeftMost, restless: true, fullMark: "PVPDR_SCH_Passive12e2") });
            Buff("PVPDR_SCH_Passive12e2", Effects.ReduceCost(2));

            // All Shall Serve: After the first time a friendly Demon dies in a turn, draw a minion from your deck and give it +1 Attack.
            Treasure("PVPDR_SCH_Passive18", "PVPDR_SCH_Passive18e");
            Holder("PVPDR_SCH_Passive18e", new Power {
                Trigger = FirstDeathEachTurn(c => c.IsRace(Race.DEMON), false, (game, controller, source) => {
                    var drawn = DrawWhere(controller, p => p.Card.Type == CardType.MINION);
                    if (drawn != null && drawn.Zone == controller.HandZone)
                        Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_SCH_Passive18e2"), source, drawn);
                }) });
            Buff("PVPDR_SCH_Passive18e2", Effects.Attack_N(1));

            // Dragon Affinity: The first Dragon you play each turn costs (1) less.
            Treasure("PVPDR_SCH_Passive20", "PVPDR_SCH_Passive20e");
            Holder("PVPDR_SCH_Passive20e", new Power {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Restless = true,
                    Condition = new SelfCondition(p => p is Minion && p.Card.IsRace(Race.DRAGON)
                        && !p.Controller.CardsPlayedThisTurn.Any(c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON))) } });

            // Dragonblood: After the first time a friendly Dragon dies each turn, give minions in your hand +1/+1.
            Treasure("PVPDR_SCH_Passive21", "PVPDR_SCH_Passive21e");
            Holder("PVPDR_SCH_Passive21e", new Power {
                Trigger = FirstDeathEachTurn(c => c.IsRace(Race.DRAGON), false, (game, controller, source) => {
                    var buff = Cards.FromId("PVPDR_SCH_Passive21e2");
                    foreach (var p in controller.HandZone.Where(p => p is Minion).ToList()) Generic.AddEnchantmentBlock(game, buff, source, p);
                }) });
            Buff("PVPDR_SCH_Passive21e2", Effects.AttackHealth_N(1));

            // Sandy Surprise: After you play a minion that costs (3) or less, give it Stealth.
            Treasure("PVPDR_SCH_Passive32", "PVPDR_SCH_Passive32e");
            Holder("PVPDR_SCH_Passive32e", new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = SelfCondition.IsPlayedCost(3, RelaSign.LEQ),
                    SingleTask = new AddEnchantmentTask("PVPDR_SCH_Passive32e2", EntityType.TARGET) } });
            Buff("PVPDR_SCH_Passive32e2", Effects.StealthEff);

            // Staking A Claim: After you play your first Discover card in a turn, all friendly minions gain +1 Attack.
            Treasure("PVPDR_SCH_Passive34", "PVPDR_SCH_Passive34e");
            Holder("PVPDR_SCH_Passive34e", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_CARD, c => c[GameTag.DISCOVER] == 1,
                    new AddEnchantmentTask("PVPDR_SCH_Passive34e2", EntityType.MINIONS)) });
            Buff("PVPDR_SCH_Passive34e2", Effects.Attack_N(1));

            // Starving: After the first time a friendly Beast dies in your turn, draw a card.
            Treasure("PVPDR_SCH_Passive36", "PVPDR_SCH_Passive36e");
            Holder("PVPDR_SCH_Passive36e", new Power {
                Trigger = FirstDeathEachTurn(c => c.IsRace(Race.BEAST), true, (game, controller, source) => Generic.Draw(controller)) });

            // Rally the Troops: After you play your first Battlecry card in a turn, draw a card. It costs (2) less, but not less than
            // (1), read on the drawn card's current Cost (remix 8.37: the floor was (2), so a 2-Cost card stayed at 2).
            Treasure("PVPDR_BAR_Passive01", "PVPDR_BAR_Passive01e1");
            Holder("PVPDR_BAR_Passive01e1", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_CARD, c => c[GameTag.BATTLECRY] == 1,
                    new CustomTask((game, controller, source, target, stack) => {
                        var drawn = Generic.Draw(controller);
                        int by = drawn == null ? 0 : CostRules.FlooredReduction(2, 1, drawn.Cost);
                        if (by > 0 && drawn.Zone == controller.HandZone)
                            Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_BAR_Passive01e2"), (IPlayable)source, drawn, by);
                    })) });
            CostBy("PVPDR_BAR_Passive01e2");

            // All Together Now: Your Battlecry cards cost (1) less, but not less than (2).
            Treasure("PVPDR_BAR_Passive02", "PVPDR_BAR_Passive02e1");
            Holder("PVPDR_BAR_Passive02e1", new Power { Aura = FlooredDiscount.Hand(1, 2, p => p.Card[GameTag.BATTLECRY] == 1) });

            // Righteous Reserves: After you play your first Divine Shield minion each turn, give a random friendly minion Divine
            // Shield (another one, without it).
            Treasure("PVPDR_BAR_Passive03", "PVPDR_BAR_Passive03e1");
            Holder("PVPDR_BAR_Passive03e1", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION && c[GameTag.DIVINE_SHIELD] == 1,
                    new CustomTask((game, controller, source, target, stack) => {
                        var others = controller.BoardZone.Interactable.Where(m => m != target && !m.HasDivineShield && !m.ToBeDestroyed).ToList();
                        if (others.Count > 0) others[DungeonRunCards.Pick(game, others.Count)].HasDivineShield = true;
                    })) });

            // Endurance Training: Your Taunt minions cost (2) less, but not less than (1).
            Treasure("PVPDR_BAR_Passive05", "PVPDR_BAR_Passive05e1");
            Holder("PVPDR_BAR_Passive05e1", new Power { Aura = FlooredDiscount.Hand(2, 1, p => p is Minion && p.Card[GameTag.TAUNT] == 1) });

            // Conduit of the Storms: At the start of your turn, if you're Overloaded, gain +2 Attack this turn.
            // remix 8.77 (the user): also when you Overload during your turn, once a turn; a card reads both as being Overloaded.
            ISimpleTask storm = new CustomTask((game, controller, source, target, stack) => {
                var holder = (IPlayable)source;
                if (game.CurrentPlayer != controller || controller.OverloadLocked + controller.OverloadOwed == 0 || holder[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn) return;
                holder[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                Generic.AddEnchantmentBlock(game, Cards.FromId("PVPDR_BAR_Passive09e2"), holder, controller.Hero);
            });
            Treasure("PVPDR_BAR_Passive09", "PVPDR_BAR_Passive09e1");
            Holder("PVPDR_BAR_Passive09e1", new Power {
                Trigger = new MultiTrigger(
                    new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = storm },
                    new Trigger(TriggerType.OVERLOAD) { TriggerSource = TriggerSource.FRIENDLY, FastExecution = true, SingleTask = storm }) });
            OneTurnBuff("PVPDR_BAR_Passive09e2", Effects.Attack_N(2));

            // Hagatha's Embrace: At the start of your turn, give two random minions in your hand +1/+1 (DALA_744 gives one).
            Treasure("PVPDR_SW_Passive21", "PVPDR_SW_Passive21e");
            Holder("PVPDR_SW_Passive21e", new Power {
                Trigger = new Trigger(TriggerType.TURN_START) { TriggerSource = TriggerSource.FRIENDLY, SingleTask = ComplexTask.Create(
                    new IncludeTask(EntityType.HAND), new FilterStackTask(SelfCondition.IsMinion), new RandomTask(2, EntityType.STACK),
                    new AddEnchantmentTask("PVPDR_SW_Passive21e2", EntityType.STACK)) } });
            Buff("PVPDR_SW_Passive21e2", Effects.AttackHealth_N(1));

            // Inspiring Presence: After you play a Legendary minion, reduce the Cost of a random card in your hand by (2).
            Treasure("PVPDR_SW_Passive_02", "PVPDR_SW_Passive_02e1");
            Holder("PVPDR_SW_Passive_02e1", new Power {
                Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION) { TriggerSource = TriggerSource.FRIENDLY,
                    Condition = new SelfCondition(p => p.Card.Rarity == Rarity.LEGENDARY),
                    SingleTask = ComplexTask.Create(new IncludeTask(EntityType.HAND), new RandomTask(1, EntityType.STACK),
                        new AddEnchantmentTask("PVPDR_SW_Passive_02e2", EntityType.STACK)) } });
            Buff("PVPDR_SW_Passive_02e2", Effects.ReduceCost(2));

            // Grommash's Armguards: At the start of the game, draw a weapon. Your weapons cost (1) less.
            Register(register, "PVPDR_DMF_Passive01", card => Passive(card, s => {
                DrawWhere(s.Controller, p => p.Card.Type == CardType.WEAPON);
                PlayerEnchant(s, "PVPDR_DMF_Passive01e1");
            }));
            Holder("PVPDR_DMF_Passive01e1", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = new SelfCondition(p => p is Weapon) } });

            // Coil Casting: After you play your first Naga each turn, add a random 1-Cost spell to your hand.
            Treasure("PVPDR_TSC_Passive2", "PVPDR_TSC_Passive2e1");
            Holder("PVPDR_TSC_Passive2e1", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION && c.IsRace(Race.NAGA),
                    new CustomTask((game, controller, source, target, stack) => AddRandom(controller, source, c => c.Type == CardType.SPELL && c.Cost == 1))) });

            // Beckoning Bicorn: After you play your first Pirate each turn, add a Patches the Pirate to your deck.
            Treasure("PVPDR_TSC_Passive4", "PVPDR_TSC_Passive4e1");
            Holder("PVPDR_TSC_Passive4e1", new Power {
                Trigger = FirstEachTurn(TriggerType.AFTER_PLAY_MINION, c => c.Type == CardType.MINION && c.IsRace(Race.PIRATE),
                    new AddCardTo("CFM_637", EntityType.DECK)) });

            // Mulch Madness: Whenever a Neutral minion dies on your turn, gain 1 Mana Crystal for that turn only.
            Treasure("PVPDR_AV_Passive19", "PVPDR_AV_Passive19e1");
            Holder("PVPDR_AV_Passive19e1", new Power {
                Trigger = new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.ALL_MINIONS,
                    Condition = new SelfCondition(p => p.Card.Class == CardClass.NEUTRAL),
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        if (game.CurrentPlayer == controller) Generic.AddTempMana(controller, 1);
                    }) } });

            // ---- Spell schools ----

            // Unstable Magic: After you cast an Arcane spell, transform a random enemy minion into a 1/1 Sheep.
            Treasure("PVPDR_AV_Passive13", "PVPDR_AV_Passive13e1");
            Holder("PVPDR_AV_Passive13e1", new Power { Trigger = AfterSchool(Arcane, false, ComplexTask.Create(
                new RandomTask(1, EntityType.OP_MINIONS), new TransformTask("CS2_tk1", EntityType.STACK))) });

            // Flames of the Kirin Tor: After you cast your first Fire spell in a turn, add a random non-Legendary Fire spell
            // from your class to your hand.
            Treasure("PVPDR_AV_Passive16", "PVPDR_AV_Passive16e1");
            Holder("PVPDR_AV_Passive16e1", new Power { Trigger = AfterSchool(Fire, true, new CustomTask((game, controller, source, target, stack) =>
                AddRandom(controller, source, c => SpellOf(c, Fire) && c.Rarity != Rarity.LEGENDARY, classOnly: true))) });

            // Iron Roots: After you cast a Nature spell, give a random friendly minion +1/+1 and Taunt.
            Treasure("PVPDR_AV_Passive20", "PVPDR_AV_Passive20e1");
            Holder("PVPDR_AV_Passive20e1", new Power { Trigger = AfterSchool(Nature, false, ComplexTask.Create(
                new RandomTask(1, EntityType.MINIONS), new AddEnchantmentTask("PVPDR_AV_Passive20e2", EntityType.STACK))) });
            Register(register, "PVPDR_AV_Passive20e2", card => Enchantment(card, Effects.Attack_N(1), Effects.Health_N(1), Effects.TauntEff));

            // Mending Pools: After you cast your first Nature spell in a turn, restore 2 Health to all friendly characters.
            Treasure("PVPDR_BAR_Passive14", "PVPDR_BAR_Passive14e1");
            Holder("PVPDR_BAR_Passive14e1", new Power { Trigger = AfterSchool(Nature, true, new HealTask(2, EntityType.FRIENDS)) });

            // Spreading Saplings: After you cast a Nature spell, summon a 1/1 Sapling (Living Roots' Sapling) with Rush (remix
            // 8.85, the user). It is created with Rush, so it has it before anything that answers its summon.
            Treasure("PVPDR_BAR_Passive15", "PVPDR_BAR_Passive15e1");
            Holder("PVPDR_BAR_Passive15e1", new Power { Trigger = AfterSchool(Nature, false, new CustomTask((game, controller, source, target, stack) => {
                if (controller.BoardZone.IsFull) return;
                var sapling = (Minion)Entity.FromCard(controller, Cards.FromId("AT_037t"), new EntityData {
                    [GameTag.CREATOR] = source.Id, [GameTag.DISPLAYED_CREATOR] = source.Id, [GameTag.RUSH] = 1 });
                Generic.SummonBlock(game, sapling, -1, source);
            })) });

            // Arcanite Crystal: After you cast an Arcane spell, reduce the Cost of a card in your hand by (1), but not less than (1).
            Treasure("PVPDR_BAR_Passive16", "PVPDR_BAR_Passive16e1");
            Holder("PVPDR_BAR_Passive16e1", new Power { Trigger = AfterSchool(Arcane, false, ComplexTask.Create(
                new IncludeTask(EntityType.HAND), new FilterStackTask(new SelfCondition(p => CostRules.FlooredReduction(1, 1, p.Cost) > 0)), new RandomTask(1, EntityType.STACK),
                new AddEnchantmentTask("PVPDR_BAR_Passive16e2", EntityType.STACK))) });
            Buff("PVPDR_BAR_Passive16e2", Effects.ReduceCost(1));

            // Arcane Flux: After you cast your first Arcane spell in a turn, Discover a card from your class.
            Treasure("PVPDR_BAR_Passive17", "PVPDR_BAR_Passive17e1");
            Holder("PVPDR_BAR_Passive17e1", new Power { Trigger = AfterSchool(Arcane, true, DiscoverClassCard) });

            // Corrupted Felstone: After you cast a Fel spell, give the left- and right-most minions in your hand +2/+1.
            Treasure("PVPDR_BAR_Passive18", "PVPDR_BAR_Passive18e1");
            Holder("PVPDR_BAR_Passive18e1", new Power { Trigger = AfterSchool(Fel, false, new CustomTask((game, controller, source, target, stack) => {
                var minions = controller.HandZone.Where(p => p is Minion).ToList();
                var buff = Cards.FromId("PVPDR_BAR_Passive18e2");
                foreach (var p in minions.Take(1).Concat(minions.Skip(1).Reverse().Take(1)).ToList())
                    Generic.AddEnchantmentBlock(game, buff, (IPlayable)source, p);
            })) });
            Register(register, "PVPDR_BAR_Passive18e2", card => Enchantment(card, Effects.Attack_N(2), Effects.Health_N(1)));

            // Wither the Weak: After you cast your first Fel spell in a turn, deal 1 damage to the lowest-Health enemy.
            Treasure("PVPDR_BAR_Passive19", "PVPDR_BAR_Passive19e1");
            Holder("PVPDR_BAR_Passive19e1", new Power { Trigger = AfterSchool(Fel, true, new CustomTask((game, controller, source, target, stack) => {
                var lowest = RemixTreasures.LowestHealthEnemy(controller);
                if (lowest != null) Generic.DamageCharFunc((IPlayable)source, lowest, 1, false);
            })) });

            // Firekeeper's Idol (remix 8.44): After you cast a Fire spell, summon a 2/2 Elemental with Rush: Fire Fly's 1/2 Flame
            // Elemental with +1 Attack (RemixTreasures.FirekeeperBuff) and Rush that lets it attack minions at once. It no
            // longer adds one to the hand.
            Treasure("PVPDR_BAR_Passive22", "PVPDR_BAR_Passive22e1");
            Holder("PVPDR_BAR_Passive22e1", new Power { Trigger = AfterSchool(Fire, false, new CustomTask(RemixTreasures.FirekeeperElemental)) });

            // Flame Waves: At the end of your turn, deal 2 damage to all enemy minions for each Fire spell you've cast this turn.
            Treasure("PVPDR_BAR_Passive23", "PVPDR_BAR_Passive23e1");
            Holder("PVPDR_BAR_Passive23e1", new Power {
                Trigger = new Trigger(TriggerType.TURN_END) { TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        int fire = controller.CardsPlayedThisTurn.Count(c => SpellOf(c, Fire));
                        if (fire == 0) return;
                        foreach (var m in controller.Opponent.BoardZone.Interactable.Where(m => !m.ToBeDestroyed).ToList())
                            Generic.DamageCharFunc((IPlayable)source, m, 2 * fire, false);
                    }) } });

            // Invigorating Light: Whenever you play a Holy spell, give all friendly characters +1 Health.
            Treasure("PVPDR_BAR_Passive24", "PVPDR_BAR_Passive24e1");
            Holder("PVPDR_BAR_Passive24e1", new Power { Trigger = AfterSchool(Holy, false, new AddEnchantmentTask("PVPDR_BAR_Passive24e2", EntityType.FRIENDS)) });
            Buff("PVPDR_BAR_Passive24e2", Effects.Health_N(1));

            // Divine Illumination: After you cast your first Holy spell in a turn, Discover a card from your class.
            Treasure("PVPDR_BAR_Passive25", "PVPDR_BAR_Passive25e1");
            Holder("PVPDR_BAR_Passive25e1", new Power { Trigger = AfterSchool(Holy, true, DiscoverClassCard) });

            // Staff of Pain: After you cast a Shadow spell, deal 2 damage to each hero.
            Treasure("PVPDR_BAR_Passive27", "PVPDR_BAR_Passive27e1");
            Holder("PVPDR_BAR_Passive27e1", new Power { Trigger = AfterSchool(Shadow, false, new DamageTask(2, EntityType.HEROES)) });
        }

        private static bool LeftMost(IPlayable p) => p.Controller.HandZone.Count > 0 && p.Controller.HandZone[0] == p;

        // After you cast a spell of a school (first: only the first one this turn).
        private static Trigger AfterSchool(int school, bool first, ISimpleTask task) => first
            ? FirstEachTurn(TriggerType.AFTER_CAST, c => SpellOf(c, school), task)
            : new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => SpellOf(p.Card, school)), SingleTask = task };

        // After the first time a friendly minion of a kind dies in a turn (ownTurn: in the owner's turn only). The holder keeps
        // the turn it last fired in its script data.
        private static Trigger FirstDeathEachTurn(Func<Card, bool> kind, bool ownTurn, Action<Game, Controller, IPlayable> act) =>
            new Trigger(TriggerType.DEATH) { TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion && kind(p.Card) && (!ownTurn || p.Game.CurrentPlayer == p.Controller)),
                SingleTask = new CustomTask((game, controller, source, target, stack) => {
                    var holder = (IPlayable)source;
                    if (holder[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn) return;
                    holder[GameTag.TAG_SCRIPT_DATA_NUM_2] = game.Turn;
                    act(game, controller, holder);
                }) };

        // Draws a random card of the deck that matches; null when none does.
        private static IPlayable DrawWhere(Controller controller, Func<IPlayable, bool> which)
        {
            var cards = controller.DeckZone.Where(which).ToList();
            return cards.Count == 0 ? null : Generic.Draw(controller, cards[DungeonRunCards.Pick(controller.Game, cards.Count)]);
        }

        // Adds a random card of the match's pool (classOnly: the hero's class only) to the hand; null when none or a full hand.
        private static IPlayable AddRandom(Controller controller, IEntity source, Func<Card, bool> which, bool classOnly = false)
        {
            var game = controller.Game;
            var pool = (classOnly
                ? Cards.RandomPool(game, PoolDestination.Hand, source).ClassAndNeutral(controller.HeroClass).Where(c => c.Class == controller.HeroClass)
                : Cards.RandomPool(game, PoolDestination.Hand, source).All).Where(which).ToList();
            if (pool.Count == 0 || controller.HandZone.IsFull) return null;
            var card = Entity.FromCard(controller, pool[DungeonRunCards.Pick(game, pool.Count)]);
            Generic.AddHandPhase.Invoke(controller, card);
            return card.Zone == controller.HandZone ? card : null;
        }

        // Discover a card from your class: three different cards of the hero's class from the match's pool.
        private static readonly CustomTask DiscoverClassCard = new CustomTask((game, controller, source, target, stack) => {
            var pool = Cards.RandomPool(game, PoolDestination.Hand, source).ClassAndNeutral(controller.HeroClass)
                .Where(c => c.Class == controller.HeroClass).ToList();
            var offer = new List<Card>();
            while (offer.Count < 3 && pool.Count > 0)
            {
                int i = DungeonRunCards.Pick(game, pool.Count);
                offer.Add(pool[i]);
                pool.RemoveAt(i);
            }
            if (offer.Count > 0)
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.HAND, offer.ToArray(), null);
        });
    }
}
