#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Linq;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using UnityEngine;

// remix 9.17: how the reinforcements (the engine's RemixReinforcements, RunReinforcementRules) look.
//  - The circle that calls one stands beside the weapon's place as the companion's stands beside the Hero Power (NativeCompanions gives
//    both their place), with its cost, and stays face down once used.
//  - The weapon's place is empty until a weapon comes, so that side would have one circle less: Empty puts the client's own weapon circle
//    there, with nothing in it but a grey disc, until a weapon is equipped.
//  - Names, texts and pictures through NativeChronos. Every picture is the character's own card in the client, but for the twins', which
//    are files of "loading/reinforcements" beside the client (not in the repository; without them, the client art of the card they borrow).
//  - The character speaks as it enters: what the client's minion says when played, a hero's line at the start of a game, or what the boss
//    says when its fight starts. A run tells in a balloon who joined, and that one speaks too.
// [Remix] ReinforcementTest (empty) tries them in a run's fights: "jaina", or "jaina,hagatha" (yours, the boss's).
internal static class NativeReinforcements
{
    private const int Neutral = 12;

    private sealed class Who
    {
        // Its picture's card, the minion it moves and speaks as (null: the same), the sound it enters with (null: that minion's own).
        internal string Name, Spanish, Art, Look, Voice, En, Es;
        internal int Class = Neutral;
        // The name of the circle, should it not be the character's.
        internal string Called, CalledSpanish;
        internal string Speaks => Look ?? Art;
    }

