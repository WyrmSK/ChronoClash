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
    // Perils in Paradise: the cards the earlier passes left out that the engine can now run.
    internal static class RemixPerilsDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static bool Foreign(Controller me, Card card) =>
            card.Class != me.HeroClass && card.Class != CardClass.NEUTRAL;

        private static IPlayable Entity_(Game game, int id) => game.IdEntityDic.TryGetValue(id, out var found) ? found : null;

        // Plays a card's effect again: a fresh minion, weapon or a randomly aimed cast.
        private static void Again(Game game, Controller me, IEntity source, Card card)
        {
            if (card.Type == CardType.MINION) Summon(game, me, source, card);
            else if (card.Type == CardType.WEAPON) new WeaponTask(card.Id).Process(game, me, source, null);
            else if (card.Type == CardType.SPELL) CastCopy(game, me, source, card);
        }

        // LocationRules.Reopen also clears IsExhausted, which a used location keeps until the next turn: writing the tags
        // alone left it closed.
        private static void Reopen(IEntity source) { if (source is BoardObject place) LocationRules.Reopen(place); }

        private static Power Place(Act act, Trigger reopen) => new Power
        {
            LocationActivation = new LocationActivation
            {
                Target = LocationTargetKind.None,
                Task = Do((game, me, source, target) =>
                {
                    act(game, me, source, target);
                    source[GameTag.LOCATION_ACTION_COOLDOWN] = 1;
                })
            },
            Trigger = reopen
        };

        // Lamplighter's "Deal @ damage": 1, and 1 more for each turn in a row its owner played an Elemental.
        private static int LamplighterDamage(IPlayable card) => 1 + ElementalStreak(card);

        // Party Planner Vona: the damage its owner has taken on their own turns this game.
        private static int HurtOnOwnTurns(IPlayable card) => card.Controller[HandHistoryRules.HurtTotal];
        // The card's effect and its hand glow (RemixKit.GlowsWhen) read this one rule.
        private static bool HurtEightOnOwnTurns(IEntity source) => HurtOnOwnTurns((IPlayable)source) >= 8;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(106303, "VAC_301", Cry((game, me, source, target) =>
            {
                int schools = SchoolsCast(me);
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 5,
                    SabberStoneCore.Model.PoolDestination.Summon);
                for (int i = 0; i <= schools && pool.Length > 0; i++) Summon(game, me, source, Pick(game, pool));
            }), Shows(SchoolsCast));
            R.Card(106310, "VAC_308", Cry((game, me, source, target) =>
            {
                var cast = me.PlayHistory.Where(e => e.SourceCard.Type == CardType.SPELL)
                    .Select(e => e.SourceCard[GameTag.SPELL_SCHOOL]).ToArray();
                var unused = Enumerable.Range(1, 7).Where(s => !cast.Contains(s)).ToArray();
                foreach (int school in Some(game, unused, 2))
                {
                    var pool = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && School(c, school));
                    if (pool.Length > 0) AddToHand(me, source, Pick(game, pool));
                }
            }));
            R.Card(106535, "VAC_324", Cry((game, me, source, target) =>
            {
                if (!(target is Minion old)) return;
                var owner = old.Controller;
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == old.Card.Cost + 1,
                    SabberStoneCore.Model.PoolDestination.Summon);
                if (pool.Length == 0) return;
                var grown = Generic.ChangeEntityBlock.Invoke(owner, old, Pick(game, pool), false);
                Summon(game, owner, source, grown.Card);
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(106534, "VAC_328", new Power
            {
                PowerTask = Do((game, me, source, target) => source[GameTag.FROZEN] = 1),
                // Each turn's end: the cleanup at the end of its own turn thaws a minion that did not attack, so it is
                // frozen again at the end of the opponent's turn, before its own.
                Trigger = new Trigger(TriggerType.TURN_END)
                {
                    EitherTurn = true,
                    SingleTask = Do((game, me, source, target) => source[GameTag.FROZEN] = 1)
                }
            });
            bool Other(IPlayable card) => Foreign(card.Controller, card.Card);
            R.Card(107757, "VAC_332", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_332e"), (IPlayable)source, me)));
            R.Token(107758, "VAC_332e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(Other),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(Other))
            } });
            R.Card(107759, "VAC_333", Cry((game, me, source, target) =>
            {
                var last = me.PlayHistory.LastOrDefault(e => Foreign(me, e.SourceCard)).SourceCard;
                if (last != null) Again(game, me, source, last);
            }));
            R.Card(107766, "VAC_337", new Power(), card => HandHistoryRules.RegisterDrawn(card.AssetId, drawn =>
                AddToHand(drawn.Controller, drawn, drawn.Card)));
            R.Card(106636, "VAC_412", Cry((game, me, source, target) =>
                Summon(game, me.Opponent, source, Cards.FromId("VAC_412t"))));
            R.Keep(109325, "VAC_412t");
            R.Card(106585, "VAC_410", Cry((game, me, source, target) =>
            {
                if (!(target is ICharacter foe)) return;
                for (int i = 0; i < 2; i++)
                {
                    var bird = Summon(game, me, source, Cards.FromId("VAC_410t"));
                    if (bird == null || foe.ToBeDestroyed) continue;
                    bird[GameTag.IMMUNE_WHILE_ATTACKING] = 1;
                    ForceAttack(bird, foe);
                    game.DeathProcessingAndAuraUpdate();
                }
            }), Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Keep(107903, "VAC_410t");
            R.Card(106671, "VAC_415", Cry((game, me, source, target) =>
            {
                var cards = me.PlayHistory.Where(e => Entity_(game, e.SourceId) is IPlayable p
                    && p[HandHistoryRules.PlayedTurn] == game.Turn - 2).Select(e => e.SourceCard).ToArray();
                foreach (var card in cards)
                {
                    Again(game, me, source, card);
                    game.DeathProcessingAndAuraUpdate();
                }
            }));
            R.Card(106708, "VAC_418", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller[HandHistoryRules.HurtTimes])
            });
            R.Card(106713, "VAC_420", Cry((game, me, source, target) =>
            {
                var top = me.DeckZone.TopCard;
                for (int i = 0; top != null && i < 2; i++) AddToHand(me, source, top.Card);
            }));
            R.Card(106720, "VAC_421", Cry((game, me, source, target) =>
            {
                var beast = Summon(game, me.Opponent, source, Cards.FromId("VAC_421t"));
                if (beast == null) return;
                foreach (var minion in me.Opponent.BoardZone.Interactable.Where(m => m != beast).ToArray())
                {
                    if (beast.ToBeDestroyed) break;
                    ForceAttack(beast, minion);
                    game.DeathProcessingAndAuraUpdate();
                }
            }));
            R.Keep(106721, "VAC_421t");
            R.Card(107929, "VAC_439", new Power
            {
                Aura = new AdaptiveCostEffect(p => 2 * p.Controller[HandHistoryRules.LocationsUsed])
            });
            R.Card(107931, "VAC_440", new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(2))
            {
                Condition = new SelfCondition(p => !p.Game.HistoryFacts.StartedInDeck(p.Id, p.Controller.Id))
            } });
            R.Card(108328, "VAC_442", Cry((game, me, source, target) =>
            {
                if (target is ICharacter hit) Damage(source, hit, LamplighterDamage((IPlayable)source));
            }), Both(Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)), Shows(LamplighterDamage)));
            R.Card(105797, "VAC_509", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                {
                    var wave = Summon(game, me, source, Cards.FromId("VAC_509t"));
                    var foes = Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).Where(c => !c.ToBeDestroyed).ToArray();
                    if (wave == null || foes.Length == 0) continue;
                    ForceAttack(wave, Pick(game, foes));
                    game.DeathProcessingAndAuraUpdate();
                }
            }));
            R.Token(111536, "VAC_509t", new Power { Trigger = new Trigger(TriggerType.DEAL_DAMAGE)
            {
                TriggerSource = TriggerSource.SELF,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventTarget is ICharacter hit) hit.IsFrozen = true;
                })
            } });
            R.Card(105891, "VAC_517", Place((game, me, source, target) => Discover(game, me, source,
                DiscoverPool(game, source, me.HeroClass, c => c.Type == CardType.MINION && c[GameTag.TAUNT] == 1)),
                On(TriggerType.ARMOR, (game, me, source, target) => Reopen(source))));
            R.Card(106373, "VAC_522", Place((game, me, source, target) => Discover(game, me, source,
                ClassPool(game, source, me.HeroClass, c => c.Type == CardType.SPELL && c.Cost <= 3)),
                On(TriggerType.AFTER_CAST, (game, me, source, target) => Reopen(source))));
            R.Keep(106381, "VAC_527"); // its damage cap is in CombatRules
            R.Card(106390, "VAC_533", Cry((game, me, source, target) =>
                Summon(game, me.Opponent, source, Cards.FromId("VAC_533t"))));
            R.Token(106391, "VAC_533t", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var cook = me.Opponent;
                var minions = cook.DeckZone.Where(c => c is Minion).ToArray();
                if (minions.Length == 0 || cook.BoardZone.IsFull) return;
                var served = (Minion)cook.DeckZone.Remove(Pick(game, minions));
                Generic.SummonBlock.Invoke(game, served, -1, source);
            }) });
            var courses = new[] { "VAC_907t1", "VAC_907t2", "VAC_907t3" };
            R.Card(105813, "VAC_907", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++)
                    Discover(game, me, source, courses.Select(Cards.FromId).ToArray(), ChoiceAction.CAST);
            }));
            R.Card(111996, "VAC_907t1", new Power { PowerTask = new DrawTask(2) });
            R.Card(111997, "VAC_907t2", Cry((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 5)));
            R.Card(111998, "VAC_907t3", Cry((game, me, source, target) => me.UsedMana = Math.Max(0, me.UsedMana - 3)));
            R.Card(106439, "VAC_919", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("VAC_919e"), (IPlayable)source, me)));
            R.Token(106549, "VAC_919e", new Power { Trigger = On(TriggerType.CAST_SPELL, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                spell[GameTag.LIFESTEAL] = 1;
                ((Enchantment)source).Remove();
            }) });
            R.Card(106442, "VAC_920", new Power(), card => StatGainRules.DeclareListener(card, (keeper, gain) =>
            {
                // Listeners hear every minion's gain: only this minion's own Attack gain counts.
                if (gain.TargetId != keeper.Id || gain.Attack <= 0 || keeper.Zone != keeper.Controller.BoardZone || keeper.IsSilenced) return;
                var dearest = keeper.Controller.HandZone.OrderByDescending(c => c.Cost).FirstOrDefault();
                if (dearest != null) HandHistoryRules.Activation(keeper, () => Enchant(keeper.Game, keeper, "SW_039te", dearest));
            }));
            R.Card(106580, "VAC_924", Cry((game, me, source, target) =>
            {
                if (!RemixIf.ControlPirate(source)) return;
                var arms = me.DeckZone.Where(c => c is Weapon).ToArray();
                if (arms.Length == 0) return;
                var chosen = Pick(game, arms);
                me.SetasideZone.Add(me.DeckZone.Remove(chosen));
                new WeaponTask(chosen.Card.Id).Process(game, me, source, null);
            }), RemixKit.GlowsWhen(RemixIf.ControlPirate));
            R.Card(107816, "VAC_945", Cry((game, me, source, target) =>
            {
                if (HurtEightOnOwnTurns(source)) Summon(game, me, source, Cards.FromId("VAC_945t"));
            }), RemixKit.GlowsWhen(HurtEightOnOwnTurns, Shows(HurtOnOwnTurns)));
            // Ourobos passes its return on to a minion in hand.
            R.Card(110862, "VAC_945t", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Enchant(game, source, "VAC_945e", Pick(game, held));
            }) });
            R.Token(107818, "VAC_945e", new Power { DeathrattleTask = Do((game, me, source, target) =>
                Summon(game, me, source, Cards.FromId("VAC_945t"))) });
            R.Card(107822, "VAC_946", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    var egg = Summon(game, me, source, Cards.FromId("FP1_007"));
                    if (egg != null) source[GameTag.TAG_SCRIPT_DATA_ENT_1] = egg.Id;
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    if (Entity_(game, source[GameTag.TAG_SCRIPT_DATA_ENT_1]) is Minion egg && egg.Zone == egg.Controller.BoardZone)
                        egg.Destroy();
                })
            });
            R.Card(108449, "VAC_956", new Power(), card => HandHistoryRules.RegisterAfterLocation(card.AssetId,
                keeper => keeper.Controller.Hero.GainArmor(keeper, 3)));
            R.Card(109326, "VAC_961", Cry((game, me, source, target) =>
            {
                var last = me.PlayHistory.LastOrDefault(e => e.SourceCard.Cost == 1 && e.SourceId != source.Id).SourceCard;
                if (last != null) Again(game, me, source, last);
            }));
        }
    }
}
