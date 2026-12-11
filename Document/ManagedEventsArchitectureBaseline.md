# Architecture Baseline: 托管活动模块（父基线 C20）

- Scope: 托管活动模块——活动框架、活动玩法实现、活动协议切片，以及主干承接活动的全部时机点（接缝宿主）。主干时机点只审查它与活动的边界，内部实现不在本图范围。
- Base commit: `221e58376`
- 父基线：[ArchitectureBaseline.md](ArchitectureBaseline.md) C20 托管活动、D13 自注册决定。本图沿用父基线的分层 L0～L6 与请求主线，只在活动范围内收窄依赖方向。
- Gate for deviation review: passed — 用户于 2026-12-11 接受本图为审查锚点

## Scope Boundary

| Direction | Counterpart | Contract or dependency | Anchor |
|---|---|---|---|
| offered outward | GM 管理页 | 托管活动通用配置、启停、期次、专属参数 | `GmWeb/ManagedEvents`、`Web/gm-admin/src/events` |
| offered outward | A21 客户端 | `0x006C` 日历与 HUD 标记行、`0x033F` 定时行、`0x027F` 动态 NPC、各活动专属帧 | `Protocol/Game/ManagedEvents`、`Protocol/Game/<活动>` |
| offered outward | 主干玩法 | 开放判定 `IEventManagementDomainService.IsOpenAsync<T>` | `Abstractions/Events/EventServices.cs` |
| depended on | 主干领域（物品发放、邮件、角色、副本、任务、经验疲劳） | 各领域 `Abstractions` 契约 | `Abstractions/<领域>` |
| depended on | PVF | 活动内容源（`Pvf*DefinitionSource`） | `Infrastructure/Content` |
| depended on | SQLite | `event_configuration`、`event_activation_state` 与各活动进度表 | `Persistence/Events` |

Identity in parent baseline: C20 托管活动（confirmed）。父基线称“添加活动无需继续改动集中接入点”只覆盖通用管理、入场组帧、刷新与 GM 页面，不覆盖玩法时机点。

## Layers（目标模型，2026-12-11 用户决定）

| Layer | Purpose | May depend on | Confidence | Evidence |
|---|---|---|---|---|
| A 声明层 | 活动身份与表层数据：ID、类型键、初始配置、日历链接与客户端身份、HUD 标记行、额外行、定时行、NPC 点位、全局掉落表、部署开关键。纯数据为默认，每种表层可附一个可选动态提供者 | Data、Abstractions 契约 | confirmed（目标）／现状部分实现 | `ManagedEventDeclaration.cs`（身份、初始配置、`ScheduledTargets` 已是数据）；日历已是 `Calendar` 声明，依赖配置的行在 `ProjectCalendar` 中选择或改写 |
| B 接缝层 | ① 活动框架按开放判定统一执行声明层（日历、NPC、掉落、定时行）；② 主干时机 owner 定义的参与者接口，主干只遍历登记，不认识具体活动 | Abstractions | confirmed（目标）／likely（现状覆盖率低） | 已有：`IManagedEventClientParticipant`、`IWorldDropContribution`、`IDungeonBossClearHook`、`IPackageOpeningParticipant` |
| C 核心层 | 每个活动一个独立领域服务接口，自有规则、存储与协议切片，内部结构自由 | A、B 契约；主干领域契约（活动 → 主干方向调用允许） | confirmed（目标） | `Events/Features/<活动>` 现有形态 |

活动能力清单（2026-12-11 用户界定，副本等游戏机制不属于活动）：

| 类别 | 内容 | 形态 |
|---|---|---|
| 表层显隐 | NPC 显隐、HUD 图标与日历、特殊 UI 入口、按活动 ID 隐藏的地图 | 声明数据，框架按开放组帧 |
| 内容开放门 | 活动控制的副本、地图、任务（服务端准入与客户端定时行同读一份） | 声明数据，主干准入经通用开放门查询 |
| 效果叠加 | 特殊 buff、特殊掉落、经验／疲劳／爆率倍率 | 声明数据为主，主干效果 owner 经贡献接口读取 |
| 参与接缝 | 主干事件上的进度记录（通关、击杀、登录计数）、交互入口（商店、聊天、道具使用、完成券） | 时机 owner 的登记接口 |
| 核心玩法 | 宾果、钓鱼、麻将等活动自有逻辑 | 独立接口，自由设计 |