    // By kind (ReinforcementKind).
    private static readonly Who[] all = {
        new Who { Name = "Illidan Stormrage", Spanish = "Illidan Tempestira", Art = "HERO_10", Look = "VAN_EX1_614", Class = 14,
            En = "<b>Charge</b>\n<b>Battlecry:</b> Give your hero +4 Attack this turn.", Es = "<b>Cargar</b>\n<b>Grito de batalla:</b> Otorga a tu héroe +4 de ataque este turno." },
        new Who { Name = "Valeera Sanguinar", Spanish = "Valeera Sanguinar", Art = "HERO_03", Class = 7,
            En = "<b>Stealth</b>\n<b>Battlecry:</b> Copy 2 cards from your opponent's hand.", Es = "<b>Sigilo</b>\n<b>Grito de batalla:</b> Copia 2 cartas de la mano de tu oponente." },
        new Who { Name = "Jaina Proudmoore", Spanish = "Jaina Valiente", Art = "HERO_08", Class = 4,
            En = "<b>Battlecry:</b> <b>Freeze</b> all enemy minions.", Es = "<b>Grito de batalla:</b> <b>Congela</b> a todos los esbirros enemigos." },
        new Who { Name = "Malfurion Stormrage", Spanish = "Malfurion Tempestira", Art = "HERO_06", Class = 2,
            En = "<b>Battlecry:</b> Give your other minions +2/+2.", Es = "<b>Grito de batalla:</b> Otorga a tus otros esbirros +2/+2." },
        new Who { Name = "Anduin Wrynn", Spanish = "Anduin Wrynn", Art = "HERO_09", Class = 6,
            En = "<b>Battlecry:</b> Restore 8 Health to your hero and your other minions.", Es = "<b>Grito de batalla:</b> Restaura 8 de Salud a tu héroe y a tus otros esbirros." },
        new Who { Name = "Thrall", Spanish = "Thrall", Art = "HERO_02", Class = 8,
            En = "<b>Battlecry:</b> Deal 2-3 damage to all enemy minions.", Es = "<b>Grito de batalla:</b> Inflige 2-3 p. de daño a todos los esbirros enemigos." },
        new Who { Name = "Gul'dan", Spanish = "Gul'dan", Art = "HERO_07", Class = 9,
            En = "<b>Battlecry:</b> Draw 3 cards. Deal 3 damage to your hero.", Es = "<b>Grito de batalla:</b> Roba 3 cartas. Inflige 3 p. de daño a tu héroe." },
        new Who { Name = "Garrosh Hellscream", Spanish = "Garrosh Grito Infernal", Art = "HERO_01", Class = 10,
            En = "<b>Taunt</b>\n<b>Battlecry:</b> Gain 6 Armor.", Es = "<b>Provocar</b>\n<b>Grito de batalla:</b> Obtén 6 de armadura." },
        new Who { Name = "Rexxar", Spanish = "Rexxar", Art = "HERO_05", Class = 3,
            En = "<b>Battlecry:</b> Summon two different random Animal Companions.", Es = "<b>Grito de batalla:</b> Invoca dos compañeros animales aleatorios distintos." },
        new Who { Name = "Uther Lightbringer", Spanish = "Uther el Iluminado", Art = "HERO_04", Class = 5,
            En = "<b>Taunt</b>, <b>Divine Shield</b>\n<b>Deathrattle:</b> Give your minions <b>Divine Shield</b>.", Es = "<b>Provocar</b>, <b>Escudo divino</b>\n<b>Último aliento:</b> Otorga a tus esbirros <b>Escudo divino</b>." },
        // remix 9.20 (the user: Arthas is the Lich King, an enemy of the run): the Death Knight call is Poxi, the girl on her hound.
        new Who { Name = "Poxi", Spanish = "Poxi", Art = "HERO_11v", Class = 1,
            En = "<b>Battlecry:</b> Destroy an enemy minion. Summon a 2/2 Ghoul.", Es = "<b>Grito de batalla:</b> Destruye a un esbirro enemigo. Invoca un necrófago 2/2." },

        new Who { Name = "Sharky McFin", Spanish = "Sharky McFin", Art = "DALA_BOSS_23h", Voice = "VO_DALA_BOSS_23h_SharkyMcFin_Intro.prefab:0ef7854270498b843825a831374135e7",
            En = "<b>Battlecry:</b> Destroy the strongest enemy minion.", Es = "<b>Grito de batalla:</b> Destruye al esbirro enemigo más fuerte." },
        new Who { Name = "Cultist S'thara", Spanish = "Cultista S'thara", Art = "GILA_BOSS_45h", Voice = "VO_GILA_BOSS_45h_Female_Human_Intro_01.prefab:5cbaf2dc51852e24dbd17bbbdf87cf8f",
            En = "Whenever your opponent draws a card, deal 1 damage to them.", Es = "Cada vez que tu oponente roba una carta, le inflige 1 p. de daño." },
        new Who { Name = "Blood-Queen Lana'thel", Spanish = "Reina de sangre Lana'thel", Art = "ICC_841",
            En = "<b>Lifesteal</b>\n<b>Battlecry:</b> Deal 3 damage to the enemy hero.", Es = "<b>Robavida</b>\n<b>Grito de batalla:</b> Inflige 3 p. de daño al héroe enemigo." },
        new Who { Name = "Hagatha the Witch", Spanish = "Hagatha la Bruja", Art = "GIL_504",
            En = "<b>Battlecry:</b> Transform the strongest enemy minion into a 0/1 Frog with <b>Taunt</b>.", Es = "<b>Grito de batalla:</b> Transforma al esbirro enemigo más fuerte en una rana 0/1 con <b>Provocar</b>." },
        new Who { Name = "Arch-Villain Rafaam", Spanish = "Archivillano Rafaam", Art = "DAL_422",
            En = "<b>Battlecry:</b> Summon three 2/1 Imps with <b>Rush</b>.", Es = "<b>Grito de batalla:</b> Invoca tres diablillos 2/1 con <b>Embestida</b>." },
        new Who { Name = "Gnomenapper", Spanish = "Robagnomos", Art = "GILA_BOSS_26h", Voice = "VO_GILA_BOSS_26h_Male_Tauren_Intro_02.prefab:356bedd73c7f2d4429b9a27d2bba1c9c",
            En = "<b>Battlecry:</b> Put a random enemy minion in his sack. <b>Deathrattle:</b> Return it.", Es = "<b>Grito de batalla:</b> Mete en su saco a un esbirro enemigo aleatorio. <b>Último aliento:</b> Lo devuelve." },
        new Who { Name = "Lich Baz'hial", Spanish = "Exánime Baz'hial", Art = "ULDA_BOSS_52h", Voice = "VO_ULDA_BOSS_52h_Female_UndeadLich_Intro_01.prefab:04ec01ffc764867469bc10aa1e86035e",
            En = "The first time this dies, return it to life with full Health.", Es = "La primera vez que muere, vuelve a la vida con toda su Salud." },
        new Who { Name = "Zaraam", Spanish = "Zaraam", Art = "ULDA_BOSS_60h", Voice = "VO_ULDA_BOSS_60h_Male_Ethereal_Intro_01.prefab:22e2fef3828561e46b83e176bacd2147",
            En = "Whenever another friendly minion dies, gain +1/+1.", Es = "Cada vez que muere otro esbirro amistoso, obtiene +1/+1." },
        new Who { Name = "Cyanigosa", Spanish = "Cianigosa", Art = "DALA_BOSS_49h", Voice = "VO_DALA_BOSS_49h_Female_Dragon_Intro_01.prefab:f4777e851af7f004fa6d70ee6f1ca6fb",
            En = "<b>Battlecry:</b> Deal 2 damage to all enemy minions.", Es = "<b>Grito de batalla:</b> Inflige 2 p. de daño a todos los esbirros enemigos." },
        new Who { Name = "Corrupted George", Spanish = "George corrupto", Called = "Evil Twins", CalledSpanish = "Gemelos malvados", Art = "corrupted-george", Look = "DRGA_BOSS_11h",
            Voice = "VO_DRGA_BOSS_11h_Male_Human_Evil_Fight_10_BossStart_01_01.prefab:dc04bd8bdd724cc43af01121352c92e4",
            En = "<b>Battlecry:</b> Give your other minions <b>Divine Shield</b>. <b>Deathrattle:</b> They lose it.", Es = "<b>Grito de batalla:</b> Otorga a tus otros esbirros <b>Escudo divino</b>. <b>Último aliento:</b> Lo pierden." },
    };
    private static readonly Who karl = new Who { Name = "Corrupted Karl", Spanish = "Karl corrupto", Art = "corrupted-karl", Look = "ULDA_507",
        En = "<b>Taunt</b>\nYour other minions have <b>Taunt</b>.", Es = "<b>Provocar</b>\nTus otros esbirros tienen <b>Provocar</b>." };

