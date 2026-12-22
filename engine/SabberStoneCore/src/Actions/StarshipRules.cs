using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Auras;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.Zones;

namespace SabberStoneCore.Actions
{
    // Remix: Starships (The Great Dark Beyond). A friendly Starship Piece that dies joins the owner's ship, which sits
    // on the board asleep until its owner pays to launch it. The card module says what each piece does.
    public static class StarshipRules
    {
        private const GameTag ShipTag = (GameTag)3555, PieceTag = (GameTag)3568;
        public const GameTag State = (GameTag)33300; // on a ship: 1 a copy that is awake, 2 one its owner launched
        private const GameTag Count = (GameTag)33301;
        private const GameTag FirstPiece = (GameTag)33302; // ..33311
        private const GameTag Discount = (GameTag)33312; // on the controller: the next launch costs less
        public const GameTag Spellburst = (GameTag)33313;
        private const GameTag BaseAttack = (GameTag)33314, BaseHealth = (GameTag)33315;
        public const GameTag PieceDiscount = (GameTag)33316; // on the controller: each launch costs this much less per piece aboard
        private const int Capacity = 10, LaunchCost = 5;
        // remix 8.58: what the client reads to show a ship (no rule here does). LAUNCHPAD puts it on its pad, with the price, and
        // plays the launch when it goes out; the two HIDE tags, printed on every ship, leave the numbers of its gems empty.
        public const GameTag Launchpad = (GameTag)3563, LaunchTrigger = (GameTag)4013;
        public const GameTag ShownDiscount = (GameTag)3640; // on the controller: what the launch button takes off (5)
        private const GameTag Relaunched = (GameTag)4030, LaunchAbility = (GameTag)3628,
            HideHealthNumber = (GameTag)3471, HideAttackNumber = (GameTag)3472, AlternateText = (GameTag)955;
        private const string LaunchCard = "GDB_905";
        private const string PieceToShip = "GDBFX_Starship_Piece_Missile_Buff_Super:405c86c2816bc1f4e911ffb51443f542",
            PieceToNewShip = "GDBFX_Starship_Piece_Missile_Overridespawn_Super:7e54deb52a4c7ed4fb4b04fc30d1e7f0";

        public static bool IsInternalTag(GameTag tag) => (int)tag >= 33300 && (int)tag <= 33316;

        public sealed class Piece
        {
            public Action<Game, Controller, Minion> Death, Launch, Spellburst;
            public Action<Game, Controller, Minion, Spell> Cast;
            public Action<Game, Controller, Minion, Minion> EnemyPlayed;
            /// <summary>What is always on while the ship is in play, for this many of the piece aboard.</summary>
            public Func<int, Aura> Ongoing;
        }

        private static readonly Dictionary<int, Piece> Pieces = new Dictionary<int, Piece>();

        /// <summary>The ship card a piece builds for this owner.</summary>
        public static Func<Controller, Card, Card> ShipFor;

        public static void Register(Card card, Piece piece) => Pieces.Add(card.AssetId, piece);
        /// <summary>What a launch does to the rest of its owner's cards.</summary>
        public static Action<Minion> Launching;

        public static bool IsShip(IPlayable entity) => entity is Minion && entity.Card[ShipTag] == 1;
        public static bool IsPiece(IPlayable entity) => entity is Minion && entity.Card[PieceTag] == 1 && !IsShip(entity);

        private static IEnumerable<Minion> Board(Controller c) =>
            c.BoardZone.Where(m => !m.ToBeDestroyed); // untouchable-ok: the ship being built is asleep on purpose

        public static Minion Unlaunched(Controller c) => Board(c).FirstOrDefault(m => IsShip(m) && m[State] == 0 && m.IsDormant);
        public static bool Building(Controller c) => Unlaunched(c) != null;

        public static IEnumerable<Card> Aboard(Minion ship)
        {
            for (int i = 0; i < ship[Count]; i++) yield return Cards.FromAssetId(ship[FirstPiece + i]);
        }

        public static void CheaperLaunch(Controller c, int amount)
        {
            c[Discount] += amount;
            ShowCost(c);
        }

        public static int Cost(Controller c)
        {
            int perPiece = c[PieceDiscount];
            int aboard = perPiece == 0 ? 0 : Unlaunched(c)?[Count] ?? 0;
            return Math.Max(0, LaunchCost - c[Discount] - perPiece * aboard);
        }

