using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // remix 9.13, the chronos (RunChronoRules says when one is cast): six spells the side that is far behind (or, Life, about to die) gets cast for it, each
    // with a guardian minion of its own. Like the relics (RemixTreasures), each borrows the id of a client card no run plays
    // (tavern spells of Dalaran Heist, cards of Rastakhan's Rumble); the plugin gives them their names, texts and art
    // (NativeChronos). The boss's guardians are the corrupted ones, the player's the sanctified ones: the same rules.
    public static class RemixChronos
    {
        public const int Revive = 0, Break = 1, Refill = 2, Invasion = 3, Future = 4, Life = 5, Count = 6;

        // In the actions' order.
        public static readonly IReadOnlyList<string> Actions = new[] { "DALA_908", "DALA_910", "DALA_911", "DALA_912", "DALA_913", "DALA_904" };
        public static readonly IReadOnlyList<string> Corrupted = new[] { "TRLA_124", "TRLA_153", "TRLA_133", "TRLA_131", "TRLA_132", "TRLA_142" };
        public static readonly IReadOnlyList<string> Sanctified = new[] { "TRLA_141", "TRLA_140", "TRLA_143", "TRLA_123", "TRLA_151", "TRLA_175" };
        // What Refill puts on the cards it gives ("costs (3) less this turn").
        public const string Discount = "TOT_345e";

        // How many minions, cards.
        internal const int Revived = 3, Invaders = 4, InvaderCost = 5, Refilled = 5, Drawn = 5, Cheaper = 3, Healed = 20, Tended = 5;

        private static readonly int[] ActionDbf = { 54615, 54617, 54618, 54619, 54620, 54611 };
        private static readonly int[] CorruptedDbf = { 51227, 52045, 51822, 51819, 51821, 51925 };
        private static readonly int[] SanctifiedDbf = { 51924, 51923, 51926, 51226, 52043, 52930 };
        // Cost, Attack, Health of each action's guardian.
        private static readonly (int Cost, int Attack, int Health)[] Bodies = { (5, 4, 6), (8, 6, 6), (5, 4, 5), (7, 6, 7), (7, 5, 7), (7, 4, 8) };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            for (int i = 0; i < Count; i++)
            {
                int action = i;
                register(ActionDbf[i], Actions[i], card => {
                    card.SetPrintedCost(0);
                    // The class is only the frame the client draws (NativeChronos has the same ones for a card outside a match).
                    card.SetPrintedClass(CardClass.MAGE);
                    card.Power = new Power { PowerTask = RemixKit.Run((game, me, source, target, stack) => Cast(action, game, me, source)) };
                    DungeonRunCards.Plain(card);
                });
                register(CorruptedDbf[i], Corrupted[i], card => Guardian(card, action, CardClass.WARLOCK));
                register(SanctifiedDbf[i], Sanctified[i], card => Guardian(card, action, CardClass.PRIEST));
            }
            register(51152, Discount, card => {
                card.Power = new Power { Enchant = new Enchant(Effects.AddCost(-Cheaper)) { IsOneTurnEffect = true } };
                DungeonRunCards.Plain(card);
            });
        }

        // remix 9.22 (the user: "Murozond debería ser dragón también"): the guardians that are Dragons in Hearthstone are Dragons here too, on
        // both sides: Murozond and Nozdormu (Break), Anachronos (Invasion), Alexstrasza (Life). Chromie, Toki and Velen have no type.
        private static readonly int[] DragonActions = { Break, Invasion, Life };
        public static bool IsDragon(string id)
        {
            int at = ((IList<string>)Corrupted).IndexOf(id);
            if (at < 0) at = ((IList<string>)Sanctified).IndexOf(id);
            return at >= 0 && Array.IndexOf(DragonActions, at) >= 0;
        }

        // The borrowed card's own keywords and minion type go; the guardian has only its text (and Dragon, for the dragons).
        private static void Guardian(Card card, int action, CardClass frame)
        {
            card.SetPrintedClass(frame);
            var body = Bodies[action];
            card.SetPrintedCost(body.Cost);
            card.SetPrintedStats(body.Attack, body.Health);
            card.SetPrintedRaces(Array.IndexOf(DragonActions, action) >= 0 ? Race.DRAGON : Race.INVALID);
            card.SetPrintedKeywords(action == Life ? new[] { GameTag.TAUNT } : new GameTag[0]);
            card.Tags[GameTag.RARITY] = (int)Rarity.LEGENDARY;
            card.Tags[GameTag.ELITE] = 1;
            if (action == Break)
            {
                // Your opponent's cards cost (1) more.
                card.Power = new Power { Aura = new Aura(AuraType.OP_HAND, Effects.AddCost(1)) };
                card.Tags[GameTag.AURA] = 1;
            }
            else
            {
                card.Power = new Power { Trigger = RemixKit.AtTurnEnd(RemixKit.Run((game, me, source, target, stack) => EndOfTurn(action, game, me, source))) };
                card.Tags[GameTag.TRIGGER_VISUAL] = 1;
            }
            DungeonRunCards.Plain(card);
        }

        internal static bool IsGuardian(Card card) => Corrupted.Contains(card.Id) || Sanctified.Contains(card.Id);

        // The friendly minions that died this game, the strongest first (Attack + Health as printed, then Cost). A guardian never counts.
        internal static List<Card> Fallen(Controller me) => me.GraveyardZone.OfType<Minion>().Where(m => m.ToBeDestroyed && !IsGuardian(m.Card))
            .Select(m => m.Card).OrderByDescending(c => c.ATK + c.Health).ThenByDescending(c => c.Cost).ToList();

        // The room an action has on its side: one place is always kept for its guardian.
        private static int Room(Controller me) => Math.Max(0, me.BoardZone.MaxSize - me.BoardZone.Count - 1); // untouchable-ok: board space counts every slot

        private static void Cast(int action, Game game, Controller me, IEntity source)
        {
            switch (action)
            {
                case Revive:
                    // Resurrect your 3 strongest minions. They have Rush.
                    foreach (Card fallen in Fallen(me).Take(Math.Min(Revived, Room(me))))
                        if (RemixKit.Revive(game, me, source, fallen) is Minion back) RemixKit.GainRush(back);
                    break;
                case Break:
                    // Destroy all enemy minions.
                    foreach (Minion foe in RemixKit.Foes(me)) foe.Destroy();
                    break;
                case Refill:
                    GiveBest(game, me, source);
                    break;
                case Invasion:
                    // Summon 4 minions from another timeline: random ones of the same Cost, all different.
                    var pool = Cards.RandomPool(game, PoolDestination.Summon, source).MinionsOfCost(InvaderCost);
                    foreach (Card invader in RemixKit.Some(game, pool, Math.Min(Invaders, Room(me)))) RemixKit.Summon(game, me, source, invader);
                    break;
                case Future:
                    // Draw 5 cards, never from an empty deck.
                    for (int i = 0; i < Drawn && !me.DeckZone.IsEmpty && !me.HandZone.IsFull; i++) Generic.Draw(me);
                    break;
                case Life:
                    HealingRules.Heal((IPlayable)source, new ICharacter[] { me.Hero }, Healed);
                    break;
            }
            RemixKit.Summon(game, me, source, Cards.FromId((me == game.Player2 ? Corrupted : Sanctified)[action]));
        }

        // Get 5 of your best cards; they cost (3) less this turn. The next 5 best go to the deck. The best: the dearest of the deck the
        // side started the fight with, each once (again from the first when it has fewer), dealt in turns to the hand and the deck.
        private static void GiveBest(Game game, Controller me, IEntity source)
        {
            var best = me.DeckCards.Where(c => (c.Type == CardType.MINION || c.Type == CardType.SPELL || c.Type == CardType.WEAPON) && !c.IsQuest)
                .GroupBy(c => c.Id).Select(g => g.First()).OrderByDescending(c => c.Cost).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
            if (best.Count == 0) return;
            for (int i = 0; i < Refilled * 2; i++)
            {
                Card card = best[i % best.Count];
                if (i % 2 == 1)
                {
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, card));
                    continue;
                }
                if (me.HandZone.IsFull) continue;
                IPlayable given = Entity.FromCard(me, card, new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } });
                Generic.AddHandPhase.Invoke(me, given);
                if (given.Zone == me.HandZone) RemixKit.Enchant(game, source, Discount, given);
            }
        }

        private static void EndOfTurn(int action, Game game, Controller me, IEntity source)
        {
            switch (action)
            {
                case Revive:
                    // Resurrect a random friendly minion.
                    var fallen = Fallen(me);
                    if (fallen.Count > 0) RemixKit.Revive(game, me, source, RemixKit.Pick(game, fallen));
                    break;
                case Refill:
                    var legends = Cards.RandomPool(game, PoolDestination.Hand, source).All
                        .Where(c => c.Type == CardType.MINION && c.Rarity == Rarity.LEGENDARY).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
                    if (legends.Count > 0) RemixKit.AddToHand(me, source, RemixKit.Pick(game, legends));
                    break;
                case Invasion:
                    var dragons = Cards.RandomPool(game, PoolDestination.Summon, source).All
                        .Where(c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON)).OrderBy(c => c.Id, StringComparer.Ordinal).ToList();
                    if (dragons.Count > 0) RemixKit.Summon(game, me, source, RemixKit.Pick(game, dragons));
                    break;
                case Future:
                    Generic.Draw(me);
                    break;
                case Life:
                    HealingRules.Heal((IPlayable)source, new ICharacter[] { me.Hero }, Tended);
                    break;
            }
        }
    }
}