    private static readonly Dictionary<string, int> calls = new Dictionary<string, int>(StringComparer.Ordinal), bodies = new Dictionary<string, int>(StringComparer.Ordinal);
    private static ManualLogSource log;
    private static ConfigEntry<string> test;
    private static ConfigEntry<bool> enabled;
    private static bool failed;

    /// <summary>One joined the run this session (NativeRunTips).</summary>
    internal static bool Told { get; private set; }

    internal static bool IsCall(string cardId) => cardId != null && calls.ContainsKey(cardId);

    // Before NativeChronos hands its cards over (Install).
    internal static void Dress()
    {
        for (int i = 0; i < RemixReinforcements.Kinds; i++)
        {
            var kind = (ReinforcementKind)i;
            string call = RemixReinforcements.Call(kind), body = RemixReinforcements.Body(kind);
            calls[call] = bodies[body] = i;
            Who who = all[i];
            bool twins = kind == ReinforcementKind.Twins;
            NativeChronos.DressReinforcement(body, who.Speaks, who.Art, twins, who.Class, true, who.Name, who.Spanish, (who.En, who.Es));
            // What it does needs no Battlecry there: calling it is what makes it come.
            SabberStoneCore.Model.Card card = SabberStoneCore.Model.Cards.FromId(body);
            string size = card.ATK + "/" + card.Health + ". ";
            (string En, string Es) does = twins
                ? ("Summon Corrupted George, who gives <b>Divine Shield</b>, and Corrupted Karl, who gives <b>Taunt</b>.", "Invoca a George corrupto, que da <b>Escudo divino</b>, y a Karl corrupto, que da <b>Provocar</b>.")
                : (size + who.En.Replace("\n", ". ").Replace("<b>Battlecry:</b> ", ""), size + who.Es.Replace("\n", ". ").Replace("<b>Grito de batalla:</b> ", ""));
            NativeChronos.DressReinforcement(call, twins ? who.Look : who.Art, twins ? "evil-twins" : who.Art, twins, Neutral, false, who.Called ?? who.Name, who.CalledSpanish ?? who.Spanish,
                (does.En + " <i>(Once per fight.)</i>", does.Es + " <i>(Una vez por pelea).</i>"));
        }
        NativeChronos.DressReinforcement(RemixReinforcements.Karl, karl.Look, karl.Art, true, Neutral, true, karl.Name, karl.Spanish, (karl.En, karl.Es));
        Who lich = all[(int)ReinforcementKind.Bazhial];
        NativeChronos.DressReinforcement(RemixReinforcements.Risen, lich.Speaks, lich.Art, false, Neutral, true, lich.Name, lich.Spanish, ("<i>She already came back once.</i>", "<i>Ya volvió una vez.</i>"));
    }

