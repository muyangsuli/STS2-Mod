using System;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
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

    /// <summary>指向方式（0 未知 / 1 自己 / 2 单体敌人 / 3 全体敌人），存档后要靠它还原"要不要选目标"。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedTargetValue = new("sts2mod_fused_target");

    /// <summary>从材料继承的状态类效果（易伤/虚弱/力量/敏捷，各占 6 bit）。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedEffectValue = new("sts2mod_fused_effects");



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
        FusionEffects Effects = default);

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
    public FusionMetaData ReadMeta()
    {
        string materials = FusedMaterials.GetValueOrDefault(this) ?? string.Empty;
        FusionEffects effects = FusionEffects.Unpack(FusedEffectValue.GetValueOrDefault(this));

        // 老存档（效果继承上线前融合的卡）效果位是 0：按材料名找回材料卡，补算一次并写回，
        // 这样"挑衅+防御"这类旧卡不用重新融合就能拿到易伤。
        if (effects.IsEmpty && materials.Length > 0)
        {
            effects = FusionEffects.OfMaterials(materials);
            if (!effects.IsEmpty)
            {
                FusedEffectValue.Set(this, effects.Pack());
            }
        }

        return new FusionMetaData(
            FusedDamage.GetValueOrDefault(this),
            FusedBlock.GetValueOrDefault(this),
            FusedKeywordMask.GetValueOrDefault(this),
            materials,
            FusedRarityValue.GetValueOrDefault(this),
            effects);
    }

    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.Self, false)
    {
    }

    /// <summary>
    /// 融合卡的指向方式由材料决定（见 <see cref="FusionMath.ResolveTarget"/>）：
    /// 材料里有单体攻击牌就保留"选一个敌人"，有全体牌就是"全体敌人"，都没有就是"对自己"、直接打出。
    /// 这个值只存在于实例上，所以不进 state（模板永远给 Self，落卡时由工厂改写）。
    /// </summary>
    private TargetType _fusedTarget = TargetType.Self;

    public TargetType FusedTarget
    {
        get => _fusedTarget;
        set => _fusedTarget = value;
    }

    public override TargetType TargetType => _fusedTarget;


    /// <summary>这张卡当前的融合数据：优先读实例弱表，读不到再回落 state。</summary>
    public FusionMetaData CurrentMeta => TryGetMeta(this, out FusionMetaData? meta) && meta is not null ? meta : ReadMeta();

    public int DamageValue => CurrentMeta.Damage;

    public int BlockValue => CurrentMeta.Block;

    public FusionEffects EffectsValue => CurrentMeta.Effects;

    /// <summary>材料显示名，形如「打击+防御」；控制台直接召唤的无状态卡为空串。</summary>
    public string MaterialNames => CurrentMeta.Materials;

    /// <summary>稀有度档位；控制台召唤的无状态卡是白卡。</summary>
    public FusionRarity RarityLevel => (FusionRarity)CurrentMeta.Rarity;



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

            return $"融合·{MaterialNames}";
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

    /// <summary>state 里只存数字，这里还原成枚举；0 表示老存档没存过，按卡牌类型兜底（攻击→选敌，其余→自己）。</summary>
    private TargetType DecodeTarget(int raw)
    {
        if (raw != 0)
        {
            return (TargetType)raw;
        }

        return Type == CardType.Attack ? TargetType.AnyEnemy : TargetType.Self;
    }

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

        // 指向方式跟实例走，clone 也要带上，否则防御类融合卡进战斗后又变成"必须选敌人"。
        target.FusedTarget = FusedTarget;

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

        // 指向方式只在实例上，读档时必须从 state 还原，否则攻击类融合卡读档后变成"对自己"、打不出伤害。
        _fusedTarget = DecodeTarget(FusedTargetValue.GetValueOrDefault(this));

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
            $"[Fusion] play {Id.Entry}: damage={damage}, block={block}, targetType={TargetType}, hasTarget={cardPlay.Target != null}");

        if (damage > 0)
        {
            AttackCommand attack = DamageCmd.Attack(damage).FromCard(this, cardPlay);
            attack = TargetType switch
            {
                TargetType.AllEnemies => attack.TargetingAllOpponents(Owner.Creature.CombatState),
                TargetType.AnyEnemy when cardPlay.Target is { } single => attack.Targeting(single),
                _ => attack,
            };
            await attack.Execute(choiceContext);
        }

        if (block > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
        }

        // 状态类效果：从材料继承（易伤/虚弱 打给目标，力量/敏捷 加给自己）。
        FusionEffects effects = EffectsValue;
        if (!effects.IsEmpty)
        {
            Entry.Logger.Info($"[Fusion] effects {Id.Entry}: vuln={effects.Vulnerable}, weak={effects.Weak}, " +
                              $"str={effects.Strength}, dex={effects.Dexterity}, draw={effects.Draw}, energy={effects.Energy}");

            if (effects.Strength > 0)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, effects.Strength, Owner.Creature, this);
            }

            if (effects.Draw > 0)
            {
                await CardPileCmd.Draw(choiceContext, effects.Draw, Owner);
            }

            if (effects.Energy > 0)
            {
                await PlayerCmd.GainEnergy(effects.Energy, Owner);
            }

            if (effects.Dexterity > 0)
            {
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, effects.Dexterity, Owner.Creature, this);
            }

            if (effects.Vulnerable > 0 && cardPlay.Target is { } vulnerableTarget)
            {
                await PowerCmd.Apply<VulnerablePower>(choiceContext, vulnerableTarget, effects.Vulnerable, Owner.Creature, this);
            }

            if (effects.Weak > 0 && cardPlay.Target is { } weakTarget)
            {
                await PowerCmd.Apply<WeakPower>(choiceContext, weakTarget, effects.Weak, Owner.Creature, this);
            }
        }
    }

    /// <summary>
    /// 描述模板末尾留了 <c>{EffectLine}</c> 占位：这里把"易伤/力量"等状态效果拼进去。
    /// 没有效果时填空串，模板前半句照常显示。
    /// </summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        string line = EffectsValue.ToDescriptionLine();
        description.Add("EffectLine", line);
    }

}
