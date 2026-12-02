# TASK-02 — 半进入善后核实、失败终态与重跑一致

## Task Unit Contract

- Revision: 1
- Outcome and references: 在 Spec baseline 代码上，以测试证明以下三点。覆盖 Spec RQ-002／AC-002、RQ-006 的测试部分、RQ-007 的终态断言；Plan T-002。
  1. 断线触发的会话离开单独作用于两种半进入会话时，不留运行态。
  2. 选角在发布前或发布后失败、连接被关闭并断线之后，持久与运行态终态一致。
  3. 同一角色连续两次完整进入（中间断线）后，持久状态与单次进入一致。
- Owned boundary:
  - 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionEntryDepartureEndStateTests.cs`（Unit）；
  - 按需扩展 harness（TASK-01 已扩展的 `SessionDepartureHarness` 及其 partial）；
  - 新增线级 `Server/tests/Dfo.Server.Networking.Tests/Characterization/SessionEntryRerunWireTests.cs`（`[PvfFact]`）；
  - 不改生产代码。
- Required checks:
  - Release 构建 0 警告；
  - 新测试在当前代码上通过（线级测试带 `PVF_ARCHIVE_PATH`，跑两次）；
  - TASK-01 的表征与既有 harness 用例仍通过；
  - `--filter 'Category=Unit'` 全绿。
- Dependencies: TASK-01
- Result review: required — D9 迁移（TASK-06）删除命令内补偿后，只靠这些终态测试证明断线离开足以善后。断言漏掉某项运行态会让幽灵残留，直到实机才暴露。

## Detailed Plan

### 1. 半进入善后（RQ-002），直接构造，不经选角命令

用 harness 的真实选中目录、在线运行态、城镇区域、容器、决斗大厅与入场发布服务（`SelectCharacterSessionEntryService`），构造两种会话，然后调用 `DisconnectAsync`。

- **A：已选中、已绑定容器、未进入世界**。即 `Sessions.Select(session)` 加 `Containers.Register(...)`，不调用 `EnterWorld`。
- **B：已进入世界、已发布，入场后续未完成**。依次 `Sessions.Select`、`EnterWorld`、入场发布服务 `Publish`（加入城镇区域、开始在线运行态、记录位置）；决斗频道变体再 `MarkPvpReady`。

断线后逐项断言，覆盖 Spec RQ-002 所列全部项：

- 选中目录：按账号与按连接都找不到；
- 在世状态；
- 在线运行态；
- 城镇区域成员（同区同伴之后看不到它）；
- 容器绑定；
- 决斗大厅就绪集。

可额外断言同区同伴收到离场帧（这是现状离开行为，不是本单元的重点）。

若某项未被清除，先不要改生产代码，在 Result 中记为发现，主控据此决定是否在 TASK-06 之前补齐离开参与者。

### 2. 失败终态（RQ-007 终态部分），经整条命令

用 TASK-01 的入场选项注入失败。断言写成补偿（现状）与 D9（迁移后）都成立的形式：

1. 跑 `SelectAsync`，失败按现状抛还或被记录，以 harness 现有方式处理。
2. 断言本连接的关闭已登记（`Xo.CloseRegistered`）。
3. 模拟传输关闭：对该连接调用断线观察者。现状下选中已被补偿释放，观察者应为空操作；迁移后由它离开。需要一个按连接而非按会话的 `DisconnectAsync` 变体。
4. 断言终态：第 1 节的运行态项全部清除；持久状态按注入点确定。

两处注入点：

- **发布前**：婚房初始化或契约人偶抛错，位置持久化之前。断言没有提交的出生点位置（`RecordingPositions.Committed` 不含本角色）。
- **发布后**：任务同步抛错。断言出生点位置已提交，遗迹与补票替身记录到已执行的写入（迁移前后都在任务同步之前执行并提交），城镇同伴最终看到它离开。

不在本单元断言「失败连接收到哪些本人帧」与「同伴离场帧来自哪个作业」，这两点是 D9 有意变更，由 TASK-06 处理。

### 3. 重跑一致（RQ-006 测试部分），线级真实数据库

用 `CharacterizationHost` 走真实数据库，依次：登录 → 建角 → 选角 → 断线 → 重连登录 → 再次选同一角色。

1. 在第一次进入后、第二次进入后各取一次数据库快照：全部表的行数，加上与入场写入相关的表的内容。相关表包括每日补货领取、契约人偶配额与邮件、婚房每日点数、装备锁、成就与称号准备、每日挑战、遗迹奖励领取、补票领取、任务进度、宠物、公会出勤与贡献（若可构造公会）。具体表名以 Persistence 中实际表为准。
2. 断言两次快照相同。快照中排除每次登录必然变化的列或表，例如登录时间、会话日志；每项排除都在测试注释中写明理由。
3. 若 `CharacterizationHost` 没有查询帮助方法，参照 `ExecuteSqlAsync` 新增一个只读查询帮助方法，放在测试支撑文件中。

### 4. Result 中需要记录的内容

- 每个测试证明了什么；
- 第 1 节逐项结果，未清除项作为发现单列；
- 快照排除项清单及理由。

## Result

- Outcome: done

### Changed

- 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionEntryDepartureEndStateTests.cs`（`Category=Unit`，8 个用例）。
- 扩展 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.cs`：
  - `DisconnectAsync(NetworkConnectionContext)`：按连接驱动断线观察者；原 `DisconnectAsync(SelectedSessionIdentity)` 改为委托给它，行为不变。
  - `Creatures` 仍是 Absent 替身，另把 `Enter`／`LeaveAsync`／`DiscardExact` 调用记入 `CreatureCalls`；答复不变。
  - `FixedPreparation` 可选在准备事务内存出生点（经 `Positions`），`FixedEntryInventory` 可选在租约中绑定容器；两者只在新选项开启时生效。抽出静态 `AtSpawn` 供半进入构造复用。
  - 任务替身与每日补货替身改为经 `RecordWrite` 记账（默认选项下等同原 `EntryLedger.Add`）。
- 扩展 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.Entry.cs`：
  - 选项 `DurableEntryWrites`（入场写入在各自事务内登记一笔可观察的提交或回滚，记入 `EntryCommits`；同时启用出生点持久化与容器绑定）和 `FailAt`（在指定标签的写入登记后抛 `InjectedEntryFailure`）。
  - `HalfEnter(connection, HalfEntry)` 直接构造半进入会话：`Selected` 是选中加容器绑定；`Published` 是再加 `EnterWorld` 和生产 `SelectCharacterSessionEntryService.Publish`；`PublishedReadyToDuel` 是在决斗频道上再加 `MarkPvpReady`。