    internal static void Install(ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        enabled = config.Bind("Remix", "Reinforcements", true, "A run's reinforcements, yours and the bosses': a hero or a villain each side calls once a fight. Off: no fight has them, from the next one on.");
        test = config.Bind("Remix", "ReinforcementTest", "",
            "Try the reinforcements in a run's fights: yours, or yours and the boss's after a comma: illidan, valeera, jaina, malfurion, anduin, thrall, guldan, garrosh, rexxar, uther, arthas; sharky, sthara, lanathel, hagatha, rafaam, gnomenapper, bazhial, zaraam, cyanigosa, twins. Empty: the run's own. Applies from the next fight.");
    }

    /// <summary>The one a side (0: yours, 1: the boss's) has in the fight about to start: the try-out's, or the run's.</summary>
    internal static string Pick(int side, string run)
    {
        string[] asked = (test?.Value ?? "").Split(',');
        string key = side < asked.Length ? asked[side].Trim().ToLowerInvariant() : "";
        return RemixReinforcements.Named(key) != null ? key : enabled.Value ? run : null;
    }

    /// <summary>The turn each side called its own, for the balance log.</summary>
    internal static void Log(SabberStoneCore.Model.Game game)
    {
        foreach (var side in new[] { game.Player1, game.Player2 })
            if (RunReinforcementRules.Of(side) is var one && one != null && calls.TryGetValue(one.Card.Id, out int kind))
                log?.LogInfo("REINFORCEMENTS " + (side == game.Player1 ? "player" : "boss") + " " + (all[kind].Called ?? all[kind].Name)
                    + (RunReinforcementRules.CalledIn(side) == 0 ? " not called" : " called in turn " + RunReinforcementRules.CalledIn(side)) + ", " + game.Turn + " turns");
    }

    /// <summary>A won fight moved the run to the round its hero joins in: it is told on the map.</summary>
    internal static void Won(RunReinforcementOptions options, RunState run)
    {
        if (options == null || !enabled.Value || options.PlayerAt(run.Seed, run.Class, run.Round - 1) != null) return;
        if (!(RemixReinforcements.Named(options.PlayerAt(run.Seed, run.Class, run.Round)) is ReinforcementKind kind)) return;
        string locale = LocalNativeText.ClientLocale(), body = RemixReinforcements.Body(kind);
        string who = PluginText.Get(locale, "card." + body + ".name", all[(int)kind].Name);
        string tells = PluginText.Get(locale, "run.reinforcement.joined", "{0} joins the battle!", who);
        NativeCompanions.Announce(body, tells, run.Remix.Map, RunTipRules.Reinforcement, () => { Told = true; Speak((int)kind); });
    }

    // ---- On the board.

    private sealed class Side
    {
        internal ZoneHeroPower Call;
        internal ZoneWeapon Weapon;
        internal GameObject Circle;
        internal bool Spoke;
    }

    private static readonly List<Side> sides = new List<Side>();
    private static Texture2D grey;

    internal static void Clear()
    {
        foreach (Side side in sides) if (side.Circle != null) UnityEngine.Object.Destroy(side.Circle);
        sides.Clear();
    }

    internal static void Add(ZoneHeroPower call, ZoneWeapon weapon) => sides.Add(new Side { Call = call, Weapon = weapon });

    internal static void Tick()
    {
        if (failed || sides.Count == 0) return;
        try
        {
            if (sides.Any(s => s.Call == null || s.Weapon == null)) { Clear(); return; } // the fight is over
            foreach (Side side in sides)
            {
                Card call = side.Call.GetFirstCard();
                if (call == null || !call.IsActorReady() || GameState.Get() == null || GameState.Get().IsMulliganManagerActive()) continue;
                Empty(side);
                if (!side.Spoke) Entered(side, call);
            }
        }
        catch (Exception error) { failed = true; Clear(); log?.LogWarning("REINFORCEMENTS the board: " + error); }
    }

