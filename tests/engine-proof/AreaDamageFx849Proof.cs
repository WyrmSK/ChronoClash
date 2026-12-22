using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

// remix 8.49 (the user, run:df15: Afflicted Devastator's Deathrattle and Missile Pod's Battlecry dealt their damage with no
// animation). A card whose CardDef authors no effect has a damage stand-in (SubSpellRecipes) for its play; its own Deathrattle
// now shows the same stand-in from the dying minion (PowerHistory.Visual, SubSpellRecipes.AsDeathrattle), and Missile Pod
// has its own. Each hit carries a SUB_SPELL_START that names its victim.
internal static class AreaDamageFx849Proof
{
    [GroupProof("area-damage-fx-849")]
    internal static void Run()
    {
        Devastator();
        MissilePod();
        System.Console.WriteLine("PASS area damage FX 8.49: Afflicted Devastator's Deathrattle sends its wave and Missile Pod's Battlecry plays a stand-in per hit");
    }

    private static int[] SubSpellTargets(Game game, int from, int source) => game.PowerHistory.Full.Skip(from)
        .OfType<PowerHistorySubSpellStart>().Where(s => s.Source == source).SelectMany(s => s.Targets).ToArray();

    private static void Devastator()
    {
        var game = ImbueProof.Make(CardClass.WARRIOR);
        var me = game.Player1; var foe = game.Player2;
        var devastator = (Minion)Entity.FromCard(me, Cards.FromId("EDR_459"), zone: me.BoardZone);
        var a = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_182"), zone: foe.BoardZone);
        var b = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_182"), zone: foe.BoardZone);
        game.DeathProcessingAndAuraUpdate();
        int from = game.PowerHistory.Full.Count;
        Core2026Proof.Kill(game, devastator);
        Core2026Proof.Check(a.Damage == 3 && b.Damage == 3, "Afflicted Devastator's Deathrattle deals 3 to each enemy minion");
        // remix 9.3 (the user's choice): one shadow wave over the side it hits, in place of a missile per hit.
        var waves = game.PowerHistory.Full.Skip(from).OfType<PowerHistorySubSpellStart>().ToArray();
        Core2026Proof.Check(waves.Length == 1 && waves[0].SpellPrefabGuid.Contains("OpponentSide") && game.IdEntityDic[waves[0].Source].Controller == me,
            "the Deathrattle sends one shadow wave over the enemy side");
    }

    private static void MissilePod()
    {
        var game = ImbueProof.Make(CardClass.WARRIOR);
        var me = game.Player1; var foe = game.Player2;
        var a = (Minion)Entity.FromCard(foe, Cards.FromId("CS2_182"), zone: foe.BoardZone);
        game.DeathProcessingAndAuraUpdate();
        int from = game.PowerHistory.Full.Count;
        var pod = Core2026Proof.Play(game, me, "SC_409");
        Core2026Proof.Check(a.Damage == 1 && foe.Hero.Damage == 1, "Missile Pod deals 1 to every enemy");
        var hits = SubSpellTargets(game, from, pod.Id);
        Core2026Proof.Check(hits.Contains(a.Id) && hits.Contains(foe.Hero.Id), "each Missile Pod hit plays its missile from the Pod (" + string.Join(",", hits) + ")");
    }
}
