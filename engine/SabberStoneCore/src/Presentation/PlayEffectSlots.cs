using System;

namespace SabberStoneCore.Presentation
{
    // Which play effect slot of the source card a POWER block names (remix 8.17).
    // The client picks a POWER block's FX with PowerSpellController.GetOrCreateEffect: SubOption -1 and EffectIndex 0 is the
    // CardDef's m_PlayEffectDef, EffectIndex n is m_AdditionalPlayEffectDefs[n - 1]. Some cards keep their only effect spell in
    // the first additional slot and leave slot 0 to the play sounds. Every Death Knight hero does (client 37.0.0.254477 CardDefs,
    // read-only: ICC_481 Thrall's DKThrall_Battlecry_FX, ICC_828, ICC_833, ICC_827, ICC_830, ICC_831 and their CORE_ copies,
    // 28 cards in all). The engine names slot 0 for every POWER block, so Thrall, Deathseer's transform swapped the art with no
    // FX. The client's CardDefs are not in this repository: the plugin answers ClientSlots from the running client, and anywhere
    // else (tests, the simulator) nothing changes.
    public static class PlayEffectSlots
    {
        // A slot past every additional effect: nothing plays. A remix companion or reinforcement borrows its card's id, not its effect (CompanionFx).
        public const int None = 99;

        // cardId -> (slot 0 has a spell, the first additional slot has a spell), or null when unknown.
        public static Func<string, (bool Primary, bool Additional)?> ClientSlots;

        public static int PowerEffectIndex(int effectIndex, int subOption, bool primarySpell, bool additionalSpell)
            => effectIndex == 0 && subOption < 0 && !primarySpell && additionalSpell ? 1 : effectIndex;

        public static int PowerEffectIndex(string cardId, int effectIndex, int subOption)
        {
            if (CardSets.Client.Adventures.DungeonRun.RemixCompanions.IsOne(cardId) || CardSets.Client.Adventures.DungeonRun.RemixReinforcements.IsOne(cardId)) return None;
            if (effectIndex != 0 || subOption >= 0 || string.IsNullOrEmpty(cardId) || ClientSlots == null) return effectIndex;
            (bool Primary, bool Additional)? slots;
            try { slots = ClientSlots(cardId); } catch (Exception) { return effectIndex; }
            return slots.HasValue ? PowerEffectIndex(effectIndex, subOption, slots.Value.Primary, slots.Value.Additional) : effectIndex;
        }
    }
}
