using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;

// remix 8.55: the history shape each card family sends, so the client can animate it. Only the shape is proved here; whether
// the animation looks right is for the live game.
internal static class Fx855Proof
{
    internal static void Run()
    {
        var failures = new List<string>();
        foreach (var proof in new (string Name, Action Run)[] {
            ("Titans: every ability with a client effect names it inside its own block, from the Titan", TitanAbilities),
            ("Titans: an ability that asks for a target enters play only with the answer", TitanTargetPrompt),
            ("Titans: a used ability puts out its pip, and the last one puts out the fourth", TitanPips),
            ("Old Gods: the same abilities path names their effects and pips", OldGods),
            ("Galakrond: an Invoke has its Galakrond to show, of each of the five classes", InvokeProxy),
            ("Galakrond: the second and the fourth Invoke change the one over the board in a TRIGGER of its own", InvokeUpgrade),
            ("Galakrond: his Hero Powers and last form name their effects", GalakrondPowers),
            ("Dragon's Pack: his own wolves, both on the board before the buff that aims at them", SummonThenBuff),
            ("Transform-all: Evolve and Ascendance aim at each minion before it changes, and the silent ones name an effect", Transforms),
            ("Area damage and destroy-all: one wave per pass over the board, before its hits, and Earthquake closes the ground", Areas),
            ("Chains: Kronn's minions and The Lurker Below shoot from whoever deals the hit", Shooters),
            ("Relics: what one deals or heals leaves from its player's portrait, by its theme, never twice", Relics) })
        {
            try { proof.Run(); Console.WriteLine("PASS " + proof.Name); }
            catch (Exception error) { failures.Add(proof.Name + ": " + error.Message); Console.WriteLine("FAIL " + failures[^1]); }
        }
        Check(failures.Count == 0, string.Join("; ", failures));
        Console.WriteLine("PASS FX 8.55: history shape per family");
    }

    private static void Check(bool condition, string message) { if (!condition) throw new InvalidOperationException(message); }
    internal static Game Fixture() => TransformFxHistoryProof.Fixture();
    internal static Minion Summon(Controller owner, string id) => (Minion)Entity.FromCard(owner, Cards.FromId(id), zone: owner.BoardZone);

    private static void Answer(Game game, int option, string message)
    {
        var decision = game.GetPendingDecisions().Single();
        Check(game.TryAnswer(new SabberStoneCore.Model.Decisions.DecisionAnswer(decision.Id, decision.ControllerId, new[] { option }), out var error), message + ": " + error);
    }

    private static void Pick(Game game, Func<IPlayable, bool> which)
    {
        var choice = game.Player1.Choice;
        Check(choice != null, "a choice is open");
        Answer(game, choice.Choices.First(id => which((IPlayable)game.IdEntityDic[id])), "the pick is accepted");
    }

    // A board every ability can act on: wounded friends, two enemies, a weapon and cards to draw.
    private static (Game Game, Minion Body) Board(string id)
    {
        var game = Fixture();
        var friend = Summon(game.Player1, "CS2_182"); friend.Damage = 3;
        Summon(game.Player2, "CS2_182"); Summon(game.Player2, "CS2_182");
        game.Player1.Hero.Damage = 12;
        foreach (var card in new[] { "CS2_106", "EX1_238", "EX1_238", "EX1_238" }) Entity.FromCard(game.Player1, Cards.FromId(card), zone: game.Player1.DeckZone);
        game.Player1.Hero.AddWeapon((Weapon)Entity.FromCard(game.Player1, Cards.FromId("CS2_106")));
        var body = Summon(game.Player1, id);
        body.IsExhausted = false;
        return (game, body);
    }

    // Uses one ability, answering every question it asks with the first offer (the enemy minion for a target).
    private static (int Ability, int From) Use(Game game, Minion body, string ability)
    {
        int from = game.PowerHistory.Full.Count;
        Check(game.Process(new ActivateOldGodTask(game.Player1, body)), body.Card.Id + " is activated");
        int chosen = game.Player1.Choice.Choices.First(id => game.IdEntityDic[id].Card.Id == ability);
        Answer(game, chosen, ability + " is picked");
        while (game.Player1.Choice != null)
        {
            var offers = game.Player1.Choice.Choices;
            int pick = offers.FirstOrDefault(id => game.IdEntityDic[id] is Minion m && m.Controller == game.Player2 && m.Zone == game.Player2.BoardZone);
            Answer(game, pick == 0 ? offers[0] : pick, ability + "'s question is answered");
        }
        return (chosen, from);
    }

