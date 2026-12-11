# Architecture Baseline: 86JP 服务端（Server/src）

- Scope: 整个服务端应用 `Server/src` 的生产代码（13 个项目）。测试只作证据，不在审查范围内；`Tool/`、`Web/`、`protocol/` 知识库不在范围内。
- 代码核对基准：`08a7368b3`。结构意图依据既有审查锚点与决策日志。
- Gate for deviation review: passed — 用户于 2026-12-02 接受本图为审查锚点，Q1～Q3 已决定（见决策日志）

组件按项目及独立机制或切片群划分，审查可展开到领域目录、协议切片与类。

## Scope Boundary

| Direction | Counterpart | Contract or dependency | Anchor |
|---|---|---|---|
| offered outward | A21 客户端（Game/Channel TCP） | Game 0x01 CMD／0x00 NOTI 帧、Channel 帧；线级身份在目录成员 | `Dfo.Server.Data/Networking/NetworkMessages.cs` |
| offered outward | 启动器 Launcher | gate HTTP 接口（登录、票据） | `Dfo.Server.HttpApi`、`Document/GateApi.md` |
| offered outward | GM 管理页 | `/gm` HTTP 端点 | `Dfo.Server.GmWeb`、`Web/gm-admin` |
| depended on | 客户端 `Script.pvf` | 只读内容档案 | `Dfo.Pvf`、`Dfo.Server.Infrastructure/Content` |
| depended on | SQLite 文件库 | 当前结构版本 | `Dfo.Server.Persistence/Schema` |
| offered outward | `Tool/DbMigrate` | 旧库迁移工具经友元调用现行建表契约，共用 C7 的 `CharacterDatabaseSchema.Declare*` | `Dfo.Server.Persistence.csproj`、`Tool/DbMigrate/Migrator.cs` |
| depended on | TouchSocket、Kestrel | 传输与 HTTP 宿主 | `Dfo.Server.Networking`、`Dfo.Server.HttpApi` |

Identity in parent baseline: none

## Layers

| Layer | Purpose | May depend on | Confidence | Evidence |
|---|---|---|---|---|
| L0 契约模型 `Data` | 领域记录与协议身份目录 | 无 | confirmed | `Architecture.md` 项目表；`Tool/ProjectReferences/check.py` |
| L1 接缝 `Abstractions` | 领域服务／仓储／内容源／网络契约 | Data | confirmed | 同上 |
| L2 领域编排 `Application` | 执行器、总线、工作单元、领域服务、规则服务 | Abstractions、Data | confirmed | 同上；PR Unit 内的 `DependencyGraphArchitectureTests` |
| L2' 外设实现 `Infrastructure`（PVF 内容源）／`Persistence`（SQLite） | 实现 Abstractions 契约；二者互不引用，Persistence 不引 Pvf | Abstractions、Data（Infrastructure 另可引 Pvf） | confirmed | 同上 |
| L3 传输 `Networking` | 帧、TCP、发送端，不认识具体协议 | Abstractions、Data | confirmed | 同上 |
| L4 协议 `Protocol` | 协议切片：消息、编解码、薄 handler、CMD | Abstractions、Application、Data、Networking | confirmed | 同上；PR Unit 内的 `CommandHandlerArchitectureTests` |
| L5 组件 `GameServer`／`HttpApi`／`GmWeb` | 游戏组件装配、HTTP 组件 | 下层按 check.py 声明 | confirmed | `host-component-composition.md` |
| L6 组合根 `Host` | 唯一组合根 | 全部 | confirmed | `Architecture.md` |

`Dfo.Pvf` 为独立只读库，无游戏概念。`Dfo.Server.Utilities` 为空占位。

## Components

