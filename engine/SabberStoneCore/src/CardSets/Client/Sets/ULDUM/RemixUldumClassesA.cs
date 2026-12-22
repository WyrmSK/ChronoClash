using System;
using System.Collections.Generic;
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
    // Remix: Saviors of Uldum Druid, Hunter, Mage, Paladin and Priest cards.
    internal static class RemixUldumClassesA
    {
        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Druid(R);
            Hunter(R);
            Mage(R);
            Paladin(R);
            Priest(R);
        }

        private static ISimpleTask Run(Action<Game, Controller, IEntity, IPlayable, TaskStack> run) => new CustomTask(run);

        private static void Druid(Remix2019Registrar R)
        {
            // BEEEES!!!: four 1/1 Bees that attack the chosen minion.
            R.Card(53551, "ULD_134", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 4 && !controller.BoardZone.IsFull; i++)
                {
                    var bee = (Minion)Entity.FromCard(controller, Cards.FromId("ULD_134t"));
                    Generic.SummonBlock.Invoke(game, bee, -1, source);
                    var victim = (Minion)target;
                    if (bee.Zone == controller.BoardZone && victim.Zone == victim.Controller.BoardZone
                        && !victim.ToBeDestroyed && victim.Health > 0)
                        BossHelpers.ForcedAttack(bee, victim);
                }
            }) });

            // Hidden Oasis: Choose One - a 6/6 Ancient with Taunt; or restore 12 Health.
            R.Card(53576, "ULD_135", new Power());
            R.Token(53578, "ULD_135a", new Power { PowerTask = new SummonTask("ULD_135at", SummonSide.SPELL) });
            R.Token(53579, "ULD_135b", new Power { PowerTask = new HealTask(12, EntityType.TARGET) });

            // Worthy Expedition: Discover a Choose One card.
            R.Card(53596, "ULD_136", new Power { PowerTask = new DiscoverTask(CardType.INVALID,
                tagValueCriteria: (GameTag.CHOOSE_ONE, RelaSign.EQ, 1)) });

            // Garden Gnome.
            R.Card(53613, "ULD_137", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.HoldingBigSpell(source)) return;
                new SummonTask("ULD_137t", SummonSide.RIGHT).Process(game, controller, source, null, new TaskStack());
                new SummonTask("ULD_137t", SummonSide.LEFT).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingBigSpell));

            // Anubisath Defender: costs (0) if you've cast a spell that costs (5) or more this turn (Arcane Tyrant's rule).
            R.Card(53615, "ULD_138", new Power { Aura = new AdaptiveCostEffect(0, TriggerType.CAST_SPELL, TriggerSource.FRIENDLY,
                SelfCondition.IsPlayedCost(5, RelaSign.GEQ)) });

            // Elise the Enlightened: with no duplicates, duplicate your hand.
            R.Card(53620, "ULD_139", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoDuplicatesInDeck(source)) return;
                foreach (var card in controller.HandZone.ToArray())
                {
                    if (controller.HandZone.IsFull) break;
                    Generic.Copy(controller, source, card, Zone.HAND);
                }
            }) }, RemixKit.GlowsWhen(RemixIf.NoDuplicatesInDeck));

            // Overflow: restore 5 Health to all characters, draw 5.
            R.Card(53979, "ULD_273", new Power { PowerTask = ComplexTask.Create(new HealTask(5, EntityType.ALL), new DrawTask(5)) });

            // Oasis Surger: Rush. Choose One - +2/+2; or summon a copy of this.
            R.Card(54489, "ULD_292", new Power());
            R.Token(54581, "ULD_292a", new Power { PowerTask = new AddEnchantmentTask("ULD_292ae", EntityType.SOURCE) });
            R.Token(54582, "ULD_292b", new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE, randomFlag: false, addToStack: false) });
            R.Token(54583, "ULD_292ae", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
        }

        private static void Hunter(Remix2019Registrar R)
        {
            // Ramkahen Wildtamer: copy a random Beast in your hand.
            R.Card(53917, "ULD_151", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var beasts = controller.HandZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).ToArray();
                if (beasts.Length == 0 || controller.HandZone.IsFull) return;
                game.OnRandomHappened(true);
                Generic.Copy(controller, source, beasts[game.Random.Next(beasts.Length)], Zone.HAND);
            }) });

            // Hyena Alpha.
            R.Card(53922, "ULD_154", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!SecretRules.Controls(controller)) return;
                new SummonTask("ULD_154t", SummonSide.RIGHT).Process(game, controller, source, null, new TaskStack());
                new SummonTask("ULD_154t", SummonSide.LEFT).Process(game, controller, source, null, new TaskStack());
            }) }, SecretRules.GlowsWithSecret);

            // Dinotamer Brann.
            R.Card(53926, "ULD_156", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.NoDuplicatesInDeck(source))
                    new SummonTask("ULD_156t3", SummonSide.RIGHT).Process(game, controller, source, null, new TaskStack());
            }) }, RemixKit.GlowsWhen(RemixIf.NoDuplicatesInDeck));

            // Wild Bloodstinger: summon a minion from your opponent's hand, then attack it.
            R.Card(53435, "ULD_212", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var foe = controller.Opponent;
                var minions = foe.HandZone.Where(c => c is Minion).ToArray();
                if (minions.Length == 0 || foe.BoardZone.IsFull) return;
                game.OnRandomHappened(true);
                var pulled = (Minion)minions[game.Random.Next(minions.Length)];
                Generic.RemoveFromZone.Invoke(foe, pulled);
                Generic.SummonBlock.Invoke(game, pulled, -1, source);
                var attacker = (Minion)source;
                if (pulled.Zone == foe.BoardZone && attacker.Zone == controller.BoardZone)
                    BossHelpers.ForcedAttack(attacker, pulled);
            }) });

            // Scarlet Webweaver: a random Beast in your hand costs (5) less.
            R.Card(53609, "ULD_410", new Power { PowerTask = ComplexTask.Create(
                new IncludeTask(EntityType.HAND),
                new FilterStackTask(SelfCondition.IsRace(Race.BEAST)),
                new RandomTask(1, EntityType.STACK),
                new AddEnchantmentTask("ULD_410e", EntityType.STACK)) });
            R.Token(55168, "ULD_410e", new Power { Enchant = new Enchant(Effects.ReduceCost(5)) });

            // Hunter's Pack: a random Hunter Beast, Secret and weapon.
            R.Card(53861, "ULD_429", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Remix2019.AddRandomToHand(game, controller, source,
                    c => c.Class == CardClass.HUNTER && c.Type == CardType.MINION && c.IsRace(Race.BEAST));
                Remix2019.AddRandomToHand(game, controller, source, c => c.Class == CardClass.HUNTER && c.IsSecret);
                Remix2019.AddRandomToHand(game, controller, source,
                    c => c.Class == CardClass.HUNTER && c.Type == CardType.WEAPON);
            }) });

            // Desert Spear: after your hero attacks, summon a 1/1 Locust with Rush.
            R.Card(53860, "ULD_430", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new SummonTask("ULD_430t", SummonSide.SPELL)
            } });

            // Swarm of Locusts.
            R.Card(54424, "ULD_713", new Power { PowerTask = ComplexTask.Repeat(new SummonTask("ULD_430t", SummonSide.SPELL), 7) });
        }

        private static void Mage(Remix2019Registrar R)
        {
            // Puzzle Box of Yogg-Saron: cast 10 random spells.
            R.Card(53442, "ULD_216", new Power { PowerTask = ComplexTask.Repeat(new CastRandomSpellTask(), 10) });

            // Reno the Relicologist: with no duplicates, 10 damage randomly split among all enemy minions.
            R.Card(53778, "ULD_238", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.NoDuplicatesInDeck(source)) return;
                for (int i = 0; i < 10; i++)
                {
                    var alive = controller.Opponent.BoardZone.Interactable
                        .Where(m => !m.ToBeDestroyed && m.Health > 0).ToArray();
                    if (alive.Length == 0) return;
                    RemixKit.Damage(source, RemixKit.Pick(game, alive), 1);
                }
            }) }, RemixKit.GlowsWhen(RemixIf.NoDuplicatesInDeck));

            // Flame Ward: Secret: after a minion attacks your hero, 3 damage to all enemy minions.
            R.Card(53823, "ULD_239", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                Condition = new SelfCondition(attacker => attacker is Minion
                    && attacker.Game.CurrentEventData?.EventTarget == attacker.Controller.Opponent.Hero),
                SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.OP_MINIONS, true))
            } });

            // Arcane Flakmage: after you play a Secret, 2 damage to all enemy minions.
            R.Card(53822, "ULD_240", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = SelfCondition.IsSecret,
                SingleTask = new DamageTask(2, EntityType.OP_MINIONS)
            } });

            // Cloud Prince: with a Secret, deal 6 damage.
            R.Card(54493, "ULD_293", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null && SecretRules.Controls(controller))
                    Generic.DamageCharFunc.Invoke((IPlayable)source, (ICharacter)target, 6, false);
            }) }, SecretRules.GlowsWithSecret);

            // Dune Sculptor: after you cast a spell, add a random Mage minion to your hand.
            R.Card(54408, "ULD_329", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Remix2019.AddRandomToHand(game, controller, source,
                        c => c.Class == CardClass.MAGE && c.Type == CardType.MINION))
            } });

            // Naga Sand Witch: your hand's spells cost (5).
            R.Card(53974, "ULD_435", new Power { PowerTask = ComplexTask.Create(
                new IncludeTask(EntityType.HAND),
                new FilterStackTask(SelfCondition.IsSpell),
                new AddEnchantmentTask("ULD_435e", EntityType.STACK)) });
            R.Token(54413, "ULD_435e", new Power { Enchant = new Enchant(Effects.SetCost(5)) });

            // Ancient Mysteries: draw a Secret from your deck; it costs (0).
            R.Card(54772, "ULD_726", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var secrets = controller.DeckZone.Where(c => c.Card.IsSecret).ToArray();
                if (secrets.Length == 0) return;
                game.OnRandomHappened(true);
                var drawn = Generic.Draw(controller, secrets[game.Random.Next(secrets.Length)]);
                if (drawn != null && drawn.Zone == controller.HandZone)
                    Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_726e"), (IPlayable)source, drawn);
            }) });
            R.Token(55206, "ULD_726e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
        }

        private static void Paladin(Remix2019Registrar R)
        {
            // Pharaoh's Blessing.
            R.Card(53827, "ULD_143", new Power { PowerTask = new AddEnchantmentTask("ULD_143e", EntityType.TARGET) });
            R.Token(53828, "ULD_143e", new Power { Enchant = new Enchant(Effects.Attack_N(4), Effects.Health_N(4),
                Effects.TauntEff,
                new Effect(GameTag.DIVINE_SHIELD, EffectOperator.SET, 1)) });

            // Brazen Zealot: whenever you summon a minion, +1 Attack.
            R.Card(53832, "ULD_145", new Power { Trigger = new Trigger(TriggerType.SUMMON)
            {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                SingleTask = new AddEnchantmentTask("ULD_145e", EntityType.SOURCE)
            } });
            R.Token(53833, "ULD_145e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });

            // Ancestral Guardian.
            R.Keep(53408, "ULD_207");

            // Micro Mummy: at the end of your turn, another random friendly minion +1 Attack.
            R.Card(53445, "ULD_217", new Power { Trigger = new Trigger(TriggerType.TURN_END)
                { SingleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS_NOSOURCE, "ULD_217e") } });

            // Salhet's Pride: draw two 1-Health minions.
            R.Card(54037, "ULD_438", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var small = controller.DeckZone.Where(c => c is Minion && c.Card.Health == 1).ToArray();
                    if (small.Length == 0) return;
                    game.OnRandomHappened(true);
                    Generic.Draw(controller, small[game.Random.Next(small.Length)]);
                }
            }) });

            // Sandwasp Queen.
            R.Card(54038, "ULD_439", new Power { PowerTask = new AddCardTo("ULD_439t", EntityType.HAND, 2) });

            // Tip the Scales: summon 7 Murlocs from your deck.
            R.Card(54427, "ULD_716", new Power { PowerTask = new RecruitTask(7, SelfCondition.IsRace(Race.MURLOC)) });

            // Subdue: set a minion's Attack and Health to 1.
            R.Card(54806, "ULD_728", new Power { PowerTask = new AddEnchantmentTask("ULD_728e", EntityType.TARGET) });
            R.Token(57747, "ULD_728e", new Power { Enchant = new Enchant(Effects.SetAttackHealth(1)) });
        }

        private static void Priest(Remix2019Registrar R)
        {
            // High Priest Amet: whenever you summon a minion, set its Health equal to this minion's.
            R.Card(53929, "ULD_262", new Power { Trigger = new Trigger(TriggerType.SUMMON)
            {
                TriggerSource = TriggerSource.MINIONS_EXCEPT_SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    int health = ((Minion)source).Health;
                    if (target is Minion summoned && health > 0)
                        Generic.AddEnchantmentBlock(game, Cards.FromId("ULD_262e"), (IPlayable)source, summoned, health);
                })
            } });
            R.Token(55242, "ULD_262e", new Power { Enchant = Enchants.Enchants.SetHealthScriptTag });

            // Embalming Ritual.
            R.Card(53932, "ULD_265", new Power { PowerTask = new SetGameTagTask(GameTag.REBORN, 1, EntityType.TARGET) });

            // Grandmummy.
            R.Card(53933, "ULD_266", new Power { DeathrattleTask = ComplexTask.BuffRandomMinion(EntityType.MINIONS, "ULD_266e") });
            R.Token(54003, "ULD_266e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Psychopomp: summon a random friendly minion that died this game, with Reborn.
            R.Card(53935, "ULD_268", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller);
                if (dead.Length == 0 || controller.BoardZone.IsFull) return;
                game.OnRandomHappened(true);
                var again = (Minion)Entity.FromCard(controller, dead[game.Random.Next(dead.Length)]);
                again[GameTag.REBORN] = 1;
                Generic.SummonBlock.Invoke(game, again, -1, source);
            }) });

            // Wretched Reclaimer: destroy a friendly minion, then return it to life with full Health.
            R.Card(53942, "ULD_269", new Power { PowerTask = ComplexTask.Create(
                new SetGameTagTask(GameTag.TAG_SCRIPT_DATA_NUM_1, 0, EntityType.SOURCE),
                Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion victim) || victim.Zone != controller.BoardZone) return;
                    Card card = victim.Card;
                    int slot = victim.ZonePosition;
                    victim.ToBeDestroyed = true;
                    game.DeathProcessingAndAuraUpdate();
                    if (controller.BoardZone.IsFull) return;
                    var again = (Minion)Entity.FromCard(controller, card);
                    Generic.SummonBlock.Invoke(game, again, Math.Min(slot, controller.BoardZone.SlotCount), source);
                })) });

            // Sandhoof Waterbearer: at the end of your turn, restore 5 Health to a damaged friendly character.
            R.Card(53969, "ULD_270", new Power { Trigger = new Trigger(TriggerType.TURN_END) { SingleTask = ComplexTask.Create(
                new IncludeTask(EntityType.FRIENDS),
                new FilterStackTask(SelfCondition.IsDamaged),
                new RandomTask(1, EntityType.STACK),
                new HealTask(5, EntityType.STACK)) } });

            // Holy Ripple: 1 damage to all enemies, restore 1 Health to all friendly characters.
            R.Card(53971, "ULD_272", new Power { PowerTask = ComplexTask.Create(
                new DamageTask(1, EntityType.ENEMIES, true), new HealTask(1, EntityType.FRIENDS)) });

            // Penance: Lifesteal. 3 damage to a minion.
            R.Card(54425, "ULD_714", new Power { PowerTask = new DamageTask(3, EntityType.TARGET, true) });

            // Plague of Death: silence and destroy all minions.
            R.Card(54431, "ULD_718", new Power { PowerTask = ComplexTask.Create(
                new SilenceTask(EntityType.ALLMINIONS), new DestroyTask(EntityType.ALLMINIONS)) });
        }
    }
}
