# STS2-Mod

Slay the Spire 2 内容 Mod 开发仓库（基于 [Alchyr.Sts2.Templates](https://www.nuget.org/packages/Alchyr.Sts2.Templates) 的工程骨架 + [RitsuLib](https://www.nuget.org/packages/STS2.RitsuLib) 运行时库）。

## 文档

- [HANDOFF.md](HANDOFF.md) — **当前融合规则、支持材料、数值样例、存档与调试流程**，接手先看这份
- [DEV.md](DEV.md) — 开发文档 v0.1：火堆融合 Mod 落地指南（技术路线、API 验证清单）
- [DESIGN.md](DESIGN.md) — 设计文档 v0.2：玩法与数值设计

## 环境要求

| 组件 | 版本 | 说明 |
|---|---|---|
| 游戏 | **v0.115.0** | 两人必须一致，否则引用的 `sts2.dll` 不同会导致编译/运行不一致 |
| .NET SDK | 9.0.x | `dotnet --version` 应为 9.x |
| Godot | **4.5.1 mono**（或 MegaDot） | 只有导出 `.pck` 时才需要；普通编译不需要 |
| RitsuLib | v0.6.18 | 游戏运行时依赖；`dotnet build` 时由 NuGet 包自动部署到 `mods\STS2-RitsuLib\`（也可从 Steam 创意工坊订阅） |

RitsuLib 通过 NuGet 包 `STS2.RitsuLib` 引入，构建时自动部署到游戏 `mods\STS2-RitsuLib\`，一般不需要手动下载。
（0.6.18 的 `min_game_version` 正好是 0.114.0；升级游戏版本后留意是否需要同步升级 RitsuLib。）

## 首次配置（每台机器各做一次）

1. 安装模板：

   ```
   dotnet new install Alchyr.Sts2.Templates
   ```

2. 复制本机配置模板并填写自己的路径：

   ```
   copy Directory.Build.props.example Directory.Build.props
   ```

   编辑 `Directory.Build.props`：

   - `GodotPath` → 你的 Godot/MegaDot 4.5.1 mono 可执行文件绝对路径
   - `Sts2Path` → 游戏目录（Steam 安装在默认位置时通常能自动发现，不用填）

   > `Directory.Build.props` 含机器绝对路径，已在 `.gitignore` 中，**不要提交**。

## 构建与运行

```
dotnet build
```

构建成功后会**自动**把 `STS2Mod.dll` / `STS2Mod.json` / `.pdb` 复制到游戏的 `mods\STS2Mod\`。本次融合更新包含新的描述变量和本地化键，首次安装或从旧版升级时请同步发布配套的 `.pck`。

## 打包 pck（首次安装或资源有变化时）

```
dotnet publish
```

会调用 `GodotPath` 指定的 Godot 以 headless 方式执行 `export-pack`，产出 `mods\STS2Mod\STS2Mod.pck`。

## 目录结构

```
STS2Mod.csproj            项目文件（引用游戏 sts2.dll 与 NuGet 包 STS2.RitsuLib）
STS2Mod.json              Mod 清单（id / version / min_game_version / 依赖）
Sts2PathDiscovery.props   自动发现游戏安装路径
export_presets.cfg        Godot 导出预设（export-pack 用）
project.godot             Godot 工程文件
STS2Mod/                  Mod 资源（图片、本地化 json、场景）
STS2ModCode/              C# 源码，入口在 Entry.cs
```

## 注意

- 仓库内**不要**提交：游戏本体文件（`sts2.dll`、游戏 pck）、导出模板 `.tpz`、`bin/`、`obj/`、`.godot/`、产物 `.pck`。
- 修改 `min_game_version` 需谨慎：高于对方游戏版本时，游戏会直接拒绝加载该 Mod。
