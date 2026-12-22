using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    public enum CompanionKind { Dragon, Beast, Elemental, Mech, Murloc, Undead, Demon, Naga, Totem, Quilboar }

    // remix, the companions (RunCompanionRules says when they act): a small friend beside the Hero Power, one a side, in three forms, each
    // better than the one before. Like the chronos (RemixChronos), each form borrows the id of a client Hero Power no run uses; the
    // plugin gives them their names, texts and art (NativeCompanions).
    public static class RemixCompanions
    {
        public const int Kinds = 10, Forms = 3;
        // The Totem's "send it to the bottom" among its offers; the enchantments of the Demon's forms.
        public const string Bottom = "DALA_902";
        public static readonly IReadOnlyList<string> Weakened = new[] { "DALA_BOSS_48e", "DALA_BOSS_16e", "DALA_BOSS_22ex" };
        // The most cards of the hand the client's choice shows well.
        private const int HandOffers = 6;

        // By kind, then form.
        private static readonly (int Dbf, string Id)[][] Ids = {
            new[] { (56027, "DALA_BOSS_47px"), (55988, "DALA_BOSS_02px"), (53668, "DALA_BOSS_03p") },
            new[] { (55989, "DALA_BOSS_03px"), (53559, "DALA_BOSS_04p"), (53573, "DALA_BOSS_05p") },
            new[] { (55990, "DALA_BOSS_06px"), (54078, "DALA_BOSS_07p"), (55991, "DALA_BOSS_08px") },
            new[] { (54359, "DALA_BOSS_65p"), (53563, "DALA_BOSS_09p"), (55992, "DALA_BOSS_09px") },
            new[] { (56359, "DALA_BOSS_10px"), (55993, "DALA_BOSS_11px"), (56321, "DALA_BOSS_12px") },
            new[] { (53638, "DALA_BOSS_14p"), (55995, "DALA_BOSS_14px"), (53569, "DALA_BOSS_16p") },
            new[] { (55996, "DALA_BOSS_16px"), (55997, "DALA_BOSS_18px"), (55998, "DALA_BOSS_19px") },
            new[] { (54105, "DALA_BOSS_20p"), (55999, "DALA_BOSS_20px"), (53561, "DALA_BOSS_21p") },
            new[] { (56000, "DALA_BOSS_22px"), (56002, "DALA_BOSS_23px"), (53757, "DALA_BOSS_24p") },
            new[] { (56003, "DALA_BOSS_24px"), (53542, "DALA_BOSS_25p"), (56004, "DALA_BOSS_25px") },
        };
        private static readonly Dictionary<string, (CompanionKind Kind, int Form)> Known = Enumerable.Range(0, Kinds)
            .SelectMany(k => Enumerable.Range(0, Forms).Select(f => (k, f))).ToDictionary(p => Ids[p.k][p.f].Id, p => ((CompanionKind)p.k, p.f + 1), StringComparer.Ordinal);

        /// <summary>The card of a companion's form (1 to 3).</summary>
        public static string Id(CompanionKind kind, int form) => Ids[(int)kind][form - 1].Id;

        /// <summary>The card of "dragon-2" (a kind and a form), as a run and the fight's settings name a companion; null: no such one.</summary>
        public static string Id(string key)
        {
            string[] parts = (key ?? "").Split('-');
            return parts.Length == 2 && Enum.GetNames(typeof(CompanionKind)).FirstOrDefault(n => string.Equals(n, parts[0], StringComparison.OrdinalIgnoreCase)) is string name
                && int.TryParse(parts[1], out int form) && form >= 1 && form <= Forms ? Id((CompanionKind)Enum.Parse(typeof(CompanionKind), name), form) : null;
        }

        internal static bool Is(Card card, CompanionKind kind, out int form)
        {
            form = 0;
            if (card == null || !Known.TryGetValue(card.Id, out var known) || known.Kind != kind) return false;
            form = known.Form;
            return true;
        }

        /// <summary>How much a form does: damage, Health, Attack, minions frozen or cards seen.</summary>
        public static int Amount(CompanionKind kind, int form) => kind == CompanionKind.Elemental ? form == 3 ? 2 : 1 : kind == CompanionKind.Beast ? 1 : form;

        /// <summary>The turns of its side a form rests after it acts; 0: none (once a turn).</summary>
        public static int Rest(CompanionKind kind, int form)
        {
            switch (kind)
            {
                case CompanionKind.Beast: return 4 - form;
                case CompanionKind.Elemental: return form == 1 ? 3 : 2;
                case CompanionKind.Murloc: case CompanionKind.Naga: case CompanionKind.Quilboar: return 0;
                default: return 2;
            }
        }

        /// <summary>The ones its side uses; the rest act by themselves.</summary>
        public static bool IsActive(CompanionKind kind) => kind == CompanionKind.Dragon || kind == CompanionKind.Beast || kind == CompanionKind.Elemental
            || kind == CompanionKind.Demon || kind == CompanionKind.Totem;

        public static bool IsOne(string cardId) => cardId != null && Known.ContainsKey(cardId);

        internal static int Rest(Card card) => Known.TryGetValue(card.Id, out var known) ? Rest(known.Kind, known.Form) : 0;

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            for (int k = 0; k < Kinds; k++)
                for (int f = 1; f <= Forms; f++)
                {
                    var kind = (CompanionKind)k;
                    int form = f;
                    register(Ids[k][f - 1].Dbf, Ids[k][f - 1].Id, card => {
                        card.SetPrintedCost(0);
                        card.Tags.Remove(GameTag.TAG_SCRIPT_DATA_NUM_1); // the borrowed card's; here, the turns left
                        card.Power = IsActive(kind) ? new Power { PowerTask = RemixKit.Run((game, me, source, target, stack) => Act(kind, form, game, me, source, target)) } : null;
                        // One that acts by itself has the client's bolt and an empty mana gem, as its passive Hero Powers.
                        if (IsActive(kind)) card.Tags.Remove(GameTag.TRIGGER_VISUAL);
                        else { card.Tags[GameTag.TRIGGER_VISUAL] = 1; PassiveHeroPowerRules.Mark(card); }
                        DungeonRunCards.Plain(card);
                    });
                }
            register(54608, Bottom, card => {
                card.SetPrintedCost(0);
                card.Power = new Power();
                DungeonRunCards.Plain(card);
            });
            int[] weakened = { 54297, 55980, 56001 };
            for (int f = 1; f <= Forms; f++)
            {
                int less = Amount(CompanionKind.Demon, f);
                register(weakened[f - 1], Weakened[f - 1], card => {
                    card.Power = new Power { Enchant = new Enchant(Effects.Attack_N(-less)) };
                    DungeonRunCards.Plain(card);
                });
            }
        }

        /// <summary>Whether using it now would do something. The boss's also waits until it is worth it.</summary>
        internal static bool Useful(Card card, Controller me)
        {
            if (!Known.TryGetValue(card.Id, out var known)) return false;
            bool boss = me == me.Game.Player2;
            switch (known.Kind)
            {
                case CompanionKind.Dragon: return RemixKit.Foes(me).Length > 0;
                case CompanionKind.Elemental: return RemixKit.Foes(me).Any(m => !m.IsFrozen);
                case CompanionKind.Demon: return Targets(card, me).Length > 0;
                // A search's copy does not know the cards these two look at.
                case CompanionKind.Beast: return !me.Game.HistoryFacts.IsProjected && me.HandZone.Count > 0 && me.DeckZone.Count > 0 && (!boss || Worst(me) != null);
                case CompanionKind.Totem: return !me.Game.HistoryFacts.IsProjected && me.DeckZone.Count > 1;
                default: return false;
            }
        }

        /// <summary>What it has to be aimed at; null: it takes no target.</summary>
        internal static ICharacter[] Targets(Card card, Controller me) =>
            Is(card, CompanionKind.Demon, out _) ? RemixKit.Foes(me).Where(m => m.AttackDamage > 0).ToArray<ICharacter>() : null;

        private static void Act(CompanionKind kind, int form, Game game, Controller me, IEntity source, IPlayable target)
        {
            int amount = Amount(kind, form);
            bool boss = me == game.Player2;
            switch (kind)
            {
                case CompanionKind.Dragon:
                    var foes = RemixKit.Foes(me);
                    if (foes.Length == 0) return;
                    Minion burnt = RemixKit.Pick(game, foes);
                    using (CompanionFx.Over(kind, source, burnt)) RemixKit.Damage(source, burnt, amount);
                    RunCompanionRules.Did(me, amount);
                    return;
                case CompanionKind.Elemental:
                    Minion[] cold = RemixKit.Some(game, RemixKit.Foes(me).Where(m => !m.IsFrozen), amount);
                    using (CompanionFx.Over(kind, source, cold))
                        foreach (Minion foe in cold) game.Facts.Freeze(foe, source);
                    RunCompanionRules.Did(me, cold.Length);
                    return;
                case CompanionKind.Demon:
                    if (!(target is Minion weak)) return;
                    RunCompanionRules.Did(me, Math.Min(amount, weak.AttackDamage));
                    using (CompanionFx.Over(kind, source, weak)) Generic.AddEnchantmentBlock(game, Cards.FromId(Weakened[form - 1]), (IPlayable)source, weak);
                    return;
                case CompanionKind.Beast:
                    using (CompanionFx.Over(kind, source, source)) { }
                    if (boss) { Swap(me, Worst(me)); return; }
                    var hand = me.HandZone.ToArray();
                    if (hand.Length > HandOffers)
                    {
                        var shown = RemixKit.Some(game, hand, HandOffers);
                        hand = hand.Where(shown.Contains).ToArray();
                    }
                    Offer(me, source, hand, null, (c, given) => Swap(c, given));
                    return;
                case CompanionKind.Totem:
                    using (CompanionFx.Over(kind, source, source)) { }
                    IPlayable[] top = Enumerable.Range(1, Math.Min(amount, me.DeckZone.Count)).Select(i => me.DeckZone[me.DeckZone.Count - i]).ToArray();
                    if (boss) Arrange(me, top, Best(me, top));
                    else Offer(me, source, top, top.Length == 1 ? Cards.FromId(Bottom) : null, (c, chosen) => Arrange(c, top.Length == 1 ? new[] { c.DeckZone.TopCard } : null, chosen));
                    return;
            }
        }

        // The cards as they are now (cost, stats), private to their owner; "none" (the last offer, if any) gives a null.
        private static void Offer(Controller me, IEntity source, IPlayable[] real, Card none, Action<Controller, IPlayable> then)
        {
            Game game = me.Game;
            Generic.CreateChoiceCards.Invoke(me, source, null, ChoiceType.GENERAL, ChoiceAction.STACK,
                real.Select(p => p.Card).Concat(none == null ? new Card[0] : new[] { none }).ToArray(), new CustomTask((g, c, s, chosen, stack) => {
                    if (chosen == null) return;
                    g.IdEntityDic.TryGetValue(chosen[DiscoverRealRules.BoundEntity], out IPlayable bound);
                    then(c, bound);
                }));
            if (me.Choice == null) return;
            for (int i = 0; i < me.Choice.Choices.Count; i++)
            {
                IPlayable offer = game.IdEntityDic[me.Choice.Choices[i]];
                offer[Generic.PrivateDecisionOfferTag] = me.PlayerId;
                if (i >= real.Length) continue;
                offer[DiscoverRealRules.BoundEntity] = real[i].Id;
                DiscoverRealRules.CopyDisplay(offer, real[i]);
            }
        }

        // The Beast: a card of the hand goes into the deck and the deck's next card comes (as a Trade does, without being one).
        private static void Swap(Controller me, IPlayable given)
        {
            if (given == null || given.Zone != me.HandZone || me.DeckZone.Count == 0) return;
            Game game = me.Game;
            IPlayable next = me.DeckZone.TopCard;
            using (game.Facts.Shuffle(0)) me.DeckZone.AddAtRandomPosition(me.HandZone.RemoveForTrade(given));
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.HideEntity(given));
            QuestRules.SettleHandCountChanges(me);
            Generic.Draw(me, me.DeckZone.ToList().IndexOf(next));
            RunCompanionRules.Did(me, 1);
        }

        // The Totem: the chosen card is the next draw; with none chosen, the one seen goes to the bottom.
        private static void Arrange(Controller me, IPlayable[] seen, IPlayable chosen)
        {
            if (chosen != null) { if (chosen.Zone == me.DeckZone && me.DeckZone.TopCard != chosen) me.DeckZone.PutOnTop(chosen); }
            else if (seen?.Length == 1 && seen[0].Zone == me.DeckZone) me.DeckZone.Add(me.DeckZone.Remove(seen[0]), 0);
            RunCompanionRules.Did(me, 1);
        }

        private static int NextMana(Controller me) => Math.Min(10, me.BaseMana + 1);

        // The boss's Totem: the dearest card it can play next turn; with one card seen, null sends a card too dear to the bottom.
        private static IPlayable Best(Controller me, IPlayable[] seen) =>
            seen.Where(p => p.Cost <= NextMana(me)).OrderByDescending(p => p.Cost).FirstOrDefault() ?? (seen.Length == 1 ? null : seen.OrderBy(p => p.Cost).First());

        // The boss's Beast: the card furthest from being played; late, a small one. None: it keeps the swap.
        private static IPlayable Worst(Controller me) => me.HandZone.Where(p => p.Cost > NextMana(me)).OrderByDescending(p => p.Cost).FirstOrDefault()
            ?? (me.BaseMana >= 6 ? me.HandZone.Where(p => p.Cost <= 2).OrderBy(p => p.Cost).FirstOrDefault() : null);
    }
}
