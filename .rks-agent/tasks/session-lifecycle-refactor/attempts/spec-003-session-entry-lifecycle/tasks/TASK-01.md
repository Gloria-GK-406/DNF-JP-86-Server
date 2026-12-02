# TASK-01 — 入场表征（整条命令 + 线级基线录制）

## Task Unit Contract

- Revision: 1
- Outcome and references: 在 Spec baseline 代码上，经公开入口固定选角入场的可观察行为，作为后续全部迁移单元的把关测试。覆盖 Spec RQ-001／AC-001 与 Plan T-001。
- Owned boundary:
  - 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionEntryCharacterizationTests.cs`（`[Trait("Category", "Unit")]`）；
  - 扩展 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.cs` 的选角驱动（可拆出同目录的 partial 文件），只加可选参数与替身，不改既有用例的断言；
  - 新增线级表征 `Server/tests/Dfo.Server.Networking.Tests/Characterization/SessionEntryWireCharacterizationTests.cs` 及其 golden（`Characterization/Golden/` 下新场景名的 `.hex` 文件），golden 由本 Task 在 Spec baseline 代码上录制；
  - 不改生产代码。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 0 警告；
  - 新表征类全部通过；
  - `SessionDepartureCharacterizationTests`、`ReplacedSessionDepartureTests`、`SessionDepartureEntryFailureTests` 等既有 harness 用例仍通过；
  - 新线级表征带 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 连续跑两次都通过（证明 golden 可复现）；
  - `--filter 'Category=Unit'` 全绿。
- Result review: required — 后续每个迁移单元只靠这些测试把关帧序。覆盖缺项或断言过弱时，回归会漏到最终评审，测试本身也暴露不了自己的缺口。

## Detailed Plan

### 1. 整条命令表征（harness）

**驱动扩展**

扩展 `SessionDepartureHarness.SelectAsync`，增加一个可选的入场选项参数（例如 `EntryOptions` record）。选项不改变默认行为，至少支持以下几项：

- 频道：普通（默认）、决斗（`StubChannelEntryPolicy` 的决斗频道，使决斗大厅发布与新人通知生效）、安图恩（Raid 频道）。
- 公会成员：让 `Result.CharacterEntry.GuildMember` 非空，并提供以下替身：
  - 公会名册：已有 `guildRosters`，供公会上线受众使用；
  - 出勤：`IGuildAttendanceDomainService`、`IGuildMonthlyContributionDomainService`、`IGuildOverviewDomainService`。出勤返回「有变化」，面板含本角色与一名在世会友；
  - 每日贡献：`IGuildContributionDomainService`，返回一个可编码的发放回执；
  - 公会地下城：`IGuildDungeonDomainService`；
  - 志愿者：`IGuildVolunteerDomainService`。
- 任务变化：`ISelectCharacterQuestEntryDomainService` 返回一个变化，产生任务进度帧。
- 宠物复活：`ISelectCharacterPetEntryDomainService` 返回一个复活结果。
- 补货增量：`ISelectCharacterEntryInventoryDomainService.ApplyDailyRefillAsync` 返回非空的 `CommittedUpdates`。
- 名册刷新与心情：通过代表切换的消费结果和 `Result` 的 mood 控制；若决斗频道下不易构造，至少覆盖普通频道的 `refreshRoster=true` 加心情非零。
- 尾帧开关：`SelectCharacterDeliveryOptions` 关闭尾帧。
- 遗迹、补票、SAO、成长胶囊：用可计数的替身代替当前的 Default，使其调用次数和顺序可观测；补票注册列表可由选项给出。

替身以记录型方式实现，把调用写入一个共享的有序记录（ledger），以便同时断言领域动作的先后。替身的形态在迁移后必须仍可用：替身实现的是领域服务接口，而不是选角命令的私有方法。

**用例**

每个用例经 `SelectAsync` 跑完整条命令，断言出站帧（`Xo.Messages(connection)` 的类型序列，必要时比对关键字段）与领域状态。

