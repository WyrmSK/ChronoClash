using System.Linq;

// A run's next boss fight as the match to build: the player's run deck and hero at the run's Health with its passive
// treasures, the boss with its own hero and deck on the run mode's mission and board, under the mode's fight rules.
public static class RunEncounterSpec
{
    // heroHealth: a hero card's Health, for an Ascension level's boss Health when the boss keeps its hero's (remix.8).
    public static EncounterSpec ToSpec(this RunEncounter encounter, RunDefinition definition, System.Func<string, int> heroHealth = null) => new EncounterSpec {
        PlayerHero = encounter.Hero,
        PlayerDeck = encounter.Deck.ToList(),
        PlayerCopyAffixes = encounter.DeckAffixes == null || encounter.DeckAffixes.All(a => a == null || a.Count == 0) ? null : encounter.DeckAffixes,
        PlayerCopyGolden = encounter.DeckGolden == null || !encounter.DeckGolden.Contains(true) ? null : encounter.DeckGolden,
        PlayerStartingHealth = encounter.PlayerHealth,
        PlayerBossesDefeated = encounter.Round - 1,
        PlayerLoadout = encounter.Passives.Count == 0 ? null : encounter.Passives.ToList(),
        PlayerBoard = encounter.PlayerBoard.Count == 0 ? null : encounter.PlayerBoard.ToList(),
        PlayerHand = RunBlessings.Hand(encounter.Boss.PlayerHand, encounter.Blessing),
        PlayerFirstMinionShield = encounter.Blessing == RunBlessings.Shield,
        NpcHero = encounter.Boss.Hero,
        NpcDeck = (encounter.BossDeck ?? encounter.Boss.Deck).ToList(),
        NpcHasNoDeck = encounter.Boss.Deck.Count == 0,
        NpcBoard = encounter.Boss.Board.Count == 0 ? null : encounter.Boss.Board.ToList(),
        // An Ascension level's percent and an enhanced boss's (RunEncounter.BossHealthBonus) on the boss's own Health.
        NpcStartingHealth = (encounter.Modifiers == null || encounter.Modifiers.BossHealthPercent == 0) && encounter.BossHealthBonus == 0 ? encounter.Boss.Health
            : (encounter.Modifiers ?? new RunAscensionModifiers()).BossHealth(encounter.Boss.Health > 0 ? encounter.Boss.Health : heroHealth?.Invoke(encounter.Boss.Hero) ?? 0,
                encounter.Round, encounter.BossHealthBonus),
        NpcStartingWeapon = encounter.Boss.StartingWeapon,
        NpcStartingMana = encounter.BossStartingMana,
        NpcManaLater = encounter.BossManaLater, NpcManaBehind = encounter.BossManaBehind, NpcRefillHand = encounter.BossRefillHand, NpcRefillCards = encounter.BossRefillCards,
        NpcHandAffixes = encounter.BossHandAffixes,
        PlayerChronos = encounter.PlayerChronos, NpcChronos = encounter.BossChronos,
        PlayerCompanion = encounter.PlayerCompanion, NpcCompanion = encounter.BossCompanion,
        PlayerReinforcement = encounter.PlayerReinforcement, NpcReinforcement = encounter.BossReinforcement,
        NpcCoin = definition.BossCoin,
        FirstPlayer = definition.PlayerFirst ? 1 : (int?)null,
        MissionId = definition.Client.Scenario,
        BoardId = definition.Client.Board,
        NpcCardBack = definition.Client.BossCardBack,
        PlayerHeroPower = encounter.HeroPower,
        PlayerGrowth = encounter.Growth,
        // remix 8.37: the camp's Hero Power discounts.
        PlayerHeroPowerDiscount = encounter.HeroPowerDiscount,
        // Its relics, then the run's passive treasures it holds (remix 8.19): one loadout, shown and played the same way.
        NpcLoadout = Loadout(encounter),
        NpcHand = encounter.BossHand == null || encounter.BossHand.Count == 0 ? null : encounter.BossHand.ToList(),
        NpcAffixes = encounter.BossAffixes,
        NpcGolden = encounter.BossGolden,
        Anomaly = encounter.Anomaly,
        // A run keeps the Assemble cards out of its offers (RunAdmission.WithheldCards); its fights do not generate them either.
        WithholdAssemble = true,
    };

    private static System.Collections.Generic.IReadOnlyList<string> Loadout(RunEncounter encounter)
    {
        var loadout = (encounter.BossRelics ?? new string[0]).Concat(encounter.BossTreasures ?? new string[0]).Distinct().ToList();
        return loadout.Count == 0 ? null : loadout;
    }

    public static EncounterSpec ToBonusSpec(this RunBonusChallenge bonus, RunDefinition definition) => new EncounterSpec {
        PlayerHero = bonus.Hero,
        PlayerDeck = bonus.PlayerDeck.ToList(),
        PlayerStartingHealth = bonus.PlayerStartingHealth,
        PlayerBoard = bonus.PlayerBoard.Count == 0 ? null : bonus.PlayerBoard.ToList(),
        PlayerHand = bonus.PlayerHand.Count == 0 ? null : bonus.PlayerHand.ToList(),
        NpcHero = bonus.BossHero,
        NpcDeck = bonus.BossDeck.ToList(),
        NpcHasNoDeck = bonus.BossDeck.Count == 0,
        NpcStartingHealth = bonus.BossHealth,
        NpcStartingMana = bonus.BossStartingMana,
        NpcBoard = bonus.BossBoard.Count == 0 ? null : bonus.BossBoard.ToList(),
        NpcStartingWeapon = bonus.BossWeapon,
        NpcCoin = bonus.BossCoin,
        FirstPlayer = bonus.PlayerFirst ? 1 : (int?)null,
        MissionId = bonus.Scenario,
        BoardId = bonus.Board > 0 ? bonus.Board : definition.Client.Board,
        NpcCardBack = bonus.BossCardBack > 0 ? bonus.BossCardBack : definition.Client.BossCardBack,
    };
}
