# 现状清单：副本离场、占用准入、出站收口

- 基线：HEAD `e147abefe`。本清单只读盘点，未改动仓库。
- 用途：为生命周期与活动状态重构准备现状事实。目标见 `Document/ArchitectureBaseline.md` 决策日志 D9～D12（第 135～138 行）；对应偏离报告 D-02、D-06。
- 路径约定：除特别注明外，路径均相对 `Server/src`。`App/` 指 `Dfo.Server.Application/`，`Proto/` 指 `Dfo.Server.Protocol/`，`Abs/` 指 `Dfo.Server.Abstractions/`，`Data/` 指 `Dfo.Server.Data/`，`Net/` 指 `Dfo.Server.Networking/`。测试路径相对 `Server/tests`。
- 本文只记录事实。标「待查」的条目表示本次没有核实到结论。

---

## 1. 副本离场路径

### 1.1 投递登记表与离场接口

- `Proto/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:18`：同一个单例实现两个接口，`IDungeonRunParticipantDepartureSink` 和 `IDungeonRunProjectionDomainService`。注意命名空间是 `Dfo.Server.Protocol.Game.Dungeons`（`:7`），和目录不一致。
  - 状态：`Dictionary<DungeonRunId, ImmutableArray<SelectedSessionIdentity>>`（`:21`）。它冻结入场时各成员的会话代次，所以键是 run，值带会话代次。
  - `Register`（`:23-44`）全仓只有一个调用点：`Proto/Game/DungeonEntry/DungeonEntryCommandPhases.cs:158`。
  - `ParticipantDeparted`（`:69-73`）就是 `RemoveParticipant`（`:52-67`）。最后一人移除时，整条 run 记录一起删掉（`:63`）。
- DI 注册：`Proto/Game/Dungeons/DungeonsRegistration.cs:15-20`。两个接口都用 `TryAddSingleton` 指向同一实例。
- `Abs/World/IDungeonRunParticipantDepartureSink.cs:13-16`：注释说明它是传输层丢弃自身 run 级投递状态的接缝。
- `Abs/Networking/IDungeonRunProjectionDomainService.cs:7-12`：契约含 `Find`、`Register`、`ParticipantDeparted`。只有 Protocol 实现和引用，即 D-04 所说的冒名契约之一。

### 1.2 `ParticipantDeparted(` 全部调用点（Protocol 9 处、Application 1 处）

全仓共 10 个调用点：Protocol 9 处，Application 1 处。

