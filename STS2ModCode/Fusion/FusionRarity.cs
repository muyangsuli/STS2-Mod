using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using STS2Mod.STS2ModCode;

namespace STS2Mod.Fusion;

/// <summary>融合产出的稀有度档位（白 / 蓝 / 金）。只决定附魔档位与卡框，不改基础数值公式。</summary>
public enum FusionRarity
{
    Common = 0,
    Uncommon = 1,
    Rare = 2,
}


/// <summary>
/// 稀有度抽取规则，对应 DESIGN.md §4.1。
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
    /// 开发期强制档位钩子：在游戏根目录（或 exe 所在目录、%APPDATA%\SlayTheSpire2）
    /// 放一个 fusytest.txt，内容写 `稀有度[,附魔]`，例如 `2` 或 `2,Instinct`；
    /// 下一次融合强制产出该档位（附魔名省略时按池子随机）。
    /// </summary>
    public static (FusionRarity Rarity, FusionEnchant Enchant)? ReadDebugOverride()
    {
        string? path = DebugOverrideCandidates().FirstOrDefault(File.Exists);
        if (path is null)
        {
            return null;
        }

        try
        {
            string[] parts = File.ReadAllText(path).Trim().Split(',');
            if (parts.Length is < 1 or > 2
                || !int.TryParse(parts[0].Trim(), out int rarity)
                || !Enum.IsDefined(typeof(FusionRarity), rarity))
            {
                return null;
            }

            FusionEnchant enchant = FusionEnchant.None;
            if (parts.Length == 2
                && Enum.TryParse(parts[1].Trim(), ignoreCase: true, out FusionEnchant parsed))
            {
                enchant = parsed;
            }

            return ((FusionRarity)rarity, enchant);
        }
        catch (IOException)
        {
            return null;
        }
    }

    /// <summary>
    /// fusytest.txt 的查找顺序。Godot 的 <see cref="AppContext.BaseDirectory"/> 是
    /// `data_sts2_windows_x86_64\`，玩家更习惯把文件丢在游戏根目录，所以两处都找。
    /// </summary>
    private static IEnumerable<string> DebugOverrideCandidates()
    {
        string baseDir = AppContext.BaseDirectory;
        yield return Path.Combine(baseDir, "fusytest.txt");

        if (Directory.GetParent(baseDir) is { } parent)
        {
            yield return Path.Combine(parent.FullName, "fusytest.txt");
        }

        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        yield return Path.Combine(appData, "SlayTheSpire2", "fusytest.txt");
    }
}