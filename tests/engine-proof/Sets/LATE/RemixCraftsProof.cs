using HsSim;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Cards that say "craft", "pick" or "choose": the player does, one choice after another, and nothing is made before the last answer.
// Discord report: "Kazakus, Golem Shaper with no 4-Cost cards" asked nothing and gave a golem with an empty text.
internal static class RemixCraftsProof
{
    private const string Yeti = "CS2_182", Raptor = "CS2_172", Totem = "LOOTA_846";
    private static readonly string[] Ways = { "once", "saved", "copied", "totem", "totem saved" };

    private static void Ok(bool value, string message) => Core2026Proof.Check(value, "crafts: " + message);

    private static Game Stage(string way = "once", string[] deck = null, int seed = 11)
    {
        var game = new Game(new GameConfig { StartPlayer = 1, Player1HeroClass = CardClass.WARRIOR, Player2HeroClass = CardClass.MAGE,
            FormatType = FormatType.FT_WILD, Shuffle = false, SkipMulligan = true, History = true, Logging = false, SkipCoin = true, RandomSeed = seed,
            Player1Deck = Enumerable.Repeat(Raptor, 20).Select(Cards.FromId).ToList(), Player2Deck = Enumerable.Repeat(Raptor, 20).Select(Cards.FromId).ToList(),
            Player1Loadout = way.StartsWith("totem") ? new[] { Totem } : null });
        game.StartGame();
        foreach (var p in new[] { game.Player1, game.Player2 })
        {
            foreach (var card in p.HandZone.ToArray()) p.SetasideZone.Add(p.HandZone.Remove(card));
            p.BaseMana = 10;
        }
        if (deck != null) Fill(game.Player1, deck);
        return game;
    }

    private static void Fill(Controller p, params string[] ids)
    {
        foreach (var card in p.DeckZone.ToArray()) p.SetasideZone.Add(p.DeckZone.Remove(card));
        foreach (string id in ids) p.DeckZone.Add(Entity.FromCard(p, Cards.FromId(id)));
    }

    // The game being answered: a saved or copied one replaces the one that was played.
    private static Game live;
    private static int At(int id) => live.Player1.Choice.Choices.IndexOf(id);

    private static string[] Offered(Game game) => game.Player1.Choice.Choices.Select(id => game.IdEntityDic[id].Card.Id).ToArray();

    // Answers every choice of player 1; `pick` gets how many were answered and the offer, `waiting` runs before each answer.
    private static Game Settle(Game game, string way, Func<int, string[], int> pick, List<string[]> offers, Action<Game> waiting = null)
    {
        while (game.Player1.Choice != null)
        {
            Ok(offers.Count < 30, "the choices end");
            if (way.EndsWith("saved")) game = Game.LoadSnapshot(game.SaveSnapshot());
            if (way.EndsWith("copied")) game = game.CloneExact(history: true);
            live = game;
            waiting?.Invoke(game);
            Ok(game.Player1.Options().All(o => o is ChooseTask), "nothing else can be done while the choice waits");
            var offer = Offered(game);
            int at = pick(offers.Count, offer);
            offers.Add(offer);
            PlayerDecisionProof.Answer(game, game.Player1.Choice.Choices[at]);
        }
        Ok(!game.Resolution.HasSuspendedEffect && !Generic.HasDecisionPlay(game.Player1), "nothing is left waiting");
        return game;
    }

    private static int Times(string way) => way.StartsWith("totem") ? 2 : 1;

    // The two parts the client prints: its text builder (782 = 3) reads their database ids from the card in the hand and in play.
    private static void Reads(IPlayable crafted, string first, string second)
    {
        Ok(crafted[GameTag.MODULAR_ENTITY_PART_1] == Cards.FromId(first).AssetId && crafted[GameTag.MODULAR_ENTITY_PART_2] == Cards.FromId(second).AssetId
            && crafted[GeneratedDefinitionRules.TextBuilder] == 3, crafted.Card.Id + " names its parts to the client");
        Ok(crafted.Card.Text == Cards.FromId(first).Text + "\n" + Cards.FromId(second).Text, crafted.Card.Id + " text: " + crafted.Card.Text);
    }

    private static bool Published(Game game, IPlayable crafted) => game.PowerHistory.Full.Any(e =>
        e is SabberStoneCore.Kettle.PowerHistoryFullEntity full && full.Entity.Id == crafted.Id && Carries(full.Entity.Tags, crafted)
        || e is SabberStoneCore.Kettle.PowerHistoryShowEntity show && show.Entity.Id == crafted.Id && Carries(show.Entity.Tags, crafted));

