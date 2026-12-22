using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// An aura behind each offered card on the run's treasure screen (AdventureDungeonCrawlDisplay), from the client's own
// rarity bursts: the spells an Arena draft card plays behind itself by rarity (DraftDisplay.GetSpellTypeForRarity:
// BURST_COMMON/RARE/EPIC/LEGENDARY, the golden one is the Arena legendary reveal). They sit in every hand actor's spell
// table, and the treasure screen already plays one: AdventureDungeonCrawlRewardOption.PlayIntro gives every option the rare
// (blue) burst and its PlayOutro sends it to DEATH. Nothing is shipped or drawn by the plugin.
//
// - A legendary-tier affix gets the legendary burst (Arena's gold), an epic one the epic burst (purple, the epic tier's
//   colour), a mythic one the legendary burst recoloured to the mythic tier's colour; every option of a card removal gets a
//   red one. Which option gets which: RunOfferAuraRules (client-free, tested).
// - The burst is the card actor's own spell, under the actor: it follows the card's intro, and goes when the actor goes (a
//   reroll or skip loads new actors). It dies with the option's outro (chosen or not), and when the mat leaves the options.
// - The client's blue burst under an aura is muted (its renderers off), so the two do not mix.
// - Recolouring: each material of the spell gets a copy with its texture's luminance times the tint (NativeButtonTint) and
//   its colours likewise. Particle vertex colours are not touched, so a tint far from the burst's own hue comes out darker.
// - Fails soft: any step that throws logs once and turns the auras off for the session; a card whose actor has no such
//   burst simply shows none.
// - remix 8.39 (the user: "se lo saca a todos"): the visit screens keep the client's intro and the auras again; 8.37's plain
//   intro (no forge summon, no burst, no aura on the run's Shop offer) is gone.
// - remix 8.43 (the user, 13/12: faster page turns): a visit page that a turn brought (a tab, a page arrow, a rarity, a deck
//   row: PageTurned) shows its cards at once, no intro and no aura (RunOfferAuraRules.PlainIntro); a visit's first page keeps
//   them. The one place for every visit screen: PlainIntro (a prefix on the option's PlayIntro).
// - remix 9.8: the hero power card's actor has no burst of its own (nor the forge summon every card comes in with), so a power
//   gets the spell card's, attached as the client attaches an actor's own (Borrow).
// - remix 9.8: the card is shown once its burst is out, and grows to its size under it (Enter, RunOfferAuraRules.EntrySize): the client
//   shows it whole on the frame the burst only begins. What hangs on the card (archetype plate, price) waits for it (Entering).
// Tweak here.
internal static class NativeRunOfferAuras
{
    private static readonly bool AurasOn = true;
    // Mute the client's own (rare, blue) burst under an aura; false lays the aura over it.
    private static readonly bool MuteClientBurst = true;
    // The tiers that get an aura. "rare" would look like the burst every option already has; "common" gets none.
    private static readonly string[] ShownTiers = { "epic", RunRemixScreen.Legendary, RunRemixScreen.Mythic };
    // Size against the burst as the client draws it on a card, and a shift in the card's own units (x right, y up, z away).
    private static readonly float AuraScale = 1f;
    private static readonly Vector3 AuraOffset = Vector3.zero;
    // Seconds after the intro during which new parts of the burst are recoloured and the client's burst kept muted.
    private const float FollowSeconds = 1.5f;
    // Each aura: the client's burst it starts from (the actor's SpellType, by name) and the colour it is recoloured to
    // (luminance times this; components above 1 brighten). No tint keeps the client's own colours.
    private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>(StringComparer.Ordinal) {
        // remix 8.44: a common relic's white burst (the client's own Arena common one).
        { "common", new Look { Burst = "BURST_COMMON" } },
        { "rare", new Look { Burst = "BURST_RARE" } },
        // The opening hero power choice: the client's blue (rare) burst behind each offered power, started even though it is
        // the burst the option's intro already holds (the power's actor showed none).
        { HeroPowerAura, new Look { Burst = "BURST_RARE", Always = true } },
        // The client's epic burst is already purple.
        { "epic", new Look { Burst = "BURST_EPIC" } },
        // The Arena legendary reveal, as the client draws it.
        { RunRemixScreen.Legendary, new Look { Burst = "BURST_LEGENDARY" } },
        // A bright red glow. Its own value, not RunAffixDisplay.TierColor: that one is dark, for text on the card's parchment.
        { RunRemixScreen.Mythic, new Look { Burst = "BURST_LEGENDARY", Tint = new Color(1.76f, 0.25f, 0.25f) } },
        // A card removal: a deep red, from the smaller epic burst so it does not read as a mythic.
        { RunOfferAuraRules.Remove, new Look { Burst = "BURST_EPIC", Tint = new Color(1.8f, 0.12f, 0.08f) } },
    };
    // The colour properties of the burst's materials that are recoloured with the texture.
    private static readonly string[] ColourProperties = { "_Color", "_TintColor", "_MainColor", "_GlowColor", "_RimColor", "_EmissionColor" };

