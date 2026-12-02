# TASK-07 — 收缩依赖、删除旧路径与豁免、重跑依据

## Task Unit Contract

- Revision: 1
- Outcome and references: 完成以下收缩与清理，覆盖 Spec RQ-004、RQ-006（依据表）、RQ-008（AC-004、AC-006、AC-008）；Plan T-007。
  - 选角命令构造依赖只剩编排方，构造函数不 `new` 任何对象。
  - 命令处理器守护：
    - 删除 `IEnumerable<OnlineTicketRefillRegistration>` 豁免，并把它加入拒绝用例；
    - 为编排方加具名豁免，配反例与许可用例；
    - 若入场帧工厂、尾帧开关、彩票实验开关三项已无命令处理器注入，删除它们的豁免，改列入拒绝用例，并说明理由。
  - 进入结构测试把编排方构造参数锁定为最终机制清单。
  - 删除残留的旧类型与测试替身。
  - 产出重跑依据表与两张归属清单的草稿，供 spec-result 使用。
- Owned boundary:
  - Protocol 选角切片与 `Entry/`；
  - `CommandHandlerArchitectureTests`；
  - 进入结构测试；
  - 残留测试替身；
  - 本 Task 文件中的依据表。
- Required checks:
  - 全部 Required checks 同 TASK-04；
  - 全量（含 PVF）失败身份是基线子集；
  - `git grep` 证明 AC-007、AC-008；
  - `python3 -B Tool/ProjectReferences/check.py` 通过。
- Dependencies: TASK-06
- Result review: required — 守护豁免与结构锁定是对后续开发的约束，写错会放行错误注入或误拦合法改动。

## Detailed Plan

1. **命令**：选角命令只注入编排方，`HandleAsync` 一行转交。
2. **守护**：
   - `CommandHandlerArchitectureTests` 的豁免表：删除补票集合，新增编排方（理由：只执行已登记参与者的固定入场阶段，不授事务、发件箱或任意调度）；
   - `ATypeOutsideTheVocabularyIsRefused` 加入补票集合；许可用例加入编排方；
   - 被移出的三项豁免同样处理。
3. **结构测试**：
   - 编排方构造参数等于最终机制清单：参与者集合、工作单元、事务作用域、在线用户查询、频道解析、选中目录、会话离开、游戏发件箱、投影、连接关闭、准备服务、入场发布服务、入场帧工厂、尾帧开关、日志，以实际为准；
   - 清单中不得出现具体功能类型，以反射检查命名空间或类型归属。
4. **清理**：`git grep` 确认不再有引用后，删除以下残留：
   - `PreparedSelectedCharacterSession`、`SelectedCharacterPvpPublication` 等不再使用的记录类型；
   - 测试中只为旧单元名或旧阶段存在的映射与替身。
5. **状态普查（阻断 SC-8）**：`GameplayStateCensusTests` 比基线多出 `OnlineTicketRefillEntryParticipant`、`SessionEntryCoordinator`、`UsageQuotaEntryParticipant` 三个持有者，由 TASK-03／04 引入。要让它们不再持有可变状态，例如改用不可变集合，或不在单例字段中缓存。不得为它们列豁免。完成后这项守护的失败明细须与基线逐项相同。
6. **前序遗留**：
   - 夹具栅栏前提写入注释（TASK-04 评审）；
   - 步骤槽位上不再使用的 `UnitName`；
   - `SelectedCharacterStages.cs` 中只剩测试在用的类型；
   - `LotteryCounterExperimentOptions` 守护豁免；
   - 容忍失败的重复日志：保留参与者原文日志，把编排方那条降为 Debug，或说明保留两条的理由。
7. **TASK-06 遗留**：
   - 守护：`ISessionEntryBody`、`SelectCharacterDeliveryOptions` 若已无命令处理器注入，移出豁免并列入拒绝用例；编排方的豁免理由补上「执行选角固定步骤」；
   - 编排方构造清单锁定为 TASK-06 后的最终机制清单（15 项），并加反射检查，确认清单中没有具体功能类型；
   - 补一例「发布」固定步骤本身失败的注入用例（可选，评审建议）；
   - 删除 `SelectionStageBehaviorDriver` 中只为旧阶段存在的承载式处理器与映射，前提是 `git grep` 证明无人使用。
   - 文档不在本单元范围：按根控制器指示留到阶段 7。只在 Remaining 中列出现行文档里已失效的语句，例如补偿、选角只许补票注册、准备服务写入。
8. **依据表**：按现状 §1.2 每一步与准备服务每项写入列出：新归属、阶段与边界、重跑安全依据（持久领取／幂等写／覆盖写／只读并交帧／内存覆盖写或幂等），以及证据（测试名，或「代码阅读」加位置）。固定步骤中的内存写同样列入：选中、`EnterWorld`、发布、热键激活、决斗就绪、容器绑定、代表切换消费。

## Result

- Outcome: done

### Changed

**状态普查（第 5 步，SC-8 阻断项）**：三个持有者改用不可变集合，不加豁免。

- `SessionEntryCoordinator.participants`：`Dictionary<SessionEntrySlot, ISessionEntryParticipant[]>` 改为 `FrozenDictionary<SessionEntrySlot, ImmutableArray<ISessionEntryParticipant>>`。
- `OnlineTicketRefillEntryParticipant.refills`：`OnlineTicketRefillRegistration[]` 改为 `ImmutableArray<…>`。
- `UsageQuotaEntryParticipant.Families`（静态）：`UsageQuotaFamily[]` 改为 `ImmutableArray<…>`。

**命令（第 1 步）**：TASK-06 已完成，本单元未改。`GameSelectCharacterCommandHandler(SessionEntryCoordinator coordinator)` 只有一个构造参数，构造函数不 `new` 任何对象，`HandleAsync` 一行转交 `EnterAsync`。

**命令处理器守护（第 2、7 步）**，`CommandHandlerArchitectureTests`：