    private static bool Carries(IDictionary<GameTag, int> tags, IPlayable crafted) =>
        tags.TryGetValue(GameTag.MODULAR_ENTITY_PART_1, out int part) && part == crafted[GameTag.MODULAR_ENTITY_PART_1];

    // Three steps: the body, then two parts out of three each; the crafted card comes with the last answer.
    private static void Bodied(string id, string[] bodies, Action<Game> ready)
    {
        foreach (string way in Ways)
            for (int body = 0; body < 3; body++)
            {
                var game = Stage(way);
                ready(game);
                var offers = new List<string[]>();
                var source = Play(game, game.Player1, id);
                int hand = game.Player1.HandZone.Count;
                Ok(game.Player1.Choice != null, id + " asks");
                game = Settle(game, way, (n, offer) => n % 3 == 0 ? body : n % 3 == 1 ? 1 : 2, offers,
                    g => Ok(g.Player1.HandZone.Count == hand + offers.Count / 3, id + " makes nothing before the last answer"));
                Ok(offers.Count == 3 * Times(way), id + " " + way + " asks three times: " + offers.Count);
                for (int craft = 0; craft < Times(way); craft++)
                {
                    var (first, second, third) = (offers[craft * 3], offers[craft * 3 + 1], offers[craft * 3 + 2]);
                    Ok(first.SequenceEqual(bodies), id + " offers the bodies: " + string.Join(" ", first));
                    Ok(second.Length == 3 && third.Length == 3 && second.Distinct().Count() == 3 && third.Distinct().Count() == 3 && !third.Contains(second[1]),
                        id + " offers three parts and never the first again: " + string.Join(" ", second) + " / " + string.Join(" ", third));
                    var made = game.Player1.HandZone[hand + craft];
                    Ok(made.Card.Id == bodies[body], id + " makes the body picked");
                    Reads(made, second[1], third[2]);
                    Ok(Published(game, made), id + " sends the parts with the card");
                    var again = Game.LoadSnapshot(game.SaveSnapshot());
                    Reads(again.IdEntityDic[made.Id], second[1], third[2]);
                }
            }
        // A full hand burns it; without the condition nothing is asked.
        {
            var game = Stage(); ready(game);
            while (!game.Player1.HandZone.IsFull) Add(game.Player1, Raptor);
            game.Player1.HandZone.Remove(game.Player1.HandZone[0]);
            Play(game, game.Player1, id);
            Add(game.Player1, Raptor);
            Settle(game, "once", (n, offer) => 0, new List<string[]>());
            Ok(game.Player1.HandZone.IsFull && game.Player1.HandZone.All(c => c.Card.Id == Raptor), id + " with a full hand");
        }
    }

    // A crafted card with exactly these parts.
    private static IPlayable Made(Game game, string body, string first, string second)
    {
        var card = GeneratedDefinitionRules.Crafted(Cards.FromId(body), Cards.FromId(first), Cards.FromId(second));
        return Generic.DrawCard(game.Player1, card);
    }

    [GroupProof("remix-crafts")]
    internal static void Run()
    {
        Kazakus();
        Mixologist();
        Ignis();
        Kazakusan();
        Huntress();
        Jandice();
        SpyOMatic();
        Jaxon();
        Zombeast();
        SecondTargets();
        Boss();
        Console.WriteLine("PASS remix crafts: the player makes every choice, in the hand, doubled, saved and with no room");
    }

