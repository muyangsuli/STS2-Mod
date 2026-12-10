using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Models.CardPools;
using STS2RitsuLib.Interop.AutoRegistration;

namespace STS2Mod.Fusion;

// 说明：CardType 和 energyCost 是构造函数参数，运行时改不了，
// 所以按「费用 0-4 × 攻击/技能」拆成 10 个薄子类。
// 这些牌注册进 TokenCardPool：不会出现在战斗奖励里，也不进图鉴。

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedAttack0 : FusedCardBase
{
    public FusedAttack0() : base(0, CardType.Attack) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedAttack1 : FusedCardBase
{
    public FusedAttack1() : base(1, CardType.Attack) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedAttack2 : FusedCardBase
{
    public FusedAttack2() : base(2, CardType.Attack) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedAttack3 : FusedCardBase
{
    public FusedAttack3() : base(3, CardType.Attack) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedAttack4 : FusedCardBase
{
    public FusedAttack4() : base(4, CardType.Attack) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedSkill0 : FusedCardBase
{
    public FusedSkill0() : base(0, CardType.Skill) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedSkill1 : FusedCardBase
{
    public FusedSkill1() : base(1, CardType.Skill) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedSkill2 : FusedCardBase
{
    public FusedSkill2() : base(2, CardType.Skill) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedSkill3 : FusedCardBase
{
    public FusedSkill3() : base(3, CardType.Skill) { }
}

[RegisterCard(typeof(TokenCardPool))]
public sealed class FusedSkill4 : FusedCardBase
{
    public FusedSkill4() : base(4, CardType.Skill) { }
}
