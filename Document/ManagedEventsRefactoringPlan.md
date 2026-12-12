# Refactoring Plan: 托管活动模块

- Baseline map: [ManagedEventsArchitectureBaseline.md](ManagedEventsArchitectureBaseline.md)（base `221e58376`）
- Deviation report: [ManagedEventsArchitectureDeviations.md](ManagedEventsArchitectureDeviations.md)
- Selected findings: D-01～D-17 全部；D-18 随相关工作包处理

已定决策（2026-12-11，用户）：
- 通关观察型进度改为订阅可靠领域事件，各活动独立事务；结算画面奖励留在通关事务内，走贡献型登记。
- 扩展点按四类处理：事件吸收（观察型）、登记贡献型、登记认领型（按键唯一）、纯声明。
- 活动声明分“受控内容”（服务端通用开放门唯一权威）与“客户端开放表现”（定时行、日历标记编号、NPC，可选，带证据等级）。客户端信号对照表另立后续任务。
- 线上字节以 `ManagedEventBaselineTests` 录制为准。除通关后活动刷新时序（见 W2 风险）外，保持不变。

通用规则：
- 每个工作包按“扩展 → 迁移 → 收缩”执行，收缩必做；每步一个检查点提交，失败按检查点回退。
- 迁移以活动为单位分小组，每组跑：Unit、对应活动的 Host 流程测试、`ManagedEventBaselineTests`。
- W0 的棘轮守护贯穿全程：主干对具体活动的引用只减不增，最终清零。

## Order

| Order | Work package | Findings | Disposition | Depends on | Reason for position |
|---|---|---|---|---|---|
| W0 | 棘轮守护 | 全部 | — | — | 先锁住现状，防止迁移期间再长出新引用；特征检查放到各工作包开头 |
| W1 | 声明模型扩展 | D-03、D-06、D-12、D-13、D-17 的扩展部分 | create a home | W0 | 表层与受控内容都依赖新的声明结构 |
| W2 | 通关事实与观察型订阅 | D-01、D-07、D-18b | return home | W0 | 最高严重度；只复用现有事件机制，先做能确立模式 |
| W3 | 商店认领与贡献 | D-02 | create a home（E6c 登记点） | W0 | 高严重度，两份名单已漂移 |
| W4 | 聊天指令认领 | D-04 | create a home（E6d 登记点） | W0 | 高严重度，持续增长 |
| W5 | 道具、完成券、传送认领 | D-05、D-08 的传送部分 | create a home（E6e）+ 复用 `IPackageOpeningParticipant` 形态 | W0 | 已有键冲突 0x83 |
| W6 | NPC 与日历表层声明化 | D-03、D-12、D-13、D-17 | return home（A 层 + E2/E3） | W1 | 每个带 NPC 的活动都要改主干 |
| W7 | 受控内容与通用开放门 | D-06、D-10 的 Kronos/三国部分 | return home（A 层 + E1） | W1 | 同一事实两处存放 |
| W8 | 效果贡献：疲劳、经验、强化、buff、结算奖励、掉落 | D-08、D-11、D-16 | create a home（E6b/E6h 贡献点） | W2 | 结算奖励贡献在 W2 预留 |
| W9 | 任务与城镇认领 | D-09、D-10 | create a home（E6f/E6g 按任务 ID、城镇 ID 登记） | W7 | 城镇准入的一部分先由 W7 承接 |
| W10 | 安放与登记收敛 | D-14、D-15、D-18a/c/d | return home（E4/E7） | W2～W9 | 搬文件放最后，避免与迁移改动相互冲突 |
| W11 | 文档与基线收尾 | Baseline Issues | change the baseline（文档同步） | W10 | 规则落定后一次写准 |
| W12 | 删除聊天指令 | 验收后用户决定 | change the baseline（E6d 不再承接活动） | W11 | 实机验收后追加 |

## W0 棘轮守护

- Disposition: 守护先行，不改行为
- Target: 新增架构测试“主干不得引用具体活动”。具体活动 = 实现 `IManagedEventDeclaration` 的类型，及活动归属文件中的顶层类型（名字在主干另有同名声明的除外）。活动归属 = Application／Abstractions／Persistence 的 `Events/Features/**`、`GmWeb/ManagedEvents/Features/**`、与活动目录同名的 `Protocol/Game/<活动>/` 与 `Infrastructure/Content/Pvf<活动>*`，以及测试中显式列出的、暂放在框架根目录的活动文件（W10 归位）。主干 = 活动归属、`Dfo.Server.Host` 与 `*Registration.cs`／`*Module.cs` 组合登记以外的生产代码。按标识符 token 扫描，沿用 `ManagedEventFrameworkArchitectureTests` 的解析方式
- Variation shape: not applicable
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | `ManagedEventTrunkIsolationArchitectureTests` 把当前违例列入 `ManagedEventTrunkReferences.allowlist.txt`（文件 → 被引用的活动类型）；新增引用即失败，引用消失而条目未删也失败。`UPDATE_MANAGED_EVENT_TRUNK_ALLOWLIST=1` 只能删去已消失的条目，不能接纳新引用 | 无行为变化 | Unit 通过 | 删测试 |
| 2 | expand | 特征检查不在 W0 集中补，改在每个工作包第 1 步补齐本包要迁移的行为（通关进度、商店准入与限购计数、聊天指令、开盒与完成券动作码等）；缺 Host 流程覆盖的先补 | 现有行为 | 新测试在该包起点通过 | 删新测试 |
| 3 | contract | 每个后续工作包收缩时删去对应白名单条目；W10 结束时白名单为空，测试转为纯禁止 | — | Unit | — |

