---
kind: rks-plan
spec:
  path: ./spec.md
mode: task-units
state: ready
---

# Implementation Plan: 会话进入生命周期

## Planning Choice

执行配置带 `attention_review: on-drift`，所以采用 task-units。后续单元的细节依赖前面单元的产出，具体是三处：

- 表征用什么支架与观测点，决定迁移单元要守住什么；
- 编排方的上下文接口，决定每个参与者怎样改写；
- 发布后迁移暴露出的读写边界问题（例如事务外读库是否可行），决定发布前迁移的做法。

本 Plan 只定路线、共享契约与拆分方式。各单元的细节等到快要执行时再写进 Task 文件。

## Approach and Shared Decisions

路线：先写表征与半进入核实（在 Spec baseline 代码上通过）→ 扩展机制（契约、槽位表、编排方，空跑）→ 迁移发布后阶段 → 迁移发布前阶段（拆准备服务与工厂）→ 迁移固定步骤并施行 D9 → 收缩依赖、删除旧路径与豁免。每个迁移单元都以同一组表征把关。

### 位置与命名（后续单元依赖，现在定下）

全部放在 `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/Entry/`，命名空间 `Dfo.Server.Protocol.Game.SelectCharacter.Entry`，类型为 internal（测试经既有 InternalsVisibleTo 访问）。各类型如下：

- **参与者契约** `ISessionEntryParticipant`：
  ```csharp
  SessionEntrySlot Slot { get; }
  ValueTask EnterAsync(ISessionEntryContext context, CancellationToken ct);
  ```
  参与者是无状态单例。一次进入所需的一切都经上下文传递。
- **槽位** `SessionEntrySlot`：按引用比较，含以下属性：
  - `Name`；
  - `Stage`：`Admission`、`BeforeSnapshot`、`AfterSnapshot`、`PostPublication`；
  - `Boundary`：发布后槽位用 `Write` 或 `None`；发布前槽位固定在发布前那笔事务内；
  - `Protection`：`None`、`Recipient`（现状 `TicketRecipient`：精确会话、当前物理连接、帧元数据）或 `Session`（现状志愿者的 `new(session, null)`）；
  - `Tolerant`：失败时只回滚本参与者并记日志，入场继续；
  - `Owner`：`Participant` 或 `EntryBody`。`EntryBody` 槽位由编排方自己放入本体帧段，不接受参与者。
- **槽位表** `SessionEntrySlots.Ordered`：唯一一张，按执行顺序排列，覆盖全部阶段。初版顺序（名称可调，先后不可调）：
  - **准入**：`RosterRefreshVeto`（代表切换消费）。
  - **发布前·快照前**：
    - `ExpiredItems`
    - `ContractPuppets`
    - `Housing`
    - `DungeonEffectRecovery`
    - `EquipmentLockCompletion`
    - `AchievementPreparation`
    - `TitlePreparation`
    - `DailyChallengePreparation`
    - `ExpertSkillReconciliation`
    - `SkillGroupInitialization`
  - **发布前·快照后**：
    - `SpawnPlacement`
    - `ContainerLease`
    - 进入批：
      - 本体 `Batch.Opening`
      - `Batch.AfterUserState`（公会成员信息、转职管理）
      - 本体 `Batch.Body`
      - `Batch.AfterHotkeys`（决斗记录与队伍）
      - 本体 `Batch.Events`
      - `Batch.AfterTownReady`（NPC 好感）
      - 本体 `Batch.Wallet`
      - `Batch.Relations`（好友、黑名单）
      - 本体 `Batch.Closing`
      - `Batch.Tail`（公会属性 Buff）
    - `DailyRefill`
    - 本体 `PrePublicationSupplement`
  - **发布后**：
    - `Ruins`：写，`Recipient`
    - `TicketRefill`：写，`Recipient`，经 `Then` 每项注册一笔
    - `Hotkeys`
    - `Town`
    - `AntonArrival`
    - `RelationPresence`
    - `GuildPresence`
    - `PvpLobby`
    - 本体 `TrailingEquipmentLock`
    - `Quests`：写
    - `Pet`：写
    - `Weakness`
    - 本体 `PremiumService`
    - `ItemUsage`
    - `UsageQuotas`
    - `Sao`
    - `LotteryExperiment`
    - `GuildAttendance`：写，容忍
    - `GuildContribution`：写，容忍
    - `GrowthCapsule`
    - `GuildDungeon`
    - `GuildVolunteer`：写，`Session`
- **上下文** `ISessionEntryContext`：
  - 只读属性：`Session`、`Channel`、`SendsTrailingFrames`、`Character`（快照前可用）、`Snapshot`（快照后可用）、`Publication`（发布后可用）；
  - 改变本次进入的方法：`ReplaceCharacter`、`Replace(SelectCharacterResult)`、`SkipRosterRefresh()`、`DemandCurrent()`；
  - 失败与续步：`Refuse(EntryRefusal)` 只在发布前可用；`Decline(Exception)` 只在容忍槽位可用；`Then(ISessionEntryStep)` 只在写槽位可用；
  - 帧：`Frames` 对本会话连接登记 CMD、NOTI、显式投递，并以 `Notify(audience, notification)` 交出他人帧。写槽位与发布前阶段中按调用顺序缓存，所在事务提交后由编排方按槽位顺序重放；无事务槽位立即登记。
  - `Outbox`、`Projections`：只在无事务槽位可用，是编排方给的直通适配器，供现有协议投影助手（城镇队伍刷新、决斗候选与每日任务）使用；在写槽位访问即抛错。参与者不在构造函数或字段中持有它们。
