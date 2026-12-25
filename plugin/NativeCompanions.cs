#if ENGINE_SOURCE
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using UnityEngine;

// remix: how the companions (the engine's RemixCompanions, RunCompanionRules) look: a small Hero Power beside each side's own, a little
// over its edge. The client keeps two Hero Power places a side; this adds a third, half the size, before its board collects them.
//  - It stands above the board's corners (the same on screen, nearer the camera), so no scenery covers it.
//  - Its mana gem (Face): 0 on one you use; empty on one that acts by itself, with the client's own bolt under it, as its passive Hero
//    Powers (the engine gives it TRIGGER_VISUAL); never the turns left, which read as a cost. Once it acted the engine exhausts it and the
//    client turns it face down, as a used Hero Power; the card it shows on hover says when it is back (Rest).
//  - The client hangs that card from the small one, so it came out small and far: Beside gives it a Hero Power's size, next to it.
//  - Names, texts, pictures and sounds ("loading/companions" beside the client, not in the repository); the first three through NativeChronos.
// A run gives them (RunCompanionOptions). [Remix] CompanionTest (empty) tries them in a run's fights: "dragon-2", or "dragon-2,mech" (yours, the boss's).
internal static class NativeCompanions
{
    // Against the side's own Hero Power: its size, and how far it stands, in distances from the hero to the Hero Power.
    private const float Size = .56f, Right = .55f, Down = .17f, Above = .05f;
    // remix 9.21 (the user: "el ícono no está un poco solapado como el de la mascota"): a reinforcement beside the weapon stands
    // closer. Measured on his 3440x1440 screenshot of 20/12: the companion sat 15 px over the Hero Power's ring, the reinforcement
    // 5 px short of the weapon's (its place stands further from the hero); at .49 it sits over it as much.
    // remix 9.22 (the user, 9.21: "la sobreposición del minion en el enemigo tapa el daño del arma", ours too): the weapon's
    // Attack sits on its ring, so the badge only touches it now: about 3 px per hundredth, .54 is just against the ring.
    private const float RightOfWeapon = .54f;
    // How high it stands (the board's surface is at 0, a dragged card at 1.57), and how far the middle of its big card is from it.
    private const float High = 1.4f, Near = 2.15f;
    // The client's board camera, should it not be there to ask.
    private static readonly Vector3 boardEye = new Vector3(-7.8f, 19.6f, -5.97f);
    // The client's round quote: a brass ring with a picture in it and a balloon. The ring's opening is this wide.
    private const string RingQuote = "RenoJackson_BrassRing_Quote.prefab:74a27d2f94ef83744a0a8357dbac2e43";
    private const float Opening = 2.26f;
    private const int Neutral = 12;

    private sealed class Place
    {
        internal ZoneHeroPower Zone, Power;
        // What it stands beside: the side's Hero Power, or for a reinforcement (NativeReinforcements) the weapon's place.
        internal Zone Beside;
        internal ZoneHero Hero;
        internal Vector3 Put;
        internal float Near;
        internal Actor Shown;
        internal bool Told, Down;
    }

    private static readonly List<Place> places = new List<Place>();
    private static ManualLogSource log;
    private static ConfigEntry<string> test;
    private static ConfigEntry<bool> enabled;
    // What is told once the run's screen is back, about which card, and since when that screen stands. OnMap (remix 9.16, the user looked
    // for it there): a run with a map tells it on the map, not over the fight's rewards.
    private static readonly Queue<News> news = new Queue<News>();
    private sealed class News { internal string Tip, Card, Text; internal Action Sound; internal bool OnMap; }
    private static float still, toldAt;
    // remix 9.21: the balloon last told, measured once it has grown (where it is drawn, what covers it).
    private static Notification shown;
    private static bool shownChecked;
    // The user, 22/12: the innkeeper told what joined you some 13 seconds after the map was there. News he still has to explain is shorter, and
    // he speaks as it goes (NativeRunTips).
    private const float NewsLast = 8f, NewsBeforeTip = 4f, NewsStill = .8f, NewsGone = .5f;
    private static float newsLasts = NewsLast;
    /// <summary>A companion's balloon is up or about to be; one was shown this session (NativeRunTips).</summary>
    internal static bool Telling => news.Count > 0 || toldAt > 0 && Time.realtimeSinceStartup < toldAt + newsLasts + NewsGone;
    internal static bool Told { get; private set; }
    // Each companion's card, and whether it acts by itself.
    private static readonly Dictionary<string, bool> byItself = new Dictionary<string, bool>();
    private static Vector3? eye;
    private static FieldInfo costText;
    private static bool failed;