1. **普通频道、全部可选项开启**：本人帧序列从进入批到最后一帧完整断言，包括：
   - 补货增量在进入批最后一帧之后、发布前补充帧之前；
   - 发布前补充帧含名册与心情；
   - 遗迹选择帧；
   - 城镇新人帧；
   - 安图恩会话到达帧；
   - 尾部装备锁、任务进度、宠物复活、虚弱、增值服务、物品使用、8 项配额、公会出勤面板（或本人面板）、贡献发放帧、成长胶囊经验帧、公会地下城、志愿者。

   同时断言 ledger 中领域写入的先后：人偶 → 婚房 → 准备 → 补货 → 发布 → 遗迹 → 补票 → 热键 → 任务 → 宠物 → 出勤 → 贡献 → 志愿者。
2. **他人帧**：同区城镇同伴收到城镇新人通知；好友与最近队友各收到上线通知；在世会友收到公会上线通知与出勤面板。断言各受众收到的帧，以及跨受众登记先后（以 `Xo` 的全局登记顺序或 `Projections.Published` 的顺序为准）。
3. **决斗频道**：本人收到决斗大厅快照、候选（若可构造代表）、每日任务，同在决斗大厅的已就绪同伴收到 `PvpParticipantPublished`；就绪集包含新会话。
4. **安图恩频道**：本人额外收到 `AntonRaidTownArrived`，位于会话到达帧之前。
5. **尾帧开关关闭**：
   - 只登记进入批，不登记补货增量、补充帧及其后的本人尾帧；
   - 领域动作（补货、任务同步、宠物复活）仍执行，就绪集未标记（与现状一致：决斗大厅只在尾帧开启时标记）；
   - 好友与公会他人帧仍登记。

   以上每条都以现状实际行为为准；若与此处描述不符，以现状为准写断言，并在 Result 中说明。
6. **顶替先后**：同连接与跨连接顶替时，旧会话的离场帧（本人必达段与同伴段）在新会话进入批第一帧之前登记。若 `ReplacedSessionDepartureTests` 已完整覆盖，只引用它，不重复写。

所有断言以 Spec baseline 代码的实际输出为准；断言写成迁移后也必须成立的形式，即只观察出站帧、领域状态和替身记录，不观察命令私有方法与单元名。

### 2. 线级 golden（基线录制）

新增 `SessionEntryWireCharacterizationTests`（`[PvfFact]`、`[Collection(CharacterizationCollection.Name)]`），只有一个用例：仿照 `SelectCharacterSuccessCharacterizationTests` 的登录、建角、选角流程，以新场景名（例如 `j-session-entry`）调用 `CharacterizationTranscript.AssertMatchesAsync`，不做 `ReviewedEntryIdentities` 的类型断言（该断言在基线上已失败）。

golden 用 `DFO_CHARACTERIZATION_RECORD=1` 在 Spec baseline 代码上录制，提交到 `Golden/`；再以非录制模式连续跑两次，证明可复现。

另外在本地（不入库）用 `DFO_CHARACTERIZATION_RECORD=1 DFO_CHARACTERIZATION_RECORD_DIR=.local-evidence/spec003-wire-baseline` 录下 `SelectCharacterCompensationCharacterizationTests` 两个场景的实际帧记录，供 TASK-06 比对 D9 差异。在 Result 中写明录制命令与位置。

### 3. 执行顺序

1. 读 harness、`SessionDepartureCharacterizationTests`、`SelectCharacterLifecycleTests`（找现成替身与可编码的帧数据）、`GameSelectCharacterCommand.cs`，确认各可选分支的触发条件。
2. 先跑通普通频道、全部可选项开启的用例，再扩展其余用例。
3. 录制线级 golden 并复跑。
4. 跑 Required checks。

### 4. Result 中需要记录的内容

- 表征清单：每个用例覆盖 RQ-001 的哪几点；
- 未能覆盖的分支（例如无法构造的条件）及原因；
- golden 录制命令与复跑结果。

## Result

- Outcome: done

### Changed