- 扩展 `Server/tests/Dfo.Server.Networking.Tests/Characterization/CharacterizationHost.cs`：新增只读 `QueryAsync`（`Mode=ReadOnly`）。
- 新增 `Server/tests/Dfo.Server.Networking.Tests/Characterization/SessionEntryRerunWireTests.cs`（`[PvfFact]`，1 个用例）。
- 未改生产代码；TASK-01 两个表征文件的 `git diff` 为空。

### Why（取舍）

- **终态写法**：失败用例只读两类东西。一是断线后的运行态，二是迁移前后都成立的持久结果：失败写入回滚、失败点之后不再执行、发布后失败时此前写入保留、出生点是否提交、同伴先看到到达再看到离开。不读以下三项：失败连接收到的本人帧；同伴离场帧由哪个作业交付；同阶段内失败点之前的写入是否保留。前两项是 D9 有意变更，第三项属于 RQ-009(b)「发布前合为一笔事务」。
- **运行态按账号、连接、角色读取**：失败的选角不返回会话标识，因此 `Held` 不依赖精确会话，而是从选中目录、在世、在线运行态、城镇区域、容器、决斗就绪集、生物运行态 7 个方向查询。
- **增加一处发布前注入点（每日补货）**：婚房和人偶都在容器绑定之前失败，覆盖不到「发布前失败但容器已绑定」。补货在租约之后，能补上这一项。该用例不断言出生点，因为它与 D9(b) 冲突：现状下出生点由准备单元独立提交而保留，迁移后会随同阶段一起回滚。
- **线级快照取全部表**：比较全部表的全部行，而不只是已知的入场写入表，以后新增的入场写入自动受约束。时钟固定，时间戳列无需排除。另加非空断言，确认第一次进入确实产生了持久领取（`pvf_daily_refill_item_*`）和发放物品，避免比较两份空快照。
- **排除事件表的前提**：每次取快照前，先轮询到 `domain_event_deliveries` 中没有 `state=0`（未处理）的行为止（超时 30 秒即失败并列出未处理行），再断言没有 `state=2`（终止）的行。这样排除事件日志不会掩盖异步订阅尚未落地的写入或失败的订阅，订阅效果都在被比较的领域表里。

### 测试与证明

