using MegaCrit.Sts2.Core.Entities.Cards;
using MegaCrit.Sts2.Core.Entities.Creatures;
using MegaCrit.Sts2.Core.Localization;
using MegaCrit.Sts2.Core.Localization.DynamicVars;
using MegaCrit.Sts2.Core.Models;
using MegaCrit.Sts2.Core.ValueProps;

namespace STS2Mod.Fusion;

/// <summary>动态预览仅修改显示值。实际攻击始终在抽牌后重新计算。</summary>
internal sealed class FusionDamageVar(int damage) : DamageVar(damage, ValueProp.Move)
{
    private int? _rangeEnd;

    public override void UpdateCardPreview(CardModel card, CardPreviewMode mode, Creature? target, bool runGlobalHooks)
    {
        _rangeEnd = null;
        var fused = (FusedCardBase)card;
        FusionRules rules = fused.CurrentMeta.Rules;
        if (!rules.Scales || !runGlobalHooks)
        {
            base.UpdateCardPreview(card, mode, target, runGlobalHooks);
            return;
        }

        // 用临时变量调用原版预览，避免把战斗中的数值写回基础伤害。
        DamageVar Preview(Creature? enemy)
        {
            var value = new DamageVar(rules.Damage(card, IntValue, enemy), Props);
            value.UpdateCardPreview(card, mode, enemy, true);
            return value;
        }

        DamageVar shown;
        if (rules.PerVulnerable > 0 && card.TargetType == TargetType.AllEnemies
            && card.CombatState?.HittableEnemies is { Count: > 0 } enemies)
        {
            var values = enemies.Select(Preview).OrderBy(value => value.PreviewValue).ToArray();
            shown = values[0];
            if ((int)shown.PreviewValue != (int)values[^1].PreviewValue)
                _rangeEnd = (int)values[^1].PreviewValue;
        }
        else
        {
            shown = Preview(target);
        }

        EnchantedValue = shown.EnchantedValue;
        PreviewValue = shown.PreviewValue;
    }

    public string DamageText(FusedCardBase card)
    {
        string shown = _rangeEnd is { } end ? $"{(int)PreviewValue}–{end}" : ToHighlightedString(false);
        var rules = card.CurrentMeta.Rules;
        if (!rules.Scales) return shown;

        // 牌组中没有战斗状态，直接显示公式。手牌中同时显示实时预览和取值依据。
        List<string> terms = [];
        if (IntValue != 0) terms.Add(IntValue.ToString());
        void AddTerm(string key, int coefficient)
        {
            if (coefficient == 0) return;
            string name = new LocString("cards", "STS2_MOD_FUSION_" + key).GetFormattedText();
            terms.Add(coefficient == 1 ? name : $"{coefficient}×{name}");
        }
        AddTerm("BLOCK_VALUE", rules.PerBlock);
        AddTerm("EXHAUST_COUNT", rules.PerExhaust);
        AddTerm("VULNERABLE_COUNT", rules.PerVulnerable);
        AddTerm("STRIKE_COUNT", rules.PerStrike);
        string formula = string.Join(" + ", terms);
        if (rules.Halve) formula = $"⌊({formula})÷2⌋";
        return card.Pile?.Type is PileType.Hand or PileType.Play ? $"{shown} ({formula})" : formula;
    }
}
