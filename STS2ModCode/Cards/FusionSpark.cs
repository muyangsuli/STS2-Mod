using MegaCrit.Sts2.Core.Commands;
using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.GameActions.Multiplayer;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models.CardPools;
using MegaCrit.Sts2.Core.ValueProps;
using STS2RitsuLib.Interop.AutoRegistration;
using STS2RitsuLib.Scaffolding.Content;
using STS2Mod.STS2ModCode;

namespace STS2Mod.Cards;

/// <summary>
/// M1 验证卡：融合火花。
/// 目的不是玩法，而是走通 RitsuLib 的完整内容管线：
/// 注册（RegisterCard）→ 进入卡池 → 本地化 → 立绘 → 可打出 → 可升级。
/// </summary>
/// <remarks>
/// [RegisterCard(typeof(IroncladCardPool))] 把这张牌挂到原版铁甲战士的卡池里，
/// 这样不用做新角色也能在游戏里看到它、抽到它。
/// </remarks>
[RegisterCard(typeof(IroncladCardPool))]
public sealed class FusionSpark : ModCardTemplate
{
    /// <summary>
    /// 立绘路径。res://STS2Mod 对应 pck 里的 STS2Mod/ 目录，
    /// 文件名用类名，新增卡牌时直接加同名 png 即可。
    /// </summary>
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: $"{Entry.ResPath}/images/card_portraits/{GetType().Name}.png");

    /// <summary>
    /// 基础数值。DamageVar 会自动绑定到本地化文本里的 {Damage:diff()}。
    /// </summary>
    protected override IEnumerable<DynamicVar> CanonicalVars =>
    [
        new DamageVar(6, ValueProp.Move)
    ];

    public FusionSpark() : base(
        1,
        CardType.Attack,
        CardRarity.Common,
        TargetType.AnyEnemy,
        true)
    {
    }

    /// <summary>
    /// 打出逻辑。尖塔 2 用 async/await 串行化效果，等价于尖塔 1 的 Action 队列。
    /// </summary>
    protected override async Task OnPlay(PlayerChoiceContext choiceContext, CardPlay cardPlay)
    {
        ArgumentNullException.ThrowIfNull(cardPlay.Target);

        await DamageCmd.Attack(DynamicVars.Damage.BaseValue)
            .FromCard(this, cardPlay)
            .Targeting(cardPlay.Target)
            .Execute(choiceContext);
    }

    /// <summary>升级：伤害 +3。</summary>
    protected override void OnUpgrade()
    {
        DynamicVars.Damage.UpgradeValueBy(3);
    }
}
