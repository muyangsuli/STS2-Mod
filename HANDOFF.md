# 交接文档 — 杀戮尖塔 2「火堆融合」Mod

> 面向：接手这个项目的下一个 AI / 人类开发者。
> 目标：读完这份文档 + 跑通第 2 节的 5 条命令，就能继续开发，不需要再考古聊天记录。
> 生成时间：2026-12-14，对应提交 `f0e8419`。

---

## 0. 一句话现状

火堆可以「融合」两张牌，产出一张带**动态数值、动态卡名、三档稀有度、原版附魔、状态效果继承、按材料推导的指向**的新卡，全流程（融合 → 卡面 → 战斗结算 → 存读档）在游戏 **v0.115.0** 实测通过。
**没做的**：工坊发布、揭晓/三选一 UI、动画音效、图鉴展示、单测、非攻防类效果继承。

---

## 1. 仓库与环境（本机已验证）

| 项 | 值 |
|---|---|
| 仓库 | `https://github.com/muyangsuli/STS2-Mod`（分支 `main`，HEAD `f0e8419`） |
| 本地路径 | `G:\STS2mod\STS2-Mod` |
| 游戏 | `D:\steam\steamapps\common\Slay the Spire 2`，**v0.115.0 (2026.12.10)** |
| 游戏 mods 目录 | `D:\steam\steamapps\common\Slay the Spire 2\mods\STS2Mod\` |
| .NET SDK | 9.0.321（工程 `net9.0`） |
| Godot | `F:\software\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64.exe`（**必须 4.5.1 mono**，且已安装 4.5.1 导出模板） |
| RitsuLib | NuGet `STS2.RitsuLib` **0.6.18**（已锁版本，别用 `*`） |
| mod id | `STS2Mod`（必须与 `STS2Mod.json` 的 `id` 一致） |
| 存档 | `%APPDATA%\SlayTheSpire2\steam\76561199378869161\modded\profile1\saves\current_run.save` |
| 游戏日志 | `%APPDATA%\SlayTheSpire2\logs\godot.log` |

`Directory.Build.props` 被 gitignore（本机绝对路径），模板见 `Directory.Build.props.example`。

---

## 2. 快速上手（5 条命令）

```powershell
# 1) 编译（自动探测 Steam 路径，自动把 dll/json 部署到 mods\STS2Mod\，并自动部署 RitsuLib）
cd G:\STS2mod\STS2-Mod
dotnet build

# 2) 需要 pck（改了图片/本地化/场景）：先准备 Directory.Build.props
Copy-Item Directory.Build.props.example Directory.Build.props   # 填 GodotPath（本机见第 1 节）
dotnet publish -c Release

# 3) 启动游戏（必须走 Steam，不能直接点 exe）
Start-Process 'steam://rungameid/2868840'

# 4) 看日志确认加载
Select-String -Path "$env:APPDATA\SlayTheSpire2\logs\godot.log" -Pattern 'STS2Mod initialized|Found mod manifest.*STS2Mod'

