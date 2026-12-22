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
    // Festival of Legends: cards the earlier pass left out, and the Overheal cards of other sets.
    internal static class RemixFestivalDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        private static Card[] Beasts(Game game, IEntity source) =>
            Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.BEAST),
                SabberStoneCore.Model.PoolDestination.Summon);

        // A weapon that grows while equipped: its count starts at the card's first script value.
        private static int Charge(IEntity weapon) => weapon[GameTag.TAG_SCRIPT_DATA_NUM_1];
        private static void Grow(IEntity weapon, int by) => weapon[GameTag.TAG_SCRIPT_DATA_NUM_1] = Charge(weapon) + by;

        // The One-Amalgam Band: the different minion types its owner has played this game, printed "(@)" (RemixKit.Shows).
        private static int TypesPlayed(IPlayable card) => card.Controller.PlayHistory
            .Where(e => e.SourceId != card.Id && e.SourceCard.Type == CardType.MINION)
            .SelectMany(e => new[] { Race.BEAST, Race.DEMON, Race.DRAGON, Race.ELEMENTAL, Race.MECHANICAL,
                Race.MURLOC, Race.NAGA, Race.PIRATE, Race.QUILBOAR, Race.TOTEM, Race.UNDEAD }
                .Where(e.SourceCard.IsRace)).Distinct().Count();

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            var chosen = Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0));

            // Instrument Case: whoever's side breaks, the other side gets the weapon.
            R.Card(91511, "ETC_098", Cry((game, me, source, target) =>
                Summon(game, me.Opponent, source, Cards.FromId("ETC_098t"))));
            R.Card(94860, "ETC_098t", Rattle((game, me, source, target) =>
            {
                var weapons = Remix2019.Pool(game, source, c => c.Type == CardType.WEAPON);
                if (weapons.Length > 0) AddToHand(me.Opponent, source, Pick(game, weapons));
            }));

            // "While this is alive": what was done to the chosen minion is undone when its source dies. One marker on
            // the player remembers both minions and which of the three changes it was.
            void WhileAlive(int dbf, string id, int kind, Action<Game, IEntity, Minion> apply)
            {
                R.Card(dbf, id, Cry((game, me, source, target) =>
                {
                    if (!(target is Minion bound)) return;
                    apply(game, source, bound);
                    var tie = Grant(game, me, source, "ETC_107e2");
                    if (tie == null) return;
                    tie[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
                    tie[GameTag.TAG_SCRIPT_DATA_ENT_2] = bound.Id;
                    tie[GameTag.TAG_SCRIPT_DATA_NUM_1] = kind;
                }), chosen);
            }
            WhileAlive(92250, "ETC_107", 1, (game, source, bound) => Enchant(game, source, "ETC_107e", bound));
            WhileAlive(92252, "ETC_108", 2, (game, source, bound) => bound[GameTag.STEALTH] = 1);
            WhileAlive(92254, "ETC_109", 3, (game, source, bound) => bound[GameTag.CANT_ATTACK] = 1);
            R.Token(92251, "ETC_107e", new Power { Enchant = new Enchant(Effects.Attack_N(4)) });
            R.Token(103356, "ETC_107e2", new Power { Trigger = On(TriggerType.DEATH, (game, me, source, target) =>
            {
                var tie = (Enchantment)source;
                if (target?.Id != tie[GameTag.TAG_SCRIPT_DATA_ENT_1]) return;
                if (game.IdEntityDic.TryGetValue(tie[GameTag.TAG_SCRIPT_DATA_ENT_2], out var found) && found is Minion bound)
                    switch (tie[GameTag.TAG_SCRIPT_DATA_NUM_1])
                    {
                        case 1:
                            foreach (var boost in bound.AppliedEnchantments?
                                .Where(e => e.Card.IsSameCardAs(Cards.FromAssetId(92251))).ToArray()
                                ?? Array.Empty<Enchantment>()) boost.Remove();
                            break;
                        case 2: bound[GameTag.STEALTH] = 0; break;
                        case 3: bound[GameTag.CANT_ATTACK] = 0; break;
                    }
                tie.Remove();
            }) });

            R.Card(94204, "ETC_375", new Power());
            R.Card(97387, "ETC_375a", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Minion m && m.IsRace(Race.BEAST))));
            R.Card(97388, "ETC_375b", Cry((game, me, source, target) =>
                Discover(game, me, source, Beasts(game, source))));

            R.Card(96992, "ETC_395", Cry((game, me, source, target) =>
            {
                var spells = me.HandZone.Where(c => c is Spell).ToArray();
                if (spells.Length == 0) return;
                foreach (var spell in spells)
                {
                    spell.Cost = 0;
                    spell[GameTag.TAG_SCRIPT_DATA_ENT_2] = source.Id;
                }
                var deal = Grant(game, me, source, "ETC_395e");
                if (deal != null) deal[GameTag.TAG_SCRIPT_DATA_ENT_1] = source.Id;
            }));
            R.Token(96993, "ETC_395e", new Power { Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) =>
            {
                int mark = source[GameTag.TAG_SCRIPT_DATA_ENT_1];
                if (!(game.CurrentEventData?.EventSource is IPlayable cast) || cast[GameTag.TAG_SCRIPT_DATA_ENT_2] != mark)
                    return;
                cast[GameTag.TAG_SCRIPT_DATA_ENT_2] = 0;
                foreach (var spell in me.HandZone.Where(c => c[GameTag.TAG_SCRIPT_DATA_ENT_2] == mark).ToArray())
                    spell.Cost = spell.Cost + 1;
            }) });
            R.Card(90543, "ETC_409", Cry((game, me, source, target) =>
            {
                BonusEffects.GiveRandom((Minion)source, (IPlayable)source, TypesPlayed((IPlayable)source));
            }), Shows(TypesPlayed));
            R.Card(91215, "ETC_422", new Power { Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is IPlayable played) || played == source) return;
                int want = source[GameTag.TAG_SCRIPT_DATA_NUM_1];
                if (CostRules.PlayedCost(played) != want) return;
                int next = source[GameTag.TAG_SCRIPT_DATA_NUM_2];
                Draw(game, me, c => c.Card.Cost == next);
                source[GameTag.TAG_SCRIPT_DATA_NUM_1] = want + 1;
                source[GameTag.TAG_SCRIPT_DATA_NUM_2] = next + 1;
            }) });

            // Weapons that improve while equipped.
            R.Card(94381, "ETC_388", new Power
            {
                Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is IPlayable big && big != source && CostRules.PlayedCost(big) >= 5)
                        Grow(source, 1);
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    var ancients = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.ATK == 5
                        && c.Health == 5 && c.Name.StartsWith("Ancient", StringComparison.Ordinal),
                        SabberStoneCore.Model.PoolDestination.Summon);
                    for (int i = 0; i < Charge(source) && ancients.Length > 0; i++)
                        Summon(game, me, source, Pick(game, ancients));
                })
            });
            R.Card(90356, "ETC_518", new Power
            {
                Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is IPlayable combo && combo != source
                        && combo.Card[GameTag.COMBO] == 1) Grow(source, 1);
                }),
                DeathrattleTask = Do((game, me, source, target) => me.UsedMana = Math.Max(0, me.UsedMana - Charge(source)))
            });
            R.Card(90359, "ETC_520", new Power
            {
                Trigger = On(TriggerType.ARMOR, (game, me, source, target) => Grow(source, 1)),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    int blast = Charge(source);
                    foreach (var minion in AllMinions(game)) Damage(source, minion, blast);
                })
            });
            R.Card(90781, "ETC_813", new Power
            {
                Trigger = On(TriggerType.AFTER_PLAY_CARD, (game, me, source, target) =>
                {
                    if (game.CurrentEventData?.EventSource is IPlayable heavy && heavy != source
                        && heavy.Card[GameTag.OVERLOAD] > 0) Grow(source, heavy.Card[GameTag.OVERLOAD]);
                }),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < Charge(source); i++) Grant(game, me, source, "ETC_813e");
                })
            });
            R.Token(90791, "ETC_813e", NextSpellDiscount.Mark(Effects.ReduceCost(1), thisTurn: false));
            R.Card(91495, "ETC_832", new Power
            {
                Trigger = On(TriggerType.AFTER_CAST, (game, me, source, target) => Grow(source, 1)),
                DeathrattleTask = Do((game, me, source, target) =>
                {
                    var pool = Beasts(game, source).Where(c => c.Cost == Math.Min(10, Charge(source))).ToArray();
                    if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
                })
            });

            R.Card(98382, "JAM_029", Cry((game, me, source, target) =>
            {
                var them = me.Opponent;
                if (them.RemainingMana <= 0 && them.BaseMana <= 0) return;
                them.BaseMana = Math.Max(0, them.BaseMana - 1);
                me.BaseMana = Math.Min(Controller.MaxResources, me.BaseMana + 1);
                me.UsedMana++;
            }));

            // Overheal.
            R.Card(90956, "ETC_334", Cry((game, me, source, target) => Damage(source, (ICharacter)source, 4)),
                card => HandHistoryRules.RegisterOverheal(card.AssetId, (healed, excess) =>
                {
                    var foes = new ICharacter[] { healed.Controller.Opponent.Hero }
                        .Concat(Foes(healed.Controller).Where(m => !m.ToBeDestroyed)).ToArray();
                    Damage(healed, Pick(healed.Game, foes), 5);
                }));
            R.Card(91079, "ETC_339", new Power(), card => HandHistoryRules.RegisterOverheal(card.AssetId, (healed, excess) =>
            {
                var game = healed.Game;
                var pool = Remix2019.Pool(game, healed, c => c.Type == CardType.MINION && c.Cost == excess,
                    SabberStoneCore.Model.PoolDestination.Summon);
                if (pool.Length > 0) Summon(game, healed.Controller, healed, Pick(game, pool));
            }));
            void Cheer(Game game, IEntity source, Minion self)
            {
                var others = Mine(self.Controller).Where(m => m != self && !m.ToBeDestroyed).ToArray();
                if (others.Length > 0) Enchant(game, source, "JAM_024e", Pick(game, others));
            }
            R.Card(97579, "JAM_024", Cry((game, me, source, target) =>
            {
                if (KeywordRules.Finale(me)) Cheer(game, source, (Minion)source);
            }), card => HandHistoryRules.RegisterOverheal(card.AssetId,
                (healed, excess) => Cheer(healed.Game, healed, healed)));
            R.Token(98445, "JAM_024e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            R.Card(110840, "GDB_441", new Power(), card => HandHistoryRules.RegisterOverhealWatcher(card.AssetId,
                (watcher, healed, excess) => Buff(watcher.Game, watcher, healed, 0, excess)));
        }
    }
}