- `IEnumerable<OnlineTicketRefillRegistration>` 的豁免早在 TASK-04 删除，拒绝用例中已有，本单元复核无误。
- 删除 `ISessionEntryBody`、`SelectCharacterDeliveryOptions`、`LotteryCounterExperimentOptions` 三项豁免，改列入 `ATypeOutsideTheVocabularyIsRefused`。
  - 理由：`git grep` 证明三者都已无命令处理器注入。本体与尾帧开关只由编排方持有；彩票开关只由 `LotteryCounterEntryParticipant` 持有。编排方和参与者都不是命令处理器，所以不需要豁免。
  - 同时把 `IParticipantTransactionFence` 列入拒绝用例：命令不得直接拿栅栏。
- 编排方豁免理由补为：「执行选角固定步骤，并按唯一槽位表执行已登记进入参与者的固定入场阶段，持有其事务边界与帧登记；不授CMD事务、发件箱或任意调度，不认识具体功能，不派发其它CMD」。
- 许可用例保留编排方，删除本体、尾帧开关和彩票开关。
- 反例：`ISessionEntryParticipant`、`IEnumerable<ISessionEntryParticipant>`（前序已有），以及上面新增的四项拒绝用例。

**进入结构测试（第 3、7 步）**，`SessionEntryStructureTests`：

- `The_coordinator_depends_on_no_feature`：构造参数精确等于 15 项最终机制清单，注释改为最终清单，删掉「TASK-07 替换」字样。15 项为：参与者集合、工作单元、栅栏、在线用户查询、选中目录、游戏发件箱、投影、频道、会话离开、连接关闭、准备服务、发布服务、入场本体、尾帧开关、日志。
- 新增 `The_coordinator_takes_no_feature_type`：封闭表检查。除选角切片（`Dfo.Server.Protocol.Game.SelectCharacter` 及 `.Entry`）和 Application 机制命名空间（`Commands`、`Transactions`）外，编排方的每个构造依赖类型都必须出现在两张具名表之一，并附理由：
  - `SharedWithParticipants`（固定步骤与参与者都用）4 项：选中目录、在线用户查询、频道、发布服务；
  - `FixedStepSeams`（只有固定步骤和阶段机制自用）4 项：`IGameCommandOutbox`、`ICommandProjections`、`ICommandConnectionClosures`、`ISelectCharacterPreparationDomainService`。

  Protocol 根命名空间不再整体放行，只放行表中的 `IGameCommandOutbox` 本身。另外拒绝三种情况：参与者集合以外的注册集合、参与者／步骤／本体本身、未列为共享的参与者依赖。

  两张表双向封闭，测试断言：
  - 每个表项都是当前构造参数；
  - 共享表的项确实也被参与者使用；
  - 自用表的项没有参与者使用；
  - 两表不相交。
- 新增 `A_feature_type_given_to_the_coordinator_is_named`，9 个反例：
  - 成就服务（参与者在用）；
  - `IAuctionHouseDomainService`（无参与者使用、也不在表中）；
  - 补票注册集合、补票注册；
  - 他切片投影、彩票开关；
  - 根命名空间的功能类型 `DespairClearRewardEncoder`；
  - 入场本体实现；
  - 离开编排方。
- 新增 `Only_a_write_slot_names_a_unit`，见下条。

**前序遗留（第 6 步）**：

- 槽位 `UnitName` 只属于写槽位。非写槽位传入单元名时，构造函数抛出 `ArgumentException`，其 `UnitName` 为 `null`。编排方在写槽位处取 `slot.UnitName!`。
- 容忍失败的重复日志：参与者自己 `Decline` 时，已用原文记了 Warning，编排方这条降为 Debug。异常未经参与者处理、或提交回滚时，编排方仍记 Warning，因为那时只有这一条日志。
- 夹具栅栏前提写入 `tests/Support/ProtocolAlgorithmFixture.cs` 默认栅栏处的注释：默认栅栏是一个新的作用域，不拦截测试自己作用域上开的事务；想测栅栏的测试须传入自己的作用域。
- `SelectedCharacterStages.cs` 改名为 `PublishedSelectedCharacterSession.cs`（`git mv`），只剩生产在用的 `PublishedSelectedCharacterSession`。删除 `SelectedCharacterPvpPublication`、`SynchronizedSelectedCharacterQuests`、`RevivedSelectedCharacterPet`，删除前 `git grep` 确认只有测试驱动在用。

**残留测试替身（第 4、7 步）**：

- `SelectionStageBehaviorDriver.cs`：
  - 删除 9 个承载式处理器：`Prepare…Session`、`CleanupExpired…`、`Prepare…State`、`ApplyDailyRefill…`、`Publish…`、`MarkPvpReady…`、`SynchronizeQuests…`、`RevivePet…`、`Compensate…`；
  - 删除 `CompensateSelectedCharacterSessionStage`、`CompensatedSelectedCharacterSession`；
  - 选角各阶段记录改为不带参数、不实现 `ISelectionStage<T>` 的观察令牌，并注释说明。
- `SelectCharacterLifecycleTests`：
  - `RecordingCommandBus` 直接接收 8 个服务，不再经承载式处理器，依赖列表顺序不变（夹具按「最后一个匹配」解析，见下方第 2 类第 1 条）；
  - 删除 `DepartAsync` 上记录 `CompensateSelectedCharacterSessionStage` 令牌的装饰器。该令牌没有任何断言读取。
- 保留的映射：`SelectionUnits` 中单元名到观察令牌的映射，以及令牌类型本身。它们仍被断言读取（例如 `Success_…` 的完整令牌序列、Tau 前后顺序），删除需要改写断言，超出「无人使用才删」的前提。

**可选项（第 7 步）**：新增「发布」固定步骤本身失败的注入用例 `SelectCharacterLifecycleTests.PublicationFailure_LeavesTheSessionInTheWorldForTheDisconnectAndClosesOnlyItsConnection`，在夹具发布替身上加 `failPublication` 开关。断言如下：

