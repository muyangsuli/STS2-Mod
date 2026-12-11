using System;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Models;
using STS2Mod.STS2ModCode;
namespace STS2Mod.Fusion;

/// <summary>把 <see cref="FusionResult"/> 变成一张真正的卡牌实例，并写回实例数值。</summary>
public static class FusedCardFactory
{
    public static CardModel Create(Player owner, FusionResult result, Random rng)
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

            // 指向方式：材料里有攻击/单体牌就保留选敌，全是防御这种就"对自己"、直接打出。
            fused.FusedTarget = result.Target;
            FusedCardBase.FusedTargetValue.Set(fused, (int)result.Target);
        FusedCardBase.FusedEffectValue.Set(fused, result.Effects.Pack());

            // 运行时以弱表为准（存档序列化仍靠上面的 state）。
            FusedCardBase.AttachMeta(
                fused,
                new FusedCardBase.FusionMetaData(
                    result.Damage,
                    result.Block,
                    keywordMask,
                    result.MaterialNames,
                    (int)result.Rarity,
                    result.Effects));

            fused.ApplyInheritedKeywords();

            // DynamicVars 是惰性初始化的：卡牌一创建就可能被读一次（卡面描述/图鉴），
            // 那时 state 还没挂上，拿到的会是 0。这里挂完 state 再把 BaseValue 覆盖成真实数值。
            fused.RefreshDynamicVars();

            // 附魔交给原版系统：数值加成、触发、卡面横幅、存档都由引擎负责。
            // 白卡不附魔；蓝 / 金按池子随机（受 CanEnchant 限制，例如技能牌吃不到攻击类附魔）。
            FusionEnchant enchant = FusionEnchantments.Apply(fused, result.Rarity, rng, result.Enchant);
            Entry.Logger.Info($"[Fusion] enchanted {fused.Id.Entry} with {enchant} (rarity={result.Rarity})");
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
