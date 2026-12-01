# Architecture Baseline: 86JP 服务端（Server/src）

- Scope: 整个服务端应用 `Server/src` 的生产代码（13 个项目）。测试只作证据，不在审查范围内；`Tool/`、`Web/`、`protocol/` 知识库不在范围内。
- Base commit: `e147abefe`（2026-12-01，origin/main）
- Gate for deviation review: passed — 用户于 2026-12-02 接受本图为审查锚点，Q1～Q3 已决定（见决策日志）

组件粒度 = 项目，以及项目内承担独立身份的机制或切片群。后续审查的缩放层级 = 领域目录、协议切片与其中的类。

## Scope Boundary

| Direction | Counterpart | Contract or dependency | Anchor |
|---|---|---|---|
| offered outward | A21 客户端（Game/Channel TCP） | Game 0x01 CMD／0x00 NOTI 帧、Channel 帧；线级身份在目录成员 | `Dfo.Server.Data/Networking/NetworkMessages.cs` |
| offered outward | 启动器 Launcher | gate HTTP 接口（登录、票据） | `Dfo.Server.HttpApi`、`Document/GateApi.md` |
| offered outward | GM 管理页 | `/gm` HTTP 端点 | `Dfo.Server.GmWeb`、`Web/gm-admin` |
| depended on | 客户端 `Script.pvf` | 只读内容档案 | `Dfo.Pvf`、`Dfo.Server.Infrastructure/Content` |
| depended on | SQLite 文件库 | 当前结构版本；旧库经 `Tool/DbMigrate` | `Dfo.Server.Persistence/Schema` |
| depended on | TouchSocket、Kestrel | 传输与 HTTP 宿主 | `Dfo.Server.Networking`、`Dfo.Server.HttpApi` |

Identity in parent baseline: none

## Layers

| Layer | Purpose | May depend on | Confidence | Evidence |
|---|---|---|---|---|
| L0 契约模型 `Data` | 领域记录与协议身份目录 | 无 | confirmed | `Architecture.md` 项目表；`Tool/ProjectReferences/check.py` |
| L1 接缝 `Abstractions` | 领域服务／仓储／内容源／网络契约 | Data | confirmed | 同上 |
| L2 领域编排 `Application` | 执行器、总线、工作单元、领域服务、规则服务 | Abstractions、Data | confirmed | 同上；`DependencyGraphArchitectureTests` |
| L2' 外设实现 `Infrastructure`（PVF 内容源）／`Persistence`（SQLite，全部 internal） | 实现 Abstractions 契约；二者互不引用，Persistence 不引 Pvf | Abstractions、Data（Infrastructure 另可引 Pvf） | confirmed | 同上 |
| L3 传输 `Networking` | 帧、TCP、发送端，不认识具体协议 | Abstractions、Data | confirmed | 同上 |
| L4 协议 `Protocol` | 协议切片：消息、编解码、薄 handler、CMD | Abstractions、Application、Data、Networking | confirmed | 同上；`CommandHandlerArchitectureTests` |
| L5 组件 `GameServer`／`HttpApi`／`GmWeb` | 游戏组件装配、HTTP 组件 | 下层按 check.py 声明 | confirmed | `host-component-composition.md` |
| L6 组合根 `Host` | 唯一组合根 | 全部 | confirmed | `Architecture.md` |

`Dfo.Pvf` 为独立只读库，无游戏概念。`Dfo.Server.Utilities` 为空占位。

## Components

