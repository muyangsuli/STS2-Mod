using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.Models.Cards;

namespace STS2Mod.Fusion;

/// <summary>
/// 融合卡的即时效果。保留六个存档字段，已生成的旧卡仍能按原数值结算。
/// </summary>
public readonly record struct FusionEffects(
    int Vulnerable,
    int Weak,
    int Strength,
    int Dexterity,
    int Draw,
    int Energy)
{
    public static FusionEffects None => default;

    public bool IsEmpty =>
        Vulnerable <= 0 && Weak <= 0 && Strength <= 0 && Dexterity <= 0 && Draw <= 0 && Energy <= 0;

    public static FusionEffects operator +(FusionEffects first, FusionEffects second) => new(
        first.Vulnerable + second.Vulnerable,
        first.Weak + second.Weak,
        first.Strength + second.Strength,
        first.Dexterity + second.Dexterity,
        first.Draw + second.Draw,
        first.Energy + second.Energy);

    public int Pack() =>
        Vulnerable | (Weak << 6) | (Strength << 12) | (Dexterity << 18) | (Draw << 24) | (Energy << 28);

    public static FusionEffects Unpack(int raw) => new(
        raw & 0x3F,
        (raw >> 6) & 0x3F,
        (raw >> 12) & 0x3F,
        (raw >> 18) & 0x3F,
        (raw >> 24) & 0x0F,
        (raw >> 28) & 0x07);

    /// <summary>按原版牌的实际语义取值；例如「契约终结」的 Cards 是门槛，「跃跃欲试」的 Energy 是降费。</summary>
    public static FusionEffects Of(CardModel card) => card switch
    {
        Bash or Break or Taunt or Thunderclap or Tremble =>
            None with { Vulnerable = card.DynamicVars.Vulnerable.IntValue },
        Uppercut => None with
        {
            Weak = card.DynamicVars["Power"].IntValue,
            Vulnerable = card.DynamicVars["Power"].IntValue,
        },
        PommelStrike or ShrugItOff => None with { Draw = card.DynamicVars.Cards.IntValue },
        _ => None,
    };

    /// <summary>
    /// 从"材料名"反查效果：老存档（本功能上线前融合的卡）没有效果位，
    /// 这里按卡牌标题在 <see cref="ModelDb.AllCards"/> 里找回材料，再算一遍。
    /// </summary>
    public static FusionEffects OfMaterials(string materials)
    {
        if (string.IsNullOrWhiteSpace(materials))
        {
            return None;
        }

        FusionEffects total = None;

        foreach (string rawName in materials.Split('+'))
        {
            string name = rawName.Trim();
            if (name.Length == 0)
            {
                continue;
            }

            CardModel? card = ModelDb.AllCards.FirstOrDefault(candidate =>
                string.Equals(candidate.Title, name, StringComparison.Ordinal));

            if (card is not null)
            {
                total += Of(card);
            }
        }

        return total;
    }

    /// <summary>描述与打出顺序一致，群体负面效果明确标注作用范围。</summary>
    public (string DrawLine, string EffectLine) DescriptionParts(bool allEnemies, bool hasDamageOrBlock)
    {
        if (IsEmpty)
        {
            return (string.Empty, string.Empty);
        }

        string drawLine = Draw > 0 ? Format("STS2_MOD_FUSION_DRAW", Draw) : string.Empty;
        List<string> parts = [];

        if (Strength > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_STRENGTH", Strength));
        }

        if (Energy > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_ENERGY", Energy));
        }

        if (Dexterity > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_DEXTERITY", Dexterity));
        }

        if (Weak > 0)
        {
            parts.Add(Format(allEnemies ? "STS2_MOD_FUSION_APPLY_WEAK_ALL" : "STS2_MOD_FUSION_APPLY_WEAK", Weak));
        }

        if (Vulnerable > 0)
        {
            parts.Add(Format(allEnemies ? "STS2_MOD_FUSION_APPLY_VULNERABLE_ALL" : "STS2_MOD_FUSION_APPLY_VULNERABLE", Vulnerable));
        }

        string separator = LocManager.Instance.Language == "zhs" ? string.Empty : " ";
        if (Draw > 0 && (hasDamageOrBlock || parts.Count > 0))
        {
            drawLine += separator;
        }

        string prefix = hasDamageOrBlock && parts.Count > 0 ? separator : string.Empty;
        return (drawLine, prefix + string.Join(separator, parts));
    }

    private static string Format(string key, int count)
    {
        LocString line = new("cards", key);
        line.Add("Count", count);
        return line.GetFormattedText();
    }
}
