using SabberStoneCore.Actions;
using System.Linq;
using SabberStoneCore.Model;
using SabberStoneCore.Enums;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks.PlayerTasks;
using static Core2026Proof;

internal static partial class Remix2019Proof
{
    // remix 12/12, second bug hunt (reviewed non-reacting cards, part A).
    private static void BugHunt2A()
    {
        // A Choose One card played from hand with an option (and an optional target).
        static void Chosen(Game game, Controller p, IPlayable card, int option, ICharacter target = null)
        {
            p.BaseMana = 10; p.UsedMana = 0; p.TemporaryMana = 0;
            var task = card is Minion
                ? (target == null ? PlayCardTask.Minion(p, card, option) : PlayCardTask.MinionTarget(p, card, target, option))
                : (target == null ? PlayCardTask.Spell(p, card, option) : PlayCardTask.SpellTarget(p, card, target, option));
            Check(game.Process(task), "Choose One play accepted: " + card.Card.Id + " option " + option + " / " + string.Join(", ",
                p.Options().Where(t => t.Source?.Id == card.Id).Select(t => t.FullPrint())));
        }
        static bool Targets(Controller p, IPlayable card, ICharacter target) => p.Options().Any(t =>
            t.PlayerTaskType == PlayerTaskType.PLAY_CARD && t.Source?.Id == card.Id && t.Target?.Id == target?.Id);
        const string Wrath = "EX1_154", Golem = "CS2_186";

        // Choose One copies cast the option that was chosen (a random one when none was).
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var golem = Theirs(game, Golem);
            PlayEntity(game, me, Add(me, "DMF_058"));
            Chosen(game, me, Add(me, Wrath), 1, golem);
            Check(golem.Damage == 6, "Solar Eclipse casts a Choose One spell twice, same option: " + golem.Damage);
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            Chosen(game, me, Add(me, "GVG_041"), 2);
            var wisps = me.BoardZone.ToArray();
            Check(wisps.Length == 5, "Dark Wispers summons five Wisps: " + wisps.Length);
            foreach (var wisp in wisps) wisp.ToBeDestroyed = true;
            game.DeathProcessingAndAuraUpdate();
            Play(game, me, "DED_515");
            Check(me.BoardZone.Count(m => m.Card.Id == wisps[0].Card.Id) == 5, "Grey Sage Parrot repeats the chosen option of a Choose One spell");
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1; var them = me.Opponent;
            Theirs(game, Golem);
            var mine = Mine(game, Golem);
            End(game);
            Chosen(game, them, Add(them, Wrath), 2, mine);
            Chosen(game, them, Add(them, "NEW1_008"), 1);
            End(game);
            int hand = me.HandZone.Count;
            Play(game, me, "DRG_090");
            // Wrath's second option draws 1, Ancient of Lore's first (this engine's NEW1_008a) draws 2.
            Check(me.HandZone.Count == hand + 3, "Murozond replays a Choose One spell and a Choose One minion's Battlecry with their options: "
                + (me.HandZone.Count - hand));
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var golem = Theirs(game, Golem);
            var naga = Add(me, "TSC_052t");
            naga[GameTag.TAG_SCRIPT_DATA_NUM_1] = Cards.FromId(Wrath).AssetId;
            PlayEntity(game, me, naga);
            Check(golem.Damage + ((Minion)naga).Damage > 0, "a Nagaling casts a learned Choose One spell");
        }
        {
            var game = New(CardClass.DRUID); var me = game.Player1;
            var golem = Theirs(game, Golem);
            Chosen(game, me, Add(me, Wrath), 1, golem);
            Play(game, me, "VAC_407");
            Check(golem.Damage == 6, "Chatty Macaw repeats a Choose One spell with its option: " + golem.Damage);
        }

        // Defense Attorney Nathanos gains the Discovered Deathrattle and triggers it.
        {
            var game = New(); var me = game.Player1;
            Die(game, Mine(game, "EX1_556"));
            Check(me.BoardZone.Count(m => m.Card.Id == "skele21") == 1, "Harvest Golem leaves its Damaged Golem");
            int hand = me.HandZone.Count;
            var nathanos = (Minion)Play(game, me, "MAW_011");
            Settle(game, me);
            Check(me.HandZone.Count == hand, "Nathanos does not add the minion to the hand");
            Check(nathanos.HasDeathrattle, "Nathanos gains the Deathrattle");
            Check(me.BoardZone.Count(m => m.Card.Id == "skele21") == 2, "Nathanos triggers the Deathrattle");
            Die(game, nathanos);
            Check(me.BoardZone.Count(m => m.Card.Id == "skele21") == 3, "Nathanos keeps the Deathrattle");
        }

        // Imp-oster copies a friendly Imp, not any Demon; Flustered Librarian counts Imps by the same test.
        {
            var game = New(CardClass.WARLOCK); var me = game.Player1;
            var walker = Mine(game, "CS2_065"); var imp = Mine(game, "EX1_319"); Mine(game, "BT_211");
            var poser = Add(me, "MAW_000");
            Check(!Targets(me, poser, walker), "Imp-oster cannot choose a Demon that is not an Imp");
            PlayEntity(game, me, poser, imp);
            Check(me.BoardZone.Count(m => m.Card.Id == "EX1_319") == 2, "Imp-oster becomes a copy of the Imp");
            var librarian = Mine(game, "REV_242");
            Check(librarian.AttackDamage == librarian.Card.ATK + 2, "Flustered Librarian counts the two Imps, not Imprisoned Felmaw: "
                + librarian.AttackDamage);
        }