    private static void Kazakus()
    {
        string[] sizes = { "BAR_079_m1", "BAR_079_m2", "BAR_079_m3" };
        Bodied("BAR_079", sizes, game => { });
        var none = Stage(deck: new[] { Yeti });
        Play(none, none.Player1, "BAR_079");
        Ok(none.Player1.Choice == null && none.Player1.HandZone.Count == 0, "a 4-Cost card in the deck: no Golem");

        // Every part of every size does what it says, played with another one.
        for (int size = 0; size < 3; size++)
        {
            int count = 1 << size;
            string Of(int part) => part < 10 || part == 11 || size == 0 ? "BAR_079t" + part : (part == 10 && size == 2 ? "bar_079t10" : "BAR_079t" + part) + "bc"[size - 1];
            foreach (var (part, keyword) in new[] { (4, GameTag.RUSH), (5, GameTag.TAUNT), (6, GameTag.DIVINE_SHIELD), (7, GameTag.LIFESTEAL), (8, GameTag.STEALTH), (9, GameTag.POISONOUS) })
            {
                var game = Stage(); var me = game.Player1;
                var friend = Summon(me, Yeti);
                var golem = (Minion)Made(game, sizes[size], Of(part), Of(10));
                Ok(golem.Cost == golem.Card.Cost && golem[keyword] == 1, "part " + part + " is a keyword in the hand");
                PlayEntity(game, me, golem);
                Ok(golem.Zone == me.BoardZone && golem[keyword] == 1 && golem.AttackDamage == golem.Card.ATK, "and in play");
                Ok(friend.AttackDamage == 4 + count && friend.Health == 5 + count, "Wildvine gives +" + count + "/+" + count);
            }
            {
                var game = Stage(); var me = game.Player1;
                var foes = Enumerable.Range(0, 4).Select(_ => Summon(game.Player2, Yeti)).ToArray();
                PlayEntity(game, me, Made(game, sizes[size], Of(12), Of(13)));
                int hits = size == 2 ? 4 : count;
                Ok(foes.Count(f => f.IsFrozen) == hits && foes.Count(f => f.Damage == 3) == hits, "Icecap and Firebloom hit " + hits);
            }
            {
                var game = Stage(); var me = game.Player1;
                int cards = me.DeckZone.Count;
                var golem = (Minion)Made(game, sizes[size], Of(14), Of(15));
                PlayEntity(game, me, golem);
                Ok(me.DeckZone.Count == cards - count, "Mage's flower and Lotus: draws " + (cards - me.DeckZone.Count));
                game.AuraUpdate();
                int health = game.Player2.Hero.Health;
                Play(game, me, "CS2_029", game.Player2.Hero);
                Ok(health - game.Player2.Hero.Health == 6 + count, "Spell Damage +" + count + ": " + (health - game.Player2.Hero.Health));
            }
            {
                var game = Stage(); var me = game.Player1;
                PlayEntity(game, me, Made(game, sizes[size], Of(11), Of(5)));
                Ok(me.BoardZone.Count == 2 && me.BoardZone.All(m => m.Card.Id == sizes[size] && m.HasTaunt), "Gromsblood summons a copy with its parts");
                Reads(me.BoardZone[1], Of(11), Of(5));
            }
        }
    }

    private static void Mixologist()
    {
        foreach (string way in Ways)
        {
            var game = Stage(way); var offers = new List<string[]>();
            Play(game, game.Player1, "VAC_523");
            int hand = game.Player1.HandZone.Count;
            game = Settle(game, way, (n, offer) => 1, offers, g => Ok(g.Player1.HandZone.Count == hand + offers.Count / 2, "no potion before the last answer"));
            Ok(offers.Count == 2 * Times(way) && offers.All(o => o.Length == 3) && !offers[1].Contains(offers[0][1]), "Mixologist asks twice, " + way);
            for (int i = 0; i < Times(way); i++)
            {
                var potion = game.Player1.HandZone[hand + i];
                Ok(potion.Card.Id == "VAC_523t" && potion.Cost == 1, "a 1-Cost potion");
                Reads(potion, offers[i * 2][1], offers[i * 2 + 1][1]);
                Ok(Published(game, potion), "the potion is sent with its parts");
            }
        }
        {
            var game = Stage(); var me = game.Player1;
            var potion = Generic.DrawCard(me, GeneratedDefinitionRules.Potion(Cards.FromId("CFM_621t2"), Cards.FromId("CFM_621t3"), "VAC_523t"));
            PlayEntity(game, me, potion, game.Player2.Hero);
            Ok(game.Player2.Hero.Damage == 3 && me.Hero.Armor == 4, "it deals 3 damage and gives 4 Armor");
        }
        {
            var game = Stage(); var me = game.Player1;
            Play(game, me, "VAC_523");
            while (!me.HandZone.IsFull) Add(me, Raptor);
            Settle(game, "once", (n, offer) => 0, new List<string[]>());
            Ok(me.HandZone.All(c => c.Card.Id == Raptor), "a full hand burns the potion");
        }
    }

