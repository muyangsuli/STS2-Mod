using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Enchantments;
using STS2Mod.STS2ModCode;
namespace STS2Mod.Fusion;

/// <summary>
/// 融合卡上要挂的原版附魔。直接用游戏自带的 <see cref="EnchantmentModel"/>：
/// 数值加成、打出时触发、卡面横幅、存档序列化全部由引擎负责，我们只负责挑一个挂上去。
/// </summary>
public enum FusionEnchant
{
    None = 0,

    /// <summary>锋利：伤害 +Amount（仅攻击牌）。</summary>
    Sharp,

    /// <summary>伶俐：打出时获得 Amount 点格挡。</summary>
    Adroit,

    /// <summary>迅速：打出时抽 Amount 张牌，只触发一次。</summary>
    Swift,

    /// <summary>稳定：获得保留。</summary>
    Steady,

    /// <summary>本能：攻击伤害 ×2。</summary>
    Instinct,

    /// <summary>腐化：攻击伤害 ×1.5，但每次打出自己掉 2 血。</summary>
    Corrupted,

    /// <summary>动量：每次打出后，这张牌的伤害再 +Amount。</summary>
    Momentum,

    /// <summary>活力：伤害 +Amount，只生效一次。</summary>
    Vigorous,

    // 新增项追加在末尾，保持旧调试编号不变。灵魂之力会移除消耗，故不纳入。
    Nimble,
    PerfectFit,
    Inky,
    Sown,
    SlumberingEssence,
    Slither,
    Glam,
    Imbued,
    Clone,
    RoyallyApproved,
}

/// <summary>把原版附魔按稀有度池子挂到融合卡上。</summary>
public static class FusionEnchantments
{
    /// <summary>蓝卡池包含数值、抽牌、费用和洗牌效果。</summary>
    public static readonly (FusionEnchant Kind, int Amount)[] BluePool =
    [
        (FusionEnchant.Sharp, 3),
        (FusionEnchant.Adroit, 3),
        (FusionEnchant.Swift, 1),
        (FusionEnchant.Steady, 1),
        (FusionEnchant.Nimble, 3),
        (FusionEnchant.PerfectFit, 1),
        (FusionEnchant.Inky, 1),
        (FusionEnchant.Sown, 1),
        (FusionEnchant.SlumberingEssence, 1),
        (FusionEnchant.Slither, 1),
    ];

    /// <summary>金卡池：明显改变打法。</summary>
    public static readonly (FusionEnchant Kind, int Amount)[] GoldPool =
    [
        (FusionEnchant.Instinct, 1),
        (FusionEnchant.Corrupted, 1),
        (FusionEnchant.Momentum, 3),
        (FusionEnchant.Vigorous, 4),
        (FusionEnchant.Glam, 1),
        (FusionEnchant.Imbued, 1),
        (FusionEnchant.Clone, 4),
        (FusionEnchant.RoyallyApproved, 1),
    ];

    /// <summary>某一档可用的附魔池；白卡为空（白卡就是纯数值，不加附魔）。</summary>
    public static IReadOnlyList<(FusionEnchant Kind, int Amount)> PoolFor(FusionRarity rarity) => rarity switch
    {
        FusionRarity.Rare => GoldPool,
        FusionRarity.Uncommon => BluePool,
        _ => Array.Empty<(FusionEnchant, int)>(),
    };

    /// <summary>先检查原版条件，再排除没有作用目标或与继承词条完全重复的附魔。</summary>
    public static bool CanApply(CardModel card, FusionEnchant kind)
    {
        if (card.Enchantment is not null || ModelFor(kind)?.CanEnchant(card) != true)
        {
            return false;
        }

        return kind switch
        {
            FusionEnchant.Inky => card.TargetType is TargetType.AnyEnemy or TargetType.AllEnemies,
            FusionEnchant.SlumberingEssence => FusionMath.CostOf(card) > 0,
            FusionEnchant.Steady => !card.Keywords.Contains(CardKeyword.Retain),
            FusionEnchant.RoyallyApproved => !card.Keywords.Contains(CardKeyword.Innate)
                || !card.Keywords.Contains(CardKeyword.Retain),
            _ => true,
        };
    }

    /// <summary>只在本档合格附魔中等概率选一次。调试指定也必须满足相同条件。</summary>
    public static FusionEnchant Apply(
        CardModel card,
        FusionRarity rarity,
        Random rng,
        FusionEnchant? forced = null)
    {
        if (rarity == FusionRarity.Common)
        {
            return FusionEnchant.None;
        }

        var eligible = PoolFor(rarity).Where(item => CanApply(card, item.Kind)).ToArray();
        if (eligible.Length == 0)
        {
            throw new InvalidOperationException($"融合牌 {card.Id.Entry} 在 {rarity} 档没有适用的附魔");
        }

        var selected = eligible.FirstOrDefault(item => item.Kind == forced);
        if (selected.Kind == FusionEnchant.None)
        {
            if (forced is not null and not FusionEnchant.None)
            {
                Entry.Logger.Warn($"[Fusion] {forced} 不适用于 {rarity} 档的 {card.Id.Entry}，改为档内随机");
            }
            selected = eligible[rng.Next(eligible.Length)];
        }

        // 仅对选中的原版模型创建实例。挂载失败时由工厂撤销成品，避免在半完成的卡上重试。
        CardCmd.Enchant(ModelFor(selected.Kind)!.ToMutable(), card, selected.Amount);
        return selected.Kind;
    }

    /// <summary>当前附魔的本地化名（日志用）；缺表时回退到枚举名。</summary>
    public static string NameOf(FusionEnchant kind)
    {
        if (kind == FusionEnchant.None)
        {
            return string.Empty;
        }

        try
        {
            return ModelFor(kind)?.Title.GetFormattedText() ?? kind.ToString();
        }
        catch (Exception)
        {
            return kind.ToString();
        }
    }

    private static EnchantmentModel? ModelFor(FusionEnchant kind) => kind switch
    {
        FusionEnchant.Sharp => ModelDb.Enchantment<Sharp>(),
        FusionEnchant.Adroit => ModelDb.Enchantment<Adroit>(),
        FusionEnchant.Swift => ModelDb.Enchantment<Swift>(),
        FusionEnchant.Steady => ModelDb.Enchantment<Steady>(),
        FusionEnchant.Instinct => ModelDb.Enchantment<Instinct>(),
        FusionEnchant.Corrupted => ModelDb.Enchantment<Corrupted>(),
        FusionEnchant.Momentum => ModelDb.Enchantment<Momentum>(),
        FusionEnchant.Vigorous => ModelDb.Enchantment<Vigorous>(),
        FusionEnchant.Nimble => ModelDb.Enchantment<Nimble>(),
        FusionEnchant.PerfectFit => ModelDb.Enchantment<PerfectFit>(),
        FusionEnchant.Inky => ModelDb.Enchantment<Inky>(),
        FusionEnchant.Sown => ModelDb.Enchantment<Sown>(),
        FusionEnchant.SlumberingEssence => ModelDb.Enchantment<SlumberingEssence>(),
        FusionEnchant.Slither => ModelDb.Enchantment<Slither>(),
        FusionEnchant.Glam => ModelDb.Enchantment<Glam>(),
        FusionEnchant.Imbued => ModelDb.Enchantment<Imbued>(),
        FusionEnchant.Clone => ModelDb.Enchantment<Clone>(),
        FusionEnchant.RoyallyApproved => ModelDb.Enchantment<RoyallyApproved>(),
        _ => null,
    };
}
