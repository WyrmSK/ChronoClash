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
    // One Night in Karazhan bosses (KARA_*), Normal mode, as run bosses (remix.9, batch 3;
    // https://hearthstone.wiki.gg/wiki/One_Night_in_Karazhan). Names, Health, costs and text come from the facts file; this
    // module adds the behaviour of each Hero Power and of the boss cards their run decks use. What is left out (the Chess
    // fight, the Kindly Grandmother phase, the Prologue's Malchezaar) is in remix/bosses/kara-loe.md. Medivh's Archmage's
    // Insight, Astral Portal and Archmage's Apprentice are already registered by DungeonRunRounds6To7.
    internal static class KarazhanBosses
    {
        internal const string Abyssal = "KARA_00_02a", Romulo = "KARA_06_01", GalleryProtection = "KARA_07_02";
        internal const string Dorothee = "KARA_04_01", IckyImp = "KARA_09_03a", DarkPact = "KARA_09_04";

        // Gallery Protection: the hero of the side whose Hero Power it is.
        internal static bool HasGalleryProtection(Hero hero) =>
            hero?.HeroPower != null && hero.HeroPower.Card.IsSameCardAs(Cards.FromId(GalleryProtection));

        // Dark Pact: Illhoof's hero, whose Hero Power it is.
        internal static bool HasDarkPact(Hero hero) =>
            hero?.HeroPower != null && hero.HeroPower.Card.IsSameCardAs(Cards.FromId(DarkPact));

        internal static bool IsIckyImp(IPlayable source) => source?.Card != null && source.Card.IsSameCardAs(Cards.FromId(IckyImp));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // Prince Malchezaar (the final fight). Legion (2): Summon a 6/6 Abyssal. Shadow Bolt Volley (3): Deal 4 damage to
            // three random enemies. Demonic Presence (3): Draw 2 cards. Gain 10 Armor.
            register(39775, "KARA_13_06", Plain);
            register(40563, "KARA_13_13", card => Summoner(card, new SummonTask(Abyssal)));
            register(39754, Abyssal, Plain);
            register(40560, "KARA_13_11", card => Untargeted(card, ComplexTask.DamageRandomTargets(3, EntityType.ENEMIES, 4, true)));
            register(40562, "KARA_13_12", card => Untargeted(card, ComplexTask.Create(new EnqueueTask(2, new DrawTask()), new ArmorTask(10))));

            // Medivh (the Prologue's hero, as a boss). Brilliance (2): Draw 3 cards. Mage Armor (1): Gain 10 Armor. Evocation (0):
            // Gain 5 Mana Crystals this turn only.
            register(39757, "KARA_00_03", Plain);
            register(40081, "KARA_00_04H", card => Untargeted(card, new EnqueueTask(3, new DrawTask())));
            register(39764, "KARA_00_09", card => Untargeted(card, new ArmorTask(10)));
            register(39766, "KARA_00_11", card => Untargeted(card, new TempManaTask(5)));

            // Big Bad Wolf (the Opera, without the Kindly Grandmother phase). Trembling (passive): Enemy minions are 1/1 and
            // cost (1). Big Bad Claws: a 4/3 weapon (facts tags). remix 8.52: 1/1 in the enemy hand too, as the text reads.
            register(39299, "KARA_05_01h", Plain);
            register(39298, "KARA_05_01hp", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Aura = new MultiAura(
                    new Aura(AuraType.OP_BOARD, "KARA_05_01e"),
                    new Aura(AuraType.OP_HAND, Effects.SetCost(1), Effects.SetAttack(1), Effects.SetMaxHealth(1)) { Condition = SelfCondition.IsMinion }) };
                Plain(card);
            });
            register(39296, "KARA_05_01e", card => Enchantment(card, Effects.SetAttack(1), Effects.SetMaxHealth(1)));
            register(40223, "KARA_05_02", Plain);

            // Julianne (the Opera). True Love (4): If you don't have Romulo, summon him. Romulo (4/2): Julianne is Immune.
            register(39560, "KARA_06_02", Plain);
            register(39563, "KARA_06_03hp", card => {
                card.PlayAvailabilityPredicate = (c, _) => !c.BoardZone.IsFull && !c.BoardZone.AnyInteractable(m => m.Card.IsSameCardAs(Cards.FromId(Romulo)));
                Untargeted(card, new SummonTask(Romulo));
            });
            register(39561, Romulo, card => {
                card.Power = new Power { Aura = new Aura(AuraType.HERO, Effects.Immune) };
                Plain(card);
            });

            // The Curator. Gallery Protection (passive): Your hero has Taunt (Character.ValidAttackTargets asks
            // Actions.CombatRules.HeroHasTaunt: the engine's Taunt effect is for minions). Its five escapes summon a random
            // minion of a tribe: Murloc (1), Beast (3), Demon (4), Mech (3), Dragon (6).
            register(39640, "KARA_07_01", Plain);
            register(39641, GalleryProtection, card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                Plain(card);
            });
            foreach (var (dbf, id, race) in new[] { (39634, "KARA_07_03", Race.MURLOC), (39637, "KARA_07_05", Race.BEAST),
                (39638, "KARA_07_06", Race.DEMON), (39639, "KARA_07_07", Race.MECHANICAL), (39635, "KARA_07_08", Race.DRAGON) })
                register(dbf, id, card => Summoner(card, ComplexTask.Create(
                    new RandomMinionTask(GameTag.CARDRACE, (int)race), new SummonTask())));

            // The Crone (the Opera). Dorothee starts on the player's side (Twister's Start of Game trigger summons her there).
            // Twister (0): Deal 20 damage to the enemy hero (remix 9.16, the user: 100 ended the run at once; its text is "bossCards" of
            // remix-treasures.json); it can't be used while a Dorothee is alive. Dorothee (0/10):
            // Minions to her left have Charge, to her right Taunt. Flying Monkey: a 4/2 Charge (facts tags).
            register(39282, "KARA_04_01h", Plain);
            register(39281, "KARA_04_02hp", card => {
                Actions.BossRules.MarkStandingTrigger(card);
                card.PlayAvailabilityPredicate = (c, _) => !DorotheeAlive(c) && !DorotheeAlive(c.Opponent);
                card.Power = new Power {
                    PowerTask = new DamageTask(20, EntityType.OP_HERO),
                    Trigger = new Trigger(TriggerType.GAME_START) { RemoveAfterTriggered = true, SingleTask = new SummonOpTask(Dorothee) }
                };
                Plain(card);
            });
            register(39280, Dorothee, card => {
                // Restless: a minion's side changes whenever the board moves, so both auras look again at each update.
                card.Power = new Power { Aura = new MultiAura(
                    new Aura(AuraType.BOARD, Effects.Charge) { Restless = true, Condition = new SelfCondition(p => DorotheeSide(p) < 0) },
                    new Aura(AuraType.BOARD, Effects.TauntEff) { Restless = true, Condition = new SelfCondition(p => DorotheeSide(p) > 0) }) };
                Plain(card);
            });
            register(39526, "KARA_04_05", Plain);

            // Terestian Illhoof. Dark Pact (passive): Only Icky Imps can damage Illhoof (Actions.CombatRules.PreventsHeroDamage;
            // fatigue still does, so a fight with no Imps left ends). Icky Imp (1, 1/1): Deathrattle: Resummon this minion and
            // Illhoof loses 2 Health. Many Imps! (2): Summon 2 Icky Imps. Summon Kil'rek (4): a 2/6 Taunt Demon. Shadow Volley
            // (6): Deal 3 damage to all non-Demon minions. Steal Life (6): Deal 5 damage. Restore 5 Health to your hero.
            register(39644, "KARA_09_01", Plain);
            register(39645, DarkPact, card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                Plain(card);
            });
            register(39643, IckyImp, card => {
                card.Power = new Power { DeathrattleTask = ComplexTask.Create(
                    new SummonTask(IckyImp, SummonSide.DEATHRATTLE),
                    new CustomTask((game, controller, source, target, stack) => {
                        // Illhoof, on whichever side he is, as 2 damage from the Imp (the one source Dark Pact lets through).
                        foreach (var hero in new[] { controller.Hero, controller.Opponent.Hero })
                            if (HasDarkPact(hero) && !hero.IsDead) Actions.Generic.DamageCharFunc((IPlayable)source, hero, 2, false);
                    })) };
                Plain(card);
            });
            register(39646, "KARA_09_03", card => Summoner(card, new SummonTask(IckyImp, 2)));
            register(39662, "KARA_09_05", card => Summoner(card, new SummonTask("KARA_09_08")));
            register(39864, "KARA_09_08", Plain);
            register(39663, "KARA_09_06", card => Untargeted(card, ComplexTask.Create(
                new IncludeTask(EntityType.ALLMINIONS),
                new FilterStackTask(SelfCondition.IsNotRace(Race.DEMON)),
                new DamageTask(3, EntityType.STACK, true))));
            register(39664, "KARA_09_07", card => Targeted(card, ComplexTask.Create(
                new DamageTask(5, EntityType.TARGET, true),
                new HealTask(5, EntityType.HERO))));

            // Netherspite (without the portals). Nether Rage (2): Give your hero +3 Attack this turn. Nether Breath (4): Change
            // the Health of all enemy minions to 1. Empowerment (2): Give your hero +8 Attack this turn. Terrifying Roar (3):
            // Return an enemy minion to your opponent's hand.
            register(39678, "KARA_08_01", Plain);
            register(39680, "KARA_08_02", card => Untargeted(card, new AddEnchantmentTask("KARA_08_02e", EntityType.HERO)));
            register(39961, "KARA_08_02e", card => OneTurn(card, 3));
            register(39681, "KARA_08_03", card => Untargeted(card, new AddEnchantmentTask("KARA_08_03e", EntityType.OP_MINIONS)));
            register(40024, "KARA_08_03e", card => Enchantment(card, Effects.SetMaxHealth(1)));
            register(39682, "KARA_08_04", card => Untargeted(card, new AddEnchantmentTask("KARA_08_04e", EntityType.HERO)));
            register(39741, "KARA_08_04e", card => OneTurn(card, 8));
            register(39683, "KARA_08_05", card => Targeted(card, new ReturnHandTask(EntityType.TARGET), PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));

            // Nightbane. Manastorm (passive): Players start with 10 Mana Crystals (both are set to 10 at the start of each turn).
            register(39665, "KARA_11_01", Plain);
            register(39667, "KARA_11_02", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Trigger = new Trigger(TriggerType.TURN_START) {
                    EitherTurn = true,
                    SingleTask = new CustomTask((game, controller, source, target, stack) => {
                        Fill(controller);
                        Fill(controller.Opponent);
                    }) } };
                Plain(card);
            });

            // Shade of Aran. Ley Lines (passive): Both players have Spell Damage +3.
            register(39668, "KARA_12_01", Plain);
            register(39669, "KARA_12_02", card => {
                Actions.PassiveHeroPowerRules.Mark(card);
                card.Power = new Power { Aura = new Aura(AuraType.CONTROLLERS, new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 3)) };
                Plain(card);
            });
            // Flame Wreath (3): Secret: When an enemy attacks, deal 5 damage to all other enemies (Spell Damage counts, so
            // with Ley Lines it is 8).
            register(40005, "KARA_12_03", card => {
                card.Power = new Power { Trigger = new Trigger(TriggerType.ATTACK) {
                    TriggerSource = TriggerSource.ENEMY,
                    SingleTask = ComplexTask.Secret(
                        new IncludeTask(EntityType.ENEMIES, new[] { EntityType.TARGET }),
                        new DamageTask(5, EntityType.STACK, true)) } };
                Plain(card);
            });

            // Nazra Wildaxe. The Horde (2): Summon a 3/2 Orc.
            register(39770, "KARA_13_01", Plain);
            register(39771, "KARA_13_02", card => Summoner(card, new SummonTask("KARA_13_03")));
            register(39772, "KARA_13_03", Plain);
        }

        private static bool DorotheeAlive(Controller c) =>
            c.BoardZone.AnyInteractable(m => m.Card.IsSameCardAs(Cards.FromId(Dorothee)) && !m.IsDead);

        // Where a minion stands from its side's Dorothee: below 0 to her left, above 0 to her right, 0 for her or none.
        private static int DorotheeSide(IPlayable p)
        {
            if (!(p is Minion m) || m.Card.IsSameCardAs(Cards.FromId(Dorothee))) return 0;
            foreach (var d in m.Controller.BoardZone.Interactable)
                if (d.Card.IsSameCardAs(Cards.FromId(Dorothee)) && !d.IsSilenced)
                    return m.ZonePosition.CompareTo(d.ZonePosition);
            return 0;
        }

        private static void OneTurn(Card card, int attack)
        {
            card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(attack)) { IsOneTurnEffect = true } };
            Plain(card);
        }

        // Ten Mana Crystals; a turn's gain past the cap refills nothing new.
        private static void Fill(Controller controller)
        {
            if (controller.BaseMana >= 10) return;
            controller.BaseMana = 10;
        }
    }
}