    private const string HeroPowerAura = "heroPower";

    // The spell card's burst and summon (its spell table's own references), for an actor with none.
    private const string BorrowedBurst = "Card_Hand_Ability_Burst_Rare.prefab:4cdf3f32c8a704e048ea9ae5718287ab";
    private const string BorrowedSummon = "Card_Hand_Ability_SummonIn_Forge.prefab:21f360206323f49d4bf644fb102ffa19";

    private sealed class Entry { internal Actor Actor; internal Transform Root; internal Vector3 Size; }
    private sealed class Look { internal string Burst; internal Color? Tint; internal bool Always; }
    private sealed class Aura { internal Component Spell, Client; internal string Name; internal Color? Tint; }
    private sealed class Copy { internal Material Source, Made; }

    private static ManualLogSource log;
    private static bool broken;
    private static MethodInfo getSpell, loadedSpell, activateState, activeState;
    private static Type spellTypes;
    private static object birth, death, none, clientBurst, forgeSummon;
    // The options whose card is still coming in, by instance id.
    private static readonly Dictionary<int, Entry> entering = new Dictionary<int, Entry>();
    private static readonly Dictionary<int, Aura> live = new Dictionary<int, Aura>();
    private static readonly HashSet<int> fitted = new HashSet<int>();
    private static readonly Dictionary<string, Copy> tinted = new Dictionary<string, Copy>(StringComparer.Ordinal);
    private static readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);

    private static readonly FieldInfo ServerKey = AccessTools.Field(typeof(AdventureDungeonCrawlDisplay), "m_gameSaveDataServerKey");
    private static readonly FieldInfo BigCard = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_bigCardActor");

    // remix 8.43: when the visit last turned a page (NativeRunShop.Press, NativeRunClassicLab.Press); -1: never.
    private static float turnedAt = -1f;
    private static readonly HashSet<int> plain = new HashSet<int>();

    internal static void PageTurned() => turnedAt = Time.realtimeSinceStartup;

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            if (BigCard == null) throw new MissingFieldException("AdventureDungeonCrawlRewardOption.m_bigCardActor");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlRewardOption), "PlayIntro"), prefix: new HarmonyMethod(typeof(NativeRunOfferAuras), nameof(PlainIntro)));
            log.LogInfo("RUN_OFFER_AURA a turned visit page shows its cards at once (plain intro installed)");
        }
        catch (Exception error) { log.LogWarning("RUN_OFFER_AURA plain intro unavailable (turned pages keep the client's intro): " + error.Message); }
        if (!AurasOn) { log.LogInfo("RUN_OFFER_AURA off"); return; }
        try
        {
            if (ServerKey == null || BigCard == null) throw new MissingFieldException(ServerKey == null ? "AdventureDungeonCrawlDisplay.m_gameSaveDataServerKey" : "AdventureDungeonCrawlRewardOption.m_bigCardActor");
            // The spell enums live in an assembly the plugin does not reference: everything on Spell goes by reflection.
            getSpell = OneEnumArgument(typeof(Actor), "GetSpell");
            loadedSpell = OneEnumArgument(typeof(Actor), "GetSpellIfLoaded");
            activateState = OneEnumArgument(typeof(Spell), "ActivateState");
            activeState = typeof(Spell).GetMethod("GetActiveState", BindingFlags.Instance | BindingFlags.Public, null, Type.EmptyTypes, null)
                ?? throw new MissingMethodException("Spell", "GetActiveState");
            spellTypes = getSpell.GetParameters()[0].ParameterType;
            Type states = activateState.GetParameters()[0].ParameterType;
            birth = Enum.Parse(states, "BIRTH");
            death = Enum.Parse(states, "DEATH");
            none = Enum.Parse(states, "NONE");
            clientBurst = Enum.Parse(spellTypes, "BURST_RARE");
            forgeSummon = Enum.Parse(spellTypes, "SUMMON_IN_FORGE");
            foreach (Look look in Looks.Values) Enum.Parse(spellTypes, look.Burst);
            harmony.Patch(Method(typeof(AdventureDungeonCrawlRewardOption), "PlayIntro"), postfix: new HarmonyMethod(typeof(NativeRunOfferAuras), nameof(IntroPlayed)));
            harmony.Patch(Method(typeof(AdventureDungeonCrawlRewardOption), "PlayOutro"), postfix: new HarmonyMethod(typeof(NativeRunOfferAuras), nameof(OutroPlayed)));
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState"), postfix: new HarmonyMethod(typeof(NativeRunOfferAuras), nameof(MatStateSet)));
            log.LogInfo("RUN_OFFER_AURA hooks installed");
        }
        catch (Exception error)
        {
            broken = true;
            log.LogWarning("RUN_OFFER_AURA unavailable (no auras): " + error.Message);
        }
    }

    private static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

    private static MethodInfo OneEnumArgument(Type type, string name) =>
        type.GetMethods(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
            .FirstOrDefault(m => m.Name == name && m.GetParameters().Length == 1 && m.GetParameters()[0].ParameterType.IsEnum)
        ?? throw new MissingMethodException(type.Name, name);

    // ---- Hooks.

    // remix 8.43: a card of a visit page that a turn brought shows at once (RunOfferAuraRules.PlainIntro): the actor is shown and
    // the client's intro spells are skipped; IntroPlayed then adds no aura. Anything else: the client's own intro.
    private static bool PlainIntro(AdventureDungeonCrawlRewardOption __instance)
    {
        if (__instance == null) return true;
        try
        {
            plain.Remove(__instance.GetInstanceID());
            var data = __instance.GetOptionData();
            if (data.optionType != AdventureDungeonCrawlPlayMat.OptionType.TREASURE && data.optionType != AdventureDungeonCrawlPlayMat.OptionType.SHRINE_TREASURE) return true;
            float ago = turnedAt < 0f ? -1f : Time.realtimeSinceStartup - turnedAt;
            if (!RunOnScreen(out _, out RunState run) || !RunOfferAuraRules.PlainIntro(run.Offer?.Kind.ToString(), ago)) return true;
            if (!(BigCard.GetValue(__instance) is Actor actor) || actor == null) return true;
            actor.Show();
            plain.Add(__instance.GetInstanceID());
            Once("plain intro", "RUN_OFFER_AURA turned visit page: the cards show at once (no forge summon, no burst, no aura)");
            return false;
        }
        catch (Exception error)
        {
            if (Once("plain intro failed", null)) log?.LogWarning("RUN_OFFER_AURA plain intro failed, the client's intro plays: " + error.Message);
            return true;
        }
    }

    private static void IntroPlayed(AdventureDungeonCrawlRewardOption __instance)
    {
        if (broken || __instance == null || plain.Contains(__instance.GetInstanceID())) return;
        try { Show(__instance); }
        catch (Exception error) { TurnOff("not shown", error); }
        try { Enter(__instance); }
        catch (Exception error)
        {
            Entered(__instance.GetInstanceID());
            if (Once("enter", null)) log?.LogWarning("RUN_OFFER_AURA entrance failed, the card shows at once: " + error.Message);
        }
    }

    private static void OutroPlayed(AdventureDungeonCrawlRewardOption __instance)
    {
        if (__instance == null) return;
        Entered(__instance.GetInstanceID());
        if (broken) return;
        try { Stop(__instance.GetInstanceID()); }
        catch (Exception error) { TurnOff("not stopped", error); }
    }

    private static void MatStateSet(AdventureDungeonCrawlPlayMat __instance)
    {
        if (broken || live.Count == 0 || __instance == null) return;
        try { if (__instance.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) StopAll(); }
        catch (Exception error) { TurnOff("not stopped", error); }
    }

    // ---- Coming in.

    // True while the option's card is still hidden under its burst or growing.
    internal static bool Entering(AdventureDungeonCrawlRewardOption option) => option != null && entering.ContainsKey(option.GetInstanceID());

    // The client has just shown the card and started its spells. The card alone is hidden again (its spells, on a sibling of its root,
    // play on), and EntryRun brings it in.
    private static void Enter(AdventureDungeonCrawlRewardOption option)
    {
        int id = option.GetInstanceID();
        Entered(id);
        if (!option.gameObject.activeInHierarchy || !RunOnScreen(out _, out _)) return;
        if (!(BigCard.GetValue(option) is Actor actor) || actor == null || !actor.IsShown() || actor.GetRootObject() == null) return;
        Transform root = actor.GetRootObject().transform;
        var entry = new Entry { Actor = actor, Root = root, Size = root.localScale };
        entering[id] = entry;
        actor.Hide(true);
        option.StartCoroutine(EntryRun(id, entry));
    }

    private static System.Collections.IEnumerator EntryRun(int id, Entry entry)
    {
        float since = 0;
        while (since < RunOfferAuraRules.CoverSeconds + RunOfferAuraRules.GrowSeconds && entering.TryGetValue(id, out Entry now) && now == entry
            && entry.Actor != null && entry.Root != null)
        {
            float size = RunOfferAuraRules.EntrySize(since);
            if (size > 0f)
            {
                entry.Root.localScale = entry.Size * size;
                if (!entry.Actor.IsShown()) entry.Actor.Show(true);
            }
            yield return null;
            // A slow frame (the spells load on their first use) does not jump over the entrance.
            since += Mathf.Min(Time.deltaTime, 0.05f);
        }
        if (entering.TryGetValue(id, out Entry last) && last == entry) Entered(id);
    }

    // The option's card is in: shown, at its own size.
    private static void Entered(int id)
    {
        if (!entering.TryGetValue(id, out Entry entry)) return;
        entering.Remove(id);
        if (entry.Root != null) entry.Root.localScale = entry.Size;
        if (entry.Actor != null && !entry.Actor.IsShown()) entry.Actor.Show(true);
    }

    private static readonly MethodInfo GetSpellByPrefab = AccessTools.Method(typeof(SpellManager), "GetSpell", new[] { typeof(string) });
    private static readonly MethodInfo SpellLoaded = AccessTools.Method(typeof(Spell), "OnLoad", Type.EmptyTypes);

    // A spell the actor does not have, from another kind of card, put where the client puts an actor's own (Actor.LoadSpell).
    private static Component Borrow(Actor actor, string prefab)
    {
        SpellManager spells = SpellManager.Get();
        var spell = spells == null ? null : GetSpellByPrefab.Invoke(spells, new object[] { prefab }) as Component;
        if (spell == null) return null;
        spell.transform.SetParent(actor.transform, false);
        ProfileFormKit.SetLayer(spell.gameObject, actor.gameObject.layer);
        SpellLoaded.Invoke(spell, null);
        return spell;
    }

    // ---- Showing and stopping.

    private static void Show(AdventureDungeonCrawlRewardOption option)
    {
        int id = option.GetInstanceID();
        Stop(id);
        string name = AuraFor(option, out string card);
        if (name == null || !Looks.TryGetValue(name, out Look look)) return;
        var actor = BigCard.GetValue(option) as Actor;
        if (actor == null) return;
        Component client = SpellOf(loadedSpell, actor, clientBurst);
        Component spell = SpellOf(getSpell, actor, Enum.Parse(spellTypes, look.Burst));
        if (spell == null && name == HeroPowerAura)
        {
            spell = Borrow(actor, BorrowedBurst);
            if (SpellOf(getSpell, actor, forgeSummon) == null && Borrow(actor, BorrowedSummon) is Component summon) activateState.Invoke(summon, new[] { birth });
            Once("borrowed", "RUN_OFFER_AURA a hero power's actor has no " + look.Burst + ": the spell card's " + (spell == null ? "did not load" : "is used"));
        }
        if (spell == null)
        {
            Once("none " + look.Burst, "RUN_OFFER_AURA the card's actor has no " + look.Burst + ": no " + name + " aura");
            return;
        }
        if (fitted.Add(spell.GetInstanceID()))
        {
            if (AuraScale != 1f) spell.transform.localScale *= AuraScale;
            if (AuraOffset != Vector3.zero) spell.transform.localPosition += AuraOffset;
        }
        if (look.Tint != null) Recolour(spell, name, look.Tint.Value);
        bool other = spell != client;
        if (other || look.Always) activateState.Invoke(spell, new[] { birth });
        if (other && MuteClientBurst && client != null) Mute(client);
        var aura = new Aura { Spell = spell, Client = other && MuteClientBurst ? client : null, Name = name, Tint = look.Tint };
        live[id] = aura;
        option.StartCoroutine(Follow(id, aura));
        if (Once("look " + name, null)) LogLook(spell, name, actor);
        log?.LogInfo("RUN_OFFER_AURA " + name + (name == HeroPowerAura ? " blue" : "") + " behind option " + (option.GetOptionData().index + 1) + " (" + (card ?? "?") + ", " + look.Burst + ")");
    }

    // The aura behind one option ends now (a chosen hero power has no outro of its own to end it).
    internal static void StopFor(AdventureDungeonCrawlRewardOption option)
    {
        if (broken || option == null) return;
        try { Stop(option.GetInstanceID()); }
        catch (Exception error) { TurnOff("not stopped", error); }
    }

    // The option's aura by the run's offer: RunOfferAuraRules on the tiers of the affixes its cards rolled. Null off the run
    // screen, for loot bundles and for an option the offer does not know.
    private static string AuraFor(AdventureDungeonCrawlRewardOption option, out string card)
    {
        card = null;
        var data = option.GetOptionData();
        if (data.optionType != AdventureDungeonCrawlPlayMat.OptionType.TREASURE && data.optionType != AdventureDungeonCrawlPlayMat.OptionType.SHRINE_TREASURE) return null;
        if (!RunOnScreen(out RunDefinition definition, out RunState run) || run.Offer == null || run.Offer.Options.Count == 0) return null;
        if (data.options != null && data.options.Count > 0) card = GameUtils.TranslateDbIdToCardId((int)data.options[0]);
        RunOffer offer = run.Offer;
        if (offer.Kind == RunRewardKind.HeroPower || offer.Kind == RunRewardKind.Training) return HeroPowerAura;
        int index = RunOfferAuraRules.OptionIndex(offer.Options.Select(o => (IList<string>)o.Cards).ToList(), data.index, card);
        if (index < 0) return null;
        RunOption chosen = offer.Options[index];
        // remix 8.44: a relic offer shows each relic's run rarity (white, blue, purple, gold), every rarity.
        string relic = RunOfferAuraRules.RelicAura(offer.Kind.ToString(), chosen.Cards.Select(definition.Relics.RarityOf));
        if (relic != null) return relic;
        // By the card's own rarity, as the Arena draft does, not by its affix's tier (the user: a legendary showed blue).
        var tiers = chosen.Cards.Select(id => RunOfferAuraRules.RarityTier((int)(DefLoader.Get()?.GetEntityDef(id)?.GetRarity() ?? TAG_RARITY.INVALID))).ToList();
        return RunOfferAuraRules.AuraOf(offer.Kind.ToString(), tiers, ShownTiers);
    }

    // The run whose screen is on (NativeRunCopyMarks reads it too).
    internal static bool RunOnScreen(out RunDefinition definition, out RunState run)
    {
        definition = null;
        run = null;
        if (AdventureDungeonCrawlDisplay.Get() == null || !NativeRunModes.OwnsKey((GameSaveKeyId)ServerKey.GetValue(null))) return false;
        definition = NativeRunModes.Current;
        run = NativeRunModes.RunOf(definition);
        return run != null && run.Status == RunStatus.Active;
    }

    private static Component SpellOf(MethodInfo method, Actor actor, object type) => method.Invoke(actor, new[] { type }) as Component;

    // For a while after the intro: parts the burst makes later are recoloured too, and the client's burst stays muted.
    private static System.Collections.IEnumerator Follow(int id, Aura aura)
    {
        float waited = 0;
        while (waited < FollowSeconds && !broken && live.TryGetValue(id, out Aura shown) && shown == aura && aura.Spell != null)
        {
            yield return null;
            waited += Time.deltaTime;
            try
            {
                if (aura.Tint != null) Recolour(aura.Spell, aura.Name, aura.Tint.Value);
                if (aura.Client != null) Mute(aura.Client);
            }
            catch (Exception error) { TurnOff("not followed", error); yield break; }
        }
    }

    private static void Stop(int id)
    {
        if (!live.TryGetValue(id, out Aura aura)) return;
        live.Remove(id);
        if (aura.Spell == null || aura.Spell == aura.Client) return;
        object state = activeState.Invoke(aura.Spell, null);
        if (!Equals(state, none) && !Equals(state, death)) activateState.Invoke(aura.Spell, new[] { death });
    }

    private static void StopAll()
    {
        foreach (int id in live.Keys.ToList()) Stop(id);
    }

    private static void TurnOff(string what, Exception error)
    {
        broken = true;
        log?.LogWarning("RUN_OFFER_AURA " + what + ", auras off for this session: " + error);
        try { StopAll(); } catch (Exception) { live.Clear(); }
    }

    // True the first time `key` is seen; logs `text` then (when given).
    private static bool Once(string key, string text)
    {
        if (!said.Add(key)) return false;
        if (text != null) log?.LogInfo(text);
        return true;
    }

    // ---- Looks.

    private static void Mute(Component spell)
    {
        foreach (Renderer renderer in spell.GetComponentsInChildren<Renderer>(true))
            if (renderer != null && renderer.enabled) renderer.enabled = false;
    }

    private static string Suffix(string name) => " (SoloStone aura " + name + ")";

    // Every material of the spell's renderers becomes a recoloured copy (made once per material and aura).
    private static void Recolour(Component spell, string name, Color tint)
    {
        string suffix = Suffix(name);
        foreach (Renderer renderer in spell.GetComponentsInChildren<Renderer>(true))
        {
            if (renderer == null) continue;
            Material[] materials = renderer.sharedMaterials;
            bool changed = false;
            for (int i = 0; i < materials.Length; i++)
            {
                Material material = materials[i];
                if (material == null || material.name.EndsWith(suffix, StringComparison.Ordinal)) continue;
                materials[i] = Tinted(material, name, suffix, tint);
                changed = true;
            }
            if (changed) renderer.sharedMaterials = materials;
        }
    }

    private static Material Tinted(Material source, string name, string suffix, Color tint)
    {
        foreach (string gone in tinted.Where(p => p.Value.Source == null || p.Value.Made == null).Select(p => p.Key).ToList())
        {
            if (tinted[gone].Made != null) UnityEngine.Object.Destroy(tinted[gone].Made);
            tinted.Remove(gone);
        }
        string key = source.GetInstanceID() + "|" + name;
        if (tinted.TryGetValue(key, out Copy known)) return known.Made;
        var made = new Material(source) { name = source.name + suffix };
        if (source.mainTexture != null) made.mainTexture = NativeButtonTint.Recolored(source.mainTexture, "RunAura " + name, tint);
        foreach (string property in ColourProperties)
            if (made.HasProperty(property)) made.SetColor(property, Shift(made.GetColor(property), tint));
        tinted[key] = new Copy { Source = source, Made = made };
        return made;
    }

    // A colour's luminance times the tint, its alpha kept.
    private static Color Shift(Color colour, Color tint)
    {
        float luminance = 0.3f * colour.r + 0.59f * colour.g + 0.11f * colour.b;
        return new Color(luminance * tint.r, luminance * tint.g, luminance * tint.b, colour.a);
    }

    private static string Size(Bounds box) => box.size.x.ToString("F2") + "x" + box.size.y.ToString("F2") + "x" + box.size.z.ToString("F2");

    // The first time each aura shows: what the client's burst is made of (for tuning the tints live).
    private static void LogLook(Component spell, string name, Actor actor)
    {
        var parts = spell.GetComponentsInChildren<Renderer>(true).Where(r => r != null)
            .Select(r => r.name + "=" + string.Join("+", r.sharedMaterials.Where(m => m != null).Select(m => m.shader.name).ToArray()));
        log?.LogInfo("RUN_OFFER_AURA " + name + " look: " + spell.name + " [" + string.Join(", ", parts.ToArray()) + "]");
        Renderer glow = spell.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r != null && r.name == "FX_EdgeGlow");
        Collider card = actor.GetCollider();
        if (glow != null && card != null) log?.LogInfo("RUN_OFFER_AURA " + name + " size: glow " + Size(glow.bounds) + ", card " + Size(card.bounds));
    }
}
