# TASK-05 — 发布前阶段：一笔事务、拆准备服务与入场帧工厂

## Task Unit Contract

- Revision: 1
- Outcome and references: 选角命令在选中新会话之后，改调编排方的发布前阶段执行器，现状 §1.2 第 3～12 步由一笔写事务承载：
  - 过期物品清理、契约人偶、婚房初始化，以及准备服务里拆出的功能写入，成为快照前参与者；
  - 准备服务只做预检与快照读取；
  - 出生点、容器绑定、关系读取、决斗记录读取、补货成为快照后参与者；
  - 入场帧工厂只产出分段的本体帧，按功能组装的帧由功能参与者在进入批槽位交出。

  覆盖 Spec RQ-003、RQ-004 的发布前部分，以及 RQ-009(b)(c)；Plan T-005。
- Owned boundary:
  - Application：`SelectCharacterPreparationService` 及其 Abstractions 接口。参与者需要的写入若目前只有仓储而无领域服务（例如副本持久效果恢复、专家技能对账），就在其所属 Application 领域新增或扩展领域服务方法，不让 Protocol 参与者注入仓储；
  - Protocol：新增各切片的发布前参与者及登记；`SelectedCharacterStateMessageFactory` 与外壳；编排方的发布前执行器接入快照读取与本体帧段；选角命令删除已迁出部分；
  - 测试支撑与第 2 类测试：等价改指，逐条记录；
  - 不改 TASK-01、TASK-02 测试体。
- Required checks: 与 TASK-04 相同，另外：
  - 准备服务现有测试（例如 `Server/tests/Dfo.Server.Application.Tests/Characters/` 下的准备与入场加载测试）在等价改指后通过；
  - Protocol 中经工厂断言进入批的测试在等价改指后通过；
  - 基线即失败的 `SelectCharacterProductionStateTests`、`SelectCharacterAcceptedTranscriptTests` 两项，失败身份与基线相同。若因工厂改分段需要调整，只做等价改指，并说明失败原因未变。
- Dependencies: TASK-04
- Result review: required — 准备服务内功能写入之间的先后与数据依赖，TASK-01 的表征没有固定（harness 替换了整个准备服务）。拆分错误只能靠第 2 类测试与本单元新增的定向测试发现。

## Detailed Plan

### 发布前一笔事务（执行顺序即槽位顺序）

1. **快照前**：
   - `ExpiredItems`：所有权为假时 `Refuse`；清理动作本身抛出非取消、非不确定的异常时，同样按现状语义拒绝，拒绝帧对是 `EntryAdmissionRejected(0x02)` 加提示文本；
   - `ContractPuppets`：未选中时抛错；
   - `Housing`：未选中时不初始化；
   - `DungeonEffectRecovery`：恢复不完整时抛错；需要重读时经 `ReplaceCharacter` 换成重读的角色；
   - `EquipmentLockCompletion`；
   - `AchievementPreparation`：准备加解锁，使用上下文中当前的角色等级；
   - `TitlePreparation`；
   - `DailyChallengePreparation`：用编排方注入的时钟或领域服务自身的时钟，与现状一致；
   - `ExpertSkillReconciliation`：在参与者内读角色入场状态与技能规则后对账；
   - `SkillGroupInitialization`：非 PvE 技能组的首次播种。分组由放置策略解析得到，与快照读取用同一解析。`ICharacterSkillGroupInitializer` 拆成写入（首次播种）与读取两部分，快照读取只调读取部分。
2. **快照读取（固定步骤）**：准备服务的只读部分，产出 `SelectCharacterResult`。它不再执行任何上列写入；角色在快照读取时按当前上下文的角色读取。
3. **快照后**：
   - `SpawnPlacement`：现状 `PlaceAtSpawnAsync`，替换快照，按频道是否保留位置决定是否持久化；
   - `ContainerLease`：现状 `PrepareLeaseAsync`，替换快照；
   - 进入批：编排方产出本体段，参与者在以下槽位交出帧：
     - `Batch.AfterUserState`：公会成员信息，有转职时加转职管理；
     - `Batch.AfterHotkeys`：决斗记录，有队伍时加总匹配队伍。读取在本参与者内完成，原只读单元删除；
     - `Batch.AfterTownReady`：NPC 好感，非空时；
     - `Batch.Relations`：好友与黑名单。读取在本参与者内完成，跳过项照现状记日志；
     - `Batch.Tail`：公会属性 Buff。
   - 进入批与发布前补充帧的预校验在本步完成，基于补货前的快照，因此补货与发布前补充帧的校验失败会在补货执行前回滚；
   - `DailyRefill`：补货，替换快照；尾帧开启且有已提交更新时交出背包增量；
   - `PrePublicationSupplement`：本体槽位，从补货后的快照组装，仅尾帧开启时。
