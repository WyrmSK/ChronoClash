#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using SabberStoneCore.Actions;
using SabberStoneCore.CardSets.Client.Adventures.DungeonRun;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using UnityEngine;
using Type = System.Type;

// remix 9.13: how the chronos (the engine's RemixChronos) look. Each borrows the id of a client card no run plays; here that id gets
//  - its name, text, label ("Chrono"), numbers, frame and gem, for every screen and both sides, for the whole session (Faces);
//  - the prefab of another card (Look): the six actions Time Warp's, so playing one shows the client's own extra-turn clock over the
//    whole board; each guardian the character it is of, with its sounds;
//  - its picture: an action the portrait of a client card, a guardian a file of "loading/chronos" beside the client (the remix's own
//    pictures, not in the repository). Without the file it keeps the character's own portrait.
// Options > SoloStone Options > "Chrono Events" ([Remix] Chronos, on): off, no fight that starts from then on has them.
// [Remix] ChronoTest (off): Ctrl+1 to 6 gives the player that chrono at the start of the next turn, Ctrl+Shift+1 to 6 the boss, and F7
// (or a file "chronos/take.txt" beside the client, once the hub is up) saves pictures of the real cards in "chronos" beside the client.
internal static class NativeChronos
{
    private const string Clock = "UNG_028t";
    private static readonly string[] Names = { "Revive", "Break", "Refill", "Invasion", "Future", "Life" };
    private static readonly string[] Spanish = { "Crono: Revivir", "Crono: Romper", "Crono: Recargar", "Crono: Invasión", "Crono: Futuro", "Crono: Vida" };
    private static readonly string[] ActionArt = { "GILA_BOSS_48t", "EX1_312", "GILA_BOSS_48p", Clock, "GILA_900p", "EX1_561" };
    private static readonly (string En, string Es)[] ActionText = {
        ("Resurrect your 3 strongest minions. They have <b>Rush</b>.", "Resucita a tus 3 esbirros más fuertes. Tienen <b>Embestir</b>."),
        ("Destroy all enemy minions.", "Destruye a todos los esbirros enemigos."),
        ("Get 5 of your best cards. They cost (3) less this turn.", "Obtén 5 de tus mejores cartas. Cuestan (3) menos este turno."),
        ("Summon 4 minions from another timeline.", "Invoca 4 esbirros de otra línea temporal."),
        ("Draw 5 cards.", "Roba 5 cartas."),
        ("Restore 20 Health to your hero.", "Restaura 20 de Salud a tu héroe.") };
    private static readonly (string En, string Es)[] GuardianText = {
        ("At the end of your turn, resurrect a random friendly minion.", "Al final de tu turno, resucita a un esbirro amistoso aleatorio."),
        ("Your opponent's cards cost (1) more.", "Las cartas de tu oponente cuestan (1) más."),
        ("At the end of your turn, get a random <b>Legendary</b> minion.", "Al final de tu turno, obtén un esbirro <b>legendario</b> aleatorio."),
        ("At the end of your turn, summon a random Dragon.", "Al final de tu turno, invoca un dragón aleatorio."),
        ("At the end of your turn, draw a card.", "Al final de tu turno, roba una carta."),
        ("<b>Taunt</b>\nAt the end of your turn, restore 5 Health to your hero.", "<b>Provocar</b>\nAl final de tu turno, restaura 5 de Salud a tu héroe.") };
    private static readonly string[] CorruptedNames = { "Corrupted Chromie", "Murozond the Corruptor", "Corrupted Toki", "Corrupted Anachronos", "Corrupted Velen", "Corrupted Alexstrasza" };
    private static readonly string[] CorruptedSpanish = { "Chromie corrupta", "Murozond el Corruptor", "Toki corrupta", "Anacronos corrupto", "Velen corrupto", "Alexstrasza corrupta" };
    private static readonly string[] SanctifiedNames = { "Sanctified Chromie", "Sanctified Nozdormu", "Sanctified Toki", "Sanctified Anachronos", "Sanctified Velen", "Sanctified Alexstrasza" };
    private static readonly string[] SanctifiedSpanish = { "Chromie santificada", "Nozdormu santificado", "Toki santificada", "Anacronos santificado", "Velen santificado", "Alexstrasza santificada" };
    private static readonly string[] CorruptedLook = { "TOT_030", "TOT_332", "GIL_549", "RLK_919", "EX1_350", "EX1_561" };
    private static readonly string[] SanctifiedLook = { "TOT_030", "EX1_560", "GIL_549", "RLK_919", "EX1_350", "EX1_561" };
    private static readonly string[] CorruptedArt = { "corrupted-chromie", "corrupted-murozond", "corrupted-toki", "corrupted-anachronos", "corrupted-velen", "corrupted-alexstrasza" };
    private static readonly string[] SanctifiedArt = { "sanctified-chromie", "sanctified-nozdormu", "sanctified-toki", "sanctified-anachronos", "sanctified-velen", "sanctified-alexstrasza" };
    // TAG_CLASS of the frames: the Mage's for the actions, the Warlock's (corrupted) and the Priest's (sanctified) for the guardians.
    private const int Mage = 4, Priest = 6, Warlock = 9, Legendary = 5;