接缝契约规则（目标，2026-12-11）：活动借用哪个原生机制，就由该机制的 owner 在那里提供登记点。登记点按三种类型定契约：

| 类型 | 用途 | 契约要点 | 现有先例 |
|---|---|---|---|
| 观察型 | 事后记进度（通关计数、签到、盖章） | 由 owner 发布判定好的事实；优先走提交后的领域事件，活动失败不回滚主干 | `DailyChallengeDungeonSettled` 事件 |
| 贡献型 | 往主干结果里加东西（掉落、倍率、buff、结算奖励） | 返回通用贡献（物品回执、需刷新的活动 ID），合成规则由 owner 规定；同事务；显式顺序 | `IWorldDropContribution`、`IDungeonBossClearHook` |
| 承接型 | 认领一个请求（聊天指令、商店物品、道具使用、完成券） | 按键登记（物品 ID、指令、商店 ID），宿主构建时校验唯一，不做“挨个询问” | `IPackageOpeningParticipant`、协议 opcode 登记 |

共同规则：参与者可声明所属活动 ID，由框架在事实发生时刻判断开放后才调用；主干结果记录不出现活动专属字段，活动帧由活动自己的客户端参与者发出；登记关系可在启动诊断中列出。

依赖方向规则（目标）：活动 → 主干契约 允许；主干 → 具体活动类型或活动服务 禁止，只能经 B 层登记。状态：confirmed（用户决定），现状大面积违反，见 Trunk Paths。

## Components

| ID | Component | Identity (majority role) | Layer | Owns information | Public interface | Confidence | Evidence |
|---|---|---|---|---|---|---|---|
| E1 | 活动管理框架 | 声明登记、通用配置、期次、启停、开放判定、通知协调、GM 通用 | B① | 活动身份、通用配置、有效期、通知水位 | `IManagedEventDeclaration`、`AddManagedEvent<T>`、`IEventManagementDomainService` | confirmed | `Abstractions/Events/ManagedEventDeclaration.cs`、`Application/Events/*.cs`；`ManagedEvents.md` |
| E2 | 活动客户端投影框架 | 日历 `0x006C`、定时行 `0x033F` 组帧，参与者按锚点编排 | B① | 投影顺序、锚点 | `Definition.Calendar` 与 `IManagedEventDynamicSurface.ProjectCalendar`、`IManagedEventClientParticipant` | confirmed | `Protocol/Game/ManagedEvents/ManagedEventsRegistration.cs`；33 处参与者 |
| E3 | 城镇活动 NPC 显隐 | 活动 NPC 显隐的唯一回答者，`0x027F` 组帧 | B①（目标）；现为手写名册 | 活动 NPC 显示集合 | `IActivityTownNpcDomainService` | confirmed（身份）／结构偏离 | `Application/World/ActivityTownNpcDomainService.cs`：23 段活动逻辑、27 个依赖、`ActivityTownNpcOptions` 13 个开关；`TownEventNpcVisibility.md` |
| E4 | 活动玩法实现 | 各活动核心玩法与进度 | C | 各活动进度与规则 | 每活动 `I<活动>DomainService` | confirmed | `Events/Features/<活动>` 31 个目录；`World/*Event.cs` 约 21 个；`Characters` 2 个；`Guilds` 1 个 |
| E5 | 活动协议切片 | 每活动一个协议目录：消息、CMD、参与者 | C（协议侧） | 活动帧字节布局 | `Add<活动>Slice()` | confirmed | `Protocol/Game/<活动>/*Slice.cs` |
| E6a | 副本通关结算 | 主干：副本通关事实结算 | 主干（接缝宿主） | 通关结算顺序 | `IDungeonClearSettlementDomainService` | confirmed | `World/DungeonClearSettlementDomainService.cs`；已有 `IDungeonBossClearHook` 12 处登记 |
| E6b | 怪物与世界掉落 | 主干：掉落抽取与生成 | 接缝宿主 | 掉落抽取 | `IMonsterDropDomainService`、`IWorldDropContribution` | confirmed | `World/MonsterDropDomainService.cs`；4 个活动用贡献接口 |
| E6c | NPC 商店 | 主干：NPC 购买与出售 | 接缝宿主 | 商店交易 | `INpcShopDomainService` | confirmed | `Inventory/NpcShopDomainService.cs` |
| E6d | 聊天 | 主干：聊天发送与路由 | 接缝宿主（协议侧） | 聊天路由 | `GameSendChatCommand` | confirmed | `Protocol/Game/SendChat/GameSendChatCommand.cs` |
| E6e | 道具使用与任务完成券 | 主干：消耗品效果、完成券 | 接缝宿主 | 道具效果分派 | `ItemUseEffectDomainService`、`UseStackableSlice`、`GameQuestClearCouponCommand` | confirmed | 对应文件 |
| E6f | 任务 | 主干：任务接受、进度、完成 | 接缝宿主 | 任务事实 | `Abstractions/Quests` | confirmed | `Quests/*.cs` |
| E6g | 城镇切区、入场落点与入场路由 | 主干：移动与副本入场 | 接缝宿主 | 位置与入场顺序 | `TownTransitDomainService`、`EntryPlacementRuleService`、`DungeonEntryRoutingDomainService` | confirmed | 对应文件 |
| E6h | 经验、疲劳、强化与玩法参数 | 主干：数值结算 | 接缝宿主 | 经验加成来源、疲劳消耗、强化结果、玩法参数 | `ExperienceBenefitSources`、`CharacterFatigueDomainService`、`EquipmentReinforcementDomainService`、`GameplayParameterRuleService` | confirmed | 对应文件 |
| E6i | 副本运行与玩法种类 | 主干：普通引擎 run 及封闭的玩法种类集合 | 接缝宿主 | run 状态、`DungeonRunKind` | `DungeonRunStore`、`DungeonRunMode`、能力表 | confirmed | `DungeonRunKinds.md`（封闭枚举、穷尽 switch 为刻意设计） |
| E6j | 礼包开启 | 主干：礼包开启 | 接缝宿主 | 开启流程 | `IPackageOpeningParticipant` | confirmed | 已是登记式 |
| E6k | 选角、地图载入、状态刷新 handler | 主干：协议固定段 | 接缝宿主（协议侧） | 固定组帧 | 父基线 C12、C16 | confirmed | `GameMapLoadingCommandHandler.cs`、`SelectedSessionRefreshCommands.cs`、`GameSelectDungeonCommand.cs` |
| E7 | 组合登记 | 只登记 | 组合 | 服务登记 | `ApplicationModule`、`DungeonContentsRegistration`、`<活动>Registration` | confirmed | 本轮 47 个活动 PR 中 29 个改 `ApplicationModule`、23 个改 `DungeonContentsRegistration` |

