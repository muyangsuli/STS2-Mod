using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace STS2Mod.Fusion;

/// <summary>
/// 融合计算器。纯函数：输入两张卡牌，输出融合卡的数值。
/// 目前是第一版规则：伤害相加、格挡相加、费用取两者平均（进位）、有攻击牌就是攻击牌。
/// 后续（M3）再加 tier / 效果 / 多段攻击。
/// </summary>
public static class FusionMath
{
    /// <summary>读取一张牌的基础伤害（没有 Damage 变量就算 0）。</summary>
    public static int DamageOf(CardModel card) =>
        card.DynamicVars.TryGetValue("Damage", out var v) ? (int)v.BaseValue : 0;

    /// <summary>读取一张牌的基础格挡。</summary>
    public static int BlockOf(CardModel card) =>
        card.DynamicVars.TryGetValue("Block", out var v) ? (int)v.BaseValue : 0;

    /// <summary>读取一张牌的基础费用（X 费返回 -1）。</summary>
    public static int CostOf(CardModel card) =>
        card.EnergyCost.CostsX ? -1 : card.EnergyCost.Canonical;

    public static FusionResult Compute(CardModel a, CardModel b)
    {
        int damage = DamageOf(a) + DamageOf(b);
        int block = BlockOf(a) + BlockOf(b);

        int costA = CostOf(a);
        int costB = CostOf(b);
        int cost = costA < 0 || costB < 0
            ? 1
            : Math.Clamp((int)MathF.Ceiling((costA + costB) / 2f), 0, 4);

        bool isAttack = a.Type == CardType.Attack || b.Type == CardType.Attack;
        CardType type = isAttack ? CardType.Attack : CardType.Skill;

        return new FusionResult(damage, block, cost, type);
    }
}
