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
    // Remix: the simpler cards of The Great Dark Beyond, without Death Knight and Demon Hunter cards. Starships,
    // Asteroids and the "next Draenei" cards are left out.
    internal static partial class RemixGreatDark
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };
        private static Power Both(Act act) => new Power { PowerTask = Do(act), DeathrattleTask = Do(act) };

        private static Action<Card> Aim(params PlayReq[] requirements) =>
            Targets(requirements.Select(r => (r, 0)).ToArray());

        private static Action<Card> AnyMinion => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);

        private static void Cheaper(Game game, IEntity source, IPlayable card, int by)
        {
            for (int i = 0; i < by; i++) Enchant(game, source, "AV_114e", card);
        }

        private static void Find(Game game, Controller me, IEntity source, Func<Card, bool> match, Act found = null) =>
            Discover(game, me, source, Remix2019.Pool(game, source, match), ChoiceAction.HAND,
                found == null ? null : Do(found));

        private static bool Draenei(IPlayable card) => card is Minion && card.Card.IsRace(Race.DRAENEI);

        private static void Random(Game game, Controller me, IEntity source, int cost)
        {
            var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
            if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
        }

        private static void Libram(Game game, Controller me, IEntity source, IPlayable target) =>
            new AddEnchantmentTask("BT_020e", EntityType.CONTROLLER).Process(game, me, source, null);

        // Healthstone "(@)": the Health its owner's hero has lost this turn (RemixKit.Shows).
        private static int HealthLostThisTurn(IPlayable card)
        {
            var query = card.Game.HistoryFacts.Query;
            return query.HealthChanges(query.ThisTurn).Where(f => f.HeroId == card.Controller.Hero.Id && f.NewHealth < f.OldHealth)
                .Sum(f => f.OldHealth - f.NewHealth);
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Neutrals(R);
            StarCraft(R);
            Second(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(110893, "GDB_852", Cry((game, me, source, target) => Draw(game, me, c => c == me.DeckZone.TopCard, card =>
            {
                if (card is Spell) Cheaper(game, source, card, 1);
            })));
            R.Card(111008, "GDB_857", Cry((game, me, source, target) => Find(game, me, source,
                c => IsMinion(c) && c.Cost == 10, (g, c, s, found) =>
                {
                    if (found != null) Enchant(g, s, RemixKit.CostsOne, found);
                })));
            R.Card(114584, "GDB_883", Cry((game, me, source, target) =>
            {
                Random(game, me, source, 2);
                Random(game, me, source, 2);
                me.UsedMana = Math.Max(0, me.UsedMana - 2);
            }));
            R.Card(111071, "GDB_844", Cry((game, me, source, target) => Find(game, me, source,
                c => IsMinion(c) && c.IsRace(Race.BEAST) && c.Cost >= 5, (g, c, s, found) =>
                {
                    if (found != null) Cheaper(g, s, found, 2);
                })));
            R.Card(111896, "GDB_301", Cry((game, me, source, target) =>
            {
                while (!me.HandZone.IsFull)
                {
                    var made = Remix2019.AddRandomToHand(game, me, source, c => School(c, Fire));
                    if (made == null) return;
                    Enchant(game, source, RemixKit.CostsOne, made);
                }
            }));
            R.Card(111967, "GDB_305", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable.Count(m => m.IsRace(Race.ELEMENTAL))),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var enemy in Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray())
                        Damage(source, enemy, 2, true);
                })
            });

            R.Card(111644, "GDB_137", Cry((game, me, source, target) =>
            {
                bool free = RemixIf.CostsZero(source);
                for (int i = 0; i < 2; i++) Draw(game, me, c => c is Minion, card =>
                {
                    if (free) Buff(game, source, card, 2, 1);
                });
            }), RemixKit.GlowsWhen(RemixIf.CostsZero));
            R.Card(111650, "GDB_139", Cry((game, me, source, target) =>
            {
                bool free = RemixIf.CostsZero(source);
                for (int i = 0; i < 3; i++)
                {
                    Summon(game, me, source, Cards.FromId("GDB_139t"),
                        with: born => { if (free) RemixKit.GainRush(born); });
                }
            }), RemixKit.GlowsWhen(RemixIf.CostsZero));
            R.Keep(114045, "GDB_139t");
            R.Card(110562, "GDB_721", Both(Libram));
            R.Card(110573, "GDB_726", Both(Libram));
            R.Card(110610, "GDB_728", new Power
            {
                PowerTask = Do((game, me, source, target) => DrawLibram(game, me)),
                Trigger = OnSpellburst((game, me, self, spell) => DrawLibram(game, me))
            });

            R.Card(110842, "GDB_442", new Power { Trigger = OnSpellburst((game, me, self, spell) =>
            {
                Random(game, me, self, 3);
            }, spell => School(spell.Card, Holy)) });
            R.Card(111010, "GDB_454", new Power
            {
                DeathrattleTask = Do((game, me, source, target) => me.Opponent.Hero.TakeHeal((IPlayable)source, 6)),
                Trigger = OnSpellburst((game, me, self, spell) => (self as Minion)?.Silence())
            });
            R.Card(111076, "GDB_457", Cry((game, me, source, target) =>
            {
                if (!(target is Minion quick)) return;
                Buff(game, source, quick, 1, 2);
                RemixKit.GainRush(quick);
            }), AnyMinion);
            R.Card(111300, "GDB_460", Cry((game, me, source, target) =>
            {
                if (target is Minion struck) Damage(source, struck, 3, true);
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Buff(game, source, Pick(game, held), 0, 3);
            }), AnyMinion);
            R.Card(111424, "GDB_464", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game))
                {
                    int lower = Math.Min(minion.AttackDamage, minion.Health);
                    minion[GameTag.ATK] = lower;
                    minion[GameTag.HEALTH] = lower;
                    minion.Damage = 0;
                }
            }));
            R.Card(111602, "GDB_467", Cry((game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Where(c => c != source).ToArray())
                {
                    if (me.DeckZone.IsFull) break;
                    me.HandZone.Remove(held);
                    Generic.ShuffleIntoDeck(me, source, held);
                }
                foreach (var card in me.DeckZone.ToArray()) Cheaper(game, source, card, 3);
            }));
            R.Card(111475, "GDB_881", Cry((game, me, source, target) =>
            {
                if (target is Minion struck) Damage(source, struck, 3, true);
                foreach (var card in me.HandZone.Where(c => c.Card[GameTag.COMBO] == 1).ToArray()) Cheaper(game, source, card, 1);
            }), AnyMinion);
            R.Card(111185, "GDB_864", Cry((game, me, source, target) =>
            {
                Random(game, me, source, 1);
                Random(game, me, source, 1);
            }), card => card.Overload = 1);
            R.Card(111177, "GDB_125", Cry((game, me, source, target) =>
            {
                int lost = HealthLostThisTurn((IPlayable)source);
                if (lost > 0) me.Hero.TakeHeal((IPlayable)source, lost);
            }), Shows(HealthLostThisTurn));
            R.Card(111178, "GDB_126", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game).Where(m => !m.IsRace(Race.DEMON))) minion.Destroy();
            }));
            R.Card(110899, "GDB_227", Cry((game, me, source, target) =>
            {
                Find(game, me, source, c => IsSpell(c) && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL));
                if (me.Hero.Armor < 2) return;
                me.Hero.Armor -= 2;
                Find(game, me, source, c => IsSpell(c) && (c.Class == me.HeroClass || c.Class == CardClass.NEUTRAL));
            }));
            R.Card(110902, "GDB_228", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.BoardZone.Interactable.Count(Draenei)),
                PowerTask = Do((game, me, source, target) =>
                {
                    Generic.Draw(me);
                    Generic.Draw(me);
                })
            });
            R.Card(110911, "GDB_231", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Do((game, me, source, target) =>
                {
                    foreach (var held in me.HandZone.Where(Draenei).ToArray()) Buff(game, source, held, 2, 0);
                })
            } });
            R.Card(110917, "GDB_233", Cry((game, me, source, target) =>
            {
                var made = new System.Collections.Generic.List<Minion>();
                while (!me.BoardZone.IsFull)
                {
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == 2);
                    var one = pool.Length > 0 ? Summon(game, me, source, Pick(game, pool)) : null;
                    if (one == null) break;
                    made.Add(one);
                }
                foreach (var attacker in made)
                {
                    var foes = Foes(me);
                    if (foes.Length == 0 || attacker.Zone?.Type != Zone.PLAY) continue;
                    Adventures.DungeonRun.BossHelpers.ForcedAttack(attacker, Pick(game, foes));
                    game.DeathProcessingAndAuraUpdate();
                }
            }));
        }

        private static void DrawLibram(Game game, Controller me) =>
            Draw(game, me, c => c.Card.Name?.StartsWith("Libram", StringComparison.Ordinal) == true);

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(111330, "GDB_132", Cry((game, me, source, target) =>
            {
                if (!(target is Minion struck)) return;
                Damage(source, struck, 2);
                if (struck.Health <= 0 || struck.ToBeDestroyed)
                    Find(game, me, source, c => IsMinion(c) && c.IsRace(Race.DEMON));
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(111972, "GDB_310", new Power { Trigger = OnSpellburst((game, me, self, spell) =>
            {
                Draw(game, me, c => c is Spell);
                Draw(game, me, c => c is Spell);
            }) });
            R.Card(111973, "GDB_311", new Power { Trigger = OnSpellburst((game, me, self, spell) =>
            {
                var made = Remix2019.AddRandomToHand(game, me, self, c => IsMinion(c) && c.Cost == spell.Card.Cost);
                if (made != null) Enchant(game, self, "WW_001t14e", made);
            }) });
            R.Card(111981, "GDB_320", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Opponent.BoardZone.Interactable.Count()) });
            R.Card(111991, "GDB_322", new Power { Trigger = OnSpellburst((game, me, self, spell) =>
            {
                if (self is Minion saber) saber.HasDivineShield = true;
            }) });
            R.Card(112028, "GDB_330", new Power { Trigger = OnSpellburst((game, me, self, spell) =>
            {
                var enemies = Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();
                if (self is Minion rager) Adventures.DungeonRun.BossHelpers.ForcedAttack(rager, Pick(game, enemies));
            }) });
            R.Card(112029, "GDB_331", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("GDB_331t1"));
                Summon(game, me, source, Cards.FromId("GDB_331t1"));
            }));
            R.Card(112375, "GDB_331t1", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("GDB_331t2"));
                Summon(game, me, source, Cards.FromId("GDB_331t2"));
            }));
            R.Card(112376, "GDB_331t2", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("GDB_331t3"));
                Summon(game, me, source, Cards.FromId("GDB_331t3"));
            }));
            R.Keep(112377, "GDB_331t3");
            R.Card(111313, "GDB_463", new Power { Trigger = OnSpellburst((game, me, self, spell) => Draw(game, me, Draenei)) });
            R.Card(110564, "GDB_722", Both((game, me, source, target) =>
            {
                foreach (var held in me.HandZone.Where(c => c != source && Draenei(c)).ToArray()) Buff(game, source, held, 2, 1);
            }));
            R.Card(110566, "GDB_723", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var made = Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.DRAENEI));
                    if (made?.Zone == me.HandZone) TemporaryRules.Make(made);
                }
            }));
            R.Card(111182, "GDB_862", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                {
                    var made = Remix2019.AddRandomToHand(game, me, source, c => School(c, Holy));
                    if (made != null) Cheaper(game, source, made, 3);
                }
            }));
        }
    }
}