| ID | Component | Identity (majority role) | Layer | Owns information | Public interface | Confidence | Evidence |
|---|---|---|---|---|---|---|---|
| C1 | `Data` 协议身份目录 | 每个 opcode 只登记一次的线级身份目录 | L0 | opcode ↔ 消息成员 | `ClientMessageType`／`ServerMessageType` | confirmed | `NetworkMessages.cs`；`OpcodeArchitectureTests` |
| C2 | `Abstractions` | 领域契约与接口类别（后缀即类别） | L1 | 无事实，只有契约 | `*DomainService`／`*RuleService`／`*Repository`… | confirmed | `Architecture.md`「接口类别」 |
| C3 | `Application/Execution+Commands+Transactions+Dispatching` 执行机制 | 唯一 FIFO 执行器、总线、显式工作单元、发件箱 | L2 | 当前作业、调用链 | `CommandBus`、`ICommandHandler`、`IGameCommandOutbox`、`ICommandProjections` | confirmed | `Application/Execution/GameplayExecutor.cs`、`Commands/CommandBus.cs`；`GameplayExecution.md` |
| C4 | `Application/<领域>` 领域服务群（约 40 个领域目录） | 按领域的业务与规则（业务服务 → 规则服务 → 纯规则） | L2 | 各领域事实（见权威表） | `Abstractions/<领域>` 契约 | confirmed | `Architecture.md`「领域与规则」 |
| C5 | `Application/DomainEvents+Notifications` 事件与通知 | 事实发布、订阅组、即时投影 | L2 | delivery 记录 | `IEventService`、`NotificationProjectionSubscriber<T>` | confirmed | `EventsAndNotifications.md` |
| C6 | `Infrastructure` | PVF 内容源、频道脚本、启动配置快照 | L2' | 内容读取 | `*DefinitionSource`／`*ContentSource`／`*Catalog` | confirmed | `Architecture.md`；`ContentBoundaryArchitectureTests` |
| C7 | `Persistence`（含 `Schema/`） | SQLite 仓储与存储；`Schema/` 是唯一建表者 | L2' | 表结构、持久化行 | 只经 Abstractions 契约 | confirmed | `Persistence/Schema/CharacterDatabaseSchema.cs`；`DatabaseSchemaMigration.md` |
| C8 | `Networking` | 传输：帧、TCP、出站发送端、注册表 | L3 | 连接与发送队列 | `OutboundSender`、解码／编码注册 | confirmed | `Networking/Outbound/OutboundSender.cs` |
| C9 | `Protocol/<Endpoint>/<切片>` 协议切片（Game 195 个、Channel 4 个） | 一个协议一个目录：消息、codec、薄 handler、CMD、切片注册 | L4 | 字节布局、用例阶段与投影顺序 | `Add<切片>Slice()` | confirmed | `ProtocolCommands.md`「切片边界」 |
| C10 | `Protocol/Game` 根（67 个文件）与 `GameProtocol.cs` | endpoint 层共享：多个切片共用的投影、交付、编解码 | L4 | 共享协议表达 | 各共享类型 | confirmed（规则）／likely（内容） | 文档允许上提到 endpoint 层；其中是否混入只服务某一功能群的类型，由偏离审查判断 |
| C11 | 组合注册：`ProtocolModule`、`ApplicationModule`、`InfrastructureModule`、各 `*Registration.cs` | 只注册不执行业务；按序调用领域／切片的 `Add…()` | L4/L2 | 服务与切片登记 | `IServerModule` | confirmed | `Architecture.md`「注册跟着领域走」；`RegistrationArchitectureTests` |
| C12 | 选角／会话生命周期工作流：`Protocol/Game/SelectCharacter`、`Application/Sessions` 的选角准备、清理与通知阶段 | 选中会话的进入、回选、断线清理编排 | L4/L2 | 选中会话阶段（经 `OnlineStateRegistry`） | `GameSelectCharacterCommand`、`SelectedSessionCleanupService`、`CleanupNotificationStages` | confirmed | `ProtocolCommands.md`「SelectCharacter」；`EventsAndNotifications.md` 清理阶段 |
| C13 | `HttpApi`／`GmWeb` | HTTP 外侧边界：解析、身份、响应映射，用例经具名 HTTP CMD 入队 | L5 | 无玩法事实 | gate、`/gm` 路由 | confirmed | `GameplayExecution.md` |
| C14 | `GameServer` | 游戏组件装配与就绪 | L5 | 就绪状态 | — | confirmed | `Architecture.md` |
| C15 | `Host` | 唯一组合根 | L6 | 配置 | `ServerComposition` | confirmed | `Architecture.md` |

Information authorities 补充（缺失结构，决策 D3）:

- 「角色当前在做什么」（副本、决斗席、交易、街决斗、摆摊、攻坚等占用状态）：应有唯一 owner，当前缺失。审查报告各处自拼的口径。
- 「选中会话进入／离开时由谁参与」：应有注册式参与者扩展点，当前只有补票具备。审查报告逐个追加依赖的位置。

Change-frequency hubs（决策 D2：频繁改动即失衡信号，全部纳入审查）:

