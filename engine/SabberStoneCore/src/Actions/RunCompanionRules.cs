using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

namespace SabberStoneCore.Actions
{
    // remix, a side's companion (RemixCompanions; GameConfig.Player1Companion, Player2Companion): an entity of the Hero Power type in a
    // slot of its own. It is not one of Controller.HeroPowers, so what reads, discounts, refreshes or disables a Hero Power leaves it
    // alone, and using it is not using a Hero Power. It costs no mana: it rests some of its side's turns after it acts, and the turns left
    // are its TAG_SCRIPT_DATA_NUM_1. Until it can act again it is exhausted, a once-a-turn one until its side's next turn: the client
    // turns it face down, as a used Hero Power (it does so by itself on a click, so the engine has to agree). Some are used, the others
    // act by themselves; the second player's (the boss's) is used by itself as soon as it can be.
    public static class RunCompanionRules
    {
        // On the controller, private (BossRules' internal range): the companion's entity id; the last turn a once-a-turn one acted; how much
        // it did this fight (in its own measure, for the log); what it has yet to answer: a minion of its side died (the Undead), or it
        // stopped some damage (the Mech, to show it).
        internal const GameTag Slot = (GameTag)34720, Acted = (GameTag)34721, Done = (GameTag)34722, Owes = (GameTag)34723;
        // The client's third Hero Power place: 0 is the Hero Power, 1 a second one (BasicHeroPowerRules.InstallSecondary).
        public const int SlotIndex = 2;

        internal static bool IsInternalTag(GameTag tag) => tag == Slot || tag == Acted || tag == Done || tag == Owes;

        public static HeroPower Of(Controller c) =>
            c[Slot] != 0 && c.Game.IdEntityDic.TryGetValue(c[Slot], out var entity) ? entity as HeroPower : null;

        /// <summary>The turns of its side left until it can act again.</summary>
        public static int Waits(HeroPower companion) => companion[GameTag.TAG_SCRIPT_DATA_NUM_1];

        /// <summary>What a side's companion did this fight: damage dealt or stopped, Health or Attack given or taken, minions frozen or
        /// raised, cards swapped or chosen.</summary>
        public static int Deeds(Controller c) => c[Done];

        internal static void Did(Controller c, int amount) { if (amount > 0) c[Done] += amount; }

        // "dragon-2" (RemixCompanions.Id): the run's names.
        internal static void Apply(Controller owner, string key)
        {
            string id = RemixCompanions.Id(key);
            if (id == null) return;
            var companion = (HeroPower)Entity.FromCard(owner, Cards.FromId(id), new EntityData {
                [GameTag.CREATOR] = owner.Hero.Id, [BasicHeroPowerRules.SecondaryIndex] = SlotIndex
            });
            owner[Slot] = companion.Id;
        }

        public static bool CanUse(Controller c) => Of(c) is HeroPower companion && Waits(companion) == 0 && c.Choice == null
            && RemixCompanions.Useful(companion.Card, c);

        internal static void AddOptions(Controller c, List<PlayerTask> options)
        {
            if (c[Slot] == 0 || c == c.Game.Player2 || !CanUse(c)) return;
            ICharacter[] targets = RemixCompanions.Targets(Of(c).Card, c);
            if (targets == null) options.Add(HeroPowerTask.Any(c, skipPrePhase: true, heroPowerId: c[Slot]));
            else foreach (ICharacter target in targets) options.Add(HeroPowerTask.Any(c, target, skipPrePhase: true, heroPowerId: c[Slot]));
        }

        internal static bool Use(Controller c, ICharacter target = null)
        {
            if (!CanUse(c)) return false;
            Game game = c.Game;
            HeroPower companion = Of(c);
            ICharacter[] targets = RemixCompanions.Targets(companion.Card, c);
            if (targets == null) target = null;
            else if (c == game.Player2) target = targets.OrderByDescending(t => t.AttackDamage).First();
            else if (!targets.Contains(target)) return false;
            Act(companion, BlockType.PLAY, target?.Id ?? 0, () => companion.ActivateTask(PowerActivation.POWER, target));
            game.DeathProcessingAndAuraUpdate();
            Spend(c, companion);
            return true;
        }

        private static void Act(HeroPower companion, BlockType block, int target, Action act)
        {
            Game game = companion.Game;
            // A TRIGGER's EffectIndex -1: not the effect of the card whose id it borrows (CompanionFx).
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(block, companion.Id, "", -1, target, block == BlockType.TRIGGER ? -1 : (int?)null));
            game.TaskQueue.StartEvent();
            act();
            game.ProcessTasks();
            game.TaskQueue.EndEvent();
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }

        // MainStart, after the turn's draw.
        internal static void TurnStart(Controller c)
        {
            if (!(Of(c) is HeroPower companion)) return;
            int waits = Waits(companion);
            if (waits > 0) companion[GameTag.TAG_SCRIPT_DATA_NUM_1] = waits - 1;
            if (waits <= 1 && companion.IsExhausted) companion.IsExhausted = false;
            if (c == c.Game.Player2) Use(c);
        }

