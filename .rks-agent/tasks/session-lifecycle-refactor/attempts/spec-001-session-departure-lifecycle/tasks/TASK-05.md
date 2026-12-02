# TASK-05 — 全部入口切换到离开编排并删除旧清理

## Task Unit Contract

- Revision: 1
- Outcome and references: 断线观察者、回选（含改名卡回选）、选角（旧会话离开、选中失败后新会话离开、后续阶段补偿）全部改调 `ICommandSessionDeparture`；删除旧清理单体与其全部旁支（见下）；移植或删除旧测试；补齐入口级失败处理与重复离开测试。覆盖 RQ-002、RQ-005（入口部分）、RQ-007、RQ-010（旧清理部分）／AC-002、AC-005、AC-007、AC-010 的旧清理部分；Plan T-005。
- Owned boundary: 三个入口文件及其注册；`SelectCharacterLifecycleServices.cs` 中的旧清理、`ISelectCharacterLifecycleServices.cs` 中的旧接口、`CommandSelectedSessionCleanup.cs`、`ICommandSelectedSessionCleanup.cs`、`SessionEntryModels.cs` 中的旧计划类型、`CleanupNotificationStages.cs`、`SupplementalSynchronizationMessages.cs` 中的旧交付入口、只为旧计划存在的辅助（`ConversationDepartureNotices`、`FriendDepartureNotices` 等）、`SelectedCharacterStages.cs` 中只为旧清理存在的成员、DI 注册、`CommandHandlerArchitectureTests` 中旧能力的豁免；`Server/tests/` 下受影响的测试与支撑（含 TASK-04 的差分测试，旧路径删除后一并删除）。不做四类占用（T-006），不删塔／决斗／副本 sink 接口（T-007 判断）。
- Required checks: Release 构建零警告；`SessionDepartureCharacterizationTests`（只改 harness 的 `ComposeDeparture` 与入口构造，测试体不改）、`ReplacedSessionDepartureTests` 通过；`Category=Unit` 全绿；三项非 Unit 守护失败身份不多于基线；`python -B Tool/ProjectReferences/check.py`；`git grep` 证明 AC-002 与 AC-010 所列旧类型与分支无引用。
- Dependencies: TASK-04
- Result review: required — 切换与删除是本 Spec 风险最集中的一步；测试移植时若弱化断言，回归会被掩盖，而全绿本身无法暴露弱化。

## Detailed Plan

1. **入口**
   - 断线：`OnlineUserConnectionObserver` 注入 `ICommandSessionDeparture`，不再注入旧清理与 `ICleanupNotificationDelivery`。离开失败的对外处理与今天一致：请求已由命令层标为失败；投递失败或非离开失败的异常经 `RecordDisconnectedDeliveryFailure` 记录；随后照常释放在线连接。以 `OnlineUserServiceTests` 现有用例确定精确口径。
   - 回选：`CompleteAsync` 改调 `DepartAsync(notifyOwner: false)`；失败经 `CloseFailedReturnAsync` 关闭（不再有计划可投递）。
   - 选角：TASK-03 的三处离开调用与 `CompensateAsync` 改调 `DepartAsync`（通知由编排方交付，删除 `DeliverCleanupAsync`）；构造参数中只为旧交付存在的依赖删除。`CompensateAsync` 与 `SelectCharacterPhaseFailure` 保留（阶段 3）。