| # | 触发场景 | 位置 | 域离场调用与事务 | `ParticipantDeparted` 的时机 |
|---|---|---|---|---|
| L1 | EPLP 离开（队长带全队离开、重试、祭坛／守护祭坛结算后离开） | `Proto/Game/GamePartyTransitionCommandHandler.cs:254` | `exits.EndWholeRunAsync` → `runs.EndRunAsync`，放在工作单元 `"end-dungeon-run"` 内（`:249-251`） | 单元返回后，逐个对已结束的角色调用（`:252-256`） |
| L2 | 放弃游戏 GIVEUP_GAME（普通副本） | `GamePartyTransitionCommandHandler.cs:401` | `exits.GiveUpAsync`：先 `LeavePartyAsync`（含 `runs.EndAsync`），不成再 `runs.EndAsync`（`App/World/DungeonExitDomainService.cs:41-51`）。放在单元 `"give-up-dungeon-run"` 内（`:391-392`） | 单元返回后，`ended` 为真时调用 |
| L3 | 在副本中离队 | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs:494` | `exits.LeavePartyAsync` → `parties.LeaveParty` 后接 `runs.EndAsync`（`DungeonExitDomainService.cs:53-67`）。放在单元 `"party-departure-from-run"` 内（`Stages.cs:482-484`） | 单元返回后，以 `runs.Find(...) is null` 为条件调用（`:492`） |
| L4 | 通关回城计时、全灭回城计时 | `Proto/Game/DungeonReturnTimerCommands.cs:69` | `TryEndClearReturnAsync`／`TryEndPartyWipeAsync`，放在单元 `"dungeon-return"` 内（`:58-62`） | 单元返回后，对**全部冻结会话** `frozen` 调用（`:66-70`），不区分是否在 `ended.Participants` 中 |
| L5 | 进新本时离开旧 run（同一队伍开新 run，包括换图进新本） | `Proto/Game/DungeonEntry/DungeonEntryCommandPhases.cs:137` | 旧 run 在新 run 的入场单元 `"dungeon-entry"`（`:71-72`）提交时结束：`App/World/DungeonRunStore.Entry.cs:372-374`（`EntryCommit.CommitAsync` 调 `EndRun(previous)`）。无事务的分支在 `:150-152` | 入场单元返回后逐成员调用（`:129-139`） |
| L6 | 入场中止（`RollbackEntry`） | `DungeonEntryCommandPhases.cs:524` | `runs.TryAbortEntry`（`App/World/DungeonRunStore.Entry.cs:208-229`）直接持锁 `EndRun`，**不在工作单元内**。调用点：`DungeonEntryCommandPhases.cs:123,147,249,323,332,341,404` | `TryAbortEntry` 成功后，对全部参与者调用 |
| L7 | 回村／回到选本（BackToVillage，普通副本） | `Proto/Game/DungeonSelection/DungeonSelectionCommandPhases.cs:113` | `exits.ReturnToSelectionAsync`：只有队长才执行 `EndRunAsync`（`DungeonExitDomainService.cs:28-39`）。放在单元 `"return-to-selection"` 内（`:103-107`） | 单元返回后，对已结束的角色调用 |
| L8 | 安图恩成员离场（来源有三：强制回城 `ReturnAntonRaidRunCommand`、断线清理排队、协议离开命令） | `Proto/Game/AntonRaid/AntonRaidDeadlines.cs:141` | 只有 run 仍是 AntonRaid 时，才在单元 `"anton-raid.member-departure"` 内 `runDeparture.EndAsync`（`:135-140`） | **无条件**调用（`:141`），run 已不存在或已不是安图恩时也调 |
| L9 | 守护祭坛截止回城 | `Proto/Game/GuardianAltar/GuardianAltarDeadlines.cs:36` | `runs.EndAsync` 放在单元 `"guardian-altar.return"` 内（`:34-35`） | 单元返回 true 后调用 |
| L10 | 选中会话清理（断线、回选、选角顶替三条路径共用） | `App/Sessions/SelectCharacterLifecycleServices.cs:197` | `dungeonRuns.EndAsync` 经 `SettleStepAsync`（`:190`）：已有外层事务时并入，否则自开事务并独立提交（`:437-447`）。断线（`Proto/Game/OnlineUserConnectionObserver.cs:114`）和回选（`Proto/Game/ReturnToSelection/GameReturnToSelectionCommand.cs:187`）不传 unit；选角顶替会传 unit（`Proto/Game/SelectCharacter/GameSelectCharacterCommand.cs:692,727,752`） | `ended` 后立即对每个 `IDungeonRunParticipantDepartureSink` 调用（`:191-200`）。**不等提交**，即使在调用方事务内也是如此 |

补充事实：

- L8 的三个来源：
  - 强制回城 `ReturnAntonRaidRunCommand`（`AntonRaidDeadlines.cs:89-104`）先为每个冻结成员 `QueueMemberDeparture`（`:97-99`），再结束整条 run（`EndRunAsync`，`:100-102`）。此时**不调** `ParticipantDeparted`，留到各成员的离场项处理。
  - 断线清理排队：`SelectCharacterLifecycleServices.cs:186-188`。
  - 协议离开命令：`Proto/Game/AntonRaid/AntonRaidCommand.cs:110`。
- L4 只处理普通路径。另有三条分支不调用 `ParticipantDeparted`：守护祭坛直接返回空（`DungeonReturnTimerCommands.cs:51-52`）；祭坛失败走 `FailAltarAsync`（`:80-99`）；比武大会淘汰走 `EliminateTournamentAsync`（`:101-120`）。
- 塔（幻影塔、魔塔）的协议离场（EPLP、放弃、回村在塔内时）由 `DungeonLocator.Locate` 分派到塔路径（`GamePartyTransitionCommandHandler.cs:133-144`、`:349-361`；`DungeonSelectionCommandPhases.cs:34-44`），**不经过** `DungeonRunDeliveryRegistry`，也不调用塔的离场 sink。

### 1.3 离场收尾矩阵

各列含义：

- **登记表**：调用 `ParticipantDeparted`。
- **Buff 清除**：`CharacterBuffs.DungeonBuffProjection.ClearAsync`。
- **卡牌取消**：`IDungeonCardPresentationControl.Cancel`。
- **占位释放**：普通副本的副本占位释放。它在域内完成：`DungeonRunStore.Release` → `participation.ReleaseCommitted`（`App/World/DungeonRunStore.cs:93-112`，`:96`）。凡经过 `EndRun`／`Release` 的路径都会释放。
- **生命周期记录**：`lifecycle.RecordDepartureAsync`，产生 `DungeonParticipantLeft` 事件。
- **组队投影**：调用 `ProjectPartyAsync` 或清理计划中的队伍通知。
- **回城投影**。

| # | 登记表 | Buff 清除 | 卡牌取消 | 占位释放（域内） | 生命周期记录 | 组队投影 | 回城投影 | 其他收尾 |
|---|---|---|---|---|---|---|---|---|
| L1 EPLP | ✓ `:254` | ✓ `:266-268`（只对已结束的成员） | ✓ `:247-248`（单元之前） | ✓ | ✓（`EndRunAsync` → `RecordDeparturesAsync`，`App/World/DungeonRunStore.Departure.cs:32-45,90-99`） | —（队伍不变） | ✓ `ReturnTownAsync` `:320-325` | 守护祭坛 `AbandonAsync` `:239-241`；祭坛结算 `:242-243`；重试意图 `RestoreIfAbsent` `:269-271`；守护祭坛背包恢复 `:318-319` |
| L2 放弃 | ✓ `:401` | ✓ `:402-403` | ✓ `:390` | ✓ | ✓ | ✓ `:407-413` | ✓ `:426-428` | 守护祭坛 `:383-385`、祭坛 `:386-387`、背包恢复 `:424-425` |
| L3 离队 | ✓ `Stages.cs:494` | ✓ `:495-496` | — | ✓ | ✓ | ✓ `:498` | —（测试名 `Leaving_the_party_in_a_run_detaches_the_leaver_without_a_town_return`） | — |
| L4 回城计时 | ✓ `:69`（全部 `frozen`） | ✓ `:71-73`（只对 `recipients`） | ✓ `:68` | ✓ | ✓（`App/World/DungeonRunStore.Timer.cs:102-123`） | —（队伍不变；回城投影内含组队城镇投影 `Proto/Game/DungeonTownReturnProjection.cs:44`） | ✓ 由生产者对每个接收者另提 `ProjectDungeonReturnCommand`（`Proto/Game/CharacterDeath/DungeonPartyWipeService.cs:39-41`） | — |
| L5 进新本 | ✓ `:137` | ✓ `:134-136`（只在该会话位于旧 run 冻结集合时） | — | ✓（`EndRun(previous)`） | —（注释 `DungeonRunStore.Entry.cs:150`：开新本不算离场；测试 `A_new_run_for_the_same_party_detaches_the_old_one_without_lifecycle_or_failure_weakness`） | — | —（进入新 run） | — |
| L6 入场中止 | ✓ `:524` | — | — | ✓ | —（测试 `Entry_abort_detaches_everyone_without_lifecycle_or_failure_weakness`） | — | — | 巨龙卡退回待用 `DungeonRunStore.Entry.cs:225-226` |
| L7 回村 | ✓ `:113` | 有条件 ✓ `:99-102,108-111`（只在 run 为带 `PartyBuffId` 的公会副本或有巨龙卡时） | — | ✓ | ✓ | — | ✓ `:141` | 消费选本意图 `ClearExact` `:72` |
| L8 安图恩成员 | ✓ `:141` | — | — | ✓（仅当 `EndAsync` 实际执行） | ✓（同上） | — | ✓ `townReturn.ReturnAsync(..., replayExistingTown: true)` `:147` | `EnableClear` 通知 `:144-146`；`raids.CompleteMemberDeparture` `:150` |
| L9 守护祭坛截止 | ✓ `:36` | — | — | ✓ | ✓ | — | ✓ 由祭坛定时源另提 `ProjectDungeonReturnCommand`（`GuardianAltarDeadlines.cs:96-98`） | 背包恢复 `:37` |
| L10 会话清理 | ✓ `:197`（未等提交） | — | — | ✓ | ✓ | ✓ 计划中的 `PartyNotifications`（`:174-181,286-292`），由 `ICleanupNotificationDelivery` 交付 | —（会话已结束） | 安图恩 `QueueMemberDeparture`／`CompleteMemberDeparture` `:186-188,201-202`；塔、决斗房另有步骤（见 1.4） |

缺失与不一致（逐条事实）：

1. **Buff 清除缺失**：L6、L8、L9、L10 不调用 `ClearAsync`。
   - `ClearAsync` 只在两种情况下发帧（`Proto/Game/CharacterBuffs/DungeonBuffProjection.cs:16-31`）：带 `PartyBuffId` 的公会副本，或该角色入场时有生效的巨龙卡。
   - 巨龙卡在每次普通入场时捕获（`App/World/DungeonVisitDomainService.cs:121` → `DungeonRunStore.Entry.cs:21-30`），不限模式。所以安图恩、守护祭坛的 run 上是否可能带巨龙卡、客户端是否会残留 Buff，属于**待查**。
   - L10 中断线的会话已经没有连接；但回选路径的连接仍在。
2. **同一收尾的条件不一致**：
   - L7 仅在公会 Buff 或巨龙卡存在时才读取冻结集合并清除（`DungeonSelectionCommandPhases.cs:99-102`）。
   - L1、L2、L3、L4 无条件调用（由 `ClearAsync` 内部判定）。
   - L5 以「会话在旧 run 冻结集合中」为条件（`DungeonEntryCommandPhases.cs:134`）。
3. **卡牌展示取消**：只有 L1、L2、L4 有。L3、L5～L10 都没有。卡牌另有 `Proto/Game/CardReward/GameCardCommandHandler.cs:71,79,172` 三处取消。
4. **调用时机不一致**：
   - L1～L5、L7～L9 在工作单元返回之后调用。
   - L6 在无事务的直接中止之后调用。
   - L10 在清理步骤内调用：跟在 `EndAsync` 之后，但不等外层事务提交（`SelectCharacterLifecycleServices.cs:191-200`）。而同一服务对决斗房的 sink 在有外层事务时用 `RegisterAfterCommit` 推迟到提交后（`:351-358`）。
5. **调用条件不一致**：
   - L8 不论 run 是否实际结束都调用（`AntonRaidDeadlines.cs:141`）。
   - L4 对全部 `frozen` 调用。
   - 其余路径都以「确实结束」为条件。
6. **结束 run 却不调用登记表的域路径**：
   - 安图恩强制回城的整 run 结束（`AntonRaidDeadlines.cs:100-102`）：延后由 L8 逐成员补上。
   - `DungeonRunStore.Entry.cs:150-152`：无事务的入场分支直接 `EndRun(replaced)`，依赖 L5 补上。
7. **占位释放不随事务**：普通副本的副本占位在域内由 `ReleaseCommitted` 直接改 `members`，不随事务（`App/World/DungeonParticipationDomainService.cs:33-37`；接口注释 `Abs/World/IDungeonParticipationDomainService.cs:12-13`）。所以 L1～L10 里，即使所在单元回滚，普通副本的占位也已释放。两座塔的 `Release` 随事务（`:27-32`）。
8. **生命周期记录**：L5、L6 不记录离场。其余经 `EndAsync`／`EndRunAsync`／`TryEnd*Async` 的路径都会记录。`DungeonParticipantLeft` 的订阅方有：
   - `App/ApplicationModule.cs:150`（安图恩）
   - `App/Quests/MirrorAradQuestRegistration.cs:18`
   - `App/World/DungeonContentsRegistration.cs:77`（比武大会）
   - `App/World/GuardianAltarDomainService.cs:24,351`

### 1.4 四个离场 sink 的实现与调用点

| 接口 | 定义 | 实现 | DI 注册 | 调用点（全仓） | 消费方 |
|---|---|---|---|---|---|
| `IDungeonRunParticipantDepartureSink` | `Abs/World/IDungeonRunParticipantDepartureSink.cs:13` | `DungeonRunDeliveryRegistry`（`Proto/Game/DungeonEntry/DungeonRunDeliveryRegistry.cs:18`） | `Proto/Game/Dungeons/DungeonsRegistration.cs:19-20`（`TryAddSingleton`，单个） | 以 sink 身份只在 `App/Sessions/SelectCharacterLifecycleServices.cs:50,193-200` 调用。L1～L9 都直接经 `IDungeonRunProjectionDomainService` 调用同一实例 | 无队列，直接删条目 |
| `IIllusionTowerDepartureSink` | `Abs/World/IllusionTower/IIllusionTowerDomainService.cs:99-102` | `IllusionTowerDepartureProjectionQueue`（`Proto/Game/TowerDepartureProjectionQueue.cs:55-56`，基类 `:14-50` 用 `ConcurrentQueue`） | `Proto/ProtocolModule.cs:463-466`（`TryAddEnumerable`） | 只有 `SelectCharacterLifecycleServices.cs:54,153-157`：`illusionTower.LeaveAsync(..., disconnected: true)` 返回 `Changed` 后调用 | 幻影塔回城扫描 `Proto/Game/TowerReturnCommands.cs:121,129-131`（`SnapshotPending` → `TryClaim` → `Departures.ProjectDepartureAsync`）；生产者 `Proto/Game/TowerReturnSweepSources.cs:47-56` |
| `IBossTowerDepartureSink` | `Abs/World/BossTower/IBossTowerDomainService.cs:62-65` | `BossTowerDepartureProjectionQueue`（`TowerDepartureProjectionQueue.cs:52-53`） | `ProtocolModule.cs:458-460` | 只有 `SelectCharacterLifecycleServices.cs:57,160-167` | `TowerReturnCommands.cs:119,123-125` |
| `IPvpRoomDepartureSink` | `Abs/Pvp/PvpBattles.cs:78-90` | `PvpDepartureProjectionQueue`（`Proto/Game/PvpBattle/PvpBattleProjection.cs:190-215`：`ConcurrentQueue`，`DepartedAsync` 入队后 `wake.Wake()`） | `Proto/Game/PvpBattle/PvpBattleRegistration.cs:22-25` | 只有 `SelectCharacterLifecycleServices.cs:63,349-407`：有外层事务时 `outer.RegisterAfterCommit`（`:351-358`）；否则先离座、再结算，最后逐 sink 调用（`:361-406`） | 决斗截止调度 `Proto/Game/PvpBattle/PvpBattleDeadlines.cs:150,159`（`CapturePvpDeparturesCommand`／`ProjectPvpDepartureCommand`，`PvpBattleRegistration.cs:28-29`）；测试替身 `tests/Dfo.Server.Application.Tests/Pvp/PvpBattleDomainTests.cs:952,984` |

补充事实：

- 两座塔与决斗房的 sink 只服务于会话清理这一条路径。协议主动离开（例如塔内 EPLP、放弃、回村）由各自 CMD 直接投影。
- 塔队列的 `Enqueue` 方法（`TowerDepartureProjectionQueue.cs:19-23`）在 `Server/src` 中无外部调用，只有 `DepartedAsync` 入队。
- 三个队列都登记在写入口表：`tests/Dfo.Server.Application.Tests/Execution/GameplayWriteEntryTableTests.cs:134-136,709-719`。`DungeonRunDeliveryRegistry` 登记在 `:129,673-677`。


---

## 2. 占用／准入判定

口径：HEAD e147abefe。路径均相对 `Server/src`。下文用 `App/` 表示 `Dfo.Server.Application/`，`Proto/` 表示 `Dfo.Server.Protocol/`，`Abs/` 表示 `Dfo.Server.Abstractions/`。「清理」指选中会话清理 `App/Sessions/SelectCharacterLifecycleServices.cs` 的 `SelectedSessionCleanupService.CleanupAsync`（断线、回选、顶替三条路径共用）。

### 2.1 占用状态 owner 清单

| # | 占用 | 存放位置（字段类型） | 键 | 写入点 | 释放点 | 清理中有无对应步骤 | 扫描／惰性失效 |
|---|---|---|---|---|---|---|---|
| O1 | 副本占位 | `App/World/DungeonParticipationDomainService.cs:10` `Dictionary<CharacterId, DungeonParticipationOwner(Mode, RunId)>`；事务暂存 `:11` reservations、`:38-78` Changes | CharacterId（值含 Mode＋RunId，无会话代次） | `TryClaim` `:19-26`（随事务提交）。调用：`App/World/DungeonRunStore.Entry.cs:134`（普通）、`App/World/IllusionTower/IllusionTowerDomainService.cs:114`、`App/World/BossTower/BossTowerDomainService.cs:111` | `Release` `:27-32`（随事务）：`IllusionTowerDomainService.cs:326`、`BossTowerDomainService.cs:251,393`；`ReleaseCommitted` `:33-37`（直接改 `members`，不随事务）：`App/World/DungeonRunStore.cs:96`（普通副本每条离场 `Release(aggregate, …)` 都走这里） | 间接：普通副本经 `dungeonRuns.EndAsync`（`SelectCharacterLifecycleServices.cs:190`），塔经 `LeaveAsync`（`:149,163`） | 无扫描；`Find` 不校验会话 |
| O2 | 幻影塔成员 | `App/World/IllusionTower/IllusionTowerDomainService.cs:28` `Dictionary<Guid, IllusionTowerDgn>`、`:29` `Dictionary<CharacterId, Guid>` membership；成员内含 `SelectedSessionIdentity` | membership 键 CharacterId；`Find(session)` `:39-43` 另比对会话；`IsInTower(CharacterId)` `:44` 不比对 | 事务提交 `:390` | 事务提交 `:383`（`LeaveAsync` `:215`；到期返回 `FindReturnsDue` `:241`） | 有：`SelectCharacterLifecycleServices.cs:144-158`（随后进 `IIllusionTowerDepartureSink`） | 无 |
| O3 | 魔塔成员 | `App/World/BossTower/BossTowerDomainService.cs:36` runs、`:37` `Dictionary<CharacterId, Guid>` membership、`:38` reservations | 同 O2；`IsInTower` `:55` | 事务提交 `:468` | 事务提交 `:461`（`LeaveAsync` `:215`、`ReleaseForSelectionAsync` `:236`、`FindReturnsDue` `:269`） | 有：`:160-168` | 无 |
| O4 | 普通副本 run 成员 | `DungeonRunStore`（`runsByParty`／`runsById`，`App/World/DungeonRunStore.cs:60-82`）；对外 `IDungeonRunQueryDomainService.Find(CharacterId)` | CharacterId→PartyKey→run | 入场提交 `DungeonRunStore.Entry.cs:144-160,370-380` | `EndRun` `DungeonRunStore.cs:115-122` 及各离场路径（见第 1 部分） | 有：`:133-138,184-204` | 无 |
| O5 | 决斗房入座 | `App/Pvp/PvpRoomDomainService.cs:59` `Dictionary<CharacterId, PvpRoomId>` seated；座位 `PvpSeat.Taken` 内含会话 | CharacterId；`FindSeated` `:96-100`、`IsSeated` `:102` 不比代次；清理用 `SeatedRoom` `SelectCharacterLifecycleServices.cs:328-331` 比对会话 | `CreateAsync` `:104-133`、`Admit` `:404-`、邀请接受 | `DepartAsync` `:551-`；房间内离座等 | 有：`SelectCharacterLifecycleServices.cs:230-231,349-407`（随后进 `IPvpRoomDepartureSink`） | 无 |
| O6 | 决斗大厅 ready | `App/Sessions/PvpLobbyDomainService.cs:12` `ConcurrentDictionary<CharacterId, PvpLobbyParticipant>`（含会话） | CharacterId；`ClearReadyExact` `:27` 比会话 | 进入世界 `SelectCharacterLifecycleServices.cs:607` | `ClearReady` `:21`、`ClearReadyExact` `:27` | 有：`:229` | 无 |
| O7 | 交易 | `App/Trade/PlayerTradeDomainService.cs:60` `Dictionary<SelectedSessionIdentity, PlayerTradeSession>`（双方各一键） | 会话代次 | `Invite` `:69-77`（`:74-75`）；`Accept` `:83-89` 置 `Accepted` | `Close` `:171-178`；`Invalidate` `:162-166` 只打标记 | 间接：清理 `runtime.EndExact`（`SelectCharacterLifecycleServices.cs:275`）→ `App/Characters/OnlineCharacterRuntimeDomainService.cs:53` `trades.Invalidate`；另 `:89`（跨区 Transferred）、`:108`（`LeaveTown`）也打标记 | 每秒扫描 `Proto/Game/Trade/TradeRegistration.cs:39-52,66`（`InvalidTrades` `:168-169` → `Close`）；`IsUsable` `:158-160` 惰性校验 |
| O8 | 街决斗邀请 | `App/Pvp/StreetAssaultInvitationDomainService.cs:21` `Dictionary<SelectedSessionIdentity, PendingInvitation>`（含双方 VisitId） | 会话代次 | `InviteAsync` `:26-47`（`:43-44`，随事务提交） | `Close` `:58-63`；`RemoveInvalid` `:65-72` | 无 | 每秒扫描 `Proto/Game/Party/StreetAssaultInvitationSlice.cs:60-66`、`Proto/Game/Party/PartyRegistration.cs:70`；`IsUsable` `:83-85` 惰性（期限＋双方 VisitId） |
| O9 | 街决斗对局 | `App/Pvp/StreetAssaultBattleDomainService.cs:17` `Dictionary<SelectedSessionIdentity, State>` | 会话代次 | `Open` `:25-53`（`Set` `:118-120`，随事务；同时 `transit.LeaveTown`） | `Finish` 提交时 `:106`；`Leave` `:79`、`Expire` `:85-92` | 无 | 每秒扫描 `Proto/Game/StreetAssault/StreetAssaultBattleRegistration.cs:52`（`Due` `:82-83`）；`Playable` `:94` 惰性判 `IsInWorld` |
| O10 | 摆摊（个人商店） | `App/PrivateStore/PrivateStoreDomainService.cs:64` `Dictionary<CharacterId, Stall>`（Stall 含 Owner 会话）；来访 `:66` `Dictionary<CharacterId, (Visitor, Owner)>`；`:68` reservations | CharacterId；`Current` `:369-371` 比会话；`Find` `:250-253` 只判 `IsInWorld(stall.Owner)` | `OpenAsync` `:73-99`（`:96`，不随事务）；`DisplayAsync` 提交时发布标题 | `CloseAsync` `:144-165` → 提交 `:350-351`；`ReturnAbandonedAsync` `:213-235`（只遍历有托管物的主人） | 无 | 每分钟 `App/PrivateStore/PrivateStoreRegistration.cs:50`（退货）；`Find`／`In` `:252,258` 惰性按 `IsInWorld`；来访 `Enter` `:263-273` 顺带清过期来访，`Live` `:296-298` |
| O11 | 专家商店（开店／来访） | `App/Sessions/ExpertStoreDomainService.cs:14` `Dictionary<CharacterId, ExpertStoreSnapshot>` open、`:15` `Dictionary<CharacterId, ExpertStoreVisit>` visitors、`:16` reserved | CharacterId；`HasOpenStore(CharacterId)` `:39-42` 不比代次；`HasOpenStore(SelectedSessionIdentity)` `:44-47`、`FindOwned` `:62-68` 比会话 | `TryOpen` `:49-60`；`Enter` `:76-85` | `CloseOwned` `:19-35`（同时离开来访）；`StageClose`／`StageCloseOwned` `:100-113` → 提交 `:173-179`；`Leave` `:94-98`。调用：清理 `SelectCharacterLifecycleServices.cs:208`、`App/World/TownTransitDomainService.cs:201`、`Proto/Game/ExpertJobs/ExpertStoreSlice.cs:131`、`App/ExpertJobs/ExpertJobDomainService.cs:112`、`DisjointerOperations.cs:85`、`EnchanterStoreOperations.cs:92` | 有：`:206-227` | 无 |
| O12 | 安图恩攻坚招募／留席 | `App/Raids/AntonRaidDomainService.cs:37` `Dictionary<uint, Recruitment>`、`:38` `Dictionary<CharacterId, Recruitment>` memberships、`:41` `Dictionary<(Recipient, Sender), AntonRaidApproval>`；成员含会话、`RejoinUntil` | memberships 键 CharacterId；`Of` `:167-169` 比会话且 `RejoinUntil is null`；`IsRecruitingMember` `:52` | `Create` `:68-88`（`:85-86`）；`Respond` `:117-137`（`:133-134`）；`Rejoin` `AntonRaidDomainService.Rejoin.cs:43-` | `RemoveMember` `:192-215`；`Disconnected` `Rejoin.cs:13-30` 改为留席（`RejoinUntil`）；`ExpireRejoin` `Rejoin.cs:75-` | 有：`SelectCharacterLifecycleServices.cs:140`（`raids.Disconnected`），副本内另排队 `:186-188,201-202` | 留席到期由安图恩截止循环 `Proto/Game/AntonRaid/AntonRaidDeadlines.cs:48,106-113`；审批过期在 `Request` `:104-106` 惰性清 |
| O13 | 婚房编辑／返回点 | `App/Marriage/HousingState.cs:17` `Dictionary<Guid, SelectedSessionIdentity>` editors、`:18` `Dictionary<SelectedSessionIdentity, CharacterPositionState>` returns | 关系 Guid／会话代次 | `Edit` `:51-`、`RememberReturn` `:19` | `CloseExact` `:26-30` | 有：`SelectCharacterLifecycleServices.cs:228` | `Edit` `:63-64` 惰性判持有者 `IsInWorld`＋所在城镇 |
| O14 | 光环组队传送邀请 | `App/Parties/AuraPartyTeleportDomainService.cs:17` `Dictionary<PartyKey, AuraPartyTeleportInvitation>`、`:18` `Dictionary<CharacterId, DateTimeOffset>` 冷却 | 队伍键；成员含会话 | `OpenAsync` `:20-38`（`:36`） | `End` `:94-98`；`RemoveInvalid` `:73-82` | 无 | 每秒扫描 `Proto/Game/GuildContents/GuildContentsSlice.cs:90`、`AuraPartyTeleportSlice.cs:95`；`IsInvalid` `:84-92` 惰性（期限、队伍版本、租借、成员站位） |
| O15 | 守护祭坛运行态 | `App/World/GuardianAltarRuntimeStore.cs:16` `Dictionary<CharacterId, GuardianAltarRuntime>`（含会话、Selecting、Run） | CharacterId；`IsSelecting` `App/World/GuardianAltarDomainService.cs:63-64` 比会话 | `OpenAsync` `:59`、`Put` `:80` | `PruneStaleSessions` `:69-75`；订阅 `DungeonParticipantLeft` `:24` | 无 | 祭坛定时命令每轮先 prune：`Proto/Game/GuardianAltar/GuardianAltarDeadlines.cs:49-50` |
| O16 | 入场意图（选本窗口） | `App/World/DungeonEntryIntentDomainService.cs:11` `ConcurrentDictionary<CharacterId, OwnedIntent(Session, Intent)>` | CharacterId＋精确会话比对 `:20,38,67` | `Record` `:13`（如 `GuardianAltarDomainService.cs:60`）、`RestoreIfAbsent` `:58`（`Proto/Game/GamePartyTransitionCommandHandler.cs:271`）、`TryReplaceExact` `:35` | `Consume` `:42`（`DungeonEntryCommandPhases.cs:178`、`BossEntryCommandPhases.cs:97`、`IllusionEntryCommandPhases.cs:96`）、`ClearExact` `:64`（`DungeonSelectionCommandPhases.cs:72,177`、`AntonRaidCommand.cs:114`、`AntonRaidRewardCommands.cs:158`） | 无 | 仅惰性（会话比对） |
| O17 | 比武大会状态 | `App/World/TournamentDungeonDomainService.cs:31` `Dictionary<CharacterId, TournamentDungeonState>` | CharacterId | 入场 `EnterAsync` `:56-`（事务 `:248-274`） | 订阅 `DungeonParticipantLeft` `:237-242` | 间接（随副本离场事件） | 无 |

补充事实：
- 清理覆盖的占用：O1～O6、O7（经 `EndExact` 打标记）、O11、O12、O13。清理未覆盖、靠扫描或惰性失效的：O8、O9、O10、O14、O15、O16。
- 摆摊只在客户端关店请求（`Proto/Game/PrivateStore/GamePrivateStoreCommand.cs:77,146-170`）时向来访者发 `ForceClosed`（`:165-167`）；断线／回选清理与每分钟退货任务都不发此帧。专家商店在清理中向来访者发关闭（`SelectCharacterLifecycleServices.cs:218-225`）。
- 跨城镇区域 `TownTransitDomainService.cs:201` 只关闭专家商店，不触及摆摊。
- O1 的普通副本释放 `ReleaseCommitted` 不进事务（`IDungeonParticipationDomainService.cs:12-13` 注释说明）；两座塔的释放随事务。

### 2.2 准入判定点

列：A 副本占位（O1）；B 塔成员（O2/O3）；C run 直查（O4 `runs.Find`／`ordinary.Find`）；D 决斗席（O5）；E 交易（O7）；F 街决斗邀请（O8）；G 街决斗对局（O9）；H 摆摊（O10）；I 专家商店开店（O11）；J 攻坚招募成员（O12）；K 真实队伍（`PartyKeyKind.Real`）；L 城镇站位（`towns.Find`／`StandingOf`）。

#### Application 层

| # | 判定方（类.方法:行） | 查询的占用 | 拒绝码／失败原因 |
|---|---|---|---|
| P1 | `App/World/DungeonAdmissionDomainService.cs` `PrepareAsync` `:54-56` | A（安图恩换图豁免 `:52-53`）、B（只查幻影塔 `tower.IsInTower`，`tower` 为 `IIllusionTowerDomainService` `:17`）、C（仅镜像 `options.MirrorCatalog`） | `DungeonEntryFailure.AlreadyInDungeon`＋槽位 |
| P2 | `App/World/IllusionTower/IllusionTowerDomainService.cs` `EnterAsync` `:79` | A、B（本塔）、C（`ordinary.Find`）、本事务内普通入场预留 | `"AlreadyInDungeon"`；`TryClaim` 失败 `:114-115` 同 |
| P3 | 同上 `TryReserveOrdinaryEntry` `:53-59`（由 `App/World/DungeonVisitDomainService.cs:139` 调用） | A（仅非 Ordinary 模式）、B（本塔） | `DungeonEntryFailure.AlreadyInDungeon`（`DungeonVisitDomainService.cs:140`） |
| P4 | `App/World/BossTower/BossTowerDomainService.cs` `EnterAsync` `:85-86`，随后再调 P1（`:92`） | B（本塔）、C（`ordinary.Find`）、A | `"AlreadyInDungeon"`＋槽位 |
| P5 | `App/World/GuardianAltarDomainService.cs` `OpenAsync` `:52-57` | C（`runs.Find`）、A、L（`StandingOf`）、I（`HasOpenStore(CharacterId)`）、K（必须虚拟队伍） | 返回 null（无细分码） |
| P6 | `App/PrivateStore/PrivateStoreDomainService.cs` `OpenAsync` `:76-80,93-94` | I（`HasOpenStore(SelectedSessionIdentity)`）、L（站位且区域匹配）、H（自身已开） | `PrivateStoreRefusal.NotHere`／`AlreadyOpen` |
| P7 | `App/Sessions/ExpertStoreGameplayDomainService.cs` `OpenAsync` `:22-25,34` | L、K（拒绝真实队伍）、H（`privateStores.Find`）、I（`HasOpenStore(CharacterId)`；`TryOpen` 再查 `ExpertStoreDomainService.cs:54`） | `ExpertStoreRejection.InvalidState` |
| P8 | 同上 `EnterAsync`（来访） `:43-49`、`CanVisit` `:83-84` | L（来访者与店主同区） | `InvalidState` |
| P9 | `App/Characters/CareerChangeDomainService.cs` `:38-41` | L（`town.Find` 比会话）、A（`dungeons` 为 `IDungeonParticipationDomainService` `:20`）、D（`FindSeated`）、E（仅 `Accepted: true`） | `CareerChangeStatus.WrongPlace`／`Trading` |
| P10 | `App/Pvp/StreetAssaultInvitationDomainService.cs` `InviteAsync` `:30-37`、`EligibleTownMember` `:87-91` | F（双方 `active`）、L（站位、`Instance 0`、VisitId）、K（拒绝真实队伍）、D（`IsSeated`）、E（任意交易，含未接受） | 返回 false |
| P11 | `App/Pvp/StreetAssaultBattleDomainService.cs` `Open` `:27-31` | G、L（双方同区） | 返回 null |
| P12 | `App/Trade/PlayerTradeDomainService.cs` `CanInviteAsync` `:64-67`／`Invite` `:72`、`CanMeet` `:183-187`；接受 `CanAcceptAsync` `:79-81` | E（双方任意交易）、L（双方站位且同 `ChannelId`） | 协议回 `TradePeerReply(0x000A,[0,19,…])`（`Proto/Game/Party/PeerTradeCommands.cs:28-31`）；接受失败关交易发 `Refused`（`:50-56`） |
| P13 | `App/Pvp/PvpRoomDomainService.cs` `CreateAsync` `:110-121`、`Admit` `:404-410` | D（`AlreadySeated`）、K（`InParty`，`:1000`）；另需决斗频道 `:112` | `PvpRoomRefusal.AlreadySeated`／`InParty`／`NotDuelChannel` |
| P14 | 同上 邀请 `:351-357` | D（被邀请者 `TargetSeated`）、K（`TargetInParty`） | `PvpInviteOutcome.Refused` |
| P15 | `App/Pvp/PvpRoomDomainService.Matchmaking.cs:125,141,203` | D、K | 跳过／不入队 |
| P16 | `App/Raids/AntonRaidDomainService.cs` `Create` `:71-78`、`CanJoin` `:171-177`、`Rejoin` `Rejoin.cs:46-57` | J（`memberships`／`Of`）、L（`RecruitmentChannel` `:43-50`：站在攻坚城镇）；K 不拒绝而是先退队 `:179-182` | `AntonRaidRecruitmentResult.Refused`／审批 null |
| P17 | `App/Guilds/GuildPartyTeleportDomainService.cs` `PrepareAsync` `:30-67`＋`App/Parties/AuraPartyTeleportDomainService.cs` `OpenAsync` `:24-27` | K（必须真实队伍、非租借、队长）、L（全员同区、同监听端口）；另查跨区规则与婚姻（`:64-66`） | `GuildPartyTeleportRefusal.*`，协议映射为中文提示 `Proto/Game/GuildContents/GameGuildPartyTeleportCommand.cs:101-120` |
| P18 | 婚房进入：`App/World/TownTransitDomainService.cs` `RefuseCrossingAsync` `:56-65` | 无占用查询（只查家园事实） | `TownCrossingRefusal` |
| P19 | `App/ExpertJobs/ExpertJobDomainService.cs` 放弃专职 `:74` | A | `ExpertJobGiveUpRejection.InvalidState` |
| P20 | `App/ExpertJobs/ExpertJobProductionOperations.cs` `:70,115`、`Context` `:203` | I（`HasOpenStore(CharacterId)`）、A | `ExpertJobProductionRejection.InvalidState` |
| P21 | `App/ExpertJobs/EnchanterStoreOperations.cs:111`、`DisjointerOperations.cs:103` | I（`HasOpenStore(SelectedSessionIdentity)`） | 各自拒绝 |
| P22 | 只查 A 的物品／角色类判定：`App/Inventory/EquipmentEmancipateDomainService.cs:104`、`AvatarTreatmentDomainService.cs:20`、`InventoryExpansionDomainService.cs:152`、`CargoTransferDomainService.cs:23`、`AvatarConversionDomainService.cs:25`、`App/Events/LuckyCharacterPlayerDomainService.cs:28`、`App/Characters/CharacterItemUseDomainService.cs:62` | A | 各自拒绝（如 `EquipmentEmancipateRejection.NotInTown`） |
| P23 | `App/Inventory/NpcShopDomainService.cs:39-41` | B（魔塔 `bossTower.Find`）、A | 魔塔商店分支／拒绝 |
| P24 | `App/Inventory/ItemUseEffectDomainService.cs:96` | A（仅 BossTower 模式） | 召唤类拒绝 |
| P25 | `App/Marriage/GrowthCapsules.cs:19` | L（`StandingOf`）、C（`runs.Find`） | `-6/-7/-8` |

#### Protocol 层（CMD 内判定）

| # | 判定方（文件:行） | 查询的占用 | 拒绝码 |
|---|---|---|---|
| Q1 | `Proto/Game/Party/PartyProtocolCommands.cs` 组队邀请 `GameRequestPeerCommandHandler` `:212` | D（双方 `IsSeated`） | `PartyRefusalCode.Refused`（0x13，`:161`、`:216`） |
| Q2 | 同上 `:220-227` | L（`PartyCharacterProjection.TryCapture`） | `PartyFailureReason.NotStandingInTown` |
| Q3 | 同上 `:243-257` | J（任一方招募中则走招募或拒绝） | `PartyFailureReason.RaidRecruiting` |
| Q4 | 同上 `:261` `PartyRunAdmission.Refusal`（定义 `:508-513`） | C（`runs.Find` 双方；注释 `:498-505` 说明今天不可达） | `NotStandingInTown` |
| Q5 | 组队应答 `GameResponsePeerCommandHandler` `:388`、`:396-405`、`:420-436` | D、L、J、C（同 Q1～Q4） | 同上 |
| Q6 | 队伍设置 `:540-544`、`:568-569` | J、L | `RaidRecruiting`／`CallerNotCurrent` |
| Q7 | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs:383-404` 离队／踢人／转队长 | J | `RaidRecruiting` |
| Q8 | 同上 `:407-417`（`PartyStandsInADungeon` `:457-458`） | A（任一候选人） | `NotStandingInTown`（踢人） |
| Q9 | 交易邀请／应答 `Proto/Game/Party/PeerTradeCommands.cs:25-31,46-56` | 委托 P12 | 见 P12 |
| Q10 | 街决斗邀请／应答 `Proto/Game/Party/PeerStreetAssaultCommands.cs:14-21,44-57` | 委托 P10 | 失败只记日志／关窗 |
| Q11 | `Proto/Game/RecoverStamina/RecoverStaminaSlice.cs:152` | A | 返回码 4 |
| Q12 | `Proto/Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs:45` | A（登记／移除／租用／取消） | 0x22 |
| Q13 | `Proto/Game/InventorySort/GameSortItemCommand.cs:45-47` | A（仅仓库空间） | 无结果 |
| Q14 | `Proto/Game/AccountStriker/AccountStrikerSelectSlice.cs:64` | A（`dungeons` 为 `IDungeonParticipationDomainService` `:48`） | `AccountStrikerSelectRefusal` |
| Q15 | `Proto/Game/UseStackable/GameUseStackableCommand.cs:127` | D（仅练习房） | `ItemUseStatus.PlaceNotAllowed` |
| Q16 | `Proto/Game/PrivateStore/GamePrivateStoreCommand.cs:176-179`（进店） | 店主摊位、同频道；不查来访者占用 | `PrivateStoreRefusal.NoSuchStore` |
| Q17 | `Proto/Game/ExpertJobs/ExpertStoreSlice.cs:130-142` | 委托 P7／P8 | `ExpertStoreRejection` |

