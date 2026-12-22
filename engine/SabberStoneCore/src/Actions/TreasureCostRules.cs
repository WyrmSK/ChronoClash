using System;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    /// <summary>Dungeon Run's cost treasures (Scepter of Summoning, Grommash's Armguards, Khadgar's Scrying Orb, Glyph of
    /// Warding) enchant the cards their owner holds and keeps in the deck at Start of Game, and from then on every matching
    /// card that reaches that hand: a Discover, a generated card, a card shuffled in and drawn, a minion returned to the hand.
    /// remix 8.17 (user: "tiene que aplicar a todo esbirro de la mano, venga de donde venga"): the treasures enchanted only the
    /// cards present at the start, as the 2017 Dungeon Run did, so a Discovered 8-Cost minion kept its 8 under Scepter.
    /// The enchantment is the treasure's own (LOOTA_803e...), applied once per card: later discounts stack on top of it.</summary>
    public static class TreasureCostRules
    {
        /// <summary>On a controller: one bit per cost treasure that changes that controller's cards.</summary>
        public const GameTag Active = (GameTag)34800;
        /// <summary>On a card: one bit per cost treasure whose enchantment it already took (cleared with the card's tags on a
        /// reset, when the enchantment goes too).</summary>
        public const GameTag Taken = (GameTag)34801;
        public static bool IsInternalTag(GameTag tag) => tag == Active || tag == Taken;

        private sealed class Row
        {
            public readonly int Bit; public readonly string Treasure, Enchantment; public readonly Func<IPlayable, bool> Which;
            public Row(int bit, string treasure, string enchantment, Func<IPlayable, bool> which)
            { Bit = bit; Treasure = treasure; Enchantment = enchantment; Which = which; }
        }

        private static readonly Row[] Rows = {
            // Glyph of Warding: Enemy minions cost (1) more. (Bit 1 is the one row held by the opponent: Sources.)
            new Row(1, "LOOTA_831", "LOOTA_831e", p => p is Minion),
            // Grommash's Armguards: Your weapons cost (1).
            new Row(2, "LOOTA_818", "LOOTA_818e", p => p is Weapon),
            // Khadgar's Scrying Orb: Your spells cost (1) less.
            new Row(4, "LOOTA_824", "LOOTA_824e", p => p is Spell),
            // Scepter of Summoning: Your minions that cost (5) or more cost (5) (its cost as it reaches the hand).
            new Row(8, "LOOTA_803", "LOOTA_803e", p => p is Minion && p.Cost > 5),
        };

        private static Row RowOf(string treasure) => Array.Find(Rows, r => r.Treasure == treasure)
            ?? throw new ArgumentException("Not a cost treasure: " + treasure, nameof(treasure));

        /// <summary>The treasure's Start of Game: enchants <paramref name="owner"/>'s matching cards in hand and deck, and
        /// keeps doing so for the cards that reach that hand later (<see cref="OnHandEntry"/>).</summary>
        internal static void Start(IPlayable treasure, Controller owner)
        {
            Row row = RowOf(treasure.Card.Id);
            owner[Active] |= row.Bit;
            // Each copy of a repeatable treasure (upstream #372: two Glyphs of Warding) enchants once, so the discounts stack.
            foreach (var target in System.Linq.Enumerable.ToList(System.Linq.Enumerable.Concat(owner.HandZone, owner.DeckZone)))
                if (row.Which(target)) Enchant(row, treasure, target);
        }

        /// <summary>Called by the hand for each card that enters it.</summary>
        internal static void OnHandEntry(IPlayable entity)
        {
            int active = entity.Controller?[Active] ?? 0;
            if (active == 0) return;
            foreach (Row row in Rows)
            {
                if ((active & row.Bit) == 0) continue;
                if ((entity[Taken] & row.Bit) != 0 || !row.Which(entity)) continue;
                foreach (IPlayable treasure in Sources(entity, row)) Enchant(row, treasure, entity);
            }
        }

        private static void Enchant(Row row, IPlayable treasure, IPlayable target)
        {
            target[Taken] |= row.Bit;
            Generic.AddEnchantmentBlock(target.Game, Cards.FromId(row.Enchantment), treasure, target);
        }

        // The loadout card that resolved the treasure (StartOfGameRules.AddLoadout leaves it set aside), either side's.
        // Every copy that changes this card's controller (Glyph of Warding sits with the opponent), for a repeatable treasure.
        private static System.Collections.Generic.IEnumerable<IPlayable> Sources(IPlayable entity, Row row)
        {
            Controller holder = row.Bit == 1 ? entity.Controller.Opponent : entity.Controller;
            foreach (var card in System.Linq.Enumerable.ToList(holder.SetasideZone))
                if (card.Card.Id == row.Treasure && card[StartOfGameRules.Loadout] == 1) yield return card;
        }
    }
}
