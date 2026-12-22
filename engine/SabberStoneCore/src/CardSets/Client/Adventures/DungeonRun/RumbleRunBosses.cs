using System;
using System.Collections.Generic;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;

namespace SabberStoneCore.CardSets.Client.Adventures.DungeonRun
{
    // Rastakhan's Rumble Run champions (TRLA_200h..208h) and their Shrines, as run bosses (remix.9, R9;
    // https://hearthstone.wiki.gg/wiki/Rumble_Run and https://hearthstone.wiki.gg/wiki/Shrine). A champion plays its class's
    // basic Hero Power and starts with its Shrine in play (the boss row's "board"): low Shrines in rounds 2-3, medium in 4-5,
    // high in 6-7, as the Rumble Run's challenges 1-2, 3-5 and 6-8.
    //
    // A Shrine that dies becomes its sleeping form (TRLA_xxxt: Untouchable, a turn counter, the Shrine as its mouse-over card)
    // and, at the start of its owner's third turn after, turns back into the Shrine. That is the client's own pair of cards.
    // Left out: a Shrine that would be Silenced, returned or stolen dies in retail; here it is Silenced, returned or stolen.
    // Tribute from the Tides (Battlecries three times) is implemented but its champion tier stays out of the run (the engine
    // repeats a Battlecry at most twice); see remix/bosses/rastakhan.md.
    internal static class RumbleRunBosses
    {
        // The sleeping Shrine a champion starts the fight with (its "board" in remix/bosses/rastakhan-bosses.json) and a Shrine that
        // dies both sleep three of its owner's turns (remix 8.51, the user's decision of 15/12: 8.49's four-turn opening sleep went
        // back to three, so the client's own counter, 3, 2, 1, shows it).
        internal const int SleepTurns = 3;
        // The sleeping forms' client CardDef: m_TriggerEffectDefs [1] is the wake (Dormant_Trigger_WakeUp_FX_<class>); [0] and [2]
        // are a progress counter (TheDarkness_Card_Play_ProgressCounter_FX) that reads "3/7" unless its block sets SCORE_VALUE_2.
        internal const int WakeEffectIndex = 1;
        internal const string Horn = "TRLA_171", Hunt = "TRLA_162", Covenant = "TRLA_147", Frostfire = "TRLA_129s";

        // Every Shrine with its sleeping form (the Tribal Shrine has no champion).
        internal static readonly IReadOnlyList<(int Dbf, string Id, int SleepDbf)> Shrines = new[] {
            (52999, "TRLA_171", 53001), (52997, "TRLA_170", 52998), (50772, "TRLA_104", 52724),
            (52891, "TRLA_155", 52892), (50900, "TRLA_109", 52729), (52855, "TRLA_154", 52857),
            (50841, "TRLA_106", 52726), (53034, "TRLA_186", 53035), (53036, "TRLA_187", 53037),
            (51921, "TRLA_138", 52739), (51920, "TRLA_137", 52738), (50840, "TRLA_105", 52725),
            (52995, "TRLA_163", 52996), (52993, "TRLA_162", 52994), (50901, "TRLA_110", 52730),
            (50953, "TRLA_116", 52735), (50952, "TRLA_115", 52734), (50902, "TRLA_112", 52731),
            (50903, "TRLA_113", 52732), (53008, "TRLA_178", 53009), (53011, "TRLA_179", 53012),
            (51804, "TRLA_128", 52736), (50844, "TRLA_108", 52728), (51808, "TRLA_129", 52737),
            (52037, "TRLA_146", 52740), (52038, "TRLA_147", 52741), (50904, "TRLA_114", 52733),
            (50842, "TRLA_107", 52727),
        };

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            // The nine champions: plain heroes; their Hero Powers are the basic ones (Zul'jin's Steady Throw is in
            // AdventureHeroPowers).
            foreach (var (dbf, id) in new[] { (53222, "TRLA_200h"), (53223, "TRLA_201h"), (53224, "TRLA_202h"), (53225, "TRLA_203h"),
                (53226, "TRLA_204h"), (53227, "TRLA_205h"), (53228, "TRLA_206h"), (53229, "TRLA_207h"), (53230, "TRLA_208h") })
                register(dbf, id, DungeonRunCards.Plain);

