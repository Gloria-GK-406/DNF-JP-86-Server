# TASK-04 — 发布后阶段迁出为参与者

## Task Unit Contract

- Revision: 1
- Outcome and references: 选角命令在发布之后改为调用编排方的发布后阶段执行器。现状 §1.2 第 14～31 步（不含发布本身）全部成为在各自协议切片登记的进入参与者，或成为编排方的本体帧槽位。覆盖 Spec RQ-003、RQ-004 的发布后部分（AC-003、AC-004）；Plan T-004。
- Owned boundary:
  - **新增参与者**：在 `Server/src/Dfo.Server.Protocol/Game/<功能切片>/` 下新增参与者，并在各切片注册处登记；
  - **编排方**：`Game/SelectCharacter/Entry/` 中的编排方按需加入本单元用到的机制依赖，以及本体帧槽位的产出（尾部装备锁、增值服务）；
  - **选角命令**：`GameSelectCharacterCommand.cs` 删除已迁出的代码与对应构造依赖，包括构造期 `new` 的四个跨切片对象；
  - **删除**：只为选角存在的 `GuildAttendanceDelivery`；`GuildDailyContributionDelivery` 保留给聊天使用，选角改用参与者；
  - **测试支撑**：`Server/tests/Support/ProtocolAlgorithmFixture.cs` 在未提供编排方时，自动用全部生产进入参与者组装真实编排方（反射发现 Protocol 程序集中 `ISessionEntryParticipant` 的实现，各自经 `Create<T>` 从同一组替身构造），与现有 `Departures` 的做法一致；
  - **第 2 类测试**：只做等价改指，并在 Result 中逐条记录；
  - 不改 TASK-01、TASK-02 的表征与终态测试的测试体。
- Required checks:
  - Release 构建 0 警告；
  - TASK-01 表征（含线级 `SessionEntryWireCharacterizationTests`，带 PVF）、TASK-02 终态测试、`SelectionLifecycleWholeCommandTests` 全部通过；
  - TASK-03 的编排方与结构测试通过，结构扫描找到本单元全部新参与者且无违规；
  - `--filter 'Category=Unit'` 全绿；
  - 带 PVF 的 Application 全量失败身份是基线子集；
  - `check.py` 通过。
- Dependencies: TASK-03
- Result review: required — 本单元改动面跨十余个切片与选角命令；读库位置（事务内外）的改变只有在对应条件分支被表征覆盖时才会暴露。

## Detailed Plan

### 槽位与参与者

槽位顺序、边界与保护以 Plan 与 TASK-03 的 `SessionEntrySlots` 为准。每个参与者的行为逐字保留现状，包括 `IsInWorld` 检查、尾帧开关条件与帧的登记方式（CMD、NOTI、显式投递不互换）。

