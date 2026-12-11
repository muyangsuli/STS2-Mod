using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;

namespace STS2Mod.Fusion;

/// <summary>把 <see cref="FusionResult"/> 变成一张真正的卡牌实例，并写回实例数值。</summary>
public static class FusedCardFactory
{
    public static CardModel Create(Player owner, FusionResult result)
    {
        CardModel canonical = result.Type == CardType.Attack
            ? result.Cost switch
            {
                0 => ModelDb.Card<FusedAttack0>(),
                2 => ModelDb.Card<FusedAttack2>(),
                3 => ModelDb.Card<FusedAttack3>(),
                4 => ModelDb.Card<FusedAttack4>(),
                _ => ModelDb.Card<FusedAttack1>(),
            }
            : result.Cost switch
            {
                0 => ModelDb.Card<FusedSkill0>(),
                2 => ModelDb.Card<FusedSkill2>(),
                3 => ModelDb.Card<FusedSkill3>(),
                4 => ModelDb.Card<FusedSkill4>(),
                _ => ModelDb.Card<FusedSkill1>(),
            };

        CardModel card = owner.RunState.CreateCard(canonical, owner);

        if (card is FusedCardBase fused)
        {
            int keywordMask = ToMask(result.Keywords);

            FusedCardBase.FusedDamage.Set(fused, result.Damage);
            FusedCardBase.FusedBlock.Set(fused, result.Block);
            FusedCardBase.FusedMaterials.Set(fused, result.MaterialNames);
            FusedCardBase.FusedKeywordMask.Set(fused, keywordMask);
            FusedCardBase.FusedRarityValue.Set(fused, (int)result.Rarity);
            FusedCardBase.FusedEffectValue.Set(fused, (int)result.Effect);

            // 运行时以弱表为准（存档序列化仍靠上面的 state）。
            FusedCardBase.AttachMeta(
                fused,
                new FusedCardBase.FusionMetaData(
                    result.Damage,
                    result.Block,
                    keywordMask,
                    result.MaterialNames,
                    (int)result.Rarity,
                    (int)result.Effect));

            fused.ApplyInheritedKeywords();

            // DynamicVars 是惰性初始化的：卡牌一创建就可能被读一次（卡面描述/图鉴），
            // 那时 state 还没挂上，拿到的会是 0。这里挂完 state 再把 BaseValue 覆盖成真实数值。
            fused.RefreshDynamicVars();
        }

        return card;
    }

    private static int ToMask(IReadOnlyList<CardKeyword> keywords)
    {
        int mask = 0;
        foreach ((CardKeyword keyword, int bit) in FusedCardBase.KeywordBits)
        {
            if (keywords.Contains(keyword))
            {
                mask |= bit;
            }
        }

        return mask;
    }
}