`DungeonLocator.Locate`（`Proto/Game/Dungeons/DungeonLocator.cs:50-62`）在 Protocol 中用于按所在副本分派而非拒绝：`GamePartyTransitionCommandHandler.cs:133`、`GameMapLoadingCommandHandler.cs:106,171`、`GameMonsterDeathCommandHandler.cs:106`、`GroundPickup/GameGetItemCommandHandler.cs:103`、`CharacterDeath/GameCharacterDeathCommandHandler.cs:85`、`CharacterDeath/GameUseRevivalCoinCommandHandler.cs:32`、`QuestCompletion/GameFinishQuestCommand.cs:252`、`DungeonSelection/DungeonSelectionCommandPhases.cs:34,205`、`Creatures/CreatureRuntimeDelivery.cs:178`。`WeeklyAttendance/WeeklyAttendanceSlice.cs:146`、`PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs:39` 用占用决定投影内容，不拒绝。

### 2.3 判定方 × 占用矩阵

（✓＝查询；—＝未查询；「≈」＝口径不同，见 2.4）

| 判定方 | A 副本占位 | B 塔 | C run直查 | D 决斗席 | E 交易 | F 街决斗邀请 | G 街决斗对局 | H 摆摊 | I 专家商店 | J 攻坚招募 | K 真实队伍 | L 城镇站位 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|
| P1 副本准入 | ✓（豁免换图） | ≈仅幻影塔 | ≈仅镜像 | — | — | — | — | — | — | — | — | — |
| P2 幻影塔入场 | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — |
| P4 魔塔入场（含 P1） | ✓ | ✓ | ✓ | — | — | — | — | — | — | — | — | — |
| P5 守护祭坛 | ✓ | — | ✓ | — | — | — | — | — | ✓（按角色） | — | ✓（须虚拟） | ✓ |
| P6 摆摊开店 | — | — | — | — | — | — | — | ✓（自身） | ✓（按会话） | — | — | ✓ |
| P7 专家商店开店 | — | — | — | — | — | — | — | ✓ | ✓（按角色） | — | ✓（拒绝） | ✓ |
| P8 专家商店来访 | — | — | — | — | — | — | — | — | — | — | — | ✓ |
| P9 转职 | ✓ | — | — | ✓ | ≈仅已接受 | — | — | — | — | — | — | ✓ |
| P10 街决斗邀请 | — | — | — | ✓ | ≈任意 | ✓ | — | — | — | — | ✓（拒绝） | ✓ |
| P11 街决斗开局 | — | — | — | — | — | — | ✓ | — | — | — | — | ✓ |
| P12 交易邀请／接受 | — | — | — | — | ✓（任意） | — | — | — | — | — | — | ✓（同频道） |
| P13/P14 决斗房建／进／邀 | — | — | — | ✓ | — | — | — | — | — | — | ✓（拒绝） | — |
| P16 攻坚招募 | — | — | — | — | — | — | — | — | — | ✓ | 先退队 | ✓（攻坚城镇） |
| P17 公会／光环组队传送 | — | — | — | — | — | — | — | — | — | — | ✓（须真实） | ✓ |
| P18 婚房进入 | — | — | — | — | — | — | — | — | — | — | — | — |
| P19/P20 专职放弃／生产 | ✓ | — | — | — | — | — | — | — | ✓（生产，按角色） | — | — | — |
| P22 物品类（7 处） | ✓ | — | — | — | — | — | — | — | — | — | — | — |
| P25 成长胶囊 | — | — | ✓ | — | — | — | — | — | — | — | — | ✓ |
| Q1～Q5 组队邀请／应答（协议） | — | — | ✓（不可达） | ✓ | — | — | — | — | — | ✓ | — | ✓ |
| Q8 踢人（协议） | ✓ | — | — | — | — | — | — | — | — | — | — | — |
| Q11～Q14 恢复疲劳／公会志愿／仓库整理／账号助战（协议） | ✓ | — | — | — | — | — | — | — | — | — | — | — |
| Q15 堆叠物品使用（协议） | — | — | — | ≈仅练习房 | — | — | — | — | — | — | — | — |

