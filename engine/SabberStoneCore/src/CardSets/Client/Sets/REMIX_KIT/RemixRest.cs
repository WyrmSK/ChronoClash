using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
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
    // Remix: cards of already covered expansions that the first passes left out, one file per expansion.
    internal static partial class RemixRest
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };
        private static Power Rattle(Act act) => new Power { DeathrattleTask = Do(act) };
        private static Power Both(Act act) => new Power { PowerTask = Do(act), DeathrattleTask = Do(act) };
        private static Power EndOfTurn(Act act) => new Power { Trigger = AtTurnEnd(Do(act)) };

        private static Power When(TriggerType type, TriggerSource who, Act act) => new Power { Trigger = new Trigger(type)
        {
            TriggerSource = who,
            SingleTask = Do(act)
        } };

        private static Power AfterSpell(Func<Card, bool> match, Act act) => When(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY,
            (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventSource is Spell spell && match(spell.Card)) act(game, me, source, target);
            });

        private static Action<Card> Aim(params PlayReq[] requirements) =>
            Targets(requirements.Select(r => (r, 0)).ToArray());

        private static ICharacter[] Enemies(Controller me) =>
            Foes(me).Cast<ICharacter>().Append(me.Opponent.Hero).Where(c => c.Health > 0).ToArray();

        private static void HitRandom(Game game, IEntity source, ICharacter[] pool, int amount)
        {
            if (pool.Length > 0) Damage(source, Pick(game, pool), amount);
        }

        private static bool Holding(Controller me, IEntity source, Race race) =>
            me.HandZone.Any(c => c != source && c is Minion && c.Card.IsRace(race));

        private static bool Manathirst(Controller me, IEntity source) =>
            KeywordRules.Manathirst(me, ((IPlayable)source).Card[GameTag.TAG_SCRIPT_DATA_NUM_1]);

        private static void Random(Game game, Controller me, IEntity source, Func<Card, bool> match)
        {
            var pool = Remix2019.Pool(game, source, match);
            if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
        }

        private static void Cheaper(Game game, IEntity source, IPlayable card, int by)
        {
            for (int i = 0; i < by; i++) Enchant(game, source, "AV_114e", card);
        }

        // "Add N random cards to your hand. They are Temporary": TemporaryRules.Make, which arms the end-of-turn discard. A bare
        // TEMPORARY tag showed the mark but was never discarded (remix 8.40: Standardized Pack's Taunt minions stayed).
        private static void Temporaries(Game game, Controller me, IEntity source, int count, Func<Card, bool> match)
        {
            for (int i = 0; i < count; i++)
            {
                var made = Remix2019.AddRandomToHand(game, me, source, match);
                if (made?.Zone == me.HandZone) TemporaryRules.Make(made);
            }
        }

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);
            PerilsSecond(R);
            WhizbangSecond(R);
            Galakrond(R);
            Alterac(R);
            Barrens(R);
            Darkmoon(R);
            Festival(R);
            LichKing(R);
            Nathria(R);
            Stormwind(R);
            Sunken(R);
            Titans(R);
            Whizbang(R);
            Perils(R);
            Badlands(R);
        }
    }
}
