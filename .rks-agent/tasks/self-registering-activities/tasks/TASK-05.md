# TASK-05 — 协议侧托管活动接入点：入场、刷新、回城

## Task Unit Contract

- Revision: 1
- Outcome and references: Protocol 中建立托管活动客户端接入点。框架负责组帧全服共用帧，并在入场、刷新、回城三个时机调用各活动在自己协议切片登记的参与者。`EventsChanged` 的按活动标志、通知订阅者中的具体活动判断、周签到切片承担的全活动刷新、入场批次与回城投影中按具体活动列举的帧，全部消失。客户端收到的帧逐字节不变。覆盖 RQ-005、RQ-006、RQ-007，以及 AC-006 中 Protocol 部分；对应 Plan T-005（SD-5）。
- Owned boundary:
  - `Server/src/Dfo.Server.Protocol/**`：新的托管活动框架切片、签到／比武／幸运角色／南部溪谷各自切片中的参与者、入场批次工厂、回城投影、刷新处理；
  - `Server/src/Dfo.Server.Application/**` 与 Abstractions／Data：`EventPlayerSnapshot` 缩减为只含共用数据、刷新原因的通知形状、通知订阅者、为参与者提供读取所需的活动查询；
  - 对应测试；
  - 基线录制：只允许按下方第 1 步追加回城场景，其余录制不得改动；
  - 基线适配层。

  不做：
  - 活动在副本内的玩法帧，即副本入场时由 run 冻结的幸运职业列表（`DungeonEntryCommandPhases` 中的 `LuckyCharactersAtEntry`），它属于幸运角色的副本玩法；
  - 前端；
  - 命名清理（T-007）。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过。入场、刷新、参数、GM 回放四份录制相对 TASK-04 提交逐字节不变；只允许第 1 步追加的回城场景，且这些场景在改造前代码上录得、改造后不变。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。其中 `SelectCharacterAcceptedTranscriptTests` 与 `SelectCharacterProductionStateTests.ApplicationProducedResult_EncodesTheCompleteStaticStream` 在基线已失败；它们的失败信息不得因本单元而变化，执行前后各保存一次失败输出比对。
  - 新增测试：
    - 同一锚点的参与者顺序值重复时，生产宿主构建失败；
    - 一个只在测试中登记的假参与者，在入场、刷新、回城三个时机都被调用，并能在其锚点输出帧（为 T-007 的 AC-001 做准备）。
- Dependencies: TASK-04
- Result review: required — 协议层与 A21 入场顺序风险集中，改动面跨入场批次、刷新、回城与多个切片，后续 AC-001 与守护都依赖这个接入点的形状。

## Detailed Plan

### 第 1 步：先补回城基线（改动生产代码之前）

TASK-01 审查指出，回城投影 `TownReturnProjection.Frames` 也会输出幸运职业列表、技能状态和疲劳加速帧，但基线没有录到。在未改动的代码上，向现有基线测试追加回城场景，至少覆盖：
- 幸运角色关闭；
- 幸运角色开启，本职业在名单内，燃烧开／关；
- 本职业不在名单内；
- 决斗频道。

先让测试在改造前通过，再开始改造。录制格式沿用 `entry.frames.txt` 或单独新文件，由你选择。

### 接入点形状（SD-5）

**框架（Protocol 中新的托管活动切片）负责：**
- 组帧全服共用帧：EVENT_INFO（`EventInformationMessage`）、定时副本、定时玩法、定时任务开放状态，以及无快照时的 `ServerEventBaselineMessage`；
- 刷新的通知处理者，取代周签到切片里的 `EventsChangedHandler`；
- 参与者接口与登记扩展；
- 启动时校验锚点内顺序值唯一。

**参与者**由活动在自己的协议切片登记，声明自己参与哪些时机、哪个锚点、锚点内的顺序值。不得依赖登记先后。