- **编排方** `SessionEntryCoordinator`：
  - 构造依赖只有机制：参与者集合、工作单元、`DomainTransactionScope`、在线用户查询、频道解析、选中目录、会话离开、游戏发件箱、投影、连接关闭、准备服务、入场发布服务、入场帧工厂、尾帧开关、日志。构造时拒绝未知槽位，以及登记到 `EntryBody` 槽位的参与者。
  - 每个参与者调用都包在 `transactions.ForbidParticipantTransactions()` 中。
  - 槽位之间沿用现状的 `IsSelected` 当前性检查。
- **登记** `AddSessionEntryParticipant<T>()`：各切片在自己的注册处调用。
- **选角命令**：迁移完成后只注入编排方（命令处理器守护为它加具名豁免，配反例与许可用例），`HandleAsync` 把整个请求交给编排方。
- **事务边界的实现**：
  - 发布前一笔事务用 `units.WriteAsync(execution, new("PrepareSelectedCharacterEntry", []), …)`。
  - 发布后写槽位按槽位声明的保护参与者用 `WriteAsync`；容忍槽位用 `WriteResultAsync` 加 `RequireRollback`，与现状公会投递类相同。
  - 补票每项的单元名沿用注册中的 `SelectionWorkUnitName`。
- **观测点**（迁移不得移除）：
  - `SessionDepartureHarness` 的出站帧与领域状态；
  - 线级录制帧记录（`DFO_CHARACTERIZATION_RECORD_DIR`）；
  - `SelectionLifecycleWholeCommandTests`。

## Work and Dependencies

| T | 产出 | 覆盖 | 依赖 | 拆分理由 |
|---|---|---|---|---|
| T-001 | 表征：harness 驱动的整条命令表征（带条件的本人帧、他人帧、顶替先后、尾帧开关关闭）；线级基线录制两次并比对 | RQ-001 | — | 先固定行为，后续每步才有可失败的检查 |
| T-002 | 半进入善后核实、失败注入后的终态测试（断线离开后持久与运行态）、两次完整进入一致测试；全部在 Spec baseline 代码上通过 | RQ-002、RQ-006（测试部分）、RQ-007（终态断言） | — | 协调方要求实施前先核实；终态断言写成迁移前后都成立的形式 |
| T-003 | 契约、槽位表、上下文、编排方骨架（空跑，不接命令）；结构测试（禁止注入含反例与非空扫描、单表、未知槽位、编排方无功能依赖）；编排方测试（事务计数、帧按槽位重放、无事务立即登记、`Then`、`Refuse`、`Decline`） | RQ-003、RQ-005 | T-001、T-002 | 机制可独立测试，不碰命令 |
| T-004 | 发布后阶段迁出：命令在发布后改调编排方的发布后阶段；遗迹、补票、热键、城镇、安图恩、好友、公会上线、决斗大厅、任务、宠物、虚弱、物品使用、配额、SAO、彩票、公会出勤与贡献、成长胶囊、公会地下城、志愿者成为参与者；删除 `GuildAttendanceDelivery`、选角对 `GuildDailyContributionDelivery` 与跨切片投影的构造期 `new` | RQ-003、RQ-004（发布后部分） | T-003 | 发布后各步互相独立，且不依赖准备服务拆分 |
| T-005 | 发布前阶段迁出：一笔事务；准备服务拆出功能写入参与者，只留预检与快照读取；工厂分段、只产本体帧；按功能组装的帧成为进入批槽位参与者；补货、出生点、容器绑定成为快照后参与者 | RQ-003、RQ-004（发布前部分）、RQ-009(b)(c) | T-004 | 涉及准备服务与工厂的结构拆分，单独把关 |
| T-006 | 固定步骤迁入编排方并施行 D9：删除 `CompensateAsync`、`SelectCharacterPhaseFailure` 及失败计划投递；业务拒绝保持；第 3 类测试按 D9 更新并逐条记录 | RQ-007、RQ-009(a)(d) | T-005 | 有意行为变更与结构迁移分开 |
| T-007 | 收缩：选角命令只注入编排方；守护删除补票豁免、加入拒绝用例、为编排方加豁免；删除旧阶段类型与残留；重跑依据表；完整 `git grep` 证据 | RQ-004、RQ-006（依据表）、RQ-008 | T-006 | 最后统一删除，保证没有残留调用方 |

执行顺序：T-001 → T-002 → T-003 → T-004 → T-005 → T-006 → T-007，各对应一个 Task Unit（TASK-01～TASK-07）。T-001 与 T-002 互不依赖，但两者都要改 harness，所以顺序执行。第 2 类测试（耦合旧结构，例如 `SelectCharacterLifecycleTests` 的 `LifecycleWorkflow` 夹具、`SelectionUnits` 单元名映射、经 `SelectedCharacterStateMessageFactory.Create` 断言按功能组装帧的 Protocol 测试）在打破它们的那个单元内等价改指，并在该单元 Result 中逐条记录。

## Verification

- 每个 Task 结束时：
  - Release 构建 0 警告；
  - 相关测试类通过；
  - T-001、T-002 的表征与终态测试通过。
- 从 TASK-04 起，每个 Task 还要跑完整的 `Category=Unit` 与线级录制比对。
- 完成时：
  - 按 Spec AC-010 对照 `verification/baseline.md`；
  - 用 `git grep` 证明 AC-007、AC-008；
  - 结果写入 `verification/completion-evidence.md`。

## Next Planning Boundary

下一个单元是 TASK-01。TASK-02 的半进入构造方式取决于 TASK-01 对 harness 的扩展。TASK-04 之后各单元以本 Plan 的共享契约为准；若 TASK-04 发现事务外读库不可行，相应参与者改为写槽位或改在读之前登记只读需求，并在该 Task Result 中记录。
