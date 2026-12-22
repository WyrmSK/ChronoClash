using System;
using System.Linq;
using SabberStoneCore.CardSets.Client.Sets;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Actions
{
    public static class OldGodRules
    {
        private const GameTag Used = (GameTag)32700, FreeTurn = (GameTag)32701, DeathrattleSummonDelta = (GameTag)32702;
        // ACTIVATABLE_MINION_ABILITY_USED_1..4: what Actor.UpdateTitanPips and the "ability ready" glow read. The client only knows
        // these; the Used mask is ours and never travels.
        private static readonly GameTag[] UsedPips = { (GameTag)3140, (GameTag)3141, (GameTag)3142, (GameTag)4790 };
        public static bool IsInternalTag(GameTag tag) => tag == Used || tag == FreeTurn || tag == DeathrattleSummonDelta;
        // Keep historical definitions immutable; only live/printed differences need additional saved state.
        internal static void RecordSummon(Minion minion)
        {
            int delta = (minion.HasDeathrattle ? 1 : 0) - (minion.Card.Deathrattle ? 1 : 0);
            if (delta != 0) minion.Controller[DeathrattleSummonDelta] += delta;
        }
        internal static int DeathrattleSummons(Controller owner) => owner[DeathrattleSummonDelta] +
            owner.Game.HistoryFacts.Query.Summons().Count(f => f.ControllerId == owner.Id && f.Definition.ReadDefinition().Deathrattle);
        public static OfflinePoolFilter Pool => OfflinePoolFilter.Random(type: CardType.MINION, keyword: (GameTag)4754);
        public static string[] Catalog(string id) => id switch {
            "BE_009" => new[] { "BE_009t1", "BE_009t2", "BE_009t3", "BE_009t4" },
            "BE_013" => new[] { "BE_013t1", "BE_013t2", "BE_013t6", "BE_013t4" },
            "BE_017" => new[] { "BE_017t3", "BE_017t5", "BE_017t6", "BE_017t4" },
            "BE_784" => new[] { "BE_784t1", "BE_784t3", "BE_784t2", "BE_784t4" },
            _ => RemixTitanCards.Catalog(id)
        };
        // Every ability used: the body may attack. Four bits for an Old God, three for a Titan.
        private static int Full(Minion source) => (1 << Catalog(source.Card.Id).Length) - 1;
        private static string[] Available(Minion source) => Catalog(source.Card.Id).Where((id,i) =>
            (source[Used] & (1 << i)) == 0 && (source.Card.Id != "BE_017" || i < 2 ||
                source.Controller.BoardZone.Any(m => m.Id != source.Id && !m.IsDead && !m.Untouchable
                    && (i == 2 || m.HasDeathrattle)))).ToArray();
        public static int UsedAbilities(Minion source) => source[Used];
        public static bool HasAbilities(Minion source) => !source.IsSilenced && Catalog(source.Card.Id).Length != 0;
        public static bool BlocksAttack(Minion source) => HasAbilities(source) && source[Used] != Full(source);
        public static bool CanActivate(Controller owner, Minion source) => owner != null && source != null
            && source.Game == owner.Game && owner.Game.CurrentPlayer == owner && owner.Game.State == State.RUNNING
            && owner.Game.Step == Step.MAIN_ACTION && owner.Game.Player1.Choice == null && owner.Game.Player2.Choice == null
            && !owner.Game.Resolution.HasSuspendedEffect && source.Controller == owner && source.Zone == owner.BoardZone
            && owner.Game.IdEntityDic.TryGetValue(source.Id,out var actual) && ReferenceEquals(source,actual)
            && HasAbilities(source) && Available(source).Length != 0 && !source.CantAttack && !source.IsDead && !source.Untouchable && !source.IsFrozen
            && source.NumAttacksThisTurn < CombatRules.AttackLimit(source);

        public static bool Activate(Controller owner, Minion source)
        {
            if (!CanActivate(owner,source)) return false;
            owner.Game.Facts.AcceptPlayerAction(source);
            owner.NumOptionsPlayedThisTurn++;
            ActivationRecipe(source).Process(owner.Game,owner,source,source,new TaskStack());
            return true;
        }

        private static SuspendableTask ActivationRecipe(Minion source) => source.Card.Id switch {
            "BE_013" => CthunRules.OnBoardRecipe,
            "BE_017" => NzothDreamsEnd.Abilities,
            "BE_784" => YshaarjTitanBane.Abilities,
            "BE_009" => MastermindYoggSaron.Abilities,
            _ => RemixTitanCards.Recipe(source.Card.Id)
        };

        // remix 8.80: until an ability does something its player may still take the activation back, as the client's own menu does
        // with a right click: while it asks which ability, or whom it hits (its card is still set aside; Reveal puts it in play).
        // C'Thun's ritual counts the ability before it asks, so there only the first question can be taken back.
        public static bool CanWithdraw(Controller owner)
        {
            var game = owner?.Game; var frame = game?.Resolution.SuspendedEffect;
            if (frame == null || frame.ControllerId != owner.Id || owner.Choice?.DecisionId != frame.DecisionId) return false;
            var root = game.Resolution.EffectFrames.First();
            if (!game.IdEntityDic.TryGetValue(root.SourceId,out var entity) || !(entity is Minion body) || !HasAbilities(body)
                || body.Controller != owner || root.RecipeKey != ActivationRecipe(body).RecipeKey
                || game.Resolution.EffectFrames.Any(f => f.SourceId != body.Id)) return false;
            if (frame == root) return root.NextStep == 1;
            return body.Card.Id != "BE_013" && owner.Choice.ChoiceType == ChoiceType.TARGET
                && game.IdEntityDic.TryGetValue(frame.Restore(game).Number2,out var ability)
                && Catalog(body.Card.Id).Contains(ability.Card.Id) && ability.Zone == owner.SetasideZone;
        }

        internal static void Withdraw(Controller owner)
        {
            var game = owner.Game; var frame = game.Resolution.SuspendedEffect; var root = game.Resolution.EffectFrames.First();
            var body = (Minion)game.IdEntityDic[root.SourceId];
            owner.NumOptionsPlayedThisTurn--;
            if (frame != root) {
                // The ability was chosen but not used: its bit, its pip and what it took of the turn come back.
                var stack = frame.Restore(game);
                body[Used] &= ~(1 << stack.Number1);
                int count = Catalog(body.Card.Id).Length;
                for (int i = 0; i < UsedPips.Length; i++)
                    if ((i == stack.Number1 || i >= count) && body[UsedPips[i]] != 0) body[UsedPips[i]] = 0;
                if (RemixTitanCards.Catalog(body.Card.Id).Length != 0 || stack.Number4 >= 2) body.NumAttacksThisTurn--;
                else body.NativeTags.Remove(FreeTurn);
                body.IsExhausted = stack.Number4 % 2 == 1;
                owner.NumOptionsPlayedThisTurn--;
            }
            game.Resolution.DropSuspendedActivation();
            owner.Choice = null;
        }

        internal static SuspendableTask Recipe(string key, params ISimpleTask[] tasks) => StateTaskList.Suspendable(key,
            new ISimpleTask[] {
                new DiscoverThenContinueTask((g,c,s,stack) => Available((Minion)s).Select(Cards.FromId).ToArray()),
                new CustomTask((g,c,s,t,stack) => {
                    var body = (Minion)s; var ability = stack.Playables.Last();
                    stack.Number1 = Array.IndexOf(Catalog(s.Card.Id),ability.Card.Id);
                    stack.Number2 = ability.Id;
                    stack.Number3 = s.Card.Id == "BE_013" && CthunRules.Progress(c) == 15 ? 3 : 1;
                    // For Withdraw: was it exhausted, and had an Old God's free ability of this turn been used.
                    stack.Number4 = (body.IsExhausted ? 1 : 0) + (s[FreeTurn] == g.Turn + 1 ? 2 : 0);
                    s[Used] |= 1 << stack.Number1; PublishPips(body);
                    // An Old God's first ability of a turn is free; a Titan's takes the place of its attack (remix 8.52).
                    if (RemixTitanCards.Catalog(s.Card.Id).Length != 0 || s[FreeTurn] == g.Turn + 1) body.NumAttacksThisTurn++;
                    else s[FreeTurn] = g.Turn + 1;
                    body.IsExhausted = body.NumAttacksThisTurn >= CombatRules.AttackLimit(body);
                    stack.Playables.Clear();
                })
            }.Concat(tasks).Concat(new ISimpleTask[] { new CustomTask((g,c,s,t,stack) => {
                var ability = g.IdEntityDic[stack.Number2];
                if (ability.Zone == c.SetasideZone) c.SetasideZone.Remove(ability);
                ability[GameTag.ZONE] = (int)Zone.REMOVEDFROMGAME;
            }) }).ToArray());

        // The ability card enters play only when it resolves. An ability that asks for something first (a target, a Discover) used
        // to be shown before the question, and the client kept its big card in the middle of the board until the answer.
        // While the question is open the card stays set aside, so the plugin retires its chosen actor like any spent option.
        internal static IPlayable Reveal(Game g, Controller c, int abilityId) {
            var ability = g.IdEntityDic[abilityId];
            if (ability.Zone != c.SetasideZone) return ability;
            c.SetasideZone.Remove(ability); ability[GameTag.ZONE] = (int)Zone.PLAY;
            if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.ShowEntity(ability));
            return ability;
        }

        // A Titan has three abilities: its last one also spends the fourth pip, or the client would keep showing "ability ready".
        private static void PublishPips(Minion body, bool entering = false) {
            int count = Catalog(body.Card.Id).Length;
            for (int i = 0; i < UsedPips.Length; i++)
                if ((i < count ? (body[Used] & (1 << i)) != 0 : body[Used] == Full(body)) && body[UsedPips[i]] == 0)
                    // A copy is published whole when it enters play; only a body already on the board sends the change.
                    if (entering) body.NativeTags[UsedPips[i]] = 1; else body[UsedPips[i]] = 1;
        }
        internal static bool IsPip(GameTag tag) => (int)tag >= 3140 && (int)tag <= 3142 || (int)tag == 4790;
        internal static void ClearPips(IEntity body) {
            foreach (var pip in UsedPips)
                if (body.NativeTags.ContainsKey(pip)) { if (body[pip] != 0) body[pip] = 0; body.NativeTags.Remove(pip); }
        }

        internal static SuspendableTask Branch(string key, int index, params ISimpleTask[] tasks) => StateTaskList.Suspendable(key,
            new ISimpleTask[] { new CustomTask((g,c,s,t,stack) => stack.Number = stack.Number1),
                new NumberConditionTask(index,RelaSign.EQ),
                new FlagTask(false, SabberStoneCore.EffectSystem.EffectContext.Task(_ => TaskState.STOP)) }.Concat(tasks).ToArray());

        internal static CustomTask Power(Action<Game,Controller,IEntity,IPlayable,TaskStack> effect, bool targeted = false, bool cue = true) => new CustomTask((g,c,s,t,stack) => {
            var ability = Reveal(g,c,stack.Number2);
            var target = targeted ? stack.Playables.LastOrDefault() : null;
            if (g.History) {
                g.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.POWER,ability.Id,"",-1,target?.Id ?? 0));
                if (target != null) g.PowerHistory.Add(new PowerHistoryMetaData { Type = MetaDataType.TARGET,
                    Info = new System.Collections.Generic.List<int> { target.Id } });
            }
            try {
                using (g.History ? g.PowerHistory.AbilityBody(ability,(IPlayable)s) : null) {
                    if (g.History && cue) g.PowerHistory.AbilityCue(g,target);
                    effect(g,c,s,t,stack);
                }
                g.DeathProcessingAndAuraUpdate();
            }
            finally { if (g.History) g.PowerHistory.Add(PowerHistoryBuilder.BlockEnd()); }
        });

        internal static void Reset(IPlayable body) { body.NativeTags.Remove(Used); body.NativeTags.Remove(FreeTurn); ClearPips(body); }
        internal static void CopyState(IPlayable source, IPlayable copy) {
            if (Catalog(source.Card.Id).Length == 0) return;
            copy[Used] = source[Used]; copy.NativeTags.Remove(FreeTurn);
            if (copy is Minion body) { body.NumAttacksThisTurn = 0; PublishPips(body,entering: true); }
        }

        internal static void FinishCopy(IPlayable copy) {
            if (copy is Minion body && body.Zone == body.Controller.BoardZone && HasAbilities(body)
                && body[Used] == Full(body) && body.Controller == body.Game.CurrentPlayer) body.IsExhausted = false;
        }

    }
}
