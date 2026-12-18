using HarmonyLib;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Entities.RestSite;

namespace STS2Mod.Fusion;

/// <summary>
/// 把「融合」塞进火堆选项列表。
/// 原版 <see cref="RestSiteOption.Generate(Player)"/> 先生成休息/锻造，再让 Hook 修改；
/// 这里用 Harmony postfix 在最后追加一项，不覆盖其它 mod 的修改。
/// </summary>
[HarmonyPatch(typeof(RestSiteOption), nameof(RestSiteOption.Generate))]
internal static class RestSiteGeneratePatch
{
    [HarmonyPostfix]
    private static void AddFusionOption(Player player, List<RestSiteOption> __result)
    {
        if (!FusionRestSiteOption.SupportsPlayer(player) || __result.Any(option => option.OptionId == "FUSION"))
        {
            return;
        }

        __result.Add(new FusionRestSiteOption(player));
    }
}