    private sealed class Face { internal string Look, Art, Folder = "chronos"; internal bool OwnArt, Chrono = true, Legend = true; }

    private static readonly Dictionary<string, Face> faces = new Dictionary<string, Face>(StringComparer.Ordinal);
    private static readonly Dictionary<string, CardDefOverride> texts = new Dictionary<string, CardDefOverride>(StringComparer.Ordinal);
    private static readonly Dictionary<string, Texture> pictures = new Dictionary<string, Texture>(StringComparer.Ordinal);
    private static readonly HashSet<string> missing = new HashSet<string>(StringComparer.Ordinal);
    private static ManualLogSource log;
    private static ConfigEntry<bool> test, enabled;
    private static CheckBox checkbox;
    internal const string OptionId = "options.chronos", OptionObject = "SoloStoneChronosCheckbox", OptionLabel = "Chrono Events";
    internal static bool On => enabled == null || enabled.Value;
    internal static string Root => RemixMedia.Root;

    internal static string Look(string cardId) => cardId != null && faces.TryGetValue(cardId, out Face face) ? face.Look : null;

    internal static void Install(Harmony harmony, ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        enabled = config.Bind("Remix", "Chronos", true,
            "In a Dungeon Run, the side that is far behind gets a Chrono Event (from the fifth fight). Also in the game's options: Chrono Events. Applies from the next fight.");
        test = config.Bind("Remix", "ChronoTest", false,
            "Try the chronos by hand in a run's fight: Ctrl+1 to 6 (Revive, Break, Refill, Invasion, Future, Life) for you, Ctrl+Shift+1 to 6 for the boss, at the start of that side's next turn. F7 saves pictures of the cards.");
        for (int i = 0; i < RemixChronos.Count; i++)
        {
            Add(RemixChronos.Actions[i], Clock, ActionArt[i], false, Mage, "Chrono " + Names[i], Spanish[i], ActionText[i]);
            Add(RemixChronos.Corrupted[i], CorruptedLook[i], CorruptedArt[i], true, Warlock, CorruptedNames[i], CorruptedSpanish[i], GuardianText[i]);
            Add(RemixChronos.Sanctified[i], SanctifiedLook[i], SanctifiedArt[i], true, Priest, SanctifiedNames[i], SanctifiedSpanish[i], GuardianText[i]);
        }
        NativeCompanions.Dress();
        NativeReinforcements.Dress();
        CardDefOverrides.Standing = texts;
        try
        {
            harmony.Patch(AccessTools.Method(typeof(DefLoader), nameof(DefLoader.LoadAllEntityDefs))
                ?? throw new MissingMethodException("DefLoader", "LoadAllEntityDefs"),
                postfix: new HarmonyMethod(typeof(NativeChronos), nameof(DefsLoaded)) { priority = Priority.Last });
            DefsLoaded();
        }
        catch (Exception error) { log.LogWarning("CHRONOS the cards keep the client's numbers and frames: " + error.Message); }
        try
        {
            MethodInfo race = AccessTools.Method(typeof(Actor), "UpdateRace") ?? throw new MissingMethodException("Actor", "UpdateRace");
            raceText = AccessTools.Field(typeof(Actor), "m_raceTextMesh") ?? throw new MissingFieldException("Actor", "m_raceTextMesh");
            visible = AccessTools.Field(typeof(Actor), "m_isTextVisible");
            offset = AccessTools.Method(typeof(Actor), "OffsetDescriptionTexture");
            harmony.Patch(race, postfix: new HarmonyMethod(typeof(NativeChronos), nameof(Label)));
            ClientChecks.NoteSelfAdapting(race);
        }
        catch (Exception error) { log.LogWarning("CHRONOS no label on the cards: " + error.Message); }
        log.LogInfo("CHRONOS installed, on=" + On + " test=" + test.Value);
    }