    private static void Ignis()
    {
        string[] weapons = { "TTN_060t", "TTN_060t1", "TTN_060t2" };
        void Forged(Game game) => game.Player1.GraveyardZone.Add(Entity.FromCard(game.Player1, Cards.FromId("TTN_039t")));
        Bodied("TTN_751", weapons, Forged);
        var none = Stage();
        Play(none, none.Player1, "TTN_751");
        Ok(none.Player1.Choice == null && none.Player1.HandZone.Count == 0, "nothing Forged: no weapon");

        Game Armed(string body, string first, string second, out Weapon weapon, ICharacter aim = null, Game game = null)
        {
            game ??= Stage();
            weapon = (Weapon)Made(game, body, first, second);
            PlayEntity(game, game.Player1, weapon, aim);
            Ok(game.Player1.Hero.Weapon == weapon && weapon.AttackDamage == weapon.Card.ATK && weapon.Durability == weapon.Card.Health, body + " is equipped");
            return game;
        }
        void Hit(Game game, ICharacter at)
        {
            game.Player1.Hero.IsExhausted = false;
            Ok(game.Process(HeroAttackTask.Any(game.Player1, at)), "the hero attacks");
        }
        for (int size = 0; size < 3; size++)
        {
            string at = new[] { "", "t", "t1" }[size];
            {
                var game = Stage();
                game = Armed(weapons[size], "TTN_060t8" + at, "TTN_060t13" + at, out _, game: game);
                int deck = game.Player1.DeckZone.Count;
                Hit(game, game.Player2.Hero);
                Ok(game.Player1.Hero.Armor == 2 << size && game.Player1.DeckZone.Count == deck - size - 1, "Armor and cards after an attack");
            }
            {
                var game = Armed(weapons[size], "TTN_060t10" + at, "TTN_060t7" + at, out var weapon);
                var foe = Summon(game.Player2, Yeti);
                Hit(game, game.Player2.Hero);
                Ok(game.Player1.BoardZone.Count == 1 && game.Player1.BoardZone[0].Card.Cost == 2 << size, "a " + (2 << size) + "-Cost minion comes");
                int health = game.Player2.Hero.Health;
                weapon.Destroy(); game.DeathProcessingAndAuraUpdate();
                Ok(foe.Damage == 1 << size && game.Player2.Hero.Health == health - (1 << size), "its Deathrattle hits every enemy");
            }
            {
                var game = Stage(); var foe = game.Player2.Hero;
                Armed(weapons[size], "TTN_060t12" + at, "TTN_060t4", out _, foe, game);
                Ok(foe.Damage == 2 * (size + 1), "its Battlecry is aimed");
                game.Player1.Hero.Damage = 10;
                Hit(game, foe);
                Ok(game.Player1.Hero.Damage < 10, "Lifesteal heals the hero");
            }
        }
        {
            var game = Armed(weapons[0], "TTN_060t6", "TTN_060t9", out _);
            var foes = Enumerable.Range(0, 3).Select(_ => Summon(game.Player2, Yeti)).ToArray();
            Hit(game, foes[1]);
            Ok(foes.All(f => f.Damage == 2) && game.Player1.Hero.Damage == 0, "adjacent minions are hit and the hero takes nothing");
        }
        {
            var game = Armed(weapons[2], "TTN_060t3", "TTN_060t5", out _);
            var foe = Summon(game.Player2, "EX1_620"); foe.BaseHealth = 50;
            Hit(game, foe);
            Ok(foe.Zone != game.Player2.BoardZone, "Poisonous kills");
            Ok(game.Player1.Options().OfType<HeroAttackTask>().Any(), "Windfury attacks again");
        }
    }