4. **提交后**：按槽位顺序登记全部缓存帧。进入批逐条按 CMD／NOTI 分类登记，与现状 `SendClassifiedAsync` 相同；其余按各自现状方式登记。

### TASK-03 评审留下的接口注意点

- **拒绝判定的条件**：现状只在请求「仅有这一个失败」（`execution.Request.HasOnlyFailure(error)`）时，才把清理异常当作拒绝。过期物品参与者迁移后要保持这个判定，例如由上下文暴露同等判断，或由编排方在拒绝路径上复核；不能在基础设施故障时多发一对拒绝帧。
- **拒绝异常的包装**：要用真实 `CommandWorkUnits` 验证，拒绝异常不会因事务里残留的回滚原因而被包成 `AggregateException`，也不会因此无法识别。
- **本体实现纳入守护**：`ISessionEntryBody` 的实现不得注入发件箱，把它纳入结构守护的扫描。

### 接入 TASK-03／04 的实际接口

- 本体帧由 TASK-04 新增的 `SelectedCharacterEntryBody`（`ISessionEntryBody`）产出，本单元扩展它承接发布前的本体段：`Batch.*` 本体段与 `PrePublicationSupplement`。
- 命令改为调用 `RunPrePublicationAsync(execution, entry, readSnapshot, body, ct)`，`readSnapshot` 委托接准备服务的快照读取。
- 拒绝经 `SessionEntryRefusedException` 交给命令，命令沿用现状的拒绝帧对加补偿路径。补偿本单元不动。
- 新参与者的结构扫描清单（`SessionEntryStructureTests` 中的预期类集合）随之扩充。

### 工厂分段

`SelectedCharacterStateMessageFactory` 按 Plan 的本体段返回分段结果。外壳插入的四类帧移出，由各参与者交出。对任何快照，本体段与功能槽位按槽位表拼接后，必须与现状 `CreateValidated` 加 `WithPvpRecord` 的结果逐帧相同。为此新增一个定向测试：用若干覆盖各条件的快照，对比「旧组合（在测试中按现状规则内联重建）」与「新拼接」的结果。

### 失败

- 本单元不改补偿：失败仍走命令现有的补偿与关闭。
- 合并为一笔事务后，任一快照前或快照后参与者失败，都会回滚整笔事务，这是 RQ-009(b)(c) 的差异。新增测试断言以下两点，在 Result 中记为 D9 差异：
  - 补货失败时，过期物品清理与出生点均未提交；
  - 补货失败时没有进入批帧。

### 第 2 类测试

预计受影响的有：

- 准备服务测试（写入与读取分离）；
- `FixedPreparation` 等替身接口变化；
- `SelectionWorkflowCurrencyTests` 与 `SelectionInitializationTestDriver` 中的 `InitializeHousingStageAsync`，改指到婚房参与者；
- `SelectCharacterPvpRecordTests` 中的 `WithPvpRecord`，改指到决斗记录参与者的帧函数；
- 经 `SelectedCharacterStateMessageFactory.Create` 断言好友、NPC 好感、转职、公会信息位置的 Protocol 测试，改为经测试支撑的「整批拼接」助手，助手按真实槽位表与参与者的纯帧函数拼接；
- `SelectCharacterLifecycleTests` 的 `SelectionUnits` 映射。

每处在 Result 中列出原断言、新断言与等价理由。

## Result

- Outcome: done

### Changed

**命令**（`GameSelectCharacterCommand.cs`）

- 选中会话之后：构造 `SessionEntryState` → `Select` →（代表切换已消费时）`SkipRosterRefresh` → `coordinator.RunPrePublicationAsync(execution, entry, (character, token) => preparation.ReadSnapshotAsync(character, accountId, channel, token), body, ct)` → `Publish(PublishAsync(session, entry.Snapshot))` → `RunPostPublicationAsync`。
- 删除：`ExecuteAcceptedWorkflowAsync`、`BuildPrePublicationMessages`、`ValidateSupplementalMessages`、`SendClassifiedAsync`、`EnsureCurrent`、`CleanupExpiredAsync`、`EnsurePuppetsAsync`、`InitializeHousingAsync`、`InitializeHousingStageAsync`、`PrepareStateAsync`、`DailyRefillAsync`、`ReadPvpEntryAsync`、`WithPvpRecord`、`ReadRelationsAsync`。
- 拒绝路径：`catch (Exception)` 中，仅当异常是 `SessionEntryRefusedException` 且 `execution.Request.HasOnlyFailure(它)` 时视为拒绝，登记 `Refusal.Frames`（0x02 加提示文本），失败以 `Refusal.Cause` 抛出（与现状抛出的 `InvalidOperationException` 及其内层相同）；其后照旧补偿与关闭。补偿、`SelectCharacterPhaseFailure`、固定步骤未动。
- 剩余构造依赖 14 项：`users`、`channels`、`selectedSessions`、`outbox`、`closures`、`departure`、`units`、`preparation`、`sessionEntry`、`logger`、`delivery`、`representativeSwitch`、`coordinator`、`body`。本单元删去 10 项：`stateMessages`、`inventoryEntry`、`expiredItems`、`puppets`、`housingEntry`、`clock`、`relations`、`identities`、`pvpRecords`、`pvpTotalMatchTeams`。

