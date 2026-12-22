using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

// remix 8.16 (the user: "más que nada que sea un aura, la 2da y la tercera tienen que ser diferentes"): an offered card that
// would be another copy of a card the deck holds glows on its edge, from the card's own highlight (the glow the client draws
// around a playable card in hand: Actor.SetActorState, HighlightState). RunEngine.CopyMark says which mark (RunCopyMarks):
// the 2nd copy a soft green glow, the 3rd a deep green one, the copy that makes a triple merge the brightest green (8.19: gold
// read as the legendary aura). The rarity burst behind
// the card (NativeRunOfferAuras) stays: this one is on the card's outline.
//
// - Every screen that offers a card for the deck draws it in the same slot (AdventureDungeonCrawlRewardOption, one card
//   actor per option): card picks, drafts, loot picks, the shop, the lab and the events. A loot crate has no card of its own.
// - The colour: the highlight state's material is swapped for a recoloured copy (its colours' luminance times the tint, as
//   NativeRunOfferAuras recolours) while the client copies it into the card's highlight (HighlightState.ChangeState), then put
//   back, so the actor's own states are untouched.
// - For a while after the intro the glow is put back if something else changed the card's state.
// - Fails soft: a step that throws logs once and turns the marks off for the session.
// Tweak here.
internal static class NativeRunCopyMarks
{
    private static readonly bool MarksOn = true;
    private const float FollowSeconds = 2.5f;
    // Each mark: the highlight states it starts from, first one the card has, and the colour it is recoloured to (luminance
    // times this; components above 1 brighten).
    private static readonly Dictionary<string, Look> Looks = new Dictionary<string, Look>(StringComparer.Ordinal) {
        // remix 8.19 (the user: the golden glow looked like the legendary aura, "ponerlas verde"): every copy mark is green, told
        // apart by strength. The 2nd copy: a soft mint green.
        { RunCopyMarks.Second, new Look { States = new[] { ActorStateType.CARD_PLAYABLE, ActorStateType.CARD_MOUSE_OVER, ActorStateType.CARD_SELECTED },
            Tint = new Color(0.75f, 1.45f, 0.85f) } },
        // The 3rd copy: a deep, saturated green.
        { RunCopyMarks.Third, new Look { States = new[] { ActorStateType.CARD_PLAYABLE, ActorStateType.CARD_COMBO, ActorStateType.CARD_MOUSE_OVER },
            Tint = new Color(0.35f, 2.0f, 0.35f) } },
        // The copy that makes the golden card: the same green, brightest.
        { RunCopyMarks.Triple, new Look { States = new[] { ActorStateType.CARD_PLAYABLE, ActorStateType.CARD_COMBO, ActorStateType.CARD_MOUSE_OVER },
            Tint = new Color(0.5f, 2.9f, 0.55f) } },
    };
    private static readonly string[] ColourProperties = { "_Color", "_TintColor", "_MainColor", "_GlowColor", "_RimColor", "_EmissionColor" };

    private sealed class Look { internal ActorStateType[] States; internal Color Tint; }
    private sealed class Mark { internal Actor Actor; internal ActorStateType State; internal string Name; internal Color Tint; }
    private sealed class Copy { internal Material Source, Made; }

    private static ManualLogSource log;
    private static bool broken;
    private static readonly Dictionary<int, Mark> live = new Dictionary<int, Mark>();
    private static readonly Dictionary<string, Copy> tinted = new Dictionary<string, Copy>(StringComparer.Ordinal);
    private static readonly HashSet<string> said = new HashSet<string>(StringComparer.Ordinal);

    private static readonly FieldInfo BigCard = AccessTools.Field(typeof(AdventureDungeonCrawlRewardOption), "m_bigCardActor");
    private static readonly FieldInfo States = AccessTools.Field(typeof(HighlightState), "m_HighlightStates");
    private static readonly FieldInfo CurrentState = AccessTools.Field(typeof(HighlightState), "m_CurrentState");

