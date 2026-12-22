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
    // Remix: the simpler cards of Perils in Paradise, without Death Knight and Demon Hunter cards.
    internal static partial class RemixPerils
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };

        private static Power EndOfTurn(Act act) => new Power { Trigger = AtTurnEnd(Do(act)) };

        private static Action<Card> Aim(params PlayReq[] requirements) =>
            Targets(requirements.Select(r => (r, 0)).ToArray());

        private static Action<Card> AnyMinion => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET);
        private static Action<Card> Friend => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_FRIENDLY_TARGET);
        private static Action<Card> Enemy => Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET);

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();

        private static Minion Highest(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var fallen = Remix2019.FriendlyDead(game, me).Where(match).ToArray();
            if (fallen.Length == 0) return null;
            int top = fallen.Max(c => c.Cost);
            return RemixKit.Revive(game, me, source, Pick(game, fallen.Where(c => c.Cost == top).ToArray()));
        }

        private static void Cheaper(Game game, IEntity source, IPlayable card, int by)
        {
            for (int i = 0; i < by; i++) Enchant(game, source, "AV_114e", card);
        }

        private static IPlayable Get(Game game, Controller me, IEntity source, Card card)
        {
            if (me.HandZone.IsFull) return null;
            var made = Entity.FromCard(me, card, creator: source);
            Generic.AddHandPhase.Invoke(me, made);
            return made;
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Classes(R);
            Neutrals(R);
        }

        private static void Classes(Remix2019Registrar R)
        {
            R.Card(105892, "VAC_518", Rattle((game, me, source, target) =>
                Draw(game, me, c => c is Minion && c.Card[GameTag.TAUNT] == 1
                    && !c.Card.IsSameCardAs(((IPlayable)source).Card), card => Cheaper(game, source, card, 2))));
            R.Card(107856, "VAC_948", Cry((game, me, source, target) =>
            {
                foreach (var card in Remix2019.FriendlyDead(game, me).Where(c => c[GameTag.TAUNT] == 1)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).OrderByDescending(c => c.Cost).Take(3).ToArray())
                    RemixKit.Revive(game, me, source, card);
            }));
            R.Card(107892, "VAC_950", new Power { Aura = new AdaptiveCostEffect(p =>
                p.Controller.BaseMana >= 10 ? Math.Max(0, p.Card.Cost - 1) : 0) });
            R.Card(106679, "VAC_416", Cry((game, me, source, target) =>
            {
                if (!(target is Minion doomed)) return;
                int attack = doomed.AttackDamage;
                doomed.Destroy();
                game.DeathProcessingAndAuraUpdate();
                Missiles(game, source, () => Enemies(me), attack);
            }), Enemy);
            R.Card(107776, "VAC_428", Cry((game, me, source, target) =>
            {
                if (!(target is Minion carried)) return;
                if (carried.Controller != me) carried.IsFrozen = true;
                else carried[GameTag.SPELLPOWER] = carried.SpellPower + 1;
            }), AnyMinion);
            R.Card(107850, "VAC_431", Cry((game, me, source, target) => Draw(game, me, c => c is Spell, card =>
            {
                var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == card.Card.Cost);
                if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
            })));
            R.Card(108337, "VAC_953", Cry((game, me, source, target) =>
            {
                var before = AllMinions(game);
                foreach (var minion in before) Damage(source, minion, 2, true);
                if (before.Any(m => m.Health <= 0 || m.ToBeDestroyed)) return;
                foreach (var minion in before) Damage(source, minion, 2, true);
            }));
            R.Card(106432, "VAC_915", Cry((game, me, source, target) =>
            {
                if (target is ICharacter struck) Damage(source, struck, 4, true);
                var mine = Mine(me).Where(m => m.Health > 0).ToArray();
                if (mine.Length > 0) Buff(game, source, Pick(game, mine), 4, 4);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY));
            R.Card(106435, "VAC_917", new Power
            {
                PowerTask = Do((game, me, source, target) => Extreme(me, false)),
                DeathrattleTask = Do((game, me, source, target) => Extreme(me, true))
            });
            R.Card(106640, "VAC_414", Cry((game, me, source, target) =>
            {
                bool hurt = RemixIf.HeroDamagedThisTurn(source);
                foreach (var enemy in Enemies(me)) Damage(source, enemy, hurt ? 3 : 2, true);
            }), RemixKit.GlowsWhen(RemixIf.HeroDamagedThisTurn));
            R.Card(106709, "VAC_419", Cry((game, me, source, target) =>
            {
                Damage(source, me.Hero, 4, true);
                Damage(source, me.Opponent.Hero, 4, true);
            }));
            R.Card(109260, "VAC_457", Cry((game, me, source, target) =>
            {
                Highest(game, me, source, c => true);
                Highest(game, me.Opponent, source, c => true);
            }));
            R.Card(107753, "VAC_330", Rattle((game, me, source, target) => Get(game, me, source, Cards.FromId("GAME_005"))));
            R.Card(107763, "VAC_335", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++)
                    Remix2019.AddRandomToHand(game, me, source, c => IsSpell(c) && c.Cost == 1 && c.Class != me.HeroClass
                        && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER && c.Class != CardClass.DEATHKNIGHT);
            }));
            R.Card(109324, "VAC_460", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter struck) Damage(source, struck, 2, true);
                }),
                ComboTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter struck) Damage(source, struck, 2, true);
                    Get(game, me, source, Cards.FromId("GAME_005"));
                })
            }, Aim(PlayReq.REQ_TARGET_TO_PLAY));
            R.Card(106681, "VAC_700", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays()
                    .Count(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is IPlayable other
                        && other.Card.Class != p.Controller.HeroClass && other.Card.Class != CardClass.NEUTRAL)),
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var foe in Some(game, Foes(me), 2)) foe.Destroy();
                })
            });;
            R.Card(106536, "VAC_329", Cry((game, me, source, target) =>
            {
                var naga = Remix2019.AddRandomToHand(game, me, source, c => IsMinion(c) && c.IsRace(Race.NAGA));
                if (naga != null) Cheaper(game, source, naga, 2);
                var spell = Remix2019.AddRandomToHand(game, me, source, IsSpell);
                if (spell != null) Cheaper(game, source, spell, 2);
            }));
            R.Card(107796, "VAC_939", Cry((game, me, source, target) =>
            {
                if (!(target is Minion eaten)) return;
                eaten.Destroy();
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }), Friend);
            R.Card(107797, "VAC_940", Cry((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("EX1_598"));
                Summon(game, me, source, Cards.FromId("EX1_598"));
                Damage(source, me.Hero, 3);
            }));
            R.Card(106379, "VAC_526", Cry((game, me, source, target) =>
            {
                if (!(target is Minion seared)) return;
                int excess = seared.HasDivineShield ? 0 : Math.Max(0, 7 + me.CurrentSpellPower - seared.Health);
                Damage(source, seared, 7, true);
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (excess > 0 && held.Length > 0) Buff(game, source, Pick(game, held), excess, excess);
            }), AnyMinion);
            R.Card(106382, "VAC_528", Cry((game, me, source, target) =>
            {
                var taken = new System.Collections.Generic.HashSet<Race>();
                int drawn = 0;
                foreach (var card in me.DeckZone.Where(c => c is Minion).Reverse().ToArray())
                {
                    if (drawn == 3) break;
                    if (!card.Card.Races.Where(r => r != Race.INVALID).Any(taken.Add)) continue;
                    Generic.Draw(me, card);
                    drawn++;
                }
            }));
        }

        private static void Extreme(Controller me, bool highest)
        {
            if (me.DeckZone.Count == 0) return;
            var deck = me.DeckZone.ToArray();
            var card = highest ? deck.OrderByDescending(c => c.Cost).First() : deck.OrderBy(c => c.Cost).First();
            Generic.Draw(me, card);
        }

        private static void Neutrals(Remix2019Registrar R)
        {
            R.Card(106529, "VAC_327", Cry((game, me, source, target) =>
            {
                if (!(target is Minion chilled)) return;
                Buff(game, source, chilled, 3, 3);
                chilled.IsFrozen = true;
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
            R.Card(107799, "VAC_430", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => IsMinion(c) && c.IsRace(Race.PIRATE)))));
            R.Card(109440, "VAC_463", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(1))
            {
                Condition = new SelfCondition(p => p.Card.Class != p.Controller.HeroClass && p.Card.Class != CardClass.NEUTRAL)
            } });
            R.Card(106714, "VAC_934", Cry((game, me, source, target) =>
            {
                if (source is Minion whale) Damage(source, whale, 10);
            }));
            R.Card(107114, "VAC_937", Cry((game, me, source, target) =>
            {
                if (target is Minion pirate) pirate.HasWindfury = true;
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_NONSELF_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.PIRATE)));;
            R.Card(107181, "VAC_938", new Power { Trigger = new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is Minion mate && mate != source && mate.Card.IsRace(Race.PIRATE))
                        Buff(game, source, mate, 1, 1);
                })
            } });
            R.Card(107824, "VAC_947", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game).Where(m => m != source))
                    {
                        Enchant(game, source, "BAR_315e1", minion);
                        Enchant(game, source, "BAR_315e3", minion);
                    }
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    foreach (var minion in AllMinions(game)) Buff(game, source, minion, 1, 1);
                })
            });
        }
    }
}
