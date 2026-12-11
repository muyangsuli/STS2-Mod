using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;

namespace STS2Mod.Fusion;

/// <summary>
/// 融合计算器。纯函数：输入两张卡牌，输出融合卡的数值。
/// 规则（M4 版）：
/// <list type="bullet">
/// <item>伤害 = 两张牌的伤害之和；格挡 = 两张牌的格挡之和。</item>
/// <item>费用 = 两张牌费用之和 - 1（融合省下 1 点能量），夹在 0..4；X 费按 3 费折算。</item>
/// <item>类型：有攻击牌就是攻击牌，否则是技能牌。</item>
/// <item>词条：只继承两张材料“共有”的结构词条（消耗 / 虚无 / 固有 / 保留），
///       避免融合后突然多出玩家没预料到的限制。</item>
/// </list>
/// </summary>
public static class FusionMath
{
    /// <summary>X 费材料在费用计算里的折算值（X 无法直接相加，取一个中间档位）。</summary>
    public const int XCostFallback = 3;

    /// <summary>可以被融合卡继承的结构词条（不包含 不可打出 / 永恒 / 狡诈 这类特殊词条）。</summary>
    private static readonly CardKeyword[] InheritableKeywords =
    [
        CardKeyword.Exhaust,
        CardKeyword.Ethereal,
        CardKeyword.Innate,
        CardKeyword.Retain,
    ];

    /// <summary>读取一张牌的基础伤害（没有 Damage 变量就算 0）。</summary>
    public static int DamageOf(CardModel card)
    {
        int plain = Var(card, "Damage");
        if (plain != 0)
        {
            return plain;
        }

        // 计算型伤害（灰烬打击这类 CalculatedDamage + CalculationBase）拿不到 Damage，
        // 用 CalculationBase 近似，总比读出 0 强。
        return Var(card, "CalculationBase");
    }

    /// <summary>读取一张牌的基础格挡。</summary>
    public static int BlockOf(CardModel card)
    {
        int plain = Var(card, "Block");
        if (plain != 0)
        {
            return plain;
        }

        return Var(card, "CalculatedBlock") != 0 ? Var(card, "CalculationBase") : 0;
    }

    private static int Var(CardModel card, string name) =>
        card.DynamicVars.TryGetValue(name, out var v) ? (int)v.BaseValue : 0;

    /// <summary>读取一张牌的基础费用（X 费返回 -1）。</summary>
    public static int CostOf(CardModel card) =>
        card.EnergyCost.CostsX ? -1 : card.EnergyCost.Canonical;

    public static FusionResult Compute(CardModel a, CardModel b)
    {
        // 不传随机数时按「白卡」产出，方便单测与内部调用。
        return Compute(a, b, 0, 0, Random.Shared);
    }

    /// <summary>
    /// 带稀有度抽取的完整计算：先按公式算基础数值，再按幕数 / 材料品质 / 保底抽档位。
    /// 附魔不在这里挑，交给 <see cref="FusionEnchantments.Apply"/> 在落卡时挂到原版附魔系统上。
    /// </summary>
    public static FusionResult Compute(CardModel a, CardModel b, int actIndex, int pity, Random rng)
    {
        int damage = DamageOf(a) + DamageOf(b);
        int block = BlockOf(a) + BlockOf(b);

        int costA = CostOf(a);
        int costB = CostOf(b);
        int effectiveA = costA < 0 ? XCostFallback : costA;
        int effectiveB = costB < 0 ? XCostFallback : costB;
        int cost = Math.Clamp(effectiveA + effectiveB - 1, 0, 4);

        bool isAttack = a.Type == CardType.Attack || b.Type == CardType.Attack;
        CardType type = isAttack ? CardType.Attack : CardType.Skill;

        List<CardKeyword> keywords = InheritableKeywords
            .Where(k => a.Keywords.Contains(k) && b.Keywords.Contains(k))
            .ToList();

        string materialNames = $"{DisplayName(a)}+{DisplayName(b)}";

        (FusionRarity rarity, int nextPity) = FusionOdds.Roll([a.Rarity, b.Rarity], actIndex, pity, rng);
        FusionEnchant enchant = FusionEnchant.None;

        if (FusionOdds.ReadDebugOverride() is { } forced)
        {
            rarity = forced.Rarity;
            enchant = forced.Enchant;
        }

        TargetType target = ResolveTarget(a, b);
        FusionPowerEffects effects = FusionPowerEffects.Of(a) + FusionPowerEffects.Of(b);

        return new FusionResult(damage, block, cost, type, keywords, materialNames, rarity, enchant, nextPity, target, effects);
    }

    /// <summary>
    /// 融合卡的指向规则：有材料要求选目标，融合卡就保留该要求；都不要求就打成"对自己"（无需选目标）。
    /// 目前只处理单体敌人 / 全体敌人两档（多人模式的 AnyAlly 等先不管）。
    /// </summary>
    public static TargetType ResolveTarget(CardModel a, CardModel b)
    {
        bool allEnemies = a.TargetType == TargetType.AllEnemies || b.TargetType == TargetType.AllEnemies;
        if (allEnemies)
        {
            return TargetType.AllEnemies;
        }

        bool singleEnemy = IsSingleEnemy(a.TargetType) || IsSingleEnemy(b.TargetType);
        return singleEnemy ? TargetType.AnyEnemy : TargetType.Self;
    }

    private static bool IsSingleEnemy(TargetType target) =>
        target is TargetType.AnyEnemy or TargetType.RandomEnemy;

    /// <summary>取材料牌不带升级后缀的显示名（用于融合卡的动态卡名）。</summary>
    public static string DisplayName(CardModel card) =>
        card.TitleLocString.GetFormattedText();
}
