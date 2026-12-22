using System;
using SabberStoneCore.Model;

namespace SabberStoneCore.CardSets.Client
{
    /// <summary>
    /// Wild cards scripted for content outside the Standard metas, such as Dungeon Run loot. They register as effect modules
    /// only: unlike <see cref="StandardCardAttribute"/> cards they are not recorded in <see cref="StandardSets"/>, so they stay
    /// out of the Standard stress decks and the AI's card frequency tables, which model what Standard opponents hold.
    /// </summary>
    internal static class WildModules
    {
        // The ids the modules registered, for proofs that walk every one of them.
        internal static readonly System.Collections.Generic.List<string> Registered = new();

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var forward = register;
            register = (dbf, id, configure) => { Registered.Add(id); forward(dbf, id, configure); };
            register(Sets.ZephrysTheGreat.DbfId, "ULD_003", Sets.ZephrysTheGreat.Configure);
            // Remix: Saviors of Uldum and Descent of Dragons (Sets/ULDUM, Sets/DRAGONS).
            Sets.RemixUldumNeutrals.Apply(register);
            Sets.RemixUldumClassesA.Apply(register);
            Sets.RemixUldumClassesB.Apply(register);
            Sets.RemixGreatDarkDraenei.Apply(register);
            Sets.RemixGalakrond.Apply(register);
            Sets.RemixSidequests.Apply(register);
            Sets.RemixPerilsThird.Apply(register);
            Sets.RemixWhizbangThird.Apply(register);
            Sets.RemixGreatDarkThird.Apply(register);
            Sets.RemixOddsAndEnds.Apply(register);
            Sets.RemixMisadventures.Apply(register);
            Sets.RemixWorkshopDeeds.Apply(register);
            Sets.RemixFifthOdds.Apply(register);
            Sets.RemixSixthOdds.Apply(register);
            Sets.RemixSeventhOdds.Apply(register);
            Sets.RemixEighthOdds.Apply(register);
            Sets.RemixNinthOdds.Apply(register);
            Sets.RemixAlteracHeroes.Apply(register);
            Sets.RemixFourthOdds.Apply(register);
            Sets.RemixRuleBenders.Apply(register);
            Sets.RemixSleepers.Apply(register);
            Sets.RemixThirdOdds.Apply(register);
            Sets.RemixSecondOdds.Apply(register);
            Sets.RemixOddDeeds.Apply(register);
            Sets.RemixHookDeeds.Apply(register);
            Sets.RemixEncoreDeeds.Apply(register);
            Sets.RemixFinalDeeds.Apply(register);
            Sets.RemixNewerDeeds.Apply(register);
            Sets.RemixElderDeeds.Apply(register);
            Sets.RemixSunkenDeeds.Apply(register);
            Sets.RemixStormwindDeeds.Apply(register);
            Sets.RemixFestivalDeeds.Apply(register);
            Sets.RemixLichDeeds.Apply(register);
            Sets.RemixNathriaDeeds.Apply(register);
            Sets.RemixLeftovers.Apply(register);
            Sets.RemixStarcraftDeeds.Apply(register);
            Sets.RemixPerilsDeeds.Apply(register);
            Sets.RemixCounters.Apply(register);
            Sets.RemixStarships.Apply(register);
            Sets.RemixQuestlines.Apply(register);
            Sets.RemixTourists.Apply(register);
            Sets.RemixSizes.Apply(register);
            Sets.RemixForge.Apply(register);
            Sets.RemixTitanCards.Apply(register);
            Sets.RemixDragonsLeft.Apply(register);
            Sets.RemixTrailMix.Apply(register);
            Sets.RemixDragonsNeutrals.Apply(register);
            Sets.RemixDragonsClasses.Apply(register);
            Sets.RemixUldumQuests.Apply(register);
            // Demon Hunter and Death Knight Wild cards, from upstream (#518, #545).
            Sets.Wild.WildDemonHunterCards.Apply(register);
            Sets.Wild.WildDeathKnightCards.Apply(register);
            Sets.Wild.BlackTemple.BtDemonHunterCards.Apply((dbf, id, configure) => register(dbf, id, card => {
                card.Implemented = true;
                card.ExcludeFromLegacyRandomPools = true;
                configure?.Invoke(card);
            }));
            Sets.RemixAshes.Apply(register);
            Sets.RemixScholomance.Apply(register);
            Sets.RemixStormwind.Apply(register);
            Sets.RemixAlterac.Apply(register);
            Sets.RemixSunken.Apply(register);
            Sets.RemixNathria.Apply(register);
            Sets.RemixLichKing.Apply(register);
            Sets.RemixFestival.Apply(register);
            Sets.RemixTitans.Apply(register);
            Sets.RemixBadlands.Apply(register);
            Sets.RemixWhizbang.Apply(register);
            Sets.RemixPerils.Apply(register);
            Sets.RemixRest.Apply(register);
            Sets.RemixGreatDark.Apply(register);
            Sets.RemixAwakening.Apply(register);
            Sets.RemixBarrens.Apply(register);
            Sets.RemixDarkmoon.Apply(register);
        }
    }
}