### 2.4 不对称（逐条带证据）

1. 真实队伍：专家商店开店拒绝真实队伍（`ExpertStoreGameplayDomainService.cs:23`），摆摊开店不查队伍（`PrivateStoreDomainService.cs:76-80`）。街决斗邀请、决斗房拒绝真实队伍（`StreetAssaultInvitationDomainService.cs:90`、`PvpRoomDomainService.cs:121,410`）；守护祭坛要求虚拟队伍（`GuardianAltarDomainService.cs:55`）；公会／光环传送反而要求真实队伍（`GuildPartyTeleportDomainService.cs:30`）。
2. 交易两种口径：转职只拒绝已接受的交易（`CareerChangeDomainService.cs:41` `{ Accepted: true }`）；街决斗邀请拒绝任意交易，包括未接受的邀请（`StreetAssaultInvitationDomainService.cs:91` `trades.Find(session) is null`）；交易自身也按任意交易互斥（`PlayerTradeDomainService.cs:66,72`）。其余判定方（副本准入、开店、组队、攻坚招募、组队传送）都不查交易。
3. 专家商店两种键：按角色 `HasOpenStore(CharacterId)`（`ExpertStoreDomainService.cs:39-42`，不比代次）用于守护祭坛 `:54`、专家商店开店 `ExpertStoreGameplayDomainService.cs:24`、专职生产 `ExpertJobProductionOperations.cs:70,115`；按会话 `HasOpenStore(SelectedSessionIdentity)`（`:44-47`）用于摆摊开店 `PrivateStoreDomainService.cs:77`、附魔／分解 `EnchanterStoreOperations.cs:111`、`DisjointerOperations.cs:103`。
4. 摆摊占用几乎不被其他判定方查询：只有专家商店开店查它（`ExpertStoreGameplayDomainService.cs:24`）。守护祭坛查专家商店却不查摆摊（`GuardianAltarDomainService.cs:54`）；副本准入（P1）、转职、组队、交易、街决斗、组队传送都不查摆摊。摆摊的有效性只按 `IsInWorld(stall.Owner)` 惰性判定（`PrivateStoreDomainService.cs:252`），且没有清理步骤。
5. 「在副本中」有 6 种拼法，与 `Document/DungeonRunKinds.md:89-91`（只问 `IDungeonParticipationDomainService.Find`，不要拼 `runs.Find || IsInTower`）不一致：
   - P1 `DungeonAdmissionDomainService.cs:54`：participation＋幻影塔 `IsInTower`（不含魔塔；魔塔已由 participation 覆盖）＋镜像时 `runs.Find`；
   - P2 `IllusionTowerDomainService.cs:79`：participation＋`IsInTower`＋`ordinary.Find`＋本事务预留；
   - P4 `BossTowerDomainService.cs:85-86`：`IsInTower`＋`ordinary.Find`＋participation；
   - P5 `GuardianAltarDomainService.cs:52-53`：`runs.Find`＋participation；
   - Q4 `PartyProtocolCommands.cs:510`：只 `runs.Find`（漏两座塔；注释称不可达）；
   - P25 `GrowthCapsules.cs:19`：只 `runs.Find`＋站位。
   其余 P9、P19、P20、P22、Q8、Q11～Q14 只问 participation。
