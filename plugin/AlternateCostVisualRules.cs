// The client's alternate-cost visual (Health, Armor, Corpses... in place of the mana gem) and its bookkeeping. Client-free.
// Actor.ActivateAlternateCost births the visual only when the card's CARD_ALTERNATE_COST or ZONE differs from
// m_lastCardAlternateCostType/Zone, the visual it believes is showing. Actor.DeactivateAllSpells turns that visual off
// with every other spell, and resets its own m_lastDivineShieldEmpowered, but leaves the alternate-cost pair as it was.
// A cast spell enters the null zone (ZonePlay takes no spells), and Card.DoNullZoneVisuals calls DeactivateAllSpells. A
// spell that comes back to hand on the same actor (Call the Threshfleet!, TLC_241t, from Ido of the Threshfleet) is then
// activated with the same type and zone as the stale pair: no birth, and the card shows the mana gem while the engine
// still charges Health. remix.8.3.1, Elixir of Vile (DALA_748): the second Call the Threshfleet! "went back to mana".
// After DeactivateAllSpells the pair must read as a fresh actor's: MANA (no visual) in INVALID zone.
internal static class AlternateCostVisualRules
{
    // TAG_CARD_ALTERNATE_COST.MANA and TAG_ZONE.INVALID, a fresh actor's values.
    internal const int Mana = 0, NoZone = 0;

    // Actor.ActivateAlternateCost: a new visual is born only when the pair changes.
    internal static bool Births(int lastType, int lastZone, int type, int zone) => lastType != type || lastZone != zone;
}