- 账本止于 `active`（EnterWorld）、`close`，发布之后的步骤都没有运行；
- 会话在世；
- 命令内没有离开；
- 只关闭本连接。

**测试改动（第 2 类，按新行为改断言）**：

1. `SelectCharacterLifecycleTests` 的夹具构造：等价改写。
   - 原来 `Dependencies` 经 `Field<T>` 从承载式处理器取出 `[preparation, expiredItems, inventory, inventory, sessions, sessionEntry, sessionEntry, quests, pets, departure]`，现在直接给出同序、去重的 8 个对象。
   - 夹具 `Argument` 取最后一个匹配；对重复的两类，原本就由后加的装饰对象胜出（`inventory` 先 `RemoveAll` 再加装饰，`sessionEntry` 后加装饰），所以去重不改变解析结果。
   - 去掉 departure 装饰器后，解析到的是同一个对象，原装饰只做记录。
   - 证据：该文件全部用例通过，断言未改。
2. `SessionEntryCoordinatorTests.A_declined_tolerant_participant_rolls_back_alone_is_logged_and_the_entry_continues`：
   - 原断言：编排方恰有一条 Warning，异常为 `cause`，消息含槽位名。
   - 新断言：编排方没有 Warning，恰有一条 Debug，异常为 `cause`，消息含槽位名。
   - `RecordingLogger` 增加 `Debugs`。
   - 理由：这是第 6 步日志收口的有意变化，参与者自己的 Warning 不在此测试范围。
   - 同文件中「抛出或提交回滚」的用例仍断言一条 Warning，未改，用来证明未经参与者处理的失败仍记 Warning。

受保护测试（6 个文件）测试体未改，`git diff` 为空。

### Why

- **普查**：普查规则把数组、`Dictionary` 计为可变状态，`Frozen*`、`Immutable*` 不计。三处在构造后都只读，换成不可变集合只是让类型表达这一事实，行为不变。不加豁免，符合第 5 步要求。
- **守护豁免**：豁免表只放命令处理器实际注入、且不是领域形状的类型。三项都不再被命令处理器注入，留在表里会放行后来者直接注入，所以移入拒绝用例。
- **封闭表**：精确清单只能锁住长度和顺序，说明不了「为什么不是功能」。改为封闭表后，选角切片与命令／事务机制之外的任何新依赖，都必须写进具名表并附理由；参与者已用的依赖只能进共享表。
  - 初版按命名空间与程序集放行，会漏过两类：没有参与者引用的 Abstractions 接口，以及根命名空间中的功能类型。评审指出后改为现状。
  - 这样即使有人一并修改清单，把功能服务加进编排方，也会被拦下，或者只能以一条明文理由进入评审视线。
- **日志**：参与者 `Decline` 是「我已处理并记录」的语义，编排方再记一条 Warning 只会重复告警。未经参与者处理的失败若降级，就会丢失唯一的告警。主控已接受降为 Debug。
  - 判别依据是与传给 `RequireRollback` 的对象做引用比较。核实 `CommandWorkUnits.WriteResultAsync`：业务回滚（`RequireRollback`）后返回 `Returned`（`Dfo.Server.Application/Transactions/CommandWorkUnits.cs:319-328,358`），此时 `failure` 就是被拒的那个对象；`CommitRolledBack` 只在提交本身失败时出现，其 `Cause` 是提交异常（`:336-348`），不会等于被拒对象。
  - 评审提到的「`CommitRolledBack.Cause` 与 `RequireRollback` 传入同一对象」与代码不符，注释按实际写成上述两条，见 `SessionEntryCoordinator.cs` 日志处。

### Checks

原始输出在 `.local-evidence/spec003-task07/`，不入库。

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误（`build-final.txt`，评审修改后重建） |
| `Sessions.Entry`（含结构测试） | 73/73 通过，9 个反例全部被拦下（`entry-structure.txt`） |
| `Category=Unit` | 全绿（评审修改后）：Application 1526、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1（`unit-final.txt`） |
| 未标 Unit 的 `SelectCharacterLifecycleTests`、`SelectionLifecycleProtocolCommandFlowTests` | 42/42 通过，含新增的发布失败用例（`lifecycle.txt`） |
| 三项非 Unit 守护 | 3 个失败，身份与基线相同，明细逐项相同（`guards-final.txt`、`census-holders.txt`）：<br>- `GameplayStateCensusTests`：14 个持有者，与基线清单逐项相同，`OnlineTicketRefillEntryParticipant`、`SessionEntryCoordinator`、`UsageQuotaEntryParticipant` 已不再出现，未加豁免；<br>- `GameplayWriteEntryTableTests`：8 个未分类成员，与基线相同；<br>- `ItemLifetimeSourceTests`：只有 `CeraShopRuleService.cs:123` |
| 带 PVF 全量 `dotnet test Server/86JP.Server.slnx -c Release --no-build` | 76 个失败（Application 25、Protocol 27、Networking 16、Persistence 4、Host 3、Infrastructure 1），去重后与 `baseline-failures.txt` 比对，新增 0（`full-failures.txt`、`new-failures.txt` 为空）。<br>这次运行在补发布失败用例之前；此后只改了测试，已由上面两行复核 |
| 带 PVF 线级入场 | `SessionEntryWireCharacterizationTests`（golden）、`SessionEntryRerunWireTests`（两次完整进入，整库比较）、`SelectionLifecycleWholeCommandTests` 两例：4/4 通过（`pvf-entry.txt`） |
| 受保护测试 | 6 个文件 `git diff HEAD` 为空 |
| `python3 -B Tool/ProjectReferences/check.py` | 通过（13 个生产项目，32 条直接引用） |
| AC-007／AC-008 `git grep` | 见下方「AC-007／AC-008 证据」 |
| 换行符 | `git diff --stat` 与 `--ignore-space-at-eol --stat` 一致 |

