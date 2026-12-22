using SabberStoneCore.CardSets.Client.Adventures.Classic;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;

namespace SabberStoneCore.Actions
{
    // remix.8: a run's anomaly is chosen at the start and holds for every fight, so it can meet a boss it leaves no way to
    // lose to. The run never draws such a boss (RunEngine.PickBoss). One pair today:
    //  - No-Face (ULDA_706: heroes are Immune while they control minions) against Terestian Illhoof's Dark Pact (only his
    //    Icky Imps can damage him, and an Imp resummons itself before Illhoof loses the 2 Health): he always controls an Imp,
    //    so he is always Immune (run-sim seed 3: no result in 60 turns).
    public static class AnomalyBossRules
    {
        public const string NoFace = "ULDA_706";

        // bossHeroPower: the boss's own Hero Power when the run sets one; else its hero card's.
        public static bool Unbeatable(string anomaly, string bossHero, string bossHeroPower = null)
        {
            if (anomaly != NoFace) return false;
            Card power = HeroPower(bossHero, bossHeroPower);
            return power != null && power.IsSameCardAs(Cards.FromId(KarazhanBosses.DarkPact));
        }

        private static Card HeroPower(string hero, string heroPower)
        {
            if (!string.IsNullOrEmpty(heroPower)) return Cards.All.FirstOrDefaultById(heroPower);
            Card card = string.IsNullOrEmpty(hero) ? null : Cards.All.FirstOrDefaultById(hero);
            int dbf = card == null ? 0 : card[GameTag.HERO_POWER];
            return dbf == 0 ? null : Cards.FromAssetId(dbf);
        }

        private static Card FirstOrDefaultById(this System.Collections.Generic.IEnumerable<Card> cards, string id)
        {
            foreach (Card card in cards) if (card.Id == id) return card;
            return null;
        }
    }
}
