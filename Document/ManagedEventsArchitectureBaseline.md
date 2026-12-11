# Architecture Baseline: 托管活动模块（父基线 C20）

- Scope: 托管活动模块——活动框架、活动玩法实现、活动协议切片，以及主干承接活动的全部时机点（接缝宿主）。主干时机点只审查它与活动的边界，内部实现不在本图范围。
- Base commit: `943fa17b9`
- 父基线：[ArchitectureBaseline.md](ArchitectureBaseline.md) C20 托管活动、D13 自注册决定。本图沿用父基线的分层 L0～L6 与请求主线，只在活动范围内收窄依赖方向。
- Gate for deviation review: passed — 用户于 2026-12-11 接受本图为审查锚点

## Scope Boundary

| Direction | Counterpart | Contract or dependency | Anchor |
|---|---|---|---|
| offered outward | GM 管理页 | 托管活动通用配置、启停、期次、专属参数 | `GmWeb/ManagedEvents`、`Web/gm-admin/src/events` |
| offered outward | A21 客户端 | `0x006C` 日历与 HUD 标记行、`0x033F` 定时行、`0x027F` 动态 NPC、各活动专属帧 | `Protocol/Game/ManagedEvents`、`Protocol/Game/<活动>` |
| offered outward | 主干玩法 | 受控内容开放门 `IContentGate`；活动自身玩法的开放判定 `IEventManagementDomainService.IsOpenAsync<T>` | `Abstractions/World/ContentGate.cs`、`Abstractions/Events/EventServices.cs` |
| depended on | 主干领域（物品发放、邮件、角色、副本、任务、经验疲劳） | 各领域 `Abstractions` 契约 | `Abstractions/<领域>` |
| depended on | PVF | 活动内容源（`Pvf*DefinitionSource`） | `Infrastructure/Content` |
| depended on | SQLite | `event_configuration`、`event_activation_state` 与各活动进度表 | `Persistence/Events` |

Identity in parent baseline: C20 托管活动（confirmed）。添加活动不改动主干：通用管理、组帧、刷新与 GM 页面经框架登记，玩法时机点经机制 owner 的登记点与领域事件。

## Layers

