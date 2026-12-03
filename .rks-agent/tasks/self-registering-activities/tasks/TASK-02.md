# TASK-02 — 活动配置的数据形态：通用字段＋活动自有参数，存储 v63 与迁移

## Task Unit Contract

- Revision: 2
- Outcome and references: 活动配置从“共用记录上挂各活动字段”改为“通用字段＋每个活动自己的参数”，贯穿领域模型、存储、GM 契约与有效玩法参数。结构版本 v62 → v63，`Tool/DbMigrate` 新增清空步骤，旧库拒绝启动。覆盖 RQ-009、RQ-010（后端契约部分）、RQ-012、RQ-013；Plan T-002（SD-3、SD-4）与 SD-7 的后端部分。前端只做跟随契约的最小改动，页面登记表留给 T-006。
- Owned boundary:
  - `Server/src/**` 中托管活动的数据模型、活动服务、GM 契约与端点、GameplayParameters、Events 持久化、`Persistence/Schema`；
  - `Tool/DbMigrate/**`；
  - `Web/gm-admin/src/**` 中与活动请求、响应字段直接相关的最小改动；
  - 对应测试；
  - `Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/` 的适配层（不改录制文件）；
  - `Document/DatabaseSchemaMigration.md` 中 v63 一节。

  不做活动声明契约、登记、通用变更收口（TASK-03），不碰协议刷新与入场（T-005），不做前端页面登记表（T-006）。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过。帧录制与参数录制不得改动。GM 回放录制只允许两类改动：
    - 同一输入的拒绝文案统一；
    - RQ-004 意义上的收紧，即改造前被静默忽略、现在被拒绝。

    - 由上述已登记收紧直接造成的连带修订号偏移：仅限同一活动回放段中、位于被收紧步骤之后的步骤；仅修订号字段变化，且偏移量恰等于此前被收紧（不再保存）的步数；该步的成败、文案、启用、状态、期次变化必须与原录制一致。

    每一处改动都要逐行登记在 `Document/tasks/self-registering-activities/gm-rejection-differences.md`，写明活动、步骤、改造前与改造后，以及理由，并且只改对应的录制行。出现改造前拒绝、改造后接受的情况，一律停下报告。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。
  - `DbMigrate.Tests` 与 Persistence 结构测试通过，新增测试见下。
  - `cd Web/gm-admin && npm test -- --run` 通过。
- Dependencies: TASK-01
- Result review: required — 改变数据格式与 GM 契约，后续所有单元都建立在这个形态上；迁移不可逆（虽然只对备份副本执行），错误会在用户测试才暴露。

## Detailed Plan

### 目标形态

- **通用配置字段（框架持有）**：活动 ID、修订号、期次、启用、标题、简称、说明、开始与结束公告、开始与结束时间、更新时间与更新人。
- **活动参数（GM 可编辑，框架不解释）**：每个活动一段自己形态的 JSON，由活动解析与校验。
  - 爆率：键为掉落项、值为倍率的表（现 `DrawMultipliers`）。
  - 幸运角色：全职业标志与职业名单（现 `LuckyCharacter`）。
  - 其余活动：无参数。
- **活动内部状态（不经 GM 编辑，框架不解释）**：周签到启用时冻结的规则定义快照（现 `RuleDefinition`）。若最终采用单独的“活动状态”槽，在 Result 写明理由；不允许把它暴露成 GM 可编辑参数。
- `EventConfiguration`、`EventChange`、`ManagedEventEntry` 去掉 `DrawMultipliers`、`LuckyCharacter`、`RuleDefinition`：
  - 变更请求与列表项改用 `parameters`（不透明 JSON）承载专属参数；
  - 列表项给出该活动参数的当前值。

  `EventManagementDomainService` 中按 `LuckyCharacterEventDomainService` 类型判断的拒绝，改为由活动自己拒绝不支持的参数：无参数活动收到非空 `parameters` 时拒绝。拒绝的结果与改造前一致，文案允许统一，差异记入清单。

