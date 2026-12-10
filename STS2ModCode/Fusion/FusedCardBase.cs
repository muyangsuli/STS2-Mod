using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;
using STS2Mod.STS2ModCode;
using STS2RitsuLib.Scaffolding.Content;
using STS2RitsuLib.Utils;

namespace STS2Mod.Fusion;

/// <summary>
/// 所有融合卡的基类。
/// 数值不写在类里，而是挂在实例上的 <see cref="SavedAttachedState{TModel,TValue}"/>：
/// 这样两个整数就能随存档一起序列化，读档后卡面数值不变（M3 的存档往返验证点）。
/// </summary>
public abstract class FusedCardBase : ModCardTemplate
{
    /// <summary>融合卡的伤害（保存在卡牌实例上）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedDamage = new("sts2mod_fused_damage");

    /// <summary>融合卡的格挡（保存在卡牌实例上）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedBlock = new("sts2mod_fused_block");

    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.AnyEnemy, false)
    {
    }

    public int DamageValue => FusedDamage.GetValueOrDefault(this);

    public int BlockValue => FusedBlock.GetValueOrDefault(this);

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(DamageValue, ValueProp.Move),
        new BlockVar(BlockValue, ValueProp.Move),
    ];

    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/card_portraits/{(Type == CardType.Attack ? "fused_attack" : "fused_skill")}.png");

    /// <summary>
    /// 读档时机：<c>CardModel.FromSerializable</c> 会先把 <c>SavedProperties</c>（含我们的两个 int）填回实例，
    /// 再调用这里。DynamicVars 早在这之前就按 0 建好了，所以必须在这里把 BaseValue 再刷一遍，
    /// 否则读档后卡面显示「造成 0 点伤害」（实测踩过）。
    /// </summary>
    protected override void AfterDeserialized()
    {
        base.AfterDeserialized();

        if (DynamicVars.TryGetValue(DamageVar.defaultName, out DynamicVar? damage))
        {
            damage.BaseValue = DamageValue;
        }

        if (DynamicVars.TryGetValue(BlockVar.defaultName, out DynamicVar? block))
        {
            block.BaseValue = BlockValue;
        }
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        if (DamageValue > 0 && cardPlay.Target is { } target)
        {
            await DamageCmd.Attack(DamageValue)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .Execute(choiceContext);
        }

        if (BlockValue > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }
    }
}