## W1 声明模型扩展

- Disposition: create a home（A 层声明结构）
- Target: `ManagedEventDefinition` 平铺增加四项，与现有 `ScheduledTargets` 并列组成客户端表现：
  - `ControlledContent`：副本、任务、城镇 ID 列表，每个 ID 只属于一个活动；声明后定时副本与定时任务必须在其中。
  - `Calendar`：日历详细行（客户端编号改写、链接键、客户端设置）与标记行，标记行编号可由多个活动共用。
  - `TownNpcs`：框架经 `0x027F` 放置的点位（城镇、区域、坐标、朝向），框架统一做地图及 `(r)`／`(f)` 变体的静态点位冲突检查。原生静态点位仍由定时行或标记行驱动，不在此登记。
  - `Deployment`：部署分节名与可关闭表层，开关键 `<分节>:Enable<表层>`，与现有 `MoroLaboratory:EnableTownNpc` 等键同形。
  日历行与 NPC 点位可选登记证据等级 `ManagedEventEvidence`，未登记为空。动态部分通过可选接口 `IManagedEventDynamicSurface`（日历调整或追加、NPC 内容前提、内容解析出的点位）提供。
- Variation shape: data-only 为主；约 27% 日历、少数 NPC 需要动态（见 D-12、D-03）
- Change closure after refactoring: 新增带 NPC 与底部图标的活动只写声明；从声明类型即可找到全部表层
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 新增声明字段与动态接口；宿主构建时校验：编号唯一、NPC 点位唯一、受控内容引用合法、开关键命名 | 现有声明不填新字段，行为不变 | Unit + `ManagedEventRegistrationTests` 扩展 | 回退提交 |
| 2 | expand | 框架执行器：按开放状态从声明生成日历条目、定时行、NPC 显示集合，与现有手写路径并存、尚无活动使用 | 无变化 | 单元测试：声明 → 帧与手写实现逐字节相同（用 2～3 个活动做对照） | 回退提交 |

收缩在 W6、W7 中完成。

## W2 通关事实与观察型订阅（D-01、D-07）

- Disposition: return home（E6a 发布事实，活动订阅）
- Target:
  - E6a 在通关事务内统一判定一次“有效通关”，发布通用事件 `DungeonClearSettled`（稳定名 `dungeon.clear-settled` v1）。字段：账号、角色、副本、难度、runId、结算等级、通关时刻、`IsPractice`、`IsOrdinary`、`ConsumedFatigue`、通关成员。
  - 各活动以 `AddDomainSubscriber<DungeonClearSettled, …>(…, Reliable)` 订阅，在独立事务内按 runId 幂等记进度，按通关时刻判断活动开放。进度变化时记录 `ManagedEventProgressChanged`，由框架的 LiveOnly 订阅者在提交后向该角色投影 `EventSignal`（可靠订阅者在未提交事务内不能投影）。
  - 事件携带原始通关事实与共同基础判定 `IsOrdinaryClear`；本人参与、消耗疲劳、推荐等级等仍是各活动自己的条件，迁移时逐个保持现有口径。
  - 结算画面奖励（南瓜斧头、牧场棉花）改走新增的贡献型 `IDungeonClearRewardContribution`（同事务、显式顺序、返回物品回执）。
  - `ClearExperienceResult` 删去活动字段，协议的 OR 链与回执数组改为遍历通用贡献结果。