### 存储与迁移

- `CharacterDatabaseSchema.Version` 升到 63。`event_configuration` 用新列形态保存：通用字段可以继续放 JSON，也可以拆成列，由你决定并在 Result 说明；活动参数与活动状态各自独立保存。`event_activation_state` 保持不变或随之调整。
- v62 库打开时拒绝启动（沿用现有机制）。空库直接建出 v63。
- `Tool/DbMigrate` 新增 v62→v63 步骤（登记在 `Migrator.Steps`）：
  - 清空活动配置与活动已应用状态（`event_configuration`、`event_activation_state`），并改成新表形态；
  - 不改动其它表，包括签到进度 `event_attendance_week`、`event_consumed_runs`。

  测试要证明这几点：迁移后版本为 63；活动两表为空且为新形态；其它表逐行不变；迁移后的库可被服务端打开。参照现有步骤的写法和测试，例如 `ManagedEventActivationUpgrade.cs`、`GameplayParameterStorageRetirement.cs`。
- `Document/DatabaseSchemaMigration.md` 更新：当前版本号；“版本 62 → 63”一条，写明只清空活动配置，以及 1.0.0 起不保留旧活动配置。

### 有效玩法参数（RQ-009、SD-4）

`GameplayParameters` 组件读取爆率活动参数并取得倍率的方式，随新形态调整：
- 疲劳与掉落业务仍只依赖 `IFatigueConsumptionQuery`、`IDropDrawMultiplierDomainService`；
- `GameplayParameterBoundaryTests` 继续通过；
- 不得让 GameplayParameters 依赖活动管理、通知或活动服务接口。

倍率参数的解析需要有单一出处，不允许爆率活动与 GameplayParameters 各写一份键与取值校验。若必须共享，放在两者都可依赖的中立位置，并说明理由。

### GM 前端最小改动

`Web/gm-admin/src/EventsView.tsx` 与相关测试：发送与读取改用 `parameters`，爆率与幸运角色的编辑行为不变。本单元不重构页面结构，`type ===` 分支留给 T-006。

### 基线适配

只改 `ManagedEventBaselineHost` 等适配层中把语义操作映射到 GM 请求的部分（`DrawMultipliers`／`LuckyCharacter` → `parameters`）。录制文件保持不变。

### 顺序

1. 数据模型与存储。
2. 迁移步骤及其测试。
3. 活动服务与 GameplayParameters 适配。
4. GM 契约与端点。
5. 前端跟随改动。
6. 基线适配。
7. 全部检查。

## Blocker

- **受影响的验收** GM 回放录制的 Required checks。拒绝比武、周签到收到的非空参数属于规定的收紧，但现有回放依次操作同一个活动，逐行记录真实修订号。前一步拒绝后不保存配置，后续操作的修订号会随之变化。
- **证据** `management.replay.txt` 的比武第 81、84 行与周签到第 291、294 行各记录两次曾静默忽略倍率且保存成功的操作。拒绝这两步后，两个活动后续的 `disable` 都仍成功，但修订号必然从 5 变为 3，`new-period` 仍成功，但从 6 变为 4。回放在 `ManagedEventBaselineTests.Management.cs:148` 逐步读取与记录状态，并在 `ManagedEventBaselineTests.cs` 严格比对录制。修订号连带变更既不是拒绝文案统一，也不是该行所对应的操作由成功改为拒绝。
- **需要控制者裁定** 是否允许在差异清单逐行登记并同步修改由已登记收紧直接造成的后续修订号差异，同时保留逐行比较及拒绝变接受即停止的规则。当前 HEAD 为 `ab755cb4b`，生产代码与录制均未改动。

### Controller Disposition（第 1 轮 Blocker）

