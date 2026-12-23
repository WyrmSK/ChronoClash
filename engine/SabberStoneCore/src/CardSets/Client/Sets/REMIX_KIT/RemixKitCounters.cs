using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // The numbers a remix card prints and the counts it acts on.
    //
    // The client builds a card's text from the card's own tags, which the plugin forwards as they change:
    // - "(N left!)" / "(Ready!)" with ENTITY_TAG_THRESHOLD (2459 names the counted tag, 2 = TAG_SCRIPT_DATA_NUM_1; 2460 is the
    //   goal): EntityTagThresholdCardTextBuilder prints goal - count, and "(Ready!)" once the count reaches the goal. The tag
    //   holds the count done, not the count left.
    // - "(@)", "Deal @ damage", "Infuse (@)": ScriptDataNum1CardTextBuilder puts TAG_SCRIPT_DATA_NUM_1 in place of "@" and
    //   re-reads the text when that tag changes.
    // - "(N left!)" with PLAYER_TAG_THRESHOLD (1115 names a player tag, 1116 is the goal): the count lives on the player,
    //   and the card's text is re-read when the card's TAG_SCRIPT_DATA_NUM_1 changes (Card.PlayerThresholdDisplay).
    // An effect that counts from history when the card is played, and writes nothing while the card waits in hand, leaves
    // the printed number at its first value all game (12/12: Commander Sivara never counted down). So a card that prints a
    // count registers it with Shows (or ShowsInPlay, ShowsPlayerCount), and its effect reads the same static method.
    internal static partial class RemixKit
    {
        /// <summary>The card prints count(card) from TAG_SCRIPT_DATA_NUM_1, kept current in hand at every aura update
        /// (Card.HistoryDisplay). count must be a static method; the card's effect should read the same one.</summary>
        internal static Action<Card> Shows(Func<IPlayable, int> count) =>
            card => card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, count);

        /// <summary>For text with "{0}" and "{1}" (ScriptDataNum1Num2CardTextBuilder): the second number, TAG_SCRIPT_DATA_NUM_2.
        /// Only for a card that keeps nothing else in that tag.</summary>
        internal static Action<Card> ShowsSecond(Func<IPlayable, int> count) =>
            card => card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_2, count);

        /// <summary>As <see cref="Shows"/>, and on the board too: for a Deathrattle, aura or location that acts on the count
        /// later.</summary>
        internal static Action<Card> ShowsInPlay(Func<IPlayable, int> count) => card =>
        {
            card.HistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, count);
            card.BoardHistoryDisplay(GameTag.TAG_SCRIPT_DATA_NUM_1, count);
        };

        /// <summary>A PLAYER_TAG_THRESHOLD card: the player tag it names holds count too (Card.PlayerThresholdDisplay).</summary>
        internal static Action<Card> ShowsPlayerCount(Func<IPlayable, int> count) => card => card.PlayerThresholdDisplay(count);

        /// <summary>Both card settings, in order (either may be null).</summary>
        internal static Action<Card> Both(Action<Card> first, Action<Card> then) =>
            first == null ? then : then == null ? first : card => { first(card); then(card); };

        /// <summary>"(Trade to upgrade!)": each trade adds step to the number the card prints (TAG_SCRIPT_DATA_NUM_1), which its effect
        /// reads (remix 8.73: two of the Wind-Up cards had no upgrade, and one counted where its text does not look).</summary>
        internal static Action<Controller, IPlayable> TradeUpgrades(int step = 1) =>
            (controller, card) => card[GameTag.TAG_SCRIPT_DATA_NUM_1] += step;

        // ---- Counts shared by several cards ----

        /// <summary>The cards this player has played this game, in order (HistoryFacts plays).</summary>
        internal static IEnumerable<(int EntityId, int Turn, Card Card)> Played(Controller me)
        {
            var game = me.Game;
            foreach (var p in game.HistoryFacts.Query.Plays())
                if (p.ControllerId == me.Id && game.IdEntityDic.TryGetValue(p.EntityId, out var entity))
                    yield return (p.EntityId, p.Turn, entity.Card);
        }

        /// <summary>Spells this player has cast this game ("If you've cast 5 or more spells this game").</summary>
        internal static int SpellsCast(Controller me) => Played(me).Count(p => IsSpell(p.Card));
        internal static int SpellsCast(IPlayable card) => SpellsCast(card.Controller);

        /// <summary>Different spell schools this player has cast this game.</summary>
        internal static int SchoolsCast(Controller me) => Played(me).Where(p => IsSpell(p.Card))
            .Select(p => p.Card[GameTag.SPELL_SCHOOL]).Where(s => s != 0).Distinct().Count();
        internal static int SchoolsCast(IPlayable card) => SchoolsCast(card.Controller);

        /// <summary>Turns in a row, ending with the previous one, in which this player played an Elemental.</summary>
        internal static int ElementalStreak(Controller me)
        {
            var turns = Played(me).Where(p => IsMinion(p.Card) && p.Card.IsRace(Race.ELEMENTAL)).Select(p => p.Turn).ToHashSet();
            int count = 0;
            for (int turn = me.Game.Turn - 2; turn > 0 && turns.Contains(turn); turn -= 2) count++;
            return count;
        }
        internal static int ElementalStreak(IPlayable card) => ElementalStreak(card.Controller);

        /// <summary>Other Dragons this player has played this game.</summary>
        internal static int OtherDragonsPlayed(IPlayable card) =>
            Played(card.Controller).Count(p => p.EntityId != card.Id && IsMinion(p.Card) && p.Card.IsRace(Race.DRAGON));

        // ---- "While holding this" ----
        // A held card remembers in TAG_SCRIPT_DATA_NUM_2 how many cards its owner had played when it came to the hand; what
        // was played after that was played while holding it.

        /// <summary>The power of a card that counts what is played while it is held: it remembers where the count starts.</summary>
        internal static Power Holding(Power power)
        {
            power.HandEntryTask = Run((game, controller, source, target, stack) =>
                ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2] = Played(controller).Count());
            return power;
        }

        /// <summary>A card printed Temporary (Deadline): it is, each time it comes to the hand.</summary>
        internal static Power PrintedTemporary(Power power)
        {
            power.HandEntryTask = Run((game, controller, source, target, stack) => SabberStoneCore.Actions.TemporaryRules.Make((IPlayable)source));
            return power;
        }

        /// <summary>The cards its owner played while holding this card.</summary>
        internal static Card[] PlayedWhileHeld(IPlayable held) => Played(held.Controller)
            .Skip(held[GameTag.TAG_SCRIPT_DATA_NUM_2]).Where(p => p.EntityId != held.Id).Select(p => p.Card).ToArray();

        /// <summary>Spells cast while holding this card ("If you've cast three spells while holding this").</summary>
        internal static int SpellsWhileHeld(IPlayable held) => PlayedWhileHeld(held).Count(IsSpell);
    }
}