| 槽位 | 参与者职责（现状出处） | 建议位置 |
|---|---|---|
| Ruins | 恢复奖励（写）；尾帧开启时读选择并交出选择帧（现状在单元外读，现改在本参与者事务内） | `Game/DarkElfRuins/` |
| TicketRefill | 构造时按 `SelectionOrder` 排序并校验唯一；首步执行第一项，其余经 `Then` 各一笔，单元名用注册名；`false` 不中止，异常中止 | 补票相关协议切片（不放在 `Entry/` 机制目录） |
| Hotkeys | `DemandCurrent`，`StandingOf` 未隔离，连接仍属该角色，激活热键档案；职业 10 用 keyType 1 | 客户端设置相关切片 |
| Town | 尾帧开启且发布计划有城镇时，执行现状 `PublishCommittedEntryAsync` 全部步骤；经上下文的 `Outbox`／`Projections` 调用现有城镇与队伍投影助手 | `Game/TownProjection/` |
| AntonArrival | 尾帧开启时：Raid 频道发 `AntonRaidTownArrived`，然后对所有频道发 `AntonRaidSessionArrived` | `Game/AntonRaid/` |
| RelationPresence | 读好友观察者与最近队友观察者（现状在只读单元内，现改为事务外读），在世时投影 | 好友或关系切片 |
| GuildPresence | 是公会成员且频道号在 1～255 时，读名册（失败只记日志、返回空），在世时投影 | `Game/GuildPresence/` |
| PvpLobby | 尾帧开启且发布计划有大厅时：快照帧 → 标记就绪 → 若本角色是总匹配代表则投候选（队伍在本参与者内重读）→ 支持匹配时投每日任务 → 有受众时通知新人。候选与每日任务投影用上下文的 `Outbox` 临时构造 | PvP 相关切片 |
| TrailingEquipmentLock | 本体帧槽位：尾帧开启时由编排方从快照产出 | 编排方 |
| Quests | 写：同步任务，有变化时替换快照，尾帧开启时交出任务进度帧 | 任务切片 |
| Pet | 写：复活宠物，有变化时替换快照，尾帧开启时交出宠物复活帧 | 宠物切片 |
| Weakness | 尾帧开启且在世时交出虚弱帧 | `Game/Weakness/` |
| PremiumService | 本体帧槽位 | 编排方 |
| ItemUsage | 尾帧开启时读快照（现状在只读单元内，现改为事务外读），在世时逐条登记 | 物品使用切片 |
| UsageQuotas | 尾帧开启时按现状顺序投 8 项配额 | 配额切片 |
| Sao | 尾帧开启且有状态时交出当前楼层帧 | SAO 切片 |
| LotteryExperiment | 尾帧开启且实验开启时交出状态帧并记日志 | 状态同步或彩票切片 |
| GuildAttendance | 写，容忍：是公会成员且在世时记录出勤与月度出勤；读面板（读取失败用空面板并记日志）；有变化且面板有成员时通知全体成员，否则交出本人面板与公会大厅帧 | `Game/GuildAttendance/` |
| GuildContribution | 写，容忍：是公会成员且在世时发放每日贡献；在世时交出发放帧 | `Game/GuildAttendance/` |
| GrowthCapsule | 尾帧开启、有技能镜像且读到胶囊时交出经验帧 | 成长胶囊切片 |
| GuildDungeon | 尾帧开启时：非公会成员交出空的地下城帧，否则读进度后交出（现状在只读单元内，现改为事务外读） | `Game/GuildDungeon/` |
| GuildVolunteer | 写，保护本会话：尾帧开启且是公会成员时执行现状 `GuildVolunteerDelivery` 的单元内容并交出帧。可把该静态类拆出纯函数供两处复用，另两处调用方行为不变 | `Game/GuildVolunteers/` |

### 接入 TASK-03 的实际接口

以 TASK-03 Result 为准：

- 命令在发布后依次调用：
  1. 构造 `SessionEntryState`；
  2. `Select(session, character)`；
  3. `Prepare(snapshot)`；
  4. `Publish(publication)`；
  5. `RunPostPublicationAsync(execution, entry, body, ct)`。
- 发布后两个本体槽位（`TrailingEquipmentLock`、`PremiumService`）由一个 `ISessionEntryBody` 实现产出，放在选角切片的工厂旁。TASK-05 再扩展它承接发布前的本体段。
- 补票参与者的写法（主控决定）：
  - 给写槽位增加一种「只交步骤」的形态，例如边界 `Steps`，或写槽位上的一个标志。这种槽位的参与者本体在无事务下执行，只能调用 `Then`，不能交帧，也不能替换快照。
  - 每个步骤各占一笔单元，单元名取步骤自己的 `UnitName`（即注册中的 `SelectionWorkUnitName`），保护策略用槽位声明。
  - `TicketRefill` 槽位使用这种形态，从而既保留每项现状的单元名，也不留空单元。
  - 本单元在编排方测试中补上该形态的测试，结构守护照常覆盖。
- 有条件的写参与者不得多开空单元（TASK-03 评审建议 3）。现状中，以下参与者在条件不满足时根本不开单元，迁移后要保持：
  - 公会出勤、每日贡献：非公会成员或不在世时；
  - 志愿者：尾帧关闭或非公会成员时。

  这些参与者也用「只交步骤」形态：先在无事务下判断条件，再经 `Then` 交出写步骤。若要求容忍，同样由槽位声明。Result 中列出每个写参与者在各条件下的单元数，并与现状对照。