        // Infuse cards keep their own trigger; Shadehound buffs Beasts and only Beast deaths Infuse it.
        {
            var game = New(CardClass.SHAMAN); var me = game.Player1;
            Play(game, me, "REV_935");
            int board = me.BoardZone.Count;
            End(game);
            Check(me.BoardZone.Count == board + 1, "Party Favor Totem summons a Totem at the end of the turn");
        }
        {
            var game = New(CardClass.HUNTER); var me = game.Player1;
            var held = Add(me, "MAW_009");
            for (int i = 0; i < 3; i++) Die(game, Mine(game, Yeti));
            Check(held.Card.Id == "MAW_009", "a Yeti's death does not Infuse Shadehound");
            for (int i = 0; i < 3; i++) Die(game, Mine(game, Raptor));
            var hound = me.HandZone.First(c => c.Card.Name == "Shadehound");
            Check(hound.Card.Id == "MAW_009t", "three Beast deaths Infuse Shadehound: " + hound.Card.Id);
            var raptor = Mine(game, Raptor); var wolf = Mine(game, "MAW_009");
            Attack(game, wolf, me.Opponent.Hero);
            Check(raptor.AttackDamage == 5 && raptor.Health == 4 && wolf.AttackDamage == wolf.Card.ATK,
                "Shadehound gives the other Beasts +2/+2 when it attacks: " + raptor.AttackDamage + "/" + raptor.Health);
        }

        // Stoneborn Accuser's Infused Battlecry has a target.
        {
            var game = New(); var me = game.Player1;
            var golem = Theirs(game, Golem);
            Play(game, me, "REV_013t", golem);
            Check(golem.Damage == 5, "Infused Stoneborn Accuser deals 5 damage: " + golem.Damage);
        }

        // Double Cross goes off at the end of the opponent's turn when they spent all their Mana.
        {
            var game = New(CardClass.ROGUE); var me = game.Player1; var them = me.Opponent;
            Play(game, me, "REV_825");
            End(game);
            them.UsedMana = them.RemainingMana + them.UsedMana;
            int hand = me.HandZone.Count;
            End(game);
            Check(me.SecretZone.Count == 0 && me.HandZone.Count == hand + 3, "Double Cross draws two: " + (me.HandZone.Count - hand));
        }

        // Prize Plunderer: one hit of 1 per other card played this turn.
        {
            var game = New(CardClass.ROGUE); var me = game.Player1;
            var golem = Theirs(game, Golem);
            Play(game, me, "GAME_005");
            Play(game, me, "DMF_519", golem);
            Check(golem.Damage == 1, "Prize Plunderer counts the other cards: " + golem.Damage);
            var squire = Theirs(game, "EX1_008");
            Play(game, me, "GAME_005");
            Play(game, me, "DMF_519", squire);
            Check(squire.ToBeDestroyed || squire.Zone?.Type != Zone.PLAY, "Prize Plunderer hits one at a time (a Divine Shield takes one)");
        }

        // Noxious Infiltrator aims at a minion, and only once a friendly Undead died.
        {
            var game = New(CardClass.ROGUE); var me = game.Player1;
            var golem = Theirs(game, Golem);
            var infiltrator = Add(me, "RLK_529");
            Check(Targets(me, infiltrator, null) && !Targets(me, infiltrator, golem), "Noxious Infiltrator asks no target without a dead Undead");
            Die(game, Mine(game, "RLK_957"));
            Check(Targets(me, infiltrator, golem) && !Targets(me, infiltrator, me.Opponent.Hero) && !Targets(me, infiltrator, null),
                "Noxious Infiltrator aims at a minion after an Undead died");
        }

        // Murder Accusation waits for an enemy minion's death, whichever side was accused.
        {
            var game = New(); var me = game.Player1;
            var accused = Mine(game, Yeti);
            Play(game, me, "MAW_019", accused);
            Die(game, Mine(game, Raptor));
            Check(accused.Zone?.Type == Zone.PLAY && !accused.ToBeDestroyed, "a friendly death does not condemn a friendly accused minion");
            Die(game, Theirs(game, Raptor));
            Check(accused.Zone?.Type != Zone.PLAY || accused.ToBeDestroyed, "an enemy death condemns it");
        }
        {
            var game = New(); var me = game.Player1;
            var accused = Theirs(game, Yeti);
            Play(game, me, "MAW_019", accused);
            Die(game, Theirs(game, Raptor));
            Check(accused.Zone?.Type != Zone.PLAY || accused.ToBeDestroyed, "Murder Accusation destroys an accused enemy after another enemy dies");
        }

        // Kargal counts Watch Posts summoned, not only played.
        {
            var game = New(CardClass.WARRIOR); var me = game.Player1;
            Mine(game, "BAR_074");
            Play(game, me, "BAR_077");
            Check(me.BoardZone.Count(m => m.Card.Id == "BAR_077t") == 1, "Kargal counts a summoned Watch Post");
        }

        static void Settle(Game game, Controller me)
        {
            for (int i = 0; i < 5 && me.Choice != null; i++) game.Process(ChooseTask.Pick(me, me.Choice.Choices[0]));
        }
    }
}
