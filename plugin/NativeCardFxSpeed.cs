using System;
using BepInEx.Configuration;
using BepInEx.Logging;
using UnityEngine;

// remix 8.39: the listed slow cards (CardFxSpeedRules.SlowCards) play their effects faster. Each frame, in a match the plugin
// plays, it reads the client's current power task list, finds the nearest PLAY, POWER or TRIGGER block around it whose source
// card is listed, and runs Unity's time scale at that card's speed until the block ends. It holds normal time while a card
// preview (the big card) is on screen or the game is over, never takes a scale other than 1 (paused, slowed), lets go
// without writing when the client changes the scale itself, and gives the scale back when the block ends, when a block runs
// longer than CardFxSpeedRules.MaxFastSeconds, on any error, when the match ends and when the plugin closes. Each card block
// of 2 s or more is logged (CARD_FX_TIME) to measure the list. Off with [Remix] FastCardEffects = false.
internal static class NativeCardFxSpeed
{
    private static ManualLogSource log;
    private static ConfigEntry<bool> option, longOption;
    private static readonly CardFxSpeed speed = new CardFxSpeed();
    private static readonly CardFxTimer timer = new CardFxTimer();
    private static bool warned;
    private static string fastLogged;

    private static bool On => option == null ? CardFxSpeedRules.DefaultOn : option.Value;
    private static bool LongOn => longOption != null && longOption.Value;

    internal static void Initialize(ManualLogSource logger, ConfigFile config)
    {
        log = logger;
        option = config.Bind("Remix", "FastCardEffects", CardFxSpeedRules.DefaultOn,
            "remix 8.39: a short list of cards with long effects (Tame Pet and a few boss cards) play their effects faster. Every other card, attack and screen keeps its normal speed. false: every card at normal speed.");
        // remix 9.22 (the user: "apagalo por ahora pero dejalo ahí", maybe a faster-play option later): off by default, because it
        // raises the whole game's time scale, so everything on screen speeds up with the card.
        longOption = config.Bind("Remix", "FastLongCardEffects", false,
            "remix 9.21: any card effect still playing after 3 s plays twice as fast, three times past 8 s. The whole game speeds up with it while it plays. false: only the short list above.");
        log.LogInfo("CARD_FX_SPEED " + (On ? "on" : "off") + " long=" + (LongOn ? "on" : "off") + " cards=" + CardFxSpeedRules.Describe());
    }

    internal static void Tick()
    {
        float? write;
        try { write = Step(); }
        catch (Exception error)
        {
            write = speed.Restore();
            if (!warned) { warned = true; log?.LogWarning("CARD_FX_SPEED error, normal speed: " + error); }
        }
        Write(write);
    }

    // The plugin closes or the match is torn down: normal time.
    internal static void Restore()
    {
        try { Write(speed.Restore()); } catch (Exception) { }
    }

    private static float? Step()
    {
        double now = Time.realtimeSinceStartup;
        var front = ClientBridge.OwnsLiveMatch ? GameState.Get() : null;
        var current = front?.GetPowerProcessor()?.GetCurrentTaskList();
        string listed = null, top = null, topLine = null;
        PowerTaskList topScope = null;
        float factor = 1f;
        // Walks out from the running task list; the outermost listed block and the outermost card block win, so a block's
        // key stays the same while its nested triggers come and go.
        if (current != null)
        {
            var start = current.GetSubSpellOrigin() ?? current;
            int depth = 0;
            for (var scope = start.GetOrigin() ?? start; scope != null && depth < 32; scope = scope.GetParent(), depth++)
            {
                var kind = scope.GetBlockType();
                if (kind != PegasusGame.HistoryBlock.Type.PLAY && kind != PegasusGame.HistoryBlock.Type.POWER
                    && kind != PegasusGame.HistoryBlock.Type.TRIGGER) continue;
                var source = scope.GetSourceEntity(false);
                string card = source?.GetCardId();
                if (string.IsNullOrEmpty(card)) continue;
                string key = scope.GetId() + ":" + card;
                float speedUp = CardFxSpeedRules.Factor(card);
                if (speedUp > 1f) { listed = key; factor = speedUp; }
                top = key; topScope = scope;
            }
        }
        if (top != null && !timer.Running(top))
        {
            var source = topScope.GetSourceEntity(false);
            topLine = "CARD_FX_TIME card=" + source?.GetCardId() + " block=" + topScope.GetBlockType()
                + " side=" + (source?.IsControlledByOpposingSidePlayer() == true ? "opposing" : "friendly");
        }
        string done = timer.Observe(top, topLine == null ? null : topLine + " fast=" + (listed != null && On ? 1 : 0), now);
        if (done != null) log?.LogInfo(done);
        // remix 9.21: a choice on screen (Discover, Choose One) holds normal time too.
        bool hold = front == null || front.IsGameOver() || HistoryManager.Get()?.IsShowingBigCard() == true
            || ChoiceCardMgr.Get()?.IsShown() == true;
        // remix 9.21: any card block still playing after CardFxSpeedRules.LongBlockSeconds plays faster (LongFactor).
        float slow = LongOn ? CardFxSpeedRules.LongFactor(timer.Elapsed(top, now)) : 1f;
        double max = CardFxSpeedRules.MaxFastSeconds;
        if (slow > factor) { listed = top; factor = slow; max = CardFxSpeedRules.LongMaxSeconds; }
        float? write = speed.Step(On, listed, factor, hold, Time.timeScale, now, max);
        if (write.HasValue && speed.Owned && listed != fastLogged) { fastLogged = listed; log?.LogInfo("CARD_FX_FAST block=" + listed + " speed=" + factor); }
        if (speed.Expired(listed) && fastLogged == listed) { fastLogged = null; log?.LogWarning("CARD_FX_SPEED block=" + listed + " ran past " + CardFxSpeedRules.MaxFastSeconds + " s, normal speed"); }
        return write;
    }

    private static void Write(float? scale)
    {
        if (scale.HasValue) Time.timeScale = scale.Value;
    }
}
