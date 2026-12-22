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
    // Remix: Forged in the Barrens without Demon Hunter and Death Knight cards. Frenzy and ranked spells live here.
    internal static partial class RemixBarrens
    {
        // Ranked spells: rank 2 from 5 Mana Crystals, rank 3 from 10. The card in hand changes at the start of a turn
        // and the cast reads the crystals too, so ramp applies at once.
        private static void Ranked(Remix2019Registrar R, (int Dbf, string Id)[] ranks,
            Action<Game, Controller, IEntity, IPlayable, int> effect, Action<Card> more = null)
        {
            for (int i = 0; i < ranks.Length; i++)
            {
                int own = i + 1;
                R.Card(ranks[i].Dbf, ranks[i].Id, new Power
                {
                    PowerTask = Run((game, controller, source, target, stack) =>
                        effect(game, controller, source, target,
                            Math.Max(own, controller.BaseMana >= 10 ? 3 : controller.BaseMana >= 5 ? 2 : 1))),
                    Trigger = own == 3 ? null : new Trigger(TriggerType.TURN_START)
                    {
                        TriggerActivation = TriggerActivation.HAND,
                        TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = Run((game, controller, source, target, stack) =>
                        {
                            var held = (IPlayable)source;
                            int rank = controller.BaseMana >= 10 ? 3 : controller.BaseMana >= 5 ? 2 : 1;
                            if (rank > own && held.Zone == controller.HandZone)
                                Generic.ChangeEntityBlock.Invoke(controller, held, Cards.FromId(ranks[rank - 1].Id), false);
                        })
                    }
                }, more);
            }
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
            Caverns(R);
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(62701, "BAR_020", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                var enemies = new ICharacter[] { controller.Opponent.Hero }.Concat(Foes(controller)).ToArray();
                Adventures.DungeonRun.BossHelpers.ForcedAttack(me, Pick(game, enemies));
            }) });
            R.Card(62702, "BAR_021", new Power { Trigger = Frenzy((game, controller, me) => controller.Hero.GainArmor(me, me.Damage)) });
            R.Card(62703, "BAR_022", new Power { Trigger = Frenzy((game, controller, me) =>
                AddToHand(controller, me, Pick(game, ClassPool(game, me, controller.BaseClass, IsSpell)))) });
            R.Card(62705, "BAR_024", new Power { Trigger = Frenzy((game, controller, me) => Damage(me, controller.Opponent.Hero, 3)) });
            R.Card(62706, "BAR_025", new Power { Trigger = Frenzy((game, controller, me) => me.HasDivineShield = true) });
            R.Card(62744, "BAR_026", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                controller.Hero.TakeHeal((IPlayable)source, 4)) });
            R.Card(62745, "BAR_027", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                Damage(source, controller.Hero, 5)) });
            R.Card(63070, "BAR_042", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var spells = controller.DeckZone.Where(c => c is Spell).ToArray();
                if (spells.Length == 0) return;
                int cost = spells.Max(c => c.Cost);
                Draw(game, controller, c => c is Spell && c.Cost == cost);
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                if (pool.Length > 0) Summon(game, controller, source, Pick(game, pool));
            }) });
            R.Card(62481, "BAR_060", new Power { PowerTask = new SummonTask("BAR_060t", SummonSide.RIGHT) });
            R.Keep(63189, "BAR_060t");
            R.Card(62482, "BAR_061", new Power { PowerTask = new AddEnchantmentTask("BAR_061e", EntityType.WEAPON) });
            R.Token(63379, "BAR_061e", new Power { Enchant = new Enchant(Effects.Attack_N(1)) });
            R.Card(62483, "BAR_062", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.ControlMurloc(source))
                    Enchant(game, source, "BAR_062e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.ControlMurloc));
            R.Token(62579, "BAR_062e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(62484, "BAR_063", new Power { Trigger = new Trigger(TriggerType.AFTER_SUMMON)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if ((target as Minion ?? game.CurrentEventData?.EventSource as Minion) is Minion m && m != source
                        && m.IsRace(Race.MURLOC)) Enchant(game, source, "BAR_063e", m);
                })
            } });
            R.Token(62492, "BAR_063e", new Power { Enchant = new Enchant(Effects.Attack_N(1), new Effect(GameTag.RUSH, EffectOperator.SET, 1)) });
            R.Card(62485, "BAR_064", new Power { PowerTask = new AddEnchantmentTask("BAR_064e", EntityType.HERO) });
            R.Token(63707, "BAR_064e", new Power
            {
                Enchant = new Enchant(new Effect(GameTag.SPELLPOWER, EffectOperator.ADD, 2)) { IsOneTurnEffect = true },
                Trigger = new Trigger(TriggerType.AFTER_CAST)
                {
                    TriggerSource = TriggerSource.FRIENDLY,
                    SingleTask = RemoveEnchantmentTask.Task
                }
            });
            R.Card(62486, "BAR_065", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, ClassPool(game, source, controller.BaseClass, IsSpell))) });
            R.Card(62548, "BAR_069", new Power { PowerTask = new DamageTask(6, EntityType.SOURCE) });
            R.Card(62549, "BAR_070", new Power { Trigger = Frenzy((game, controller, me) =>
                Summon(game, controller, me, me.Card)) });
            R.Card(62550, "BAR_071", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                var foes = Foes(controller);
                if (foes.Length > 0) Pick(game, foes).Destroy();
            }) });
            R.Card(62581, "BAR_072", new Power { DeathrattleTask = new SummonTask("BAR_072t", SummonSide.DEATHRATTLE) });
            R.Keep(62589, "BAR_072t");
            R.Card(62582, "BAR_073", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                foreach (var other in Mine(controller).Where(m => m != me)) Enchant(game, me, "BAR_073e", other);
            }) });
            R.Token(63241, "BAR_073e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Card(62583, "BAR_074", new Power { Trigger = new Trigger(TriggerType.DRAW)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if ((target ?? game.CurrentEventData?.EventSource as IPlayable) is IPlayable drawn
                        && drawn.Zone == controller.Opponent.HandZone && drawn.Cost < 10)
                        Enchant(game, source, "BAR_074e", drawn);
                })
            } }, card => card.SetPrintedCantAttack());
            R.Token(65555, "BAR_074e", new Power { Enchant = new Enchant(Effects.AddCost(1)) });
            R.Card(62584, "BAR_075", new Power { Trigger = new Trigger(TriggerType.CAST_SPELL)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new AddEnchantmentTask("BAR_075e", EntityType.MINIONS)
            } }, card => card.SetPrintedCantAttack());
            R.Token(63255, "BAR_075e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(62585, "BAR_076", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_MINION)
            {
                TriggerSource = TriggerSource.ENEMY,
                SingleTask = new SummonTask("BAR_076t", SummonSide.DEFAULT)
            } }, card => card.SetPrintedCantAttack());
            R.Keep(63256, "BAR_076t");
            R.Card(62586, "BAR_077", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                string[] posts = { "BAR_074", "BAR_075", "BAR_076" };
                // Watch Posts summoned this game, played or not.
                int summoned = game.HistoryFacts.Query.Summons().Count(f => f.ControllerId == controller.Id
                    && game.HistoryEntity(f.EntityId) is IPlayable summoned && posts.Any(post => summoned.Card.IsSameCardAs(Cards.FromId(post))));
                for (int i = 0; i < summoned; i++) Summon(game, controller, source, Cards.FromId("BAR_077t"));
            }) });
            R.Keep(63534, "BAR_077t");
            R.Card(62587, "BAR_078", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                foreach (var foe in Foes(controller)) Damage(me, foe, me.AttackDamage);
            }) });
            R.Card(63381, "BAR_082", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
                { Condition = new SelfCondition(p => p.Card[GameTag.DEATHRATTLE] > 0) } });
            R.Card(63726, "BAR_430", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var secret in controller.Opponent.SecretZone.ToArray())
                {
                    if (controller.SecretZone.IsFull) break;
                    if (controller.SecretZone.Any(s => s.Card.IsSameCardAs(secret.Card))) continue;
                    Generic.CastSpell.Invoke(controller, game, (Spell)Entity.FromCard(controller, secret.Card), null, 0);
                }
            }) });
            R.Card(63250, "BAR_743", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HoldingNatureSpell(source)) Enchant(game, source, "BAR_743e", (IPlayable)source);
            }) }, RemixKit.GlowsWhen(RemixIf.HoldingNatureSpell));
            R.Token(63258, "BAR_743e", new Power { Enchant = new Enchant(Effects.Health_N(2)) });
            R.Card(63252, "BAR_745", new Power { PowerTask = new DamageTask(3, EntityType.HERO) });
            R.Card(63277, "BAR_854", new Power { PowerTask = new AddEnchantmentTask("BAR_854e", EntityType.CONTROLLER) });
            R.Token(63278, "BAR_854e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => p is Minion m && m.IsRace(Race.ELEMENTAL)),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(p => p is Minion m && m.IsRace(Race.ELEMENTAL)))
            } });
            R.Card(63019, "BAR_890", new Power { Trigger = new Trigger(TriggerType.SECRET_REVEALED)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new AddEnchantmentTask("BAR_890e", EntityType.SOURCE)
            } });
            R.Token(63427, "BAR_890e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
        }

        private static void Druid(Remix2019Registrar R)
        {
            R.Card(63021, "BAR_533", new Power { PowerTask = new SummonTask("BAR_533t", 2) });
            R.Keep(63026, "BAR_533t");
            R.Card(63027, "BAR_534", new Power { PowerTask = new AddEnchantmentTask("BAR_534e", EntityType.MINIONS) });
            R.Token(63028, "BAR_534e", new Power { Enchant = new Enchant(Effects.Attack_N(1), Effects.Health_N(3)) });
            R.Card(63029, "BAR_535", new Power { DeathrattleTask = new ArmorTask(5) });
            Ranked(R, new[] { (63030, "BAR_536"), (63031, "BAR_536t"), (63032, "BAR_536t2") }, (game, controller, source, target, rank) =>
                Draw(game, controller, c => c.Card.IsRace(Race.BEAST), card =>
                {
                    for (int i = 0; i < rank; i++) Enchant(game, source, "BAR_536e", card);
                }));
            R.Token(63636, "BAR_536e", new Power { Enchant = new Enchant(Effects.ReduceCost(1)) });
            R.Card(63033, "BAR_537", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(p => p is Minion m && m.HasTaunt && !p.Game.HistoryFacts.Query
                    .Plays(p.Game.HistoryFacts.Query.ThisTurn).Any(play => play.ControllerId == p.Controller.Id
                        && p.Game.HistoryEntity(play.EntityId)?.Card[GameTag.TAUNT] > 0)),
                Restless = true
            } });
            R.Card(63038, "BAR_538", new Power { Trigger = Frenzy((game, controller, me) =>
                Generic.ChangeEntityBlock.Invoke(controller, me, Cards.FromId("BAR_538t"), true)) });
            R.Keep(63039, "BAR_538t");
            R.Card(63042, "BAR_540", new Power { Trigger = new Trigger(TriggerType.DEATH)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                Condition = new SelfCondition(p => p is Minion m && m.HasTaunt),
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(target is Minion dead) || dead == source) return;
                    Summon(game, controller, source, dead.Card,
                        with: born => born.HasTaunt = false);
                })
            } });
            R.Card(63114, "BAR_549", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                Enchant(game, source, "BAR_549e", minion);
                if (minion.HasTaunt) AddToHand(controller, source, minion.Card);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Token(63115, "BAR_549e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Card(63227, "BAR_720", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || !School(spell.Card, Nature)) return;
                    var others = Mine(controller).Where(m => m != source).ToArray();
                    if (others.Length > 0) Enchant(game, source, "BAR_720e", Pick(game, others));
                })
            } });
            R.Token(63228, "BAR_720e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
        }

        private static void Hunter(Remix2019Registrar R)
        {
            R.Card(62750, "BAR_030", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Discover(game, controller, source, Remix2019.Pool(game, source, c => (c.Class == CardClass.HUNTER
                    || c.Class == CardClass.NEUTRAL) && (IsMinion(c) && c.IsRace(Race.BEAST) || IsSpell(c) && c.IsSecret
                    || c.Type == CardType.WEAPON)))) });
            R.Card(62811, "BAR_031", new Power { Trigger = Frenzy((game, controller, me) =>
            {
                var copy = Entity.FromCard(controller, me.Card);
                Enchant(game, me, "BAR_037e", copy);
                Generic.ShuffleIntoDeck(controller, me, copy);
            }) });
            R.Card(62812, "BAR_032", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!(target is Minion minion)) return;
                int amount = 6 + controller.CurrentSpellPower, excess = amount - minion.Health;
                Damage(source, minion, amount);
                if (excess > 0) Damage(source, controller.Opponent.Hero, excess);
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            AtStart(R, 62813, "BAR_033", (game, controller, source) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray())
                    Enchant(game, source, "BAR_033e", minion);
            });
            R.Token(65147, "BAR_033e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            Ranked(R, new[] { (63002, "BAR_034"), (63003, "BAR_034t"), (63004, "BAR_034t2") }, (game, controller, source, target, rank) =>
                Summon(game, controller, source, Cards.FromId("BAR_034t" + (rank + 2))));
            R.Keep(65328, "BAR_034t3");
            R.Keep(65329, "BAR_034t4");
            R.Keep(65330, "BAR_034t5");
            R.Card(63007, "BAR_035", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = new SummonTask("BAR_035t", SummonSide.RIGHT)
            } });
            R.Card(63088, "BAR_037", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                DiscoverFromDeck(game, controller, source, c => c is Minion && c.Card.IsRace(Race.BEAST), (g, c, s, chosen) =>
                {
                    foreach (var copy in c.DeckZone.Concat(c.HandZone).Concat(c.BoardZone.Interactable)
                        .Where(x => x.Card.IsSameCardAs(chosen.Card)).ToArray())
                        Enchant(g, s, "BAR_037e", copy);
                })) });
            R.Token(63460, "BAR_037e", new Power { Enchant = new Enchant(Effects.Attack_N(2), Effects.Health_N(1)) });
            R.Card(63010, "BAR_038", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion beast) || !beast.IsRace(Race.BEAST)
                        || controller.BoardZone.IsFull) return;
                    var found = controller.DeckZone.Where(c => c is Minion m && m.IsRace(Race.BEAST) && c.Cost == beast.Cost - 1)
                        .ToArray();
                    if (found.Length == 0) return;
                    var one = (Minion)controller.DeckZone.Remove(Pick(game, found));
                    Generic.SummonBlock.Invoke(game, one, -1, source);
                })
            } });
            R.Card(63195, "BAR_801", new Power { PowerTask = ComplexTask.Create(new DamageTask(1, EntityType.TARGET, true),
                new SummonTask("BAR_035t", SummonSide.SPELL)) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
        }

        private static void Mage(Remix2019Registrar R)
        {
            Ranked(R, new[] { (62804, "BAR_305"), (62805, "BAR_305t"), (62806, "BAR_305t2") }, (game, controller, source, target, rank) =>
            {
                foreach (var foe in Some(game, Foes(controller), rank)) foe.IsFrozen = true;
            });
            R.Card(63056, "BAR_541", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 2, true);
                Discover(game, controller, source, ClassPool(game, source, CardClass.MAGE, IsSpell));
            }) }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0)));
            R.Card(63057, "BAR_542", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 2; i++)
                    if (Generic.Draw(controller) is Spell)
                        controller.UsedMana = Math.Max(0, controller.UsedMana - 2);
            }) });
            R.Card(63062, "BAR_546", new Power { PowerTask = new AddEnchantmentTask("BAR_546e", EntityType.CONTROLLER) });
            R.Token(63063, "BAR_546e", new Power { Aura = new Aura(AuraType.HERO, new Effect(GameTag.HEROPOWER_DAMAGE, EffectOperator.ADD, 1)) });
            R.Card(63261, "BAR_748", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var foes = Foes(controller);
                if (foes.Any(m => m.IsFrozen))
                    foreach (var foe in foes.Where(m => m.IsFrozen)) Damage(source, foe, 4);
                foreach (var foe in foes.Where(m => !m.IsFrozen)) foe.IsFrozen = true;
            }) });
            R.Card(63553, "BAR_812", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.ENEMY,
                Condition = new SelfCondition(p => p.Game.CurrentEventData?.EventTarget is Minion m && m.Controller != p.Controller),
                SingleTask = ComplexTask.Secret(new SummonTask("CS2_033", SummonSide.SPELL))
            } });
            R.Card(63112, "BAR_888", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventSource is Spell spell && School(spell.Card, Frost))
                        Summon(game, controller, source, Cards.FromId("BAR_888t"));
                })
            } });
            R.Keep(63631, "BAR_888t");
        }
    }
}
