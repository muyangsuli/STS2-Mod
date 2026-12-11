using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;

namespace STS2Mod.Fusion;

/// <summary>
/// 融合卡继承下来的"状态类"效果。只做四类最常用的：易伤 / 虚弱 / 力量 / 敏捷。
/// 这四类在原版卡里都写成 <c>PowerVar&lt;T&gt;</c>（名字就是 Power 类型名），
/// 所以可以从材料的 <c>DynamicVars</c> 里直接读出来，不需要按卡 id 维护表。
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

    public static FusionEffects operator +(FusionEffects a, FusionEffects b) => new(
        a.Vulnerable + b.Vulnerable,
        a.Weak + b.Weak,
        a.Strength + b.Strength,
        a.Dexterity + b.Dexterity,
        a.Draw + b.Draw,
        a.Energy + b.Energy);

    public int Pack() =>
        Vulnerable | (Weak << 6) | (Strength << 12) | (Dexterity << 18) | (Draw << 24) | (Energy << 28);

    public static FusionEffects Unpack(int raw) => new(
        raw & 0x3F,
        (raw >> 6) & 0x3F,
        (raw >> 12) & 0x3F,
        (raw >> 18) & 0x3F,
        (raw >> 24) & 0x0F,
        (raw >> 28) & 0x07);

    /// <summary>读一张牌的 DynamicVars，挑出四类 PowerVar 的数值。</summary>
    public static FusionEffects Of(CardModel card)
    {
        int vulnerable = 0, weak = 0, strength = 0, dexterity = 0, draw = 0, energy = 0;

        foreach (DynamicVar variable in card.DynamicVars.Values)
        {

            int amount = variable.IntValue;
            if (amount <= 0)
            {
                continue;
            }

            switch (variable.Name)
            {
                case "VulnerablePower":
                    vulnerable += amount;
                    break;
                case "WeakPower":
                    weak += amount;
                    break;
                case "StrengthPower":
                    strength += amount;
                    break;
                case "DexterityPower":
                    dexterity += amount;
                    break;
                case "Cards":
                    draw += amount;
                    break;
                case "Energy":
                    energy += amount;
                    break;
            }
        }

        return new FusionEffects(vulnerable, weak, strength, dexterity, Math.Min(draw, 6), Math.Min(energy, 3));
    }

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

    /// <summary>描述行：按「己方在前、敌方在后」拼成一段，交给 <c>{EffectLine}</c> 占位符。</summary>
    public string ToDescriptionLine()
    {
        List<string> parts = [];

        if (Strength > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_STRENGTH", Strength));
        }

        if (Dexterity > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_DEXTERITY", Dexterity));
        }

        if (Vulnerable > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_APPLY_VULNERABLE", Vulnerable));
        }

        if (Weak > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_APPLY_WEAK", Weak));
        }

        if (Draw > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_DRAW", Draw));
        }

        if (Energy > 0)
        {
            parts.Add(Format("STS2_MOD_FUSION_GAIN_ENERGY", Energy));
        }

        return parts.Count == 0 ? string.Empty : string.Concat(parts);
    }

    private static string Format(string key, int count)
    {
        LocString line = new("cards", key);
        line.Add("Count", count);
        return line.GetFormattedText();
    }
}