- 栅栏报错文本提到「离开」，这一点留到阶段 7 中性化，本单元不改。

### 命令侧

发布之后，命令构造发布后状态（会话、频道、快照、发布结果、尾帧开关、执行上下文），然后调用编排方的发布后执行器。原来散在命令里的 `EnsureCurrent` 由编排方在槽位之间统一检查。命令的失败处理（补偿）本单元不动，由 TASK-06 处理。

### 事务外读库

若 Ruins 以外的无事务参与者在事务外读库失败（存储要求环境事务），把该参与者所在槽位改为写边界、不加保护，并在 Result 中记录。这属于 Plan「Next Planning Boundary」预留的调整。

### 第 2 类测试

预计受影响的有三处，都在 Result 中逐条列出原断言与改后断言：

- `SelectCharacterLifecycleTests` 的 `SelectionUnits` 单元名白名单与 `DispatchedCommands` 映射：补票、遗迹单元名不变；只读单元名单会减少；
- `SelectCharacterTicketRefillTests`；
- 直接构造命令的驱动 `SelectionStageBehaviorDriver`。

### 检查顺序

1. 先迁 2～3 个参与者（建议 Quests、Pet、Weakness）。
2. 跑 TASK-01 表征，确认编排方接线正确。
3. 再分批迁移其余参与者，每批之后跑表征。
4. 最后跑 Required checks。

## Result

- Outcome: done

### Changed

**机制扩展（主控决定的「只交步骤」形态）**

- `SessionEntrySlots.cs`：新增边界 `SessionEntryBoundary.Steps`。参与者本体在无事务下执行，只能 `Then`；每个步骤各占一笔写单元，单元名取步骤的 `UnitName`，保护与容忍由槽位声明。
  - `TicketRefill`、`GuildAttendance`、`GuildContribution`、`GuildVolunteer` 改用 `Steps`，并去掉槽位上的单元名（原 `RefillOnlineTickets` 空单元随之消失）。
  - 一致性规则改为「非 `None` 边界只在发布后」；容忍与保护要求边界非 `None`。
- `SessionEntryCoordinator.cs`：
  - 新增 `Mode.Steps`。该模式下 `Frames`、`Outbox`、`Projections`、`Replace`、`Decline` 都不可用，只有 `Then` 可用。
  - 步骤执行逻辑抽成 `RunNextAsync`，供写槽位与步骤槽位共用。
  - 步骤槽位参与者本体若抛错，进入终止（容忍只作用于步骤的事务）。
- `ISessionEntryParticipant.cs`：只更新 `Then`、`Replace` 和 `ISessionEntryStep` 的注释。

**参与者清单**（20 个，均为 `internal sealed`，各自在本切片注册处用 `AddSessionEntryParticipant<T>()` 登记）

