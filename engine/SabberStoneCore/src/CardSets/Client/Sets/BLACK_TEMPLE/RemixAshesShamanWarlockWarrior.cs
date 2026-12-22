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

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixAshes
    {
        private static bool CastSpellLastTurn(Controller controller) => RemixIf.SpellLastTurn(controller.Hero);

        private static Minion[] AllMinions(Game game) => game.CurrentPlayer.BoardZone.Interactable
            .Concat(game.CurrentPlayer.Opponent.BoardZone.Interactable).ToArray();

        private static bool IsDemon(IPlayable card) => card is Minion && card.Card.IsRace(Race.DEMON);

        private static void Shaman(Remix2019Registrar R)
        {
            // Serpentshrine Portal.
            R.Card(56411, "BT_100", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Damage(source, (ICharacter)target, 3, true);
                var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 3,
                    PoolDestination.Summon);
                if (minions.Length > 0) Summon(game, controller, source, Pick(game, minions));
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY));

            // Vivid Spores.
            R.Card(56412, "BT_101", new Power { PowerTask = new AddEnchantmentTask("BT_101e", EntityType.MINIONS) });
            R.Token(57684, "BT_101e", new Power { DeathrattleTask = new CopyTask(EntityType.SOURCE, Zone.PLAY) });

            // Boggspine Knuckles.
            R.Card(56413, "BT_102", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = new TransformMinionTask(EntityType.MINIONS, 1)
            } });

            // Bogstrok Clacker.
            R.Card(56417, "BT_106", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var line = controller.BoardZone.ToArray(); // untouchable-ok: adjacency is by position; skipped below
                int at = Array.IndexOf(line, (Minion)source);
                foreach (var i in new[] { at - 1, at + 1 })
                    if (i >= 0 && i < line.Length && !line[i].Untouchable)
                        new TransformMinionTask(EntityType.TARGET, 1)
                            .Process(game, controller, source, line[i], new TaskStack());
            }) });

            // Lady Vashj and Vashj Prime.
            R.Card(56420, "BT_109", new Power { DeathrattleTask = new AddCardTo("BT_109t", EntityType.DECK) });
            R.Card(56626, "BT_109t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var spells = controller.DeckZone.Where(c => c is Spell).ToArray();
                    if (spells.Length == 0) return;
                    var drawn = Generic.Draw(controller, Pick(game, spells));
                    if (drawn != null && drawn.Zone == controller.HandZone) Enchant(game, source, "BT_109te", drawn);
                }
            }) });
            R.Token(57554, "BT_109te", new Power { Enchant = new Enchant(Effects.ReduceCost(3)) });

            // Torrent.
            R.Card(56467, "BT_110", new Power
            {
                Aura = new AdaptiveCostEffect(p => CastSpellLastTurn(p.Controller) ? 3 : 0),
                PowerTask = new DamageTask(8, EntityType.TARGET, true)
            }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Totemic Reflection.
            R.Card(56470, "BT_113", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Enchant(game, source, "BT_113e", target);
                var owner = target.Controller;
                if (target.Card.IsRace(Race.TOTEM) && !owner.BoardZone.IsFull && !controller.BoardZone.IsFull)
                    Generic.Copy(controller, source, target, Zone.PLAY);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Token(57525, "BT_113e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Shattered Rumbler.
            R.Card(56471, "BT_114", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.SpellLastTurn(source)) return;
                foreach (var minion in AllMinions(game).Where(m => m != source)) Damage(source, minion, 2);
            }) }, RemixKit.GlowsWhen(RemixIf.SpellLastTurn));

            // Marshspawn.
            R.Card(56472, "BT_115", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.SpellLastTurn(source))
                    new DiscoverTask(CardType.SPELL).Process(game, controller, source, null, stack);
            }) }, RemixKit.GlowsWhen(RemixIf.SpellLastTurn));

            // The Lurker Below: on a kill, on to a neighbor.
            R.Card(57619, "BT_230", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var victim = target as Minion;
                IPlayable from = (IPlayable)source;
                while (victim != null)
                {
                    var line = victim.Controller.BoardZone.ToArray(); // untouchable-ok: neighbors are by position
                    int at = Array.IndexOf(line, victim);
                    var beside = new[] { at - 1, at + 1 }.Where(i => i >= 0 && i < line.Length).Select(i => line[i])
                        .Where(m => !m.Untouchable && m.Health > 0 && !m.ToBeDestroyed).ToArray();
                    // remix 8.55: each shot leaves from the minion the last one killed, so the chain reads on the board.
                    using (game.History ? game.PowerHistory.Cue("ReuseFX_Frost_Missile_Snowball_Medium_Fast_Super_Simultaneous:4fecda861d7d78b4186c3a3c3091c1e5", from, victim) : null)
                        Damage(source, victim, 3);
                    from = victim;
                    victim = (victim.Health <= 0 || victim.ToBeDestroyed) && beside.Length > 0
                        ? Pick(game, beside) : null;
                }
            }) }, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
        }

        private static void Warlock(Remix2019Registrar R)
        {
            // Keli'dan the Breaker.
            R.Card(57326, "BT_196", new Power
            {
                Trigger = new Trigger(TriggerType.DRAW)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = Run((game, controller, source, target, stack) =>
                        ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_1] = game.Turn)
                },
                PowerTask = Run((game, controller, source, target, stack) =>
                {
                    if (RemixIf.MarkedThisTurn(source))
                        foreach (var minion in AllMinions(game).Where(m => m != source)) minion.Destroy();
                    else if (target is Minion chosen) chosen.Destroy();
                })
            }, RemixKit.GlowsWhen(RemixIf.MarkedThisTurn, Needs(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET)));

            // Unstable Felbolt.
            R.Card(57149, "BT_199", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var own = controller.BoardZone.Interactable.ToArray();
                Damage(source, (ICharacter)target, 3, true);
                if (own.Length > 0) Damage(source, Pick(game, own), 3, true);
            }) }, Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));

            // Hand of Gul'dan.
            R.Card(56501, "BT_300", new Power
            {
                PowerTask = new DrawTask(3),
                Trigger = new Trigger(TriggerType.DISCARD)
                {
                    TriggerActivation = TriggerActivation.HAND,
                    TriggerSource = TriggerSource.SELF,
                    SingleTask = new DrawTask(3)
                }
            });

            // Nightshade Matron.
            R.Card(56502, "BT_301", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var held = controller.HandZone.ToArray();
                if (held.Length == 0) return;
                int top = held.Max(c => c.Cost);
                Generic.DiscardBlock.Invoke(controller, Pick(game, held.Where(c => c.Cost == top).ToArray()));
            }) });

            // The Dark Portal.
            R.Card(56511, "BT_302", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var minions = controller.DeckZone.Where(c => c is Minion).ToArray();
                if (minions.Length == 0) return;
                var drawn = Generic.Draw(controller, Pick(game, minions));
                if (drawn != null && drawn.Zone == controller.HandZone && controller.HandZone.Count >= 8)
                    Enchant(game, source, "BT_302e", drawn);
            }) });
            R.Token(58060, "BT_302e", new Power { Enchant = new Enchant(Effects.ReduceCost(5)) });

            // Enhanced Dreadlord.
            R.Card(56516, "BT_304", new Power { DeathrattleTask = new SummonTask("BT_304t", SummonSide.DEATHRATTLE) });
            R.Keep(57702, "BT_304t");

            // Imprisoned Scrap Imp.
            R.Card(56519, "BT_305", new Power(), Imprisoned(Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in controller.HandZone.Where(c => c is Minion).ToArray())
                    Enchant(game, source, "BT_305e", minion);
            })));
            R.Token(57954, "BT_305e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Shadow Council: the hand becomes Demons.
            R.Card(56520, "BT_306", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var demons = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DEMON));
                if (demons.Length == 0) return;
                foreach (var held in controller.HandZone.ToArray())
                {
                    var demon = Generic.ChangeEntityBlock.Invoke(controller, held, Pick(game, demons), true);
                    Enchant(game, source, "BT_306e", demon);
                }
            }) });
            R.Token(56521, "BT_306e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });

            // Darkglare.
            R.Card(56523, "BT_307", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (RemixIf.HeroDamagedThisTurn(source))
                    controller.UsedMana = Math.Max(0, controller.UsedMana - 3);
            }) }, RemixKit.GlowsWhen(RemixIf.HeroDamagedThisTurn));

            // Kanrethad Ebonlocke and Kanrethad Prime.
            R.Card(56534, "BT_309", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1)) { Condition = new SelfCondition(IsDemon) },
                DeathrattleTask = new AddCardTo("BT_309t", EntityType.DECK)
            });
            R.Card(57155, "BT_309t", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var fallen = Remix2019.FriendlyDead(game, controller)
                    .Where(c => c.IsRace(Race.DEMON)).ToArray();
                foreach (var demon in Some(game, fallen, 3)) RemixKit.Revive(game, controller, source, demon);
            }) });
        }

        private static void Warrior(Remix2019Registrar R)
        {
            // Bladestorm: again until something dies.
            R.Card(56504, "BT_117", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 40; i++)
                {
                    var alive = AllMinions(game).Where(m => m.Health > 0 && !m.ToBeDestroyed).ToArray();
                    if (alive.Length == 0) return;
                    foreach (var minion in alive) Damage(source, minion, 1, true);
                    if (alive.Any(m => m.Health <= 0 || m.ToBeDestroyed)) return;
                }
            }) });

            // Imprisoned Gan'arg.
            R.Card(56508, "BT_121", new Power(), Imprisoned(new WeaponTask("CS2_106")));

            // Kargath Bladefist and Kargath Prime.
            R.Card(56510, "BT_123", new Power { DeathrattleTask = new AddCardTo("BT_123t", EntityType.DECK) });
            R.Card(56656, "BT_123t", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (game.CurrentEventData?.EventTarget is Minion slain && (slain.Health <= 0 || slain.ToBeDestroyed))
                        new ArmorTask(10).Process(game, controller, source, null, new TaskStack());
                })
            } });

            // Corsair Cache.
            R.Card(56512, "BT_124", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                var weapons = controller.DeckZone.Where(c => c is Weapon).ToArray();
                if (weapons.Length == 0) return;
                var drawn = Generic.Draw(controller, Pick(game, weapons));
                if (drawn != null && drawn.Zone == controller.HandZone) Enchant(game, source, "BT_124e", drawn);
            }) });
            R.Token(57943, "BT_124e", new Power { Enchant = new Enchant(
                Effects.Attack_N(1), new Effect(GameTag.DURABILITY, EffectOperator.ADD, 1)) });

            // Bloodboil Brute.
            R.Card(56732, "BT_138", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.BoardZone.CountInteractable(m => m.Damage > 0)
                + p.Controller.Opponent.BoardZone.CountInteractable(m => m.Damage > 0)) });

            // Bonechewer Raider.
            R.Card(56734, "BT_140", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (!RemixIf.DamagedMinion(source)) return;
                Enchant(game, source, "BT_140e", (IPlayable)source);
                RemixKit.GainRush((Minion)source);
            }) }, RemixKit.GlowsWhen(RemixIf.DamagedMinion));
            R.Token(56748, "BT_140e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });

            // Sword and Board.
            R.Card(57718, "BT_233", new Power { PowerTask = ComplexTask.Create(
                new DamageTask(2, EntityType.TARGET, true), new ArmorTask(2)) },
                Needs(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));

            // Scrap Golem.
            R.Card(57165, "BT_249", new Power { DeathrattleTask = Run((game, controller, source, target, stack) =>
                new ArmorTask(((Minion)source).AttackDamage).Process(game, controller, source, null, new TaskStack())) });
        }
    }
}
