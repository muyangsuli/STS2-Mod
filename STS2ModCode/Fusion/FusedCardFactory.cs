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

        var fused = (FusedCardBase)owner.RunState.CreateCard(canonical, owner);
        try
        {
            int keywordMask = ToMask(result.Keywords);

            fused.SetFusionState(new FusedCardBase.FusionMetaData(
                result.Damage,
                result.Block,
                keywordMask,
                result.MaterialNames,
                (int)result.Rarity,
                result.Effects,
                result.HitCount,
                result.Rules), result.Target);

            // 附魔交给原版系统：数值加成、触发、卡面横幅、存档都由引擎负责。
            // 白卡不附魔；蓝 / 金按池子随机（受 CanEnchant 限制，例如技能牌吃不到攻击类附魔）。
            FusionEnchant enchant = FusionEnchantments.Apply(fused, result.Rarity, rng, result.Enchant);
            Entry.Logger.Info($"[Fusion] enchanted {fused.Id.Entry} with {enchant} (rarity={result.Rarity})");
            return fused;
        }
        catch
        {
            // 创建时已经登记到本局。失败时只撤销尚未入牌组的成品。
            owner.RunState.RemoveCard(fused);
            throw;
        }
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