- `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.cs`：类改为 `partial`；`SelectAsync` 增加可选参数 `SessionEntryOptions? entry`（默认 `SessionEntryOptions.Plain`，行为与原先一致）；原有选角替身（过期物品、人偶、婚房、准备、补货、热键、任务、宠物）改为同时向 `EntryLedger` 记账，答复不变；`NoQuestChange`／`NoPetRevival` 由可开关的 `RecordingQuests`／`RecordingPets` 取代。既有用例的断言未改。
- 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.Entry.cs`：`SessionEntryOptions`（频道种类、公会会友、公会出勤是否有变化、任务变化、宠物复活、补货增量、心情、尾帧开关、SAO、成长胶囊、彩票实验、总匹配代表、代表切换待消费、补票注册、真实进入批、按功能组装帧、遗迹选择），以及对应的领域服务替身（全部实现领域接口，经 `EntryLedger` 记录调用顺序）。
- 新增 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionEntryCharacterizationTests.cs`（`Category=Unit`，11 个用例）。
- 新增 `Server/tests/Dfo.Server.Networking.Tests/Characterization/SessionEntryWireCharacterizationTests.cs` 与 golden `Characterization/Golden/j-session-entry.player.hex`（在 Spec baseline 代码上录制）。
- 未改任何生产代码。

### Why（重要取舍）

- **用生产进入批而不是替身帧**：用例开启 `RealEntryBatch`，进入批由 `SelectedCharacterStateMessageFactoryService` 产出。这样关系帧（好友、黑名单）、决斗记录与总匹配队伍、公会成员信息、转职管理信息、NPC 好感、公会属性 Buff 在批内的位置都被逐帧固定；迁移把它们改由参与者交出后，帧序仍由同一断言把关。为让生产工厂能编码，harness 给生命周期结果补齐 5 个称号册分类、3 个日程、4 个角色容器和公开身份（`Encodable`），均为空值。departure 用例仍走原单帧替身，不受影响。
- **只断言可观察物**：本人帧按消息逐条展平比较（不比较登记批次的切分，迁移后批次切分可能变化而线上帧序不变）；跨受众先后用全局登记顺序的「受众:帧」时间线；领域动作只断言写入类标签的先后；读取类标签（遗迹选择、SAO、公会面板、公会地下城、成长胶囊、志愿者、决斗大厅读取）不在写入集合内，其时机只经它们产生的帧固定，迁移后读取时机可在不改变帧序的前提下调整。
- **决斗频道用 TotalMatchDuel**：只有该种类同时允许候选投影与每日任务／斗技场上下文；FreeDuel 不产生这两类帧。
- **决斗房间替身**：会话入场服务在决斗频道会读房间列表（`RoomsOn`），原 `PvpRoomStandIn` 对此抛异常。没有改替身本身，而是在选角驱动里包一层只答复空列表的装饰。
- **尾帧关闭放在决斗频道**：这样才能同时观察「就绪集未标记」。

### 表征清单（RQ-001）