    // By kind (CompanionKind), then form: the name, the same in every language, and the picture ("dragon-2.tga").
    private static readonly string[][] names = {
        new[] { "Sparkscale", "Cinderwing", "Vulkarion" }, new[] { "Pilfertail", "Duskpelt", "Moonmane" }, new[] { "Chillbit", "Rimeguard", "Glaciarch" },
        new[] { "Cogshell", "Boltback", "Titanshell" }, new[] { "Glublet", "Finbrawler", "Mrrglethor" }, new[] { "Wisplet", "Mournshade", "Dreadwail" },
        new[] { "Hexling", "Felweaver", "Vyraxith" }, new[] { "Coilet", "Tidecoil", "Abyssarith" }, new[] { "Hootem", "Runehoot", "Omenwing" },
        new[] { "Trufflet", "Thornsnout", "Briartusk" } };

    internal static string NameOf(string key)
    {
        string card = RemixCompanions.Id(key);
        return card == null ? null : Each().First(c => RemixCompanions.Id(c.Kind, c.Form) == card).Name;
    }

    private static string NameFor(string key, string locale)
    {
        string card = RemixCompanions.Id(key);
        if (card == null) return null;
        return PluginText.Get(locale, "card." + card + ".name", NameOf(key));
    }

    private static IEnumerable<(CompanionKind Kind, int Form, string Name)> Each()
    {
        for (int kind = 0; kind < RemixCompanions.Kinds; kind++)
            for (int form = 1; form <= RemixCompanions.Forms; form++)
                yield return ((CompanionKind)kind, form, names[kind][form - 1]);
    }

    private static (string En, string Es) Text(CompanionKind kind, int form)
    {
        int n = RemixCompanions.Amount(kind, form), rest = RemixCompanions.Rest(kind, form);
        string every = rest == 1 ? " <i>(Every turn.)</i>" : " <i>(Every " + rest + " turns.)</i>", cada = rest == 1 ? " <i>(Cada turno).</i>" : " <i>(Cada " + rest + " turnos).</i>";
        const string passive = "<b>Passive</b>\n", pasivo = "<b>Pasivo</b>\n";
        switch (kind)
        {
            case CompanionKind.Dragon: return ("Deal " + n + " damage to a random enemy minion." + every, "Inflige " + n + " p. de daño a un esbirro enemigo aleatorio." + cada);
            case CompanionKind.Beast: return ("Swap a card in your hand for one from your deck." + every, "Cambia una carta de tu mano por una de tu mazo." + cada);
            case CompanionKind.Elemental: return ((n == 1 ? "<b>Freeze</b> a random enemy minion." : "<b>Freeze</b> " + n + " random enemy minions.") + every,
                (n == 1 ? "<b>Congela</b> a un esbirro enemigo aleatorio." : "<b>Congela</b> a " + n + " esbirros enemigos aleatorios.") + cada);
            case CompanionKind.Mech: return (passive + "The next time your hero takes damage, it takes " + n + " less. Then rests " + rest + " turns.",
                pasivo + "La próxima vez que tu héroe reciba daño, recibe " + n + " menos. Luego descansa " + rest + " turnos.");
            case CompanionKind.Murloc: return (passive + "The first minion you play each turn gets +" + n + " Health.", pasivo + "El primer esbirro que juegas cada turno obtiene +" + n + " de salud.");
            case CompanionKind.Undead: return (passive + "When a friendly minion dies, give another +" + n + "/+" + n + ". Then rests " + rest + " turns.",
                pasivo + "Cuando muere un esbirro amistoso, otro obtiene +" + n + "/+" + n + ". Luego descansa " + rest + " turnos.");
            case CompanionKind.Demon: return ("Give an enemy minion -" + n + " Attack." + every, "Otorga -" + n + " de ataque a un esbirro enemigo." + cada);
            case CompanionKind.Naga: return (passive + "After the first spell you cast each turn, give a random friendly minion +" + n + " Attack.",
                pasivo + "Tras el primer hechizo que lanzas cada turno, otorga +" + n + " de ataque a un esbirro amistoso aleatorio.");
            case CompanionKind.Totem: return ((n == 1 ? "Look at your next draw. Keep it or send it to the bottom." : "Look at your next " + n + " cards. Choose which you draw first.") + every,
                (n == 1 ? "Mira tu próxima carta. Déjala o envíala al fondo." : "Mira tus próximas " + n + " cartas. Elige cuál robas primero.") + cada);
            default: return (passive + "The first enemy that attacks your hero each turn takes " + n + " damage.", pasivo + "El primer enemigo que ataca a tu héroe cada turno recibe " + n + " p. de daño.");
        }
    }