    // The options' row, built once (NativeOptionsPanels); it stays for the session.
    internal static void Attach(CheckBox box)
    {
        if (enabled == null) throw new InvalidOperationException("the chronos are not installed");
        box.AddEventListener(UIEventType.RELEASE, _ => {
            try { enabled.Value = box.IsChecked(); log.LogInfo("CHRONOS option on=" + On + " applies=next-fight"); }
            catch (Exception error) { log.LogWarning("CHRONOS option not saved: " + error.Message); }
            box.SetChecked(On);
        });
        checkbox = box;
        box.SetChecked(On);
    }

    internal static void Sync() { try { if (checkbox != null) checkbox.SetChecked(On); } catch (Exception error) { Once("sync", "option: " + error.Message); } }

    private static void Add(string card, string look, string art, bool own, int frame, string name, string spanish, (string En, string Es) text)
    {
        faces[card] = new Face { Look = look, Art = art, OwnArt = own };
        var entry = new CardDefOverride { CardId = card };
        entry.Name["enUS"] = name; entry.Name["esES"] = entry.Name["esMX"] = spanish;
        entry.Text["enUS"] = text.En; entry.Text["esES"] = entry.Text["esMX"] = text.Es;
        // All custom characters, companions and reinforcements pass through Add. Their catalog keys are the borrowed card
        // id, which is stable; the generated card definitions carry the Chinese while English and Spanish stay above.
        entry.Name["zhCN"] = PluginText.Get("zhCN", "card." + card + ".name", name);
        entry.Text["zhCN"] = PluginText.Get("zhCN", "card." + card + ".text", text.En);
        entry.SetTags[CardDefOverrideRules.Class] = frame;
        texts[card] = entry;
    }

    // A companion (NativeCompanions): the same way to a name, a text and a picture, with no label and no Legendary gem.
    internal static void DressCompanion(string card, string art, int frame, string name, string spanish, (string En, string Es) text)
    {
        Add(card, null, art, true, frame, name, spanish, text);
        faces[card].Folder = "companions";
        faces[card].Chrono = faces[card].Legend = false;
    }

    // A reinforcement's circle or its minion (NativeReinforcements): the same way, with no label, and the minion's Legendary gem.
    internal static void DressReinforcement(string card, string look, string art, bool own, int frame, bool minion, string name, string spanish, (string En, string Es) text)
    {
        Add(card, look, art, own, frame, name, spanish, text);
        faces[card].Folder = "reinforcements";
        faces[card].Chrono = false;
        faces[card].Legend = minion;
    }

    // The definitions as the engine plays them: numbers, frame and gem, and none of the borrowed card's keywords or minion type.
    private static void DefsLoaded()
    {
        try
        {
            var defs = DefLoader.Get()?.GetAllEntityDefs();
            if (defs == null || defs.Count == 0) return;
            foreach (CardDefOverride entry in texts.Values)
            {
                if (!defs.TryGetValue(entry.CardId, out EntityDef def) || def == null) { log?.LogWarning("CHRONOS the client has no " + entry.CardId); continue; }
                SabberStoneCore.Model.Card card = Cards.FromId(entry.CardId);
                foreach (GameTag tag in new[] { GameTag.BATTLECRY, GameTag.DEATHRATTLE, GameTag.AURA, GameTag.TRIGGER_VISUAL, GameTag.TAUNT, GameTag.CARDRACE, GameTag.CHARGE, GameTag.RUSH,
                    GameTag.STEALTH, GameTag.DIVINE_SHIELD, GameTag.LIFESTEAL, GameTag.WINDFURY, GameTag.POISONOUS, GameTag.OVERKILL, GameTag.COMBO,
                    GameTag.HIDE_STATS, GameTag.HIDE_COST })
                    def.SetTag((int)tag, card[tag]);
                def.SetTag((int)GameTag.COST, card.Cost);
                if (card.Type == CardType.MINION) { def.SetTag((int)GameTag.ATK, card.ATK); def.SetTag((int)GameTag.HEALTH, card.Health); }
                if (faces[entry.CardId].Legend)
                {
                    def.SetTag((int)GameTag.RARITY, Legendary);
                    def.SetTag((int)GameTag.ELITE, 1);
                }
                def.SetTag(CardDefOverrideRules.Class, entry.SetTags[CardDefOverrideRules.Class]);
                def.SetTag(CardDefOverrideRules.MultipleClasses, 0);
            }
        }
        catch (Exception error) { log?.LogWarning("CHRONOS numbers and frames not set: " + error.Message); }
    }