    // The weapon's circle with no weapon: out of sight while a weapon is in its place.
    private static void Empty(Side side)
    {
        if (side.Circle == null) side.Circle = Circle() ?? throw new InvalidOperationException("no weapon circle");
        Transform own = side.Circle.transform, place = side.Weapon.transform;
        // As the client lays a weapon down (ZoneWeapon.UpdateLayout), a hair lower, so one that lands covers it.
        own.position = place.position + new Vector3(0, -.02f, 0);
        own.rotation = Quaternion.Euler(place.localEulerAngles);
        own.localScale = place.localScale;
        Card weapon = side.Weapon.GetFirstCard();
        bool empty = weapon == null || (weapon.transform.position - place.position).sqrMagnitude > .04f;
        if (side.Circle.activeSelf != empty) side.Circle.SetActive(empty);
    }

    // The client's weapon circle (NativeBoardCoin) with the grey disc in it.
    private static GameObject Circle()
    {
        GameObject made = NativeBoardCoin.Make(Grey(), "SoloStoneEmptyWeapon");
        if (made != null) log?.LogInfo("REINFORCEMENTS the empty weapon circle is made");
        return made;
    }

    // Dark grey, darker to its edge, as a hollow.
    private static Texture2D Grey() => grey != null ? grey
        : grey = NativeBoardCoin.Disc("SoloStone empty weapon", new Color32(84, 84, 88, 255), new Color32(38, 38, 42, 255));

    // A summoned minion is silent in the client: the one that comes speaks once, the first time it is on its side of the board.
    private static void Entered(Side side, Card call)
    {
        ZonePlay board = call.GetController()?.GetBattlefieldZone();
        if (board == null) return;
        foreach (Card minion in board.GetCards())
        {
            if (minion == null || !minion.IsActorReady() || !bodies.TryGetValue(minion.GetEntity()?.GetCardId() ?? "", out int kind)) continue;
            side.Spoke = true;
            Speak(kind, true);
            return;
        }
    }

    // remix 9.21 (the user: Rafaam's line played twice): on the board, a borrowed card with an entrance of its own (a custom summon or
    // spawn, as Arch-Villain Rafaam's) already says its line as it comes, since its body wears that card (NativePowerDress): not again.
    private static void Speak(int kind, bool onBoard = false)
    {
        Who who = all[kind];
        try
        {
            if (who.Voice != null) { NativeRunOfferButtons.Play(who.Voice); return; }
            string line;
            using (var look = DefLoader.Get().GetCardDef(who.Speaks))
            {
                CardDef def = look?.CardDef;
                if (onBoard && def != null && (!string.IsNullOrEmpty(def.m_CustomSummonSpellPath) || !string.IsNullOrEmpty(def.m_CustomSpawnSpellPath)))
                {
                    log?.LogInfo("REINFORCEMENTS " + who.Name + " speaks in its own entrance");
                    return;
                }
                line = def?.m_PlayEffectDef?.m_SoundSpellPaths?.FirstOrDefault(p => !string.IsNullOrEmpty(p))
                    ?? def?.m_EmoteDefs?.FirstOrDefault(e => e.m_emoteType == EmoteType.START)?.m_emoteSoundSpellPath;
            }
            // A Spell is of an assembly the plugin is not built against (Blizzard.T5.Game): by name, as the client has a card say it
            // (Card.ActivateSoundSpell).
            object spells = AccessTools.Method(typeof(SpellManager), "Get").Invoke(null, null);
            var said = string.IsNullOrEmpty(line) || spells == null ? null
                : AccessTools.Method(typeof(SpellManager), "GetSpell", new[] { typeof(string) }).Invoke(spells, new object[] { line }) as Component;
            if (said == null) { log?.LogInfo("REINFORCEMENTS no voice of " + who.Name); return; }
            AccessTools.Method(said.GetType(), "Reactivate", Type.EmptyTypes).Invoke(said, null);
            UnityEngine.Object.Destroy(said.gameObject, 12f);
        }
        catch (Exception error) { log?.LogWarning("REINFORCEMENTS " + who.Name + " says nothing: " + (error.InnerException ?? error).Message); }
    }
}
#endif
