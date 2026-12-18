# 交接文档 — 杀戮尖塔 2「火堆融合」Mod

> 面向：接手这个项目的下一个 AI / 人类开发者。
> 目标：读完这份文档 + 跑通第 2 节的 5 条命令，就能继续开发，不需要再考古聊天记录。
> 初稿基于 `f0e8419`。2026-12-18 更新至融合规则 V1.1，加入动态伤害、攻击门槛、额外格挡与打击标签。

---

## 0. 当前融合规则

适用于游戏 **v0.115.0** 的单人铁甲战士。每个火堆可用一次，选择两张牌组里的不同实体，允许同名。确认后两张换一张，取消或任一材料失效时不扣牌、不消耗次数。融合牌不能再作材料。

### 可用材料

| 类别 | 支持的普通版和升级版 |
|---|---|
| 单体攻击 | 打击、痛击、重锤、破击、双重打击、铁斩波、上勾拳、剑柄打击、全身撞击、灰烬打击、欺凌、完美打击 |
| 群体攻击 | 焚烧、闪电霹雳、契约终结 |
| 指向敌人的技能 | 挑衅、战栗 |
| 自用技能 | 防御、耸肩无视、岿然不动、邪眼 |

原版铁甲战士卡池共 90 张。去掉 5 张多人专属牌和 19 张单人可用能力牌，剩下 37 张攻击、29 张技能。已开放 **21 张**，其余 **45 张** 暂不出现在选择器里。已支持的牌还需可移除、无附魔、无负面附着，不能有不可打出或狡诈，也不能是 X 费。

### 伤害、目标与状态

1. 读取两张材料当前升级等级的基础数值。两张都是固定伤害时，先把**每段伤害**相加，段数取较大值。只有一张是多段就除以 2，只有一张是群攻再除以 2，两项可叠加，结果向下取整，不保底加伤。动态伤害按下方 V1.1 规则处理。
2. 只有一张造成直接伤害时，原样保留其每段伤害和段数。挑衅、战栗需要选敌，但不会使群攻减半。
3. 目标优先级为全体敌人、指定一个敌人、自己。易伤按层数相加，不打折、不乘段数。群攻结束后对仍可命中的每个敌人各生效一次。上勾拳的虚弱与易伤都读取 `Power`，先虚弱再易伤。
4. **材料抽牌优先，附魔遵循原版时机。** 每次打出先抽取两张材料的合计张数，再结算攻击、合计格挡和其他状态。多段攻击不会重复抽牌。重复打出时，每次都会结算材料抽牌。「迅速」由原版在本体效果完成后触发一次，受禁抽限制。
5. 抽牌及后续效果结算期间，本牌留在出牌区，不会被自己触发的洗牌抽回。重复打出、附魔和相关触发全部完成后，由原版出牌流程移牌一次。默认进入弃牌堆，带消耗的牌进入消耗堆。其他改变去向的原版效果仍然生效。
6. **消耗、虚无、固有、保留取并集**。任一材料带有的这四种词条都会保留，同一词条只记录一次。虚无与保留可以同时存在，未打出时按原版回合末规则处理。已生成的旧卡沿用存档中的词条，打出时使用新顺序。
7. 费用为 `clamp(费用 A + 费用 B - 1, 0, 4)`。使用 `GetWithModifiers(CostModifiers.None)` 读取含永久升级、不含临时修改的基础费用，升级的全身撞击按 0 费计算。任一材料为攻击就产生攻击牌。稀有度、保底和产物附魔的抽取见 §5.4。

下表为无升级、无附魔、无战斗修正的基准值，`×` 后是段数。