    // ---- The label at the foot of the card: the client draws it only for a minion type or a spell school, which these have not.

    // The text box is of an assembly the plugin is not built against (UberText).
    private static FieldInfo raceText, visible;
    private static MethodInfo offset;

    private static void Label(Actor __instance)
    {
        try
        {
            string card = CardOf(__instance);
            if (card == null || !faces.TryGetValue(card, out Face face) || !face.Chrono || !(raceText.GetValue(__instance) is Component text) || text == null) return;
            if (__instance.m_racePlateObject != null)
                foreach (MeshRenderer plate in __instance.m_racePlateObject.GetComponents<MeshRenderer>()) plate.enabled = true;
            else if (__instance.m_descriptionMesh != null && __instance.m_spellDescriptionMeshSchool != null)
                foreach (MeshFilter mesh in __instance.m_descriptionMesh.GetComponents<MeshFilter>()) mesh.sharedMesh = __instance.m_spellDescriptionMeshSchool;
            else return;
            offset?.Invoke(null, new object[] { __instance.m_descriptionMesh, "_SecondTex", true });
            offset?.Invoke(null, new object[] { __instance.m_watermarkMesh, "_MainTex", true });
            text.gameObject.SetActive(visible == null || (bool)visible.GetValue(__instance));
            string locale = LocalNativeText.ClientLocale();
            string label = PluginText.Get(locale, RemixChronos.IsDragon(card) ? "chrono.label.dragon" : "chrono.label",
                RemixChronos.IsDragon(card) ? "Chrono Dragon" : "Chrono");
            text.GetType().GetProperty("Text").SetValue(text, label);
        }
        catch (Exception error) { Once("label", "no label: " + error.Message); }
    }

    private static string CardOf(Actor actor) => actor == null ? null : actor.GetEntity()?.GetCardId() ?? actor.GetEntityDef()?.GetCardId();

    // ---- The picture (NativeCreationPortrait's hooks ask).

    internal static Texture Portrait(Actor actor) => Portrait(CardOf(actor));

