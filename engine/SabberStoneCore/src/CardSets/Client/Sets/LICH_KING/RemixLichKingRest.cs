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
        private static void LichKing(Remix2019Registrar R)
        {
            R.Card(86439, "NX2_002", AfterSpell(c => true, (game, me, source, target) =>
            {
                foreach (var foe in Foes(me)) Damage(source, foe, 1);
            }));
            R.Card(86570, "NX2_014", Cry((game, me, source, target) => Draw(game, me, c => c is Spell && c.Card.Cost == 1)));
            R.Card(86691, "NX2_027", Cry((game, me, source, target) =>
            {
                if (RemixIf.FiveArmor(source)) Summon(game, me, source, ((IPlayable)source).Card);
            }), RemixKit.GlowsWhen(RemixIf.FiveArmor));
            R.Card(86692, "NX2_028", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
            {
                me.Hero.GainArmor((IPlayable)source, 4);
                Generic.Draw(me);
            }));
            R.Keep(87317, "NX2_050");
            R.Card(94889, "NX2_051", Cry((game, me, source, target) =>
            {
                if (source is Minion shadow && Manathirst(me, source)) shadow[GameTag.REBORN] = 1;
            }));
            R.Card(78329, "RLK_029", Rattle((game, me, source, target) => HitRandom(game, source, Enemies(me), 4)));
            R.Card(80019, "RLK_113", Rattle((game, me, source, target) =>
            {
                if (game.CurrentPlayer != me) Damage(source, me.Opponent.Hero, 3);
            }));
            R.Card(80084, "RLK_117", When(TriggerType.AFTER_ATTACK, TriggerSource.SELF, (game, me, source, target) =>
            {
                if (source is Minion corporal) corporal.Destroy();
            }));
            R.Card(80087, "RLK_119", Cry((game, me, source, target) =>
            {
                if (target is Minion raised) raised[GameTag.REBORN] = 1;
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_NONSELF_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD)));;
            R.Card(84383, "RLK_216", Cry((game, me, source, target) =>
            {
                foreach (var card in me.DeckZone.Where(c => c.Card[GameTag.DEATHRATTLE] == 1).ToArray())
                    Enchant(game, source, "AV_114e", card);
            }));
            R.Card(86559, "RLK_219", Cry((game, me, source, target) =>
            {
                int heal = KeywordRules.Manathirst(me, 6) ? 6 : 3;
                foreach (var ally in Mine(me).Cast<ICharacter>().Append(me.Hero)) ally.TakeHeal((IPlayable)source, heal);
            }));
            R.Card(84273, "RLK_535", new Power { PowerTask = ComplexTask.Create(
                new RandomTask(1, EntityType.HAND), new DiscardTask(EntityType.STACK),
                new RandomTask(1, EntityType.HAND), new DiscardTask(EntityType.STACK)) });
            R.Card(86136, "RLK_551", Rattle((game, me, source, target) => HitRandom(game, source, Enemies(me), 3)));
            R.Card(85046, "RLK_651", new Power { Aura = new AdaptiveCostEffect(p => p.Controller.Hero.Armor) });
            R.Card(85052, "RLK_657", Both((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 6)));
            R.Card(85053, "RLK_658", Cry((game, me, source, target) =>
            {
                if (!(target is Minion offering)) return;
                int attack = offering.AttackDamage;
                offering.Destroy();
                game.DeathProcessingAndAuraUpdate();
                foreach (var minion in Mine(me).Where(m => m != source && m != offering)) Buff(game, source, minion, attack, 0);
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_FRIENDLY_TARGET, 0),
                (PlayReq.REQ_NONSELF_TARGET, 0), (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD)));;
            R.Card(84204, "RLK_814", Cry((game, me, source, target) =>
            {
                if (source is Minion cultist && RemixIf.HoldingShadowSpell(source)) Buff(game, source, cultist, 1, 1);
            }), RemixKit.GlowsWhen(RemixIf.HoldingShadowSpell));
            R.Card(84370, "RLK_824", When(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, me, source, target) =>
            {
                if (target is Minion raised && raised != source && raised.IsRace(Race.UNDEAD))
                    Buff(game, source, raised, 1, 0);
            }));
            R.Card(84856, "RLK_831", Rattle((game, me, source, target) =>
            {
                var held = me.Opponent.HandZone.Where(c => c is Minion).ToArray();
                if (held.Length > 0) Generic.ChangeEntityBlock.Invoke(me.Opponent, Pick(game, held), ((IPlayable)source).Card, true);
            }));
            R.Card(85152, "RLK_833", Rattle((game, me, source, target) => Summon(game, me, source, Cards.FromId("RLK_833t"))));
            R.Keep(85153, "RLK_833t");
            R.Card(90644, "RLK_845", Rattle((game, me, source, target) =>
            {
                var deck = me.Opponent.DeckZone.ToArray();
                if (deck.Length > 0) AddToHand(me, source, Pick(game, deck).Card);
            }));
            R.Card(80537, "RLK_900", Cry((game, me, source, target) =>
            {
                if (source is Minion rager) rager.Destroy();
            }));
            R.Card(84243, "RLK_914", Rattle((game, me, source, target) =>
                Remix2019.AddRandomToHand(game, me, source, c => School(c, Shadow))));
            R.Card(84387, "RLK_915", Cry((game, me, source, target) =>
            {
                if (target is ICharacter struck && Holding(me, source, Race.DRAGON)) Damage(source, struck, 3);
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE_AND_DRAGON_IN_HAND, PlayReq.REQ_NONSELF_TARGET));
            R.Card(84388, "RLK_916", Cry((game, me, source, target) =>
            {
                if (source is Minion drake && RemixIf.HoldingDragon(source)) Buff(game, source, drake, 1, 1);
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(85651, "RLK_957", Rattle((game, me, source, target) =>
            {
                var undead = Mine(me).Where(m => m != source && m.IsRace(Race.UNDEAD) && m.Health > 0).ToArray();
                if (undead.Length > 0) Buff(game, source, Pick(game, undead), 2, 1);
            }));
        }
    }
}