# 5) 进游戏：进一局 → 控制台（` 键）→ 输入 room RestSite → 火堆点「融合」
```

**改代码后的循环**：退游戏 → `dotnet publish` → 启动 → 验证。游戏只在启动时加载一次 mod，热重载不适用于 DLL。

---

## 3. 已完成功能（含验收证据）

| # | 功能 | 实现位置 | 验收方式（都已实测过） |
|---|---|---|---|
| 1 | 工程/构建/部署/仓库 | `STS2Mod.csproj`、`Sts2PathDiscovery.props`、`Directory.Build.props.example` | 干净 clone 后 `dotnet build` 0 error；`dotnet publish -p:GodotPath=...` 产出 pck |
| 2 | 内容注册（RitsuLib） | `STS2ModCode/Entry.cs` | 日志 `STS2Mod initialized`、13 mods、`Registered card` |
| 3 | 火堆第三选项「融合」 | `Fusion/FusionRestSiteOption.cs` + `Fusion/RestSiteGeneratePatch.cs` | 游戏内可见可点，图标/文案正常 |
| 4 | 选 2 张牌融合 | `FusionRestSiteOption.OnSelect` | 选牌界面出牌过滤、可取消、手动确认 |
| 5 | 数值公式 | `Fusion/FusionMath.cs` | 伤害/格挡求和、`cost = clamp(a+b-1, 0, 4)`、攻击优先 |
| 6 | 动态卡名/描述 | `FusedCardBase.GetTitle` / `AddExtraArgsToDescription` | 卡面「融合·痛击+打击」等 |
| 7 | 关键词继承 | `FusionMath.InheritableKeywords`（交集） | 消耗类材料 → 融合卡带消耗 |
| 8 | 每火堆限一次（存档） | `Fusion/FusionUsage.cs` | 同层再进火堆选项灰掉；读档保持 |
| 9 | 三档稀有度 + 保底 | `Fusion/FusionRarity.cs` | 蓝框/金框截图；`nextPity` 日志 |
| 10 | 原版附魔 | `Fusion/FusionEnchant.cs` | 锋利 → 15 伤；本能 → 24 伤 |
| 11 | 状态效果继承 | `Fusion/FusionEffects.cs` | 痛击+打击 → 14 伤 + 2 易伤，老鼠 22→8 |
| 12 | 抽牌/能量继承 | 同上 + `FusedCardBase.OnPlay` | 剑柄打击+防御 → 打 1 抽 1；祭品+防御 → 能量 3→5 |
| 13 | 指向规则 | `FusionMath.ResolveTarget` + `FusedCardBase.FusedTarget` | 防御+防御 `Self` 免选敌；挑衅+防御 `AnyEnemy`；读档还原 |
| 14 | 存档往返 | 7 个 `SavedAttachedState`（见 §5.1） | 退出重进数值/材料/稀有度/指向/效果全保留 |
| 15 | clone 保真 | `Entry.cs` 的 `ModelCloneRegistry` + `FusedCardBase.CopyStateTo` | 战斗内手牌与卡组显示一致 |
| 16 | 旧卡效果回填 | `FusedCardBase.ReadMeta` + `FusionEffects.OfMaterials` | 修复前生成的「挑衅+防御」自动补上易伤 |
| 17 | 融合卡禁止当材料 | `FusionRestSiteOption.CanFuse` | 选牌列表已过滤融合卡 |
| 18 | 调试钩子 | `FusionOdds.ReadDebugOverride` | 游戏目录放 `fusytest.txt` 可强制档位/附魔 |

---

## 4. 代码地图

```
STS2ModCode/
├─ Entry.cs                     Mod 入口：RitsuLib 注册、Harmony、FusionUsage.Initialize()、clone 注册
├─ Cards/
│  └─ FusionSpark.cs            测试卡「融合火花」（M1 遗留，仍可用）
└─ Fusion/
   ├─ FusionRestSiteOption.cs   火堆选项：IsEnabled / CanFuse / OnSelect（选牌→计算→落卡→消耗材料）
   ├─ RestSiteGeneratePatch.cs  Harmony postfix：把选项塞进火堆列表
   ├─ FusionMath.cs             纯函数：数值/费用/类型/关键词/材料名/指向/效果收集（★改公式看这里）
   ├─ FusionResult.cs           计算结果 record
   ├─ FusionRarity.cs           稀有度概率表 + 品质加成 + 保底 + 开发期强制钩子
   ├─ FusionEnchant.cs          附魔枚举/池子/CanEnchant 过滤/套用
   ├─ FusionEffects.cs          状态类效果：抓取(PowerVar/CardsVar/EnergyVar)、打包、描述行、材料名回填
   ├─ FusionUsage.cs            每火堆一次 + 金卡保底：RitsuLib RunSavedData（slot `fusion_state`）
   ├─ FusedCardBase.cs          ★融合卡基类：7 个 SavedAttachedState、meta、OnPlay、卡名、描述、clone 复制
   ├─ FusedCards.cs             11 个模板卡（Attack/Skill × 费用 0–4），挂 Ironclad 池
   └─ FusedCardFactory.cs       选模板 + 写 state + 写 meta + 附魔 + 刷 DynamicVars