- Variation shape: shared flow with variation points（每活动的附加条件不同，基础判定相同）
- Change closure after refactoring: 新增通关记进度的活动只改活动目录（订阅者 + 登记一行）；主干零改动，可由 W0 守护证明
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 定义 `DungeonClearSettled` 与有效通关判定（单处），通关事务内与 `DailyChallengeDungeonSettled` 并行发布；建立 `ManagedEventProgressChanged` 刷新通道 | 现有结算不变 | Unit：判定口径表驱动测试，覆盖 D-07 所列 5 种写法的差异；Host：发布一次且同事务 | 回退提交 |
| 2 | expand | 定义 `IDungeonClearRewardContribution`，结算遍历已登记贡献（初始为空） | 不变 | Unit | 回退提交 |
| 3 | migrate | 分组迁移（每组 3～4 个活动）：活动订阅事件，删除结算中的对应调用与结果字段，活动客户端参与者改由 `EventSignal` 刷新。顺序：周签到/每日签到 → 四日/拼图/气球/浮潜 → 老虎机/训练/幸运抽取/麻将 → 宾果/塞丽亚委托/凤凰/推荐通关/成长装备/魔豆/每日领主塔 | 每组活动的进度值与最终帧内容（允许从结算 CMD 移到随后的活动作业） | 每组：本包开头补齐的特征测试、对应 Host 流程测试、`ManagedEventBaselineTests` | 该组提交 |
| 4 | migrate | 南瓜斧头、牧场棉花改为结算奖励贡献 | 结算画面回执内容与顺序 | Host 结算流程测试 + 录制 | 该提交 |
| 5 | migrate | 每日挑战订阅改到 `DungeonClearSettled` | 每日挑战进度 | Host 测试 | 该提交 |
| 6 | contract | 停止发布 `DailyChallengeDungeonSettled`，删除类型与登记；删除 OR 链、回执数组、结果记录活动字段；结算构造函数不再含活动服务；删 W0 对应白名单 | — | W0 守护、全量 Unit、Host | 该提交 |

按 PR 拆分：W2a 为第 1、2 步；第 3 步每组一个 PR；第 4～6 步一个 PR。

Risks:
- **线上时序变化**：活动刷新帧从结算 CMD 移到随后的活动作业，录制中通关场景的帧顺序会变化。按 `ManagedEvents.md` 重录，逐行审阅，只允许“同内容、后移”。
- **通关后的日历重发**：每次 `EventsChanged` 刷新都重发日历与定时行；LiveOnly 合并键只在同一事务批次内生效，而各活动订阅者事务独立，一次通关推进几个活动就刷新几次。重发内容与已有的签到领取、每日重置等活动信号同类，不改变客户端读到的状态；录制按此审阅。各活动参与者改为响应本活动的 `EventSignal(活动 ID, "dungeon-clear")`；迁移每组时核对哪些参与者原本只是顺带响应全局 `DungeonClear` 刷新。
- **已持久化的旧事件投递**：部署时库里可能残留未处理的旧通关事件投递。旧事件名已删除，这些投递按未知事件进入终止失败，记录保留；不补迁移。部署前若需确认，查 `domain_event_deliveries` 中未完成的旧事件投递。
- **重试导致重复**：订阅者必须以 runId 幂等。每个订阅者都要有一个“同事实投递两次只记一次”的测试。

## W3 商店认领与贡献（D-02）

- Disposition: create a home（E6c 登记点）
- Target:
  - 认领型 `INpcShopParticipant`，按商店 ID 或 NPC ID 登记，宿主构建时校验唯一，回答准入。购买准入与查询准入由同一登记回答，消除两份名单。
  - 贡献型 `INpcShopCounterScope`（限购计数范围，按 NPC ID 登记，与计数键一致）、`INpcShopPriceContribution`（替代货币，按 NPC ID 与商店 ID 登记）。
- Variation shape: shared flow with variation points
- Change closure after refactoring: 新商店活动只在活动目录登记参与者
- Decision needed before starting: crane 不是托管活动，按同一登记点接入（主干领域也可登记）

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 定义三个登记接口与按键分派器；商店服务先查登记、未命中再走旧链 | 不变 | Unit：键冲突在构建时失败 | 回退 |
| 2 | migrate | 逐个活动迁移准入（17 个，分 4 组），浮潜计数范围与训练替代货币迁为贡献 | 各活动商店准入、限购计数键、价格 | 本包开头补齐的商店特征测试；mahjong 查询差异按“查询与购买同口径”修正并在测试中显式断言 | 每组提交 |
| 3 | contract | 删除 `||` 链、查询名单、`snorkeling` 计数调用与 `GameBuyItemCommand` 的浮潜判定；删白名单 | — | W0、Unit、Host | 该提交 |

Risks: 限购查询改为与购买同口径。原查询链缺少麻将、哥特派对、史诗之路，这三家的查询结果从“直接返回计数”变为按购买准入拒绝；娃娃机兑换只按商店 ID 判定，查询不带商店 ID，行为不变。这是有意的行为修正，在提交说明中写明。

## W4 聊天指令认领（D-04）

- Disposition: create a home（E6d 登记点）
- Target: `IChatCommandParticipant`，按指令词（行首第一个词，不区分大小写）登记，构建分派表时校验唯一；所有指令只读区域聊天。登记时声明截获阶段（通用检查之前或之后），由聊天 CMD 在固定阶段统一分派。删除活动 partial 与散落的 `*Chat.cs` 入口，它们移入各活动协议切片。巨型南瓜原先位于会话检查之后、会话窗口检查之前；区域聊天不经过会话窗口检查，并入“之后”阶段不改变行为。
- Variation shape: shared flow with variation points
- Change closure after refactoring: 新指令只在活动切片登记，截获阶段在登记处可见
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 定义登记接口、前缀冲突校验、按阶段分派；未命中走旧链 | 不变 | Unit | 回退 |
| 2 | migrate | 逐个迁移 13 个活动，保留各自当前的截获阶段 | 各指令行为、截获位置 | 本包开头补齐的聊天特征测试、Host 流程 | 每组提交 |
| 3 | contract | 删除 if 链、活动服务注入、partial 与 `*Chat.cs`；删白名单 | — | W0、Unit | 该提交 |

