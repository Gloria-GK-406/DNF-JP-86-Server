# TASK-03 — 进入机制：契约、槽位表、上下文与编排方阶段执行器

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增进入机制并独立测试，暂不接入选角命令。机制包括：
  - 参与者契约、槽位与唯一槽位表、上下文；
  - 编排方的发布前阶段执行器与发布后阶段执行器；
  - 登记扩展方法；
  - 结构守护。

  覆盖 Spec RQ-003、RQ-005（AC-003、AC-005）；Plan T-003。
- Owned boundary:
  - 新增 `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/Entry/` 下的机制类型；
  - 允许把 `DomainTransactionScope.ForbidParticipantTransactions()` 由 internal 改为 public（仅可见性变化，供 Protocol 编排方使用）；
  - 新增测试 `Server/tests/Dfo.Server.Application.Tests/Sessions/Entry/`（或 Protocol.Tests 下同名目录）中的编排方测试与结构测试；
  - 不改选角命令与任何现有参与者以外的生产代码。
- Required checks:
  - Release 构建 0 警告；
  - 新测试通过；
  - `--filter 'Category=Unit'` 全绿；
  - TASK-01、TASK-02 的测试仍通过；
  - `python3 -B Tool/ProjectReferences/check.py` 通过。
- Dependencies: TASK-01、TASK-02
- Result review: required — 后续三个迁移单元都建在这个接口上。上下文接口或阶段语义选错，要到迁移单元才暴露，返工面覆盖全部参与者。

## Detailed Plan

以 Plan「位置与命名」一节为准，本节只补实现要点。

### 类型

- `SessionEntryStage`、`SessionEntryBoundary`（`Write`、`None`）、`SessionEntryProtection`（`None`、`Recipient`、`Session`）、`SessionEntrySlotOwner`（`Participant`、`EntryBody`）。
- `SessionEntrySlot`：sealed class，按引用比较，带上述属性与 `Tolerant`。
- `SessionEntrySlots`：
  - `Ordered` 按 Plan 初版顺序列出全部槽位，包括 `EntryBody` 槽位；
  - 一致性规则在类型初始化时自检：阶段单调不减；`Write` 边界只出现在发布后阶段；`Tolerant` 只与 `Write` 同时出现；`EntryBody` 槽位不得 `Tolerant`。
- `ISessionEntryParticipant`：`Slot`、`EnterAsync(ISessionEntryContext, CancellationToken)`。
- `ISessionEntryStep`：`Then` 交出的后续写步骤，带单元名（补票沿用注册名）。
- `ISessionEntryContext`，成员见 Plan：
  - 越阶段访问抛 `InvalidOperationException`，例如快照前读 `Snapshot`、写槽位访问 `Outbox`；
  - `Frames` 的缓存与立即两种模式由编排方按当前槽位切换。
- `SessionEntryRefusal`：业务拒绝（错误码与提示文本），由编排方转成拒绝帧对。
- `SessionEntryParticipantRegistration.AddSessionEntryParticipant<T>()`：与副本离开同形，`TryAddEnumerable` 单例。

### 编排方 `SessionEntryCoordinator`

构造函数先只依赖本单元用得到的机制：参与者集合、`ICommandWorkUnits`、`DomainTransactionScope`、`ISelectedSessionDomainService`、`IGameCommandOutbox`、`ICommandProjections`、`ILogger`。其余机制依赖在后续单元按需加入，最终清单由 TASK-07 的结构测试锁定。

构造时有三项检查：

- 拒绝槽位不在 `Ordered` 中的参与者；
- 拒绝登记到 `EntryBody` 槽位的参与者；
- 按槽位排序参与者；同一槽位内按登记顺序执行，但不得依赖这个顺序。

暴露两个阶段执行入口，由后续单元的命令调用；签名可按实际需要调整，语义不变：

- **`RunPrePublicationAsync(execution, state, bodyFrames, ct)`**：
  - 在 `units.WriteAsync(execution, new("PrepareSelectedCharacterEntry", []), …)` 一笔事务内，按槽位顺序执行三段：快照前参与者 → 快照读取委托（由调用方提供，TASK-05 接入准备服务）→ 快照后参与者。
  - 遇到 `EntryBody` 槽位时，向本体帧提供者（委托或小接口）取该段帧，放入缓存。
  - 参与者调用 `Refuse` 时，以专门异常回滚整笔事务，由调用方转成拒绝处理。
  - 事务提交后，按缓存顺序重放全部本人帧登记。
