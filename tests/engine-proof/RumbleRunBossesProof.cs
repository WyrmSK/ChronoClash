using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using SabberStoneCore.Tasks.SimpleTasks;
using static Core2026Proof;

// Rastakhan's Rumble Run champions and Shrines for the SoloStone remix run (remix/bosses/rastakhan.md): the Shrine's life
// cycle (it sleeps 3 of its owner's turns and wakes up) and one check per Shrine. The champion is player 2 with its Shrine
// in play, the player a Mage with Chillwind Yetis; the champion's deck is River Crocolisks.
internal static class RumbleRunBossesProof
{
    private const string Yeti = "CS2_182", Wisp = "CS2_231", Croc = "CS2_120", Fireball = "CS2_029", Moonfire = "CS2_008";

    private static void Check(bool value, string message) => Core2026Proof.Check(value, "rumble run: " + message);

    // A champion with its Shrine, on the champion's turn with 10 mana.
    private static Game Champion(string hero, string shrine, int seed = 11)
    {
        Game game = DungeonRunRound1Proof.Fight(hero, seed, new[] { shrine });
        Check(game.Player2.BoardZone.Count(m => m.Card.Id == shrine) == 1, hero + " starts with " + shrine);
        End(game);
        Mana(game.Player2);
        return game;
    }

    private static void Mana(Controller player) { player.BaseMana = 10; player.UsedMana = 0; player.OverloadOwed = 0; player.OverloadLocked = 0; }

    private static void NextTurn(Game game) { End(game); Mana(game.CurrentPlayer); }

    private static Minion ShrineOf(Controller player, string id) => player.BoardZone.FirstOrDefault(m => m.Card.Id == id);

    private static bool AttackOption(Controller player, Minion attacker) =>
        player.Options().Any(t => t.PlayerTaskType == PlayerTaskType.MINION_ATTACK && t.Source?.Id == attacker.Id);

    [GroupProof("rumble-run-bosses")]
    internal static void Run()
    {
        LifeCycle();
        StartingSleep849();
        EveryShrineSleeps();
        ShrinesCanAttack();
        Voone();
        Zentimo();
        Hooktusk();
        Thekal();
        ZulJin();
        Loti();
        Jeklik();
        Malacrass();
        Talanji();
    }

    private static void LifeCycle()
    {
        // A Shrine that dies sleeps (its "t" form, Untouchable) and wakes up at the start of its owner's third turn after.
        Game game = Champion("TRLA_200h", "TRLA_171");
        var shrine = ShrineOf(game.Player2, "TRLA_171");
        Check(shrine.AttackDamage == 0 && shrine.Health == 5, "Akali's Horn: a 0/5");
        Kill(game, shrine);
        var sleeper = ShrineOf(game.Player2, "TRLA_171t");
        Check(sleeper != null && sleeper.Untouchable && game.Player2.BoardZone.Count == 1, "a dead Shrine sleeps in its slot");
        NextTurn(game);
        NextTurn(game);
        Check(ShrineOf(game.Player2, "TRLA_171t") != null, "one of its owner's turns: still asleep");
        NextTurn(game);
        NextTurn(game);
        Check(ShrineOf(game.Player2, "TRLA_171t") != null, "two turns: still asleep");
        NextTurn(game);
        NextTurn(game);
        var back = ShrineOf(game.Player2, "TRLA_171");
        Check(back != null && back.Health == 5 && ShrineOf(game.Player2, "TRLA_171t") == null, "three turns: the Shrine is back, at full Health");
    }