### 依据表（RQ-006／AC-006；现状 §1.2 每一步与 §1.4 每项写入）

阶段缩写：
- 准入：Admission；
- 快照前／快照后：发布前单笔事务内，快照读取之前／之后；
- 发布后-无：发布后、无事务，帧立即登记；
- 发布后-写：发布后，独占一笔写事务；
- 发布后-步骤：发布后，参与者本体无事务，每个步骤各占一笔写事务。

证据中，「重跑整库」指 `SessionEntryRerunWireTests.A_second_complete_entry_after_a_disconnect_leaves_the_database_as_one_entry_did`（带 PVF；同一角色两次完整进入，中间断线，逐表逐行比较）。它只覆盖该场景实际走到的写入：非公会、未婚、无遗迹奖励、非决斗频道，场景外的分支只能凭代码或单项测试。
「代码」后的位置都相对 `Server/src/`；`Coordinator` 指 `Dfo.Server.Protocol/Game/SelectCharacter/Entry/SessionEntryCoordinator.cs`。

| 现状步骤（§1.2） | 新归属 | 阶段与边界 | 重跑安全依据 | 证据 |
|---|---|---|---|---|
| 0a 认证与频道解析 | 固定步骤（`EnterAsync`） | 进入之前，无单元 | 只读 | 代码 `Coordinator:135-137` |
| 0b 代表切换消费 | `RepresentativeSwitchEntryParticipant` | 准入 `RosterRefreshVeto`，无单元 | 内存幂等：`Consume` 移除按连接作键的待定条目后返回（`Dfo.Server.Application/Pvp/PvpTotalMatchRepresentativeSwitchDomainService.cs:33-39`），再次消费返回 false；断线后的新连接本就没有条目，重跑等同「无待定切换」，只是重新刷新名册 | 单次行为：`SessionEntryCharacterizationTests.A_duel_entry_completing_a_representative_switch_does_not_refresh_the_roster`；重跑：仅代码 |
| 1 预检（连接代次、`PreflightAsync`、协议身份） | 固定步骤，只读单元 `PreflightSelectedCharacterSession` | 选中之前 | 只读 | 代码 `Coordinator:212-213,255-268` |
| 1 旧会话离开 | 固定步骤 `DepartPreviousAsync`，经 `ICommandSessionDeparture` | 单元外，离开逐参与者独立提交 | 由离开机制保证（spec-002），不在本表范围。旧会话按精确身份离开一次；被顶替连接无论成败都释放并关闭 | `SessionEntryCharacterizationTests.A_same_connection_switch_…`、`A_cross_connection_displacement_…`；`ReplacedSessionDepartureTests` |
| 1 选中（目录 `Select`） | 固定步骤，写单元 `PrepareSelectedCharacterSession` | 选中 | 内存覆盖写：对同一会话再次 `Select` 不变，对新会话按账号覆盖（`Dfo.Server.Application/Users/OnlineStateRegistry.cs:146-163`）；每次选角生成新代次的身份 | `SessionEntryDepartureEndStateTests.A_disconnect_leaves_nothing_of_a_session_that_was_selected_but_never_entered_the_world`（断线后归零，重跑从零开始）；重跑整库 |
| 2 投递旧会话清理通知 | 离开机制自身的交付（`ICommandSessionDeparture.DepartAsync`） | 离开之后、选中之前 | 只交帧，随离开一次 | 同上两例表征 |
| 3 过期物品清理 | `ExpiredItemsEntryParticipant` | 快照前 `ExpiredItems` | 幂等写：只删除此刻已过期的行（`Dfo.Server.Application/Inventory/ExpiredCharacterItemCleanupDomainService.cs:28-41`），第二次没有可删的行 | 重跑整库；代码 |
| 4 契约木偶 | `ContractPuppetsEntryParticipant` | 快照前 `ContractPuppets` | 幂等写（按营业日对账，已满足即跳过）：当期已核对时不补发（`Dfo.Server.Application/Accounts/QuestHelperPuppetDomainService.cs:109-116`），邮件 `DeliveryKey` 带周期（:64-71） | `QuestHelperPuppetTests.Puppets_ConcurrentChecksOnlySendOnce`、`Puppets_CombinesBagQuickSlotsCargoAndUnclaimedMailAndMarksFullyStockedDay` |
| 5 婚房初始化 | `HousingEntryParticipant` | 快照前 `Housing` | 幂等写：`INSERT OR IGNORE` 房间与每日点数（`Dfo.Server.Persistence/Marriage/SqliteMarriageHousingDomainStore.cs:22`、`SqliteMarriageRelationDomainStore.cs:30`），点数只在插入成功时变动 | **仅代码**（重跑整库场景未婚） |
| 6 准备服务各写入 | 见下方 §1.4 各行 | 快照前 | — | — |
| 6 出生点 `PlaceAtSpawnAsync` | `SpawnPlacementEntryParticipant` | 快照后 `SpawnPlacement` | 覆盖写：保留位置的频道持久化同一出生点（`Dfo.Server.Application/Characters/SelectCharacterEntryWriteServices.cs:33-38`） | 重跑整库；`PrePublicationStageTests.A_failed_refill_takes_back_the_expired_item_cleanup_and_the_spawn` |
| 6 容器绑定 `PrepareLeaseAsync` | `ContainerLeaseEntryParticipant` | 快照后 `ContainerLease` | 内存覆盖写：先 `containers.Clear` 再全部重新登记（`Dfo.Server.Application/Inventory/SelectCharacterEntryInventoryDomainService.cs:80-99`）；快捷栏内存容器每次生成新 id，结果等价 | `SelectCharacterEntryLifecycleServiceTests.Entry_binds_the_character_to_its_own_main_equipment_and_avatar_containers`；`SessionEntryDepartureEndStateTests.A_selection_failing_before_publication_after_binding_containers_leaves_nothing_once_its_connection_is_gone` |
| 6 快照读取 | 固定步骤（`preparation.ReadSnapshotAsync`） | 发布前事务内，两段之间 | 只读 | 代码 `Coordinator:345` |
| 7 好友关系读取 | `FriendListEntryParticipant` | 快照后 `BatchRelations` | 只读并交帧 | 代码；`EntryBatchSegmentationTests` |
| 8 决斗记录读取 | `PvpRecordEntryParticipant` | 快照后 `BatchAfterHotkeys` | 只读并交帧 | 同上 |
| 9 组帧与预校验 | 入场本体 `SelectedCharacterEntryBody`（`BatchOpening` 处 `ValidatePrePublication`） | 快照后 | 只读 | `SessionEntryCharacterizationTests.A_full_entry_sends_…_in_the_reference_order` |
| 10 进入批帧 | 本体段 `BatchOpening/Body/Events/Wallet/Closing`，加 6 个功能批槽位参与者（见归属清单二） | 快照后，提交后按槽位顺序登记 | 只读并交帧 | 同上；带 PVF 线级 golden |
| 11 每日补货 | `DailyRefillEntryParticipant` | 快照后 `DailyRefill` | 持久领取：按周期 `counters.ClaimAsync`（`Dfo.Server.Application/Inventory/DailyRefillDomainService.cs:63,83,91`）；成长武器按日领取 `equipment_growth_day`（`EquipmentGrowthDomainService.cs:55-58`） | 重跑整库（断言首次进入已写入 `pvf_daily_refill_item_*` 计数行）；`EquipmentGrowthTests.The_first_settlement_only_records_the_day` |
| 12 发布前补充帧 | 本体 `PrePublicationSupplement` | 快照后 | 只读 | 表征测试 |
| 13 发布：`EnterWorld` | 固定步骤 `PublishAsync` | 发布，无单元 | 内存幂等：同一选中会话阶段置为在世，并推进在线用户代次（`Dfo.Server.Application/Users/OnlineStateRegistry.cs:167-184`）；重跑时是断线后新连接、新代次的新会话 | `SessionEntryDepartureEndStateTests.A_disconnect_leaves_nothing_of_a_published_session_whose_entry_did_not_finish` |
| 13 发布：`Publish`（`creatures.Enter`、`runtime.Begin`） | 固定步骤 `PublishAsync`，调用发布服务 | 发布，无单元 | 内存覆盖写：按角色覆盖生物运行态，并清除旧房间奖励（`Dfo.Server.Application/Creatures/CreatureRuntimeDomainService.cs:72-81`）；按角色覆盖在线运行态，城镇区域成员重新开始（`Characters/OnlineCharacterRuntimeDomainService.cs:32-45`） | `OnlineCharacterRuntimeTests.Beginning_again_starts_without_the_previous_sessions_cooldowns_or_potion`；`CreatureRuntimeDomainServiceTests.ReenterDoesNotCreditOfflineRest` |
| 13 发布：城镇与决斗计划 | 固定步骤 `PublishAsync` | 发布，无单元 | 只读（只生成计划） | 代码 `Coordinator:305-306` |
| 14 遗迹奖励找回 | `DarkElfRuinsEntryParticipant` | 发布后-写 `Ruins`（Recipient 保护，单元名 `RecoverDarkElfRuinsRewards`） | 持久领取：已领取的跳过，并经 `ClaimRewardAsync` 领取（`Dfo.Server.Application/World/DarkElfRuinsDomainService.cs:148-161`） | `DarkElfRuinsTests.Clear_freezes_one_reward_then_requires_result_ack_and_recovers_unclaimed_after_exit`（连续两次 `RecoverRewardsAsync`，物品各 1 件） |
| 15 遗迹选择快照 | 同一参与者，提交后 | 发布后-写 | 只读并交帧 | 代码 |
| 16 在线补票 ×3 | `OnlineTicketRefillEntryParticipant`（每个注册一个步骤） | 发布后-步骤 `TicketRefill`（Recipient 保护，单元名取注册） | 持久领取：`ApplyIndependentRefillAsync` 按独立周期 `ClaimAsync`（`DailyRefillDomainService.cs:26,63,83`）。南部溪谷每次进入都追加一条完成事件（`SouthernDaleDomainService.cs:57-58`），只进事件日志 | `SelectCharacterTicketRefillTests` 两例（顺序、失败即中止）；重跑整库（排除事件日志，理由写在该测试中） |
| 17 热键档案激活 | `HotkeyProfileEntryParticipant` | 发布后-无 `Hotkeys` | 内存覆盖写：按连接作键覆盖档案（`Dfo.Server.Application/Accounts/ClientSettingsDomainService.cs:81-87`） | `ClientSettingsBlobTests.Late_cleanup_of_an_old_identity_cannot_remove_a_replacement_profile`（覆盖与旧身份清理）；**重跑本身仅代码** |
| 18 城镇发布 | `TownPresenceEntryParticipant` | 发布后-无 `Town` | 只读并交帧（他人帧）；断线时已发离场，重跑重新宣告，结果相同 | `SessionEntryCharacterizationTests.A_full_entry_tells_everyone_else_in_one_order_across_audiences` |
| 19 安图恩到达 | `AntonRaidArrivalEntryParticipant` | 发布后-无 `AntonArrival` | 只读并交帧 | `…A_raid_entry_sends_the_raid_town_arrival_before_the_session_arrival` |
| 20 好友／最近队友上线 | `RelationPresenceEntryParticipant` | 发布后-无 `RelationPresence` | 只读并交帧 | 表征测试 |
| 21 公会上线 | `GuildPresenceEntryParticipant` | 发布后-无 `GuildPresence` | 只读并交帧 | 表征测试 |
| 22 决斗大厅 | `PvpLobbyEntryParticipant` | 发布后-无 `PvpLobby` | 就绪集为内存覆盖写：`_ready[characterId] = …`（`Dfo.Server.Application/Sessions/PvpLobbyDomainService.cs:14-19`）；其余只读并交帧 | `SessionEntryDepartureEndStateTests.A_disconnect_leaves_nothing_of_a_published_duellist_whose_entry_did_not_finish`；`…A_duel_entry_sends_the_lobby_…`；**覆盖写本身仅代码** |
| 23 尾部装备锁快照 | 本体 `TrailingEquipmentLock` | 发布后 | 只读 | 表征测试 |
| 24 任务同步 | `QuestSynchronizationEntryParticipant` | 发布后-写 `Quests`（单元名 `SynchronizeSelectedCharacterQuests`） | 比较后写入：无差异的项跳过（`Dfo.Server.Application/Characters/SelectCharacterPostEntryServices.cs:31,38,42`） | 重跑整库；代码 |
| 25 宠物复活 | `PetRevivalEntryParticipant` | 发布后-写 `Pet`（单元名 `ReviveSelectedCharacterPet`） | 已满足即跳过：`Stomach > 0` 时返回，之后才 `ReviveIfEmptyAsync`（同文件 :94、:97） | 重跑整库（场景无空腹宠物，只证明不写）；**复活分支仅代码** |
| 26 虚弱、增值服务、物品使用 | `WeaknessEntryParticipant`、本体 `PremiumService`、`ItemUsageEntryParticipant` | 发布后-无 | 只读并交帧 | 表征测试 |
| 27 次数配额 ×8 | `UsageQuotaEntryParticipant` | 发布后-无 `UsageQuotas` | 只读并交帧 | 表征测试 |
| 28 SAO、彩票实验 | `SaoTowerEntryParticipant`、`LotteryCounterEntryParticipant` | 发布后-无 | 只读并交帧 | 表征测试 |
| 29 公会出勤 | `GuildAttendanceEntryParticipant` | 发布后-步骤 `GuildAttendance`（容忍） | 幂等写：出勤按（角色，当地日）记录（`Dfo.Server.Application/Guilds/GuildAttendanceDomainService.cs:10-15`）；月度贡献以日为去重键（`GuildMonthlyContributionDomainService.cs:22-25`） | `GuildDomainTests.Guild_attendance_is_per_guild_character_and_local_date`、`Monthly_contribution_uses_the_six_am_boundary_and_pays_each_qualifying_character_once`；`SessionEntryCharacterizationTests.An_unchanged_guild_attendance_sends_only_the_members_own_panel` |
| 30 公会每日贡献 | `GuildContributionEntryParticipant` | 发布后-步骤 `GuildContribution`（容忍） | 持久领取：`TryRecordDailyAsync(guild, char, kind, day)` 失败即不发放（`Dfo.Server.Application/Guilds/GuildContributionDomainService.cs:28-30`） | **仅代码**（未找到连续两次领取的专门测试） |
| 31 公会地下城、成长胶囊 | `GuildDungeonEntryParticipant`、`GrowthCapsuleEntryParticipant` | 发布后-无 | 只读并交帧 | 表征测试 |
| 31 公会志愿者 | `GuildVolunteerEntryParticipant` | 发布后-步骤 `GuildVolunteer`（Session 保护） | 只读并交帧（单元只为保护本会话，不写） | 代码 |
| 32 收尾 | 固定步骤 `Closes` | 进入结束后 | 只登记关闭 | `SessionEntryFailureTests` 三例 |