    internal static Texture Portrait(string cardId)
    {
        if (cardId == null || !faces.TryGetValue(cardId, out Face face)) return null;
        if (!face.OwnArt) return NativeCreationPortrait.PortraitOf(GameUtils.TranslateCardIdToDbId(face.Art), TAG_PREMIUM.NORMAL);
        if (pictures.TryGetValue(face.Art, out Texture known) && known != null) return known;
        if (missing.Contains(face.Art)) return null;
        try
        {
            string file = RemixMedia.Loading(face.Folder, face.Art + ".tga");
            if (!File.Exists(file)) throw new FileNotFoundException("no " + face.Art + ".tga in loading/" + face.Folder);
            // The client has no reader of PNG files (it was stripped), so the pictures are plain TGA files, as the bug button's is.
            BugButtonRules.Picture read = BugButtonRules.ReadTga(File.ReadAllBytes(file), 1024, 1024);
            var pixels = new Color32[read.Width * read.Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(read.Rgba[i * 4], read.Rgba[i * 4 + 1], read.Rgba[i * 4 + 2], 255);
            var picture = new Texture2D(read.Width, read.Height, TextureFormat.RGBA32, true) { name = "SoloStone " + face.Art, wrapMode = TextureWrapMode.Clamp };
            picture.SetPixels32(pixels);
            picture.Apply(true);
            UnityEngine.Object.DontDestroyOnLoad(picture);
            pictures[face.Art] = picture;
            return picture;
        }
        catch (Exception error)
        {
            missing.Add(face.Art);
            log?.LogWarning("CHRONOS " + cardId + " keeps the client's art: " + (error.InnerException ?? error).Message);
            return null;
        }
    }

    // UnityEngine.ImageConversion, by name: its assembly is not one the plugin is built against.
    private static MethodInfo Conversion(string name, params Type[] arguments) =>
        (Type.GetType("UnityEngine.ImageConversion, UnityEngine.ImageConversionModule") ?? throw new TypeLoadException("UnityEngine.ImageConversion"))
            .GetMethod(name, BindingFlags.Public | BindingFlags.Static, null, arguments, null) ?? throw new MissingMethodException("ImageConversion", name);

    private static void Once(string what, string message) { if (missing.Add(what)) log?.LogWarning("CHRONOS " + message); }

    // ---- Trying them by hand.

    // What is told the turn before a chrono may come: not whose, nor which.
    private static readonly string[] Omens = { "Time shatters...", "The timeline trembles...", "Something stirs between the seconds..." };
    private static void Omen() => Say(Omens[UnityEngine.Random.Range(0, Omens.Length)]);

    internal static void Tick()
    {
        RunChronoRules.OnScreen = NativeRunModes.FightGame;
        if (RunChronoRules.TakeOmen()) Omen();
        if (test == null || !test.Value) return;
        try
        {
            if (shots != null) { Shoot(); return; }
            if (InputCollection.GetKeyDown(KeyCode.F7) || Asked()) { StartShots(); return; }
            if (!InputCollection.GetKey(KeyCode.LeftControl) && !InputCollection.GetKey(KeyCode.RightControl)) return;
            for (int i = 0; i < RemixChronos.Count; i++)
            {
                if (!InputCollection.GetKeyDown(KeyCode.Alpha1 + i)) continue;
                bool boss = InputCollection.GetKey(KeyCode.LeftShift) || InputCollection.GetKey(KeyCode.RightShift);
                RunChronoRules.Ask(boss ? 2 : 1, i);
                log?.LogInfo("CHRONOS asked: " + Names[i] + ", " + (boss ? "the boss's" : "the player's") + " next turn");
                Omen();
            }
        }
        catch (Exception error) { Finish(); Once("test", "test: " + error); }
    }

    // The file that asks for the pictures with no key, looked for every two seconds in the hub; taken away, so it asks once.
    private static float nextLook;
    private static bool Asked()
    {
        if (Time.realtimeSinceStartup < nextLook) return false;
        nextLook = Time.realtimeSinceStartup + 2f;
        if (!SceneMgr.IsInitialized() || !SceneMgr.Get().IsSceneLoaded() || SceneMgr.Get().IsTransitioning() || SceneMgr.Get().GetMode() != SceneMgr.Mode.HUB && SceneMgr.Get().GetMode() != SceneMgr.Mode.ADVENTURE) return false;
        string file = Path.Combine(Root, "chronos", "take.txt");
        if (!File.Exists(file)) return false;
        File.Delete(file);
        return true;
    }

    private static void Say(string text)
    {
        log?.LogInfo("CHRONOS " + text);
        try { UIStatus.Get()?.AddInfo(text); } catch (Exception) { }
    }

    // ---- Pictures of the real cards: the client's own hand cards, drawn by a camera of their own away from every scene. One sheet with
    // the eighteen, then one for each chrono with its two guardians.

    private const int PictureLayer = 31, CardHigh = 900, SettleFrames = 90;
    private static List<List<GameObject>> shots;
    private static int settle;

    private static void StartShots()
    {
        if (DefLoader.Get()?.HasLoadedEntityDefs() != true) return;
        Say("Making the pictures...");
        shots = new List<List<GameObject>>();
        settle = SettleFrames;
        for (int i = 0; i < RemixChronos.Count; i++)
        {
            var row = new List<GameObject>();
            shots.Add(row);
            foreach (string card in new[] { RemixChronos.Actions[i], RemixChronos.Corrupted[i], RemixChronos.Sanctified[i] })
            {
                GameObject model = NativeCardHistory.Spawn(card, PictureLayer) ?? throw new InvalidOperationException("no model of " + card);
                row.Add(model);
                UnityEngine.Object.DontDestroyOnLoad(model); // the scene may change while they settle
                model.transform.rotation = Quaternion.identity;
                model.transform.position = new Vector3(4000f, -4000f, -4000f);
            }
        }
    }

    private static void Shoot()
    {
        // The texts and pictures of a new card take some frames.
        if (settle-- > 0)
        {
            // One picture nobody keeps, so what a card only prepares once a camera sees it is ready for the real ones.
            if (settle == SettleFrames / 2) Picture(null, shots[0][0].transform.position, 20f, 20f, 64);
            return;
        }
        Bounds one = Box(shots[0][0]);
        for (int i = 0; i < shots.Count; i++)
            foreach (GameObject model in shots[i]) one.Encapsulate(Box(model));
        // Room for what stands out of the card's own mesh: the gems and the Legendary dragon.
        float wide = one.size.x * 1.35f, high = one.size.z * 1.25f;
        for (int i = 0; i < shots.Count; i++)
            for (int j = 0; j < shots[i].Count; j++) shots[i][j].transform.position += new Vector3(j * wide, 0f, -i * high);
        string folder = Path.Combine(Root, "chronos");
        Directory.CreateDirectory(folder);
        for (int i = 0; i < shots.Count; i++)
            Picture(Path.Combine(folder, (i + 1) + "-" + Names[i].ToLowerInvariant() + ".png"), one.center + new Vector3(wide, 0f, -i * high), wide * 3f, high, CardHigh);
        Picture(Path.Combine(folder, "all.png"), one.center + new Vector3(wide, 0f, -(shots.Count - 1) / 2f * high), wide * 3f, high * shots.Count, CardHigh * 4);
        Finish();
        Say("Pictures saved in " + folder);
    }

    private static Bounds Box(GameObject model) => model.GetComponent<Actor>().GetMeshRenderer().bounds;

    private static void Picture(string file, Vector3 centre, float wide, float high, int pixelsHigh)
    {
        GameObject rig = null;
        RenderTexture target = null;
        Texture2D read = null;
        RenderTexture before = RenderTexture.active;
        try
        {
            rig = new GameObject("SoloStoneChronoCamera") { hideFlags = HideFlags.HideAndDontSave };
            rig.transform.position = centre + Vector3.up * 100f;
            rig.transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.forward);
            var camera = rig.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true; camera.orthographicSize = high / 2f; camera.aspect = wide / high;
            camera.nearClipPlane = 1f; camera.farClipPlane = 200f;
            camera.clearFlags = CameraClearFlags.SolidColor; camera.backgroundColor = new Color(.08f, .07f, .13f, 1f);
            camera.cullingMask = 1 << PictureLayer;
            int pixelsWide = Mathf.RoundToInt(pixelsHigh * wide / high);
            target = RenderTexture.GetTemporary(pixelsWide, pixelsHigh, 24, RenderTextureFormat.ARGB32);
            camera.targetTexture = target;
            camera.Render();
            camera.targetTexture = null;
            RenderTexture.active = target;
            read = new Texture2D(pixelsWide, pixelsHigh, TextureFormat.RGB24, false);
            read.ReadPixels(new Rect(0, 0, pixelsWide, pixelsHigh), 0, 0);
            if (file != null) File.WriteAllBytes(file, (byte[])Conversion("EncodeToPNG", typeof(Texture2D)).Invoke(null, new object[] { read }));
        }
        finally
        {
            RenderTexture.active = before;
            if (read != null) UnityEngine.Object.Destroy(read);
            if (rig != null) UnityEngine.Object.DestroyImmediate(rig);
            if (target != null) RenderTexture.ReleaseTemporary(target);
        }
    }

    private static void Finish()
    {
        if (shots == null) return;
        foreach (GameObject model in shots.SelectMany(row => row)) if (model != null) UnityEngine.Object.Destroy(model);
        shots = null;
    }
}
#endif