        // The client prices the launch itself: its Launch card's Cost less this tag of the player.
        private static void ShowCost(Controller c)
        {
            int discount = LaunchCost - Cost(c);
            if (c[ShownDiscount] != discount) c[ShownDiscount] = discount;
        }

        /// <summary>The card the client asks to launch a ship on its pad with (a sub-option of the ship), 0 before it has one.</summary>
        public static int LaunchOption(IPlayable ship) => ship is Minion && IsShip(ship) && ship[State] == 0
            ? ship.Game.IdEntityDic.Values.Where(p => p[GameTag.PARENT_CARD] == ship.Id && p[LaunchAbility] == 1)
                .Select(p => p.Id).FirstOrDefault() : 0;

        // The cards the client lists when its ship is clicked: the launch and each piece aboard. Display only, set aside.
        private static void Show(Minion ship, Card card, bool launch = false)
        {
            if (card == null) return;
            var tags = new EntityData { [GameTag.PARENT_CARD] = ship.Id, [GameTag.REVEALED] = 1 };
            if (launch) tags[LaunchAbility] = 1;
            Entity.FromCard(ship.Controller, card, tags, ship.Controller.SetasideZone);
        }

        /// <summary>A piece reaches the ship, which appears if there is none and there is room for it.</summary>
        /// <param name="from">The minion that died, for the client's missile from it to the ship.</param>
        public static void Add(Controller controller, Card piece, int attack, int health, int position = -1, IEntity from = null)
        {
            var ship = Unlaunched(controller);
            bool fresh = ship == null;
            if (fresh)
            {
                if (controller.BoardZone.IsFull) return;
                ship = (Minion)Entity.FromCard(controller, ShipFor(controller, piece), new EntityData
                {
                    [GameTag.DORMANT] = 1,
                    [GameTag.UNTOUCHABLE] = 1,
                    [HideAttackNumber] = 0,
                    [HideHealthNumber] = 0,
                    [Launchpad] = 1
                });
                ShowCost(controller);
                Show(ship, Cards.FromId(LaunchCard), launch: true);
            }
            int count = ship[Count];
            if (count < Capacity) Show(ship, piece);
            var history = controller.Game.History && from != null ? controller.Game.PowerHistory : null;
            using var missile = history?.Cue(fresh ? PieceToNewShip : PieceToShip, from, ship);
            if (count < Capacity)
            {
                ship[FirstPiece + count] = piece.AssetId;
                ship[Count] = count + 1;
            }
            ship[BaseAttack] += attack;
            ship[BaseHealth] += health;
            ship[GameTag.ATK] = ship[BaseAttack];
            ship[GameTag.HEALTH] = ship[BaseHealth];
            if (fresh)
                controller.BoardZone.Add(ship, position < 0 ? -1 : Math.Min(position, controller.BoardZone.Count));
            ShowCost(controller);
        }

        public static bool CanLaunch(Controller controller, IPlayable actor) =>
            ReadyToLaunch(controller, actor) && controller.RemainingMana >= Cost(controller);

        /// <summary>The ship could be launched now if its player had the Mana: the client still opens its panel then.</summary>
        public static bool ReadyToLaunch(Controller controller, IPlayable actor)
        {
            if (controller == null || !IsShip(actor)) return false;
            var game = controller.Game;
            return game.CurrentPlayer == controller && game.State == Enums.State.RUNNING && game.Step == Step.MAIN_ACTION
                && game.Player1.Choice == null && game.Player2.Choice == null && !game.Resolution.HasSuspendedEffect
                && actor.Controller == controller && actor.Zone == controller.BoardZone && actor[State] == 0
                && !actor.ToBeDestroyed;
        }

