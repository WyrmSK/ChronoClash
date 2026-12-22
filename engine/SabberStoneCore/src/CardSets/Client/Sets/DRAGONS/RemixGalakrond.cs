using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // Descent of Dragons: Invoke and the five Galakronds. The invocations are counted on the player; a Galakrond's
    // strength is read when it is played (2 invocations: Apocalypse, 4: Azeroth's End).
    internal static class RemixGalakrond
    {
        private static readonly string[] Heroes = { "DRG_600", "DRG_610", "DRG_620", "DRG_650", "DRG_660" };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Powers(R);
            Lords(R);
            Invokers(R);
        }

        private static int Invoked(Controller c) => c[GameTag.INVOKE_COUNTER];

        // "(Invoke twice/once to upgrade.)": the client prints "once" when the card's TAG_SCRIPT_DATA_NUM_2 (2) minus its
        // TAG_SCRIPT_DATA_NUM_1 is 1, so a Galakrond shows the invocations made toward its next form (RemixKit.Shows).
        private static int InvokesToUpgrade(IPlayable card) => Invoked(card.Controller) >= 4 ? 0 : Invoked(card.Controller) % 2;

        private static bool IsGalakrond(Card card) => Heroes.Any(h => card.Id == h || card.Id.StartsWith(h + "t"));
        // "If you're already Galakrond" (Kronx Dragonhoof): its effect and its hand glow.
        private static bool AlreadyGalakrond(IEntity source) => IsGalakrond(source.Controller.Hero.Card);

        private static Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
        {
            PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
        };

        // What the Galakrond of a class does when it is invoked, which is also its Hero Power.
        private static void Might(Game game, Controller controller, IEntity source, CardClass cardClass)
        {
            switch (cardClass)
            {
                case CardClass.WARRIOR:
                    for (int i = 0; i < 3; i++) Enchant(game, source, "CS2_017o", controller.Hero);
                    break;
                case CardClass.ROGUE:
                    if (!controller.HandZone.IsFull) AddToHand(controller, source, Pick(game, AddLackeyTask.Lackeys));
                    break;
                case CardClass.WARLOCK:
                    for (int i = 0; i < 2; i++) Summon(game, controller, source, Cards.FromId("DRG_238t12t2"));
                    break;
                case CardClass.SHAMAN:
                    Summon(game, controller, source, Cards.FromId("DRG_238t14t3"));
                    break;
                case CardClass.PRIEST:
                    var minions = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Class == CardClass.PRIEST);
                    if (minions.Length > 0) AddToHand(controller, source, Pick(game, minions));
                    break;
            }
        }

        internal static CardClass LordClass(Controller controller)
        {
            var lord = controller.DeckZone.Concat(controller.HandZone).Select(p => p.Card)
                .Append(controller.Hero.Card).FirstOrDefault(IsGalakrond);
            return lord?.Class ?? controller.HeroClass;
        }

        private static void Invoke(Game game, Controller controller, IEntity source)
        {
            var cardClass = LordClass(controller);
            RemixInvokeFx.Begin(game, controller, source, cardClass);
            controller[GameTag.INVOKE_COUNTER] = Invoked(controller) + 1;
            Might(game, controller, source, cardClass);
            if (Invoked(controller) != 2 && Invoked(controller) != 4) return;
            RemixInvokeFx.Upgrade(game, controller, cardClass);
            // Every Galakrond of the player takes its stronger form, in the hand and in the deck (remix 8.52: one drawn after the
            // Invokes was still the first form).
            foreach (var held in controller.HandZone.Concat(controller.DeckZone).ToArray())
            {
                string id = held.Card.Id;
                string lord = id.EndsWith("t3") ? null : Heroes.FirstOrDefault(id.StartsWith);
                if (lord != null)
                    RemixInvokeFx.InHand(game, held, () => Generic.ChangeEntityBlock.Invoke(controller, held,
                        Cards.FromId(lord + (Invoked(controller) >= 4 ? "t3" : "t2")), false));
            }
        }

        private static void Powers(Remix2019Registrar R)
        {
            foreach (var (dbf, id, cardClass) in new[] { (55805, "DRG_238p", CardClass.WARRIOR), (55806, "DRG_238p2", CardClass.ROGUE),
                (55807, "DRG_238p3", CardClass.WARLOCK), (55808, "DRG_238p4", CardClass.SHAMAN), (55810, "DRG_238p5", CardClass.PRIEST) })
            {
                var mine = cardClass;
                R.Card(dbf, id, Cast((game, me, source, target) => Might(game, me, source, mine)));
            }
            R.Keep(55366, "DRG_238t12t2");
            R.Keep(55809, "DRG_238t14t3");
            R.Keep(55819, "DRG_238ht");
        }

        // The hero card: its strength is how often its player has invoked (or the form it already shows).
        private static void Lord(Remix2019Registrar R, string id, int[] dbfs, Action<Game, Controller, IEntity, int> cry)
        {
            string[] forms = { id, id + "t2", id + "t3" };
            for (int i = 0; i < 3; i++)
            {
                int shown = i + 1;
                R.Card(dbfs[i], forms[i], Cast((game, me, source, target) =>
                {
                    int tier = Math.Max(shown, Invoked(me) >= 4 ? 3 : Invoked(me) >= 2 ? 2 : 1);
                    cry(game, me, source, tier == 3 ? 4 : tier);
                    if (tier == 3) new WeaponTask("DRG_238ht").Process(game, me, source, null);
                }), i < 2 ? Shows(InvokesToUpgrade) : null);
            }
        }

        private static void Lords(Remix2019Registrar R)
        {
            Lord(R, "DRG_600", new[] { 57329, 57330, 57331 }, (game, me, source, count) =>
            {
                var demons = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DEMON));
                for (int i = 0; i < count && demons.Length > 0; i++) Summon(game, me, source, Pick(game, demons));
            });
            Lord(R, "DRG_610", new[] { 57419, 57421, 57420 }, (game, me, source, count) =>
            {
                for (int i = 0; i < count; i++)
                {
                    var drawn = Generic.Draw(me);
                    if (drawn != null && drawn.Zone == me.HandZone) Enchant(game, source, "DRG_610e", drawn);
                }
            });
            R.Token(57422, "DRG_610e", new Power { Enchant = new Enchant(Effects.SetCost(0)) });
            Lord(R, "DRG_620", new[] { 57427, 57432, 57433 }, (game, me, source, count) =>
            {
                string storm = count == 4 ? "DRG_620t6" : count == 2 ? "DRG_620t5" : "DRG_620t4";
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId(storm));
            });
            R.Keep(57434, "DRG_620t4");
            R.Keep(57435, "DRG_620t5");
            R.Keep(57436, "DRG_620t6");
            Lord(R, "DRG_650", new[] { 57413, 57414, 57415 }, (game, me, source, count) =>
            {
                for (int i = 0; i < count; i++)
                {
                    var found = me.DeckZone.Where(c => c is Minion).ToArray();
                    if (found.Length == 0) return;
                    var drawn = Generic.Draw(me, Pick(game, found));
                    if (drawn != null && drawn.Zone == me.HandZone) Enchant(game, source, "DRG_650e", drawn);
                }
            });
            R.Token(57428, "DRG_650e", new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) });
            Lord(R, "DRG_660", new[] { 57416, 57417, 57418 }, (game, me, source, count) =>
            {
                foreach (var doomed in Some(game, Foes(me), count)) doomed.Destroy();
            });
        }

        private static void Invokers(Remix2019Registrar R)
        {
            // Battlecries and spells that only invoke, or invoke and do one more thing.
            void Invoking(int dbf, string id, Action<Game, Controller, IEntity, IPlayable> then = null,
                Action<Card> config = null) => R.Card(dbf, id, Cast((game, me, source, target) =>
            {
                then?.Invoke(game, me, source, target);
                Invoke(game, me, source);
            }), config);

            Invoking(55002, "DRG_021");
            Invoking(55210, "DRG_050");
            Invoking(55166, "DRG_242");
            Invoking(54874, "DRG_303");
            Invoking(54969, "DRG_218", (game, me, source, target) => Invoke(game, me, source));
            Invoking(54888, "DRG_202", (game, me, source, target) =>
                Buff(game, source, (IPlayable)source, Mine(me).Count(m => m != source), 0));
            Invoking(55097, "DRG_030", (game, me, source, target) =>
            {
                if (target is Minion praised) Buff(game, source, praised, 1, 0);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Invoking(55245, "DRG_246", (game, me, source, target) => (target as Minion)?.Destroy(),
                Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_MINION_TARGET, 0)));
            Invoking(55246, "DRG_247", (game, me, source, target) =>
            {
                if (target is ICharacter victim) Damage(source, victim, 3, true);
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_UNDAMAGED_TARGET, 0)));
            Invoking(55248, "DRG_248", (game, me, source, target) =>
            {
                if (target is ICharacter frozen) frozen.IsFrozen = true;
            }, Targets((PlayReq.REQ_TARGET_TO_PLAY, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
            R.Card(55250, "DRG_249", Cast((game, me, source, target) =>
            {
                Invoke(game, me, source);
                foreach (var minion in AllMinions(game)) Damage(source, minion, 1, true);
            }));
            R.Card(55251, "DRG_250", Cast((game, me, source, target) =>
            {
                Invoke(game, me, source);
                foreach (var minion in Mine(me)) Buff(game, source, minion, 1, 0);
            }));

            // "If you've Invoked twice".
            void Twice(int dbf, string id, Action<Game, Controller, IEntity> run) => R.Card(dbf, id,
                Cast((game, me, source, target) => { if (RemixIf.InvokedTwice(source)) run(game, me, source); }), RemixKit.GlowsWhen(RemixIf.InvokedTwice));

            Twice(55000, "DRG_019", (game, me, source) =>
            {
                for (int i = 0; i < 2; i++) Summon(game, me, source, ((IPlayable)source).Card);
            });
            Twice(55094, "DRG_027", (game, me, source) =>
            {
                for (int i = 0; i < 3; i++) AddToHand(me, source, Cards.FromId("GAME_005"));
            });
            Twice(54890, "DRG_203", (game, me, source) =>
            {
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            });
            Twice(54871, "DRG_300", (game, me, source) =>
            {
                foreach (var held in me.HandZone.ToArray()) Enchant(game, source, "AV_114e", held);
            });
            R.Card(54967, "DRG_217", Cast((game, me, source, target) =>
            {
                // His own wolves (DRG_217t carries their spawn), both on the board before the buff whose effect lands on them.
                var wolves = new[] { Summon(game, me, source, Cards.FromId("DRG_217t")), Summon(game, me, source, Cards.FromId("DRG_217t")) };
                if (RemixIf.InvokedTwice(source))
                    foreach (var wolf in wolves.Where(wolf => wolf?.Zone == me.BoardZone)) BuffSummoned(game, source, wolf, 3, 3);
            }), RemixKit.GlowsWhen(RemixIf.InvokedTwice));
            R.Keep(56375, "DRG_217t");

            // Kronx Dragonhoof: draw Galakrond, or, being Galakrond, choose a Devastation.
            R.Card(55907, "DRG_099", Cast((game, me, source, target) =>
            {
                if (AlreadyGalakrond(source))
                {
                    Generic.CreateChoiceCards.Invoke(me, source, null, ChoiceType.GENERAL, ChoiceAction.CAST,
                        new[] { "DRG_099t1", "DRG_099t2", "DRG_099t3", "DRG_099t4" }.Select(Cards.FromId).ToArray(), null);
                    return;
                }
                var lord = me.DeckZone.FirstOrDefault(p => IsGalakrond(p.Card));
                if (lord != null) Generic.Draw(me, lord);
            }), RemixKit.GlowsWhen(AlreadyGalakrond));
            R.Card(57689, "DRG_099t1", Cast((game, me, source, target) =>
            {
                Damage(source, me.Opponent.Hero, 5, true);
                me.Hero.TakeHeal((IPlayable)source, 5);
            }));
            R.Card(57690, "DRG_099t2", Cast((game, me, source, target) => Summon(game, me, source, Cards.FromId("DRG_099t2t"))));
            R.Keep(57691, "DRG_099t2t");
            R.Card(57693, "DRG_099t3", Cast((game, me, source, target) =>
            {
                foreach (var minion in Mine(me).Where(m => m.Card.Id != "DRG_099")) Buff(game, source, minion, 2, 2);
            }));
            R.Card(57694, "DRG_099t4", Cast((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game).Where(m => m.Card.Id != "DRG_099")) Damage(source, minion, 5, true);
            }));
        }
    }
}