            foreach (var (dbf, id, sleepDbf) in Shrines)
            {
                string sleepId = id + "t";
                register(dbf, id, card => Shrine(card, id));
                register(sleepDbf, sleepId, Sleeping);
            }

            // Enchantments and tokens the Shrines give.
            register(52842, "TRLA_106e", card => Enchantment(card, Effects.Attack_N(2)));
            register(53965, "TRLA_115e", card => Enchantment(card, Effects.AttackHealth_N(1)));
            register(54788, "TRLA_116e", card => ScriptEnchantment(card, Effects.Attack_N(0)));
            register(53199, "TRLA_109e", card => ScriptEnchantment(card, Effects.Attack_N(0)));
            register(53259, "TRLA_163e", card => Enchantment(card, new Effect(GameTag.RUSH, EffectOperator.SET, 1)));
            register(53976, "TRLA_163e3", card => Enchantment(card, new Effect(GameTag.TAUNT, EffectOperator.SET, 1)));
            register(53977, "TRLA_163e4", card => Enchantment(card, new Effect(GameTag.POISONOUS, EffectOperator.SET, 1)));
            register(54573, "TRLA_162e2", card => Enchantment(card, Effects.ReduceCost(1)));
            register(53960, "TRLA_153e", card => Enchantment(card, Effects.ReduceCost(2)));
            register(53174, Frostfire, card => {
                card.SetPlayRequirements(new Dictionary<PlayReq, int> { { PlayReq.REQ_TARGET_TO_PLAY, 0 } });
                card.Power = new Power { PowerTask = new DamageTask(1, EntityType.TARGET, true) };
                DungeonRunCards.Plain(card);
            });
        }

        private static void Enchantment(Card card, params IEffect[] effects)
        {
            card.Power = new Power { Enchant = new Enchant(effects) };
            DungeonRunCards.Plain(card);
        }

        private static void ScriptEnchantment(Card card, IEffect effect)
        {
            card.Power = new Power { Enchant = new Enchant(effect) { UseScriptTag = true } };
            DungeonRunCards.Plain(card);
        }

        // ---- The Shrine life cycle ----

        private static void Shrine(Card card, string id)
        {
            var (aura, trigger, deathrattle) = Effect(id);
            // The revival is the Shrine's invisible Deathrattle (the client's InvisibleDeathrattle), after its printed one.
            var fall = new CustomTask(Fall);
            card.Power = new Power {
                Aura = aura,
                Trigger = trigger,
                DeathrattleTask = deathrattle == null ? (ISimpleTask)fall : ComplexTask.Create(deathrattle, fall),
            };
            card.SetInvisibleDeathrattle();
            DungeonRunCards.Plain(card);
        }

        // The dead Shrine leaves its sleeping form in its last slot, once (a repeated Deathrattle does not add more).
        private static void Fall(Game game, Controller controller, IEntity source, IPlayable target, TaskStack stack)
        {
            if (!(source is Minion shrine) || shrine[Fallen] != 0) return;
            shrine[Fallen] = 1;
            var board = shrine.Controller.BoardZone; // untouchable-ok: occupancy and the slot to fill, not a target read.
            if (board.IsFull) return;
            var sleeper = (Minion)Entity.FromCard(shrine.Controller, Cards.FromId(shrine.Card.Id + "t"));
            Generic.SummonBlock(game, sleeper, Math.Min(Math.Max(0, shrine.LastBoardPosition), board.Count), shrine);
        }