| 槽位 | 类 | 位置 | 边界／保护 | 登记处 |
|---|---|---|---|---|
| Ruins | `DarkElfRuinsEntryParticipant` | `Game/DarkElfRuins/` | Write，Recipient，`RecoverDarkElfRuinsRewards` | `DarkElfRuinsRegistration` |
| TicketRefill | `OnlineTicketRefillEntryParticipant`（步骤 `Refill`） | `Game/OnlineTicketRefill/`（新切片） | Steps，Recipient；每项一笔，单元名为注册的 `SelectionWorkUnitName` | `OnlineTicketRefillProtocolRegistration`，由 `ProtocolModule` 调用 |
| Hotkeys | `HotkeyProfileEntryParticipant` | `Game/SaveHotkeys/` | None | `SaveHotkeysRegistration` |
| Town | `TownPresenceEntryParticipant` | `Game/TownProjection/` | None（用上下文的 `Projections` 调用城镇与队伍投影助手） | `TownProjectionRegistration` |
| AntonArrival | `AntonRaidArrivalEntryParticipant` | `Game/AntonRaid/` | None | `AntonRaidRegistration` |
| RelationPresence | `RelationPresenceEntryParticipant` | `Game/UnitedFriend/` | None（事务外读观察者） | `UnitedFriendRegistration` |
| GuildPresence | `GuildPresenceEntryParticipant` | `Game/GuildPresence/` | None（事务外读名册；读失败只记日志，名册按空处理） | `GuildPresenceRegistration` |
| PvpLobby | `PvpLobbyEntryParticipant` | `Game/PvpChannelInfo/` | None（参与者内重读队伍；候选与每日任务投影用上下文的 `Outbox` 临时构造） | `PvpChannelInfoRegistration` |
| TrailingEquipmentLock | 本体 `SelectedCharacterEntryBody` | `Game/SelectCharacter/`（工厂旁） | 本体帧槽位 | `SelectCharacterRegistration`（`ISessionEntryBody` 单例） |
| Quests | `QuestSynchronizationEntryParticipant` | `Game/QuestProgress/` | Write，`SynchronizeSelectedCharacterQuests` | `QuestProgressRegistration` |
| Pet | `PetRevivalEntryParticipant` | `Game/Creatures/` | Write，`ReviveSelectedCharacterPet` | `CreaturesRegistration` |
| Weakness | `WeaknessEntryParticipant` | `Game/Weakness/` | None | `WeaknessRegistration` |
| PremiumService | 本体 `SelectedCharacterEntryBody` | 同上 | 本体帧槽位 | 同上 |
| ItemUsage | `ItemUsageEntryParticipant` | `Game/StateSynchronization/` | None（事务外读） | `StateSynchronizationRegistration` |
| UsageQuotas | `UsageQuotaEntryParticipant` | `Game/StateSynchronization/` | None | 同上 |
| Sao | `SaoTowerEntryParticipant` | `Game/`（与 `SaoTowerProjection.cs` 同层，SAO 无独立切片目录） | None | `ProtocolModule`（紧随 SAO 编码器注册） |
| LotteryExperiment | `LotteryCounterEntryParticipant` | `Game/StateSynchronization/` | None | `StateSynchronizationRegistration` |
| GuildAttendance | `GuildAttendanceEntryParticipant`（步骤 `Record`） | `Game/GuildAttendance/` | Steps，容忍；`RecordGuildAttendance` | `GuildAttendanceRegistration` |
| GuildContribution | `GuildContributionEntryParticipant`（步骤 `Award`） | `Game/GuildAttendance/` | Steps，容忍；`GuildDailyContribution` | 同上 |
| GrowthCapsule | `GrowthCapsuleEntryParticipant` | `Game/GrowthCapsule/` | None（事务外读） | `GrowthCapsuleRegistration` |
| GuildDungeon | `GuildDungeonEntryParticipant` | `Game/GuildDungeon/` | None（事务外读） | `GuildDungeonRegistration` |
| GuildVolunteer | `GuildVolunteerEntryParticipant`（步骤 `Project`） | `Game/GuildVolunteers/` | Steps，Session；`guild-volunteer-projection` | `GuildVolunteerRegistration` |

另有以下改动：

- `SelectCharacterRegistration` 登记 `SessionEntryCoordinator` 单例与 `ISessionEntryBody`。
- `GuildVolunteerDelivery` 拆出纯函数 `Messages(panel, session, now, includeRoster)`。`SendAsync` 改为调用它，另两处调用方（地图加载、公会信息）的行为不变。
- 删除 `GuildAttendanceDelivery.cs`。`GuildDailyContributionDelivery` 保留给聊天使用。

**选角命令**（`GameSelectCharacterCommand.cs`）

