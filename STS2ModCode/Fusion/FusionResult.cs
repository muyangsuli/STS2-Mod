using MegaCrit.Sts2.Core.Entities.Cards;

namespace STS2Mod.Fusion;

/// <summary>一次融合的计算结果（纯数据，不依赖 Godot / 游戏对象）。</summary>
public sealed record FusionResult(
    int Damage,
    int Block,
    int Cost,
    CardType Type,
    IReadOnlyList<CardKeyword> Keywords,
    string MaterialNames,
    FusionRarity Rarity = FusionRarity.Common,
    FusionEnchant Enchant = FusionEnchant.None,
    int NextPity = 0,
    TargetType Target = TargetType.Self,
    FusionEffects Effects = default,
    int HitCount = 1,
    FusionRules Rules = default);