    private static void Kazakusan()
    {
        var treasures = Cards.All.Where(c => c.Id.StartsWith("ONY_005t") && c.Implemented).ToArray();
        Ok(treasures.Length == 16 && treasures.All(c => c[(GameTag)2054] == 1), "sixteen of the official Treasures are implemented: " + treasures.Length);
        Game Dragons(string way)
        {
            var game = Stage(way);
            for (int i = 0; i < 4; i++) { Kill(game, (Minion)Play(game, game.Player1, "NEW1_023")); game.Player1.UsedMana = 0; }
            return game;
        }
        foreach (string way in Ways)
        {
            var game = Dragons(way); var offers = new List<string[]>();
            Play(game, game.Player1, "ONY_005");
            game = Settle(game, way, (n, offer) => n % 3, offers, g =>
            {
                if (offers.Count < 5) Ok(g.Player1.DeckZone.Any(c => c.Card.Id == Raptor), "the old deck stays until the last answer");
            });
            Ok(offers.Count == 5 * Times(way), "Kazakusan asks five times: " + offers.Count);
            var picks = offers.Skip(offers.Count - 5).Select((o, i) => o[(offers.Count - 5 + i) % 3]).ToArray();
            Ok(offers.All(o => o.Length == 3 && o.All(id => treasures.Any(t => t.Id == id))) && picks.Distinct().Count() == 5, "three Treasures each time, none picked twice");
            Ok(game.Player1.DeckZone.Select(c => c.Card.Id).OrderBy(x => x, StringComparer.Ordinal)
                .SequenceEqual(picks.Concat(picks).OrderBy(x => x, StringComparer.Ordinal)), "the deck is two copies of each, " + way);
        }
        var early = Stage();
        Play(early, early.Player1, "ONY_005");
        Ok(early.Player1.Choice == null && early.Player1.DeckZone.All(c => c.Card.Id == Raptor), "without the Dragons the deck stays");
        // Each Treasure can be played from the hand.
        foreach (var treasure in treasures)
        {
            var game = Stage(); var me = game.Player1;
            var foe = Summon(game.Player2, Yeti);
            Add(game.Player2, Yeti);
            var card = Add(me, treasure.Id);
            me.UsedMana = 0;
            Ok(game.Process(PlayCardTask.Any(me, card, treasure.TargetingType == TargetingType.None ? null : foe)), treasure.Id + " " + treasure.Name + " is played");
            if (treasure.Id == "ONY_005ta1" || treasure.Id == "ONY_005tb4") Ok(game.Player2.BoardZone.Count == 0, treasure.Id + " destroys");
            if (treasure.Id == "ONY_005ta3")
            {
                var taunt = Summon(game.Player2, "CS2_179");
                Ok(game.Process(HeroAttackTask.Any(me, taunt)) && taunt.IsSilenced, "The Exorcisor silences the minion it attacks");
            }
            if (treasure.Id == "ONY_005tb13") { Kill(game, (Minion)card); Ok(me.BoardZone.Any(m => m.Card.Id == "ONY_005tb13"), "Wax Rager comes back"); }
        }
    }

    private static void Huntress()
    {
        foreach (string way in Ways)
        {
            var game = Stage(way);
            var foes = Enumerable.Range(0, 4).Select(_ => Summon(game.Player2, "CS2_186").Id).ToArray();
            int hero = game.Player2.Hero.Id;
            var offers = new List<string[]>();
            Play(game, game.Player1, "TOY_101");
            Ok(game.Player1.Choice.ChoiceType == ChoiceType.TARGET && game.Player1.Choice.Choices.Count == 5, "Huntress aims at enemies in play");
            int[] order = { foes[2], hero, foes[0] };
            game = Settle(game, way, (n, offer) => At(order[n % 3]), offers);
            Ok(offers.Count == 3 * Times(way) && offers[1].Length == 4 && offers[2].Length == 3, "three different targets, " + way);
            Ok(order.All(id => ((ICharacter)game.IdEntityDic[id]).Damage == 3 * Times(way)) && ((ICharacter)game.IdEntityDic[foes[1]]).Damage == 0, "only the ones picked are hit");
        }
        {
            var game = Stage();
            Play(game, game.Player1, "TOY_101");
            Settle(game, "once", (n, offer) => 0, new List<string[]>());
            Ok(game.Player2.Hero.Damage == 3, "one enemy, one arrow");
        }
        // Goliath, Sneed's Masterpiece: five rockets at enemy minions, the same one again if you want.
        {
            var game = Stage(); var offers = new List<string[]>();
            var big = Summon(game.Player2, "CS2_186"); Summon(game.Player2, "CS2_186");
            Play(game, game.Player1, "DED_525");
            Settle(game, "once", (n, offer) => At(big.Id) is int at && at >= 0 ? at : 0, offers);
            Ok(offers.Count == 5 && offers.All(o => !o.Contains(game.Player2.Hero.Card.Id)) && big.Zone != game.Player2.BoardZone, "five rockets, the player aims: " + offers.Count);
        }
        {
            var game = Stage();
            Play(game, game.Player1, "DED_525");
            Ok(game.Player1.Choice == null, "no enemy minion, no rocket");
        }
    }