**§1.4 准备服务各项写入**（全部在发布前单笔事务内）：

| 原写入 | 新归属 | 槽位 | 重跑安全依据 | 证据 |
|---|---|---|---|---|
| `dungeonEffects.RecoverAsync`（含需要时重读角色） | `DungeonEffectRecoveryEntryParticipant`，调用 `DungeonEffectEntryRecoveryDomainService` | 快照前 `DungeonEffectRecovery` | 持久领取：发件箱 `ReadClaimableAsync`、`TryClaimAsync`，再 `Settle`（`Dfo.Server.Application/Characters/DungeonEffectRecoveryService.cs:37-`）；已结算的不再可领 | **仅代码** |
| `equipmentLocks.CompleteAtEntryAsync` | `EquipmentLockEntryParticipant` | 快照前 `EquipmentLockCompletion` | 已满足即跳过：只处理已到期的锁，完成后清掉到期时间，不再到期（`Dfo.Server.Application/Inventory/EquipmentLockDomainService.cs:70-87`） | `EquipmentLockFlowTests.Entry_recovery_removes_expired_locks_before_building_the_snapshot`（完成后 `FindDue` 为空） |
| `achievements.PrepareAsync`、`UnlockSatisfiedAchievementsAsync` | `AchievementEntryParticipant` | 快照前 `AchievementPreparation` | 幂等写：`EnsureAsync` 只补缺；状态不一致时才 `ResetPending`；解锁只针对未解锁的（`Dfo.Server.Application/Achievements/AchievementDomainService.cs:19-36,45-60`） | `AchievementTitleBookTests.Existing_level_unlocks_once_and_does_not_grant_hardcore_titles_to_ordinary_characters`；重跑整库 |
| `titles.PrepareAsync` | `TitleBookEntryParticipant` | 快照前 `TitlePreparation` | 已满足即跳过：只解锁「已完成且未解锁」的（`TitleBookDomainService.cs:58-63`） | 重跑整库；代码 |
| `dailyChallenges.PrepareAsync` | `DailyChallengeEntryParticipant` | 快照前 `DailyChallengePreparation` | 已满足即跳过：当期已生成（`existing >= period`）即返回（`Dfo.Server.Application/Quests/DailyChallengeDomainService.cs:26-30`） | 重跑整库；代码 |
| `expertSkillReconciliation.ReconcileAsync`（有修正时重读） | `ExpertSkillEntryParticipant`，调用 `ExpertSkillEntryReconciliationDomainService` | 快照前 `ExpertSkillReconciliation` | 比较后写入：按当前技能等级计算上限，只改超限项（`Dfo.Server.Application/Characters/SelectCharacterPersistenceServices.cs:23-`） | 重跑整库；代码 |
| `skillGroupInitializers`（非 PvE 技能组） | `SkillGroupEntryParticipant`，调用 `CharacterSkillGroupEntryDomainService` | 快照前 `SkillGroupInitialization` | 已满足即跳过：`SkillsInitialized` 标记（`Dfo.Server.Application/Pvp/PvpSkillInitializer.cs:52-63`） | **仅代码**（重跑整库场景非决斗频道） |
| `strikerSelections.CompleteEntryAsync` | 留在快照读取（固定步骤） | — | 只读投影（TASK-05 认定） | TASK-05 Result |
| `SupportCreatureMarkerProjection.CompleteAsync` | 留在快照读取与容器租约中 | — | 只读：纯变换，返回新状态，不写存储（`Dfo.Server.Application/Characters/SupportCreatureMarkerProjection.cs:10-`） | 代码 |
| `PlaceAtSpawnAsync`（`positions.PersistAsync`） | `SpawnPlacementEntryParticipant` | 快照后 `SpawnPlacement` | 覆盖写 | 见上表 |