    // The SUB_SPELL_STARTs of the ability's own POWER blocks, nested blocks left out, with balanced scopes.
    private static List<PowerHistorySubSpellStart> Cues(Game game, int source, int from)
    {
        var cues = new List<PowerHistorySubSpellStart>();
        int depth = 0, open = 0;
        foreach (var row in game.PowerHistory.Full.Skip(from))
        {
            if (row is PowerHistoryBlockStart start && (depth > 0 || start.BlockType == BlockType.POWER && start.Source == source)) depth++;
            else if (row is PowerHistoryBlockEnd && depth > 0) { depth--; if (depth == 0) Check(open == 0, "every scope closes inside its block"); }
            else if (depth == 1 && row is PowerHistorySubSpellStart cue) { cues.Add(cue); open++; }
            else if (depth == 1 && row is PowerHistorySubSpellEnd) open--;
        }
        return cues;
    }

    internal static int Tag(PowerHistoryEntity entity, GameTag tag) => entity.Tags.TryGetValue(tag, out int value) ? value : 0;

    internal static string Rows(Game game, int from) => string.Join(" ", game.PowerHistory.Full.Skip(from).Select(row => row switch {
        PowerHistoryBlockStart start => "{" + start.BlockType + (start.EffectIndex.GetValueOrDefault() == 0 ? "" : "/i" + start.EffectIndex) + (start.TriggerKeyword.GetValueOrDefault() == 0 ? "" : "/k" + start.TriggerKeyword) + start.EffectCardId + "#" + start.Source + ">" + start.Target,
        PowerHistoryBlockEnd _ => "}",
        PowerHistorySubSpellStart cue => "<" + cue.SpellPrefabGuid.Split(':')[0] + "#" + cue.Source + ">" + string.Join(",", cue.Targets),
        PowerHistorySubSpellEnd _ => ">",
        PowerHistoryMetaData meta => meta.Type + "[" + string.Join(",", meta.Info) + "]",
        PowerHistoryFullEntity full => "FULL#" + full.Entity.Id + full.Entity.Name + "/z" + Tag(full.Entity, GameTag.ZONE) + "/c" + Tag(full.Entity, GameTag.CREATOR),
        PowerHistoryShowEntity show => "SHOW#" + show.Entity.Id + show.Entity.Name,
        PowerHistoryChangeEntity change => "CHANGE#" + change.Entity.Id + change.Entity.Name,
        PowerHistoryTagChange tag => "#" + tag.EntityId + "." + tag.Tag + "=" + tag.Value,
        _ => row.GetType().Name }));

    private static void Named(string body, string ability, params string[] effects)
    {
        var (game, titan) = Board(body);
        var (card, from) = Use(game, titan, ability);
        var cues = Cues(game, card, from);
        foreach (string effect in effects)
        {
            var cue = cues.FirstOrDefault(row => row.SpellPrefabGuid.StartsWith(effect + ":", StringComparison.Ordinal));
            Check(cue != null, ability + " names " + effect + ", not [" + string.Join(", ", cues.Select(row => row.SpellPrefabGuid)) + "] in " + Rows(game, from));
            Check(cue.Source == titan.Id, ability + "'s effect starts at its body");
            Check(cue.Targets.All(id => game.PowerHistory.Full.Take(game.PowerHistory.Full.IndexOf(cue)).Any(row =>
                row is PowerHistoryFullEntity full && full.Entity.Id == id || row is PowerHistoryShowEntity show && show.Entity.Id == id)
                || game.IdEntityDic[id].Zone.Type == Zone.PLAY), ability + "'s targets are known cards");
        }
    }