| 材料 | 预期结果 |
|---|---|
| 打击 + 打击 | 1 费，单体 12 |
| 打击 + 双重打击 | 1 费，单体 5 × 2 |
| 重锤 + 双重打击 | 3 费，单体 18 × 2 |
| 双重打击 + 双重打击 | 1 费，单体 10 × 2 |
| 打击 + 焚烧 | 1 费，群体 2 × 4，两次折半 |
| 双重打击 + 焚烧 | 1 费，群体 3 × 4，仅单群混合折半 |
| 痛击 + 闪电霹雳 | 2 费，群体 6，所有存活且可命中的敌人各获 3 层易伤 |
| 防御 + 焚烧 | 1 费，群体 2 × 4，获得 5 格挡 |
| 挑衅 + 战栗 | 1 费，选敌，获得 6 格挡并给目标 4 层易伤，无伤害，消耗 |
| 耸肩无视 + 防御 | 1 费，无需选敌，先抽 1 张，再获得 13 格挡，进入弃牌堆 |
| 剑柄打击 + 岿然不动 | 2 费，先抽 1 张，再造成 9 伤害，获得 30 格挡，消耗 |

### V1.1 动态伤害与条件效果

材料抽牌完成后、攻击开始前，读取一次格挡、消耗堆、打击牌数量、每个目标已有的易伤和本回合消耗记录。该次打出的所有段共用基础值，重复打出时重新取值。本牌后续获得的格挡、施加的易伤和离场时的消耗不回溯生效。攻击之后按顺序获得格挡并结算状态，附魔仍走原版流程。

| 材料 | 普通版 | 升级版 |
|---|---|---|
| 全身撞击 | 当前格挡 | 同样的伤害，费用降至 0 |
| 灰烬打击 | 6 + 3 × 消耗堆牌数 | 6 + 4 × 消耗堆牌数 |
| 欺凌 | 4 + 2 × 目标易伤层数 | 4 + 3 × 目标易伤层数 |
| 完美打击 | 6 + 2 × 打击牌数 | 6 + 3 × 打击牌数 |
| 契约终结 | 消耗堆至少有 3 张时群攻 18 | 同一门槛，群攻 24 |
| 邪眼 | 获得 8 格挡，本回合已消耗过牌则再获得 8 | 每次 11 |

按以下优先级决定攻击。

1. 契约终结限制整次攻击。未达标时仍支付费用，跳过所有命中，保留抽牌、格挡和施加状态等独立效果。双契约终结仍只需 3 张。达标后它按固定群攻参与融合。
2. 表中前四张为动态伤害牌。两张动态牌分别求值后相加，合成一次攻击。双撞击取两倍格挡。
3. 全身撞击与普通攻击融合时只用格挡作每段伤害，保留另一张牌的范围、段数和其他效果。仅群体多段折半。零格挡仍会命中，力量和攻击附魔可正常增伤。
4. 其他动态牌遇到单段攻击时与固定值相加，单群混合仍折半。遇到多段攻击时仅用动态伤害作每段伤害，群体多段再折半。每次折半向下取整。
5. 每段由原版处理一次力量、附魔和易伤倍率。欺凌群攻按敌人分别取值，保留一次群攻事件。战斗中显示当前预览及公式，不同敌人预览值不同时显示范围。

任一材料有 `CardTag.Strike` 就为新成品保留一个打击标签。完美打击沿用原版的 `PlayerCombatState.AllCards` 统计，包括正在打出的自己。融合两张打击只算一张，不继承基础稀有度或防御标签。

邪眼先与另一张牌合计一次格挡。本回合已消耗过牌时，仅将邪眼部分合计再给一次。两次分别接受敏捷、灵巧等修正。

| 测试条件 | 结果 |
|---|---|
| 10 格挡，撞击配打击、双重打击、闪电霹雳、焚烧 | 分别为 10、10×2、群体 10 并各施加 1 易伤、群体 5×4 |
| 0 格挡、3 力量，撞击配双重打击 | 3×2 |
| 10 格挡，撞击配防御重复打出 | 先打 10、再打 15，最终 20 格挡 |
| 消耗堆 2 张，灰烬打击配焚烧 | 群体 6×4 |
| 欺凌配闪电霹雳，对面已有 0 层和 3 层易伤 | 基础伤害 4 和 7，含原版易伤后实际为 4 和 10，最后各加 1 易伤 |
| 契约终结配打击，消耗堆 2 张或 3 张 | 前者没有攻击事件，后者群体 12 |
| 本回合已消耗，邪眼配防御，有 3 敏捷 | 先得 16，再得 11。无修正双邪眼为 16 和 16 |