| 测试 | 证明 |
|---|---|
| `A_disconnect_leaves_nothing_of_a_session_that_was_selected_but_never_entered_the_world` | RQ-002 半进入 A：断线前持有 `[selection, containers]`，断线离开后全部清除，在线身份移除；未存位置，同区同伴没有收到离场通知 |
| `A_disconnect_leaves_nothing_of_a_published_session_whose_entry_did_not_finish` | RQ-002 半进入 B（普通频道）：断线前持有 `[selection, in-world, online-runtime, town-area, containers, creatures]`，断线后全部清除；离开存了一次出生点位置；同区同伴收到该会话 WireUserId 的 TownDeparture |
| `A_disconnect_leaves_nothing_of_a_published_duellist_whose_entry_did_not_finish` | RQ-002 半进入 B（决斗频道加就绪）：断线前多持有 `duel-ready`，断线后全部清除；另一名就绪决斗者仍在就绪集 |
| `A_selection_failing_before_publication_leaves_nothing_once_its_connection_is_gone(puppets\|housing)` | RQ-007 发布前：选角抛还注入的失败，本连接关闭已登记；断线后无运行态残留；失败写入回滚且未提交；本角色没有提交的出生点；未发布，没有任何 `TownParticipantPublished` |
| `A_selection_failing_before_publication_after_binding_containers_leaves_nothing_once_its_connection_is_gone` | RQ-007 发布前（容器已绑定后，补货失败）：同上，容器绑定也被清除 |
| `A_selection_failing_after_publication_keeps_what_committed_and_leaves_nothing_once_its_connection_is_gone(General\|TotalMatchDuel)` | RQ-007 发布后（任务同步失败）：抛还、关闭；断线后无运行态残留（决斗频道含就绪集）；只回滚 `quest`；已提交集合恰为 `{puppets, housing, refill, ruins-recover, ticket:Tau, ticket:Southern}`；`pet` 未执行；本角色已提交的位置全部等于出生点；同区同伴先收到到达、后收到 TownDeparture；他人的在世、区域成员和就绪状态不受影响 |
| `SessionEntryRerunWireTests.A_second_complete_entry_after_a_disconnect_leaves_the_database_as_one_entry_did` | RQ-006：真实数据库上依次登录、建角、选角、断线，等到选中会话消失后重连再选同一角色；两次快照（全部表，排除见下）逐行一致；第一次进入已产生 6 项 PVF 每日补货领取及对应物品，第二次没有重复发放 |

### RQ-002 逐项核实（断线触发的会话离开单独作用）

| 运行态项 | 读取方式 | 半进入 A | 半进入 B | B（决斗就绪） | 发布前失败 | 发布后失败 |
|---|---|---|---|---|---|---|
| 选中目录 | `Find(account)`／`FindByConnection`／`FindByCharacter`／`Snapshot()` | 清除 | 清除 | 清除 | 清除 | 清除 |
| 在世状态 | `TryGetInWorld(character)`／`IsInWorld` | 未持有 | 清除 | 清除 | 清除 | 清除 |
| 在线运行态 | `Runtime.PositionOf`（会话、角色）／`CanStart`／`HpPercentOf` | 未持有 | 清除 | 清除 | 清除 | 清除 |
| 城镇区域成员 | `Locations.Find(character)`，以及出生区成员表 | 未持有 | 清除（同伴所在区成员表不再含它） | 清除 | 清除 | 清除 |
| 容器绑定 | 全部容器类型的 `FindContainer` | 清除 | 清除 | 清除 | 清除（补货用例中已绑定） | 清除 |
| 决斗大厅就绪集 | `Lobby.ReadyOn` | 未持有 | 未持有 | 清除 | 未持有 | 清除（决斗频道变体） |
| 生物运行态 | `CreatureCalls` 中该会话最后一次调用不是 `Enter` | 未持有 | 离开发出 `LeaveAsync` | 同左 | 未持有 | 离开发出 `LeaveAsync` |
| 在线身份（附加） | `Users.TryGetByConnection` | 移除 | 移除 | 移除 | 移除 | 移除 |

**未清除项：无。** 断线离开足以清除 RQ-002 所列全部运行态；TASK-06 之前无需补离开参与者。

**D9 模拟核实**（只在 scratchpad 副本中进行，工作区未改）：把 `CompensateAsync` 置为空操作，即命令内不离开也不释放，之后 8 个用例全部通过。在同一模拟下去掉断线一步，8 个用例全部失败，失败时残留为：发布前 `[selection]`；补货用例 `[selection, containers]`；发布后 `[selection, in-world, online-runtime, town-area, containers, …]`。这说明断言能抓到残留，并且迁移后确实由断线离开完成清理。证据见 `.local-evidence/spec003-task02/d9-simulation.txt`（含模拟改动的 diff、正向 8/8 通过、去掉断线后 8/8 失败及各用例残留项）。

### 其他发现

