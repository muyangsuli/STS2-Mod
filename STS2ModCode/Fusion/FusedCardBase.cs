using System;
using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Commands.Builders;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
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
/// 通过 <see cref="SavedAttachedState{TModel,TValue}"/> 保存融合结果，战斗克隆使用同一份不可变数据。
/// </summary>
public abstract class FusedCardBase : ModCardTemplate
{
    /// <summary>每段的固定伤害部分。动态项和动态折半标记另存于 FusedRuleValue。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedDamage = new("sts2mod_fused_damage");

    /// <summary>没有这个字段的旧卡保持原来的一段伤害，不按材料重新推算。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedHitCount = new("sts2mod_fused_hit_count");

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

    /// <summary>从材料继承的即时效果，保留原存档的打包方式。</summary>
    public static readonly SavedAttachedState<FusedCardBase, int> FusedEffectValue = new("sts2mod_fused_effects");

    public static readonly SavedAttachedState<FusedCardBase, int> FusedRuleValue = new("sts2mod_fused_rules");

    /// <summary>牌组实例和战斗克隆共享的融合数值。</summary>
    public sealed record FusionMetaData(
        int Damage,
        int Block,
        int KeywordMask,
        string Materials,
        int Rarity,
        FusionEffects Effects = default,
        int HitCount = 1,
        FusionRules Rules = default);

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
        int hitCount = FusedHitCount.GetValueOrDefault(this);

