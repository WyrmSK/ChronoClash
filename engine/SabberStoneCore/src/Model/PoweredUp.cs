using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.Model
{
    /// <summary>Read-only hand conditions shared with card effects, keyed by definition identity.</summary>
    public static class PoweredUp
    {
        private const GameTag KindredTag = (GameTag)4028;
        private static readonly Dictionary<string, Func<IPlayable, bool>> Conditions =
            new Dictionary<string, Func<IPlayable, bool>>(StringComparer.Ordinal);

        internal static void Register(Card card, Func<IPlayable, bool> condition)
        {
            if (condition == null) throw new ArgumentNullException(nameof(condition));
            if (!condition.Method.IsStatic || condition.Target != null || condition.GetInvocationList().Length != 1)
                throw new ArgumentException("Powered-up conditions require a pure static method recipe.", nameof(condition));
            if (Conditions.ContainsKey(card.Id))
                throw new ArgumentException("Duplicate powered-up condition.", nameof(card));
            Conditions.Add(card.Id, condition);
        }

        // A copied card body (Card.UseBehaviourFrom: a reprint, a rebalanced card, a mutated offer) glows like the card it copies.
        private static bool TryCondition(Card card, out Func<IPlayable, bool> condition)
        {
            condition = null;
            for (var c = card; c != null; c = c.BehaviourSource)
                if (Conditions.TryGetValue(c.Id, out condition)) return true;
            return false;
        }

        public static bool HasCondition(Card card) => TryCondition(card, out _)
            || card[GameTag.OUTCAST] == 1 || card[KindredTag] == 1 || HasConditionalTarget(card) || HasKeywordMark(card)
            || card.Id == "CATA_470t1" && GeneratedDefinitionRules.Parts(card).Any(HasCondition);

        // remix 8.37: Finale, Manathirst and Quickdraw cards glow as the client's do, on the rule their effects ask
        // (KeywordRules). Combo is not here: the client derives its glow from COMBO and the player's COMBO_ACTIVE.
        // A copied card body glows like the card it copies (as TryCondition).
        private static Card KeywordMarks(Card card)
        {
            for (var c = card; c != null; c = c.BehaviourSource)
                if (c[KeywordRules.FinaleTag] == 1 || c[KeywordRules.ManathirstTag] > 0 || c[KeywordRules.QuickdrawTag] == 1) return c;
            return null;
        }

        private static bool HasKeywordMark(Card card) => KeywordMarks(card) != null;

        private static bool KeywordMarkMet(IPlayable entity)
        {
            var marks = KeywordMarks(entity.Card);
            return marks != null && ((marks[KeywordRules.FinaleTag] == 1 && KeywordRules.Finale(entity.Controller, entity.Cost))
                || (marks[KeywordRules.ManathirstTag] > 0 && KeywordRules.Manathirst(entity.Controller, marks[KeywordRules.ManathirstTag]))
                || (marks[KeywordRules.QuickdrawTag] == 1 && KeywordRules.Quickdraw(entity)));
        }

        /// <summary>The card's own condition, wherever the card is (IsMet asks it of a card in hand, for the glow).</summary>
        internal static bool Holds(IPlayable entity) =>
            TryCondition(entity.Card, out var condition) && condition(entity) || KeywordMarkMet(entity);

        public static bool IsMet(IPlayable entity)
        {
            if (entity.Game.State != State.RUNNING || entity.Zone != entity.Controller.HandZone) return false;
            return (TryCondition(entity.Card, out var condition) && condition(entity))
                || (entity.Card.Id == "CATA_470t1" && GeneratedDefinitionRules.Parts(entity.Card)
                    .Any(part => Conditions.TryGetValue(part.Id, out var inherited) && inherited(entity)))
                || (!TryCondition(entity.Card, out _) && HasConditionalTarget(entity.Card) && ConditionalTargetMet(entity))
                || OutcastRules.AtEdge(entity)
                || (entity.Card[KindredTag] == 1 && entity.Controller.HasKindredMatch(entity.Card))
                || KeywordMarkMet(entity);
        }

        // Legacy "Battlecry: If ..." cards whose condition is their conditional-target play requirement, which targeting already
        // evaluates: KAR_092 Medivh's Valet (a Secret), the Dragon-in-hand battlecries, Gormok, Blazecaller, Cloud Prince. remix.8.10:
        // Medivh's Valet never glowed. REQ_TARGET_IF_AVAILABLE_AND_HERO_HAS_ATTACK only limits targets (Savage Striker): no glow.
        private static bool IsConditionalTarget(PlayReq requirement) => requirement == PlayReq.REQ_TARGET_IF_AVAILABLE_AND_DRAGON_IN_HAND
            || requirement == PlayReq.REQ_TARGET_IF_AVAILABLE_AND_MINIMUM_FRIENDLY_MINIONS
            || requirement == PlayReq.REQ_TARGET_IF_AVAILABLE_AND_MINIMUM_FRIENDLY_SECRETS
            || requirement == PlayReq.REQ_TARGET_IF_AVAILABE_AND_ELEMENTAL_PLAYED_LAST_TURN;

        public static bool HasConditionalTarget(Card card) => card.PlayRequirements != null
            && card.PlayRequirements.Keys.Any(IsConditionalTarget);

        // The same predicates targeting uses (TargetingPredicates.ConditionalTarget), not a mapping of its own.
        private static bool ConditionalTargetMet(IPlayable entity)
        {
            foreach (var requirement in entity.Card.PlayRequirements)
            {
                Loader.AvailabilityPredicate predicate = Loader.TargetingPredicates.ConditionalTarget(requirement.Key, requirement.Value);
                if (predicate != null && !predicate(entity.Controller, entity.Card)) return false;
            }
            return true;
        }

        public static IReadOnlyCollection<string> RegisteredIds
        {
            get { _ = Cards.Count; return Array.AsReadOnly(Conditions.Keys.OrderBy(id => id, StringComparer.Ordinal).ToArray()); }
        }
    }
}
