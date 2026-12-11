using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2Mod.Fusion;

/// <summary>融合产出的稀有度档位（白 / 蓝 / 金）。只决定附加效果，不改基础数值公式。</summary>
public enum FusionRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
}

/// <summary>融合卡上的附加效果编号。数值写在枚举名里，读档时按 int 存，改名要保持值不变。</summary>
public enum FusionEffect
{
    None = 0,

    /// <summary>B1 坚韧：数值 ×1.35。</summary>
    Sturdy = 1,

    /// <summary>B2 洞察：打出时抽 1 张牌。</summary>
    Insight = 2,

    /// <summary>B3 壁垒：打出时获得 3 点格挡。</summary>
    Bulwark = 3,

    /// <summary>B4 削弱：打出时对目标施加 1 层虚弱。</summary>
    Weaken = 4,

    /// <summary>B5 怒火：打出时获得 1 点力量（本场战斗）。</summary>
    Fury = 5,

    /// <summary>G1 凶暴：数值翻倍。</summary>
    Rampage = 6,

    /// <summary>G2 涌流：打出时抽 3 张牌。</summary>
    Torrent = 7,

    /// <summary>G3 炽焰：打出时获得 1 点能量，这张牌消耗。</summary>
    Inferno = 8,
}

/// <summary>
/// 稀有度与附加效果的抽取规则，对应 DESIGN.md §4.1 / §4.2。
/// 纯函数 + 外部传入 <see cref="Random"/>，方便以后做固定种子单测。
/// </summary>
public static class FusionOdds
{
    /// <summary>各幕基础概率（蓝 %, 金 %）。白 = 100 - 蓝 - 金。</summary>
    private static readonly decimal[,] BaseRates =
    {
        { 22m, 8m },
        { 25m, 13m },
        { 27m, 18m },
    };

    /// <summary>材料品质带来的加成上限（蓝 +15%、金 +8%）。</summary>
    private const decimal MaxQualityBonus = 15m;
    private const decimal MaxGoldQualityBonus = 8m;

    /// <summary>每次没出金，下一次金率 +12%；上限 60%。</summary>
    public const int PityStepPercent = 12;
    public const int MaxGoldPercent = 60;

    /// <summary>抽一次稀有度，返回档位与新的保底计数（出金清零，否则 +1）。</summary>
    public static (FusionRarity Rarity, int Pity) Roll(
        IReadOnlyList<CardRarity> materials,
        int actIndex,
        int pity,
        Random rng)
    {
        int row = Math.Clamp(actIndex, 0, 2);
        decimal blue = BaseRates[row, 0];
        decimal gold = BaseRates[row, 1];

        decimal blueBonus = 0m;
        decimal goldBonus = 0m;
        foreach (CardRarity rarity in materials)
        {
            if (rarity == CardRarity.Uncommon)
            {
                blueBonus += 6m;
                goldBonus += 2m;
            }
            else if (rarity == CardRarity.Rare)
            {
                blueBonus += 10m;
                goldBonus += 4m;
            }
        }

        blue += Math.Min(blueBonus, MaxQualityBonus);
        gold += Math.Min(goldBonus, MaxGoldQualityBonus);
        gold = Math.Min(gold + (Math.Max(pity, 0) * PityStepPercent), MaxGoldPercent);

        int roll = rng.Next(1, 101);
        if (roll <= gold)
        {
            return (FusionRarity.Rare, 0);
        }

        return roll <= gold + blue
            ? (FusionRarity.Uncommon, pity + 1)
            : (FusionRarity.Common, pity + 1);
    }

    /// <summary>
    /// 开发期强制档位钩子：存在 %APPDATA%\SlayTheSpire2\fusytest.txt 时，用文件里的 "稀有度,效果"
    /// （例如 "2,7"）覆盖随机结果，用来稳定地检查蓝框/金框、卡名与附加效果的渲染。
    /// 文件不存在时完全不生效。
    /// </summary>
    public static (FusionRarity Rarity, FusionEffect Effect)? ReadDebugOverride()
    {
        string path = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "SlayTheSpire2",
            "fusytest.txt");
        if (!File.Exists(path))
        {
            return null;
        }

        try
        {
            string[] parts = File.ReadAllText(path).Trim().Split(',');
            if (parts.Length < 2
                || !int.TryParse(parts[0].Trim(), out int rarity)
                || !int.TryParse(parts[1].Trim(), out int effect)
                || !Enum.IsDefined(typeof(FusionRarity), rarity)
                || !Enum.IsDefined(typeof(FusionEffect), effect))
            {
                return null;
            }

            return ((FusionRarity)rarity, (FusionEffect)effect);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>按档位抽一条附加效果：白没有，蓝从 B1-B5 里抽，金从 G1-G3 里抽。</summary>
    public static FusionEffect PickEffect(FusionRarity rarity, Random rng) => rarity switch
    {
        FusionRarity.Rare => (FusionEffect)rng.Next((int)FusionEffect.Rampage, (int)FusionEffect.Inferno + 1),
        FusionRarity.Uncommon => (FusionEffect)rng.Next((int)FusionEffect.Sturdy, (int)FusionEffect.Fury + 1),
        _ => FusionEffect.None,
    };

    /// <summary>数值类效果（坚韧 / 凶暴）在落卡时一次性乘进伤害与格挡，卡面因此直接显示最终值。</summary>
    public static (int Damage, int Block) ApplyNumericEffect(FusionEffect effect, int damage, int block) => effect switch
    {
        FusionEffect.Sturdy => ((int)Math.Round(damage * 1.35m), (int)Math.Round(block * 1.35m)),
        FusionEffect.Rampage => (damage * 2, block * 2),
        _ => (damage, block),
    };

    public static string EffectNameKey(FusionEffect effect) => $"STS2_MOD_EFFECT_{effect}.name";

    public static string EffectDescriptionKey(FusionEffect effect) => $"STS2_MOD_EFFECT_{effect}.description";
}
