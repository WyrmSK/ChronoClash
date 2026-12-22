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
        private static void PerilsSecond(Remix2019Registrar R)
        {
            R.Card(106574, "VAC_408", Cry((game, me, source, target) => DiscoverFromDeck(game, me, source, c => c is Minion,
                (g, c, s, found) =>
                {
                    foreach (var copy in c.DeckZone.Concat(c.HandZone).Concat(c.BoardZone.Interactable)
                        .Where(x => x.Card.IsSameCardAs(found.Card)).ToArray())
                        Buff(g, s, copy, 2, 1);
                })));
            R.Card(109323, "VAC_960", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                var cheap = me.DeckZone.Where(c => c is Minion && c.Cost == 1).ToArray();
                if (cheap.Length == 0 || me.BoardZone.IsFull) return;
                var one = (Minion)me.DeckZone.Remove(Pick(game, cheap));
                Generic.SummonBlock.Invoke(game, one, -1, source);
            }));
            R.Card(107928, "VAC_438", Cry((game, me, source, target) => Discover(game, me, source,
                Remix2019.Pool(game, source, c => c.Type == CardType.LOCATION))));
            R.Card(108499, "VAC_446", EndOfTurn((game, me, source, target) =>
            {
                foreach (var rested in Mine(me).Where(m => m != source && m.NumAttacksThisTurn == 0)) Buff(game, source, rested, 2, 2);
            }));
            R.Card(108612, "VAC_447", Cry((game, me, source, target) =>
            {
                if (source is Minion deserter && !game.HistoryFacts.Query.StartedInDeck(source.Id, me.Id))
                    GainCharge(deserter);
            }));
            R.Card(106372, "VAC_521", Cry((game, me, source, target) =>
            {
                if (RemixIf.HoldingBigSpell(source)) Summon(game, me, source, ((IPlayable)source).Card);
            }), RemixKit.GlowsWhen(RemixIf.HoldingBigSpell));
            R.Card(106705, "VAC_417", Cry((game, me, source, target) =>
            {
                if (!(target is Minion seen) || me.BoardZone.IsFull) return;
                Summon(game, me, source, seen.Card);
                if (RemixIf.Health20OrLess(source)) seen.Destroy();
            }), RemixKit.GlowsWhen(RemixIf.Health20OrLess, Aim(PlayReq.REQ_TARGET_TO_PLAY, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET)));
            R.Card(106724, "VAC_423", Cry((game, me, source, target) =>
            {
                if (me.DeckZone.Count > 0) Enchant(game, source, "WW_001t14e", me.DeckZone.TopCard);
            }));
            R.Card(105815, "VAC_512", When(TriggerType.TAKE_DAMAGE, TriggerSource.SELF, (game, me, source, target) =>
                Damage(source, me.Hero, game.CurrentEventData?.EventNumber ?? 0)));
            R.Token(109353, "VAC_305t", Rattle((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 4)));
            R.Card(106307, "VAC_305", Cry((game, me, source, target) =>
            {
                Summon(game, me, source, Cards.FromId("VAC_305t"));
                Summon(game, me, source, Cards.FromId("VAC_305t"));
            }));
            R.Card(108338, "VAC_954", Cry((game, me, source, target) =>
            {
                foreach (var school in me.HandZone.Where(c => c is Spell && c.Card[GameTag.SPELL_SCHOOL] > 0)
                    .GroupBy(c => c.Card[GameTag.SPELL_SCHOOL]).ToArray())
                    Cheaper(game, source, Pick(game, school.ToArray()), 2);
            }));
            R.Card(107813, "VAC_943", Rattle((game, me, source, target) =>
            {
                if (game.CurrentPlayer == me) Summon(game, me, source, Cards.FromId("VAC_943t"));
            }));
            R.Card(107771, "VAC_341", Cry((game, me, source, target) =>
            {
                if (!(source is Minion squid)) return;
                if (target is Minion prey && prey.AttackDamage <= squid.AttackDamage) prey.Destroy();
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_ENEMY_TARGET));
            R.Card(106675, "VAC_701", Cry((game, me, source, target) =>
            {
                var weapon = me.Hero.Weapon;
                if (weapon == null) return;
                weapon.AttackDamage = 3;
                weapon.Damage = 0;
                weapon[GameTag.DURABILITY] = 3;
            }));
        }
    }
}
