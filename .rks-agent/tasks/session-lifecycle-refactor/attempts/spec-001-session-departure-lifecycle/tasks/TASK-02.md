# TASK-02 — 离开机制（空跑）

## Task Unit Contract

- Revision: 1
- Outcome and references: 按 Plan「共享契约」新增离开机制：Abstractions 契约与槽位顺序表、Application 编排方与命令层能力 `ICommandSessionDeparture`、`DomainTransactionScope` 的参与者禁开事务标记、Protocol 通知段顺序表与唯一交付入口、通知投影登记扩展方法；DI 注册；不接入任何现有入口（空跑）。结构测试与运行期测试。覆盖 RQ-004、RQ-005、RQ-006 的机制部分（AC-004、AC-005 机制用例、AC-006 的「顺序表唯一、未知槽位拒绝、编排与交付无具体功能依赖」）；Plan T-002。
- Owned boundary: 新文件 `Server/src/Dfo.Server.Abstractions/Sessions/Lifecycle/*`、`Server/src/Dfo.Server.Application/Sessions/Lifecycle/*`、`Server/src/Dfo.Server.Application/Commands/ICommandSessionDeparture.cs` 与其实现、`Server/src/Dfo.Server.Protocol/Game/SessionDeparture/*`；修改 `DomainTransactionScope.cs`、`CommandRequestContext.cs`（如需复用门禁）、注册文件（`SessionsRegistration.cs`、`CommandDispatchingExtensions.cs`、Protocol 注册处）；新测试文件；`GameplayWriteEntryTableTests` 的事务开启点表（若新增 `new DomainTransaction(` 位置——计划中不新增，编排方经 `DomainTransactionScope.Begin`）。
- Required checks: Release 构建零警告；新测试通过；TASK-01 表征测试仍通过；`Category=Unit` 全绿；三项非 Unit 守护失败身份不多于基线。
- Dependencies: TASK-01
- Result review: required — 共享接口是 T-004～T-006 全部参与者与投影的依赖，接口形态错误会被后续单元层层放大，而空跑阶段只有机制测试能暴露它。

## Detailed Plan

