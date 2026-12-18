using MegaCrit.Sts2.Core.Combat;
using MegaCrit.Sts2.Core.Combat.History.Entries;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;
using MegaCrit.Sts2.Core.Models.Powers;

namespace STS2Mod.Fusion;

/// <summary>只存公式系数和规则，战斗中的格挡、牌数与目标状态每次打出重新读取。</summary>
public readonly record struct FusionRules(
    int PerBlock = 0, int PerExhaust = 0, int PerVulnerable = 0, int PerStrike = 0,
    int ExtraBlock = 0, int ExhaustRequired = 0, bool Halve = false, bool IsStrike = false)
{
    public bool Scales => PerBlock + PerExhaust + PerVulnerable + PerStrike > 0;

    // 各字段依次占 2、4、3、3、5、4、1、1 位。缺失字段的旧卡按 0 还原，不按显示名猜测。
    public int Pack() => PerBlock | (PerExhaust << 2) | (PerVulnerable << 6) | (PerStrike << 9)
        | (ExtraBlock << 12) | (ExhaustRequired << 17) | (Halve ? 1 << 21 : 0) | (IsStrike ? 1 << 22 : 0);

    public static FusionRules Unpack(int value) => new(value & 3, (value >> 2) & 15, (value >> 6) & 7,
        (value >> 9) & 7, (value >> 12) & 31, (value >> 17) & 15, (value & (1 << 21)) != 0, (value & (1 << 22)) != 0);

    public static FusionRules Combine(CardModel a, CardModel b)
    {
        static int Coefficient<T>(CardModel card) where T : CardModel =>
            card is T ? card.DynamicVars.ExtraDamage.IntValue : 0;
        static int Eye(CardModel card) => card is EvilEye ? card.DynamicVars.Block.IntValue : 0;
        static int Threshold(CardModel card) => card is PactsEnd ? card.DynamicVars.Cards.IntValue : 0;

        return new(
            Coefficient<BodySlam>(a) + Coefficient<BodySlam>(b),
            Coefficient<AshenStrike>(a) + Coefficient<AshenStrike>(b),
            Coefficient<Bully>(a) + Coefficient<Bully>(b),
            Coefficient<PerfectedStrike>(a) + Coefficient<PerfectedStrike>(b),
            Eye(a) + Eye(b), Math.Max(Threshold(a), Threshold(b)),
            IsStrike: a.Tags.Contains(CardTag.Strike) || b.Tags.Contains(CardTag.Strike));
    }

    public bool CanAttack(CardModel card) => ExhaustRequired == 0
        || card.Owner?.PlayerCombatState?.ExhaustPile.Cards.Count >= ExhaustRequired;

    public bool HasExtraBlock(CardModel card) => ExtraBlock > 0 && card.Owner?.Creature is { } actor
        && (card.CombatState ?? actor.CombatState) is { } combat
        && CombatManager.Instance.History.Entries.OfType<CardExhaustedEntry>()
            .Any(e => e.Actor == actor && e.HappenedThisTurn(combat));

    /// <summary>仅返回命中前的基础伤害，力量、附魔和易伤倍率统一由原版结算。</summary>
    public int Damage(CardModel card, int constant, Creature? target)
    {
        var state = card.Owner?.PlayerCombatState;
        int amount = constant;
        if (PerBlock > 0) amount += PerBlock * (card.Owner?.Creature.Block ?? 0);
        if (PerExhaust > 0) amount += PerExhaust * (state?.ExhaustPile.Cards.Count ?? 0);
        if (PerVulnerable > 0) amount += PerVulnerable * (target?.GetPowerAmount<VulnerablePower>() ?? 0);
        if (PerStrike > 0) amount += PerStrike * (state?.AllCards.Count(c => c.Tags.Contains(CardTag.Strike)) ?? 0);
        return Halve ? amount / 2 : amount;
    }
}