- 发布后流程改为：构造 `SessionEntryState` → `Select` → `Prepare(补货后快照)` → `Publish(PublishAsync 结果)` → `coordinator.RunPostPublicationAsync(execution, entry, body, ct)`。
- 删除原第 366～569 行的发布后代码，以及 `TicketRecipient`、`ActivateHotkeysAsync`、`MarkPvpReadyAsync`、`SynchronizeQuestsAsync`、`RevivePetAsync`、`PublishCommittedEntryAsync`、`ProjectWeaknessAsync`、`ProjectItemUsageAsync`、`AnnounceToRelationObserversAsync`、`ProjectQuotaAsync`、`AnnounceToGuildAsync`。
- 构造函数不再 `new` 任何对象，同时删除未使用的 using。
- 发布前部分与失败处理（含 `CompensateAsync`）未动。
- 现存构造依赖共 24 项：`users`、`channels`、`stateMessages`、`selectedSessions`、`outbox`、`closures`、`departure`、`units`、`preparation`、`inventoryEntry`、`sessionEntry`、`expiredItems`、`puppets`、`housingEntry`、`logger`、`delivery`、`clock`、`relations`、`identities`、`pvpRecords`、`pvpTotalMatchTeams`、`representativeSwitch`、`coordinator`、`body`。
  - 本单元删去 25 项（原 47 项）：`townAreas`、`projections`、`projectionState`、`parties`、`questEntry`、`petEntry`、`lotteryCounterExperiment`、`weaknessState`、`itemUsage`、`clientSettings`、`sao`、`ticketRefills`、`ruins`、`pvpRooms`、`totalMatchCandidates`、`dailyMissions`、`colosseum`、`guilds`、`attendance`、`monthly`、`overviews`、`guildDungeons`、`contributions`、`volunteers`、`growthCapsules`。

**测试支撑**

- `ProtocolAlgorithmFixture`：
  - 未提供 `SessionEntryCoordinator` 时，用 `Entries(...)` 组装真实编排方。参与者经反射找出 Protocol 程序集中全部 `ISessionEntryParticipant` 实现（`EntryParticipantTypes`），各自用 `Create<T>` 从同一组替身构造，与 `Departures` 的做法一致。
  - 默认替身补两项：`IParticipantTransactionFence` 取独立的事务作用域；`ISessionEntryBody` 取生产 `SelectedCharacterEntryBody`。
- `SessionDepartureHarness.cs`：只在构造列表中加入 `Scope`（构造方式）。这样栅栏与工作单元是同一个事务作用域，harness 中参与者若自开事务会被拦下，与生产一致。

### Why

- 「只交步骤」让条件写参与者与补票在不适用时一笔单元都不开，与现状逐项一致；单元名也全部沿用现状。

**各写参与者在各条件下的单元数**（现状 → 迁移后）

| 参与者 | 条件 | 现状 | 迁移后 |
|---|---|---|---|
| Ruins | 总是 | 1 写 | 1 写（遗迹选择读改在同一事务内，经合同批准） |
| TicketRefill | 注册 N 项 | N 写 | N 写（单元名不变；无「RefillOnlineTickets」空单元） |
| TicketRefill | 0 项 | 0 | 0 |
| Quests／Pet | 总是 | 各 1 写 | 各 1 写 |
| GuildAttendance | 非会员或不在世 | 0 | 0 |
| GuildAttendance | 会员在世且写成功 | 1 写 + 1 只读（`ReadGuildAttendancePanel`） | 1 写（面板在同一写事务内、两项记录之后读） |
| GuildAttendance | 会员在世且写失败 | 1 写（回滚） | 1 写（回滚） |
| GuildContribution | 非会员或不在世 | 0 | 0 |
| GuildContribution | 会员在世 | 1 写 | 1 写 |
| GuildVolunteer | 尾帧关闭或非会员 | 0 | 0 |
| GuildVolunteer | 尾帧开启且是会员 | 1 写（Session 保护） | 1 写（Session 保护） |

**不再打开的只读单元**：`ReadFriendObservers`、`ReadRecentPartnerObservers`、`ReadGuildPresenceObservers`、`ReadItemUsageSnapshot`、`ReadGuildDungeonProgress` 改为事务外读取；`ReadGuildAttendancePanel` 改为在出勤写事务内读取。

**事务外读库**：未出现失败，无需按 Plan 预留改为写槽位。依据如下：