| ID | Component | Identity (majority role) | Layer | Owns information | Public interface | Confidence | Evidence |
|---|---|---|---|---|---|---|---|
| C1 | `Data` 协议身份目录 | 按方向及线级类别各登记一次的线级身份目录 | L0 | opcode ↔ 消息成员 | `ClientMessageType`／`ServerMessageType` | confirmed | `NetworkMessages.cs`；`OpcodeArchitectureTests` |
| C2 | `Abstractions` | 领域契约与接口类别（后缀即类别） | L1 | 无事实，只有契约 | `*DomainService`／`*RuleService`／`*Repository`… | confirmed | `Architecture.md`「接口类别」 |
| C3 | `Application/Execution+Commands+Transactions+Dispatching` 执行机制 | 唯一 FIFO 执行器、总线、显式工作单元、发件箱 | L2 | 当前作业、调用链 | `CommandBus`、`ICommandHandler`、`IGameCommandOutbox`、`ICommandProjections` | confirmed | `Application/Execution/GameplayExecutor.cs`、`Commands/CommandBus.cs`；`GameplayExecution.md` |
| C4 | `Application/<领域>` 领域服务群（约 40 个领域目录） | 按领域的业务与规则（业务服务 → 规则服务 → 纯规则） | L2 | 各领域事实（见权威表） | `Abstractions/<领域>` 契约 | confirmed | `Architecture.md`「领域与规则」 |
| C5 | `Application/DomainEvents+Notifications` 事件与通知 | 事实发布、订阅组、即时投影 | L2 | delivery 记录 | `IEventService`、`NotificationProjectionSubscriber<T>` | confirmed | `EventsAndNotifications.md` |
| C6 | `Infrastructure` | PVF 内容源、频道脚本、启动配置快照 | L2' | 内容读取 | `*DefinitionSource`／`*ContentSource`／`*Catalog` | confirmed | `Architecture.md`；`ContentBoundaryArchitectureTests` |
| C7 | `Persistence`（含 `Schema/`） | SQLite 仓储与存储；`Schema/` 是唯一建表者 | L2' | 表结构、持久化行 | Abstractions 契约、迁移工具的建表友元契约 | confirmed | `Persistence/Schema/CharacterDatabaseSchema.cs`；`DatabaseSchemaMigration.md` |
| C8 | `Networking` | 传输：帧、TCP、出站发送端、注册表 | L3 | 连接与发送队列 | `OutboundSender`、解码／编码注册 | confirmed | `Networking/Outbound/OutboundSender.cs` |
| C9 | `Protocol/<Endpoint>/<切片>` 协议切片（Game 195 个、Channel 4 个） | 一个协议一个目录：消息、codec、薄 handler、CMD、切片注册 | L4 | 字节布局、用例阶段与投影顺序 | `Add<切片>Slice()` | confirmed | `ProtocolCommands.md`「切片边界」 |
| C10 | `Protocol/Game` 根与 `GameProtocol.cs` | endpoint 共享投影、交付、编解码。现状是根与切片有双向引用，Protocol 也承接带领域后缀的协议态实现（如投递目录、离场队列和组队投影状态），见 D6 的处理边界 | L4 | 共享协议表达 | 各共享类型 | confirmed（规则）／likely（内容） | `GamePartyTransitionCommandHandler.cs`、`Game/PvpRoom/PvpRoomProjection.cs`、`Game/DungeonEntry/DungeonRunDeliveryRegistry.cs` |
| C11 | 组合注册：`ProtocolModule`、`ApplicationModule`、`InfrastructureModule`、各 `*Registration.cs` | 只注册。领域及切片注册和模块直接登记并存。协议侧世界维护走独立注册 | L4/L2 | 服务与切片登记 | `IServerModule` | confirmed | `ApplicationModule.cs`、`ProtocolModule.cs`、`WorldMaintenanceCommandRegistration`、`RegistrationArchitectureTests` |
| C12 | `Protocol/Game/SelectCharacter`、`ReturnToSelection` | 选角／回选协议入口与固定组帧，调用 C16 | L4 | 选角与回选的协议表达 | `GameSelectCharacterCommand`、`GameReturnToSelectionCommand`、`SelectedCharacterEntryBody` | confirmed | [选角扩展](ProtocolCommands.md#selectcharacter接受与状态同步) |
| C13 | `HttpApi`／`GmWeb` | HTTP 外侧边界：解析、身份、响应映射，用例经具名 HTTP CMD 入队 | L5 | 无玩法事实 | gate、`/gm` 路由 | confirmed | `GameplayExecution.md` |
| C14 | `GameServer` | 游戏组件装配与就绪 | L5 | 就绪状态 | — | confirmed | `Architecture.md` |
| C15 | `Host` | 唯一组合根 | L6 | 配置 | `ServerComposition` | confirmed | `Architecture.md` |
| C16 | 会话生命周期 | Protocol 进入协调与 Application 离开协调，按槽位显式登记 | L4/L2 | 生命周期阶段、参与和边界 | `SessionEntryCoordinator`、`SessionDepartureCoordinator`、`ICommandSessionDeparture` | confirmed | [会话生命周期](GameplayExecution.md#会话生命周期) |
| C17 | 副本离场生命周期 | 由 Protocol 按写前与写后阶段执行共享收尾 | L4 | 适用原因、投影及收尾顺序 | `IDungeonDepartureTrigger`、`IDungeonDepartureParticipant` | confirmed | [副本离场](DungeonRunKinds.md#副本离场) |
| C18 | `Application/Activities` 角色活动 | 存储回答占用，表回答具体动作的跨领域冲突 | L2 | 活动占用及准入表 | `ICharacterActivityQuery`、`ICharacterActivityAdmission`、`IPartyAdmissionDomainService` | confirmed | [活动准入](CurrentCharacterFacts.md#活动准入与同频道) |
| C19 | 会话绑定、幽灵信箱与生产者 | 角色出站冻结或保留已失配的精确目标、收口判活、合批离开 | L2 | 绑定槽代次、待清理精确会话 | `SelectedSessionBindings`、`GhostSessionMailbox`、`GhostSessionSweep` | confirmed | [幽灵发现](GameplayExecution.md#幽灵发现与清理) |
| C20 | 托管活动 | 领域声明经公共管理与投影汇合，按类型键向 GM 暴露能力 | L2（领域管理），L4（协议投影） | 活动身份、通用配置、有效期和投影贡献 | `IManagedEventDeclaration`、`IEventManagementDomainService`、`IEventPeriodRuleService`、`IEventPlayerProjectionDomainService` | confirmed | [托管活动](ManagedEvents.md) |

### 信息权威

| 事实或判定 | 唯一答复位置 | 约束与依据 | 置信度 |
|---|---|---|---|
| 当前选中、已进入世界及在线身份 | `OnlineStateRegistry`（C4） | [会话有效性](CurrentCharacterFacts.md#在线身份与会话有效性) | confirmed |
| 当前坐标、区域、是否同玩法频道 | `OnlineCharacterLocationDomainService`（C4） | [活动准入与同频道](CurrentCharacterFacts.md#活动准入与同频道) | confirmed |
| 副本占位及具体 run | `IDungeonParticipationDomainService` 管占位，其余具体状态由 run 或塔 owner 回答（C4） | [是否在副本中](DungeonRunKinds.md#是否在副本中) | confirmed |
| 跨领域准入的活动占用 | C18。各领域 owner 只写自己的占用，失效代次不能重新登记或回答准入 | `CharacterActivityStore`、`ActivitySoleWriterTests` | confirmed |
| 生命周期参与关系 | C16／C17 的槽位表及所属切片／领域的注册 | `SessionEntrySlots`、`SessionDepartureSlots`、`DungeonDepartureSlots` | confirmed |
| 出站的精确会话活性 | C19 的连接绑定槽与代次 | `GameplayOutbox`、`GhostSessionOutboxTests` | confirmed |
| 托管活动身份、开关与有效期 | C20。身份与默认值由各声明提供，当前配置由 `event_configuration` 持有，有效期由 `IEventPeriodRuleService` 解释 | [通用变更与开放](ManagedEvents.md#通用变更与开放) | confirmed |

Change-frequency hubs（决策 D2：频繁改动即失衡信号，全部纳入审查）:

- C1 opcode 目录 `NetworkMessages.cs`（11-01 起约 92 次改动）
- C7 建表 `CharacterDatabaseSchema.cs` 等 `Schema/`（约 39 次）
- C11 组合模块 `ProtocolModule.cs`、`ApplicationModule.cs`、`InfrastructureModule.cs` 及注册文件（约 72 次）
- C12、C16 的选角入口、入场固定协议段和会话生命周期槽位表
- C20 的活动扩展分布在活动目录的声明与登记入口、协议切片参与者和 GM 页面登记。通用活动管理、入场组帧、刷新处理及 GM 通用页面只消费登记；活动借用的玩法时机由机制 owner 提供登记点与领域事件，主干不引用具体活动。细化见 [托管活动基线](ManagedEventsArchitectureBaseline.md)。

Suspected out-of-role behaviors（交给偏离审查，不进身份）:

- C9/C11: 组队切片注册用协议层实现替换领域服务 `IPartyService` — `Protocol/Game/Party/PartyRegistration.cs:32`
- C9: 交易、街决斗代码放在 `Game/Party/` 目录（REQUEST_PEER 多路复用）
- C4: 领域服务内写死游戏常量（规则输入未经规则服务）— `Application/World/AltarDungeonDomainServices.cs`、`Application/Marriage/MarriageDomainService.Housing.cs`

## Trunk Paths

| Instruction class | Dominant path | Rough share | Other observed paths | Direction | Confidence | Evidence |
|---|---|---|---|---|---|---|
| 客户端状态变更 | 解码 → 薄 handler → `CommandBus.SendAsync` → 执行器 → CMD → 领域服务 → 规则／存储 → 发件箱 | 几乎全部 | 纯遥测只记日志不进 CMD（具名例外） | stable | confirmed | `Architecture.md`「请求主线」；`CommandHandlerArchitectureTests` |
| 客户端只读查询 | 同上（只读也走 CMD） | 全部 | — | stable | confirmed | `ProtocolCommands.md` |
| 内部来源（定时、事件、生命周期、启动） | 具名 Internal CMD → `SendInternalAsync` → 执行器 | 全部 | — | stable | confirmed | `GameplayExecution.md` |
| HTTP／GM 用例 | 路由解析 → `HttpOperationCommand` → 执行器 → `Application/Authentication`、`Administration` | 全部 | — | stable | confirmed | 同上 |
| 领域事实发布 | 领域服务 → `IEventService`（Enqueue／Direct／Project）→ 订阅组 → `event:<ID>` 作业 | 全部 | — | stable | confirmed | `EventsAndNotifications.md` |
| 出站 | CMD 登记 → 作业发件箱 → `OutboundSender` → 每连接队列 | 全部 | — | stable | confirmed | `GameplayExecution.md` |
| 规则输入读取 | 业务服务 → 该主题的 `*RuleService` → 内容源／配置 | 多数 | 领域服务内写死常量（见上） | stable | likely | `ContentBoundaryArchitectureTests`；见职责待核查项 |
| 新协议接入 | 切片及注册 → 方向目录、`ProtocolModule`、对应协议页及 `catalog.md` | 常规路径 | 依端点和帧类型变动，闭包可另含语义或响应表、陈旧登记表。样本中位五个集中声明文件。catalog 对账脚本单独运行 | stable | confirmed | [新增协议](ProtocolCommands.md#新增一个协议)、[文档对账](../protocol/README.md#与当前服务端对账) |
| 新领域接入 | `Abstractions/<领域>` + `Application/<领域>` + `<领域>Registration` +（需要时）`Persistence/<领域>` 与 `Schema` | 全部 | — | stable | confirmed | `Architecture.md` |
| 选中会话进入／离开 | C12 及断线、幽灵入口 → C16 → 各领域或切片登记的参与者 | 全部 | 固定入口段归 C12，通知归对应协议切片 | stable | confirmed | [会话生命周期](GameplayExecution.md#会话生命周期) |
| 副本离场 | 各离场入口完成领域变化 → C17 → 登记的共享收尾 | 十条触发路径 | 各玩法独有收尾按领域规则执行 | stable | confirmed | [副本离场](DungeonRunKinds.md#副本离场) |
| 幽灵清理 | C3 出站收口 → C19 信箱 → 内部 CMD → C16 离开 | 按角色出站的失配目标 | 业务到期及持久资产保护仍由原 owner 处理 | stable | confirmed | [幽灵发现](GameplayExecution.md#幽灵发现与清理) |

## Collaboration

| From → To | Mechanism | Contract location | Confidence |
|---|---|---|---|
| Protocol → Application | 调用领域服务契约 | `Abstractions/<领域>` | confirmed |
| Application → Persistence／Infrastructure | 契约接口，组合根注入 | `Abstractions` | confirmed |
| 领域 → 领域 | 直接调用契约，或领域事件 | `Abstractions`、`IEventService` | confirmed |
| CMD → 客户端 | 发件箱登记 → 发送端 | `IGameCommandOutbox`、`ICommandProjections` | confirmed |
| 切片 → 切片 | 共享上提到 endpoint 层或领域服务。现存直引按 D1／D6 复核 | [切片边界](ProtocolCommands.md#切片边界) | confirmed |
| 领域离开 → Protocol | 类型化领域通知，由协议切片登记投影 | [离开通知](EventsAndNotifications.md#离开通知) | confirmed |
| 副本领域离开 → Protocol | 拟离场成员及提交后的离场事实分别经触发契约交给协议参与者 | `IDungeonDepartureTrigger` | confirmed |
| 队伍成员变化 → 普通 run 占用 | 队伍同步通知观察者，run owner 更新自己的索引条目 | `IPartyMembershipSource`、`IPartyMembershipObserver` | confirmed |

## Unclear Identities and Unstructured Zones

| Area | Observation | Hypothesis | Needed decision |
|---|---|---|---|
| `Protocol/Game` 根 | 既有真正的 endpoint 共享（交付、快照编解码），也有某个功能群专用的投影与帧工具 | 共享物被放到 endpoint 根或切片互相直引 | 按现行规则审查（D1），结果出来后再决定是否引入功能群一级 |

## Open Questions

无。Q1～Q3 已于 2026-12-02 决定，见决策日志 D1～D3。

## Not Reviewed This Round

- `Dfo.Server.Utilities`：空占位
- `Dfo.Pvf`：独立只读库，近期少改
- 测试项目：只作证据

## Decision Log

| Date | Decision | Decided by | Source (decided, accepted recommendation, default) | Affects |
|---|---|---|---|---|
| 2026-12-02 | 范围取 `Server/src` 生产代码，缩放到领域目录与协议切片 | 用户 | accepted recommendation（随接受本图） | 全图 |
| 2026-12-02 | 分层、主干与权威以 `Document/Architecture.md` 等现行文档为准 | 用户 | accepted recommendation（随接受本图） | Layers、Trunks |
| 2026-12-02 | D1 切片共享维持现规则：所有切片间直接引用按偏离审查，扫描结果出来后再决定处理方式（含是否引入功能群一级） | 用户 | decided | C9、C10、Collaboration |
| 2026-12-02 | D2 集中声明文件（opcode 目录、Schema、组合模块）以及选角工作流：频繁改动本身即失衡信号，全部纳入审查 | 用户 | decided | C1、C7、C11、C12 |
| 2026-12-02 | D3 活动占用由 C18 统一回答，选中会话参与者由 C16 注册 | 用户 | accepted recommendation | Authorities、Trunks |
| 2026-12-02 | 接受本图为偏离审查锚点，存入 `Document/ArchitectureBaseline.md` | 用户 | decided | Gate |
| 2026-12-02 | D4 纯结构守护以 Unit 纳入 PR 门禁。组队与物品身份守护按各自守护的当前边界执行 | 用户 | decided | Layers 证据、C2 |
| 2026-12-02 | D5 C16／C17 承接会话与副本生命周期，C18 承接角色活动占用 | 用户 | decided | C16、C17、C18 |
| 2026-12-02 | D6 协议需要功能群一级的共享承接（偏离报告 D-03～D-05），形态（目录层级或独立项目）待重构方案讨论 | 用户 | decided | C9、C10 |
| 2026-12-02 | D7 位置 owner 通过 `ISameChannelDomainService` 回答玩法同频道，决斗大厅仍按监听端口 | 用户 | accepted recommendation | C4 |
| 2026-12-02 | D8 建表版本机制在 1.0.0 之后重新设计，只保留最终版本；此前维持现行全局版本号（偏离报告 D-08） | 用户 | decided | C7 |
| 2026-12-02 | D9 失败按[会话生命周期](GameplayExecution.md#会话生命周期)收口。结算结果不明禁止自动重跑同一步，隔离相关精确会话。摆摊托管、决斗补结算及有独立职责的清理继续由各 owner 负责 | 用户 | decided | C3、C12、Trunks |
| 2026-12-02 | D10 C16／C17 以槽位编排，参与者可单边登记。进入分发布前后并按槽容忍健康回滚，离开独立结算。事务后才登记所属投影，重登重新执行进入流程 | 用户 | decided | C16、C17、Trunks |
| 2026-12-02 | D11 C18 只管占用，由各领域唯一写入。条目保留精确持有者并随该会话失效。在线和频道由各自 owner 回答，准入差异由动作表保留 | 用户 | decided | Authorities |
| 2026-12-02 | D12 C19 在作业收口判活、限流提交内部清理命令。在线用户代次在进程内统一分配，连接 ID 复用不混同精确会话。没有出站触发的残留依靠已有清理与精确占用保护 | 用户 | decided | C3、C8、C16、C19 |
| 2026-12-03 | D13 C20 托管活动按自注册组织：框架统一身份、通用配置、有效期、对账与通知；活动经声明、所属领域一处登记、协议参与者与 GM 页面登记提供可变部分；1.0.0 起不保留旧活动配置 | 用户 | accepted recommendation | C20、Authorities |
