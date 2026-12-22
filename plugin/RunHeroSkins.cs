using System;
using System.Collections.Generic;
using System.Linq;

// Remix: a random hero skin per run (RunDefinition "randomHeroSkin"). Cosmetic only: the engine keeps playing the class's base
// hero and its basic Hero Power; NativeMatch shows the skin (and the skin's own Hero Power art, HeroSkinData) the way it
// shows a favourite skin, and the run screen shows its portrait. Client-free, so native-bindings-logic tests it.
//
// The skins are HeroSkinData's rows for the base hero (pinned from the client and audited for the match transport), less
// the base hero itself and any skin or Hero Power the running client does not know. The roll is drawn once, when the run
// starts, from the run's seed with a generator of its own: it takes no draw from the run's own sequence, so the run's
// bosses and offers are the same with the option on or off. The run state keeps the result, so a later client with more
// skins never changes a run under way.
internal static class RunHeroSkins
{
    // The skins a run of this base hero (HERO_01..HERO_11) can show, sorted so a roll does not depend on table order.
    internal static List<string> Candidates(string baseHero, Func<string, bool> clientKnows)
    {
        if (string.IsNullOrEmpty(baseHero)) return new List<string>();
        return HeroSkinData.All.Values
            .Where(d => d.BaseHero == baseHero && d.Id != baseHero)
            .Where(d => clientKnows == null || clientKnows(d.Id) && (string.IsNullOrEmpty(d.Power) || clientKnows(d.Power)))
            .Select(d => d.Id).OrderBy(id => id, StringComparer.Ordinal).ToList();
    }

    // The run's skin, or null when the class has none the client knows (the run then shows the favourite skin, as today).
    internal static string Roll(string baseHero, long seed, Func<string, bool> clientKnows)
    {
        List<string> skins = Candidates(baseHero, clientKnows);
        if (skins.Count == 0) return null;
        return skins[(int)(RunCosmeticRolls.Mix((ulong)seed ^ RunCosmeticRolls.HeroSkinSalt) % (ulong)skins.Count)];
    }
}