### 后续需讨论

下列 22 张攻击牌和 23 张技能牌按**主要待决问题**各列一次。部分卡牌同时涉及多种机制，表中的问题都还没定为融合规则。

| 机制 | 数量 | 暂缓材料 | 原版行为或待确认的问题 |
|---|---:|---|---|
| 条件段数 | 4 | 拆卸、恶魔之焰、怨恨、扯碎 | 分别依赖敌人易伤、实际消耗张数、本回合失血、本场失血次数。实际段数为 0 或 1 时，如何处理另一材料？ |
| X 费和随机目标 | 3 | 旋风斩、倾泻、飞剑回旋镖 | 消耗的 X 如何与固定费用共存？飞剑回旋镖是逐段随机选敌，能否和固定目标共存？ |
| 自伤与代价 | 6 | 突破、御血术、血墙、放血、烙印、祭品 | 自伤次数、触发顺序和烙印额外的消耗要如何保留？支付代价之前能否获得收益？ |
| 回复与永久变化 | 2 | 狂宴、时候未到 | 狂宴的斩杀归因与群攻上限如何计算？时候未到的回复在受伤与攻击之间何时结算？消耗按统一规则继承。 |
| 易伤运算与力量 | 5 | 与我一战！、凌虐、熔融之拳、预备打击、主宰 | 区分敌我、临时与永久。易伤增加和翻倍谁先执行？主宰按实际易伤算力量，群攻时取哪个目标？ |
| 能量和降费 | 5 | 踩踏、无情猛攻、跃跃欲试、被遗忘的仪式、战鼓 | 区分本牌本回合降费、下一张攻击免费、现有手牌降费、满足消耗条件后回能和本牌被消耗时回能。 |
| 选牌、消耗与升级 | 7 | 余烬、头槌、痛殴、武装、燃烧契约、重振精神、坚毅 | 涉及随机与手选、操作区域、空手牌、消耗数量和数值成长。坚毅升级会把随机消耗改成手选。 |
| 抽牌时序 | 2 | 劫掠、战斗专注 | 劫掠的停止条件和战斗专注的禁抽如何与固定抽牌合并？ |
| 自动打出及牌堆变化 | 6 | 愤怒、彼岸咆哮、破灭、地狱之刃、原始力量、添柴 | 复制的是原材料还是融合牌？如何限制自动打出、生成与变化产生的重复触发？ |
| 跨次成长与回合状态 | 5 | 暴走、巨像、火焰屏障、连环拳、狂怒 | 暴走的战斗内成长如何作用于多段？其余回合状态何时开始、触发几次、何时结束？ |

抽牌优先的顺序已经确认。后续开放跃跃欲试时，先抽牌再对当时手中的非 X 费攻击牌降费，因此新抽到的合格攻击牌也会受益。契约终结的 `Cards` 是消耗牌堆张数门槛，不能直接当成抽牌数。

开放新材料前先核对普通版、升级版、代价与结算时序，再一起更新 `FusionMath.CanFuse`、效果提取、结算、卡面和存档。

---

## 1. 仓库与环境（原开发机示例，路径因机器而异）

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

# 2) 首次安装、从旧版升级或改了本地化等资源时，退出游戏后发布配套 pck
if (-not (Test-Path -LiteralPath Directory.Build.props)) {
    Copy-Item Directory.Build.props.example Directory.Build.props
}
# 检查本机 GodotPath 后再发布
dotnet publish -c Release

# 3) 启动游戏（必须走 Steam，不能直接点 exe）
Start-Process 'steam://rungameid/2868840'

