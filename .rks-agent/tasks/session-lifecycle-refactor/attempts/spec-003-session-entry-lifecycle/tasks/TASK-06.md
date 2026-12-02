# TASK-06 — 固定步骤迁入编排方并施行 D9

## Task Unit Contract

- Revision: 1
- Outcome and references: 编排方承担全部固定步骤，选角命令只把请求交给编排方。失败按 D9 处理：
  - 删除命令内补偿 `CompensateAsync`、`SelectCharacterPhaseFailure` 与失败计划投递；
  - 发布前或发布后失败时，编排方关闭本连接与被顶替连接后重抛，残局由断线触发的会话离开处理；
  - 业务拒绝与容忍失败保持现状。

  代表切换消费成为准入槽位参与者。覆盖 Spec RQ-007、RQ-009(a)(d)；Plan T-006。
- Owned boundary:
  - Protocol：编排方、选角命令、`SelectedCharacterStages.cs`（删除失败类型与不再使用的记录类型）、PvP 切片的代表切换参与者；
  - 第 3 类测试：按 D9 更新，逐条记录原断言、新断言与 D9 条目；
  - 第 2 类测试：等价改指；
  - 新增 D9 测试。
- Required checks: 与 TASK-04 相同，另外：
  - TASK-02 终态测试不改测试体、仍通过，用以证明断线离开足以善后；
  - 线级录制：用 TASK-01 的录制命令在本单元完成代码上重录 `b-select-*` 到 `.local-evidence/spec003-wire-after/`，与 `.local-evidence/spec003-wire-baseline/run1` 逐帧比对，差异逐条归入 D9 条目；
  - `git grep -n "CompensateAsync\|SelectCharacterPhaseFailure" -- Server` 无命中。
- Dependencies: TASK-05
- Result review: required — 本单元有意改变失败行为，且改变的是在线状态善后的责任方。

## Detailed Plan

### 编排方入口

`EnterAsync(execution, dispatch, request, ct)`，依次执行：

1. 认证与频道解析；
2. 准入槽位：代表切换参与者，决定是否 `SkipRosterRefresh`，判定条件与现状相同；
3. 预检只读单元：连接代次、`PreflightAsync`、协议身份；频道准入拒绝在此抛出；
4. 旧会话离开：沿用现状 `DepartPreviousSessionAsync` 的关闭目标与释放规则，改为编排方内部控制流，不再用异常类型携带关闭目标；
5. 选中单元：连接变化时只关闭被顶替连接；选中后单元失败时关闭被顶替连接与本连接，不再在命令内离开与释放新会话；
6. 发布前；
7. 发布；
8. 发布后；
9. 收尾：被顶替连接在成功时也关闭（现状如此），记录失败日志，最后重抛。

### 失败分支

- **频道准入拒绝**：登记两帧拒绝，不关闭连接，重抛（现状）。
- **过期物品拒绝**：登记拒绝帧对，关闭本连接，重抛。不再补偿。
- **其余失败**：
  - 选中之后失败：关闭本连接；
  - 选中之前失败：沿用现状的关闭目标；
  - 两种情况都重抛，失败前已登记的帧照常交付。

### D9 差异测试（新增）

- 发布后失败（任务同步抛错）：命令内不执行离开；失败连接收不到离开的本人必达帧；在模拟断线之前，同伴收不到离场帧；断线后同伴收到离场帧。
- 选中单元失败：命令内不释放新会话，断线后被释放。
- TASK-05 已加入的补货失败用例，在 D9 下仍成立（无进入批、无持久写入）。

### 第 3 类测试（预计）

以下测试只按 D9 差异改断言：

- `SelectCharacterLifecycleTests` 中名含 Compensate 的用例、`FullPreparationFailure…`、`PvpDirectFailure…`、`A_selection_compensated_after_publication…`、`DisplacedCleanupFailure…`、两条过期物品拒绝用例；
- `SelectionLifecycleProtocolCommandFlowTests.Real_prepare_failure_compensates…`；
- `SessionDepartureEntryFailureTests` 中依赖补偿的部分。

`SelectCharacterCompensationCharacterizationTests` 在基线上即失败，不改测试体，以录制比对说明差异。

