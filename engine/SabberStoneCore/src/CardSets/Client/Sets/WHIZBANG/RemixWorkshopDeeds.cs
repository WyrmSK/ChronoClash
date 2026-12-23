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
    // Dr. Boom's Incredible Inventions: the cards the earlier pass left out. Cards that flip each turn stay out.
    internal static class RemixWorkshopDeeds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Minion Bring(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && match(c),
                SabberStoneCore.Model.PoolDestination.Summon);
            return pool.Length == 0 ? null : Summon(game, me, source, Pick(game, pool));
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Two Discovers; each minion then gains the other's stats.
            R.Card(110844, "WORK_001", Cry((game, me, source, target) =>
            {
                var pool = DiscoverPool(game, source, me.HeroClass, c => c.Type == CardType.MINION && c.Cost <= 5);
                Discover(game, me, source, pool, ChoiceAction.HAND, Do((g, c, s, first) =>
                {
                    if (first == null) return;
                    s[GameTag.TAG_SCRIPT_DATA_ENT_1] = first.Id;
                    Discover(g, c, s, pool, ChoiceAction.HAND, Do((g2, c2, s2, second) =>
                    {
                        if (!(second is Minion b)
                            || !g2.IdEntityDic.TryGetValue(s2[GameTag.TAG_SCRIPT_DATA_ENT_1], out var found)
                            || !(found is Minion a)) return;
                        int attackA = a.AttackDamage, healthA = a.Health, attackB = b.AttackDamage, healthB = b.Health;
                        Buff(g2, s2, a, attackB, healthB);
                        Buff(g2, s2, b, attackA, healthA);
                    }));
                }));
            }));
            R.Card(110751, "WORK_002", Cry((game, me, source, target) =>
            {
                foreach (var small in Mine(me).Where(m => m != source && m.AttackDamage == 1))
                    Enchant(game, source, "WORK_002e", small);
            }));
            R.Token(110752, "WORK_002e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(1)) });
            R.Card(110753, "WORK_003", Cry((game, me, source, target) =>
            {
                me.Hero.TakeHeal((IPlayable)source, 4);
                for (int i = 0; i < 3; i++) Summon(game, me, source, Cards.FromId("CS2_101t"));
                Generic.Draw(me);
                Generic.Draw(me);
            }));
            R.Card(110754, "WORK_004", Cry((game, me, source, target) =>
            {
                foreach (CardClass other in new[] { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN,
                    CardClass.PRIEST, CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR })
                {
                    if (other == me.HeroClass || me.DeckZone.IsFull) continue;
                    var pool = Remix2019.Pool(game, source, c => c.Class == other && c.Type != CardType.HERO);
                    if (pool.Length == 0) continue;
                    var card = Entity.FromCard(me, Pick(game, pool), creator: source);
                    Generic.InsertIntoDeck(me, card, null);
                    Enchant(game, source, "AV_139e", card);
                }
                Generic.Draw(me);
            }));
            R.Card(110756, "WORK_005", Cry((game, me, source, target) =>
            {
                if (me.Hero.Weapon == null) return;
                me.Hero.Weapon.AttackDamage += 2;
                GainDurability(me.Hero.Weapon, 2);
            }));
            R.Card(110759, "WORK_007", PrintedTemporary(Cry((game, me, source, target) => (target as Minion)?.Destroy())),
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            R.Card(110760, "WORK_008", Cry((game, me, source, target) =>
            {
                int spare = 0;
                foreach (var minion in AllMinions(game))
                {
                    spare += Math.Max(0, 4 - minion.Health);
                    Damage(source, minion, 4, spell: true);
                }
                if (spare > 0) Damage(source, me.Hero, spare);
            }));
            R.Card(110761, "WORK_009", Cry((game, me, source, target) =>
            {
                if (target is Minion friend) friend[GameTag.LIFESTEAL] = 1;
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Card(110794, "WORK_012", Cry((game, me, source, target) =>
            {
                while (!me.BoardZone.IsFull && Bring(game, me, source, c => c.IsRace(Race.NAGA)) != null) { }
            }));
            R.Card(110772, "WORK_018", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("WORK_018t"));
            }) });
            R.Keep(112395, "WORK_018t");
            R.Card(110775, "WORK_019", new Power { Trigger = On(TriggerType.TAKE_DAMAGE, (game, me, source, target) =>
                AddToHand(me, source, Cards.FromId("GAME_005")), TriggerSource.SELF) });
            R.Card(110776, "WORK_020", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 8; i++)
                {
                    if (!me.HandZone.IsFull) { AddToHand(me, source, Cards.FromId("EX1_014t")); continue; }
                    var friends = Mine(me);
                    if (friends.Length > 0) Buff(game, source, Pick(game, friends), 1, 1);
                }
            }));
            R.Card(110780, "WORK_021", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length == 0) return;
                var lucky = Pick(game, held);
                Buff(game, source, lucky, 4, 4);
                if (held.Length == 1) Enchant(game, source, "SW_039t2e", lucky);
            }));
            R.Card(110785, "WORK_023", new Power { Trigger = On(TriggerType.TAKE_DAMAGE, (game, me, source, target) =>
                me.Hero.GainArmor((IPlayable)source, 3), TriggerSource.SELF) });
            R.Card(110786, "WORK_024", Cry((game, me, source, target) =>
            {
                for (int i = 0; i < 2; i++) AddToHand(me, source, Cards.FromId("WORK_024t"));
            }));
            R.Token(110787, "WORK_024t", new Power { Trigger = new Trigger(TriggerType.TURN_START)
            {
                TriggerActivation = TriggerActivation.HAND,
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Do((game, me, source, target) =>
                {
                    if (source is Minion bear && bear.Zone == me.HandZone) Buff(game, source, bear, 1, 1);
                })
            } });
            R.Card(110849, "WORK_031", Cry((game, me, source, target) =>
            {
                var dearest = me.HandZone.OrderByDescending(c => c.Cost).FirstOrDefault();
                if (dearest == null || me.DeckZone.IsFull) return;
                Generic.InsertIntoDeck(me, Entity.FromCard(me, dearest.Card, creator: source), -1);
                me.GraveyardZone.Add(me.HandZone.Remove(dearest));
            }));
            bool Place(IPlayable card) => card.Card.Type == CardType.LOCATION;
            R.Card(110855, "WORK_041", new Power { DeathrattleTask = Do((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_041e"), (IPlayable)source, me)) });
            R.Token(110856, "WORK_041e", new Power { Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2))
            {
                Condition = new SelfCondition(Place),
                RemoveTrigger = (TriggerType.PLAY_CARD, new SelfCondition(Place))
            } });
            R.Card(110858, "WORK_042", Cry((game, me, source, target) =>
            {
                if (!(target is Minion kept)) return;
                var card = kept.Card;
                kept.Destroy();
                Generic.AddEnchantmentBlock(game, Cards.FromId("WORK_042e"), (IPlayable)source, me);
                me.AppliedEnchantments.Last()[GameTag.TAG_SCRIPT_DATA_NUM_1] = card.AssetId;
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0),
                (PlayReq.REQ_FRIENDLY_TARGET, 0)));
            R.Token(113333, "WORK_042e", new Power { Trigger = On(TriggerType.TURN_END, (game, me, source, target) =>
                Summon(game, me, source, Cards.FromAssetId(source[GameTag.TAG_SCRIPT_DATA_NUM_1]))) });
            R.Card(110859, "WORK_043", Cry((game, me, source, target) =>
            {
                var sets = new System.Collections.Generic.HashSet<CardSet>();
                foreach (var held in Some(game, me.DeckZone.Where(c => c is Minion).ToArray(), me.DeckZone.Count))
                {
                    if (sets.Count >= 3 || me.BoardZone.IsFull) break;
                    if (!sets.Add(held.Card.Set)) continue;
                    var minion = (Minion)me.DeckZone.Remove(held);
                    Generic.SummonBlock.Invoke(game, minion, -1, source);
                }
            }));
        }
    }
}
