---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 会话进入生命周期

## Delivered

- **命令只转交**：选角命令 `GameSelectCharacterCommandHandler` 构造依赖只剩进入编排方 `SessionEntryCoordinator`（原 47 项），`HandleAsync` 一行转交。
- **编排方按固定阶段执行**：认证与频道 → 准入槽位 → 预检只读单元（含频道准入拒绝）→ 旧会话离开（spec-001 编排）→ 复核连接并选中 → 发布前一笔事务（`PrepareSelectedCharacterEntry`）→ 编排方发布 → 发布后各槽位 → 收尾。机制位于 `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/Entry/`。
- **槽位表**：唯一的 `SessionEntrySlots.Ordered`，共 48 个槽位，决定执行顺序与本人帧顺序；槽位声明阶段、边界（写／只交步骤／无事务）、保护参与者与是否容忍失败。发布前的帧在事务提交后按槽位重放；无事务参与者的帧（含他人帧）在完成时登记；写槽位的帧在提交后登记。
- **40 个进入参与者**：各在所属协议切片登记（`AddSessionEntryParticipant<T>()`），调用 Application 领域服务。
  - 准备服务只剩预检与只读快照读取。其中的功能写入拆为快照前参与者，必要时在 Application 新增领域服务，Protocol 不注入仓储。
  - 入场帧工厂只产出 5 段本体帧；按功能组装的帧（公会职级、转职、决斗记录与队伍、NPC 好感、好友与黑名单、公会属性 Buff）由功能参与者在进入批槽位交出。
  - 两张归属清单与改动闭包示例见 `tasks/TASK-07.md`「归属清单一／二」。
- **补票并入**：每个 `OnlineTicketRefillRegistration` 成为「只交步骤」槽位上的一笔写步骤，单元名、顺序、保护、`false` 不中止、异常中止、06:00 发布后补检与持久领取去重都保持现状。
- **D9 失败语义**：
  - 选中之后任何失败只关闭本连接（与被顶替连接）并重抛，残局由断线触发的会话离开处理；
  - `CompensateAsync`、`SelectCharacterPhaseFailure` 与失败计划投递已删除；
  - 业务拒绝与容忍失败保持现状：频道准入回两帧不关；过期物品回拒绝帧对后关闭；公会出勤与贡献容忍自身失败。
- **守护**：
  - 进入参与者、步骤与本体实现不得持有工作单元、事务作用域／访问器、`IParticipantTransactionFence`、发件箱、投影、出站排序，配反例与非空扫描；
  - 槽位只定义一处；编排方 15 项构造依赖锁定为封闭表；
  - 命令处理器守护删除补票集合、入场本体、尾帧开关、彩票开关的豁免并列入拒绝用例，为编排方加具名豁免；
  - 参与者执行期间不能开事务，由 `IParticipantTransactionFence` 运行期拦截。
- **表征与证据**：
  - 整条命令表征 `SessionEntryCharacterizationTests`（11 例）；
  - 线级 golden `SessionEntryWireCharacterizationTests`（`j-session-entry`）；
  - 半进入善后与失败终态 `SessionEntryDepartureEndStateTests`（8 例）；
  - 两次完整进入整库一致 `SessionEntryRerunWireTests`。

  这些测试在 Spec baseline 代码上通过，迁移区间测试体零改动。

### 测试改动（三类处理）

逐条记录在各 Task 的 Result 中，本节只列分类与位置：

- **第 1 类**（测试体未改）：上列表征、终态、重跑测试与 `SelectionLifecycleWholeCommandTests`，迁移区间 diff 为空，经 `git diff 501212f9c..HEAD`、`git diff 41d00da07..HEAD` 核对；`SelectCharacterTicketRefillTests` 的成功用例与 `SessionDepartureEntryFailureTests` 也未改。
- **第 2 类**（等价改指）：
  - TASK-04：只读白名单、`Bus.State` 观测、`SelectionStageBehaviorDriver`、守护；
  - TASK-05：工厂调用改为 `EntryBatchComposition`、准备服务驱动、`SelectionUnits` 单元名合并、账本中补货登记时刻前移（成功路径，属 RQ-003 登记时刻）；
  - TASK-06：编排方构造；
  - TASK-07：替身删除、日志级别断言。
