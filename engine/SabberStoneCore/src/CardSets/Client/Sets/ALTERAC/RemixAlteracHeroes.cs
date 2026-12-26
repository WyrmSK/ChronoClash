using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Conditions;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Identity;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    // The nine Alterac Valley heroes, Reno the Lone Ranger and the last few cards that had no definition.
    internal static class RemixAlteracHeroes
    {
        private delegate void Act(Game game, Controller me, IEntity source, IPlayable target);

        private static ISimpleTask Do(Act act) => Run((game, controller, source, target, stack) =>
            act(game, controller, source, target));

        private static Power Cry(Act act) => new Power { PowerTask = Do(act) };

        private static Trigger On(TriggerType type, Act act, TriggerSource who = TriggerSource.FRIENDLY) =>
            new Trigger(type) { TriggerSource = who, SingleTask = Do(act) };

        private static readonly Action<Card> Aimed = Needs(PlayReq.REQ_TARGET_TO_PLAY);

        private static readonly string[] Secrets =
            { "AV_113t1", "AV_113t2", "AV_113t3", "AV_113t7", "AV_113t8", "AV_113t9" };

        private static readonly string[] Invocations = { "AV_258pt", "AV_258p2", "AV_258pt3", "AV_258pt4" };

        private static readonly string[] Bullets =
            { "WW_0700p1", "WW_0700p2", "WW_0700p3", "WW_0700p4", "WW_0700p5", "WW_0700p6", "WW_0700p7" };

        private static bool Is(Card card, string id) => card.IsSameCardAs(Cards.FromId(id));

        private static void Power(Game game, Controller me, string id) =>
            new ReplaceHeroPower(Cards.FromId(id)).Process(game, me, me.Hero, null);

        // One enchantment on the player turns the powers that change every turn.
        private static void Rotate(Game game, Controller me, IEntity source)
        {
            var turner = Cards.FromId("AV_113t9e");
            if (me.AppliedEnchantments?.Any(e => e.Card.IsSameCardAs(turner)) == true) return;
            Generic.AddEnchantmentBlock(game, turner, (IPlayable)source, me);
        }

        // remix 8.68: the powers that change every turn start with the hero, whatever put it into play: their first one for those
        // that come with a blank one (Command the Elements, Bullet), and what turns them. The Battlecries start them here too.
        internal static void StartTurning(Game game, Controller me, IEntity source)
        {
            var current = me.Hero.HeroPower?.Card;
            if (current == null) return;
            var family = Is(current, "AV_258pt7") ? Invocations : Is(current, "WW_0700p") ? Bullets : null;
            if (family == null && !Is(current, "AV_207p")) return;
            if (family != null) Power(game, me, Pick(game, family));
            Rotate(game, me, source);
        }

        private static void Turn(Game game, Controller me)
        {
            var current = me.Hero.HeroPower?.Card;
            if (current == null) return;
            if (Is(current, "AV_207p")) Power(game, me, "AV_207p2");
            else if (Is(current, "AV_207p2")) Power(game, me, "AV_207p");
            else
            {
                foreach (var family in new[] { Invocations, Bullets })
                    if (family.Any(id => Is(current, id)))
                        Power(game, me, Pick(game, family.Where(id => !Is(current, id)).ToArray()));
            }
        }

        private static void Invoke(Game game, Controller me, IEntity source, string element)
        {
            if (element == "AV_258pt")
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("AV_258t6"));
            else if (element == "AV_258p2")
                foreach (var friend in me.BoardZone.Interactable.Cast<ICharacter>().Append(me.Hero).ToArray())
                    new HealTask(6, EntityType.TARGET).Process(game, me, source, (IPlayable)friend);
            else if (element == "AV_258pt3")
                Damage(source, me.Opponent.Hero, 6);
            else
                foreach (var foe in Foes(me)) Damage(source, foe, 2);
        }

        private static void Secret(Game game, Controller me, IEntity source, ISimpleTask after)
        {
            var pool = Secrets.Select(Cards.FromId)
                .Where(card => !me.SecretZone.Any(s => s.Card.IsSameCardAs(card))).ToArray();
            Discover(game, me, source, pool, ChoiceAction.CAST, after);
        }

        private static Power Trap(Trigger trigger) => new Power { Trigger = trigger };

        private static ISimpleTask Companion => Do((game, me, source, target) =>
            Summon(game, me, source, Cards.FromId(Pick(game, new[] { "NEW1_032", "NEW1_033", "NEW1_034" }))));

        private static void Bullet(Remix2019Registrar R, int dbf, string id, Act also) =>
            R.Card(dbf, id, Cry((game, me, source, target) =>
            {
                if (target is ICharacter aim) Damage(source, aim, 2);
                also(game, me, source, target);
            }), Aimed);

        internal static void Apply(Action<int, string, Action<Card>> register)
        {
            var R = new Remix2019Registrar(register);

            // The turner of the changing powers.
            R.Token(71469, "AV_113t9e", new Power { Trigger = On(TriggerType.TURN_START,
                (game, me, source, target) => Turn(game, me)) });

            // Beaststalker Tavish: two improved Secrets, one choice after the other.
            R.Card(67803, "AV_113", Cry((game, me, source, target) => Secret(game, me, source,
                Do((g, c, s, t) => Secret(g, c, s, Do((a, b, d, e) => { }))))));
            R.Card(67807, "AV_113p", new Power { PowerTask = Companion });
            R.Card(67804, "AV_113t1", Trap(new Trigger(TriggerType.ATTACK)
            {
                Condition = SelfCondition.IsProposedDefender(CardType.HERO),
                SingleTask = ComplexTask.Secret(new DamageTask(3, EntityType.ENEMIES, true))
            }));
            R.Card(67805, "AV_113t2", Trap(new Trigger(TriggerType.ATTACK)
            {
                TriggerSource = TriggerSource.OP_MINIONS,
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.TARGET, SelfCondition.IsNotDead),
                    new FlagTask(true, ComplexTask.Secret(
                        new ReturnHandTask(EntityType.TARGET),
                        new AddAuraEffect(Effects.AddCost(4), EntityType.TARGET))))
            }));
            R.Card(67808, "AV_113t3", Trap(new Trigger(TriggerType.ATTACK)
            {
                Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                    new FlagTask(true, ComplexTask.Secret(Do((game, me, source, target) =>
                    {
                        for (int i = 0; i < 3; i++) Summon(game, me, source, Cards.FromId("AV_113t3t2"));
                    }))))
            }));
            R.Keep(75069, "AV_113t3t2");
            R.Card(70207, "AV_113t7", Trap(new Trigger(TriggerType.ATTACK)
            {
                Condition = SelfCondition.IsProposedDefender(CardType.MINION),
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, SelfCondition.IsNotBoardFull),
                    new FlagTask(true, ComplexTask.Secret(Do((game, me, source, target) =>
                    {
                        if (!(game.CurrentEventData?.EventTarget is Minion hit)) return;
                        for (int i = 0; i < 2; i++)
                        {
                            Summon(game, me, source, hit.Card, born => { born.AttackDamage = 3; born.BaseHealth = 3; });
                        }
                    }))))
            }));
            R.Card(70208, "AV_113t8", Trap(new Trigger(TriggerType.TURN_START)
            {
                TriggerSource = TriggerSource.FRIENDLY,
                SingleTask = ComplexTask.Create(
                    new ConditionTask(EntityType.SOURCE, new SelfCondition(p =>
                        p.Controller.BoardZone.Interactable.Count() >= 2 && !p.Controller.BoardZone.IsFull)),
                    new FlagTask(true, ComplexTask.Secret(Companion, Companion)))
            }));
            R.Card(71468, "AV_113t9", Trap(On(TriggerType.CAST_SPELL, (game, me, source, target) =>
            {
                var secret = (Spell)source;
                if (!(game.CurrentEventData?.EventSource is Spell spell) || secret.IsCountered || spell.IsCountered) return;
                RevealSecret(secret);
                spell.IsCountered = true;
                if (spell.Controller.HandZone.IsFull) return;
                var back = Entity.FromCard(spell.Controller, spell.Card);
                spell.Controller.HandZone.Add(back);
                back.Cost = back.Cost + 2;
            }, TriggerSource.ENEMY)));

            // Magister Dawngrasp: one spell of each school cast this game, again.
            R.Card(66848, "AV_200", Cry((game, me, source, target) =>
            {
                var schools = me.PlayHistory.Select(entry => entry.SourceCard)
                    .Where(c => c.Type == CardType.SPELL && c[GameTag.SPELL_SCHOOL] > 0)
                    .GroupBy(c => c[GameTag.SPELL_SCHOOL]).Select(g => g.ToArray()).ToArray();
                foreach (var school in schools) CastCopy(game, me, source, Pick(game, school));
            }));
            R.Card(67047, "AV_200p2", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter aim)
                        Damage(source, aim, 2 + ((IPlayable)source)[GameTag.TAG_SCRIPT_DATA_NUM_2]);
                }),
                HonorableKillTask = Do((game, me, source, target) =>
                {
                    var power = (IPlayable)source;
                    power[GameTag.TAG_SCRIPT_DATA_NUM_2] += 2;
                    power[GameTag.TAG_SCRIPT_DATA_NUM_1] = 2 + power[GameTag.TAG_SCRIPT_DATA_NUM_2];
                })
            }, Aimed);

            // Rokara. The Unstoppable Force throws what it hits: here it lands as damage to the enemy hero.
            R.Card(66876, "AV_202", Cry((game, me, source, target) =>
                Equip(me, (Weapon)Entity.FromCard(me, Cards.FromId("AV_202t2")))));
            R.Card(72683, "AV_202t2", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                if (game.CurrentEventData?.EventTarget is Minion thrown)
                    Damage(source, me.Opponent.Hero, thrown.AttackDamage);
            }, TriggerSource.HERO) });
            R.Card(66877, "AV_202p", new Power
            {
                PowerTask = Do((game, me, source, target) =>
                {
                    if (target is ICharacter aim) Damage(source, aim, 2);
                }),
                HonorableKillTask = Do((game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 4))
            }, Aimed);

            // Shadowcrafter Scabbs.
            R.Card(66939, "AV_203", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game))
                    new ReturnHandTask(EntityType.TARGET).Process(game, minion.Controller, source, minion);
                for (int i = 0; i < 2; i++) Summon(game, me, source, Cards.FromId("AV_203t"));
            }));
            R.Keep(66941, "AV_203t");
            R.Card(66940, "AV_203p", Cry((game, me, source, target) =>
                Generic.AddEnchantmentBlock(game, Cards.FromId("AV_203pe"), (IPlayable)source, me)));
            R.Token(76047, "AV_203pe", new Power
            {
                Aura = new Aura(AuraType.HAND, Effects.ReduceCost(2)) { RemoveTrigger = (TriggerType.AFTER_PLAY_CARD, null) },
                Trigger = On(TriggerType.TURN_END, (game, me, source, target) => ((Enchantment)source).Remove())
            });

            // Wildheart Guff: the cap is the controller's MAXRESOURCES tag, so it can be raised to 20. "Set your maximum
            // Mana to 20" also lowers an existing higher cap (the official 30.2 fix), keeping the same amount of available
            // Mana when spent crystals are removed.
            R.Card(66953, "AV_205", Cry((game, me, source, target) =>
            {
                if (me.BaseMana > 20)
                {
                    me.UsedMana = Math.Max(0, me.UsedMana - (me.BaseMana - 20));
                    me.BaseMana = 20;
                }
                me[GameTag.MAXRESOURCES] = 20;
                Generic.ChangeManaCrystal(me, 1, false);
                Generic.Draw(me);
            }));
            R.Card(66954, "AV_205p", new Power());
            R.Card(72839, "AV_205a", Cry((game, me, source, target) =>
            {
                if (me.BaseMana >= me[GameTag.MAXRESOURCES]) return;
                Generic.ChangeManaCrystal(me, 1, false);
            }));
            R.Card(72840, "AV_205pb", Cry((game, me, source, target) => Generic.Draw(me)));

            // Lightforged Cariel.
            R.Card(67040, "AV_206", Cry((game, me, source, target) =>
            {
                foreach (var foe in Foes(me)) Damage(source, foe, 2);
                Damage(source, me.Opponent.Hero, 2);
                Equip(me, (Weapon)Entity.FromCard(me, Cards.FromId("AV_146")));
            }));
            // The half damage is asked by CombatRules; here the lost durability comes back.
            R.Card(70495, "AV_146", new Power { Trigger = On(TriggerType.AFTER_ATTACK, (game, me, source, target) =>
            {
                var shield = (Weapon)source;
                if (shield.Damage > 0) shield.Damage -= 1;
            }, TriggerSource.HERO) });
            R.Card(67041, "AV_206p", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.OfType<Minion>().ToArray();
                if (held.Length > 0) Enchant(game, source, "AV_206pe", Pick(game, held));
            }));
            R.Token(74945, "AV_206pe", new Power { Enchant = new Enchant(Effects.AttackHealth_N(4)) });

            // Xyrella.
            R.Card(67048, "AV_207", Cry((game, me, source, target) =>
            {
                foreach (var fallen in me.GraveyardZone.OfType<Minion>().Where(m => m.HasDeathrattle).ToArray())
                    fallen.ActivateTask(PowerActivation.DEATHRATTLE);
                StartTurning(game, me, source);
            }));
            R.Card(67049, "AV_207p", Cry((game, me, source, target) =>
            {
                if (target != null) new HealTask(5, EntityType.TARGET).Process(game, me, source, target);
            }), Aimed);
            R.Card(67050, "AV_207p2", Cry((game, me, source, target) =>
            {
                if (target is ICharacter aim) Damage(source, aim, 5);
            }), Aimed);

            // Bru'kan: two elements at once, then another one every turn.
            R.Card(67779, "AV_258", Cry((game, me, source, target) =>
            {
                foreach (var element in Some(game, Invocations, 2)) Invoke(game, me, source, element);
                StartTurning(game, me, source);
            }));
            R.Card(82021, "AV_258pt7", new Power());
            foreach (var (dbf, id) in new[] { (70519, "AV_258pt"), (70520, "AV_258p2"), (70521, "AV_258pt3"),
                (70522, "AV_258pt4") })
                R.Card(dbf, id, Cry((game, me, source, target) => Invoke(game, me, source, id)));
            R.Keep(70123, "AV_258t6");

            // Dreadlich Tamsin.
            R.Card(67760, "AV_316", Cry((game, me, source, target) =>
            {
                foreach (var minion in AllMinions(game)) Damage(source, minion, 3);
                new AddCardTo("AV_316t4", EntityType.DECK, 3).Process(game, me, source, null);
                for (int i = 0; i < 3; i++) Generic.Draw(me);
            }));
            R.Card(67837, "AV_316hp", Cry((game, me, source, target) =>
            {
                new AddCardTo("AV_316t4", EntityType.DECK, 1).Process(game, me, source, null);
                Generic.Draw(me);
            }));

            // Reno, Lone Ranger.
            R.Card(103471, "WW_0700", Cry((game, me, source, target) =>
            {
                if (RemixKit.StartedUnique(me))
                    foreach (var foe in Foes(me))
                        foe.Controller.SetasideZone.Add(foe.Controller.BoardZone.Remove(foe));
                StartTurning(game, me, source);
            }), RemixKit.GlowsWhenStartedUnique);
            R.Card(103472, "WW_0700p", new Power());
            Bullet(R, 103473, "WW_0700p1", (game, me, source, target) => me.UsedMana = Math.Max(0, me.UsedMana - 2));
            Bullet(R, 103474, "WW_0700p2", (game, me, source, target) => me.Hero.GainArmor((IPlayable)source, 4));
            Bullet(R, 103475, "WW_0700p3", (game, me, source, target) =>
            {
                foreach (var foe in Foes(me)) Damage(source, foe, 1);
            });
            Bullet(R, 103476, "WW_0700p4", (game, me, source, target) =>
            {
                var friends = Mine(me);
                if (friends.Length > 0) Enchant(game, source, "WW_0700p4e1", Pick(game, friends));
            });
            R.Token(103481, "WW_0700p4e1", new Power { Enchant = new Enchant(Effects.AttackHealth_N(2)) });
            Bullet(R, 103478, "WW_0700p5", (game, me, source, target) =>
                Discover(game, me, source, Remix2019.Pool(game, source, c => c.Type == CardType.SPELL),
                    ChoiceAction.HAND, Do((g, c, s, t) => { })));
            Bullet(R, 103479, "WW_0700p6", (game, me, source, target) =>
            {
                var pool = Remix2019.Pool(game, source, c => c.Type == CardType.MINION && c.Cost == 3);
                if (pool.Length > 0) Summon(game, me, source, Pick(game, pool));
            });
            Bullet(R, 104455, "WW_0700p7", (game, me, source, target) => Generic.Draw(me));

            // Rhythm and Roots: which one was chosen waits on the player until its time comes.
            R.Card(94251, "ETC_387", new Power());
            // Each choice has its own timer, so the two picks leave different traces.
            R.Card(97610, "ETC_387b", Cry((game, me, source, target) => Wait(game, me, source, 2, "WW_0700e1")));
            R.Card(97611, "ETC_387c", Cry((game, me, source, target) => Wait(game, me, source, 4, "AV_113t2e")));
            R.Keep(97612, "ETC_387bt");
            R.Keep(97613, "ETC_387ct");
            Timer(R, 103612, "WW_0700e1", "ETC_387bt");
            Timer(R, 67806, "AV_113t2e", "ETC_387ct");
        }

        private static void Timer(Remix2019Registrar R, int dbf, string id, string grown) =>
            R.Token(dbf, id, new Power { Trigger = On(TriggerType.TURN_START, (game, me, source, target) =>
            {
                var timer = (Enchantment)source;
                timer[GameTag.TAG_SCRIPT_DATA_NUM_1] -= 1;
                if (timer[GameTag.TAG_SCRIPT_DATA_NUM_1] > 0) return;
                var card = Cards.FromId(grown);
                for (int i = 0; i < 3 && !me.BoardZone.IsFull; i++)
                    Generic.SummonBlock.Invoke(game, (Minion)Entity.FromCard(me, card), -1, me.Hero);
                timer.Remove();
            }) });

        private static void Wait(Game game, Controller me, IEntity source, int turns, string enchantment)
        {
            var timer = Cards.FromId(enchantment);
            Generic.AddEnchantmentBlock(game, timer, (IPlayable)source, me);
            var added = me.AppliedEnchantments?.LastOrDefault(e => e.Card.IsSameCardAs(timer));
            if (added != null) added[GameTag.TAG_SCRIPT_DATA_NUM_1] = turns;
        }
    }
}