        // Engine-only: this Shrine has already left its sleeping form (its printed TAG_SCRIPT_DATA_NUM_2 is the sleeping form's
        // turn count, which a woken Shrine would carry over).
        private const GameTag Fallen = (GameTag)33952;
        // Engine-only: an attacker whose Overkill Akali's Horn will ready again after the attack.
        private const GameTag AttackAgain = (GameTag)33950;
        // Engine-only: the turn (Game.Turn) in which Akali's War Drum last counted a Dragon.
        private const GameTag DrumTurn = (GameTag)33953;
        // Engine-only: Jan'alai's Flame's Hero Power killed a minion with this use.
        private const GameTag KilledWithPower = (GameTag)33951;

        // The sleeping form is Dormant for three of its owner's turns (DormantRules, as every other Dormant minion: DORMANT,
        // DORMANT_VISUAL and UNTOUCHABLE are set when it enters, the clock ticks at the start of its owner's turns) and wakes up
        // as its Shrine, in the same entity. Before 8.34 it went to the client as a minion that printed DORMANT_VISUAL and
        // UNTOUCHABLE but was never DORMANT, a shape no other Dormant minion has, and on screen its slot looked empty until the
        // Shrine came back (8.33). It has no card text: its counter is the banner under its big card, its printed
        // ENCHANTMENT_BANNER_TEXT, a client string "Turns until this revives: N" that DormantRules.BannerText moves 3, 2, 1
        // (8.51). The ticks are plain tag changes and the wake is the CHANGE_ENTITY into the Shrine inside the wake TRIGGER
        // (AwakenAs), on the CardDef's wake effect (WakeEffectIndex), with a transform stand-in (SubSpellRecipes).
        private static void Sleeping(Card card)
        {
            card.Power = new Power();
            card.Dormant = new DormantDefinition(SleepTurns, null) {
                TimerCountsUp = true, WakeEffectIndex = WakeEffectIndex,
                AwakenAs = sleeper => Cards.FromAssetId(sleeper.Card[GameTag.ALTERNATE_MOUSE_OVER_CARD]),
            };
            card.Tags.Remove(GameTag.DORMANT_VISUAL);
            card.Tags.Remove(GameTag.UNTOUCHABLE);
            // The sleeping form has no Health in the card data, and a minion enters Dormant only with Health left.
            if (card.Health <= 0) card.SetPrintedStats(card.ATK, 1);
            DungeonRunCards.Plain(card);
        }

        // A Shrine in play and awake (its sleeping form is another card).
        internal static bool Awake(Controller controller, string id) =>
            controller.BoardZone.AnyInteractable(m => m.Card.IsSameCardAs(Cards.FromId(id)) && !m.IsSilenced && !m.ToBeDestroyed);

        // ---- What each Shrine does ----

        private static Trigger After(TriggerType type, TriggerSource source, Action<Game, Controller, IEntity, IPlayable, TaskStack> task,
            bool fast = false) => new Trigger(type) { TriggerSource = source, FastExecution = fast, SingleTask = new CustomTask(task) };

        private static (IAura, Trigger, ISimpleTask) Effect(string id)
        {
            switch (id)
            {
                // War Master Voone (Warrior).
                case "TRLA_171": // Akali's Horn: Your minions have "Overkill: This can attack again." The Overkill (below) marks
                                 // the attacker; the attack exhausts it at its end, and this readies it again after.
                    return (null, After(TriggerType.AFTER_ATTACK, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (!(game.CurrentEventData?.EventSource is Minion attacker) || attacker[AttackAgain] == 0) return;
                        attacker.NativeTags.Remove(AttackAgain);
                        attacker.NumAttacksThisTurn = Math.Max(0, attacker.NumAttacksThisTurn - 1);
                        attacker.IsExhausted = false;
                    }, fast: true), null);
                case "TRLA_170": // Akali's War Drum: After you summon a Dragon, reduce the Cost of Dragons in your hand by (1).
                                 // remix 8.86 (the user): the first Dragon each turn only; every Dragon counting put five of
                                 // them on the board for 6 Mana. Its text is "bossCards" of remix-treasures.json.
                    return (null, After(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (!(t is Minion m) || !m.IsRace(Race.DRAGON) || s[DrumTurn] == game.Turn) return;
                        ((IPlayable)s)[DrumTurn] = game.Turn;
                        foreach (var dragon in c.HandZone.Where(p => p is Minion d && d.IsRace(Race.DRAGON)).ToList())
                            Generic.AddEnchantmentBlock(game, Cards.FromId("AT_014e"), (IPlayable)s, dragon, 0, 0, 0);
                    }), null);
                case "TRLA_104": // Akali's Champion: This minion's Attack is always equal to your Armor.
                    return (new AdaptiveEffect(GameTag.ATK, EffectOperator.SET, p => p.Controller.Hero.Armor), null, null);

