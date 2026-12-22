using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // remix 8.41: the "If you ..." conditions of the remix's own card scripts. A remix card that checks one of these in its
    // effect registers the same method as its hand glow (RemixKit.GlowsWhen), so the effect fires exactly when the card glows
    // (8.41: Bonechewer Raider and ~190 more never glowed; 8.40 did this for RemixKit.StartedUnique).
    //
    // Each method reads the card (source) and its owner, and is right both while the card waits in hand and once it is
    // played: "another", "other" and "holding" leave the card itself out, so the card counts the same before and after it
    // leaves the hand. They are static methods of an IEntity, which PoweredUp accepts as a hand condition.
    // remix-841-glow (Remix841GlowProof) fails on a remix card that prints one of these conditions and does not glow.
    internal static class RemixIf
    {
        /// <summary>How many times this player has Excavated this game.</summary>
        internal const GameTag Excavated = (GameTag)32900;

        private static Controller Me(IEntity s) => s.Controller;
        private static bool InHand(IEntity s) => s.Zone?.Type == Zone.HAND;
        private static bool Holding(IEntity s, Func<IPlayable, bool> match) => Me(s).HandZone.Any(c => c != s && match(c));
        private static bool HoldingSchool(IEntity s, int school) => Holding(s, c => RemixKit.School(c.Card, school));
        private static bool HoldingCost(IEntity s, int cost) => Holding(s, c => c.Cost == cost);
        private static bool Control(IEntity s, Func<Minion, bool> match) => Me(s).BoardZone.AnyInteractable(m => m != s && match(m));
        private static bool ControlRace(IEntity s, Race race) => Control(s, m => m.IsRace(race));
        private static HistoryWindow ThisTurn(IEntity s) => s.Game.HistoryFacts.Query.ThisTurn;

        // ---- Holding ----
        internal static bool HoldingDragon(IEntity s) => LegacyPoweredUpRules.HoldingDragon((IPlayable)s);
        internal static bool HoldingAnotherClass(IEntity s) => LegacyPoweredUpRules.HoldingAnotherClass((IPlayable)s);
        internal static bool HoldingFrostSpell(IEntity s) => HoldingSchool(s, RemixKit.Frost);
        internal static bool HoldingHolySpell(IEntity s) => HoldingSchool(s, RemixKit.Holy);
        internal static bool HoldingShadowSpell(IEntity s) => HoldingSchool(s, RemixKit.Shadow);
        internal static bool HoldingNatureSpell(IEntity s) => HoldingSchool(s, RemixKit.Nature);
        internal static bool HoldingHolyAndShadowSpell(IEntity s) => HoldingHolySpell(s) && HoldingShadowSpell(s);
        /// <summary>"If you're holding a spell that costs (5) or more".</summary>
        internal static bool HoldingBigSpell(IEntity s) => Holding(s, c => c is Spell && c.Cost >= 5);
        /// <summary>"If you're holding a Secret" it can cast: one not already in play, with room for it.</summary>
        internal static bool HoldingSecret(IEntity s) => !Me(s).SecretZone.IsFull
            && Holding(s, c => c.Card.IsSecret && !Me(s).SecretZone.Any(active => active.Card.IsSameCardAs(c.Card)));
        internal static bool HoldingAnother2Cost(IEntity s) => HoldingCost(s, 2);
        internal static bool HoldingAnother3Cost(IEntity s) => HoldingCost(s, 3);
        internal static bool HoldingAnother4Cost(IEntity s) => HoldingCost(s, 4);

        // ---- What you control ----
        internal static bool ControlMech(IEntity s) => ControlRace(s, Race.MECHANICAL);
        internal static bool ControlMurloc(IEntity s) => ControlRace(s, Race.MURLOC);
        internal static bool ControlPirate(IEntity s) => ControlRace(s, Race.PIRATE);
        internal static bool ControlZerg(IEntity s) => Control(s, m => RemixKit.Zerg(m.Card));
        internal static bool ControlStealthed(IEntity s) => Control(s, m => m.HasStealth);
        internal static bool ControlLackey(IEntity s) => Control(s, m => m.Card[GameTag.MARK_OF_EVIL] == 1);
        internal static bool ControlFourAttack(IEntity s) => Control(s, m => m.AttackDamage >= 4);
        internal static bool ControlTwoOthers(IEntity s) => Me(s).BoardZone.CountInteractable(m => m != s) >= 2;
        /// <summary>"If you control no other minions".</summary>
        internal static bool NoOtherMinions(IEntity s) => !Control(s, m => true);
        internal static bool ControlLocation(IEntity s) => Me(s).BoardZone.HasLocations;
        internal static bool ControlQuest(IEntity s) => Me(s).SecretZone.HasQuest;
        /// <summary>"If your board is full of Mogu Cultists": the six others are, and the card makes the seventh.</summary>
        internal static bool BoardOfMogu(IEntity s)
        {
            var others = Me(s).BoardZone.Where(m => m != s).ToArray(); // untouchable-ok: every slot counts
            return others.Length == Me(s).BoardZone.MaxSize - 1 && others.All(m => m.Card.Id == "ULD_705"); // untouchable-ok: every slot counts
        }
        internal static bool DamagedMinion(IEntity s) => RemixKit.AllMinions(s.Game).Any(m => m.Damage > 0);
        internal static bool OpponentTwoMinions(IEntity s) => Me(s).Opponent.BoardZone.CountInteractable(m => m.Health > 0) >= 2;
        internal static bool OpponentDragon(IEntity s) => Me(s).Opponent.BoardZone.AnyInteractable(m => m.Card.IsRace(Race.DRAGON));

        // ---- Your hero ----
        // Damage that Armor took is damage too; Hero.DamageTakenThisTurn leaves it out.
        internal static bool HeroDamagedThisTurn(IEntity s) => TookDamage(s, Me(s));
        private static bool TookDamage(IEntity s, Controller who) => s.Game.HistoryFacts.Query.HeroTookDamage(who.Id, ThisTurn(s));
        internal static bool AnyHeroDamagedThisTurn(IEntity s) =>
            TookDamage(s, Me(s)) || TookDamage(s, Me(s).Opponent);
        internal static bool HeroHealedThisTurn(IEntity s) => s.Game.HistoryFacts.Query.HealthChanges(ThisTurn(s))
            .Any(f => f.HeroId == Me(s).Hero.Id && f.NewHealth > f.OldHealth);
        internal static bool HeroHealthChangedThisTurn(IEntity s) => s.Game.HistoryFacts.Query.HealthChanges(ThisTurn(s))
            .Any(c => c.ControllerId == Me(s).Id);
        internal static bool ArmorChangedThisTurn(IEntity s) => s.Game.HistoryFacts.Query.HeroArmorChanged(Me(s).Id, ThisTurn(s));
        internal static bool RestoredHealthThisTurn(IEntity s) => HealingRules.RestoredHealthThisTurn(Me(s));
        internal static bool HeroAttackedThisTurn(IEntity s) => Me(s).Hero.NumAttacksThisTurn > 0;
        internal static bool HeroHasArmor(IEntity s) => Me(s).Hero.Armor > 0;
        internal static bool FourArmor(IEntity s) => Me(s).Hero.Armor >= 4;
        internal static bool FiveArmor(IEntity s) => Me(s).Hero.Armor >= 5;
        internal static bool Health15OrLess(IEntity s) => Me(s).Hero.Health <= 15;
        internal static bool Health20OrLess(IEntity s) => Me(s).Hero.Health <= 20;
        internal static bool HeroesHealth42(IEntity s) => Me(s).Hero.Health + Me(s).Opponent.Hero.Health == 42;
        internal static bool WeaponEquipped(IEntity s) => Me(s).Hero.Weapon != null;
        internal static bool HeroPowerUsedThisTurn(IEntity s) => Me(s).HeroPowerActivationsThisTurn > 0;
        internal static bool Overloaded(IEntity s) => Me(s).OverloadLocked > 0 || Me(s).OverloadOwed > 0;
        internal static bool TenManaCrystals(IEntity s) => Me(s).BaseMana >= 10;
        /// <summary>"If you have Spell Damage": a minion's own Spell Damage does not count for it.</summary>
        internal static bool SpellDamage(IEntity s) =>
            Me(s).CurrentSpellPower - (s is Minion m && m.Zone == Me(s).BoardZone ? m.SpellPower : 0) > 0;

        // ---- Your deck ----
        internal static bool NoDuplicatesInDeck(IEntity s) => LegacyPoweredUpRules.NoDuplicatesInDeck((IPlayable)s);
        internal static bool NoNeutralsInDeck(IEntity s) => !Me(s).DeckZone.Any(c => c.Card.Class == CardClass.NEUTRAL);
        internal static bool NoMinionsInDeck(IEntity s) => !Me(s).DeckZone.Any(c => c is Minion);
        internal static bool NoFourCostInDeck(IEntity s) => !Me(s).DeckZone.Any(c => c.Cost == 4);
        internal static bool DeckEmpty(IEntity s) => Me(s).DeckZone.Count == 0;
        internal static bool DeckTenOrFewer(IEntity s) => Me(s).DeckZone.Count <= 10;
        /// <summary>"If there are cards in your deck that didn't start there".</summary>
        internal static bool DeckHasAddedCards(IEntity s) => Me(s).DeckZone.Any(c => !s.Game.HistoryFacts.Query.StartedInDeck(c.Id, Me(s).Id));
        /// <summary>"If this costs more than every minion in your deck" (an empty deck has none to beat).</summary>
        internal static bool CostsMoreThanDeckMinions(IEntity s)
        {
            var deck = Me(s).DeckZone.OfType<Minion>().ToArray();
            return deck.Length > 0 && deck.All(m => m.Card.Cost < ((IPlayable)s).Card.Cost);
        }
        /// <summary>"If this costs less than every minion in your deck".</summary>
        internal static bool CostsLessThanDeckMinions(IEntity s) =>
            Me(s).DeckZone.OfType<Minion>().All(m => m.Card.Cost > ((IPlayable)s).Card.Cost);

        // ---- This turn, last turn, this game ----
        internal static bool ElementalLastTurn(IEntity s) => Me(s).NumElementalsPlayedLastTurn > 0;
        internal static bool SpellLastTurn(IEntity s)
        {
            var query = s.Game.HistoryFacts.Query;
            return query.Plays(query.PreviousTurnOf(Me(s).Id)).Any(play =>
                play.ControllerId == Me(s).Id && s.Game.HistoryEntity(play.EntityId) is Spell);
        }
        internal static bool MinionDiedThisTurn(IEntity s) =>
            s.Game.Player1.NumFriendlyMinionsThatDiedThisTurn + s.Game.Player2.NumFriendlyMinionsThatDiedThisTurn > 0;
        /// <summary>"If a friendly Undead died after your last turn".</summary>
        internal static bool UndeadDiedSinceLastTurn(IEntity s) => UndeadFell(Me(s));
        internal static bool UndeadFell(Controller me) => me.Game.HistoryFacts.Query.Deaths().Any(f =>
            f.Turn >= me.Game.Turn - 1 && me.Game.HistoryEntity(f.EntityId) is Minion m && m.Controller == me && m.Card.IsRace(Race.UNDEAD));
        /// <summary>"If you've played a card from another class this turn" (not this one).</summary>
        internal static bool PlayedAnotherClassThisTurn(IEntity s) => s.Game.HistoryFacts.Query.Plays(ThisTurn(s)).Any(p =>
            p.ControllerId == Me(s).Id && p.EntityId != s.Id
            && s.Game.HistoryEntity(p.EntityId) is IPlayable played
            && played.Card.Class != Me(s).HeroClass && played.Card.Class != CardClass.NEUTRAL);
        /// <summary>"If the last card you played costs (1)" (not this one).</summary>
        internal static bool LastCardCostOne(IEntity s) => s.Game.HistoryFacts.Query.Plays()
            .LastOrDefault(p => p.ControllerId == Me(s).Id && p.EntityId != s.Id)?.PaidCost == 1;
        /// <summary>"If you played an adjacent card this turn" (HandHistoryRules keeps the turn on the card).</summary>
        internal static bool PlayedAdjacentThisTurn(IEntity s) => ((IPlayable)s)[HandHistoryRules.AdjacentTurn] == s.Game.Turn;
        internal static bool CastFiveSpells(IEntity s) => RemixKit.SpellsCast(Me(s)) >= 5;
        internal static bool DiscardedThisGame(IEntity s) => Me(s)[HandHistoryRules.DiscardCount] > 0;
        internal static bool PlayedQuest(IEntity s) => QuestRules.HasPlayedQuest(Me(s));
        internal static bool ExcavatedTwice(IEntity s) => Me(s)[Excavated] >= 2;
        internal static bool InvokedTwice(IEntity s) => Me(s)[GameTag.INVOKE_COUNTER] >= 2;
        internal static bool BuildingStarship(IEntity s) => StarshipRules.Building(Me(s));
        internal static bool FourOtherDragons(IEntity s) => RemixKit.OtherDragonsPlayed((IPlayable)s) >= 4;
        internal static bool EightOtherDragons(IEntity s) => RemixKit.OtherDragonsPlayed((IPlayable)s) >= 8;

        // ---- This card ----
        /// <summary>"If this costs (0)": its Cost in hand; once played, what was paid (a spell another card cast paid
        /// nothing and counts at its Cost, CostRules.PlayedCost).</summary>
        internal static bool CostsZero(IEntity s)
        {
            var card = (IPlayable)s;
            if (InHand(s)) return card.Cost == 0;
            if (card is Spell)
            {
                var cast = s.Game.HistoryFacts.Query.Casts().LastOrDefault(f => f.EntityId == s.Id && f.Outcome == HistoryCastOutcome.Started);
                return CostRules.PlayedCost(card, cast?.CasterKind ?? HistoryCastKind.Effect) == 0;
            }
            return CostRules.PlayedCost(card) == 0;
        }
        internal static bool FourAttack(IEntity s) => s is Minion m && m.AttackDamage >= 4;
        /// <summary>"If drawn this turn", "If this entered your hand this turn": the card's own hand trigger writes the turn
        /// in TAG_SCRIPT_DATA_NUM_1.</summary>
        internal static bool MarkedThisTurn(IEntity s) => ((IPlayable)s)[GameTag.TAG_SCRIPT_DATA_NUM_1] == s.Game.Turn;
        // While holding this (RemixKit.Holding).
        internal static bool SpellWhileHeld(IEntity s) => RemixKit.SpellsWhileHeld((IPlayable)s) > 0;
        internal static bool ThreeSpellsWhileHeld(IEntity s) => RemixKit.SpellsWhileHeld((IPlayable)s) >= 3;
        internal static bool NatureSpellWhileHeld(IEntity s) => RemixKit.PlayedWhileHeld((IPlayable)s).Any(c => RemixKit.School(c, RemixKit.Nature));
        internal static bool HolySpellWhileHeld(IEntity s) => RemixKit.PlayedWhileHeld((IPlayable)s).Any(c => RemixKit.School(c, RemixKit.Holy));
        internal static bool NagaWhileHeld(IEntity s) => RemixKit.PlayedWhileHeld((IPlayable)s).Any(c => RemixKit.IsMinion(c) && c.IsRace(Race.NAGA));
    }

    internal static partial class RemixKit
    {
        /// <summary>The card glows in hand when condition holds. Its effect reads the same method (RemixIf), so the two
        /// cannot drift. also: the card's other settings (Needs, Targets...), applied first.</summary>
        internal static Action<Card> GlowsWhen(Func<IPlayable, bool> condition, Action<Card> also = null) =>
            Both(also, card => card.PoweredUpWhen(condition));

        /// <summary>GlowsWhen for a card that uses its target only then: without the condition it asks for none.</summary>
        internal static Action<Card> AimsWhen(Func<IPlayable, bool> condition, Action<Card> aim) => AimsPowered(GlowsWhen(condition, aim));
        /// <summary>The card asks for a target only while it glows (Quickdraw: Deal 5 damage).</summary>
        internal static Action<Card> AimsPowered(Action<Card> aim) => Both(aim, card => SabberStoneCore.Actions.PoweredAim.Register(card, true));
        /// <summary>The card asks for a target only while it does not glow (Quickdraw: To all enemies instead).</summary>
        internal static Action<Card> AimsUnlessPowered(Action<Card> aim) => Both(aim, card => SabberStoneCore.Actions.PoweredAim.Register(card, false));
    }
}
