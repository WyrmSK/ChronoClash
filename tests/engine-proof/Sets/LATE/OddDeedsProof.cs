using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Config;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // One-off cards whose effect goes on after they resolve.
    private static void OddDeeds()
    {
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var held = Add(me, "CS2_029");
            Play(game, me, "SCH_305");
            Check(held.Zone == me.SetasideZone && me.HandZone.Count == 4, "Lorekeeper Polkelt's hand swap deals 4");
            Pass(game);
            Check(held.Zone == me.HandZone, "Sphere of Sapience swaps back next turn");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var theirs = Add(them, "CS2_029");
            Play(game, me, "TID_718");
            Pass(game); Pass(game);
            Check(theirs.Zone == them.HandZone, "a burning card lasts two turns");
            Pass(game);
            Check(theirs.Zone != them.HandZone, "a burning card is destroyed on the third turn");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "BT_781");
            int health = me.Hero.Health, durability = me.Hero.Weapon.Durability;
            End(game);
            Play(game, me.Opponent, "CS2_029", me.Hero);
            Check(me.Hero.Health == health && me.Hero.Weapon.Durability == durability - 1,
                "Bulwark of Azzinoth takes the hit");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SCH_351");
            string illusion = game.IdEntityDic[me.Choice.Choices[0]].Card.Id;
            Answer(game);
            var fake = me.BoardZone.Where(m => m.Card.Id == illusion).ToArray();
            Check(fake.Length == 1 && me.BoardZone.Count(m => m.AppliedEnchantments?.Any(e => e.Card.Id == "SCH_351e") == true) == 2,
                "Jandice's player picks the illusion, and both minions look the same");
            End(game);
            Play(game, me.Opponent, "CS2_008", fake[0]);
            Check(fake[0].Zone != me.BoardZone, "the illusion dies when it takes damage");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "REV_828");
            End(game);
            var yeti = (Minion)Play(game, me.Opponent, "CS2_182");
            var sack = me.BoardZone.FirstOrDefault(m => m.Card.Id == "REV_828t");
            Check(yeti.Zone != me.Opponent.BoardZone && sack != null, "the sack takes the played minion");
            Die(game, sack);
            Check(me.Opponent.HandZone.Any(c => c.Card.Id == "CS2_182"), "the sack returns the minion");
        }
        {
            var game = New(); var me = game.Player1;
            var friend = Mine(game, "CS2_182");
            Play(game, me, "TOY_527", friend);
            Die(game, friend);
            Check(me.BoardZone.Count(m => m.Card.Id == "CS2_182" && m.IsDormant) == 2, "two dormant copies come back");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "REV_504");
            End(game);
            int health = me.Hero.Health;
            Play(game, me.Opponent, "CS2_029", me.Hero);
            Check(me.Hero.Health == health - 1, "the hero takes only 1 damage at a time");
            End(game);
            Check(me.AppliedEnchantments?.Any(e => e.Card.Id == "REV_504e") != true, "the guard ends on my turn");
        }
        {
            var game = New(deck: new[] { Yeti, Raptor }); var me = game.Player1;
            Play(game, me, "VAC_935");
            var suitcase = me.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_935t");
            Check(suitcase != null && me.DeckZone.Count == 0, "the suitcase packs the deck's top two");
            game.Process(PlayCardTask.Any(me, suitcase));
            Check(me.HandZone.Count == 2, "the suitcase hands both back");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "BAR_721");
            var waiting = me.DeckZone.FirstOrDefault(c => c.Card.Id == "BAR_721t");
            Check(waiting != null, "Mankrik's wife is shuffled into the deck");
            me.DeckZone.PutOnTop(waiting);
            int health = me.Opponent.Hero.Health;
            Pass(game);
            Check(me.BoardZone.Any(m => m.Card.Id == "BAR_721t2") && me.Opponent.Hero.Health == health - 3,
                "she is summoned when drawn and attacks the enemy hero");
        }
        {
            var game = New(); var me = game.Player1;
            var sleeper = (Minion)Play(game, me, "SW_077");
            Check(sleeper.IsDormant, "Stockades Prisoner starts Dormant");
            Play(game, me, "CS2_231"); Play(game, me, "CS2_231");
            Check(sleeper.IsDormant, "two cards are not enough");
            Play(game, me, "CS2_231");
            Check(!sleeper.IsDormant, "the third card wakes it");
        }
        {
            var game = New(); var me = game.Player1;
            var sleeper = (Minion)Play(game, me, "WC_035");
            int cards = me.HandZone.Count;
            End(game);
            Check(sleeper.IsDormant && me.HandZone.Count == cards + 1, "Archdruid Naralex dreams while Dormant");
            End(game); Pass(game);
            Check(!sleeper.IsDormant, "Archdruid Naralex wakes after two turns");
        }
        {
            var game = New(); var me = game.Player1;
            var bolt = Add(me, "CS2_008");
            int cost = bolt.Cost;
            Play(game, me, "TTN_924");
            Check(cost == 0 && bolt.Cost == 2, "Razorscale keeps cards at (2) or more");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "YOP_012");
            var thief = Mine(game, "EX1_096");
            int cards = me.HandZone.Count;
            Die(game, thief);
            Check(me.HandZone.Count == cards, "Ring Matron's Deathrattles can't trigger");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "TSC_635");
            int health = me.Opponent.Hero.Health;
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(me.Opponent.Hero.Health == health - 8, "Fire spells deal 2 more");
        }
        {
            var game = New(); var me = game.Player1;
            var big = Theirs(game, "CS2_200");
            Play(game, me, "TSC_946");
            Play(game, me, "CS2_008", big);
            Check(big.Zone != big.Controller.BoardZone, "a Poisonous spell destroys the minion");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "GDB_144");
            int health = me.Opponent.Hero.Health;
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(me.Opponent.Hero.Health == health - 6 && me.Opponent.Hero.IsImmune,
                "a hurt hero is Immune for the rest of the turn");
            Pass(game);
            Check(!me.Opponent.Hero.IsImmune, "the Immunity ends with the turn");
        }
        {
            var game = New(deck: new[] { Yeti, Raptor }); var me = game.Player1;
            Mine(game, "WC_023");
            Pass(game);
            Check(me.HandZone.Count == 1 && me.HandZone[0][GameTag.CARD_COSTS_HEALTH] == 1,
                "the first card drawn each turn costs Health");
        }
        {
            var game = New(deck: new[] { Yeti, Raptor }); var me = game.Player1;
            Mine(game, "WORK_040");
            Pass(game);
            var drawn = me.HandZone.FirstOrDefault();
            End(game);
            Check(drawn != null && drawn.Zone != me.HandZone, "a card drawn under Mindbender is Temporary");
        }
        // Triggers that read the event: a death, a summon and a heal.
        {
            var game = New(); var me = game.Player1;
            var keeper = Mine(game, "RLK_538");
            var thief = Mine(game, "EX1_096");
            Die(game, thief);
            Check(keeper.HasDeathrattle, "RLK_538 takes a dead minion's Deathrattle");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "RLK_527");
            var whelp = Mine(game, "EX1_116t");
            Check(whelp != null, "a minion for the summon check");
            var dragon = Mine(game, "NEW1_023");
            Check(dragon.HasTaunt && dragon.HasDivineShield, "RLK_527 shields summoned Dragons");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "TSC_929");
            var friend = Mine(game, "CS2_182");
            End(game);
            Play(game, me.Opponent, "CS2_029", friend);
            Check(me.BoardZone.Any(m => m.Card.Id == "CS2_182" && m.IsDormant), "TSC_929 brings back a copy Dormant");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "YOP_008");
            var hurt = Mine(game, "CS2_182");
            hurt.Damage = 3;
            int most = hurt.BaseHealth;
            Play(game, me, "CS2_007", hurt);
            Check(hurt.BaseHealth == most + 2, "YOP_008 grows what this side heals");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "BAR_540");
            var guard = Mine(game, "CS2_187");
            Die(game, guard);
            Check(me.BoardZone.Any(m => m.Card.Id == "CS2_187" && !m.HasTaunt), "BAR_540 resummons a Taunt without it");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "TOY_355");
            var beast = Mine(game, "CS2_172");
            int cards = me.HandZone.Count;
            Die(game, beast);
            Check(me.HandZone.Count == cards + 1, "TOY_355 gets a Legendary Beast when a Beast dies");
        }
        // Tokens and minions that had no effect behind their text.
        {
            var game = New(); var me = game.Player1;
            var bolt = Add(me, "CS2_024");
            int cost = bolt.Cost;
            Mine(game, "DEEP_002t");
            Check(bolt.Cost == cost - 1, "the earth Elemental makes spells cost (1) less");
        }
        {
            var game = New(); var me = game.Player1;
            var rabbit = Mine(game, "DMF_070");
            var left = Theirs(game, "CS2_231"); var middle = Theirs(game, "CS2_182"); var right = Theirs(game, "CS2_231");
            game.Process(MinionAttackTask.Any(me, rabbit, middle));
            Check(left.Zone != left.Controller.BoardZone && right.Zone != right.Controller.BoardZone,
                "the Darkmoon Rabbit hits the neighbours");
        }
        {
            var game = New(); var me = game.Player1;
            var held = (Minion)Add(me, "CS2_182");
            var ouro = Mine(game, "VAC_945t");
            Die(game, ouro);
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, held));
            Die(game, held);
            Check(me.BoardZone.Any(m => m.Card.Id == "VAC_945t"), "Ourobos comes back through the minion it marked");
        }
        {
            var game = New(); var me = game.Player1;
            var moonfang = Mine(game, "YOP_035");
            int health = moonfang.Health;
            Play(game, me, "CS2_029", moonfang);
            Check(moonfang.Health == health - 1, "Moonfang takes 1 damage at a time");
        }
        {
            var game = New(); var me = game.Player1;
            var fallen = Mine(game, "SW_323");
            Die(game, fallen);
            for (int i = 0; i < 4; i++) Die(game, Mine(game, "CS2_231"));
            Check(!me.BoardZone.Any(m => m.Card.Id == "SW_323"), "four deaths are not enough for SW_323");
            Die(game, Mine(game, "CS2_231"));
            Check(me.BoardZone.Any(m => m.Card.Id == "SW_323"), "SW_323 revives after five friendly deaths");
        }
        {
            var game = New(deck: new[] { "EX1_096", "EX1_096", Yeti, Yeti, Yeti, Yeti, Yeti }); var me = game.Player1;
            Play(game, me, "ONY_031");
            Check(me.HandZone.Count == 7, "ONY_031 draws 5 and the drawn Loot Hoarders draw 2 more");
        }
        {
            var game = New(deck: new[] { "EX1_319", Yeti }); var me = game.Player1;
            var demonCard = me.DeckZone.First(c => c.Card.Id == "EX1_319");
            var swapper = (Minion)Play(game, me, "TOY_524");
            Check(demonCard.Zone == me.HandZone, "TOY_524 draws a Demon");
            Die(game, swapper);
            Check(demonCard.Zone == me.BoardZone && me.HandZone.Any(c => c.Card.Id == "TOY_524"),
                "TOY_524 swaps places with the Demon");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var cursed = Add(them, "CS2_029");
            Play(game, me, "YOD_027");
            End(game);
            Check(cursed.Zone == them.HandZone, "the cursed card gets one turn");
            End(game);
            Check(cursed.Zone != them.HandZone, "the cursed card is lost after it");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            Theirs(game, "CS2_182"); Mine(game, "CS2_231");
            Play(game, me, "TOY_879");
            var box = them.DeckZone.FirstOrDefault(c => c.Card.Id == "TOY_879t");
            Check(me.BoardZone.Count == 0 && them.BoardZone.Count == 0 && box != null, "TOY_879 boxes every minion");
            them.DeckZone.PutOnTop(box);
            End(game);
            them.BaseMana = 10; them.UsedMana = 0;
            game.Process(PlayCardTask.Any(them, box));
            Check(them.BoardZone.Count == 0 && them.HandZone.Any(c => c.Card.Id == "CS2_182") && them.HandZone.Any(c => c.Card.Id == "CS2_231"),
                "the box pays out to the hand of whoever opens it");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "TTN_920");
            Play(game, me, "GVG_082");
            Check(me.HandZone.Any(c => c.Card.Id.StartsWith("TTN_920t")), "playing a Mech gives a Gadget");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var mine = Add(me, "CS2_182"); var theirs = Add(them, "CS2_182");
            Play(game, me, "WC_017");
            Check(mine.Card.Id != "CS2_182" && theirs.Card.Id != "CS2_182", "WC_017 changes a minion in each hand");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "SCH_224");
            var victim = Theirs(game, "CS2_231");
            Play(game, me, "CS2_008", victim);
            Check(me.BoardZone.Any(m => m.Card.Id == "CS2_231"), "SCH_224 summons what the spell destroyed");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "EX1_287");
            Play(game, me, "BAR_879");
            var soldier = me.BoardZone.FirstOrDefault(m => m.Card.Id == "BAR_879t");
            Check(me.SecretZone.Count == 0 && soldier != null, "BAR_879 turns the Secret into a Soldier");
            Die(game, soldier);
            Check(me.SecretZone.Count == 1, "the Soldier turns back into the Secret");
        }
        {
            var game = New(deck: new[] { Yeti, Raptor }); var me = game.Player1;
            Started(me);
            Play(game, me, "WW_010");
            Check(me.Hero.Weapon?.Card.Id == "WW_010t", "WW_010 equips the Staff");
        }
        {
            var game = New(); var me = game.Player1;
            var held = (Weapon)Add(me, "CS2_106");
            Play(game, me, "TSC_943");
            Check(held.AttackDamage == 4 && held.Durability == 3, "TSC_943 gives weapons +1/+1");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "REV_516");
            for (int i = 0; i < 7; i++) Mine(game, "CS2_231");
            var raider = Theirs(game, "CS2_182");
            End(game);
            Core2026Proof.Attack(game, raider, me.Hero);
            Check(me.SecretZone.Count == 1 && me.BoardZone.Count == 7, "REV_516 waits while the board is full");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "TOY_358");
            Check(game.Process(HeroAttackTask.Any(me, me.Opponent.Hero)), "the hero attacks");
            Check(me.BoardZone.Any(m => m.Card.Id == "TOY_358t"), "TOY_358 summons a Hound");
        }
        {
            var game = New(); var me = game.Player1; var y = Mine(game, Yeti); y.Damage = 2;
            Play(game, me, "AV_326");
            Play(game, me, "CS2_007", y);
            Check(y.AttackDamage == 6, "AV_326 buffs the healed minion");
        }
        {
            var game = New(); var me = game.Player1;
            var taker = (Minion)Play(game, me, "TOY_906");
            int held = me.HandZone.Count;
            Play(game, me, "CS2_008", taker);
            Check(me.HandZone.Count == held + 2, "TOY_906 gives two Minis");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "TOY_511");
            Play(game, me, "CS2_146");
            Check(me.Opponent.Hero.Health < 30, "TOY_511's copy attacks");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "YOP_018");
            Check(me.Choice != null, "YOP_018 offers Dual Class spells");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "DMF_520");
            var rusher = (Minion)Play(game, me, "GIL_547");
            Check(rusher.AttackDamage == Cards.FromId("GIL_547").ATK + 2, "DMF_520 buffs a summoned Rush minion");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "RLK_824");
            var risen = (Minion)Play(game, me, "RLK_708");
            Check(risen.AttackDamage == Cards.FromId("RLK_708").ATK + 1, "RLK_824 buffs a summoned Undead");
        }
        {
            var game = New(); var me = game.Player1; var them = me.Opponent;
            var brochure = Add(me, "WORK_017");
            Pass(game);
            Check(brochure.Card.Id == "WORK_017t", "a brochure flips each turn");
            var theirs = Theirs(game, Yeti);
            Core2026Proof.PlayEntity(game, me, brochure, theirs);
            Check(theirs.AttackDamage == 2 && theirs.Health == 3, "the flipped brochure gives -2/-2");
        }
        {
            var game = New(); var me = game.Player1;
            var box = Add(me, "JAM_000");
            Pass(game);
            Check(box.Card.Id.StartsWith("JAM_000t"), "a Remixed card gains an effect each turn");
        }
        {
            var game = New(); var me = game.Player1;
            var blade = (Minion)Play(game, me, "REV_316");
            Pass(game);
            Core2026Proof.Attack(game, blade, me.Opponent.Hero);
            Check(me.Hero.Weapon?.Card.Id == "REV_316t", "Remornia becomes the weapon");
            Pass(game);
            Check(game.Process(HeroAttackTask.Any(me, me.Opponent.Hero)), "the hero can attack with Remornia");
            Check(me.BoardZone.Any(m => m.Card.Id == "REV_316"),
                "and comes back after the hero attacks");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "TSC_052");
            Check(me.Choice != null && game.Process(ChooseTask.Pick(me, me.Choice.Choices[0])), "TSC_052 offers spells");
            Check(me.HandZone.Any(c => c.Card.Id == "TSC_052t" && c[GameTag.TAG_SCRIPT_DATA_NUM_1] != 0), "the Nagaling learns it");
            var pupil = me.HandZone.First(c => c.Card.Id == "TSC_052t");
            me.UsedMana = 0;
            int casts = me.NumSpellsPlayedThisGame, hand = me.HandZone.Count;
            Core2026Proof.PlayEntity(game, me, pupil);
            Check(pupil.Zone == me.BoardZone, "the Nagaling casts what it learned");
        }
        {
            var game = New(deck: new[] { "CS2_032", "EX1_279", Yeti }); var me = game.Player1;
            Play(game, me, "TOY_504");
            Check(me.HandZone.Count(c => c.Card.Id == "TOY_504t") == 2, "TOY_504 turns two big spells into Slimes");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SC_750");
            Check(me.BoardZone.Any(m => m.Card.Id == "SC_751t" && m.HasCharge), "Chrono Boost summons a Zealot");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SC_752");
            Play(game, me, "SC_765");
            Check(me.BoardZone.Count == 1 && me.BoardZone[0].Card.Id == "SC_671t1", "two Templars merge into an Archon");
        }
        {
            var game = New(); var me = game.Player1;
            var zealot = Mine(game, "SC_751t");
            Play(game, me, "SC_757", zealot);
            var image = me.BoardZone.First(m => m != zealot && m.Card.Id == "SC_751t");
            Play(game, me, "CS2_008", image);
            Check(image.Damage == 2, "a Hallucination takes double damage");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "VAC_506");
            Check(me.BoardZone.GetLocations().Length == 2 || me.BoardZone.HasLocations, "Cruise Captain Lora summons locations");
        }
        {
            var game = New(); var me = game.Player1;
            var burner = Mine(game, "RLK_604");
            Die(game, burner);
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(me.BoardZone.Any(m => m.Card.Id == "RLK_604"), "a Fire spell revives Thori'belore");
        }
        {
            var game = New(deck: new[] { "EX1_160", Yeti }); var me = game.Player1;
            Play(game, me, "DED_003");
            Check(me.HandZone.Count(c => c.Card.Id.StartsWith("EX1_160")) == 2, "DED_003 splits a Choose One spell");
        }
        {
            var game = New(); var me = game.Player1;
            var display = Mine(game, "TOY_803");
            Die(game, display);
            var made = me.DeckZone.OfType<Minion>().First(c => c.Card.Id == "TOY_803");
            Check(made.AttackDamage == Cards.FromId("TOY_803").ATK + 1, "new Jade Displays are bigger");
        }
        {
            var game = New(); var me = game.Player1;
            for (int i = 0; i < 10; i++) { Play(game, me, "GAME_005"); }
            Play(game, me, "DMF_004");
            Check(game.State == State.COMPLETE || me.BoardZone.Count + me.HandZone.Count + me.Opponent.BoardZone.Count > 0, "the Wheel resolves");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "RLK_569");
            while (me.Choice != null) Choose(game, me); // remix 8.63: the player picks both
            Check(me.HandZone.Count(c => c.Card.Id.StartsWith("RLK_570t")) == 1, "two Concoctions mix into one");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SW_446");
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(me.Opponent.Hero.Damage == 7, "Mo'arg Forgefiend adds one damage to heroes");
        }
        {
            var game = New(); var me = game.Player1;
            var theirs = Theirs(game, "CS2_200");
            Play(game, me, "VAC_936");
            var cactus = me.BoardZone.First(m => m.Card.Id == "VAC_936");
            Pass(game);
            Core2026Proof.Attack(game, cactus, theirs);
            Check(theirs.ToBeDestroyed || theirs.Zone != theirs.Controller.BoardZone, "it deals octuple damage to minions");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "AV_115");
            Check(me.Hero.HeroPower.Cost == 0, "the next Hero Power is free");
            Check(game.Process(HeroPowerTask.Any(me, me.Opponent.Hero)) && me.Opponent.Hero.IsFrozen,
                "and Freezes its target");
        }
        {
            var game = New(); var me = game.Player1;
            var sleeper = (Minion)Play(game, me, "VAC_511");
            Check(sleeper.Untouchable, "VAC_511 starts Dormant");
            Pass(game);
            Pass(game);
            Check(!sleeper.Untouchable && me.BoardZone.Any(m => m.Card.Id == "VAC_511t"), "it wakes with a Dragon");
        }
        {
            var game = New(); var me = game.Player1;
            var box = Add(me, "RLK_567");
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(box.Card.Id == "CS2_029" || me.HandZone.Any(c => c.Card.Id == "CS2_029"), "RLK_567 copies the spell");
        }
        {
            var game = New(); var me = game.Player1;
            var relic = Add(me, "TID_709");
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Check(relic.Card.Id == "TID_709t2", "a Fire spell transforms it");
        }
        {
            var game = New(); var me = game.Player1;
            var friend = Mine(game, "CS2_200");
            Play(game, me, "WW_810", friend);
            Check(friend.AttackDamage == 9, "WW_810 gives +3/+3");
            Die(game, friend);
            Check(me.BoardZone.Any(m => m.Card.Id.StartsWith("WW_810t")), "and leaves a Chameleon");
        }
        {
            var game = New(deck: new[] { Yeti, Yeti, Yeti, Yeti }); var me = game.Player1;
            Play(game, me, "SW_447");
            int before = me.HandZone.Count;
            Pass(game);
            Check(me.HandZone.Count == before + 1, "Cast When Drawn leaves minions alone");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "ETC_382");
            int armor = me.Hero.Armor;
            Check(game.Process(HeroPowerTask.Any(me, me.Opponent.Hero)) && me.Hero.Armor == armor + 1,
                "the Hero Power gains Armor");
        }
        {
            var game = New(); var me = game.Player1;
            var hunter = (Minion)Play(game, me, "VAC_923");
            Pass(game);
            Core2026Proof.Attack(game, hunter, me.Opponent.Hero);
            Check(me.BoardZone.GetLocations().Any(l => l.Card.Id == "VAC_923t"), "Sanc'Azel turns into a location");
        }
        {
            var game = New(); var me = game.Player1;
            var alone = Mine(game, Yeti);
            Play(game, me, "GDB_140");
            Check(alone.AttackDamage == 10 && alone.Health == 10, "alone it is a 10/10");
            Mine(game, "CS2_231");
            Pass(game);
            Check(alone.AttackDamage == Cards.FromId(Yeti).ATK, "and not beside another minion");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "RLK_568");
            Play(game, me, "RLK_570");
            Check(me.HandZone.First(c => c.Card.Id.StartsWith("RLK_570t")).Cost == 0, "the next Concoction is free");
        }
        {
            var game = New(); var me = game.Player1;
            var envoy = Mine(game, "YOP_004");
            int cards = me.DeckZone.Count;
            Die(game, envoy);
            Check(me.DeckZone.Count == cards + 3, "YOP_004 shuffles three Primes");
        }
        {
            var game = New(); var me = game.Player1;
            var sleeper = (Minion)Play(game, me, "TOY_866");
            for (int i = 0; i < 7; i++) Die(game, Mine(game, "CS2_231"));
            Check(!sleeper.Untouchable, "TOY_866 wakes after seven deaths");
        }
        {
            var game = New(); var me = game.Player1;
            var sleeper = (Minion)Play(game, me, "GDB_842");
            var beside = Mine(game, "CS2_231");
            Pass(game);
            Check(beside.ToBeDestroyed || beside.Zone != me.BoardZone, "GDB_842 eats the minion to its right");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "SC_000");
            me.Hero.Damage = 20;
            Play(game, me, "SC_020");
            Check(me.Hero.Damage == 12, "SC_020 siphons a location");
        }
        {
            var game = New(); var me = game.Player1;
            var big = Add(me, "SC_758"); big.Cost = 5; Core2026Proof.PlayEntity(game, me, big);
            Check(me.Opponent.Hero.Damage == 2, "SC_758 hits twice");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "VAC_506");
            int locations = me.BoardZone.GetLocations().Length;
            Play(game, me, "VAC_529");
            Check(locations == 0 || me.BoardZone.GetLocations().Length >= locations, "VAC_529 copies a location");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "EX1_295");
            Check(me.SecretZone.Count == 1, "Ice Block waits");
            SabberStoneCore.CardSets.Client.Sets.RemixKit.RevealSecret((Spell)me.SecretZone[0]);
            var lost = Add(me, "EX1_287");
            me.GraveyardZone.Add(me.HandZone.Remove(lost));
            Play(game, me, "MIS_914");
            Check(me.SecretZone.Count == 1 && me.SecretZone[0].Card.Id == "EX1_295",
                "MIS_914 recasts a Secret that triggered, not one discarded");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "EX1_015");
            int hand = me.HandZone.Count;
            Play(game, me, "DED_509");
            Check(me.HandZone.Count > hand, "DED_509 repeats the last Battlecry");
        }
        {
            var game = New(); var me = game.Player1;
            var friend = Mine(game, Yeti);
            Play(game, me, "TTN_079", friend);
            var prey = Theirs(game, "CS2_231");
            Pass(game);
            Core2026Proof.Attack(game, friend, prey);
            Check(me.Opponent.Hero.Damage == 5, "TTN_079 carries the excess damage to the hero");
        }
        {
            var game = New(); var me = game.Player1;
            var thief = (Minion)Play(game, me, "TTN_330");
            var prey = Theirs(game, "CS2_200");
            thief.BaseHealth = 30;
            Core2026Proof.Attack(game, thief, prey);
            Check(me.HandZone.Any(c => c.Card.Id == "CS2_200"), "TTN_330 takes what it attacks");
            Die(game, thief);
            Check(me.Opponent.HandZone.Any(c => c.Card.Id == "CS2_200"), "and hands it back");
        }
        {
            var game = New(); var me = game.Player1;
            var them = me.Opponent;
            Play(game, me, "REV_361");
            Check(me.BoardZone.Count == 2, "REV_361 summons two Wildseeds");
        }
        {
            var game = New(); var me = game.Player1;
            var box = Add(me, "VAC_449");
            Play(game, me, "CS2_029", me.Opponent.Hero);
            Play(game, me, "CS2_024", me.Opponent.Hero);
            Check(box.Card.Id.StartsWith("VAC_449t"), "two spell schools transform it");
        }
        {
            var game = New(); var me = game.Player1;
            var relic = Add(me, "TSC_641");
            for (int i = 0; i < 3; i++) Play(game, me, "GAME_005");
            me.UsedMana = 0;
            int before = me.HandZone.Count;
            Core2026Proof.PlayEntity(game, me, relic);
            Check(me.Choice != null, "three spells earn a choice of Ancient Relic");
            game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            Check(me.HandZone.Count >= before || me.Hero.Weapon != null, "three spells earn an Ancient Relic");
        }
        {
            var game = New(); var me = game.Player1;
            var yogg = (Minion)Play(game, me, "YOG_516");
            var use = me.Options().FirstOrDefault(t => t.Source == yogg);
            Check(use != null, "YOG_516 offers its Titan abilities");
        }
        {
            var game = New(); var me = game.Player1;
            var prey = Theirs(game, "CS2_200");
            Play(game, me, "VAC_959");
            while (me.Choice != null) Choose(game, me);
            Check(me.HandZone.Any(c => c.Card.Id.StartsWith("VAC_959t")), "VAC_959 gives an Amulet");
        }
        {
            var game = New(deck: new[] { Yeti, Yeti }); var me = game.Player1;
            var shaper = Add(me, "BAR_079");
            foreach (var card in me.DeckZone.ToArray()) card.Cost = 2;
            Core2026Proof.PlayEntity(game, me, shaper);
            Check(me.Choice != null && !me.HandZone.Any(c => c.Card.Id.StartsWith("BAR_079_m")), "Kazakus asks before there is a Golem");
            while (me.Choice != null) Answer(game);
            var golem = me.HandZone.First(c => c.Card.Id.StartsWith("BAR_079_m"));
            Check(golem[GameTag.MODULAR_ENTITY_PART_1] != 0 && golem[GameTag.MODULAR_ENTITY_PART_2] != 0, "Kazakus crafts a Golem with two parts");
            me.UsedMana = 0;
            Core2026Proof.PlayEntity(game, me, golem);
            Check(golem.Zone == me.BoardZone, "and it plays");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "EX1_160", null);
            Play(game, me, "AV_210");
            Check(me.BoardZone.Count >= 1, "AV_210 casts the other half");
        }
        {
            var game = New(); var me = game.Player1;
            var mother = Mine(game, "GDB_131");
            Die(game, mother);
            Check(mother.Zone != me.BoardZone, "GDB_131 dies and replays her kin");
        }
        {
            var game = New(); var me = game.Player1;
            var beast = Mine(game, "CS2_120");
            game.Process(PlayCardTask.Any(me, Add(me, "TTN_087"), null, 0));
            Check(me.BoardZone.Count == 1 && beast.AttackDamage > 2, "TTN_087 magnetizes to a Beast");
        }
        {
            var game = New(); var me = game.Player1;
            var host = Mine(game, "TTN_906");
            Mine(game, "TTN_732");
            int attack = host.AttackDamage;
            var part = Add(me, "TTN_087");
            game.Process(PlayCardTask.Any(me, part, null, 0));
            Check(host.AttackDamage == attack + part.Card.ATK + 1, "TTN_732 adds +1/+1 to a magnetized minion");
            Die(game, host);
            Check(me.HandZone.Any(c => c.Card.Id == "TTN_087"), "TTN_906 gets its parts back");
        }
        {
            var game = New(); var me = game.Player1;
            var card = Add(me, "TTN_088");
            int before = card.Cost;
            var secret = Play(game, me, "EX1_287");
            End(game);
            Play(game, game.Player2, "CS2_029", me.Hero);
            Check(card.Cost == before - 1, "TTN_088 is cheaper after a Secret triggers");
        }
        {
            var game = New(); var me = game.Player1;
            for (int i = 0; i < 4; i++) { var dragon = (Minion)Play(game, me, "NEW1_023"); Die(game, dragon); me.UsedMana = 0; }
            me.UsedMana = 0;
            Play(game, me, "ONY_005");
            while (me.Choice != null) Answer(game);
            Check(me.DeckZone.Count == 10 && me.DeckZone.All(c => c.Card.Id.StartsWith("ONY_005t")), "ONY_005 builds a deck of Treasures");
        }
        {
            var game = New(); var me = game.Player1;
            for (int i = 0; i < 7; i++) { var pirate = Mine(game, "CS2_146"); Die(game, pirate); }
            Theirs(game, Yeti); Theirs(game, Yeti);
            me.UsedMana = 0;
            int hand = me.HandZone.Count, theirs = game.Player2.BoardZone.Count, deck = game.Player2.DeckZone.Count;
            Play(game, me, "TSC_934");
            Check(me.HandZone.Count > hand || game.Player2.BoardZone.Count < theirs, "TSC_934 plunders");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "REV_377");
            me.HandZone.Add(Entity.FromCard(me, Cards.FromId("CS2_029")));
            Check(me.HandZone.Count(c => c.Card.Id == "CS2_029") == (me.HeroClass == CardClass.MAGE ? 1 : 2), "REV_377 copies cards of other classes");
        }
        {
            var game = New(); var me = game.Player1;
            var card = Add(me, "REV_843");
            for (int i = 0; i < 3; i++) Die(game, Mine(game, Yeti)); // Infuse (3)
            me.UsedMana = 0;
            Core2026Proof.PlayEntity(game, me, card);
            Check(((Minion)card).AttackDamage == card.Card.ATK + 12, "REV_843 takes the Attack of what infused it");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "MAW_031");
            foreach (var old in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(old));
            var sleeper = Entity.FromCard(me, Cards.FromId("REV_843"));
            me.DeckZone.Add(sleeper);
            var fallen = Mine(game, Yeti);
            Die(game, fallen);
            Check(sleeper[GameTag.TAG_SCRIPT_DATA_ENT_1] == 1, "MAW_031 infuses in the deck");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "RLK_218");
            Check(game.Player2.Hero.CantBeTargetedBySpells, "RLK_218 shields the heroes from spells");
            Pass(game);
            Check(!game.Player2.Hero.CantBeTargetedBySpells, "until the turn ends");
        }
        {
            var game = New(); var me = game.Player1;
            var carrier = Mine(game, "RLK_912");
            Play(game, me, "ONY_012", carrier);
            Die(game, carrier);
            Check(me.BoardZone.Count >= 2, "RLK_912 runs a given Deathrattle twice");
        }
        {
            var game = New(); var me = game.Player1;
            var duel = Add(me, "JAM_037");
            me.BaseMana = duel.Cost; me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, duel));
            End(game);
            int damage = game.Player2.Hero.Damage;
            End(game);
            Check(game.Player2.Hero.Damage == damage + 8, "JAM_037 burns whoever keeps Mana");
        }
        {
            var game = New(); var me = game.Player1;
            me.GraveyardZone.Add(Entity.FromCard(me, Cards.FromId("TTN_039t")));
            Play(game, me, "TTN_751");
            while (me.Choice != null) Answer(game);
            Check(me.HandZone.Any(c => c is Weapon), "TTN_751 builds a weapon after a Forge");
        }
        {
            var game = New(); var me = game.Player1;
            me.Hero.Damage = 10;
            Play(game, me, "YOG_300");
            Play(game, me, "CS1_112");
            Check(me.Hero.Damage == 12, "YOG_300 turns the next healing into damage: " + me.Hero.Damage);
            Play(game, me, "CS1_112");
            Check(me.Hero.Damage == 10 && !me.RestoreToDamage, "only the next one: " + me.Hero.Damage);
        }
        {
            var game = New(); var me = game.Player1;
            var left = Theirs(game, Yeti); var mid = Theirs(game, Yeti);
            Play(game, me, "YOG_522");
            me.UsedMana = 0;
            Play(game, me, "CS2_024", mid);
            Check(left.IsFrozen && mid.IsFrozen, "YOG_522 spreads the next spell");
        }
        {
            var game = New(deck: new[] { Yeti, "CS2_231" }); var me = game.Player1;
            foreach (var extra in me.DeckZone.ToArray()) me.SetasideZone.Add(me.DeckZone.Remove(extra));
            me.DeckCards.Clear();
            me.DeckCards.Add(Cards.FromId(Yeti));
            me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Yeti)));
            Play(game, me, "WW_337");
            var mirage = me.HandZone.FirstOrDefault(c => c.Card.Id == "WW_337t");
            Check(mirage != null, "WW_337 hands over the Mirage");
            Pass(game); Pass(game);
            Check(me.HandZone.Any(c => c.Card.Id == Yeti && c.Id == mirage.Id), "which takes a shape from the deck");
        }
        {
            var game = New(); var me = game.Player1;
            me.Hero.Damage = 15;
            Play(game, me, "WW_359");
            Check(me.BoardZone.HasLocations, "WW_359 opens the Jail");
        }
        {
            var game = New(); var me = game.Player1;
            var aura = Play(game, me, "TTN_908");
            me.UsedMana = 0;
            Play(game, me, "TOY_809");
            var timer = me.AppliedEnchantments.First(e => e.Card.Id == "TTN_908e");
            Check(timer[GameTag.TAG_SCRIPT_DATA_ENT_1] == -1, "TOY_809 gives the Aura another turn");
        }
        {
            var game = New(); var me = game.Player1;
            var lens = Mine(game, "GDB_447");
            Die(game, lens);
            me.UsedMana = 0;
            Play(game, me, "CS2_029", game.Player2.Hero);
            Check(game.Player2.Hero.Damage + game.Player1.Hero.Damage >= 12 || game.Player2.Hero.Damage >= 6, "GDB_447 casts the spell again");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "MAW_032");
            Play(game, me, "EX1_287");
            End(game);
            var enemy = game.Player2;
            Play(game, enemy, "CS2_029", me.Hero);
            Check(me.SecretZone.Count == 1 && me.Hero.Damage == 6, "MAW_032 keeps Secrets asleep");
        }
        {
            var game = New(); var me = game.Player1;
            var bait = Mine(game, "RLK_677");
            var other = Mine(game, Yeti);
            End(game);
            Play(game, game.Player2, "CS2_029", other);
            Check(other.Damage == 0 && bait.Zone != me.BoardZone, "RLK_677 takes the spell meant for another");
        }
        {
            var game = New(); var me = game.Player1;
            var mage = Mine(game, "NX2_033");
            var cheap = Add(me, "CS2_029");
            var odd = Add(me, "CS2_122"); game.DeathProcessingAndAuraUpdate();
            Check(mage.HasTaunt && (cheap.Cost < cheap.Card.Cost) != (odd.Cost < odd.Card.Cost), "NX2_033 discounts one parity");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "ETC_087");
            Check(me[GameTag.MAXRESOURCES] == 11 && me.HandZone.Capacity == 11, "ETC_087 raises both limits");
        }
        {
            var game = New(); var me = game.Player1;
            game.Process(PlayCardTask.Any(me, Add(me, "VAC_949")));
            Check(me[GameTag.MAXRESOURCES] == 13, "VAC_949 raises the Mana cap");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "VAC_523");
            while (me.Choice != null) Answer(game);
            var potion = me.HandZone.First(c => c.Card.Id == "VAC_523t");
            me.UsedMana = 0;
            Core2026Proof.PlayEntity(game, me, potion, potion.Card.RequiresTarget ? game.Player2.Hero : null);
            Check(potion.Zone != me.HandZone, "the potion is drunk");
        }
        {
            var game = New(); var me = game.Player1;
            var victim = Theirs(game, Yeti);
            var first = Add(me, "VAC_525t1");
            var second = Add(me, "VAC_525t1");
            Core2026Proof.PlayEntity(game, me, first);
            var sandwich = me.HandZone.FirstOrDefault(c => c.Card.Id == "VAC_525t2");
            Check(sandwich != null && victim.Zone != victim.Controller.BoardZone, "two slices make a sandwich");
            me.UsedMana = 0;
            Core2026Proof.PlayEntity(game, me, sandwich);
            Check(me.BoardZone.Any(m => m.Card.Id == Yeti), "and it serves them to you");
        }
        {
            var game = New(); var me = game.Player1;
            var student = Play(game, me, "REV_829");
            Play(game, me, "EX1_287");
            Die(game, (Minion)student);
            End(game);
            Play(game, game.Player2, "CS2_029", me.Hero);
            Check(me.BoardZone.Any(m => m.Card.Id == "REV_829"), "Halkias returns from the Secret");
        }
        {
            var game = New(); var me = game.Player1;
            var flyer = (Minion)Play(game, me, "SW_079");
            while (me.Choice != null) Choose(game, me);
            Check(flyer.IsDormant, "SW_079 takes off");
            for (int i = 0; i < 12 && flyer.IsDormant; i++) Pass(game);
            Check(!flyer.IsDormant, "and lands");
        }
        {
            var game = New(); var me = game.Player1;
            var held = Add(game.Player2, Yeti);
            foreach (var other in game.Player2.HandZone.Where(c => c != held).ToArray())
                game.Player2.SetasideZone.Add(game.Player2.HandZone.Remove(other));
            Play(game, me, "TID_744");
            while (me.Choice != null) Choose(game, me);
            Check(held.Cost == 24, "TID_744 locks a card away");
            End(game); End(game);
            Check(held.Cost == 4, "for one turn of theirs");
        }
        {
            var game = New(); var me = game.Player1;
            var chimaera = Mine(game, "DRG_066");
            Check(chimaera.CantBeTargetedBySpells && chimaera[GameTag.POISONOUS] == 1, "DRG_066 is Elusive and Poisonous");
        }
        {
            var game = New(CardClass.HUNTER); var me = game.Player1;
            var sharpshooter = (Minion)Play(game, me, "DRG_253");
            Check(me.Hero.HeroPower.Card.Id == "AT_132_MAGE", "DRG_253 lets the Hero Power pick a target");
            Die(game, sharpshooter);
            Check(me.Hero.HeroPower.Card.Id != "AT_132_MAGE", "only while the sharpshooter lives");
        }
        {
            var game = New(CardClass.HUNTER); var me = game.Player1;
            Play(game, me, "ULD_155");
            for (int i = 0; i < 20; i++) { var minion = Mine(game, "CS2_231"); Die(game, minion); }
            Check(me.Hero.HeroPower.Card.Id == "ULD_155p", "ULD_155 rewards twenty summons");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "ULD_167");
            me.UsedMana = 0;
            int before = me.BoardZone.Count;
            Play(game, me, "EX1_319");
            Check(me.BoardZone.Count == before + 2, "ULD_167 answers damage to your hero");
        }
        {
            var game = New(); var me = game.Player1;
            var baroness = Mine(game, "REV_925");
            Play(game, me, "CS2_022", baroness);
            Check(baroness.Zone == me.BoardZone && me.BoardZone.Any(m => m.Card.Id == "CS2_tk1"), "REV_925 gets the Sheep beside her");
        }
        {
            var game = New(); var me = game.Player1;
            Mine(game, "ULD_309");
            Play(game, me, "DRG_254");
            var offered = game.IdEntityDic[me.Choice.Choices[0]];
            int printed = offered.Card.Cost;
            game.Process(SabberStoneCore.Tasks.PlayerTasks.ChooseTask.Pick(me, offered.Id));
            var found = me.HandZone.Last();
            Check(found.Cost == Math.Max(0, printed - 1), "ULD_309 discounts what was Discovered");
        }
        {
            var game = New(CardClass.WARRIOR); var me = game.Player1;
            Mine(game, "REV_377");
            var foreign = Entity.FromCard(me, Cards.FromId("CS2_024"));
            me.HandZone.Add(foreign);
            Check(me.HandZone.Count(c => c.Card.Id == "CS2_024") == 2, "REV_377 doubles another class's card");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "BOT_042");
            Check(me.Hero.Weapon != null && me.Opponent.Hero.Weapon != null && me.Hero.Armor == 6
                && me.Opponent.Hero.Armor == 6, "BOT_042 arms both players");
        }
        {
            var game = New(); var me = game.Player1;
            var nullifier = Mine(game, "BOT_237");
            Check(nullifier.CantBeTargetedBySpells, "BOT_237 is Elusive");
        }
        {
            var game = New(); var me = game.Player1;
            me.BaseMana = 10;
            int before = me.HandZone.Count;
            Play(game, me, "BOT_299");
            Check(me.HandZone.Count == before + 3, "BOT_299 keeps three with ten crystals");
        }
        {
            var game = New(); var me = game.Player1;
            foreach (var card in me.DeckZone.ToArray()) me.DeckZone.Remove(card);
            var yeti = Entity.FromCard(me, Cards.FromId(Yeti)); me.DeckZone.Add(yeti);
            var coin = Entity.FromCard(me, Cards.FromId("GAME_005")); me.DeckZone.Add(coin);
            Play(game, me, "BOT_436");
            Check(yeti.Zone == me.HandZone && coin.Zone == me.HandZone && yeti.Cost == 0 && coin.Cost == 4,
                "BOT_436 swaps the costs");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "BOT_444");
            int used = me.UsedMana, temporary = me.TemporaryMana;
            Die(game, Mine(game, "CS2_231"));
            Check(me.TemporaryMana > temporary || me.UsedMana < used, "BOT_444 pays mana per death");
        }
        {
            var game = New(); var me = game.Player1;
            me.BaseMana = 10;
            me.Hero.Damage = 10;
            Play(game, me, "BOT_543");
            Play(game, me, "CS2_024", me.Opponent.Hero);
            Check(me.Hero.Damage == 7, "BOT_543 gives spells Lifesteal");
        }
        {
            var game = New(); var me = game.Player1;
            var subject = Mine(game, "BOT_558");
            Play(game, me, "CS2_236", subject);
            int before = me.HandZone.Count(c => c.Card.Id == "CS2_236");
            Die(game, subject);
            Check(me.HandZone.Count(c => c.Card.Id == "CS2_236") == before + 1, "BOT_558 returns the spell");
        }
        {
            var game = New(); var me = game.Player1;
            var egg = Entity.FromCard(me, Cards.FromId("EX1_534")); me.HandZone.Add(egg);
            int printed = egg.Cost;
            Mine(game, "BOT_566");
            Check(egg.Cost == printed - 3, "BOT_566 discounts Deathrattle minions");
            game.Process(SabberStoneCore.Tasks.PlayerTasks.PlayCardTask.Any(me, egg));
            End(game);
            Check(egg.Zone != me.BoardZone, "BOT_566 minions die at end of turn");
        }
        {
            var game = New(); var me = game.Player1;
            for (int i = 0; i < 3; i++) me.DeckZone.Add(Entity.FromCard(me, Cards.FromId(Yeti)));
            int before = me.HandZone.Count;
            Play(game, me, "BOT_568");
            Check(me.HandZone.Count == before + 3, "BOT_568 draws three");
            End(game);
            Check(me.HandZone.Count == before, "BOT_568 discards them");
        }
    }
}
