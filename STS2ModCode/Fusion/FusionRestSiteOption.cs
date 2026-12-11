using System;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using STS2Mod.STS2ModCode;
using STS2RitsuLib.Scaffolding.Content;

namespace STS2Mod.Fusion;

/// <summary>
/// 火堆上的「融合」选项：选两张牌 → 合成一张融合卡。
/// 继承 <see cref="ModRestSiteOptionTemplate"/> 后，标题/图标都可以走 mod 自己的资源与本地化。
/// </summary>
public sealed class FusionRestSiteOption : ModRestSiteOptionTemplate
{
    public FusionRestSiteOption(Player owner) : base(owner)
    {
    }

    public override string OptionId => "FUSION";

    /// <summary>牌组里至少要有两张"可融合"的牌，且这个火堆还没用过融合。</summary>
    public override bool IsEnabled =>
        !FusionUsage.UsedAt(Owner) && Owner.Deck.Cards.Count(CanFuse) >= 2;

    /// <summary>
    /// 融合过的卡不能再当材料 —— 否则可以反复叠同一张卡，数值会滚雪球。
    /// 以后如果要做"二次融合"，只改这一个判据即可。
    /// </summary>
    private static bool CanFuse(CardModel card) => card.IsRemovable && card is not FusedCardBase;

    public override RestSiteOptionAssetProfile AssetProfile =>
        new($"{Entry.ResPath}/images/ui/rest_site/option_fusion.png");

    public override async Task<bool> OnSelect()
    {
        if (FusionUsage.UsedAt(Owner))
        {
            return false;
        }

        CardSelectorPrefs prefs = new(new LocString("card_selection", "TO_FUSE"), 2)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };

        List<CardModel> picked = (await CardSelectCmd.FromDeckGeneric(
            Owner, prefs, CanFuse)).ToList();

        if (picked.Count != 2)
        {
            return false;
        }

        // 双保险：UI 已经过滤过融合卡，这里再挡一次（控制台/脚本也可能调进来）。
        if (picked.Any(static card => card is FusedCardBase))
        {
            Entry.Logger.Info("[Fusion] refused: 融合卡不能作为融合材料");
            return false;
        }

        FusionResult result = FusionMath.Compute(
            picked[0],
            picked[1],
            Owner.RunState.CurrentActIndex,
            FusionUsage.PityOf(Owner),
            Random.Shared);
        CardModel fused = FusedCardFactory.Create(Owner, result, Random.Shared);

        await CardPileCmd.RemoveFromDeck(picked);
        await CardPileCmd.Add(fused, PileType.Deck);

        FusionUsage.MarkUsed(Owner, result.NextPity);

        Entry.Logger.Info($"[Fusion] {picked[0].Id.Entry} + {picked[1].Id.Entry} -> {fused.Id.Entry} " +
                          $"(dmg={result.Damage}, blk={result.Block}, cost={result.Cost}, " +
                          $"keywords=[{string.Join(",", result.Keywords)}], rarity={result.Rarity}, " +
                          $"enchant={result.Enchant}, nextPity={result.NextPity})");
        return true;
    }
}