## W5 道具、完成券、传送认领（D-05、D-08 传送部分）

- Disposition: create a home（E6e 登记点，形态同 `IPackageOpeningParticipant`）
- Target:
  - `IStackableUseParticipant` 按物品 ID 登记。
  - `IQuestClearCouponAction` 按动作码登记，构建时校验唯一；0x83 由豆茎拥有，宝石对战按碎片物品 ID 认领，物品认领优先。
  - 传送药水按 NPC 登记落点：`INpcTeleportDestination` 按 NPC ID 唯一；内容源接受所有 NPC 传送药水，请求的区域须与落点一致。
  - 主干结果改为通用回执加活动自己的结果类型（`ItemUseOutcome`、`QuestClearCouponSettlement`），活动帧由活动登记的组帧方或动作方发出。帧仍用事务内的状态快照，不在提交后重读，回包内容与原先一致。
  - 内容记录中的 `BingoMaximumNumber`、`GuessNumberDigit` 等活动字段改为通用的 `ActionOperands`，动作名与操作数由活动规则服务解释。
  - 史诗之路入场券仍由主干入场券服务按物品判定，排在动作码分派之前；随入场券服务一起处理。
- 拆分：W5a 道具使用与堆叠动作；W5b 传送与内容记录字段。
- Variation shape: different behavior（每个道具效果不同），按键分派
- Change closure after refactoring: 新道具或动作码只在活动目录登记
- Decision needed before starting: none

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 三个登记接口与分派器，未命中走旧路径 | 不变 | Unit：键冲突 | 回退 |
| 2 | migrate | 气球、宾果开盒；完成券 7 个活动；幻影铁砧传送落点 | 道具效果、扣除、回包与刷新帧 | 本包开头补齐的特征测试、Host、录制 | 每组提交 |
| 3 | contract | 删除串行尝试、主干结果活动字段、完成券 switch 活动分支与常量、内容记录活动字段；删白名单 | — | W0、Unit | 该提交 |

## W6 NPC 与日历表层声明化（D-03、D-12、D-13、D-17）

- Disposition: return home（A 层声明 + E2/E3 框架）
- Target:
  - 23 段 NPC 判断迁为声明点位；部署开关统一键，旧键作为兼容别名读取一个版本，见 Decision。
  - 51 处 `ProjectInfo` 中可纯数据的约 37 处迁为声明，其余实现动态接口。
  - 标题与说明只来自 GM 配置，按参数拼接的走动态接口并在接口名上标明。
  - `IEventInfoEntryDomainService` 的活动用法（PcRoomTimePoint）并入动态接口。AntonRaid 非活动，保留但改名为主干日历条目源。
  - 客户端编号统一用声明中的命名字段。
- Variation shape: data-only 为主，少数动态
- Change closure after refactoring: 新活动的 NPC、图标、日历只写声明
- Decision needed before starting: 部署开关键改名会影响现有部署配置。推荐：新键为准、旧键兼容读取一个版本并在启动日志告警
- 拆分：W6a 固定点位 NPC（莫妮、梅林、赫尔墨斯、克蕾雅、哥特派对、特卖专员、成长引导、幻影铁砧、卡西）；W6b 内容解析点位与自组帧 NPC，删除手写名册与 `ActivityTownNpcOptions`；W6c 日历；W6d 标题改写与客户端编号命名。
- W6c 删除 `IManagedEventInfoContribution`：全部活动的日历行写进 `Calendar`，依赖部署或参数的 13 个活动经 `ProjectCalendar` 从声明行中选择、改写；迁移前后在默认、原生全开、池塘三种部署下逐活动对比 `0x006C` 编码一致。W6d 将 PcRoomTimePoint 的日历改为声明，按账号资格经 `ShowsCalendarTo` 过滤；`IEventInfoEntryDomainService` 改名为 `ITrunkEventInfoDomainService`，只留安图恩团本频道标记；特卖原生面板编号改为具名常量。标题改写已在 `ProjectCalendar` 中，不另设接口。
- 现有开关键已是 `<分节>:EnableTownNpc`，W6a 不改键。W6b 中原以配置行存在为前提或共用 NPC 的活动改用 `TownNpcsAwaitConfiguration`、`TownNpcsOpenWith`。宾果、钓鱼的 NPC 不设部署开关，同样声明 `TownNpcsAwaitConfiguration`（见 W12）。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | migrate | NPC 分 5 组迁移到声明，`ActivityTownNpcDomainService` 改为框架执行器 | `0x027F` 帧、区域过滤、刷新去重 | 录制 + NPC 显隐 Host 测试 | 每组提交 |
| 2 | migrate | 日历分 6 组迁移到声明或动态接口 | `0x006C` 字节 | 录制逐字节不变 | 每组提交 |
| 3 | migrate | 8 处标题改写迁到动态接口；客户端编号字段改名 | 日历文本 | 录制 | 提交 |
| 4 | contract | 删除手写名册、`ActivityTownNpcOptions`、已迁移的 `ProjectInfo`、`SharedEntranceEventInfo` 的手写调用；删白名单 | — | W0、录制、Unit | 提交 |