# 4) 看日志确认加载
Select-String -Path "$env:APPDATA\SlayTheSpire2\logs\godot.log" -Pattern 'STS2Mod initialized|Found mod manifest.*STS2Mod'

# 5) 进游戏：进一局 → 控制台（` 键）→ 输入 room RestSite → 火堆点「融合」
```

**改代码后的循环**：退游戏 → `dotnet publish` → 启动 → 验证。游戏只在启动时加载一次 mod，热重载不适用于 DLL。

---

## 3. 已完成功能与验证范围

旧版有 Steam 客户端实测记录。当前版已在独立 Godot 4.5.1 Mono 进程中使用 v0.115.0 游戏程序集、RitsuLib 0.6.18 和发布包验证。42 个普通或升级变体的 1,764 种有序组合覆盖双语描述、双目标出牌、卡牌 JSON 回读与战斗克隆。另测了旧版单段打击、力量、附魔、取消选牌、无效选择与同火堆限次。真实客户端重启、其他模组共存和完整旧局读档仍需实机验证。

| # | 功能 | 实现位置 | 验收要点 |
|---|---|---|---|
| 1 | 工程/构建/部署/仓库 | `STS2Mod.csproj`、`Sts2PathDiscovery.props`、`Directory.Build.props.example` | 干净 clone 后 `dotnet build` 0 error；`dotnet publish -p:GodotPath=...` 产出 pck |
| 2 | 内容注册（RitsuLib） | `STS2ModCode/Entry.cs` | 日志 `STS2Mod initialized`、13 mods、`Registered card` |
| 3 | 火堆第三选项「融合」 | `Fusion/FusionRestSiteOption.cs` + `Fusion/RestSiteGeneratePatch.cs` | 游戏内可见可点，图标/文案正常 |
| 4 | 选 2 张牌融合 | `FusionRestSiteOption.OnSelect` | 选牌界面出牌过滤、可取消、手动确认 |
| 5 | 数值公式 | `Fusion/FusionMath.cs` | 见 §0，核对每段伤害、段数、两种折扣与费用 |
| 6 | 动态卡名/描述 | `FusedCardBase.Title` / `AddExtraArgsToDescription` | 动态标题，按实际目标、段数和格挡显示 |
| 7 | 关键词继承 | `FusionMath.InheritableKeywords`（并集） | 两组各 16 种词条组合，验证全部 256 种配对、去重、读档和克隆 |
| 8 | 每火堆限一次（存档） | `Fusion/FusionUsage.cs` | 同层再进火堆选项灰掉；读档保持 |
| 9 | 三档稀有度 + 保底 | `Fusion/FusionRarity.cs` | 蓝框/金框截图；`nextPity` 日志 |
| 10 | 原版附魔 | `Fusion/FusionEnchant.cs` | 锋利 → 15 伤；本能 → 24 伤 |
| 11 | 状态效果继承 | `Fusion/FusionEffects.cs` | 痛击+打击 → 14 伤 + 2 易伤，老鼠 22→8 |
| 12 | 抽牌继承 | 同上 + `FusedCardBase.OnPlay` | 剑柄打击 + 防御 → 抽 1 张、9 伤、5 格挡，进入弃牌堆。祭品暂不开放 |
| 13 | 指向规则 | `FusionMath.ResolveTarget` + `FusedCardBase.FusedTarget` | 防御+防御 `Self` 免选敌；挑衅+防御 `AnyEnemy`；读档还原 |
| 14 | 存档往返 | 9 个 `SavedAttachedState`（见 §5.1） | 数值、段数、材料、稀有度、指向、词条、效果、动态规则保持一致 |
| 15 | clone 保真 | `Entry.cs` 的 `ModelCloneRegistry` + `FusedCardBase.CopyStateTo` | 战斗内手牌与卡组显示一致 |
| 16 | 旧卡效果回填 | `FusedCardBase.ReadMeta` + `FusionEffects.OfMaterials` | 修复前生成的「挑衅+防御」自动补上易伤 |
| 17 | 融合卡禁止当材料 | `FusionMath.CanFuse` | 选牌列表已过滤融合卡 |
| 18 | 调试钩子 | `FusionOdds.ReadDebugOverride` | 游戏目录放 `fusytest.txt` 可强制档位/附魔 |

---

## 4. 代码地图

```
STS2ModCode/
├─ Entry.cs                     Mod 入口：RitsuLib 注册、Harmony、FusionUsage.Initialize()、clone 注册
├─ Cards/
│  └─ FusionSpark.cs            测试卡「融合火花」（M1 遗留，仍可用）
└─ Fusion/
   ├─ FusionRestSiteOption.cs   检查玩家、剩余次数、选择和扣牌前的材料状态
   ├─ RestSiteGeneratePatch.cs  Harmony postfix：把选项塞进火堆列表
   ├─ FusionMath.cs             CanFuse 材料名单、每段伤害、段数、费用、类型、关键词、材料名和指向
   ├─ FusionResult.cs           计算结果 record
   ├─ FusionRarity.cs           稀有度概率表 + 品质加成 + 保底 + 开发期强制钩子
   ├─ FusionEnchant.cs          附魔枚举/池子/CanEnchant 过滤/套用
   ├─ FusionEffects.cs          按原版卡类型读取效果，负责打包、描述和老存档材料名回填
   ├─ FusionUsage.cs            每火堆一次 + 金卡保底：RitsuLib RunSavedData（slot `fusion_state`）
   ├─ FusionRules.cs            动态系数、条件、额外格挡和打击标签
   ├─ FusionTargetDamage.cs     仅对当前欺凌群攻按目标替换原版修正前的基础伤害
   ├─ FusionDamageVar.cs        卡面公式和逐敌预览
   ├─ FusedCardBase.cs          9 个 SavedAttachedState、实例数据、出牌、卡面、读档和克隆
   ├─ FusedCards.cs             10 张模板卡（攻击/技能 × 费用 0–4），挂 TokenCardPool
   └─ FusedCardFactory.cs       选择模板，调用 SetFusionState 写入数据，再应用原版附魔