- **重钉新边界**（不是等价改指）：`GuildAttendanceDeliveryTests` → `GuildAttendanceEntryParticipantTests`，面板改为在出勤写事务内读取，见 TASK-04 快速评审「更正记录」。
- **第 3 类**（只按 D9 改断言）：TASK-05 的 `StaticRegistrationFailure_*`；TASK-06 表中 12 项（`SelectCharacterLifecycleTests` 9 项、补票失败用例、`ReplacedSessionDepartureTests` 2 例、`Real_prepare_failure…`）。
- **新增 D9 与定向测试**：
  - `SessionEntryFailureTests`、`PrePublicationStageTests`；
  - `EntryBatchSegmentationTests`：外壳插入规则与槽位拼接等价；拆段前后工厂输出一致由 diff 核查与 golden 共同保证；
  - `Writes_before_the_snapshot_run_in_order…`；
  - `EntryPlacementTests.The_resolved_skill_group_is_the_channels_own`；
  - 编排方与结构测试。

### 行为变更

有意行为变更只有 D9（根 SC-9「进入失败语义」），逐项如下：

| # | 变更 | 条目 | 测试 |
|---|---|---|---|
| 1 | 选中之后任何阶段失败（含过期物品拒绝、发布本身），命令内不再离开、不再释放；会话保持半进入状态直到断线 | RQ-009(a) | `SessionEntryFailureTests` 发布前／发布后两例；TASK-06 第 3 类各项；TASK-07 发布失败用例 |
| 2 | 同伴的离场通知改由断线作业登记，排在本连接关闭之后 | RQ-009(a) | `A_selection_failing_after_publication_leaves_the_peers_cleanup_notice_to_the_disconnect` |
| 3 | 失败连接不再收到离开的本人必达帧（断线离开 `notifyOwner: false`）；现有唯一的本人必达帧是专家商店关闭，入场途中不可能出现，线上不可见 | RQ-009(a) | 同上 |
| 4 | 发布前全部功能写入合为一笔事务：任一失败连带回滚过期物品清理、人偶、婚房、准备写入、出生点与补货 | RQ-009(b) | `PrePublicationStageTests.A_failed_refill_*` 两例 |
| 5 | 补货失败时不再先交付进入批 | RQ-009(c) | 同上 |
| 6 | 选中单元在选中后失败，不再在命令内离开与释放新会话 | RQ-009(d) | `A_failed_selecting_unit_leaves_its_session_selected_until_its_connection_is_gone`；`ReplacedSessionDepartureTests` |
| 7 | 连带差异：批帧登记本身失败（基础设施故障）时，补货已提交、不再撤回（原先批帧登记失败会阻止补货执行） | 不在 RQ-009 候选内，随 #4／#5 产生 | `StaticRegistrationFailure_FailsTheSelectionAfterTheRefillCommitted` |

线级录制比对：失败场景 `b-select-*` 四个帧记录在完成代码上与基线逐字节一致（`tasks/TASK-06.md`「线级录制比对」）。原因是该场景中请求者没有同伴受众，也不拥有商店。

**非 D9、客户端不可观察的执行边界变化**（帧、受众、先后不变，由表征与 golden 把关）：

- 好友与最近队友观察者、公会上线名册、物品使用快照、公会地下城进度，由只读单元改为事务外读取；
- 关系与决斗记录读取移入发布前事务；
- 遗迹选择读取移入遗迹奖励写事务；
- 出勤面板读取移入出勤写事务；
- 决斗队伍在发布后参与者内重读一次；
- 公会地下城读取挪到成长胶囊之后；
- 当前性检查改由编排方在每个有工作的槽位之前、每笔写单元提交之后统一做；
- 日志类别由命令改为编排方或参与者；容忍失败时编排方日志降为 Debug，参与者原文 Warning 保留；提交回滚只由编排方记 Warning；
- 技能组播种取 `channel.CharacterSkillGroup`，与放置解析恒等，有不变量测试固定。Task 文本原写「由放置策略解析」，此处有出入。

## Verification

- 完成验证：`verification/completion-evidence.md`。
- 基线记录：`verification/baseline.md`、`verification/baseline-failures.txt`。
- 完整结果评审：`reviews/change-review.md`（approved，含补救记录）。
- 各单元的 Result 与快速评审：`tasks/TASK-01.md`～`TASK-07.md`。
- 重跑安全依据表（RQ-006／AC-006，覆盖现状 §1.2 每一步、§1.4 每项写入与固定步骤内存写）：`tasks/TASK-07.md`「依据表」。

