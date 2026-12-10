using System;
using MegaCrit.Sts2.Core.Entities.Players;
using MegaCrit.Sts2.Core.Runs;
using STS2Mod.STS2ModCode;
using STS2RitsuLib;
using STS2RitsuLib.RunData;

namespace STS2Mod.Fusion;

/// <summary>本局融合记录（RitsuLib 的 run saved data 要求引用类型 + 无参构造）。</summary>
public sealed class FusionRunData
{
    /// <summary>上一次融合发生在第几层（TotalFloor）；-1 表示还没融合过。</summary>
    public int LastFusedFloor { get; set; } = -1;

    /// <summary>连续多少次融合没出金；出金清零。用于「下次金率 +12%」的保底。</summary>
    public int GoldPity { get; set; }
}

/// <summary>
/// 「本火堆是否已经融合过」的记录。
/// 用 RitsuLib 的 run saved data 存进本局存档，所以读档重进火堆也不能再刷一次；
/// 键用 TotalFloor，换一个火堆（换一层）就自然重置。
/// </summary>
internal static class FusionUsage
{
    private const string SlotKey = "fusion_state";

    private static RunSavedData<FusionRunData>? _slot;

    /// <summary>在 Entry.Initialize 里注册一次即可（注册要发生在开局之前）。</summary>
    public static void Initialize()
    {
        _slot = RitsuLibFramework.GetRunSavedDataStore("STS2Mod")
            .Register<FusionRunData>(SlotKey, () => new FusionRunData());
        Entry.Logger.Info("[Fusion] run saved-data slot registered.");
    }

    public static bool UsedAt(Player player)
    {
        try
        {
            RunState? state = Resolve(player);
            return state != null && _slot != null && _slot.Get(state).LastFusedFloor == player.RunState.TotalFloor;
        }
        catch (Exception ex)
        {
            // 读失败就当没融合过：宁可多给一次机会，也不要把选项禁用掉。
            Entry.Logger.Warn($"[Fusion] read usage failed: {ex.GetType().Name}: {ex.Message}");
            return false;
        }
    }

    public static void MarkUsed(Player player, int nextPity)
    {
        try
        {
            RunState? state = Resolve(player);
            if (state == null || _slot == null)
            {
                Entry.Logger.Warn("[Fusion] cannot persist usage: run saved-data slot unavailable.");
                return;
            }

            _slot.Set(state, new FusionRunData
            {
                LastFusedFloor = player.RunState.TotalFloor,
                GoldPity = Math.Max(nextPity, 0),
            });
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"[Fusion] write usage failed: {ex.GetType().Name}: {ex.Message}");
        }
    }

    /// <summary>当前保底计数（连续几次没出金）。读失败按 0 处理。</summary>
    public static int PityOf(Player player)
    {
        try
        {
            RunState? state = Resolve(player);
            return state != null && _slot != null ? _slot.Get(state).GoldPity : 0;
        }
        catch (Exception ex)
        {
            Entry.Logger.Warn($"[Fusion] read pity failed: {ex.GetType().Name}: {ex.Message}");
            return 0;
        }
    }

    private static RunState? Resolve(Player player) => player.RunState as RunState;
}