**锚点：**
- 锚点是框架定义的固定位置，不点名具体活动。
- 锚点的位置必须复现当前帧序列：
  - 入场批次：技能状态前；事件块中 EVENT_INFO 之后、定时状态之前；事件块末尾，定时状态之后；疲劳加速状态。
  - 刷新：EVENT_INFO 之后、定时状态之前；定时状态之后；刷新尾部，用于南部溪谷的可接任务列表与幸运角色的三帧。
  - 回城：回城帧之后。
- 实际需要哪些锚点，以当前代码中各帧的真实位置为准。
- **覆盖型锚点**：疲劳加速状态帧在入场批次中总会出现，幸运角色只覆盖它的内容。为此提供至多一个参与者的覆盖型锚点；没有参与者时使用核心默认值。

**触发原因**取代 `EventsChanged` 的布尔标志：
- 托管活动配置变化：带活动 ID；
- 托管活动启停变化：带活动 ID；
- 通关；
- 签到领奖。

参与者据原因自行决定是否出帧，例如南部溪谷只在自己的活动变化时刷新可接任务列表。现有“副本内／决斗频道不发幸运额外帧”的分支由参与者保留。

### 数据

`EventPlayerSnapshot` 只保留共用数据：EVENT_INFO 条目与定时开放状态。签到状态、比武状态、幸运职业期间、燃烧状态从快照移除。参与者通过各自活动的查询取得这些数据，查询时间与会话上下文由框架传入。入场时传入入场快照的时间点，保证与改造前读取同一时刻。

`SelectCharacterResult`、`TownReturnProjection` 等不再携带或解读这些活动字段。若入场准备阶段必须在事务内读取某活动数据，由框架在准备阶段按参与者需要读取，不点名具体活动；具体做法由你决定，并在 Result 说明。

### 清理

- `EventsChanged` 不再有按活动区分的成员；
- `EventsActivationNotificationSubscriber`、`EventsConfigurationNotificationSubscriber` 不再判断具体活动 ID；
- 入场批次工厂、回城投影、刷新处理不再出现具体活动的帧类型。

具体帧类型只出现在对应活动自己的切片中：签到状态帧、比武初始化／快照帧、幸运职业列表、可接任务列表。技能状态、疲劳加速等核心帧仍属核心切片，由参与者引用。

### 参照位置

- `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterStateMessageFactory.cs`、`SelectedCharacterEntryBody.cs`、`Entry/SessionEntrySlots.cs`（入场批次分段与槽位）
- `Server/src/Dfo.Server.Protocol/Game/WeeklyAttendance/WeeklyAttendanceSlice.cs`（`EventsChangedHandler` 与各状态帧）
- `Server/src/Dfo.Server.Protocol/Game/TownProjection/TownReturnProjection.cs`
- `Server/src/Dfo.Server.Protocol/Game/LuckyCharacter/`、`Joust/`
- `Server/src/Dfo.Server.Application/Events/EventPlayerProjectionDomainService.cs`、`ActivityNotificationSubscribers.cs`
- `Server/src/Dfo.Server.Application/Characters/SelectCharacterPreparationService.cs`、`CharacterCurrentStateQueryDomainService.cs`
- `Document/ProtocolCommands.md`（切片边界）、`Document/EventsAndNotifications.md`

### 顺序

1. 回城基线。
2. 框架切片与共用帧，加参与者接口和登记。
3. 入场改造。
4. 刷新改造与触发原因。
5. 回城改造。
6. 快照缩减与清理。
7. 测试与全部检查。

每一步后都运行基线测试。

## Result