1. **契约（Abstractions/Sessions/Lifecycle）**：`ISessionDepartureParticipant`、`ISessionDepartureAction`（含默认 `Failed`）、`ISessionDepartureContext`、`SessionDepartureCapture`（`Session`、`NotifiesOwner`、`Affects`）、`ISessionDepartureNotice`、`SessionDepartureSlot`（名称、事务策略）、`SessionDepartureSlots`（唯一顺序表，按 Plan 列出槽位与 `Ordered`）、`SessionDepartureTransaction { Runtime, Durable }`、`ISessionDepartureNoticeDelivery`。
2. **事务禁止**：`DomainTransactionScope` 增加 `internal IDisposable ForbidParticipantTransactions()`（AsyncLocal 计数／标记）；`Begin` 在标记期间抛 `InvalidOperationException`（"A session departure participant cannot open a transaction"）；`BeginSnapshot` 不受影响。编排方开事务时临时解除标记（编排方持有入口，参与者没有）。
3. **编排方（Application/Sessions/Lifecycle/SessionDepartureCoordinator）**：构造依赖只含 `IEnumerable<ISessionDepartureParticipant>`、`DomainTransactionScope`、`ISelectedSessionDomainService`、`IOnlineCharacterRuntimeDomainService`、`ICharacterContainerDomainService`、`ISessionDepartureNoticeDelivery`、`ILogger`。构造时校验每个参与者的槽位属于 `SessionDepartureSlots.Ordered`。流程见 Plan；采样与执行都在禁止标记内；持久槽每步 `Begin()`→动作→`CommitAsync`，异常即回滚（lease dispose）；`Then`／`Failed` 语义见 Plan。尾步各自捕获失败计入。通知按产出顺序交给交付入口；交付异常向上抛（与今天一致）。有失败时抛 `SessionDepartureFailure : AggregateException`（携带 `Notices`）。返回 `SessionDepartureResult(Notices)`。
4. **命令层能力**：`ICommandSessionDeparture.DepartAsync(CommandExecutionContext, SelectedSessionIdentity, bool notifyOwner, CancellationToken)` 与 `RecordDisconnectedDeliveryFailure`；实现沿用 `CommandSelectedSessionCleanup` 的门禁（`BeginSelectedSessionCleanup(null)`、足迹归属、`TrackOperation`、`request.Failed`），足迹所有者在采样结束后冻结（编排方提供两段 API：`CaptureAsync` 返回含所有者集合的计划，`DepartAsync(plan, footprint)` 执行；命令层在两段之间建立足迹）。旧接口暂不删除。
5. **Protocol**：`SessionDepartureNoticeSegment`、`SessionDepartureNoticeSegments`（唯一段顺序表：OwnerRequired(Required)、ExpertStoreVisitors、TownPeers、Party、Raid、Conversation、Friend、RecentPartner、Guild、General）、`ISessionDepartureNoticeProjection`（`NoticeType`、`Segment`、`ProjectAsync(IReadOnlyList<ISessionDepartureNotice>)`）、抽象基类 `SessionDepartureNoticeProjection<TNotice>`、`SessionDepartureNoticeDelivery : ISessionDepartureNoticeDelivery`（构造校验：每种通知类型至多一个投影、段属于顺序表；交付：一个 "XO-5 session cleanup" 顺序组，首段有内容时 Required，之后 BestEffort；无投影的通知类型抛错并停止后续）、`services.AddSessionDepartureNoticeProjection<TNotice, TProjection>()`。
6. **注册**：编排方与命令层能力、交付入口注册为单例；此时无生产参与者、无生产投影。
7. **测试**（Application.Tests/Sessions/Lifecycle 与 Protocol.Tests/Game/SessionDeparture）：
   - 结构：扫描 Application、Protocol 程序集中实现 `ISessionDepartureParticipant`／`ISessionDepartureAction` 的类型，构造参数与实例字段不得为（或 `IEnumerable<>` 包含）`ICommandWorkUnits`、`DomainTransactionScope`、`IDomainTransactionAccessor`、`IGameCommandOutbox`、`ICommandMessageOutbox`、`ICommandProjections`、`IOutboundOrdering`、`GameplayOutboxes`；测试内违规反例被同一谓词拒绝；未登记槽位的参与者被编排方构造拒绝。
   - 运行期（测试参与者）：持久参与者失败只回滚自己、其他提交、失败者通知不交付、其他通知交付、抛 `SessionDepartureFailure`；运行态参与者开事务失败计为失败；活动事务内调用编排方抛错且无改动；`Then` 在本步提交后另起事务执行；`Failed` 返回 false 时不计失败并执行其后续步；尾步执行（释放、容器清除、角色在他处选中时不清容器）；交付顺序按段而非槽位；首段 Required、首段失败跳过后续（参考 `CleanupNotificationDeliveryTests` 的发件箱记录方式）。

## Result

Outcome: done

### Changed

新增（生产）：

- `Server/src/Dfo.Server.Abstractions/Sessions/Lifecycle/ISessionDepartureParticipant.cs`
  - `public interface ISessionDepartureParticipant { SessionDepartureSlot Slot { get; } ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken cancellationToken); }`
  - `public interface ISessionDepartureAction { ValueTask DepartAsync(ISessionDepartureContext context, CancellationToken cancellationToken); bool Failed(Exception error, ISessionDepartureContext context) => true; }`
  - `public interface ISessionDepartureContext { SelectedSessionIdentity Session; bool NotifiesOwner; IEffectFootprintRecorder Footprint; void Notify(ISessionDepartureNotice); void Then(ISessionDepartureAction); }`
  - `public sealed class SessionDepartureCapture(SelectedSessionIdentity session, bool notifiesOwner) { Session; NotifiesOwner; IReadOnlySet<SelectedSessionIdentity> Affected; void Affects(SelectedSessionIdentity); }`
  - `public interface ISessionDepartureNotice;`
  - `public interface ISessionDepartureNoticeDelivery { ValueTask DeliverAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken); }`
- `Server/src/Dfo.Server.Abstractions/Sessions/Lifecycle/SessionDepartureSlots.cs`
  - `public enum SessionDepartureTransaction { Runtime, Durable }`
  - `public sealed class SessionDepartureSlot(string name, SessionDepartureTransaction transaction) { Name; Transaction; }`（引用相等）
  - `public static class SessionDepartureSlots`：`PositionPersistence(D)、CreatureDeparture(D)、RaidLease(R)、IllusionTower(D)、BossTower(D)、Party(R)、DungeonRun(D)、ExpertStore(R)、MarriageHousing(R)、PvpLobby(R)、PvpRoom(D)、Conversation(R)、GeneralRuntime(R)、GeneralDurable(D)` 与 `IReadOnlyList<SessionDepartureSlot> Ordered`