        /// <summary>The launch the player pays for.</summary>
        public static bool Activate(Controller controller, IPlayable actor)
        {
            if (!CanLaunch(controller, actor)) return false;
            var game = controller.Game;
            var ship = (Minion)actor;
            game.Facts.AcceptPlayerAction(ship);
            using var resolution = game.Resolution.Sequence(Model.Events.ResolutionKind.EffectResolution, game, ship);
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.PLAY, ship.Id, "", 0, 0));
            int cost = Cost(controller);
            int temporary = Math.Min(controller.TemporaryMana, cost);
            controller.TemporaryMana -= temporary;
            controller.UsedMana += cost - temporary;
            controller.TotalManaSpentThisGame += cost;
            controller[Discount] = 0;
            ShowCost(controller);
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER, ship.Id, "", 0, 0));
            game.TaskQueue.StartEvent();
            Launch(ship);
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            do { game.DeathProcessingAndAuraUpdate(); }
            while (game.SummonedMinions.Count != 0 || game.DeadMinions.Count != 0 || game.DeadBoardObjects.Count != 0);
            controller.NumOptionsPlayedThisTurn++;
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
            return true;
        }

        /// <summary>Wake the ship and run what its pieces do when launched.</summary>
        public static void Launch(Minion ship)
        {
            if (ship[State] != 0) return;
            Awaken(ship, 2);
            // It came to the board asleep, with nothing switched on, and out of reach of the auras there (as DormantRules.Awaken).
            BoardZone.ActivateAura(ship);
            var board = ship.Controller.BoardZone;
            foreach (var aura in board.Auras.ToArray()) aura.EntityAdded(ship);
            foreach (var aura in board.AdjacentAuras) aura.BoardChanged = true;
            ShowCost(ship.Controller);
            Launching?.Invoke(ship);
            LaunchPieces(ship);
        }

        // Each piece acts in a block of its own with the launch keyword: the client holds the first until the ship has landed.
        // The Banshee's is the one piece with an authored trigger effect, its second.
        private static void LaunchPieces(Minion ship)
        {
            var game = ship.Game;
            foreach (var piece in Aboard(ship).ToArray())
                if (Pieces.TryGetValue(piece.AssetId, out var fx) && fx.Launch != null)
                {
                    using (game.History ? game.PowerHistory.ShipPiece(piece) : null)
                    {
                        if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, ship.Id, piece.Id, -1, 0,
                            effectIndex: piece.Id == "SC_403d" ? 1 : -1, triggerKeyword: (int)LaunchTrigger));
                        fx.Launch(game, ship.Controller, ship);
                        if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
                    }
                    game.DeathProcessingAndAuraUpdate();
                }
        }

        private static void Awaken(Minion ship, int state)
        {
            ship[GameTag.DORMANT] = 0;
            ship[GameTag.UNTOUCHABLE] = 0;
            ship.IsExhausted = true;
            // The launch the client shows: the pad goes out, and the printed text now counts the pieces.
            if (ship[Launchpad] != 0) ship[Launchpad] = 0;
            ShowPieces(ship, state);
            foreach (var keyword in Keywords(ship).ToArray())
                if (!BonusEffects.Active(ship, keyword)) BonusEffects.Give(ship, ship, keyword);
        }

        // The state, the text and the icons of what it carries.
        private static void ShowPieces(Minion ship, int state)
        {
            ship[State] = state;
            ship[GameTag.TAG_SCRIPT_DATA_NUM_1] = ship[Count];
            ship[AlternateText] = 1;
            foreach (var piece in Aboard(ship).ToArray())
            {
                if (!Pieces.TryGetValue(piece.AssetId, out var fx)) continue;
                if (fx.Death != null) ship[GameTag.DEATHRATTLE] = 1;
                // The icons of what it carries (ClientTags); the rules read their own tag.
                if (fx.Spellburst != null) ship[Spellburst] = ship[Presentation.ClientTags.Spellburst] = 1;
                if (fx.Cast != null || fx.EnemyPlayed != null) ship[GameTag.TRIGGER_VISUAL] = 1;
            }
        }

        /// <summary>An awake ship is in play, launched, copied, played again or changing sides (BoardZone.ActivateAura).</summary>
        internal static void InPlay(Minion ship)
        {
            if (ship[State] == 0) ship[State] = 1; // summoned by its card alone: awake, with nothing aboard
            if (ship.OngoingEffect != null) return;
            foreach (var same in Aboard(ship).GroupBy(piece => piece.AssetId))
                if (Pieces.TryGetValue(same.Key, out var fx) && fx.Ongoing != null)
                    fx.Ongoing(same.Count()).Activate(ship);
        }

        /// <summary>The stats an effect that undoes changes (Silence, a return to hand) leaves: the ship card has none of its own.</summary>
        internal static int PrintedAttack(Minion minion) => IsShip(minion) ? minion[BaseAttack] : minion.Card.ATK;
        internal static int PrintedHealth(Minion minion) => IsShip(minion) ? minion[BaseHealth] : minion.Card.Health;

        /// <summary>What makes an awake ship itself, for its card to keep when it leaves play; null for anything else.</summary>
        internal static int[] Keep(Minion ship) => !IsShip(ship) || ship[State] == 0 ? null
            : new[] { ship[State], ship[BaseAttack], ship[BaseHealth] }.Concat(Aboard(ship).Select(piece => piece.AssetId)).ToArray();

        /// <summary>The card of a ship that left play holds its pieces: their stats, keywords and effects are what it prints. Played
        /// again it is awake, and not launched a second time.</summary>
        internal static void Restore(Minion ship, int[] kept)
        {
            if (kept == null) return;
            int count = ship[Count] = kept.Length - 3;
            for (int i = 0; i < count; i++) ship[FirstPiece + i] = kept[i + 3];
            ship[GameTag.ATK] = ship[BaseAttack] = kept[1];
            ship[GameTag.HEALTH] = ship[BaseHealth] = kept[2];
            ship[HideAttackNumber] = ship[HideHealthNumber] = 0;
            ShowPieces(ship, kept[0]);
            // In hand they are the card's own keywords, not enchantments.
            foreach (var keyword in Keywords(ship)) BonusEffects.SetIntrinsic(ship, keyword);
        }

        private static IEnumerable<GameTag> Keywords(Minion ship) => BonusEffects.Pool.Where(keyword => Aboard(ship).Any(piece =>
            keyword == BonusEffects.Elusive
                ? piece[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 1 || piece[BonusEffects.Elusive] == 1
                : piece[keyword] == 1));

        /// <summary>An awake copy of a ship, without its launch effects.</summary>
        public static Minion Copy(Minion ship, IEntity source)
        {
            var owner = ship.Controller;
            if (owner.BoardZone.IsFull) return null;
            var copy = (Minion)Entity.FromCard(owner, ship.Card, new EntityData { [HideAttackNumber] = 0, [HideHealthNumber] = 0 });
            copy[Count] = ship[Count];
            for (int i = 0; i < ship[Count]; i++) copy[FirstPiece + i] = ship[FirstPiece + i];
            copy[BaseAttack] = ship[BaseAttack];
            copy[BaseHealth] = ship[BaseHealth];
            copy[GameTag.ATK] = ship[BaseAttack];
            copy[GameTag.HEALTH] = ship[BaseHealth];
            copy[State] = 1;
            Generic.SummonBlock.Invoke(owner.Game, copy, -1, source);
            Awaken(copy, 1);
            return copy;
        }

        /// <summary>A copy of a ship that launches as the original did.</summary>
        public static void Relaunch(Minion ship, IEntity source)
        {
            var copy = Copy(ship, source);
            if (copy == null) return;
            copy[Relaunched] = 1;
            LaunchPieces(copy);
        }

        /// <summary>Every ship this player has launched, oldest first.</summary>
        public static Minion[] Launched(Controller c) => c.Game.IdEntityDic.Values.OfType<Minion>()
            .Where(m => m.Controller == c && IsShip(m) && m[State] == 2).OrderBy(m => m.Id).ToArray();

        // The hooks of an awake ship, each running every piece aboard.
        public static void ShipDied(Game game, Controller c, Minion ship) =>
            ForEach(ship, fx => fx.Death?.Invoke(game, c, ship));

        public static void ShipSawCast(Game game, Controller c, Minion ship, Spell spell)
        {
            if (ship[State] == 0 || ship.IsSilenced) return;
            if (ship[Spellburst] == 1)
            {
                ship[Spellburst] = ship[Presentation.ClientTags.Spellburst] = 0;
                ForEach(ship, fx => fx.Spellburst?.Invoke(game, c, ship));
            }
            if (Aboard(ship).Any(piece => Pieces.TryGetValue(piece.AssetId, out var fx) && fx.Cast != null))
                HandHistoryRules.Activation(ship, () => ForEach(ship, fx => fx.Cast?.Invoke(game, c, ship, spell)));
        }

        public static void ShipSawEnemy(Game game, Controller c, Minion ship, Minion played)
        {
            if (ship[State] == 0 || ship.IsSilenced) return;
            if (Aboard(ship).Any(piece => Pieces.TryGetValue(piece.AssetId, out var fx) && fx.EnemyPlayed != null))
                HandHistoryRules.Activation(ship, () => ForEach(ship, fx => fx.EnemyPlayed?.Invoke(game, c, ship, played)));
        }

        private static void ForEach(Minion ship, Action<Piece> run)
        {
            foreach (var piece in Aboard(ship).ToArray())
                if (Pieces.TryGetValue(piece.AssetId, out var fx))
                    using (ship.Game.History ? ship.Game.PowerHistory.ShipPiece(piece) : null)
                        run(fx);
        }
    }
}
