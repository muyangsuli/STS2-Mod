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
}

/// <summary>把原版附魔按稀有度池子挂到融合卡上。</summary>
public static class FusionEnchantments
{
    /// <summary>蓝卡池：只做小幅增强。</summary>
    public static readonly (FusionEnchant Kind, int Amount)[] BluePool =
    [
        (FusionEnchant.Sharp, 3),
        (FusionEnchant.Adroit, 3),
        (FusionEnchant.Swift, 1),
        (FusionEnchant.Steady, 1),
    ];

    /// <summary>金卡池：明显改变打法。</summary>
    public static readonly (FusionEnchant Kind, int Amount)[] GoldPool =
    [
        (FusionEnchant.Instinct, 1),
        (FusionEnchant.Corrupted, 1),
        (FusionEnchant.Momentum, 3),
        (FusionEnchant.Vigorous, 4),
    ];

    /// <summary>某一档可用的附魔池；白卡为空（白卡就是纯数值，不加附魔）。</summary>
    public static IReadOnlyList<(FusionEnchant Kind, int Amount)> PoolFor(FusionRarity rarity) => rarity switch
    {
        FusionRarity.Rare => GoldPool,
        FusionRarity.Uncommon => BluePool,
        _ => Array.Empty<(FusionEnchant, int)>(),
    };

    /// <summary>
    /// 给一张卡随机挂一个该档位的原版附魔。会跳过 <see cref="EnchantmentModel.CanEnchant"/> 不通过的候选
    /// （例如技能牌吃不到「锋利」「本能」），一个都不合适就返回 <see cref="FusionEnchant.None"/>。
    /// </summary>
    /// <param name="forced">调试用：强制某个附魔（来自 fusytest.txt）。</param>
    public static FusionEnchant Apply(
        CardModel card,
        FusionRarity rarity,
        Random rng,
        FusionEnchant? forced = null)
    {
        List<(FusionEnchant Kind, int Amount)> pool = PoolFor(rarity).ToList();
        if (pool.Count == 0)
        {
            return FusionEnchant.None;
        }

        if (forced is { } forcedKind && forcedKind != FusionEnchant.None)
        {
            int amount = pool.FirstOrDefault(p => p.Kind == forcedKind).Amount;
            pool = [(forcedKind, amount <= 0 ? 1 : amount)];
        }

        Shuffle(pool, rng);

        foreach ((FusionEnchant kind, int amount) in pool)
        {
            EnchantmentModel? enchantment = Create(kind);
            if (enchantment is null || !enchantment.CanEnchant(card))
            {
                continue;
            }

            try
            {
                CardCmd.Enchant(enchantment, card, amount);
                return kind;
            }
            catch (Exception ex)
            {
                Entry.Logger.Warn($"[Fusion] enchant {kind} on {card.Id.Entry} failed: {ex.Message}");
            }
        }

        return FusionEnchant.None;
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
            return Create(kind)?.Title.GetFormattedText() ?? kind.ToString();
        }
        catch (Exception)
        {
            return kind.ToString();
        }
    }
    private static void Shuffle(List<(FusionEnchant Kind, int Amount)> pool, Random rng)
    {
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }
    }

    /// <summary>按枚举建一个可变的原版附魔实例。</summary>
    private static EnchantmentModel? Create(FusionEnchant kind) => kind switch
    {
        FusionEnchant.Sharp => ModelDb.Enchantment<Sharp>().ToMutable(),
        FusionEnchant.Adroit => ModelDb.Enchantment<Adroit>().ToMutable(),
        FusionEnchant.Swift => ModelDb.Enchantment<Swift>().ToMutable(),
        FusionEnchant.Steady => ModelDb.Enchantment<Steady>().ToMutable(),
        FusionEnchant.Instinct => ModelDb.Enchantment<Instinct>().ToMutable(),
        FusionEnchant.Corrupted => ModelDb.Enchantment<Corrupted>().ToMutable(),
        FusionEnchant.Momentum => ModelDb.Enchantment<Momentum>().ToMutable(),
        FusionEnchant.Vigorous => ModelDb.Enchantment<Vigorous>().ToMutable(),
        _ => null,
    };
}