## Result

- Outcome: done

### Changed

**编排方**（`Entry/SessionEntryCoordinator.cs`）

- 新入口 `EnterAsync(execution, dispatch, request, ct)`，依次执行：
  1. 认证与频道解析；
  2. 准入槽位（`RunAdmissionAsync`）；
  3. 预检只读单元 `PreflightSelectedCharacterSession`：连接代次、`PreflightAsync`、协议身份；
  4. 旧会话离开 `DepartPreviousAsync`；
  5. 选中单元 `PrepareSelectedCharacterSession`；
  6. 发布前 `RunPrePublicationAsync`（快照读取为 `preparation.ReadSnapshotAsync`）；
  7. 发布 `PublishAsync`：`EnterWorld`、`Publish`、城镇与决斗发布计划；
  8. 发布后 `RunPostPublicationAsync`；
  9. 收尾：失败日志、关闭、重抛。
- 关闭目标改为编排方内部的 `Closes`，由知道关闭的固定步骤当场登记，不再用异常类型携带：
  - 被顶替连接：预检后一旦发现，无论成败都关闭（现状）；
  - 本连接：旧会话离开失败时、选中单元已造出会话后失败时、选中之后任何失败时关闭；
  - 顺序：先被顶替连接，后本连接（与原 `pendingCloses` 插入顺序相同）。
- 旧会话离开的释放规则原样保留：跨连接在 `finally` 中释放；同连接失败时释放。
- 失败日志原文保留，日志类别由 `GameSelectCharacterCommandHandler` 变为 `SessionEntryCoordinator`。
- 频道准入拒绝帧改用 `SessionEntryRefusal(...).Frames` 生成，与原两帧相同。
- 构造依赖新增 7 项固定步骤机制：`IChannelEntryDomainService`、`ICommandSessionDeparture`、`ICommandConnectionClosures`、`ISelectCharacterPreparationDomainService`、`ISelectCharacterSessionEntryDomainService`、`ISessionEntryBody`、`SelectCharacterDeliveryOptions`。现共 15 项。
- 阶段方法 `RunAdmissionAsync`、`RunPrePublicationAsync`、`RunPostPublicationAsync` 的签名未改，编排方测试仍直接驱动它们。

**选角命令**（`GameSelectCharacterCommand.cs`）

- 构造依赖只剩 `SessionEntryCoordinator`。
- `HandleAsync` 一行转交 `EnterAsync` 后返回 `true`。
- 删除 `PrepareSessionAsync`、`PreflightSessionAsync`、`DepartPreviousSessionAsync`、`SelectSessionAsync`、`PublishAsync`、`CompensateAsync`。

**`SelectedCharacterStages.cs`**：删除 `SelectCharacterPhaseFailure`，以及本单元起不再使用的 `PreparedSelectedCharacterSession`。其余三个只剩测试在用的记录类型留给 TASK-07。

**代表切换参与者**：新增 `Game/PvpTotalMatchTeam/RepresentativeSwitchEntryParticipant.cs`。

- 槽位 `RosterRefreshVeto`，在 `PvpTotalMatchTeamRegistration` 登记。
- 判定与原命令逐字相同：`Consume(...) && channel.IsPvp && sessions.Find(account) is null` 时调用 `SkipRosterRefresh()`。
- `Consume` 每次选角都执行（短路顺序不变）。

### Why

- **D9 施行点只有一处**：`catch (Exception)` 中 `if (entry.IsSelected) closes.Own()`。选中单元在造出会话后失败时，由 `catch when (made is not null)` 登记关闭本连接。两处都不离开、不释放。业务拒绝帧仍在关闭之前登记。
- **不改变的失败目标**：
  - 认证、频道、准入失败：直接抛出，不关闭；
  - 频道准入拒绝：登记两帧，不关闭；
  - 连接在造出会话前变化：只关闭被顶替连接；
  - 旧会话离开失败：关闭被顶替连接与本连接，并按原规则释放旧会话。

  `DisplacedCleanupFailure_*` 与 `SessionDepartureEntryFailureTests` 的 4 个用例未改且通过，即为这一点的证据。
