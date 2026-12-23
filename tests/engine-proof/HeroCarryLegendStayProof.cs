using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Three rules players reported on 0.1.x: a played hero card keeps what the old hero was given, a summoned minion does its own
// "when summoned" before Call of Legends changes it, and a card that stays in the hand comes back to its own slot, once a play.
internal static class HeroCarryLegendStayProof
{
    private static Game New(CardClass hero, int seed = 3, bool history = true)
    {
        var game = new Game(new GameConfig { RandomSeed = seed, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
            Player1HeroClass = hero, Player2HeroClass = CardClass.MAGE, History = history, Logging = false, FormatType = FormatType.FT_WILD,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList(),
            Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 30).ToList() });
        game.StartGame();
        PoolPilotProof.EmptyHand(game.Player1);
        game.Player1.BaseMana = 10;
        return game;
    }

    private static Game Reload(Game game) => Game.LoadSnapshot(game.SaveSnapshot());
    private static void Turns(Game game) { End(game); End(game); }

    private static void Check(bool value, string message) => Core2026Proof.Check(value, message);

    [GroupProof("hero-card-carry")]
    internal static void HeroCard()
    {
        foreach (bool history in new[] { true, false })
        foreach (bool reload in new[] { false, true })
        {
            string at = $" (history={history}, reload={reload})";
            // Ritual Chopper (1 Attack) invokes once: +3 Attack this turn. Galakrond at one Invoke brings no weapon.
            var game = New(CardClass.WARRIOR, history: history); var p = game.Player1;
            Add(p, "DRG_650"); Play(game, p, "DRG_021"); p.UsedMana = 0;
            Check(p.Hero.AttackDamage == 4, "Galakrond: 3 from the Invoke and 1 from the weapon before" + at);
            var old = p.Hero; int from = game.PowerHistory?.Full.Count ?? 0;
            Play(game, p, "DRG_650");
            Check(p.Hero != old && p.Hero.AttackDamage == 4, "Galakrond keeps the Invoke's Attack, got " + p.Hero.AttackDamage + at);
            Check(old.AttackDamage - p.Hero.Weapon.AttackDamage <= 0 && (old.AppliedEnchantments?.Count ?? 0) == 0, "nothing stays on the old hero" + at);
            if (history)
            {
                var given = p.Hero.AppliedEnchantments.Where(e => e.Card.Id == "CS2_017o").ToArray();
                Check(given.Length == 3 && given.All(e => e.Target == p.Hero), "the three enchantments are on the new hero");
                var rows = game.PowerHistory.Full.Skip(from).OfType<PowerHistoryTagChange>().ToArray();
                Check(given.All(e => rows.Count(r => r.EntityId == e.Id && r.Tag == GameTag.ATTACHED && r.Value == p.Hero.Id) == 1),
                    "the client is told once that each is attached to the new hero");
                Check(rows.Last(r => r.EntityId == p.Hero.Id && r.Tag == GameTag.ATK).Value == 3, "and the new hero's own Attack");
            }
            if (reload) { game = Reload(game); p = game.Player1; }
            Check(game.Process(HeroAttackTask.Any(p, p.Opponent.Hero)) && p.Opponent.Hero.Damage == 4, "it attacks for 4" + at);
            Turns(game);
            Check(p.Hero.AttackDamage == 1 && p.Hero._modifiedATK == 0, "the Attack is gone next turn, once: " + p.Hero.AttackDamage + at);
            Check(!(p.Hero.AppliedEnchantments ?? new List<Enchantment>()).Any(e => e.Card.Id == "CS2_017o"), "with its enchantments" + at);
            Turns(game);
            Check(p.Hero._modifiedATK == 0, "no second expiry" + at);

            // Four Invokes: Galakrond's own 5/2 weapon, on top of the last ones' Attack.
            game = New(CardClass.WARRIOR, history: history); p = game.Player1;
            Add(p, "DRG_650");
            for (int i = 0; i < 4; i++) { p.UsedMana = 0; Play(game, p, "DRG_021"); }
            p.UsedMana = 0; Play(game, p, "DRG_650");
            int claw = p.Hero.Weapon.AttackDamage;
            Check(p.Hero.Weapon.Card.Id == "DRG_238ht" && p.Hero.AttackDamage == claw + 12, "Attack this turn on top of the new weapon: " + p.Hero.AttackDamage + at);
            Turns(game);
            Check(p.Hero.AttackDamage == claw, "next turn only the weapon" + at);

            // A lasting enchantment with its trigger, spell damage, and an aura from a minion in play: each counts once.
            game = New(CardClass.SHAMAN, history: history); p = game.Player1;
            Summon(p, "CATA_151"); game.AuraUpdate();
            Kill(game, (Minion)Play(game, p, "CATA_307")); // a lasting one: the next time the hero is healed to full, 15 damage
            p.Hero[GameTag.SPELLPOWER] = 2; p.Hero.IsImmune = true;
            Check(p.Hero.HasWindfury, "Azshara's aura gives the hero Windfury" + at);
            p.UsedMana = 0; Play(game, p, "GIL_504");
            if (reload) { game = Reload(game); p = game.Player1; }
            Check(p.Hero[GameTag.WINDFURY] == 1 && p.Hero[GameTag.SPELLPOWER] == 2 && p.Hero.IsImmune, "aura, Spell Damage and Immune on the new hero" + at);
            Kill(game, p.BoardZone.Single(m => m.Card.Id == "CATA_151"));
            Check(p.Hero[GameTag.WINDFURY] == 0, "the aura leaves with its minion" + at);
            Turns(game);
            Check(p.Hero.AppliedEnchantments.Count(e => e.Card.Id == "CATA_307e") == 1 && p.Hero[GameTag.SPELLPOWER] == 2, "a lasting enchantment stays" + at);
            p.Hero.IsImmune = false; p.Opponent.Hero.Damage = 0; p.Hero.Damage = 1; p.Hero.TakeHeal(p.Hero, 1); game.ProcessTasks();
            Check(p.Opponent.Hero.Damage == 15 && !p.Hero.AppliedEnchantments.Any(e => e.Card.Id == "CATA_307e"),
                "and works once from the new hero: " + p.Opponent.Hero.Damage + at);
        }

        // What the old Hero Power lent the hero goes with that power (Rajh's passive with a Divine Shield half).
        var rajh = New(CardClass.WARRIOR); var r = rajh.Player1;
        var passive = Cards.FromId("NEW1_019").Clone();
        passive.Tags[AssembleRules.FirstHalf] = Cards.FromId("EX1_008").AssetId;
        passive.Tags[AssembleRules.SecondHalf] = Cards.FromId("NEW1_019").AssetId;
        BasicHeroPowerRules.InstallPassive(r, r.Hero, passive);
        Check(r.Hero[GameTag.DIVINE_SHIELD] == 1, "the passive lends Divine Shield");
        Play(rajh, r, "GIL_504");
        Check(r.Hero[GameTag.DIVINE_SHIELD] == 0 && !(r.Hero.AppliedEnchantments ?? new List<Enchantment>()).Any(e => e.Card.Id == "BE_044e"),
            "and takes it back when a hero card replaces it");

        // Lord Jaraxxus by its Battlecry still destroys the old hero's enchantments.
        var lord = New(CardClass.WARLOCK); var q = lord.Player1;
        Generic.AddEnchantmentBlock(lord, Cards.FromId("CS2_017o"), q.Hero, q.Hero);
        Check(q.Hero.AttackDamage == 1, "Jaraxxus: 1 Attack before");
        Play(lord, q, "EX1_323");
        Check(q.Hero.Card.Id == "EX1_323h" && q.Hero._modifiedATK.GetValueOrDefault() == 0, "Jaraxxus: the replaced hero's Attack is destroyed");
        Turns(lord);
        Check(q.Hero._modifiedATK.GetValueOrDefault() == 0, "Jaraxxus: and does not expire on the new one");
        Console.WriteLine("PASS a played hero card keeps the old hero's enchantments");
    }

    [GroupProof("legends-own-summon")]
    internal static void Legends()
    {
        foreach (bool twice in new[] { false, true })
        foreach (bool legends in new[] { false, true })
        for (int seed = 1; seed <= (legends ? 12 : 2); seed++)
        foreach (var (hero, card, soldier) in new[] { (CardClass.DEATHKNIGHT, "CATA_780", "CATA_780t"),
            (CardClass.ROGUE, "CATA_780", "CATA_158t"), ((CardClass)14, "CATA_780", "CATA_525t") })
        {
            string at = $" ({soldier}, legends={legends}, twice={twice}, seed={seed})";
            var game = New(hero, seed); var p = game.Player1;
            if (legends) Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_735e"), p.Hero, p);
            if (twice) p.ControllerAuraEffects[GameTag.EXTRA_BATTLECRIES_BASE] = 1;
            int times = twice ? 2 : 1;
            var played = Add(p, card);
            Check(game.Process(PlayCardTask.Any(p, played)), "played" + at);
            var summoned = p.BoardZone.Where(m => m != played).ToArray();
            string hand = string.Join(",", p.HandZone.Select(h => h.Card.Id + ":" + h.Card.Cost + ":" + h.Cost));
            // What a Legendary brings with it (a Colossal's parts, another summon) can add minions, never take one away.
            if (legends) Check(summoned.Count(m => m.Card.Rarity == Rarity.LEGENDARY) >= times && summoned.All(m => m.Card.Id != soldier),
                "each Soldier becomes a Legendary: " + string.Join(",", summoned.Select(m => m.Card.Id)) + at);
            else Check(summoned.Length == times && summoned.All(m => m.Card.Id == soldier), "the Soldiers stay" + at);
            var made = game.PowerHistory.Full; Check(made.Count > 0, "history");
            if (soldier == "CATA_780t")
            {
                var costs = p.HandZone.Where(h => h.Card.Type == CardType.MINION).ToArray();
                Check(costs.Length >= times && costs.Take(times).All(h => h.Card.Cost == 2), "a random 2-Cost minion each: " + hand + at);
                foreach (var bought in costs.Take(times))
                    Check(CostRules.Quote(p, bought).Kind == SabberStoneCore.Model.Costs.CostPaymentKind.Health, "it costs Health" + at);
            }
            else if (soldier == "CATA_158t")
                Check(p.HandZone.Count(h => h.Card.Type == CardType.SPELL) >= times, "a spell of another class each: " + hand + at);
            else Check(p.Hero.AttackDamage >= times * Cards.FromId(soldier)[GameTag.TAG_SCRIPT_DATA_NUM_1], "the hero's Attack: " + p.Hero.AttackDamage + at);
        }
        Console.WriteLine("PASS a summoned minion does its own effect before Call of Legends changes it");
    }

    [GroupProof("stay-in-hand")]
    internal static void Stay()
    {
        foreach (int slot in new[] { 0, 1, 2 })
        foreach (bool repeat in new[] { false, true })
        {
            string at = $" (slot={slot}, repeat={repeat})";
            var game = New(CardClass.HUNTER); var p = game.Player1;
            var body = Summon(p, "CS2_182");
            if (repeat) { Play(game, p, "EDR_464"); p.UsedMana = 0; }
            var hand = Enumerable.Range(0, 3).Select(i => Add(p, i == slot ? "TIME_042t" : i == 0 ? "CS2_029" : "CS2_023")).ToArray();
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(PlayCardTask.Any(p, hand[slot], body)), "played" + at);
            Check(body.AttackDamage == (repeat ? 6 : 5), "the text repeats" + at);
            Check(p.HandZone.Count == 3 && p.HandZone.Select((c, i) => i == slot ? c.Card.Id == "TIME_042t" && c != hand[slot] : c == hand[i]).All(x => x),
                "one Banana, in its old slot: " + string.Join(",", p.HandZone.Select(c => c.Card.Id)) + at);
            var back = p.HandZone[slot];
            var rows = game.PowerHistory.Full.Skip(from).ToArray();
            // The client predicts the drag and skips other cards' moves in the PLAY list: the new card arrives in a nested block.
            int depth = 0, arrived = -1;
            foreach (var row in rows)
            {
                if (row is PowerHistoryBlockStart) depth++;
                else if (row is PowerHistoryBlockEnd) depth--;
                else if (row is PowerHistoryTagChange t && t.EntityId == back.Id && t.Tag == GameTag.ZONE && t.Value == (int)Zone.HAND) arrived = depth;
            }
            Check(arrived > 1, "the new Banana's move is inside the PLAY block's own effect block: " + arrived + at);
            var last = new Dictionary<int, int>();
            foreach (var t in rows.OfType<PowerHistoryTagChange>().Where(t => t.Tag == GameTag.ZONE_POSITION)) last[t.EntityId] = t.Value;
            Check(last[back.Id] == slot + 1, "at the client's slot " + (slot + 1) + ", got " + last[back.Id] + at);
            for (int i = 0; i < 3; i++)
                if (i != slot && last.TryGetValue(hand[i].Id, out int shown)) Check(shown == i + 1, "the others end where they were" + at);
            Check(back[StayInHandRules.Left] == 0 && hand[slot][StayInHandRules.Left] == 0, "no mark is left" + at);
            p.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(p, back, body)) && p.HandZone.Count == 3 && p.HandZone[slot].Card.Id == "TIME_042t", "and again" + at);
        }

        // A full hand: the played card's own room is free, so it comes back.
        var full = New(CardClass.HUNTER); var q = full.Player1; var target = Summon(q, "CS2_182");
        var first = Add(q, "TIME_042t"); while (!q.HandZone.IsFull) Add(q, "CS2_029");
        Check(full.Process(PlayCardTask.Any(q, first, target)) && q.HandZone.IsFull && q.HandZone[0].Card.Id == "TIME_042t", "full hand: it stays");

        // A discount on the card is spent by the play; an aura's holds. The next card of a Temporary or Echo one leaves too.
        var sale = New(CardClass.HUNTER); q = sale.Player1; target = Summon(q, "CS2_182");
        var cheap = Add(q, "TIME_042t"); cheap.Cost = 0;
        Check(sale.Process(PlayCardTask.Any(q, cheap, target)) && q.HandZone.Single().Cost == 1, "a one-off discount is spent");
        Summon(q, "UNG_034"); sale.AuraUpdate();
        Check(q.HandZone.Single().Cost == 0, "an aura's discount reaches the new card");
        var temporary = New(CardClass.HUNTER); q = temporary.Player1; target = Summon(q, "CS2_182");
        var brief = Add(q, "TIME_042t"); TemporaryRules.Make(brief);
        Check(temporary.Process(PlayCardTask.Any(q, brief, target)) && TemporaryRules.IsTemporary(q.HandZone.Single()), "a Temporary one stays Temporary");
        End(temporary); Check(q.HandZone.All(c => c.Card.Id != "TIME_042t"), "and leaves at the end of the turn");

        // Call the Threshfleet! is the same card coming back, to the same slot (B17B13ExtensionsProof: with no room it waits).
        foreach (int slot in new[] { 0, 1, 2 })
        foreach (bool repeat in new[] { false, true })
        {
            string at = $" (Threshfleet, slot={slot}, repeat={repeat})";
            var game = New(CardClass.PALADIN); var p = game.Player1;
            if (repeat) { Play(game, p, "EDR_464"); p.UsedMana = 0; }
            for (int i = 0; i < slot; i++) Add(p, "CS2_029");
            var ido = Summon(p, "TLC_241"); game.DeathProcessingAndAuraUpdate();
            var fleet = p.HandZone.Single(c => c.Card.Id == "TLC_241t");
            while (p.HandZone.Count < 3) Add(p, "CS2_023");
            var order = p.HandZone.Select(c => c.Id).ToArray(); int from = game.PowerHistory.Full.Count;
            for (int play = 0; play < 2; play++)
            {
                p.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(p, fleet, ido)) && p.HandZone.Select(c => c.Id).SequenceEqual(order), "same card, same slot" + at);
                Check(fleet[StayInHandRules.Left] == 0, "no mark is left" + at);
            }
            Check(game.PowerHistory.Full.Skip(from).OfType<PowerHistoryTagChange>().Last(t => t.EntityId == fleet.Id && t.Tag == GameTag.ZONE_POSITION).Value == slot + 1,
                "at the client's slot" + at);
        }

        // Cast by an effect, never in the hand: nothing to stay.
        var cast = New(CardClass.HUNTER); q = cast.Player1; target = Summon(q, "CS2_182");
        Generic.CastSpell(q, cast, (Spell)Entity.FromCard(q, Cards.FromId("TIME_042t"), zone: q.SetasideZone), target, 0);
        Check(q.HandZone.Count == 0 && target.AttackDamage == 5, "an effect's cast leaves no card");

        // Vision of Darkness: its Discover waits; the card is already back, and the choice goes to the right end.
        foreach (bool reload in new[] { false, true })
        {
            var game = New(CardClass.PRIEST); var p = game.Player1;
            var before = Add(p, "CS2_029"); var vision = Add(p, "RLK_816t3"); var after = Add(p, "CS2_023");
            Check(game.Process(PlayCardTask.Any(p, vision)) && p.Choice != null, "Vision asks");
            if (reload) { game = Reload(game); p = game.Player1; }
            Check(game.Process(ChooseTask.Pick(p, p.Choice.Choices[0])), "Vision answered");
            Check(p.HandZone.Count == 4 && p.HandZone[0].Id == before.Id && p.HandZone[1].Card.Id == "RLK_816t3" && p.HandZone[1].Id != vision.Id
                && p.HandZone[2].Id == after.Id, "Vision in its slot: " + string.Join(",", p.HandZone.Select(c => c.Card.Id)));
        }
        Console.WriteLine("PASS a card that stays in the hand keeps its slot, once a play");
    }

    // A player's report: Deadline ("Tradeable, Temporary") stayed in the hand turn after turn.
    [GroupProof("printed-temporary")]
    internal static void Printed()
    {
        foreach (bool history in new[] { true, false })
        foreach (bool reload in new[] { false, true })
        {
            string at = $" (history={history}, reload={reload})";
            var game = New(CardClass.WARLOCK, history: history); var p = game.Player1;
            // Drawn: Temporary, told to the client, gone at the end of its owner's turn.
            p.DeckZone.Add(Entity.FromCard(p, Cards.FromId("WORK_007"))); int from = game.PowerHistory?.Full.Count ?? 0;
            var drawn = Generic.Draw(p);
            Check(drawn.Card.Id == "WORK_007" && TemporaryRules.IsTemporary(drawn), "a drawn Deadline is Temporary" + at);
            if (history) Check(game.PowerHistory.Full.Skip(from).OfType<PowerHistoryTagChange>().Any(t => t.EntityId == drawn.Id && t.Tag == TemporaryRules.Temporary && t.Value == 1), "the client is told" + at);
            if (reload) { game = Reload(game); p = game.Player1; }
            End(game);
            Check(p.HandZone.All(c => c.Card.Id != "WORK_007"), "it leaves at the end of the turn" + at);
            End(game);

            // Played in time it destroys; held by the one whose turn it is not, it waits for that player's own turn.
            var body = Summon(p.Opponent, "CS2_182"); var kill = Add(p, "WORK_007");
            Check(game.Process(PlayCardTask.Any(p, kill, body)) && p.Opponent.BoardZone.Count == 0, "it destroys the minion" + at);
            Add(p.Opponent, "WORK_007"); End(game);
            Check(p.Opponent.HandZone.Any(c => c.Card.Id == "WORK_007"), "the other player's lasts until their turn ends" + at);
            End(game);
            Check(p.Opponent.HandZone.All(c => c.Card.Id != "WORK_007"), "and leaves then" + at);

            // Traded away in time it is in the deck, an ordinary card again, and Temporary when it comes back.
            p.UsedMana = 0; var traded = Add(p, "WORK_007"); int deck = p.DeckZone.Count;
            Check(game.Process(TradeCardTask.Any(p, traded)) && p.DeckZone.Count == deck, "traded" + at);
            var back = p.DeckZone.Concat(p.HandZone).Single(c => c.Card.Id == "WORK_007");
            Check(back.Zone == p.HandZone || !TemporaryRules.IsTemporary(back) && (back.AppliedEnchantments?.Count ?? 0) == 0, "in the deck it is not Temporary" + at);
            End(game);
            Check(back.Zone != p.HandZone, "nor in the hand when the turn is over" + at);
        }
        Console.WriteLine("PASS a card printed Temporary leaves the hand at the end of its owner's turn");
    }
}