2. **删除**：`SelectedSessionCleanupService`、`ISelectedSessionCleanupDomainService`、`SelectedSessionCleanupFailure`、`CommandSelectedSessionCleanup`、`ICommandSelectedSessionCleanup`、`SelectedSessionCleanupNotificationPlan` 及只为它存在的记录类型、`CleanupNotificationStages`、`ICleanupNotificationDelivery`／`CleanupNotificationDelivery`、只为旧计划存在的辅助。`SettleStepAsync` 加入分支与决斗 `RegisterAfterCommit` 分支随旧单体删除。`CommandSelectedSessionCleanup` 与 `CommandSessionDeparture` 中重复的足迹类只保留一份。仍被新投影使用的类型（`SessionCleanupAnnounced`、`SelectedSessionCleanupNotice`、`CleanupNoticeMessages`）保留。
3. **架构测试**：`CommandHandlerArchitectureTests` 中 `ICommandSelectedSessionCleanup` 的豁免改为 `ICommandSessionDeparture`（理由：只执行已批准入口的固定精确会话离开，不授正常工作、通用恢复或事务）；相应正反用例同步。
4. **测试移植**（原断言保持；只覆盖已删分支或旧包装层的用例删除并逐条列理由）：`SessionGenerationOwnershipTests`、`SelectedSessionPartyCleanupTests`、`CommandSelectedSessionCleanupTests`（移到 `ICommandSessionDeparture`）、`PvpBattleDomainTests` 清理相关用例（移到决斗房参与者经编排方）、`OnlineUserServiceTests`、`SerialDisconnectTests`、`SelectCharacterLifecycleTests*`、`SelectCharacterReturnTests`、`SelectionStageBehaviorDriver`、`ExplicitEffectExecutionTests`、`IllusionTowerRewardProjectionTests`、Protocol 的 `CleanupNotificationDeliveryTests`（移到新交付入口与投影，9 段断言保持）、`InitialConnectionDeliveryFailureTests`、`ReturnToSelectionDeliveryFailureTests`、`ReturnToSelectionTests`。用 TASK-04 的 `SessionDepartureComposition` 组装。
5. **补齐测试**：
   - AC-005 入口级：某持久参与者失败时，回选关闭连接、顶替拒绝新会话并关闭连接集合、断线记录失败并释放在线连接；其余参与者的效果已提交、通知已交付。
   - AC-007：完整离开后再离开（无错误、无新帧）；某参与者失败后再离开（无错误、已完成效果不重复、已交付通知不重发）；角色已被他处重新选中后对旧会话离开（后继会话的队伍、城镇存在、容器与选中保持）。
   - 差分世界未布置的情形（TASK-04 评审提示：副本 run、婚房、到期结算、店铺不在店主区域）至少以参与者级或表征级测试覆盖副本 run 与到期结算两项。
6. **AC-002 证据**：`git grep -n "DepartAsync(" -- Server/src` 列出全部调用方，确认恰为断线、回选（含改名卡）、选角旧会话离开、选中失败离开、补偿。

## Result

Outcome: done

### Changed

入口（生产）：

- `Protocol/Game/OnlineUserConnectionObserver.cs`：注入 `ICommandSessionDeparture`，不再注入旧清理与 `ICleanupNotificationDelivery`。`DepartSelectedAsync` 调 `DepartAsync(notifyOwner: false)`；`SessionDepartureFailure` 不再另行处理（命令层已把请求标为失败，成功步的通知已交付）；其他异常（单独的交付失败、门禁失败）经 `RecordDisconnectedDeliveryFailure` 记录；之后照常释放在线连接。
- `Protocol/Game/ReturnToSelection/GameReturnToSelectionCommand.cs`：`CompleteAsync` 改调 `DepartAsync(notifyOwner: false)`，回选与改名卡回选共用；`CloseFailedReturnAsync` 只关闭连接；构造参数删去只为旧交付存在的 `ICommandProjections`、`IPartyService`、`IPartyProjectionStateDomainService`、`IOutboundOrdering`、`AntonRaidSquadProjection`。
- `Protocol/Game/SelectCharacter/GameSelectCharacterCommand.cs`：旧会话离开、选中失败后新会话离开、`CompensateAsync` 三处改调 `DepartAsync`；删除 `TryDeliverCleanupAsync`／`DeliverCleanupAsync`；构造参数删去 `IOutboundOrdering`、`AntonRaidSquadProjection`。失败分支的释放与关闭集合不变。

删除（生产）：`CommandSelectedSessionCleanup.cs`、`ICommandSelectedSessionCleanup.cs`、`CleanupNotificationStages.cs`；`SelectCharacterLifecycleServices.cs` 中的 `SelectedSessionCleanupFailure` 与 `SelectedSessionCleanupService`（含 `SettleStepAsync` 加入分支、决斗 `RegisterAfterCommit` 分支）；`ISelectCharacterLifecycleServices.cs` 中的 `ISelectedSessionCleanupDomainService`；`SessionEntryModels.cs` 中的 `SelectedSessionCleanupNotificationPlan`、`SelectedSessionFriendDeparture`、`SelectedSessionExpertStoreDeparture`；`SupplementalSynchronizationMessages.cs` 中的 `ICleanupNotificationDelivery`／`CleanupNotificationDelivery`；`ConversationDepartureNotices`、`FriendDepartureNotices`；三处 DI 注册。命令层足迹类只剩 `CommandSessionDeparture.DepartureFootprint`。保留 `SessionCleanupAnnounced`、`SelectedSessionCleanupNotice(Kind)`、`CleanupNoticeMessages`、`PartyNotificationRecipientPlan`。

