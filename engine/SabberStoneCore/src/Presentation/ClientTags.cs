using System.Collections.Generic;
using SabberStoneCore.Enums;

namespace SabberStoneCore.Presentation
{
    /// <summary>
    /// The tags numbered 1000 and up whose change in play the client shows. Entity's indexer sends a change of any tag below
    /// 1000 and of a few it names; everything else stays in the engine, so a tag the client draws from must be listed here or
    /// its icon never comes on, goes out or flashes (remix 8.58: a spent Spellburst or Frenzy kept its icon, and the transport,
    /// which heads that activation by the tag's own clear, never saw one).
    /// </summary>
    internal static class ClientTags
    {
        internal const GameTag Spellburst = (GameTag)1427, Frenzy = (GameTag)1637, HonorableKill = (GameTag)1920,
            NonKeywordPoisonous = (GameTag)1944, Avenge = (GameTag)2129, NonKeywordSpellburst = (GameTag)2672,
            Overheal = (GameTag)2821, Venomous = (GameTag)2853, EndOfTurnTrigger = (GameTag)3744, Lock = (GameTag)4414;

        /// <summary>The icon under a minion or weapon follows these (Entity.GetPrioritizedBaubleSpellType in the client).</summary>
        internal static readonly GameTag[] Icons = { Spellburst, Frenzy, HonorableKill, NonKeywordPoisonous, Avenge,
            NonKeywordSpellburst, Overheal, Venomous, EndOfTurnTrigger, Lock };

        private static readonly HashSet<GameTag> Shown = new HashSet<GameTag>(Icons)
        {
            (GameTag)3563, (GameTag)3640, (GameTag)4030 // a Starship's pad, its launch discount and its relaunch (StarshipRules)
        };

        internal static bool Sends(GameTag tag) => Shown.Contains(tag);
    }
}