**固定步骤中的内存写**（均已在上表列出）：

| 内存写 | 位置 | 依据 |
|---|---|---|
| 选中 | 编排方，选中单元 | 内存覆盖写或同一会话无变化 |
| `EnterWorld` | 编排方，发布 | 同一会话幂等 |
| 发布（生物运行态、在线运行态与城镇区域） | 编排方，发布 | 按角色覆盖写 |
| 热键激活 | 参与者 `Hotkeys` | 按连接覆盖写 |
| 决斗就绪 | 参与者 `PvpLobby` | 按角色覆盖写 |
| 容器绑定 | 参与者 `ContainerLease` | 清空后重绑 |
| 代表切换消费 | 参与者 `RosterRefreshVeto` | 移除后再消费无效果 |

**无测试支撑、只凭代码阅读的条目**：

- 婚房初始化、公会每日贡献、副本效果恢复、技能组播种：重跑整库场景没有走到写入分支；
- 宠物复活：复活分支未走到；
- 热键激活与决斗就绪：覆盖写本身没有重跑测试；
- 代表切换消费：重跑没有测试。

### 归属清单一：准备服务原功能写入的新归属

准备服务（`ISelectCharacterPreparationDomainService`）现在只有 `PreflightAsync` 与 `ReadSnapshotAsync`，两者都只读。