测试与支撑：

- `SessionDepartureHarness.ComposeDeparture()` 改为返回 `this.ComposeSessionDeparture()`；三个入口构造改传 `ICommandSessionDeparture`；删除 `SessionDeparture` 记录。表征测试与 `ReplacedSessionDepartureTests` 未改。
- 新增 `tests/Support/SessionDepartureDeliveries.cs`（唯一交付入口加全部生产投影，两个测试项目链接），`SessionDepartureComposition.Projections/Delivery` 改为转调；`SessionDepartureComposition` 新增 `DepartUngatedAsync`（采样加离开、足迹为采样冻结的所有者）与 `RecordingNoticeDelivery`。
- 差分测试删除；它被其他测试复用的 `WorldAsync`、`RequestAsync`、`Effects`、`Frames`、`Announced` 移到新文件 `Sessions/Lifecycle/SessionDepartureWorlds.cs`。
- `CommandHandlerArchitectureTests`：豁免改为 `ICommandSessionDeparture`（"只执行已批准入口的固定精确会话离开，不授正常工作、通用恢复或事务。"），正例同步；反例新增 `SessionDepartureCoordinator`、`ISessionDepartureNoticeDelivery`。
- `GameplayWriteEntryTableTests.ScopeBeginSites` 删除 `SettleStepAsync` 登记。
- 新增 `Sessions/SessionDepartureEntryFailureTests.cs`（4 例，见下）。

### Why

- RQ-002：五类调用方全部经 `ICommandSessionDeparture`，不再有其他执行离开清理的路径。
- RQ-005：离开失败的对外处理保持：回选关闭连接；顶替抛 `SelectCharacterPhaseFailure`、关闭集合不变；断线把失败记到请求、释放在线连接。失败离开由编排方先交付成功步的通知再抛出，所以入口不再需要「失败后投递计划」。
- RQ-010：旧单体、加入外层事务的两个分支、固定字段计划、旧交付入口与包装层全部删除；离开通知只有 `ISessionDepartureNoticeDelivery` 一个交付入口。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 个警告，0 个错误。
- `SessionDepartureCharacterizationTests` 11/11、`ReplacedSessionDepartureTests` 2/2 通过；两文件 `git diff` 为空。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）：全部通过。Application 1360、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- 三项非 Unit 守护：21 个中 3 个失败，与 `verification/baseline.md` 逐名一致（未分类成员 8 个；原始期限仅 `CeraShopRuleService.cs:123`；违规持有者同样 14 个），无新增。
- `python -B Tool/ProjectReferences/check.py`：Checked 13 production projects and 32 direct project references，通过。
- 非 Unit 的 `CommandRegistrationTests.Every_registered_command_handler_resolves_from_the_production_graph` 与 `Peer_and_duel_room_messages_each_bind_one_buildable_command` 失败（`StreetAssaultInvitationDomainService` 缺 `IConfiguration`）；在 HEAD `b06469430` 的 `git archive` 副本上同样失败，属既有失败，与本单元无关。
- `git grep -n -w -E "SelectedSessionCleanupService|ISelectedSessionCleanupDomainService|ICommandSelectedSessionCleanup|CommandSelectedSessionCleanup|SelectedSessionCleanupNotificationPlan|SelectedSessionCleanupFailure|ICleanupNotificationDelivery|CleanupNotificationDelivery|CleanupNotificationStages|SettleStepAsync|ConversationDepartureNotices|FriendDepartureNotices|SelectedSessionFriendDeparture|SelectedSessionExpertStoreDeparture" -- Server`：无输出。按子串再查 `CleanupNotificationDelivery|CleanupNotificationStages|SelectedSessionCleanupService` 亦无输出。`git grep -n RegisterAfterCommit -- Server/src/Dfo.Server.Application/Sessions Server/src/Dfo.Server.Application/Pvp Server/src/Dfo.Server.Protocol/Game/SessionDeparture`：无输出。说明：请求能力枚举 `CommandSelectedSessionCleanupCapability` 是现行门禁能力（新离开编排同样使用），名称含旧前缀，按整词 grep 不命中，改名留给 T-007。
- `git grep -n "departure\.DepartAsync(" -- Server/src`（离开编排调用方，恰为五类）：
  - `OnlineUserConnectionObserver.cs:112`（断线，notifyOwner: false）
  - `GameReturnToSelectionCommand.cs:176`（`CompleteAsync`，回选与改名卡回选共用）
  - `GameSelectCharacterCommand.cs:689`（旧会话离开，notifyOwner: sameConnection）
  - `GameSelectCharacterCommand.cs:751`（选中单元失败后新会话离开）
  - `GameSelectCharacterCommand.cs:848`（`CompensateAsync` 后续阶段补偿）
  - 另有 `ICommandSessionDeparture.cs:58` 为命令层内部调用编排方 `coordinator.DepartAsync`。