- **断线离开足以善后**：TASK-02 的 8 个终态用例测试体未改，全部通过。
- **变异检查**：在编排方的两处 D9 施行点临时加回「离开（`notifyOwner: true`）＋精确释放」。
  - 结果：新增 3 个 D9 用例、全部第 3 类改动用例，共 18 个失败；TASK-02 的 8 个终态用例仍通过（终态与清理责任方无关，符合设计）。
  - 已还原，`git grep` 确认无残留。

### D9 差异清单（实际出现）

| # | 差异 | 条目 | 证据 |
|---|---|---|---|
| 1 | 选中之后任何阶段失败（发布前、发布、发布后、过期物品拒绝），命令内不再离开、不再释放。<br>- 发布前失败：会话保持「已选中、未在世」，直到断线；<br>- 发布后失败：会话保持「在世、在城镇区域」，直到断线。 | RQ-009(a) | `SessionEntryFailureTests.A_selection_failing_after_publication_departs_nothing_until_its_connection_is_gone`、`…before_publication_releases_nothing_until_its_connection_is_gone`；第 3 类各条 |
| 2 | 同伴的离场通知不再由选角作业登记（原在关闭之前），改由断线作业登记，位置在本连接关闭之后。 | RQ-009(a) | `SelectCharacterLifecycleTests.A_selection_failing_after_publication_leaves_the_peers_cleanup_notice_to_the_disconnect`（真实断线观察者：离开只调用一次，`notifyOwner: false`；同伴通知在关闭之后、且已交付）；`SessionEntryFailureTests` 第 1 例（断线前同伴无离场帧，断线后恰收到一次） |
| 3 | 失败连接不再收到离开的本人必达帧。断线离开用 `notifyOwner: false`，原补偿用 `true`。<br>现有本人必达帧只有「专家商店关闭」，而入场途中的会话不可能拥有商店，所以线上不可见。 | RQ-009(a) | 上一行的 `notifyOwner` 断言；`SessionEntryFailureTests` 断言关闭之后不再给该连接登记任何帧 |
| 4 | 选中单元在选中后失败：命令内不离开、不释放新会话，只关闭（被顶替连接与）本连接；断线后释放。 | RQ-009(d) | `SessionEntryFailureTests.A_failed_selecting_unit_leaves_its_session_selected_until_its_connection_is_gone`；`ReplacedSessionDepartureTests` 两例 |
| 5 | TASK-05 的 D9-b/c 与连带差异在本单元下仍成立：补货失败回滚全部发布前写入、无进入批；批帧登记失败时补货已提交。 | RQ-009(b)(c) | `PrePublicationStageTests.A_failed_refill_*` 两例与 `StaticRegistrationFailure_*` 原样通过（后者只按差异 1 改了断言） |

**注意事项（交 spec-result / 根 SC-12）**

- 在失败作业结束到断线作业执行之间，未完成的会话对其它作业可见：发布后失败时在世，发布前失败时已选中。原补偿在同一作业内完成，其它作业看不到这一窗口。
  - 该窗口内，发给它的帧会因连接已请求关闭而无法送达；
  - 另一连接的选角会把它当作被顶替会话处理。
  - 需在实机验收时留意。
- `StaticRegistrationFailure_*` 的重试发生在同一连接上，此时上一次的残留会话尚未被断线清理，所以被当作同连接切换先离开（账本中出现 `cleanup`）。生产中连接已关闭，不会在同一连接上重试。

### 线级录制比对

- 命令：`DFO_CHARACTERIZATION_RECORD=1 DFO_CHARACTERIZATION_RECORD_DIR=$PWD/.local-evidence/spec003-wire-after PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --no-build --filter "FullyQualifiedName~SelectCharacterCompensationCharacterizationTests"`。另录一次到 `spec003-wire-after/run2/`。
- 结果：`b-select-cleanup-failure.{peer,requester}.hex` 与 `b-select-quest-failure.{peer,requester}.hex` 共四个文件，两次重录都与 `spec003-wire-baseline/run1` 逐字节一致（`cmp`）。**无线级差异。**
- 线级看不到 D9 差异 1～3 的原因：
  - 该场景中请求者总落在不共享在场的城镇入口，没有同伴受众，原补偿本来就不给任何人登记离场帧；
  - 请求者不拥有专家商店，原补偿也没有本人必达帧；
  - 关闭时机与已登记帧的交付不变。