Suspected out-of-role behaviors（交给偏离审查，不进身份）:

- E6a: 逐个注入并调用约 20 个活动服务，签名至少四种 — `DungeonClearSettlementDomainService.cs:21-44,191-276`
- E6b: LuckyBalloon 写死在掉落服务，未走 `IWorldDropContribution` — `MonsterDropDomainService.cs:31,47`；掉率、无限疲劳活动经 `GameplayParameterRuleService` 直接引用
- E6c: 注入 13 个以上活动服务 — `NpcShopDomainService.cs:35-40`
- E6d: 注入 14 个活动服务，按活动拆 partial 与 `*Chat.cs`，按序 if 分派 — `GameSendChatCommand.cs:67-83,135-214`
- E6e: 完成券注入 7 个活动服务；道具使用引用 Bingo、LuckyBalloon — `GameQuestClearCouponCommand.cs`、`ItemUseEffectDomainService.cs`、`UseStackableSlice.cs`
- E6f: 成长支援救援任务渗入 7 个任务与结算文件 — `QuestProgressDomainService.cs` 等
- E6g: 写死 Farm、AdventurerTraining、Kronos、ThreeKingdoms — `TownTransitDomainService.cs:51-129,277`、`EntryPlacementRuleService.cs`、`DungeonEntryRoutingDomainService.cs`
- E6h: HotTime 写进疲劳与经验加成；FourDayChallenge 写进经验发放；GrowthEquipment、PhantomAnvil、Phoenix 写进强化 — 对应文件
- E6i: `DungeonRunStore` 按活动拆 partial（YundyRun、Heras、HalloweenTrain、MoroLaboratory、AdventurerVacation）
- E6k: HotTime 直接注入三个协议 handler，绕过参与者锚点
- E3: 手写名册；部署开关来源有四种（配置记录、服务 `.Enabled`、配置行存在、无开关）
- E2: 日历贡献约 40 处手写，形态重复（详细行 + 链接常量、身份改写、无详情标记行、附加设置、按参数改写说明）
- E1/E2: 标题与说明在 `ProjectCalendar` 内被改写 — `DropRateEvent.cs`、`DailyBossTowerEvent.cs`、`GrowthSupportEvent.cs`、`FishingEvent.cs`