    internal static void Install(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        if (!MarksOn) { log.LogInfo("RUN_COPY_MARK off"); return; }
        try
        {
            if (BigCard == null || States == null || CurrentState == null)
                throw new MissingFieldException(BigCard == null ? "AdventureDungeonCrawlRewardOption.m_bigCardActor" : "HighlightState.m_HighlightStates/m_CurrentState");
            harmony.Patch(Method(typeof(AdventureDungeonCrawlRewardOption), "PlayIntro"), postfix: new HarmonyMethod(typeof(NativeRunCopyMarks), nameof(IntroPlayed)));
            harmony.Patch(Method(typeof(AdventureDungeonCrawlRewardOption), "PlayOutro"), postfix: new HarmonyMethod(typeof(NativeRunCopyMarks), nameof(OutroPlayed)));
            harmony.Patch(Method(typeof(AdventureDungeonCrawlPlayMat), "SetPlayMatState"), postfix: new HarmonyMethod(typeof(NativeRunCopyMarks), nameof(MatStateSet)));
            log.LogInfo("RUN_COPY_MARK hooks installed");
        }
        catch (Exception error)
        {
            broken = true;
            log.LogWarning("RUN_COPY_MARK unavailable (no copy marks): " + error.Message);
        }
    }

    private static MethodInfo Method(Type type, string name) => AccessTools.Method(type, name) ?? throw new MissingMethodException(type.Name, name);

    // ---- Hooks.

    private static void IntroPlayed(AdventureDungeonCrawlRewardOption __instance)
    {
        if (broken || __instance == null) return;
        try { Show(__instance); }
        catch (Exception error) { TurnOff("not shown", error); }
    }

    private static void OutroPlayed(AdventureDungeonCrawlRewardOption __instance)
    {
        if (broken || __instance == null) return;
        try { Stop(__instance.GetInstanceID()); }
        catch (Exception error) { TurnOff("not stopped", error); }
    }

    private static void MatStateSet(AdventureDungeonCrawlPlayMat __instance)
    {
        if (broken || live.Count == 0 || __instance == null) return;
        try { if (__instance.GetPlayMatState() != AdventureDungeonCrawlPlayMat.PlayMatState.SHOWING_OPTIONS) StopAll(); }
        catch (Exception error) { TurnOff("not stopped", error); }
    }

    // ---- Showing and stopping.

    private static void Show(AdventureDungeonCrawlRewardOption option)
    {
        int id = option.GetInstanceID();
        Stop(id);
        string name = MarkFor(option, out string card, out int index);
        if (name == null || !Looks.TryGetValue(name, out Look look)) return;
        var actor = BigCard.GetValue(option) as Actor;
        if (actor == null) return;
        HighlightState[] highlights = actor.GetComponentsInChildren<HighlightState>(true);
        ActorStateType? state = look.States.Cast<ActorStateType?>().FirstOrDefault(s => highlights.Any(h => Entry(h, s.Value) != null));
        if (state == null)
        {
            Once("none " + name, "RUN_COPY_MARK the card's actor has no highlight for " + string.Join("/", look.States.Select(s => s.ToString()).ToArray()) + ": no " + name + " glow");
            return;
        }
        var mark = new Mark { Actor = actor, State = state.Value, Name = name, Tint = look.Tint };
        Glow(mark, highlights);
        live[id] = mark;
        option.StartCoroutine(Follow(id, mark));
        log?.LogInfo("RUN_COPY_MARK " + name + " (copy " + CopyNumber(name, card) + ") on option " + (index + 1) + " (" + (card ?? "?") + ", " + state.Value + ")");
    }

    // The option's mark by the run's offer (RunEngine.CopyMark). Null off the run screen, for a loot crate and for an option
    // the offer does not know.
    private static string MarkFor(AdventureDungeonCrawlRewardOption option, out string card, out int index)
    {
        card = null;
        index = -1;
        var data = option.GetOptionData();
        if (data.optionType != AdventureDungeonCrawlPlayMat.OptionType.TREASURE && data.optionType != AdventureDungeonCrawlPlayMat.OptionType.SHRINE_TREASURE) return null;
        if (!NativeRunOfferAuras.RunOnScreen(out _, out RunState run) || run.Offer == null || run.Offer.Options.Count == 0) return null;
        // Not the same RunState object as `run`: the profile builds a new one on every RunOf (the reference check that stood here
        // was never true, so no copy glow ever showed). The engine is what is needed.
        var current = NativeRunShop.Actions?.Current?.Invoke();
        if (current == null || current.Item1 == null) return null;
        if (data.options != null && data.options.Count > 0) card = GameUtils.TranslateDbIdToCardId((int)data.options[0]);
        index = RunOfferAuraRules.OptionIndex(run.Offer.Options.Select(o => (IList<string>)o.Cards).ToList(), data.index, card);
        return index < 0 ? null : current.Item1.CopyMark(run, index);
    }