Risks: 部署开关改名。以录制和启动告警兜底。框架的静态点位冲突检查同时看地图和 `(r)`／`(f)` 变体，而莫妮、赫尔墨斯、成长引导、幻影铁砧等手写检查只看所在地图；迁移这些 NPC 前用目标 PVF 核对变体中没有同一点位。框架点位追加在手写点位之后，迁移会改变同区域 `0x027F` 的发送顺序，录制按此审阅。

## W7 受控内容与通用开放门（D-06）

- Disposition: return home（A 层受控内容 + E1 开放门）
- Target:
  - 新增 `IContentGate.IsOpenAsync(kind, id, at)`：内容未受控即开放，受控则任一控制活动开放即开放。启动诊断列出共享关系。
  - 16 个调用点改为查开放门。为三国、云迪跑、捕获安东、战舰、万圣节列车、友情深渊、圆桌、每日领主塔等补受控内容声明，不加定时行，字节不变。
  - 定时行引用受控内容，副本 ID 只写一处。
- Variation shape: data-only
- Change closure after refactoring: 新活动副本只在声明写受控内容；副本服务不认识活动
- Decision needed before starting: none（规则已定）
- 执行说明：开放门为 `IContentGate.IsAvailableAsync(GatedContent, at)`，避开架构测试禁止的三参数 `IsOpenAsync(`。现有内容没有被两个活动共同控制，保留 W1 的“每个 ID 只属于一个活动”，不做共享与启动诊断。20 个活动声明受控内容，其中农场、冒险家养成的活动城镇一并纳入，切区的开放判定改查开放门（按城镇 ID 认领留给 W9）；25 个内容服务改查开放门，入场以外的查询用规则服务提供的代表内容。`ScheduledTargets` 的副本、任务行改为只写顺序（`DungeonOrder`、`QuestOrder`），从受控内容生成。捕获安东、友情深渊、SAO 塔赛季、每日领主塔奖励属于活动效果或自有状态，不是内容准入，分别留给 W8、W10。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 开放门服务 + 受控内容声明，暂无调用者 | 不变 | Unit：共享、未受控、时刻边界 | 回退 |
| 2 | migrate | 补声明后逐服务替换调用（5 组） | 各副本、补券、切区、测试入口的准入结果 | 各副本 Host 准入测试、录制 | 每组提交 |
| 3 | contract | 删除副本服务对具体活动的引用；`ScheduledTargets.Dungeons` 改为引用受控内容；删白名单 | — | W0、录制 | 提交 |

## W8 效果贡献：疲劳、经验、强化、buff、结算奖励、掉落（D-08、D-11、D-16）

- Disposition: create a home（E6h、E6b 贡献点）
- Target:
  - `IFatigueCostContribution`（HotTime 疲劳替代），疲劳结果去掉 `HotTimeConsumed`，改为通用贡献明细。
  - 经验来源实现移到活动目录，仍登记 `IGameplayBenefitSource`。
  - `IReinforcementContribution`（幻影铁砧、成长装备，按物品或模式登记）；凤凰强化后观察改为订阅新事件 `EquipmentReinforced`。
  - E2 增加“疲劳变化”锚点，HotTime 帧离开地图载入、刷新、选择地下城、入场阶段四处协议代码。
  - `IWorldDropContribution` 改为公开契约，补顺序与合成规则；气球迁入。
  - 入场槽位目录按活动命名的 10 个槽位改为通用命名的登记槽位；展示帧改走 E2 锚点。
  - buff 贡献：先核实现有活动 buff 下发路径，有共同时机再建登记点，否则记为观察项。