    // remix 8.49 (the user, live: the sleeping Shrine's counter never moved and it woke with no animation), 8.51 (the user's
    // decision of 15/12: the opening sleep back to the printed three turns; the "3/7" on the sleeping Shrine). A champion's
    // starting Shrine sleeps three of its owner's turns, as one that dies, and wakes at the start of the third. Its counter is
    // its printed ENCHANTMENT_BANNER_TEXT (a CLIENT_STRING id: "Turns until this revives: N" is string N), 3, then 2, then 1,
    // and each tick is a plain tag change: no TRIGGER block of the sleeper, whose client trigger effect 0 is a progress counter
    // that shows its placeholder "3/7". Its wake is one TRIGGER block of the sleeper on the CardDef's wake effect (index 1),
    // with the CHANGE_ENTITY into the Shrine and the Transform stand-in FX; the awake Shrine has no banner.
    private static void StartingSleep849()
    {
        Check(RumbleRunBosses.SleepTurns == 3 && RumbleRunBosses.WakeEffectIndex == 1, "a Shrine sleeps 3 turns and wakes on effect 1");
        foreach (var (_, id, _) in RumbleRunBosses.Shrines)
        {
            Game game = DungeonRunRound1Proof.Fight("TRLA_200h", 11, new[] { id + "t" });
            var sleeper = ShrineOf(game.Player2, id + "t");
            Check(sleeper != null && sleeper.IsDormant && DormantRules.TurnsRemaining(sleeper) == 3, id + "t starts asleep for 3 turns");
            Check(sleeper[GameTag.ENCHANTMENT_BANNER_TEXT] == 3 && sleeper[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0,
                id + "t: before its owner's first turn the banner reads 3 (" + sleeper[GameTag.ENCHANTMENT_BANNER_TEXT] + ")");
            for (int owner = 1; owner <= 2; owner++)
            {
                int from = game.PowerHistory.Full.Count;
                End(game); // the player's turn ends: the champion's turn `owner` starts
                var tick = game.PowerHistory.Full.Skip(from).ToList();
                Check(!tick.Any(e => e is SabberStoneCore.Kettle.PowerHistoryBlockStart b && b.Source == sleeper.Id),
                    id + "t: its owner's turn " + owner + " ticks with no block of the sleeper (no progress counter, no \"3/7\")");
                Check(sleeper.IsDormant && sleeper.Card.Id == id + "t" && DormantRules.TurnsRemaining(sleeper) == 3 - owner,
                    id + "t: asleep at its owner's turn " + owner);
                Check(sleeper[GameTag.ENCHANTMENT_BANNER_TEXT] == 3 - owner && sleeper[GameTag.TAG_SCRIPT_DATA_NUM_1] == owner,
                    id + "t: at its owner's turn " + owner + " the banner reads " + (3 - owner) + " (" + sleeper[GameTag.ENCHANTMENT_BANNER_TEXT] + ")");
                End(game);
            }
            int start = game.PowerHistory.Full.Count;
            End(game); // the champion's third turn
            Check(sleeper.Card.Id == id && !sleeper.IsDormant && ShrineOf(game.Player2, id + "t") == null, id + " wakes at the start of its owner's 3rd turn");
            Check(sleeper[GameTag.ENCHANTMENT_BANNER_TEXT] == 0, id + ": the awake Shrine has no banner");
            var h = game.PowerHistory.Full.Skip(start).ToList();
            int wake = h.FindIndex(e => e is SabberStoneCore.Kettle.PowerHistoryBlockStart b && b.BlockType == BlockType.TRIGGER && b.Source == sleeper.Id);
            int change = h.FindIndex(e => e is SabberStoneCore.Kettle.PowerHistoryChangeEntity c && c.Entity.Id == sleeper.Id);
            Check(wake >= 0 && ((SabberStoneCore.Kettle.PowerHistoryBlockStart)h[wake]).EffectIndex == RumbleRunBosses.WakeEffectIndex,
                id + ": the wake TRIGGER plays the sleeping form's wake effect (EffectIndex 1)");
            int depth = 0; bool own = true;
            for (int i = wake + 1; wake >= 0 && i < change; i++)
            {
                if (h[i] is SabberStoneCore.Kettle.PowerHistoryBlockStart) { depth++; own = false; }
                else if (h[i] is SabberStoneCore.Kettle.PowerHistoryBlockEnd && --depth < 0) { own = false; break; }
            }
            Check(wake >= 0 && change > wake && own, id + ": the CHANGE_ENTITY into the Shrine is a row of the sleeper's own wake TRIGGER block, with no nested block");
            Check(h.Skip(wake).Take(change - wake).OfType<SabberStoneCore.Kettle.PowerHistorySubSpellStart>().Any(),
                id + ": the wake plays the Transform stand-in (a SUB_SPELL_START before the CHANGE_ENTITY)");
            // Back asleep after a death: three turns, banner 3.
            Kill(game, sleeper);
            var again = ShrineOf(game.Player2, id + "t");
            Check(again != null && DormantRules.TurnsRemaining(again) == 3 && again[GameTag.TAG_SCRIPT_DATA_NUM_1] == 0
                && again[GameTag.ENCHANTMENT_BANNER_TEXT] == 3, id + ": a Shrine that dies sleeps the printed 3 turns, banner 3");
        }
    }

    // 8.33 (8.23 bug 21 again): every Shrine's sleeping form is Dormant (DormantRules), in the dead Shrine's slot, for three of
    // its owner's turns, with its text counting the turns slept; it cannot be attacked or targeted; it wakes up as its Shrine in
    // the same entity, at full Health, and that Shrine falls asleep again when it dies again. The Shrine dies on the player's
    // turn, as in the reported fight (Resonance Coil on Shirvallah's Vengeance).
    private static void EveryShrineSleeps()
    {
        Check(RumbleRunBosses.Shrines.Count == 28, "28 Shrines");
        foreach (var (_, id, _) in RumbleRunBosses.Shrines)
        {
            Game game = Champion("TRLA_203h", id);
            End(game);
            var shrine = ShrineOf(game.Player2, id);
            int slot = shrine.ZonePosition, count = game.Player2.BoardZone.Count, health = shrine.Health;
            for (int fall = 1; fall <= 2; fall++)
            {
                string name = id + " fall " + fall;
                Kill(game, shrine);
                var sleeper = ShrineOf(game.Player2, id + "t");
                Check(sleeper != null && sleeper.ZonePosition == slot && game.Player2.BoardZone.Count == count,
                    name + ": its sleeping form holds its slot");
                for (int slept = 0; slept < 3; slept++)
                {
                    Check(sleeper.IsDormant && sleeper.Untouchable && sleeper.Card.Id == id + "t" && sleeper.Zone == game.Player2.BoardZone,
                        name + ": Dormant after " + slept + " of its owner's turns");
                    Check(DormantRules.TurnsRemaining(sleeper) == 3 - slept && sleeper[GameTag.TAG_SCRIPT_DATA_NUM_1] == slept,
                        name + ": " + (3 - slept) + " turns left, text counts " + slept + " slept");
                    if (game.CurrentPlayer == game.Player1)
                        Check(!game.Player1.Options().Any(t => t.Target?.Id == sleeper.Id), name + ": nothing can attack or target it");
                    End(game);
                    End(game);
                }
                Check(sleeper.Card.Id == id && !sleeper.IsDormant && !sleeper.Untouchable && sleeper.Health == health
                    && sleeper.ZonePosition == slot && ShrineOf(game.Player2, id + "t") == null,
                    name + ": back as the Shrine in the same entity and slot, at full Health");
                shrine = sleeper;
            }
        }
    }

    // A Shrine has no CANT_ATTACK in the client's card data and no "can't attack" in its keyword ("Revives in 3 turns after
    // dying"); Akali's Champion and Bonds of Balance give Shrines Attack to fight with. A Shrine with Attack attacks.
    private static void ShrinesCanAttack()
    {
        foreach (var (_, id, _) in RumbleRunBosses.Shrines)
            Check(!Cards.FromId(id).CantAttack && Cards.FromId(id)[GameTag.CANT_ATTACK] == 0, id + " can attack");
        Game game = Champion("TRLA_200h", "TRLA_104");
        game.Player2.Hero.Armor = 3;
        game.DeathProcessingAndAuraUpdate();
        var champion = ShrineOf(game.Player2, "TRLA_104");
        champion.IsExhausted = false;
        Check(AttackOption(game.Player2, champion), "Akali's Champion with 3 Armor can attack");
    }

    private static void Voone()
    {
        // Akali's Horn: a minion that Overkills can attack again.
        Game horn = Champion("TRLA_200h", "TRLA_171");
        var croc = Summon(horn.Player2, Croc);
        Summon(horn.Player1, Wisp);
        Attack(horn, croc, horn.Player1.BoardZone.First());
        Check(AttackOption(horn.Player2, croc), "Akali's Horn: after an Overkill the minion can attack again");

        // Akali's War Drum: after you summon your first Dragon each turn, Dragons in your hand cost (1) less.
        Game drum = Champion("TRLA_200h", "TRLA_170");
        var drake = Add(drum.Player2, "EX1_284");
        int cost = drake.Cost;
        Summon(drum.Player2, "EX1_284");
        Check(drake.Cost == cost - 1, "Akali's War Drum: a Dragon in hand costs 1 less");
        Summon(drum.Player2, "EX1_284");
        Check(drake.Cost == cost - 1, "Akali's War Drum: a second Dragon in the same turn does not count");
        NextTurn(drum);
        NextTurn(drum);
        Summon(drum.Player2, "EX1_284");
        Check(drake.Cost == cost - 2, "Akali's War Drum: the first Dragon of the next turn counts again");

        // Akali's Champion: its Attack is your Armor.
        Game champion = Champion("TRLA_200h", "TRLA_104");
        champion.Player2.Hero.Armor = 6;
        champion.DeathProcessingAndAuraUpdate();
        Check(ShrineOf(champion.Player2, "TRLA_104").AttackDamage == 6, "Akali's Champion: Attack equals Armor");
    }

    private static void Zentimo()
    {
        // Krag'wa's Grace: spells cost (2) less.
        Game grace = Champion("TRLA_201h", "TRLA_155");
        var fireball = Add(grace.Player2, Fireball);
        grace.DeathProcessingAndAuraUpdate();
        Check(fireball.Cost == 2, "Krag'wa's Grace: Fireball costs 2");

        // Krag'wa's Lure: after you Overload, your minions gain that much Attack.
        Game lure = Champion("TRLA_201h", "TRLA_109");
        var croc = Summon(lure.Player2, Croc);
        Play(lure, lure.Player2, "EX1_238", lure.Player1.Hero);
        Check(croc.AttackDamage == 3, "Krag'wa's Lure: Overload (1) gives +1 Attack");

        // Tribute from the Tides: Battlecries repeat (the engine's one extra time).
        Game tides = Champion("TRLA_201h", "TRLA_154");
        tides.DeathProcessingAndAuraUpdate();
        Check(tides.Player2.ExtraBattlecry, "Tribute from the Tides: Battlecries repeat");
    }

    private static void Hooktusk()
    {
        // Bottled Terror: other minions have Stealth; Deathrattle: your minions get +2 Attack.
        Game terror = Champion("TRLA_202h", "TRLA_106");
        var croc = Summon(terror.Player2, Croc);
        Check(croc.HasStealth && !ShrineOf(terror.Player2, "TRLA_106").HasStealth, "Bottled Terror: the other minion has Stealth");
        Kill(terror, ShrineOf(terror.Player2, "TRLA_106"));
        Check(croc.AttackDamage == 4, "Bottled Terror: Deathrattle gives +2 Attack");
        Check(ShrineOf(terror.Player2, "TRLA_106t") != null, "Bottled Terror sleeps after its Deathrattle");

        // Treasure from Below: at the start of your turn, steal the top card of the enemy deck; it costs (2) less.
        Game treasure = Champion("TRLA_202h", "TRLA_186");
        int deck = treasure.Player1.DeckZone.Count;
        NextTurn(treasure);
        NextTurn(treasure);
        var stolen = treasure.Player2.HandZone.FirstOrDefault(p => p.Card.Id == Yeti);
        Check(stolen != null && stolen.Cost == 2 && treasure.Player1.DeckZone.Count == deck - 2, "Treasure from Below: a stolen Yeti costing 2");

        // Pirate's Mark: a spell is cast again on the same target.
        Game mark = Champion("TRLA_202h", "TRLA_187");
        int health = mark.Player1.Hero.Health;
        Play(mark, mark.Player2, Fireball, mark.Player1.Hero);
        Check(mark.Player1.Hero.Health == health - 12, "Pirate's Mark: Fireball twice");
    }

    private static void Thekal()
    {
        // Shirvallah's Grace: a spell cast on a friendly minion is cast again on the Shrine.
        Game grace = Champion("TRLA_203h", "TRLA_138");
        var croc = Summon(grace.Player2, Croc);
        Play(grace, grace.Player2, "CS2_092", croc);
        var shrine = ShrineOf(grace.Player2, "TRLA_138");
        Check(croc.AttackDamage == 6 && shrine.AttackDamage == 4 && shrine.Health == 9, "Shirvallah's Grace: Blessing of Kings on the Shrine too");

        // Shirvallah's Vengeance: after your hero takes damage, 5 damage to the enemy hero.
        Game vengeance = DungeonRunRound1Proof.Fight("TRLA_203h", 11, new[] { "TRLA_137" });
        int health = vengeance.Player1.Hero.Health;
        Play(vengeance, vengeance.Player1, Moonfire, vengeance.Player2.Hero);
        Check(vengeance.Player1.Hero.Health == health - 5, "Shirvallah's Vengeance: 5 back to the enemy hero");

        // Shirvallah's Protection: a friendly minion that survives damage gets Divine Shield.
        Game protection = DungeonRunRound1Proof.Fight("TRLA_203h", 11, new[] { "TRLA_105" });
        var guarded = Summon(protection.Player2, Croc);
        Play(protection, protection.Player1, Moonfire, guarded);
        Check(guarded.Health == 2 && guarded.HasDivineShield, "Shirvallah's Protection: Divine Shield after surviving");
    }

    private static void ZulJin()
    {
        // Halazzi's Guise: a summoned Beast gains Rush, Taunt or Poisonous.
        Game guise = Champion("TRLA_204h", "TRLA_163");
        var croc = Summon(guise.Player2, Croc);
        Check(croc.HasTaunt || croc[GameTag.RUSH] == 1 || croc.Poisonous, "Halazzi's Guise: the Crocolisk has Rush, Taunt or Poisonous");

        // Halazzi's Hunt: Overkill makes the cards in your hand cost (1) less.
        Game hunt = Champion("TRLA_204h", "TRLA_162");
        var attacker = Summon(hunt.Player2, Croc);
        var fireball = Add(hunt.Player2, Fireball);
        Summon(hunt.Player1, Wisp);
        Attack(hunt, attacker, hunt.Player1.BoardZone.First());
        Check(fireball.Cost == 3, "Halazzi's Hunt: Overkill, Fireball costs 3");

        // Halazzi's Trap: after you cast a spell, a random Hunter Secret.
        Game trap = Champion("TRLA_204h", "TRLA_110");
        Play(trap, trap.Player2, Moonfire, trap.Player1.Hero);
        Check(trap.Player2.SecretZone.Count == 1 && trap.Player2.SecretZone.First().Card.Class == CardClass.HUNTER, "Halazzi's Trap: a Hunter Secret");
    }

    private static void Loti()
    {
        // Bonds of Balance: at the end of your turn, the Shrine gains your hero's Attack.
        Game bonds = Champion("TRLA_205h", "TRLA_116");
        var shrine = ShrineOf(bonds.Player2, "TRLA_116");
        var shapeshift = bonds.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(bonds.Process(shapeshift), "Shapeshift accepted");
        End(bonds);
        Check(shrine.AttackDamage == 1, "Bonds of Balance: +1 Attack from Shapeshift");

        // Gonk's Mark: summoned minions get +1/+1.
        Game mark = Champion("TRLA_205h", "TRLA_115");
        var croc = Summon(mark.Player2, Croc);
        Check(croc.AttackDamage == 3 && croc.Health == 4, "Gonk's Mark: +1/+1");

        // Gonk's Armament: gaining Armor refreshes the Mana Crystals.
        Game armament = Champion("TRLA_205h", "TRLA_112");
        armament.Player2.UsedMana = 5;
        var power = armament.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(armament.Process(power) && armament.Player2.UsedMana == 0, "Gonk's Armament: Shapeshift's Armor refreshes the mana");
    }

    private static void Jeklik()
    {
        // Blood Pact: spells cost Health.
        Game pact = Champion("TRLA_206h", "TRLA_113");
        var fireball = Add(pact.Player2, Fireball);
        pact.DeathProcessingAndAuraUpdate();
        int health = pact.Player2.Hero.Health;
        var cast = pact.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == fireball.Id && t.Target?.Id == pact.Player1.Hero.Id);
        Check(pact.Process(cast) && pact.Player2.UsedMana == 0 && pact.Player2.Hero.Health == health - 4, "Blood Pact: Fireball costs 4 Health");

        // Dark Reliquary: a discard summons a random Demon.
        Game reliquary = Champion("TRLA_206h", "TRLA_178");
        Add(reliquary.Player2, Croc);
        new DiscardTask(EntityType.HAND).Process(reliquary, reliquary.Player2, reliquary.Player2.Hero, null);
        reliquary.DeathProcessingAndAuraUpdate();
        Check(reliquary.Player2.BoardZone.Any(m => m.IsRace(Race.DEMON)), "Dark Reliquary: a Demon");

        // Hir'eek's Hunger: on your turn, your hero's damage goes to the enemy hero.
        Game hunger = Champion("TRLA_206h", "TRLA_179");
        int own = hunger.Player2.Hero.Health, enemy = hunger.Player1.Hero.Health;
        var tap = hunger.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER);
        Check(hunger.Process(tap), "Life Tap accepted");
        Check(hunger.Player2.Hero.Health == own && hunger.Player1.Hero.Health == enemy - 2, "Hir'eek's Hunger: Life Tap hits the enemy hero");