### 移植的测试（原断言保持）

| 原测试 | 移植到 | 说明 |
|---|---|---|
| `CommandSelectedSessionCleanupTests.Sticky_failure_still_allows_only_fixed_cleanup_and_its_independent_commit` | `CommandSessionDepartureTests.Sticky_failure_still_allows_only_the_fixed_departure_and_its_independent_commit` | 持久槽步独立提交；请求失败仍为原 cause；后续普通单元被拒；`DemandFinished` 抛原 cause |
| `…Exact_owners_are_frozen_from_the_cleanup_owner_before_it_awaits` | `…Exact_owners_are_frozen_when_sampling_ends` | 采样后再 `Affects(foreign)` 不进入足迹；Peer、third 可用，foreign 被拒，请求失败 |
| `…A_departure_reaches_the_members_of_both_tower_runs` | 同名 | 两座塔参与者经编排方采样，`Owners` 为 {Actor, Peer, third}；无 run 时只有 Actor |
| `…Commit_phase_has_no_action_authority_even_while_the_unit_is_open` | `…Commit_phase_has_no_departure_authority_even_while_the_unit_is_open` | 提交回调中调用被拒、未采样、请求失败 |
| `…Authority_loss_is_recorded_before_cleanup_and_cannot_return_success` | `…Authority_loss_is_recorded_before_the_departure_and_cannot_return_success` | 同断言 |
| `…Closed_wrong_job_and_unpermitted_requests_cannot_invoke_cleanup` | `…Closed_wrong_job_and_unpermitted_requests_cannot_invoke_a_departure` | 同断言 |
| `…Cleanup_recorder_is_not_reusable_after_invocation_and_overlapping_cleanup_is_rejected` | `…The_footprint_is_not_reusable_after_the_departure_and_an_overlapping_departure_is_rejected` | 同断言 |
| `SessionGenerationOwnershipTests` 其余 10 个方法（12 例） | 原位，改用生产编排方（`SessionDepartureComposition.Coordinator` + `DepartUngatedAsync`） | 计划字段改按通知类型读取：`RequiredOwnerNotices`→`SessionDepartureOwnerNotice`；`PeerAudience`/`PeerNotices`→`TownPeerDepartureNotice` 的受众与种类序列；`ExpertStoreDeparture`→`ExpertStoreVisitorDepartureNotice`；失败时从 `SessionDepartureFailure.Notices` 读取 |
| `SelectedSessionPartyCleanupTests` 全部 11 个方法 | 原位，生产编排方；补 `Category=Unit` | 以 `Departure.Of(notices)` 把队伍、同区、对话、好友、公会通知还原为原字段后断言；同区用例另加一条 `TownDeparture` 种类断言（加强） |
| `PvpBattleDomainTests.A_cleanup_that_leaves_nobody_to_acknowledge_settles_in_its_own_transaction`、`A_settlement_that_fails_in_cleanup_…`、`A_departure_whose_settlement_outcome_is_unknown_…`、`A_failing_sink_keeps_no_other_sink_…` | 原位，生产编排方（决斗房参与者） | `SelectedSessionCleanupFailure`→`SessionDepartureFailure`，其余断言不变 |
| `PvpBattleDomainTests.The_departure_queue_holds_a_cleanup_departure_only_once_its_transaction_commits(true)` | `The_departure_queue_holds_a_cleanup_departure_once_its_step_commits` | 队列 1、唤醒 1 |
| `OnlineUserServiceTests`：`A_rejected_connection_…`、`DisconnectSelectedSession_RemovesConnection…`、`DisconnectSelectedSession_AttemptsResolvedNotificationsWhenCleanupFails`、`DisconnectWithoutSelectedSession_…` 与 5 个 Connected 用例 | 原位 | 生产组合或 `CommandSessionDeparture` + 测试参与者；失败用例为「一个参与者交出本人与同区通知、另一个参与者失败」，断言交付批次中本人通知（连接、种类）与同区通知（受众、种类），且在线连接已释放 |
| `SerialDisconnectTests`（2 例） | 原位 | 记录型参与者登记到 DI，记录每次离开的会话 |
| `SelectCharacterLifecycleTests`（含 `.Friends`、`SelectCharacterReturnTests`）与 `SelectionStageBehaviorDriver` | 原位 | `RecordingCleanup` 改为 `ICommandSessionDeparture` 记录替身（记录调用、释放精确会话、经真实交付入口交付用例给定的通知）；`Plan` 改为 `Notices`；`Return_releases_production_state_…` 改用生产编排方（驱动的 `DepartureAdapter`）；`A_selection_compensated_after_publication_…` 的交付改为真实交付入口，断言不变 |
| `ExplicitEffectExecutionTests`（2 例） | 原位 | 旧清理替身改为持久槽测试参与者（不再自行开事务）；第二例改调 `ICommandSessionDeparture` |
| `IllusionTowerRewardProjectionTests`（2 例） | 原位 | 改用 DI 中的编排方 `DepartUngatedAsync` |
| Protocol `CleanupNotificationDeliveryTests`（13 个方法、15 例） | `Game/SessionDeparture/SessionDepartureStageDeliveryTests`，补 `Category=Unit` | 计划改为领域离开通知，经唯一交付入口与全部生产投影；9 段顺序、组内序号、Required/BestEffort、首段失败跳过、取消与映射失败停止后续等断言逐条保持 |
| `InitialConnectionDeliveryFailureTests`、`ReturnToSelectionDeliveryFailureTests`（2）、`ReturnToSelectionTests`（3） | 原位 | 替身改为 `ICommandSessionDeparture`；好友离场用例经真实交付入口投影 |