- Variation shape: shared flow with variation points
- Change closure after refactoring: 新加成或掉落活动只在活动目录登记贡献
- Decision needed before starting: none
- 拆分：W8a 掉落与经验；W8b 疲劳与 HotTime 帧；W8c 强化三项；W8d 入场槽位。
- W8b：疲劳领域新增同事务参与者 `IFatigueSpendParticipant`（返还点数、提供原生燃烧进度），疲劳余额字段改名为通用的 `NativeBurnProgress`，扣点标记改为主干事实 `InOrdinaryDungeon`。客户端框架新增 `FatigueProjected` 时机与 `AfterFatigue` 锚点，换房、疲劳刷新、副本入场三处发出疲劳帧后经框架取后续帧；HotTime 的 Buff 帧登记在该锚点，原有发送位置与顺序不变。
- W8c：强化领域新增同事务参与者 `IEquipmentReinforcementParticipant`（认领自己的目标并结算、准入材料）。幻影铁砧认领本期武器，原来的结算移入活动；成长装备准入成长强化券。原计划的 `IReinforcementContribution` 与公益强化的 `ReinforcementContribution` 重名，改用参与者命名。主干在提交的强化后发出可靠事件 `EquipmentReinforced`，凤凰订阅后重读武器记录升级奖励，再用本活动信号 `upgrade-reward` 刷新面板；面板从强化回包之后的直接发送改为提交后的活动刷新。强化内容源写死的凤凰强化券改由凤凰内容实现 `IPvfUpgradeTicketReader` 登记。幻影铁砧传送药水已经走 `INpcTeleportDestination`，无需再改。
- W8d：入场槽位去掉活动名。三个发布前的登录记录合并为 `LoginRecords`；发布后、各自开事务且容忍失败的三个登录发放合并为 `LoginGrants`（只有钓鱼补发库存帧，合并后帧序不变）；凤凰礼盒寄信改名为 `LoginMail`，赛丽亚委托改名为 `AfterTownSteps`。热卖公告不再占入场槽位：客户端框架新增 `Published` 时机与 `PublishedAfterTown` 锚点，由框架登记在 `AfterTown` 槽位的参与者组帧，位置仍紧跟城镇帧。`Sao`、`Ruins`、`AntonArrival` 以副本与团队机制命名，不属于活动，保留原名。
- W8a：`IWorldDropContribution` 移到 `Abstractions/World` 公开，贡献只追加、各用自己的种子随机，按 `Position` 与登记顺序并入地面列表；幸运气球声明 `AfterMonsterDrops`，保持原来紧跟怪物自身掉落的位置，地面物品编号不变。HotTime 经验来源移到活动目录，在 HotTime 登记；收益按 `Order` 排序，登记位置不影响结果。四日挑战改为实现经验发放的同事务观察点 `IExperienceAwardObserver`，普通非练习副本的口径随之移入活动。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 新贡献接口、新事件、新锚点，旧路径并存 | 不变 | Unit | 回退 |
| 2 | migrate | 疲劳与 HotTime → 强化三项 → 掉落气球 → 入场槽位改名 | 疲劳消耗值、经验、强化结果、掉落、入场帧 | 对应 Host 测试、录制 | 每组提交 |
| 3 | contract | 删除主干对 HotTime、FourDayChallenge、PhantomAnvil、GrowthEquipment、Phoenix、LuckyBalloon 的引用与结果字段；删白名单 | — | W0、录制 | 提交 |

## W9 任务与城镇认领（D-09、D-10）

- Disposition: create a home（E6f 按任务 ID、E6g 按城镇 ID 登记）
- Target:
  - `IQuestRuleParticipant`：按任务 ID 回答接受、可见、目标、触发与完成结算的特殊规则。成长支援救援迁入。
  - 主干任务进度类型与世界入场记录中的活动字段移出。
  - `ITownAccessParticipant`：按城镇 ID 回答进出准入与落点。牧场、冒险训练迁入。
  - 入场落点拒绝原因改为通用原因 + 参与者提供的说明。
  - `DungeonEntryRouting:64` 把副本运行交还副本机制，活动只经事件观察。
- Variation shape: different behavior，按键分派
- Change closure after refactoring: 新活动任务或活动城镇只在活动目录登记
- Decision needed before starting: none

- 拆分：W9a 城镇与副本入场；W9b 任务（成长支援救援）。
- W9a：新增 `ITownAccessParticipant` 与固定规则 `TownAccessRules`，牧场、冒险家养成迁入；拒绝原因改为通用的 `TownAccess` 加参与者提示，原提示文字不变。主干的城镇切换与入场落点不再引用这两个活动。活动城镇的准入现在先于主干其他城镇规则判定，只影响本就会被拒绝的边缘情况给出哪条提示。副本入场新增按副本 ID 的路由登记 `IDungeonEntryRoute`，假期副本迁入，仍排在原来的位置；假期副本运行本身（`DungeonRunStore` 的分部与运行模式）留给 W10。
- W9b：新增 `IQuestRuleParticipant` 与按任务 ID 的分派，成长支援救援迁入。世界内容主体的 `GrowthSupportRescueAvailable` 改为通用的 `RegisteredQuestOffers`；进度事实 `GrowthSupportCapsuleRescued` 改为副本机制的 `QuestPlacedObjectDestroyed`，由怪物死亡结算对运行时放置的物件一律发出，是否算救援由参与者判断。任务接受、可见、目标权威、触发、进度、完成结算、怪物死亡、世界内容入场与回放状态不再引用该活动。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | expand | 两个登记接口与分派 | 不变 | Unit | 回退 |
| 2 | migrate | 成长支援救援、牧场、冒险训练、训练假期入场 | 任务流程、城镇进出、落点 | Host 流程测试 | 每组提交 |
| 3 | contract | 删除 5 处任务 ID 比对、记录字段、切区与落点活动分支；删白名单 | — | W0 | 提交 |

