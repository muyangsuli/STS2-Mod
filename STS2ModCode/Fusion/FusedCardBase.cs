using System;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.Powers;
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

    /// <summary>稀有度档位（0 白 / 1 蓝 / 2 金），决定卡框与附加效果。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedRarityValue = new("sts2mod_fused_rarity");

    /// <summary>附加效果编号（见 <see cref="FusionEffect"/>）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedEffectValue = new("sts2mod_fused_effect");

    /// <summary>
    /// 一份融合卡的完整运行时数据。战斗里抽到的牌是引擎 clone 出来的新实例，
    /// <see cref="SavedAttachedState{TModel,TValue}"/> 能不能跟过去取决于 clone 时机（实测常常跟不上），
    /// 所以运行时一律以这张按实例挂的弱表为准，存档序列化才用 SavedAttachedState。
    /// </summary>
    public sealed record FusionMetaData(
        int Damage,
        int Block,
        int KeywordMask,
        string Materials,
        int Rarity,
        int Effect);

    /// <summary>
    /// 融合数据挂在实例字段上：引擎的 MutableClone 走的是 MemberwiseClone（浅拷贝），
    /// 这个字段会被原样带过去，正好绕开 SavedAttachedState 在 clone 上读不到的坑。
    /// </summary>
    private FusionMetaData? _metaData;

    /// <summary>把一份融合数据挂到卡牌实例上（构造后、读档后、被 clone 后都要挂）。</summary>
    public static void AttachMeta(CardModel card, FusionMetaData data)
    {
        if (card is FusedCardBase fused)
        {
            fused._metaData = data;
        }
    }

    /// <summary>从实例上取融合数据；没有则说明这是图鉴/控制台造出来的无状态卡。</summary>
    public static bool TryGetMeta(CardModel card, out FusionMetaData? data)
    {
        data = (card as FusedCardBase)?._metaData;
        return data is not null;
    }

    /// <summary>把这张卡当前的 state 读成一份运行时数据。</summary>
    public FusionMetaData ReadMeta() => new(
        FusedDamage.GetValueOrDefault(this),
        FusedBlock.GetValueOrDefault(this),
        FusedKeywordMask.GetValueOrDefault(this),
        FusedMaterials.GetValueOrDefault(this) ?? string.Empty,
        FusedRarityValue.GetValueOrDefault(this),
        FusedEffectValue.GetValueOrDefault(this));

    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.AnyEnemy, false)
    {
    }


    /// <summary>这张卡当前的融合数据：优先读实例弱表，读不到再回落 state。</summary>
    public FusionMetaData CurrentMeta => TryGetMeta(this, out FusionMetaData? meta) && meta is not null ? meta : ReadMeta();

    public int DamageValue => CurrentMeta.Damage;

    public int BlockValue => CurrentMeta.Block;

    /// <summary>材料显示名，形如「打击+防御」；控制台直接召唤的无状态卡为空串。</summary>
    public string MaterialNames => CurrentMeta.Materials;

    /// <summary>稀有度档位；控制台召唤的无状态卡是白卡。</summary>
    public FusionRarity RarityLevel => (FusionRarity)CurrentMeta.Rarity;

    /// <summary>附加效果编号；无状态卡为 None。</summary>
    public FusionEffect Effect => (FusionEffect)CurrentMeta.Effect;

    /// <summary>卡框颜色由 <see cref="CardModel.Rarity"/> 决定，覆写后金卡自动带金框。</summary>
    public override CardRarity Rarity => RarityLevel switch
    {
        FusionRarity.Rare => CardRarity.Rare,
        FusionRarity.Uncommon => CardRarity.Uncommon,
        _ => CardRarity.Common,
    };

    /// <summary>
    /// 动态卡名：正常融合出来的卡显示「融合·打击+防御」，有附加效果时再补一段，如「·凶暴」；
    /// 没有材料信息时（图鉴里的原型卡 / 控制台召唤）回退到本地化表里的固定名。
    /// </summary>
    public override string Title
    {
        get
        {
            if (MaterialNames.Length == 0)
            {
                return base.Title;
            }

            string effectName = Effect == FusionEffect.None ? string.Empty : $"·{EffectName}";
            return $"融合·{MaterialNames}{effectName}";
        }
    }

    /// <summary>附加效果的本地化名；缺表时回退到枚举名。</summary>
    public string EffectName
    {
        get
        {
            if (Effect == FusionEffect.None)
            {
                return string.Empty;
            }

            try
            {
                return new LocString("cards", FusionOdds.EffectNameKey(Effect)).GetFormattedText();
            }
            catch (Exception)
            {
                return Effect.ToString();
            }
        }
    }

    /// <summary>附加效果的描述行；缺表时给空串，卡面只显示基础描述。</summary>
    public string EffectDescription
    {
        get
        {
            if (Effect == FusionEffect.None)
            {
                return string.Empty;
            }

            try
            {
                return new LocString("cards", FusionOdds.EffectDescriptionKey(Effect)).GetFormattedText();
            }
            catch (Exception)
            {
                return string.Empty;
            }
        }
    }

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

    /// <summary>把这张卡的数值/词条/材料名/稀有度复制到另一份实例（战斗里的 clone 用）。</summary>
    public void CopyStateTo(FusedCardBase target)
    {
        FusionMetaData meta = CurrentMeta;

        FusedDamage.Set(target, meta.Damage);
        FusedBlock.Set(target, meta.Block);
        FusedKeywordMask.Set(target, meta.KeywordMask);
        FusedMaterials.Set(target, meta.Materials);
        FusedRarityValue.Set(target, meta.Rarity);
        FusedEffectValue.Set(target, meta.Effect);

        // SavedAttachedState 在 clone 上的写入实测会被引擎盖掉，运行时以这张弱表为准。
        AttachMeta(target, meta);
        target.RefreshDynamicVars();
        target.ApplyInheritedKeywords();
    }

    /// <summary>按 state 重刷 DynamicVars（构造后、克隆后、读档后都要调）。</summary>
    public void RefreshDynamicVars()
    {
        if (DynamicVars.TryGetValue(DamageVar.defaultName, out DynamicVar? damage))
        {
            damage.BaseValue = DamageValue;
        }

        if (DynamicVars.TryGetValue(BlockVar.defaultName, out DynamicVar? block))
        {
            block.BaseValue = BlockValue;
        }
    }

    /// <summary>
    /// 读档时机：<c>CardModel.FromSerializable</c> 会先把 <c>SavedProperties</c>（含我们的两个 int）填回实例，
    /// 再调用这里。DynamicVars 早在这之前就按 0 建好了，所以必须在这里把 BaseValue 再刷一遍，
    /// 否则读档后卡面显示「造成 0 点伤害」（实测踩过）。
    /// </summary>
    protected override void AfterDeserialized()
    {
        base.AfterDeserialized();

        // 读档后的实例没有弱表条目：把 state 读一遍挂进去，之后（含 clone）都走弱表。
        AttachMeta(this, ReadMeta());

        RefreshDynamicVars();

        // 词条是运行时挂上去的，读档后需要按掩码补回（AddKeyword 幂等）。
        ApplyInheritedKeywords();
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 进战斗后手上这张是 clone：DynamicVars 会被一起复制（卡面因此显示正确），
        // 但 SavedAttachedState 不随 clone 走，直接读 DamageValue/BlockValue 会拿到 0。
        // 所以结算以 DynamicVars 为准，state 只当兜底（读档时 AfterDeserialized 会把 state 刷进 DynamicVars）。
        int damage = Math.Max(DamageValue, (int)DynamicVars.Damage.BaseValue);
        int block = Math.Max(BlockValue, (int)DynamicVars.Block.BaseValue);

        if (damage <= 0 && block <= 0)
        {
            // 旧版本（M2 早期）融合出来的卡没有数值：那时 DynamicVars 还没刷、state 写成了 0/0。
            // 这种卡打出去什么也不会发生，日志里留一条，免得以为是"没伤害"的 bug。
            Entry.Logger.Warn(
                $"[Fusion] {Id.Entry} has no values (state/legacy card); playing it does nothing.");
        }

        Entry.Logger.Info(
            $"[Fusion] play {Id.Entry}: damage={damage}, block={block}, hasTarget={cardPlay.Target != null}");

        if (damage > 0 && cardPlay.Target is { } target)
        {
            await DamageCmd.Attack(damage)
                .FromCard(this, cardPlay)
                .Targeting(target)
                .Execute(choiceContext);
        }

        if (block > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }

        await TriggerEffect(choiceContext, cardPlay);
    }

    /// <summary>把附加效果那行文字塞进卡面描述（10 张融合卡的描述模板里带 {EffectText} 占位符）。</summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        description.Add("EffectText", EffectDescription);
    }

    /// <summary>执行附加效果。数值类（坚韧 / 凶暴）在落卡时已经乘进伤害与格挡，这里只处理触发类。</summary>
    private async Task TriggerEffect(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        Entry.Logger.Info(
            $"[Fusion] effect check {Id.Entry}: meta={(_metaData != null)}, hash={GetHashCode()}, effect={Effect}, rarity={RarityLevel}, materials={MaterialNames}");

        switch (Effect)
        {
            case FusionEffect.Insight:
                await CardPileCmd.Draw(choiceContext, 1m, Owner);
                break;

            case FusionEffect.Bulwark:
                await CreatureCmd.GainBlock(Owner.Creature, 3m, ValueProp.Move, cardPlay);
                break;

            case FusionEffect.Weaken when cardPlay.Target is { } weakTarget:
                await PowerCmd.Apply<WeakPower>(choiceContext, weakTarget, 1m, Owner.Creature, this);
                break;

            case FusionEffect.Fury:
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, 1m, Owner.Creature, this);
                break;

            case FusionEffect.Torrent:
                await CardPileCmd.Draw(choiceContext, 3m, Owner);
                break;

            case FusionEffect.Inferno:
                await PlayerCmd.GainEnergy(1m, Owner);

                // 炽焰：打一次就烧掉，等于一次性加速。
                if (!Keywords.Contains(CardKeyword.Exhaust))
                {
                    AddKeyword(CardKeyword.Exhaust);
                }

                break;
        }
    }
}