| 原写入（PREP 中位置） | 新归属（Protocol 参与者／Application 服务） |
|---|---|
| 副本持久效果恢复（含重读角色） | `Game/Dungeons/DungeonEffectRecoveryEntryParticipant`／`DungeonEffectEntryRecoveryDomainService` |
| 装备锁到期完成 | `Game/EquipmentLocks/EquipmentLockEntryParticipant`／`IEquipmentLockDomainService` |
| 成就准备与解锁 | `Game/Achievements/AchievementEntryParticipant`／`IAchievementDomainService` |
| 称号准备 | `Game/TitleBook/TitleBookEntryParticipant`／`ITitleBookDomainService` |
| 每日挑战准备 | `Game/StateSynchronization/DailyChallengeEntryParticipant`／`IDailyChallengeDomainService` |
| 专家技能对账 | `Game/LearnSkill/ExpertSkillEntryParticipant`／`ExpertSkillEntryReconciliationDomainService` |
| 技能组播种 | `Game/LearnSkill/SkillGroupEntryParticipant`／`CharacterSkillGroupEntryDomainService`（读取部分 `ICharacterSkillGroupReader` 留在快照读取） |
| 出生点持久化（原步骤 6 的 `PlaceAtSpawnAsync`） | `Game/TownProjection/SpawnPlacementEntryParticipant`／`SelectCharacterSpawnService` |

步骤 6 中不属于准备服务、但同单元的容器绑定，归 `Game/EntryInventory/ContainerLeaseEntryParticipant`。
证据：`SessionEntryStructureTests.The_sweep_finds_every_production_participant_and_the_protocol_module_registers_each`；`CharacterEntryInventoryTests.Writes_before_the_snapshot_run_in_order_and_each_reads_what_the_one_before_left`。

### 归属清单二：工厂原「按功能组装的帧」的新归属

基线位置：外壳 `SelectedCharacterStateMessageFactoryService.CreateValidated` 及 `Create` 中的好友与黑名单，`38c1810e8:…/SelectedCharacterStateMessageFactory.cs:22-45,182-183`；另有命令中的 `WithPvpRecord`。

| 原帧（插入位置） | 新归属 | 槽位 |
|---|---|---|
| 公会职级 `GuildMemberInfoMessage`（用户态之后） | `Game/GuildMemberInfo/GuildMemberInfoEntryParticipant` | `BatchAfterUserState` |
| 转职管理 `CharacterManageInfoMessage`（紧随公会职级） | `Game/CareerChange/CareerChangeEntryParticipant` | `BatchAfterGuildMember` |
| NPC 好感 `NpcFavorPointInfo`（`TownReadyStateMessage` 之后） | `Game/NpcFavor/NpcFavorEntryParticipant` | `BatchAfterTownReady` |
| 公会属性 Buff `CharacterBuffAdded`（整批末尾） | `Game/CharacterBuffs/GuildAttributeBuffEntryParticipant` | `BatchTail` |
| 好友列表与黑名单（位置帧之前） | `Game/UnitedFriend/FriendListEntryParticipant` | `BatchRelations` |
| 决斗记录与队伍（原命令 `WithPvpRecord`，最后一个热键之后） | `Game/PvpBattle/PvpRecordEntryParticipant` | `BatchAfterHotkeys` |

工厂 `SelectedCharacterStateMessageFactory.Create` 只剩本体段（`Opening/Body/Events/Wallet/Closing`），由 `SelectedCharacterEntryBody` 登记。
证据：`EntryBatchSegmentationTests.The_slot_table_joins_the_segments_and_feature_frames_into_the_batch_sent_before_the_cut`（5 个快照，逐帧对比）；带 PVF 的线级 golden。

