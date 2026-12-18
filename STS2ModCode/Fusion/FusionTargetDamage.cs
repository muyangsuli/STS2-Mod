using System.Runtime.CompilerServices;
using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Hooks;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2Mod.Fusion;

/// <summary>
/// 原版群攻向所有目标传入同一个基础值。仅在含欺凌的群攻期间，按本次打出的快照
/// 替换各敌人的基础值。继续由原版处理一次群攻的附魔、力量、易伤、命中和攻击后触发。
/// </summary>
[HarmonyPatch(typeof(Hook), nameof(Hook.ModifyDamage))]
internal static class FusionTargetDamage
{
    private static readonly ConditionalWeakTable<CardPlay, Dictionary<Creature, int>> Active = new();

    internal static async Task Execute(CardPlay play, Dictionary<Creature, int> damage, Func<Task> attack)
    {
        Active.Add(play, damage);
        try
        {
            await attack();
        }
        finally
        {
            Active.Remove(play);
        }
    }

    [HarmonyPrefix]
    private static void Prefix(Creature? target, ref decimal damage, ValueProp props, CardModel? cardSource,
        CardPlay? cardPlay, ModifyDamageHookType modifyDamageHookType)
    {
        if (cardSource is FusedCardBase && target != null && cardPlay?.Card == cardSource
            && modifyDamageHookType == ModifyDamageHookType.All && props.IsPoweredAttack()
            && Active.TryGetValue(cardPlay, out var snapshot) && snapshot.TryGetValue(target, out int value))
        {
            damage = value;
        }
    }
}