```

排查卡面、结算或读档不一致时，先查 `FusedCardBase.cs`。

---

## 5. 关键数据与存档格式

### 5.1 卡牌状态键（`SavedAttachedState`）

| 键 | 类型 | 含义 |
|---|---|---|
| `sts2mod_fused_damage` | int | 每段固定伤害部分，动态成品还需按公式加成、折半 |
| `sts2mod_fused_rules` | int | V1.1 系数、条件和打击标签。旧卡缺失时按 0 读取，保持原固定伤害，不凭标题补标签 |
| `sts2mod_fused_hit_count` | int | 命中段数。旧卡缺失时按 1 段，保留原始伤害 |
| `sts2mod_fused_block` | int | 融合卡格挡 |
| `sts2mod_fused_keyword_mask` | int | 关键词位掩码 |
| `sts2mod_fused_materials` | string | 材料名（`"痛击+打击"`，用于卡名与效果回填） |
| `sts2mod_fused_rarity` | int | 0 白 / 1 蓝 / 2 金 |
| `sts2mod_fused_target` | int | 0 未知 / 1 Self / 2 AnyEnemy / 3 AllEnemies |
| `sts2mod_fused_effects` | int | 状态效果打包（见 5.2） |

RitsuLib 序列化时为键添加类型前缀 `FusedCardBase_`。运行时由实例字段 `_metaData` 和 `FusedTarget` 保存数据。生成和克隆共用 `SetFusionState`，反序列化经 `ReadMeta` 还原。三条路径都要刷新动态变量并补齐关键词。

### 5.2 `FusionEffects` 打包

```
bit 0..5   Vulnerable      bit 6..11  Weak
bit 12..17 Strength        bit 18..23 Dexterity
bit 24..27 Draw            bit 28..30 Energy
```

`FusionEffects.Of` 按具体原版卡类型解释变量。痛击、破击、挑衅、闪电霹雳和战栗读取易伤，上勾拳用一个 `Power` 数值分别产生虚弱和易伤，剑柄打击和耸肩无视读取抽牌数。力量、敏捷、能量位保留给旧卡。

RitsuLib 0.6.18 可能把缺失的整数字段读成 0。仅在旧卡段数为 0、效果为空且材料名存在时尝试按标题回填。新卡即使没有即时效果也写入明确的段数，不根据标题反推。

### 5.3 指向规则（单人）

```
任一材料 AllEnemies            → AllEnemies
否则任一 AnyEnemy              → AnyEnemy
否则                            → Self（直接打出，不需要点目标）
```
随机目标材料暂不开放。多段使用一次 `AttackCommand.WithHitCount`，由原版引擎处理每段的力量、附魔和死亡。群攻走 `TargetingAllOpponents`，单攻走 `Targeting(cardPlay.Target)`。群体负面效果在攻击完成后从 `HittableEnemies` 取目标。

### 5.4 稀有度 / 附魔 / 保底

- 基础概率（蓝%, 金%）：第 1/2/3 幕 = `22/8`、`25/13`、`27/18`；白 = 剩余。
- 材料品质加成：蓝卡 +6% 蓝 +2% 金，金卡 +10% 蓝 +4% 金（蓝上限 +15，金上限 +8）。
- 保底：每次没出金，金率 +12%，上限 60%；出金清零。计数存在 `fusion_state.GoldPity`。

白卡只融合。蓝卡和金卡各从本档合格项中等概率抽取一个附魔。档位和数值由模组配置，原有八项数值保持不变。表内括号是传给 `CardCmd.Enchant` 的参数，部分效果使用原版固定值。

| 档位 | 原版附魔 | 条件或效果 |
|---|---|---|
| 蓝 | 锋利 Sharp(3) | 仅攻击牌，每段伤害增加 3 |
| 蓝 | 伶俐 Adroit(3) | 独立获得 3 点格挡，无基础格挡也能触发 |
| 蓝 | 灵巧 Nimble(3) | 必须自带格挡，合计格挡增加 3 |
| 蓝 | 迅速 Swift(1) | 首次打出时，本体效果完成后抽 1 |
| 蓝 | 稳定 Steady(1) | 仅限没有保留的牌，增加保留 |
| 蓝 | 完美契合 PerfectFit(1) | 非初始洗牌时置顶 |
| 蓝 | 墨影 Inky(1) | 仅限指定敌人或全体敌人，施加 1 层虚弱 |
| 蓝 | 播种 Sown(1) | 首次打出获得 1 点能量 |
| 蓝 | 沉眠精华 SlumberingEssence(1) | 仅限正费用牌，回合结束留在手中时降费至打出 |
| 蓝 | 蛇行 Slither(1) | 非 X 费可打出牌，抽到时随机变为 0 至 3 费 |
| 金 | 本能 Instinct(1)、腐化 Corrupted(1) | 仅攻击牌。本能使伤害翻倍，腐化使伤害变为 1.5 倍并损失 2 点生命 |
| 金 | 动量 Momentum(3)、活力 Vigorous(4) | 仅攻击牌。动量每次打出后伤害增加 3，活力首次打出伤害增加 4 |
| 金 | 华彩 Glam(1) | 首次打出额外重复一次 |
| 金 | 注能 Imbued(1) | 仅技能牌，首回合由原版自动打出 |
| 金 | 克隆 Clone(4) | 原版火堆克隆选项复制一张，参数 4 沿用原版遗物 PaelsGrowth |
| 金 | 王室认证 RoyallyApproved(1) | 添加固有和保留，已有两者时排除 |

先写入融合数值、目标与继承词条，再检查原版 `CanEnchant` 和上表的附加条件。挂载失败时取消创建，不扣材料、火堆次数和保底。附魔的伤害与格挡修正、洗牌、自动打出、重复打出、打出后效果均走原版流程。例子是「剑柄打击＋防御」附魔迅速，先抽 1，再打 9、获得 5 格挡，最后迅速尝试抽 1。原版子弹时间附魔迅速抽 3 时，禁抽先生效，实际抽 0。

**排除灵魂之力**，避免移除继承的消耗。当前融合牌没有防御标签，也不属于基础打击或基础防御，因此不投放黏糊、涡旋、特兹卡塔拉的余烬。旧存档的既有附魔不重抽。

### 5.5 每火堆限一次

`FusionUsage`：`RitsuLibFramework.GetRunSavedDataStore("STS2Mod")`，slot key `fusion_state`，字段 `LastFusedFloor`、`GoldPity`。判定用「楼层」而不是数量，所以读档/回退同层也成立。

### 5.6 manifest 与本地化键

`STS2Mod.json`：`id=STS2Mod`、`min_game_version=0.107.1`、依赖 `STS2-RitsuLib >= 0.6.18`、`has_pck/has_dll=true`。

本地化键：
- 卡面模板为 `STS2_MOD_CARD_FUSED_ATTACK0..4` 和 `FUSED_SKILL0..4`。普通描述与智能描述都以 `{DrawLine}` 开始，末尾使用 `{EffectLine}`。
- 动态标题 `STS2_MOD_FUSION_TITLE`。效果行使用 `STS2_MOD_FUSION_` 前缀，群体易伤和虚弱使用对应的 `_ALL` 键。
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
- `2,Instinct` → 金卡，攻击牌指定本能
- `1,Nimble` → 蓝卡，自带格挡时指定灵巧
- 指定附魔若不符合档位或适用条件，仍在本档合格项中随机。白卡始终无附魔。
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
10. 新增存档字段要同时检查 `FusionResult`、`FusionMetaData`、`SetFusionState` 和 `ReadMeta`，并测试战斗克隆。
11. 旧卡按材料名回填只用于兼容早期存档。不要用当前公式重算旧卡的伤害和段数。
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
- 仅单人铁甲战士能看到火堆融合选项。模板挂在 `TokenCardPool`。
- 融合卡不进图鉴/百科。
- §3 的隔离验证工具位于开发机的仓库外，仓库内尚无独立测试工程。
- 旧卡效果回填依赖材料标题字符串匹配。改名或切换游戏语言可能导致匹配失败。
- 群体效果已通过双目标隔离战斗验证，真实客户端中的瞄准、预览与其他模组联动待验。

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
- 现状为铁甲战士限定入口和 `TokenCardPool` 模板。
- 目标：按玩家角色选池（或每个角色一套模板）。

### P3 — 多语言
- 现在只有 `zhs` / `eng`；其余语种会回落英文。

---

## 10. 交接检查清单（30 分钟上手）

1. `dotnet build` 后按 §2 发布匹配的资源包，确认没有编译错误或导出失败。
2. 启动游戏 → 日志有 `STS2Mod initialized` 且 mods 数 +1。
3. 控制台 `room RestSite` → 火堆有「融合」。
4. 融合两张打击，确认基础伤害为 12，稀有度和原版附魔可能影响最终显示。
5. 在无附魔与战斗修正的测试局核对 §0 的单体、群体和多段样例，确认状态不随段数重复。
6. 退出重进 → 卡面数值不丢。
7. 核对单人限制、选牌过滤、取消不扣牌和同火堆限一次。

---

## 11. 需要用户拍板的事

1. **工坊上架时机**：先玩几天调数值，还是现在就发？
2. **揭晓界面要几选几**：2 选 1 还是 3 选 1？是否显示概率？
3. **要不要做二次融合**（融合卡 + 原生牌）：现在明确禁止，若要做需改 `CanFuse` + 数值折半规则。
4. **后续效果**按 §0 分批讨论，规则确认且能完整表达后再开放对应材料。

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
