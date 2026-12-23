using System;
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
    // Cards that bring their own token along.
    internal static class RemixThirdOdds
    {
        // Packed marks the cards a suitcase holds.
        private const GameTag Packed = (GameTag)33336;

        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static IPlayable Hold(Controller owner, IEntity source, Card card)
        {
            if (owner.HandZone.IsFull) return null;
            var made = Entity.FromCard(owner, card, creator: source);
            owner.HandZone.Add(made);
            return made;
        }

        private static void Volley(Game game, Controller me, IEntity source, int damage)
        {
            var foes = Foes(me).Where(m => !m.ToBeDestroyed && m.Health > 0).Cast<ICharacter>()
                .Append(me.Opponent.Hero).ToArray();
            Damage(source, Pick(game, foes), damage, spell: false);
        }

        // The counts these cards print and act on (RemixKit.Shows).
        // Elwynn Boar "(@/10)": the copies of it that died this game (in its owner's graveyard; its own death included).
        private static int CopiesDied(IPlayable card) => card.Controller.GraveyardZone.Count(c => c.Card.IsSameCardAs(card.Card));
        // Kel'Thuzad, the Inevitable "(@)": its owner's Volatile Skeletons that died.
        private static int SkeletonsDied(IPlayable card) =>
            card.Controller.GraveyardZone.Count(c => c.Card.IsSameCardAs(Cards.FromId("REV_845")));

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // Astalor comes back twice, stronger each time.
            R.Card(86626, "RLK_222", Cry((game, me, source, target) =>
            {
                Hold(me, source, Cards.FromId("RLK_222t1"));
                if (KeywordRules.Manathirst(me, ((IPlayable)source).Card[GameTag.TAG_SCRIPT_DATA_NUM_1]) && target is ICharacter hit)
                    Damage(source, hit, 2, spell: false);
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0)));
            R.Card(90947, "RLK_222t1", Cry((game, me, source, target) =>
            {
                Hold(me, source, Cards.FromId("RLK_222t2"));
                if (KeywordRules.Manathirst(me, ((IPlayable)source).Card[GameTag.TAG_SCRIPT_DATA_NUM_1])) me.Hero.GainArmor((IPlayable)source, 5); // gained, not set
            }));
            R.Card(90948, "RLK_222t2", Cry((game, me, source, target) =>
            {
                int shots = KeywordRules.Manathirst(me, 10) ? 14 : 7;
                for (int i = 0; i < shots; i++) Volley(game, me, source, 1);
            }));

            // The suitcase takes the top two cards and hands them back when it is used.
            R.Card(106715, "VAC_935", Cry((game, me, source, target) =>
            {
                var suitcase = Hold(me, source, Cards.FromId("VAC_935t"));
                if (suitcase == null) return;
                for (int i = 0; i < 2 && me.DeckZone.Count > 0; i++)
                {
                    var packed = me.DeckZone.Remove(me.DeckZone[me.DeckZone.Count - 1]);
                    me.SetasideZone.Add(packed);
                    packed[Packed] = suitcase.Id;
                }
            }));
            R.Card(106716, "VAC_935t", Cry((game, me, source, target) =>
            {
                foreach (var card in me.SetasideZone.Where(c => c[Packed] == source.Id).ToArray())
                {
                    card[Packed] = 0;
                    if (!me.HandZone.IsFull) me.HandZone.Add(me.SetasideZone.Remove(card));
                }
            }));

            R.Card(110757, "WORK_006", Cry((game, me, source, target) =>
            {
                var costs = me.DeckZone.Select(c => c.Cost).Distinct().ToArray();
                foreach (int cost in Some(game, costs, 3)) Draw(game, me, c => c.Cost == cost);
            }));

            R.Card(64723, "SW_075", new Power { DeathrattleTask = Do((game, me, source, target) =>
            {
                if (CopiesDied((IPlayable)source) >= 10)
                    new WeaponTask("SW_075t").Process(game, me, source, null, new TaskStack());
            }) }, ShowsInPlay(CopiesDied));
            R.Card(64772, "SW_075t", new Power { Trigger = new Trigger(TriggerType.AFTER_ATTACK)
            {
                TriggerSource = TriggerSource.HERO,
                SingleTask = Do((game, me, source, target) => me.Opponent.BaseMana = 0)
            } });

            R.Card(64726, "SW_078", Cry((game, me, source, target) =>
            {
                var dragons = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.IsRace(Race.DRAGON));
                if (dragons.Length == 0) return;
                foreach (var stored in me.DeckZone.Where(c => c is Minion).ToArray())
                {
                    int cost = stored.Cost, attack = ((Minion)stored)[GameTag.ATK], health = ((Minion)stored)[GameTag.HEALTH];
                    var dragon = Generic.ChangeEntityBlock.Invoke(me, stored, Pick(game, dragons), false);
                    dragon.Cost = cost;
                    dragon[GameTag.ATK] = attack;
                    dragon[GameTag.HEALTH] = health;
                }
            }));

            R.Card(78394, "REV_514", Cry((game, me, source, target) =>
            {
                var skeleton = Cards.FromId("REV_845");
                int fallen = SkeletonsDied((IPlayable)source);
                for (int i = 0; i < fallen; i++)
                    if (!me.BoardZone.IsFull) Summon(game, me, source, skeleton);
                    else Volley(game, me, source, 2);
            }), Shows(SkeletonsDied));

            R.Card(63591, "BAR_721", Cry((game, me, source, target) =>
            {
                if (!me.DeckZone.IsFull)
                    Generic.ShuffleIntoDeck(me, source, Entity.FromCard(me, Cards.FromId("BAR_721t"), creator: source));
            }));
            R.Card(63593, "BAR_721t", new Power
            {
                TopdeckTask = ComplexTask.DrawAfter(Do((game, me, source, target) =>
                {
                    var wife = Summon(game, me, source, Cards.FromId("BAR_721t2"));
                    if (wife != null) Damage(wife, me.Opponent.Hero, wife.AttackDamage, spell: false);
                }))
            });
            R.Keep(63594, "BAR_721t2");

            R.Card(84207, "RLK_816", Cry((game, me, source, target) => Hold(me, source, Cards.FromId("RLK_816t3"))));
            R.Card(85059, "RLK_816t3", Cry((game, me, source, target) =>
            {
                var shadows = Remix2019.Pool(game, source, c => c.Type == CardType.SPELL && School(c, 6));
                if (shadows.Length > 0) Discover(game, me, source, shadows, ChoiceAction.HAND);
                StayInHandRules.Return(me, (IPlayable)source);
            }), StayInHandRules.Declare);
        }
    }
}