- **Outcome** 第 2 轮实施完成，基于 `cac9a081b`。入场、刷新和回城的五份录制全部保持原字节。改动交控制者独立复审和提交。
- **Changed** Protocol 的 `ManagedEvents` 切片负责 EVENT_INFO、定时副本／玩法／任务状态、无快照基线帧和刷新处理。各活动切片登记 `IManagedEventClientParticipant` 的时机、锚点和顺序。宿主拒绝同锚点同序值及第二个疲劳覆盖者，运行时会明确指出重复返回同一锚点的参与者。
  - 入场时，幸运职业列表紧挨技能状态前。签到在 EVENT_INFO 后、定时状态前，比武初始化在全部定时状态后、角色选项前。疲劳加速帧仍在金币上限后、邮箱状态前，幸运角色可覆盖其内容，空覆盖采用角色核心默认值。
  - 刷新时，签到和比武分别在定时状态前后。尾部顺序值 10、20 分别对应南部溪谷的可接任务列表和幸运角色的列表、技能、疲劳加速三帧。两者匹配自己的活动变更 ID，幸运帧保留副本和决斗频道限制。原因由配置变化、启停变化、通关、签到领奖表达。
  - 回城锚点在自身状态、区域及同区角色帧之后。幸运角色在回城 CMD 内按当前视图的 `PreparedAt` 重读幸运数据，再组装三帧。无活动快照时仅组装核心回城帧。录制覆盖活动关闭、本职业燃烧关／开、其他职业和决斗频道。
- **Why** 入场沿用精确会话和快照时间，在发布前事务内用各活动查询组帧。栅栏加在框架分派入场参与者的位置，覆盖参与者的异步调用并让协调者继续管理事务。结构测试复用选角参与者的事务、发件箱及栅栏检查，并用通知处理器的规则检查构造依赖。选角入场体私有缓存批次，快照实例更换时重组，批次结束时清除。刷新由共享投影一次取时并返回该时间，供各活动查询共用。
- **Checks**
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。`env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 5 项。原四份录制对照 `cac9a081b` 的 `git diff --exit-code` 通过，回城录制用 `cmp` 对照首轮改生产代码前采集的原件，五份录制还通过二轮前后的 `shasum -a 256 -c` 校验。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,989 项。新增结构反例覆盖发件箱构造依赖、继承字段中的事务栅栏。宿主反例覆盖入场参与者跨异步边界私开事务、同锚点重复返回、缺快照回城。三个宿主反例在本轮修复前均失败，修复后通过。首轮的三时机挂接和宿主登记冲突测试也通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --no-build --filter 'FullyQualifiedName~SelectCharacterAcceptedTranscriptTests|FullyQualifiedName~SelectCharacterProductionStateTests.ApplicationProducedResult_EncodesTheCompleteStaticStream' --logger 'console;verbosity=normal'` 两轮对照均为 14 通过、2 失败。失败名称、错误正文和栈逐行一致。失败分别为第 13 帧哈希差异和预期 73 帧、实际 74 帧。诊断位于 `.local-evidence/task-05-r2-entry-{before,after}.log` 和同目录的 `task-05-r2-entry-failure-comparison.txt`。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --logger 'trx;LogFilePrefix=task-05-r2-full' --logger 'console;verbosity=detailed' --results-directory "$task_evidence/task-05-r2-trx"` 退出码为 1。`python3 -B "$task_evidence/task-02-compare-full.py" task-05-r2-full.log` 确认 32 项失败逐项等同原基线。这里的 `$task_evidence` 是任务目录下的 `.local-evidence`。
- **Remaining** 控制者独立复审和提交。后续流程负责 A21 实机验收及 T-007 命名清理。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`changes_required`。R1 入场时托管活动参与者不在事务栅栏内；R2 放宽通知处理者守卫后，参与者实现不在任何结构扫描内。其余（接入点形状、快照缩减、清理、录制不变、入场适配层调用生产入口）成立。
- 第 2 轮（同一审查者，新一轮）：`approved`。栅栏包住入场时机的全部参与者调用（含异步后续），反例测试经 `ComposeBatchAsync` 证明私开事务失败；新结构测试扫描全部参与者并与生产登记集合比对，附两个反例；`TimeProvider` 豁免已删；批次缓存改为入场主体私有；回城无快照时跳过参与者；五份录制逐字节不变。
- 转交 T-007：可补走完整 `SessionEntryCoordinator` 路径的端到端栅栏证据；决定刷新与回城时机是否也加栅栏；Abstractions 中 `LuckyCharacterClientState`／`LuckyCharacterClientSubject` 的命名。