- **`RunPostPublicationAsync(execution, state, ct)`**：
  - 按槽位顺序执行发布后参与者。每个槽位之前做当前性检查，沿用现状的 `IsSelected` 语义，不满足即抛错。
  - 写槽位：按保护策略构造单元声明，`Recipient` 与现状 `TicketRecipient` 相同，`Session` 为 `new(session, null)`。非容忍槽位用 `WriteAsync`。容忍槽位用 `WriteResultAsync`：参与者 `Decline` 或抛出非取消、非不确定的异常时 `RequireRollback`，记日志、丢弃其缓存帧并继续；提交回滚时同样处理。提交后重放该参与者缓存的本人帧与他人通知，再按顺序执行它 `Then` 的后续步骤，每步一笔事务。
  - 无事务槽位：参与者调用包在 `ForbidParticipantTransactions()` 中，帧立即登记，`Outbox`／`Projections` 可用。
  - 任一非容忍失败直接抛出，其后的参与者不再执行（RQ-007）。

### 测试

**编排方测试**用测试参与者与计数式工作单元替身，覆盖以下各项：

- 发布前恰好一笔写事务，覆盖全部发布前参与者；
- 发布后写槽位各一笔，无事务槽位零笔，`Then` 每步一笔；
- 缓存帧在提交后按槽位顺序登记，失败回滚时不登记；
- 无事务参与者的帧立即登记，他人通知按完成顺序登记；
- `Refuse` 回滚整笔事务；
- `Decline` 只回滚本参与者并继续；非容忍失败停止后续；
- 未知槽位与 `EntryBody` 槽位登记被拒绝；
- 越阶段访问上下文抛错。

**结构测试**仿照 `SessionDepartureStructureTests` 与 `DungeonDepartureStructureTests`：

- 枚举 `ISessionEntryParticipant` 与 `ISessionEntryStep` 的实现，拒绝其构造参数或字段（沿类链）触及 `ICommandWorkUnits`、`DomainTransactionScope`、`IDomainTransactionAccessor`、`IGameCommandOutbox`、`ICommandMessageOutbox`、`ICommandProjections`、`IOutboundOrdering`、`GameplayOutboxes`；
- 配违规反例，并以测试自己的合规参与者证明扫描非空；
- 「槽位只定义在一处」：生产程序集中 `SessionEntrySlot` 实例只由 `SessionEntrySlots` 创建，配第二张表的反例；
- 编排方构造参数中没有具体功能类型。本单元先断言清单，TASK-07 更新为最终清单。

## Result

- Outcome: done

### Changed

新增（机制，未接入选角命令）：

- `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/Entry/SessionEntrySlots.cs`：`SessionEntryStage`、`SessionEntryBoundary`、`SessionEntryProtection`、`SessionEntrySlotOwner`、`SessionEntrySlot`（按引用比较，含 `UnitName`）、`SessionEntrySlots`（`Ordered` 按 Plan 初版顺序 47 个槽位；`Inconsistencies` 自检，类型初始化时不一致即抛错；`OrderOf`）。
- `.../Entry/ISessionEntryParticipant.cs`：`ISessionEntryParticipant`、`ISessionEntryStep`、`ISessionEntryContext`、`ISessionEntryFrames`、`ISessionEntryBody`、`SessionEntryRefusal`（含 `Frames` 拒绝帧对）、`SessionEntryRefusedException`。
- `.../Entry/SessionEntryState.cs`：一次进入的状态，由固定步骤与编排方记录。
- `.../Entry/SessionEntryCoordinator.cs`：编排方与三个阶段执行器。发布后写槽位（含 `Then` 步骤）提交之后、应用快照替换与登记缓存帧之前，再做一次当前性检查（评审补充，与发布前对称，对应现状遗迹、任务、宠物在提交与发帧之间的 `EnsureCurrent`）。
- `.../Entry/SessionEntryParticipantRegistration.cs`：`AddSessionEntryParticipant<T>()`（`TryAddEnumerable` 单例）。
- `Server/src/Dfo.Server.Application/Transactions/IParticipantTransactionFence.cs`（见「偏离」）。
- 测试：`Server/tests/Dfo.Server.Application.Tests/Sessions/Entry/SessionEntryCoordinatorTests.cs`、`SessionEntryStructureTests.cs`。

修改：

- `DomainTransactionScope`：实现 `IParticipantTransactionFence`，`ForbidParticipantTransactions()` 由 internal 改为 public，注释补上进入编排方；行为不变。
- `CommandDispatchingExtensions`：把 `IParticipantTransactionFence` 转发注册到同一个 `DomainTransactionScope` 单例。

### Why

**偏离：事务栅栏改为公开接口。** 合同只允许把 `ForbidParticipantTransactions()` 改成 public，但 `DomainTransactionScope` 整个类是 internal，Application 也没有对 Protocol 的 InternalsVisibleTo，只改方法可见性对 Protocol 不起作用。把类公开又会连带 `DomainTransactionLease` 等 internal 类型（不一致可访问性）。因此新增最小的公开接口 `IParticipantTransactionFence`（只有这一个方法），由 `DomainTransactionScope` 实现并转发注册。编排方依赖它而不是 `DomainTransactionScope`；结构守护把它也列入参与者禁止持有的边界。语义与合同一致：编排方在每次参与者调用外加栅栏。

