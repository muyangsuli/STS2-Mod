using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Interop;

namespace STS2Mod.STS2ModCode;

/// <summary>
/// Mod 入口。RitsuLib 的自动注册依赖这里的两个调用，缺一不可：
/// 1. EnsureGodotScriptsRegistered —— 让 pck 里的 C# 脚本能被 Godot 找到；
/// 2. RegisterModAssembly —— 扫描当前程序集里的 [RegisterCard] / [RegisterRelic] 等特性并自动注册内容。
/// </summary>
[ModInitializer(nameof(Initialize))]
public partial class Entry
{
    /// <summary>ModId 必须与 STS2Mod.json 里的 id 一致。</summary>
    public const string ModId = "STS2Mod";

    /// <summary>res://STS2Mod/... 里的 STS2Mod 是 pck 资源目录名，不是 C# namespace。</summary>
    public const string ResPath = $"res://{ModId}";

    public static Logger Logger { get; } = new(ModId, LogType.Generic);

    public static void Initialize()
    {
        var assembly = Assembly.GetExecutingAssembly();

        RitsuLibFramework.EnsureGodotScriptsRegistered(assembly, Logger);
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, assembly);

        // 需要手写 Harmony patch 时保留；RitsuLib 的内容注册不依赖它。
        new Harmony(ModId).PatchAll(assembly);

        // 火堆融合的「本局用过没有」要写进存档，槽位必须在开局前注册。
        Fusion.FusionUsage.Initialize();

        // 战斗里的手牌是 clone：DynamicVars 会跟着复制（卡面数字正确），但 SavedAttachedState 不会，
        // 所以打出去时读 state 会拿到 0，标题/词条也会掉。每次 AbstractModel.MutableClone 完成后补一份。
        STS2RitsuLib.Models.ModelCloneRegistry.For(ModId).Register(
            "fused_card_state",
            static context =>
            {
                if (context.Prototype is Fusion.FusedCardBase source
                    && context.ClonedModel is Fusion.FusedCardBase clone)
                {
                    Logger.Info($"[Fusion] clone state {source.Id.Entry} -> {clone.Id.Entry}");
                    source.CopyStateTo(clone);
                }
            });

        Logger.Info($"{ModId} initialized.");
    }
}
