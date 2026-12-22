using System;
using System.Linq;
using SabberStoneCore.Actions;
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
    // Cards that look back at what was played, or rearrange a deck.
    internal static class RemixSecondOdds
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static Enchantment Grant(Game game, Controller me, IEntity source, string id)
        {
            Generic.AddEnchantmentBlock(game, Cards.FromId(id), (IPlayable)source, me);
            return me.AppliedEnchantments?.LastOrDefault();
        }

        // A card that counts the spells cast while it is held (RemixKit.Holding).
        private static Power Holding(Act cry) => RemixKit.Holding(new Power { PowerTask = Do(cry) });

        private static Card[] SpellsHeld(Game game, Controller me, IEntity source) =>
            PlayedWhileHeld((IPlayable)source).Where(IsSpell).ToArray();

        // A Choose One spell is recast with the option it was played with.
        private static void Recast(Game game, Controller me, IEntity source, PlayHistoryEntry last, ICharacter[] aims)
        {
            var spell = (Spell)Entity.FromCard(me, last.SourceCard, creator: source);
            int option = PlayedOption(me, last.SourceId, out bool both);
            var aimBy = SettleChoice(game, spell, ref option, both);
            var targets = aims.Where(a => aimBy.ValidPlayTargets.Contains(a)).ToArray();
            if (targets.Length > 0) Generic.CastSpell.Invoke(me, game, spell, Pick(game, targets), option);
        }

        // The last spell this player aimed at a character of the given side.
        private static PlayHistoryEntry LastAimed(Controller me, bool atEnemy) => me.PlayHistory.LastOrDefault(e =>
            e.SourceCard.Type == CardType.SPELL && e.TargetCard != null
            && (e.TargetController != me.PlayerId) == atEnemy
            && (atEnemy || e.TargetCard.Type == CardType.MINION));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            R.Card(62877, "BAR_313", Cry((game, me, source, target) =>
            {
                if (RemixIf.RestoredHealthThisTurn(source) && source is Minion self) Enchant(game, source, "BAR_313e", self);
            }), RemixKit.GlowsWhen(RemixIf.RestoredHealthThisTurn));

            R.Card(65590, "DED_501", Cry((game, me, source, target) =>
            {
                var last = LastAimed(me, atEnemy: false);
                if (last.SourceCard != null && source is Minion self) Recast(game, me, source, last, new ICharacter[] { self });
            }));
            R.Card(106571, "VAC_407", Cry((game, me, source, target) =>
            {
                var last = LastAimed(me, atEnemy: true);
                if (last.SourceCard == null) return;
                var foes = Foes(me).Where(m => !m.ToBeDestroyed).Cast<ICharacter>().Append(me.Opponent.Hero).ToArray();
                Recast(game, me, source, last, foes);
            }));

            R.Card(102472, "TOY_054", Holding((game, me, source, target) =>
            {
                if (!RemixIf.SpellWhileHeld(source)) return;
                DiscoverFromDeck(game, me, source, c => true);
            }), RemixKit.GlowsWhen(RemixIf.SpellWhileHeld));
            R.Card(106306, "VAC_304", Holding((game, me, source, target) =>
            {
                var held = SpellsHeld(game, me, source);
                if (RemixIf.ThreeSpellsWhileHeld(source)) Discover(game, me, source,
                    held.GroupBy(c => c.AssetId).Select(g => g.First()).ToArray(), ChoiceAction.HAND);
            }), RemixKit.GlowsWhen(RemixIf.ThreeSpellsWhileHeld, Shows(SpellsWhileHeld)));

            R.Card(108431, "VAC_444", Cry((game, me, source, target) => Stack(game, me, source, 0)));

            R.Card(74988, "TID_700", Cry((game, me, source, target) =>
            {
                var theirs = me.Opponent.DeckZone;
                var bottom = theirs.Take(3).ToArray();
                if (bottom.Length == 0) return;
                var sunk = Pick(game, bottom);
                theirs.PutOnTop(sunk);
                sunk.Cost = 6;
            }));

            R.Card(102151, "DEEP_001", Cry((game, me, source, target) =>
            {
                var beasts = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.BEAST));
                Discover(game, me, source, beasts, ChoiceAction.HAND, Do((g, c, s, beast) =>
                {
                    if (beast == null) return;
                    s[GameTag.TAG_SCRIPT_DATA_ENT_1] = beast.Id;
                    var dead = Remix2019.Pool(g, s, x => x.Type == CardType.MINION && x.IsRace(Race.UNDEAD));
                    Discover(g, c, s, dead, ChoiceAction.HAND, Do((game2, me2, source2, undead) =>
                    {
                        if (!(undead is Minion second) || !game2.IdEntityDic.TryGetValue(
                                source2[GameTag.TAG_SCRIPT_DATA_ENT_1], out var found) || !(found is Minion first))
                            return;
                        int attack = first[GameTag.ATK], health = first[GameTag.HEALTH];
                        first[GameTag.ATK] = second[GameTag.ATK];
                        first[GameTag.HEALTH] = second[GameTag.HEALTH];
                        second[GameTag.ATK] = attack;
                        second[GameTag.HEALTH] = health;
                    }));
                }));
            }));

            R.Card(87285, "NX2_044", Cry((game, me, source, target) =>
            {
                var cheap = ClassPool(game, source, me.HeroClass, c => c.Cost == 1);
                Discover(game, me, source, cheap, ChoiceAction.HAND, Do((g, c, s, found) =>
                {
                    // The opponent guesses one of the three offers.
                    g.OnRandomHappened(true);
                    if (found != null && g.Random.Next(3) == 0) AddToHand(c.Opponent, s, found.Card);
                }));
            }));

            R.Card(86507, "NX2_010", Cry((game, me, source, target) =>
            {
                if (!(source is Minion self) || me.BaseMana < ((IPlayable)source).Card[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
                Buff(game, source, self, 4, 4);
                GainCharge(self);
            }));

            R.Card(77642, "REV_504", Cry((game, me, source, target) => Grant(game, me, source, "REV_504e")));
            R.Token(79146, "REV_504e", new Power { Trigger = new MultiTrigger(
                new Trigger(TriggerType.PREDAMAGE)
                {
                    TriggerSource = TriggerSource.HERO,
                    FastExecution = true,
                    Condition = new SelfCondition(p => p.Game.CurrentEventData.EventNumber > 1),
                    SingleTask = Do((game, me, source, target) => game.CurrentEventData.EventNumber = 1)
                },
                On(TriggerType.TURN_START, (game, me, source, target) => ((Enchantment)source).Remove())) });
        }

        // Three picks from the deck; each goes under the ones already chosen, so they are drawn in that order.
        private static void Stack(Game game, Controller me, IEntity source, int placed)
        {
            var below = me.DeckZone.Take(me.DeckZone.Count - placed)
                .Select(p => p.Card).GroupBy(c => c.AssetId).Select(g => g.First()).ToArray();
            if (placed >= 3 || below.Length == 0) return;
            Discover(game, me, source, below, ChoiceAction.STACK, Do((g, c, s, chosen) =>
            {
                var card = c.DeckZone.Take(c.DeckZone.Count - placed)
                    .FirstOrDefault(p => p.Card.IsSameCardAs(chosen.Card));
                if (card == null) return;
                c.DeckZone.Remove(card);
                c.DeckZone.Add(card, c.DeckZone.Count - placed);
                Stack(g, c, s, placed + 1);
            }));
        }
    }
}
