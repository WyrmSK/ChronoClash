using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Config;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using static Core2026Proof;

// The number a relic's large card shows in a fight (plugin/RunRelicText) is the damage the engine deals, for the player's relic and
// for the boss's; the relics whose damage takes no Spell Damage are not in its list.
internal static class RelicSpellDamageTextProof
{
    private static void Check(bool value, string message) => Core2026Proof.Check(value, "relic spell damage text: " + message);

    private static Game Fight(bool boss, params string[] relics)
    {
        var game = new Game(new GameConfig {
            StartPlayer = boss ? 2 : 1, Player1HeroClass = CardClass.MAGE, Player2HeroClass = CardClass.MAGE,
            Player1Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(), Player2Deck = Enumerable.Repeat(Cards.FromId("CS2_182"), 10).ToList(),
            Shuffle = false, SkipMulligan = true, History = true, RandomSeed = 11, SkipCoin = true,
            Player1Loadout = boss ? null : relics, Player2Loadout = boss ? relics : null,
        });
        game.StartGame();
        return game;
    }

    // The damage the relic deals to the other hero: a lethal hit for Primordial Bulwark, a spell with no damage for the rest.
    private static int Dealt(Game game, string relic, Controller owner)
    {
        int before = owner.Opponent.Hero.Damage;
        if (relic == "ULDA_045") Generic.DamageCharFunc(owner.Opponent.Hero, owner.Hero, 100, false);
        else Play(game, owner, "CS2_027");
        return owner.Opponent.Hero.Damage - before;
    }

    [GroupProof("relic-spell-damage-text")]
    private static void Run()
    {
        foreach (bool boss in new[] { false, true })
        {
            string side = boss ? " (the boss's)" : " (the player's)";
            foreach (string relic in RunRelicText.Cards)
            {
                int printed = relic == "ULDA_045" ? 20 : 1;
                foreach (var (with, minion) in new (string[], string)[] { (new string[0], null), (new[] { "LOOTA_825" }, null), (new[] { "TRLA_801" }, null),
                    (new[] { "LOOTA_825", "TRLA_801" }, null), (new[] { "LOOTA_825" }, "CS2_142"), (new[] { "LOOTA_825" }, "TOY_807") })
                {
                    Game game = Fight(boss, new[] { relic }.Concat(with).ToArray());
                    Controller owner = boss ? game.Player2 : game.Player1;
                    // The other side's Spell Damage is not its own (on the player: a minion would be one more random target).
                    Generic.AddEnchantmentBlock(game, Cards.FromId("LOOTA_825e"), owner.Opponent.Hero, owner.Opponent);
                    if (minion != null) Summon(owner, minion);
                    int shown = RunRelicText.For(relic, owner.CurrentSpellPower, owner.ControllerAuraEffects[GameTag.SPELLPOWER_DOUBLE],
                        owner.BoardZone.Any(m => m.Card.Id == "TOY_807")).Of(printed);
                    int dealt = Dealt(game, relic, owner);
                    Check(dealt == shown, relic + side + " with " + string.Join("+", with) + " " + minion + ": shows " + shown + ", deals " + dealt);
                }
            }
            // Uncontrollable Energy's enchantment takes no Spell Damage, so its card keeps its number.
            Game energy = Fight(boss, "ULDA_118", "LOOTA_825");
            Check(!RunRelicText.AddsSpellDamage("ULDA_118") && Dealt(energy, "ULDA_118", boss ? energy.Player2 : energy.Player1) == 1, "ULDA_118" + side + ": 1, with no Spell Damage added");
        }
        Console.WriteLine("PASS relic spell damage text: " + RunRelicText.Cards.Count() + " relics show what they deal, on both sides");
    }
}
