# TASK-07 — 命名收口、架构守护、假活动验收与文档

## Task Unit Contract

- Revision: 1
- Outcome and references: 本单元收口以下几件事：
  - `Events` 领域的命名不再与角色活动占用（`Application/Activities`）混用；
  - 补齐架构守护；
  - 用一个假活动证明“新增活动不改框架”；
  - 更新全部相关的现行文档、协议知识库实现映射，新增托管活动开发指南。

  覆盖 RQ-014、RQ-015，AC-001、AC-003、AC-006、AC-012、AC-013，对应 Plan T-007。另消化 TASK-03～TASK-05 审查转交的事项（见下）。
- Owned boundary:
  - `Server/src/**` 中托管活动框架与各活动的命名、文件位置、注册名；
  - `Tool/DbMigrate/**`：只调整未发布的 v62→v63 步骤，处理改名的持久化领域事件；
  - `Server/tests/**` 中的守护测试与假活动测试；
  - `Document/**` 中的现行规则文档（不改带日期的历史调查或任务记录）；
  - `protocol/**` 中受影响帧的实现映射；
  - `AGENTS.md` 阅读表。

  不改变任何行为。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过，五份录制逐字节不变。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Tool/DbMigrate.Tests -c Release --no-build` 通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。
  - `cd Web/gm-admin && npm test -- --run` 通过。
  - 若仓库有协议文档同步检查（`protocol/patterns/data/check-server-documentation-sync.py` 等），运行并通过。
  - 新增测试见详细计划。
- Dependencies: TASK-06
- Result review: required — 命名与持久化事件名的改动会触及已存数据与守护规则；文档与守护的质量主要靠判断，检查本身无法充分暴露缺陷。

## Detailed Plan

### 1. 命名（RQ-014、AC-012）

- `Events` 领域内（Abstractions／Application／Persistence 的 Events 目录及其注册）的类型、文件、注册名、通知名、调度任务名、工作单元名，统一使用托管活动（managed event）的概念。需要改的已知位置：
  - `ActivityNotificationSubscribers.cs`、`ActivityDomainEvents.cs`；
  - `"activity.*"` 名：`activity.reconciliation`、`activity.activation-changed`、`activity.activation-refresh`、`activity.configuration-changed`、`activity.refresh`、`activity.startup-reconciliation`、`activity.scheduled-reconciliation`；
  - 代码中仍称 activity 的 `ActivityId` 等成员。
- 比武生命周期事件 `JoustLifecycleChanged` 移出与托管活动配置事件共用的文件，放到比武自己的位置。
- 持久化领域事件名（`AddDomainEvent<T>("…")`）若改名，修改未发布的 v62→v63 迁移步骤：
  - 对旧事件名的 `domain_events` 行及其 `domain_event_deliveries`，按现有领域事件持久化的约束做清理或改名，保证不残留无法解码的记录；
  - 补充迁移测试；
  - 同步 `Document/DatabaseSchemaMigration.md` 的 62→63 条目。

  调度任务名若有持久化记录（如上次运行时间），同样处理。
- TASK-05 审查转交：Abstractions 中 `LuckyCharacterClientState`／`LuckyCharacterClientSubject` 的命名，领域契约不带 Client 字样。
- TASK-03 审查转交：幸运角色的相关文件与登记归入同一领域，可在 `Characters` 或单独的幸运角色领域中二选一，并说明理由。
- TASK-04 审查转交：声明内 ID 写法统一，在 `internal const ActivityId` 与 `Definition.EventId` 两种之间选定一种。

### 2. 架构守护（AC-003、AC-006）

所有守护都扫描真实生产类型或源码，并附反例，证明违规形状会被拒绝。

- **AC-006**：托管活动框架代码不引用任何具体活动的类型、数字 ID 或类型键。范围包括：
  - Application：活动管理、配置、生命周期、投影、通知订阅者；
  - Protocol：`ManagedEvents` 切片、入场批次工厂、回城投影；
  - GM：端点与前端之外的服务端部分。

  `EventsChanged` 没有按活动区分的成员。
- **AC-003**：生产代码中只有一份有效期判断（`IEventPeriodRuleService`）和一份通用变更校验（`ManagedEventConfigurationDomainService`）；其他地方出现等价的 `StartsAt <= … < EndsAt` 判断或展示文案长度校验时，守护失败。
- 已有守护：TASK-04 的开放判断守护、TASK-05 的参与者结构守护。核对它们与新守护不重复、不冲突。
- TASK-05 审查转交：
  - 补一条走完整 `SessionEntryCoordinator` 选角路径的端到端栅栏测试；
  - 决定刷新与回城时机是否也加事务栅栏：若加，补测试；若不加，在开发指南中写明理由。

### 3. 假活动验收（AC-001）

在测试项目中加一个假托管活动，只包含：
- 自身声明：类型键、ID、初始配置、一个专属参数、一个定时副本贡献；
- 一个协议参与者，至少覆盖入场与刷新；
- 前端以外的一处登记。

测试证明以下各项：
- 它出现在 GM 列表中；
- 可以配置、启停；
- 非法参数被拒绝；
- 开放时出现在 EVENT_INFO 与其定时副本开放状态中；
- 登录入场与刷新时调用其参与者，并在锚点输出帧。

验证方式：在 Result 中列出这个测试的改动集合，确认其中不含任何框架文件。可复用 TASK-05 的测试专用参与者。

### 4. 文档（RQ-015、AC-013）

- **新增** `Document/ManagedEvents.md`（托管活动开发指南）：
  - 概念：托管活动与角色活动占用的区别；
  - 新增一个活动要提供什么：声明、可选能力、登记位置、协议参与者与锚点、前端页面登记与类型清单更新、测试；
  - 通用变更与有效期规则；
  - 收紧规则；
  - 入场、刷新、回城三个时机及其事务约束；
  - 数据库形态。

  内容须与 AC-001 的假活动步骤一致。
- **`AGENTS.md`**：阅读表新增一行，入口为“新增或修改托管活动（运营活动开关、GM 活动页面）”。
- **`Document/ArchitectureBaseline.md`**：新增托管活动组件，写明身份、所在层、公开接口、拥有的信息，并登记信息权威；Change-frequency hubs 中说明原热区已收口。
- **`Document/Architecture.md`**：在接口类别表中登记声明能力的后缀（TASK-03 审查转交），注明 `IManagedEventConfigurationConstraint` 的实现可读世界状态；托管活动一节引用开发指南；「有效玩法参数」一节核对是否仍然准确。
- **`Document/EventsAndNotifications.md`**：刷新原因、托管活动通知与订阅者的现行描述。
- **`Document/CurrentCharacterFacts.md`** 或角色活动占用相关文档：必要时加一句与托管活动的区分。
- **专项文档**：`JoustEvents.md`、`WeeklyAttendanceEvents.md`、`掉落抽取倍率.md` 等中描述结构的段落，按现状更新。
- **`Document/gm-web-admin.md`**：活动页按类型键登记、通用页面、类型清单的更新方法（`UPDATE_MANAGED_EVENT_TYPES=1`）、列表项新增的 `supportsNewSeason`，以及入口类活动不再显示“新建期次”菜单。
- **协议知识库**：EVENT_INFO、签到状态、定时副本／玩法／任务状态、幸运职业列表、比武快照等帧，其实现映射（服务端 owner 或切片路径）若在 `protocol/` 中有记录，更新为新位置。已知文件包括 `protocol/game/server-to-client/NOTI-0x033F.md`、`protocol/patterns/flow-circus.md`；按 `protocol/README.md` 的规则同步 catalog。
- 带日期的历史调查或任务文档（如 `*-202610xx.md`、`Document/tasks/<旧任务>/`）不改。

## Blocker

- **验收状态** 实现交付留在当前工作树，协议文档同步的必过项仍阻塞。正式检查在任务起点 `4bb4d5573` 与当前工作树均退出 1、报告 833 条错误，输出逐行相同。脚本仅扫描 Protocol 的类和 record 常量，无法从 Data 的 `NetworkMessages.cs` 读取 opcode 枚举。临时在内存中补入枚举后，仍有 440 条登记解析及 catalog 缺项等错误，涉及本单元范围外的协议。脚本自测通过，本次新增的实现映射链接均存在。
- **已完成改动**
  - `ActivityDomainEvents.cs` → `ManagedEventDomainEvents.cs`，`ActivityNotificationSubscribers.cs` → `ManagedEventNotificationSubscribers.cs`，`EventsActivationNotificationSubscriber`／`EventsConfigurationNotificationSubscriber` → `ManagedEventActivationNotificationSubscriber`／`ManagedEventConfigurationNotificationSubscriber`。`EventRefreshReason.ActivityChanged` → `ManagedEventChanged`，声明与消费者统一使用 `Definition.EventId`。`JoustLifecycleChanged` 和通知订阅者各归比武专用文件。
  - `activity.{reconciliation,activation-changed,activation-refresh,configuration-changed,refresh,startup-reconciliation,scheduled-reconciliation}` → `managed-event.*` 同后缀。v62 → v63 在清空活动配置和协调水位的同时，先删除旧配置／启停事件的投递，再删除事件行。测试覆盖待处理、已处理及失败投递，检查外键和非目标行逐项保留。调度运行时间仅驻内存。
  - AC-006 以生产登记、协议帧、Application／Protocol／GM 通用源码及 `EventsChanged` 成员为输入。反例覆盖类型别名、具体帧、类型键和 HTTP 路径字面值、十六进制 ID、小 ID 比较及调用、具体活动通知标志。签到与比武的专用 GM 路由和 CMD 与通用入口分开，签到进度契约独立，原 URL 与权限保持一致。AC-003 扫描生产源码和有效期规则实现，拒绝等价区间判断、文案长度和期次边界重复校验，允许比武轮次与邮件文案各自的规则。原开放查询及参与者结构守护继续通过。
  - AC-001 的扩展示例集中在 `ManagedEventExtensionTests.cs`，包含 `SampleEvent` 声明、一个 `AddManagedEvent<SampleEvent>()` 登记和带两个锚点的 `SampleParticipant` 登记。配套测试夹具为 `ManagedEventBaselineHost.cs` 与 `ManagedEventBaselineHost.SelectCharacter.cs`。这一扩展示例的改动集合全部位于测试项目。实际 GM HTTP 验证列表、配置、拒绝、启停，选角与刷新验证 EVENT_INFO、定时副本状态、专属帧及次序。
  - 新增 `ManagedEvents.md` 及 `AGENTS.md` 入口。更新 Architecture、ArchitectureBaseline、EventsAndNotifications、DatabaseSchemaMigration、CurrentCharacterFacts、gm-web-admin、JoustEvents、WeeklyAttendanceEvents、掉落抽取倍率，以及协议 catalog、flow-circus 和 006C／033F／0406／042D／04B8–04BB 的实现映射。
- **设计决定** 幸运角色的声明、状态、查询、加成规则及登记归 `Characters`，由角色域持有职业资格与疲劳燃烧状态，Protocol 保留专用帧切片。`LuckyCharacterClientState`／`Subject` → `LuckyCharacterPlayerState`／`Subject`，`ReadClientStateAsync` → `ReadPlayerStateAsync`。选角测试经真实 CMD、`SessionEntryCoordinator` 和入场体，替换依赖 PVF 的角色快照及无关槽，确认异步参与者私开事务时产生栅栏异常、连接关闭且角色未发布。刷新及回城属于原命令或通知的只读投影，无发布前写事务需要保护，沿用参与者结构约束和现有交付边界。
- **验证** 原始日志在任务目录 `.local-evidence`。
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 5 项。`shasum -a 256 -c "$task_evidence/task-07-recordings.sha256"` 及 `git diff --exit-code HEAD -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/*.txt` 确认五份录制逐字节一致。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 3,002 项。 `env -u PVF_ARCHIVE_PATH dotnet test Tool/DbMigrate.Tests -c Release --no-build` 通过 87 项。 `cd Web/gm-admin && npm test -- --run` 通过 202 项。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --logger 'trx;LogFilePrefix=task-07-final-full' --logger 'console;verbosity=detailed' --results-directory "$task_evidence/task-07-final-trx"` 退出 1。 `python3 -B "$task_evidence/task-02-compare-full.py" task-07-final-full.log` 逐项比对原 32 项，全量失败集合零新增、零缺失。`$task_evidence` 为 `.local-evidence` 的绝对路径。
  - `python3 protocol/patterns/data/check-server-documentation-sync.py --repo-root .` 未通过，见 `task-07-protocol-sync.log`。同脚本对照由 `git archive HEAD Server/src/Dfo.Server.Protocol Server/src/Dfo.Server.Data/Networking protocol Document` 导出的任务起点，见 `task-07-protocol-head.log`。`diff -u` 输出为空。`python3 protocol/patterns/data/check-server-documentation-sync.py --self-test` 通过。
- **待裁定** 由控制者处理协议同步必过项，再进行独立结果审查和任务提交。

### Controller Disposition（第 1 轮 Blocker）

- 裁定：`continue`。`protocol/patterns/data/check-server-documentation-sync.py` 在任务起点 `4bb4d5573` 已报告同样 833 条错误、输出逐行一致，脚本无法读取 Data 中的 opcode 枚举，且未接入 CI；这是任务开始前已存在的工具失效，不属于本单元范围。该项检查按“相对任务起点不新增错误”判定（与全量测试 32 项既有失败的处理一致），证据为 `task-07-protocol-sync.log` 与 `task-07-protocol-head.log` 的 `diff -u` 为空；脚本自测通过、本单元新增的实现映射链接均存在。修复该脚本留作任务外的后续事项，在最终报告中告知用户。

## Result

- **Outcome** `done`（以上方 Blocker 中“已完成改动”“设计决定”“验证”三段为本轮结果记录，协议同步项按控制者裁定判定通过）。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`approved`，无必改项。核实：命名收口（`managed-event.*`、通知订阅者、比武生命周期事件独立文件、幸运角色归 `Characters`、声明 ID 写法统一）；v62→v63 先删投递再删旧事件行且测试覆盖三种投递状态与外键；AC-006／AC-003 守护扫描真实生产代码并附反例，签到与比武 GM 路由拆分为满足 AC-006 所必需且 URL、权限、限额不变；完整选角路径的栅栏测试；AC-001 扩展示例只含测试文件；文档与协议映射更新、历史文档未改；五份录制不变。
- 控制者按“小问题自行修复”采纳：开发指南第 5 步改为每次新增或修改声明都必须重新生成类型清单；`JoustEvents.md` 补回 LinkKey 需两段斜杠的坑；清除 `JoustDomainService` 注释与 `EventsChangedHandler` 参数名中残留的 activity；`ArchitectureBaseline.md` 决策记录补 D13（用户接受的自注册结构）。Release 构建 0 警告 0 错误，`ManagedEvent*` 相关 Host 测试通过。
- 留给整体审查评估：AC-006 守护的扫描范围为手写文件清单（新增框架文件不会自动纳入）；签到 GM 鉴权位于 CMD handler、`SqliteEventPersistence` 同时实现通用与签到进度契约。
