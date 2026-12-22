using SabberStoneCore.Actions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.SimpleTasks;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static class IllusoryGreenwing
    {
        [StandardCard("EDR_260", 114884)]
        internal static void Configure(Card card)
        {
            card.Implemented=true; card.ExcludeFromLegacyRandomPools=true;
            card.Power=new Power { DeathrattleTask=new CustomTask((g,c,s,t,stack)=>{
                for(int i=0;i<2;i++) c.DeckZone.AddGenerated(Cards.FromId("EDR_260t"),s,shuffle:true);
            }) };
        }
        [StandardCard("EDR_260t", 115184)]
        internal static void Illusion(Card card)
        {
            card.Implemented=true; card.ExcludeFromLegacyRandomPools=true;
            card.Power=new Power { TopdeckTask=new CustomTask((g,c,s,t,stack)=>{
                var body=(Minion)s;
                // remix 8.49: from the hand straight to the board (Draw.cs keeps a Summoned When Drawn minion in the hand, revealed,
                // until this summon); a full board keeps it in the hand.
                if(body.Zone == c.HandZone && Generic.LeavesHandWhenDrawn(c, body)) {
                    c.HandZone.Remove(body);
                    Generic.SummonBlock(g,body,c.BoardZone.SlotCount,s);
                }
                Generic.Draw(c);
            }) };
        }
    }
}
