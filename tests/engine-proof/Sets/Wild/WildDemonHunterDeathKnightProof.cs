using System;
using System.Collections.Generic;
using System.Linq;
using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

/// <summary>The Demon Hunter and Death Knight Wild cards taken from upstream (#518, #545): its own scenarios for them, and every
/// card played from hand with clone and snapshot parity.</summary>
internal static class WildDemonHunterDeathKnightProof
{
    private static readonly string[] Ids = {
        "AV_118", "AV_261", "AV_265", "AV_269", "BAR_325", "BAR_326", "BAR_327", "BAR_328", "BAR_329", "BAR_330",
        "BAR_333", "BT_173", "BT_175", "BT_271", "BT_354", "BT_355", "BT_407", "BT_423", "BT_427", "BT_429",
        "BT_430", "BT_481", "BT_486", "BT_487", "BT_488", "BT_490", "BT_496", "BT_509", "BT_514", "BT_601",
        "BT_752", "BT_753", "BT_761", "BT_814", "BT_922", "BT_934", "BT_937", "ETC_526", "JAM_005", "JAM_006",
        "JAM_007", "JAM_008", "NX2_036", "RLK_012", "RLK_015", "RLK_018", "RLK_034", "RLK_035", "RLK_038", "RLK_039",
        "RLK_042", "RLK_051", "RLK_057", "RLK_071", "RLK_077", "RLK_122", "RLK_504", "RLK_516", "RLK_705", "RLK_711",
        "RLK_730", "RLK_741", "RLK_752", "SCH_357", "SCH_600",
    };

    [GroupProof("wild-dh-dk", ProofKind.WildCards)]
    internal static void Run()
    {
        DemonHunterCases();
        InteriorOutcastsAndFelfin();
        BlurSuppressesWithoutImmune();
        FlamereaperCleave();
        HulkingOverfiendChainAttacks();
        NethrandamusCostTracksFriendlyDeaths();
        DormantSleepersAwaken();
        DemonHunterCards();
        DeathKnightCards();
        EveryCardPlays();
        Console.WriteLine("PASS Demon Hunter and Death Knight Wild cards: " + Ids.Length);
    }

    // Each card over three seeds, with Corpses, Deathrattles and enemies around it, then two turns for the delayed effects.
    private static void EveryCardPlays()
    {
        foreach (string id in Ids)
        {
            var card = Cards.FromId(id);
            Check(card != null && card.Implemented && card.Collectible, id + " is a programmed collectible card");
            for (int seed = 1; seed <= 3; seed++)
            {
                var game = NewGame(card.Class, seed);
                var p = game.Player1;
                if (card.Class == CardClass.DEATHKNIGHT) CorpseRules.Gain(p, 12);
                Summon(p, "BT_407");
                Summon(p, "FP1_001");
                foreach (string foe in new[] { "CS2_182", "CS2_179", "CS2_182" }) Summon(game.Player2, foe);
                foreach (string held in new[] { "BT_407", "CS2_182" }) AddToHand(p, held);
                var staged = AddToHand(p, id);
                if (card.Cost > 10) staged.Cost = 10;
                game.DeathProcessingAndAuraUpdate();
                var task = p.Options().FirstOrDefault(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == staged.Id);
                Check(task != null && game.Process(task), $"{id} seed={seed} is playable");
                for (int answers = 0; p.Choice != null && answers < 10; answers++) PlayerDecisionProof.Answer(game, p.Choice.Choices[0]);
                Check(staged.Zone?.Type != Zone.HAND, $"{id} seed={seed} leaves the hand");
                VerifyCloneAndSnapshot(game, $"{id} seed={seed}", copy => { Core2026Proof.End(copy); Core2026Proof.End(copy); });
            }
        }
    }

    private static bool OnBoard(Controller p, string id) => CountOnBoard(p, id) > 0;

    private static int CountOnBoard(Controller p, string id) =>
        p.BoardZone.Slots.OfType<Minion>().Count(m => m.Card.Id == id);

    private static void Check(bool condition, string message) =>
        Core2026Proof.Check(condition, "Wild Demon Hunter and Death Knight: " + message);

    private static IPlayable Held(Controller player, string id) => player.HandZone.Single(card => card.Card.Id == id);