**参与者清单**（19 个，均 `internal sealed`，各自在本切片注册处 `AddSessionEntryParticipant<T>()`）

| 槽位 | 类 | 位置 | 调用的 Application 服务 |
|---|---|---|---|
| ExpiredItems | `ExpiredItemsEntryParticipant` | `Game/StateSynchronization/` | `IExpiredCharacterItemCleanupDomainService`；未拥有或清理抛非取消、非不确定异常时 `Refuse(0x02, …, Cause)` |
| ContractPuppets | `ContractPuppetsEntryParticipant` | `Game/Mailbox/` | `IQuestHelperPuppetDomainService`；未选中时抛原文异常 |
| Housing | `HousingEntryParticipant` | `Game/MarriageHousing/` | `IMarriageHousingDomainService`；静态 `InitializeAsync` 保留「未选中则不初始化」 |
| DungeonEffectRecovery | `DungeonEffectRecoveryEntryParticipant` | `Game/Dungeons/` | 新 `IDungeonEffectEntryRecoveryDomainService`；重读时 `ReplaceCharacter` |
| EquipmentLockCompletion | `EquipmentLockEntryParticipant` | `Game/EquipmentLocks/` | `IEquipmentLockDomainService.CompleteAtEntryAsync` |
| AchievementPreparation | `AchievementEntryParticipant` | `Game/Achievements/` | `IAchievementDomainService.PrepareAsync`（上下文当前角色等级）+ `UnlockSatisfiedAchievementsAsync` |
| TitlePreparation | `TitleBookEntryParticipant` | `Game/TitleBook/` | `ITitleBookDomainService.PrepareAsync` |
| DailyChallengePreparation | `DailyChallengeEntryParticipant` | `Game/StateSynchronization/` | `IDailyChallengeDomainService.PrepareAsync`（注入的 `TimeProvider`，与准备服务原用的同一单例） |
| ExpertSkillReconciliation | `ExpertSkillEntryParticipant` | `Game/LearnSkill/` | 新 `IExpertSkillEntryReconciliationDomainService` |
| SkillGroupInitialization | `SkillGroupEntryParticipant` | `Game/LearnSkill/` | 新 `ICharacterSkillGroupEntryDomainService` |
| SpawnPlacement | `SpawnPlacementEntryParticipant` | `Game/TownProjection/` | 新 `ISelectCharacterSpawnDomainService`（原 `PlaceAtSpawnAsync` 原样迁移）；替换快照 |
| ContainerLease | `ContainerLeaseEntryParticipant` | `Game/EntryInventory/`（新切片，`EntryInventoryRegistration` 由 `ProtocolModule` 调用） | `ISelectCharacterEntryInventoryDomainService.PrepareLeaseAsync`；替换快照 |
| BatchAfterUserState | `GuildMemberInfoEntryParticipant` | `Game/GuildMemberInfo/` | 无（纯帧函数 `Frames(snapshot)`） |
| BatchAfterGuildMember（新槽位） | `CareerChangeEntryParticipant` | `Game/CareerChange/` | 无（`Frames(snapshot)`，有转职时） |
| BatchAfterHotkeys | `PvpRecordEntryParticipant` | `Game/PvpBattle/` | `IPvpRecordDomainService.ViewAsync`、`IPvpTotalMatchTeamDomainService.ReadAsync`（事务内读）；`Frames(record, team)` |
| BatchAfterTownReady | `NpcFavorEntryParticipant` | `Game/NpcFavor/` | 无（`Frames(snapshot)`，非空时） |
| BatchRelations | `FriendListEntryParticipant` | `Game/UnitedFriend/` | `FriendListRefresh.BuildAsync`（事务内读），跳过项原文记日志；`ValidatedFrames` 交出时即编码 |
| BatchTail | `GuildAttributeBuffEntryParticipant` | `Game/CharacterBuffs/` | 无（`Frames(snapshot)`） |
| DailyRefill | `DailyRefillEntryParticipant` | `Game/EntryInventory/` | `ApplyDailyRefillAsync`；替换快照；尾帧开启且有已提交更新时交出背包增量 |