**上下文接口形状**（后续单元接入点）：

- 读：`Connection`、`Account`、`RosterIndex`、`Channel`、`SendsTrailingFrames`（全阶段）；`Session`（准入以外）；`Character`（仅快照前）；`Snapshot`（快照后与发布后）；`Publication`（仅发布后）。
- 改：`ReplaceCharacter`（仅快照前，TASK-05 副本效果恢复用）；`Replace(SelectCharacterResult)`（快照后与发布后，补货、任务同步、宠物复活用；写槽位中提交后才生效，容忍槽位回滚则丢弃）；`SkipRosterRefresh`（仅准入）；`DemandCurrent`（调 `execution.Request.DemandCurrent()`，热键激活用）。
- 失败与续步：`Refuse(SessionEntryRefusal)` 只在发布前；`Decline(Exception)` 只在容忍写槽位；`Then(ISessionEntryStep)` 只在写槽位（含步骤自身，深度优先）。
- 帧：`Frames` 提供 `RegisterAsync(IGameServerMessage)`（按 CMD／NOTI 自身分类登记，未分类在交出时即抛 `InvalidDataException`）、`RegisterExplicitAsync(GameExplicitMessageDelivery)`、`NotifyAsync(audience, notification)`。发布前与写槽位中缓存，提交后按槽位顺序登记；无事务槽位立即登记。方法是异步的，因为立即模式要等待发件箱。
- 直通：`Outbox`、`Projections` 只在发布后无事务槽位可用，是包了一层的适配器，参与者返回后再用即抛错。城镇刷新需要 `ProjectAsync` 的返回值，所以保留直通而不是只给 `NotifyAsync`。
- 越阶段、越槽位类型或参与者返回后访问，一律抛 `InvalidOperationException`。

**阶段执行器签名**：

```csharp
ValueTask RunAdmissionAsync(CommandExecutionContext execution, SessionEntryState entry, CancellationToken ct);
ValueTask RunPrePublicationAsync(CommandExecutionContext execution, SessionEntryState entry,
    Func<ActiveCharacterState, CancellationToken, ValueTask<SelectCharacterResult>> readSnapshot,
    ISessionEntryBody body, CancellationToken ct);
ValueTask RunPostPublicationAsync(CommandExecutionContext execution, SessionEntryState entry,
    ISessionEntryBody body, CancellationToken ct);
```

其他取舍：

