using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Enums;
using SabberStoneCore.Kettle;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // remix 8.55: what the client needs to show an Invoke. The twelve cards that Invoke already carry the ritual as their play
    // effect (RitualActivateSpell), but it reads the Galakrond it shows from the player's PROXY_GALAKROND: a revealed Galakrond set
    // aside, as C'Thun's rituals have PROXY_CTHUN. Without it the ritual ends with nothing on screen. Display only: no rule reads it.
    internal static class RemixInvokeFx
    {
        // The cards whose client play effect is the ritual.
        private static readonly HashSet<string> Rituals = new HashSet<string> { "DRG_021", "DRG_030", "DRG_050", "DRG_202", "DRG_218",
            "DRG_242", "DRG_246", "DRG_247", "DRG_248", "DRG_249", "DRG_250", "DRG_303" };

        // What each class's Galakrond authors for a card in hand that takes its next form, and for a hero that already is Galakrond.
        private static readonly Dictionary<CardClass, (string Lord, string InHand, string OnHero)> Lords = new Dictionary<CardClass, (string, string, string)> {
            [CardClass.WARLOCK] = ("DRG_600", "Galakrond_Ritual_Warlock_Transform_CardInHand:38c8a03f514d1c74b8e41a02efbf6ccd", "Galakrond_Ritual_Warlock_HeroImpact:f2346538d8855654099317b417d35a0d"),
            [CardClass.ROGUE] = ("DRG_610", "Galakrond_Ritual_Rogue_Transform_CardInHand:379b50329fc2b4d4db8812e63721b883", "Galakrond_Ritual_Rogue_HeroImpact:a321b3bcb09ea9647ae67fe1c6300382"),
            [CardClass.SHAMAN] = ("DRG_620", "Galakrond_Ritual_Shaman_Transform_CardInHand:e825ecc69882c0f4aa8a1a17aa79d4fe", "Galakrond_Ritual_Shaman_HeroImpact:17656cec545076b47902cf051f0c3061"),
            [CardClass.WARRIOR] = ("DRG_650", "Galakrond_Ritual_Warrior_Transform_CardInHand:bee216d5d7822b049af3efd279bd96d7", "Galakrond_Ritual_Warrior_HeroImpact:b31b0e807a79b6b4c98b9d59ed35ac37"),
            [CardClass.PRIEST] = ("DRG_660", "Galakrond_Ritual_Priest_Transform_CardInHand:a6845b1d54b950b4daf0cacd7bb3139d", "Galakrond_Ritual_Priest_HeroImpact:0b1b3ef6a7873d2409681f72b1357227") };

        private static string Form(string lord, int invoked) => lord + (invoked >= 4 ? "t3" : invoked >= 2 ? "t2" : "");

        // Before the PLAY block: the ritual looks for its Galakrond when its POWER block starts.
        internal static void BeforePlay(Controller controller, IPlayable source)
        {
            if (Rituals.Contains(source.Card.Id)) Proxy(controller, RemixGalakrond.LordClass(controller));
        }

        private static IPlayable Proxy(Controller controller, CardClass cardClass)
        {
            if (!Lords.TryGetValue(cardClass, out var lord)) return null;
            var game = controller.Game;
            int known = controller[GameTag.PROXY_GALAKROND];
            if (known != 0 && game.IdEntityDic.TryGetValue(known, out var proxy) && proxy.Card.Id.StartsWith(lord.Lord, StringComparison.Ordinal)) return proxy;
            proxy = Entity.FromCard(controller, Cards.FromId(Form(lord.Lord, controller[GameTag.INVOKE_COUNTER])), zone: controller.SetasideZone);
            proxy[GameTag.REVEALED] = 1;
            controller[GameTag.PROXY_GALAKROND] = proxy.Id;
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.TagChange(controller.Id, GameTag.PROXY_GALAKROND, proxy.Id));
            return proxy;
        }

        // The start of an Invoke: a hero who already is Galakrond shows no ritual, only the power reaching him.
        internal static void Begin(Game game, Controller controller, IEntity source, CardClass cardClass)
        {
            Proxy(controller, cardClass);
            if (game.History && Lords.TryGetValue(cardClass, out var lord) && controller.Hero.Card.Id.StartsWith(lord.Lord, StringComparison.Ordinal))
                Pulse(game, source, controller.Hero, lord.OnHero);
        }

        // The second and the fourth Invoke: the Galakrond over the board takes its next form (RitualTriggerSpell of the TRIGGER
        // block that changes the proxy). The ones in hand follow, each inside its own effect (InHand).
        internal static void Upgrade(Game game, Controller controller, CardClass cardClass)
        {
            var proxy = Proxy(controller, cardClass);
            if (proxy == null) return;
            var lord = Lords[cardClass];
            var form = Cards.FromId(Form(lord.Lord, controller[GameTag.INVOKE_COUNTER]));
            if (proxy.Card.Id == form.Id) return;
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockStart(BlockType.TRIGGER, proxy.Id, "", -1, 0));
            Actions.Generic.ChangeEntityBlock.Invoke(controller, proxy, form, false);
            if (game.History) game.PowerHistory.Add(PowerHistoryBuilder.BlockEnd());
        }

        // A Galakrond in hand takes its next form inside the effect authored for it. The client's spell (DrawTransformedCardSpell)
        // holds the old card, makes the CHANGE_ENTITY it finds in its own task list and holds the new one; with none inside it
        // never starts (remix 8.73: the change came after the effect, so the card only swapped its art).
        internal static void InHand(Game game, IPlayable held, Action change)
        {
            string prefab = !game.History || held.Zone != held.Controller.HandZone ? null
                : Lords.Values.FirstOrDefault(lord => held.Card.Id.StartsWith(lord.Lord, StringComparison.Ordinal)).InHand;
            if (prefab != null) game.PowerHistory.Add(new PowerHistorySubSpellStart { Source = held.Id, SpellPrefabGuid = prefab, Targets = new List<int> { held.Id } });
            change();
            if (prefab != null) game.PowerHistory.Add(new PowerHistorySubSpellEnd());
        }

        private static void Pulse(Game game, IEntity source, IEntity target, string prefab)
        {
            game.PowerHistory.Add(new PowerHistorySubSpellStart { Source = source.Id, SpellPrefabGuid = prefab, Targets = new List<int> { target.Id } });
            game.PowerHistory.Add(new PowerHistorySubSpellEnd());
        }
    }
}
