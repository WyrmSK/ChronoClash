using SabberStoneCore.Actions;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

// Remix 8.33 (run:8c60): the AI's fair view puts a sampled card in place of a hidden hand card under the same id. Emerald
// Goggles (DALA_733e, a hand aura on the left-most card) still listed that id, so when the sample left the hand the aura
// removed from it an enchantment it never had: Aura.DeApply threw a NullReferenceException in every search line that played
// The Black Blood (CATA_300 with Unlocked Potential), and the AI fell back. Whatever takes a card's id in its zone lets the
// zone's auras go of the old object first (Generic.ReleaseZoneAuras) and offers them the new one (Generic.OfferZoneAuras),
// as a transform always did.
internal static class HeldAuraIdSwapProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "held aura id swap: " + message);

    private static (Game Game, Controller Me, IPlayable Blood) Goggles()
    {
        var game = HeraldProof.New(CardClass.PRIEST, opponent: CardClass.ROGUE);
        var me = game.Player1;
        var blood = Generic.DrawCard(me, Cards.FromId("CATA_300"));
        Generic.AddEnchantmentBlock(game, Cards.FromId("ULDA_009e"), me.Hero, blood, ((Minion)blood).Health);
        Generic.AddEnchantmentBlock(game, Cards.FromId("DALA_733e"), me.Hero, me);
        game.DeathProcessingAndAuraUpdate();
        Check(blood.Cost == blood.Card.Cost - 2 && blood.AppliedEnchantments.Any(e => e.Card.Id == "DALA_733e2"),
            "Emerald Goggles makes the left-most card cost (2) less");
        return (game, me, blood);
    }

    private static Spell Swap(Controller me, IPlayable old, bool release)
    {
        var tags = new Dictionary<GameTag, int> { [GameTag.CONTROLLER] = me.PlayerId, [GameTag.ZONE] = (int)Zone.HAND };
        var fresh = (Spell)Entity.FromCard(me, Cards.FromId("CS2_029"), tags, id: old.Id);
        if (release) Generic.ReleaseZoneAuras(old);
        me.HandZone.ChangeEntity(old, fresh);
        fresh.ZonePosition = old.ZonePosition;
        if (release) Generic.OfferZoneAuras(fresh);
        me.Game.DeathProcessingAndAuraUpdate();
        return fresh;
    }

    private static bool PlayAtFace(Controller me, IPlayable card) => me.Game.Process(me.Options().First(t =>
        t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && (t.Target == null || t.Target == me.Opponent.Hero)));

    [GroupProof("held-aura-id-swap")]
    internal static void Run()
    {
        var (game, me, blood) = Goggles();
        Check(PlayAtFace(me, blood) && blood.Zone == me.BoardZone, "The Black Blood with Unlocked Potential plays from a goggled hand");

        // The failure, unchanged: a bare swap keeps the id in the aura and the next aura update throws.
        (game, me, blood) = Goggles();
        var bare = Swap(me, blood, release: false);
        bool threw = false;
        try { PlayAtFace(me, bare); } catch (NullReferenceException) { threw = true; }
        Check(threw, "a card swapped in under a goggled id without releasing the aura still throws (the guarded path matters)");

        (game, me, blood) = Goggles();
        var fireball = Swap(me, blood, release: true);
        Check(fireball.Cost == fireball.Card.Cost - 2 && fireball.AppliedEnchantments?.Count(e => e.Card.Id == "DALA_733e2") == 1,
            "the card that takes the id gets the left-most discount once, not the old card's");
        int face = me.Opponent.Hero.Health;
        Check(PlayAtFace(me, fireball) && me.Opponent.Hero.Health == face - 6, "the swapped-in card plays without a throw");
        Check(me.HandZone.Count == 0 && game.Auras.Count(a => a is SabberStoneCore.Auras.Aura) > 0, "the aura survives on an empty hand");

        // A transform runs through the same helpers: Goggles follows the card through ChangeEntity and leaves no stale id.
        (game, me, blood) = Goggles();
        var changed = Generic.ChangeEntityBlock(me, blood, Cards.FromId("CS2_029"), true);
        game.DeathProcessingAndAuraUpdate();
        Check(changed.Id == blood.Id && changed.Cost == changed.Card.Cost - 2, "a transformed left-most card keeps the discount");
        Check(PlayAtFace(me, changed), "the transformed card plays without a throw");

        // The fair view's copies carry History: a clone takes the same path.
        (game, me, blood) = Goggles();
        var copy = game.CloneExact(history: true);
        var copyMe = copy.Player1;
        var copied = Swap(copyMe, copy.IdEntityDic[blood.Id] as IPlayable, release: true);
        Check(PlayAtFace(copyMe, copied), "a History clone swaps and plays without a throw");
        Console.WriteLine("PASS held aura id swap: a card that takes a goggled hand card's id leaves Emerald Goggles consistent");
    }
}
