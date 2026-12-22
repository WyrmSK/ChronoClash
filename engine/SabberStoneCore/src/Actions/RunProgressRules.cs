using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // Cards that scale with a run's progress ("for each Boss you've defeated this run", Dungeon Run's Loyal Sidekick,
    // Primordial Wand, Shifting Hourglass). At the start of a run fight (GameConfig.PlayerNRunBossesDefeated) each such card in
    // its owner's hand and deck carries the count as TAG_SCRIPT_DATA_NUM_1, which the client's card text shows and the card's
    // effect reads; a registered card may also change itself (Loyal Sidekick's stats).
    public static class RunProgressRules
    {
        private static readonly Dictionary<int, Action<IPlayable, int>> Scaled = new Dictionary<int, Action<IPlayable, int>>();

        internal static void Mark(Card card, Action<IPlayable, int> apply = null) => Scaled[card.AssetId] = apply;

        public static int Count(IPlayable card) => card[GameTag.TAG_SCRIPT_DATA_NUM_1];

        // The run's count on its player (private, BossRules' internal range): a scaled card created during the fight (a Treasure
        // Coffer's or Master Chest's treasure, a Magic Mirror copy) carries it as well.
        internal const GameTag Progress = (GameTag)34703;

        internal static void Apply(Controller owner, int bossesDefeated)
        {
            if (bossesDefeated < 0 || bossesDefeated > 100) throw new ArgumentOutOfRangeException(nameof(bossesDefeated));
            if (bossesDefeated == 0 || Scaled.Count == 0) return;
            owner[Progress] = bossesDefeated;
            foreach (var card in owner.HandZone.Concat(owner.DeckZone).Where(p => Scaled.ContainsKey(p.Card.AssetId)).ToList())
            {
                card[GameTag.TAG_SCRIPT_DATA_NUM_1] = bossesDefeated;
                Scaled[card.Card.AssetId]?.Invoke(card, bossesDefeated);
            }
        }

        // A remix run's relic-set bonus (GameConfig.Player1OpeningHandDiscount): after the mulligans, the most expensive card of
        // the opening hand (the left-most of a tie; never a 0-cost card) costs `amount` less.
        internal static void OpeningDiscount(Controller owner, int amount)
        {
            if (amount < 0 || amount > 10) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0) return;
            IPlayable target = null;
            foreach (IPlayable card in owner.HandZone)
                if (card.Cost > 0 && (target == null || card.Cost > target.Cost)) target = card;
            if (target != null) SabberStoneCore.Enchants.Effects.ReduceCost(amount).ApplyTo(target);
        }

        // A remix run's camp discount (GameConfig.Player1HeroPowerDiscount; the relic sets' bonus until remix 8.37): the owner's
        // Hero Power costs `amount` less for the whole game, never less than (1). remix 8.52: the discount is the player's, not
        // the power's: PowerDiscount on the player keeps it, and every power they get (a hero card, Galakrond, a replaced or a
        // second power) takes it once (Discounted on the power), from Hero.HeroPower and BasicHeroPowerRules.InstallSecondary.
        // Both tags are private: never sent to the client.
        private const GameTag PowerDiscount = (GameTag)34713, Discounted = (GameTag)34714;
        public static bool IsInternalTag(GameTag tag) => tag == PowerDiscount || tag == Discounted;

        internal static void HeroPowerDiscount(Controller owner, int amount)
        {
            if (amount < 0 || amount > 10) throw new ArgumentOutOfRangeException(nameof(amount));
            if (amount == 0) return;
            owner[PowerDiscount] = amount;
            foreach (var power in owner.HeroPowers.ToArray()) DiscountPower(power);
        }

        // A power its player did not have before. One that comes back (Sulfuras' swap) was discounted when it arrived.
        internal static void DiscountPower(HeroPower power)
        {
            // The plain tag tables: a player being cloned sets its power before it has its aura tables.
            if (power?.Controller == null || !power.Controller.NativeTags.TryGetValue(PowerDiscount, out int amount)
                || power.NativeTags.ContainsKey(Discounted)) return;
            power[Discounted] = 1;
            int by = CostRules.FlooredReduction(amount, 1, power.Cost);
            if (by > 0) SabberStoneCore.Enchants.Effects.ReduceCost(by).ApplyTo(power);
        }

        // Entity.FromCard: a scaled card made for a player with run progress, after its creation is in the history.
        internal static void OnCreated(Controller owner, IPlayable card)
        {
            if (Scaled.Count == 0 || owner == null || !Scaled.TryGetValue(card.Card.AssetId, out var apply)) return;
            int bosses = owner[Progress];
            if (bosses <= 0) return;
            card[GameTag.TAG_SCRIPT_DATA_NUM_1] = bosses;
            apply?.Invoke(card, bosses);
        }
    }
}