    private static Game NewGame(CardClass heroClass, int seed = 31, List<Card> deck = null, List<Card> opponentDeck = null,
        bool history = true)
    {
        var game = new Game(new GameConfig {
            RandomSeed = seed, EnableCorpses = heroClass == CardClass.DEATHKNIGHT, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Logging = false, History = history, FormatType = FormatType.FT_WILD,
            PoolFormat = GenerationFormat.Wild,
            Player1HeroClass = heroClass, Player2HeroClass = CardClass.MAGE,
            Player1Deck = deck ?? Deck("CS2_182"),
            Player2Deck = opponentDeck ?? Deck("CS2_182")
        });
        game.StartGame();
        foreach (var owner in new[] { game.Player1, game.Player2 })
        {
            foreach (var opening in owner.HandZone.ToArray())
            {
                owner.HandZone.Remove(opening);
                owner.SetasideZone.Add(opening);
            }
            owner.BaseMana = 10;
        }
        return game;
    }

    private static List<Card> Deck(string filler, params string[] specialCards) =>
        specialCards.Concat(Enumerable.Repeat(filler, Math.Max(0, 30 - specialCards.Length))).Select(Cards.FromId).ToList();

    private static IPlayable AddToHand(Controller player, string cardId) =>
        Entity.FromCard(player, Cards.FromId(cardId), zone: player.HandZone);

    private static Minion Summon(Controller player, string cardId) =>
        (Minion)Entity.FromCard(player, Cards.FromId(cardId), zone: player.BoardZone);

    private static void Play(Game game, IPlayable card, ICharacter target = null, int? chooseOneIndex = null)
    {
        var task = card.Controller.Options().FirstOrDefault(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD
            && t.Source?.Id == card.Id
            && (target == null ? t.Target == null : t.Target?.Id == target.Id)
            && (!chooseOneIndex.HasValue || t.ChooseOne == chooseOneIndex.Value));
        Check(task != null && game.Process(task), "legal play of " + card.Card.Id);
    }

    private static void SameState(Game original, Game copy, string label)
    {
        Check(Canonical.State(original) == Canonical.State(copy), label + " canonical state");
        Check(original.Random.CaptureState().Equals(copy.Random.CaptureState()), label + " RNG");
    }

    private static void VerifyCloneAndSnapshot(Game game, string label, Action<Game> advance = null)
    {
        var snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshotWithPools(snapshot, game.OfflinePools);
        Check(snapshot.SequenceEqual(restored.SaveSnapshot()), label + " snapshot byte round trip");
        var clone = game.CloneExact(history: true);
        SameState(game, clone, label + " clone");
        SameState(game, restored, label + " restore");
        if (advance == null) return;
        foreach (var branch in new[] { game, clone, restored }) advance(branch);
        SameState(game, clone, label + " advanced clone");
        SameState(game, restored, label + " advanced restore");
    }

    private static void Case(string id, CardClass heroClass, Action<Game, Controller, IPlayable> scenario)
    {
        var card = Cards.FromId(id);
        Check(card != null && card.Implemented, id + " must be implemented");
        for (int seed = 1; seed <= 3; seed++)
        {
            var game = NewGame(heroClass, seed);
            var staged = AddToHand(game.Player1, id);
            scenario(game, game.Player1, staged);
            VerifyCloneAndSnapshot(game, $"{id} seed={seed}");
        }
    }

    private static void Replay(Game game, string label, Action<Game> scenario)
    {
        var snapshot = game.SaveSnapshot();
        var restored = Game.LoadSnapshot(snapshot);
        Check(snapshot.SequenceEqual(restored.SaveSnapshot()), label + " snapshot byte round trip");
        var clone = game.CloneExact(history: true);
        SameState(game, clone, label + " clone");
        SameState(game, restored, label + " restore");

        var continuations = new List<string>();
        foreach (var copy in new[] { game, clone, restored })
        {
            // Exact clones start with a fresh PowerHistory log.
            int historyStart = copy.PowerHistory.Full.Count;
            scenario(copy);
            continuations.Add(string.Join("\n", copy.PowerHistory.Full.Skip(historyStart).Select(entry => Canonical.Value(entry))));
        }
        SameState(game, clone, label + " clone continuation");
        SameState(game, restored, label + " restore continuation");
        Check(continuations.Distinct().Count() == 1, label + " continuation history");
    }

