using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Loader;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Model.RandomPools;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static AdventureTreasuresProof;
using static Core2026Proof;

// Duels' passive treasures, first batch (remix/treasures/passives-inventory.md, "Duels"): the client's PVPDR cards, which
// the facts file has no row for, defined in code by RemixCodeCards. Each resolves as Start of Game from the loadout, keeps
// working after a snapshot, and changes only what the treasure says. The code cards carry only the tags the remix chooses
// and never enter a random pool.
internal static class DuelsPassivesProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "duels passives: " + message);

    private static readonly string[] Passives = {
        "PVPDR_SCH_Passive11", "PVPDR_SCH_Passive39", "PVPDR_SCH_Passive23", "PVPDR_SCH_Passive14", "PVPDR_AV_Passive04",
        "PVPDR_AV_Passive23", "PVPDR_AV_Passive30", "PVPDR_SW_Passive_03", "PVPDR_SW_Passive_04", "PVPDR_BAR_Passive11",
        "PVPDR_BAR_Passive06", "PVPDR_REV_Passive2", "PVPDR_SCH_Passive19", "PVPDR_TSC_Passive5" };

    private static readonly string[] Second = {
        "PVPDR_SCH_Passive17", "PVPDR_SCH_Passive10", "PVPDR_SCH_Passive07", "PVPDR_SCH_Passive09", "PVPDR_SW_Passive20", "PVPDR_DMF_Passive02",
        "PVPDR_AV_Passive03", "PVPDR_AV_Passive27", "PVPDR_AV_Passive34", "PVPDR_AV_Passive37", "PVPDR_SCH_Passive05", "PVPDR_SCH_Passive08",
        "PVPDR_SCH_Passive12", "PVPDR_SCH_Passive18", "PVPDR_SCH_Passive20", "PVPDR_SCH_Passive21", "PVPDR_SCH_Passive32", "PVPDR_SCH_Passive34",
        "PVPDR_SCH_Passive36", "PVPDR_BAR_Passive01", "PVPDR_BAR_Passive02", "PVPDR_BAR_Passive03", "PVPDR_BAR_Passive05", "PVPDR_BAR_Passive09",
        "PVPDR_SW_Passive21", "PVPDR_SW_Passive_02", "PVPDR_DMF_Passive01", "PVPDR_TSC_Passive2", "PVPDR_TSC_Passive4", "PVPDR_AV_Passive19",
        "PVPDR_AV_Passive13", "PVPDR_AV_Passive16", "PVPDR_AV_Passive20", "PVPDR_BAR_Passive14", "PVPDR_BAR_Passive15", "PVPDR_BAR_Passive16",
        "PVPDR_BAR_Passive17", "PVPDR_BAR_Passive18", "PVPDR_BAR_Passive19", "PVPDR_BAR_Passive22", "PVPDR_BAR_Passive23", "PVPDR_BAR_Passive24",
        "PVPDR_BAR_Passive25", "PVPDR_BAR_Passive27" };

    private static void NextOwnTurn(Game game) { End(game); End(game); }

    private static Minion Minion(Game game, string id) => (Minion)Play(game, game.Player1, id);

    [GroupProof("duels-passives")]
    internal static void Run()
    {
        CodeCards();
        NeverInRandomPools();
        Effects();
        Console.WriteLine("PASS duels passives: 14 code-defined PVPDR treasures, their effects and snapshots, outside every random pool");
    }

    // Each code card: in the reserved range, found by id and by number, only the chosen tags, scripted, not collectible.
    private static void CodeCards()
    {
        Check(Passives.Concat(Second).All(RemixCodeCards.IsCodeCard) && Passives.Length == 14 && Second.Length == 44, "the 58 passives are code cards");
        Check(RemixCodeCards.Ids.Count == RemixCodeCards.Ids.Distinct().Count(), "no id twice");
        foreach (string id in RemixCodeCards.Ids)
        {
            Card card = Cards.FromId(id);
            Check(card != null && card.AssetId == RemixCodeCards.AssetId(id) && RemixCodeCards.IsCodeAssetId(card.AssetId), id + ": its reserved number");
            Check(Cards.FromAssetId(card.AssetId) == card, id + ": found by number");
            Check(card.Implemented && !card.Collectible && card.ExcludeFromLegacyRandomPools, id + ": scripted, not collectible, out of legacy pools");
            Check(card.Cost == 0 && card.Class == CardClass.NEUTRAL && string.IsNullOrEmpty(card.Text), id + ": cost 0, neutral, no text");
            Check(card.Type == (Passives.Contains(id) || Second.Contains(id) || RemixTreasures.RelicIds857.Contains(id) || RemixTreasures.RelicIds888.Contains(id) || RemixTreasures.RelicIds899.Contains(id) || RemixTreasures.RelicIds902.Contains(id) ? CardType.SPELL : CardType.ENCHANTMENT),
                id + ": the chosen type");
        }
        Check(Cards.All.Count(c => RemixCodeCards.IsCodeAssetId(c.AssetId)) == RemixCodeCards.Ids.Count, "no other card in the reserved range");
    }

    private static Game PoolGame(bool legacy, GenerationFormat format, CardClass hero)
    {
        var config = new GameConfig {
            RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true, Logging = false, History = true,
            FormatType = format == GenerationFormat.Standard ? FormatType.FT_STANDARD : FormatType.FT_WILD, PoolFormat = format,
            LegacyPoolReplay = legacy, Player1HeroClass = hero, Player2HeroClass = CardClass.WARRIOR,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_179"), 30).ToList(),
            Player1Loadout = new[] { "PVPDR_SCH_Passive23" } };
        var game = new Game(config);
        game.StartGame();
        return game;
    }

    // No list a random effect draws from holds a code card: the static format lists, the match pools in legacy and current
    // mode for Standard and Wild, the offline candidates, and RandomCardTask's lists (spells, the code passives' type).
    private static void NeverInRandomPools()
    {
        var code = new HashSet<string>(RemixCodeCards.Ids);
        void None(IEnumerable<Card> list, string where)
        {
            var hit = list.FirstOrDefault(c => code.Contains(c.Id));
            Check(hit == null, where + " holds " + hit?.Id);
        }
        None(Cards.AllStandard, "AllStandard");
        None(Cards.AllWild, "AllWild");
        foreach (var pair in Cards.Standard) None(pair.Value, "Standard " + pair.Key);
        foreach (var pair in Cards.Wild) None(pair.Value, "Wild " + pair.Key);
        foreach (FormatType f in new[] { FormatType.FT_STANDARD, FormatType.FT_WILD })
            foreach (var pair in Cards.CostMinionCards(f)) None(pair.Value, f + " cost " + pair.Key);
        None(Cards.HeroCards(), "HeroCards");

        CardClass[] classes = { CardClass.DRUID, CardClass.HUNTER, CardClass.MAGE, CardClass.PALADIN, CardClass.PRIEST,
            CardClass.ROGUE, CardClass.SHAMAN, CardClass.WARLOCK, CardClass.WARRIOR, CardClass.DEMONHUNTER };
        foreach (bool legacy in new[] { true, false })
        foreach (GenerationFormat format in new[] { GenerationFormat.Standard, GenerationFormat.Wild })
        {
            string mode = (legacy ? "legacy " : "current ") + format;
            Game game = PoolGame(legacy, format, CardClass.MAGE);
            Check(game.Player1.AppliedEnchantments?.Any(e => e.Card.Id == "PVPDR_SCH_Passive23e") == true, mode + ": the treasure is in play");
            foreach (PoolDestination destination in (PoolDestination[])Enum.GetValues(typeof(PoolDestination)))
            {
                var pool = Cards.RandomPool(game, destination);
                None(pool.All, mode + " " + destination + " All");
                foreach (CardClass c in classes)
                {
                    None(pool.ClassAndNeutral(c), mode + " ClassAndNeutral " + c);
                    if (legacy) continue; // the class-only accessors are new-mode only (legacy sites keep frozen lists)
                    None(pool.ClassOnly(c), mode + " ClassOnly " + c);
                    None(pool.NonClass(c), mode + " NonClass " + c);
                    None(pool.Secrets(c), mode + " Secrets " + c);
                }
            }
            if (!legacy) foreach (CardClass c in classes) // offline candidates exist only outside legacy replay
            {
                None(OfflineCardPools.Candidates(game, c, new OfflinePoolFilter(PoolScope.Wild), 0), mode + " candidates " + c);
                None(OfflineCardPools.Candidates(game, c, OfflinePoolFilter.Discover(), 0), mode + " discover " + c);
            }
            IEntity source = game.Player1.Hero;
            None(RandomCardTask.GetCardList(source), mode + " any card");
            None(RandomCardTask.GetCardList(source, CardType.SPELL), mode + " spells");
            None(RandomCardTask.GetCardList(source, CardType.SPELL, CardClass.NEUTRAL), mode + " neutral spells");
            None(RandomCardTask.GetCardList(source, CardType.ENCHANTMENT), mode + " enchantments");
        }
    }

    private static void Effects()
    {
        // Rocket Backpacks: the first minion each turn has Rush, the second not; the next turn's first again.
        foreach (Game g in Both("PVPDR_SCH_Passive11"))
        {
            Minion first = Minion(g, "CS2_182"), second = Minion(g, "CS2_182");
            Check(first.IsRush && !second.IsRush, "Rocket Backpacks: the first minion only");
            NextOwnTurn(g);
            Check(Minion(g, "CS2_182").IsRush, "Rocket Backpacks: again next turn");
        }

        // The Floor is Lava: the first minion takes 1 damage and has +2 Attack; the second neither.
        foreach (Game g in Both("PVPDR_SCH_Passive39"))
        {
            Minion first = Minion(g, "CS2_182"), second = Minion(g, "CS2_182");
            Check(first.AttackDamage == 6 && first.Health == 4, "The Floor is Lava: 6/4 from a 4/5");
            Check(second.AttackDamage == 4 && second.Health == 5, "The Floor is Lava: the second untouched");
        }

        // Fireshaper: a spell deals 1 to a random enemy (here the hero, the only one), 2 with Spell Damage +1.
        foreach (Game g in Both("PVPDR_SCH_Passive23"))
        {
            int health = g.Player2.Hero.Health;
            Play(g, g.Player1, "CS2_027");
            Check(g.Player2.Hero.Health == health - 1, "Fireshaper: 1 damage");
            Summon(g.Player1, "CS2_142");
            Play(g, g.Player1, "CS2_027");
            Check(g.Player2.Hero.Health == health - 3, "Fireshaper: Spell Damage counts");
            Summon(g.Player1, "CS2_182");
            Check(g.Player2.Hero.Health == health - 3, "Fireshaper: a minion is not a spell");
        }
        // With Robe of the Magi (+3), a Spell Damage minion too: 1 + 3, then 1 + 3 + 1.
        foreach (Game g in Both("PVPDR_SCH_Passive23"))
        {
            SabberStoneCore.Actions.Generic.AddEnchantmentBlock(g, Cards.FromId("LOOTA_825e"), g.Player1.Hero, g.Player1);
            int health = g.Player2.Hero.Health;
            Play(g, g.Player1, "CS2_027");
            Check(g.Player2.Hero.Health == health - 4, "Fireshaper: Robe of the Magi counts");
            Summon(g.Player1, "CS2_142");
            Play(g, g.Player1, "CS2_027");
            Check(g.Player2.Hero.Health == health - 9, "Fireshaper: Robe of the Magi and a minion add up");
        }

        // Crystal Gem: one more (temporary) Mana Crystal on the first two turns, none on the third; the boss gets none.
        foreach (Game g in Both("PVPDR_SCH_Passive14"))
        {
            Check(g.Player1.RemainingMana == 2, "Crystal Gem: 2 on turn 1, " + g.Player1.RemainingMana);
            End(g);
            Check(g.Player2.RemainingMana == 1, "Crystal Gem: the boss has 1");
            End(g);
            Check(g.Player1.RemainingMana == 3, "Crystal Gem: 3 on turn 2, " + g.Player1.RemainingMana);
            NextOwnTurn(g);
            Check(g.Player1.RemainingMana == 3, "Crystal Gem: 3 on turn 3, " + g.Player1.RemainingMana);
        }

        // Shadowcasting 101: the first minion leaves a 1/1 copy costing (1) in hand; the second nothing.
        foreach (Game g in Both("PVPDR_AV_Passive04"))
        {
            int hand = g.Player1.HandZone.Count;
            Minion(g, "CS2_182");
            Check(g.Player1.HandZone.Count == hand + 1, "Shadowcasting 101: a copy");
            var copy = (Minion)g.Player1.HandZone[g.Player1.HandZone.Count - 1];
            Check(copy.Card.Id == "CS2_182" && copy.Cost == 1 && copy.AttackDamage == 1 && copy.Health == 1, "Shadowcasting 101: 1/1 costing (1)");
            Minion(g, "CS2_120");
            Check(g.Player1.HandZone.Count == hand + 1, "Shadowcasting 101: the second minion leaves none");
            PlayEntity(g, g.Player1, copy);
            Check(copy.Zone == g.Player1.BoardZone && copy.AttackDamage == 1 && copy.Health == 1, "Shadowcasting 101: played as a 1/1");
        }

        // Bronze Signet: a drawn minion comes with a copy; a drawn spell does not.
        foreach (Game g in Both("PVPDR_AV_Passive23"))
        {
            int hand = g.Player1.HandZone.Count;
            NextOwnTurn(g);
            Check(g.Player1.HandZone.Count == hand + 2 && g.Player1.HandZone.All(p => p.Card.Id == "CS2_182"), "Bronze Signet: the minion and a copy");
        }
        string[] spells = Enumerable.Repeat("CS2_027", 10).ToArray();
        foreach (Game g in new[] { Fight("PVPDR_AV_Passive23", spells), Reload(Fight("PVPDR_AV_Passive23", spells)) })
        {
            int hand = g.Player1.HandZone.Count;
            NextOwnTurn(g);
            Check(g.Player1.HandZone.Count == hand + 1, "Bronze Signet: a spell has no copy");
        }

        // Ring of Refreshment: a spell refreshes the used Hero Power.
        foreach (Game g in Both("PVPDR_AV_Passive30"))
        {
            Check(HeroPower(g, g.Player2.Hero) && !HeroPower(g, g.Player2.Hero), "Ring of Refreshment: once without a spell");
            Play(g, g.Player1, "CS2_027");
            Check(HeroPower(g, g.Player2.Hero), "Ring of Refreshment: again after a spell");
        }

        // Greedy Gains: minions cost (2) more and have +2/+2; a (9) minion keeps its cost, spells and the boss are untouched.
        foreach (Game g in Both("PVPDR_SW_Passive_03"))
        {
            Check(g.Player1.HandZone.All(p => p.Cost == 6), "Greedy Gains: Yetis cost (6)");
            Check(Added(g.Player1, "EX1_562").Cost == 9 && Added(g.Player1, "CS2_027").Cost == 1, "Greedy Gains: (9) stays, spells untouched");
            Minion yeti = Summon(g.Player1, "CS2_182"), croc = Summon(g.Player2, "CS2_120");
            Check(yeti.AttackDamage == 6 && yeti.Health == 7 && croc.AttackDamage == 2 && croc.Health == 3, "Greedy Gains: +2/+2, the player's only");
            Check(g.Player2.HandZone.All(p => p.Cost == p.Card.Cost), "Greedy Gains: the boss's hand untouched");
        }

        // Meek Mastery: Neutral minions have +1/+1 and cost (1) less, not below (2); class minions untouched.
        foreach (Game g in Both("PVPDR_SW_Passive_04"))
        {
            Check(g.Player1.HandZone.All(p => p.Cost == 3), "Meek Mastery: Yetis cost (3)");
            Check(Added(g.Player1, "CS2_120").Cost == 2 && Added(g.Player1, "CS2_033").Cost == 4, "Meek Mastery: (2) stays, class minions untouched");
            Minion yeti = Summon(g.Player1, "CS2_182"), elemental = Summon(g.Player1, "CS2_033");
            Check(yeti.AttackDamage == 5 && yeti.Health == 6 && elemental.AttackDamage == 3 && elemental.Health == 6, "Meek Mastery: +1/+1 for Neutral only");
        }

        // Special Delivery: the first Rush minion each turn (not the first minion) is copied with 1 Health; the second not.
        Check(Cards.FromId("GIL_113")[GameTag.RUSH] == 1, "Rabid Worgen has Rush");
        foreach (Game g in Both("PVPDR_BAR_Passive11"))
        {
            Minion(g, "CS2_182");
            Minion(g, "GIL_113");
            var worgens = g.Player1.BoardZone.Where(m => m.Card.Id == "GIL_113").ToList();
            Check(worgens.Count == 2 && worgens.Count(m => m.Health == 1) == 1 && worgens.Count(m => m.Health == 3) == 1, "Special Delivery: a 1-Health copy");
            Minion(g, "GIL_113");
            Check(g.Player1.BoardZone.Count(m => m.Card.Id == "GIL_113") == 3, "Special Delivery: the second Rush minion is not copied");
        }

        // Hold the Line: Taunt minions have +3 Attack on the opponent's turn only.
        foreach (Game g in Both("PVPDR_BAR_Passive06"))
        {
            Minion taunt = Summon(g.Player1, "CS2_179"), yeti = Summon(g.Player1, "CS2_182");
            Check(taunt.AttackDamage == 3, "Hold the Line: no bonus on the player's turn");
            End(g);
            Check(taunt.AttackDamage == 6 && yeti.AttackDamage == 4, "Hold the Line: +3 for Taunt on the boss's turn");
            End(g);
            Check(taunt.AttackDamage == 3, "Hold the Line: gone on the player's turn");
        }

        // Ring of Haste: the third minion played in a turn costs (1).
        foreach (Game g in Both("PVPDR_REV_Passive2"))
        {
            Minion(g, "CS2_182");
            Check(g.Player1.HandZone.All(p => p.Cost == 4), "Ring of Haste: the second minion costs as usual");
            Minion(g, "CS2_182");
            Check(g.Player1.HandZone.All(p => p.Cost == 1), "Ring of Haste: the third costs (1)");
            PlayEntity(g, g.Player1, g.Player1.HandZone[0]);
            Check(g.Player1.HandZone.All(p => p.Cost == 4), "Ring of Haste: the fourth as usual");
            NextOwnTurn(g);
            Check(g.Player1.HandZone.All(p => p.Cost == 4), "Ring of Haste: a new turn counts again");
        }

        // Cannibalism: a friendly minion's death gives its neighbours +1 Attack; an enemy's does nothing.
        foreach (Game g in Both("PVPDR_SCH_Passive19"))
        {
            Minion left = Summon(g.Player1, "CS2_182"), middle = Summon(g.Player1, "CS2_182"), right = Summon(g.Player1, "CS2_182"),
                far = Summon(g.Player1, "CS2_182");
            Kill(g, Summon(g.Player2, "CS2_120"));
            Check(g.Player1.BoardZone.All(m => m.AttackDamage == 4), "Cannibalism: an enemy death gives nothing");
            Kill(g, middle);
            Check(left.AttackDamage == 5 && right.AttackDamage == 5 && far.AttackDamage == 4, "Cannibalism: the two neighbours +1");

            // Two neighbours dying together: each gives its living neighbour +1, as placed when they died.
            Minion played = Minion(g, "CS2_182"); // played left-most: played, left, right, far (a played minion counts as well)
            Check(played.ZonePosition == 0, "Cannibalism: played left-most");
            left.ToBeDestroyed = true; far.ToBeDestroyed = true;
            g.DeathProcessingAndAuraUpdate();
            Check(played.AttackDamage == 5 && right.AttackDamage == 7, "Cannibalism: simultaneous deaths, " + played.AttackDamage + "/" + right.AttackDamage);
        }

        // Cookie's Ladle: the first Murloc each turn draws a Murloc from the deck; the second draws nothing.
        string[] mixed = { "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_182", "CS2_168", "CS2_168", "CS2_168", "CS2_168", "CS2_168" };
        foreach (Game g in new[] { Fight("PVPDR_TSC_Passive5", mixed), Reload(Fight("PVPDR_TSC_Passive5", mixed)) })
        {
            int deck = g.Player1.DeckZone.Count(p => p.Card.Id == "CS2_168");
            Minion(g, "CS2_182");
            Check(g.Player1.DeckZone.Count(p => p.Card.Id == "CS2_168") == deck, "Cookie's Ladle: a non-Murloc draws nothing");
            Minion(g, "CS2_168");
            Check(g.Player1.DeckZone.Count(p => p.Card.Id == "CS2_168") == deck - 1, "Cookie's Ladle: a Murloc drawn");
            Minion(g, "CS2_168");
            Check(g.Player1.DeckZone.Count(p => p.Card.Id == "CS2_168") == deck - 1, "Cookie's Ladle: only the first Murloc");
        }

        // No treasure: none of these effects.
        Game plain = Fight(null);
        Check(Minion(plain, "CS2_182") is var y && !y.IsRush && y.AttackDamage == 4 && plain.Player1.HandZone.All(p => p.Cost == 4), "no treasure, no effect");
    }

    private static Game[] Both(string treasure, string[] deck = null) => new[] { Fight(treasure, deck), Reload(Fight(treasure, deck)) };
    private static string[] Ten(string id) => Enumerable.Repeat(id, 10).ToArray();
    private static int Count(Controller c, string enchantment) => c.HandZone.Count(p => Has(p, enchantment));
    private static void Cast(Game g, string id, ICharacter target = null) => Play(g, g.Player1, id, target);

    // The second batch: the easy variants, auras and triggers, and spell schools. One check per treasure, each in the fight
    // as started and after a snapshot.
    [GroupProof("duels-passives-2")]
    internal static void SecondBatch()
    {
        // ---- Variants ----
        foreach (Game g in Both("PVPDR_SCH_Passive17"))
        {
            Kill(g, Summon(g.Player2, "CS2_120"));
            Kill(g, Summon(g.Player1, "CS2_182"));
            Check(g.Player1.Hero.Armor == 1, "Recycling: 1 Armor, a friendly death only");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive10"))
        {
            Minion(g, "LOOT_413"); Minion(g, "LOOT_413");
            Check(g.Player1.Hero.Armor == 3, "Lunar Band: the first Deathrattle minion triggers it, the second not (" + g.Player1.Hero.Armor + ")");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive07", Ten("CS2_023")))
        {
            var first = g.Player1.HandZone.Last();
            Check(g.Player1.HandZone.All(p => p == first || p.Cost == 3) && first.Cost == 2, "Robes of Shrinking: the turn's draw (1) less, not the opening hand");
            End(g);
            Check(first.Cost == 3, "Robes of Shrinking: this turn only");
            End(g);
            Check(g.Player1.HandZone.Last().Cost == 2 && first.Cost == 3, "Robes of Shrinking: the next draw");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive09"))
        {
            Minion croc = Summon(g.Player2, "CS2_120");
            Cast(g, "CS2_025");
            Check(g.Player1.CurrentSpellPower == 1 && croc.Health == 1, "Robe of the Apprentice: Spell Damage +1");
        }
        foreach (Game g in Both("PVPDR_SW_Passive20"))
        {
            Summon(g.Player1, "CS2_182");
            End(g);
            Minion m = g.Player1.BoardZone.Single();
            Check(m.Card.Id != "CS2_182" && m.Card.Cost == 6, "Ever-Changing Elixir: a (6) minion from a (4) one, " + m.Card.Id);
        }
        foreach (Game g in Both("PVPDR_DMF_Passive02"))
        {
            Check(g.Player1.HandZone.All(p => p.Cost == 4), "Sticky Fingers: the deck's cards as printed");
            Check(Added(g.Player1, "CS2_182").Cost == 3 && Added(g.Player1, "CS2_189").Cost == 1, "Sticky Fingers: (1) less, not below (1)");
        }

        // ---- Auras and triggers ----
        foreach (Game g in Both("PVPDR_AV_Passive03"))
        {
            Minion(g, "EX1_116");
            var added = g.Player1.HandZone.Last();
            Check(added.Card.Rarity == Rarity.LEGENDARY && added.Card.Type == CardType.MINION && Has(added, "PVPDR_AV_Passive03e2")
                && added.Cost == Math.Max(0, added.Card.Cost - 1), "Ring of Phaseshifting: a Legendary minion costing (1) less");
        }
        foreach (Game g in Both("PVPDR_AV_Passive27"))
        {
            Check(g.Player1.Hero.AttackDamage == 2, "Battle Stance: +2 Attack on the player's turn");
            End(g);
            Check(g.Player1.Hero.AttackDamage == 0, "Battle Stance: not on the boss's turn");
            End(g);
            Check(g.Player1.Hero.AttackDamage == 2, "Battle Stance: again");
        }
        foreach (Game g in Both("PVPDR_AV_Passive34", Ten("CS2_011")))
        {
            Cast(g, "CS2_011");
            Check(g.Player1.HandZone.All(p => p.Cost == 3), "Sunstrider's Crown: the second spell as printed");
            Cast(g, "CS2_011");
            Check(g.Player1.HandZone.All(p => p.Cost == 1), "Sunstrider's Crown: the third costs (1)");
        }
        int opening = Fight(null).Player1.HandZone.Count;
        Check(Fight("PVPDR_AV_Passive37").Player1.HandZone.Count == opening + 2, "Small Backpacks: 2 more cards");
        Check(Fight("PVPDR_SCH_Passive08").Player1.HandZone.Count == opening + 1, "Small Pouches: 1 more card");
        foreach (Game g in Both("PVPDR_SCH_Passive05", Ten("CS2_011")))
        {
            Check(g.Player1.HandZone.All(p => p.Cost == 2), "Rhonin's Scrying Orb: (1) less before the first spell");
            Cast(g, "CS2_011");
            Check(g.Player1.HandZone.All(p => p.Cost == 3), "Rhonin's Scrying Orb: the first spell only");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive12"))
            Check(g.Player1.HandZone[0].Cost == 2 && g.Player1.HandZone.Skip(1).All(p => p.Cost == 4), "Emerald Goggles: the left-most (2) less");
        foreach (Game g in Both("PVPDR_SCH_Passive12", Ten("CS2_121")))
            Check(g.Player1.HandZone[0].Cost == 1 && g.Player1.HandZone.Skip(1).All(p => p.Cost == 2), "Emerald Goggles: not below (1)");
        foreach (Game g in Both("PVPDR_SCH_Passive18"))
        {
            int hand = g.Player1.HandZone.Count;
            Kill(g, Summon(g.Player1, "CS2_065"));
            Check(g.Player1.HandZone.Count == hand + 1 && Has(g.Player1.HandZone.Last(), "PVPDR_SCH_Passive18e2")
                && ((Minion)g.Player1.HandZone.Last()).AttackDamage == 5, "All Shall Serve: a minion drawn with +1 Attack");
            Kill(g, Summon(g.Player1, "CS2_065"));
            Check(g.Player1.HandZone.Count == hand + 1, "All Shall Serve: the first Demon death only");
            End(g);
            int boss = g.Player1.HandZone.Count;
            Kill(g, Summon(g.Player1, "CS2_065"));
            Check(g.Player1.HandZone.Count == boss + 1, "All Shall Serve: again in the next turn, the boss's");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive20"))
        {
            IPlayable whelp = Added(g.Player1, "BRM_004"), drake = Added(g.Player1, "EX1_284");
            Check(whelp.Cost == 0 && drake.Cost == 4, "Dragon Affinity: Dragons (1) less");
            PlayEntity(g, g.Player1, whelp);
            Check(drake.Cost == 5, "Dragon Affinity: the first Dragon only");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive21"))
        {
            Kill(g, Summon(g.Player1, "EX1_284"));
            Check(g.Player1.HandZone.All(p => ((Minion)p).AttackDamage == 5 && ((Minion)p).Health == 6), "Dragonblood: hand minions +1/+1");
            Kill(g, Summon(g.Player1, "EX1_284"));
            Check(g.Player1.HandZone.All(p => ((Minion)p).AttackDamage == 5), "Dragonblood: the first Dragon death only");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive32"))
        {
            Minion grunt = Minion(g, "CS2_121"), yeti = Minion(g, "CS2_182");
            Check(grunt.HasStealth && !yeti.HasStealth, "Sandy Surprise: Stealth for (3) or less");
        }
        foreach (Game g in Both("PVPDR_SCH_Passive34"))
        {
            Minion yeti = Summon(g.Player1, "CS2_182");
            Cast(g, "BOT_402");
            Check(g.Process(ChooseTask.Pick(g.Player1, g.Player1.Choice.Choices[0])), "Staking A Claim: the Discover resolves");
            Check(yeti.AttackDamage == 5, "Staking A Claim: +1 Attack after the first Discover card, " + yeti.AttackDamage);
        }
        foreach (Game g in Both("PVPDR_SCH_Passive36"))
        {
            int hand = g.Player1.HandZone.Count;
            Kill(g, Summon(g.Player1, "TIME_053"));
            Kill(g, Summon(g.Player1, "TIME_053"));
            Check(g.Player1.HandZone.Count == hand + 1, "Starving: one card for the first Beast death");
            End(g);
            int boss = g.Player1.HandZone.Count;
            Kill(g, Summon(g.Player1, "TIME_053"));
            Check(g.Player1.HandZone.Count == boss, "Starving: not in the boss's turn");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive01"))
        {
            int hand = g.Player1.HandZone.Count;
            Minion(g, "NEW1_018");
            Check(g.Player1.HandZone.Count == hand + 1 && g.Player1.HandZone.Last().Cost == 2, "Rally the Troops: a card drawn, (2) less, " + (g.Player1.HandZone.Count - hand) + " " + g.Player1.HandZone.Last().Card.Id + " " + g.Player1.HandZone.Last().Cost + " bc=" + Cards.FromId("NEW1_018")[GameTag.BATTLECRY]);
            Minion(g, "NEW1_018");
            Check(g.Player1.HandZone.Count == hand + 1, "Rally the Troops: the first Battlecry card only");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive02"))
            Check(Added(g.Player1, "NEW1_018").Cost == 2 && Added(g.Player1, "EX1_284").Cost == 4 && g.Player1.HandZone[0].Cost == 4,
                "All Together Now: Battlecry cards (1) less, not below (2)");
        foreach (Game g in Both("PVPDR_BAR_Passive03"))
        {
            Minion yeti = Summon(g.Player1, "CS2_182");
            Minion(g, "EX1_008");
            Check(yeti.HasDivineShield, "Righteous Reserves: another minion gets Divine Shield");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive05"))
            Check(Added(g.Player1, "CS2_179").Cost == 2 && Added(g.Player1, "CS2_121").Cost == 1 && g.Player1.HandZone[0].Cost == 4,
                "Endurance Training: Taunt minions (2) less, not below (1)");
        foreach (Game g in Both("PVPDR_BAR_Passive09"))
        {
            Check(g.Player1.Hero.AttackDamage == 0, "Conduit of the Storms: nothing without Overload");
            Cast(g, "EX1_238", g.Player2.Hero);
            Check(g.Player1.Hero.AttackDamage == 2, "Conduit of the Storms: +2 Attack the turn you Overload (remix 8.77)");
            Cast(g, "EX1_238", g.Player2.Hero);
            Check(g.Player1.Hero.AttackDamage == 2, "Conduit of the Storms: once a turn");
            NextOwnTurn(g);
            Check(g.Player1.OverloadLocked == 2 && g.Player1.Hero.AttackDamage == 2, "Conduit of the Storms: +2 Attack while Overloaded");
            NextOwnTurn(g);
            Check(g.Player1.Hero.AttackDamage == 0, "Conduit of the Storms: this turn only");
        }
        foreach (Game g in Both("PVPDR_SW_Passive21"))
        {
            NextOwnTurn(g);
            Check(g.Player1.HandZone.Sum(p => p.AppliedEnchantments?.Count(e => e.Card.Id == "PVPDR_SW_Passive21e2") ?? 0) == 4, "Hagatha's Embrace: two buffs a turn (two turns)");
        }
        foreach (Game g in Both("PVPDR_SW_Passive_02"))
        {
            Minion(g, "EX1_116");
            Check(Count(g.Player1, "PVPDR_SW_Passive_02e2") == 1 && g.Player1.HandZone.Count(p => p.Cost == 2) == 1, "Inspiring Presence: one card (2) less");
        }
        string[] withWeapon = Ten("CS2_182").Take(9).Concat(new[] { "CFM_631" }).ToArray();
        foreach (Game g in Both("PVPDR_DMF_Passive01", withWeapon))
        {
            var weapon = g.Player1.HandZone.FirstOrDefault(p => p is Weapon);
            Check(weapon != null && weapon.Cost == 2, "Grommash's Armguards: a weapon drawn, (1) less");
        }
        foreach (Game g in Both("PVPDR_TSC_Passive2"))
        {
            int hand = g.Player1.HandZone.Count;
            Minion(g, "JAIL_733");
            Check(g.Player1.HandZone.Count == hand + 1 && g.Player1.HandZone.Last().Card.Type == CardType.SPELL && g.Player1.HandZone.Last().Card.Cost == 1,
                "Coil Casting: a 1-Cost spell");
            Minion(g, "JAIL_733");
            Check(g.Player1.HandZone.Count == hand + 1, "Coil Casting: the first Naga only");
        }
        foreach (Game g in Both("PVPDR_TSC_Passive4"))
        {
            Minion(g, "NEW1_018");
            Check(g.Player1.DeckZone.Count(p => p.Card.Id == "CFM_637") == 1, "Beckoning Bicorn: Patches in the deck");
        }
        foreach (Game g in Both("PVPDR_AV_Passive19"))
        {
            int mana = g.Player1.RemainingMana;
            Kill(g, Summon(g.Player2, "CS2_120"));
            Kill(g, Summon(g.Player1, "CS2_033"));
            Check(g.Player1.RemainingMana == mana + 1, "Mulch Madness: a Neutral death on the player's turn, 1 Mana");
            End(g);
            int before = g.Player1.TemporaryMana;
            Kill(g, Summon(g.Player1, "CS2_182"));
            Check(g.Player1.TemporaryMana == before, "Mulch Madness: not on the boss's turn");
        }

        // ---- Spell schools ----
        foreach (Game g in Both("PVPDR_AV_Passive13"))
        {
            Summon(g.Player2, "CS2_179");
            Cast(g, "CS2_011");
            Check(g.Player2.BoardZone.Single().Card.Id == "CS2_179", "Unstable Magic: not after a spell with no school");
            Cast(g, "CS2_025");
            Check(g.Player2.BoardZone.Single().Card.Id == "CS2_tk1", "Unstable Magic: a Sheep after an Arcane spell");
        }
        foreach (Game g in Both("PVPDR_AV_Passive16"))
        {
            int hand = g.Player1.HandZone.Count;
            Cast(g, "CS2_032");
            var added = g.Player1.HandZone.Last();
            Check(g.Player1.HandZone.Count == hand + 1 && added.Card.Class == CardClass.MAGE && added.Card[GameTag.SPELL_SCHOOL] == 2
                && added.Card.Rarity != Rarity.LEGENDARY, "Flames of the Kirin Tor: a Mage Fire spell, " + added.Card.Id);
            Cast(g, "CS2_032");
            Check(g.Player1.HandZone.Count == hand + 1, "Flames of the Kirin Tor: the first Fire spell only");
        }
        foreach (Game g in Both("PVPDR_AV_Passive20"))
        {
            Minion yeti = Summon(g.Player1, "CS2_182");
            Cast(g, "CS2_013");
            Check(yeti.AttackDamage == 5 && yeti.Health == 6 && yeti.HasTaunt, "Iron Roots: +1/+1 and Taunt");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive14"))
        {
            g.Player1.Hero.Damage = 5;
            Cast(g, "CS2_013"); Cast(g, "CS2_013");
            Check(g.Player1.Hero.Damage == 3, "Mending Pools: 2 Health, the first Nature spell only");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive15"))
        {
            Cast(g, "CS2_013");
            Check(g.Player1.BoardZone.Count(m => m.Card.Id == "AT_037t") == 1, "Spreading Saplings: a Sapling");
            var sapling = g.Player1.BoardZone.First(m => m.Card.Id == "AT_037t");
            Check(sapling.IsRush && sapling.AttackableByRush && !sapling.IsExhausted, "Spreading Saplings: it has Rush and can attack a minion at once");
            Check(!Cards.FromId("AT_037t").Rush, "Spreading Saplings: Living Roots' own Sapling stays without Rush");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive16"))
        {
            Cast(g, "CS2_025");
            Check(Count(g.Player1, "PVPDR_BAR_Passive16e2") == 1 && g.Player1.HandZone.Count(p => p.Cost == 3) == 1, "Arcanite Crystal: one card (1) less");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive17"))
        {
            Cast(g, "CS2_025");
            var choice = g.Player1.Choice;
            Check(choice != null && choice.Choices.Count == 3 && choice.Choices.All(id => g.IdEntityDic[id].Card.Class == CardClass.MAGE),
                "Arcane Flux: Discover a Mage card");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive18"))
        {
            Cast(g, "BRM_005");
            var hand = g.Player1.HandZone.ToList();
            Check(Has(hand.First(), "PVPDR_BAR_Passive18e2") && Has(hand.Last(), "PVPDR_BAR_Passive18e2") && hand.Count(p => Has(p, "PVPDR_BAR_Passive18e2")) == 2
                && ((Minion)hand.First()).AttackDamage == 6 && ((Minion)hand.First()).Health == 6, "Corrupted Felstone: left- and right-most +2/+1");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive19"))
        {
            Minion croc = Summon(g.Player2, "CS2_120");
            int hero = g.Player2.Hero.Health;
            Cast(g, "BRM_005");
            Check(croc.IsDead && g.Player2.Hero.Health == hero, "Wither the Weak: 1 damage to the lowest-Health enemy");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive22"))
        {
            Cast(g, "CS2_032");
            var elemental = g.Player1.BoardZone.SingleOrDefault(m => m.Card.Id == "UNG_809t1");
            Check(elemental != null && elemental.AttackDamage == 2 && elemental.Health == 2 && elemental.IsRush
                && g.Player1.HandZone.Count(p => p.Card.Id == "UNG_809t1") == 0,
                "Firekeeper's Idol (remix 8.44): a 2/2 Flame Elemental with Rush summoned, none in hand");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive23"))
        {
            Minion senjin = Summon(g.Player2, "CS2_179");
            Cast(g, "CS2_029", g.Player2.Hero); Cast(g, "CS2_029", g.Player2.Hero);
            End(g);
            Check(senjin.Health == 1, "Flame Waves: 2 damage per Fire spell, " + senjin.Health);
        }
        foreach (Game g in Both("PVPDR_BAR_Passive24"))
        {
            Minion yeti = Summon(g.Player1, "CS2_182");
            Cast(g, "CS2_093");
            Check(yeti.Health == 6 && g.Player1.Hero.Health == 31, "Invigorating Light: +1 Health to every friendly character");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive25"))
        {
            Cast(g, "CS2_093");
            Check(g.Player1.Choice != null && g.Player1.Choice.Choices.All(id => g.IdEntityDic[id].Card.Class == CardClass.MAGE), "Divine Illumination: Discover a Mage card");
        }
        foreach (Game g in Both("PVPDR_BAR_Passive27"))
        {
            int mine = g.Player1.Hero.Health, theirs = g.Player2.Hero.Health;
            Cast(g, "EX1_317");
            Check(g.Player1.Hero.Health == mine - 2 && g.Player2.Hero.Health == theirs - 2, "Staff of Pain: 2 damage to each hero");
        }
        Console.WriteLine("PASS duels passives 2: 44 more PVPDR treasures (variants, auras and triggers, spell schools), with snapshots");
    }
}
