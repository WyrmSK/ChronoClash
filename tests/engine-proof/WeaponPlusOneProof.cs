using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// run-sim seed 1040 (remix, 12/12): Lady Ashvane gave weapons "+1/+1" with AV_244e, an Attack and Health enchantment, and
// Health on a weapon threw. AV_244e is a weapon's +1 Attack and +1 Durability now; every card that uses it aims at weapons.
internal static class WeaponPlusOneProof
{
    [GroupProof("weapon-plus-one")]
    internal static void Run()
    {
        // Lady Ashvane: every weapon in hand, deck and on the hero.
        var game = ImbueProof.Make(CardClass.WARRIOR);
        var p = game.Player1;
        var equipped = (Weapon)Play(game, p, "CS2_106");
        var held = (Weapon)Add(p, "CS2_106");
        var deep = (Weapon)Entity.FromCard(p, Cards.FromId("CS2_106"), zone: p.DeckZone);
        Play(game, p, "TSC_943");
        Core2026Proof.Check(equipped.AttackDamage == 4 && equipped.Durability == 3, "Lady Ashvane: the equipped Fiery War Axe is 4/3");
        Core2026Proof.Check(held.AttackDamage == 4 && held.Durability == 3, "Lady Ashvane: the held Fiery War Axe is 4/3");
        Core2026Proof.Check(deep.AttackDamage == 4 && deep.Durability == 3, "Lady Ashvane: the Fiery War Axe in the deck is 4/3");
        var loaded = Game.LoadSnapshot(game.SaveSnapshot());
        Core2026Proof.Check(loaded.Player1.Hero.Weapon.AttackDamage == 4 && loaded.Player1.Hero.Weapon.Durability == 3, "Lady Ashvane: snapshot keeps the 4/3 axe");

        // Weapons Expert with a weapon equipped.
        game = ImbueProof.Make(CardClass.WARRIOR);
        p = game.Player1;
        equipped = (Weapon)Play(game, p, "CS2_106");
        Play(game, p, "MAW_029");
        Core2026Proof.Check(equipped.AttackDamage == 4 && equipped.Durability == 3, "Weapons Expert: the equipped Fiery War Axe is 4/3");
        Console.WriteLine("PASS weapon +1/+1: Lady Ashvane and Weapons Expert give weapons Attack and Durability");
    }
}
