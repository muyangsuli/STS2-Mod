using System;
using MegaCrit.Sts2.Core.CardSelection;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Characters;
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

    internal static bool SupportsPlayer(Player player) =>
        player.RunState.Players.Count == 1 && player.Character is Ironclad;

    public override bool IsEnabled => SupportsPlayer(Owner)
        && !FusionUsage.UsedAt(Owner) && Owner.Deck.Cards.Count(FusionMath.CanFuse) >= 2;

    public override RestSiteOptionAssetProfile AssetProfile =>
        new($"{Entry.ResPath}/images/ui/rest_site/option_fusion.png");

    public override async Task<bool> OnSelect()
    {
        if (!IsEnabled)
        {
            return false;
        }

        CardSelectorPrefs prefs = new(new LocString("card_selection", "TO_FUSE"), 2)
        {
            Cancelable = true,
            RequireManualConfirmation = true,
        };

        List<CardModel> picked = (await CardSelectCmd.FromDeckGeneric(
            Owner, prefs, FusionMath.CanFuse)).ToList();

        if (picked.Count != 2)
        {
            return false;
        }

        // 选牌期间可能经过其他选择器；扣牌前复查，允许同名但不允许重复提交同一实例。
        if (ReferenceEquals(picked[0], picked[1]) || FusionUsage.UsedAt(Owner)
            || picked.Any(card => !Owner.Deck.Cards.Contains(card) || !FusionMath.CanFuse(card)))
        {
            Entry.Logger.Warn("[Fusion] 材料或火堆状态已变化，取消融合。");
            return false;
        }

        FusionResult result = FusionMath.Compute(
            picked[0],
            picked[1],
            Owner.RunState.CurrentActIndex,
            FusionUsage.PityOf(Owner),
            Random.Shared);
        CardModel fused;
        try
        {
            fused = FusedCardFactory.Create(Owner, result, Random.Shared);
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"[Fusion] 成品创建失败，保留材料、次数和保底。{ex}");
            return false;
        }

        await CardPileCmd.RemoveFromDeck(picked);
        CardPileAddResult added = await CardPileCmd.Add(fused, PileType.Deck);
        FusionUsage.MarkUsed(Owner, result.NextPity);

        if (added.success)
        {
            // 原版移除材料的预览约占用 0.9 秒，等它腾出位置后再居中展示成品。
            await Cmd.Wait(1f);
            CardCmd.PreviewCardPileAdd(added, 2f);
        }

        Entry.Logger.Info($"[Fusion] {picked[0].Id.Entry} + {picked[1].Id.Entry} -> {fused.Id.Entry} " +
                          $"(dmg={result.Damage}, hits={result.HitCount}, target={result.Target}, blk={result.Block}, cost={result.Cost}, " +
                          $"keywords=[{string.Join(",", result.Keywords)}], rarity={result.Rarity}, " +
                          $"enchant={fused.Enchantment?.Id.Entry ?? "None"}, nextPity={result.NextPity})");
        return true;
    }
}
