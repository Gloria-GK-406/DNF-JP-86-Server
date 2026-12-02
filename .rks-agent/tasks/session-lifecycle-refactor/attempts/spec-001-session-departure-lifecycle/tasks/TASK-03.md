# TASK-03 — 顶替改为独立离开

## Task Unit Contract

- Revision: 1
- Outcome and references: 选角准备不再把旧会话清理并入新会话准备事务：预检单元 → 旧会话离开（单元外，独立提交）并立即交付其离开通知 → 复核连接代次 → 选中单元；选中单元失败后，在单元回滚之后对新会话执行离开。覆盖 RQ-003、RQ-009(c)／AC-003；Plan T-003。本步仍调用旧清理能力（不传单元），T-005 再切到离开编排。
- Owned boundary: `GameSelectCharacterCommand.cs`、`SelectedCharacterStages.cs`（`PreparedSelectedCharacterSession` 与 `SelectCharacterPhaseFailure` 中只为携带清理计划存在的成员可删除；`SelectCharacterPhaseFailure` 本身保留）；受影响的测试与测试驱动（`SelectionStageBehaviorDriver.cs`、`SelectCharacterLifecycleTests*.cs` 等）；新增 AC-003 测试。
- Required checks: Release 构建零警告；TASK-01 表征测试全部通过且断言未改；选角相关测试类（`SelectCharacterLifecycleTests`、`SelectCharacterAcceptedTranscriptTests`、`SelectionWorkflowCurrencyTests`）通过；`Category=Unit` 全绿。
- Dependencies: TASK-01
- Result review: required — 改变持久写的提交时点（行为变更 c）与选角失败分支，A21 入场帧与失败关闭行为由多处测试共同把关，任一遗漏的失败分支都可能留下未释放的选中会话。

## Detailed Plan

1. 拆分 `PrepareSessionAsync`：
   - 单元 `PrepareSelectedCharacterSession`（名称保留给选中单元以减少台账差异）之前新增预检单元（例如 `PreflightSelectedCharacterSession`）：连接代次校验、`preparation.PreflightAsync`、`ToWireUserId` 校验。频道准入拒绝在此抛出，旧会话不受影响（与今天一致：拒绝发生在清理之前）。
   - 单元外：`previous = selectedSessions.Find(accountId)`。同连接：`cleanup.CleanupAsync(execution, previous, includeOwner: true)`（不传单元），成功后立即 `DeliverCleanupAsync`；失败：投递其计划（失败忽略）、`ReleaseExact(previous)`、抛 `SelectCharacterPhaseFailure`（关闭本连接）。跨连接：先把 `previous.ConnectionId` 记入待关闭；`CleanupAsync(includeOwner: false)`，finally `ReleaseExact(previous)`；成功后立即投递；失败：投递其计划、抛 `SelectCharacterPhaseFailure`（关闭旧连接与本连接，与今天外层 catch 的关闭集合一致）。
   - 选中单元：复核连接代次（今天 704-711 的条件）、创建会话身份、`Select`。
   - 选中单元失败（单元已回滚）：若新会话仍持有选中，单元外 `cleanup.CleanupAsync(session, includeOwner: true)` 并投递、finally `ReleaseExact(session)`；抛 `SelectCharacterPhaseFailure`（关闭集合同今天）。
2. `HandleAsync` 不再遍历 `prepared.CleanupNotifications`；`SelectCharacterPhaseFailure` 分支不再投递计划（已在步骤 1 投递）。删除因此无用的成员。
3. 检查测试驱动中镜像 `PrepareSessionCoreAsync` 的阶段处理器，按新结构调整（只改组织方式，不改断言含义）；记录被调整的测试与原因。
4. AC-003 测试：跨连接顶替与同连接换角色各一例，旧会话有需持久化的位置（TASK-01 harness 的事务观察型位置持久化），让选中单元失败（例如选中目录在 `Select` 时返回被顶替者或抛错的替身），断言旧会话位置持久化已提交、新会话未被选中、关闭集合与今天一致。

## Result