- `Server/src/Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs`
  - `public sealed class SessionDepartureFailure(IReadOnlyList<ISessionDepartureNotice> notices, IReadOnlyCollection<Exception> failures) : AggregateException { IReadOnlyList<ISessionDepartureNotice> Notices; }`
  - `public sealed record SessionDepartureResult(IReadOnlyList<ISessionDepartureNotice> Notices);`
  - `internal sealed record SessionDepartureStep(ISessionDepartureParticipant Participant, ISessionDepartureAction Action);`
  - `internal sealed class SessionDeparturePlan { Session; NotifiesOwner; FrozenSet<SelectedSessionIdentity> Owners; }`（只能执行一次）
  - `internal sealed class SessionDepartureCoordinator(IEnumerable<ISessionDepartureParticipant>, DomainTransactionScope, ISelectedSessionDomainService, IOnlineCharacterRuntimeDomainService, ICharacterContainerDomainService, ISessionDepartureNoticeDelivery, ILogger<SessionDepartureCoordinator>)`
    - `ValueTask<SessionDeparturePlan> CaptureAsync(SelectedSessionIdentity session, bool notifyOwner)`
    - `ValueTask<SessionDepartureResult> DepartAsync(SessionDeparturePlan plan, IEffectFootprintRecorder footprint, CancellationToken cancellationToken)`
- `Server/src/Dfo.Server.Application/Commands/ICommandSessionDeparture.cs`
  - `public interface ICommandSessionDeparture { void RecordDisconnectedDeliveryFailure(CommandExecutionContext, Exception); ValueTask<SessionDepartureResult> DepartAsync(CommandExecutionContext context, SelectedSessionIdentity session, bool notifyOwner, CancellationToken cancellationToken); }`
  - `internal sealed class CommandSessionDeparture(SessionDepartureCoordinator)`：门禁沿用 `BeginSelectedSessionCleanup(null)`／`DemandSelectedSessionCleanup`／`TrackOperation`／`request.Failed`；足迹所有者取自 `plan.Owners`（采样结束后冻结）。
- `Server/src/Dfo.Server.Protocol/Game/SessionDeparture/SessionDepartureNoticeSegments.cs`
  - `internal sealed class SessionDepartureNoticeSegment(string name)`（引用相等）
  - `internal static class SessionDepartureNoticeSegments`：`OwnerRequired、ExpertStoreVisitors、TownPeers、Party、Raid、Conversation、Friend、RecentPartner、Guild、General` 与 `Ordered`
- `Server/src/Dfo.Server.Protocol/Game/SessionDeparture/SessionDepartureNoticeDelivery.cs`
  - `internal interface ISessionDepartureNoticeProjection { Type NoticeType; SessionDepartureNoticeSegment Segment; ValueTask ProjectAsync(IReadOnlyList<ISessionDepartureNotice> notices, CancellationToken cancellationToken); }`
  - `internal abstract class SessionDepartureNoticeProjection<TNotice>`：`abstract Segment`；`protected abstract ValueTask ProjectAsync(IReadOnlyList<TNotice> notices, CancellationToken)`
  - `internal sealed class SessionDepartureNoticeDelivery(IEnumerable<ISessionDepartureNoticeProjection>, IOutboundOrdering) : ISessionDepartureNoticeDelivery`
- `Server/src/Dfo.Server.Protocol/Game/SessionDeparture/SessionDepartureRegistration.cs`
  - `internal static IServiceCollection AddSessionDeparture(this IServiceCollection)`（登记交付入口）
  - `internal static IServiceCollection AddSessionDepartureNoticeProjection<TNotice, TProjection>(this IServiceCollection)`（`TryAddEnumerable` 单例）

修改（生产）：

- `DomainTransactionScope.cs`：新增 `internal IDisposable ForbidParticipantTransactions()`（AsyncLocal 标记，嵌套时恢复前值）；`Begin` 在标记期间抛 `InvalidOperationException("A session departure participant cannot open a transaction.")`，检查先于写断言；`BeginSnapshot` 不受影响。
- `SessionsRegistration.cs`：`TryAddSingleton<SessionDepartureCoordinator>()`。
- `CommandDispatchingExtensions.cs`：`TryAddSingleton<ICommandSessionDeparture, CommandSessionDeparture>()`。
- `ProtocolModule.cs`：在 `AddStateSynchronizationSlice` 之后调用 `AddSessionDeparture()`。
- 旧清理（`SelectedSessionCleanupService`、`ICommandSelectedSessionCleanup`、`ICleanupNotificationDelivery`、`CleanupNotificationStages`）及全部入口未改动；无生产参与者、无生产投影（空跑）。