## Repository Result

- **Changed paths**：
  - `Server/src`：
    - Protocol `Game/SelectCharacter/`（命令、`Entry/` 机制、本体与工厂）；
    - 各功能协议切片的进入参与者及注册；新切片 `Game/OnlineTicketRefill/`、`Game/EntryInventory/`；
    - Application：`Characters` 中准备服务拆分与 4 个新领域服务；`Transactions/IParticipantTransactionFence`；`Pvp/PvpSkillInitializer` 写读拆分；
    - Abstractions：准备服务接口与技能组读取接口；
  - `Server/tests`：新增表征、终态、失败、编排方与结构测试，以及各类测试改动；
  - `Document/tasks/guild-service-boundaries/result.md`：只修正指向已删文件的链接；
  - 本 attempt 目录。
- Spec baseline: `38c1810e836e64919dc074843999d53e6fe4507a`
- Rollback: not applicable
- Parent rollback required: no

## Successor Guidance

### 交给根控制器的注意事项（根 SC-12）

- **需 A21 实机确认（D9 可见窗口）**：从失败作业结束到断线作业执行之间，未完成的会话对其他作业可见，原补偿在同一作业内完成，没有这个窗口。具体有三种情况：
  - 发布后失败的会话仍在世、在城镇区域，同伴可对它发起组队、交易等交互；
  - 同一连接上在选角请求之后已发出、已排队的请求，可能在断线前作用于该会话；
  - 定时作业可能作用于该会话；补票靠持久领取去重，其余需留意。

  阶段 6 的幽灵发现可作兜底参考。
- **生物运行态**：断线清除只核实到调用层（harness 中生物运行态为替身），真实清除需实机或真实服务确认。
- **重跑依据只凭代码阅读的条目**：婚房初始化、公会每日贡献、副本持久效果恢复、决斗技能组播种、宠物复活的复活分支，以及热键激活、决斗大厅就绪、代表切换消费三项内存写。整库重跑测试的新角色场景没有走到这些写入分支。
- **相对 Spec 定义的已知偏离**：无事务槽位的上下文向参与者直通发件箱与投影（`PvpLobby`、`TownPresence` 在用）。参与者能借此向任意连接登记帧，而结构守护只检查构造参数与字段，看不到这条通道。目前只在无事务槽位可用、参与者返回即失效，建议阶段 7 收窄。

### 交给阶段 7（根 SC-10）

- **现行文档中已失效的语句**：清单见 `tasks/TASK-07.md`「Remaining」，涉及 `ProtocolCommands.md`（含「选角只许补票注册」）、`DailyRefillSettings.md`、`ArchitectureBaseline.md`、`GameplayExecution.md`、`EventsAndNotifications.md`、`CurrentCharacterFacts.md`、`SelectedSessionCurrentView.md`、`Architecture.md`。
- **文档与 D10 的冲突**：`Document/GameplayExecution.md:65`「不能把选角、补偿或逐成员结算合成一笔事务」与 D10「发布前一笔事务」字面冲突，D10 是用户决定，以 D10 为准，需改写。
- **基线组件**：新增「会话进入生命周期」组件（编排方、槽位表、参与者契约、上下文），并记录命令处理器守护的新豁免与拒绝项。
- **栅栏相关**：
  - 报错文本仍提到「离开」，需中性化；
  - 容忍槽位会吞掉栅栏违规与上下文越界异常，需改用专用异常类型，并在容忍路径排除。
- **可选清理**：
  - 本体每个批次段重复组装整批（一次进入 5 次）；
  - `LoadOrInitializeAsync` 只剩测试在用；
  - 四个新领域接口同处一个文件；
  - 个别参与者的切片位置（SAO 参与者在 `Game/` 根目录）。

### 测试稳定性

带 PVF 全量中，下列时序不稳定用例偶发失败，单独复跑通过，与本 Spec 无关：

- `LauncherHttpHostStartupTests.HttpWithoutGame_…`
- `PvpDuelWireTests.Ordinary_duel…`
- `PvpDuelWireTests.A_whole_battle…`
- `OutboundRealSocketTests.A_slow_reader…`