6. 决斗席：转职、组队（协议层）、街决斗邀请、决斗房自身查询；副本准入、守护祭坛、摆摊、专家商店、交易、攻坚招募、组队传送不查（决斗房只能在决斗频道建立 `PvpRoomDomainService.cs:112`）。组队一侧的决斗席判定在协议层且在组队写单元之外（`PartyProtocolCommands.cs:212,388`；`Document/PvpDuel.md:77-79` 记载此窗口）。
7. 攻坚招募成员（J）只在组队相关的协议 CMD 中判定（Q3、Q5、Q6、Q7）；副本准入、开店、交易、街决斗、转职、组队传送不查 `IsRecruitingMember`。招募自身不查副本、决斗席、交易、摆摊、专家商店（`AntonRaidDomainService.cs:171-177` 只查招募成员、攻坚城镇站位、名额与账号）。
8. 街决斗邀请查交易、决斗席、真实队伍（`StreetAssaultInvitationDomainService.cs:87-91`），不查摆摊、专家商店、攻坚招募、街决斗对局（对局由 `StreetAssaultBattleDomainService.cs:27` 另查）。反向：交易、组队邀请都不查街决斗邀请或对局。
9. 判定所在层不一致：副本占位拒绝在 Application（P19～P24）和 Protocol（Q8、Q11～Q14）两层都有；`PartyRunAdmission` 放在协议层，理由写在 `PartyProtocolCommands.cs:498-505`（队伍服务不能依赖 run）；组队的决斗席与攻坚招募判定也在协议层（Q1、Q3）。
10. 惰性与主动释放混用：同为「邀请」类，交易、街决斗邀请、光环传送靠每秒扫描（`TradeRegistration.cs:66`、`PartyRegistration.cs:70`、`GuildContentsSlice.cs:90`）；攻坚审批靠下一次 `Request` 惰性清（`AntonRaidDomainService.cs:104-106`）与 `Disconnected` 时 `InvalidateApprovals`（`AntonRaidDomainService.Rejoin.cs:16`）；决斗房邀请随房间写单元。交易在位置运行态中埋了三处失效钩子（`OnlineCharacterRuntimeDomainService.cs:28,53,89,108`），其他占用都没有这种钩子。
11. 拒绝码由判定方自行映射：同一「在副本中」，副本入场回 `AlreadyInDungeon`，踢人回 `NotStandingInTown`（`Stages.cs:413`），恢复疲劳回 4（`RecoverStaminaSlice.cs:153`），公会志愿回 0x22（`GameGuildVolunteerCommandHandler.cs:51`），装备解放回 `NotInTown`（`EquipmentEmancipateDomainService.cs:104`）。