- 差异 1～4 由上表中的 harness 与发送端级测试证明。

### 测试改动清单

**第 2 类（等价改指／只改构造）**

1. `SessionEntryStructureTests.The_sweep_finds_every_production_participant…`：预期清单加入 `RepresentativeSwitchEntryParticipant → RosterRefreshVeto`。理由：代表切换由命令内代调改为参与者，扫描与登记断言不变。
2. `SessionEntryStructureTests.The_coordinator_depends_on_no_feature`：构造参数清单从 8 项扩为 15 项，新增的 7 项都是固定步骤的机制，见 Changed。最终清单由 TASK-07 锁定。
3. 编排方显式构造 4 处：`GuildAttendanceEntryParticipantTests`、`PrePublicationStageTests.Coordinator`、`SessionEntryCoordinatorTests.World.Coordinator`、`tests/Support/EntryPreparationDriver`。新增参数一律传 `TestRequired.Absent<…>()` 加 `SelectCharacterDeliveryOptions.Everything`。这些测试只驱动阶段方法、不调用 `EnterAsync`，用 Absent 替身能保证新依赖确实未被触及；断言未改。
4. `SelectionStageBehaviorDriver`：
   - `PrepareSelectedCharacterSessionStageHandler`、`PublishSelectedCharacterSessionStageHandler`、`CompensateSelectedCharacterSessionStageHandler` 改为只承载依赖（与 TASK-04／05 同法）；
   - 删除 `ProductionSelectionStages.Select`、`InlineUnits`、`UnusedOutbox`；
   - `PrepareSelectedCharacterSessionStage` 的类型参数从 `PreparedSelectedCharacterSession` 改为 `SelectedSessionIdentity`。

   理由：`git grep` 确认没有测试调用这些 `HandleAsync`；生命周期夹具只经 `Field<T>` 读取其依赖。
5. `SessionDepartureHarness*.cs` 与 `ProtocolAlgorithmFixture` **未改**：命令只取编排方后，夹具自动用全部供给值构建编排方（含新参与者）。

**第 3 类（只按 D9 改断言）**

