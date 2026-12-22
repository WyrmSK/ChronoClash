using System;
using System.Linq;
using SabberStoneCore.Actions;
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
    // Remix: the Return to Naxxramas mini-set of March of the Lich King.
    internal static partial class RemixLichKing
    {
        private static void Train(Game game, Controller me, IEntity source) => Discover(game, me, source,
            DiscoverPool(game, source, me.HeroClass, c => c.Type == CardType.MINION && c[GameTag.TAUNT] == 1), ChoiceAction.HAND,
            Run((g, c, s, found, stack) =>
            {
                Generic.AddEnchantmentBlock(g, Cards.FromId("NX2_029e"), (IPlayable)s, c, found.Id);
                var lesson = c.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "NX2_029e");
                if (lesson != null) lesson[GameTag.TAG_SCRIPT_DATA_NUM_2] = g.Turn;
            }));

        private static void Naxxramas(Remix2019Registrar R)
        {
            R.Card(86510, "NX2_012", Cry((game, me, source, target) =>
            {
                Gain(game, me, source, 2);
                game.DeathProcessingAndAuraUpdate();
                Hit(source, target, me.Hero.AttackDamage, true);
            }), AnyMinion);
            R.Card(86574, "NX2_015", new Power { PowerTask = Do((game, me, source, target) => Discover(game, me, source,
                me.DeckZone.Where(c => c is Minion && c.Card.IsRace(Race.BEAST)).Select(c => c.Card)
                    .Distinct(SabberStoneCore.Identity.CardIdentity.Comparer).ToArray(),
                ChoiceAction.STACK, Do((g, c, s, chosen) =>
                {
                    var beast = c.DeckZone.FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
                    if (beast == null || c.BoardZone.IsFull) return;
                    var card = beast.Card;
                    bool twice = Manathirst(c, s is IPlayable played ? played[GameTag.TAG_SCRIPT_DATA_NUM_1] : 10);
                    Generic.SummonBlock.Invoke(g, (Minion)c.DeckZone.Remove(beast), -1, s);
                    if (twice) Summon(g, c, s, card);
                }))) });
            R.Card(86655, "NX2_021", Cry((game, me, source, target) =>
            {
                if (Manathirst(me, 7)) me.Hero.TakeHeal((IPlayable)source, 5);
                else Damage(source, me.Hero, 5);
            }));
            R.Card(86661, "NX2_023", Cry((game, me, source, target) =>
            {
                if (!RemixIf.NoNeutralsInDeck(source)) return;
                var taken = new System.Collections.Generic.HashSet<Race>();
                foreach (var card in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    var races = card.Card.Races.Where(r => r != Race.INVALID && taken.Add(r)).ToArray();
                    if (races.Length > 0) Generic.Draw(me, card);
                }
            }), RemixKit.GlowsWhen(RemixIf.NoNeutralsInDeck));
            R.Card(86621, "NX2_019", Cry((game, me, source, target) =>
            {
                if (!(target is Minion minion)) return;
                Damage(source, minion, 2, true);
                if (minion.Health <= 0) Damage(source, me.Opponent.Hero, 3, true);
            }), AnyMinion);
            R.Card(86624, "NX2_020", Cry((game, me, source, target) =>
            {
                if (!(target is Minion eaten)) return;
                int health = Math.Max(0, eaten.Health);
                eaten.Destroy();
                game.DeathProcessingAndAuraUpdate();
                foreach (var ally in Mine(me).Cast<ICharacter>().Append(me.Hero)) ally.TakeHeal((IPlayable)source, health);
            }), AnyMinion);
            R.Card(86481, "NX2_004", Cry((game, me, source, target) =>
            {
                bool borrowed = RemixIf.PlayedAnotherClassThisTurn(source);
                Hit(source, target, borrowed ? 4 : 1, true);
            }), RemixKit.GlowsWhen(RemixIf.PlayedAnotherClassThisTurn, AnyMinion));
            R.Card(86487, "NX2_006", When(TriggerType.AFTER_ATTACK, TriggerSource.HERO, (game, me, source, target) =>
                Token(game, me, source, "NX2_006t")));
            R.Keep(86488, "NX2_006t");
            R.Card(86502, "NX2_007", Cry((game, me, source, target) =>
            {
                if (RemixIf.ElementalLastTurn(source)) Token(game, me, source, "NX2_007t", 3);
            }), RemixKit.GlowsWhen(RemixIf.ElementalLastTurn));
            R.Keep(86503, "NX2_007t");
            R.Card(86504, "NX2_008", Cry((game, me, source, target) =>
            {
                if (!(target is Minion changed)) return;
                int cost = changed.Card.Cost + 1;
                Discover(game, me, source, Remix2019.Pool(game, source, c => IsMinion(c) && c.Cost == cost),
                    ChoiceAction.STACK, Do((g, c, s, chosen) =>
                    {
                        if (changed.Zone?.Type == Zone.PLAY) Generic.TransformBlock.Invoke(changed.Controller, chosen.Card, changed);
                    }));
            }), AnyMinion);
            R.Card(86505, "NX2_009", Cry((game, me, source, target) =>
            {
                if (!(target is Minion stored)) return;
                stored.IsFrozen = true;
                AddToHand(me, source, stored.Card);
            }), AnyMinion);
            R.Card(86595, "NX2_016", Cry((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Where(m => m.IsRace(Race.DEMON) || m.IsRace(Race.MURLOC)))
                    Grant(game, source, minion, "NX2_016e");
            }));
            Gift(R, 94791, "NX2_016e", (game, me, source, target) => Token(game, me, source, "NX2_016t"));
            R.Keep(86596, "NX2_016t");
            R.Card(86693, "NX2_029", Cry((game, me, source, target) => Train(game, me, source)));
            // "If you play it this turn, repeat this": the player remembers the card and the turn.
            R.Token(86694, "NX2_029e", new Power { Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(source is Enchantment lesson) || !(game.CurrentEventData?.EventSource is IPlayable played)) return;
                    bool today = lesson[GameTag.TAG_SCRIPT_DATA_NUM_2] == game.Turn;
                    if (today && played.Id != lesson[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
                    lesson.Remove();
                    if (today) Train(game, controller, source);
                })
            } });
            R.Card(86718, "NX2_030", Cry((game, me, source, target) =>
            {
                if (!(target is Minion eaten) || !(source is Minion crab)) return;
                eaten.Destroy();
                crab[GameTag.REBORN] = 1;
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_NONSELF_TARGET, 0),
                (PlayReq.REQ_TARGET_WITH_RACE, (int)Race.UNDEAD)));
        }
    }
}
