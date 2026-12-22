using System.Collections.Generic;

// What makes a match other than an ordinary ladder or casual one: a run mode's boss fight (Dungeon Run first), or a debug
// scenario's npcHero / npcDeck / missionId. Every field left at its default keeps the ordinary match. NativeMatch builds the
// game from it; the setup fields (Health, mana, Coin, loadout) reach the engine in ENGINE_SOURCE builds only.
public sealed class EncounterSpec
{
    // The player's side. Null hero or deck keeps the player's own deck; a run passes its run deck (any size, no deck rules).
    public string PlayerHero;
    // Cosmetic only: the hero skin the player's side shows instead of the favourite skin (a run's random skin,
    // RunHeroSkins). Used when HeroSkinData lists it as a skin of PlayerHero; the engine still plays PlayerHero.
    public string PlayerHeroSkin;
    // Cosmetic only: the player's card back and Coin skin (a run's random ones, RunCosmeticRolls); 0 keeps the player's own.
    public int PlayerCardBack, PlayerCoin;
    public IReadOnlyList<string> PlayerDeck;
    // A run's card affixes, per copy (remix 8.15): PlayerCopyAffixes[i] are the extra keywords PlayerDeck[i] plays with (null
    // or empty: none), and PlayerCopyGolden[i] says it is the golden copy of a triple merge (its affixes in their "+" version).
    // RunAffixCards.Deck. Null: no affixes, no golden copies.
    public IReadOnlyList<IReadOnlyList<string>> PlayerCopyAffixes;
    public IReadOnlyList<bool> PlayerCopyGolden;
    public int PlayerStartingHealth;
    public IReadOnlyList<string> PlayerLoadout;
    // Cards the player gets in hand after the mulligans (a run boss's rule).
    public IReadOnlyList<string> PlayerHand;
    // Minions the player has in play from the start (e.g. Darius Crowley's Cannon).
    public IReadOnlyList<string> PlayerBoard;
    // Bosses the player's run has defeated before this fight (its run-scaled treasures).
    public int PlayerBossesDefeated;
    // remix.8: the run's hero power in place of the hero's own (null keeps it); what persistent affixes grew (card id -> affix
    // -> count). RunAffixCards.Deck.
    public string PlayerHeroPower;
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> PlayerGrowth;
    // Presentation only (remix.8; per copy since 8.15): PlayerCopyTiers[i] is the highest affix tier with a look of its own
    // ("legendary", "mythic") of PlayerDeck[i], null for none, for the card's Signature or Diamond look where the client has one
    // (RunRemixScreen.AffixPremium).
    public IReadOnlyList<string> PlayerCopyTiers;
    // Player bonuses the match applies: Attack and Health golden copies get on top of their double stats; after the mulligans,
    // how much less the most expensive card of the opening hand costs (GameConfig.Player1OpeningHandDiscount); the Hero Power
    // costs this much less (Player1HeroPowerDiscount); this many mana crystals more (Player1ExtraStartingMana); the hero stays at
    // 1 Health the first time it would die (Player1DeathGuard); the deck's Battlecry and Deathrattle affixes play their "+"
    // version (RunAffixes.EchoAffixes). 0 / false: none. remix 8.37: the relic sets that gave them are gone; a run sets only
    // PlayerHeroPowerDiscount now (the camp's discount, RunRemixState.HeroPowerDiscount).
    public int PlayerGoldenBonus, PlayerOpeningDiscount;
    public int PlayerHeroPowerDiscount, PlayerExtraMana;
    public bool PlayerDeathGuard, PlayerEchoAffixes;