| 测试 | 覆盖 RQ-001 |
|---|---|
| `SessionEntryCharacterizationTests.A_full_entry_sends_the_selected_character_every_frame_in_the_reference_order` | (2) 本人完整帧序：公会成员、任务变化、宠物复活、补货增量（进入批末帧之后、补充帧之前，并核对槽位与物品）、名册刷新加心情、遗迹选择、城镇新人、安图恩会话到达、尾部装备锁、虚弱、增值服务、物品使用、8 项配额（按族顺序、受众为本会话）、SAO、彩票、公会出勤面板、贡献发放（核对槽位）、成长胶囊经验（核对 1234）、公会地下城、志愿者；入场后领域状态 |
| `…A_full_entry_makes_its_domain_writes_in_order` | (2) 领域写入先后：过期物品 → 人偶 → 婚房 → 准备 → 补货 → 发布 → 遗迹恢复 → 补票×3（按注册顺序） → 热键 → 任务 → 宠物 → 出勤 → 月度出勤 → 贡献（志愿者为读取，不在写入集合内，其时机由末尾两帧志愿者帧固定） |
| `…A_plain_entry_sends_only_the_unconditional_frames` | (2) 各条件分支关闭时对应帧均不出现（无心情、无补货增量、无遗迹选择帧、无任务／宠物／SAO／彩票／公会帧）；城镇同伴、好友、最近队友仍收到；无公会时会友无帧 |
| `…A_full_entry_tells_everyone_else_in_one_order_across_audiences` | (2) 他人帧受众与先后：城镇同区（`TownParticipantPublished`）、好友（`FriendCameOnline`）、最近队友、公会会友（上线通知，带频道 11；出勤面板与本人同一投影）；全局时间线固定他人帧与本人帧的交错位置；投影受众逐项核对 |
| `…An_unchanged_guild_attendance_sends_only_the_members_own_panel` | (2) 公会出勤「无变化」分支：本人在出勤面板的位置改为登记 `GuildInfoMessage` 加 `GuildHallInfoMessage`；会友只收到上线通知、收不到面板；不发布 `GuildInfoPanel` 投影 |
| `…A_duel_entry_sends_the_lobby_and_announces_the_newcomer_to_ready_duellists` | (2) 决斗频道：大厅快照 → 总匹配候选 → 每日任务 → 斗技场上下文，之后同伴收到 `PvpParticipantPublished`，再接尾部装备锁；就绪集含新会话；`pvp-ready` 写入位于热键之后、任务之前 |
| `…A_duel_entry_completing_a_representative_switch_does_not_refresh_the_roster` | (2) 名册刷新为假的分支：补充帧无名册、无心情帧 |
| `…A_raid_entry_sends_the_raid_town_arrival_before_the_session_arrival` | (2) 安图恩频道：`AntonRaidTownArrived` 紧接城镇同伴通知之后、`AntonRaidSessionArrived` 之前 |
| `…An_entry_without_post_marker_frames_sends_the_batch_and_still_writes` | (2) 尾帧开关关闭：本人只收到进入批及公会出勤面板、贡献发放；城镇同伴与决斗同伴无帧；就绪集未标记；补货、任务、宠物、出勤、贡献仍执行；好友、最近队友、公会会友仍收到 |
| `…A_same_connection_switch_registers_the_whole_departure_before_the_entry` | (2) 同连接顶替：旧会话离开的有序组（首条为本人必达的商店关闭通知，其余为同伴段）全部先于新会话进入批第一帧登记 |
| `…A_cross_connection_displacement_registers_the_whole_departure_before_the_entry` | (2) 跨连接顶替：同上 |
| `SessionEntryWireCharacterizationTests.Login_create_and_select_send_the_recorded_entry_transcript` | (1) 线级：登录、建角、选角整段逐字节对照 golden `j-session-entry` |
| `SessionDepartureCharacterizationTests.*_announces_the_departure_before_the_arrival`（既有） | (2) 顶替时离场通知先于城镇到达与好友上线通知，已覆盖，未重复 |
| `SelectionLifecycleWholeCommandTests`（既有） | (3) 保留为证据，未改 |

### 与 Task 描述不符的现状（断言以现状为准）

1. **尾帧开关关闭时本人并非只收到进入批**：公会出勤面板（`GuildInfoPanel` 投影，本人与会友各一）与每日贡献发放帧（`InventoryDeltaMessage`）不受开关控制，仍登记给本人。另外城镇发布本身受开关控制，同区同伴收不到 `TownParticipantPublished`；遗迹选择读取与志愿者读取也不执行；补票、热键照常执行。
2. **出勤与贡献之间还有月度出勤写入**（`IGuildMonthlyContributionDomainService.RecordAttendanceAsync`），ledger 中记为 `monthly-attendance`。
3. **总匹配队伍帧不限于决斗频道**：账号有总匹配队伍时，`PvpTotalMatchTeamInfo` 在任何频道都紧跟决斗记录出现在进入批内；只有候选投影限于总匹配频道。
4. **城镇新人帧的最后一帧随心情变化**：同区同伴的当前视图在 harness 中即所选角色的入场视图，心情非零时新人帧末尾多一帧同伴的 `CurrentUserStateMessage`。
5. **遗迹选择帧只在有可选地下城时发送**：`DungeonIds` 为空时选择读取照常执行但不登记帧，因此用 `RuinsSelection` 选项给出一个地下城。
6. **公会出勤两个分支的帧不同**：「有变化」时面板经投影发给全体在世会员（含本人）；「无变化」时只给本人直接登记公会信息帧加公会大厅帧。两者均已覆盖。