### 删除的测试及理由

| 测试 | 理由 |
|---|---|
| `CommandSelectedSessionCleanupTests.A_healthy_action_can_await_cleanup_but_commit_callback_cannot_reuse_its_unit` | 只覆盖已删分支：清理加入单元 action（`CleanupAsync(…, unit)`）。替代为新用例 `CommandSessionDepartureTests.A_departure_inside_a_units_action_is_refused` |
| `CommandSelectedSessionCleanupTests.Unawaited_cleanup_is_drained_after_action_exit_and_cannot_continue_effects_or_commit` | 只覆盖已删分支：单元内未等待清理的排空（`TrackCleanup`） |
| `PvpBattleDomainTests.A_cleanup_departure_reaches_its_sinks_only_when_the_transaction_commits(true/false)` | 只覆盖已删的决斗 `RegisterAfterCommit` 分支（离开加入调用方事务）。替代为新用例 `A_cleanup_departure_reaches_every_fighter_and_is_refused_inside_a_callers_transaction`，保留原用例的「足迹为全部斗士」与 false 情形的「sink 未收到、房间仍为 Fighting」 |
| `PvpBattleDomainTests.The_departure_queue_…(false)` | 只覆盖外层事务回滚时队列为空，属已删的加入外层事务分支；true 情形已移植 |
| `SessionDepartureDifferentialTests`（4 例） | 只覆盖旧包装层：以旧 `CommandSelectedSessionCleanup` + `CleanupNotificationDelivery` 为对照，旧路径已删；按计划一并删除，复用的辅助方法已迁出 |

### 断言含义有变化的测试

无。移植用例只改了读取方式（计划字段→领域通知类型），断言含义未变。D10 的预期差异（失败参与者的通知不交付、只回滚自身）没有使任何旧断言改变：旧失败用例中的失败步要么是尾步（`EndExact`），要么不交出通知。RQ-009(c) 已在 TASK-03 处理。新语义下与旧行为相反的两条（离开不能在单元 action 内或调用方事务内运行）用新用例表达，对应旧用例列入「删除」。