    // For the log: the copy the offered card would be (the deck's copies of it plus one).
    private static string CopyNumber(string name, string card)
    {
        try
        {
            if (card == null || !NativeRunOfferAuras.RunOnScreen(out _, out RunState run)) return "?";
            return (RunCopies.Of(run, card).Count + 1) + (name == RunCopyMarks.Triple ? ", makes the golden copy" : "");
        }
        catch (Exception) { return "?"; }
    }

    private static HighlightRenderState Entry(HighlightState highlight, ActorStateType state) =>
        highlight == null ? null : (States.GetValue(highlight) as List<HighlightRenderState>)?.FirstOrDefault(e => e != null && e.m_StateType == state && e.m_Material != null);

    // The card's highlight in the mark's state, from recoloured copies of the state's materials, which go back once the
    // client has copied them in.
    private static void Glow(Mark mark, HighlightState[] highlights)
    {
        var swapped = new List<KeyValuePair<HighlightRenderState, Material>>();
        try
        {
            foreach (HighlightState highlight in highlights)
            {
                HighlightRenderState entry = Entry(highlight, mark.State);
                if (entry == null) continue;
                if (Once("look " + mark.Name, null)) LogLook(entry.m_Material, mark.Name);
                swapped.Add(new KeyValuePair<HighlightRenderState, Material>(entry, entry.m_Material));
                entry.m_Material = Tinted(entry.m_Material, mark.Name, mark.Tint);
            }
            mark.Actor.SetActorState(mark.State);
        }
        finally
        {
            foreach (var pair in swapped) pair.Key.m_Material = pair.Value;
        }
    }

    // For a while after the intro: the glow comes back if the card's state changed under it.
    private static System.Collections.IEnumerator Follow(int id, Mark mark)
    {
        float waited = 0;
        while (waited < FollowSeconds && !broken && live.TryGetValue(id, out Mark shown) && shown == mark && mark.Actor != null)
        {
            yield return null;
            waited += Time.deltaTime;
            try
            {
                HighlightState[] highlights = mark.Actor.GetComponentsInChildren<HighlightState>(true);
                if (highlights.Any(h => Entry(h, mark.State) != null && !Equals(CurrentState.GetValue(h), mark.State))) Glow(mark, highlights);
            }
            catch (Exception error) { TurnOff("not followed", error); yield break; }
        }
    }

    private static void Stop(int id)
    {
        if (!live.TryGetValue(id, out Mark mark)) return;
        live.Remove(id);
        if (mark.Actor != null && mark.Actor.GetActorStateType() == mark.State) mark.Actor.SetActorState(ActorStateType.CARD_IDLE);
    }

    private static void StopAll()
    {
        foreach (int id in live.Keys.ToList()) Stop(id);
    }

    private static void TurnOff(string what, Exception error)
    {
        broken = true;
        log?.LogWarning("RUN_COPY_MARK " + what + ", copy marks off for this session: " + error);
        try { StopAll(); } catch (Exception) { live.Clear(); }
    }

    private static bool Once(string key, string text)
    {
        if (!said.Add(key)) return false;
        if (text != null) log?.LogInfo(text);
        return true;
    }

    // ---- Looks.

    private static Material Tinted(Material source, string name, Color tint)
    {
        foreach (string gone in tinted.Where(p => p.Value.Source == null || p.Value.Made == null).Select(p => p.Key).ToList())
        {
            if (tinted[gone].Made != null) UnityEngine.Object.Destroy(tinted[gone].Made);
            tinted.Remove(gone);
        }
        string key = source.GetInstanceID() + "|" + name;
        if (tinted.TryGetValue(key, out Copy known)) return known.Made;
        var made = new Material(source) { name = source.name + " (SoloStone copy mark " + name + ")" };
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

    // The first time each mark shows: the highlight material it recolours (for tuning the tints live).
    private static void LogLook(Material material, string name)
    {
        var colours = ColourProperties.Where(p => material.HasProperty(p)).Select(p => p + "=" + material.GetColor(p));
        log?.LogInfo("RUN_COPY_MARK " + name + " look: " + material.name + " [" + material.shader.name + "; " + string.Join(", ", colours.ToArray()) + "]");
    }
}