- 裁定：`continue`（契约修订 2）。比武与周签到拒绝曾被静默忽略的参数属于 RQ-004 允许的收紧；同一活动后续步骤修订号随之偏移是该收紧的必然结果，不改变任何操作的成败与语义。Required checks 已补充第三类允许改动，并保持逐行比较与“拒绝变接受即停止”。证据见上方 Blocker（`management.replay.txt` 比武第 81、84 行，周签到第 291、294 行）。

## Result

- **Outcome** `done`（TASK-02 修订 2）。
- **Changed** `EventModels.cs` 将托管活动配置、变更和列表改为通用字段加不透明的 `parameters`。爆率和幸运角色各自校验并保存参数。入口活动、比武和周签到拒绝不适用的参数。GM HTTP 沿用严格请求字段校验，`EventsView.tsx` 跟随契约更新读写。
- **Changed** `CharacterDatabaseSchema.cs` 和 `ManagedEventConfigurationUpgrade.cs` 将结构升级至 v63。迁移事务重建 `event_configuration`，清空 `event_activation_state`。迁移测试对其余表的结构与全部行做前后比对，覆盖签到进度、通关去重和扩展表，并验证 v62 拒绝打开、迁移后库可打开。
- **Why** SQLite 用 `event_id`、`revision` 列定位配置和校验修订号，`input` JSON 保存其余通用字段。`parameters`、`state` 各用独立可空列，和通用配置在同一次写入中更新。周签到启用时冻结规则到 `state`，新期次清除该快照。GM 列表和变更请求均无状态字段。`GameplayParameters/DropDrawMultiplierParameters.cs` 集中解析和校验倍率，爆率展示和有效值查询共用它。疲劳与掉落继续经原中立接口取值。
- **Checks**
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 4 项。入场帧、刷新帧和有效玩法参数录制逐字节一致。GM 回放在 [差异清单](../../../../Document/tasks/self-registering-activities/gm-rejection-differences.md) 登记 50 行，含 4 行拒绝收紧、33 行仅文案变化、9 行仅修订号偏移和 4 行同时登记文案与修订号变化。没有拒绝变为接受。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,968 项。
  - `env -u PVF_ARCHIVE_PATH dotnet test Tool/DbMigrate.Tests -c Release --no-build` 通过 87 项。`env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Persistence.Tests -c Release --no-build` 通过 562 项，其中结构相关筛选 `--filter 'FullyQualifiedName~.Schema.|FullyQualifiedName~SchemaTests'` 通过 80 项。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~GmEventsHttpTests'` 通过 12 项，2 项按真实 PVF 条件跳过。
  - `cd Web/gm-admin && npm test -- --run` 通过 196 项。同目录 `npm exec -- tsc --noEmit` 通过。
  - `dotnet test Server/86JP.Server.slnx -c Release --no-build` 最终退出码 1，32 项失败与基线清单逐项一致。首轮有三项网络测试因复用构建输出中的 v62 测试库失败，已将该无账号或角色数据的测试库移入 `.local-evidence/task-02-networking-test-v62/`，由测试生成空库后重跑，三项通过。
- **Remaining** 由控制者执行独立审核与提交。原始输出和失败集合比对位于任务目录下忽略的 `.local-evidence/task-02-*`。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`approved`，无必改项。核实：三份帧／参数录制未变；GM 回放 50 行改动与差异清单逐一对应，4 处收紧在基线代码中确为静默忽略，无拒绝变接受；v63 迁移只清空活动两表、其余表逐行不变；周签到快照不经 GM 可见或可写；倍率解析单一出处。
- 转交 TASK-03 的可选建议：倍率解析当前位于 `GameplayParameters/DropDrawMultiplierParameters.cs`，造成 Events 与 GameplayParameters 互相依赖且 GM 文案落在 GameplayParameters；建立活动声明时移到两边都可依赖的中立位置（如 `Abstractions/World` 中 `DropDrawEntries` 旁）。