---

## 3. 出站收口与会话句柄的落点

### 3.1 `GameplayOutbox.Complete` 流程（`App/Execution/Outbox/GameplayOutbox.cs`）

调用链：

- 每个作业第一次取 `GameplayOutboxes.Current` 时，`Create()` 新建一个 `GameplayOutbox`，并用 `GameplayJob.OnEnd` 挂上 `Flush`（`:52-59`）。
- 结束钩子在执行器上运行，此时作业仍在运行：`Abs/Execution/GameplayJob.cs:112-122`（`OnEnd` 的注释写明「在作业离开执行器、调用方看到结果之前」），调用点 `App/Execution/GameplayExecutor.cs:298-300`（`RunEndHooks`）。
- 因此 `Complete` 运行在**执行器线程、作业内**。

`Flush(outbox, end)`（`:66-106`）：

1. `outbox.Complete(end.Failed, end.Source)` 取得条目列表（`:68`）。
2. 没有 sender 时丢弃（`:71-76`）。
3. 对本 CMD 主动请求的 close 记录原因 `GameplayCloseCauses.Record`（`:80-84,108-111`）。
4. 调 `sender.Submit(entries)`（`:88`）。如果 sender 拒收：只发出各 close 请求；当作业本身成功且有 `Source` 时，再补关闭来源连接（`:91-105`）。

`Complete(bool failed, NetworkConnectionContext? source)`（`:267-295`）：

1. 防重入：`completed` 置真（`:269-271`），清掉有序组（`:272`）。
2. 如果还有未结束的单元：成功的作业记一条警告，然后 `Abandon`（`:273-278`）。
3. 按登记顺序遍历 `slots`（`:282-290`）：
   - 所属单元未提交的跳过（`:284-285`）。
   - 显式条目经 `Ordered` 补上组序号（`:286-287`，`Ordered` 在 `:297-309`）。
   - 组合条目取 `ComposedEntries`（`:288-289`）。
4. 作业失败且有来源连接时，在末尾追加 `OutboundEntry.Close(source)`（`:292-293`）。

`Slot` 结构（`:339-340`）：`(Unit, Entry, Composition, Group, WithoutCause)`。登记入口：

- `Register`（`:190-196`）：close 请求永不属于单元或有序组。
- `RequestCloseWithoutCause`（`:204-208`）。
- `ComposeAsync`（`:218-231`）：单元内的组合在提交时生成（`CommitAsync` `:248-255`）。

**现状事实**：`Complete` 里没有任何对目标会话或连接是否仍然有效的判定。条目只带 `NetworkConnectionContext`，不带会话身份或代次。连接失效的判定在 sender 一侧、执行器外完成：`Net/Outbound/OutboundSender.cs:139-144` 调 `transport.Resolve`，解析不到就记 `OutboundOutcome.Stale`；`Net/Outbound/OutboundTransport.cs:69-78` 按 `ConnectionId` 查注册表，并要求 `ReferenceEquals(entry.Context, expected)` 且 `Session.Online`。

### 3.2 `OutboundEntry` 与 `NetworkConnectionContext` 的创建点

- `OutboundEntry`（`Abs/Execution/GameplayOutbound.cs:39-117`）：私有构造，只有三个工厂。
  - `Batch(connection, messages, frames, delivery, order)`（`:71-91`）
  - `Close(connection, order)`（`:94-99`）
  - `InGroup`（`:102-110`）
  - 字段：`Connection`（`NetworkConnectionContext`）、`Messages`、`Frames`、`Delivery`、`Order`、`IsClose`。**无会话字段。**
  - 生产位置举例：`App/Execution/Outbox/OutboxAdapters.cs:62,98`（`OutboxNetworkMessageSender`）；`GameplayOutbox.cs:198,207,293`；`GameplayOutboxes.Flush` `:97,100`。
- `NetworkConnectionContext`（`Data/Networking/NetworkContexts.cs:15-19`）：`sealed record`，字段为 `(ConnectionId, EndpointKind, ListenerPort, RemoteAddress)`。它是值相等的记录类型；sender 判断是否陈旧时用的是**引用相等**（见 3.1）。
  - 生产代码中唯一 `new` 的地方：`Net/Runtime/TouchSocketConnectionRegistry.cs:23-24`，在 `Add(ITcpSession, NetworkEndpointKind)`（`:15-31`）里创建，并写入 `ConcurrentDictionary<NetworkConnectionId, ConnectionEntry>`（`:10,25`）。
  - 另有一个静态占位 `NetworkDispatchContext.Unknown`（`NetworkContexts.cs:23-24`）。
  - `Add` 的调用方：`Net/Runtime/NetworkPlugins.cs:27`（`OnTcpConnected`，在 `GameplayJob.RunDetachedAsync` 中），随后 `lifecycle.DispatchConnectedAsync(context)`（`:30`）。
  - 断开：`OnTcpClosed` 以 `CreateConnectionId` 重新算 id，`TryRemove` 后 `DispatchDisconnectedAsync`（`:42-59`）。
  - `NetworkConnectionId` 由 `$"{endpointKind}:{sessionClient.Id}"` 构成（`TouchSocketConnectionRegistry.cs:98-102`）。当前**没有整数槽位号**。TouchSocket 的 `Id` 是否会复用：**待查**。
  - 按 id 反查 context：`INetworkConnectionContexts.TryGet`（`Abs/Networking/INetworkServices.cs:58-61`；实现 `TouchSocketConnectionRegistry.cs:88`）。出站适配器按 `NetworkConnectionId` 登记时用它（`OutboxAdapters.cs:24,53`）。
- 与会话的绑定：
  - Game 连接建立后，`Proto/Game/OnlineUserConnectionObserver.cs:28-64` 的 `ConnectedAsync` 调 `onlineUsers.RegisterConnection(connection)`（`:37`，全仓唯一调用点）。非 Game 端点直接返回（`:32-35`）。
  - 选中会话 `SelectedSessionIdentity`（`Data/World/SelectedSessionModels.cs:8-16`）只保存 `ConnectionId` 与 `ConnectionGeneration`，不保存 context 实例。它在选角时创建：`Proto/Game/SelectCharacter/GameSelectCharacterCommand.cs:713-718`，代次取 `users.TryGetByConnection(...).Generation`（`:704-717`）。
  - 选角的收据接收方要用 context 时，从在线用户快照取回：`GameSelectCharacterCommand.cs:823`。

### 3.3 `OnlineStateRegistry`：连接 → 在线用户 → 选中会话（`App/Users/OnlineStateRegistry.cs`）

状态（一把锁 `sync`，`:33`）：

- `byId: Dictionary<OnlineUserId, OnlineUser>`（`:34`）
- `byConnection: Dictionary<NetworkConnectionId, OnlineUserId>`（`:35`）
- `selections: Dictionary<AccountId, Selection>`（`:36`，每个账号至多一个选中会话）
- `endpoints`（`:37`）

`OnlineUser`（`:479-512`）保存 context 实例 `Connection`、`AccountId`、`State`，以及 `Generation`（初值 1，`:490`）。`Selection`（`:459-477`）保存 `Session`、`Phase`（`Selected`／`InWorld`）、`Owner`（进入世界时的 `OnlineUserId`）、`Fenced`。