    // Before NativeChronos hands its cards over (Install).
    internal static void Dress()
    {
        foreach (var each in Each())
        {
            byItself[RemixCompanions.Id(each.Kind, each.Form)] = !RemixCompanions.IsActive(each.Kind);
            NativeChronos.DressCompanion(RemixCompanions.Id(each.Kind, each.Form), each.Kind.ToString().ToLowerInvariant() + "-" + each.Form, Neutral, each.Name, each.Name, Text(each.Kind, each.Form));
            if (each.Kind == CompanionKind.Demon)
                NativeChronos.DressCompanion(RemixCompanions.Weakened[each.Form - 1], "demon-" + each.Form, Neutral, each.Name + "'s Web", "Telaraña de " + each.Name,
                    ("-" + each.Form + " Attack.", "-" + each.Form + " de ataque."));
        }
        NativeChronos.DressCompanion(RemixCompanions.Bottom, "totem-1", Neutral, "Not This One", "Esta no", ("Send it to the bottom of your deck.", "La envía al fondo de tu mazo."));
    }

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        enabled = config.Bind("Remix", "Companions", true, "A run's companions, yours and the bosses'. Off: no fight has them, from the next one on.");
        test = config.Bind("Remix", "CompanionTest", "",
            "Try the companions in a run's fights: yours, or yours and the boss's after a comma: dragon, beast, elemental, mech, murloc, undead, demon, naga, totem, quilboar, with -2 or -3 for a later form. Empty: the run's own. Applies from the next fight.");
        try
        {
            costText = AccessTools.Field(typeof(Actor), "m_costTextMesh") ?? throw new MissingFieldException("Actor", "m_costTextMesh");
            harmony.Patch(AccessTools.Method(typeof(ZoneMgr), "Awake") ?? throw new MissingMethodException("ZoneMgr", "Awake"),
                prefix: new HarmonyMethod(typeof(NativeCompanions), nameof(AddPlaces)));
            harmony.Patch(AccessTools.Method(typeof(Actor), "UpdateCostTextMesh", new[] { typeof(Entity) }) ?? throw new MissingMethodException("Actor", "UpdateCostTextMesh"),
                postfix: new HarmonyMethod(typeof(NativeCompanions), nameof(Face)));
            harmony.Patch(AccessTools.Method(typeof(Actor), "GetPowersText", new[] { typeof(bool).MakeByRefType() }) ?? throw new MissingMethodException("Actor", "GetPowersText"),
                postfix: new HarmonyMethod(typeof(NativeCompanions), nameof(Rest)));
            harmony.Patch(AccessTools.Method(typeof(BigCard), "DisplayCardInPlayWithBones") ?? throw new MissingMethodException("BigCard", "DisplayCardInPlayWithBones"),
                postfix: new HarmonyMethod(typeof(NativeCompanions), nameof(Beside)));
        }
        catch (Exception error) { failed = true; log.LogWarning("COMPANIONS unavailable: " + error.Message); }
    }

    /// <summary>The companion the try-out gives a side (0: yours, 1: the boss's), as "dragon-2", or null. A kind alone is its first form.</summary>
    internal static string Tried(int side)
    {
        string[] asked = (test?.Value ?? "").Split(',');
        if (failed || side >= asked.Length) return null;
        string key = asked[side].Trim().ToLowerInvariant();
        return RemixCompanions.Id(key) != null ? key : RemixCompanions.Id(key + "-1") != null ? key + "-1" : null;
    }

    /// <summary>The companion a side (0: yours, 1: the boss's) has in the fight about to start: the try-out's, or the run's.</summary>
    internal static string Pick(int side, string run) => failed ? null : Tried(side) ?? (enabled.Value ? run : null);

    /// <summary>How much each side's did, for the balance log.</summary>
    internal static void Log(SabberStoneCore.Model.Game game)
    {
        foreach (var side in new[] { game.Player1, game.Player2 })
            if (RunCompanionRules.Of(side) is var one && one != null)
                log?.LogInfo("COMPANIONS " + (side == game.Player1 ? "player" : "boss") + " " + one.Card.Id + " did " + RunCompanionRules.Deeds(side) + " in " + game.Turn + " turns");
    }

    /// <summary>A won fight moved the run to its next round: the companion that round brings, or its next form, is told.</summary>
    internal static void Won(RunCompanionOptions options, RunState run)
    {
        if (options == null || failed || !enabled.Value) return;
        string before = options.PlayerAt(run.Seed, run.Round - 1), now = options.PlayerAt(run.Seed, run.Round);
        if (now == before) return;
        string locale = LocalNativeText.ClientLocale();
        string text = before == null
            ? PluginText.Get(locale, "run.companion.joined", "{0} joined your journey!", NameFor(now, locale))
            : PluginText.Get(locale, "run.companion.evolved", "Your {0} evolved into {1}!", NameFor(before, locale), NameFor(now, locale));
        Announce(RemixCompanions.Id(now), text, run.Remix.Map, RunTipRules.Companion,
            () => { Told = true; Sound(now); });
    }

    /// <summary>A balloon with that card's picture, and its sound, once the run's screen is back.</summary>
    internal static void Announce(string card, string text, bool onMap, string tip, Action sound) => news.Enqueue(new News { Tip = tip, Card = card, Text = text, OnMap = onMap, Sound = sound });

    // In the client's own balloon, bottom left, with the companion's picture and its sound, a moment after the run's map (or, with none, its
    // screen) is there.
    internal static void Tell()
    {
        if (shown != null && !shownChecked && Time.realtimeSinceStartup > toldAt + 1.5f)
        {
            shownChecked = true;
            log?.LogInfo("COMPANIONS balloon drawn at " + NativeRunMapCounters.Seen(shown));
        }
        if (news.Count == 0 || toldAt > 0 && Time.realtimeSinceStartup < toldAt + newsLasts + NewsGone) return;
        var scene = SceneMgr.IsInitialized() ? SceneMgr.Get() : null;
        if (scene == null || scene.GetMode() == SceneMgr.Mode.GAMEPLAY || news.Peek().OnMap && !NativeRunMapProbe.RunMapOpen || scene.IsTransitioning() || !scene.IsSceneLoaded()) { still = 0; return; }
        if (still == 0) still = Time.realtimeSinceStartup;
        if (Time.realtimeSinceStartup - still < NewsStill) return;
        News one = news.Dequeue();
        string text = one.Text;
        still = 0;
        toldAt = Time.realtimeSinceStartup;
        newsLasts = NativeRunTips.Awaits(one.Tip) ? NewsBeforeTip : NewsLast;
        log?.LogInfo("COMPANIONS " + text);
        try
        {
            Notification told;
            float full = BigQuote;
            try { told = Quote(one.Card, text); }
            catch (Exception error)
            {
                log?.LogWarning("COMPANIONS the innkeeper tells it: " + error.Message);
                full = SmallQuote;
                told = NotificationManager.Get()?.CreateInnkeeperQuote(UserAttentionBlocker.NONE, text, "", newsLasts);
            }
            // remix 9.23: readable, inside what is seen of the map (NativeRunMapCounters.Place).
            if (told != null) log?.LogInfo("COMPANIONS balloon " + NativeRunMapCounters.Place(told, full));
            shown = told;
            shownChecked = false;
            if (told != null) NativeRunBalloon.Told(told, () => toldAt = 0, log);
            one.Sound();
        }
        catch (Exception error) { log?.LogWarning("COMPANIONS not told: " + (error.InnerException ?? error).Message); }
    }

    // The scale each of the client's quotes grows to (NotificationManager: PlayBigCharacterQuote, NOTIFICATION_SCALE).
    internal const float BigQuote = 1f, SmallQuote = .163f;

    // The ring quote with the companion in place of its character. remix 9.23: as a big character quote, as the client shows its ring
    // quotes; the small quotes' way draws it at .163 of its size, 8x10 pixels (the user: "el globo sigue sin salir").
    private static Notification Quote(string card, string text)
    {
        var picture = NativeChronos.Portrait(card) as Texture2D ?? throw new InvalidOperationException("no picture of " + card);
        Notification quote;
        NativeRunQuotes.Ours = true;
        try { quote = NotificationManager.Get()?.CreateBigCharacterQuoteWithText(RingQuote, NotificationManager.DEFAULT_CHARACTER_POS, "", text, newsLasts, null, true); }
        finally { NativeRunQuotes.Ours = false; }
        if (quote == null) throw new InvalidOperationException("no ring quote");
        MeshRenderer[] parts = quote.GetComponentsInChildren<MeshRenderer>(true);
        MeshRenderer face = parts.FirstOrDefault(p => p.name == "portrait"), ring = parts.FirstOrDefault(p => p.name == "LOE_Char_Token");
        if (face == null || ring == null) throw new InvalidOperationException("the ring quote has no portrait");
        face.sharedMaterial = new Material(face.sharedMaterial) { name = "SoloStone " + card, mainTexture = Round(picture), mainTextureScale = Vector2.one, mainTextureOffset = Vector2.zero };
        Vector3 middle = ring.transform.localPosition;
        face.transform.localPosition = new Vector3(middle.x, .04f, middle.z);
        face.transform.localScale = Vector3.one * Opening;
        return quote;
    }

    // The picture as a disc with a soft, slightly dark edge.
    private static Texture2D Round(Texture2D picture)
    {
        int wide = picture.width, high = picture.height;
        Color32[] pixels = Pixels(picture);
        float radius = Mathf.Min(wide, high) / 2f;
        for (int y = 0; y < high; y++)
            for (int x = 0; x < wide; x++)
            {
                float inside = radius - Mathf.Sqrt((x + .5f - wide / 2f) * (x + .5f - wide / 2f) + (y + .5f - high / 2f) * (y + .5f - high / 2f));
                float shade = Mathf.Lerp(.35f, 1f, inside / (radius * .12f));
                Color32 c = pixels[y * wide + x];
                pixels[y * wide + x] = new Color32((byte)(c.r * shade), (byte)(c.g * shade), (byte)(c.b * shade), (byte)(255 * Mathf.Clamp01(inside / 2f)));
            }
        var made = new Texture2D(wide, high, TextureFormat.RGBA32, true) { name = picture.name + " round", wrapMode = TextureWrapMode.Clamp };
        made.SetPixels32(pixels);
        made.Apply(true, true);
        return made;
    }

    // The client keeps its own pictures where only the graphics card reads them: one of those is drawn once and read back.
    private static Color32[] Pixels(Texture2D picture)
    {
        if (picture.isReadable) return picture.GetPixels32();
        RenderTexture drawn = RenderTexture.GetTemporary(picture.width, picture.height, 0, RenderTextureFormat.ARGB32), before = RenderTexture.active;
        var copy = new Texture2D(picture.width, picture.height, TextureFormat.RGBA32, false);
        try
        {
            Graphics.Blit(picture, drawn, Vector2.one, Vector2.zero);
            RenderTexture.active = drawn;
            copy.ReadPixels(new Rect(0, 0, picture.width, picture.height), 0, 0);
            return copy.GetPixels32();
        }
        finally
        {
            RenderTexture.active = before;
            RenderTexture.ReleaseTemporary(drawn);
            UnityEngine.Object.Destroy(copy);
        }
    }

    // Its own sound, as one of the client's effects (its volume options apply). The AudioModule is not in the reference subset.
    private static void Sound(string key)
    {
        string file = RemixMedia.Loading("companions", key + ".wav");
        if (!File.Exists(file)) { log?.LogInfo("COMPANIONS no sound of " + key); return; }
        float[] samples = RunWave.Read(File.ReadAllBytes(file), out int channels, out int rate);
        Type kind = AccessTools.Field(typeof(SoundPlayClipArgs), "m_forcedAudioClip").FieldType;
        object clip = AccessTools.Method(kind, "Create", new[] { typeof(string), typeof(int), typeof(int), typeof(int), typeof(bool) })
            .Invoke(null, new object[] { "SoloStone " + key, samples.Length / channels, channels, rate, false });
        AccessTools.Method(kind, "SetData", new[] { typeof(float[]), typeof(int) }).Invoke(clip, new object[] { samples, 0 });
        var asked = new SoundPlayClipArgs();
        AccessTools.Field(typeof(SoundPlayClipArgs), "m_forcedAudioClip").SetValue(asked, clip);
        AccessTools.Field(typeof(SoundPlayClipArgs), "m_volume").SetValue(asked, 1f);
        AccessTools.Field(typeof(SoundPlayClipArgs), "m_spatialBlend").SetValue(asked, 0f);
        object playing = AccessTools.Method(typeof(SoundManager), "PlayClip").Invoke(SoundManager.Get(), new object[] { asked, true, null });
        log?.LogInfo("COMPANIONS sound of " + key + (playing == null ? " not played" : ""));
    }

    private static void AddPlaces(ZoneMgr __instance)
    {
        places.Clear();
        NativeReinforcements.Clear();
        eye = null;
        try
        {
            ZoneHero[] heroes = __instance.GetComponentsInChildren<ZoneHero>();
            ZoneWeapon[] weapons = __instance.GetComponentsInChildren<ZoneWeapon>();
            foreach (ZoneHeroPower power in __instance.GetComponentsInChildren<ZoneHeroPower>().Where(z => z.m_heroPowerIndex == 0))
            {
                ZoneHero hero = heroes.FirstOrDefault(h => h.m_Side == power.m_Side);
                if (hero == null) continue;
                places.Add(new Place { Zone = AddZone("SoloStoneCompanion", power, RunCompanionRules.SlotIndex), Power = power, Hero = hero, Beside = power });
                ZoneWeapon weapon = weapons.FirstOrDefault(w => w.m_Side == power.m_Side);
                if (weapon == null) continue;
                var call = new Place { Zone = AddZone("SoloStoneReinforcement", power, RunReinforcementRules.SlotIndex), Power = power, Hero = hero, Beside = weapon };
                places.Add(call);
                NativeReinforcements.Add(call.Zone, weapon);
            }
        }
        catch (Exception error) { Fail("no place on the board: " + error); }
    }

    private static ZoneHeroPower AddZone(string name, ZoneHeroPower like, int index)
    {
        var made = new GameObject(name);
        made.transform.SetParent(like.transform.parent, false);
        var zone = made.AddComponent<ZoneHeroPower>();
        zone.m_ServerTag = like.m_ServerTag;
        zone.m_Side = like.m_Side;
        zone.m_heroPowerIndex = index;
        zone.m_subZones = new List<ZoneHeroPower>();
        zone.m_childZones = new List<Zone>();
        return zone;
    }

    internal static void Tick()
    {
        if (places.Count == 0) return;
        try
        {
            if (places.Any(p => p.Zone == null || p.Power == null || p.Hero == null || p.Beside == null)) { places.Clear(); return; } // the fight is over
            foreach (Place place in places) { Stand(place); Turned(place); }
        }
        catch (Exception error) { places.Clear(); Fail("not shown: " + error); }
    }

    // Beside the Hero Power, wherever the client has it now (it moves over for a second one); a reinforcement, beside the weapon, mirrored.
    private static void Stand(Place place)
    {
        Transform power = place.Power.transform, own = place.Zone.transform;
        float step = place.Beside.transform.position.x - place.Hero.transform.position.x;
        float right = place.Beside is ZoneWeapon ? RightOfWeapon : Right;
        Vector3 put = place.Beside.transform.position + new Vector3(right * step, Above, -Down * Mathf.Abs(step));
        if ((put - place.Put).sqrMagnitude < 1e-6f) return;
        place.Put = put;
        // Up the line from the camera, and as much smaller: the same on screen, with the scenery below it.
        Vector3 from = Eye();
        place.Near = put.y < High ? (from.y - High) / (from.y - put.y) : 1f;
        own.position = from + (put - from) * place.Near;
        own.localRotation = power.localRotation;
        own.localScale = power.localScale * Size * place.Near;
        if (place.Zone.GetCardCount() > 0) place.Zone.UpdateLayout();
    }

    // The board's camera as the fight started: it shakes later.
    private static Vector3 Eye()
    {
        if (eye == null)
        {
            Camera camera = Camera.main;
            eye = camera != null && camera.transform.position.y > 10 ? camera.transform.position : boardEye;
        }
        return eye.Value;
    }

    private static void Turned(Place place)
    {
        Card card = place.Zone.GetFirstCard();
        Actor actor = card?.GetActor();
        if (actor == null || card.GetEntity() == null) return;
        if (!place.Told) { place.Told = true; Scenery(place); }
        // The client draws the bolt again when it turns face up (Card.PlayHeroPowerAnimation), and never takes it off one face down.
        bool down = card.GetEntity().IsExhausted();
        if (down != place.Down) { place.Down = down; if (down) card.DeactivateBaubles(); }
        if (actor == place.Shown) return;
        place.Shown = actor;
        Face(actor);
    }

    // For the log: how high the board's own parts reach where it stands.
    private static void Scenery(Place place)
    {
        Vector3 at = place.Zone.transform.position;
        Board board = Board.Get();
        MeshRenderer tall = board == null ? null : board.GetComponentsInChildren<MeshRenderer>().Where(r => r.enabled && Mathf.Abs(r.bounds.center.x - at.x) < r.bounds.extents.x
            && Mathf.Abs(r.bounds.center.z - at.z) < r.bounds.extents.z).OrderByDescending(r => r.bounds.max.y).FirstOrDefault();
        log?.LogInfo("COMPANIONS " + place.Zone.name + " " + place.Zone.m_Side + " stands at " + at + ", camera " + Eye() + ", the board there up to " + (tall == null ? "?" : tall.bounds.max.y.ToString("0.00") + " (" + tall.name + ")"));
    }

    // A companion's mana gem, on the board and on the card it shows on hover. The client writes the cost again whenever it redraws
    // either: after that (Actor.UpdateCostTextMesh).
    private static void Face(Actor __instance)
    {
        try
        {
            Entity entity = __instance?.GetEntity();
            if (entity == null || !byItself.TryGetValue(entity.GetCardId() ?? "", out bool alone) || !(costText.GetValue(__instance) is Component text) || text == null) return;
            PropertyInfo words = text.GetType().GetProperty("Text");
            string wanted = alone ? "" : "0";
            if ((string)words.GetValue(text) != wanted) words.SetValue(text, wanted);
            GameObject gem = __instance.m_manaObject;
            if (gem == null) return;
            if (!gem.activeSelf) gem.SetActive(true);
        }
        catch (Exception error) { Fail("the mana gem: " + error); }
    }

    // When a used one is back, under the text of the card it shows on hover (Actor.GetPowersText).
    private static void Rest(Actor __instance, ref string __result)
    {
        try
        {
            Entity entity = __instance?.GetEntity();
            if (entity == null || string.IsNullOrEmpty(__result) || !entity.IsExhausted()) return;
            bool spanish = (LocalNativeText.ClientLocale() ?? "").StartsWith("es", StringComparison.Ordinal);
            if (NativeReinforcements.IsCall(entity.GetCardId())) { __result += spanish ? "\n<b>Ya vino en esta pelea.</b>" : "\n<b>Already called this fight.</b>"; return; }
            if (!byItself.ContainsKey(entity.GetCardId() ?? "")) return;
            int waits = entity.GetTag(GAME_TAG.TAG_SCRIPT_DATA_NUM_1);
            __result += "\n<b>" + (waits > 1 ? spanish ? "Vuelve en " + waits + " turnos." : "Back in " + waits + " turns."
                : spanish ? "Vuelve el próximo turno." : "Back next turn.") + "</b>";
        }
        catch (Exception error) { Fail("when it is back: " + error); }
    }

    // The card a companion shows on hover (BigCard.DisplayCardInPlayWithBones): the client keeps a Hero Power's distance and hangs the
    // card from the small one, which shrinks it.
    private static void Beside(Card ___m_card, Actor ___m_bigCardActor)
    {
        try
        {
            if (___m_card == null || ___m_bigCardActor == null) return;
            Place place = places.FirstOrDefault(p => p.Zone != null && p.Zone == ___m_card.GetZone());
            if (place == null || place.Near <= 0) return;
            Transform card = ___m_bigCardActor.transform;
            card.localScale /= Size;
            float side = Mathf.Sign(place.Beside.transform.position.x - place.Hero.transform.position.x);
            card.position = place.Zone.transform.position + new Vector3(side * Near * place.Near, .1f, 0);
        }
        catch (Exception error) { Fail("the big card: " + error); }
    }

    private static void Fail(string message)
    {
        if (!failed) log?.LogWarning("COMPANIONS " + message);
        failed = true;
    }
}
#endif
