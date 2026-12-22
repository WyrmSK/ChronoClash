using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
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
    // Darkmoon Faire cards the first pass left out. Yogg-Saron, Master of Fate (its Wheel) is still out.
    internal static partial class RemixDarkmoon
    {
        private static readonly HashSet<string> CorruptedForms = new HashSet<string>();
        private static readonly string[] Pieces = { "DMF_254t3", "DMF_254t4", "DMF_254t5", "DMF_254t7" };

        // Sayge's "Draw @ cards": 1, and 1 more for each friendly Secret that has triggered this game (RemixKit.Shows).
        private static int SaygeDraws(IPlayable card) => 1 + RevealedSecrets(card.Controller).Length;

        private static void Left(Remix2019Registrar R)
        {
            // Y'Shaarj, the Defiler.
            R.Card(61308, "DMF_188", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var card in controller.PlayHistory.Select(e => e.SourceCard)
                    .Where(c => CorruptedForms.Contains(c.Id)).ToArray())
                {
                    if (controller.HandZone.IsFull) return;
                    var copy = Generic.AddHandPhase.Invoke(controller, Entity.FromCard(controller, card,
                        new EntityData { { GameTag.DISPLAYED_CREATOR, source.Id } })) ? controller.HandZone.Last() : null;
                    if (copy != null) Enchant(game, source, "DMF_188e", copy);
                }
            }) });
            R.Token(61579, "DMF_188e", new Power { Enchant = new Enchant(Effects.SetCost(0)) { IsOneTurnEffect = true } });

            // C'Thun, the Shattered: it starts the game as four Pieces.
            R.Card(61503, "DMF_254", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                for (int i = 0; i < 30; i++)
                {
                    var alive = Enemies(controller);
                    if (alive.Length == 0) return;
                    Damage(source, Pick(game, alive), 1);
                }
            }) }, card => StartOfGameRules.Declare(card, shattered =>
            {
                var owner = shattered.Controller;
                owner.SetasideZone.Add(shattered.Zone.Remove(shattered));
                foreach (var id in Pieces)
                    Generic.ShuffleIntoDeck(owner, shattered, Entity.FromCard(owner, Cards.FromId(id)));
            }, neverOpening: true));
            R.Card(61873, "DMF_254t3", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Split(game, controller, source, 7, () => Enemies(controller));
                Reassemble(controller, source);
            }) }, Shows(PiecesPlayed));
            R.Card(61874, "DMF_254t4", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 3, true);
                Reassemble(controller, source);
            }) }, Shows(PiecesPlayed));
            R.Card(61875, "DMF_254t5", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                Summon(game, controller, source, Cards.FromId("DMF_254t5t"));
                Reassemble(controller, source);
            }) }, Shows(PiecesPlayed));
            R.Keep(61879, "DMF_254t5t");
            R.Card(61877, "DMF_254t7", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                if (target is Minion doomed) doomed.Destroy();
                Reassemble(controller, source);
            }) }, Both(Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)), Shows(PiecesPlayed)));

            // Silas Darkmoon.
            R.Keep(63280, "DMF_074a");
            R.Keep(63281, "DMF_074b");
            R.Card(61640, "DMF_074", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Generic.CreateChoiceCards.Invoke(controller, source, null, ChoiceType.GENERAL, ChoiceAction.STACK,
                    new[] { Cards.FromId("DMF_074a"), Cards.FromId("DMF_074b") },
                    Run((g, c, s, chosen, st) => Rotate(g, c, s, chosen.Card.Id == "DMF_074a")))) });

            // Sayge, Seer of Darkmoon.
            R.Card(61589, "DMF_109", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                int count = SaygeDraws((IPlayable)source);
                for (int i = 0; i < count; i++) Generic.Draw(controller);
            }) }, Shows(SaygeDraws));

            // Kiri and Solar Eclipse.
            R.Card(61605, "DMF_733", new Power { PowerTask = Run((game, controller, source, target, stack) =>
            {
                AddToHand(controller, source, Cards.FromId("DMF_058"));
                AddToHand(controller, source, Cards.FromId("DMF_057"));
            }) });
            R.Card(61450, "DMF_058", new Power { PowerTask = Run((game, controller, source, target, stack) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("DMF_058e"), (IPlayable)source, controller, game.Turn)) });
            R.Token(61458, "DMF_058e", new Power { Trigger = new Trigger(TriggerType.AFTER_CAST)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Spell spell) || spell.Card.Id == "DMF_058"
                        || !(source is Enchantment eclipse)) return;
                    var aim = game.CurrentEventData.EventTarget as ICharacter;
                    bool now = eclipse[GameTag.TAG_SCRIPT_DATA_NUM_1] == game.Turn;
                    eclipse.Remove();
                    if (!now) return;
                    int option = PlayedOption(controller, spell.Id, out bool both);
                    CastCopy(game, controller, source, spell.Card, option, both, aim);
                })
            } });

            // Rinling's Rifle.
            R.Card(61839, "DMF_088", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Run((game, controller, source, target, stack) =>
                    Discover(game, controller, source,
                        ClassPool(game, source, CardClass.HUNTER, c => c.IsSecret), ChoiceAction.CAST))
            } });
        }

        // "Piece of C'Thun (@/4)": the different Pieces its owner has played (RemixKit.Shows).
        private static int PiecesPlayed(IPlayable card) =>
            card.Controller.PlayHistory.Select(e => e.SourceCard.Id).Where(p => Pieces.Contains(p)).Distinct().Count();

        private static void Reassemble(Controller controller, IEntity source)
        {
            string id = ((IPlayable)source).Card.Id;
            var played = controller.PlayHistory.Select(e => e.SourceCard.Id).Where(p => Pieces.Contains(p)).ToArray();
            if (played.Distinct().Count() == Pieces.Length && played.Count(p => p == id) == 1)
                Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId("DMF_254")));
        }

        // "Rotate": one minion crosses the table in each direction, from the same end of both boards.
        private static void Rotate(Game game, Controller controller, IEntity source, bool right)
        {
            Minion End(Controller c) => right ? c.BoardZone.Interactable.LastOrDefault() : c.BoardZone.Interactable.FirstOrDefault();
            var mine = End(controller);
            var theirs = End(controller.Opponent);
            var moved = new[] { (mine, controller.Opponent), (theirs, controller) }.Where(m => m.Item1 != null).ToArray();
            foreach (var (minion, _) in moved) minion.Zone.Remove(minion);
            game.AuraUpdate();
            foreach (var (minion, to) in moved)
            {
                // remix 8.45: each minion that crosses is where the card's FX lands, as in ControlTask (PowerHistory.AimAt).
                if (game.History) game.PowerHistory.AimAt(minion);
                minion.Controller = to;
                minion[GameTag.CONTROLLER] = to.PlayerId;
                to.BoardZone.Add(minion, -1, applyEntrySetters: false, preserveAge: true);
                if (minion.HasCharge) minion.IsExhausted = false;
                else if (minion.IsRush) { minion.IsExhausted = false; minion.AttackableByRush = true; }
                else minion.IsExhausted = true;
            }
        }
    }
}