- `SqliteDatabase.ReadAsync` 与 `AmbientStoreAccess.ReadAsync` 在没有环境事务时用独立连接或一次性事务读取，生产中只有 `EpicBookDomainService` 会自行 `Begin`。
- harness 用同一 `Scope` 作栅栏，表征与终态测试全部通过。
- 带 PVF 的 Application 全量失败身份是基线子集。

**逐字保留的要点**

- `IsInWorld` 检查保留在原位：城镇三处、好友与最近队友、公会上线、虚弱、物品使用（含逐帧）、出勤与贡献（发起前）、贡献帧。
- 尾帧开关条件逐项照搬。SAO 只在开关开启时读取；出勤与贡献不受开关控制。
- 帧登记方式不变：原 `RegisterExplicitAsync` 仍用 `Frames.RegisterExplicitAsync`；原 `RegisterNotiAsync` 用 `Frames.RegisterAsync`，按 NOTI 分类登记；原 `projections.ProjectAsync` 用 `Frames.NotifyAsync`，或在城镇中经 `context.Projections` 直通。
- 受众形式不变：安图恩与配额用 `TheseSessions`；好友、最近队友、公会上线、出勤面板、决斗新人用 `TheseCharacters`。
- 日志模板原文保留：公会上线读取失败、出勤记录失败、面板读取失败、贡献失败、彩票实验。
- A21 依据注释随代码迁移：遗迹 02F7、热键 1C7 的 keyType、RQ-050、决斗新人通知。

**与现状的细节差异（均不改变帧、受众与先后）**

1. 当前性检查（`EnsureCurrent`）改由编排方在每个有工作的槽位之前、每笔写单元提交之后统一做。参与者内部的中间检查（决斗大厅各步之间、各配额之间）去掉了；热键与城镇之间、彩票之后等处则多了一次检查。在同一作业内，会话不会在参与者执行中途被其他作业改变。
2. 贡献帧的 `IsInWorld` 检查从提交后提前到步骤内、提交前。两者处于同一作业，中间不会插入其他作业。
3. 公会地下城的读取挪到成长胶囊的读与帧之后；帧序不变。
4. 容忍槽位：业务失败由参与者按原文记日志并 `Decline`，编排方再记一条通用 Warning，所以会有两条日志。提交回滚只由编排方记通用日志，原文那条不再出现。
5. 彩票实验日志的 logger 类别从命令改为参与者。
6. 决斗队伍在参与者内（`MarkPvpReady` 之后）重读，不再沿用发布前读到的值。发布前的进入批仍读一次，用于决斗记录帧。
7. 遗迹选择读在恢复奖励的写事务内、恢复之后读，帧在提交后登记（合同批准）。

### 第 2 类测试改动（逐条）

1. **`SelectCharacterLifecycleTests.SelectionUnits.ReadOnlyAsync` 白名单**
   - 原：`[Preflight…, ReadItemUsageSnapshot, ReadSelectedCharacterRelations, ReadSelectedCharacterPvpRecord, ReadFriendObservers, ReadRecentPartnerObservers]`。
   - 新：去掉 `ReadItemUsageSnapshot`、`ReadFriendObservers`、`ReadRecentPartnerObservers`。
   - 等价理由：这是白名单；三项读取已不开只读单元。删除后断言更严，同时证明它们不再开单元。
2. **`SelectionUnits.WriteAsync` 单元名映射**：未改。参与者沿用全部单元名，补票步骤名也不变；`DispatchedCommands` 断言原样通过。
3. **`RecordingCommandBus.Observe` 与 `Bus.State`**
   - 原：从写单元结果 `SynchronizedSelectedCharacterQuests` 与 `RevivedSelectedCharacterPet` 取快照。
   - 新：任务、宠物替身返回变化时，把 `SelectCharacterQuestSynchronization` 与 `SelectCharacterPetRevival` 交给 `Observe`；`Fixture.CreateAsync` 先把两个替身取成局部变量，并在建好 bus 后接上。
   - 等价理由：参与者改由上下文替换快照，写单元结果只剩 `true`。观测到的仍是同一个最终快照（宠物结果建立在任务替换后的快照上），用例 `QuestAndPetChangesRemainInDelivery…` 的断言未改。