                // Zentimo (Shaman).
                case "TRLA_155": // Krag'wa's Grace: Your spells cost (2) less.
                    return (new Aura(AuraType.HAND, Effects.ReduceCost(2)) { Condition = SelfCondition.IsSpell }, null, null);
                case "TRLA_109": // Krag'wa's Lure: After you Overload, give your minions that much Attack.
                    return (null, new Trigger(TriggerType.OVERLOAD) { TriggerSource = TriggerSource.FRIENDLY, FastExecution = true,
                        SingleTask = new CustomTask((game, c, s, t, stack) => {
                            int amount = game.CurrentEventData?.EventNumber ?? 0;
                            if (amount <= 0) return;
                            foreach (var m in c.BoardZone.Interactable.ToList())
                                Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_109e"), (IPlayable)s, m, amount, 0, 0);
                        }) }, null);
                case "TRLA_154": // Tribute from the Tides: Your Battlecries trigger two additional times (the engine's own repeat
                                 // is one more time; see the header).
                    return (new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_BATTLECRIES_BASE, EffectOperator.SET, 1)), null, null);

                // Captain Hooktusk (Rogue).
                case "TRLA_106": // Bottled Terror: Your other minions have Stealth. Deathrattle: Give your minions +2 Attack.
                    return (null, StealthSync(), new AddEnchantmentTask("TRLA_106e", EntityType.MINIONS));
                case "TRLA_186": // Treasure from Below: At the start of your turn, steal a card from your opponent's deck. It costs
                                 // (2) less.
                    return (null, After(TriggerType.TURN_START, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (c.HandZone.IsFull || c.Opponent.DeckZone.IsEmpty) return;
                        var stolen = Generic.DrawFrom(c, c.Opponent, c.Opponent.DeckZone.TopCard);
                        if (stolen != null) Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_153e"), (IPlayable)s, stolen, 0, 0, 0);
                    }), null);
                case "TRLA_187": // Pirate's Mark: After you cast a spell, cast it again (on the same target).
                    return (null, After(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, c, s, t, stack) => Recast(game, c, s,
                        game.CurrentEventData?.EventSource as Spell, keepTarget: true)), null);

                // High Priest Thekal (Paladin).
                case "TRLA_138": // Shirvallah's Grace: After you cast a spell on a friendly minion, cast a copy of it on this one.
                    return (null, After(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        var spell = game.CurrentEventData?.EventSource as Spell;
                        if (spell == null || !(s is Minion self) || self.Zone != c.BoardZone) return;
                        var aimed = spell.CardTarget > 0 && game.IdEntityDic.TryGetValue(spell.CardTarget, out var e) ? e as Minion : null;
                        if (aimed == null || aimed == self || aimed.Controller != c) return;
                        Recast(game, c, s, spell, keepTarget: false, onto: self);
                    }), null);
                case "TRLA_137": // Shirvallah's Vengeance: After your hero takes damage, deal 5 damage to the enemy hero.
                    return (null, new Trigger(TriggerType.TAKE_DAMAGE) { TriggerSource = TriggerSource.HERO,
                        SingleTask = new DamageTask(5, EntityType.OP_HERO) }, null);
                case "TRLA_105": // Shirvallah's Protection: After a friendly minion survives damage, give it Divine Shield.
                    return (null, After(TriggerType.TAKE_DAMAGE, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (game.CurrentEventData?.EventTarget is Minion m && m.Controller == c && m.Zone == c.BoardZone
                            && !m.ToBeDestroyed && m.Health > 0 && !m.Untouchable)
                            m[GameTag.DIVINE_SHIELD] = 1;
                    }), null);

                // Zul'jin (Hunter).
                case "TRLA_163": // Halazzi's Guise: Whenever you summon a Beast, it gains Rush, Taunt, or Poisonous.
                    return (null, After(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (!(t is Minion m) || !m.IsRace(Race.BEAST) || m == s) return;
                        string grant = new[] { "TRLA_163e", "TRLA_163e3", "TRLA_163e4" }[DungeonRunCards.Pick(game, 3)];
                        Generic.AddEnchantmentBlock(game, Cards.FromId(grant), (IPlayable)s, m, 0, 0, 0);
                        if (grant == "TRLA_163e" && m.NumAttacksThisTurn == 0) m.IsExhausted = false;
                    }), null);
                case "TRLA_162": // Halazzi's Hunt: Your minions have "Overkill: Cards in your hand cost (1) less." (Overkill below.)
                    return (null, null, null);
                case "TRLA_110": // Halazzi's Trap: After you cast a spell, put a random Hunter Secret into the battlefield.
                    return (null, After(TriggerType.AFTER_CAST, TriggerSource.FRIENDLY, (game, c, s, t, stack) => HunterSecret(game, c)), null);

                // Wardruid Loti (Druid).
                case "TRLA_116": // Bonds of Balance: At the end of your turn, gain Attack equal to your hero's Attack.
                    return (null, After(TriggerType.TURN_END, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        int attack = c.Hero.AttackDamage;
                        if (attack > 0 && s is Minion self) Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_116e"), self, self, attack, 0, 0);
                    }), null);
                case "TRLA_115": // Gonk's Mark: After you summon a minion, give it +1/+1.
                    return (null, After(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                        if (t is Minion m && m != s && m.Zone == c.BoardZone && !m.Untouchable)
                            Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_115e"), (IPlayable)s, m, 0, 0, 0);
                    }), null);
                case "TRLA_112": // Gonk's Armament: Whenever you gain Armor, refresh your Mana Crystals.
                    return (null, After(TriggerType.ARMOR, TriggerSource.HERO, (game, c, s, t, stack) => {
                        c.UsedMana = 0;
                    }, fast: true), null);

                // High Priestess Jeklik (Warlock).
                case "TRLA_113": // Blood Pact: Your spells cost Health instead of Mana.
                    return (new Aura(AuraType.CONTROLLER, new Effect(GameTag.SPELLS_COST_HEALTH, EffectOperator.SET, 1)), null, null);
                case "TRLA_178": // Dark Reliquary: Whenever you discard a card, summon a random Demon.
                    return (null, new Trigger(TriggerType.DISCARD) { TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = ComplexTask.Create(
                            new RandomMinionTask(GameTag.CARDRACE, (int)Race.DEMON),
                            new SummonTask()) }, null);
                case "TRLA_179": // Hir'eek's Hunger: Whenever your hero takes damage on your turn, the enemy hero takes it instead.
                    return (null, new Trigger(TriggerType.PREDAMAGE) { TriggerSource = TriggerSource.HERO, FastExecution = true,
                        Condition = new SelfCondition(p => p.Game.CurrentPlayer == p.Controller && p.Game.CurrentEventData.EventNumber > 0),
                        SingleTask = new CustomTask((game, c, s, t, stack) => {
                            int amount = game.CurrentEventData.EventNumber;
                            game.CurrentEventData.EventNumber = 0;
                            c.Opponent.Hero.TakeDamage((IPlayable)s, amount);
                        }) }, null);

                // Hex Lord Malacrass (Mage).
                case "TRLA_128": // Jan'alai's Flame: Your Hero Power costs (0). Whenever it kills a minion, refresh it.
                    // Damage from the Hero Power that leaves a minion dying marks the power; the Inspire step, after the use has
                    // exhausted it, readies it again (as Raeth Ghostsong's Desecrate).
                    return (new Aura(AuraType.HEROPOWER, Effects.SetCost(0)), new MultiTrigger(
                        After(TriggerType.TAKE_DAMAGE, TriggerSource.ALL_MINIONS, (game, c, s, t, stack) => {
                            var power = c.Hero.HeroPower;
                            if (game.CurrentEventData?.EventSource == power && game.CurrentEventData.EventTarget is Minion hit
                                && (hit.ToBeDestroyed || hit.Health <= 0)) power[KilledWithPower] = 1;
                        }, fast: true),
                        After(TriggerType.INSPIRE, TriggerSource.FRIENDLY, (game, c, s, t, stack) => {
                            var power = c.Hero.HeroPower;
                            if (power[KilledWithPower] == 0) return;
                            power.NativeTags.Remove(KilledWithPower);
                            power.IsExhausted = false;
                        })), null);
                case "TRLA_108": // Jan'alai's Mantle: Has Spell Damage +1 for each spell in your hand.
                    return (null, MantleSync(), null);
                case "TRLA_129": // Jan'alai's Progeny: Whenever you Freeze a character, put a Frostfire into your hand.
                    return (null, After(TriggerType.FROZEN, TriggerSource.ALL, (game, c, s, t, stack) => {
                        var by = game.CurrentEventData?.EventSource;
                        if (by?.Controller == c && !c.HandZone.IsFull) Generic.AddHandPhase(c, Entity.FromCard(c, Cards.FromId(Frostfire)));
                    }), null);

                // Princess Talanji (Priest).
                case "TRLA_146": // Bwonsamdi's Tome: After you cast a spell, add a random Priest spell to your hand.
                    return (null, new Trigger(TriggerType.AFTER_CAST) { TriggerSource = TriggerSource.FRIENDLY,
                        SingleTask = ComplexTask.Create(
                            new RandomCardTask(CardType.SPELL, CardClass.PRIEST),
                            new AddStackTo(EntityType.HAND)) }, null);
                case "TRLA_147": // Bwonsamdi's Covenant: Healing enemies damages them instead (Actions.HealingRules asks
                                 // HealsHurt).
                    return (null, null, null);
                case "TRLA_114": // Bwonsamdi's Sanctum: Your Deathrattles trigger two additional times.
                    return (new Aura(AuraType.CONTROLLER, new Effect(GameTag.EXTRA_DEATHRATTLES_ADDITIONAL, EffectOperator.ADD, 2)), null, null);

                default: // The Tribal Shrine: Taunt (printed).
                    return (null, null, null);
            }
        }

        // Bottled Terror's Stealth: an aura cannot carry Stealth here, so the Shrine keeps its other minions stealthed.
        // Jan'alai's Mantle writes its SPELLPOWER tag whenever its owner's hand can change: a minion's AuraEffects has no Spell
        // Damage (an AdaptiveEffect left the printed +1), and a new aura type would renumber the snapshot schema's definition
        // type ids. PLAY_CARD runs before the played spell resolves, with the spell already out of the hand.
        private static Trigger MantleSync()
        {
            var sync = new CustomTask((game, c, s, t, stack) => {
                if (!(s is Minion shrine) || shrine.Zone != c.BoardZone || shrine.IsSilenced) return;
                int spells = c.HandZone.Count(h => h.Card.Type == CardType.SPELL);
                if (shrine.SpellPower != spells) shrine.SpellPower = spells;
            });
            Trigger On(TriggerType type, TriggerSource from) => new Trigger(type) { TriggerSource = from, EitherTurn = true,
                FastExecution = true, SingleTask = sync };
            return new MultiTrigger(On(TriggerType.ZONE, TriggerSource.ALL), On(TriggerType.PLAY_CARD, TriggerSource.ALL),
                On(TriggerType.DISCARD, TriggerSource.ALL), On(TriggerType.TURN_START, TriggerSource.ALL),
                On(TriggerType.TURN_END, TriggerSource.ALL));
        }

        private static Trigger StealthSync()
        {
            var sync = new CustomTask((game, c, s, t, stack) => {
                if (!(s is Minion shrine) || shrine.Zone != c.BoardZone || shrine.ToBeDestroyed || shrine.IsSilenced) return;
                foreach (var m in c.BoardZone.Interactable.Where(m => m != shrine && !m.HasStealth && !m.ToBeDestroyed).ToList())
                    m.HasStealth = true;
            });
            Trigger On(TriggerType type, TriggerSource from) => new Trigger(type) { TriggerSource = from, EitherTurn = true,
                FastExecution = true, SingleTask = sync };
            return new MultiTrigger(On(TriggerType.AFTER_SUMMON, TriggerSource.FRIENDLY), On(TriggerType.AFTER_ATTACK, TriggerSource.FRIENDLY),
                On(TriggerType.TURN_START, TriggerSource.ALL), On(TriggerType.TURN_END, TriggerSource.ALL));
        }

        // A fresh copy of the spell, cast by its owner (on the spell's target, or on `onto`). The copy is the Shrine's: it does not
        // set off the Shrine again.
        private static void Recast(Game game, Controller c, IEntity shrine, Spell spell, bool keepTarget, Minion onto = null)
        {
            if (spell == null || spell[GameTag.CREATOR] == shrine.Id || spell.IsSecret && c.SecretZone.IsFull) return;
            ICharacter target = onto;
            if (keepTarget && spell.CardTarget > 0)
            {
                if (!game.IdEntityDic.TryGetValue(spell.CardTarget, out var e) || !(e is ICharacter aimed)) return;
                if (aimed is Minion m && (m.Zone.Type != Zone.PLAY || m.ToBeDestroyed) || aimed is Hero h && h.ToBeDestroyed) return;
                target = aimed;
            }
            var copy = (Spell)Entity.FromCard(c, spell.Card, new EntityData { { GameTag.CREATOR, shrine.Id } });
            if (target != null) copy.CardTarget = target.Id;
            Generic.CastSpell.Invoke(c, game, copy, target, spell.ChooseOne ? Math.Max(1, spell[GameTag.CHOOSE_ONE] ) : 0);
        }

        // A random Hunter Secret that is not already active, put into play from nowhere.
        private static void HunterSecret(Game game, Controller c)
        {
            if (c.SecretZone.IsFull) return;
            var active = c.SecretZone.Select(p => p.Card.AssetId).ToHashSet();
            var options = Cards.All.Where(x => x.Collectible && x.Implemented && x.Class == CardClass.HUNTER && x.IsSecret
                && !active.Contains(x.AssetId)).ToList();
            if (options.Count == 0) return;
            var secret = (Spell)Entity.FromCard(c, options[DungeonRunCards.Pick(game, options.Count)]);
            secret.Power.Trigger?.Activate(secret);
            c.SecretZone.Add(secret);
            if (c == game.CurrentPlayer) secret.IsExhausted = true;
        }

        // ---- Hooks the engine calls ----

        // Overkill from a minion of a player with Akali's Horn or Halazzi's Hunt awake (Character.TakeDamage).
        internal static void Overkill(Game game, IPlayable source)
        {
            if (!(source is Minion attacker)) return;
            var c = attacker.Controller;
            if (Awake(c, Horn)) attacker[AttackAgain] = 1;
            if (Awake(c, Hunt))
                foreach (var card in c.HandZone.ToList())
                    Generic.AddEnchantmentBlock(game, Cards.FromId("TRLA_162e2"), attacker, card, 0, 0, 0);
        }

        // Bwonsamdi's Covenant: healing on a character whose opponent has it awake is damage (Actions.HealingRules).
        internal static bool HealsHurt(ICharacter target) =>
            target?.Controller?.Opponent != null && Awake(target.Controller.Opponent, Covenant);
    }
}