    private static void InteriorOutcastsAndFelfin()
    {
        foreach (var (id, draws) in new[] { ("BT_480", 0), ("BT_491", 1), ("BT_801", 0) })
        {
            var game = NewGame(CardClass.DEMONHUNTER);
            var p = game.Player1;
            AddToHand(p, "CS2_182");
            var middle = AddToHand(p, id);
            AddToHand(p, "CS2_182");
            game.AuraUpdate();
            if (id == "BT_801") Check(middle.Cost == middle.Card.Cost && middle.Cost > 1, "interior Eye Beam costs full price");
            Play(game, middle, id == "BT_801" ? Summon(p.Opponent, "CS2_182") : null);
            Check(p.HandZone.Count == 2 + draws, id + " has no Outcast bonus in the middle");
        }
        var attack = NewGame(CardClass.DEMONHUNTER);
        var owner = attack.Player1;
        var fish = (Minion)AddToHand(owner, "BT_496");
        Play(attack, AddToHand(owner, "BT_175"));
        Check(attack.Process(HeroAttackTask.Any(owner, owner.Opponent.Hero)), "hero attacks before Felfin");
        Play(attack, fish);
        Check(fish.Card.ConsumesHistory && fish.IsRush && fish.AttackDamage == fish.Card.ATK + 1,
            "Felfin consumes attack history and gains Rush and one Attack");
    }

    private static void DemonHunterCases()
    {
        // Flamereaper — equip the Cleave weapon.
        Case("BT_271", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(p.Hero.Weapon != null && p.Hero.AttackDamage == 5, "Flamereaper equipped at 5 Attack");
        });