### 新增的测试

- `SessionDepartureEntryFailureTests`（AC-005 入口级、AC-007(b)）：同一世界分「位置持久化失败」与「不失败」两份对照。
  - 断线：请求失败为 `SessionDepartureFailure`（内含该拒绝）、在线连接已释放、位置只回滚、其余效果一致、通知与帧完全一致。
  - 回选：抛出并关闭本连接，他人收到的通知与帧一致。
  - 跨连接顶替：抛出、新会话未选中、旧连接与本连接都关闭，离开通知与成功时的离开部分一致，且没有到达帧。
  - 失败后再离开：不抛错、帧与通知不变、效果不重复，失败的写也不补做。
- `CommandSessionDepartureTests.A_departure_inside_a_units_action_is_refused`。
- AC-007(a)(c) 已由 TASK-04 的 `SessionDepartureParticipantTests.A_second_departure_of_the_same_session_changes_and_announces_nothing`、`A_departure_of_a_replaced_session_leaves_the_successor_alone` 经命令层与全部生产参与者覆盖。
- 差分世界未布置的情形：
  - 副本 run 已覆盖：`SelectCharacterReturnTests.Return_releases_production_state_…` 用真实 run 与 sink 经生产编排方运行；另有 `SessionDepartureParticipantTests.A_raid_run_departure_…`、`A_raid_queue_that_fails_still_ends_the_run` 经编排方运行。
  - 到期结算已覆盖：`PvpBattleDomainTests.A_cleanup_that_leaves_nobody_to_acknowledge_settles_in_its_own_transaction`、`A_settlement_that_fails_in_cleanup_…`、`A_departure_whose_settlement_outcome_is_unknown_…` 用真实决斗房与结算服务经生产编排方运行。

### 留给后续单元（T-007）

- `CommandRequestContext.BeginSelectedSessionCleanup`／`DemandSelectedSessionCleanup` 的 `CommandWorkUnit?` 参数与 `CommandWorkUnit.TrackCleanup`（未等待清理的排空）已无非空调用方，属于旁路收缩，不在本单元边界内。
- `CommandSelectedSessionCleanupCapability` 枚举名与架构豁免中 `AntonRaidSquadProjection`、`IOutboundOrdering` 是否仍有需要，留给 T-007 收紧时判断。
- 现行文档（`Document/EventsAndNotifications.md`、`Document/ArchitectureBaseline.md` 等）中关于旧清理与 `CleanupNotificationStages` 的陈述，按计划在 T-007 修正。

## Review Round 1

Independent Quick Review（Task Unit 结果快速评审，局部范围）。

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：Task 合同 Revision 1 的 Result（`Outcome: done`），即基准 HEAD `b06469430` 之上的未提交改动（42 个已跟踪文件变更含 6 个删除，另有 4 个新测试/支撑文件）。
- 采用标准：reviewing-work 的 Task Unit 与 Code 参考。治理来源为 spec.md RQ-002、RQ-005、RQ-007、RQ-010 / AC-002、AC-005、AC-007、AC-010，TaskContract 的 SC-2、SC-3、SC-5、SC-8，以及 plan.md T-005、T-007。
- 复核运行：`dotnet build Server/86JP.Server.slnx -c Release` 0 警告 0 错误；`Category=Unit` 全部通过（Application 1360、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）；三项非 Unit 守护共 21 例，失败 3 例，失败的测试与 `verification/baseline.md` 一致；`Tool/ProjectReferences/check.py` 通过。

### 逐项结论

1. **测试移植有没有弱化断言**：逐个对照了被删除的 `CommandSelectedSessionCleanupTests`、`CleanupNotificationDeliveryTests`、`SessionDepartureDifferentialTests` 和全部修改过的测试。
   - 移植用例的断言与原用例一一对应。`SessionDepartureStageDeliveryTests` 的断言逐行等同于原 `CleanupNotificationDeliveryTests`，并在会话与好友用例中故意打乱输入顺序，比原用例更严。
   - `Exact_owners_are_frozen_when_sampling_ends` 中 `SessionDepartureCapture.Affects` 不会抛错，所有足迹核验断言都能执行到。`SessionGenerationOwnershipTests` 的 `Assert.All(peers, …)` 后面还有种类序列断言，所以不会因为没有元素而空过。
   - 删除的 5 组用例全部只覆盖已删分支：单元 action 内清理、`TrackCleanup` 排空、决斗 `RegisterAfterCommit` 加入外层事务，以及旧包装层的差分对照。理由成立。新语义用 `A_departure_inside_a_units_action_is_refused` 和 `…refused_inside_a_callers_transaction` 表达，后者保留了原 false 情形的「sink 未收到、房间仍为 Fighting」。
   - 差分测试复用的辅助方法迁到 `SessionDepartureWorlds.cs` 后逐行未变。
