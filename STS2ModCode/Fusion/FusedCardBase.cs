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

    /// <summary>从材料继承下来的结构词条位掩码（1=消耗 2=虚无 4=固有 8=保留）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedKeywordMask = new("sts2mod_fused_keyword_mask");

    /// <summary>两张材料的显示名（用于动态卡名，形如「打击+防御」）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, string> FusedMaterials = new("sts2mod_fused_materials");

    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.AnyEnemy, false)
    {
    }

    public int DamageValue => FusedDamage.GetValueOrDefault(this);

    public int BlockValue => FusedBlock.GetValueOrDefault(this);

    /// <summary>材料显示名，形如「打击+防御」；控制台直接召唤的无状态卡为空串。</summary>
    public string MaterialNames => FusedMaterials.GetValueOrDefault(this) ?? string.Empty;

    /// <summary>
    /// 动态卡名：正常融合出来的卡显示「融合·打击+防御」；
    /// 没有材料信息时（图鉴里的原型卡 / 控制台召唤）回退到本地化表里的固定名。
    /// </summary>
    public override string Title =>
        MaterialNames.Length == 0 ? base.Title : $"融合·{MaterialNames}";

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(DamageValue, ValueProp.Move),
        new BlockVar(BlockValue, ValueProp.Move),
    ];

    /// <summary>关键词位掩码与游戏词条的对应关系（与 <see cref="FusionMath"/> 的继承规则保持一致）。</summary>
    public static readonly (CardKeyword Keyword, int Bit)[] KeywordBits =
    [
        (CardKeyword.Exhaust, 1 << 0),
        (CardKeyword.Ethereal, 1 << 1),
        (CardKeyword.Innate, 1 << 2),
        (CardKeyword.Retain, 1 << 3),
    ];

    /// <summary>把状态里记录的结构词条补挂到这张卡上。幂等，构造后与读档后都可以调用。</summary>
    public void ApplyInheritedKeywords()
    {
        int mask = FusedKeywordMask.GetValueOrDefault(this);
        if (mask == 0)
        {
            return;
        }

        foreach ((CardKeyword keyword, int bit) in KeywordBits)
        {
            if ((mask & bit) != 0 && !Keywords.Contains(keyword))
            {
                AddKeyword(keyword);
            }
        }
    }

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

        // 词条是运行时挂上去的，读档后需要按掩码补回（AddKeyword 幂等）。
        ApplyInheritedKeywords();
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
