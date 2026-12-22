using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.Model
{
    /// <summary>Legacy play conditions shared by powers and their hand glow.</summary>
    internal static class LegacyPoweredUpRules
    {
        internal static readonly SelfCondition LowHealth = SelfCondition.IsHealth(12, RelaSign.LEQ);
        internal static readonly SelfCondition Beast = SelfCondition.IsControllingRace(Race.BEAST);
        internal static readonly SelfCondition ShadowformTwo = SelfCondition.IsHeroPowerCard("EX1_625t");
        internal static readonly SelfCondition ShadowformVoid = SelfCondition.IsHeroPowerCard("ICC_830p");

        internal static bool HoldingDragon(IPlayable source) => source.Controller.HandZone
            .Any(p => p != source && p is ICharacter character && character.IsRace(Race.DRAGON));
        internal static bool AnotherMech(IPlayable source) => source.Controller.BoardZone
            .Any(p => p != source && p.IsRace(Race.MECHANICAL));
        internal static bool ControlsBeast(IPlayable source) => Beast.Eval(source);
        internal static bool EmptyHand(IPlayable source) => !source.Controller.HandZone.Any(p => p != source);
        internal static bool FourEnemyMinions(IPlayable source) => source.Controller.Opponent.BoardZone.CountExceptUntouchables >= 4;
        internal static bool MortalStrike(IPlayable source) => LowHealth.Eval(source.Controller.Hero);
        internal static bool WeaponEquipped(IPlayable source) => SelfCondition.IsAnyWeaponEquiped.Eval(source.Controller.Hero);
        internal static bool InShadowform(IPlayable source) => ShadowformTwo.Eval(source) || ShadowformVoid.Eval(source);
        internal static bool HeroDamagedThisTurn(IPlayable source) => SelfCondition.IsMyHeroDamagedThisTurn.Eval(source);
        internal static bool FullManaCrystals(IPlayable source) => SelfCondition.IsManaCrystalFull.Eval(source);
        internal static bool NoDuplicatesInDeck(IPlayable source) => SelfCondition.IsNoDupeInDeck.Eval(source);
        internal static bool EmptyDeck(IPlayable source) => SelfCondition.IsDeckEmpty.Eval(source);
        // "If you're holding a card from another class" (Underbelly Fence) and "any non-Rogue class cards" (Ethereal Peddler):
        // the same helper their Battlecries read (CardClassRules.HoldsAnotherClassCard). remix 8.17: they never glowed.
        internal static bool HoldingAnotherClass(IPlayable source) => SelfCondition.HoldingAnotherClassCard.Eval(source);
        internal static bool HoldingNonRogue(IPlayable source) =>
            Actions.CardClassRules.HoldsAnotherClassCard(source.Controller, CardClass.ROGUE, source);

        // A legacy power gated on its source (ConditionTask on SOURCE first, as ComplexTask.Conditional builds it) glows in hand when
        // that gate would pass. Mapped by condition, never by card, to the predicate that reads the same thing while the card is still
        // in hand: IsDragonInHand and IsHandEmpty would count the card itself, so they map to HoldingDragon and EmptyHand.
        // remix.8.10: the "If you control a Secret" battlecries (Avian Watcher, Masked Contender, Sunreaver Spy...) never glowed.
        // A condition missing here (a target check, a board-space check, a dynamic SelfCondition) gives no glow.
        internal static System.Func<IPlayable, bool> GateGlow(Card card)
        {
            if (!(card.Power?.PowerTask is StateTaskList chain) || !(chain.FirstTask is ConditionTask gate)
                || gate.RelaConditions.Length != 0 || gate.SelfConditions.Length != 1) return null;
            // A gate on a hero ("if you have 15 or less Health": Hooked Reaver, Mortal Coil-like and the like) reads the hero, not the card, so it
            // is the same in hand: any single hero condition glows when it would pass (remix 8.23: Hooked Reaver never glowed).
            // IsNotBoardFull is a board-space check (Dirty Rat), a play requirement and not a powered-up condition.
            if ((gate.Type == EntityType.HERO || gate.Type == EntityType.OP_HERO) && !ReferenceEquals(gate.SelfConditions[0], SelfCondition.IsNotBoardFull))
                return HeroGate;
            if (gate.Type != EntityType.SOURCE) return null;
            var condition = gate.SelfConditions[0];
            if (ReferenceEquals(condition, SelfCondition.IsControllingSecret)) return Actions.SecretRules.ControlsSecret;
            if (ReferenceEquals(condition, SelfCondition.IsDragonInHand)) return HoldingDragon;
            if (ReferenceEquals(condition, SelfCondition.IsHandEmpty)) return EmptyHand;
            if (ReferenceEquals(condition, SelfCondition.IsWeaponEquiped)) return WeaponEquipped;
            if (ReferenceEquals(condition, SelfCondition.IsMyHeroDamagedThisTurn)) return HeroDamagedThisTurn;
            if (ReferenceEquals(condition, SelfCondition.IsManaCrystalFull)) return FullManaCrystals;
            if (ReferenceEquals(condition, SelfCondition.IsNoDupeInDeck)) return NoDuplicatesInDeck;
            if (ReferenceEquals(condition, SelfCondition.IsDeckEmpty)) return EmptyDeck;
            if (ReferenceEquals(condition, SelfCondition.HoldingAnotherClassCard)) return HoldingAnotherClass;
            // "If your deck has no 2-Cost cards" (Prince Keleseth), "only even-Cost cards" (Genn's cards), "no minions": the gate itself.
            if (condition.ReadsDeck) return SourceGate;
            return null;
        }

        internal static bool SourceGate(IPlayable source) =>
            source.Card.Power?.PowerTask is StateTaskList chain && chain.FirstTask is ConditionTask gate && gate.SelfConditions[0].Eval(source);

        internal static bool HeroGate(IPlayable source)
        {
            if (!(source.Card.Power?.PowerTask is StateTaskList chain) || !(chain.FirstTask is ConditionTask gate)
                || gate.SelfConditions.Length != 1 || gate.RelaConditions.Length != 0) return false;
            var hero = gate.Type == EntityType.OP_HERO ? source.Controller.Opponent.Hero : gate.Type == EntityType.HERO ? source.Controller.Hero : null;
            return hero != null && gate.SelfConditions[0].Eval(hero);
        }

        internal static void Apply(Dictionary<string, Card> cards)
        {
            cards["CORE_KAR_062"].PoweredUpWhen(HoldingDragon);
            cards["CORE_LOE_039"].PoweredUpWhen(AnotherMech);
            cards["CORE_TRL_111"].PoweredUpWhen(ControlsBeast);
            cards["TRL_111"].PoweredUpWhen(ControlsBeast);
            cards["CORE_BRM_013"].PoweredUpWhen(EmptyHand);
            cards["EX1_085"].PoweredUpWhen(FourEnemyMinions);
            cards["EX1_408"].PoweredUpWhen(MortalStrike);
            cards["EX1_409"].PoweredUpWhen(WeaponEquipped);
            cards["EX1_625"].PoweredUpWhen(InShadowform);
            cards["KAR_070"].PoweredUpWhen(HoldingNonRogue);
            // #366: the Beast-conditional classic cards share the Headhunter's Hatchet glow predicate, so the hand cue
            // tracks a friendly Beast entering and leaving the board while their powers answer the same condition.
            cards["EX1_539"].PoweredUpWhen(ControlsBeast);   // Kill Command: 5 damage instead of 3
            cards["GVG_080"].PoweredUpWhen(ControlsBeast);   // Druid of the Fang: transforms with a Beast
            cards["AT_010"].PoweredUpWhen(ControlsBeast);    // Ram Wrangler: summons a random Beast with a Beast
            cards["LOE_073"].PoweredUpWhen(ControlsBeast);   // Fossilized Devilsaur: gains Taunt with a Beast
            foreach (var card in cards.Values.OrderBy(card => card.Id, System.StringComparer.Ordinal))
                if (!PoweredUp.HasCondition(card) && GateGlow(card) is System.Func<IPlayable, bool> glow) card.PoweredUpWhen(glow);
        }
    }
}