2. **表征测试未改**：`SessionDepartureCharacterizationTests.cs`、`ReplacedSessionDepartureTests.cs` 的 `git diff HEAD` 为空。harness 只改了 `ComposeDeparture` 和三个入口的构造参数。
3. **入口失败处理与重构前一致**：
   - 断线：失败由 `CommandSessionDeparture` 记为请求失败。其他异常仍经 `RecordDisconnectedDeliveryFailure` 记录；同一异常重复调用 `Failed` 会被去重。随后照常释放在线连接。
   - 回选：失败一律关闭本连接。
   - 顶替：失败抛 `SelectCharacterPhaseFailure`，关闭集合不变。
   - 原先入口在失败后自行投递计划，现在由编排方先交付已结算步骤的通知再抛出，对外效果一致。`SessionDepartureEntryFailureTests` 以「失败世界 / 成功世界」对照，验证了以上三个入口。
4. **AC-007 的三种重复离开情形都有测试**：
   - (a) 完整离开后再离开、(c) 角色在他处被重新选中后对旧会话离开：由 TASK-04 的 `SessionDepartureParticipantTests` 覆盖，经命令层和全部生产参与者运行。(c) 断言了后继会话的选中、在世界中、位置、城镇存在、容器和队伍都保持不变。
   - (b) 某参与者失败后再离开：由新增的 `A_departure_run_again_after_a_participant_failed_repeats_nothing` 覆盖。
5. **AC-002 / AC-010 的 grep 可以复现**：
   - `git grep "DepartAsync(" -- Server/src` 的离开编排调用方恰为五处：断线、回选（`CompleteAsync`，与改名卡回选共用）、顶替旧会话、选中失败后新会话离开、`CompensateAsync`。另有一处是命令层内部调用编排方。
   - 旧类型和旧分支的整词与子串 grep 都没有输出。离开相关目录中没有 `RegisterAfterCommit`。
6. **死代码与规则承接**：`BeginSelectedSessionCleanup` 的 `CommandWorkUnit?` 参数和 `CommandWorkUnit.TrackCleanup` 已没有调用方，但已列入 Result 留给 T-007，与 plan 中 T-007「删除已无调用方的旁路接口」一致。被删辅助类的规则已有新的承接：例如好友离场「观察者为空不发」的规则现在由 `FriendDepartureParticipant` 在源头判断。

### 非阻断提示

- `Server/tests/Dfo.Server.Application.Tests/Game/SelectCharacterLifecycleTests.cs` 约第 1731–1736 行：原属于 `NoopCleanupDelivery` 的 `<summary>` / `<remarks>`（「The cleanup plans these cases produce are empty…」）在类被删除后留了下来，现在挂在 `RecordingPartyTownProjectionDelivery` 上，内容会误导读者。建议删除这段注释。
- `ExplicitEffectExecutionTests.cs` 新增的 `using Dfo.Server.Abstractions.Sessions.Lifecycle;` 放在空行之后、`namespace` 之前，与文件其余 using 分开了，属于格式小问题。
- 入口级失败测试只覆盖了跨连接顶替；同连接顶替的失败分支只有 `closedOnFailure` 与 `ReleaseExact` 不同，代码结构与改动前一致，风险低。

### Review Round 1 非阻断项处置

主代理在提交前删除了 `SelectCharacterLifecycleTests.cs` 中挂错类的残留注释，并把 `ExplicitEffectExecutionTests.cs` 的新 using 归位；Release 构建 0 警告。同连接顶替失败分支的入口级测试留作剩余风险（跨连接失败分支已有入口级测试，同连接分支由 `ReplacedSessionDepartureTests` 覆盖选中失败）。
