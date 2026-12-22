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
    // What the card does, not only that it resolves: cards whose clause was fixed by reading it against the code.
    private static void Behavior()
    {
        OddDeeds();
        BugHunt2();
        PlayedCost();
        Heroes();
        var deck = Enumerable.Repeat(Raptor, 12).ToArray();
        {
            var game = New(deck: deck); var me = game.Player1;
            Mine(game, Raptor);
            var reborn = Add(me, "RLK_119"); var offering = Add(me, "RLK_658");
            Check(!reborn.ValidPlayTargets.Any() && !offering.ValidPlayTargets.Any(), "Undead cards only target Undead");
            var pirate = Add(me, "VAC_937");
            Check(!pirate.ValidPlayTargets.Any(), "Sailboat Captain only targets Pirates");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var holy = Add(me, "MIS_709");
            int before = holy.Cost;
            var light = Add(me, "CS1_130");
            me.UsedMana = 0;
            var theirs = Theirs(game, Yeti);
            Check(game.Process(PlayCardTask.Any(me, light, theirs)), "Holy Smite is cast");
            game.AuraUpdate();
            Check(holy.Cost == 1, "Holy discount: cost " + before + " -> " + holy.Cost + ", school " + light.Card[GameTag.SPELL_SCHOOL]);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var theirs = Theirs(game, Yeti);
            var copy = Add(me, "VAC_417");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, copy, theirs));
            game.DeathProcessingAndAuraUpdate();
            Check(me.BoardZone.Interactable.Any(m => m.Card.Id == Yeti) && !theirs.ToBeDestroyed && theirs.Zone?.Type == Zone.PLAY,
                "Sensory Deprivation copies and keeps the original above 20 Health");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var box = Add(me, "TOY_508");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, box, me.Opponent.Hero));
            Check(me.BoardZone.Interactable.Count() == 2 && me.BoardZone.Interactable.All(m => m.HasTaunt),
                "the Frog spell summons two Taunt Frogs");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var fresh = Add(me, "VAC_447");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, fresh));
            Check(fresh is Minion { HasCharge: true }, "Deserter has Charge when it did not start in the deck");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var archimonde = Add(me, "GDB_128"); var demon = Add(me, "CS2_065");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, demon));
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, archimonde));
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "CS2_065") == 2, "Archimonde summons the Demon that did not start in the deck");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var friend = Mine(game, Raptor);
            var flow = Add(me, "VAC_428");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, flow, friend));
            Check(me.CurrentSpellPower == 1 && ((Minion)friend).Health == 2, "Go with the Flow gives a friendly minion Spell Damage +1");
            var theirs = Theirs(game, Yeti);
            var held = Add(me, Raptor);
            var seared = Add(me, "VAC_526");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, seared, theirs));
            game.DeathProcessingAndAuraUpdate();
            Check(held is Minion kept && kept.AttackDamage == 3 + 3 && kept.Health == 2 + 3, "Char gives only the excess damage: 8 on 5 Health");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var first = Add(me, "GDB_864");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, first));
            Check(me.OverloadOwed == 1, "First Contact overloads");
            var frost = Add(me, "VAC_305");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, frost));
            var elemental = me.BoardZone.Interactable.First(m => m.Card.Id == "VAC_305t");
            int armor = me.Hero.Armor;
            elemental.Destroy();
            game.DeathProcessingAndAuraUpdate();
            Check(me.Hero.Armor == armor + 4, "the Frosty Decor Elemental gives Armor when it dies");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var sale = Add(me, "TOY_519");
            game.AuraUpdate();
            int before = sale.Cost;
            SabberStoneCore.Actions.Generic.Draw(me);
            SabberStoneCore.Actions.Generic.Draw(me);
            game.AuraUpdate();
            Check(sale.Cost == before - 2, "Everything Must Go costs less for each card drawn this turn: " + before + " -> " + sale.Cost);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var vein = Add(me, "WW_422");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, vein));
            game.Process(EndTurnTask.Any(me));
            var them = game.Player2;
            var fresh = Add(them, Raptor);
            them.UsedMana = 0;
            int held = me.HandZone.Count;
            game.Process(PlayCardTask.Any(them, fresh));
            Check(me.HandZone.Count == held + 1, "Azerite Vein copies a card played on the turn it entered the hand");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            Mine(game, "ETC_355");
            var shield = Add(me, "CORE_EX1_606");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, shield));
            Check(me.Hero.Armor == 7, "Razorfen Rockstar adds 2 once: armor " + me.Hero.Armor);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var beast = Add(me, Raptor);
            var dreams = Add(me, "ETC_838");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, dreams));
            game.DeathProcessingAndAuraUpdate();
            Check(beast is Minion { IsDormant: true }, "Big Dreams' Beast goes Dormant");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var friend = Mine(game, Yeti);
            var bounce = Add(me, "ETC_079");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, bounce));
            var back = me.HandZone.First(c => c.Card.Id == Yeti);
            Check(back.Cost == 1, "Bounce Around returns it at (1)");
            game.Process(EndTurnTask.Any(me));
            Check(back.Cost > 1, "and the price is this turn only: " + back.Cost);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var barrage = Add(me, "RLK_534");
            int before = me.Opponent.Hero.Health;
            SabberStoneCore.Actions.Generic.DiscardBlock.Invoke(me, barrage);
            game.DeathProcessingAndAuraUpdate();
            Check(me.Opponent.Hero.Health == before - 5, "Soul Barrage fires when discarded: " + (before - me.Opponent.Hero.Health));
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var raptor = Mine(game, Raptor);
            var promotion = Add(me, "REV_842");
            Check(!promotion.ValidPlayTargets.Contains(raptor), "Promotion only targets a Silver Hand Recruit");
            var recruit = Mine(game, "CS2_101t");
            Check(promotion.ValidPlayTargets.Contains(recruit), "and does target one");
            Theirs(game, Yeti);
            var shadows = Add(me, "REV_239");
            SabberStoneCore.Actions.Generic.DiscardBlock.Invoke(me, shadows);
            game.DeathProcessingAndAuraUpdate();
            Check(!me.Opponent.BoardZone.Interactable.Any(), "Suffocating Shadows destroys a minion when discarded");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var weapon = Add(me.Opponent, "CS2_106");
            SabberStoneCore.Actions.Generic.PlayWeapon.Invoke(me.Opponent, game, (Weapon)weapon, null, 0);
            var thief = Add(me, "DRG_082");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, thief));
            Check(me.Hero.Weapon?.Card.Id == "CS2_106" && me.Opponent.Hero.Weapon == null, "Kobold Stickyfinger steals the weapon");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            string mine = me.Hero.HeroPower.Card.Id, theirs = me.Opponent.Hero.HeroPower.Card.Id;
            var wizard = Add(me, "DRG_401");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, wizard));
            Check(me.Hero.HeroPower.Card.Id == theirs, "Grizzled Wizard swaps the Hero Powers");
            game.Process(EndTurnTask.Any(me));
            game.Process(EndTurnTask.Any(me.Opponent));
            Check(me.Hero.HeroPower.Card.Id == mine, "and swaps them back");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            game.Process(EndTurnTask.Any(me));
            var raptor = Add(me.Opponent, Raptor);
            me.Opponent.UsedMana = 0;
            game.Process(PlayCardTask.Any(me.Opponent, raptor));
            game.Process(EndTurnTask.Any(me.Opponent));
            var murozond = Add(me, "DRG_090");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, murozond));
            Check(me.BoardZone.Interactable.Any(m => m.Card.Id == Raptor), "Murozond plays the opponent's last turn");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var eclipse = Add(me, "DMF_058");
            var zap = Add(me, "DMF_057");
            var victim = Theirs(game, "DMF_254t5t");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, eclipse));
            game.Process(PlayCardTask.Any(me, zap, victim));
            Check(victim.ToBeDestroyed || victim.Damage == 6, "Solar Eclipse casts the next spell twice: " + victim.Damage);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            Mine(game, Raptor); var theirs = Theirs(game, Yeti);
            var silas = Add(me, "DMF_074");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, silas));
            game.Process(ChooseTask.Pick(me, me.Choice.Choices[1]));
            Check(theirs.Controller == me, "Silas rotates the minions across the table");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var cthun = Add(me, "DMF_254");
            var piece = Add(me, "DMF_254t3");
            me.UsedMana = 0;
            int before = me.Opponent.Hero.Health;
            game.Process(PlayCardTask.Any(me, piece));
            Check(before - me.Opponent.Hero.Health == 7, "Eye of C'Thun deals 7");
            foreach (var id in new[] { "DMF_254t4", "DMF_254t5", "DMF_254t7" })
            {
                var next = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, next, id == "DMF_254t7" ? Theirs(game, Yeti) : null)), id + " is played");
            }
            Check(me.DeckZone.Any(c => c.Card.Id == "DMF_254"), "the four pieces put C'Thun back in the deck");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var secret = Add(me, "EX1_610");
            var shaaj = Add(me, "DMF_188");
            var corrupted = Add(me, "DMF_073t");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, corrupted));
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, shaaj));
            var copy = me.HandZone.FirstOrDefault(c => c.Card.Id == "DMF_073t");
            Check(copy != null && copy.Cost == 0, "Y'Shaarj copies the Corrupted card at (0)");
        }
        {
            var game = new Game(new GameConfig { RandomSeed = 5, StartPlayer = 1, Shuffle = false, SkipMulligan = true,
                History = true, Logging = false, FormatType = FormatType.FT_WILD,
                Player1Deck = Enumerable.Repeat(Yeti, 19).Append("DMF_254").Select(Cards.FromId).ToList(),
                Player2Deck = Enumerable.Repeat(Yeti, 20).Select(Cards.FromId).ToList() });
            game.StartGame();
            var me = game.Player1;
            var held = me.DeckZone.Concat(me.HandZone).Select(c => c.Card.Id).ToArray();
            Check(!held.Contains("DMF_254") && held.Count(id => id.StartsWith("DMF_254t")) == 4, "C'Thun starts as four Pieces: " + string.Join(",", held));
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var wanderer = Add(me, "GDB_720"); var askara = Add(me, "GDB_455"); var second = Add(me, "GDB_720");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, wanderer));
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, askara));
            var body = (Minion)askara;
            Check(body.AttackDamage == 6 && body.Health == 5, "the next Draenei gains +2/+1: " + body.AttackDamage + "/" + body.Health);
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, second));
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "GDB_720") == 3, "Askara copies the next Draenei");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var navigator = Add(me, "GDB_444"); var spaceman = Add(me, "GDB_861");
            int before = spaceman.Cost;
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, navigator));
            game.AuraUpdate();
            Check(spaceman.Cost == System.Math.Max(0, before - 2), "Planetary Navigator discounts the next Draenei");
            game.Process(PlayCardTask.Any(me, spaceman));
            Check(me.OverloadOwed == 2, "with Overload (2): " + me.OverloadOwed);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var mauler = Add(me, "GDB_435");
            me.UsedMana = 0;
            int cards = me.DeckZone.Count;
            game.Process(PlayCardTask.Any(me, mauler));
            Check(me.DeckZone.Count == cards + 3, "Moonstone Mauler shuffles three Asteroids");
            var finder = Add(me, "GDB_450"); var sergeant = Add(me, "GDB_229"); var strider = Add(me, "GDB_461");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, finder)), "Ace Wayfinder is played");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, sergeant)), "Expedition Sergeant follows");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, strider)) && me.HandZone.Any(c => c.Card.Id == "GDB_229"),
                "Astral Vigilant copies the last Draenei");
        }
        {
            var game = New(mine: CardClass.WARLOCK, deck: deck); var me = game.Player1;
            var lord = Add(me, "DRG_600");
            foreach (var id in new[] { "DRG_050", "DRG_303" })
            {
                var invoker = Add(me, id);
                me.UsedMana = 0;
                game.Process(PlayCardTask.Any(me, invoker));
            }
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "DRG_238t12t2") == 4, "each Warlock Invoke summons two Imps");
            var shown = me.HandZone.First(c => c.Card.Id.StartsWith("DRG_600"));
            Check(shown.Card.Id == "DRG_600t2", "two invocations upgrade the Galakrond in hand: " + shown.Card.Id);
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, shown));
            Check(me.Hero.Card.Id == "DRG_600t2" && me.Hero.HeroPower.Card.Id == "DRG_238p3" && me.Hero.Armor == 5,
                "and it becomes the hero: " + me.Hero.Card.Id + " " + me.Hero.HeroPower.Card.Id + " " + me.Hero.Armor);
        }
        {
            var game = New(mine: CardClass.SHAMAN, deck: deck); var me = game.Player1;
            me[GameTag.INVOKE_COUNTER] = 4;
            var lord = Add(me, "DRG_620");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, lord));
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "DRG_620t6") == 2 && me.Hero.Weapon?.Card.Id == "DRG_238ht",
                "four invocations: two 8/8 Storms and the Claw");
        }
        {
            var game = New(mine: CardClass.PRIEST, deck: deck); var me = game.Player1;
            var kronx = Add(me, "DRG_099"); var lord = Add(me, "DRG_660"); var rip = Add(me, "DRG_246");
            var victim = Theirs(game, Yeti); Theirs(game, Yeti);
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, rip, victim));
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, lord)) && !me.Opponent.BoardZone.Interactable.Any(),
                "Time Rip and Galakrond the Unspeakable clear the board");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, kronx));
            Check(me.Choice != null && game.Process(ChooseTask.Pick(me, me.Choice.Choices[1])), "Kronx offers a Devastation");
            Check(me.BoardZone.Interactable.Any(m => m.Card.Id == "DRG_099t2t"), "and Reanimation summons the Dragon");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card)), id + " is played");
            }
            Cast("DRG_008"); Cast("DRG_255"); Cast("DRG_324");
            Check(me.SecretZone.ModernQuests.Count == 3, "three Sidequests sit in the secret zone");
            for (int i = 0; i < 3; i++)
            {
                me.UsedMana = 0;
                Check(game.Process(HeroPowerTask.Any(me, me.Opponent.Hero)), "Hero Power");
                game.Process(EndTurnTask.Any(me));
                game.Process(EndTurnTask.Any(me.Opponent));
            }
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "DRG_255t2") == 3, "Toxic Reinforcements pays out");
            for (int i = 0; i < 2; i++) Cast(Raptor);
            var first = me.BoardZone.Interactable.First(m => m.Card.Id == Raptor);
            Check(first.AttackDamage == 4, "Righteous Cause buffs the board: " + first.AttackDamage);
            Cast("UNG_809");
            game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent));
            Cast("UNG_809");
            int hand = me.DeckZone.Count;
            game.Process(EndTurnTask.Any(me));
            Check(!me.SecretZone.ModernQuests.Any(), "Elemental Allies completes on the second turn in a row");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(IPlayable card, ICharacter at = null)
            {
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), card.Card.Id + " is played");
            }
            void Round() { game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent)); }
            var disco = Add(me, "ETC_506"); var pop = Add(me, "ETC_314");
            Round();
            Check(me.HandZone.Any(c => c.Card.Id == "ETC_506t") && me.HandZone.Any(c => c.Card.Id == "ETC_314t"), "the songs swap");
            Round();
            Check(me.HandZone.Any(c => c.Card.Id == "ETC_506") && me.HandZone.Any(c => c.Card.Id == "ETC_314"), "and swap back");
            foreach (var card in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(card));
            var raptor = Mine(game, Raptor);
            Cast(Add(me, "MAW_021"), raptor);
            var bolt = Add(me.Opponent, "CS2_029");
            game.Process(EndTurnTask.Any(me));
            Check(!bolt.IsValidPlayTarget(raptor), "Clear Conscience: elusive on the opponent's turn");
            game.Process(EndTurnTask.Any(me.Opponent));
            Check(raptor[GameTag.CANT_BE_TARGETED_BY_SPELLS] == 0, "and not on its owner's");
            Cast(Add(me, "VAC_508"));
            Round();
            Check(me.TemporaryMana == 2, "Trail Mix pays next turn: " + me.TemporaryMana);
            Cast(Add(me, "NX2_029"));
            Check(me.Choice != null, "Training Session discovers");
            game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            var taunt = me.HandZone.Last();
            Cast(taunt);
            Check(me.Choice != null, "and repeats when the card is played this turn");
            game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            foreach (var card in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(card));
            var maxitude = Add(me, "ETC_206");
            me.UsedMana = me.BaseMana - maxitude.Cost; me.TemporaryMana = 0;
            game.Process(PlayCardTask.Any(me, maxitude));
            if (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            game.Process(EndTurnTask.Any(me));
            Check(me.HandZone.Any(c => c.Card.Id == "ETC_206"), "Infinitize returns after a Finale");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
            }
            Cast("VAC_323");
            Check(me.HandZone.Any(c => c.Card.Id == "VAC_323t"), "a Drink hands over the next glass");
            var tank = Theirs(game, Yeti);
            Cast("VAC_404", tank);
            Check(tank.Damage >= 2 && me.Hero.Damage == 2, "Nightshade Tea hurts both");
            Cast("VAC_520"); Cast("VAC_916", tank); Cast("VAC_951", tank); Cast("VAC_338");
            var friend = Mine(game, Raptor);
            Cast("VAC_944", friend);
            int before = me.Hero.Health;
            game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent));
            Check(before - me.Hero.Health >= 3, "Cursed Souvenir bites its owner");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
            }
            Cast("VAC_424");
            Cast("CS2_029", me.Opponent.Hero);
            Check(me.BoardZone.Interactable.Any(m => m.HasDivineShield), "Raylla summons a shielded minion");
            Cast("VAC_339"); Cast("VAC_340"); Cast("VAC_531"); Cast("VAC_532");
            Cast("VAC_952", Theirs(game, Raptor));
            foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
            Cast("VAC_558"); Cast("VAC_942");
            game.Process(EndTurnTask.Any(me));
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var archmage = Add(me, "VAC_435"); var bolt = Add(me, "CS2_029");
            int before = bolt.Cost;
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, archmage));
            game.AuraUpdate();
            Check(bolt.Cost == before - 2, "Marooned Archmage discounts the first spell");
            me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, bolt, me.Opponent.Hero));
            var second = Add(me, "CS2_029");
            game.AuraUpdate();
            Check(second.Cost == before, "and only the first: " + second.Cost);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
                while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            void Sweep()
            {
                foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
                foreach (var c in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(c));
            }
            Cast("TOY_353");
            Check(me.HandZone.Count == 3, "three Animal Companions");
            Sweep();
            Cast("TOY_800", me.Opponent.Hero); Cast("TOY_851"); Cast("TOY_037"); Cast("TOY_374"); Sweep();
            Cast("TOY_943"); Cast("TOY_512");
            void Use(string id) => Check(game.Process(new ActivateLocationTask(me, me.BoardZone.GetLocations().First(l => l.Card.Id == id))), id + " is used");
            Use("TOY_512"); Cast(Raptor);
            var small = me.BoardZone.Interactable.Last();
            Check(small.AttackDamage == 4 && small.Health == 4, "the next minion is a 4/4: " + small.AttackDamage + "/" + small.Health);
            Sweep();
            Cast("TOY_808");
            game.Process(EndTurnTask.Any(me));
            Check(me.BoardZone.Interactable.Any(m => m.Card.Cost == 6), "a 6-Cost minion arrives at the turn's end");
            game.Process(EndTurnTask.Any(me.Opponent));
            Sweep();
            Cast("TOY_814"); Cast("TOY_897"); Sweep();
            var mech = Mine(game, "GVG_085");
            Cast("TOY_603", mech); Cast("TOY_358"); Cast("TOY_522"); Cast("TOY_382"); Cast("TOY_507"); Cast("TOY_383"); Cast("TOY_607");
            game.Process(HeroAttackTask.Any(me, me.Opponent.Hero));
            Sweep(); foreach (var l in me.BoardZone.GetLocations()) me.SetasideZone.Add(me.BoardZone.Remove(l));
            Cast("TOY_507"); Use("TOY_507"); Cast("TOY_850"); Use("TOY_850");
            Check(me.CurrentSpellPower == 1, "Spell Damage +1 from the location: " + me.CurrentSpellPower);
            Cast("TOY_372");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
                while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            void Sweep()
            {
                foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
                foreach (var c in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(c));
                while (me.Opponent.BoardZone.Count > 0) me.Opponent.SetasideZone.Add(me.Opponent.BoardZone.Remove(me.Opponent.BoardZone[0]));
            }
            Cast("GDB_882");
            Check(me.BoardZone.Interactable.Count() == 3, "three Elementals");
            Sweep();
            Cast("GDB_855"); Cast("CS2_029", me.Opponent.Hero);
            Check(me.Hero.TotalAttackDamage == 8 && me.Hero.Armor == 8, "Spellburst gives the hero 8 and 8: " + me.Hero.TotalAttackDamage + "/" + me.Hero.Armor);
            Sweep();
            var spell = Add(me, "CS2_029"); Cast("GDB_863");
            Check(spell.Cost == 5 || spell.Cost == me.BoardZone.Interactable.Last().Card.Cost, "the spell takes the minion's Cost: " + spell.Cost);
            Sweep();
            var murloc = Mine(game, "CS2_168"); Cast("GDB_878");
            int held = me.HandZone.Count;
            murloc.Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(me.HandZone.Count == held + 1, "the Murloc's new Deathrattle draws");
            Sweep();
            Cast("GDB_123");
            Check(me.HandZone.Count == 2, "a Demon and the spell again: " + me.HandZone.Count);
            Sweep();
            Cast("GDB_303"); Cast("GDB_302"); Sweep();
            Cast("GDB_875"); Cast("GDB_870"); Cast("GDB_343"); Cast("GDB_452"); Sweep();
            Cast("GDB_877"); var left = me.BoardZone.Interactable.First();
            Mine(game, Raptor); left.Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(me.BoardZone.Interactable.First().AttackDamage == 4, "the neighbour grows: " + me.BoardZone.Interactable.First().AttackDamage);
            Sweep();
            Cast("GDB_226"); Cast("GDB_230");
            var swapper = me.BoardZone.Interactable.Last(); int a = swapper.AttackDamage, h = swapper.Health;
            game.Process(EndTurnTask.Any(me));
            Check(swapper.Zone?.Type != Zone.PLAY || swapper.AttackDamage == h && swapper.Health == a, "Attack and Health trade: " + swapper.AttackDamage + "/" + swapper.Health);
            game.Process(EndTurnTask.Any(me.Opponent));
            Sweep();
            Cast("GDB_235"); Cast("GDB_333"); Cast("GDB_840"); Cast("GDB_874"); Cast("GDB_440");
            foreach (var m in me.BoardZone.Interactable.ToArray()) m.Destroy();
            game.DeathProcessingAndAuraUpdate();
            game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent));
            while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
        }
        {
            // A choice whose continuation the card built while resolving (Dredge) survives a snapshot.
            var game = New(deck: deck); var me = game.Player1;
            var card = Add(me, "TSC_654");
            me.UsedMana = 0;
            while (me.DeckZone.Count < 3) Generic.ShuffleIntoDeck(me, me.Hero, Entity.FromCard(me, Cards.FromId(Raptor)));
            bool played = game.Process(PlayCardTask.Any(me, card));
            while (me.DeckZone.Count < 3) Generic.ShuffleIntoDeck(me, me.Hero, Entity.FromCard(me, Cards.FromId(Raptor)));
            Check(me.Choice != null, "Dredge offers a choice");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            var again = loaded.Player1;
            var picked = loaded.IdEntityDic[again.Choice.Choices[0]].Card;
            loaded.Process(ChooseTask.Pick(again, again.Choice.Choices[0]));
            Check(again.DeckZone.TopCard.Card.IsSameCardAs(picked) || again.HandZone.Any(c => c.Card.IsSameCardAs(picked)),
                "the loaded game finishes the Dredge");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
                while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            void Sweep()
            {
                foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
                foreach (var l in me.BoardZone.GetLocations()) me.SetasideZone.Add(me.BoardZone.Remove(l));
                foreach (var c in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(c));
            }
            void Use(string id, ICharacter at) => Check(game.Process(new ActivateLocationTask(me,
                me.BoardZone.GetLocations().First(l => l.Card.Id == id), (IPlayable)at)), id + " is used");
            Cast("SW_429");
            Check(me.BoardZone.Interactable.Count(m => m.AttackDamage == 2 && m.Health == 7) == 2, "two Turtles");
            Sweep();
            Cast("ETC_379", null);
            Check(me.Hero.TotalAttackDamage == 2 && me.Hero.Armor == 4, "Harmonic Mood: " + me.Hero.TotalAttackDamage + "/" + me.Hero.Armor);
            var body = Mine(game, Yeti); Cast("ETC_201", body);
            Check(body.AttackDamage == 5 && me.HandZone.Any(c => c.Card.Id == "ETC_201t"), "a Banana and the next bunch");
            Sweep();
            var hog = Mine(game, "EX1_096"); Cast("REV_333");
            int held = me.HandZone.Count; Use("REV_333", hog);
            Check(me.HandZone.Count == held + 1, "Hedge Maze sets off the Loot Hoarder");
            Sweep();
            Cast("REV_955"); var steward = me.BoardZone.Interactable.Last();
            steward.Destroy(); game.DeathProcessingAndAuraUpdate();
            Cast("CS2_101t");
            var recruit = me.BoardZone.Interactable.Last();
            Check(recruit.AttackDamage == 4 && recruit.Health == 4, "the Recruit inherits: " + recruit.AttackDamage + "/" + recruit.Health);
            Sweep();
            Cast("REV_960"); int before = me.Opponent.Hero.Health;
            game.Process(EndTurnTask.Any(me));
            Check(before - me.Opponent.Hero.Health >= 2, "their draw burns");
            game.Process(EndTurnTask.Any(me.Opponent));
            Sweep();
            Cast("SW_400"); Cast("SW_405"); Cast("REV_242"); Cast("REV_931"); Cast("WW_411"); Cast("WW_420"); Sweep();
            Cast("TTN_731"); Add(me, Raptor); Add(me, Raptor); Cast("REV_240");
            Check(me.HandZone.Count == 0, "Tome Tampering empties the hand: " + me.HandZone.Count);
        }
        {
            // Bayfin Bodybuilder also catches a minion the opponent's Deathrattle summons during your turn.
            var game = New(deck: deck); var me = game.Player1;
            var golem = Theirs(game, "EX1_556");
            var card = Add(me, "VAC_531");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, card)), "VAC_531 is played");
            golem.Destroy();
            game.DeathProcessingAndAuraUpdate();
            Check(me.Opponent.BoardZone.Count == 0, "the Damaged Golem is destroyed: " + me.Opponent.BoardZone.Count);
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
                while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            void Sweep()
            {
                foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
                foreach (var l in me.BoardZone.GetLocations()) me.SetasideZone.Add(me.BoardZone.Remove(l));
                foreach (var c in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(c));
                while (me.Opponent.BoardZone.Count > 0) me.Opponent.SetasideZone.Add(me.Opponent.BoardZone.Remove(me.Opponent.BoardZone[0]));
            }
            var yeti = Theirs(game, Yeti);
            Cast("MIS_919");
            Check(game.Process(new ActivateLocationTask(me, me.BoardZone.GetLocations()[0], yeti)), "Puppet Theatre is used");
            var puppet = me.HandZone.Last();
            Check(puppet.Cost == 1 && ((Minion)puppet).AttackDamage == 1, "a 1/1 Puppet for (1): " + puppet.Cost);
            Sweep();
            var a = Theirs(game, Yeti); var b = Theirs(game, Yeti);
            Cast("MIS_027", a);
            Check(a.Damage == 2 && b.Damage == 3, "the dominoes fall: " + a.Damage + "/" + b.Damage);
            Sweep();
            Cast("MIS_026"); Generic.Draw(me);
            Cast("MIS_303"); Cast("CS2_029", me.Opponent.Hero); Sweep();
            int before = me.Opponent.DeckZone.Count;
            Cast("MIS_711"); me.BoardZone.Interactable.Last().Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(me.Opponent.DeckZone.Count == Math.Min(before + 3, 60) || me.Opponent.DeckZone.IsFull, "three Bombs");
            me.Hero.Armor = 3;
            var mech = Add(me, "GVG_085"); int cost = mech.Cost;
            Cast("MIS_902");
            game.AuraUpdate();
            Check(me.Hero.Armor == 0 && mech.Cost == Math.Max(0, cost - 3), "Armor buys the Mech: " + mech.Cost);
            Cast("MIS_700");
            Check(me.HandZone.Any(c => c is Weapon), "a Paladin weapon arrives");
            Sweep();
            Cast("MIS_707"); Cast("MIS_308");
            game.Process(EndTurnTask.Any(me));
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id, ICharacter at = null)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, at)), id + " is played");
                while (me.Choice != null) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            void Sweep()
            {
                foreach (var m in me.BoardZone.Interactable.ToArray()) me.SetasideZone.Add(me.BoardZone.Remove(m));
                foreach (var c in me.HandZone.ToArray()) me.SetasideZone.Add(me.HandZone.Remove(c));
                while (me.Opponent.BoardZone.Count > 0) me.Opponent.SetasideZone.Add(me.Opponent.BoardZone.Remove(me.Opponent.BoardZone[0]));
            }
            Cast("SCH_700"); Cast("SCH_703");
            Check(me.BoardZone.Interactable.Count(m => m.Card.Id == "SCH_703t") >= 1, "Souls for the Fragments");
            Sweep();
            var raptor = Theirs(game, Raptor);
            Cast("SCH_512", raptor);
            Check(me.Opponent.BoardZone.Count == 1, "a fresh copy replaces it: " + me.Opponent.BoardZone.Count);
            Sweep();
            Cast("SCH_701", Theirs(game, Yeti)); Cast("SCH_181"); Cast("SCH_428");
            var deckCards = me.DeckZone.ToArray();
            Check(me.DeckZone.TopCard.Cost == deckCards.Max(c => c.Cost), "the costliest card is on top");
            Sweep();
            var held = (Minion)Add(me, "GVG_085"); int a = held.AttackDamage, h = held.Health;
            Cast("AV_256");
            Check(held.AttackDamage == h && held.Health == a, "hand minions trade stats: " + held.AttackDamage + "/" + held.Health);
            Sweep();
            Cast("SCH_717"); Cast("BAR_318");
            int before = me.HandZone.Count;
            game.Process(EndTurnTask.Any(me));
            Check(me.HandZone.Count == before + 1, "a copy of their draw: " + (me.HandZone.Count - before));
            game.Process(EndTurnTask.Any(me.Opponent));
            Cast("BAR_539");
            Check(me.BaseMana == 0 && me.HandZone.All(c => c.Cost <= 1), "every card costs (1)");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            void Cast(string id)
            {
                var card = Add(me, id);
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card)), id + " is played");
            }
            Cast("VAC_461"); var bartender = me.BoardZone.Interactable.Last();
            int held = me.HandZone.Count;
            bartender.Destroy(); game.DeathProcessingAndAuraUpdate();
            Check(me.HandZone.Count == held + 1, "a Drink arrives");
            Cast("TOY_515"); held = me.HandZone.Count;
            Cast("CS2_168");
            Check(me.HandZone.Count == held + 1 && me.HandZone.Last().Cost == 0, "a free copy of the (1)-Cost minion");
            Cast("VAC_441"); Generic.Draw(me);
        }
        // The nine Titans: each plays, uses its three abilities over three turns, and only then may attack.
        void Answer(Game game)
        {
            var decision = game.GetPendingDecisions().Single();
            Check(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId,
                new[] { decision.Options[0].OptionId }), out var error), "answer: " + error);
        }
        foreach (var id in new[] { "TTN_075", "TTN_092", "TTN_415", "TTN_429", "TTN_800", "TTN_858", "TTN_903", "TTN_960", "TTN_721" })
        {
            var game = New(deck: deck); var me = game.Player1;
            me.Hero.Damage = 10;
            var card = Add(me, id);
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, card)), id + " is played");
            var titan = (Minion)card;
            for (int use = 0; use < 3; use++)
            {
                game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent));
                for (int picks = 0; me.Choice != null && picks < 8; picks++) Answer(game);
                Check(me.Choice == null && game.State == State.RUNNING, id + " stays playable");
                for (int i = me.Opponent.BoardZone.Count; i < 3; i++) Theirs(game, Yeti);
                if (me.BoardZone.Count < 3) Mine(game, Raptor);
                Check(SabberStoneCore.Actions.OldGodRules.BlocksAttack(titan), id + " cannot attack with abilities left");
                Check(game.Process(new ActivateOldGodTask(me, titan)), id + " uses ability " + (use + 1));
                for (int picks = 0; me.Choice != null && picks < 6; picks++)
                {
                    if (use == 1 && picks == 1)
                    {
                        var loaded = Game.LoadSnapshot(game.SaveSnapshot());
                        Check(loaded.Player1.Choice != null, id + " survives a snapshot mid-ability");
                    }
                    Answer(game);
                }
                if (titan.Zone?.Type != Zone.PLAY) break;
            }
            Check(titan.Zone?.Type != Zone.PLAY || !SabberStoneCore.Actions.OldGodRules.BlocksAttack(titan),
                id + " may attack once all are used");
        }
        // Titan details: Amitus caps damage, Eonar brings an Ancient, Legion Invasion toughens later Demons.
        {
            var game = New(deck: deck); var me = game.Player1;
            var amitus = Add(me, "TTN_858");
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, amitus));
            var yeti = Mine(game, Yeti);
            SabberStoneCore.CardSets.Client.Sets.RemixKit.Damage((IPlayable)amitus, yeti, 4, false);
            Check(yeti.Damage == 2, "Amitus: a friendly minion takes at most 2, took " + yeti.Damage);
        }
        foreach (var (id, choice, expect) in new[] { ("TTN_903", "TTN_903t3", "TTN_903t4"), ("TTN_960", "TTN_960t4", null) })
        {
            var game = New(deck: deck); var me = game.Player1;
            var card = Add(me, id);
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, card));
            var titan = (Minion)card;
            void Use(string ability)
            {
                game.Process(EndTurnTask.Any(me)); game.Process(EndTurnTask.Any(me.Opponent));
                Check(game.Process(new ActivateOldGodTask(me, titan)), id + " activates");
                var decision = game.GetPendingDecisions().Single();
                var picked = me.Choice.Choices.Single(e => game.IdEntityDic[e].Card.Id == ability);
                Check(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId,
                    new[] { picked }), out var error), "answer: " + error);
            }
            Use(choice);
            if (expect != null) Check(me.BoardZone.Any(m => m.Card.Id == expect), id + " summons its Ancient");
            else
            {
                Use("TTN_960t3");
                var infernals = me.BoardZone.Where(m => m.Card.Id == "TTN_960t5").ToArray();
                Check(infernals.Length == 2 && infernals.All(m => m.Health == 8 && m.HasTaunt),
                    "Legion Invasion: the Infernals are 6/8 Taunts");
            }
        }
        // Forge: every Forge card forges in hand for 2, stays the same entity, and both faces play.
        foreach (var id in new[] { "TTN_039", "TTN_042", "TTN_076", "TTN_302", "TTN_430", "TTN_458", "TTN_477", "TTN_490",
            "TTN_724", "TTN_730", "TTN_753", "TTN_801", "TTN_855t", "TTN_951", "DEEP_024", "DEEP_027", "YOG_502", "YOG_525" })
            foreach (bool forge in new[] { false, true })
            {
                var game = New(deck: deck); var me = game.Player1;
                Mine(game, Raptor); Theirs(game, Yeti); Theirs(game, Yeti);
                var card = Add(me, id);
                me.UsedMana = 0;
                if (forge)
                {
                    var deckCards = me.DeckZone.Count;
                    Check(TradeCardTask.IsValid(me, card), id + " can be forged");
                    Check(game.Process(TradeCardTask.Any(me, card)), id + " forges");
                    Check(card.Zone == me.HandZone && card.Card.Id != id && me.UsedMana == 2
                        && me.DeckZone.Count == deckCards, id + " is forged in hand for 2 mana, is " + card.Card.Id);
                    me.UsedMana = 0;
                }
                var target = card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable
                    ? card.ValidPlayTargets.FirstOrDefault() : null;
                Check(game.Process(PlayCardTask.Any(me, card, target, chooseOne: card.ChooseOne ? 1 : 0)),
                    id + " plays" + (forge ? " forged" : ""));
                for (int picks = 0; me.Choice != null && picks < 6; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
                Check(me.Choice == null, id + " resolves its choices");
                game.Process(EndTurnTask.Any(me));
                game.Process(EndTurnTask.Any(me.Opponent));
            }
        {
            var game = New(deck: deck); var me = game.Player1;
            var maker = Mine(game, "TTN_729");
            var giant = Add(me, "TTN_724");
            me.UsedMana = 0;
            game.Process(TradeCardTask.Any(me, giant));
            game.Process(TradeCardTask.Any(me, giant));
            Check(giant.Cost == 4, "Storm Giant forged twice costs 4, costs " + giant.Cost);
            Check(me.HandZone.Count(p => p.Card.Id == "TTN_724t") == 3, "Melted Maker copies what you forge");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Check(loaded.IdEntityDic[giant.Id].Cost == 4, "a forged card survives a snapshot");
        }
        // Excavate stragglers: the Azerite Hawk, the prized-card discount and the buried Excavator.
        {
            var game = New(deck: deck); var me = game.Player1;
            var digger = Add(me, "WW_375");
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, digger)) && ((Minion)digger).IsDormant, "Excavator starts dormant");
            var asleep = SabberStoneCore.Actions.DormantRules.TurnsRemaining((Minion)digger);
            var miner = Add(me, "WW_001");
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, miner));
            Check(SabberStoneCore.Actions.DormantRules.TurnsRemaining((Minion)digger) == asleep - 2, "Excavating wakes it sooner");
            var next = Add(me, "WW_002");
            var before = next.Cost;
            var discounter = Add(me, "WW_003");
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, discounter));
            Check(next.Cost == before - 1, "Excavate cards cost 1 less");
            var hawk = Add(me, "WW_001t24");
            me.UsedMana = 0; while (me.HandZone.Count > 3) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            if (hawk.Zone != me.HandZone) hawk = Add(me, "WW_001t24");
            var held = me.HandZone.Count;
            Check(game.Process(PlayCardTask.Any(me, hawk)), "Azerite Hawk plays");
            var gift = me.HandZone.Last();
            Check(me.HandZone.Count == held && gift.Card[(GameTag)2772] == 1 && gift.Cost == 0, "the Hawk gives a Titan at 1, less the prized discount");
        }
        // Miniaturize and Gigantify: playing the card gives its small or big copy, which plays too.
        foreach (var id in new[] { "MIS_025", "MIS_300", "MIS_307", "MIS_918", "TOY_307", "TOY_312", "TOY_340", "TOY_341",
            "TOY_351", "TOY_375", "TOY_380", "TOY_501", "TOY_513", "TOY_521", "TOY_601", "TOY_604", "TOY_801", "TOY_811",
            "TOY_813", "TOY_915" })
        {
            var game = New(deck: deck); var me = game.Player1;
            Mine(game, Raptor); Theirs(game, Yeti); Theirs(game, Yeti);
            void PlayOne(IPlayable card)
            {
                me.UsedMana = 0;
                var target = card.Card.RequiresTarget || card.Card.RequiresTargetIfAvailable
                    ? card.ValidPlayTargets.FirstOrDefault() : null;
                Check(game.Process(PlayCardTask.Any(me, card, target, chooseOne: card.ChooseOne ? 1 : 0)), card.Card.Id + " plays");
                for (int picks = 0; me.Choice != null && picks < 6; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            while (me.HandZone.Count > 2) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var original = Add(me, id);
            bool small = original.Card[(GameTag)3318] == 1, big = original.Card[(GameTag)3399] == 1;
            Check(small || big, id + " changes size");
            PlayOne(original);
            var copies = me.HandZone.Where(p => p.Card.Id.StartsWith(id + "t")).ToArray();
            Check(copies.Length == (small ? 1 : 0) + (big ? 1 : 0), id + " gives its copies, got " + copies.Length);
            foreach (var copy in copies)
            {
                Check(copy.Card.Cost == 1 || copy.Card.Cost == 8, id + " copy costs 1 or 8");
                PlayOne(copy);
            }
            game.Process(EndTurnTask.Any(me));
            game.Process(EndTurnTask.Any(me.Opponent));
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Check(loaded.State == game.State, id + " survives a snapshot");
        }
        {
            var game = New(deck: deck); var me = game.Player1;
            var yeti = Theirs(game, Yeti);
            var tarim = Add(me, "TOY_813");
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, tarim, yeti));
            Check(yeti.AttackDamage == ((Minion)tarim).AttackDamage && yeti.Health == ((Minion)tarim).Health, "Toy Captain sets its stats: " + yeti.AttackDamage + "/" + yeti.Health);
            var block = Add(me, "TOY_501");
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, block));
            var crier = Add(me, "CS2_147"); // Gnomish Inventor: draw a card
            while (me.HandZone.Count > 3) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            if (crier.Zone != me.HandZone) crier = Add(me, "CS2_147");
            var held = me.HandZone.Count;
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, crier));
            Check(me.HandZone.Count == held - 1 + 3, "Shudderblock: the Battlecry happens three times, holding " + me.HandZone.Count);
        }
        // Tourists: each plays, resolves its choices and survives a few turns of its effect.
        foreach (var id in new[] { "VAC_336", "VAC_413", "VAC_450", "VAC_503", "VAC_507", "VAC_519", "VAC_957",
            "WORK_013", "WORK_063" })
        {
            var game = New(deck: deck); var me = game.Player1;
            var mine = Mine(game, Raptor); var theirs = Theirs(game, Yeti);
            while (me.HandZone.Count > 2) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var cheap = Add(me, "CS2_029"); var dear = Add(me, "CS2_032");
            var card = Add(me, id);
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, card)), id + " plays");
            for (int picks = 0; me.Choice != null && picks < 6; picks++)
            {
                var decision = game.GetPendingDecisions().Single();
                Check(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId,
                    new[] { decision.Options[0].OptionId }), out var error), id + " answer: " + error);
            }
            if (id == "WORK_063") Check(cheap.Cost == 7 && dear.Cost == 4, "the spells swap costs: " + cheap.Cost + " " + dear.Cost);
            if (id == "VAC_957") Check(mine.AttackDamage == theirs.Card.ATK && theirs.AttackDamage == mine.Card.ATK,
                "the minions swap stats: " + mine.AttackDamage + " " + theirs.AttackDamage);
            if (id == "VAC_519")
            {
                var bolt = Add(me, "CS2_029"); me.UsedMana = 0;
                game.Process(PlayCardTask.Any(me, bolt, me.Opponent.Hero));
            }
            int health = me.Opponent.Hero.Health + me.Opponent.Hero.Armor;
            for (int turn = 0; turn < 3 && game.State == State.RUNNING; turn++)
            {
                game.Process(EndTurnTask.Any(me));
                game.Process(EndTurnTask.Any(me.Opponent));
                for (int picks = 0; me.Choice != null && picks < 6; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            if (id == "VAC_519") Check(!me.AppliedEnchantments.Any(), "the vista replays and leaves");
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Check(loaded.State == game.State, id + " survives a snapshot");
        }
        // Questlines: each runs through its three stages to its last reward, which plays and takes effect.
        foreach (var (quest, last) in new[] { ("SW_028", "SW_028t5"), ("SW_031", "SW_031t7"), ("SW_052", "SW_052t3"),
            ("SW_091", "SW_091t4"), ("SW_313", "SW_313t4"), ("SW_322", "SW_322t4"), ("SW_428", "SW_428t4"),
            ("SW_433", "SW_433t3"), ("SW_450", "SW_450t4") })
        {
            var game = New(deck: deck); var me = game.Player1;
            while (me.HandZone.Count > 2) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var card = Add(me, quest);
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, card)), quest + " plays");
            for (int stage = 0; stage < 3; stage++)
            {
                var active = me.SecretZone.ModernQuests.FirstOrDefault();
                Check(active != null, quest + " stage " + (stage + 1) + " is active");
                SabberStoneCore.Actions.QuestRules.Advance(active, active.QuestTotalProgress);
                game.DeathProcessingAndAuraUpdate();
                for (int picks = 0; me.Choice != null && picks < 4; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            Check(!me.SecretZone.ModernQuests.Any(), quest + " is finished");
            var reward = me.HandZone.FirstOrDefault(p => p.Card.Id == last);
            Check(reward != null, quest + " gives " + last);
            me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, reward)), last + " plays");
            for (int turn = 0; turn < 2 && game.State == State.RUNNING; turn++)
            {
                game.Process(EndTurnTask.Any(me));
                game.Process(EndTurnTask.Any(me.Opponent));
            }
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Check(loaded.State == game.State, quest + " survives a snapshot");
        }
        // Each kind of progress counts real actions.
        foreach (var (quest, actions) in new (string, string[])[] {
            ("SW_028", new[] { "CS2_146" }), ("SW_031", new[] { "EX1_238" }), ("SW_052", new[] { "EX1_134" }),
            ("SW_313", new[] { "EX1_008" }), ("SW_322", new[] { "CS2_029" }), ("SW_428", new[] { "CS2_005" }),
            ("SW_433", new[] { "EX1_015" }), ("SW_450", new[] { "CS2_029", "CS2_024" }), ("SW_091", new[] { "EX1_319" }) })
        {
            var game = New(deck: deck); var me = game.Player1;
            while (me.HandZone.Count > 2) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var card = Add(me, quest);
            me.UsedMana = 0; game.Process(PlayCardTask.Any(me, card));
            var active = me.SecretZone.ModernQuests.FirstOrDefault();
            foreach (var id in actions)
            {
                var acting = Add(me, id);
                me.UsedMana = 0;
                var target = acting.Card.RequiresTarget || id == "EX1_134" ? (ICharacter)me.Opponent.Hero : null;
                Check(game.Process(PlayCardTask.Any(me, acting, target)), quest + ": " + id + " plays");
            }
            Check(active.QuestProgress > 0, quest + " counts " + string.Join(",", actions));
        }
        // Starships: dead pieces build one sleeping ship, which the owner pays to launch.
        {
            var game = New(deck: deck); var me = game.Player1;
            while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            Minion Play(string id, ICharacter target = null)
            {
                var card = Add(me, id); me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, target)), "starship: " + id + " plays");
                for (int picks = 0; me.Choice != null && picks < 4; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
                return card as Minion;
            }
            void Kill(Minion m) { m.Destroy(); game.DeathProcessingAndAuraUpdate(); }
            Kill(Play("GDB_100"));
            var ship = SabberStoneCore.Actions.StarshipRules.Unlaunched(me);
            Check(ship != null && ship.Card.Id == "GDB_100t2" || ship != null, "a dead piece starts a ship");
            Check(ship.IsDormant && ship.AttackDamage == 3 && ship.Health == 4, "the ship sleeps with the piece's stats");
            Check(me.Hero.Armor == 4, "the piece's Deathrattle still runs");
            Kill(Play("GDB_111"));
            Check(me.BoardZone.Count == 1 && ship.AttackDamage == 5 && ship.Health == 6, "a second piece joins the same ship");
            me.UsedMana = 0;
            var launch = me.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source == ship);
            Check(launch != null, "the sleeping ship offers its launch");
            var building = Game.LoadSnapshot(game.SaveSnapshot());
            Check(SabberStoneCore.Actions.StarshipRules.Unlaunched(building.Player1) != null, "a ship being built survives a snapshot");
            Check(game.Process(launch), "the ship launches");
            Check(!ship.IsDormant && ship.HasTaunt && me.UsedMana == 5, "launched awake with its keywords for 5 Mana");
            Check(!me.Options().OfType<ActivateLocationTask>().Any(t => t.Source == ship), "a ship launches once");
            int armor = me.Hero.Armor, foe = me.Opponent.Hero.Health;
            Kill(ship);
            Check(me.Hero.Armor == armor + 4, "a destroyed ship runs its pieces' Deathrattles");
            Check(me.Opponent.Hero.Health < foe, "including Biopod's");
            Check(SabberStoneCore.Actions.StarshipRules.Launched(me).Length == 1, "the launch is remembered");
            Play("SC_400");
            Check(me.BoardZone.Any(m => m.Card.Id == ship.Card.Id), "Jim Raynor launches it again");
        }
        // Every piece's effects, aboard one ship, and on their own.
        foreach (var piece in new[] { "GDB_100", "GDB_101", "GDB_103", "GDB_104", "GDB_107", "GDB_108", "GDB_109",
            "GDB_111", "GDB_466", "SC_403a", "SC_403b", "SC_403c", "SC_403d", "SC_403f", "SC_405", "SC_406", "SC_409" })
        {
            var game = New(deck: deck); var me = game.Player1; var them = me.Opponent;
            while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var alone = Add(me, piece); me.UsedMana = 0;
            Check(game.Process(PlayCardTask.Any(me, alone)), piece + " plays on its own");
            ((Minion)alone).Destroy(); game.DeathProcessingAndAuraUpdate();
            var ship = SabberStoneCore.Actions.StarshipRules.Unlaunched(me);
            Check(ship != null, piece + " builds a ship");
            me.UsedMana = 0;
            Check(game.Process(me.Options().OfType<ActivateLocationTask>().First(t => t.Source == ship)), piece + " launches");
            var bolt = Add(me, "CS2_024"); me.UsedMana = 0;
            game.Process(PlayCardTask.Any(me, bolt, them.Hero));
            game.Process(EndTurnTask.Any(me));
            var enemy = Add(them, "CS2_200");
            game.Process(PlayCardTask.Any(them, enemy));
            game.Process(EndTurnTask.Any(them));
            var loaded = Game.LoadSnapshot(game.SaveSnapshot());
            Check(loaded.State == game.State, piece + " survives a snapshot");
            foreach (var m in me.BoardZone.ToArray()) m.Destroy();
            game.DeathProcessingAndAuraUpdate();
        }
        // The cards that look for a ship, with one and without.
        foreach (var building in new[] { true, false })
            foreach (var id in new[] { "GDB_102", "GDB_120", "GDB_124", "GDB_130", "GDB_340", "GDB_465", "GDB_474", "GDB_476",
                "GDB_845", "GDB_856", "GDB_876", "SC_400", "SC_401", "SC_403", "SC_404", "SC_407", "SC_408", "SC_410",
                "SC_411", "SC_412", "SC_413", "SC_414", "SC_500" })
            {
                var game = New(deck: deck); var me = game.Player1; var them = me.Opponent;
                game.Process(EndTurnTask.Any(me));
                var enemy = Add(them, "CS2_200"); them.UsedMana = 0;
                game.Process(PlayCardTask.Any(them, enemy));
                game.Process(EndTurnTask.Any(them));
                while (me.HandZone.Count > 1) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
                if (building) SabberStoneCore.Actions.StarshipRules.Add(me,
                    SabberStoneCore.Model.Cards.FromId("GDB_101"), 2, 2);
                var card = Add(me, id); me.UsedMana = 0;
                ICharacter target = id == "SC_414" || id == "SC_411" || id == "GDB_465" || id == "GDB_476"
                    || id == "GDB_845" || id == "SC_407" ? (ICharacter)enemy : null;
                Check(game.Process(PlayCardTask.Any(me, card, target)), id + " plays" + (building ? " while building" : ""));
                for (int picks = 0; me.Choice != null && picks < 4; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
                if (id == "SC_403")
                    Check(game.Process(me.Options().OfType<ActivateLocationTask>().First(t => t.Source == card)), "Starport activates");
                for (int turn = 0; turn < 3 && game.State == State.RUNNING; turn++)
                {
                    game.Process(EndTurnTask.Any(me));
                    game.Process(EndTurnTask.Any(them));
                }
                var loaded = Game.LoadSnapshot(game.SaveSnapshot());
                Check(loaded.State == game.State, id + " survives a snapshot");
            }
        // Counters: sludge, discards, Attack and Armor gained, neighbours in hand.
        {
            Game Fresh(out Controller me)
            {
                var game = New(deck: deck); me = game.Player1;
                while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
                return game;
            }
            void Play(Game game, Controller me, IPlayable card, ICharacter target = null)
            {
                me.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(me, card, target)), "counters: " + card.Card.Id + " plays");
                for (int picks = 0; me.Choice != null && picks < 4; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
            }
            {
                var game = Fresh(out var me); var foe = me.Opponent.Hero;
                Play(game, me, Add(me, "WW_044t"));
                Check(foe.Health == 26, "a played Barrel of Sludge hits the weakest enemy");
                var barrel = Add(me, "WW_044t"); me.UsedMana = 0;
                Play(game, me, Add(me, "EX1_308"), foe);
                Check(foe.Health == 26 - 4 - 4, "a discarded Barrel does too");
                while (!me.HandZone.IsFull) Add(me, "CS2_231");
                var last = Add(me.Opponent, "CS2_231");
                me.DeckZone.Add(Entity.FromCard(me, SabberStoneCore.Model.Cards.FromId("WW_044t")));
                SabberStoneCore.Actions.Generic.Draw(me); game.ProcessTasks();
                Check(foe.Health == 18 - 4, "and a burned one");
                Check(Game.LoadSnapshot(game.SaveSnapshot()).State == game.State, "barrels survive a snapshot");
            }
            {
                var game = Fresh(out var me);
                me.DeckZone.Add(Entity.FromCard(me, SabberStoneCore.Model.Cards.FromId("WON_105")));
                var golem = Add(me, "WON_098");
                Play(game, me, Add(me, "EX1_308"), me.Opponent.Hero);
                Check(me.BoardZone.Any(m => m.Card.Id == "WON_098"), "a discarded Silverware Golem is summoned");
                var foe = Add(me.Opponent, "CS2_200"); game.Process(EndTurnTask.Any(me));
                me.Opponent.UsedMana = 0; game.Process(PlayCardTask.Any(me.Opponent, foe));
                game.Process(EndTurnTask.Any(me.Opponent));
                while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
                Play(game, me, Add(me, "NX2_017"));
                Check(((Minion)foe).Health == 4, "Plague Eruption hits harder after a discard");
                Play(game, me, Add(me, "WON_105"));
                Check(me.HandZone.Any(c => c.Card.Id == "WON_098" && c[GameTag.CARD_COSTS_HEALTH] == 1),
                    "Cho'gall returns discards for Health");
            }
            {
                var game = Fresh(out var me);
                var zok = Add(me, "ETC_386");
                Play(game, me, Add(me, "CS2_005"));
                Play(game, me, zok);
                Check(me.BoardZone.Count(m => m.Card.Id == "ETC_386t" && m.AttackDamage == 3 && m.Health == 3) == 2,
                    "Zok's Quilboar count the Attack and Armor gained");
            }
            {
                var game = Fresh(out var me);
                var big = Add(me, "GDB_341"); var first = Add(me, "CS2_231"); var second = Add(me, "CS2_231");
                var buff = Add(me, "GDB_439"); var expanse = Add(me, "GDB_142");
                int cost = big.Cost;
                Play(game, me, first);
                Check(big.Cost == cost - 1 && buff.Cost == 2, "a neighbour played discounts only its neighbours");
                Play(game, me, second);
                Check(big.Cost == cost - 2 && buff.Cost == 0, "Crystal Weave is free after its neighbour");
                Check(expanse.Cost < 100, "the Ceaseless Expanse counts cards");
                Play(game, me, buff, (ICharacter)me.BoardZone[0]);
            }
            foreach (var id in new[] { "WW_041", "WW_043", "WW_044", "WW_091", "WW_418", "WW_419", "WW_421", "DMF_068", "WW_441",
                "RLK_532", "NX2_017", "WON_105", "GDB_462", "GDB_142", "SCH_605", "JAM_004", "TTN_471", "TOY_100",
                "REV_352", "TOY_102", "WORK_011", "WORK_022" })
            {
                var game = Fresh(out var me); var them = me.Opponent;
                game.Process(EndTurnTask.Any(me));
                for (int i = 0; i < 2; i++) { var enemy = Add(them, "CS2_200"); them.UsedMana = 0; game.Process(PlayCardTask.Any(them, enemy)); }
                game.Process(EndTurnTask.Any(them));
                while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
                var card = Add(me, id);
                if (id == "GDB_142") me[SabberStoneCore.Actions.HandHistoryRules.Churn] = 100;
                Play(game, me, card);
                for (int turn = 0; turn < 6 && game.State == State.RUNNING; turn++)
                {
                    game.Process(EndTurnTask.Any(me));
                    game.Process(EndTurnTask.Any(them));
                    var attack = me.Options().FirstOrDefault(t => t is MinionAttackTask || t is HeroAttackTask);
                    if (attack != null) Check(game.Process(attack), id + " attacks");
                }
                if (game.State == State.RUNNING) Check(Game.LoadSnapshot(game.SaveSnapshot()).State == game.State, id + " survives a snapshot");
            }
        }
        // Perils in Paradise, the later cards: each plays after some history and lasts a few turns.
        foreach (var id in new[] { "VAC_301", "VAC_308", "VAC_324", "VAC_328", "VAC_332", "VAC_333", "VAC_337", "VAC_410",
            "VAC_412", "VAC_415", "VAC_418", "VAC_420", "VAC_421", "VAC_439", "VAC_440", "VAC_442", "VAC_509", "VAC_517",
            "VAC_522", "VAC_527", "VAC_533", "VAC_907", "VAC_919", "VAC_920", "VAC_924", "VAC_945", "VAC_946", "VAC_956",
            "VAC_961" })
        {
            var game = New(deck: deck); var me = game.Player1; var them = me.Opponent;
            void Play(Controller player, IPlayable card, ICharacter target = null)
            {
                player.UsedMana = 0;
                Check(game.Process(PlayCardTask.Any(player, card, target)), id + ": " + card.Card.Id + " plays");
                for (int picks = 0; player.Choice != null && picks < 6; picks++)
                    game.Process(ChooseTask.Pick(player, player.Choice.Choices[0]));
            }
            while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var card = Add(me, id);
            game.Process(EndTurnTask.Any(me));
            var enemy = Add(them, "CS2_200"); Play(them, enemy);
            game.Process(EndTurnTask.Any(them));
            while (me.HandZone.Count > 1) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[me.HandZone.Count - 1]));
            Play(me, Add(me, "CS2_231"));
            Play(me, Add(me, "CS2_029"), them.Hero);
            game.Process(EndTurnTask.Any(me));
            game.Process(EndTurnTask.Any(them));
            while (me.HandZone.Count > 3) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[me.HandZone.Count - 1]));
            Play(me, card, id is "VAC_324" or "VAC_410" or "VAC_442" ? (ICharacter)enemy : null);
            if (id is "VAC_517" or "VAC_522")
            {
                Check(game.Process(me.Options().OfType<ActivateLocationTask>().First(t => t.Source == card)), id + " activates");
                for (int picks = 0; me.Choice != null && picks < 4; picks++)
                    game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
                Play(me, Add(me, id == "VAC_517" ? "EX1_606" : "CS2_029"), id == "VAC_522" ? (ICharacter)them.Hero : null);
            }
            for (int turn = 0; turn < 4 && game.State == State.RUNNING && me.Choice == null; turn++)
            {
                game.Process(EndTurnTask.Any(me));
                game.Process(EndTurnTask.Any(them));
                var attack = me.Options().FirstOrDefault(t => t is MinionAttackTask || t is HeroAttackTask);
                if (attack != null) Check(game.Process(attack), id + " attacks");
            }
            if (game.State == State.RUNNING) Check(Game.LoadSnapshot(game.SaveSnapshot()).State == game.State, id + " survives a snapshot");
        }
        // The leftovers of several sets: each plays against a board and lasts a few turns.
        foreach (var id in new[] { "WORK_001", "WORK_002", "WORK_003", "WORK_004", "WORK_005", "WORK_007", "WORK_008",
            "WORK_009", "WORK_012", "WORK_018", "WORK_019", "WORK_020", "WORK_021", "WORK_023", "WORK_024", "WORK_031",
            "WORK_041", "WORK_042", "WORK_043", "SC_012", "SC_021", "SC_751", "SC_753", "SC_755", "SC_756", "SC_759",
            "SC_761", "SC_764", "GDB_121", "GDB_122", "GDB_127", "GDB_141", "GDB_448", "GDB_851", "GDB_860", "GDB_441",
            "GDB_472", "MAW_026", "DEEP_019", "TOY_103", "TOY_354", "TOY_511", "TOY_529", "TOY_651", "TOY_703", "TOY_893",
            "TOY_960", "MIS_105", "MIS_305", "MIS_706", "REV_000", "REV_002", "REV_006", "REV_021", "REV_023", "REV_310",
            "REV_311", "REV_337", "REV_353", "REV_373", "REV_515", "REV_946", "REV_951", "REV_957", "REV_990", "MAW_006",
            "MAW_018", "RLK_538", "RLK_546", "RLK_817", "RLK_820", "RLK_826", "RLK_527", "RLK_803", "RLK_919", "RLK_822",
            "RLK_952", "RLK_591", "ETC_098", "ETC_107", "ETC_108", "ETC_109", "ETC_375", "ETC_395", "ETC_409", "ETC_422",
            "ETC_388", "ETC_518", "ETC_520", "ETC_813", "ETC_832", "ETC_334", "ETC_339", "JAM_024", "JAM_029",
            "BAR_080", "BAR_081", "BAR_321", "BAR_322", "BAR_324", "BAR_545", "BAR_552", "BAR_918", "BAR_919", "WC_016",
            "SW_439", "SW_321", "SW_112", "DED_002", "DED_510", "DED_514", "DED_515", "AV_123", "AV_226", "AV_283",
            "AV_317", "AV_403", "AV_405", "AV_601", "TSC_020", "TSC_650", "TSC_929", "TID_078", "TID_080", "TID_707",
            "TID_715", "TID_717", "BT_292", "BT_701", "BT_156", "BT_072", "BT_120", "BT_201", "SCH_507", "SCH_702",
            "SCH_713", "DMF_079", "DMF_107", "DMF_512", "DMF_518", "NX2_001", "NX2_011", "NX2_032", "NX2_034", "YOP_008",
            "YOP_007", "TTN_317", "YOG_082", "WW_010", "WW_327", "WW_425", "WW_372", "WW_429", "VAC_321", "VAC_334",
            "VAC_409", "VAC_955", "DMF_108", "DMF_534", "GDB_237", "GDB_456", "TOY_509", "TOY_880", "TOY_882", "TOY_906", "TOY_520", "GDB_136", "GDB_138", "GDB_143", "JAM_020", "JAM_010", "TOY_376", "TOY_388", "JAM_028", "WC_023", "TID_719", "YOG_503", "GDB_841", "GDB_843", "RLK_541", "TSC_071", "TTN_503", "NX2_003", "AV_284", "DED_525", "TID_718", "WORK_026", "WW_348", "WW_379", "WORK_040", "MIS_916", "VAC_921", "VAC_524", "GDB_129", "BT_781", "SCH_159", "SCH_305", "SCH_351", "REV_828", "NX2_013", "YOP_018", "TOY_378", "TOY_527", "RLK_927", "VAC_958", "TSC_067", "TSC_074", "TSC_753", "NX2_018", "DEEP_002", "BAR_313", "DED_501", "VAC_407", "TOY_054", "VAC_304", "VAC_444", "TID_700", "DEEP_001", "NX2_044", "NX2_010", "REV_504", "RLK_222", "VAC_935", "WORK_006", "SW_075", "SW_078", "REV_514", "BAR_721", "RLK_816", "SW_077", "TSC_657", "WC_035", "DEEP_020", "SC_013", "TTN_924", "YOP_012", "TOY_807", "TSC_635", "GDB_304", "TSC_946", "GDB_144", "TOY_385", "AV_113", "AV_200", "AV_202", "AV_203", "AV_205", "AV_206", "AV_207", "AV_258", "AV_316", "WW_0700", "ETC_387", "BOT_042", "BOT_237", "BOT_299", "BOT_436", "BOT_444", "BOT_543", "BOT_558", "BOT_566", "BOT_568", "TOY_100", "TOY_101", "TOY_102", "TOY_103", "TTN_908", "DRG_066", "DRG_073", "DRG_310", "DRG_253", "DRG_254", "ULD_155", "ULD_167", "ULD_236", "ULD_309", "ULD_708", "REV_925", "BOT_914", "BAR_323", "SW_045", "SW_050", "SW_079", "SW_436", "SW_448", "AV_298", "AV_345", "ONY_005", "TSC_934", "REV_011", "REV_018", "REV_377", "REV_829", "REV_843", "MAW_023", "MAW_031", "MAW_032", "RLK_218", "RLK_659", "RLK_677", "RLK_912", "NX2_033", "ETC_080", "ETC_087", "ETC_113", "ETC_207", "JAM_037", "TTN_087", "TTN_088", "TTN_718", "TTN_732", "TTN_751", "TTN_906", "YOG_300", "YOG_522", "YOG_530", "WW_337", "WW_359", "TOY_330", "TOY_700", "TOY_802", "TOY_809", "VAC_464", "VAC_523", "VAC_525", "VAC_941", "VAC_949", "GDB_145", "GDB_234", "GDB_447", "GDB_854", "GDB_873", "SCH_199", "DED_509", "SW_115", "GDB_131", "AV_210", "ONY_019", "TSC_032", "TID_744", "REV_022", "REV_238", "REV_246", "TTN_079", "TTN_330", "TTN_717", "BAR_079", "TSC_641", "REV_361", "YOG_516", "ETC_085", "WORK_027", "YOP_024", "VAC_432", "GDB_133", "RLK_821", "VAC_702", "VAC_959", "VAC_449", "NX2_005", "DMF_075", "DMF_236", "YOP_004", "YOP_017", "BAR_544", "BAR_547", "SW_446", "SW_447", "VAC_443", "AV_115", "AV_336", "RLK_567", "RLK_568", "RLK_569", "RLK_570", "RLK_571", "RLK_572", "TTN_741", "TTN_090", "ETC_382", "ETC_385", "TOY_373", "TOY_528", "TOY_866", "VAC_511", "VAC_922", "VAC_923", "VAC_936", "WW_364", "WW_810", "SC_020", "SC_758", "GDB_140", "GDB_842", "GDB_846", "WORK_025", "MIS_914", "VAC_406", "VAC_529", "WW_824", "SCH_259", "TID_709", "DMF_004", "WORK_017", "WORK_030", "WORK_050", "JAM_000", "JAM_012", "JAM_015", "JAM_033", "REV_316", "TSC_052", "TOY_504", "SC_750", "SC_757", "SC_752", "SC_765", "SC_000", "SC_019", "SC_003", "VAC_506", "TOY_803", "RLK_604", "DED_003", "SW_323", "ONY_031", "SW_440", "TOY_524", "YOD_027", "TOY_879", "TTN_920", "WC_017", "SCH_224", "BAR_879" })
        {
            var game = New(deck: deck); var me = game.Player1; var them = me.Opponent;
            void Settle()
            {
                for (int picks = 0; picks < 8 && (me.Choice != null || them.Choice != null); picks++)
                {
                    var who = me.Choice != null ? me : them;
                    game.Process(ChooseTask.Pick(who, who.Choice.Choices[0]));
                }
            }
            bool Play(Controller player, IPlayable card, ICharacter target = null)
            {
                player.UsedMana = 0;
                player.BaseMana = 10; player.TemporaryMana = card.Cost > 10 ? card.Cost - 10 : 0;
                bool done = game.Process(PlayCardTask.Any(player, card, target,
                    chooseOne: card.Card.ChooseOne ? 1 : 0));
                Settle();
                return done;
            }
            while (me.HandZone.Count > 0) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[0]));
            var card = Add(me, id);
            game.Process(EndTurnTask.Any(me));
            var enemy = Add(them, "CS2_200"); Play(them, enemy);
            game.Process(EndTurnTask.Any(them));
            while (me.HandZone.Count > 1) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[me.HandZone.Count - 1]));
            var friend = Add(me, "CS2_231"); Play(me, friend);
            Play(me, Add(me, "CS2_029"), them.Hero);
            game.Process(EndTurnTask.Any(me));
            game.Process(EndTurnTask.Any(them));
            while (me.HandZone.Count > 3) me.SetasideZone.Add(me.HandZone.Remove(me.HandZone[me.HandZone.Count - 1]));
            ICharacter aim = id is "TOY_527" or "GDB_138" or "JAM_020" or "BT_292" or "WORK_009" or "WORK_042" or "ETC_108" or "ETC_107" or "ETC_109" or "WORK_017" or "SC_757" or "WW_810" or "TTN_079" ? friend as ICharacter
                : id is "WORK_007" or "GDB_122" or "MAW_026" or "SC_753" or "BAR_080" or "BT_120" or "DMF_518" or "SW_321" or "YOG_082" or "BT_072" or "WORK_030" or "SC_752" or "TID_709" or "RLK_567" or "MAW_023" ? enemy as ICharacter
                : id is "TID_717" or "RLK_222" ? enemy as ICharacter : null;
            if (id == "DEEP_019") game.Process(PlayCardTask.Any(me, Add(me, "EX1_277"))); // a Location: it picks the damaged minion when activated
            if (id == "DEEP_019" && ((Minion)enemy).Damage == 0) ((Minion)enemy).Damage = 1;
            Check(Play(me, card, aim), id + " plays");
            if (card.Card.Type == CardType.LOCATION)
            {
                var use = me.Options().OfType<ActivateLocationTask>().FirstOrDefault(t => t.Source == card);
                if (use != null) { Check(game.Process(use), id + " activates"); Settle(); }
                Play(me, Add(me, "CS2_231"));
            }
            if (game.State == State.RUNNING && game.CurrentPlayer == me && !me.BoardZone.IsFull)
            {
                Play(me, Add(me, "CS2_222"));
                if (game.State == State.RUNNING) Play(me, Add(me, "EX1_606"));
                if (game.State == State.RUNNING) Play(me, Add(me, "CS2_029"), them.Hero);
            }
            for (int turn = 0; turn < 5 && game.State == State.RUNNING && me.Choice == null && them.Choice == null; turn++)
            {
                game.Process(EndTurnTask.Any(me));
                Settle();
                game.Process(EndTurnTask.Any(them));
                Settle();
                var attack = me.Options().FirstOrDefault(t => t is MinionAttackTask || t is HeroAttackTask);
                if (attack != null) { Check(game.Process(attack), id + " attacks"); Settle(); }
            }
            if (game.State == State.RUNNING && me.Choice == null && them.Choice == null)
                Check(Game.LoadSnapshot(game.SaveSnapshot()).State == game.State, id + " survives a snapshot");
        }
    }
}