**改动闭包示例（AC-004）**：要改 NPC 好感的入场帧，只需改 `Game/NpcFavor/NpcFavorEntryParticipant.cs`。它的登记在本切片注册处，帧位置由槽位表给定。选角命令、编排方、准备服务与工厂都不需要动。

### AC-007／AC-008 证据

原始输出在 `.local-evidence/spec003-task07/ac007-ac008-grep.txt`。

- `git grep -n "CompensateAsync\|SelectCharacterPhaseFailure" -- Server`：无命中（exit 1）。
- `git grep -n "PreparedSelectedCharacterSession\|SelectedCharacterPvpPublication\|SynchronizedSelectedCharacterQuests\|RevivedSelectedCharacterPet\|CompensateSelectedCharacterSession" -- Server`：无命中。
- 选角命令构造函数为 `GameSelectCharacterCommandHandler(SessionEntryCoordinator coordinator)`，只有这一个参数，构造函数体为空。文件中唯一的 `new` 是命令记录的 `Frame` 属性，不在处理器里。
- `CommandHandlerArchitectureTests`：
  - 豁免表中没有 `OnlineTicketRefillRegistration`；
  - `:175` 拒绝 `IEnumerable<OnlineTicketRefillRegistration>`；
  - `:180-183` 拒绝本体、尾帧开关、栅栏、彩票开关；
  - `:40` 编排方具名豁免；
  - `:190` 许可编排方。
- `git grep -n OnlineTicketRefillRegistration -- Server/src/Dfo.Server.Protocol/Game/SelectCharacter`：无命中。

### Remaining

- **现行文档中已失效的语句**（留阶段 7，本单元未改 `Document/`）：
  - `Document/ProtocolCommands.md:29`：「选角补票可注入 `IEnumerable<OnlineTicketRefillRegistration>`……选角仍拥有各项事务和精确会话边界」——补票已是发布后步骤参与者，命令只注入编排方，该集合已列入守护拒绝用例。
  - `Document/ProtocolCommands.md:174-177`：「CMD 顺序执行准备、补货、发布……失败走具名精确 cleanup 与原补偿顺序」——现为编排方固定步骤加参与者；选中之后失败不补偿、只关闭（D9）。
  - `Document/ProtocolCommands.md:13` 与 `Document/Architecture.md:66`：「CMD 拥有……补偿」——选角已无补偿，需说明例外或改写。
  - `Document/DailyRefillSettings.md:34,36,38`：「选角阶段的顺序和工作单元名称」「异常继续进入原选角失败及清理路径」「CMD 可以注入该注册集合并拥有逐项工作单元」——现由补票参与者按注册顺序交出步骤；失败按 D9 关闭连接，残局由断线离开处理；命令不再注入。
  - `Document/ArchitectureBaseline.md:91`：「选角 CMD 与清理服务直接注入并逐个调用各领域……补票走注册式扩展点……当前缺失（D3）」——进入侧的注册式参与者扩展点已建立。
  - `Document/GameplayExecution.md:65,80`：提到「选角、补偿」「选角／回选精确 cleanup」——选角已无补偿与 cleanup，只剩旧会话离开。另外文档尚未描述进入编排方、槽位表、发布前单事务、参与者栅栏与 D9。
  - `Document/EventsAndNotifications.md:39`：「选角的 PVP 发布、精确清理等流程保自己的受众和顺序」——精确清理已不存在，决斗发布在 `PvpLobby` 参与者。
  - `Document/CurrentCharacterFacts.md:79`：「拆除、补偿、断线清理」——选角不再补偿。
  - `Document/SelectedSessionCurrentView.md:12,31`：「选角准备服务」「`PlaceAtSpawnAsync` 和会话发布流程」——出生点已移到 `SelectCharacterSpawnService`，经出生点参与者调用。
- **转交阶段 7 的已知事项**（前序遗留，不变）：
  - 栅栏报错文本仍提到「离开」；
  - 容忍槽位会吞掉栅栏与越界异常，需改用专用异常类型；
  - 阶段方法保留 `readSnapshot`／`body` 接缝参数（主控在 TASK-06 已决定）。
- **主控已决定**：
  - 容忍失败日志降为 Debug，接受；
  - `SelectionUnits` 映射保留，接受；
  - 入场本体工厂引用 `GoldLimitUpgrade`、`LuckyCharacter` 等切片的帧类型（基线中 `Create` 内联的本体帧），不迁出。
- **未提交**：所有改动都未提交。`git mv` 使改名进入暂存区。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**changes_required**，阻断项 B1——编排方「无具体功能类型」的反射检查有两处放行：
  - 没有参与者引用的 Abstractions 接口；
  - 整个 `Dfo.Server.Protocol.Game` 根命名空间。

  这两处都会放过功能依赖。
  其余项属实：状态普查修复确属消除可变状态，三项守护明细与基线逐项相同；依据表抽查属实；删除未改变断言语义；发布失败用例有效。
- 修正：改为封闭表。`SharedWithParticipants` 4 项，新增 `FixedStepSeams` 4 项，两表双向封闭；根命名空间只放行 `IGameCommandOutbox`；新增反例 `IAuctionHouseDomainService`、`DespairClearRewardEncoder`。容忍日志注释按 `CommandWorkUnits` 实际行为写明，评审者确认自己上一轮的前提有误。补全 EnterWorld 行号。
- Round 2（同一评审者）：**approved**，B1 已解决。评审者复跑构建、Unit（Application 1526）与结构／编排方／守护测试 137 项，全部通过。
- 主控决定：容忍失败日志降为 Debug；保留 `SelectionUnits` 映射；入场本体工厂引用其他切片帧类型属快照投影本体帧，不迁出。
- 留给验证阶段：在最终提交上重跑带 PVF 的全量测试。
