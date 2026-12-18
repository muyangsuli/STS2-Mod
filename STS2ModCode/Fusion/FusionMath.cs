using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace STS2Mod.Fusion;

/// <summary>
/// 火堆选牌与实际合成共享材料规则。伤害保存每段的固定部分，不含动态加成、力量和附魔。
/// </summary>
public static class FusionMath
{
    /// <summary>以下词条取两张材料的并集，每种词条最多继承一次。</summary>
    private static readonly CardKeyword[] InheritableKeywords =
    [
        CardKeyword.Exhaust,
        CardKeyword.Ethereal,
        CardKeyword.Innate,
        CardKeyword.Retain,
    ];

    /// <summary>只开放已核对过完整效果的原版牌。不能仅凭 Damage、Cards、Energy 等变量推断行为。</summary>
    public static bool CanFuse(CardModel card) =>
        card is (StrikeIronclad or Bash or Bludgeon or Break or TwinStrike or IronWave
            or Conflagration or Thunderclap or Uppercut or PommelStrike
            or DefendIronclad or ShrugItOff or Impervious or Taunt or Tremble
            or BodySlam or AshenStrike or Bully or PerfectedStrike or PactsEnd or EvilEye)
        && card.IsRemovable
        && !card.Keywords.Contains(CardKeyword.Unplayable)
        && !card.Keywords.Contains(CardKeyword.Sly)
        && CostOf(card) >= 0
        && card.Enchantment is null && card.Affliction is null;

    private static bool IsDynamic(CardModel card) => card is BodySlam or AshenStrike or Bully or PerfectedStrike;

    public static int DamageOf(CardModel card) => IsDynamic(card)
        ? card.DynamicVars.CalculationBase.IntValue : Variable(card, "Damage");

    public static int BlockOf(CardModel card) => Variable(card, "Block");

    /// <summary>读取包含永久升级的基础费用，忽略临时改费。X 费仅用于排除材料。</summary>
    public static int CostOf(CardModel card) => card.EnergyCost.CostsX ? -1 : card.EnergyCost.GetWithModifiers(CostModifiers.None);

    private static int Variable(CardModel card, string name, int fallback = 0) =>
        card.DynamicVars.TryGetValue(name, out var variable) ? variable.IntValue : fallback;

    private static (int Damage, int HitCount, FusionRules Rules) CombineDamage(CardModel first, CardModel second)
    {
        int firstDamage = DamageOf(first);
        int secondDamage = DamageOf(second);
        int firstHits = Variable(first, "HitCount", 1);
        int secondHits = Variable(second, "HitCount", 1);
        int damage = firstDamage + secondDamage;
        int hits = Math.Max(firstHits, secondHits);
        FusionRules rules = FusionRules.Combine(first, second);

        if (rules.Scales)
        {
            // 动态材料的固定底伤始终保留。撞击或多段接管时只舍弃普通攻击的底伤。
            bool takeover = rules.PerBlock > 0 || hits > 1;
            bool group = first.TargetType == TargetType.AllEnemies || second.TargetType == TargetType.AllEnemies;
            if (takeover)
            {
                damage = (IsDynamic(first) ? firstDamage : 0) + (IsDynamic(second) ? secondDamage : 0);
            }

            // 折半必须等到动态值加入之后。撞击配单段群攻时完整保留格挡值。
            return (damage, hits, rules with { Halve = group && (hits > 1 || rules.PerBlock == 0) });
        }

        // 不造成伤害的材料（包括指向敌人的挑衅、战栗）不触发跨段数或单群折扣。
        if (firstDamage > 0 && secondDamage > 0)
        {
            if ((firstHits > 1) != (secondHits > 1))
            {
                damage /= 2;
            }

            if ((first.TargetType == TargetType.AllEnemies) != (second.TargetType == TargetType.AllEnemies))
            {
                damage /= 2;
            }
        }

        return (damage, hits, rules);
    }

    public static FusionResult Compute(CardModel first, CardModel second)
    {
        return Compute(first, second, 0, 0, Random.Shared);
    }

    /// <summary>
    /// 带稀有度抽取的完整计算：先按公式算基础数值，再按幕数 / 材料品质 / 保底抽档位。
    /// 附魔不在这里挑，交给 <see cref="FusionEnchantments.Apply"/> 在落卡时挂到原版附魔系统上。
    /// </summary>
    public static FusionResult Compute(CardModel first, CardModel second, int actIndex, int pity, Random rng)
    {
        if (!CanFuse(first) || !CanFuse(second))
        {
            throw new ArgumentException($"不支持的融合组合：{first.Id.Entry} + {second.Id.Entry}");
        }

        (int damage, int hitCount, FusionRules rules) = CombineDamage(first, second);
        int block = BlockOf(first) + BlockOf(second);
        int cost = Math.Clamp(CostOf(first) + CostOf(second) - 1, 0, 4);

        bool isAttack = first.Type == CardType.Attack || second.Type == CardType.Attack;
        CardType type = isAttack ? CardType.Attack : CardType.Skill;

        List<CardKeyword> keywords = InheritableKeywords
            .Where(keyword => first.Keywords.Contains(keyword) || second.Keywords.Contains(keyword))
            .ToList();

        string materialNames = $"{DisplayName(first)}+{DisplayName(second)}";

        (FusionRarity rarity, int nextPity) = FusionOdds.Roll([first.Rarity, second.Rarity], actIndex, pity, rng);
        FusionEnchant enchant = FusionEnchant.None;

        if (FusionOdds.ReadDebugOverride() is { } forced)
        {
            rarity = forced.Rarity;
            enchant = forced.Enchant;
        }

        TargetType target = ResolveTarget(first, second);
        FusionEffects effects = FusionEffects.Of(first) + FusionEffects.Of(second);

        return new FusionResult(damage, block, cost, type, keywords, materialNames, rarity, enchant, nextPity, target, effects, hitCount, rules);
    }

    /// <summary>
    /// 群体优先，其次是指定敌人，只有两张自用技能才无需选敌且只影响自己。
    /// </summary>
    public static TargetType ResolveTarget(CardModel first, CardModel second)
    {
        if (first.TargetType == TargetType.AllEnemies || second.TargetType == TargetType.AllEnemies)
        {
            return TargetType.AllEnemies;
        }

        bool singleEnemy = first.TargetType == TargetType.AnyEnemy || second.TargetType == TargetType.AnyEnemy;
        return singleEnemy ? TargetType.AnyEnemy : TargetType.Self;
    }

    /// <summary>取材料牌不带升级后缀的显示名（用于融合卡的动态卡名）。</summary>
    public static string DisplayName(CardModel card) =>
        card.TitleLocString.GetFormattedText();
}