        // The side's companion when it is of this kind and can act: rested, or not yet this turn.
        private static bool Ready(Controller c, CompanionKind kind, out HeroPower companion, out int form)
        {
            form = 0;
            companion = c[Slot] == 0 ? null : Of(c);
            return companion != null && RemixCompanions.Is(companion.Card, kind, out form)
                && (RemixCompanions.Rest(kind, form) > 0 ? Waits(companion) == 0 : c[Acted] != c.Game.Turn);
        }

        private static void Spend(Controller c, HeroPower companion)
        {
            int rest = RemixCompanions.Rest(companion.Card);
            if (rest > 0) companion[GameTag.TAG_SCRIPT_DATA_NUM_1] = rest;
            else c[Acted] = c.Game.Turn;
            companion.IsExhausted = true;
        }

        /// <summary>The Mech: true when it stopped some of the damage its hero is about to take.</summary>
        internal static bool Soften(Hero hero, ref int damage)
        {
            if (hero == null || damage <= 0 || hero.IsImmune || !Ready(hero.Controller, CompanionKind.Mech, out HeroPower mech, out int form)) return false;
            int stopped = Math.Min(damage, RemixCompanions.Amount(CompanionKind.Mech, form));
            Spend(hero.Controller, mech);
            Did(hero.Controller, stopped);
            hero.Controller[Owes] = 1;
            damage -= stopped;
            return true;
        }

        // The Murloc: PlayCard, a minion played from the hand is on the board.
        internal static void MinionPlayed(Minion minion)
        {
            Controller c = minion?.Controller;
            if (c == null || !Ready(c, CompanionKind.Murloc, out HeroPower murloc, out int form)) return;
            Spend(c, murloc);
            if (minion.Zone != c.BoardZone || minion.ToBeDestroyed) return;
            int health = RemixCompanions.Amount(CompanionKind.Murloc, form);
            Act(murloc, BlockType.TRIGGER, 0, () => { using (CompanionFx.Over(CompanionKind.Murloc, murloc, minion)) RemixKit.Buff(c.Game, murloc, minion, 0, health); });
            Did(c, health);
        }

        // The Naga: PlayCard, after a spell played from the hand.
        internal static void SpellPlayed(Controller c)
        {
            if (c.Game.State == State.COMPLETE || !Ready(c, CompanionKind.Naga, out HeroPower naga, out int form)) return;
            Spend(c, naga);
            Minion[] standing = Standing(c);
            if (standing.Length == 0) return;
            int attack = RemixCompanions.Amount(CompanionKind.Naga, form);
            Minion lucky = RemixKit.Pick(c.Game, standing);
            Act(naga, BlockType.TRIGGER, 0, () => { using (CompanionFx.Over(CompanionKind.Naga, naga, lucky)) RemixKit.Buff(c.Game, naga, lucky, attack, 0); });
            Did(c, attack);
        }

        // The Undead: the cleanup notes the death and answers once every death of it is resolved. With no other minion it is not spent.
        internal static void MinionDied(Controller c)
        {
            if (Ready(c, CompanionKind.Undead, out _, out _)) c[Owes] = 1;
        }

        internal static void DeathsResolved(Game game)
        {
            foreach (Controller c in new[] { game.Player1, game.Player2 })
            {
                if (c[Owes] == 0) continue;
                c[Owes] = 0;
                // Not in the middle of the blow it stopped: the client plays an attack as one piece.
                if (Of(c) is HeroPower mech && RemixCompanions.Is(mech.Card, CompanionKind.Mech, out _))
                {
                    if (game.State != State.COMPLETE && game.History) Act(mech, BlockType.TRIGGER, 0, () => { using (CompanionFx.Over(CompanionKind.Mech, mech, c.Hero)) { } });
                    continue;
                }
                Minion[] standing = Standing(c);
                if (game.State == State.COMPLETE || standing.Length == 0 || !Ready(c, CompanionKind.Undead, out HeroPower undead, out int form)) continue;
                int amount = RemixCompanions.Amount(CompanionKind.Undead, form);
                Spend(c, undead);
                Minion heir = RemixKit.Pick(game, standing);
                Act(undead, BlockType.TRIGGER, 0, () => { using (CompanionFx.Over(CompanionKind.Undead, undead, heir)) RemixKit.Buff(game, undead, heir, amount, amount); });
                Did(c, 1);
            }
        }

        // The Quilboar: Attack, once an attack on its hero is over.
        internal static void Attacked(ICharacter attacker, ICharacter defender)
        {
            if (!(defender is Hero hero) || hero != hero.Controller.Hero || attacker.Controller == hero.Controller || attacker.IsDead
                || attacker is Minion minion && minion.Zone?.Type != Zone.PLAY || hero.Game.State == State.COMPLETE
                || !Ready(hero.Controller, CompanionKind.Quilboar, out HeroPower boar, out int form)) return;
            Controller c = hero.Controller;
            int thorns = RemixCompanions.Amount(CompanionKind.Quilboar, form);
            Spend(c, boar);
            Act(boar, BlockType.TRIGGER, attacker.Id, () => { using (CompanionFx.Over(CompanionKind.Quilboar, boar, attacker)) RemixKit.Damage(boar, attacker, thorns); });
            Did(c, thorns);
        }

        private static Minion[] Standing(Controller c) => RemixKit.Mine(c).Where(m => m.Health > 0 && !m.ToBeDestroyed).ToArray();
    }
}