进入批帧全部经 `Frames.RegisterAsync`（按 CMD／NOTI 分类，与现状 `SendClassifiedAsync` 相同）；背包增量与补充帧用 `RegisterExplicitAsync`（与现状相同）。A21 依据注释随代码迁移：好友列表与黑名单位置（RQ-038）、0x0030 在 HOTKEY 之后、公会职级在用户态之后、NPC 好感清缓存、补货先于尾帧、补充帧在补货后组装、成长胶囊不发等。

**槽位表**：在 `BatchAfterUserState` 与 `BatchBody` 之间新增 `BatchAfterGuildMember`。理由：现状转职管理帧紧跟公会职级帧，二者属于两个功能；若放在同一槽位由两个参与者交出，先后取决于登记顺序，违反「同一槽位内参与者不得有顺序依赖」。槽位总数 47 → 48。

**准备服务拆分后的职责**

- `ISelectCharacterPreparationDomainService` 只剩 `PreflightAsync` 与 `ReadSnapshotAsync`（原 `PrepareAsync` 改名，只读）。
- `SelectCharacterPreparationService` 删除依赖：`IEquipmentLockDomainService`、`IDungeonPersistentEffectRecoveryRepository`、`IExpertSkillContractReconciliationRepository`、`ISelectedSessionPositionPersistence`、`IDailyChallengeDomainService`；`IEnumerable<ICharacterSkillGroupInitializer>` 换成 `IEnumerable<ICharacterSkillGroupReader>`。快照读取每次加载 `characterEntries`（原来只在对账有修正时重读；结果相同）。
- 新 Application 服务（`Application/Characters/SelectCharacterEntryWriteServices.cs`，接口在 `Abstractions/Characters/ISelectCharacterPreparationDomainService.cs`，在 `CharactersRegistration` 注册）：
  - `SelectCharacterSpawnService : ISelectCharacterSpawnDomainService`（原 `PlaceAtSpawnAsync`，含原文档注释）；
  - `DungeonEffectEntryRecoveryDomainService`：恢复不完整抛原文异常，`RequiresReload` 时返回 `LoadForSelectionAsync` 重读的角色；
  - `ExpertSkillEntryReconciliationDomainService`：读角色入场状态、技能规则后对账（原逻辑原样）；
  - `CharacterSkillGroupEntryDomainService`：组取 `channel.CharacterSkillGroup`，非 PvE 时调初始化器的写入部分（主控已接受）。单一事实由 `EntryPlacementRuleService` 处的注释与不变量测试 `EntryPlacementTests.The_resolved_skill_group_is_the_channels_own`（遍历全部 `ChannelEntryKind`）固定：放置解析出的组恒等于频道自身的组，播种与快照读取不会分叉。
- 「助战选择完成」（`strikerSelections.CompleteEntryAsync`）是只读投影，不是写入，留在快照读取中。
- `ICharacterSkillGroupInitializer` 拆为写入 `InitializeAsync` 与新接口 `ICharacterSkillGroupReader.ReadAsync`；`PvpSkillInitializer` 实现两者，单例注册后转发给两个可枚举服务。`LoadOrInitializeAsync` 保留为「播种加读取」的组合（持久层测试在用）。

**工厂分段**

- 删除 `ISelectedCharacterStateMessageFactory` 与 `SelectedCharacterStateMessageFactoryService`（外壳）及其注册。
- `SelectedCharacterStateMessageFactory.Create(result)` 返回 `SelectedCharacterEntryBatch(Opening, Body, Events, Wallet, Closing)`：Opening=接受帧+用户态；Body=称号书…热键；Events=事件块…TownReady；Wallet=佣兵+点券；Closing=位置（+宠物欢迎）。好友与黑名单移出，由 `FriendListEntryParticipant` 交出。
- `SelectedCharacterEntryBody` 承接 `BatchOpening/Body/Events/Wallet/Closing` 与 `PrePublicationSupplement`：
  - 每段交出时逐帧 `EncodeBody` 校验（`BatchFrames`）；
  - `BatchOpening` 先做 `ValidatePrePublication`：以补货前快照校验补充帧与尾部装备锁（含名册缺失、技能镜像缺失时抛 `InvalidDataException`），因此校验失败在补货前回滚；
  - `PrePublicationSupplement` 仅尾帧开启时，从补货后快照组装（原 `BuildPrePublicationMessages` 及注释迁入）。

**测试支撑**