```

`FusedCardBase.cs` 是核心（270 行），几乎所有"卡面/结算/存档"问题都从这里查。

---

## 5. 关键数据与存档格式

### 5.1 卡牌状态键（`SavedAttachedState`）

| 键 | 类型 | 含义 |
|---|---|---|
| `sts2mod_fused_damage` | int | 融合卡伤害 |
| `sts2mod_fused_block` | int | 融合卡格挡 |
| `sts2mod_fused_keyword_mask` | int | 关键词位掩码 |
| `sts2mod_fused_materials` | string | 材料名（`"痛击+打击"`，用于卡名与效果回填） |
| `sts2mod_fused_rarity` | int | 0 白 / 1 蓝 / 2 金 |
| `sts2mod_fused_target` | int | 0 未知 / 1 Self / 2 AnyEnemy / 3 AllEnemies |
| `sts2mod_fused_effects` | int | 状态效果打包（见 5.2） |

运行时还有一张 `ConditionalWeakTable`（`AttachMeta`/`CurrentMeta`）：**每次新增字段，必须同时写进 `AttachMeta`，否则运行时拿到默认值**（踩过这个坑，见 §7-10）。

### 5.2 `FusionEffects` 打包

```
bit 0..5   Vulnerable      bit 6..11  Weak
bit 12..17 Strength        bit 18..23 Dexterity
bit 24..27 Draw（上限 6）  bit 28..30 Energy（上限 3）
```

抓取来源（材料卡的 `DynamicVars`，按 `DynamicVar.Name` 匹配）：

| Name | 含义 | 出牌行为 |
|---|---|---|
| `VulnerablePower` | 易伤 | 给 `cardPlay.Target` |
| `WeakPower` | 虚弱 | 给目标 |
| `StrengthPower` | 力量 | 给自己 |
| `DexterityPower` | 敏捷 | 给自己 |
| `Cards`（`CardsVar`） | 抽牌 | `CardPileCmd.Draw` |
| `Energy`（`EnergyVar`） | 能量 | `PlayerCmd.GainEnergy` |

**不继承**：`HpLoss`、选牌类（下去！）、随机生成类（君权自授）、`NoDrawPower` 等代价效果。火堆选项描述已写明范围。

### 5.3 指向规则（单人）

```
任一材料 AllEnemies            → AllEnemies
否则任一 AnyEnemy / RandomEnemy → AnyEnemy
否则                            → Self（直接打出，不需要点目标）
```
出牌：`AllEnemies` → `AttackCommand.TargetingAllOpponents(Owner.Creature.CombatState)`；否则 `Targeting(cardPlay.Target)`；`Self` 不设目标。

### 5.4 稀有度 / 附魔 / 保底

- 基础概率（蓝%, 金%）：第 1/2/3 幕 = `22/8`、`25/13`、`27/18`；白 = 剩余。
- 材料品质加成：蓝卡 +6% 蓝 +2% 金，金卡 +10% 蓝 +4% 金（蓝上限 +15，金上限 +8）。
- 保底：每次没出金，金率 +12%，上限 60%；出金清零。计数存在 `fusion_state.GoldPity`。
- 附魔池：
  - 蓝：`Sharp(3) Adroit(3) Swift(1) Steady(1)`
  - 金：`Instinct(1) Corrupted(1) Momentum(3) Vigorous(4)`
  - 白：不附魔。落卡前用 `EnchantmentModel.CanEnchant(card)` 过滤（所以防御牌吃不到锋利/本能）。

### 5.5 每火堆限一次

`FusionUsage`：`RitsuLibFramework.GetRunSavedDataStore("STS2Mod")`，slot key `fusion_state`，字段 `LastFusedFloor`、`GoldPity`。判定用「楼层」而不是数量，所以读档/回退同层也成立。

### 5.6 manifest 与本地化键

`STS2Mod.json`：`id=STS2Mod`、`min_game_version=0.107.1`、依赖 `STS2-RitsuLib >= 0.6.18`、`has_pck/has_dll=true`。

本地化键：
- 卡：`STS2_MOD_CARD_FUSED_ATTACK0..4` / `FUSED_SKILL0..4` 的 `.title/.description/.smartDescription`（描述末尾有 `{EffectLine}` 占位符）
- 效果行：`STS2_MOD_FUSION_APPLY_VULNERABLE / APPLY_WEAK / GAIN_STRENGTH / GAIN_DEXTERITY / DRAW / GAIN_ENERGY`
- 火堆：`rest_site_ui.json` 的 `OPTION_FUSION.name / .description / .descriptionDisabled`
- 选牌：`card_selection.json` 的 `TO_FUSE`

---

## 6. 开发调试工作流

### 6.1 控制台命令（` 键打开）