    private static void TitanAbilities()
    {
        foreach (var row in new[] {
            "TTN_075 TTN_075t TTNFX_Norgannon_Missile_Super", "TTN_075 TTN_075t2 TTNFX_Norgannon_AE_Debuff_Super",
            "TTN_075 TTN_075t3 TTNFX_Norgannon_Impact_Secret_Super",
            "TTN_092 TTN_092t1 TTNFX_AggramarTheAvenger_CommandingBuff_Super", "TTN_092 TTN_092t3 TTNFX_AggramarTheAvenger_CommandingBuff_Super",
            "TTN_415 TTN_415t TTNFX_TitanForge_BuffImpact_DeckAE_Super", "TTN_415 TTN_415t3 TTNFX_HeartofFlame_BuffImpact_Super",
            "TTN_429 TTN_429t TTNFX_Amanthul_ShapeTheStars_OverrideSpawn", "TTN_429 TTN_429t2 TTNFX_Amanthul_StrikeFromHistory_MinionRemove_Super",
            "TTN_429 TTN_429t3 TTNFX_Amanthul_VisionOfHeroes_OverrideSpawn",
            "YOG_516 YOG_516t TTNFX_YoggSaronUnleashed_ReignOfChaos_Super", "YOG_516 YOG_516t2 TTNFX_YoggSaronUnleashed_InduceInsanity_AE_Super",
            "YOG_516 YOG_516t3 TTNFX_YoggSaronUnleashed_TentacleSwarm_SpawnToHand_Super",
            "TTN_800 TTN_800t TTNFX_RoaringOceans_BoardAE_Super TTNFX_RoaringOceans_Heal_Impact_Super", "TTN_800 TTN_800t2 TTNFX_LordOfSkies_Missile_Idle_Super",
            "TTN_800 TTN_800t3 TTNFX_ShargahnsWrath_SpawnFromDeck_Super",
            "TTN_858 TTN_858t2 TTNFX_Amitus_Empowered_SuperSpell", "TTN_858 TTN_858t3 TTNFX_Amitus_Pacified_SuperSpell",
            "TTN_903 TTN_903t TTNFX_EonarTheLifebinder_SpontaneousGrowth_Super TTNFX_EonarTheLifebinder_OverrideSpawn_Super",
            "TTN_903 TTN_903t2 TTNFX_EonarTheLifebinder_BountifulHarvest_Super", "TTN_903 TTN_903t3 TTNFX_EonarTheLifebinder_Flourish_Super",
            "TTN_960 TTN_960t2 ReuseFX_Shadow_Fire_AE_Shockwave_Small_BothSides_Super", "TTN_960 TTN_960t3 TTNFX_TwistingNether_Demon_OverrideSpawn",
            "TTN_721 TTN_721t TTNFX_AttachCannons_Rocket_Missile_Super", "TTN_721 TTN_721t1 TTNFX_FullPower_Impact_Super",
            "TTN_721 TTN_721t2 TTNFX_MaximizeDefences_Impact_Super" })
        {
            var cells = row.Split(' ');
            Named(cells[0], cells[1], cells.Skip(2).ToArray());
        }
    }

    private static bool InPlay(Game game, int id, int from) => game.PowerHistory.Full.Skip(from).Any(row =>
        row is PowerHistoryShowEntity show && show.Entity.Id == id && show.Entity.Tags[GameTag.ZONE] == (int)Zone.PLAY
        || row is PowerHistoryTagChange change && change.EntityId == id && change.Tag == GameTag.ZONE && change.Value == (int)Zone.PLAY);

