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
    // Remix: Darkmoon Faire without Demon Hunter and Death Knight cards. Corrupt lives here.
    internal static partial class RemixDarkmoon
    {
        private static bool IsMinion(Card c) => c.Type == CardType.MINION;
        private static bool IsSpell(Card c) => c.Type == CardType.SPELL;

        // Corrupt: playing a card that costs more while this is in your hand turns it into its corrupted form.
        private static Trigger Corrupt(string into) => new Trigger(TriggerType.AFTER_PLAY_CARD)
        {
            TriggerActivation = TriggerActivation.HAND,
            TriggerSource = TriggerSource.FRIENDLY,
            SingleTask = Run((game, controller, source, target, stack) =>
            {
                var holder = (IPlayable)source;
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || played.Id == holder.Id
                    || holder.Zone != controller.HandZone) return;
                if (CostRules.PlayedCost(played) > holder.Cost)
                {
                    var changed = Generic.ChangeEntityBlock.Invoke(controller, holder, Cards.FromId(into), false);
                    // A minion that changes in hand does not start its new hand trigger by itself.
                    // The entity still holds the old printing's cached Attack and Health.
                    if (changed is Minion minion) { minion.DropCachedStats(); changed.ActivatedTrigger?.Remove(); changed.Power?.Trigger?.Activate(changed, TriggerActivation.HAND); }
                }
            })
        };

        private static Power Corruptible(Power power, string into)
        {
            CorruptedForms.Add(into);
            power.Trigger = Corrupt(into);
            return power;
        }

        private static bool Attack(ICharacter c) => c.Health > 0;

        private static ICharacter[] Enemies(Controller controller) => new ICharacter[] { controller.Opponent.Hero }
            .Concat(controller.Opponent.BoardZone.Interactable).Where(Attack).ToArray();

        private static void Split(Game game, Controller controller, IEntity source, int amount, Func<ICharacter[]> targets)
        {
            amount += controller.CurrentSpellPower;
            for (int i = 0; i < amount; i++)
            {
                var alive = targets();
                if (alive.Length == 0) return;
                Damage(source, Pick(game, alive), 1);
            }
        }

        private static void Draw(Game game, Controller controller, Func<IPlayable, bool> match,
            Action<IPlayable> drawn = null)
        {
            var found = controller.DeckZone.Where(match).ToArray();
            if (found.Length == 0) return;
            var card = Generic.Draw(controller, Pick(game, found));
            if (card != null) drawn?.Invoke(card);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Neutrals(R);
            Druid(R);
            Hunter(R);
            Mage(R);
            Paladin(R);
            Priest(R);
            Rogue(R);
            Shaman(R);
            Warlock(R);
            Warrior(R);
            Races(R);
            Left(R);
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Keep(60916, "DMF_044");
            R.Card(61580, "DMF_062", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target != null && controller.NumElementalsPlayedLastTurn > 0) Damage(source, (ICharacter)target, 3);
            }) }, Targets((PlayReq.REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN, 0)));
            R.Card(61616, "DMF_065", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    AddToHand(controller, source, Cards.FromId("DMF_065t"));
                    AddToHand(controller.Opponent, source, Cards.FromId("DMF_065t"));
                }
            }) });
            R.Card(61617, "DMF_065t", new Power { PowerTask = new AddEnchantmentTask("DMF_065e", EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(61618, "DMF_065e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61620, "DMF_066", new Power { PowerTask = ComplexTask.Create(new DamageTask(4, EntityType.HERO), new DamageTask(4, EntityType.OP_HERO)) });
            R.Card(61626, "DMF_069", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Draw(game, controller, c => c is Minion, card => Enchant(game, source, "DMF_069e", card))) });
            R.Token(62045, "DMF_069e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(3)) });
            R.Card(61629, "DMF_070", new Power(), card => card.Tags[SabberStoneCore.Actions.CombatRules.Cleave] = 1);
            R.Card(61639, "DMF_073", Corruptible(new Power(), "DMF_073t"));
            R.Keep(61638, "DMF_073t");
            R.Card(61670, "DMF_078", Corruptible(new Power(), "DMF_078t"));
            R.Keep(61671, "DMF_078t");
            R.Card(61674, "DMF_080", Corruptible(new Power(), "DMF_080t"));
            R.Keep(61675, "DMF_080t");
            R.Card(61676, "DMF_081", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 4);
                if (pool.Length > 0) AddToHand(controller.Opponent, source, Pick(game, pool));
            }) });
            Func<Aura> statue = () => new Aura(AuraType.BOARD_EXCEPT_SOURCE, "DMF_082e");
            R.Card(61677, "DMF_082", Corruptible(new Power { Aura = statue() }, "DMF_082t"));
            R.Card(61678, "DMF_082t", new Power { Aura = statue() });
            R.Token(63484, "DMF_082e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Card(61898, "DMF_091", new Power { PowerTask = new AddEnchantmentTask("DMF_091e2", EntityType.MINIONS_NOSOURCE) });
            R.Token(62046, "DMF_091e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            // Horrendous Growth: the corrupted copy keeps growing.
            R.Card(61685, "DMF_124", Corruptible(new Power(), "DMF_124t"));
            R.Card(62074, "DMF_124t", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    var holder = (IPlayable)source;
                    if (game.CurrentEventData?.EventSource is IPlayable played && played.Id != holder.Id
                        && holder.Zone == controller.HandZone && CostRules.PlayedCost(played) > holder.Cost)
                    {
                        Enchant(game, source, "DMF_091e2", holder);
                    }
                })
            } });
            R.Card(62049, "DMF_125", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.Where(c => c != source).ToArray();
                if (held.Length > 0)
                {
                    int low = held.Min(c => c.Cost);
                    var one = Pick(game, held.Where(c => c.Cost == low).ToArray());
                    Generic.ShuffleIntoDeck(controller, source, controller.HandZone.Remove(one));
                }
                Generic.Draw(controller);
            }) });
            Func<Power> clown = () => new Power { PowerTask = new SummonCopyTask(EntityType.SOURCE) };
            R.Card(60926, "DMF_163", Corruptible(new Power { PowerTask = ComplexTask.Repeat(new SummonCopyTask(EntityType.SOURCE), 2) }, "DMF_163t"));
            R.Card(61624, "DMF_163t", new Power { PowerTask = ComplexTask.Repeat(new SummonCopyTask(EntityType.SOURCE), 6) });
            R.Card(60979, "DMF_174", Corruptible(new Power { PowerTask = new HealTask(4, EntityType.TARGET) }, "DMF_174t"),
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
            R.Card(61623, "DMF_174t", new Power { PowerTask = new DamageTask(4, EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
            R.Card(61297, "DMF_189", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.Where(c => c is Minion && c != source).ToArray();
                if (held.Length > 0) Enchant(game, source, "DMF_189e", Pick(game, held));
            }) });
            R.Token(62110, "DMF_189e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Keep(61298, "DMF_190");
            R.Card(61299, "DMF_191", new Power { DeathrattleTask = new SilenceTask(EntityType.ALLMINIONS) });
            R.Card(60892, "DMF_202", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int minions = controller.HandZone.Count(c => c is Minion && c != source);
                for (int i = 0; i < minions; i++) Summon(game, controller, source, Cards.FromId("DMF_523t"));
            }) });
            R.Keep(61243, "DMF_523t");
            // N'Zoth: one friendly dead minion of each minion type.
            R.Card(60443, "DMF_002", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller).Where(c => c.Races.Count > 0)
                    .GroupBy(c => c.Races[0]).Select(g => Pick(game, g.ToArray())).ToArray();
                foreach (var card in dead) RemixKit.Revive(game, controller, source, card);
            }) });
        }

        private static void Druid(Remix2019Registrar R)
        {
            R.Card(61449, "DMF_057", new Power { PowerTask = ComplexTask.Create(new DamageTask(3, EntityType.TARGET, true),
                    new AddEnchantmentTask("DMF_057e", EntityType.CONTROLLER)) },
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(61456, "DMF_057e", NextSpellDiscount.Mark(Effects.ReduceCost(2), thisTurn: true));
            R.Keep(61460, "DMF_059");
            R.Card(61461, "DMF_060", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Game.HistoryFacts.Query.Plays().Count(play => play.ControllerId == p.Controller.Id
                    && p.Game.HistoryEntity(play.EntityId)?.Card.Type == CardType.SPELL)) });
            // Faire Arborist.
            R.Card(61462, "DMF_061", Corruptible(new Power(), "DMF_061t"));
            R.Card(61463, "DMF_061a", new Power { PowerTask = new DrawTask() });
            R.Card(61464, "DMF_061b", new Power { PowerTask = new SummonTask("DMF_061t2", SummonSide.SPELL) });
            R.Card(61466, "DMF_061t", new Power { PowerTask = ComplexTask.Create(new SummonTask("DMF_061t2", SummonSide.RIGHT), new DrawTask()) });
            R.Keep(61465, "DMF_061t2");
            R.Card(61602, "DMF_730", Corruptible(new Power { PowerTask = new AddEnchantmentTask("DMF_730e", EntityType.HERO) }, "DMF_730t"));
            R.Card(61608, "DMF_730t", new Power { PowerTask = ComplexTask.Create(new AddEnchantmentTask("DMF_730e", EntityType.HERO), new ArmorTask(6)) });
            R.Token(61607, "DMF_730e", new Power { Enchant = new Enchant(Effects.Attack_N(4)) { IsOneTurnEffect = true } });
            R.Card(61604, "DMF_732", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                controller.Hero.GainArmor((IPlayable)source, 8);
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 8);
                if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
            }) });
            R.Card(61606, "DMF_734", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                var others = controller.BoardZone.Interactable.Where(m => m != source && m.Health > 0).ToArray();
                if (others.Length > 0) Enchant(game, source, "DMF_734e", Pick(game, others));
            }) });
            R.Token(67283, "DMF_734e", new Power { DeathrattleTask = new SummonTask("DMF_734", SummonSide.DEATHRATTLE) });
        }

        private static void Hunter(Remix2019Registrar R)
        {
            R.Card(61679, "DMF_083", Corruptible(new Power(), "DMF_083t"));
            R.Keep(61688, "DMF_083t");
            R.Card(61690, "DMF_084", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var dead = Remix2019.FriendlyDead(game, controller).Where(c => c[GameTag.DEATHRATTLE] > 0).ToArray();
                foreach (var card in Some(game, dead, 3)) RemixKit.Revive(game, controller, source, card);
            }) });
            R.Card(61699, "DMF_085", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 4; i++)
                {
                    var alive = Enemies(controller);
                    if (alive.Length > 0) Damage(source, Pick(game, alive), 2);
                }
            }) });
            R.Card(61700, "DMF_086", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = controller.SecretZone.Count; i >= 0; i--)
                    Summon(game, controller, source, Cards.FromId("DMF_086e"));
            }) });
            R.Keep(61701, "DMF_086e");
            R.Card(61702, "DMF_087", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion victim && victim.Health < 0)
                        Damage(source, controller.Opponent.Hero, -victim.Health);
                })
            } });
            R.Card(61842, "DMF_089", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var found = controller.DeckZone.Where(c => c is Minion).ToArray();
                if (found.Length == 0 || controller.BoardZone.IsFull) return;
                var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                Generic.SummonBlock.Invoke(game, one, -1, source);
                Adventures.DungeonRun.BossHelpers.ForcedAttack(one, controller.Opponent.Hero);
                if (one.Zone == controller.BoardZone) one.Destroy();
            }) });
            Func<string, Power> feed = buff => new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var beast in controller.HandZone.OfType<Minion>().Where(m => m.IsRace(Race.BEAST)).ToArray())
                    Enchant(game, source, buff, beast);
            }) };
            R.Card(61846, "DMF_090", Corruptible(feed("DMF_090e2"), "DMF_090t"));
            R.Card(61848, "DMF_090t", feed("DMF_090e"));
            R.Token(61938, "DMF_090e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Token(64463, "DMF_090e2", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(61682, "DMF_122", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, ClassPool(game, source, CardClass.HUNTER, c => IsSpell(c) && c.IsSecret))) });
            R.Card(61683, "DMF_123", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.Secret(Run((game, controller, source, target, stack) =>
                {
                    string[] companions = { "NEW1_032", "NEW1_033", "NEW1_034" };
                    Summon(game, controller, source, Cards.FromId(Pick(game, companions)));
                })),
                // untouchable-ok: the secret counts occupied slots, as the client does.
                Condition = new SelfCondition(p => p.Controller.BoardZone.Count == 2)
            } });
        }

        private static void Mage(Remix2019Registrar R)
        {
            R.Card(61176, "DMF_100", new Power { PowerTask = ComplexTask.Create(new AddCardTo("DMF_100t", EntityType.HAND), new AddCardTo("DMF_100t", EntityType.HAND)) });
            R.Keep(61583, "DMF_100t");
            R.Card(61177, "DMF_101", Corruptible(new Power { PowerTask = new DamageTask(3, EntityType.TARGET) }, "DMF_101t"),
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(61290, "DMF_101t", new Power { PowerTask = new DamageTask(12, EntityType.TARGET) },
                Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(61178, "DMF_102", new Power { Aura = new Aura(AuraType.HAND, Effects.SetCost(1))
            {
                Condition = new SelfCondition(p => p.Card.IsSecret && !p.Game.HistoryFacts.Query
                    .Plays(p.Game.HistoryFacts.Query.ThisTurn)
                    .Any(play => play.ControllerId == p.Controller.Id && p.Game.HistoryEntity(play.EntityId)?.Card.IsSecret == true)),
                Restless = true
            } });
            R.Card(61179, "DMF_103", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Split(game, controller, source, 10, () => Enemies(controller))) });
            R.Card(61180, "DMF_104", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = controller.NumElementalsPlayedLastTurn; i >= 0; i--)
                    Summon(game, controller, source, Cards.FromId("DMF_104t"));
            }) });
            R.Keep(61695, "DMF_104t");
            void Toss(Game game, Controller controller, IEntity source, int times)
            {
                for (int i = 0; i < times; i++)
                    Discover(game, controller, source, ClassPool(game, source, CardClass.MAGE, c => IsSpell(c) && c.IsSecret),
                        ChoiceAction.STACK, Run((g, c, s, chosen, st) => Generic.CastSpell.Invoke(c, g, (Spell)chosen, null, 0)));
            }
            R.Card(61291, "DMF_105", Corruptible(new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Toss(game, controller, source, 1)) }, "DMF_105t"));
            R.Card(61292, "DMF_105t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Toss(game, controller, source, 2)) });
            R.Card(61584, "DMF_106", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (SecretRules.Controls(controller)) Summon(game, controller, source, ((IPlayable)source).Card);
            }) }, SecretRules.GlowsWithSecret);
        }
    }
}