| 动作 | 位置 | 映射变化 | 代次变化 |
|---|---|---|---|
| 连接登记 | `RegisterConnection` `:60-76` | 新 `OnlineUser` 写入 `byId`、`byConnection`。同一 `ConnectionId` 已存在时返回原快照 | 新用户 = 1 |
| 认证 | `Authenticate` `:51-58`；事务参与者 `AuthenticationParticipant.CommitAsync` `:425-444` | 写入 `AccountId`，`State=Authenticated` | `Generation++`（`:507`） |
| 选角 | `Select` `:146-165` | `selections[accountId] = new Selection(session)`，返回被替换的旧会话 | 不变（会话记下当时的代次） |
| 进入世界 | `EnterWorld` `:167-185`；唯一调用 `GameSelectCharacterCommand.cs:814`（`PublishAsync`） | `Selection.Phase=InWorld`，`Owner=onlineUser.Id`（`:180`）。要求在线用户代次等于 `session.ConnectionGeneration`（`:175-179`） | `owner.Advance()`（`:183`）。会话保留选角时的代次（`SelectedSessionModels.cs:12-14` 注释） |
| 结束会话 | `ReleaseExact` `:199-213`；调用点为清理 `SelectCharacterLifecycleServices.cs:276`，以及 `GameSelectCharacterCommand.cs:698,731,767` | 删除 `selections[accountId]` | 若该会话在世界中、属于此连接，则 `owner.Advance()`（`:206-210`） |
| 断开 | `TryDisconnect` `:78-98`（要求代次相符）、`TryDisconnectConnection` `:100-110` → `Remove` `:331-338` | 删除 `byId`、`byConnection`、`endpoints`，**保留 selection**（之后读作 revoked，`:345-349`） | — |
| 判定在世界中 | `InWorld` `:284-290`；`IsInWorld` `:258-262` | 要求 Phase=InWorld、`Owner` 仍在 `byId`、连接 id 与端点为 Game、账号一致、`byConnection` 仍指向该 Owner | — |
| 精确匹配 | `FindExact` `:340-343` | 按 `AccountId` 取 selection，再做记录相等比较 `selection.Session == session`（包括 `ConnectionGeneration`） | — |

断线顺序（`Proto/Game/OnlineUserConnectionObserver.cs:66-101`）：

1. 先按连接找选中会话并执行清理（`:89-91`）。
2. 再用观测到的在线用户 id 与代次，决定是否 `TryDisconnectConnection`（`:92-100`）。
3. 在线用户已被协议拒绝移除、但选中会话仍在的「孤儿」，单独清理（`:76-86`）。

### 3.4 执行器外循环提交内部 CMD 的现有样板

| 样板 | 位置 | 形态 | 唤醒方式 | 入执行器的方式 | 停机排空 |
|---|---|---|---|---|---|
| `TypedGameplayTimerSource`（抽象基类） | `App/Execution/TypedGameplayTimerSource.cs:10-76` | `BackgroundService`＋`IGameplayProducerDrain`。`RunAsync` 管理已接受的轮次与合并（`:20-54`）；`SerializeRounds` 串行（`:17,35`） | 子类自定（`PeriodicTimer`／信号） | `SubmitAsync` → `commands.SendInternalAsync(..., InternalCommandCancellation.BodyOnly)`（`:55-56`）；`ItemAsync` 单项失败只记日志、继续下一项（`:57-62`） | `DrainAsync`（`:69-75`）；注册 `AddTypedGameplayTimer<T>` 同时登记 hosted 与 drain（`:78-87`） |
| 「捕获 → 逐项 CMD」样板 | `Proto/Game/StateSynchronization/SelectedSessionRefreshSources.cs:24-79` | 每轮先提交捕获 CMD 取得会话列表，再逐会话提交项目 CMD（`:47-71`） | `PeriodicTimer(1 分钟)`（`:73-78`） | 同上 | 同上（`:81-89`） |
| 回城计时 | `Proto/Game/CharacterDeath/DungeonPartyWipeService.cs:15-48` | 捕获 `MaintainDungeonReturnsCommand` → 每 run 一个 CMD → 每接收者一个投影 CMD（`:20-42`） | `PeriodicTimer(250ms)`（`:43-47`） | 同上 | 同上 |
| 带唤醒信号的截止调度 | `App/World/DungeonDeadlineScheduler.cs:45-175` | 多 lane；`Channel<bool>` 容量 1、`DropWrite`（`:60-61`）；`Wake(kind)` 写 `woken` 集合并发信号（`:79-83`） | 信号或最早截止时间（`:127-159`） | lane 的 `RunAsync(new DungeonDeadlineRound(...))`（`:115`），例如安图恩 `Proto/Game/AntonRaid/AntonRaidDeadlines.cs:225-240` | 继承基类 |
| 决斗截止调度 | `App/Pvp/PvpDeadlineScheduler.cs:50-201`（信号 `:64`） | 同上 | 同上；`PvpDepartureProjectionQueue.DepartedAsync` 入队后 `wake.Wake()`（`Proto/Game/PvpBattle/PvpBattleProjection.cs:196-202`） | 先捕获离场队列 `CapturePvpDeparturesCommand`，再逐条 `ProjectPvpDepartureCommand`（`PvpBattleDeadlines.cs:150,159`） | 继承基类 |
| 塔回城扫描 | `Proto/Game/TowerReturnSweepSources.cs:14-97` | 独立 `BackgroundService`＋`IGameplayProducerDrain`（不继承 `TypedGameplayTimerSource`）；每轮先处理离场队列，再处理到期回城（`:47-56`） | 定时 | `RunItemAsync`（`:58`） | 手工注册 hosted 与 drain：`Proto/ProtocolModule.cs:461-462,467-470,475` |
| 事件订阅组生产者循环 | `App/DomainEvents/DomainEventDispatcher.cs:145-208` | 每个订阅组一个循环 `RunGroupAsync`（`:148-189`），读 SQLite 到期投递，每条提交一个 `ConsumeDomainEventCommand` 并等待（`:52-102`）；`GameplayJob.AssertNotOnExecutor`（`:57`） | `DomainEventWakeups`：每组一个 `Channel<byte>` 容量 1、`DropWrite`（`:14-24`）；或到期／恢复间隔（`:163-166,191-208`） | `commands.SendInternalAsync`（`:78-80`） | `DomainEventHostedService`（`:213-216`）不是 `IGameplayProducerDrain`；注册在 `App/DomainEvents/DomainEventDispatchingExtensions.cs:34` |
| 计划任务 | `App/Scheduling/ScheduledTaskHostedService.cs:12-191` | `BackgroundService`；`PriorityQueue` 到期队列，完成通道 `Channel<Job>`（`:24-27`） | 最早到期时间，最长 1 分钟复查（`:177-190`） | `SendInternalAsync(new ScheduledGameplayTaskCommand(...))`（`:141-144`），带重试（`:133-168`） | 不是 drain；注册 `App/Scheduling/ScheduledTaskExtensions.cs:21` |

现有的「内存信箱 + 执行器外消费」实例（最接近 D12 设想的形态）：

- `PvpDepartureProjectionQueue`：`ConcurrentQueue`，加上唤醒，再由「捕获 CMD → 逐条认领 CMD」消费（见上表）。
- `TowerDepartureProjectionQueue<T>`（`Proto/Game/TowerDepartureProjectionQueue.cs:14-50`）：`ConcurrentQueue`，由塔回城扫描以 `SnapshotPending` → `TryClaim` 消费。它没有唤醒信号，靠扫描周期。

### 3.5 新增单例／分离点的登记要求（三个架构测试）

**`tests/Dfo.Server.Application.Tests/Execution/DetachmentSiteTests.cs`**

- `GameplayJob.RunDetached*` 只允许出现在 `Abs/Execution/GameplayJob.cs`（定义）和 `Net/Runtime/NetworkPlugins.cs`（`:14-19`）。
- `ExecutionContext.SuppressFlow` 只允许出现在三处（`:21-27`）：`App/Execution/GameplayExecutor.cs`、`Proto/Game/CardReward/DungeonCardPresentationCoordinator.cs`、`Net/Outbound/OutboundSender.cs`。
- 新增站点时，要同时修改此表和 `verification/entry-reconciliation.md`（`:8-10`）。该文件实际路径为仓库根下的 `.rks-agent/tasks/serial-gameplay-executor/verification/entry-reconciliation.md`，已纳入 git。
- 列表中的站点如果不再分离，会被判为过期豁免（`:51-53`）。
- 以 `BackgroundService` 形式写执行器外循环（如 `TypedGameplayTimerSource`）不需要用到这两个 API，不会触发本测试。

**`tests/Dfo.Server.Application.Tests/Execution/GameplayStateCensusTests.cs`**

- 范围：`ApplicationModule` 与 `ProtocolModule` 注册的全部单例（`ProductionSingletons` `:232-239`），加上两个程序集中的静态可变状态。只要持有进程内可变状态，就必须满足以下三者之一（`:13-19,178-191`）：
  - 是写入口（列在 `GameplayWriteEntryTableTests.Types` 中）；
  - 列在 `Exemptions`（`:86-`）中，并写明附录 B 行与理由，例如生产者用的 `ProducerRow = "生产者的入队侧"`（`:69`），已有 `DungeonDeadlineScheduler`、`PvpDeadlineScheduler`、`DomainEventWakeups`、塔回城扫描等（`:89-116`）；
  - 列在 `StatelessEntries`（`:149-`）中。
- 识别规则（`:20-42`）：
  - 计入：非只读实例字段；只读的可变集合、数组、`AsyncLocal`／`ThreadLocal`；同程序集内的状态类；写入口公开返回的句柄；静态可变字段。
  - 识别边界：`Channel`、`SemaphoreSlim` 等 BCL 类型以及其他程序集中的状态不在识别范围内（`:37-41`），但会话代次数组、去重集合这类集合字段会被识别。
- 列表中的行如果已不再持有状态，同样判为违规（过期行）。

**`tests/Dfo.Server.Application.Tests/Execution/GameplayWriteEntryTableTests.cs`**

- `Types`（`:74-136`）列出全部写入口类型，例如 `OnlineStateRegistry` `:76`、`DungeonParticipationDomainService` `:99`、`DungeonRunDeliveryRegistry` `:129`，以及三个离场队列 `:134-136`。
- `Table`（`:141-`）对每个公开、内部、显式接口成员标注 W／R／Exempt。测试读取 IL，要求恰好是 W 成员以自身名字调用 `GameplayWriteAssertion.Writing`（`:737-745`）。成员未分类、W 缺断言、R 带断言、行过期或名字写错，都会被拒绝（`:747-805`）。
  - 现有行举例：`OnlineStateRegistry.*` `:145-170`；`DungeonParticipationDomainService.*` `:427-430`；`DungeonRunDeliveryRegistry.*` `:673-677`；`TowerDepartureProjectionQueue.*` `:709-715`；`PvpDepartureProjectionQueue.*` `:716-719`。