    private static void Jandice()
    {
        foreach (string way in Ways)
            foreach (int pick in new[] { 0, 1 })
            {
                var game = Stage(way); var offers = new List<string[]>();
                Play(game, game.Player1, "SCH_351");
                game = Settle(game, way, (n, offer) => pick, offers, g => Ok(g.Player1.BoardZone.Count == 1 + 2 * offers.Count, "nobody comes before the answer"));
                Ok(offers.Count == Times(way) && offers.All(o => o.Length == 2 && o.All(id => Cards.FromId(id).Cost == 5)), "Jandice shows two 5-Cost minions");
                var pair = offers[0].Select(id => game.Player1.BoardZone.First(m => m.Card.Id == id)).ToArray();
                Ok(pair.All(m => m.AppliedEnchantments.Any(e => e.Card.Id == "SCH_351e")), "both might be the illusion");
                foreach (var minion in pair) { minion.HasDivineShield = false; minion.BaseHealth = 20; }
                End(game);
                for (int i = 0; i < 2; i++)
                {
                    if (pair[i].Zone != game.Player1.BoardZone) continue;
                    Generic.DamageCharFunc(game.Player2.Hero, pair[i], 1, false);
                    game.DeathProcessingAndAuraUpdate();
                    Ok((pair[i].Zone != game.Player1.BoardZone) == (i == pick), "only the one picked dies when it takes damage: " + offers[0][i]);
                }
            }
        var full = Stage();
        for (int i = 0; i < 6; i++) Summon(full.Player1, Raptor);
        Play(full, full.Player1, "SCH_351");
        Settle(full, "once", (n, offer) => 0, new List<string[]>());
        Ok(full.Player1.BoardZone.Count == 7, "a full board");
    }

    private static void SpyOMatic()
    {
        foreach (string way in Ways)
        {
            var game = Stage(way); var offers = new List<string[]>();
            Fill(game.Player2, "CS2_029", "CS2_186", Yeti, "CS2_200", "CS2_032", "EX1_279");
            Play(game, game.Player1, "SW_052t5");
            game = Settle(game, way, (n, offer) => 2, offers);
            Ok(offers.Count == Times(way) && offers.All(o => o.Length == 3 && o.Distinct().Count() == 3), "Spy-o-matic shows three cards of their deck");
            Ok(game.Player2.DeckZone.TopCard.Card.Id == offers.Last()[2] && game.Player2.DeckZone.Count == 6, "the one picked is on top");
        }
        var empty = Stage(); Fill(empty.Player2);
        Play(empty, empty.Player1, "SW_052t5");
        Ok(empty.Player1.Choice == null, "an empty deck shows nothing");
    }

    private static void Jaxon()
    {
        foreach (string way in new[] { "once", "saved", "copied" })
        {
            var game = Stage(way, new[] { "CS2_029", "CS2_186", Yeti, "CS2_200", "CS2_032" }); var me = game.Player1;
            Summon(me, "SW_045");
            var traded = Add(me, "CORE_SW_072");
            me.UsedMana = 0;
            Ok(game.Process(me.Options().First(o => o.PlayerTaskType == PlayerTaskType.TRADE_CARD && o.Source == traded)), "a card is traded");
            Ok(me.Choice != null && me.HandZone.Count == 0 && me.DeckZone.Count == 6, "nothing is drawn before the answer");
            var offers = new List<string[]>();
            game = Settle(game, way, (n, offer) => 1, offers);
            me = game.Player1;
            Ok(offers.Count == 1 && offers[0].Length == 3 && !offers[0].Contains("CORE_SW_072"), "Jaxon offers three other cards of the deck");
            Ok(me.HandZone.Count == 1 && me.HandZone[0].Card.Id == offers[0][1] && me.DeckZone.Count == 5 && me.DeckZone.Any(c => c.Card.Id == "CORE_SW_072"),
                "the one picked is drawn, " + way);
            Ok(me.UsedMana == 1 && game.Process(EndTurnTask.Any(me)), "and the turn goes on");
        }
        var plain = Stage(); var p = plain.Player1;
        var card = Add(p, "CORE_SW_072"); p.UsedMana = 0;
        plain.Process(p.Options().First(o => o.PlayerTaskType == PlayerTaskType.TRADE_CARD && o.Source == card));
        Ok(p.Choice == null && p.HandZone.Count == 1, "without him a trade just draws");
    }

