using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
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
    // Great Dark Beyond: Asteroids and "the next Draenei you play". Starships stay out (launching is a client action).
    internal static class RemixGreatDarkDraenei
    {
        private const string Asteroid = "GDB_430";

        private static readonly GameTag[] Bonus =
            { GameTag.TAUNT, GameTag.DIVINE_SHIELD, GameTag.LIFESTEAL, GameTag.WINDFURY, GameTag.RUSH, GameTag.POISONOUS };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            Asteroids(R);
            Draenei(R);
        }

        private static bool IsDraenei(IPlayable p) => p is Minion m && m.IsRace(Race.DRAENEI);

        private static void Shuffle(Game game, Controller controller, IEntity source, int count)
        {
            for (int i = 0; i < count && !controller.DeckZone.IsFull; i++)
                Generic.ShuffleIntoDeck(controller, source, Entity.FromCard(controller, Cards.FromId(Asteroid)));
        }

        private static Power Cast(Action<Game, Controller, IEntity, IPlayable> run) => new Power
        {
            PowerTask = Run((game, controller, source, target, stack) => run(game, controller, source, target))
        };

        private static void Asteroids(Remix2019Registrar R)
        {
            var strike = Run((game, controller, source, target, stack) =>
            {
                var foes = new ICharacter[] { controller.Opponent.Hero }
                    .Concat(controller.Opponent.BoardZone.Interactable.Where(m => m.Health > 0)).ToArray();
                int bonus = controller.PlayHistory.Count(e => e.SourceCard.Id == "GDB_434");
                Damage(source, Pick(game, foes), 2 + bonus, true);
            });
            R.Card(110737, Asteroid, new Power { PowerTask = strike, TopdeckTask = ComplexTask.DrawAfter(strike) });

            R.Card(110744, "GDB_435", Cast((game, me, source, target) => Shuffle(game, me, source, 3)));
            R.Card(110743, "GDB_434", new Power { Trigger = OnSpellburst((game, me, holder, spell) => Shuffle(game, me, holder, 3)) });
            R.Card(110872, "GDB_445", Cast((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 5, true);
                Shuffle(game, me, source, 5);
            }));
            R.Card(113677, "GDB_901", Cast((game, me, source, target) =>
            {
                if (target is Minion foe) Damage(source, foe, 3);
                Shuffle(game, me, source, 3);
            }), Targets((PlayReq.REQ_TARGET_IF_AVAILABLE, 0), (PlayReq.REQ_MINION_TARGET, 0), (PlayReq.REQ_ENEMY_TARGET, 0)));
        }

        // The wait sits on the player: it remembers who asked for it and fires on the next other Draenei played.
        private static void Wait(IEntity source, Controller controller, string enchantment) =>
            Generic.AddEnchantmentBlock(controller.Game, Cards.FromId(enchantment), (IPlayable)source, controller, source.Id);

        private static Power Next(Action<Game, Controller, Minion, Enchantment> apply, int count = 1, Aura aura = null) => new Power
        {
            Aura = aura,
            Trigger = new Trigger(TriggerType.AFTER_PLAY_CARD)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = Run((game, controller, source, target, stack) =>
                {
                    if (!(game.CurrentEventData?.EventSource is Minion played) || !IsDraenei(played)
                        || !(source is Enchantment wait) || played.Id == wait[GameTag.TAG_SCRIPT_DATA_NUM_1]) return;
                    apply(game, controller, played, wait);
                    // The other bits of the second number hold what a wait carries (Ace Wayfinder's effects).
                    int met = (wait[GameTag.TAG_SCRIPT_DATA_NUM_2] >> 16) + 1;
                    if (met >= count) wait.Remove();
                    else wait[GameTag.TAG_SCRIPT_DATA_NUM_2] = (wait[GameTag.TAG_SCRIPT_DATA_NUM_2] & 0xFFFF) | met << 16;
                })
            }
        };

        private static void Rush(Minion minion)
        {
            if (minion[GameTag.RUSH] == 1) return;
            GainRush(minion);
        }

        private static void Grant(Minion minion, int chosen)
        {
            for (int i = 0; i < Bonus.Length; i++)
            {
                if ((chosen & 1 << i) == 0) continue;
                if (Bonus[i] == GameTag.RUSH) Rush(minion);
                else minion[Bonus[i]] = 1;
            }
        }

        private static void Draenei(Remix2019Registrar R)
        {
            // Ingenious Artificer.
            R.Card(111346, "GDB_135", Cast((game, me, source, target) => Wait(source, me, "GDB_135e")));
            R.Token(111347, "GDB_135e", Next((game, me, played, wait) =>
                me.UsedMana = Math.Max(0, me.UsedMana - played.AttackDamage)));

            // Starlight Wanderer and Stranded Spaceman.
            R.Card(110559, "GDB_720", Cast((game, me, source, target) => Wait(source, me, "GDB_720e")));
            R.Token(110560, "GDB_720e", Next((game, me, played, wait) => Buff(game, wait, played, 2, 1)));
            R.Card(111181, "GDB_861", Cast((game, me, source, target) => Wait(source, me, "GDB_861e")));
            R.Token(110892, "GDB_861e", Next((game, me, played, wait) =>
            {
                Buff(game, wait, played, 0, 2);
                Rush(played);
            }));

            // Expedition Sergeant.
            R.Card(110904, "GDB_229", Cast((game, me, source, target) => Wait(source, me, "GDB_229e")));
            R.Token(110905, "GDB_229e", Next((game, me, played, wait) =>
            {
                var foes = new ICharacter[] { me.Opponent.Hero }
                    .Concat(me.Opponent.BoardZone.Interactable.Where(m => m.Health > 0)).ToArray();
                ForceAttack(played, Pick(game, foes));
            }));

            // Unyielding Vindicator.
            R.Card(110914, "GDB_232", Cast((game, me, source, target) => Wait(source, me, "GDB_232e")));
            R.Token(110915, "GDB_232e", Next((game, me, played, wait) =>
            {
                for (int i = 0; i < played.AttackDamage; i++) Enchant(game, played, "CS2_017o", me.Hero);
            }));

            // Planetary Navigator.
            R.Card(110865, "GDB_444", Cast((game, me, source, target) => Wait(source, me, "GDB_444e")));
            R.Token(110866, "GDB_444e", Next((game, me, played, wait) => Generic.Overload(me, played, 2), aura:
                new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = new SelfCondition(IsDraenei) }));

            // Askara: the next two.
            R.Card(111020, "GDB_455", Cast((game, me, source, target) => Wait(source, me, "GDB_455e")));
            R.Token(111299, "GDB_455e", Next((game, me, played, wait) => Summon(game, me, wait, played.Card), count: 2));

            // Ace Wayfinder: two bonus effects now, the same two on the next Draenei.
            R.Card(110947, "GDB_450", Cast((game, me, source, target) =>
            {
                int chosen = Some(game, Enumerable.Range(0, Bonus.Length), 2).Aggregate(0, (bits, i) => bits | 1 << i);
                if (source is Minion finder) Grant(finder, chosen);
                Wait(source, me, "GDB_450e");
                var wait = me.AppliedEnchantments?.LastOrDefault(e => e.Card.Id == "GDB_450e");
                if (wait != null) wait[GameTag.TAG_SCRIPT_DATA_NUM_2] = chosen;
            }));
            R.Token(110948, "GDB_450e", Next((game, me, played, wait) =>
                Grant(played, wait[GameTag.TAG_SCRIPT_DATA_NUM_2] & 0xFFFF)));

            // Astral Vigilant.
            R.Card(111305, "GDB_461", Cast((game, me, source, target) =>
            {
                var last = me.PlayHistory.LastOrDefault(e => e.SourceId != source.Id
                    && e.SourceCard.Type == CardType.MINION && e.SourceCard.IsRace(Race.DRAENEI));
                if (last.SourceCard != null) AddToHand(me, source, last.SourceCard);
            }));
        }
    }
}