4. **`SelectionStageBehaviorDriver`**
   - `ProductionSelectionStages.Select` 改用新构造函数：删去参数 `quests`、`pets`，`coordinator`、`body` 传 `null!`（驱动只调用发布前与补偿方法）。
   - `MarkSelectedCharacterPvpReadyStageHandler`、`SynchronizeSelectedCharacterQuestsStageHandler`、`ReviveSelectedCharacterPetStageHandler` 改为只承载依赖的类：去掉 `HandleAsync` 与 `ISelectionStageHandler` 接口，只保留持有的领域服务。
   - 等价理由：`git grep` 证实没有任何测试调用这三个 `HandleAsync`；生命周期夹具只经 `ProtocolAlgorithmFixture.Field<T>` 取它们持有的服务。三段行为由整条命令测试保护：`SessionEntryCharacterizationTests`（任务、宠物、决斗大厅）、生命周期测试与 `SelectionLifecycleWholeCommandTests`。
5. **`SelectCharacterTicketRefillTests`**：测试体未改，经 fixture 自动组装后原样通过（顺序、`false` 不中止、失败与取消中止、06:00 补检单元在发布后）。
6. **`Guilds/GuildAttendanceDeliveryTests.cs` → `GuildAttendanceEntryParticipantTests.cs`**（被测类已删除，因此改名）
   - 驱动：由两个投递类直接调用，改为真实 `SessionEntryCoordinator` 加两个参与者，跑 `RunPostPublicationAsync`。工作单元与栅栏取 `CommandWorld` 的真实服务，快照用 `CreateLifecycleResultAsync` 并带上 `GuildMember`。
   - 原断言 1：面板读取时 `Assert.True(participant.Applied)` 与 `Assert.True(transactions.Current!.IsReadOnly)`。新断言：`Assert.Same(attendanceTransaction, transactions.Current)` 与 `Assert.Equal(2, recordTimes.Count)`。等价理由：原断言保证面板反映两项记录；现在面板在同一事务、两项记录之后读取，同样反映两项记录。从只读单元改为同一写事务，是合同批准的边界变化。
   - 原断言 2：投递时无检查。新断言：投影与 NOTI 登记时都要求 `participant.Applied`。这是新增的更严断言，原「面板在提交之后才发出」的时序由它接替。
   - 其余断言原样保留：6 组参数、两次记录时刻相同、出勤或贡献失败分别回滚、贡献与出勤不在同一事务、面板读取次数、三种投递结果。
7. **`CommandHandlerArchitectureTests`**（结构守护，按委托在本单元处理）
   - 删除 `IEnumerable<OnlineTicketRefillRegistration>` 豁免，把它列入拒绝用例。
   - 新增具名豁免 `SessionEntryCoordinator` 与 `ISessionEntryBody`，并列入许可用例。
   - 拒绝用例另加 `ISessionEntryParticipant` 及其集合。

### 机制测试改动（TASK-03 测试，因槽位改形态而调整）

- `SessionEntryCoordinatorTests`：
  - 写槽位用例中，志愿者改为经步骤写入。
  - `Next_steps…` 改用 Ruins 参与者交出步骤，并覆盖深度优先顺序。
  - 新增 `A_steps_slot_opens_a_unit_per_step_and_none_for_the_participant_itself`：步骤槽位参与者在事务外执行，每步一笔、名称取步骤、声明 Recipient 保护；不交步骤的出勤与志愿者参与者零单元。
  - 失败步骤用例的单元名单去掉 `RefillOnlineTickets`。
  - 四个容忍用例改为在 GuildAttendance 步骤中 Decline、抛错、提交回滚、取消，并断言失败步骤的子步骤与同参与者其后的步骤都不执行。
  - 「快照替换仅在提交后生效」用例改为在容忍步骤中替换后 Decline。
  - 上下文可用性矩阵：`tolerant` 改为在步骤中探测，新增 `steps` 行（只有 `Then` 与只读成员可用）。