- Outcome: done
- Changed:
  - `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/GameSelectCharacterCommand.cs`：`PrepareSessionAsync` 拆为三步。
    1. 只读单元 `PreflightSelectedCharacterSession`：连接代次校验、`preparation.PreflightAsync`（频道准入拒绝在此抛出）、`ToWireUserId` 校验。
    2. 单元外 `DepartPreviousSessionAsync`：调用旧 `cleanup.CleanupAsync`，不传单元，各持久步骤独立提交。同连接时 includeOwner=true；跨连接时 includeOwner=false，并在 finally 中 `ReleaseExact(previous)`。成功后立即 `DeliverCleanupAsync`。失败时先释放旧会话，再投递其计划（投递失败忽略），然后抛 `SelectCharacterPhaseFailure`：同连接关闭本连接；跨连接关闭旧连接与本连接。
    3. 写单元 `PrepareSelectedCharacterSession`（保留原名）：复核连接代次、创建会话身份、`Select`。单元失败（已回滚）后，若会话已创建，就在单元外清理新会话（includeOwner=true），finally 中 `ReleaseExact`，再投递计划，最后抛 `SelectCharacterPhaseFailure`（关闭被顶替连接与本连接）。
    - `HandleAsync` 不再遍历清理计划；`SelectCharacterPhaseFailure` 分支只收集关闭集合。删除 `PrepareSessionCoreAsync`。
  - `SelectedCharacterStages.cs`：删除 `PreparedSelectedCharacterSession.CleanupNotifications`、`SelectCharacterPhaseFailure.CleanupNotifications` 及其三参 `Create`；`SelectCharacterPhaseFailure` 本身保留。
  - 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/ReplacedSessionDepartureTests.cs`（AC-003，跨连接、同连接各一例）。
  - `SessionDepartureHarness.SelectAsync` 增加可选参数 `failSelection`：只给选角命令注入一个目录装饰，让 `Select` 真实选中新会话，但返回非空的被顶替者，使选中单元在旧会话离开之后失败。默认路径不变。
- Why：RQ-003、RQ-009(c)。旧会话离开不再并入新会话准备事务；离开通知在新会话准备之前登记；新会话准备失败不会回滚离开已提交的持久效果。
- 与重构前的对外差异（RQ-009(c) 本身之外的边角情形，供结果评审核对）：
  - 离开之后复核连接代次失败：跨连接时旧会话已经离开，所以关闭旧连接；本连接与过去一样不关闭。同连接时原样抛出，不关闭任何连接。重构前跨连接的复核发生在清理之前，因此不关闭任何连接。
  - 离开通知投递失败：现在抛 `SelectCharacterPhaseFailure`，关闭集合（本连接，以及跨连接时的旧连接）与过去一致。过去走通用 catch，由补偿新会话后关闭同一集合；现在新会话尚未创建，无需补偿。
  - 跨连接离开失败：不再对从未选中的新会话调用清理（过去这一调用受精确会话守卫，实际不产生作用），关闭集合不变。
  - 选中单元在提交阶段失败：现在同样进入「清理新会话并关闭」路径。过去走通用 catch，此时 `session` 为空，不补偿也不关闭（inventory §1.2 记为「未核实」）。
  - 同连接时选中单元失败或复核失败：旧会话的离开通知现在已经交付。过去复核失败时，这些通知会随单元回滚丢失。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release`：0 警告，0 错误。
  - `SessionDepartureCharacterizationTests` 11/11 通过，测试文件无改动（`git diff` 为空）。
  - `ReplacedSessionDepartureTests` 2/2 通过。反证：把这两例与 harness 改动放到 HEAD（`3858b51dc`，旧实现）的 `git archive` 副本上运行，两例均失败（`Positions.Committed` 为空，说明位置持久化随选角单元回滚）。
  - `SelectCharacterLifecycleTests`、`SelectionWorkflowCurrencyTests` 全过（Application 中按这几个类过滤共 51 例通过）。
  - `SelectCharacterAcceptedTranscriptTests` 14/15 通过。失败的 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline`（Frame 13 哈希不符）在 HEAD 的 `git archive` 副本上同样失败。该测试只经过状态消息工厂与编码器，不经过选角命令，也不带 `Category=Unit`，属于既有失败，与本 Task 无关。
  - `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`：全部通过（Application 1314、Protocol 1074、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）。
  - 三项非 Unit 守护：仍是基线中同样 3 个用例失败（`GameplayWriteEntryTableTests`、`ItemLifetimeSourceTests`、`GameplayStateCensusTests`）。本 Task 未新增状态持有者、写入口成员或原始期限比较。

### 被调整的既有测试与原因

1. `SelectCharacterLifecycleTests.SelectionUnits.ReadOnlyAsync` 的单元名白名单加入 `PreflightSelectedCharacterSession`。原因：新增的只读预检单元会被该夹具当作未知单元拒绝。没有任何既有断言改动。`DispatchedCommands` 断言仍只含一次 `PrepareSelectedCharacterSessionStage`，它由保留原名的选中单元映射而来。
2. `SelectionStageBehaviorDriver.PrepareSelectedCharacterSessionStageHandler.HandleAsync` 从已删除的 `PrepareSessionCoreAsync(context, null, …)` 改为调用 `PrepareSessionAsync(context, …)`。原因：镜像旧结构的入口已经不存在。该处理器在测试中只用于提供依赖（`RecordingCommandBus.Dependencies`），其 `HandleAsync` 没有被任何测试调用，所以没有断言受影响。
3. `SessionDepartureHarness.SelectAsync` 增加可选的失败注入参数。原因：AC-003 需要让选中单元失败。已有调用不传该参数，行为不变；表征测试未改。

## Review Round 1

Independent Quick Review（新起的独立评审者，未参与实现）。

```yaml
kind: rks-review
verdict: approved
```

- 目标：Task Contract Revision 1；执行结果为当前 Result；自有改动为基准 `3858b51dc` 之上的未提交 diff（`GameSelectCharacterCommand.cs`、`SelectedCharacterStages.cs`、`SelectCharacterLifecycleTests.cs`、`SelectionStageBehaviorDriver.cs`、`SessionDepartureHarness.cs`）加新文件 `ReplacedSessionDepartureTests.cs`。
- 范围与准则：Task Unit 快速评审 + Code 准则，局部范围；治理依据为 spec RQ-003、RQ-009(c)、AC-003，子合同 SC-2、SC-3、SC-7，inventory-session §1.2、§1.3、§3.1。

### 核对结论

- 预检位置：只读单元 `PreflightSelectedCharacterSession` 完成代次校验、`PreflightAsync`（频道准入）和 `ToWireUserId`，之后才 `Find(previous)` 并离开。`PreflightAsync` 只读名册与准入，没有写入。`AdmissionRefusal_DoesNotSaveOrReleaseExistingDirtyLease` 通过，说明拒绝时旧会话保持选中、未关闭连接。
- 离开位置：`DepartPreviousSessionAsync` 调用 `CleanupAsync` 时不传单元，与 `CompensateAsync` 的独立提交方式相同；成功后先 `DeliverCleanupAsync`，再进入选中单元，所以离开通知登记在新会话准备之前。执行器没有单元重试，选中单元的闭包被捕获后不会重复执行。
- 失败分支的释放与关闭集合（逐支与 HEAD 对照）：
  - 同连接离开失败：`ReleaseExact(previous)` → 投递计划（失败忽略）→ 关闭本连接。与旧实现相同。
  - 跨连接离开失败：在 finally 中释放旧会话，关闭旧连接和本连接。与旧实现相同；新会话从未选中。
  - 离开通知投递失败：关闭集合与旧通用 catch 相同；旧会话已由清理尾步（跨连接时另有 finally）释放，新会话未创建。
  - 离开后复核失败：同连接时不关闭，与旧实现相同；跨连接时关闭旧连接。新会话不存在，无残留选中。
  - 选中单元失败或提交失败：`session` 非空时，在单元外清理，finally 中 `ReleaseExact(session)`，再关闭被顶替连接和本连接。
  - 结论：没有找到会留下仍持有选中的会话或漏关连接的分支。
- 对外差异的归类：Result 所列五项都可归入两类。第一类是 RQ-003 强制的「先离开，后复核与选中」顺序的直接结果，属 RQ-009(c)：跨连接复核失败时关闭已离开的旧连接；同连接复核失败时离开通知已交付。第二类与 SC-3「顶替拒绝新会话并关闭连接」一致，或关闭集合不变：投递失败、跨连接离开失败，以及提交失败时改为清理并关闭（旧实现在这里会让新会话留在目录中）。没有与表征测试冲突的项，不构成未授权变更。
- 表征测试：`git diff` 不涉及 `SessionDepartureCharacterizationTests`；harness 只增加默认关闭的 `failSelection` 参数。两处既有测试的调整只是单元名白名单和已删入口的改名，没有改动断言。
- AC-003：两例断言了旧会话的位置持久化已提交且无回滚、同区他人收到离场且没有收到到达、新会话已释放、关闭集合正确。评审者在 HEAD 的 `git archive` 副本上放入新测试与 harness 后复跑，两例都失败（`Assert.Single()`：`Committed` 为空），与 Result 的反证一致。
- 复跑结果：Release 构建 0 警告 0 错误；上述类加 `SelectionLifecycleProtocolCommandFlowTests` 共 56 例通过；`Category=Unit` 全绿（Application 1314、Protocol 1074、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）；`SelectCharacterAcceptedTranscriptTests` 14/15。

### 非阻断事项（交控制器处置）

1. AC-009 要求 spec-result 逐项列出行为变更。建议控制器把本 Task 的边角差异作为 RQ-009(c) 的附带结果写入 spec-result：跨连接复核失败关闭旧连接；同连接复核失败时离开通知已交付；提交失败时改为清理新会话并关闭（修复旧实现中新会话残留选中的问题）。
2. Result 的差异清单漏了一项：选中单元失败后，新会话清理的持久步骤改为独立提交，不再随单元回滚。新会话尚未入世界，实际没有持久效果（AC-003 中只有旧会话一条位置提交），但应在上一条中一并说明。
3. Required check 中的 `SelectCharacterAcceptedTranscriptTests` 未全部通过。失败用例 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 是只经过消息工厂的同步测试，与本改动无关，在 HEAD 上同样失败；但 `verification/baseline.md` 没有记录它，建议补记为既有失败，以免完成核验时被误判。