- `tests/Support/EntryPreparationDriver.cs`（链接进 Application 与 Protocol 测试）：用生产编排方、按槽位顺序跑 `DungeonEffectRecovery` 起的全部快照前生产参与者，再跑快照读取；不在游戏作业上时自开作业。
- `Application.Tests/Support/EntryServices.cs`：`Create` 返回 `Entry`（准备服务加快照前写入服务），`EnterAsync` = 预检 → 驱动；新增 `SelectionPreparationWrites.Absent()`。
- `Protocol.Tests/Game/SelectCharacter/EntryBatchComposition.cs`：按真实槽位表与参与者纯帧函数拼接整批，提供三种视图：`Body`（=旧 `Create(result, relations)`，不编码）、`Validated`（=旧 `CreateValidated`）、`Entry`（=旧 `CreateValidated`+`WithPvpRecord`）。
- `SessionDepartureHarness.cs`（只改构造与替身接口适配）：`FixedPreparation` 改 `ReadSnapshotAsync`（仍记 `prepare`）；出生点移入 `FixedSpawn`；`FixedEntryMessages` 改为 `FixedEntryBody`（批次仍是单个替身帧，批次校验与批次后各帧用生产本体）；加入 `SelectionPreparationWrites.Absent()`。

### Why

**准备服务内写入的先后与数据依赖（Result review 关注点）**

- 顺序：恢复副本效果 →（需要时重读角色）→ 装备锁到期 → 成就准备 → 成就解锁 → 称号 → 每日挑战 → 专家技能对账 → 技能组播种 → 快照读取，与原 `BuildResultAsync` 内写入顺序相同。
- 依赖：重读的角色经 `ReplaceCharacter` 交给其后所有槽位与快照读取；成就、每日挑战、技能规则读取用该角色等级；对账在参与者内读角色入场状态与技能规则；快照读取在对账之后加载入场状态；技能组先播种、后读取。
- 证据：新增 `CharacterEntryInventoryTests.Writes_before_the_snapshot_run_in_order_and_each_reads_what_the_one_before_left`（经生产编排方与生产参与者，断言日志前 11 项为 `recover, reload, equipment-locks, achievements:50, unlock, titles, daily:50, entry, skill-points:50, reconcile, seed:50`，`read-group` 在 `seed:50` 之后，结果角色为重读的角色）。变异检查：去掉 `ReplaceCharacter` 后该测试失败（已还原）。
- 与现状的读顺序差异（均在同一事务内，无持久差异）：名册归属检查、背包与账号背包加载原在写入之间，现都在全部写入之后。核对：成就、称号、每日挑战、对账、技能组播种都不写背包；装备锁与副本效果仍在背包加载之前。

**帧序等价**

- 新增 `EntryBatchSegmentationTests`（5 个快照：普通、公会成员带全部功能帧、加总匹配队伍、无事件块、带好友与黑名单）：按现状规则在测试内联重建旧组合（工厂帧 + 位置前插好友黑名单 + 用户态后插职级与转职 + TownReady 后插好感 + 末尾 Buff + 最后一个热键后插记录与队伍），与按槽位表的新拼接逐帧比较（类型加编码字节或记录值）。变异检查：交换 `BatchAfterUserState` 与 `BatchAfterGuildMember` 后 2 例失败（已还原）。
- 证明范围：该测试证明外壳插入规则与槽位拼接等价；它的旧组合以新分段为基础重建，拆段前后工厂输出一致不由它证明，而由工厂 diff 核查（只切段、移出好友黑名单，帧构造代码未改）与带 PVF 的线级 golden 共同保证。
- 整条命令：`SessionEntryCharacterizationTests`（含 `FeatureEntryBatch` 全帧序）与带 PVF 的线级 golden 原样通过。

**拒绝判定与包装**

- 参与者只在清理调用本身抛出非取消、非不确定异常，或返回未拥有时 `Refuse`；命令再以 `HasOnlyFailure` 复核，基础设施故障（如回滚失败）不发拒绝帧。
- 新增 `PrePublicationStageTests.An_expired_item_refusal_is_the_requests_one_failure_and_stays_unwrapped`（真实 `CommandWorkUnits`，三种情形：未拥有、清理失败、清理先把事务标为仅回滚再失败）：抛出的就是 `SessionEntryRefusedException`（未被包成 `AggregateException`），`HasOnlyFailure` 为真，清理写入已回滚，无帧登记。另有取消不算拒绝的用例。
- 本体纳入守护：`SessionEntryStructureTests` 的扫描加入 `ISessionEntryBody` 实现，新增注入发件箱的本体反例 `BodyTakesTheOutbox`，并断言生产 `SelectedCharacterEntryBody` 被扫到。

**D9 差异（新增测试固定）**