        // Run-sim seed 345: Eye for an Eye answers the redirected hit, Hir'eek's Hunger sends that back, and the Secret, still
        // in play until its effect ends, fired again inside itself until the process ran out of stack. A Secret fires once.
        Game eye = Champion("TRLA_206h", "TRLA_179");
        var secret = (Spell)Entity.FromCard(eye.Player1, Cards.FromId("EX1_132"));
        eye.Player1.SecretZone.Add(secret); secret.Power.Trigger.Activate(secret);
        own = eye.Player2.Hero.Health; enemy = eye.Player1.Hero.Health;
        Check(eye.Process(eye.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER)), "Life Tap into Eye for an Eye accepted");
        Check(secret.Zone == eye.Player1.GraveyardZone && eye.Player2.Hero.Health == own && eye.Player1.Hero.Health == enemy - 4
            && eye.State != State.COMPLETE, "Eye for an Eye fires once against Hir'eek's Hunger: its hit comes back once and the game goes on");
    }

    private static void Malacrass()
    {
        // Jan'alai's Flame: the Hero Power costs (0) and is refreshed when it kills a minion.
        Game flame = Champion("TRLA_207h", "TRLA_128");
        var wisp = Summon(flame.Player1, Wisp);
        Check(flame.Player2.Hero.HeroPower.Cost == 0, "Jan'alai's Flame: the Hero Power costs 0");
        var blast = flame.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == wisp.Id);
        Check(flame.Process(blast) && !flame.Player2.Hero.HeroPower.IsExhausted, "Jan'alai's Flame: a kill refreshes the Hero Power");
        var face = flame.Player2.Options().First(t => t.PlayerTaskType == PlayerTaskType.HERO_POWER && t.Target?.Id == flame.Player1.Hero.Id);
        Check(flame.Process(face) && flame.Player2.Hero.HeroPower.IsExhausted, "Jan'alai's Flame: no kill, no refresh");

        // Jan'alai's Mantle: Spell Damage +1 for each spell in your hand.
        Game mantle = Champion("TRLA_207h", "TRLA_108");
        Add(mantle.Player2, Moonfire);
        Add(mantle.Player2, Moonfire);
        mantle.DeathProcessingAndAuraUpdate();
        Check(ShrineOf(mantle.Player2, "TRLA_108").SpellPower == 2 && mantle.Player2.CurrentSpellPower == 2,
            "Jan'alai's Mantle: two spells in hand, Spell Damage +2");
        int health = mantle.Player1.Hero.Health;
        Play(mantle, mantle.Player2, Fireball, mantle.Player1.Hero);
        Check(mantle.Player1.Hero.Health == health - 8, "Jan'alai's Mantle: two spells left in hand, Fireball for 8: " + (health - mantle.Player1.Hero.Health));

        // Jan'alai's Progeny: freezing a character puts a Frostfire into your hand.
        Game progeny = Champion("TRLA_207h", "TRLA_129");
        Play(progeny, progeny.Player2, "CS2_024", progeny.Player1.Hero);
        var frostfire = progeny.Player2.HandZone.FirstOrDefault(p => p.Card.Id == "TRLA_129s");
        Check(frostfire != null, "Jan'alai's Progeny: a Frostfire");
        health = progeny.Player1.Hero.Health;
        PlayEntity(progeny, progeny.Player2, frostfire, progeny.Player1.Hero);
        Check(progeny.Player1.Hero.Health == health - 1, "Frostfire: 1 damage");
    }

    private static void Talanji()
    {
        // Bwonsamdi's Tome: after you cast a spell, a random Priest spell.
        Game tome = Champion("TRLA_208h", "TRLA_146");
        int hand = tome.Player2.HandZone.Count;
        Play(tome, tome.Player2, Moonfire, tome.Player1.Hero);
        // A multi-class card can list Priest without a Priest Class: ask the match's own Priest spell pool.
        var priestSpells = RandomCardTask.GetCardList(ShrineOf(tome.Player2, "TRLA_146"), CardType.SPELL, CardClass.PRIEST);
        Check(tome.Player2.HandZone.Count == hand + 1 && priestSpells.Contains(tome.Player2.HandZone.Last().Card),
            "Bwonsamdi's Tome: a Priest spell");

        // Bwonsamdi's Covenant: healing the champion's enemies damages them.
        Game covenant = DungeonRunRound1Proof.Fight("TRLA_208h", 11, new[] { "TRLA_147" });
        covenant.Player1.Hero.Damage = 10;
        int health = covenant.Player1.Hero.Health;
        Play(covenant, covenant.Player1, "CS2_007", covenant.Player1.Hero);
        Check(covenant.Player1.Hero.Health == health - 8, "Bwonsamdi's Covenant: Healing Touch deals 8 to the player");
        covenant.Player2.Hero.Damage = 10;
        Play(covenant, covenant.Player1, "CS2_007", covenant.Player2.Hero);
        Check(covenant.Player2.Hero.Damage == 2, "Bwonsamdi's Covenant: the champion's own side still heals");

        // Bwonsamdi's Sanctum: Deathrattles trigger two more times.
        Game sanctum = Champion("TRLA_208h", "TRLA_114");
        var gnome = Summon(sanctum.Player2, "EX1_029");
        sanctum.DeathProcessingAndAuraUpdate();
        health = sanctum.Player1.Hero.Health;
        Kill(sanctum, gnome);
        Check(sanctum.Player1.Hero.Health == health - 6, "Bwonsamdi's Sanctum: Leper Gnome three times");
    }
}