- C1 opcode 目录 `NetworkMessages.cs`（11-01 起约 92 次改动）
- C7 建表 `CharacterDatabaseSchema.cs` 等 `Schema/`（约 39 次）
- C11 组合模块 `ProtocolModule.cs`、`ApplicationModule.cs`、`InfrastructureModule.cs` 及注册文件（约 72 次）
- C12 选角与会话清理工作流（`GameSelectCharacterCommand.cs` 21 次，清理服务 16 次）

Suspected out-of-role behaviors（交给偏离审查，不进身份）:

- C9: 组队 CMD 里做「在决斗席或副本中则拒绝」的跨领域准入判定 — `Protocol/Game/Party/PartyProtocolCommands.cs:212,388,510`
- C9/C11: 组队切片注册用协议层实现替换领域服务 `IPartyService` — `Protocol/Game/Party/PartyRegistration.cs:32`
- C9: 交易、街决斗代码放在 `Game/Party/` 目录（REQUEST_PEER 多路复用）
- C2: 组队与装备锁契约带协议会话身份 — `Abstractions/Parties/IAuraPartyTeleportDomainService.cs:9-16`、`Abstractions/Inventory/IEquipmentLockDomainService.cs:12`
- C4: 领域服务内写死游戏常量（规则输入未经规则服务）— `Application/Inventory/EntryAllowanceItemDomainService.cs:13,18`、`Application/World/AltarDungeonDomainServices.cs:16,34`、`Application/Marriage/MarriageDomainService.Housing.cs:33`
- C12: 选角 CMD 与清理服务按功能逐个追加依赖（33→约 48；18→27）— `GameSelectCharacterCommand.cs:120-143`、`SelectCharacterLifecycleServices.cs:39`

## Trunk Paths

| Instruction class | Dominant path | Rough share | Other observed paths | Direction | Confidence | Evidence |
|---|---|---|---|---|---|---|
| 客户端状态变更 | 解码 → 薄 handler → `CommandBus.SendAsync` → 执行器 → CMD → 领域服务 → 规则／存储 → 发件箱 | 几乎全部 | 纯遥测只记日志不进 CMD（具名例外） | stable | confirmed | `Architecture.md`「请求主线」；`CommandHandlerArchitectureTests` |
| 客户端只读查询 | 同上（只读也走 CMD） | 全部 | — | stable | confirmed | `ProtocolCommands.md` |
| 内部来源（定时、事件、生命周期、启动） | 具名 Internal CMD → `SendInternalAsync` → 执行器 | 全部 | — | stable | confirmed | `GameplayExecution.md` |
| HTTP／GM 用例 | 路由解析 → `HttpOperationCommand` → 执行器 → `Application/Authentication`、`Administration` | 全部 | — | stable | confirmed | 同上 |
| 领域事实发布 | 领域服务 → `IEventService`（Enqueue／Direct／Project）→ 订阅组 → `event:<ID>` 作业 | 全部 | — | stable | confirmed | `EventsAndNotifications.md` |
| 出站 | CMD 登记 → 作业发件箱 → `OutboundSender` → 每连接队列 | 全部 | — | stable | confirmed | `GameplayExecution.md` |
| 规则输入读取 | 业务服务 → 该主题的 `*RuleService` → 内容源／配置 | 多数 | 领域服务内写死常量（见上） | stable | likely | `ContentBoundaryArchitectureTests`；嫌疑点 3 处 |
| 新协议接入 | 新切片目录 + `Add<切片>Slice()` + 目录成员一行 + `ProtocolModule` 一行 | 全部 | — | stable | confirmed | `ProtocolCommands.md`「新增一个协议」 |
| 新领域接入 | `Abstractions/<领域>` + `Application/<领域>` + `<领域>Registration` +（需要时）`Persistence/<领域>` 与 `Schema` | 全部 | — | stable | confirmed | `Architecture.md` |
| 选中会话的进入／离开 | 选角 CMD 与清理服务直接注入并逐个调用各领域 | 多数 | 补票走 `IEnumerable<OnlineTicketRefillRegistration>` 注册式扩展点 | 目标：应有注册式参与者扩展点，当前缺失（D3） | confirmed | `ProtocolCommands.md`:29；决策 D3 |

## Collaboration