        // 旧存档的缺失整数字段也可能被读成 0。仅无段数的旧卡沿用材料名回填，避免新卡凭空获得效果。
        if (hitCount == 0 && effects.IsEmpty && materials.Length > 0)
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
            effects,
            Math.Max(1, hitCount),
            FusionRules.Unpack(FusedRuleValue.GetValueOrDefault(this)));
    }

    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.Self, false)
    {
    }

    /// <summary>
    /// 融合卡的指向方式由材料决定（见 <see cref="FusionMath.ResolveTarget"/>）：
    /// 材料里有单体攻击牌就保留"选一个敌人"，有全体牌就是"全体敌人"，都没有就是"对自己"、直接打出。
    /// 模板默认为 Self；落卡、克隆和读档时恢复实例指向。
    /// </summary>
    private TargetType _fusedTarget = TargetType.Self;

    public TargetType FusedTarget
    {
        get => _fusedTarget;
        set => _fusedTarget = value;
    }

    public override TargetType TargetType => _fusedTarget;

    // 模板可能已缓存空标签。实例按融合数据读取，避免向模板或其他克隆写入标签。
    public override IEnumerable<CardTag> Tags => _metaData?.Rules.IsStrike == true
        ? base.Tags.Union([CardTag.Strike]) : base.Tags;

    protected override bool ShouldGlowGoldInternal => _metaData?.Rules is { } rules &&
        ((rules.ExhaustRequired > 0 && rules.CanAttack(this)) || rules.HasExtraBlock(this));

    /// <summary>优先读实例字段，读不到再回落存档状态。</summary>
    public FusionMetaData CurrentMeta => TryGetMeta(this, out FusionMetaData? meta) && meta is not null ? meta : ReadMeta();

    public int DamageValue => CurrentMeta.Damage;

    public int HitCountValue => CurrentMeta.HitCount;

    public int BlockValue => CurrentMeta.Block;

    public override bool GainsBlock => BlockValue > 0;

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
    /// 动态卡名：正常融合出来的卡显示「融合·打击+防御」；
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

            LocString title = new("cards", "STS2_MOD_FUSION_TITLE");
            title.Add("Materials", MaterialNames);
            return title.GetFormattedText();
        }
    }

    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new FusionDamageVar(DamageValue),
        new HitCountVar(HitCountValue),
        new BlockVar(BlockValue, ValueProp.Move),
        new BlockVar("EyeBlock", CurrentMeta.Rules.ExtraBlock, ValueProp.Move),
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
        int mask = CurrentMeta.KeywordMask;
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

    /// <summary>新卡与克隆走同一个写入入口，避免只复制卡面数值而遗漏指向或状态。</summary>
    internal void SetFusionState(FusionMetaData meta, TargetType target)
    {
        FusedDamage.Set(this, meta.Damage);
        FusedHitCount.Set(this, meta.HitCount);
        FusedBlock.Set(this, meta.Block);
        FusedKeywordMask.Set(this, meta.KeywordMask);
        FusedMaterials.Set(this, meta.Materials);
        FusedRarityValue.Set(this, meta.Rarity);
        FusedEffectValue.Set(this, meta.Effects.Pack());
        FusedRuleValue.Set(this, meta.Rules.Pack());
        FusedTargetValue.Set(this, (int)target);
        RestoreFusionState(meta, target);
    }

    public void CopyStateTo(FusedCardBase target)
    {
        // 由空白模板创建新卡时，数据由工厂或读档填充，不提前用默认值占用存档字段。
        if (!IsCanonical)
        {
            target.SetFusionState(CurrentMeta, FusedTarget);
        }
    }

    private void RestoreFusionState(FusionMetaData meta, TargetType target)
    {
        AttachMeta(this, meta);
        FusedTarget = target;
        RefreshDynamicVars();
        ApplyInheritedKeywords();
    }

    /// <summary>按 state 重刷 DynamicVars（构造后、克隆后、读档后都要调）。</summary>
    public void RefreshDynamicVars()
    {
        DynamicVars.Damage.BaseValue = DamageValue;
        DynamicVars.HitCount.BaseValue = HitCountValue;
        DynamicVars.Block.BaseValue = BlockValue;
        DynamicVars["EyeBlock"].BaseValue = CurrentMeta.Rules.ExtraBlock;
    }

    /// <summary>
    /// 读档时机：<c>CardModel.FromSerializable</c> 会先把 <c>SavedProperties</c> 填回实例，
    /// 再调用这里。DynamicVars 早在这之前就按 0 建好了，所以必须在这里把 BaseValue 再刷一遍，
    /// 否则读档后卡面显示「造成 0 点伤害」（实测踩过）。
    /// </summary>
    protected override void AfterDeserialized()
    {
        base.AfterDeserialized();

        RestoreFusionState(ReadMeta(), DecodeTarget(FusedTargetValue.GetValueOrDefault(this)));
    }

    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        // 兼容仅有动态变量的旧战斗克隆。战斗预览值含力量与附魔，不能回填到基础值里。
        int damage = Math.Max(DamageValue, (int)DynamicVars.Damage.BaseValue);
        int block = Math.Max(BlockValue, (int)DynamicVars.Block.BaseValue);

        int hitCount = DynamicVars.HitCount.IntValue;
        FusionEffects effects = EffectsValue;
        // 自动打出的牌可能暂时不在战斗牌堆中，此时仍可通过持有者找到同一场战斗。
        var combat = CombatState ?? Owner.Creature.CombatState;
        FusionRules rules = CurrentMeta.Rules;
        bool hasAttack = damage > 0 || rules.Scales;
        if (!hasAttack && block <= 0 && effects.IsEmpty)
        {
            // 旧版本（M2 早期）融合出来的卡没有数值：那时 DynamicVars 还没刷、state 写成了 0/0。
            // 这种卡打出去什么也不会发生，日志里留一条，免得以为是"没伤害"的 bug。
            Entry.Logger.Warn(
                $"[Fusion] {Id.Entry} has no values (state/legacy card); playing it does nothing.");
        }

        Entry.Logger.Info(
            $"[Fusion] play {Id.Entry}: damage={damage}, hits={hitCount}, block={block}, targetType={TargetType}, hasTarget={cardPlay.Target != null}");

        // 先验证目标，避免无效攻击也获得抽牌。此处还不能读取动态伤害。
        if (hasAttack && !(TargetType == TargetType.AllEnemies && combat is not null
            || TargetType == TargetType.AnyEnemy && cardPlay.Target is not null))
        {
            Entry.Logger.Warn($"[Fusion] {Id.Entry} 缺少攻击目标，取消结算。");
            return;
        }

        // 仅材料自带的抽牌在这里优先执行。附魔由原版处理，所有打出与附魔结算完再移牌。
        if (effects.Draw > 0)
        {
            await CardPileCmd.Draw(choiceContext, effects.Draw, Owner);
        }

        if (Owner.Creature.IsDead)
        {
            return;
        }

        // 每次打出只在抽牌后取一次快照。契约终结未达标时跳过攻击，零格挡仍产生有效命中。
        bool extraBlock = rules.HasExtraBlock(this);
        if (hasAttack && rules.CanAttack(this))
        {
            int amount = rules.Damage(this, damage, cardPlay.Target);
            AttackCommand attack = DamageCmd.Attack(amount).WithHitCount(hitCount).FromCard(this, cardPlay);
            if (TargetType == TargetType.AllEnemies)
            {
                attack.TargetingAllOpponents(combat!);
            }
            else
            {
                attack.Targeting(cardPlay.Target!);
            }

            if (rules.PerVulnerable > 0 && TargetType == TargetType.AllEnemies)
            {
                var snapshot = combat!.HittableEnemies.ToDictionary(enemy => enemy, enemy => rules.Damage(this, damage, enemy));
                await FusionTargetDamage.Execute(cardPlay, snapshot, () => attack.Execute(choiceContext));
            }
            else
            {
                await attack.Execute(choiceContext);
            }
        }

        if (block > 0)
        {
            await CreatureCmd.GainBlock(Owner.Creature, DynamicVars.Block, cardPlay);
            if (extraBlock)
            {
                // 只重复邪眼提供的部分，让两次格挡分别受到敏捷和附魔修正。
                await CreatureCmd.GainBlock(Owner.Creature, (BlockVar)DynamicVars["EyeBlock"], cardPlay);
            }
        }

        if (!effects.IsEmpty)
        {
            Entry.Logger.Info($"[Fusion] effects {Id.Entry}: vuln={effects.Vulnerable}, weak={effects.Weak}, " +
                              $"str={effects.Strength}, dex={effects.Dexterity}, draw={effects.Draw}, energy={effects.Energy}");

            if (effects.Strength > 0)
            {
                await PowerCmd.Apply<StrengthPower>(choiceContext, Owner.Creature, effects.Strength, Owner.Creature, this);
            }

            if (effects.Energy > 0)
            {
                await PlayerCmd.GainEnergy(effects.Energy, Owner);
            }

            if (effects.Dexterity > 0)
            {
                await PowerCmd.Apply<DexterityPower>(choiceContext, Owner.Creature, effects.Dexterity, Owner.Creature, this);
            }

            // 上勾拳先虚弱再易伤；群攻没有单一 Target，攻击结束后只给仍可命中的敌人各施加一次。
            if (effects.Weak > 0 || effects.Vulnerable > 0)
            {
                IEnumerable<Creature> targets = TargetType switch
                {
                    TargetType.AllEnemies => combat?.HittableEnemies.ToArray() ?? [],
                    TargetType.AnyEnemy when cardPlay.Target is { } enemy => [enemy],
                    _ => [],
                };
                if (effects.Weak > 0)
                {
                    await PowerCmd.Apply<WeakPower>(choiceContext, targets, effects.Weak, Owner.Creature, this);
                }

                if (effects.Vulnerable > 0)
                {
                    await PowerCmd.Apply<VulnerablePower>(choiceContext, targets, effects.Vulnerable, Owner.Creature, this);
                }
            }
        }
    }

    /// <summary>
    /// 卡面按结算顺序将抽牌放在伤害和格挡之前，其他状态放在末尾。
    /// </summary>
    protected override void AddExtraArgsToDescription(LocString description)
    {
        base.AddExtraArgsToDescription(description);
        bool allEnemies = TargetType == TargetType.AllEnemies;
        description.Add("AllEnemies", allEnemies);
        description.Add("MultiHit", DynamicVars.HitCount.PreviewValue > 1);
        var rules = CurrentMeta.Rules;
        if (Type == CardType.Attack)
        {
            description.Add("DamageText", ((FusionDamageVar)DynamicVars.Damage).DamageText(this));
            description.Add("HasThreshold", rules.ExhaustRequired > 0);
            description.Add("Threshold", rules.ExhaustRequired);
            description.Add("Locked", rules.ExhaustRequired > 0 && Pile?.Type == PileType.Hand && !rules.CanAttack(this));
        }
        description.Add("HasEye", rules.ExtraBlock > 0);
        var (drawLine, effectLine) = EffectsValue.DescriptionParts(allEnemies, Type == CardType.Attack || GainsBlock);
        description.Add("DrawLine", drawLine);
        description.Add("EffectLine", effectLine);
    }
}
