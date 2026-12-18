# 开发文档 v0.1 —— 火堆融合 Mod 落地指南

> 以下是早期开发记录。v0.115.0 的现行规则和验证范围见 [HANDOFF.md](HANDOFF.md)。旧版 X 费折算和按变量名直接继承效果的做法已停用。

- 配套设计文档：[DESIGN.md](DESIGN.md)（v0.2）
- 目标：给出**能直接开工**的技术路线，而不是一份 API 大全
- 基准环境：StS2 正式版（C# + Godot）、RitsuLib、Harmony、Steam 创意工坊已开放
- 参考教程：[杀塔 2 Mod 制作教程 · RitsuLib](https://tutorials.sts2modding.com/docs/04-ritsulib/)

## 本仓库环境（已跑通，以此为准）

| 项 | 实际值 |
|---|---|
| 游戏 | v0.114.0，`D:\steam\steamapps\common\Slay the Spire 2` |
| .NET SDK | **9.0.321**（工程 `TargetFramework` 为 `net9.0`） |
| Godot | 4.5.1 mono，`F:\software\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64\Godot_v4.5.1-stable_mono_win64.exe`（导出模板已装好） |
| 运行时库 | **RitsuLib 0.6.18**（已切换完成；NuGet 包在构建时自动部署到 `mods\STS2-RitsuLib\`，该版本 `min_game_version` 正好是 0.114.0） |
| 构建产物 | 自动复制到 `D:\steam\steamapps\common\Slay the Spire 2\mods\STS2Mod\` |

> 工程骨架由 Alchyr 模板生成（保留其 `.csproj` 结构、`Sts2PathDiscovery.props`、pck 导出流程），
> 基础库已从 BaseLib 换成 RitsuLib；§1.2 保留迁移步骤，供之后遇到 BaseLib 工程时参考。

> **重要前提**：本文所有 `⚠` 标记的成员名，都是我按公开 API 风格写的**占位**，
> 必须用 ILSpy 反编译 `sts2.dll` 确认后再写死。凡是没标 `⚠` 的写法，均来自社区教程中已公开的用法。
> 不要假设本文的类名与真实程序集一致——先做 §3 的验证清单。

---

## 实现进度（2026-12-10）

- **M1 已通**（游戏内实测）：一张可从控制台/战斗里打出的普通攻击牌 `融合火花`（`STS2_MOD_CARD_FUSION_SPARK`，1 费 6 伤害），
  卡面图 + 双语本地化 + 出牌伤害验证通过。
- **M2 已通**（游戏内实测）：
  - 火堆多出第三个选项「融合」（`RestSiteGeneratePatch` Harmony postfix 往 `Hook.ModifyRestSiteOptions` 结果里加 `FusionRestSiteOption`）；
  - 点开进入 2 张牌的选牌界面（`CardSelectCmd.FromDeckGeneric`，标题来自 `card_selection` 表 `TO_FUSE`）；
  - 确认后 `FusionMath.Compute` 算出 伤害/格挡/费用/类型 → `FusedCardFactory` 选 `类型×费用` 的卡种并挂 `SavedAttachedState` → `CardPileCmd.RemoveFromDeck` 两张材料、`CardPileCmd.Add` 一张融合卡；
  - 实测：防御+防御 → `融合护盾`（10 格挡、1 费、技能），火花+火花 → `融合火花`（12 伤害、1 费、攻击），卡面数值正确。
- **踩过的坑（写下来省下一个人两小时）**：
  1. `DynamicVars` 是**惰性初始化**的：卡牌刚创建时可能已被读一次（卡面/图鉴），那时 `SavedAttachedState` 还没挂上，
     读到的值是 0。挂完 state 后必须再写一次 `DynamicVars.Damage.BaseValue` / `DynamicVars.Block.BaseValue`（见 `FusedCardFactory`）。
  2. 游戏运行时锁 `mods\STS2Mod\STS2Mod.dll`，改代码必须先关游戏；完整循环是「关游戏 → `dotnet publish` → Steam 启动 → 验证」。
  3. 验证卡牌最省事的办法是开发者控制台（`` ` `` 键）：`card <ID> Deck` 直接塞进牌组、`room RestSite` 直接跳到火堆、
     `win` 秒杀当前战斗。图鉴只列"已发现"的牌，**不能**用来判断卡有没有注册成功。
  4. **战斗里的 clone 不复制 `SavedAttachedState`**（2026-12-10 实测踩到，2026-12-11 彻底修好）：牌库里明明是「融合·打击+打击 / 造成 12 点伤害」，
     进战斗后手牌拖出去不打伤害、附加效果也不触发。根因是手牌实例来自 `AbstractModel.MutableClone`：
     它走 `MemberwiseClone`（浅拷贝）+ `DeepCloneFields`，`DynamicVarSet` 的 `BaseValue` 会被带过去（所以卡面数字对），
     但 RitsuLib 的 `SavedAttachedState` 在 clone 上读不回原型写进去的值。**最终修法（已实测通过）**：
     - 运行时数据挂**实例字段** `FusedCardBase._metaData`（`FusionMetaData`：伤害/格挡/词条掩码/材料名/稀有度/效果），
       浅拷贝天然带到 clone；`AttachMeta` / `TryGetMeta` 是唯一读写口，所有 getter「先读字段、再回落 state」。
     - 三个写入点：`FusedCardFactory.Create`（刚融合）、`AfterDeserialized`（读档）、`CopyStateTo`（clone 回调，
       `Entry.Initialize` 里用 `ModelCloneRegistry.For(ModId).Register("fused_card_state", …)` 注册）。
     - `SavedAttachedState` 照样写，它只负责存档序列化。
     **教训**：① `damage_dealt` 是整局累计，别用来判断单次出牌，看 `[Fusion] play … damage=…` / `effect check … effect=…` + 敌人血量差；
     ② 别拿旧存档里的老卡判断新代码——老卡 state 里没有新字段，日志会显示 `effect=None, materials=`，那是数据旧不是逻辑坏。
- **存档往返已通（游戏内实测，2026-12-10）**：`SavedAttachedState` 的两个 int 会随存档写成
  `props.ints: [{name:"FusedCardBase_sts2mod_fused_damage", value:12}]`；重启游戏 → 继续游戏后卡面仍是「造成 12 点伤害」。
  **关键**：读档路径是 `CardModel.FromSerializable` → `save.Props.Fill(card)` → `AfterDeserialized()`，
  必须在这个回调里把 `DynamicVars` 的 `BaseValue` 从 state 再刷一遍（见 `FusedCardBase.AfterDeserialized`），
  否则读档后一律变 0（同样是因为 DynamicVars 惰性初始化）。
- **战斗内结算已通（游戏内实测，2026-12-10）**：进战斗后牌堆是 `CardScope.CloneCard` 出来的 clone，
  `DynamicVarSet.Clone` 会带着 `BaseValue` 一起复制，所以手上那张「造成 12 点伤害」打出去就是 12（敌人 52 → 40），
  日志为 `[Fusion] play STS2_MOD_CARD_FUSED_ATTACK1: damage=12`。
  注意：用控制台 `card <ID>` 直接召唤出来的是**无状态**卡（没有挂 `SavedAttachedState`），显示 0 属正常，不要拿它判断存档是否成功。
  clone 丢 state 的完整修复见上面「踩过的坑」第 4 条。
- **M4 已通（游戏内实测，2026-12-10）**：
  1. **费用公式**：`cost = clamp(费用A + 费用B - 1, 0, 4)`（融合省 1 费）；X 费按 3 折算（`FusionMath.XCostFallback`）。
     实测 防御(1)+防御(1) → 1 费；祭品(0)+祭品(0) → 0 费。
  2. **结构词条继承**：只保留两者**共有**、且属于 `Exhaust/Ethereal/Innate/Retain` 的词条，存成 `FusedKeywordMask`，
     `AfterDeserialized` 里重新 `AddKeyword`。实测 祭品+祭品 → `keywords=[Exhaust]`，卡面显示「消耗」。
     注意 `CardModel.CanonicalKeywords` 才是真词条；很多牌的「消耗」只是 `ExtraHoverTips`（灰烬打击就是这样），别拿它判断。
  3. **每火堆限一次**：`FusionUsage` 用 RitsuLib run saved data（键 `fusion_state`，`FusionRunData.LastFusedFloor`）记录，
     `IsEnabled` 与 `OnSelect` 双重校验。**补充**：选项一旦被使用，原版房间本身就进入已结算状态（读档回来也只显示「前进」），
     所以这条规则在读档场景下天然成立；`FusionUsage` 是给「同层重复进火堆」（控制台/联机同步）兜底。
  4. **卡名动态化**：override `CardModel.Title`，返回 `融合·A+B`，材料名取自 `TitleLocString` 的本地化文本并写进 `FusedMaterials`。
     实测卡组里显示「融合·防御+防御」「融合·灰烬打击+灰烬打击」「融合·祭品+祭品」。
  5. **计算型伤害兜底**：灰烬打击这类用 `CalculatedDamageVar` + `CalculationBaseVar` 的牌没有 `Damage` 变量，
     直接读会得到 0 伤害；`FusionMath.DamageOf` 现在回退到 `CalculationBase`。实测 灰烬打击+灰烬打击 → `dmg=12`。

- **M5 稀有度 + 附魔已通（v0.115.0 实测，2026-12-11）**：
  - **三档稀有度**：白 / 蓝 / 金，只影响附魔档位与卡框，不改基础数值公式。概率按幕递增、材料品质加成、未出金累计保底：
    基础（蓝/金）第 1/2/3 幕 = 22/8、25/13、27/18（%）；每张蓝材料 +6/+2，每张金材料 +10/+4（上限蓝 +15、金 +8）；
    每没出金一次，下把金率 +12%，封顶 60%（`FusionOdds`）。
  - **2026-12-17 更新原版附魔**。白卡不附魔，蓝池 10 项、金池 8 项。各档按原版 `CanEnchant` 和成品实际条件筛选，等概率抽一项交给 `CardCmd.Enchant`。没有合格项或挂载失败时保留材料及次数。排除会移除消耗的灵魂之力。
    材料抽牌优先，附魔保留原版时机。完整清单及数值见 [HANDOFF.md 第 5.4 节](HANDOFF.md#54-稀有度--附魔--保底)。
  - **引擎负责的部分**：数值加成与触发（`ModifyCard` / 伤害计算）、卡面附魔横幅与提示、存档序列化、战斗内 clone ——
    mod 不再手搓 `TriggerEffect`，卡名也不再拼效果名（横幅会显示「锋利」「本能」）。
  - **卡框**：`FusionCardBase.RarityLevel` → `CardRarity`（白 Common / 蓝 Uncommon / 金 Rare），引擎自动换框；
    动态卡名仍是「融合·A+B」。
  - **开发期强制钩子**：`fusytest.txt` 写 `稀有度[,附魔名]`（如 `2`、`2,Instinct`），下一次融合强制该档位。
    查找顺序：exe 目录 → 游戏根目录 → `%APPDATA%\SlayTheSpire2`（Godot 的 `AppContext.BaseDirectory` 是
    `data_sts2_windows_x86_64\`，所以两处都找；文件不存在时完全不生效，**别提交进仓库**）。
  - **实测记录**：打击+打击 → 蓝档随机到「锋利」→ 卡组里「融合·打击+打击」（蓝框、15 伤害、附魔图标），
    控制台 `play STS2_MOD_CARD_FUSED_ATTACK1 1` 打出 15（12 + 锋利 3）；强制 `2,Instinct` → 金框「本能」，
    打出 24（12 × 2），敌人 27 → 3。
  - 注意：游戏 2026-12-10 更新到 **v0.115.0**，本 mod 未改一行仍能正常加载（`STS2Mod initialized` / 13 mods），
    说明当前用的 API 面（RitsuLib 内容注册 / CardModel 虚方法 / RestSiteOption.Generate）没有破坏性变更。
  - **出牌验证的小技巧**：`1.9` 之前的拖拽模拟在 0.115 上经常卡在"举牌瞄准"状态，
    改用控制台 `play <卡牌ID> <目标索引>`（0 = 首个玩家，敌人随后）最稳。
- **指向规则修复（2026-12-11，用户实测反馈）**：
  - 问题：融合卡构造函数写死 `TargetType.AnyEnemy`，导致 `防御+防御` 也必须先点敌人才能打出。
  - 规则（单人模式，按材料推导）：任一材料 `AllEnemies` → 全体；否则任一材料 `AnyEnemy`/`RandomEnemy` → 单体敌人；
    否则 → 自己（直接打出，不需要点目标）。即「有需要选中的材料，就保留选中条件」。
  - 实现：`FusionMath.ResolveTarget` 算目标 → `FusionResult.Target` → `FusedCardBase.FusedTarget`（覆写 `TargetType`）；
    出牌时 `AttackCommand.TargetingAllOpponents(combatState)` / `Targeting(cardPlay.Target)`；clone 走 `CopyStateTo` 带过去。
  - 存档：新增 `SavedAttachedState<int> FusedTargetValue`（键 `sts2mod_fused_target`，0=老存档未知 → 攻击按选敌、其余按自己兜底），
    否则读档后攻击卡会变成"对自己"。
  - 实测：`防御+防御` → `targetType=Self, hasTarget=False`，格挡 +10 正常；`挑衅+防御` → `targetType=AnyEnemy`，保留选敌；
    存读档后两种卡的目标类型都正确还原。`AllEnemies` 分支代码已实现（`TargetingAllOpponents`），尚未在游戏内实测。
- **状态类效果继承（2026-12-11，用户实测反馈"挑衅+防御 没有易伤描述"）**：
  - 问题：`OnPlay` 只结算伤害/格挡/关键词，`挑衅` 的"给予 1 层易伤"从来没被继承，卡面也不会写。
  - 规则（用户确认）：只继承**状态类**效果 —— 易伤 / 虚弱 / 力量 / 敏捷；同名相加；描述里按固定顺序分行列出。
  - 实现：这些效果在原版卡里都是 `PowerVar<T>`（`DynamicVar.Name == typeof(T).Name`），所以不需要按卡 id 维护表，
    直接读材料的 `DynamicVars` 即可 —— 见 `FusionPowerEffects.Of(card)`；结果打包进 `SavedAttachedState<int> FusedEffectValue`
    （键 `sts2mod_fused_effects`，每项 6 bit）。出牌时给自己 `StrengthPower`/`DexterityPower`、给目标 `VulnerablePower`/`WeakPower`。
  - 描述：`CardModel.Description` 不是虚属性，但 `AddExtraArgsToDescription(LocString)` 是虚方法，
    在融合卡里重写它把 `{EffectLine}` 填成「给予 {Count} 层易伤。」这类文本；占位符写在本地化模板末尾。
  - 实测：`痛击+打击` → 卡面「造成 14 点伤害。给予 2 层易伤。在本场战斗中这张牌的伤害增加3点。」，
    对 22 血老鼠打出后 22 → 8，并挂上 2 层易伤。
  - **扩展（同日续）**：除四类 Power 外还接了两类"资源"效果 —— `CardsVar`（抽牌，上限 6）和 `EnergyVar`（能量，上限 3）；
    出牌时 `CardPileCmd.Draw` / `PlayerCmd.GainEnergy`。`剑柄打击+防御` 实测打出后手牌 5→5（打 1 抽 1）、`祭品+防御` 打出后能量 3→5。
  - **不继承的**：`HpLoss`（祭品失去 6 血）、选牌类（下去！）、随机生成类（君权自授）、`NoDrawPower` 这类代价效果。
    火堆选项描述里已写明"易伤/虚弱/力量/敏捷/抽牌/能量会继承，其它特殊效果不继承"，避免玩家误解。
  - 注意：**修复前生成的融合卡不会追溯**，旧卡仍是空效果，需要重新融合。
- **融合卡不能当材料（2026-12-11，用户补充规则）**：否则同一张卡可以反复叠，数值滚雪球。
  - 判据集中在 `FusionRestSiteOption.CanFuse`：`card.IsRemovable && card is not FusedCardBase`；
    火堆选项的 `IsEnabled`（至少两张可融合牌）和选牌过滤都用它，`OnSelect` 里再挡一次（控制台/脚本进来也不认）。
  - 以后如果要做"二次融合"，只改这一个判据即可。
## 0. 先看这一节：项目真正的三个难点


很多人做这类 mod 会死在三个地方，而且都不是"玩法逻辑"：

| 难点 | 为什么难 | 本文对应章节 |
|---|---|---|
| **火堆加选项** | 火堆是房间流程，选项列表可能是私有构造、可能带同步逻辑 | §3.1 / §4.4 |
| **动态数值卡** | 卡牌模板是静态的（`CanonicalVars` 写在类里），但融合卡数值是运行时的 | §3.3 / §4.3 |
| **存档往返** | 卡牌只存 ID + 升级位，自定义数值不挂存档就会读档变白板 | §3.4 / §4.8 |

玩法数值、稀有度表、动画优先级都是简单部分。**先把这三个打通，再谈爽感。**

---

## 1. 环境与项目骨架

### 1.1 前置

| 工具 | 用途 |
|---|---|
| .NET SDK **9.0** | 编译（本仓库工程 target `net9.0`，实测 9.0.321） |
| ILSpy / dnSpy | 反编译 `sts2.dll` 确认 API |
| Godot 4.5.1 mono（可选） | 改 UI 场景 / 导出 pck 时用；纯代码 mod 可以不装 |
| Git | 版本管理 |

游戏侧路径（MSBuild 属性）：仓库里 `Sts2PathDiscovery.props` 会从 Steam 注册表自动填 `Sts2Path` / `Sts2DataDir`，Steam 装在默认位置时**不用手写**；需要手动指定时写成：

```xml
<PropertyGroup>
  <Sts2Path>D:\steam\steamapps\common\Slay the Spire 2</Sts2Path>
  <Sts2DataDir>$(Sts2Path)\data_sts2_windows_x86_64</Sts2DataDir>
</PropertyGroup>
```

> 社区教程里这套属性常写作 `Sts2Dir`，与本仓库的 `Sts2Path` 只是命名差异，用哪个取决于你工程的 props 文件。
> `Sts2DataDir` 的确切子目录名以你机器上的实际结构为准（Win 为 `data_sts2_windows_x86_64`），用资源管理器确认一次。

### 1.2 csproj

最省事的做法：直接用 [RitsuLibModTemplate](https://github.com/NothingFumo/RitsuLibModTemplate) 生成，然后删掉示例内容。

**本仓库已完成切换**：`STS2Mod.csproj` 里已没有 `Alchyr.Sts2.BaseLib` / `Alchyr.Sts2.ModAnalyzers`，换成：

```xml
<PackageReference Include="STS2.RitsuLib" Version="*" GeneratePathProperty="true"/>
```

并在 `PropertyGroup` 里保留默认部署目录（`Sts2Path` 由 `Sts2PathDiscovery.props` 自动解析）：

```xml
<RitsuLibDeployDir Condition="'$(RitsuLibDeployDir)' == ''">$(Sts2Path)/mods/STS2-RitsuLib/</RitsuLibDeployDir>
```

验证方式：`dotnet build` 之后 `mods\STS2-RitsuLib\` 里出现 `STS2-RitsuLib.dll` + `mod_manifest.json`（实测 0.6.18）；入口类已改为 RitsuLib 的两段式初始化，见 §1.5。

> 若要从头新建：用 [RitsuLibModTemplate](https://github.com/NothingFumo/RitsuLibModTemplate) 生成，然后删掉示例内容。
> 若手里已有 BaseLib 工程：删掉 `Alchyr.Sts2.BaseLib` / `Alchyr.Sts2.ModAnalyzers` 两个 PackageReference，加上上面的 `STS2.RitsuLib` 与 `RitsuLibDeployDir`，再把清单依赖改成 `STS2-RitsuLib` 即可。

`<Private>false</Private>` 不能省：游戏 DLL 由运行时提供，复制进输出目录会导致版本冲突。

### 1.3 mod 清单

游戏侧的 `ModManifest` 是**按字段读**的，缺字段等于没声明。完整形态（字段名以反编译 `MegaCrit.Sts2.Core.Modding.ModManifest` 为准）：

```json
{
  "id": "campfire_fusion",
  "name": "Campfire Fusion",
  "author": "you",
  "description": "融合两张牌生成一张新牌",
  "version": "0.1.0",
  "min_game_version": "0.114.0",
  "has_dll": true,
  "has_pck": true,
  "dependencies": [
    { "id": "STS2-RitsuLib", "min_version": "0.2.27" }
  ],
  "affects_gameplay": true
}
```

- **`has_dll` / `has_pck` 必须显式写 `true`**，否则管理器根本不会去加载程序集或资源包，表现是“mod 列表里有、但什么都没发生”。
- 文件名必须与 `id` 一致（`campfire_fusion.json`）。
- `min_game_version` 高于对方游戏版本时游戏会**直接拒绝加载**；本仓库现有 `STS2Mod.json` 写的是 `0.107.0`，对 v0.114.0 安全。
- `min_version` 按你实际依赖的 RitsuLib 版本填，不要拍脑袋写高。
- `affects_gameplay: true` 会让游戏把该 mod 计入“已装 mod”，存档会带 mod 标记——调试期建议保持 `true`，与线上一致。

### 1.4 目录结构

```
CampfireFusion/
├─ CampfireFusion.csproj
├─ campfire_fusion.json                  # mod 清单
├─ CampfireFusion/                       # Godot 资源根（res://campfire_fusion/）
│  ├─ images/cards/fused_attack.png
│  ├─ images/cards/fused_skill.png
│  └─ localization/
│     ├─ zhs/cards.json
│     └─ eng/cards.json
├─ Scripts/
│  ├─ Entry.cs
│  ├─ Config/FusionConfig.cs
│  ├─ Logic/FusionMath.cs
│  ├─ Logic/FusionRng.cs
│  ├─ Logic/FusionKeywords.cs
│  ├─ Cards/FusedCardBase.cs
│  ├─ Cards/FusedAttackCost0.cs ... FusedAttackCost4.cs
│  ├─ Cards/FusedSkillCost0.cs  ... FusedSkillCost4.cs
│  ├─ RestSite/FusionRestSiteOption.cs
│  ├─ RestSite/RestSitePatch.cs
│  ├─ UI/FusionCardSelectScreen.cs
│  ├─ UI/FusionRevealScreen.cs
│  └─ State/FusionRunState.cs
└─ README.md
```

### 1.5 入口

```csharp
using System.Reflection;
using HarmonyLib;
using MegaCrit.Sts2.Core.Logging;
using MegaCrit.Sts2.Core.Modding;
using STS2RitsuLib;
using STS2RitsuLib.Interop;

namespace CampfireFusion.Scripts;

[ModInitializer(nameof(Init))]
public class Entry
{
    public const string ModId = "campfire_fusion";
    public static Logger Logger { get; } = new(ModId, LogType.Generic);

    public static void Init()
    {
        var asm = Assembly.GetExecutingAssembly();
        RitsuLibFramework.EnsureGodotScriptsRegistered(asm, Logger);
        ModTypeDiscoveryHub.RegisterModAssembly(ModId, asm);   // 自动注册 [RegisterCard] 等
        new Harmony(ModId).PatchAll(asm);                      // 手写 patch 时用；内容注册不依赖它
        FusionConfig.Load();
        Logger.Info("[Fusion] init ok");
    }
}
```

`ModTypeDiscoveryHub.RegisterModAssembly` 是自动注册的开关，漏了它所有 `[RegisterCard]` 都不生效——这是新手最常踩的第一个坑。本仓库的 `STS2ModCode/Entry.cs` 就是这个结构（`ModId = "STS2Mod"`）。

---

## 2. v0.2 规则摘要（开发时以此为准）

| 规则 | 值 |
|---|---|
| 材料 | 2 张攻击/技能牌，费用 0-4，非 X 费 |
| 禁止材料 | 能力牌、X 费、诅咒、状态、衍生牌、不可打出、**带"永恒"词条** |
| 类型 | 攻+攻→攻击；防+防→技能；攻+防→**技能** |
| 数值 | 纯叠加；群体 ×0.75 |
| 费用 | `max(1, round_half_up((c1+c2)/2))`，双 0 费为 0 |
| 命名 | `[卡名1]&[卡名2]`，按选择顺序 |
| 动画 | 攻击卡动画优先；同类取其一（需落盘，保证读档不变） |
| 次数 | 每幕 1 次，全局 3 次 |
| 产出 | 滚 3 张选 1 张；三档稀有度 |
| 锻造 | 融合卡不可锻造；双升级材料产出升级版 |

---

## 3. 技术验证清单（**开工第一件事**）

每项都在半天内能验证完。**六项里任何一项 ❌，都会改变后续设计**，所以先做这个，别写业务代码。

### 3.1 火堆选项注入

**查什么**：ILSpy 打开 `sts2.dll`，搜 `RestSite` / `Campfire` / `RestSiteOption` / `NRestSiteRoom`。

**要找的东西**：

1. 火堆选项的模型类（大概率有 `IsEnabled` / `OnSelect` / `Icon` / `Title` 之类的成员）；
2. 生成选项列表的方法（返回 `List<...>` 或逐个 `AddChild`；注意是异步还是同步）；
3. 选项被点击后的回调签名（是否 `async Task`、是否带 `PlayerChoiceContext`）。

**通过标准**：能用一个 Harmony Postfix 往列表里塞一个自定义项，点击后能在日志里打出一行字。

**不通过时的降级**（按顺序）：

- 前缀替换整个列表构造方法；
- 直接改 UI 层：在火堆按钮容器里 `AddChild` 一个自绘按钮，自己接点击；
- **最终降级**：把入口挪到顶栏按钮 / 地图界面，不占火堆（玩法不变，只是少一层仪式感，`FusionsPerAct` 照旧）。

> 这一项失败概率不低，所以**不要**先写一套依赖"火堆选项"抽象的业务代码。

### 3.2 卡牌动画字段

**查什么**：搜字符串 `"attack"`、`"cast"`、`"Attack"`，看 `CardModel` 或出牌流程里谁决定播哪个动画。

**要找的东西**：卡牌模型上表示动画名的**字段或虚属性**；以及出牌时把它传给角色动画播放器的调用点。

**通过标准**：能让一张原本是"技能"的融合卡，打出时播放攻击动画。

**不通过时的降级**：

- 只保留"技能牌播 cast"的默认行为，"攻击优先"规则作废（视觉损失可接受）；
- 或者在 `OnPlay` 里手动触发一次角色动画再执行效果（可能有动作重复的瑕疵）。

> 这一项影响的是**观感**，不是玩法。别为了它卡住主流程。

### 3.3 动态数值卡

**核心问题**：`CanonicalVars` 是写死在类里的，融合卡的伤害/格挡是运行时算出来的，怎么办？

**答案（社区教程已验证）**：`CanonicalVars` 是**实例属性**，可以在里面读实例级的可保存状态：

```csharp
protected override IEnumerable<DynamicVar> CanonicalVars => [
    new DamageVar(FusedDamage[this], ValueProp.Move),   // FusedDamage 是 SavedAttachedState
];
```

教程里 `SavedAttachedState<TestRelic, int>` 就是这么在 `CanonicalVars` 里用的，说明"实例属性读实例状态"这条路是通的。

**还要验证的两件事**：

1. 从**外部**读取一张牌的数值：`card.DynamicVars.Damage.BaseValue` 能不能拿到？（融合计算需要读材料数值）
2. 多段攻击的段数存在哪个变量里（`Repeat` / `HitCount` / `Hits`？）——搜 `DynamicVars` 里带 "repeat" 的 key。

**通过标准**：一张 `FusedCard` 实例能显示任意数值，且能读回材料的数值。

**不通过时的降级**：把数值离散化成档位（比如 0-60 每 2 点一档），预生成有限个卡牌类。丑，但一定能跑。

### 3.4 存档往返

**验证方法**：

1. 融合出一张 12 伤 / 1 费的卡；
2. 保存退出；
3. 重进游戏读档；
4. 看卡面数值是否仍是 12。

**通过标准**：数值、名称、稀有度框、动画选择全部还原。

**不通过时的降级**：

- 用 `RunSavedData` 另存一份"卡牌实例 → 融合数据"的映射，读档后按卡牌唯一 ID 回填；
- 再不行：融合卡在存档时退化为"固定模板卡 + 描述文本"，牺牲精确还原。

> `SavedAttachedState<T, V>` 是否支持自定义 class 作为 `V` 不确定。**本文建议只用 `int` / `string` 原始类型**，多开几个字段，绕开序列化风险。

### 3.5 动态卡名

**查什么**：`CardModel` 上取标题的成员（`Title` / `GetTitle()` / 本地化 key `{CardId}.title`），确认它是否 `virtual`。

**通过标准**：卡面显示「打击&防御」。

**不通过时的降级**：

- 卡名统一叫「融合」，把材料名写进描述（可接受，但爽感打折）；
- 或用 RitsuLib 的 SmartFormat 注册一个格式化器，在描述里拼名字。

### 3.6 选牌 API

**查什么**：搜 `CardSelect` / `SelectCard` / `ChooseCards`。目标是一个能 `await` 的选牌命令，返回 `List<CardModel>`。

**通过标准**：一行 `await` 拿到玩家选的两张牌。

**不通过时的降级**：自建 overlay 场景（约 +3 天工作量），这是本项目的最大 UI 成本。

---

## 4. 模块设计

### 4.1 数据模型

```csharp
public enum FusionKind { AttackAttack, SkillSkill, Mixed }
public enum FusionTier { Common, Uncommon, Rare }
public enum FusedEffect { None = 0, B1, B2, B3, B4, B5, G1, G2, G3 }

public sealed class FusionResult
{
    public int Damage;
    public int Block;
    public int Cost;
    public int Hits = 1;
    public bool IsAoe;
    public FusionTier Tier;
    public FusedEffect Effect;
    public CardType Type;        // Attack / Skill
    public string NameA = "";
    public string NameB = "";
    public bool Upgraded;
    public string AnimId = "cast"; // "attack" / "cast" / 自定义
}
```

### 4.2 融合计算器（纯函数，可单测）

```csharp
public static class FusionMath
{
    public static FusionResult Compute(CardModel a, CardModel b, FusionConfig cfg)
    {
        var (ka, kb) = (Classify(a), Classify(b));      // Attack / Skill
        var kind = (ka, kb) switch
        {
            (CardType.Attack, CardType.Attack) => FusionKind.AttackAttack,
            (CardType.Skill,  CardType.Skill)  => FusionKind.SkillSkill,
            _ => FusionKind.Mixed,
        };

        int dmg   = DamageOf(a) + DamageOf(b);          // 技能牌伤害为 0，天然只取攻击牌
        int block = BlockOf(a)  + BlockOf(b);
        bool aoeD = IsAoe(a) || IsAoe(b);
        bool aoeB = IsAoe(a) || IsAoe(b);

        if (aoeD) dmg   = (int)(dmg   * cfg.AoeMul);
        if (aoeB) block = (int)(block * cfg.AoeMul);

        // 攻+防 时只取对应的一半，避免把技能牌的伤害/攻击牌的格挡算进去
        if (kind == FusionKind.Mixed)
        {
            dmg   = ka == CardType.Attack ? DamageOf(a) : DamageOf(b);
            block = ka == CardType.Skill  ? BlockOf(a)  : BlockOf(b);
            if (aoeD) dmg   = (int)(dmg   * cfg.AoeMul);
            if (aoeB) block = (int)(block * cfg.AoeMul);
        }

        int cost = CostOf(a) + CostOf(b);
        cost = cost == 0 ? 0 : Math.Max(1, (int)Math.Round(cost / 2.0, MidpointRounding.AwayFromZero));

        var type = kind == FusionKind.AttackAttack ? CardType.Attack : CardType.Skill;

        return new FusionResult {
            Damage = dmg, Block = block, Cost = cost, Type = type,
            Hits = Math.Max(HitsOf(a), HitsOf(b)),
            IsAoe = aoeD || aoeB,
            NameA = TitleOf(a), NameB = TitleOf(b),
            AnimId = PickAnim(a, b, type),     // 见 §4.7
        };
    }
}
```

**注意**：材料数值一律取"当前值"（升级过就是升级后的），这样"一张升级"不打折。

### 4.3 卡牌模型

#### 为什么要按"类型 × 费用"拆类

卡牌的 `CardType` 和 `energyCost` 是**构造函数参数**，不是运行时可写属性。所以：

- 类型只有 2 种（攻击 / 技能）；
- 费用只有 0-4 共 5 种；
- → **10 个薄子类**，每个 3 行，用脚本生成都行。

```csharp
public abstract class FusedCardBase : ModCardTemplate
{
    protected FusedCardBase(int cost, CardType type)
        : base(cost, type, CardRarity.Common, TargetType.AnyEnemy,
               shouldShowInCardLibrary: false) { }

    // —— 全部用原始类型存，避开自定义序列化的不确定性 ——
    public static readonly SavedAttachedState<FusedCardBase, int> Dmg    = new("f_dmg",   _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, int> Blk    = new("f_blk",   _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, int> Hits   = new("f_hits",  _ => 1);
    public static readonly SavedAttachedState<FusedCardBase, int> Tier   = new("f_tier",  _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, int> Effect = new("f_eff",   _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, int> Aoe    = new("f_aoe",   _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, int> Anim   = new("f_anim",  _ => 0);
    public static readonly SavedAttachedState<FusedCardBase, string> Name = new("f_name", _ => "");
    public static readonly SavedAttachedState<FusedCardBase, int> Upg    = new("f_upg",   _ => 0);

    protected override IEnumerable<DynamicVar> CanonicalVars => [
        new DamageVar(Dmg[this], ValueProp.Move),
        new BlockVar(Blk[this],  ValueProp.Move),
    ];

    // 卡面按稀有度换框（AssetProfile 是实例属性，可以读状态）
    public override CardAssetProfile AssetProfile => new(
        PortraitPath: Tier[this] == 2
            ? "res://campfire_fusion/images/cards/fused_gold.png"
            : "res://campfire_fusion/images/cards/fused.png",
        FramePath: FrameFor(Tier[this])
    );

    protected override async Task OnPlay(PlayerChoiceContext ctx, CardPlay play)
    {
        if (Dmg[this] > 0)
            await DamageCmd.Attack(Dmg[this]).FromCard(this)
                .Targeting(play.Target!).WithHitCount(Hits[this])   // ⚠ 名称待确认
                .Execute(ctx);
        if (Blk[this] > 0)
            await CreatureCmd.GainBlock(Owner.Creature, Blk[this], ValueProp.Move, ctx); // ⚠ 签名待确认

        switch ((FusedEffect)Effect[this])
        {
            case FusedEffect.G1: /* 数值翻倍在计算时已乘，这里不做事 */ break;
            case FusedEffect.G2: await CardPileCmd.Draw(ctx, 3, Owner); break;
            case FusedEffect.G3: await PlayerCmd.GainEnergy(1, Owner);  break; // ⚠ 名称待确认
        }
    }
}

[RegisterCard(typeof(TokenCardPool))]      // ⚠ 需要一个"不会出现在奖励里"的池
public sealed class FusedSkillCost1 : FusedCardBase
{
    public FusedSkillCost1() : base(1, CardType.Skill) { }
}
```

**关键决策：稀有度不进类名。** 若验证发现卡面还需要显示稀有度文字（而不只是换框），再按 3 档拆成 30 个类——用 T4 或脚本生成，不要手写。

**注册池的坑**：融合卡绝不能进奖励池，否则玩家会在奖励里看到一堆白板"融合卡"。用 `shouldShowInCardLibrary: false` + 一个空掉率的自定义池，或确认 RitsuLib 是否支持"仅注册不进池"。这是必须验证的点，见 §3.3 附加项。

### 4.4 火堆选项

```csharp
public sealed class FusionRestSiteOption   // ⚠ 基类名待确认
{
    public bool IsEnabled => FusionRunState.CanFuse(Owner);
    public string TitleKey => "CAMPFIRE_FUSION.option.title";
    public async Task OnSelect() => await FusionFlow.Run(Owner);
}

[HarmonyPatch(typeof(NRestSiteRoom), "CreateOptions")]   // ⚠ 方法名待确认
internal static class RestSitePatch
{
    static void Postfix(NRestSiteRoom __instance, ref List<RestSiteOption> __result)
    {
        if (FusionRunState.CanFuse(__instance.Player))
            __result.Add(new FusionRestSiteOption());
    }
}
```

要点：

- **可用性判断要放在 `IsEnabled` 里**，别在构建时过滤——否则玩家看不到灰色按钮，也看不到"材料不足"的提示。
- 次数状态必须来自 `RunSavedData`（§4.8），不能放静态字段，否则读档丢失。
- 火堆相关的"不能休息/不能锻造"遗物，按 DESIGN.md 也一并禁用融合（保持语义）。

### 4.5 卡名与描述

**名字**：运行时拼 `NameA + "&" + NameB`，存进 `SavedAttachedState<string>`，渲染时读。

**描述**：走 DynamicVar 模板，不要在代码里拼字符串：

```json
{
  "CAMPFIRE_FUSION_CARD_FUSED_SKILL_COST1.title": "{FusedName}",
  "CAMPFIRE_FUSION_CARD_FUSED_SKILL_COST1.description": "造成{Damage:diff()}点伤害。\n获得{Block:diff()}点格挡。{EffectText}"
}
```

`{EffectText}` 这种"字符串型变量"用 RitsuLib 的 SmartFormat 注册（`[RegisterSmartFormat]` / `[RegisterSmartFormatSource]`）注入，**别用 `DynamicVar` 塞字符串**——`DynamicVar` 是数值类型。

如果 SmartFormat 那条路走不通，退化为：每种效果写死一句完整描述模板（9 套），按 `Effect` 选 key。

### 4.6 揭晓流程

```csharp
public static class FusionFlow
{
    public static async Task Run(Player player)
    {
        var picked = await FusionCardSelectScreen.PickTwo(player);   // §4.6 下方
        if (picked is null) return;                                  // 取消，不扣次数

        var results = FusionRng.RollThree(picked[0], picked[1]);     // §4.9
        var chosen  = await FusionRevealScreen.Show(player, results);// 三选一

        await FusionRunState.Consume(player);                        // 扣次数、写保底
        await CardPileCmd.AddToDeck(player, BuildCard(chosen));      // ⚠ 接口待确认
        FusionRunState.RemoveMaterials(player, picked);              // 移除两张材料
    }
}
```

顺序很重要：**先扣次数再发牌**。若发牌抛异常，次数已经扣了——这比"刷出无限张融合卡"安全。更好的做法是整段包在事务里，回滚次数。

### 4.7 动画选择

规则（v0.2）：

1. 任一材料是攻击牌 → 用攻击牌的动画；两张都是攻击牌 → 二选一。
2. 两张都是技能牌 → 技能牌动画，二选一。
3. 同优先级"任意选一个"必须**确定性**：用融合 seed 取模，**不要把结果存成随机后再随机**。

```csharp
static string PickAnim(CardModel a, CardModel b, CardType resultType)
{
    var aa = AnimIdOf(a);   // ⚠ 从卡牌模型读，待确认
    var ab = AnimIdOf(b);
    bool aIsAtk = Classify(a) == CardType.Attack;
    bool bIsAtk = Classify(b) == CardType.Attack;

    if (aIsAtk && !bIsAtk) return aa;
    if (bIsAtk && !aIsAtk) return ab;
    return DeterministicPick(aa, ab);   // 同类型：按 seed 取模，结果可复现
}
```

**必须落盘**：把选中的动画 id 存进 `Anim` 字段。否则读档后重新随机，同一张卡在不同存档里动作不一样。

### 4.8 次数、保底与存档

```csharp
// 一局一份，随存档保存
public sealed class FusionRunData
{
    public int FusionCountThisAct;
    public int FusionCountTotal;
    public int PityCounter;         // 连续未出金次数
    public int LastFusedAct;
}

// 次数放 RunSavedData（RitsuLib 的局内数据），别放 static
```

保底公式：

```
goldChance = baseGoldByAct[act] + pityCounter * 0.12
if (roll < goldChance) pityCounter = 0; else pityCounter++;
```

材料品质加成在 `RollOne` 里叠加，注意**上限裁剪**（蓝 +15%、金 +8%）。

### 4.9 随机

用 RitsuLib 提供的独立 RNG，不要 `new Random()`：

```csharp
var rng = RitsuLibFramework.GetModRunRng();   // 局内，随 seed 可复现
```

好处：同一 seed 同一操作结果一致，方便复现 bug；联机时 host 决定结果。

**一次融合只取一个种子**：`seed = hash(runSeed, fusionIndex)`，然后用它派生 3 张结果 + 动画选择。不要在一次融合里反复调全局 RNG，否则中途插一个别的随机事件就会错位。

---

## 5. 代码骨架之外的三条硬规则

1. **不要在 `OnPlay` 里 `new Random()`**，也不要用 `System.Random` 做任何影响玩法的决定。
2. **不要把状态放 `static` 字段**。所有"这局还剩几次""保底计数"必须进 `RunSavedData`。
3. **不要直接删材料牌**。先确认游戏删牌的 API（`CardPileCmd.Remove` 之类），并复用它内部的"是否可移除"判定——这样"永恒"词条、以及未来新加的限制会自动生效。

> 第 3 条是省事关键：**与其自己判断"永恒"，不如问游戏"这张牌能不能移除"**。
> 融合的语义就是移除两张牌，所以合法性判定直接复用游戏的移除判定即可。

---

## 6. 本地化

```
CampfireFusion/localization/zhs/cards.json
CampfireFusion/localization/eng/cards.json
```

键名规则：`{MODID}_CARD_{类名大写snake}.title` / `.description`。

需要准备的静态文本：

| key | 中文 |
|---|---|
| `CAMPFIRE_FUSION.option.title` | 融合 |
| `CAMPFIRE_FUSION.option.disabled` | 本幕已融合 / 材料不足 |
| `CAMPFIRE_FUSION.select.title` | 选择两张牌投入火中 |
| `CAMPFIRE_FUSION.preview` | 预计产出：{Type} · {Damage} 伤害 · {Block} 格挡 · {Cost} 费 |
| `CAMPFIRE_FUSION.odds` | 白 {C}% / 蓝 {U}% / 金 {R}% |

效果名（凶暴/涌流/炽焰）也走本地化，别硬编码中文。

---

## 7. 测试计划

| 层级 | 方法 | 通过标准 |
|---|---|---|
| 单元 | `FusionMath` 纯函数，脱离游戏跑 | 20 组材料组合数值正确 |
| 集成 | 控制台指令跳到火堆 + 固定 seed | 能融合、能选、能进牌组 |
| 存档 | 融合 → 存 → 读 | 数值/名字/框/动画不变 |
| 边界 | 1 张材料、全永恒、全 X 费、空牌组 | 按钮灰化且提示正确 |
| 回归 | 与"禁止休息/禁止锻造"遗物 | 融合同样禁用 |
| 平衡 | 固定 seed 跑 10 局 | 金卡出现率 ≈ 55-65% |

**热重载**：用教程的"快速调试 & 热重载"流程，改数值不用重启游戏，否则调平衡会疯。

---

## 8. 排期

| 阶段 | 内容 | 出口标准 | 估时 |
|---|---|---|---|
| **M0** | 环境 + Entry + 火堆多一个灰色按钮 | 日志能打出"点击" | 1-2 天 |
| **M1** | 选 2 张 → 固定 12 伤 → 进牌组 → 存档往返 | 读档数值不丢 | 3-5 天 |
| **M2** | 真实公式 + 类型/费用拆类 + 名称拼接 | 任意两张牌都能融 | 3-4 天 |
| **M3** | 三档稀有度 + 三选一界面 + 概率显示 | 能稳定出金 | 3-5 天 |
| **M4** | 动画优先级 + 音效 + 本地化 + 工坊发布 | 上架 | 3-5 天 |

**M1 是分水岭**：如果 M1 的存档往返过不了，先解决它，不要继续做 M2。动态数值卡不能存档 = 整个玩法的地基是空的。

---

## 9. 风险与降级

| 风险 | 概率 | 影响 | 降级方案 |
|---|---|---|---|
| 火堆选项加不进去 | 中 | 高 | 入口挪到顶栏/地图 |
| 动态数值卡无法存档 | 中 | 高 | `RunSavedData` 旁路映射 |
| 选牌 API 不可用 | 中 | 中 | 自建 overlay（+3 天） |
| 卡名不可覆写 | 低 | 低 | 统一叫"融合"，材料名进描述 |
| 动画字段不可控 | 中 | 低 | 放弃"攻击优先"，统一 cast |
| 融合卡进了奖励池 | 中 | 中 | 换隐藏池 / 奖励过滤补丁 |

---

## 10. 参考资料

- [RitsuLib 总览（教程）](https://tutorials.sts2modding.com/docs/04-ritsulib/)
- [添加卡牌](https://tutorials.sts2modding.com/docs/04-ritsulib/04-01-add-card/)
- [添加卡牌属性（关键词 / DynamicVar / tag）](https://tutorials.sts2modding.com/docs/04-ritsulib/04-04-card-properties/)
- [数据保存（SavedAttachedState / RunSavedData / ModDataStore）](https://tutorials.sts2modding.com/docs/04-ritsulib/04-17-data-save/)
- [角色动画](https://tutorials.sts2modding.com/docs/04-ritsulib/04-15-2-character-animation/)
- [补丁系统](https://tutorials.sts2modding.com/docs/04-ritsulib/04-24-patch-system/)
- [局内数据](https://tutorials.sts2modding.com/docs/04-ritsulib/04-22-3-in-run-data/)
- [快速调试 & 热重载](https://tutorials.sts2modding.com/docs/04-ritsulib/07-quick-debug-and-hot-reload/)
- [上传创意工坊](https://tutorials.sts2modding.com/docs/04-ritsulib/11-upload-workshop/)
- [RitsuLib 源码](https://github.com/BAKAOLC/STS2-RitsuLib)
- [ModScaffold（144 个 hook 点文档）](https://github.com/L4ntern0/SlaytheSpire2-ModScaffold)

---

## 附录：第一天任务清单

1. 装好 .NET SDK 9.0 + ILSpy，把 `sts2.dll` 拖进 ILSpy。
2. 用 RitsuLibModTemplate 生成空项目，跑通"能加载 + 日志"。
3. 搜 `RestSite`，把选项类的成员抄到笔记里（这是 §3.1）。
4. 搜 `"attack"` / `"cast"`，找到动画字段（这是 §3.2）。
5. 写一个 3 行的 `FusedCost1` 卡，验证 `CanonicalVars` 读 `SavedAttachedState` 能生效（这是 §3.3）。

五件事做完，这个 mod 能不能做、要花多久，你就心里有数了。**在完成第 5 步之前，不要写任何玩法逻辑。**