| 测试（原名 → 新名） | 原断言 | 新断言 | 条目 |
|---|---|---|---|
| `RequiredOwnerFailure_CompensatesExactAttemptAndClosesOnlyItsConnection` → `…_LeavesTheAttemptToTheDisconnectAndClosesOnlyItsConnection` | 账本末尾 `…"x11","cleanup","close"`；`Find` 为 null；`CurrentCharacterId` 为 null | 账本末尾 `…"x11","close"`；会话仍在世；`CurrentCharacterId` 等于该会话的角色；`Cleanup.Calls` 为空；关闭目标不变 | (a) |
| `An_entry_message_that_cannot_be_registered_compensates_and_closes_the_requester` → `…_closes_the_requester_without_compensation` | 账本含 `cleanup`；`Find` 为 null | 账本不含 `cleanup`；`Find` 非 null；关闭及「已登记帧先于关闭」断言不变 | (a) |
| `A_selection_compensated_after_publication_registers_the_peers_cleanup_notice_before_the_close` → `A_selection_failing_after_publication_leaves_the_peers_cleanup_notice_to_the_disconnect` | 账本含 `cleanup`；同伴通知已登记；关闭在通知之后；通知已交付；同伴未关闭 | 选角后：账本无 `cleanup`，无同伴通知，本连接已请求并完成关闭。再驱动真实断线观察者：离开只调用一次（`notifyOwner: false`），同伴通知已登记，位于关闭之后，已交付，同伴未关闭 | (a) |
| `StaticRegistrationFailure_FailsTheSelectionAfterTheRefillCommitted` | 账本 `[…,"static","cleanup","close"]`；`Find` 为 null | 账本 `[…,"static","close"]`；`Find` 非 null；`Claims` 1→2 的重试断言不变 | (a) |
| `ExpiredItemCleanupRefusal_RejectsBeforeCharacterSnapshotAndCompensates` → `…AndCloses` | 账本 `["prepare","x08","cleanup","close"]`；`Find` 为 null | 账本 `["prepare","x08","close"]`；会话已选中、未在世 | (a) |
| `ExpiredItemCleanupException_RejectsBeforeCharacterSnapshotAndCompensates` → `…AndCloses` | 同上 | 同上；`InnerException` 为 `IOException` 不变 | (a) |
| `MissingRequiredPrePublicationState_EmitsNoAcceptedOutput`（2 例） | 账本 `["prepare","position","cleanup","close"]` | 账本 `["prepare","position","close"]` | (a) |
| `FullPreparationFailure_AfterRegistrationCompensatesExactSessionAndCloses` → `…AfterRegistrationClosesWithoutCompensating` | 账本 `["prepare","cleanup","close"]`；`Find` 为 null | 账本 `["prepare","close"]`；`Find` 非 null | (a) |
| `PvpDirectFailure_DoesNotMarkReadyAndRollsBackPublishedAttempt` → `…AndLeavesThePublishedAttemptToTheDisconnect` | 账本末尾 `"pvp","cleanup","close"`；`Find` 为 null；`CurrentCharacterId` 为 null | 账本末尾 `"pvp","close"`；会话在世；`CurrentCharacterId` 等于该会话的角色；未就绪断言不变 | (a) |
| `SelectCharacterTicketRefillTests.Refill_failure_or_cancellation_stops_later_refills_and_preserves_selection_cleanup`（2 例）→ `…_and_leaves_the_session_to_the_disconnect` | `Find` 为 null；`ticket:first` 在 `cleanup` 之前 | 会话在世；账本不含 `cleanup`；`ticket:first` 在 `close` 之前；其余不变 | (a) |
| `ReplacedSessionDepartureTests` 两例（名称未改） | 新会话已释放（`Find`、`FindByCharacter` 为 null） | 新会话仍选中、未在世；断线（`DisconnectAsync`）后 `Find`、`FindByCharacter` 为 null。旧会话离开、位置提交、同伴通知与关闭断言不变 | (d) |
| `SelectionLifecycleProtocolCommandFlowTests.Real_prepare_failure_compensates_the_new_selection_without_restoring_a_dead_session` → `Real_prepare_failure_closes_the_new_selection_for_the_disconnect_without_restoring_a_dead_session` | `Find` 为 null | 会话已选中、未在世。随后经 DI 中真实的 `OnlineUserConnectionObserver` 断线，`Find` 为 null，金币仍为 100000。原因链、金币、关闭断言不变 | (a) |

预计会受影响、实际未改：

- `DisplacedCleanupFailure_RemovesNewAttemptAndClosesCurrentConnection`：属旧会话离开失败，目标不变；
- `SessionDepartureEntryFailureTests` 全部 4 例；
- `SelectCharacterCompensationCharacterizationTests`：测试体不改；基线即失败，本单元仍失败且失败身份在基线清单内；录制比对见上。

**新增（D9 差异测试）**：`Server/tests/Dfo.Server.Application.Tests/Sessions/SessionEntryFailureTests.cs`，`Category=Unit`，3 例。

- 发布后失败（任务同步）：
  - 命令内不离开；
  - 会话在世，同区同伴见过到达；
  - 断线前同伴没有离场帧，断线后恰好收到一次；
  - 失败连接在关闭之后没有任何登记。
- 发布前失败（补货）：会话已选中、未在世，补货已回滚；断线后释放；同伴始终无离场帧。
- 选中单元在选中后失败：会话仍选中、未在世，本连接已请求关闭；断线后释放。

