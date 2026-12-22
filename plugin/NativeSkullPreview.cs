#if ENGINE_SOURCE
using System;
using System.Collections.Generic;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using EngineCharacter = SabberStoneCore.Model.Entities.ICharacter;
using EngineCharacterBase = SabberStoneCore.Model.Entities.Character;
using EngineMinion = SabberStoneCore.Model.Entities.Minion;

// remix 8.39: skulls were missing on some hovered attacks (SkullPreviewRules says why). InputManager.ShowSkull(attacker,
// defender, defender's card) runs for both directions of a hovered attack and asks the defender two questions from its
// real-time tags: Entity.CanBeDamagedRealTime and Entity.WouldAnAttackZeroHealth. In a SoloStone match, while ShowSkull runs
// for a pair the engine knows, the defender answers both from the engine's mark (SkullPreviewRules.For), so the client draws
// its own skull or poisonous splat exactly when the engine says the hit kills. Outside one the client's tags decide, as before.
// A disagreement with the client's tags is logged once per attacker, defender and turn (SKULL_DRIFT): the line names the tag.
internal static class NativeSkullPreview
{
    private sealed class Preview
    {
        internal Entity Defender;
        internal SkullPreviewRules.Mark Mark;
        internal bool Poisonous, Minion, ClientCanBeDamaged = true, ClientZero, Probing;
        internal int Attack;
        internal string Key, Detail;
    }

    private static ManualLogSource log;
    private static MethodInfo poisonousPreview;
    private static Preview current;
    private static readonly HashSet<string> drifts = new HashSet<string>();

    internal static void Initialize(Harmony harmony, ManualLogSource logger)
    {
        log = logger;
        try
        {
            poisonousPreview = Method(typeof(InputManager), "EntityIsPoisonousForSkullPreview", typeof(bool), typeof(Entity));
            var showSkull = Method(typeof(InputManager), "ShowSkull", typeof(void), typeof(Entity), typeof(Entity), typeof(Card));
            var canBeDamaged = Method(typeof(Entity), "CanBeDamagedRealTime", typeof(bool));
            var wouldZero = Method(typeof(Entity), "WouldAnAttackZeroHealth", typeof(bool), typeof(int));
            harmony.Patch(canBeDamaged, postfix: new HarmonyMethod(typeof(NativeSkullPreview), nameof(AfterCanBeDamaged)));
            harmony.Patch(wouldZero, postfix: new HarmonyMethod(typeof(NativeSkullPreview), nameof(AfterWouldZero)));
            harmony.Patch(showSkull, prefix: new HarmonyMethod(typeof(NativeSkullPreview), nameof(BeforeShowSkull)),
                finalizer: new HarmonyMethod(typeof(NativeSkullPreview), nameof(AfterShowSkull)));
        }
        catch (Exception error) { log?.LogWarning("SKULL_PREVIEW_INSTALL_FAILED " + error.Message); }
    }

    private static MethodInfo Method(Type type, string name, Type result, params Type[] args)
    {
        var method = AccessTools.DeclaredMethod(type, name, args);
        return method?.ReturnType == result ? method : throw new MissingMethodException(type.Name, name);
    }

    private static void BeforeShowSkull(InputManager __instance, Entity entity1, Entity entity2)
    {
        current = null;
        try
        {
            var game = ClientBridge.LiveMatch?.Game;
            if (game == null || entity1 == null || entity2 == null) return;
            if (!game.IdEntityDic.TryGetValue(entity1.GetEntityId(), out var first) || !(first is EngineCharacter attacker)
                || !game.IdEntityDic.TryGetValue(entity2.GetEntityId(), out var second) || !(second is EngineCharacter defender))
                return;
            bool poisonous = (bool)poisonousPreview.Invoke(__instance, new object[] { entity1 });
            bool minion = entity2.IsMinion();
            var mark = SkullPreviewRules.For(SabberStoneCore.Actions.CombatRules.PreviewAttackDamage(attacker, defender),
                SabberStoneCore.Actions.CombatRules.PreviewLethalDamage(defender), poisonous, minion && defender is EngineMinion);
            // The attacker the targeting arrow comes from, Immune while attacking: the client keeps it unmarked, so does this.
            var reticle = TargetReticleManager.Get();
            if (entity2.GetRealTimeIsImmuneWhileAttacking() && reticle != null && reticle.ArrowSourceEntityID == entity2.GetEntityId())
                mark = SkullPreviewRules.Mark.None;
            current = new Preview
            {
                Defender = entity2, Mark = mark, Poisonous = poisonous, Minion = minion, Attack = entity1.GetRealTimeAttack(),
                Key = game.Turn + ":" + attacker.Id + ":" + defender.Id,
                Detail = " match=" + ClientBridge.DiagnosticMatchId + " turn=" + game.Turn + " attacker=" + attacker.Card.Id + "#" + attacker.Id
                    + " defender=" + defender.Card.Id + "#" + defender.Id + " atk=" + attacker.AttackDamage + "/" + entity1.GetRealTimeAttack()
                    + " hp=" + defender.Health + " immune=" + (defender.IsImmune ? 1 : 0) + "/" + (entity2.GetRealTimeIsImmune() ? 1 : 0)
                    + " shield=" + ((defender as EngineCharacterBase)?.HasDivineShield == true ? 1 : 0) + "/" + (entity2.GetRealTimeDivineShield() ? 1 : 0)
            };
        }
        catch (Exception error)
        {
            current = null;
            log?.LogWarning("SKULL_PREVIEW_FAILED " + error.Message);
        }
    }

    private static void AfterCanBeDamaged(Entity __instance, ref bool __result)
    {
        var preview = current;
        if (preview == null || !ReferenceEquals(preview.Defender, __instance)) return;
        preview.ClientCanBeDamaged = __result;
        // No mark: the client stops here, so ask its own health check now for the drift line (Heavily Armored left out).
        if (__result && preview.Mark == SkullPreviewRules.Mark.None)
        {
            preview.Probing = true;
            try { preview.ClientZero = __instance.WouldAnAttackZeroHealth(preview.Attack); }
            finally { preview.Probing = false; }
        }
        __result = preview.Mark != SkullPreviewRules.Mark.None;
    }

    private static void AfterWouldZero(Entity __instance, ref bool __result)
    {
        var preview = current;
        if (preview == null || preview.Probing || !ReferenceEquals(preview.Defender, __instance)) return;
        preview.ClientZero = __result;
        __result = preview.Mark != SkullPreviewRules.Mark.None;
    }

    private static Exception AfterShowSkull(Exception __exception)
    {
        var preview = current;
        current = null;
        if (preview == null) return __exception;
        try
        {
            // WouldAnAttackZeroHealth runs only when the defender can be damaged: before that the client's mark is None anyway.
            var client = SkullPreviewRules.Client(preview.ClientCanBeDamaged, preview.ClientZero, preview.Poisonous, preview.Minion);
            // remix 9.2: a skull still goes missing with no drift, so each pair the player points at leaves one line: no line for a
            // kill means the client never asked; a line with a mark means it asked and the drawing did not show.
            if (preview.Mark != SkullPreviewRules.Mark.None && drifts.Add("show:" + preview.Key))
                log?.LogInfo("SKULL_SHOW mark=" + preview.Mark + preview.Detail);
            if (client != preview.Mark && drifts.Add(preview.Key))
                log?.LogInfo("SKULL_DRIFT engine=" + preview.Mark + " client=" + client + preview.Detail);
        }
        catch (Exception error) { log?.LogWarning("SKULL_PREVIEW_FAILED " + error.Message); }
        return __exception;
    }
}
#endif