    private static void Zombeast()
    {
        foreach (string way in Ways)
        {
            var game = Stage(way); var offers = new List<string[]>();
            Play(game, game.Player1, "RLK_821");
            int hand = game.Player1.HandZone.Count;
            game = Settle(game, way, (n, offer) => 2, offers);
            Ok(offers.Count == 2 * Times(way) && offers.All(o => o.Length == 3), "Scourge Tamer asks for two Beasts");
            var made = game.Player1.HandZone[hand];
            var (first, second) = (Cards.FromId(offers[0][2]), Cards.FromId(offers[1][2]));
            Ok(made.Card.Id == "ICC_828t" && made.Card.ATK == first.ATK + second.ATK && made.Card.Health == first.Health + second.Health, "and stitches them");
        }
    }

    private static void SecondTargets()
    {
        foreach (bool naga in new[] { false, true })
        {
            var game = Stage(); var me = game.Player1;
            var foes = Enumerable.Range(0, 3).Select(_ => Summon(game.Player2, Yeti)).ToArray();
            var nets = Add(me, "TSC_023");
            if (naga) Play(game, me, "TSC_827");
            var offers = new List<string[]>();
            PlayEntity(game, me, nets, foes[0]);
            Settle(game, "once", (n, offer) => At(foes[2].Id), offers);
            Ok(offers.Count == (naga ? 1 : 0) && foes[0].Damage == 2 && foes[1].Damage == 0 && foes[2].Damage == (naga ? 2 : 0), "Barbed Nets: the second target is chosen");
        }
        foreach (string way in new[] { "once", "saved", "copied" })
        {
            var game = Stage(way); var me = game.Player1;
            var ids = Enumerable.Range(0, 3).Select(_ => Summon(game.Player2, Yeti).Id).ToArray();
            var offers = new List<string[]>();
            Play(game, me, "ETC_316", (Minion)game.IdEntityDic[ids[0]]);
            game = Settle(game, way, (n, offer) => At(ids[2]), offers);
            Ok(offers.Count == 1 && ids.Select(id => ((Minion)game.IdEntityDic[id]).Damage).SequenceEqual(new[] { 4, 0, 4 }), "Fight Over Me: both fighters are chosen");
        }
    }

    // The boss plays them and answers by itself.
    private static void Boss()
    {
        foreach (string id in new[] { "BAR_079", "VAC_523", "TTN_751", "ONY_005", "TOY_101", "DED_525", "SCH_351", "SW_052t5", "SW_045", "RLK_821", "ETC_316", "TSC_023" })
        {
            var game = Stage(); var me = game.Player1;
            Summon(game.Player2, Yeti); Summon(game.Player2, Yeti);
            if (id == "TTN_751") me.GraveyardZone.Add(Entity.FromCard(me, Cards.FromId("TTN_039t")));
            if (id == "ONY_005") for (int i = 0; i < 4; i++) Kill(game, (Minion)Play(game, me, "NEW1_023"));
            IPlayable card = null;
            if (id == "SW_045")
            {
                Summon(me, id);
                var traded = Add(me, "CORE_SW_072");
                me.UsedMana = 9;
                Ok(game.Process(me.Options().First(o => o.PlayerTaskType == PlayerTaskType.TRADE_CARD && o.Source == traded)), "the boss trades");
            }
            else
            {
                card = Add(me, id);
                me.UsedMana = 0;
                var aim = card.Card.TargetingType == TargetingType.None ? null : game.Player2.BoardZone[0];
                if (id == "TSC_023") card[GameTag.TAG_SCRIPT_DATA_NUM_2] = 0;
                Ok(game.Process(PlayCardTask.Any(me, card, aim)), id + " is played by the boss");
            }
            int index = 0, steps = 0, answers = 0;
            while (game.CurrentPlayer == me && game.State == State.RUNNING)
            {
                Ok(++steps < 40, id + ": the boss ends its turn");
                if (me.Choice != null) answers++;
                var (task, _) = BotDriver.Decide(game, me.PlayerId, DeckStyle.Value,
                    view => PilotDecision.From(BotSearch.Choose(view, new BotBudget(1, 3, 32, int.MaxValue))), ref index, new DriverOptions());
                if (task is ChooseTask choose) PlayerDecisionProof.Answer(game, choose.Choices.Single());
                else Ok(game.Process(task), id + ": the boss's " + task + " is legal");
            }
            Ok(answers > 0 || id == "TSC_023", id + ": the boss answered " + answers);
        }
    }
}