测试：

- 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/SessionDepartureCoordinatorTests.cs`（运行期 20 例）、`CommandSessionDepartureTests.cs`（命令层 3 例）、`SessionDepartureStructureTests.cs`（结构 14 例，含违规反例）；`Server/tests/Dfo.Server.Protocol.Tests/Game/SessionDeparture/SessionDepartureNoticeDeliveryTests.cs`（交付 7 例）。均标 `Category=Unit`。
- `GameplayWriteEntryTableTests.ScopeBeginSites` 增加 `SessionDepartureCoordinator.cs` 的 `SettleAsync`（经 `transactions.Begin(` 开事务的登记点；未新增 `new DomainTransaction(`，`TransactionSites` 不变）。
- `GameplayStateCensusTests.Exemptions` 中 `DomainTransactionScope` 的理由补述第二个 AsyncLocal（参与者标记）；豁免类别与行不变。

### Why

- **事务禁止的实现**：标记由编排方在自己的方法帧内同步设置和撤销（`using`），因此随 await 流入参与者，不会回流到调用方；编排方自己的 `Begin()` 放在标记之外，再在标记内调用动作，无需「临时解除」。标记覆盖采样、动作和 `Failed` 回调。变异检查：去掉 `Begin` 中的判据后，3 个相关用例失败。
- **持久步结算**：持久槽每步 `Begin()` → 动作 → `CommitAsync`；异常时由 lease 释放回滚后再调用 `Failed`。另外，参与者若把事务标为仅回滚，`CommitAsync` 会静默回滚，`Completion != Committed` 也计为该步失败；否则回滚的步会被当成成功并交付其通知。
- **`Then`／`Failed`**：`Then` 深度优先执行，即本步结算后立即执行其后续步，再轮到下一个参与者。失败步的上下文先关闭，它交出的通知和后续步全部丢弃；`Failed` 使用新的上下文，其中交出的内容无论返回值都会保留并执行。`Failed` 自身抛错时，原错误与新错误都计入失败，它交出的内容丢弃。已结束的步再调用 `Notify`／`Then` 会抛错，防止遗留续体越过结算。
- **与共享契约的偏差**：
  1. **取消令牌**：`CaptureAsync` 不接收取消令牌。调用方令牌只传给交付；参与者、提交和尾步一律使用 `CancellationToken.None`，与旧 `SettleStepAsync` 一致，避免离开半途被取消，留下半释放的会话。
  2. **交付异常**：没有步骤失败时，交付异常原样上抛（与今天一致）；已有步骤失败时，交付异常并入同一个 `SessionDepartureFailure`，避免步骤失败被交付异常掩盖。`Notices` 的含义是「交给交付入口的通知」。
  3. **无投影的通知类型**：在登记任何帧之前统一检查并抛错，整次交付不登记任何内容，不会只交付一部分；这满足「抛错并停止后续」，而且更严格。
  4. **投影接口**：`ISessionDepartureNoticeProjection.ProjectAsync` 增加 `CancellationToken`。Protocol 侧类型均为 `internal`，切片投影位于同一程序集。
  5. **采样容器**：`SessionDepartureCapture` 为公开的 sealed 类，带公开构造器和只读 `Affected`，供 T-004 的参与者单测直接构造；编排方在采样结束时把 `Affected` 冻结为 `FrozenSet`，之后再调用 `Affects` 不影响足迹。
  6. **槽位与段的唯一性**：槽位和段都按引用比较。表外实例（包括与表内同名的实例）在编排方或交付入口构造时被拒绝。结构测试另外用反射拒绝在两张表以外声明槽位或段的静态成员，并带反例。
- **命令层足迹**：`DepartureFootprint` 暂时复制了旧 `CleanupFootprint` 去掉工作单元参数后的部分，因为旧类型在本单元必须保持不变。T-005 删除旧能力后只剩这一份。
- **未做的事**：
  1. `ICommandSessionDeparture` 暂未加入 `CommandHandlerArchitectureTests.Exempt`，因为当前没有 handler 注入它；由 T-005 在切换入口时加入。
  2. 编排方的槽位校验在首次解析时触发；当前没有生产代码解析它，T-005 接入入口后会在观察者或命令构造时触发。
  3. `GameplayExecution.md` 尚未写入「参与者禁开事务」规则，与旧规则一并在 T-007 修正。
- **AC-006 依据**：编排方、交付入口和命令层能力的构造参数由 `The_coordinator_and_the_delivery_depend_on_no_feature` 逐项固定。新增一种离开处理只需登记参与者和投影，不改动这三者的构造器，也不改动两张表。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`（含 `--no-incremental` 一次）：0 个警告，0 个错误。
- 新测试：
  - `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'FullyQualifiedName~Sessions.Lifecycle'`：通过 37、失败 0。
  - `dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --no-build --filter 'FullyQualifiedName~SessionDeparture'`：通过 7、失败 0。
- TASK-01 表征：`--filter 'FullyQualifiedName~SessionDepartureCharacterizationTests'`：通过 11、失败 0。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）：全部通过。
  - Application：1312（基线 1275 + 37）；
  - Protocol：1074（基线 1067 + 7）；
  - Host：25；
  - Networking：28；
  - Infrastructure：23；
  - Pvf：37；
  - HttpApi：1。
  - 其中包含 `ActualProtocolRegistrationsAreCoveredByTheStructuralSweep`、`RegistrationArchitectureTests`、`RequiredDependencyArchitectureTests`、`DependencyGraphArchitectureTests` 与 Host 组合测试。
- 三项非 Unit 守护：`--filter 'FullyQualifiedName~GameplayWriteEntryTableTests|FullyQualifiedName~GameplayStateCensusTests|FullyQualifiedName~ItemLifetimeSourceTests'`，21 个中 3 个失败。与 `verification/baseline.md` 逐条对照，结论为相同集合、无新增：
  1. `Every_member_of_the_listed_types_is_classified_and_exactly_the_writes_assert`：未分类成员 8 个，即 `EntryService.StageGiantDragonCardExpiry`、`EntryService.WithGiantDragonCards`，以及 `PartyService` 的 AncientGate／Hell Interest `Add/Read/Reset` 共 6 个，与基线一致。
  2. `Only_the_listed_files_compare_a_raw_item_deadline`：仅 `CeraShopRuleService.cs:123` 一处，与基线一致。
  3. `Every_singleton_holding_mutable_state_is_a_write_entry_or_a_listed_exemption`：违规持有者 14 个，与基线名单相同。`DomainTransactionScope` 新增的 `participantsRunning` 字段落在既有 R061 豁免内，不是新增违规。
  - 同一过滤下其余 18 例通过，包括 `Only_the_listed_owners_open_a_transaction_through_the_scope`（新登记点）和 `Transactions_are_created_only_at_the_listed_sites_and_the_writes_assert`。
- `python -B Tool/ProjectReferences/check.py`：Checked 13 production projects and 32 direct project references，通过。

## Review Round 1

```yaml
kind: rks-review
verdict: approved
```

- 类型：Task Unit 结果快速评审（独立评审者，未参与实现）；准则：reviewing-work Task Unit + Code，局部范围。
- 对象：Task Unit Contract Revision 1、`## Result`（Outcome: done）；基线 HEAD `08f4bc65e` 之上的全部未提交改动（6 个修改文件 + `Abstractions/Sessions/Lifecycle/`、`Application/Sessions/Lifecycle/`、`Commands/ICommandSessionDeparture.cs`、`Protocol/Game/SessionDeparture/` 与两处新测试目录）。未跟踪的 `TASK-03.md` 是下一单元的计划文件，不属于本单元改动，不应并入 TASK-02 的提交。
- 治理来源：`../plan.md`「共享契约」；`../spec.md` RQ-004～RQ-006、AC-004～AC-006；`../TaskContract.md` Constraints（D9/D10）；对照现状 `SelectCharacterLifecycleServices.cs`（`CleanupAsync`、`DepartRoomAsync`、`SettleStepAsync`）、`CommandSelectedSessionCleanup.cs`、`CleanupNotificationStages.cs`、`OnlineUserConnectionObserver`／`GameReturnToSelectionCommand` 的调用方式。

### 复核结果

- `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
- `Category=Unit`（`PVF_ARCHIVE_PATH` 已设）：Application 1312、Protocol 1074、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1，全部通过。
- `Sessions.Lifecycle`、`SessionDeparture`、`SessionDepartureCharacterizationTests`、`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`：除两项基线失败外全部通过。`Every_member_of_the_listed_types…`（8 个未分类成员）和普查违规持有者（14 个）都与 `verification/baseline.md` 逐名一致，没有出现新的离开类型。

### 结论依据（按评审重点）

- **能否原样表达旧 18 步**：
  - 塔：持久步 `LeaveAsync` 提交后，用 `Then` 登记交给 sink 的一步。步骤失败时，后续步随失败一起丢弃，与旧「`Changed` 才交 sink」一致。
  - 决斗：离座步提交后，用 `Then` 进入结算步；结算步失败时由 `Failed` 处理：
    - 普通失败：记日志，返回 false，再用 `Then` 交 sink；
    - 结果不确定：用 `Then` 交 sink，返回 true；
    - sink 逐个作为后续步，各自独立失败，失败汇总进同一个 `SessionDepartureFailure`。
  - `Then` 深度优先，保持旧的「紧接本步」时点。上述映射在接口上都能写出。
- **采样只读且早于任何改动**：`CaptureAsync` 先让全部参与者采样，之后才执行任何动作。采样失败只计入该参与者，不阻止其他参与者；`Affected` 在采样结束时冻结。命令层在两段之间建立足迹，所有者取 `plan.Owners`。
- **事务禁止**：
  - 采样、动作和 `Failed` 都在 `ForbidParticipantTransactions` 标记内运行。
  - 编排方先 `Begin()`，再设标记，并在标记外提交。
  - `Begin` 的禁止判据先于写断言；生产中 `Begin(readOnly)` 只有 `CommandWorkUnits` 使用，因此经工作单元的路径同样被拒。
  - `BeginSnapshot` 与 `AmbientStoreAccess` 的只读或易失写路径不受影响，有用例覆盖。
- **活动事务内调用**：`CaptureAsync` 和 `DepartAsync` 都先检查有无活动事务，失败时尚未采样、也没有任何改动（有用例）。命令层在门禁之后才进入编排，失败时 `EndSelectedSessionCleanup` 与 `Failed` 成对执行。
- **失败步**：先回滚，关闭上下文，丢弃其通知和后续步，再在新的上下文中调用 `Failed`。已结束的上下文再 `Notify`／`Then` 会抛错。仅回滚（rollback-only）也计为失败。
- **交付**：
  - 按段顺序迭代，而不是按槽位；
  - 首段有内容时为 Required，之后为 BestEffort，首段失败会跳过后续（有发件箱记录用例）；
  - 无投影的通知类型在登记任何内容之前整体拒绝。
- **结构测试**：生产扫描与 9 个反例共用同一谓词 `Violations`，另有合规正例作为对照；反例覆盖泛型参数、`Lazy`、基类字段。两张表各只有一个定义处，由反射检查加反例把关。编排方、交付入口和命令层能力的构造参数被逐项固定。
- **单例与事务开启点**：编排方和交付入口的字段都不可变；`DomainTransactionScope` 新增的 AsyncLocal 落在既有 R061 豁免内，理由已同步更新；`SettleAsync` 已登记到 `ScopeBeginSites`；没有新增 `new DomainTransaction(`。
- **Result 列出的偏差**：6 项都有理由，没有削弱共享契约。不在采样中传取消令牌，与旧 `SettleStepAsync` 一致；交付异常并入失败汇总、无投影时整体拒绝，都比契约更严格。

### 非阻断提示（交给 T-004／T-005 留意，不要求本单元修改）

1. `Then` 的后续步固定沿用本槽位的事务策略。塔和决斗的 sink（只向内存队列入队）因此会各自在一笔空的持久事务中运行，每次多开关一个发件箱单元。语义上无害；如果 T-004 想避免，可以把 sink 改为投影，或为后续步增加策略选项。
2. 参与者标记不像环境事务那样带「已结算即视为无」的判定。参与者内部如果未抑制 ExecutionContext 流就启动脱离的计时器或任务，该任务会永久继承禁令。仓内的惯例是 `SuppressFlow`（例如 `DungeonCardPresentationCoordinator`），所以风险低；T-004 迁移时注意不要在动作内直接启动脱离任务。
3. 投影按通知的精确运行时类型匹配。同区他人段要把商店关闭和离场合成一条 `SessionCleanupAnnounced`，两者必须是同一个具体通知类型（带种类区分），不能用基类加多个子类型。
4. 仅回滚的步计为失败，比旧 `SettleStepAsync` 严格。已核对 `RequireRollback` 的现有调用方，没有一个属于 18 步涉及的领域服务；T-004 若引入新的调用方，需要保持这一点。
