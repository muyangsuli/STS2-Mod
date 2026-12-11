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

    /// <summary>牌组里至少要有两张可移除的牌，且这个火堆还没用过融合。</summary>
    public override bool IsEnabled =>
        !FusionUsage.UsedAt(Owner) && Owner.Deck.Cards.Count(c => c.IsRemovable) >= 2;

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
            Owner, prefs, c => c.IsRemovable)).ToList();

        if (picked.Count != 2)
        {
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