## Trunk Paths

| Instruction class | Dominant path | Rough share | Other observed paths | Direction | Confidence | Evidence |
|---|---|---|---|---|---|---|
| 活动开放判定 | 活动所属服务调用 `IsOpenAsync<T>` | 全部 | — | stable | confirmed | 各 `*DomainService` |
| 生命周期、GM 配置 | E1 通用管理 | 全部 | — | stable | confirmed | `ManagedEvents.md` |
| 日历、HUD 标记行、公告 | 声明 `Calendar`，依赖部署或参数的活动经 `ProjectCalendar` 选择、改写 | 全部 | 非活动的主干行（安图恩团本频道标记）经 `ITrunkEventInfoDomainService` | stable | confirmed | `ManagedEventSurfaceProjection.cs` |
| 活动专属客户端帧 | `IManagedEventClientParticipant` 锚点 | 33 处 | 约 8 个活动走 `ISessionEntryParticipant`；HotTime 直连 3 个 handler | migrating to 只走活动参与者锚点（默认） | likely | `Protocol/Game/<活动>` |
| 活动 NPC 显隐 | E3 手写名册 | 全部 23 个 | — | migrating to 声明点位 + 可选动态提供者 | confirmed（方向为用户决定） | `ActivityTownNpcDomainService.cs` |
| 活动参与主干时机 | 主干构造函数直接注入活动服务并逐个调用 | 多数（结算约 20、聊天 14、商店 13、完成券 7…） | 登记式：世界掉落贡献 4、Boss 通关钩子 12、礼包开启 2、客户端参与者 33 | migrating to 时机 owner 定义的登记接缝 | confirmed（方向为用户决定） | 见 Suspected |
| 新增活动接入 | 活动目录 + 改动 4～8 个主干文件 | 本轮 47 个 PR 几乎全部 | 少数只改登记 | migrating to 主干零改动 | confirmed | 热点：结算 23、NPC 22、商店 19、聊天 14、入场路由 11 次 |

## Collaboration

| From → To | Mechanism | Contract location | Confidence |
|---|---|---|---|
| 活动核心 → 主干领域 | 调用契约 | `Abstractions/<领域>` | confirmed（允许） |
| 主干时机 → 活动 | 目标：遍历登记的参与者；现状：直接调用 | 目标契约待定（Q2） | confirmed（目标） |
| E1 → 声明 | 静态 `Definition` + 可选能力接口 | `ManagedEventDeclaration.cs` | confirmed |
| E2/E3 → 客户端 | 发件箱登记，锚点排序 | 父基线 C3 | confirmed |
| 活动 → 通知 | `EventRefreshReason.EventSignal` | `EventsAndNotifications.md` | confirmed |

## Unclear Identities and Unstructured Zones

| Area | Observation | Hypothesis | Needed decision |
|---|---|---|---|
| E4 安放位置 | 31 个在 `Events/Features/<活动>`，约 21 个副本入场型声明散在 224 个文件的 `World/`，另有 3 个在 `Characters`、`Guilds` | 两种结构并存，新活动无法判断照哪种写 | 已决定：副本是游戏机制留在副本体系；活动声明与外壳统一进活动目录（D-ME3） |
| 副本开放门的事实 | 9 个入场活动在声明 `ScheduledTargets.Dungeons` 里列出受控副本（供客户端定时行），对应副本服务又各自调用 `IsOpenAsync<具体活动>` 做服务端准入 | 同一事实“哪个活动控制哪个副本”存了两份，且副本服务因此认识具体活动 | 默认：活动声明受控内容一次，客户端投影与服务端准入同读这一份 |
| E7 登记形态 | 至少五种：独立 `*Registration.cs`、`XxxEvent.Register`、`AddXxx()`、`ApplicationModule` 内联、`DungeonContentsRegistration` 集中 | 无统一入口约定 | 默认：每活动一个登记入口，由模块自动发现或单行登记 |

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