## W10 安放与登记收敛（D-14、D-15、D-18）

- Disposition: return home（E4 活动目录、E7 单一登记入口）
- Target:
  - 21 个 World 声明、2 个 Characters、1 个 Guilds 的活动外壳移入 `Events/Features/<活动>`；副本机制留在 `World/`。
  - 4 个与副本机制同文件的声明拆开。
  - `Abstractions/Events` 根下的活动契约移入 `Abstractions/Events/Features/<活动>`。
  - 每个活动一个 `<活动>Registration.AddXxx()`，`ApplicationModule` 与 `DungeonContentsRegistration` 只调用。
  - 顺带处理：刷新信号种类改为活动内常量（统一 day-reset）；锚点重复计算去除；配置键 `SheepFarm` 等统一；删除无调用者的 `GetEventInfoListAsync`。
- Variation shape: not applicable（移动与改名）
- Change closure after refactoring: 一个活动的所有代码位于其活动目录与协议切片
- Decision needed before starting: none

- 拆分：W10a 活动自有部分归位（魔豆副本、决斗回放、无限疲劳、爆率提升、同名类型）；W10b 副本入口类活动与幸运角色（每日首领塔、抓住安图妮、友情地狱、赫拉斯、刀剑塔、南谷、圆桌、幸运角色的选角与入场帧）；W10c 其余声明与契约纯移动并加守护；W10d 顺带项。
- W10a：魔豆副本服务移入活动目录，改为 `IDungeonEntryRoute` 登记，删除 `IBeanstalkDungeonDomainService`；魔豆状态帧由魔豆切片登记。回放需求 `Joust` 改为通用的 `ManagedEventStates`，快照携带 `ManagedEventReplayState` 列表，决斗以回放参与者与回放帧登记。无限疲劳改为 `IFatigueConsumptionWaiver`，爆率提升把自己的全局掉落收益来源移入活动目录，玩法参数规则只保留倍率合成。成长胶囊心愿的命令处理器改名，避免与消息枚举同名。
- W10b（入口与每日首领塔）：赫拉斯、南谷的规则服务持有各自 PVF `[schedule]` 指向的日程编号，活动声明反过来引用它；SAO 塔新增 `ISaoTowerSeasonSource`，由活动提供开放期次；南谷与圆桌的任务刷新参与者移入活动协议目录。四个活动声明移入 `Features/<活动>Entrance`。首领塔结算新增 `IBossTowerCompletionParticipant`，每日首领塔的首次通关奖励改由它登记，活动服务移入活动目录，协议目录改名为 `Game/DailyBossTower`，领取命令记录改名避免与消息枚举同名。抓住安图妮、友情地狱与幸运角色留给后续子 PR。
- W10b（抓住安图妮与友情地狱）：客户端原生机制是 `MissionCaptureObject`，副本侧改名为捕获目标任务（布局计划、目标标记、结算结果、`0x0266`/`0x0267` 帧），新增 `ICaptureObjectMissionSource`；抓住安图妮作为唯一来源登记，规则、商店准入与声明移入活动目录。手动地狱入场新增 `IHellEntryOfferSource`，门票的计算与排序仍归地狱规则服务；入场计划的 `FriendshipParty` 改为通用的 `Offer`。友情硬币改由 `IDungeonClearRewardContribution` 邮寄，结算服务不再依赖地狱规则与发放服务。幸运角色留给下一个子 PR。
- W10b（幸运角色）：幸运角色是客户端原生机制，主干保留选角列表、入场与回城投影、福利与疲劳燃烧；期次查询改名为登记点 `ILuckyCharacterPeriodSource`，由活动实现。活动声明与期次来源移入 `Features/LuckyCharacterSchedule`；活动开关后的列表与技能刷新拆成活动协议目录的参与者，沿用原刷新顺序位。W0 白名单至此清空，改为纯禁止留给 W10c。
- W10c（声明归位与守护）：World、Guilds 中其余 16 个活动声明移入活动目录，4 个与机制同文件的声明（泰拉竞速、财宝之城、哥特派对、三国）拆出；各有 `Add<活动>()`，登记位置不变，泰拉竞速与云迪赛跑的每日入场刷新随活动登记。借用副本机制的活动目录取 `<机制>Entrance`，避免与机制协议目录同名。泰拉竞速读取赛季改用机制自己的 `ITerraRaceDomainService.EventId`。`Abstractions/Events` 根下的钓鱼、热卖、幻影铁砧契约，两个存储与三个协议投影移入活动目录，`MisplacedActivityFiles` 删除。W0 守护改为纯禁止，白名单文件删除，并新增“活动声明只能位于活动目录”。已在活动目录、但登记仍写在 `ApplicationModule` 等处的 17 个活动留给下一个子 PR。
- W10c（登记入口）：其余 17 个活动的登记从 Event 文件、`ApplicationModule` 拆到各自的 `<活动>Registration.cs`，凤凰武器、成长装备、翻牌配对的 `Register(services)` 与浮潜的逐行登记改为 `Add<活动>()`，登记顺序不变；登记方法统一返回 `IServiceCollection`。守护新增“每个活动目录都有自己的登记入口”。
- W10d（顺带项）：每日重置信号统一为框架常量 `EventRefreshReason.EventSignal.DayResetKind`，幻影铁砧的 `daily-reset` 与巨型南瓜的自有常量并入（两者都没有按旧值判断的消费者）。13 个参与者删去按时机重算锚点的 switch，贡献省略锚点时由投影取该时机唯一登记的锚点；成长装备在入场时机登记两个锚点，保持显式。成长支援的城镇 NPC 开关改经 `ManagedEventDeploymentSwitches` 按声明读取，不再手写键名二次读取。`GetEventInfoListAsync` 从公开接口删除，测试改用同名扩展读取与入场相同的投影。配置分节保持不变：`SheepFarm` 与类型键 `sheep-farm` 一致，改名会破坏已部署配置；钓鱼原生开关未配置时继承 `EnableTownNpc` 是任务文档记录的行为。