- 事务开启点：
  - `new DomainTransaction(` 只允许出现在 `TransactionSites`（`:808-816`）。
  - 经作用域 `transactions.Begin(` 开事务只允许出现在 `ScopeBeginSites`（`:845-853`），其中 `SelectCharacterLifecycleServices.cs` 的 `SettleStepAsync` 是登记项：「断线清理不是命令，每步独立提交」。
  - 新的协调者如果要自开事务，必须在这里登记。
- 推论（由上述规则得出）：D12 设想的执行器外消费循环如果是新单例且持有集合，必须进入 census 豁免（`ProducerRow`）或写入口表；收口阶段写入信箱的方法必须带 `GameplayWriteAssertion` 并登记为 W；如果新增 `IGameplayProducerDrain`，要按 `AddTypedGameplayTimer` 或手工方式注册。

---

## 4. 现有测试覆盖

以下测试路径相对 `Server/tests`。括号内是 `[Fact]`／`[Theory]` 的个数。

### 4.1 副本离场

| 测试文件 | 覆盖面 |
|---|---|
| `Dfo.Server.Application.Tests/World/DungeonDepartureProtocolCharacterizationTests.cs`（8） | Issue #202 协议特征化：覆盖放弃（L2）、断线（L10，双人与单人）、离队（L3，无回城）、踢人被拒、转队长、EPLP（L1，同伴决定先于队长 ACK）、回村（L7）。断言线上帧与 `AssertEachMemberDeparted`／`AssertEndedForBoth` |
| `Dfo.Server.Application.Tests/World/DungeonRunDomainServiceTests.Departures.cs`（8） | 域层各种离场对 run 的影响：通关后离开不加虚弱、转队长、单人离场结束整 run、通关回城（L4）、全灭回城（L4）、入场中止（L6，无生命周期记录）、新 run 替换旧 run（L5，无生命周期记录） |
| `Dfo.Server.Application.Tests/World/DungeonExitLifecycleTests.cs`（5） | EPLP／放弃在同一单元内结束、编码失败时 run 仍已结束、祭坛退出回滚重试、魔塔／幻影塔结果选择 |
| `Dfo.Server.Application.Tests/Execution/DungeonReturnFailureIsolationTests.cs`（2） | 回城计时（L4）：单个成员失败不阻塞其他成员和其他 run；run 结束后的取消不跳过已提交成员 |
| `Dfo.Server.Protocol.Tests/Game/DungeonEntry/DungeonRunDeliveryRegistryTests.cs`（3） | 登记表冻结代次、最后一人离开时删除 run、重复代次被拒、sink 只删指定参与者 |
| `Dfo.Server.Protocol.Tests/Game/DungeonClear/LeaveDungeonTests.cs`（22） | EPLP（CMD 0x0048）离开已完成副本及其后续帧 |
| `Dfo.Server.Protocol.Tests/Game/GiantDragonBuffProjectionTests.cs`（2） | 巨龙卡结算时的 Buff 移除与添加顺序、编码。**无离场 `ClearAsync` 的专门测试**（`grep` 未在测试中找到 `DungeonBuffProjection.ClearAsync`） |
| `Dfo.Server.Application.Tests/World/TowerDepartureProjectionIsolationTests.cs`（2）、`TowerDepartureSourceCharacterizationTests.cs`（1）、`TowerReturnRoundTests.cs`、`TowerReturnClockOrderTests.cs` | 塔离场队列投影：编码失败隔离、后续批次不受影响、扫描轮次顺序 |
| `Dfo.Server.Application.Tests/Pvp/PvpBattleDomainTests.cs`（35） | 含 `IPvpRoomDepartureSink` 的提交后交付、失败 sink 隔离（`:925-990` 的 `FailingSink`／`RecordingSink`） |
| `Dfo.Server.Application.Tests/Sessions/SessionGenerationOwnershipTests.cs`（11） | 会话清理按代次精确执行，不移除替换会话的状态；单步失败后继续；失败时保留已解析的通知；用 `RecordingDepartureSink`（`:525-530`）观察 L10 |
| `Dfo.Server.Application.Tests/Game/SelectCharacterReturnTests.cs`（3） | 回选释放状态、陈旧回选不释放新会话；`RecordingDungeonDeparture`（`:173-178`） |
| `Dfo.Server.Application.Tests/Commands/CommandSelectedSessionCleanupTests.cs`（9） | 清理调用的权限与单元约束；`A_departure_reaches_the_members_of_both_tower_runs` |
| `Dfo.Server.Application.Tests/Sessions/SelectedSessionPartyCleanupTests.cs`（11）、`Dfo.Server.Protocol.Tests/Game/CleanupNotificationDeliveryTests.cs`（13） | 清理计划中的组队、好友、对话通知，以及交付顺序（拥有者 → 城镇 → 队伍 → 对话 → 好友） |
| `Dfo.Server.Application.Tests/World/GuardianAltarProtocolFlowTests.cs`、`Dfo.Server.Protocol.Tests/Game/GuardianAltarProtocolTests.cs`（8） | 守护祭坛流程（L9 所在）；未单独断言登记表或 Buff |
| 安图恩（L8） | `Dfo.Server.Application.Tests/Raids/` 下有招募、奖励结算测试；**未找到**直接断言 `DepartAntonRaidMemberCommand`／`ParticipantDeparted` 的测试（`grep` 测试目录无命中） |

### 4.2 占用与准入

| 测试文件 | 覆盖面 |
|---|---|
| `Dfo.Server.Application.Tests/World/DungeonParticipationDomainServiceTests.cs`（2） | 预备认领排除并发事务；中止释放预留 |
| `Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonLocatorTests.cs`（15） | 定位以占用登记为准；塔座位的代次校验；队伍定位优先级 |
| `Dfo.Server.Protocol.Tests/Game/Dungeons/DerivedDungeonParticipationTests.cs`（2） | 测试夹具由塔替身派生占用 |
| `Dfo.Server.Application.Tests/Execution/GameplayWriteAssertionTests.cs` | `:194` run 入场服务、`:265` 占用服务的执行器外写入被拒 |
| `Dfo.Server.Application.Tests/Pvp/PvpRoomDomainServiceTests.cs` | `:109` 满员、已入座、在队伍中时拒绝入房；`:153` 建房拒绝；`:419` 已入座状态供组队邀请检查；`:514` 邀请拒绝 |
| `Dfo.Server.Protocol.Tests/Game/PvpRoom/PvpRoomInviteTests.cs` | `:83` 已入座者发出或收到组队邀请被拒；`:138` 接受组队邀请时任一方已入座被拒 |
| `Dfo.Server.Networking.Tests/Integration/PvpDuelWireTests.cs:1438` | 线上：入座角色拒绝组队 |
| `Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonOwnerRoutingCharacterizationTests.Party.cs` | `:42` 转队长给塔内成员；`:79` 踢塔内成员在任何塔逻辑之前被拒 |
| `Dfo.Server.Application.Tests/Inventory/EquipmentEmancipateDomainTests.cs:68` | 副本占位拒绝装备解放，离场后允许 |
| `Dfo.Server.Application.Tests/Inventory/TeleportConsumableTests.cs:205` | 副本状态拒绝传送道具 |
| `Dfo.Server.Application.Tests/Characters/CharacterItemUseTests.cs:146` | 副本专用道具在城镇被拒 |
| `Dfo.Server.Application.Tests/Marriage/MarriageCapsuleTests.cs:121` | 情侣副本准入 |
| 其他按功能分布的准入测试文件 | `Characters/CareerChangeIntegrationTests.cs`、`Inventory/ExpertStoreProtocolFlowTests.cs`、`PrivateStore/PrivateStoreVisitTests.cs`、`Raids/AntonRaidRecruitmentTests.cs`、`Marriage/MarriageHousingTests.cs`、`Dfo.Server.Networking.Tests/Integration/PlayerTradeWireTests.cs`、`Dfo.Server.Protocol.Tests/Game/Party/PartyCommandHandlerTests*.cs`（均在 `Dfo.Server.Application.Tests/` 下，另注明者除外）。本次只按文件名与方法名定位，没有逐条核对它们覆盖了哪些占用组合 |
| 跨判定方的对称性 | **未找到**把多个判定方对同一占用的口径放在一起比较的测试 |

### 4.3 出站收口与会话代次

| 测试文件 | 覆盖面 |
|---|---|
| `Dfo.Server.Application.Tests/Execution/Outbox/GameplayOutboxTests.cs`（14） | `Complete`：只冲刷已提交的单元；失败的 CMD 按序冲刷后关闭来源；正常结束不关闭；组合失败只影响本接收者；未结束或结果不确定的单元条目被丢弃；单元内的 close 不随回滚消失；单元顺序；一个作业只冲刷一次；sender 拒收时的 close 兜底 |
| `Dfo.Server.Application.Tests/Execution/Outbox/OutboxWorkUnitTests.cs`（4） | 两个写事务只冲刷提交的那个；组合看到提交时的状态；只读事务内的登记视同单元外 |
| `Dfo.Server.Networking.Tests/Outbound/OutboundSenderTests.cs`（22） | `An_entry_for_a_replaced_connection_is_dropped_and_never_reaches_the_new_one`（陈旧判定）、单连接顺序、close 排在之前的帧之后、有序组、超时与超限关闭 |
| `Dfo.Server.Networking.Tests/Outbound/OutboxRegistrationTests.cs`（10） | 精确关闭已被替换的 context 时不登记；按 id 关闭；连接已注销时丢弃且作业成功；执行器外调用报程序错误 |
| `Dfo.Server.Host.Tests/DeferredOutboxCompositionArchitectureTests.cs`（3） | 延迟组合的架构约束 |
| `Dfo.Server.Application.Tests/OnlineUsers/OnlineUserServiceTests.cs`（18） | 登录推进代次、`TryDisconnect` 拒绝陈旧代次、精确清除拒绝陈旧选中代次、断线在清理推进代次之后移除连接 |
| `Dfo.Server.Application.Tests/OnlineUsers/SerialDisconnectTests.cs`（2） | 旧连接的断线 CMD 排在替换它的 CMD 之后 |
| `Dfo.Server.Application.Tests/Execution/DetachmentSiteTests.cs`、`GameplayStateCensusTests.cs`、`GameplayWriteEntryTableTests.cs` | 见 3.5 |
| 收口阶段的代次过滤与失效会话信箱 | **不存在**（当前 `Complete` 无此逻辑，见 3.1） |