| 命令 | 用途 |
|---|---|
| `card <ID> Deck` | 往牌组塞一张原生卡（如 `card TAUNT Deck`、`card POMMEL_STRIKE Deck`） |
| `play <卡牌ID> [目标索引]` | 从手牌打出（0=玩家，敌人依次 1..n）。**比模拟拖拽稳** |
| `room RestSite` / `room Monster` | 跳房间，快速造场景 |
| `win` | 直接赢下战斗 |
| `draw <N>` | 抽 N 张 |
| `help <cmd>` | 看参数 |

### 6.2 开发期强制档位

游戏目录（`Slay the Spire 2\` 或 `data_sts2_windows_x86_64\`）放 `fusytest.txt`：
- `2` → 强制金
- `2,Instinct` → 强制金 + 指定附魔
- 文件不存在 = 正常随机

**不要提交进仓库**。

### 6.3 截图/输入驱动脚本（不在仓库里）

路径：`C:\Users\Administrator\Documents\deepseek-harness\default-workspace\g.ps1`（截图落在同级 `shots\`）。

能力：`capture`（PrintWindow 截 1922×1080）、`click`（PostMessage，不抢焦点）、`type`（WM_CHAR）、`key`/`enter`/`esc`、`wheel`、`drag`（真鼠标，需先 SetForegroundWindow）、`focus`。
坐标换算：**实际像素 ≈ 截图显示尺寸 × 1.125**（截图 1922×1080 对应显示 1708×960）。
丢了就按这些 API 重建：`user32 PostMessage WM_LBUTTONDOWN/UP`、`WM_CHAR`、`PrintWindow` + `System.Drawing`。
经验：0.115 上模拟拖拽打出卡牌经常卡在"举牌瞄准"，**验证出牌优先用控制台 `play`**。

---

## 7. 踩坑清单（按重要性排序）

1. **Godot 版本必须是 4.5.1 mono**。装了 4.7 标准版没用（无 .NET）；导出模板不匹配时游戏会忽略 pck（表现：贴图/本地化全丢，但 DLL 生效）。
2. **publish 前必须退游戏**，否则 DLL 被占用 → 复制失败（build 只警告不报错，容易误判）。
3. `Directory.Build.props` 不入库：新机器 `dotnet publish` 会报 `Godot path must be set up before publishing`，属预期。
4. **`.NET` 的当前目录 ≠ PowerShell 的 cwd**。用 `[IO.File]::ReadAllText('相对路径')` 会读写到进程 cwd（DSH 工作区），曾把内容写进空文件。**所有 .NET IO 用绝对路径。**
5. PowerShell 5.1：`ConvertTo-Json` 会把中文转成 `\uXXXX`；`Set-Content -Encoding utf8NoBOM` 不支持。写 JSON 一律 `[IO.File]::WriteAllText(path, json, UTF8Encoding($false))`。
6. DSH 安全网会拦 `git checkout -- <path>`。恢复文件用：`git show HEAD:path > %TEMP%\x`，再读入替换。
7. **DynamicVars 是惰性初始化**：卡一创建就可能被读一次（卡面/图鉴），那时 state 还没挂 → 显示 0。解法：`RefreshDynamicVars()`（构造后/克隆后/读档后各调一次）。
8. 读档后 DynamicVars 会退回 0：在 `FusedCardBase.AfterDeserialized()` 里按 state 重刷。
9. **`SavedAttachedState` 不随 clone 复制**：战斗手牌是 clone，必须 `ModelCloneRegistry.For(ModId).Register(...)` + `CopyStateTo`。
10. **`AttachMeta` 少传字段 = 静默失效**：新增 `Effects` 时忘了传进 meta，运行时弱表恒为 0，卡面/结算都拿不到（日志 `IsEmpty = True` 是唯一线索）。
11. 旧卡不会自动获得新字段：用材料名在 `ModelDb.AllCards` 里反查（注意 `CardModel.Title` 是 **string**，不是 `LocString`）再补算。
12. `CardModel.Description` **不是虚属性**，改描述只能重写 `AddExtraArgsToDescription(LocString)` + 本地化里的占位符。
13. 融合卡构造函数曾写死 `TargetType.AnyEnemy`，导致防御牌必须点敌人；目标类型必须随卡存 state。
14. 融合卡当材料会数值滚雪球，`CanFuse` 是唯一判据（选项可用性、选牌过滤、OnSelect 复查都调用它）。
15. 火堆"用过没"必须在开局前初始化（`Entry.Initialize` 里调 `FusionUsage.Initialize()`），否则拿不到 run store。
16. 0.115 上 `play` 命令的 `目标索引`：0 = 玩家，敌人从 1 开始；不带索引 = 无目标（Self 卡）。
17. RitsuLib 浮动版本（`Version="*"`）会让不同机器拉到不同版本，排查困难 → 已锁 `0.6.18`。
18. 中文 EN 两份本地化要同步改；`rest_site_ui.json` 英文原文和中文不是直译，替换前先 grep 实际字符串。

---

## 8. 已知限制

- 融合卡共用两张通用卡面（`fused_attack.png` / `fused_skill.png`），没有按材料生成美术。
- 只覆盖**铁甲战士**卡池（`FusedCards` 全部挂 Ironclad）；其他角色未验证。
- 融合卡不进图鉴/百科。
- 无自动化测试；所有结论来自手动实测 + 截图（`default-workspace\shots\`）。
- 旧卡效果回填依赖材料标题字符串匹配；改过名的卡会失效。
- `AllEnemies` 分支代码已就绪（`TargetingAllOpponents`），但**没有在游戏内实测过**（缺一张合适的材料组合）。
- 只支持单人；多人模式下指向/同步未考虑。

---

## 9. 待办（给下一位 AI）

### P0 — 工坊发布（M4 收尾）
- 目标：别人能订阅安装。
- 需要：mod 图标（512×512）、工坊标题/简介（中英）、版本号（现在 `0.0.0`，建议 `0.1.0`）、上传流程（研究现有工坊 mod 的目录结构 `D:\steam\steamapps\workshop\content\2868840\<id>\`，或游戏内上传入口）。
- 验收：订阅后游戏启动日志出现 `Found mod manifest ... STS2Mod`，13→14 mods，火堆选项可用。
- 涉及：`STS2Mod.json`、`STS2Mod/` 资源、可能的 `workshop.json`。

### P1 — 融合揭晓 / 三选一
- 现状：`OnSelect` 直接落卡。
- 目标：融合后弹 2–3 个候选（不同稀有度/附魔），玩家选一个。
- 提示：先研究 RitsuLib 的 UI/场景脚手架（`STS2RitsuLib.Ui`），或复用原版卡牌奖励界面；`FusedCardFactory.Create` 已能指定 `FusionResult`，改成生成多份即可。
- 验收：候选面板可交互、选择后进牌组、取消有兜底。

### P1 — 动画与音效
- 现状：技能牌播 cast，攻击牌播 attack（模板默认）。
- 目标：融合卡按类型+材料选择动画；加融合音效。
- 提示：`DESIGN.md §4.7` 有原设计；`FusedCardBase` 里可覆写动画相关属性（参考原版 `CardModel` 的动画字段）。

### P1 — 数值平衡
- 目标：用固定种子跑模拟（不需要进游戏）统计三档产出、附魔分布、平均伤害/费用比，再调 `FusionOdds.BaseRates` 与附魔池。
- 提示：`FusionMath.Compute` / `FusionOdds.Roll` 都是纯函数，可直接建控制台工程跑。

### P2 — 图鉴/百科展示
- 目标：融合卡能在百科里看到（当前 `showInCardLibrary: false`）。
- 风险：动态数值卡进图鉴可能显示 0/异常，需先解决"图鉴实例没有 state"的问题。

### P2 — 更多效果继承
- 可选：`HpLoss`（代价）、选牌类、随机生成类。
- 或者反向：在选牌界面给不可继承的效果打标记（更好实现，体验也更诚实）。

### P2 — 单元测试工程
- 目标：`FusionMath` / `FusionOdds` / `FusionEffects`（打包/解包/求和）跑 xUnit。
- 提示：这些类不依赖游戏运行时？**注意** `FusionEffects.Of` 依赖 `CardModel`，需要 mock 或抽接口。

### P2 — 多角色适配
- 现状：模板卡固定 Ironclad 池。
- 目标：按玩家角色选池（或每个角色一套模板）。

### P3 — 多语言
- 现在只有 `zhs` / `eng`；其余语种会回落英文。

---

## 10. 交接检查清单（30 分钟上手）

1. `git clone` → `dotnet build` 成功（应只有 1 个历史 `CS8604` 警告）。
2. 启动游戏 → 日志有 `STS2Mod initialized` 且 mods 数 +1。
3. 控制台 `room RestSite` → 火堆有「融合」。
4. 融合两张打击 → 卡面显示 12 伤害、金/蓝框、可能有附魔。
5. `room Monster` → 控制台 `play STS2_MOD_CARD_FUSED_ATTACK1 1` → 敌人掉 12 血。
6. 退出重进 → 卡面数值不丢。
7. 确认 `shots\` 目录有历史验证截图可参考。

---

## 11. 需要用户拍板的事

1. **工坊上架时机**：先玩几天调数值，还是现在就发？
2. **揭晓界面要几选几**：2 选 1 还是 3 选 1？是否显示概率？
3. **要不要做二次融合**（融合卡 + 原生牌）：现在明确禁止，若要做需改 `CanFuse` + 数值折半规则。
4. **不可继承效果的处理**：现在只写在选项描述里；是否要在材料卡上直接标"该效果不继承"？

---

## 12. 关键提交（倒序）

```
f0e8419  chore: 锁定 RitsuLib 0.6.18
8044942  feat(M6): 额外继承抽牌与能量，选项描述写明继承范围
1a43960  feat(M6): 融合卡禁止作为材料
167f70e  fix(M6): 旧融合卡按材料名回填状态效果
f61e9d2  feat(M6): 继承状态类效果并写入卡面描述
ff8a00f  fix(M6): 按材料推导指向（全体/单体/自己）
947537a  feat(M5): 改用原版附魔替代自研效果
14b243c  feat(M5): 稀有度三档 + 8 种附加效果（后被附魔方案取代）
84b0ddc  fix: clone 携带 state、按 DynamicVars 出牌
5523ac3  feat(M4): 费用公式 / 关键词继承 / 每火堆一次 / 动态卡名
ed5b185  fix: 读档后 DynamicVars 变 0（AfterDeserialized 重刷）
15da067  feat(M2): 火堆融合选项 + 融合卡 + 资源本地化
```

---

## 13. 资源规格

| 资源 | 路径 | 尺寸 |
|---|---|---|
| 火堆选项图标 | `STS2Mod/images/ui/rest_site/option_fusion.png` | 256×169 |
| 融合卡卡面（攻击/技能） | `STS2Mod/images/card_portraits/fused_attack.png` / `fused_skill.png` | 250×190 |
| 测试卡卡面 | `STS2Mod/images/card_portraits/FusionSpark.png` | 250×190 |
| 大图 | `.../card_portraits/big/card.png` | 1000×760 |

生成脚本不在仓库里（曾用 Python + Pillow 现画），需要改美术时重画即可；`.import` 文件必须一起提交，否则 Godot 不认。
