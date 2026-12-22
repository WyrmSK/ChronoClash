using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    internal static partial class RemixRest
    {
        private static void WhizbangSecond(Remix2019Registrar R)
        {
            R.Card(104615, "TOY_804", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Controller.CurrentSpellPower > 0 ? 3 : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    Summon(game, me, source, Cards.FromId("TOY_804t"));
                    Summon(game, me, source, Cards.FromId("TOY_804t"));
                })
            });
            R.Card(104618, "TOY_806", Cry((game, me, source, target) =>
            {
                var legends = Remix2019.Pool(game, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY);
                for (int i = 0; i < 10 && legends.Length > 0 && !me.DeckZone.IsFull; i++)
                {
                    var made = Entity.FromCard(me, Pick(game, legends), creator: source);
                    Generic.ShuffleIntoDeck(me, source, made);
                    Enchant(game, source, RemixKit.CostsOne, made);
                }
            }));
            R.Card(103156, "TOY_355", When(TriggerType.DEATH, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(target is Minion fallen) || !fallen.IsRace(Race.BEAST)) return;
                var made = Remix2019.AddRandomToHand(game, me, source,
                    c => IsMinion(c) && c.IsRace(Race.BEAST) && c.Rarity == Rarity.LEGENDARY);
                if (made != null) Cheaper(game, source, made, 2);
            }));
            R.Card(103352, "TOY_377", Cry((game, me, source, target) =>
            {
                if (!(target is ICharacter struck)) return;
                Damage(source, struck, 3, true);
                if (struck.Health <= 0) Summon(game, me, source, Cards.FromId("CS2_033"));
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY));
            R.Card(109165, "TOY_101", Cry((game, me, source, target) =>
            {
                foreach (var foe in Some(game, Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray(), 3))
                    Damage(source, foe, 3);
            }));
            R.Card(104977, "TOY_531", When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (!(game.CurrentEventData?.EventSource is Spell spell)) return;
                int cost = CostRules.PlayedCost(spell);
                while (!me.BoardZone.IsFull)
                {
                    var pool = Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost);
                    if (pool.Length == 0 || Summon(game, me, source, Pick(game, pool)) == null) return;
                }
            }));
            R.Card(103330, "TOY_506", Cry((game, me, source, target) =>
            {
                foreach (var race in new[] { Race.BEAST, Race.DRAGON, Race.ELEMENTAL, Race.MURLOC })
                    Random(game, me, source, c => IsMinion(c) && c.Cost == 3 && c.IsRace(race));
            }));
            R.Card(103336, "TOY_508", Cry((game, me, source, target) =>
            {
                if (target is ICharacter struck) Damage(source, struck, 2, true);
                Summon(game, me, source, Cards.FromId("hexfrog"));
                Summon(game, me, source, Cards.FromId("hexfrog"));
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY));
            R.Card(104854, "TOY_914", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("TOY_914t"));
                Summon(game, me, source, Cards.FromId("TOY_914t"));
            }));
            R.Card(104858, "TOY_916", Cry((game, me, source, target) =>
                Draw(game, me, c => c is Spell && School(c.Card, Shadow), card =>
                {
                    if (me.HandZone.IsFull) return;
                    var copy = Entity.FromCard(me, card.Card, creator: source);
                    TemporaryRules.Make(copy);
                    Generic.AddHandPhase.Invoke(me, copy);
                })));
            R.Card(102408, "TOY_908", Rattle((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("GVG_110t"));
                Summon(game, me, source, Cards.FromId("GVG_110t"));
            }));
            R.Card(108617, "MIS_301", Cry((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("EX1_158t"));
                for (int i = Mine(me).Count(m => m.Card.Name == "Treant"); i > 0; i--) Generic.Draw(me);
            }));
            R.Card(105582, "MIS_712", Cry((game, me, source, target) =>
            {
                if (source is Minion giant && RemixIf.TenManaCrystals(source)) Buff(game, source, giant, 7, 7);
            }), RemixKit.GlowsWhen(RemixIf.TenManaCrystals));
            R.Card(105521, "MIS_104", Cry((game, me, source, target) => Temporaries(game, me, source, 5,
                c => IsMinion(c) && c.IsRace(Race.BEAST))));
            R.Card(105552, "MIS_708", Cry((game, me, source, target) => Temporaries(game, me, source, 5,
                c => c.Class != me.HeroClass && c.Class != CardClass.NEUTRAL && c.Class != CardClass.DEMONHUNTER
                    && c.Class != CardClass.DEATHKNIGHT)));
            R.Card(105505, "MIS_705", Cry((game, me, source, target) => Temporaries(game, me, source, 5,
                c => IsMinion(c) && c[GameTag.TAUNT] == 1)));
            R.Card(105573, "MIS_107", Cry((game, me, source, target) =>
            {
                int total = 3 + me.CurrentSpellPower + (RemixIf.NoMinionsInDeck(source) ? 3 : 0);
                for (int i = 0; i < total; i++)
                {
                    var live = Foes(me).Where(m => m.Health > 0).ToArray();
                    if (live.Length == 0) return;
                    Damage(source, Pick(game, live), 1);
                }
            }), RemixKit.GlowsWhen(RemixIf.NoMinionsInDeck));
            R.Card(108619, "MIS_302", Cry((game, me, source, target) =>
            {
                if (!(target is Minion chilled)) return;
                chilled.IsFrozen = true;
                Summon(game, me, source, chilled.Card,
                    with: born => born.IsFrozen = true);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET));
            R.Card(109150, "MIS_314", Rattle((game, me, source, target) =>
            {
                for (int i = 0; i < 3; i++) Random(game, me, source, c => IsMinion(c) && c.Cost == 1);
            }));
            R.Card(105556, "MIS_709", new Power
            {
                Aura = new AdaptiveCostEffect(p => p.Game.HistoryFacts.Query.Plays(p.Game.HistoryFacts.Query.ThisTurn)
                    .Any(f => f.ControllerId == p.Controller.Id && p.Game.HistoryEntity(f.EntityId) is Spell cast
                        && School(cast.Card, Holy)) ? Math.Max(0, p.Card.Cost - 1) : 0),
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is Minion struck) Damage(source, struck, 4, true);
                })
            }, card =>
            {
                card.Tags[GameTag.LIFESTEAL] = 1;
                Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET)(card);
            });;
            R.Card(105587, "MIS_714", Cry((game, me, source, target) =>
            {
                if (!(target is Minion original) || me.BoardZone.IsFull) return;
                var copy = Summon(game, me, source, original.Card);
                if (copy != null) Adventures.DungeonRun.BossHelpers.ForcedAttack(copy, original);
            }), Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(105142, "MIS_903", new Power
            {
                PowerTask = Do((game, me, source, target) => { for (int i = 0; i < 3; i++) Generic.Draw(me); }),
                ComboTask = Do((game, me, source, target) =>
                {
                    for (int i = 0; i < 3; i++) Generic.Draw(me);
                    var foes = Foes(me);
                    if (foes.Length > 0) Pick(game, foes).Destroy();
                })
            });
            R.Card(105502, "MIS_703", Cry((game, me, source, target) =>
                me.Hero.Damage = Math.Max(0, me.Hero.BaseHealth - 15)));
            R.Card(105500, "MIS_701", Cry((game, me, source, target) =>
            {
                var legends = Remix2019.Pool(game, source, c => IsMinion(c) && c.Rarity == Rarity.LEGENDARY);
                if (legends.Length == 0) return;
                foreach (var minion in AllMinions(game))
                    Generic.TransformBlock.Invoke(minion.Controller, Pick(game, legends), minion);
            }));
            R.Card(108624, "MIS_306", new Power(), card => card.Overload = 4);
        }
    }
}
