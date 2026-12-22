using System;
using System.Linq;
using SabberStoneCore.Actions;
using SabberStoneCore.Auras;
using SabberStoneCore.Enchants;
using SabberStoneCore.Enums;
using SabberStoneCore.Model;
using SabberStoneCore.Model.Entities;
using SabberStoneCore.Tasks;
using SabberStoneCore.Tasks.SimpleTasks;
using SabberStoneCore.Triggers;
using static SabberStoneCore.CardSets.Client.Sets.RemixKit;

namespace SabberStoneCore.CardSets.Client.Sets
{
    internal static partial class RemixRest
    {
        private static void Whizbang(Remix2019Registrar R)
        {
            R.Card(103530, "TOY_386", Cry((game, me, source, target) =>
            {
                var held = me.HandZone.Where(c => c != source && c is Minion && c.Card.IsRace(Race.DRAGON)).ToArray();
                if (!RemixIf.HoldingDragon(source) || held.Length == 0 || !(source is Minion whelp)) return;
                Buff(game, source, Pick(game, held), 1, 1);
                Buff(game, source, whelp, 1, 1);
            }), RemixKit.GlowsWhen(RemixIf.HoldingDragon));
            R.Card(105494, "TOY_896", Cry((game, me, source, target) =>
            {
                if (!(target is Minion other) || !(source is Minion dragon)) return;
                int attack = dragon.AttackDamage, health = dragon.Health, theirAttack = other.AttackDamage, theirHealth = other.Health;
                dragon[GameTag.ATK] = theirAttack;
                dragon[GameTag.HEALTH] = theirHealth;
                dragon.Damage = 0;
                other[GameTag.ATK] = attack;
                other[GameTag.HEALTH] = health;
                other.Damage = 0;
            }), Aim(PlayReq.REQ_TARGET_IF_AVAILABLE, PlayReq.REQ_MINION_TARGET, PlayReq.REQ_NONSELF_TARGET));
        }
    }
}