### 未能覆盖的分支

- 心情非零但出生点为临时（`Spawn.IsTransient`）时不发心情帧的分支：harness 的生命周期结果出生点固定为非临时，未构造。
- 物品使用快照非空时的冷却帧（`ItemUsageCooldownProjection.Snapshot`）：替身的物品使用快照恒为空，只覆盖了空快照下的计数帧。
- 公会出勤、贡献、公会上线读取的容忍失败分支（属失败路径，由 TASK 的 D9 部分处理）。
- 队伍城镇刷新（`PartyTownRefreshObservedPartiesAsync`）在本世界中没有队伍，不产生帧。
- FreeDuel／TraditionalDuel／MatchmakingDuel 各自的差异只经 TotalMatchDuel 一种覆盖。
- 大厅快照与好友／黑名单帧的内容未逐字段断言（只断言帧类型与位置；线级 golden 对单人流程逐字节固定）。
- `EnsureCurrent` 中途失效等失败路径不在本 Task 范围。

### Golden 录制与复跑

- 录制：`DFO_CHARACTERIZATION_RECORD=1 PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --no-build --filter "FullyQualifiedName~SessionEntryWireCharacterizationTests"` → 写入 `Characterization/Golden/j-session-entry.player.hex`（226 个有效行，含 1 个浮动帧 NOTI 0x0015）。
- 再录一次到 `.local-evidence/spec003-wire-baseline/j-rerecord/`（`DFO_CHARACTERIZATION_RECORD_DIR`），与入库 golden `cmp` 逐字节一致。
- 重新构建后非录制模式连续两次运行：均通过（1/1）。
- `SelectCharacterCompensationCharacterizationTests` 本地录制（不入库）：`DFO_CHARACTERIZATION_RECORD=1 DFO_CHARACTERIZATION_RECORD_DIR=$PWD/.local-evidence/spec003-wire-baseline/run{1,2} PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --no-build --filter "FullyQualifiedName~SelectCharacterCompensationCharacterizationTests"`，两次各得 `b-select-cleanup-failure.{peer,requester}.hex` 与 `b-select-quest-failure.{peer,requester}.hex`，run1 与 run2 四个文件逐字节一致，供 TASK-06 比对 D9 差异。

### Checks

| 检查 | 命令 | 结果 |
|---|---|---|
| 构建 | `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误 |
| 新表征 | `dotnet test … --filter "FullyQualifiedName~SessionEntryCharacterizationTests"` | 11/11 通过 |
| 既有 harness 用例 | `--filter "FullyQualifiedName~SessionEntryCharacterizationTests\|…SessionDepartureCharacterizationTests\|…ReplacedSessionDepartureTests\|…SessionDepartureEntryFailureTests\|…Sessions.Lifecycle"` | 108/108 通过 |
| 线级表征 | `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Networking.Tests -c Release --no-build --filter "FullyQualifiedName~SessionEntryWireCharacterizationTests"` ×2 | 两次均通过 |
| Unit | `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter "Category=Unit"` | 全部通过：Application 1438（基线 1427 + 新增 11）、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| Application 全量（含 PVF，评审前一轮） | `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build` | 25 个失败，全部在 `verification/baseline-failures.txt` 内（与基线 Application 25 一致） |

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。评审者自跑：构建 0 警告；新表征与既有 harness 用例 27/27 通过；线级 golden 带 PVF 连跑两次通过；本地录制 run1／run2 与 j-rerecord 逐字节一致。
- 采纳的不阻断建议（提交前已补）：
  - 公会出勤「无变化」分支，新增用例 `An_unchanged_guild_attendance_sends_only_the_members_own_panel`；
  - `"volunteers"` 移出写入集；
  - 未覆盖分支补列两项。
- 交给后续单元的提醒：
  - harness 替换了整个 `PrepareAsync`，准备服务内功能写入之间的先后与数据依赖，本单元未固定。TASK-05 须以第 2 类等价改指的测试（如 `SelectCharacterProductionStateTests`）把关，并在其 Result 写明。
  - 配额受众断言要求 `TheseSessions`，好友与公会要求 `TheseCharacters`。迁移不得改变受众的表达形式。