| Step | Phase | Change | Protected behavior | Check | Rollback point |
|---|---|---|---|---|---|
| 1 | migrate | 逐活动移动与拆分（纯移动提交，不夹带逻辑变化） | 全部 | 全量 Unit、Host、录制 | 每组提交 |
| 2 | contract | W0 白名单清零，守护改为纯禁止；新增守护“活动声明只能位于活动目录” | — | W0 | 提交 |

## W11 文档与基线收尾

| Step | Change | Check |
|---|---|---|
| 1 | 更新 `ManagedEvents.md`：新增活动步骤改为声明 + 订阅 + 登记，补“扩展点四类”与各登记点索引；同步 `TownEventNpcVisibility.md`、`EventsAndNotifications.md` | 文档规范自查 |
| 2 | 更新基线（见下） | — |
| 3 | 另立后续任务：客户端信号对照表（内容 → 客户端实际读取的门 → 证据等级），认定冗余信号后改声明数据合并 | 任务登记 |

- W11：`ManagedEvents.md` 新增步骤加入订阅一步，登记点章节改为“扩展点”，列出四类、各登记点的类型，并补世界掉落、玩法收益、疲劳消耗、经验发放、礼包开启、副本首领通关与选角入场。`EventsAndNotifications.md` 补 `day-reset` 种类。托管活动基线与父基线按下表更新。步骤 3 的客户端信号对照表尚未立项，由用户决定。

## W12 删除聊天指令

- W12：按用户决定删除全部活动聊天指令与聊天指令登记点 `IChatCommandParticipant`。只经聊天可达的玩法一并删除：巨型南瓜碎片兑换、幸运气球文字状态与开盒、幻影铁砧报价与锤子日领、勇士酷跑城镇直入与指令兑换、骰子棋盘投骰码、好运袖珍罐文字开局与停止、凤凰武器文字强化等。宾果删去文字盘并取消 `Bingo:EnableNativeBoard`，钓鱼删去聊天候选并取消 `Fishing:EnableNative`，疲劳奖励去掉 GM 参数、固定为 PVF 内容。特卖只留原生面板：取消 `HotDeal:NativePanelEnabled` 与金币支付，只收爱心。宾果、钓鱼的 NPC 改为只等 GM 配置，`Deployment.Fallbacks` 随之删除。被弃用的账本表只为结构兼容保留，表结构版本不变。

## Baseline Map Update

| Map section | Change | Decision log entry |
|---|---|---|
| Layers | B 层列出全部登记点与事件；A 层声明结构定稿 | D-ME5 扩展点四类与登记点清单 |
| Components | E3 改为框架执行器；E6a～E6k 的 Suspected 全部移除；E6i 的 Suspected 删除（属副本机制） | — |
| Trunk Paths | “活动参与主干时机”“日历”“NPC”“新增活动接入”由 migrating 改为 stable | D-ME6 迁移完成 |
| Information Authorities | 新增：受控内容 → 活动声明经通用开放门；有效通关 → E6a；标题与说明 → GM 配置 | D-ME7 |
| Evidence | 修正日历 51 处、开关来源 5 种、入场参与者 10 个等数字 | — |

## After Execution

每个工作包合并后，以 diff 模式重跑 `detecting-architecture-deviations`，对照更新后的基线确认偏离消除、未出现新偏离；W10 后做一次全量复查。
