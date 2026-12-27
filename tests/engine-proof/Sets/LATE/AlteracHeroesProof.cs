using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// The Alterac Valley heroes, Reno the Lone Ranger and the last cards without a definition.
internal static partial class Remix2019Proof
{
    [GroupProof("alterac-heroes")]
    private static void AlteracHeroesGroup() => Heroes();

    private static void Choose(Game game, Controller me)
    {
        if (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
    }

    private static void Use(Game game, ICharacter target = null)
    {
        var me = game.CurrentPlayer;
        me.UsedMana = 0;
        me.Hero.HeroPower.IsExhausted = false;
        Check(game.Process(HeroPowerTask.Any(me, target)), me.Hero.HeroPower.Card.Id + " can be used");
    }

    private static void Heroes()
    {
        {
            var game = New(CardClass.HUNTER); var me = game.Player1;
            Play(game, me, "AV_113");
            Choose(game, me); Choose(game, me);
            Check(me.SecretZone.Count == 2 && me.Hero.HeroPower.Card.Id == "AV_113p", "AV_113 lays two Secrets");
            Use(game);
            Check(me.BoardZone.Count == 1, "AV_113p calls a companion");
        }
        foreach (var trap in new[] { "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7" })
        {
            var game = New(CardClass.HUNTER); var me = game.Player1; var them = game.Player2;
            Play(game, me, trap);
            var friend = Mine(game, Yeti);
            var attacker = Theirs(game, Yeti);
            End(game);
            var victim = trap is "AV_113t3" or "AV_113t7" ? (ICharacter)friend : me.Hero;
            game.Process(MinionAttackTask.Any(them, attacker, victim));
            Check(me.SecretZone.Count == 0, trap + " springs");
            if (trap == "AV_113t2") Check(attacker.Zone == them.HandZone && attacker.Cost == 8, "AV_113t2 costs it four more");
            if (trap == "AV_113t3") Check(me.BoardZone.Count(m => m.Card.Id == "AV_113t3t2") == 3, "AV_113t3 brings snakes");
            if (trap == "AV_113t7") Check(me.BoardZone.Count(m => m.Card.Id == Yeti && m.AttackDamage == 3) == 2,
                "AV_113t7 copies the attacked minion");
        }
        {
            var game = New(CardClass.HUNTER); var me = game.Player1;
            Play(game, me, "AV_113t8");
            Mine(game, Yeti); Mine(game, Yeti);
            Pass(game);
            Check(me.SecretZone.Count == 0 && me.BoardZone.Count == 4, "AV_113t8 opens the cages");
        }
        {
            var game = New(CardClass.HUNTER); var me = game.Player1; var them = game.Player2;
            Play(game, me, "AV_113t9");
            End(game);
            them.BaseMana = 10;
            int life = me.Hero.Health;
            Play(game, them, "CS2_029", me.Hero);
            Check(me.Hero.Health == life && them.HandZone.Any(c => c.Card.Id == "CS2_029" && c.Cost == 6),
                "AV_113t9 sends the spell back");
        }
        {
            var game = New(); var me = game.Player1;
            Play(game, me, "CS2_024", game.Player2.Hero);
            int life = game.Player2.Hero.Health;
            me.UsedMana = 0;
            Play(game, me, "AV_200");
            Check(me.Hero.HeroPower.Card.Id == "AV_200p2", "AV_200 brings its power");
            Check(game.Player2.Hero.Health < life || game.Player2.BoardZone.Count == 0, "AV_200 recasts a school");
            var mouse = Theirs(game, "CS2_231");
            var yeti = Theirs(game, Yeti);
            Use(game, mouse);
            Use(game, yeti);
            Check(yeti.Damage >= 2, "AV_200p2 deals damage");
        }
        {
            var game = New(CardClass.WARRIOR); var me = game.Player1; var them = game.Player2;
            Play(game, me, "AV_202");
            Check(me.Hero.Weapon?.Card.Id == "AV_202t2", "AV_202 equips the Force");
            var yeti = Theirs(game, Yeti);
            int life = them.Hero.Health;
            game.Process(HeroAttackTask.Any(me, yeti));
            Check(them.Hero.Health == life - 4, "AV_202t2 throws the minion at its hero");
            int armor = me.Hero.Armor;
            Use(game, Theirs(game, "CS2_172"));
            Check(me.Hero.Armor == armor + 4, "AV_202p rewards an exact kill");
        }
        {
            var game = New(CardClass.ROGUE); var me = game.Player1; var them = game.Player2;
            Mine(game, Yeti); Theirs(game, Yeti);
            Play(game, me, "AV_203");
            Check(me.BoardZone.Count(m => m.Card.Id == "AV_203t") == 2 && them.BoardZone.Count == 0, "AV_203 clears the table");
            var held = Add(me, Yeti);
            Use(game);
            Check(held.Cost == 2, "AV_203p discounts the next card");
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var guff = Add(me, "AV_205");
            me.BaseMana = 7; me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, guff)), "AV_205 is played");
            Check(me[GameTag.MAXRESOURCES] == 20 && me.BaseMana == 8 && me.RemainingMana == 2
                && me.Hero.HeroPower.Card.Id == "AV_205p", "AV_205 sets the cap to 20 and gains one empty crystal");
            me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
            int held = me.HandZone.Count;
            Check(game.Process(HeroPowerTask.Any(me, chooseOne: 2)), "AV_205p is a choice");
            Check(me.HandZone.Count == held + 1, "AV_205p draws");
            me.BaseMana = 5;
            me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
            Check(game.Process(HeroPowerTask.Any(me, chooseOne: 1)) && me.BaseMana == 6, "AV_205p gains a crystal");
            me.BaseMana = 10;
            me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
            Check(game.Process(HeroPowerTask.Any(me, chooseOne: 1)) && me.BaseMana == 11,
                "AV_205p gains a crystal past the old ten-crystal cap");
            me.BaseMana = 20;
            me.UsedMana = 0; me.Hero.HeroPower.IsExhausted = false;
            Check(game.Process(HeroPowerTask.Any(me, chooseOne: 1)) && me.BaseMana == 20,
                "AV_205p respects the twenty-crystal cap");
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var guff = Add(me, "AV_205");
            me[GameTag.MAXRESOURCES] = 25; me.BaseMana = 22; me.UsedMana = 5;
            Check(game.Process(PlayCardTask.Any(me, guff)), "AV_205 is played above a 25 cap");
            Check(me[GameTag.MAXRESOURCES] == 20 && me.BaseMana == 20 && me.RemainingMana == 12,
                "AV_205 resets a higher maximum Mana to 20 without losing available Mana");
        }
        {
            var game = New(CardClass.PALADIN); var me = game.Player1; var them = game.Player2;
            var held = (Minion)Add(me, Yeti);
            Play(game, me, "AV_206");
            Check(me.Hero.Weapon?.Card.Id == "AV_146" && them.Hero.Damage == 2, "AV_206 strikes and arms");
            End(game);
            int armor = me.Hero.Armor, damage = me.Hero.Damage;
            them.BaseMana = 10;
            Play(game, them, "CS2_029", me.Hero);
            Check((armor - me.Hero.Armor) + (me.Hero.Damage - damage) == 3, "AV_146 halves damage");
            End(game);
            Use(game);
            Check(held.AttackDamage == 8, "AV_206p blesses a held minion");
        }
        {
            var game = New(CardClass.PRIEST); var me = game.Player1;
            Die(game, Mine(game, "EX1_096"));
            int held = me.HandZone.Count;
            Play(game, me, "AV_207");
            Check(me.HandZone.Count == held + 1, "AV_207 repeats a Deathrattle");
            Pass(game);
            Check(me.Hero.HeroPower.Card.Id == "AV_207p2", "AV_207p flips");
            int life = game.Player2.Hero.Health;
            Use(game, game.Player2.Hero);
            Check(game.Player2.Hero.Health == life - 5, "AV_207p2 deals five");
            Pass(game);
            Check(me.Hero.HeroPower.Card.Id == "AV_207p", "AV_207p2 flips back");
        }
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1;
            Play(game, me, "AV_258");
            var first = me.Hero.HeroPower.Card.Id;
            Check(first.StartsWith("AV_258p"), "AV_258 invokes " + first);
            Use(game);
            Pass(game);
            Check(me.Hero.HeroPower.Card.Id != first, "the element changes");
        }
        // remix 8.68: the same without the Battlecry (Ohn'ahra plays the hero from the deck), and a Casts When Drawn spell she plays.
        foreach (var (hero, cls) in new[] { ("AV_258", CardClass.SHAMAN), ("AV_207", CardClass.PRIEST), ("WW_0700", CardClass.MAGE) })
        {
            var game = New(cls); var me = game.Player1;
            SabberStoneCore.Actions.AutoPlayRules.Play(Entity.FromCard(me, Cards.FromId(hero), zone: me.DeckZone), me.Hero);
            var first = me.Hero.HeroPower.Card.Id;
            Check(first != "AV_258pt7" && first != "WW_0700p", hero + " without its Battlecry has a power that works: " + first);
            Pass(game);
            Check(me.Hero.HeroPower.Card.Id != first, hero + " without its Battlecry turns its power");
        }
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1; var them = game.Player2;
            Deck(me, "CS2_182", "VAC_321t");
            int life = them.Hero.Health, cards = me.DeckZone.Count, held = me.HandZone.Count;
            var rock = me.DeckZone.First(c => c.Card.Id == "VAC_321t");
            SabberStoneCore.Actions.AutoPlayRules.Play(rock, me.Hero);
            Check(them.Hero.Health == life - 2, "an Eruption played from the deck erupts: " + (life - them.Hero.Health));
            Check(me.DeckZone.Count == cards - 1 && me.HandZone.Count == held, "and draws no replacement");
        }
        {
            var game = New(CardClass.WARLOCK); var me = game.Player1;
            var yeti = Theirs(game, Yeti);
            Play(game, me, "AV_316");
            Check(yeti.Damage == 3 && me.Hero.HeroPower.Card.Id == "AV_316hp", "AV_316 sweeps");
            Use(game);
        }
        {
            var game = New(); var me = game.Player1; var them = game.Player2;
            Deck(me, "CS2_182", "CS2_172");
            Theirs(game, Yeti);
            Play(game, me, "WW_0700");
            Check(me.Hero.HeroPower.Card.Id.StartsWith("WW_0700p") && them.BoardZone.Count == 1,
                "WW_0700 keeps the table when the deck had duplicates");
            int life = them.Hero.Health;
            Use(game, them.Hero);
            Check(them.Hero.Health == life - 2, "the bullet deals two");
            Choose(game, me);
            var first = me.Hero.HeroPower.Card.Id;
            Pass(game);
            Check(me.Hero.HeroPower.Card.Id != first, "the bullet changes");
        }
        foreach (var bullet in new[] { "WW_0700p1", "WW_0700p2", "WW_0700p3", "WW_0700p4", "WW_0700p5", "WW_0700p6",
            "WW_0700p7" })
        {
            var game = New(); var me = game.Player1; var them = game.Player2;
            Mine(game, Raptor);
            new SabberStoneCore.Tasks.SimpleTasks.ReplaceHeroPower(Cards.FromId(bullet)).Process(game, me, me.Hero, null);
            int life = them.Hero.Health;
            Use(game, them.Hero);
            Check(them.Hero.Health == life - 2, bullet + " deals two");
            Choose(game, me);
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            me.UsedMana = 0;
            var song = Add(me, "ETC_387");
            Check(game.Process(PlayCardTask.Any(me, song, null, -1, 1)), "ETC_387 is played");
            Pass(game);
            Check(me.BoardZone.Count == 0, "nothing yet");
            Pass(game);
            Check(me.BoardZone.Count(m => m.Card.Id == "ETC_387bt") == 3, "the Ancients arrive");
        }
    }
}