| From → To | Mechanism | Contract location | Confidence |
|---|---|---|---|
| Protocol → Application | 调用领域服务契约 | `Abstractions/<领域>` | confirmed |
| Application → Persistence／Infrastructure | 契约接口，组合根注入 | `Abstractions` | confirmed |
| 领域 → 领域 | 直接调用契约，或领域事件 | `Abstractions`、`IEventService` | confirmed |
| CMD → 客户端 | 发件箱登记 → 发送端 | `IGameCommandOutbox`、`ICommandProjections` | confirmed |
| 切片 → 切片 | 不允许；共享上提到 endpoint 层或领域服务。现有约 644 条切片间直接引用全部按偏离审查（D1） | `ProtocolCommands.md`「切片边界」 | confirmed |

## Unclear Identities and Unstructured Zones

| Area | Observation | Hypothesis | Needed decision |
|---|---|---|---|
| `Protocol/Game` 根 67 个文件 | 既有真正的 endpoint 共享（交付、快照编解码），也有某个功能群专用的投影与帧工具 | 共享物被放到 endpoint 根或切片互相直引 | 按现行规则审查（D1），结果出来后再决定是否引入功能群一级 |
| 「角色当前在做什么」 | 副本、决斗席、交易、街决斗、摆摊、攻坚各自回答；准入方各自拼口径 | 缺少唯一 owner | 已定为应有但缺失（D3） |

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
| 2026-12-02 | D3 「角色当前活动状态」应有唯一 owner、「选中会话参与者」应有注册式扩展点，当前均缺失 | 用户 | accepted recommendation | Authorities、Trunks |
| 2026-12-02 | 接受本图为偏离审查锚点，存入 `Document/ArchitectureBaseline.md` | 用户 | decided | Gate |
| 2026-12-02 | D4 结构守护测试纳入 PR 门禁，并修复主干上两条守护失败（偏离报告 D-01） | 用户 | decided | Layers 证据、C2 |
| 2026-12-02 | D5 会话／副本进出与角色活动状态需要新的结构承接登记（偏离报告 D-02、D-06），具体形态待重构方案讨论 | 用户 | decided | C12、Authorities |
| 2026-12-02 | D6 协议需要功能群一级的共享承接（偏离报告 D-03～D-05），形态（目录层级或独立项目）待重构方案讨论 | 用户 | decided | C9、C10 |
| 2026-12-02 | D7 「同频道」收敛为具名判定（偏离报告 D-07） | 用户 | accepted recommendation | C4 |
| 2026-12-02 | D8 建表版本机制在 1.0.0 之后重新设计，只保留最终版本；此前维持现行全局版本号（偏离报告 D-08） | 用户 | decided | C7 |
| 2026-12-02 | D9 服务保障边界：业务失败时若无重复处理逻辑，回滚当前事务并断开连接；只保障持久化数据安全稳定，不做运行态自我恢复；保护持久化资产的机制（如摆摊托管退还、决斗补结算）保留，只为清理运行态的扫描移除 | 用户 | decided | C3、C12、Trunks |
| 2026-12-02 | D10 生命周期机制：生命周期登记（会话进入、会话离开、副本离开）由协调者按固定阶段显式编排，事务策略写在阶段表中，回调看不到也不能开事务；进入至少分发布前／发布后两段，任一段失败即断开；离开逐参与者独立提交，失败记录不补偿；发给他人的帧只在提交后登记；仅有依赖的阶段固定顺序，进入／离开可单边登记；参与者必须可重复执行（重登会重跑） | 用户 | decided | C12、Trunks |
| 2026-12-02 | D11 角色活动状态：独立领域，按会话代次作键，会话结束即失效；只管占用不管细节；先做只读组合查询统一准入口径，再按玩法逐项切换唯一写方；离线与频道不写入，由在线身份与位置服务回答；共存规则以现有行为为基准，矛盾处逐条由用户裁定 | 用户 | decided | Authorities |
| 2026-12-02 | D12 幽灵发现：作业收口（发件箱 Complete，执行器线程）用会话句柄（槽位号＋代次）做数组比较，丢弃发往失效会话的条目并收集；失效会话按代次去重投入内存信箱，执行器外的消费循环首条立即、之后约每 3 分钟合并一批，提交内部清理 CMD；只被引用不收消息的占用由 D11 的代次校验兜底 | 用户 | decided | C3、C8、C12 |