- `SessionEntryStructureTests`：
  - 新增 `The_sweep_finds_every_production_participant_and_the_protocol_module_registers_each`：扫描恰好找到 20 个生产参与者，各自槽位正确；`ProtocolModule` 登记集合与扫描集合相等。
  - 不一致表反例新增 `EarlySteps`，一致性用例补上「Steps 加 Recipient 加容忍」这一合法组合。
  - 结构扫描对生产程序集无违规。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`：0 警告，0 错误。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter "Category=Unit"`：全绿。Application 1505、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- TASK-01、TASK-02 与相关测试（`SessionEntryCharacterizationTests`、`SessionEntryDepartureEndStateTests`、`SelectCharacterLifecycleTests*`、`Sessions.Entry`、`CommandHandlerArchitectureTests`、`GuildAttendanceEntryParticipantTests`、`SessionDeparture*`、`ReplacedSessionDepartureTests`）：271 通过。
- 带 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 运行 `SelectionLifecycleWholeCommandTests`、`SessionEntryWireCharacterizationTests`（golden）、`SessionEntryRerunWireTests`：4 通过（中途与最终各跑一次）。
- 带 PVF 的 Application 全量：25 失败，失败身份 `comm` 后全部在 `verification/baseline-failures.txt` 内（新增 0）。
- `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目，32 条直接引用）。
- 受保护表征文件 `git diff HEAD` 为空：`SessionEntryCharacterizationTests.cs`、`SessionEntryWireCharacterizationTests.cs`、`SessionEntryDepartureEndStateTests.cs`、`SessionEntryRerunWireTests.cs`。

### Remaining

- `SelectedCharacterStages.cs` 中的 `SynchronizedSelectedCharacterQuests`、`RevivedSelectedCharacterPet`、`SelectedCharacterPvpPublication` 在生产中已无引用，只剩测试驱动的阶段记录在用，交 TASK-07 删除。
- 守护豁免 `LotteryCounterExperimentOptions` 已没有任何命令注入，留待 TASK-07 一并清理（本单元未动）。
- 步骤槽位上的 `SessionEntrySlot.UnitName` 不再使用（默认等于槽位名）。若 TASK-07 要求槽位不带无用属性，可再收紧。
- 文档（`Document/GameplayExecution.md`、`ProtocolCommands.md`）尚未描述进入参与者，留给 TASK-07。本单元只修正了 `Document/tasks/guild-service-boundaries/result.md` 中指向已删文件的链接。
- 栅栏报错文本仍提到「离开」，留阶段 7。容忍槽位会吞掉栅栏与越界异常的注意事项保持不变。
- `git mv`、`git rm` 使删除与改名两项已进入暂存区（未提交）。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。
  - 评审者逐个参与者对照迁移前代码与已删的 `GuildAttendanceDelivery`，确认 `IsInWorld`、尾帧开关、帧登记方式、受众形式、单元名与保护、容忍语义逐字保留；
  - 复跑构建、相关测试 188 项、带 PVF 线级 4 项与 `check.py`，全部通过；受保护表征文件 diff 为空。
- 主控决定：
  - 接受补票参与者落在新切片 `Game/OnlineTicketRefill/`，SAO 参与者落在 `Game/` 根目录；
  - 容忍失败的两条日志暂留，TASK-07 收口；
  - `LotteryCounterExperimentOptions` 豁免交 TASK-07。
- 更正记录（评审建议 1）：出勤面板读取从提交后的只读单元移入出勤写事务，是「只交步骤」形态推导出的边界变化，不是合同逐项批准的条目；对应测试改动属于重钉新边界，不是等价改指。spec-result 的「测试改动」与「注意事项」须列出。读失败照旧按空面板处理，未见可观察影响。
- 交给 TASK-07：
  - 夹具栅栏前提（测试未传自身 scope 时栅栏不拦截）写入注释或文档；
  - 清理步骤槽位上不再使用的 `UnitName`；
  - 删除 `SelectedCharacterStages.cs` 中只剩测试在用的类型。