- D9-b：`PrePublicationStageTests.A_failed_refill_takes_back_the_expired_item_cleanup_and_the_spawn`（真实工作单元、生产参与者）：补货失败时过期物品清理与出生点均回滚、未提交，未登记任何帧。
- D9-b/c：`PrePublicationStageTests.A_failed_refill_takes_back_every_earlier_write_and_registers_no_batch_frame`（经整条命令，生产进入批）：补货失败时人偶、婚房、补货均回滚，出生点回滚未提交，本连接没有任何进入批帧，连接被关闭。
- D9 连带差异（不在 RQ-009 候选 a～d 中，单列）：批帧登记失败（基础设施）时，补货已提交、不再撤回；原来批帧登记失败会阻止补货执行。由 `StaticRegistrationFailure_FailsTheSelectionAfterTheRefillCommitted` 固定。
- 成功路径的内部登记时刻（RQ-003：帧在所属事务提交后登记）：补货的域写入先于批帧登记；线上帧序不变（golden 通过）。这不是 D9 差异，相关测试改动见第 2 类第 8 条。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告，0 错误。
- `--filter "Category=Unit"`：全绿。Application 1511、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- TASK-01、TASK-02 表征与终态测试、`SelectionLifecycleWholeCommandTests`：全部通过；带 `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf` 的 `SelectionLifecycleWholeCommandTests`、`SessionEntryWireCharacterizationTests`（golden）、`SessionEntryRerunWireTests` 共 4 项通过（拆分文件后复跑一次）。
- 受保护文件 `git diff HEAD` 为空：`SessionEntryCharacterizationTests.cs`、`SessionEntryWireCharacterizationTests.cs`、`SessionEntryDepartureEndStateTests.cs`、`SessionEntryRerunWireTests.cs`；`SelectionLifecycleWholeCommandTests.cs`、`SessionDepartureHarness.Entry.cs` 也未改。
- 带 PVF 全量（Application、Protocol、Networking）：68 个失败（25+27+16），失败身份全部在 `verification/baseline-failures.txt` 内（新增 0）。
- 基线即失败的两项：`SelectCharacterProductionStateTests.ApplicationProducedResult_EncodesTheCompleteStaticStream`（`Expected 73, Actual 74`）、`SelectCharacterAcceptedTranscriptTests.AcceptedEntryTranscript_StaticBytes…`（`Frame 13` 哈希不符）。在 `git archive HEAD` 导出的未改代码上复跑，失败消息逐字相同，失败原因未变。
- 三项非 Unit 守护：失败身份与基线同名。`GameplayWriteEntryTableTests`（8 个成员）与 `ItemLifetimeSourceTests`（`CeraShopRuleService.cs:123`）明细与基线相同；`GameplayStateCensusTests` 除基线 14 个外还列出 `OnlineTicketRefillEntryParticipant`、`SessionEntryCoordinator`、`UsageQuotaEntryParticipant`，均为 TASK-03／04 引入，本单元新增类型未出现。
- `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目，32 条直接引用）。
- 换行符：`git diff --stat` 与 `git diff --ignore-space-at-eol --stat` 一致；`EquipmentLockSlice.cs` 已恢复 CRLF，只余新增两行。
- 评审修正后复跑：Release 构建 0 警告 0 错误；`Category=Unit` 全绿；`EntryPlacementTests` 32 项通过。

### 第 2 类测试改动（逐条）

1. **`CharacterEntryInventoryTests` 经 `EntryServices.EnterAsync`（13 处）**：原为 `PreflightAsync` + `PrepareAsync`；新为 `PreflightAsync` + 驱动（生产快照前参与者 + `ReadSnapshotAsync`）。各测试断言未改。等价理由：原 `PrepareAsync` 内的写入就是这些步骤、同样顺序、同一组替身（Absent 成就／称号／每日挑战／装备锁，同一个副本效果与对账桩）。
2. **`FixedPvpSkills`**：`PrepareAsync` 返回固定页 → `InitializeAsync` 空操作 + `ReadAsync` 返回固定页。等价理由：原替身不写，只返回页；断言未改。
3. **`PlaceAtSpawn_StampsTheCharacterAndStoresOnlyWhenTheChannelKeepsPositions`**：`entry.PlaceAtSpawnAsync` → `new SelectCharacterSpawnService(positions).PlaceAtSpawnAsync`；`EntryServices.Create` 去掉 `positions` 参数。等价理由：代码原样迁移，断言未改。
4. **`SelectCharacterProductionStateTests`**（构造准备服务的 2 处与 `PrepareAsync` 调用）：去掉已移出的构造参数，`PrepareAsync` 改为驱动加 `PreparationWrites`（同一组 `sources` 与成就替身）。`achievements.Writes == 2` 等断言未改，由成就参与者产生。工厂调用 3 处改为 `EntryBatchComposition.Validated`。
5. **Protocol 中旧 `Create(result, relations)`（17 处）→ `EntryBatchComposition.Body`**：`CollectionBoxCodecTests`、`EpicBookProjectionTests`、`JoustProtocolTests`、`LuckyCharacterCodecTests`×3、`NoticeStateTests`、`CharacterUserStateProjectionTests`、`SelectCharacterAcceptedTranscriptTests`×2、`SelectCharacterPayloadCodecTests`×3、`FriendEntrySequenceTests`×3、`WeeklyAttendanceProtocolTests`×3。断言未改。等价理由：`Body` 是本体各段加好友黑名单槽，按槽位表拼接、不编码，与旧工厂输出同帧同序（由 `EntryBatchSegmentationTests` 证明）。
6. **旧 `CreateValidated`（8 处）→ `EntryBatchComposition.Validated`**：`CareerChangeCodecTests`、`SelectCharacterAcceptedTranscriptTests`（职级 1 处、好感 3 处）、`SelectCharacterProductionStateTests`×3、`FriendEntrySequenceTests` 不可编码用例。断言未改。等价理由：同帧同位置，且本体段与好友帧在交出时编码，不可编码的列表仍抛 `InvalidDataException`。
7. **`SelectCharacterPvpRecordTests`**：
   - 原：`batch = Create(...)`，`entry = WithPvpRecord(batch, record)`，断言 `entry.Count == batch.Count + 1`、记录紧跟热键、在两个用户态之后、`entry` 去掉记录后等于 `batch`。
   - 新：`batch = Validated(...)`，`entry = Entry(..., record, null)`；断言相同，末条改为 `Assert.Equal(batch, entry 去掉记录)`。
   - 等价理由：记录槽是两者唯一差别，「只插入记录、其余不动」的断言不变。
8. **`SelectCharacterLifecycleTests`**：
   - a. `Preparation`／`RefusingPreparation` 改实现 `ReadSnapshotAsync`；出生点移入 `Spawn` 替身，代码原样（仍记 `position`）。
   - b. `StubStateMessageFactory` → `StubEntryBody`：批次仍是单个 `StubStateMessage`，`BatchOpening` 先跑生产 `ValidatePrePublication`，非批次本体槽用生产本体。替身原本代表「工厂加外壳」，外壳插入的功能帧现由生产参与者交出，替身只能代表本体段。因此账本在 `static` 后多一个 `message`（`GuildMemberInfoMessage`），好友与黑名单只增加 `StateMessageCount`。受影响断言：Success、CommittedRefill、RequiredOwnerFailure、PvpDirectFailure、Pvp_plan 五处账本。
   - c. `SelectionUnits`：
     - `CleanupExpiredCharacterItems`、`EnsureDailyContractPuppets`、`InitializeHousing`、`PrepareSelectedCharacterState`、`ApplySelectedCharacterDailyRefill` 五个单元名合并为 `PrepareSelectedCharacterEntry`（不记阶段）。五个阶段类型改在各自域调用处记录（清理、人偶、婚房、`ReadSnapshotAsync`、补货）。
     - 只读白名单删去 `ReadSelectedCharacterRelations`、`ReadSelectedCharacterPvpRecord`。
     - `DispatchedCommands` 断言未改，顺序相同。白名单删减只会更严。
   - d0. 五处账本（Success、CommittedRefill、RequiredOwnerFailure、PvpDirectFailure、Pvp_plan）：`inventory` 从批帧之后移到 `position` 之后。属 RQ-003 的登记时刻（帧在发布前事务提交后才登记，补货写入在事务内先发生），只是内部顺序，线上帧序不变。
   - d. `Bus.State`：原取各单元结果，现取补货替身的返回值（加任务、宠物观测）。`Success` 中位置、`QuestAndPet` 的断言未改。
   - e. `Entry_is_composed_with_the_selected_characters_own_friends_and_blacklist`：原读替身工厂收到的 `relations`，现读 `RecordingSender.Registered` 中登记的 `FriendListStateMessage`／`BlacklistListStateMessage` 的内容。等价理由：交给批次的就是登记的这两帧。
9. **`SelectionStageBehaviorDriver`**：清理、准备状态、补货三个阶段处理器改为只承载依赖（与 TASK-04 同法；`git grep` 无测试调用其 `HandleAsync`）；`ProductionSelectionStages.Select` 随新构造函数调整。
10. **`SelectionWorkflowCurrencyTests`、`SelectionInitializationTestDriver`**：`GameSelectCharacterCommandHandler.InitializeHousingStageAsync` → `HousingEntryParticipant.InitializeAsync`，代码原样，断言未改。
11. **`SelectionLifecycleProtocolCommandFlowTests.Real_prepare_failure…`**：
    - 原：替换准备服务，令 `PrepareAsync` 抛出 `cause`。
    - 新：替换 `IDungeonEffectEntryRecoveryDomainService`，令其抛出 `cause`，即原 `PrepareAsync` 的第一步。
    - 断言未改（金币不变、会话清除、关闭）。带与不带 PVF 均通过。
    - 理由：快照前写入已是独立参与者；若只让快照读取失败，该测试的极简库会先在专家技能对账处失败，失败点不再是「准备一开始」。
12. **`CommandHandlerArchitectureTests`**：删除已删类型 `ISelectedCharacterStateMessageFactory` 的豁免与许可用例。
13. **`SessionEntryStructureTests`**：预期参与者清单加入 19 个新参与者；扫描纳入本体并加反例（见上）。

### 第 3 类测试改动（D9）

- `StaticFailure_DoesNotInvokeDailyRefillMutation` 改名 `StaticRegistrationFailure_FailsTheSelectionAfterTheRefillCommitted`（D9 连带差异，见 Why）：
  - 账本加入 `inventory`；
  - 失败后 `Claims` 由 0 变为 1，重试后由 1 变为 2；
  - 原因：发布前一笔事务（D9-b）且批帧在提交后登记，登记失败时补货已提交。

### Remaining

- **命令剩余**：固定步骤、补偿、`SelectCharacterPhaseFailure`、拒绝帧登记、`SkipRosterRefresh` 由命令代调（代表切换参与者留 TASK-06），以及发布 `PublishAsync`，均交 TASK-06。
- **`GameplayStateCensusTests`**：比基线多出 3 个持有者（TASK-03／04 引入，见 Checks），留给 TASK-07 或主控决定是否列豁免。
- **文档**：`Document/GameplayExecution.md`、`ProtocolCommands.md` 尚未描述快照前参与者、进入批槽位与新增槽位，留 TASK-07。
- **`SelectedCharacterStages.cs`**：TASK-04 遗留，仍交 TASK-07。
- **未提交**：所有改动均未提交。

### 主控决定（已处理）

- 接受新增槽位 `BatchAfterGuildMember`；接受技能组取 `channel.CharacterSkillGroup`，并已加不变量测试与注释；`GameplayStateCensusTests` 新增的 3 个持有者交 TASK-07。

### 原提出的问题（已由主控决定）

1. **新增槽位 `BatchAfterGuildMember`**：公会职级与转职管理分属两个功能，若同槽交出则先后依赖登记顺序，故新增此槽位。帧序经 golden 与等价测试证明不变。若主控更倾向把两帧放在同一个参与者里，可以改回。
2. **技能组播种的取组方式**：
   - 现做法：参与者取 `channel.CharacterSkillGroup`，不再解析放置。生产 `EntryPlacementRuleService` 的组就是这个值。
   - 原因：若参与者也调 `placement.ResolveAsync`，每次入场解析两次，回退日志会翻倍，且非基线失败的 `SelectCharacterProductionStateTests.Login_uses_the_remembered_inn…` 断言只解析一次，会被打破。
   - 与 Task 文本的出入：文本写「分组由放置策略解析得到」，这一点有出入。若主控要求字面一致，需决定是接受两次解析（并改该断言），还是给上下文增加一条传递放置策略的通道。
3. **补货的定位**：补货仍按 Task 文本放在发布前事务内。因此「批帧登记失败时补货已提交」也是 D9 连带差异，已用测试固定，见第 3 类。

## Independent Quick Review

- Round 1（独立评审者，新上下文）：**approved**，无阻断问题。
  - 评审者复跑构建、全量 Unit、带 PVF 线级 4 项，全部通过；受保护表征文件 diff 为空。
  - 评审者核实了写入顺序与数据依赖、快照读取只读、工厂拆段不改帧序、拒绝判定与异常形态。
  - 生产唯一的放置实现恒返回 `channel.CharacterSkillGroup`，所以技能组取法等价。
- 采纳的不阻断建议（提交前已改）：
  - `EquipmentLockSlice.cs` 恢复 CRLF；
  - 新增放置技能组不变量测试 `EntryPlacementTests.The_resolved_skill_group_is_the_channels_own`；
  - Result 中测试分类、D9 连带差异、证明范围措辞，以及助战选择完成为只读投影的说明。
- 留给 spec-result 的事项：
  - 「批帧登记失败时补货已提交」列为 D9 连带差异，它不在 RQ-009 候选 a～d 中；
  - 技能组播种取法与 Task 文本有出入；
  - 本体每段重复调用工厂（不急）；
  - 四个新领域接口同处一个文件（可拆）。
- `GameplayStateCensusTests` 新增的 3 个持有者是 SC-8 阻断项，交 TASK-07 消除，已写入 TASK-07 计划。