- **增加了准入执行器**。槽位表含准入阶段（`RosterRefreshVeto`），若没有执行入口，登记到准入槽位的参与者会被构造期接受却永远不执行。它不开事务、不允许帧，只能 `SkipRosterRefresh`。
- **`SessionEntryState`**：命令（以及后续的编排方固定步骤）用 `Select(session, character)`、`Prepare(snapshot)`、`Publish(publication)` 记录固定步骤的结果。TASK-04 迁移时发布前仍在命令里，命令先 `Prepare`、`Publish` 再调发布后执行器；TASK-05 起改由 `RunPrePublicationAsync` 写入快照。参与者看不到这个类型。
- **本体帧**：用小接口 `ISessionEntryBody.WriteAsync(slot, entry, frames, ct)`，由编排方把缓存或立即模式的帧接收器交给它。本体自己决定用分类登记还是显式投递（现状进入批逐帧分类，补充帧、尾部装备锁、增值服务用显式投递），也自己按 `SendsTrailingFrames` 决定是否输出。TASK-05 的工厂实现这个接口即可。发布前与发布后执行器都需要它，因为两个阶段都有本体槽位。
- **写槽位单元名**：放在槽位上（`UnitName`），沿用现状名：`RecoverDarkElfRuinsRewards`、`SynchronizeSelectedCharacterQuests`、`ReviveSelectedCharacterPet`、`RecordGuildAttendance`、`GuildDailyContribution`、`guild-volunteer-projection`。补票步骤的单元名取自 `ISessionEntryStep.UnitName`，即注册中的 `SelectionWorkUnitName`。
- **当前性检查**：发布前与发布后，每个有工作的槽位（含本体槽位）之前都检查 `IsSelected`，不满足抛 `"Selected session is no longer current."`。发布前事务提交后、登记缓存帧之前再检查一次；发布后每笔写单元（参与者或 `Then` 步骤）提交后、应用快照替换与登记帧之前也检查一次，不满足则帧不登记、替换不生效、后续步骤与参与者不执行，已提交的写入保留（由断线离开收拾）。没有参与者的槽位不检查。
- **容忍槽位**：参与者 `Decline`，或抛出非取消、非不确定的异常，都 `RequireRollback(cause)`；`CommitRolledBack` 同样处理。处理方式是记 Warning、丢弃缓存帧、不应用快照替换、不执行它的 `Then` 步骤，然后继续。容忍槽位里某个步骤失败，同一参与者其后的步骤不再执行。取消或不确定异常照常抛出。
- **拒绝**：`Refuse` 只记录；参与者返回后，编排方在事务内抛 `SessionEntryRefusedException`，整笔回滚，异常的 `InnerException` 为拒绝原因。调用方（TASK-05／06）用 `Refusal.Frames` 登记拒绝帧对并关闭连接。参与者若记录拒绝后又自行抛出，以它抛出的异常为准。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`：0 警告、0 错误。
- 新测试（`FullyQualifiedName~Sessions.Entry.SessionEntry`）：51 通过（评审补充后）。
  - 编排方测试覆盖：发布前一笔事务；帧在提交后按槽位顺序登记（本体段与功能帧交错，批次读补货前快照，补充帧读补货后快照）；失败与拒绝整笔回滚、不登记；发布后写槽位各一笔，含 `Recipient`／`Session` 声明；无事务零笔；`Then` 每步一笔；非容忍步骤失败即停止；无事务参与者立即登记；`Decline`、抛出、提交回滚只回滚本参与者、记日志并继续；取消仍终止；非容忍失败终止其后参与者；会话不再当前即终止；写槽位提交期间会话被顶替时不登记其帧、不应用替换、不执行后续步骤并终止；写槽位快照替换只在提交后生效；准入；未知槽位与本体槽位登记被拒；上下文成员按 6 类槽位的可用性矩阵；参与者返回后上下文、帧、直通发件箱均拒绝；参与者自开事务被拒。
  - 结构测试覆盖：禁止注入扫描（生产为空），带 11 个违规反例与非空扫描；槽位只在一处定义，静态成员与 IL `newobj` 两种扫描都有第二张表和构造槽位的反例；槽位表一致且按阶段排序，6 种不一致反例；编排方构造参数清单。
  - 变异检查：去掉栅栏，或把发布前缓存改成立即登记，有 6 个测试失败（已还原）。
- `dotnet test ... --filter "Category=Unit"`：全绿（评审补充后重跑）。Application 1497、Protocol 1144、Host 25、Networking 28、Infrastructure 23、HttpApi 1、Pvf 37。
- TASK-01／02 测试：`SessionEntryCharacterizationTests`、`SessionEntryDepartureEndStateTests`，加上 `SelectionLifecycleWholeCommandTests`、`SessionDeparture*`、`DungeonDeparture*`、`CommandHandlerArchitectureTests`：Application 226、Protocol 77 全部通过。线级 `SessionEntryWireCharacterizationTests`、`SessionEntryRerunWireTests` 带 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2 项通过。
- `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目，32 条直接引用）。

### Remaining

- `DomainTransactionScope.Begin` 被栅栏拒绝时，报错文本仍是 `"A session departure participant cannot open a transaction."`，进入参与者触发时文本会提到「离开」。评审已决定留到阶段 7 处理。
- `TicketRefill` 写槽位：现在参与者本体也占一笔单元（`RefillOnlineTickets`），只交出 `Then` 步骤，比现状多一笔空写单元。评审已决定改用「只交步骤」形态，由 TASK-04 实现。
- 编排方构造依赖目前是 8 项：参与者集合、工作单元、栅栏、在线用户、选中目录、游戏发件箱、投影、日志。TASK-07 更新为最终清单。
- 文档（`Document/GameplayExecution.md`、`ProtocolCommands.md`）未更新：机制尚未接入，留给接入单元或 TASK-07。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。
  - 评审者自跑构建、`Sessions.Entry` 50 项、相关机制测试 276 项与 `check.py`，全部通过。
  - 核对了容忍语义：只返回 `Returned`／`CommitRolledBack` 两种结果，判断覆盖完整。
- 主控决定：
  - 接受 `IParticipantTransactionFence` 偏离（只能收紧执行流，依赖方向 Protocol→Application）；
  - 补票与有条件的写参与者改用「只交步骤」形态，在 TASK-04 实现，不留空单元；
  - 栅栏报错文本中性化留到阶段 7。
- 采纳的不阻断建议（提交前已补）：发布后写槽位提交之后、登记帧之前做当前性检查，新增对应测试，共 51 项通过。
- 转交后续：
  - 容忍槽位会吞掉栅栏与越界异常。阶段 7 改用专用异常类型，并在容忍路径排除；TASK-07 记入注意事项。
  - TASK-05 的拒绝判定条件、拒绝异常的包装、本体实现纳入守护，已写入 TASK-05 计划。
