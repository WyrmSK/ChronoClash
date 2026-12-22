using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Actions
{
    // remix 9.13, when a side gets a chrono (RemixChronos): at the start of its turn, after its draw, the side that has been far behind
    // two turns in a row has the action that fits cast for it, free. Both sides play by the same numbers. Off unless the fight asks
    // (GameConfig.Player1Chronos, Player2Chronos); then it lives as private tags on the controller (BossRules' internal range, never
    // sent to the client), so a snapshot or a search copy carries it.
    //  - Behind: the rival's Score is Gap or more above the side's own.
    //  - Life (remix 9.16) is the one that looks at a side's Health: see TurnOpens.
    //  - Once per side and fight, from its FirstTurn-th turn on. After a side's chrono the other waits RivalWait of its own turns.
    public static class RunChronoRules
    {
        internal const GameTag Ready = (GameTag)34715, Behind = (GameTag)34716, Turns = (GameTag)34717, Wait = (GameTag)34718, Used = (GameTag)34719;
        public const int Gap = 40, TurnsBehind = 2, FirstTurn = 5, RivalWait = 3;
        // Life: a third of its Health or less, not from the first turns, losing by this much, with this many cards in hand, two of them playable.
        public const int LifeShare = 3, LifeTurn = 3, LifeGap = 15, LifeHand = 3, LifePlays = 2;
        // A board this much stronger than the side's own is worth breaking; this few cards in hand or minions on board is "out of" them.
        private const int BoardGap = 15, Few = 2;

        internal static bool IsInternalTag(GameTag tag) => (int)tag >= 34715 && (int)tag <= 34719;

        internal static void Apply(Controller owner, bool on) { if (on) owner[Ready] = 1; }

        /// <summary>The chrono a side used this fight (RemixChronos.Revive...), or -1.</summary>
        public static int UsedBy(Controller c) => c[Used] - 1;

        /// <summary>The fight on screen, for the try-out and the omen below: a copy the boss's search plays ahead is never it.</summary>
        public static volatile Game OnScreen;

        // A try-out: the action a side casts at the start of its next turn, whatever the score (1 + action; 0: none); it uses up nothing.
        // Only the game on screen takes it. Player 1 first.
        private static readonly int[] asked = new int[2];
        public static void Ask(int player, int action) => Interlocked.Exchange(ref asked[player - 1], action + 1);

        // Set by the game on screen when a side may get its chrono at its next turn, for the plugin to hint at it; taken once.
        private static int omen;
        public static bool TakeOmen() => Interlocked.Exchange(ref omen, 0) != 0;

        private static int BoardOf(Controller c) => c.BoardZone.Interactable.Sum(m => m.AttackDamage + m.Health);

        /// <summary>What a side has: its board's Attack and Health, 5 a card in hand (up to 7), 1 a card in the deck (up to 10) and up to 20
        /// for the share of its Health it keeps.</summary>
        public static int Score(Controller c) => BoardOf(c) + 5 * Math.Min(c.HandZone.Count, 7) + Math.Min(c.DeckZone.Count, 10)
            + 20 * Math.Max(0, Math.Min(c.Hero.Health, c.Hero.BaseHealth)) / Math.Max(1, c.Hero.BaseHealth);

        // MainStart, before the turn's draw, so an empty deck does not kill first. The side about to die that could still turn the fight
        // round (the user: not with nothing in hand) gets Life, at once and with no omen. It is that side's chrono of the fight.
        internal static void TurnOpens(Controller c)
        {
            if (c[Ready] == 0 || c[Used] != 0 || c[Wait] > 0 || c.Choice != null || c[Turns] + 1 < LifeTurn) return;
            if (c.Hero.Health <= 0 || c.Hero.Health * LifeShare > c.Hero.BaseHealth) return;
            if (c.HandZone.Count < LifeHand || c.HandZone.Count(p => p.Cost <= c.RemainingMana) < LifePlays) return;
            if (Score(c.Opponent) - Score(c) < LifeGap) return;
            c[Used] = RemixChronos.Life + 1;
            c.Opponent[Wait] = RivalWait;
            Cast(c, RemixChronos.Life);
        }

        // MainStart, after the turn's draw.
        internal static void TurnStart(Controller c)
        {
            Game game = c.Game;
            if (game == OnScreen)
            {
                int wanted = Interlocked.Exchange(ref asked[c == game.Player2 ? 1 : 0], 0);
                if (wanted > 0) { Cast(c, wanted - 1); return; }
            }
            if (c[Ready] == 0 || c.Choice != null) return;
            int turns = c[Turns] + 1;
            c[Turns] = turns;
            int wait = c[Wait];
            if (wait > 0) c[Wait] = wait - 1;
            int behind = Score(c.Opponent) - Score(c) >= Gap ? c[Behind] + 1 : 0;
            if (behind != c[Behind]) c[Behind] = behind;
            if (c[Used] != 0) return;
            if (behind < TurnsBehind || turns < FirstTurn || wait > 0)
            {
                // Behind, and its next turn is the first that can bring it.
                if (behind + 1 >= TurnsBehind && turns + 1 >= FirstTurn && wait <= 1 && game == OnScreen) Interlocked.Exchange(ref omen, 1);
                return;
            }
            var fits = Fits(c);
            if (fits.Count == 0) return;
            if (fits.Count > 1) game.OnRandomHappened(true);
            int action = fits.Count == 1 ? fits[0] : fits[game.Random.Next(fits.Count)];
            c[Used] = action + 1;
            c.Opponent[Wait] = RivalWait;
            Cast(c, action);
        }

        // The actions that bring this side back: each answers what it lacks. None: it keeps waiting.
        internal static List<int> Fits(Controller c)
        {
            var fits = new List<int>();
            int board = BoardOf(c), rival = BoardOf(c.Opponent);
            if (rival - board >= BoardGap) fits.Add(RemixChronos.Break);
            if (c.BoardZone.Count <= Few)
                fits.Add(RemixChronos.Fallen(c).Take(RemixChronos.Revived).Sum(f => f.ATK + f.Health) >= BoardGap ? RemixChronos.Revive : RemixChronos.Invasion);
            if (c.HandZone.Count <= Few)
                fits.Add(c.DeckZone.Count >= RemixChronos.Drawn ? RemixChronos.Future : RemixChronos.Refill);
            return fits;
        }

        private static void Cast(Controller c, int action)
        {
            Game game = c.Game;
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, c.Id, "", 0, 0, effectIndex: -1));
            Generic.CastSpell.Invoke(c, game, (Spell)Entity.FromCard(c, Cards.FromId(RemixChronos.Actions[action])), null, 0);
            game.ProcessTasks();
            game.DeathProcessingAndAuraUpdate();
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }
    }
}