| Layer | Purpose | May depend on | Confidence | Evidence |
|---|---|---|---|---|
| A 声明层 | 活动身份与表层数据：ID、类型键、初始配置、日历行、定时行、城镇 NPC 点位、受控内容、部署开关。纯数据为默认，依赖配置或内容的部分由可选的 `IManagedEventDynamicSurface` 提供 | Data、Abstractions 契约 | confirmed | `Abstractions/Events/ManagedEventDeclaration.cs`、`ManagedEventSurfaces.cs`；声明能力表见 [ManagedEvents.md](ManagedEvents.md#新增托管活动) |
| B 接缝层 | ① 活动框架按开放判定统一执行声明层（日历、NPC、定时行、受控内容开放门）；② 主干机制 owner 定义的登记点与发布的领域事件，主干只遍历登记，不认识具体活动 | Abstractions | confirmed | 登记点与事件清单见 [扩展点](ManagedEvents.md#扩展点)；`ManagedEventTrunkIsolationArchitectureTests` |
| C 核心层 | 每个活动一个独立领域服务接口，自有规则、存储与协议切片，内部结构自由 | A、B 契约；主干领域契约（活动 → 主干方向调用允许） | confirmed | `Application/Events/Features/<活动>`，每个目录一个 `<活动>Registration` |

活动能力清单（2026-12-11 用户界定，副本等游戏机制不属于活动）：

| 类别 | 内容 | 形态 |
|---|---|---|
| 表层显隐 | NPC 显隐、HUD 图标与日历、特殊 UI 入口、按活动 ID 隐藏的地图 | 声明数据，框架按开放组帧 |
| 内容开放门 | 活动控制的副本、地图、任务（服务端准入与客户端定时行同读一份） | 声明数据，主干准入经通用开放门查询 |
| 效果叠加 | 特殊 buff、特殊掉落、经验／疲劳／爆率倍率 | 声明数据为主，主干效果 owner 经贡献接口读取 |
| 参与接缝 | 主干事件上的进度记录（通关、击杀、登录计数）、交互入口（商店、聊天、道具使用、完成券） | 时机 owner 的登记接口 |
| 核心玩法 | 宾果、钓鱼、麻将等活动自有逻辑 | 独立接口，自由设计 |

接缝契约规则（D-ME4、D-ME5）：活动借用哪个原生机制，就由该机制的 owner 在那里提供登记点。扩展点分四类：

| 类型 | 用途 | 契约要点 | 例 |
|---|---|---|---|
| 纯声明 | 表层显隐、受控内容、部署开关 | 写进声明数据，框架按开放状态执行 | `Calendar`、`TownNpcs`、`ControlledContent` |
| 事件吸收（观察型） | 事后记进度（通关计数、签到、强化后进度） | owner 发布判定好的事实；活动在提交后的独立事务中处理，失败不回滚主干 | `DungeonClearSettled`、`EquipmentReinforced` |
| 登记贡献型 | 往主干结果里加东西（掉落、倍率、结算奖励、豁免、期次） | 返回通用贡献，合成规则与顺序由 owner 规定；同事务 | `IDungeonClearRewardContribution`、`IWorldDropContribution`、`IGameplayBenefitSource<T>` |
| 登记认领型 | 认领一个请求（聊天指令、商店、道具使用、堆叠动作、任务、城镇、副本入场） | 按键登记，宿主构建时校验唯一，不做“挨个询问” | `AddNpcShopParticipant`、`IChatCommandParticipant`、`IStackableUseParticipant` |

共同规则：参与者按事实发生时刻判断本活动是否开放；主干结果记录不出现活动专属字段，活动帧由活动自己的客户端参与者发出。

依赖方向规则：活动 → 主干契约 允许；主干 → 具体活动类型或活动服务 禁止，只能经 B 层登记。状态：confirmed，由 `ManagedEventTrunkIsolationArchitectureTests` 守护（主干不引用具体活动、声明只在活动目录、每个活动目录有登记入口）。

## Components

| ID | Component | Identity (majority role) | Layer | Owns information | Public interface | Confidence | Evidence |
|---|---|---|---|---|---|---|---|
| E1 | 活动管理框架 | 声明登记、通用配置、期次、启停、开放判定、通知协调、GM 通用 | B① | 活动身份、通用配置、有效期、通知水位 | `IManagedEventDeclaration`、`AddManagedEvent<T>`、`IEventManagementDomainService` | confirmed | `Abstractions/Events/ManagedEventDeclaration.cs`、`Application/Events/*.cs`；`ManagedEvents.md` |
| E2 | 活动客户端投影框架 | 日历 `0x006C`、定时行 `0x033F` 组帧，参与者按锚点编排 | B① | 投影顺序、锚点 | `Definition.Calendar` 与 `IManagedEventDynamicSurface.ProjectCalendar`、`IManagedEventClientParticipant` | confirmed | `Protocol/Game/ManagedEvents/`；35 处参与者登记 |
| E3 | 城镇活动 NPC 显隐 | 按声明的 `TownNpcs` 与动态表层执行，活动 NPC 显隐的唯一回答者，`0x027F` 组帧 | B① | 活动 NPC 显示集合 | `IActivityTownNpcDomainService` | confirmed | `Application/Events/ManagedEventSurfaceProjection.cs`（`ManagedEventTownNpcDomainService`）；`TownEventNpcVisibility.md` |
| E4 | 活动玩法实现 | 各活动核心玩法与进度 | C | 各活动进度与规则 | 每活动 `I<活动>DomainService` | confirmed | `Application/Events/Features/<活动>` 57 个目录；借用副本机制的活动外壳目录取 `<机制>Entrance`，副本机制留在 `World/` |
| E5 | 活动协议切片 | 每活动一个协议目录：消息、CMD、参与者 | C（协议侧） | 活动帧字节布局 | `Add<活动>Slice()` | confirmed | `Protocol/Game/<活动>/*Slice.cs` |
| E6a | 副本通关结算 | 主干：副本通关事实结算 | 主干（接缝宿主） | 通关结算顺序、有效通关判定 | `IDungeonClearSettlementDomainService`；发布 `DungeonClearSettled`；`IDungeonClearRewardContribution` | confirmed | `World/DungeonClearSettlementDomainService.cs` |
| E6b | 怪物与世界掉落 | 主干：掉落抽取与生成 | 接缝宿主 | 掉落抽取 | `IMonsterDropDomainService`、`IWorldDropContribution`（公开契约，贡献只追加，按声明位置与登记顺序并入地面列表） | confirmed | `World/MonsterDropDomainService.cs`；5 个活动用贡献接口 |
| E6c | NPC 商店 | 主干：NPC 购买与出售 | 接缝宿主 | 商店交易 | `INpcShopDomainService`；`AddNpcShopParticipant`、`INpcShopCounterScope`、`INpcShopPriceContribution` | confirmed | `Inventory/NpcShopDomainService.cs` |
| E6d | 聊天 | 主干：聊天发送与路由 | 接缝宿主（协议侧） | 聊天路由 | `GameSendChatCommand`；`IChatCommandParticipant` | confirmed | `Protocol/Game/SendChat/GameSendChatCommand.cs` |
| E6e | 道具使用与任务完成券 | 主干：消耗品效果、完成券 | 接缝宿主 | 道具效果分派 | `IStackableUseParticipant`、`IStackableUseOutcomeFrames`、`IQuestClearCouponAction`、`INpcTeleportDestination` | confirmed | `ItemUseEffectDomainService`、`UseStackableSlice`、`GameQuestClearCouponCommand` |
| E6f | 任务 | 主干：任务接受、进度、完成 | 接缝宿主 | 任务事实 | `Abstractions/Quests`；`IQuestRuleParticipant` | confirmed | `Quests/*.cs` |
| E6g | 城镇切区、入场落点与入场路由 | 主干：移动与副本入场 | 接缝宿主 | 位置与入场顺序 | `TownTransitDomainService`、`EntryPlacementRuleService`、`DungeonEntryRoutingDomainService`；`ITownAccessParticipant`、`IDungeonEntryRoute` | confirmed | 对应文件 |
| E6h | 经验、疲劳、强化与玩法参数 | 主干：数值结算 | 接缝宿主 | 经验加成来源、经验发放观察、疲劳消耗、强化结果、玩法参数 | `IGameplayBenefitSource`、`IExperienceAwardObserver`、`IFatigueSpendParticipant`、`IEquipmentReinforcementParticipant`、`EquipmentReinforced`、`CharacterFatigueDomainService`、`EquipmentReinforcementDomainService`、`GameplayParameterRuleService` | confirmed | 对应文件 |
| E6i | 副本运行与玩法种类 | 主干：普通引擎 run 及封闭的玩法种类集合 | 接缝宿主 | run 状态、`DungeonRunKind` | `DungeonRunStore`、`DungeonRunMode`、能力表 | confirmed | `DungeonRunKinds.md`（封闭枚举、穷尽 switch 为刻意设计） |
| E6j | 礼包开启 | 主干：礼包开启 | 接缝宿主 | 开启流程 | `IPackageOpeningParticipant` | confirmed | 已是登记式 |
| E6k | 选角、地图载入、状态刷新 handler | 主干：协议固定段 | 接缝宿主（协议侧） | 固定组帧 | 父基线 C12、C16 | confirmed | `GameMapLoadingCommandHandler.cs`、`SelectedSessionRefreshCommands.cs`、`GameSelectDungeonCommand.cs` |
| E7 | 组合登记 | 只登记 | 组合 | 服务登记 | `ApplicationModule`、`DungeonContentsRegistration` 只调用 `<活动>Registration.Add<活动>()` | confirmed | `ManagedEventTrunkIsolationArchitectureTests` |

Suspected out-of-role behaviors：无。偏离项与处置见 [ManagedEventsArchitectureDeviations.md](ManagedEventsArchitectureDeviations.md)。

## Trunk Paths

| Instruction class | Dominant path | Rough share | Other observed paths | Direction | Confidence | Evidence |
|---|---|---|---|---|---|---|
| 活动开放判定 | 受控副本、任务、城镇的准入经 `IContentGate` 按内容 ID 查询；活动自身玩法调用 `IsOpenAsync<T>` | 全部 | — | stable | confirmed | `ManagedContentGate.cs`、各 `*DomainService` |
| 生命周期、GM 配置 | E1 通用管理 | 全部 | — | stable | confirmed | `ManagedEvents.md` |
| 日历、HUD 标记行、公告 | 声明 `Calendar`，依赖部署或参数的活动经 `ProjectCalendar` 选择、改写 | 全部 | 非活动的主干行（安图恩团本频道标记）经 `ITrunkEventInfoDomainService` | stable | confirmed | `ManagedEventSurfaceProjection.cs` |
| 活动专属客户端帧 | `IManagedEventClientParticipant` 锚点 | 35 处登记 | 8 个活动经 `ISessionEntryParticipant` 写登录记录、发放、寄信与城镇后步骤，不发展示帧 | stable | confirmed | `Protocol/Game/<活动>` |
| 活动 NPC 显隐 | 声明 `TownNpcs` + 可选动态表层，由 E3 执行 | 全部 | — | stable | confirmed | `ManagedEventSurfaceProjection.cs` |
| 活动参与主干时机 | 时机 owner 的登记点与领域事件 | 全部 | — | stable | confirmed | [扩展点](ManagedEvents.md#扩展点)；隔离守护 |
| 新增活动接入 | 活动目录 + 在领域登记文件中加一行 `Add<活动>()` | 全部 | — | stable | confirmed | `ManagedEvents.md` 新增步骤；隔离守护 |

## Collaboration

| From → To | Mechanism | Contract location | Confidence |
|---|---|---|---|
| 活动核心 → 主干领域 | 调用契约 | `Abstractions/<领域>` | confirmed（允许） |
| 主干时机 → 活动 | 遍历登记的参与者；发布领域事件 | 各机制 `Abstractions`；清单见 [扩展点](ManagedEvents.md#扩展点) | confirmed |
| E1 → 声明 | 静态 `Definition` + 可选能力接口 | `ManagedEventDeclaration.cs` | confirmed |
| E2/E3 → 客户端 | 发件箱登记，锚点排序 | 父基线 C3 | confirmed |
| 活动 → 通知 | `EventRefreshReason.EventSignal` | `EventsAndNotifications.md` | confirmed |

## Information Authorities

| Information | Authority | Readers | Confidence |
|---|---|---|---|
| 受控内容是否开放 | 活动声明的 `ControlledContent`，经通用开放门 `IContentGate` 回答 | 副本、任务、城镇准入；定时行投影 | confirmed |
| 有效通关 | E6a 在结算事务内判定一次，发布 `DungeonClearSettled` | 活动通关进度订阅者、每日挑战 | confirmed |
| 日历标题与说明 | GM 配置；动态表层可按参数或部署追加说明，爆率提升按倍率改写标题与短名（已知例外） | 日历投影 | likely |
| 部署开关 | 声明的 `Deployment` 分节，经 `ManagedEventDeploymentSwitches` 读取 | 框架表层、活动自身 | confirmed |

## Unclear Identities and Unstructured Zones

| Area | Observation | Hypothesis | Needed decision |
|---|---|---|---|
| 钓鱼部署开关 | 原生开关未配置时继承 `Fishing:EnableTownNpc`，NPC 开关未配置时回落到 `Fishing:EnableNative` | 任务文档记录的兼容行为，两键互为回落 | 无；改动会影响已部署配置 |

## Open Questions

无。

## Not Reviewed This Round

- 主干时机点的内部实现（只看与活动的边界）
- GM 前端页面结构（已按类型键登记，父基线 D13 覆盖）
- 托管活动回归录制与守护测试（只作证据）

## Decision Log

| Date | Decision | Decided by | Source (decided, accepted recommendation, default) | Affects |
|---|---|---|---|---|
| 2026-12-11 | 目标为三层模型：声明层（纯数据）、接缝层（主干只遍历登记）、核心层（每活动独立接口）；新增活动主干零改动 | 用户 | decided | Layers、Trunks |
| 2026-12-11 | 声明层每种表层以数据为默认，允许一个可选动态提供者；NPC 声明含城镇、区域、坐标、朝向、放置方式与部署开关 | 用户 | accepted recommendation | A 层、E3 |
| 2026-12-11 | 核心层触达主干只经接缝层；活动 → 主干契约调用允许，主干 → 具体活动禁止 | 用户 | accepted recommendation | 依赖方向 |
| 2026-12-11 | D-ME1 副本是游戏机制，按副本体系实现（含封闭玩法种类），不属于活动；活动只与副本有开放门关系 | 用户 | decided | E6i、E4 |
| 2026-12-11 | D-ME2 活动的特殊点限于：NPC 显隐、特殊图标、特殊 UI、特殊 buff、特殊掉落等表层与效果；其余为核心玩法经接缝 | 用户 | decided | Layers |
| 2026-12-11 | D-ME3 活动声明与外壳统一进活动目录；`World/` 只留副本机制 | 用户 | accepted recommendation | E4 |
| 2026-12-11 | D-ME4 活动借用原生机制处，由该机制 owner 提供登记点；按观察型、贡献型、承接型定契约 | 用户 | decided（类型划分为 accepted recommendation） | B 层、E6* |
| 2026-12-11 | 接受本图为活动模块偏离审查锚点，存入 `Document/ManagedEventsArchitectureBaseline.md` | 用户 | decided | Gate |
| 2026-12-11 | D-ME5 扩展点分四类：纯声明、事件吸收（观察型）、登记贡献型、登记认领型；登记点清单维护在 `ManagedEvents.md` | 用户 | accepted recommendation | B 层 |
| 2026-12-11 | D-ME6 活动参与主干时机、日历、NPC 与新增活动接入的主干路径定为 stable；每个活动一个 `<活动>Registration.Add<活动>()` 入口 | 用户 | accepted recommendation | Trunk Paths、E7 |
| 2026-12-11 | D-ME7 受控内容经通用开放门、有效通关由 E6a 判定、标题与说明以 GM 配置为准 | 用户 | accepted recommendation | Information Authorities |