    private static void TitanTargetPrompt()
    {
        foreach (var (body, ability) in new[] { ("TTN_800", "TTN_800t2"), ("TTN_429", "TTN_429t2"), ("BE_013", "BE_013t6"), ("BE_009", "BE_009t2") })
        {
            var (game, titan) = Board(body);
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(new ActivateOldGodTask(game.Player1, titan)), body + " is activated");
            int card = game.Player1.Choice.Choices.First(id => game.IdEntityDic[id].Card.Id == ability);
            Answer(game, card, ability + " is picked");
            Check(game.Player1.Choice?.ChoiceType == ChoiceType.TARGET, ability + " asks for its target");
            Check(!InPlay(game, card, from) && game.IdEntityDic[card].Zone?.Type == Zone.SETASIDE,
                ability + " stays set aside during the question, so the plugin retires its big card (RetireChosenChoiceActors)");
            while (game.Player1.Choice != null)
                Pick(game, offer => offer is Minion minion && minion.Controller == game.Player2 && minion.Zone == game.Player2.BoardZone
                    || game.Player1.Choice.ChoiceType != ChoiceType.TARGET);
            var full = game.PowerHistory.Full;
            int shown = full.FindIndex(from, row => row is PowerHistoryShowEntity show && show.Entity.Id == card && show.Entity.Tags[GameTag.ZONE] == (int)Zone.PLAY);
            int block = full.FindIndex(from, row => row is PowerHistoryBlockStart start && start.BlockType == BlockType.POWER && start.Source == card);
            Check(shown >= 0 && block > shown, ability + " enters play right before its block");
            Check(full.FindLastIndex(row => row is PowerHistoryTagChange gone && gone.EntityId == card && gone.Tag == GameTag.ZONE
                && gone.Value == (int)Zone.REMOVEDFROMGAME) > block, ability + " leaves after it");
            Check(game.Player1.SetasideZone.All(left => left.Id != card), ability + " leaves nothing set aside");
        }
    }

    private static int[] Pips(Minion body) => new[] { 3140, 3141, 3142, 4790 }.Select(tag => body[(GameTag)tag]).ToArray();

    private static void TitanPips()
    {
        var (game, titan) = Board("TTN_800");
        foreach (var (ability, pips) in new[] { ("TTN_800t2", "0,1,0,0"), ("TTN_800t", "1,1,0,0"), ("TTN_800t3", "1,1,1,1") })
        {
            var (_, from) = Use(game, titan, ability);
            Check(string.Join(",", Pips(titan)) == pips, ability + " leaves pips " + pips + ", not " + string.Join(",", Pips(titan)));
            int tag = ability == "TTN_800t" ? 3140 : ability == "TTN_800t2" ? 3141 : 3142;
            Check(game.PowerHistory.Full.Skip(from).Any(row => row is PowerHistoryTagChange change && change.EntityId == titan.Id
                && (int)change.Tag == tag && change.Value == 1), ability + " sends its pip");
            titan[(GameTag)32701] = 0; titan.NumAttacksThisTurn = 0; titan.IsExhausted = false;
        }
        int back = game.PowerHistory.Full.Count;
        SabberStoneCore.Actions.Generic.ReturnToHandBlock.Invoke(game.Player1, titan);
        Check(Pips(titan).All(pip => pip == 0) && game.PowerHistory.Full.Skip(back).Count(row => row is PowerHistoryTagChange change
            && change.EntityId == titan.Id && change.Value == 0 && new[] { 3140, 3141, 3142, 4790 }.Contains((int)change.Tag)) == 4,
            "a Titan returned to the hand lights its pips again");
    }

    private static void OldGods()
    {
        foreach (var row in new[] { "BE_009 BE_009t2 ReuseFX_Shadow_Missile_Blast_Small_Super_Simultaneous",
            "BE_013 BE_013t1 BEFX_WrathofCthun_Missile_FX", "BE_013 BE_013t2 BEFX_TentaclesofCthun_BuffImpact_Super",
            "BE_013 BE_013t6 BEFX_GlareofCthun_Missile_Super", "BE_017 BE_017t6 BEFX_DomainofNzoth_Missile_Super",
            "BE_784 BE_784t3 BEFX_BlessingofYShaarj_BuffImpact_Super", "BE_784 BE_784t2 BEFX_GiftofYShaarj_OverrideSpawn_Super BEFX_GiftofYShaarj_SpawntoHand" })
        {
            var cells = row.Split(' ');
            Named(cells[0], cells[1], cells.Skip(2).ToArray());
        }
        var (game, god) = Board("BE_009");
        Use(game, god, "BE_009t4");
        Check(string.Join(",", Pips(god)) == "0,0,0,1", "an Old God's fourth ability is its fourth pip");
    }

    private static readonly string[] Lords = { "DRG_600", "DRG_610", "DRG_620", "DRG_650", "DRG_660" };

    internal static int Play(Game game, string id, ICharacter target = null)
    {
        int from = game.PowerHistory.Full.Count;
        var card = Entity.FromCard(game.Player1, Cards.FromId(id), zone: game.Player1.HandZone);
        game.Player1.UsedMana = 0;
        Check(game.Process(PlayCardTask.Any(game.Player1, card, target)), id + " is played");
        return from;
    }

    private static void InvokeProxy()
    {
        foreach (var lord in Lords)
        {
            var game = Fixture();
            Entity.FromCard(game.Player1, Cards.FromId(lord), zone: game.Player1.DeckZone);
            int from = Play(game, "DRG_050");
            var full = game.PowerHistory.Full;
            int play = full.FindIndex(from, row => row is PowerHistoryBlockStart start && start.BlockType == BlockType.PLAY);
            int shown = full.FindIndex(from, row => row is PowerHistoryFullEntity made && made.Entity.Name == lord);
            int named = full.FindIndex(from, row => row is PowerHistoryTagChange change && change.EntityId == game.Player1.Id && change.Tag == GameTag.PROXY_GALAKROND);
            Check(shown >= 0 && named > shown && play > named, lord + " is set aside and named by the player before the PLAY block: " + Rows(game, from));
            var tags = ((PowerHistoryFullEntity)full[shown]).Entity.Tags;
            Check(tags[GameTag.ZONE] == (int)Zone.SETASIDE && ((PowerHistoryTagChange)full[named]).Value == ((PowerHistoryFullEntity)full[shown]).Entity.Id, "the named one is the one set aside");
            Check(game.Player1.DeckZone.Count(card => card.Card.Id == lord) == 1 && game.Player1.Hero.Card.Type == CardType.HERO, "the player's own Galakrond stays in the deck");
            from = Play(game, "DRG_050");
            Check(!game.PowerHistory.Full.Skip(from).Any(row => row is PowerHistoryTagChange change && change.Tag == GameTag.PROXY_GALAKROND), "one Galakrond per player");
        }
    }

    private static void InvokeUpgrade()
    {
        foreach (var lord in Lords)
        {
            var game = Fixture();
            var held = Entity.FromCard(game.Player1, Cards.FromId(lord), zone: game.Player1.HandZone);
            for (int invoke = 1; invoke <= 5; invoke++)
            {
                int from = Play(game, "DRG_050");
                foreach (var minion in game.Player1.BoardZone.ToArray()) game.Player1.BoardZone.Remove(minion);
                int proxy = game.Player1[GameTag.PROXY_GALAKROND];
                string form = lord + (invoke >= 4 ? "t3" : invoke >= 2 ? "t2" : "");
                Check(game.IdEntityDic[proxy].Card.Id == form && held.Card.Id == form, "invoke " + invoke + " shows " + form);
                var full = game.PowerHistory.Full;
                int power = full.FindIndex(from, row => row is PowerHistoryBlockStart start && start.BlockType == BlockType.POWER);
                int change = full.FindIndex(from, row => row is PowerHistoryChangeEntity changed && changed.Entity.Id == proxy);
                Check(change >= 0 == (invoke == 2 || invoke == 4), "only the second and the fourth change it");
                if (change < 0) continue;
                Check(change > power && full[change - 1] is PowerHistoryBlockStart trigger && trigger.BlockType == BlockType.TRIGGER && trigger.Source == proxy
                    && trigger.EffectIndex == 0 && ((PowerHistoryChangeEntity)full[change]).CardId == form, "the proxy changes first in its own TRIGGER block");
                // remix 8.73: the client's spell makes the change it finds between its start and its end, and never starts without one.
                int cue = full.FindIndex(from, row => row is PowerHistorySubSpellStart start && start.SpellPrefabGuid.Contains("_Transform_CardInHand:") && start.Targets.Single() == held.Id);
                int end = cue < 0 ? -1 : full.FindIndex(cue, row => row is PowerHistorySubSpellEnd);
                var inside = cue < 0 ? null : full.GetRange(cue + 1, end - cue - 1);
                Check(inside?.OfType<PowerHistoryChangeEntity>().Count() == 1 && inside.OfType<PowerHistoryChangeEntity>().Single() is var taken && taken.Entity.Id == held.Id && taken.CardId == form,
                    "the card in hand changes inside its own effect: " + Rows(game, from));
            }
        }
    }

    private static void GalakrondPowers()
    {
        foreach (var (power, effect) in new[] { ("DRG_238p2", "Galakrond_Rogue_SpawnToHand_HeroPower:"), ("DRG_238p3", "Galakrond_Warlock_HeroPower_OverrideSpawn:"),
            ("DRG_238p5", "Galakrond_Priest_SpawnToHand_HeroPower:") })
        {
            var game = Fixture();
            game.Player1.Hero.HeroPower = (HeroPower)Entity.FromCard(game.Player1, Cards.FromId(power));
            int from = game.PowerHistory.Full.Count;
            Check(game.Process(HeroPowerTask.Any(game.Player1)), power + " is used");
            Check(Cues(game, game.Player1.Hero.HeroPower.Id, from).Any(cue => cue.SpellPrefabGuid.StartsWith(effect, StringComparison.Ordinal)), power + " names " + effect + " in " + Rows(game, from));
        }
        var storm = Fixture();
        int cast = Play(storm, "DRG_620t3");
        Check(storm.PowerHistory.Full.Skip(cast).OfType<PowerHistorySubSpellStart>().Any(cue => cue.SpellPrefabGuid.StartsWith("Galakrond_Shaman_OverrideSpawn_Lightning_Storm:", StringComparison.Ordinal)), "Azeroth's End of the shaman: " + Rows(storm, cast));
        int again = Play(storm, "DRG_050");
        Check(storm.PowerHistory.Full.Skip(again).OfType<PowerHistorySubSpellStart>().Any(cue => cue.SpellPrefabGuid.Contains("_HeroImpact:") && cue.Targets.Single() == storm.Player1.Hero.Id), "a hero who is Galakrond receives the Invoke: " + Rows(storm, again));
    }

    private static void Areas()
    {
        // Loops hit by hit (RemixKit.Damage), a task (DamageTask), a loop that repeats, and a destroy: the wave opens each pass, once.
        foreach (var (id, prefab, waves) in new[] { ("RLK_104", "ReuseFX_Physical_DemonHunter_AE_Whirlwind", 1), ("AV_108", "ReuseFX_Physical_DemonHunter_AE_Whirlwind", 1),
            ("BT_117", "ReuseFX_AE_Physical_Whirlwind", 5), ("JAIL_510", "ReuseFX_Shadow_Fire_AE_Shockwave", 1) })
        {
            var game = Fixture();
            Summon(game.Player1, "CS2_182"); Summon(game.Player2, "CS2_182"); Summon(game.Player2, "CS2_182");
            int from = Play(game, id);
            var rows = game.PowerHistory.Full.Skip(from).ToList();
            var cues = rows.OfType<PowerHistorySubSpellStart>().Where(cue => cue.SpellPrefabGuid.StartsWith(prefab, StringComparison.Ordinal)).ToList();
            int wave = rows.FindIndex(row => row is PowerHistorySubSpellStart);
            int hit = rows.FindIndex(row => row is PowerHistoryMetaData meta && meta.Type == MetaDataType.DAMAGE
                || row is PowerHistoryTagChange tag && tag.Tag == GameTag.TO_BE_DESTROYED && tag.Value == 1);
            Check(cues.Count == waves && cues.All(cue => cue.Targets.Count == 0) && wave >= 0 && wave < hit, id + ": " + Rows(game, from));
        }
        // The Deathrattle of a card whose Battlecry does the same.
        var last = Fixture();
        Summon(last.Player2, "CS2_182");
        var invader = Summon(last.Player1, "GDB_226");
        int death = last.PowerHistory.Full.Count;
        invader.Destroy(); last.DeathProcessingAndAuraUpdate();
        Check(last.PowerHistory.Full.Skip(death).OfType<PowerHistorySubSpellStart>().Count(cue => cue.Source == invader.Id) == 1, "Hostile Invader dies in a wave: " + Rows(last, death));

        var quake = Fixture();
        Summon(quake.Player2, "CS2_182");
        int shake = Play(quake, "ULD_181");
        var effects = quake.PowerHistory.Full.Skip(shake).OfType<PowerHistoryBlockStart>().Where(start => start.BlockType == BlockType.POWER).ToList();
        Check(effects.Select(start => start.EffectIndex ?? 0).SequenceEqual(new[] { 0, 1 }) && effects.Select(start => start.Source).Distinct().Count() == 1,
            "Earthquake's second damage is its second effect: " + Rows(quake, shake));
        Check(quake.PowerHistory.Full.Skip(shake).Count(row => row is PowerHistoryBlockStart) == quake.PowerHistory.Full.Skip(shake).Count(row => row is PowerHistoryBlockEnd),
            "Earthquake's blocks close");
    }

    private static void Relics()
    {
        // The relic's player enchantment, as PlayerEnchant attaches it, and what one end of turn (or one spell) sends.
        List<PowerHistorySubSpellStart> Run(string enchantment, Action<Game> act, out Game game)
        {
            game = Fixture();
            Summon(game.Player2, "CS2_182");
            game.Player1.Hero.Damage = 10;
            SabberStoneCore.Actions.Generic.AddEnchantmentBlock(game, Cards.FromId(enchantment), game.Player1.Hero, game.Player1);
            int from = game.PowerHistory.Full.Count;
            act(game);
            var sent = game;
            return game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().Where(cue => cue.Source == sent.Player1.Hero.Id).ToList();
        }
        void EndTurn(Game game) => Check(game.Process(SabberStoneCore.Tasks.PlayerTasks.EndTurnTask.Any(game.CurrentPlayer)), "the turn ends");
        foreach (var (id, prefab) in new[] { ("ULDA_203e", "ReuseFX_Physical_Missile"), ("ULDA_044e", "ReuseFX_Arcane_Missile"), ("ULDA_403e", "ReuseFX_Shadow_Missile") })
        {
            var shots = Run(id, game => { if (id == "ULDA_203e") EndTurn(game); else Play(game, "CATA_491"); }, out var sent);
            var hits = shots.Where(cue => cue.SpellPrefabGuid.StartsWith(prefab, StringComparison.Ordinal)).ToList();
            Check(hits.Count >= 1 && hits.All(cue => cue.Targets.Count == 1 && ((IPlayable)sent.IdEntityDic[cue.Targets[0]]).Controller == sent.Player2), id + " shoots an enemy: " + Rows(sent, 0)[^1500..]);
            if (id == "ULDA_403e")
                Check(shots.Any(cue => cue.SpellPrefabGuid.Contains("_BuffImpact_Heal_") && cue.Targets.Single() == sent.Player1.Hero.Id), "its heal is holy: " + Rows(sent, 0)[^1500..]);
        }
        // A relic whose enchantment keeps an effect of its own (the client never starts it for an enchantment on a player) shows it too.
        Check(Run("GILA_506e", EndTurn, out _).Count(cue => cue.SpellPrefabGuid.Contains("_BuffImpact_Heal_")) == 1, "First Aid Kit shows its heal once");
        Check(Run("PVPDR_SCH_Passive23e", game => Play(game, "CATA_491"), out _).Count(cue => cue.SpellPrefabGuid.StartsWith("Fireshaper_FX:", StringComparison.Ordinal)) == 1, "Fireshaper shoots its own");
    }

    private static void Shooters()
    {
        var game = Fixture();
        var ally = Summon(game.Player1, "CS2_182");
        int from = Play(game, "BE_732");
        var shots = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().ToList();
        Check(shots.Count == 2 && shots.All(cue => cue.SpellPrefabGuid.StartsWith("BEFX_KronntheImpaler_Missile", StringComparison.Ordinal) && cue.Targets.Count == 1)
            && shots[0].Source == ally.Id && shots[1].Source != ally.Id, "each minion shoots its own: " + Rows(game, from));
        var water = Fixture();
        var first = Summon(water.Player2, "CS2_231"); var second = Summon(water.Player2, "CS2_182");
        int at = Play(water, "BT_230", first);
        var chain = water.PowerHistory.Full.Skip(at).OfType<PowerHistorySubSpellStart>().ToList();
        Check(chain.Count == 2 && chain[0].Targets.Single() == first.Id && chain[1].Source == first.Id && chain[1].Targets.Single() == second.Id,
            "the second shot leaves from the first kill: " + Rows(water, at));
    }

    private static void Transforms()
    {
        foreach (string id in new[] { "OG_027", "CATA_567" })
        {
            var game = Fixture();
            var mine = new[] { Summon(game.Player1, "CS2_182"), Summon(game.Player1, "CS2_182") };
            int from = Play(game, id);
            var full = game.PowerHistory.Full;
            foreach (var minion in mine)
            {
                int change = full.FindIndex(from, row => row is PowerHistoryChangeEntity changed && changed.Entity.Id == minion.Id);
                int aimed = full.FindIndex(from, row => row is PowerHistoryMetaData meta && meta.Type == MetaDataType.TARGET && meta.Info.Contains(minion.Id));
                Check(aimed > 0 && change > aimed, id + " aims at what it changes: " + Rows(game, from));
            }
            if (id == "OG_027") continue; // its own play effect
            int open = full.FindIndex(from, row => row is PowerHistorySubSpellStart cue && cue.SpellPrefabGuid.StartsWith("EvolveGooey_FX:", StringComparison.Ordinal));
            int close = full.FindIndex(from, row => row is PowerHistorySubSpellEnd);
            Check(open > 0 && mine.All(minion => full.FindIndex(from, row => row is PowerHistoryChangeEntity changed && changed.Entity.Id == minion.Id) is int at && at > open && at < close),
                "Ascendance changes both inside Evolve's effect: " + Rows(game, from));
        }
        var empty = Fixture();
        int none = Play(empty, "CATA_567");
        Check(!empty.PowerHistory.Full.Skip(none).Any(row => row is PowerHistorySubSpellStart), "nothing to transform, nothing to show");
        var outfit = Fixture();
        var dressed = Summon(outfit.Player1, "CS2_182");
        int worn = Play(outfit, "VAC_324", dressed);
        Check(outfit.PowerHistory.Full.Skip(worn).OfType<PowerHistorySubSpellStart>().Any(cue => cue.SpellPrefabGuid.StartsWith("Evolve_FX_Fast:", StringComparison.Ordinal)
            && cue.Targets.Single() == dressed.Id), "Matching Outfits: " + Rows(outfit, worn));
    }

    private static void SummonThenBuff()
    {
        var game = Fixture();
        game.Player1[GameTag.INVOKE_COUNTER] = 2;
        int from = Play(game, "DRG_217");
        var wolves = game.Player1.BoardZone.ToArray();
        Check(wolves.Length == 2 && wolves.All(wolf => wolf.Card.Id == "DRG_217t" && wolf.HasTaunt && wolf.AttackDamage == 5 && wolf.Health == 6), "two 5/6 with Taunt");
        var full = game.PowerHistory.Full;
        int last = wolves.Max(wolf => full.FindIndex(from, row => row is PowerHistoryFullEntity made && made.Entity.Id == wolf.Id));
        foreach (var wolf in wolves)
        {
            int aimed = full.FindIndex(from, row => row is PowerHistoryMetaData meta && meta.Type == MetaDataType.TARGET && meta.Info.Contains(wolf.Id));
            int raised = full.FindIndex(from, row => row is PowerHistoryTagChange change && change.EntityId == wolf.Id && change.Tag == GameTag.ATK);
            Check(aimed > last && raised > aimed, "both summoned, then aimed at, then raised: " + Rows(game, from));
        }
        game = Fixture();
        from = Play(game, "DRG_217");
        Check(game.Player1.BoardZone.Count == 2 && game.Player1.BoardZone.All(wolf => wolf.AttackDamage == 2 && wolf.Health == 3)
            && !game.PowerHistory.Full.Skip(from).Any(row => row is PowerHistoryMetaData meta && meta.Type == MetaDataType.TARGET), "no effect without the two Invokes");
    }
}