        // Netherwalker — Discover a Demon; the battlecry recipe resolves its own choice.
        Case("BT_321", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(p.Choice != null && p.Choice.Choices.Count > 0, "Netherwalker offers a choice");
            int chosen = p.Choice.Choices[0];
            PlayerDecisionProof.Answer(game, chosen);
            Check(p.HandZone.Single().Id == chosen && p.HandZone.Single().Card.IsRace(Race.DEMON),
                "Netherwalker delivers the selected Demon");
            Check(p.Choice == null && OnBoard(p, "BT_321"), "Netherwalker resolves its Discover and lands");
        });

        // Battlefiend — grows after the hero attacks; the hero-attack listener itself is proven in CORE.
        Case("BT_351", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_351"), "Battlefiend lands as a Demon");
        });

        // Blade Dance — hero-Attack damage to 3 random enemy minions.
        Case("BT_354", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, AddToHand(p, "BT_175"));
            var enemies = Enumerable.Range(0, 4).Select(_ => Summon(game.Player2, "CS2_182")).ToArray();
            Play(game, staged);
            Check(enemies.Count(m => m.Damage == 2) == 3 && enemies.Count(m => m.Damage == 0) == 1,
                "Blade Dance hits three distinct enemies for the hero's Attack");
        });

        // Wrathscale Naga — a friendly death snipes a random enemy for 3.
        Case("BT_355", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            var fodder = Core2026Proof.Summon(p, "CS2_182");
            Core2026Proof.Kill(game, fodder);
            Check(game.Player2.Hero.Health == 27, "Wrathscale Naga deals 3 to the only enemy");
        });

        // Ur'zul Horror — Deathrattle adds a Lost Soul.
        Case("BT_407", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Core2026Proof.Kill(game, p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id == "BT_407"));
            Check(p.HandZone.Any(c => c.Card.Id == "BT_407t"), "Ur'zul Horror rattles a Lost Soul into hand");
        });

        // Raging Felscreamer — discounts the next Demon played.
        Case("BT_416", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_416"), "Raging Felscreamer lands");
        });

        // Ashtongue Battlelord — Taunt/Lifesteal body straight from card data.
        Case("BT_423", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_423"), "Ashtongue Battlelord lands");
        });

        // Crimson Sigil Runner — Outcast draw when played from the edge (it is the only card).
        Case("BT_480", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_480") && p.HandZone.Single().Card.Id == "CS2_182", "edge Runner draws one");
        });

        // Nethrandamus — summons two @-Cost minions; @ is proven in the edge section.
        Case("BT_481", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_481"), "Nethrandamus lands");
        });

        // Pit Commander — end-of-turn Demon recruit from the deck (empty deck here, trigger must be safe).
        Case("BT_486", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Core2026Proof.End(game);
            Check(OnBoard(p, "BT_486"), "Pit Commander survives the end-of-turn trigger");
        });

        // Hulking Overfiend — Rush body; the kill-reset is proven in the edge section.
        Case("BT_487", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_487"), "Hulking Overfiend lands");
        });

        // Soul Split — copy a friendly Demon.
        Case("BT_488", CardClass.DEMONHUNTER, (game, p, staged) => {
            var demon = Core2026Proof.Summon(p, "BT_351");
            Play(game, staged, demon);
            Check(CountOnBoard(p, "BT_351") == 2, "Soul Split copies the Demon");
        });

        // Spectral Sight — draw (extra draw when Outcast).
        Case("BT_491", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(p.HandZone.Count == 2, "edge Spectral Sight draws two");
        });

        // Priestess of Fury — six missiles at the enemy side at turn end.
        Case("BT_493", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Core2026Proof.End(game);
            Check(game.Player2.Hero.Health == 24, "Priestess of Fury deals 6 at end of turn");
        });

        // Furious Felfin — Battlecry buff gated on a hero attack (neutral state here).
        Case("BT_496", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            var fish = p.BoardZone.Single();
            Check(!fish.IsRush && fish.AttackDamage == staged.Card.ATK, "Felfin receives no bonus before an attack");
        });

        // Fel Summoner — Deathrattle pulls a Demon out of the hand.
        Case("BT_509", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            var demon = AddToHand(p, "BT_351");
            Core2026Proof.Kill(game, p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id == "BT_509"));
            Check(OnBoard(p, "BT_351") && demon.Zone.Type != Zone.HAND, "Fel Summoner summons the hand Demon");
        });

        // Wrathspike Brute — retaliate body; the attacked trigger is proven in CORE.
        Case("BT_510", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(OnBoard(p, "BT_510"), "Wrathspike Brute lands");
        });

        // Immolation Aura — 1 damage to every minion, twice.
        Case("BT_514", CardClass.DEMONHUNTER, (game, p, staged) => {
            var friend = Core2026Proof.Summon(p, "CS2_182");
            var enemy = Core2026Proof.Summon(game.Player2, "CS2_182");
            friend.Health = 10; enemy.Health = 10;
            Play(game, staged);
            Check(friend.Damage == 2 && enemy.Damage == 2, "Immolation Aura hits every minion twice");
        });

        // Blur — one-turn hero damage prevention; suppression is proven in the edge section.
        Case("BT_752", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(!p.HandZone.Any(c => c.Card.Id == "BT_752"), "Blur resolves onto the hero");
        });

        // Coilfang Warlord — Deathrattle summons a 5/9 Conchguard.
        Case("BT_761", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Core2026Proof.Kill(game, p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id == "BT_761"));
            Check(OnBoard(p, "BT_761t"), "Coilfang Warlord rattles a Conchguard");
        });

        // Eye Beam — 3 damage to a minion (Lifesteal from card data).
        Case("BT_801", CardClass.DEMONHUNTER, (game, p, staged) => {
            var enemy = Core2026Proof.Summon(game.Player2, "CS2_182");
            enemy.Health = 10;
            p.Hero.Damage = 5;
            game.AuraUpdate();
            Check(staged.Cost == 1, "edge Eye Beam costs one");
            Play(game, staged, enemy);
            Check(enemy.Damage == 3 && p.Hero.Damage == 2 && p.UsedMana == 1, "Eye Beam damages and heals for three");
        });

        // Umberwing — weapon whose battlecry summons two Felwings.
        Case("BT_922", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(p.Hero.Weapon != null && CountOnBoard(p, "BT_922t") == 2, "Umberwing equips and summons two Felwings");
        });

        // Imprisoned Antaen — Dormant sleeper; awakening is proven in the edge section.
        Case("BT_934", CardClass.DEMONHUNTER, (game, p, staged) => {
            Play(game, staged);
            Check(p.BoardZone.Slots.OfType<Minion>().Single(m => m.Card.Id == "BT_934").IsDormant,
                "Imprisoned Antaen enters dormant");
        });
    }

    // Blur prevents hero damage through the PREDAMAGE window without ever granting Immune. The prevention
    // rides on the one-turn enchantment actor, so it must hold with and without presentation history
    // (AI search and headless simulations run History = false).
    private static void BlurSuppressesWithoutImmune()
    {
        foreach (bool history in new[] { true, false })
        {
            var game = NewGame(CardClass.DEMONHUNTER, 11, history: history);
            var p = game.Player1;
            Check(!p.Hero.IsImmune, "hero starts without Immune");
            Core2026Proof.Play(game, p, "BT_752");
            Check(!p.Hero.IsImmune, "Blur never grants Immune");
            int before = p.Hero.Health;
            var source = Core2026Proof.Summon(game.Player2, "CS2_182");
            p.Hero.Armor = 3;
            p.Hero.TakeDamage(source, 2);
            p.Hero.TakeDamage(source, 5);
            Check(p.Hero.Health == before && p.Hero.Armor == 3, "Blur blocks both fully and partly absorbed hits");
            Core2026Proof.End(game);
            p.Hero.TakeDamage(source, 5);
            Check(p.Hero.Health == before - 2 && p.Hero.Armor == 0, "Blur expires at turn end");
        }
    }

    // Flamereaper's Cleave tag splashes the hero's Attack onto both neighbours of the attack target.
    private static void FlamereaperCleave()
    {
        var game = NewGame(CardClass.DEMONHUNTER, 13);
        var p = game.Player1;
        Core2026Proof.Play(game, p, "BT_271");
        Check(p.Hero.Weapon != null && p.Hero.AttackDamage == 5, "Flamereaper equipped at 5 Attack");
        var left = Core2026Proof.Summon(game.Player2, "CS2_182");
        var middle = Core2026Proof.Summon(game.Player2, "CS2_182");
        var right = Core2026Proof.Summon(game.Player2, "CS2_182");
        left.Health = 10; middle.Health = 10; right.Health = 10;
        Check(game.Process(HeroAttackTask.Any(p, middle)), "hero attack accepted");
        Check(middle.Health == 5, "the attack target takes the hero's Attack");
        Check(left.Health == 5 && right.Health == 5, "Cleave splashes both neighbours");
    }

    // Hulking Overfiend resets its own exhaustion after a kill, chaining into a second swing.
    private static void HulkingOverfiendChainAttacks()
    {
        var game = NewGame(CardClass.DEMONHUNTER, 17);
        var p = game.Player1;
        var overfiend = Core2026Proof.Summon(p, "BT_487");
        var first = Core2026Proof.Summon(game.Player2, "CS2_182"); first.Health = 1;
        var second = Core2026Proof.Summon(game.Player2, "CS2_182"); second.Health = 1;
        Core2026Proof.Attack(game, overfiend, first);
        Check(first.Zone.Type == Zone.GRAVEYARD, "the first kill lands");
        Check(!overfiend.IsExhausted, "the kill resets Overfiend's exhaustion");
        Core2026Proof.Attack(game, overfiend, second);
        Check(second.Zone.Type == Zone.GRAVEYARD, "the chain attack lands");
    }

    // Nethrandamus upgrades while in hand on friendly minion deaths and summons two @-Cost minions.
    private static void NethrandamusCostTracksFriendlyDeaths()
    {
        var game = NewGame(CardClass.DEMONHUNTER, 19);
        var p = game.Player1;
        var neth = AddToHand(p, "BT_481");
        var fodder1 = Core2026Proof.Summon(p, "CS2_182");
        var fodder2 = Core2026Proof.Summon(p, "CS2_182");
        Core2026Proof.Kill(game, fodder1);
        Core2026Proof.Kill(game, fodder2);
        Check(neth[GameTag.TAG_SCRIPT_DATA_NUM_1] == 2, "Nethrandamus TAG_SCRIPT_DATA_NUM_1 increments to 2 in hand");
        Play(game, neth);
        Check(OnBoard(p, "BT_481"), "Nethrandamus lands");
        var summons = p.BoardZone.Interactable.Where(m => m.Card.Id != "BT_481").ToArray();
        Check(summons.Length == 2 && summons.All(m => m.Card.Cost == 2), "both summons match the in-hand friendly death count (2)");
    }

    // Imprisoned Antaen wakes on schedule and fires its awaken task.
    private static void DormantSleepersAwaken()
    {
        var antaenGame = NewGame(CardClass.DEMONHUNTER, 23);
        var antaen = Core2026Proof.Summon(antaenGame.Player1, "BT_934");
        Check(antaen.IsDormant, "Antaen sleeps for 2 turns");
        DormantRules.Accelerate(antaen, 2);
        Check(!antaen.IsDormant, "Antaen awakens");
        Check(antaenGame.Player2.Hero.Health == 20, "awakened Antaen splits 10 damage among the enemies");
    }

    private static void DemonHunterCards()
    {
        var game = NewGame(CardClass.DEMONHUNTER);
        var player = game.Player1;
        player.BaseMana = 10;
        Play(game, Core2026Proof.Add(player, "BT_175"));

        Replay(game, "Twin Slice", copy => {
            var p = copy.Player1;
            Check(p.Hero.AttackDamage == 2, "Twin Slice gives the hero +2 Attack");
            Play(copy, Held(p, "BT_175t"));
            Check(p.Hero.AttackDamage == 4, "Second Slice adds another +2 Attack");

            var firstTarget = Core2026Proof.Summon(p.Opponent, "CS2_179");
            var secondTarget = Core2026Proof.Summon(p.Opponent, "CS2_179");
            Core2026Proof.Add(p, "CS2_182");
            var interior = Core2026Proof.Add(p, "BT_490");
            var edge = Core2026Proof.Add(p, "BT_490");
            int deck = p.DeckZone.Count;
            Check(firstTarget.HasTaunt && secondTarget.HasTaunt && !OutcastRules.AtEdge(interior) && OutcastRules.AtEdge(edge),
                "Consume Magic fixture puts copies at different hand positions against Taunt minions");
            Play(copy, interior, firstTarget);
            Check(firstTarget.IsSilenced && !firstTarget.HasTaunt && p.DeckZone.Count == deck,
                "Consume Magic silences from the middle of the hand without drawing");
            int hand = p.HandZone.Count;
            Play(copy, edge, secondTarget);
            Check(secondTarget.IsSilenced && !secondTarget.HasTaunt && p.DeckZone.Count == deck - 1 && p.HandZone.Count == hand,
                "Outcast Consume Magic silences and draws one card");
        });
    }

    private static void DeathKnightCards()
    {
        var game = NewGame(CardClass.DEATHKNIGHT);
        var player = game.Player1;
        player.BaseMana = 10;
        for (int i = 0; i < 3; i++)
            Core2026Proof.Kill(game, Core2026Proof.Summon(player, "CS2_231"));
        Check(CorpseRules.Available(player) == 3, "three friendly deaths generate three Corpses");
        var blood = Core2026Proof.Add(player, "RLK_051");
        int hand = player.HandZone.Count, deck = player.DeckZone.Count;
        Play(game, blood);

        Replay(game, "Vampiric Blood", copy => {
            var p = copy.Player1;
            Check(CorpseRules.Available(p) == 0 && p[GameTag.CORPSES_SPENT_THIS_GAME] == 3,
                "Vampiric Blood spends three Corpses");
            Check(p.Hero.BaseHealth == 40 && p.Hero.Health == 40, "Vampiric Blood grants 10 Health");
            Check(p.HandZone.Count == hand && p.DeckZone.Count == deck - 1, "Vampiric Blood draws one card");

            CorpseRules.Gain(p, 6);
            var friendly = Core2026Proof.Summon(p, "CS2_182");
            var enemy = Core2026Proof.Summon(p.Opponent, "CS2_182");
            Play(copy, Core2026Proof.Add(p, "RLK_035"));
            Check(p.BoardZone.Count == 0 && p.Opponent.BoardZone.Count == 0
                && friendly.Zone == p.GraveyardZone && enemy.Zone == p.Opponent.GraveyardZone,
                "Corpse Explosion clears both sides of the board");
            Check(p[GameTag.CORPSES_SPENT_THIS_GAME] == 8 && CorpseRules.Available(p) == 2,
                "Corpse Explosion spends five Corpses in five waves and stops when the board is clear");
        });

        var victim = Core2026Proof.Summon(player, "CS2_231");
        var quarter = (BoardObject)Core2026Proof.Add(player, "NX2_036");
        Play(game, quarter);
        Replay(game, "Construct Quarter ready", copy => {
            var p = copy.Player1;
            var location = (BoardObject)copy.IdEntityDic[quarter.Id];
            var target = copy.IdEntityDic[victim.Id];
            int durability = location.Durability;
            var activate = p.Options().OfType<ActivateLocationTask>().SingleOrDefault(t => t.Source == location && t.ActionTarget == target);
            Check(activate != null && copy.Process(activate), "activate Construct Quarter targeting a friendly minion");
            Check(target.Zone == p.GraveyardZone && location.Durability == durability - 1, "Construct Quarter destroys its target and spends a charge");
            var token = p.BoardZone.Single();
            Check(token.Card.Id == "RLK_057t" && token.AttackDamage == 4 && token.Health == 5
                && token.IsRush && token.Card.IsRace(Race.UNDEAD), "Construct Quarter summons a 4/5 Rush Undead");
        });
    }
}