    // The NPC's side: a boss hero (its own Hero Power comes with it) and deck replace the ladder opponent's.
    public string NpcHero;
    public IReadOnlyList<string> NpcDeck;
    // The boss has no deck at all (Dungeon Run's Treasure Vault): an empty NpcDeck then replaces the opponent's deck.
    public bool NpcHasNoDeck;
    public string NpcName;
    // Minions the NPC has in play from the start (a run boss's starting board).
    public IReadOnlyList<string> NpcBoard;
    // Cards the NPC gets in hand after the mulligans (remix 8.19: a run boss's extra cards, taken out of its deck); they play
    // with NpcAffixes and NpcGolden as its deck does (RunAffixCards.NpcCards).
    public IReadOnlyList<string> NpcHand;
    // Weapon equipped on the NPC hero at start of game (e.g. Captain Shivers' Kingsbane).
    public string NpcStartingWeapon;
    public int NpcStartingHealth, NpcStartingMana;
    // remix 8.23 ("bossPower" manaSpread, refill): mana crystals that arrive later, one at the start of each of the NPC's own turns
    // from the 3rd on (GameConfig.Player2ManaLater); and the refill: with NpcRefillHand cards or fewer after its draw it draws
    // NpcRefillCards more (GameConfig.Player2RefillHand/Cards). 0: off.
    public int NpcManaLater, NpcRefillHand, NpcRefillCards;
    // remix 9.13: the side may get a chrono this fight (GameConfig.Player1Chronos, Player2Chronos).
    public bool PlayerChronos, NpcChronos;
    // remix 9.14: the side's companion as "dragon-2" (GameConfig.Player1Companion, Player2Companion); null: none.
    public string PlayerCompanion, NpcCompanion;
    // remix 9.17: the side's reinforcement as "jaina" (GameConfig.Player1Reinforcement, Player2Reinforcement); null: none.
    public string PlayerReinforcement, NpcReinforcement;
    // remix 8.37: the NPC's first NpcManaBehind turns add it no mana crystal: it plays that much mana behind (GameConfig.Player2ManaBehind).
    public int NpcManaBehind;
    // remix 8.23: the affixes of the cards in NpcHand where they differ from NpcAffixes (a hand card never holds a cost-lowering
    // affix); card id -> affixes. Null: the hand plays with NpcAffixes (RunAffixCards.NpcCards).
    public IReadOnlyDictionary<string, IReadOnlyList<string>> NpcHandAffixes;
    public bool NpcCoin = true;
    // remix.8: the boss's relics (passive treasures in its loadout) and deck affixes (card id -> affixes).
    public IReadOnlyList<string> NpcLoadout;
    public IReadOnlyDictionary<string, IReadOnlyList<string>> NpcAffixes;
    // remix 8.16: the boss's golden copies (card id -> count; the first copies of the id), with the player's golden rules.
    public IReadOnlyDictionary<string, int> NpcGolden;
    // remix.8: the run's anomaly (SabberStoneCore RunAnomalies.Apply), one rule for both players; null: none.
    public string Anomaly;
    // Random effects and Discover never generate an Assemble card (the engine's GameConfig.WithholdAssembleGeneration): the
    // client cannot show its decision yet. A run's fights set it.
    public bool WithholdAssemble;
    // remix 8.19, the sanctuary's blessing: the player's first minion played gets Divine Shield (GameConfig.Player1FirstMinionShield).
    public bool PlayerFirstMinionShield;

    // 1: the player goes first, 2: the NPC; null keeps the match's own seat rule.
    public int? FirstPlayer;

    // The client's mission (scenario) id: the client then runs that mission's own game entity (Dungeon Run: 2663, the boss's
    // portrait, voice lines and music). Board: the board the mission is played on; 0 keeps the player's cosmetic.
    // NpcCardBack: the boss's card back id (Dungeon Run: 119 Candle King); 0 keeps the default.
    public int MissionId, BoardId, NpcCardBack;

    public bool ReplacesPlayerDeck => PlayerDeck != null && PlayerDeck.Count > 0;
    public bool ReplacesNpcDeck => NpcDeck != null && (NpcDeck.Count > 0 || NpcHasNoDeck);
    public bool IsMission => MissionId != 0;
}
