using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // Remix: what some cards count about hands and turns - cards thrown away, neighbours of a card played, cards
    // drawn, played or destroyed, and Armor gained this turn. Private tags only, so snapshots keep them.
    public static class HandHistoryRules
    {
        public const GameTag Discarded = (GameTag)33320; // on a card that was discarded
        public const GameTag DiscardCount = (GameTag)33321; // on its controller
        public const GameTag AdjacentPlays = (GameTag)33322; // on a held card: neighbours played while it was held
        public const GameTag AdjacentTurn = (GameTag)33323; // the last turn one was
        private const GameTag ArmorTurn = (GameTag)33324, ArmorAmount = (GameTag)33325;
        public const GameTag Churn = (GameTag)33326; // on both players: cards drawn, played or destroyed

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 33320 && (int)tag <= 33332 || tag == StayInHandRules.Left;

        public const GameTag PlayedTurn = (GameTag)33327; // on a card played from hand
        public const GameTag HurtTimes = (GameTag)33328, HurtTotal = (GameTag)33329; // damage its hero took on its turns
        public const GameTag LocationsUsed = (GameTag)33330;

        internal static void OnHeroDamaged(Hero hero, int amount)
        {
            var controller = hero.Controller;
            if (amount <= 0 || controller.Game.CurrentPlayer != controller
                || !Wants(controller, 106708, 107816)) return; // VAC_418, VAC_945
            controller[HurtTimes]++;
            controller[HurtTotal] += amount;
        }

        // What a minion on the board does after its owner uses a location.
        private static readonly Dictionary<int, Action<Minion>> AfterLocation = new Dictionary<int, Action<Minion>>();
        public static void RegisterAfterLocation(int assetId, Action<Minion> run) => AfterLocation.Add(assetId, run);

        internal static void OnLocationUsed(Controller controller)
        {
            if (Wants(controller, 107929)) controller[LocationsUsed]++; // VAC_439
            foreach (var minion in controller.BoardZone.Where(m => !m.Untouchable && !m.IsSilenced).ToArray())
                if (AfterLocation.TryGetValue(minion.Card.AssetId, out var run)) Activation(minion, () => run(minion));
        }

        // What a card does when it is discarded or burned without being played.
        private static readonly Dictionary<int, Action<IPlayable>> Lost = new Dictionary<int, Action<IPlayable>>();
        public static void RegisterLost(int assetId, Action<IPlayable> run) => Lost.Add(assetId, run);

        // A counter is kept only for a player holding or still to draw a card that reads it, so that other games stay
        // as they were. The arguments are those cards' ids.
        private static bool Wants(Controller c, params int[] readers)
        {
            foreach (var card in c.HandZone)
                if (Reads(card, readers)) return true;
            foreach (var card in c.DeckZone)
                if (Reads(card, readers)) return true;
            return false;
        }

        private static bool Reads(IPlayable card, int[] readers)
        {
            foreach (int reader in readers)
                if (card.Card.IsSameCardAs(Cards.FromAssetId(reader))) return true;
            return false;
        }

        private static void Count(Game game)
        {
            if (!Wants(game.Player1, 111914) && !Wants(game.Player2, 111914)) return; // GDB_142
            game.Player1[Churn]++;
            game.Player2[Churn]++;
        }

        private static void Run(IPlayable card)
        {
            if (Lost.TryGetValue(card.Card.AssetId, out var run)) run(card);
        }

        internal static void OnDiscard(Controller controller, IPlayable card)
        {
            if (Wants(controller, 86597, 102648)) // NX2_017, WON_105
            {
                card[Discarded] = 1;
                controller[DiscardCount]++;
            }
            Count(controller.Game);
            Run(card);
        }

        internal static void OnBurn(Controller controller, IPlayable card)
        {
            Count(controller.Game);
            Run(card);
        }

        // What a card does as it is drawn (it stays in the hand).
        private static readonly Dictionary<int, Action<IPlayable>> Drawn = new Dictionary<int, Action<IPlayable>>();
        public static void RegisterDrawn(int assetId, Action<IPlayable> run) => Drawn.Add(assetId, run);

        internal static void OnDraw(Controller controller, IPlayable card)
        {
            Count(controller.Game);
            if (card != null && card.Zone == controller.HandZone && Drawn.TryGetValue(card.Card.AssetId, out var run)) run(card);
        }
        internal static void OnDeath(Controller controller) => Count(controller.Game);

        // Discover: how often this game and on which turn, kept only for a player with a card that reads it, and the
        // board minions that act after one.
        public const GameTag DiscoverCount = (GameTag)33331, DiscoveredTurn = (GameTag)33332;
        private static readonly Dictionary<int, Action<Minion, IPlayable>> AfterDiscover =
            new Dictionary<int, Action<Minion, IPlayable>>();
        public static void RegisterAfterDiscover(int assetId, Action<Minion, IPlayable> run) => AfterDiscover.Add(assetId, run);

        internal static void OnDiscover(Controller controller, IPlayable picked)
        {
            if (Wants(controller, 112045, 111068) // GDB_237, GDB_843
                || controller.Hero.Weapon != null && Reads(controller.Hero.Weapon, new[] { 111068 }))
            {
                controller[DiscoverCount]++;
                controller[DiscoveredTurn] = controller.Game.Turn;
            }
            foreach (var minion in controller.BoardZone.Where(m => !m.Untouchable && !m.IsSilenced).ToArray())
                if (AfterDiscover.TryGetValue(minion.Card.AssetId, out var run)) Activation(minion, () => run(minion, picked));
            var blade = controller.Hero.Weapon;
            if (blade != null && AfterDiscoverWeapon.TryGetValue(blade.Card.AssetId, out var sharpen)) Activation(blade, () => sharpen(blade));
        }

        private static readonly Dictionary<int, Action<Weapon>> AfterDiscoverWeapon = new Dictionary<int, Action<Weapon>>();
        public static void RegisterAfterDiscover(int assetId, Action<Weapon> run) => AfterDiscoverWeapon.Add(assetId, run);

        // Overheal: healing a minion beyond its full Health. The first registry is for the healed minion itself, the
        // second for a minion that watches any other one.
        private static readonly Dictionary<int, Action<Minion, int>> Overhealed = new Dictionary<int, Action<Minion, int>>();
        public static void RegisterOverheal(int assetId, Action<Minion, int> run) => Overhealed.Add(assetId, run);
        private static readonly Dictionary<int, Action<Minion, Minion, int>> Watching =
            new Dictionary<int, Action<Minion, Minion, int>>();
        public static void RegisterOverhealWatcher(int assetId, Action<Minion, Minion, int> run) => Watching.Add(assetId, run);

        internal static void OnOverheal(Character character, int excess)
        {
            if (!(character is Minion healed) || healed.Zone != healed.Controller.BoardZone) return;
            if (!healed.IsSilenced && Overhealed.TryGetValue(healed.Card.AssetId, out var own))
                Activation(healed, () => own(healed, excess), OverhealTag);
            foreach (var minion in healed.Controller.BoardZone.Where(m => !m.Untouchable && !m.IsSilenced).ToArray())
                if (minion != healed && Watching.TryGetValue(minion.Card.AssetId, out var run))
                    Activation(minion, () => run(minion, healed, excess), OverhealTag);
        }

        // Each Overheal response is its card's own activation, headed as retail heads it: TRIGGER with TriggerKeyword=OVERHEAL,
        // for which the client plays the card's trigger bauble burst (TriggerSpellController.GetActorTriggerSpellType).
        private const GameTag OverhealTag = (GameTag)2821;

        /// <summary>A rule that acts for a card in play with no Trigger of its own: the card's activation, so its icon flashes.</summary>
        internal static void Activation(IPlayable source, Action run, GameTag keyword = GameTag.TRIGGER_VISUAL)
        {
            var game = source.Game;
            if (game.History) game.PowerHistory.Add(Kettle.PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, source.Id, "", -1, 0,
                triggerKeyword: (int)keyword));
            try { run(); }
            finally { if (game.History) game.PowerHistory.Add(Kettle.PowerHistoryBuilder.BlockEnd()); }
        }

        internal static void BeforePlayedFromHand(Controller controller, IPlayable card)
        {
            var game = controller.Game;
            Count(game);
            if (Wants(controller, 106671, 108328)) card[PlayedTurn] = game.Turn; // VAC_415, VAC_442
            int at = card.ZonePosition;
            foreach (var held in controller.HandZone)
                if (held != card && Math.Abs(held.ZonePosition - at) == 1
                    && Reads(held, new[] { 112062, 110835, 111310 })) // GDB_341, GDB_439, GDB_462
                {
                    held[AdjacentPlays]++;
                    held[AdjacentTurn] = game.Turn;
                }
        }

        internal static void OnArmor(Controller controller, int amount)
        {
            if (!Wants(controller, 94250)) return; // ETC_386
            if (controller[ArmorTurn] != controller.Game.Turn)
            {
                controller[ArmorTurn] = controller.Game.Turn;
                controller[ArmorAmount] = 0;
            }
            controller[ArmorAmount] += amount;
        }

        public static int ArmorThisTurn(Controller controller) =>
            controller[ArmorTurn] == controller.Game.Turn ? controller[ArmorAmount] : 0;
    }
}