1. **生物运行态只核实到调用层面**：harness 的生物运行态是 Absent 替身，只能证明离开向它发出了 `LeaveAsync`，不能证明真实 `CreatureRuntimeDomainService` 的状态被清空。
2. **半进入 B 的同区同伴会收到离场通知，却从未收到到达通知**：半进入 B 未执行 `PublishCommittedEntryAsync`。这是现状离开语义，现状补偿与迁移后的断线离开一致，不属于 D9 变更。若 TASK-06 后发布后、城镇发布前的参与者（遗迹、补票、热键）失败，同伴会看到一个没见过的角色离开，与今天相同。
3. **南谷在线补票每次进入都写入一条 `southern-dale.daily-refill-completed` 领域事件**，即使没有发放（`Slots=[]`），用于让新一天恢复每日任务。因此事件日志每次进入都增长；它的订阅效果落在领域表中，而领域表一致。
4. **`items.created_at` 使用 SQLite 墙钟而不是固定时钟**。本例第二次进入没有新建物品，所以未出现差异，也未排除。若将来某个入场写入每次都新建物品，快照会正确地报出差异。

### 快照排除项

| 排除 | 理由 |
|---|---|
| 表 `domain_events` | 追加型事件日志，记录发生过什么而不是当前状态；每次进入追加本次写入产生的事件（如上面第 3 条） |
| 表 `domain_event_deliveries` | 上表的逐订阅者投递记录，随追加的事件逐行增长。排除前，取快照要求其中无未处理（0）、无终止（2）的行 |
| 列 | 无。时钟固定，入场写入的时间戳两次相同 |

第一次进入后有行的表：accounts(1)、achievement_consumed_facts(10)、character_achievement_complete(1)、character_condition(1)、character_container_state(1)、character_daily_challenge_entries(3)、character_daily_challenge_periods(1)、character_daily_challenges(1)、character_daily_counters(8)、character_expert_job(1)、character_pvp_record(1)、character_pvp_skill_state(1)、character_settings(1)、character_skills(12)、character_stats(1)、characters(1)、event_activation_state(14)、item_slots(10)、items(10)。

### Checks

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误 |
| 新 Unit 用例 | `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter "FullyQualifiedName~SessionEntryDepartureEndStateTests"` | 8/8 通过 |
| TASK-01 表征与既有 harness 用例 | `--filter "FullyQualifiedName~SessionEntryCharacterizationTests\|…SessionDepartureCharacterizationTests\|…ReplacedSessionDepartureTests\|…SessionDepartureEntryFailureTests\|…Sessions.Lifecycle\|…SessionEntryDepartureEndStateTests"` | 116/116 通过（TASK-01 记录 108，加本单元 8） |
| 新线级用例 ×2（含投递等待与失败断言） | `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --no-build --filter "FullyQualifiedName~SessionEntryRerunWireTests"` | 加入投递等待后重新构建（0 警告），带 PVF 连跑两次均通过（`.local-evidence/spec003-task02/rerun-wire-run{1,2}.txt`） |
| TASK-01 线级表征（Host 有改动） | 同上，`--filter "…SessionEntryWireCharacterizationTests\|…SelectCharacterSuccessCharacterizationTests\|…SelectCharacterCompensationCharacterizationTests"` | `SessionEntryWireCharacterizationTests` 与 `Daily_challenge…` 通过；5 个失败全部在 `verification/baseline-failures.txt` 内 |
| Unit | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter "Category=Unit"` | 全部通过：Application 1446（1438+8）、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| D9 模拟（副本） | 见上 | 正向 8/8 通过；去掉断线后 8/8 失败，两次输出均在 `.local-evidence/spec003-task02/d9-simulation.txt` |

### Remaining

- 线级重跑没有构造公会、婚房、契约人偶、遗迹奖励和补票领取，这些表在新角色首入时为空。它们的重跑依据需在 spec-result 中按代码阅读或单元测试逐项给出。
- 生物运行态的真实清除未经测试，见「其他发现」第 1 条。
- `SessionEntryDepartureEndStateTests` 的失败用例在 TASK-06 后测试体应保持不变。若 D9 改变了 `InjectedEntryFailure` 抛还给命令总线的包装方式，`Causes` 已按内部异常链查找，无需修改。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。
  - 评审者自跑构建与 116 个用例，全部通过。
  - 在副本中独立复跑 D9 模拟：`CompensateAsync` 置空时 8/8 通过；再去掉断线一步，8/8 失败。
  - 确认终态断言不会被 D9 或「发布前合为一笔事务」误伤。
- 采纳的不阻断建议（提交前已补）：
  - 线级快照前等待事件投递处理完，并断言没有失败投递；
  - 补全 D9 反证输出。
- 交给 spec-result 的提醒：
  - 生物运行态只核实到调用层，真实清除待 TASK-06 后经真实服务或实机确认；
  - 补货失败用例刻意不断言出生点（D9(b)）；
  - 公会、婚房、人偶、遗迹、补票的重跑依据未经线级重跑覆盖，需在依据表中另给证据。