### Checks

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release`（含一次 `--no-incremental`） | 0 警告，0 错误 |
| `Category=Unit` | 全绿：Application 1514（TASK-05 1511 + 新增 3）、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| 未标 Unit 的 `SelectCharacterLifecycleTests`、`SelectionLifecycleProtocolCommandFlowTests` | 41/41 通过 |
| 受保护文件 `git diff HEAD` | 为空：`SessionEntryCharacterizationTests.cs`、`SessionEntryWireCharacterizationTests.cs`、`SessionEntryDepartureEndStateTests.cs`、`SessionEntryRerunWireTests.cs`、`SelectionLifecycleWholeCommandTests.cs`，`SessionDepartureHarness*.cs` 也未改 |
| TASK-01 表征与 TASK-02 终态 | Unit 中全部通过；带 PVF 的 `SessionEntryWireCharacterizationTests`（golden）、`SessionEntryRerunWireTests`、`SelectionLifecycleWholeCommandTests` 4/4 通过 |
| 带 PVF 全量（Application、Protocol、Networking） | 失败 25+27+16，去重后 48 个身份，**全部在 `baseline-failures.txt` 内，新增 0**。输出在 `.local-evidence/spec003-task06/` |
| 三项非 Unit 守护 | `GameplayWriteEntryTableTests`（8 个成员）与 `ItemLifetimeSourceTests`（`CeraShopRuleService.cs:123`）明细与基线相同。`GameplayStateCensusTests` 为基线 14 个加 TASK-03／04 已知的 3 个；本单元新增的 `RepresentativeSwitchEntryParticipant` 未被列出 |
| `git grep -n "CompensateAsync\|SelectCharacterPhaseFailure" -- Server` | 无命中 |
| `python3 -B Tool/ProjectReferences/check.py` | 通过（13 个生产项目，32 条直接引用） |
| 线级重录比对 | 见上，四个文件两次均逐字节一致 |
| 换行符 | `git diff --stat` 与 `--ignore-space-at-eol --stat` 一致（`SelectCharacterTicketRefillTests.cs` 已恢复 CRLF） |

### Remaining（交 TASK-07）

- 守护豁免：
  - `ISessionEntryBody`、`SelectCharacterDeliveryOptions` 已无命令处理器注入，可按计划移出豁免并列入拒绝用例；
  - `LotteryCounterExperimentOptions` 同理待核；
  - 编排方豁免的理由需补「执行选角固定步骤」。
- 结构测试锁定最终机制清单，并加「不得出现具体功能类型」的反射检查。
- 阶段方法 `RunPrePublicationAsync`／`RunPostPublicationAsync` 仍接收 `readSnapshot`／`body` 参数，而编排方已持有这两项；是否收紧由 TASK-07 决定（编排方测试依赖这两个接缝）。
- `SelectedCharacterStages.cs` 中只剩测试在用的 `SelectedCharacterPvpPublication`、`SynchronizedSelectedCharacterQuests`、`RevivedSelectedCharacterPet`；`SelectionStageBehaviorDriver` 的承载式阶段处理器与只为旧阶段存在的映射。
- `GameplayStateCensusTests` 的 3 个额外持有者（既有遗留）。
- 文档：`Document/GameplayExecution.md` 等仍描述补偿，需按 D9 更新；与 D10 的字面冲突留阶段 7。
- 未提交：所有改动均未提交。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。
  - 评审者逐项对照旧命令，确认固定步骤的语义保持不变：认证、频道、代表切换短路顺序、预检、旧会话离开的关闭与释放、选中单元、关闭顺序、拒绝帧、重抛形态。
  - 确认 D9 只在选中之后生效，覆盖发布前、发布本身、发布后、过期物品拒绝与取消，未发现遗漏路径。
  - 评审者复跑构建、Unit 与 4 组相关测试（46/46），全部通过。
- 主控决定：
  - 接受「失败到断线之间的可见窗口」，这是 D9 固有的取舍，记入 spec-result 注意事项；
  - 阶段方法保留 `readSnapshot`／`body` 接缝参数，供编排方测试使用。
- 交 spec-result 的注意事项：
  - 可见窗口内，同一连接上已排队、在选角之后发出的请求，可能在断线作业之前作用于半进入会话；原补偿在同一作业内释放会话，这些请求会失败。需实机留意，阶段 6 的幽灵发现可作兜底参考；
  - 日志类别由命令改为编排方，属非 D9 的可观测细节；
  - 「发布」固定步骤本身失败没有专门的注入用例，它与其他选中后失败走同一 `entry.IsSelected` 分支。
