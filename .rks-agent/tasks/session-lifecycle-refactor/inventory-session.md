# 选中会话生命周期现状清单（HEAD e147abefe）

只陈述现状事实，供 D9～D12（`Document/ArchitectureBaseline.md:135-138`）与偏离报告 D-02 的重构规划使用。
标「未核实」处未逐行追到底。

## 0. 缩写

| 缩写 | 路径 |
|---|---|
| GSC | `Server/src/Dfo.Server.Protocol/Game/SelectCharacter/GameSelectCharacterCommand.cs` |
| GRS | `Server/src/Dfo.Server.Protocol/Game/ReturnToSelection/GameReturnToSelectionCommand.cs` |
| LCS | `Server/src/Dfo.Server.Application/Sessions/SelectCharacterLifecycleServices.cs` |
| PREP | `Server/src/Dfo.Server.Application/Characters/SelectCharacterPreparationService.cs` |
| CSC | `Server/src/Dfo.Server.Application/Commands/CommandSelectedSessionCleanup.cs` |
| OBS | `Server/src/Dfo.Server.Protocol/Game/OnlineUserConnectionObserver.cs` |
| CNS | `Server/src/Dfo.Server.Protocol/Game/StateSynchronization/CleanupNotificationStages.cs` |
| SEM | `Server/src/Dfo.Server.Data/World/SessionEntryModels.cs` |
| `src/` | `Server/src/` |
| `tests/` | `Server/tests/` |

术语说明：
- 「工作单元」指 `ICommandWorkUnits.WriteAsync`／`WriteResultAsync`／`ReadOnlyAsync`，每次调用独立开一个事务，返回前提交。
- 「保护参与者」指 `CommandWorkUnitDeclaration.Participants`。单元提交后，它们记入 `request.CommittedParticipants`；之后 CMD 若失败，`CommandWorkUnits.FailAsync` 会对它们执行 `SelectedSessionSafety.BlockAsync`，即隔离会话并关闭精确连接（`src/Dfo.Server.Application/Transactions/CommandWorkUnits.cs:356,436-451`；`src/Dfo.Server.Application/Commands/SelectedSessionSafety.cs:56-69`；`src/Dfo.Server.Application/Commands/CommandBus.cs:130-131`）。
- 「EnsureCurrent」指 GSC:658-664，实现为 `selectedSessions.IsSelected(session)`，否则抛异常。
- 「帧」：选角 CMD 内的所有登记都在作业发件箱里，作业结束后才由发送端交付。本表的「提交前／后」是相对于**登记它的那个工作单元**而言。

---

## 1. 选角进入（GameSelectCharacterCommand）

### 1.1 入口链

`SelectCharacterHandler.HandleMessageAsync` 调 `commands.SendAsync(new GameSelectCharacterCommand(...))`
（`src/Dfo.Server.Protocol/Game/SelectCharacter/SelectCharacterHandler.cs:56-60`）。
注册时带 `CommandSelectedSessionCleanupCapability.SelectedSessionLifecycle`
（`src/Dfo.Server.Protocol/Game/SelectCharacter/SelectCharacterRegistration.cs:21-23`），
这是 CMD 内调用 `ICommandSelectedSessionCleanup` 的权限来源（`src/Dfo.Server.Application/Commands/CommandRequestContext.cs:89-95`）。
处理器是 `GameSelectCharacterCommandHandler.HandleAsync`（GSC:174-336）。

`SelectCharacterDeliveryOptions.SendsFramesAfterTheCompletionMarker` 在生产环境为 true
（注册见 `SelectCharacterRegistration.cs:18`，类型定义见 `SelectCharacterHandler.cs:43-54`）。
下文标「〔尾帧〕」的帧只在该开关为 true 时登记；无论开关如何，领域动作都会执行。

### 1.2 逐步执行表

列含义：模式＝W 写单元／R 只读单元／无单元；参与者＝保护参与者；EC＝该步之后是否有 EnsureCurrent。

| # | 步骤／单元名 | 位置 | 模式 | 参与者 | 领域服务（注入参数） | 内存状态读写 | 登记的帧 | EC | 失败处理 | 可重复执行（重登重跑） |
|---|---|---|---|---|---|---|---|---|---|---|
| 0a | 认证与频道解析 | GSC:179-188 | 无单元 | — | `users.TryGetByConnection`；`channels.ResolveAsync` | 读在线用户 | 无 | — | 未认证时抛异常，此时 session 为 null，不补偿也不关闭 | 是（只读） |
| 0b | 代表切换消费 | GSC:191-192 | 无单元 | — | `representativeSwitch.Consume`；`selectedSessions.Find` | **写** `ConditionalWeakTable` 并移除条目（见 §5.5）；在任何单元之前执行，后续失败也不回退 | 无 | — | — | 消费后条目即不存在；重跑时得到 `refreshRoster=true` |
| 1 | `PrepareSelectedCharacterSession` | GSC:667-774 | W | `[]` | `users`（代次校验 676-678、704-711）；`preparation.PreflightAsync`（679，读名册并检查频道准入，可能抛 `ChannelAdmissionRefusedException`，PREP:81-102）；`cleanup.CleanupAsync`（692：同连接旧会话，includeOwner=true，传 unit；727：跨连接旧会话，includeOwner=false，传 unit）；`selectedSessions.Find/ReleaseExact/Select` | `SelectedSessionIdentity.ToWireUserId` 校验（685）；目录 **Select(session)**（738），返回值非空即抛异常；`ReleaseExact(previous)`（698、731）；清理本身的内存写见 §3.3 | 单元内不登记帧，只收集 `cleanupNotifications` 和 `pendingCloses` | 否（改用代次校验） | 同连接旧会话清理失败：`ReleaseExact(previous)` 后抛 `SelectCharacterPhaseFailure`，关闭本连接（694-701）。Select 之后失败：对新会话做 `cleanup(includeOwner=true, unit)` 并 `ReleaseExact(session)`，关闭本连接及被顶替连接（746-773）。**单元回滚时，清理中的持久步骤随之回滚，内存步骤不回滚**（清理以 unit 加入外层事务，见 §3.4）。若 action 已返回但提交失败，HandleAsync 的 `session` 仍为 null，通用 catch 不补偿也不关闭（199-201、294）；执行器层是否另行关闭**未核实** | 旧会话总会被精确清理一次；新会话每次 `Create` 都是新代次 |
| 2 | 投递旧会话清理通知 | GSC:203-206 | 无单元 | — | `CleanupNotificationStages.DeliverAsync`（GSC:859-860，参数 outbox, projections, projectionState, parties, ordering, raidSquads） | — | 旧会话的 owner 帧（Required，仅 includeOwner=true 时有）以及给**他人**的离场帧，都在步骤 1 **提交后**登记 | 否 | 异常进入通用 catch，对新会话补偿并关闭本连接（274-319） | 计划是一次性值 |
| 3 | `CleanupExpiredCharacterItems` | GSC:775-780，调用于 211 | W | `[]` | `expiredItems.CleanupAsync`（`src/Dfo.Server.Application/Inventory/ExpiredCharacterItemCleanupDomainService.cs:15-43`） | — | 无 | 否 | `Owned=false` 时置 `expiredItemCleanupRejected` 并抛异常（224-229）。action 自身抛出且为唯一失败时同样处理（214-222）。通用 catch 向本连接登记 `EntryAdmissionRejected(0x02)` 加提示（277-293），然后补偿并关闭 | 是：只删除当前已过期的行 |
| 4 | `EnsureDailyContractPuppets` | GSC:781-787 | W | `[]` | `puppets.EnsureDailyAsync`（`src/Dfo.Server.Application/Accounts/QuestHelperPuppetDomainService.cs:30-125`） | 单元内检查 `IsSelected`（784），否则抛异常 | 无 | 单元内检查 | 补偿并关闭 | 是：按日期周期对账，依据配额 `LastConsumedAt`（:52、:109）和邮件 `DeliveryKey` 周期（:64-71） |
| 5 | `InitializeHousing` | GSC:788-799 | W | `[]` | `housingEntry.InitializeAsync`（`src/Dfo.Server.Application/Marriage/MarriageDomainService.Housing.cs:14-19`） | 单元内检查 `IsSelected`，不满足时返回 false（796） | 无 | 单元内检查 | 补偿并关闭 | 是：`marriage_daily_points` 使用 `INSERT OR IGNORE (char, period)`（`src/Dfo.Server.Persistence/Marriage/SqliteMarriageRelationDomainStore.cs:30`） |
| 6 | `PrepareSelectedCharacterState` | GSC:800-807 | W | `[]` | `preparation.PrepareAsync`（内部调用见 §1.4）；`preparation.PlaceAtSpawnAsync`（PREP:52-79，频道保留位置时持久化出生点）；`inventoryEntry.PrepareLeaseAsync`（`src/Dfo.Server.Application/Inventory/SelectCharacterEntryInventoryDomainService.cs:27-36`） | **容器绑定**：`containers.Clear` 加 `Register`（同文件 :52-100），属于内存写，不随事务回滚 | 无 | 否 | 补偿并关闭 | 基本是状态收敛型：位置覆盖写，容器从零重绑。准备服务内部各写入是否幂等，**未逐项核实** |
| 7 | `ReadSelectedCharacterRelations` | GSC:919-932，调用于 343 | R | `[]` | `FriendListRefresh.BuildAsync(relations, identities, selectedSessions, channels, clock)` | 读目录 | 无 | 否 | 补偿并关闭 | 是 |
| 8 | `ReadSelectedCharacterPvpRecord` | GSC:890-898，调用于 344 | R | `[]` | `pvpRecords.ViewAsync`；`pvpTotalMatchTeams.ReadAsync` | — | 无 | 否 | 同上 | 是 |
| 9 | 组帧与预校验 | GSC:345-349 | 无单元 | — | `stateMessages.CreateValidated`；`WithPvpRecord`（904-914）；`BuildPrePublicationMessages` 只做校验（346，602-635）；`TrailingEquipmentLockSnapshotMessage` 预编码 | — | 无 | — | 编码失败时补偿并关闭 | 是 |
| 10 | 进入批帧 | GSC:351-356 | 无单元 | — | `SendClassifiedAsync`（644-656） | — | **自己**：进入批（含 0x007C 完成标记），逐条登记 | 每条之前都检查，结束后 358 再检查 | 补偿并关闭 | — |
| 11 | `ApplySelectedCharacterDailyRefill` | GSC:808-810，调用于 365 | W | `[]` | `inventoryEntry.ApplyDailyRefillAsync`（同上文件 :102-138），内部调用 `IDailyRefillDomainService` 和 `growth.SettleDaysAsync` | — | 〔尾帧〕**自己**：背包增量（368-376），单元提交后登记 | 366、378 | 补偿并关闭 | 是：按周期持久领取（`src/Dfo.Server.Application/Inventory/DailyRefillDomainService.cs:52-91`，`counters.ClaimAsync`） |
| 12 | 发布前补充帧 | GSC:379-393 | 无单元 | — | `BuildPrePublicationMessages`（可见性、克隆称号、名册〔仅 refreshRoster 时〕、荣誉；满足条件时附带角色状态） | — | 〔尾帧〕**自己** | 394 | 补偿并关闭 | — |
| **13** | **发布 EnterWorld** | GSC:396，实现在 811-818 | **无单元** | — | `selectedSessions.EnterWorld(session)`（814）；`sessionEntry.Publish(session, prepared)`（815，即 LCS:589-601：`creatures.Enter`、`runtime.Begin`，加入城镇区域、记录位置与 HP）；`sessionEntry.PlanTownPublicationAsync`（816，LCS:501-543，对同区其他人调用 `currentViews.TryLoadAsync`，不在单元内）；`sessionEntry.PlanPvpAsync`（817，LCS:545-569） | 目录 Phase 改为 InWorld；生物运行态；在线运行态与城镇区域成员（全部为内存写） | 无（只生成计划） | 397 | 补偿并关闭。补偿会走清理，向同区他人发离场（见测试 §7） | 未单独核实 Publish 对同一会话重复调用的行为；重登时代次已是新的 |
| 14 | `RecoverDarkElfRuinsRewards` | GSC:398-399 | W | `[TicketRecipient]`（819-825：精确会话、当前连接、帧元数据） | `ruins.RecoverRewardsAsync`（`src/Dfo.Server.Application/World/DarkElfRuinsDomainService.cs:148-154`，内部检查 `IsInWorld`） | — | 无 | 400 | 补偿并关闭。单元已提交后 CMD 失败的，参与者被 `BlockAsync` 隔离并关闭 | 是：按奖励逐条 `ClaimRewardAsync`，已领取的跳过（同文件 :156-161） |
| 15 | 遗迹选择快照 | GSC:401-411 | 无单元 | — | `ruins.SelectionAsync`（:31-38，在单元外读存储） | — | 〔尾帧〕**自己** | 407 | 补偿并关闭 | 是 |
| 16 | 在线补票 ×3 | GSC:414-416 | W，每项一个单元，单元名取自注册 | `[TicketRecipient]` | `refill.Service.RefillOnlineTicketAsync`，顺序为 Tau(0)→Southern(1)→BossTower(2)（`src/Dfo.Server.Application/World/DungeonContentsRegistration.cs:49,57,61`） | — | 无 | 417（三项全部结束后检查一次） | 同 14 | 是：注释 412-413 写明「同一持久领取」；例如 `TauKingdomDomainService.cs:46-53` 用 `ApplyIndependentRefillAsync` |
| 17 | 热键档案激活 | GSC:418-427、826-838 | 无单元 | — | `users.TryGetByConnection`；`clientSettings.ActivateHotkeyProfile` | `request.DemandCurrent`；`StandingOf(session)` 的 `Fenced` 必须为 false；**内存写**，按连接作键 | 无（热键帧在进入批内） | 否 | 抛异常后补偿并关闭 | 覆盖写 |
| 18 | 城镇发布 | GSC:428-432、861-872 | 无单元 | — | `PartyTownProjection.PartyTownRefreshObservedPartiesAsync(townAreas, projections, projectionState, parties, …)`；`PartyExactNotificationDelivery.PublishWithRetryAsync` | 每段之前检查 `IsInWorld`，不满足就返回（863、865、867） | 〔尾帧〕**自己**：新人城镇帧（864）、观察队伍刷新（866）；**他人**：`TownParticipantPublished` 发给计划受众（868-869），再刷新这些人观察的队伍（870-871）。发生在发布之后，不在单元内 | 433 | 补偿并关闭 | — |
| 19 | 安图恩到达投影 | GSC:434-439 | 无单元 | — | `projections.ProjectAsync`（`AntonRaidTownArrived` 仅 Raid 频道；`AntonRaidSessionArrived`） | — | 〔尾帧〕**自己** | 440 | 同上 | — |
| 20 | 好友与最近队友上线通知 | GSC:441、937-952 | R `ReadFriendObservers`、R `ReadRecentPartnerObservers` | `[]` | `relations`、`selectedSessions` | 投影前检查 `IsInWorld` | **他人**：`FriendCameOnline`、`RecentPartnerPresenceChanged` | 442 | 同上 | — |
| 21 | 公会上线通知 | GSC:443-445、956-980 | R `ReadGuildPresenceObservers` | `[]` | `guilds.ReadRosterEntriesAsync`；读取失败只记日志，返回空 | 检查 `IsInWorld` | **他人**：`GuildMemberPresenceChanged` | 445 | 读取失败时忽略 | — |
| 22 | 决斗大厅 | GSC:446-475 | 无单元 | — | `MarkPvpReadyAsync`（839-844：`sessionEntry.PlanPvpPublication` 加 `MarkPvpReady`，即 LCS:603-608 的 `pvp.MarkReady`）；`totalMatchCandidates.ProjectLobbyAsync`；`dailyMissions.ProjectAsync` | **内存写**：决斗大厅就绪集 | 〔尾帧〕**自己**：`PvpLobbySnapshot`、候选、每日任务；**他人**：`PvpParticipantPublished`（470-473） | 452、454、458、463 | 补偿并关闭（清理含 `pvp.ClearReadyExact`） | — |
| 23 | 尾部装备锁快照 | GSC:477-486 | 无单元 | — | — | — | 〔尾帧〕**自己** | 488 | 同上 | — |
| 24 | `SynchronizeSelectedCharacterQuests` | GSC:845-848，调用于 490 | W | `[]` | `questEntry.SynchronizeAsync`（`src/Dfo.Server.Application/Characters/SelectCharacterPostEntryServices.cs:13-70`） | — | 〔尾帧〕**自己**：任务进度（496-500），单元提交后登记 | 491、502 | 同上 | 是：用 `RecordProgressAsync` 比较并写入（:42），重跑时没有差异 |
| 25 | `ReviveSelectedCharacterPet` | GSC:849-852，调用于 504 | W | `[]` | `petEntry.ReviveAsync`（同文件 :77-117） | — | 〔尾帧〕**自己**：宠物复活（509-514） | 505、516 | 同上 | 是：`Stomach > 0` 时直接返回（:94），之后 `ReviveIfEmptyAsync`（:97） |
| 26 | 虚弱、增值服务、物品使用 | GSC:517-528、873-888 | 物品使用为 R `ReadItemUsageSnapshot` | `[]` | `weaknessState.For`；`itemUsage`（`ItemUsageSnapshotReader`） | 检查 `IsInWorld` | 〔尾帧〕**自己** | 519、525、528 | 同上 | — |
| 27 | 次数配额 ×8 | GSC:529-555 | 无单元 | — | `projections.ProjectAsync(UsageQuotaViewChanged)`（953-954） | — | 〔尾帧〕**自己** | 每项之后都有，**唯独 DespairTower（539）与 AltarDungeon（541）之间没有** | 同上 | — |
| 28 | SAO 楼层、彩票实验 | GSC:557-569 | 无单元 | — | `sao.ReadStatusAsync`（在单元外读）；`lotteryCounterExperiment` | — | 〔尾帧〕**自己** | 561 是**最后一次** EnsureCurrent | 同上 | — |
| 29 | 公会出勤 | GSC:571-576；`src/Dfo.Server.Protocol/Game/GuildAttendance/GuildAttendanceDelivery.cs:19-75` | W（WriteResult）`RecordGuildAttendance`；R `ReadGuildAttendancePanel` | `[]` | `attendance`、`monthly`、`overviews`（经构造期 new 的 `guildAttendance`） | 入口检查 `IsInWorld`（:22） | 有变化时向**公会成员（他人）**投影面板（:66）；否则只给**自己**（:71-72） | 否 | 业务失败时 `RequireRollback`，记日志后返回（:35-46）；读面板失败返回空面板 | 是：按日记录（`GuildAttendanceDomainService.cs:10-14`） |
| 30 | 公会每日贡献 | GSC:574-575；`.../GuildDailyContributionDelivery.cs:17-44` | W（WriteResult）`GuildDailyContribution` | `[]` | `contributions.AwardDailyAsync` | 检查 `IsInWorld` | **自己**：发放物品帧（:42） | 否 | 回滚并记日志 | 是：`store.TryRecordDailyAsync(guild, char, kind, day)` |
| 31 | 公会地下城、成长胶囊、志愿者 | GSC:577-599 | R `ReadGuildDungeonProgress`；W `guild-volunteer-projection`（`GuildVolunteerDelivery.cs:14-20`） | 志愿者单元为 `[new(session, null)]` | `guildDungeons.ReadAsync`；`growthCapsules.ReadAsync`（在单元外）；`volunteers.ReadAsync` | — | 〔尾帧〕**自己**：经验（588-592）、公会地下城（594）、志愿者（`GuildVolunteerDelivery.cs:20`） | 否 | 补偿并关闭；志愿者单元提交后失败的会触发 Block | — |
| 32 | 收尾 | GSC:321-335 | — | — | `closures.RequestCloseAsync`／`ResolveAndRequestCloseAsync` | — | 关闭请求在工作流和补偿**都结束之后**才登记（325-332） | — | 最后 `failure?.Throw()` 交给 CommandBus | — |

发布位置：步骤 13（GSC:396 调 811-818）。步骤 0～12 在发布前，14～31 在发布后。
发布本身不在任何工作单元内，只是内存写。发布之前的写单元（1、3、4、5、6、11）都已逐个提交。

### 1.3 失败分支汇总（GSC:238-319）

- `ChannelAdmissionRefusedException`（238-257）：只登记两帧拒绝（`EntryAdmissionRejectedCommandMessage` 加提示），不补偿也不关闭。这类异常在 Preflight 阶段、Select 之前抛出。
- `SelectCharacterPhaseFailure`（258-273）：来自步骤 1 内部。把它带出的关闭目标加入 `pendingCloses`，逐个投递它带出的清理计划，投递失败忽略。
- 其他异常（274-319）：过期物品拒绝时先登记拒绝帧；若 `session` 非空，就把本连接加入关闭，执行 `CompensateAsync`（853-858：`cleanup(includeOwner=true, 不传 unit)`，finally 中 `ReleaseExact`），再投递其计划。补偿失败时，若为 `SelectedSessionCleanupFailure` 仍投递其计划，其余异常忽略。
- 所有分支最终都关闭 `pendingCloses` 中的连接（326-332），然后重新抛出原异常（334）。
- `SelectCharacterPhaseFailure` 定义在 `src/Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterStages.cs:40-72`。

### 1.4 `SelectCharacterPreparationService` 内部参与者（PREP）

全部运行在步骤 1（Preflight）或步骤 6（Prepare 与 PlaceAtSpawn）的写单元内。

| 方法 | 行 | 调用（注入参数）| 读／写 |
|---|---|---|---|
| `PreflightAsync` | 81-102 | `rosters.LoadByRosterPositionAsync`；`channels.RefuseAsync` | 读 |
| `BuildResultAsync` | 109-257 | `dungeonEffects.RecoverAsync`（115，恢复副本持久效果；未完全恢复则抛异常；需要时 `rosters.LoadForSelectionAsync` 重读） | 写 |
| | 123-130 | `rosters.GetAccountRosterAsync`（检查归属） | 读 |
| | 132 | `equipmentLocks.CompleteAtEntryAsync` | 写 |
| | 133-138 | `characterInventoryEntries.LoadAsync`、`accountInventoryEntries.LoadAsync` | 读 |
| | 139-143 | `achievements.PrepareAsync`、`UnlockSatisfiedAchievementsAsync`、`titles.PrepareAsync`、`dailyChallenges.PrepareAsync` | 名称表明是准备性写入，**未逐项核实** |
| | 144-160 | `characterEntries.LoadAsync`；`preparationRules.SkillPointsAsync`；`expertSkillReconciliation.ReconcileAsync`（有修正时重读） | 后者为写 |
| | 161-168 | `accountEntries.LoadAsync`；`SupportCreatureMarkerProjection.CompleteAsync`；`strikerSelections.CompleteEntryAsync` | 读；后者**未核实** |
| | 170-187 | `appearanceRules`、`achievements.GetAsync`、`titles.GetAsync`、`equippedCreature`、`weddingQuests`、`southern`、`crystalExchange`、`worldContent.LoadAsync`、`placement.ResolveAsync` | 读 |
| | 188-202 | `skillGroupInitializers`（仅非 PvE 技能组时调用 `PrepareAsync`） | **未核实** |
| | 203-214 | `CompleteSkillProjectionAsync`；`sessionAdjacent.LoadAsync`；`CompleteCollectionBoxProjection` | 读 |
| | 221-256 | `rosters.GetAccountRosterWithAppearanceAsync`、`BuildRosterEntryAsync`、`events.ReadAtAsync`、`epicBook`、`marriage`、`storyBooks`、`collections`、`capsules`、`housing`、`mercenaries`、`npcFavor` | 读 |
| `PlaceAtSpawnAsync` | 52-79 | `positions.PersistAsync`（仅当 `PersistsPosition` 为真） | 写，覆盖 |

### 1.5 49 个构造参数的使用位置（GSC:120-143）

| # | 参数 | 使用位置 |
|---|---|---|
| 1 | users | 0a（179）；步骤 1（676、704）；TicketRecipient（823）；步骤 17（419、833） |
| 2 | channels | 0a（186）；步骤 7（923） |
| 3 | stateMessages | 步骤 9（345） |
| 4 | selectedSessions | 0b（192）；步骤 1（687、698、731、738、767）；EnsureCurrent（660）；步骤 4（784）；步骤 5（796）；步骤 13（814）；步骤 17（831）；步骤 18、20、21、26（多处 IsInWorld）；补偿（857）；7 和 20（传给读取器）；传给 guildAttendance 和 guildDailyContribution 的构造（164-165） |
| 5 | outbox | 几乎所有自身帧登记；拒绝帧（242、281）；DeliverCleanup（860）；传给 totalMatchCandidates、dailyMissions、guildAttendance、guildDailyContribution 的构造；步骤 31（597） |
| 6 | projections | 步骤 18、19、20、21、22、27；DeliverCleanup；guildAttendance 构造 |
| 7 | closures | 收尾（329-331） |
| 8 | cleanup | 步骤 1（692、727、752）；补偿（856） |
| 9 | units | 全部工作单元；guildAttendance 和 guildDailyContribution 构造；步骤 31（597） |
| 10 | preparation | 步骤 1（679）；步骤 6（804-805） |
| 11 | inventoryEntry | 步骤 6（806）；步骤 11（810） |
| 12 | sessionEntry | 步骤 13（815-817）；步骤 22（841-842） |
| 13 | questEntry | 步骤 24（848） |
| 14 | petEntry | 步骤 25（852） |
| 15 | expiredItems | 步骤 3（778） |
| 16 | puppets | 步骤 4（786） |
| 17 | housingEntry | 步骤 5（791→797） |
| 18 | parties | DeliverCleanup（860）；步骤 18（866、871） |
| 19 | projectionState | 同上 |
| 20 | townAreas | 步骤 18（866、871） |
| 21 | logger | 322、567、926-930、968；guildAttendance 和 guildDailyContribution 构造 |
| 22 | delivery | `SendsFramesAfterTheCompletionMarker`（171-172） |
| 23 | clock | 步骤 7（924）；步骤 26（879）；步骤 31（597）；三个 new 出来的投影的构造（162、164、165） |
| 24 | lotteryCounterExperiment | 步骤 28（562） |
| 25 | weaknessState | 步骤 26（874） |
| 26 | itemUsage | 步骤 26（879） |
| 27 | clientSettings | 步骤 17（837） |
| 28 | sao | 步骤 28（558） |
| 29 | ticketRefills | 构造时排序并做唯一性校验（153-155）；步骤 16 |
| 30 | ordering | DeliverCleanup（860） |
| 31 | ruins | 步骤 14（399）；步骤 15（406） |
| 32 | relations | 步骤 7（923）；步骤 20（941、947） |
| 33 | identities | 步骤 7（923） |
| 34 | raidSquads | DeliverCleanup（860） |
| 35 | pvpRecords | 步骤 8（895） |
| 36 | pvpTotalMatchTeams | 步骤 8（896） |
| 37 | representativeSwitch | 0b（191） |
| 38 | pvpRooms | 只用于构造 `totalMatchCandidates`（162），在步骤 22（457）使用 |
| 39 | totalMatchCandidates（查询服务） | 同上 |
| 40 | dailyMissions（查询服务） | 只用于构造 `dailyMissions` 投影（163），在步骤 22（462）使用 |
| 41 | colosseum | 同上 |
| 42 | guilds | 步骤 21（964） |
| 43 | attendance | 只用于构造 guildAttendance（164），在步骤 29 使用 |
| 44 | monthly | 同上 |
| 45 | overviews | 同上 |
| 46 | guildDungeons | 步骤 31（582） |
| 47 | contributions | 只用于构造 guildDailyContribution（165），在步骤 30 使用 |
| 48 | volunteers | 步骤 31（597） |
| 49 | growthCapsules | 步骤 31（585） |

构造函数里 `new` 出 4 个其他切片的对象：`PvpTotalMatchCandidateProjection`、`PvpDailyMissionProjection`、`GuildAttendanceDelivery`、`GuildDailyContributionDelivery`（162-165）。

### 1.6 与 D10 对照时可直接引用的事实

- 发给他人的帧全部在发布之后登记（步骤 18、20、21、22、29），而且不在任何写单元内，所以没有「提交前登记」。只有步骤 2 是投递**旧会话**的离场通知。
- 发布（步骤 13）及发布后的大量内存写（17、22）都不在单元内。准备阶段的单元里也夹着内存写（步骤 1 的目录 Select，步骤 6 的容器绑定），这些不随单元回滚。
- 失败处理一律是「补偿（精确清理新会话）加关闭本连接」。只有两处例外：频道准入拒绝（不关闭），以及公会出勤、贡献等被吞掉的业务失败。
- EnsureCurrent 只覆盖到步骤 28（GSC:561）；步骤 29-31 由各投递类自己检查 `IsInWorld`。

---

## 2. 回选（GameReturnToSelectionCommand）

注册同样带 `SelectedSessionLifecycle` 权限（`src/Dfo.Server.Protocol/Game/ReturnToSelection/ReturnToSelectionRegistration.cs:18-20`）。
同一个处理器还负责改名卡激活后的回选，见 GRS:97-142；改名切片也以该权限注册（`src/Dfo.Server.Protocol/Game/CharacterRename/CharacterRenameSlice.cs:151`）。

| # | 步骤 | 位置 | 模式 | 说明 |
|---|---|---|---|---|
| 1 | 认证 | GRS:79-80 | 无单元 | 未认证时抛异常，进入 catch 并关闭 |
| 2 | `PrepareReturnToSelection` | GRS:83-84、170-179 | W，`[]`（action 实际只读） | `ReturnToSelectionOwnership.Require`（`SelectedCharacterReturnStages.cs:17-27`：连接代次一致，且选中会话属于本连接）；`sessions.Find`；`rosterCharacters.GetAccountRosterWithAppearanceAsync`；计算骑士盾牌组是否需要重置 |
| 3 | `CompleteAsync` | GRS:180-188 | **不传 unit 的清理** | 再次执行 `Require`，并检查会话是否已变化（184）；会话为 null 时返回 null；否则 `cleanup.CleanupAsync(includeOwner: false)`，各持久步骤**各自独立提交**（见 §3.4） |
| 4 | 投递清理通知 | GRS:86、189-190 | 无单元 | `CleanupNotificationStages.DeliverAsync`。includeOwner=false，所以没有 Required 段 |
| 5 | 回选投影 | GRS:144-158 | 无单元 | 自身帧依次为：骑士盾牌组重置（148-150，按条件）→ `ReturnToSelectionResponse` CMD（151）→ 幸运角色名册（152）→ `AccountCharacterRosterResponse`（153）→ `representativeSwitch.PublishRoster`（155，内存写，仅当原有会话时）→ `honor.ReadAsync`（156，在单元外）加 `HonorLevelInfoNotice`（157） |
| 失败 | `CloseFailedReturnAsync` | GRS:90-94、160-168 | — | 若为 `SelectedSessionCleanupFailure`，先投递其计划（失败忽略），再 `RequestCloseAsync` 关闭本连接，然后重新抛出 |

回选不显式调用 `ReleaseExact`，由清理中的 `sessions.ReleaseExact` 完成（LCS:276）。在线身份与登录保留。

---

## 3. 离开清理

### 3.1 调用方与参数差异

| 调用方 | 位置 | includeOwner | 传 unit | 事务方式 | 失败时 |
|---|---|---|---|---|---|
| 选角：同连接旧会话 | GSC:692 | true | 是（步骤 1 的单元） | 持久步骤**加入外层单元事务** | `ReleaseExact(previous)` 加 PhaseFailure，关闭本连接 |
| 选角：跨连接顶替 | GSC:727 | false | 是 | 同上 | finally 中 `ReleaseExact(previous)`；外层 catch 再清理新会话 |
| 选角：Select 失败后清理新会话 | GSC:752 | true | 是 | 同上 | 吞掉异常，只收集计划 |
| 选角：后续阶段补偿 | GSC:856 | true | 否 | 各持久步骤**独立提交** | finally 中 `ReleaseExact`；投递计划 |
| 回选，含改名卡路径 | GRS:187 | false | 否 | 独立提交 | 投递计划并关闭本连接 |
| 断线 | OBS:114-115 | false | 否 | 独立提交 | 投递计划；投递失败时调 `RecordDisconnectedDeliveryFailure`（OBS:119-137） |

断线入口链：`NetworkConnectionLifecycleDispatcher.DispatchDisconnectedAsync`（`src/Dfo.Server.Application/Dispatching/NetworkConnectionLifecycleDispatcher.cs:34-49`）→ `DisconnectedLifecycleCommand` → `CommandConnectionLifecycle.DisconnectedAsync` 遍历全部 `INetworkConnectionLifecycleHandler`（`src/Dfo.Server.Application/Commands/ConnectionLifecycleCommands.cs:37-42`）。目前唯一的实现是 OBS。

OBS 的 `DisconnectedAsync`（66-101）依次执行：
1. `clientSettings.ForgetConnection(connectionId)`（75）。
2. 无在线用户时，只清理孤儿选中会话（82-85）。
3. 否则 `FindByConnection`（89），再调 `CleanupSelectedAsync`（103-140）。其中 `StandingOf` 为 null 时跳过（107）。
4. 满足 92-94 的条件时，执行 `onlineUsers.TryDisconnectConnection`（96）和 `ForgetConnection(observed.SessionIdentity)`（99）。

includeOwner 只影响一处：专家商店关闭通知是否写入 `RequiredOwnerNotices`（LCS:213-214）。

### 3.2 `CommandSelectedSessionCleanup` 包装（CSC）

- 接口：`src/Dfo.Server.Application/Commands/ICommandSelectedSessionCleanup.cs:6-12`（`RecordDisconnectedDeliveryFailure`、`CleanupAsync(context, session, includeOwner, CommandWorkUnit? action, ct)`）。
- `CleanupAsync`（CSC:22-49）的处理顺序：
  1. `request.BeginSelectedSessionCleanup(action)`（`CommandRequestContext.cs:75-88`）。有 unit 时，它必须是当前活动单元且处于 action 中；无 unit 时，要求请求上的操作都已完成。同一请求同时只能有一次清理。
  2. **在任何 await 之前**冻结 `AffectedSessions`（LCS:68-77：本会话、两种塔的成员、决斗房间成员）。
  3. 用 `CleanupFootprint` 限制效果归属（CSC:51-81）。操作登记到 `request.TrackOperation` 和 `action.TrackCleanup`。
- `RecordDisconnectedDeliveryFailure`（CSC:12-20）：只允许在线的断线生命周期请求调用，作用是 `request.Failed(cause)`。

### 3.3 `SelectedSessionCleanupService.CleanupAsync` 逐步（LCS:79-316）

失败处理统一用两个局部函数：`Run` 和 `RunAsync`（304-315）。它们捕获异常、追加到 `failures` 后继续执行下一步。
全部步骤结束后组装计划；`failures` 非空时抛 `SelectedSessionCleanupFailure(plan, failures)`（286-302，类型定义在 31-37），计划仍随异常带出。

「SettleStep」指 `SettleStepAsync`（437-447）：有 `transactions.Current` 时直接加入，否则 `Begin()`、执行、`CommitAsync` 独立提交。「内存」表示该步不经过事务。

| # | 步骤 | 行 | 调用（注入参数） | 事务 | 写入计划的字段 | 依赖与备注 |
|---|---|---|---|---|---|---|
| 0 | 采样 | 83、94 | `townAreas.Find(characterId)` 得到 `currentMember`；`sessions.StandingOf` 得到 `ownsSelectedCharacter` | — | — | 后续多步依赖这两个值 |
| 1 | 城镇离场受众 | 95-108 | `TownPeers`（318-325：同区、共享城镇存在、其他人在 InWorld） | — | `PeerAudience`；`PeerNotices` 加入 `TownDeparture` | 依赖 0；必须在 `runtime.EndExact` 之前采样（注释 101-103） |
| 2 | 位置持久化 | 115-131 | `runtime.PositionOf(session)`；`channels.ResolveAsync`；`positionPersistence.SingleOrDefault().PersistAsync` | SettleStep | — | 只针对进入过世界、且频道保留位置的会话；没有持久化实现时记一条失败 |
| 3 | 生物离场与副本采样 | 134-138 | `creatures.LeaveAsync`；`dungeonRuns.Find` | SettleStep | — | 仅 `ownsSelectedCharacter` 时执行；`run` 必须在退出队伍前采样（132） |
| 4 | 攻坚断线 | 140 | `raids.Disconnected(session)` | 内存 | `RaidDeparture` | — |
| 5 | 幻影塔离场 | 144-158 | `illusionTower.Find/LeaveAsync(disconnected: true, footprint)`；`illusionTowerDepartures` 各 sink | Leave 用 SettleStep；sink 内存入队，**即使加入了外层事务也立即执行**（不等外层提交） | — | sink 为 `IllusionTowerDepartureProjectionQueue`（`src/Dfo.Server.Protocol/Game/TowerDepartureProjectionQueue.cs:7-57`），由塔扫描领取 |
| 6 | Boss 塔离场 | 160-168 | `bossTower.Find/LeaveAsync`；`bossTowerDepartures` | 同 5 | — | 同 5 |
| 7 | 队伍清理 | 170-181 | `parties.CleanupCharacter` | 内存 | `PartyNotifications`；`PartyRecipients`（由 `CapturePartyRecipients` 在 449-489 采样精确会话） | 仅 `ownsSelectedCharacter` 时执行 |
| 8 | 副本离场 | 184-204 | `raids.QueueMemberDeparture`；`dungeonRuns.EndAsync`；`dungeonDepartures` 的 `ParticipantDeparted`；`raids.CompleteMemberDeparture` | EndAsync 用 SettleStep，其余为内存 | — | 依赖 3 采样的 `run`；sink 为 `DungeonRunDeliveryRegistry` |
| 9 | 专家商店关闭 | 206-227 | `expertStores.CloseOwned`；`TownPeers(store.Area, owner)`；`sessions.IsInWorld` | 内存 | includeOwner 时写 `RequiredOwnerNotices`（`ExpertStoreClosed`）；在店铺区域时把关闭通知插到 `PeerNotices` 首位；其他访客写 `ExpertStoreDeparture` | 依赖 0、1（`audience`） |
| 10 | 婚房 | 228 | `housing.CloseExact` | 内存 | — | — |
| 11 | 决斗大厅就绪 | 229 | `pvp.ClearReadyExact` | 内存 | — | — |
| 12 | 决斗房间离场 | 230-231、349-407 | `pvpRooms.DepartAsync`；`pvpSettlement.SettleAsync`；`pvpDepartures` | **有外层事务时**：离场加入外层，sink 用 `outer.RegisterAfterCommit` 登记，提交后执行（351-358），结算交给调度器。**无外层事务时**：离场独立提交（362-364），结算再独立提交（371-372）。非「结果不确定」类失败只记日志，留给截止调度器重试（374-379）；结果不确定时作为未结算交出，最后再抛出（381-387、404）；sink 逐个执行，失败汇总（390-406） | — | sink 为 `PvpDepartureProjectionQueue`（`src/Dfo.Server.Protocol/Game/PvpBattle/PvpBattleProjection.cs:190-202`） |
| 13 | 会话结束 | 234-240 | `conversations.EndAllOf`；`sessions.TryGetInWorld` | 内存 | `ConversationDepartures` | 留下的成员须仍在同一会话上 |
| 14 | 好友与最近队友离线 | 246-257、414-429 | `relations.ObserversOfAsync`（Friend／RecentPartner）；`identities.ReadAsync` | 无事务读 | `FriendDeparture`（含 `RecentPartnerObservers`） | 仅当 `StandingOf` 为 InWorld；后继会话已在世界中时不通知；**读取失败只记日志，不计入 failures**（252-256） |
| 15 | 公会离线 | 258-271 | `guilds.ReadRosterEntriesAsync` | 无事务读 | `GuildDeparture` | 同 14；读取失败只记日志 |
| 16 | 运行态结束 | 275 | `runtime.EndExact` | 内存 | — | 内部顺带执行 `trades.Invalidate(session)`（`src/Dfo.Server.Application/Characters/OnlineCharacterRuntimeDomainService.cs:49-60`，第 53 行）；同时退出城镇区域，清除 HP、冷却、药水 |
| 17 | 释放选中 | 276 | `sessions.ReleaseExact` | 内存 | — | 14、15 必须在它之前执行 |
| 18 | 容器清除 | 280-285 | `sessions.FindByCharacter`；`containers.Clear` | 内存 | — | 依赖 17：角色已在别处重新选中时不清除 |

计划结构见 SEM:170-236。`OwnerConnectionId` 取 `session.ConnectionId`。
其余字段的来源：`RequiredOwnerNotices`→9；`PeerAudience`/`PeerNotices`→1、9；`PartyNotifications`/`PartyRecipients`→7；`ConversationDepartures`→13；`FriendDeparture`→14；`GuildDeparture`→15；`RaidDeparture`→4；`ExpertStoreDeparture`→9。

### 3.4 事务方式的事实

- 选角路径（GSC:692、727、752）传入了 unit，`transactions.Current` 因此是步骤 1 的单元事务，所有 SettleStep 都**加入**这个事务。
  - 这些持久写在单元提交时一起提交，单元回滚时一起回滚。
  - 内存步骤（4、7、8 的一部分、9-11、13、16-18）和塔 sink 入队（5、6）则立即生效，**不随单元回滚**。
  - 决斗 sink 走 `RegisterAfterCommit`，会随回滚丢弃（`src/Dfo.Server.Application/Transactions/DomainTransaction.cs:254-266`）。
- 断线、回选、补偿路径不传 unit，`Current` 为 null，每个 SettleStep 各自 `Begin`／`Commit`，一步失败不影响其他步（注释 431-436）。
- 清理不登记任何帧，只返回计划，帧由调用方经 CNS 统一登记。

---

## 4. 清理通知（CNS:16-63）

外层用 `ordering.Begin("XO-5 session cleanup", RequiredOwnerNotices 非空 ? Required : BestEffort)`（28-29）。
第 1 段之后改为 BestEffort（34）。

发送端规则：同一顺序组中，任一 Required 条目没有送达（结果不是 Delivered 或 Closed），组内之后的条目都会被打断（`src/Dfo.Server.Networking/Outbound/OutboundSender.cs:352-372`）。这就是「首段失败则跳过后续」的实现。
嵌套的 scope 会加入外层组，结束时恢复外层的 Delivery 设置（`src/Dfo.Server.Abstractions/Execution/GameplayOutbound.cs:137-155`）。
登记阶段抛出的异常（例如通知类型没有映射、取消）会直接向上抛出，后续段不再登记（测试见 §7）。

| 段 | 行 | 读取的计划字段 | 受众 | 必达／尽力 |
|---|---|---|---|---|
| 1 | 30-32 | `RequiredOwnerNotices`、`OwnerConnectionId` | 本人连接（`RegisterExplicitAsync`） | 有内容时 **Required** |
| 2 | 35-37 | `ExpertStoreDeparture`（Notice 与 Audience） | 精确会话，投影 `SessionCleanupAnnounced` | BestEffort |
| 3 | 38-40 | `PeerAudience`、`PeerNotices` | 精确会话（同区他人） | BestEffort |
| 4 | 43-44 | `PartyNotifications`、`PartyRecipients` | `PartyNotificationStages.DeliverPartyNotificationsAsync`，自带 XO-6 顺序与修订水位 | BestEffort（外层） |
| 5 | 46-50 | `RaidDeparture`（Squads 与招募变化） | `raidSquads.DeliverAsync`；`AntonRaidRecruitmentProjection` | BestEffort |
| 6 | 52-53 | `ConversationDepartures`（经 `ConversationDepartureNotices.For`） | 留在对话中的成员 | BestEffort |
| 7 | 54-55 | `FriendDeparture.Observers`（经 `FriendDepartureNotices.For`） | 好友（按角色） | BestEffort |
| 8 | 56-58 | `FriendDeparture.RecentPartnerObservers`、`Character`、`Name` | 最近队友（按角色），投影 `RecentPartnerPresenceChanged` | BestEffort |
| 9 | 59-62 | `GuildDeparture`（OtherMembers、Character、Name） | 公会成员（按角色），`GuildMemberPresenceChanged`，Channel 为 0 | BestEffort |

`CleanupNotificationDelivery`（`src/Dfo.Server.Protocol/Game/StateSynchronization/SupplementalSynchronizationMessages.cs:234-252`）：
- 实现 `ICleanupNotificationDelivery`，只是转调 `CleanupNotificationStages.DeliverAsync`。
- 注册在 `src/Dfo.Server.Protocol/Game/StateSynchronization/StateSynchronizationRegistration.cs:54`。
- 只有 OBS 注入它；选角（GSC:859-860）和回选（GRS:189-190）直接调用静态的 CNS。

---

## 5. 绕开清理的离场

以下内容由子任务盘点，抽查了交易、注册间隔和代表切换的行号，均与代码一致。

### 5.1 交易
- 状态：`src/Dfo.Server.Application/Trade/PlayerTradeDomainService.cs:60`，`Dictionary<SelectedSessionIdentity, PlayerTradeSession> active`。邀请方和被邀方各占一个键（:74-75）。
- 键：会话代次。
- 失效：`Invalidate` 只置标记，不删除条目（:162-166）。调用点有三处，都在 `OnlineCharacterRuntimeDomainService`：
  - `EndExact`（:53，清理第 16 步）；
  - `CrossInto` 跨区（:89）；
  - `LeaveTown`（:108）。

  `IsUsable`（:158-160）判定是否还能用：已失效、未接受且超过 1 分钟（:73）、`CanMeet` 不成立（含 `IsInWorld` 和同频道），都算不可用。条目只在 `Close` 时移除（:171-178）。
- 扫描：`src/Dfo.Server.Protocol/Game/Trade/TradeRegistration.cs:65-67`，任务 `player-trade.expiry`，间隔 1 秒。
- 断线通知：由扫描 `TradeExpiryTask` 调 `TradeProjection.SendClosureAsync`。未接受的交易给邀请方发 Refused；已接受的给仍在线一方发 Closed 加背包快照。依赖扫描，约 1 秒延迟。
- 持久资产：没有托管，结算时才交换。

### 5.2 街头决斗（代码名 StreetAssault）
- **邀请**
  - 状态：`src/Dfo.Server.Application/Pvp/StreetAssaultInvitationDomainService.cs:21`，`Dictionary<SelectedSessionIdentity, PendingInvitation>`，键为会话代次并比对 VisitId。
  - 失效：30 秒时限；`EligibleTownMember`（:84-89）检查 InWorld、城镇成员、无真实队伍、未入座、未在交易中。移除点是 `RemoveInvalid` 和 `Close`。
  - 扫描：`src/Dfo.Server.Protocol/Game/Party/PartyRegistration.cs:66-71`，任务 `street-assault.invitation-expiry`，间隔 1 秒，仅在 `StreetAssault:InvitationProbeEnabled` 打开时注册。
  - 通知：扫描任务发 Closed 和 PeerRefusal。
- **对局**
  - 状态：`src/Dfo.Server.Application/Pvp/StreetAssaultBattleDomainService.cs:17`，`Dictionary<SelectedSessionIdentity, State>`。
  - 失效：`Playable` 要求未到期且双方 InWorld（:94），加载 45 秒、战斗 3 分钟。回城成功后才移除，失败 1 秒后重试。
  - 扫描：`StreetAssaultBattleRegistration.cs:49-53`，任务 `street-assault.battle-expiry`，间隔 1 秒，开关为 `StreetAssault:BattleProbeEnabled`。
  - 通知：扫描以 Disconnected 原因调用 `Expire`，再由 `FinishedAsync` 投影。
  - 另有结算提示待发表 `StreetAssaultResultNotices.pending`（`StreetAssaultBattleProjection.cs:130`），按会话作键，5 秒兜底。

### 5.3 光环组队传送邀请（GuildContents）
- 状态：`src/Dfo.Server.Application/Parties/AuraPartyTeleportDomainService.cs`。`:17` 是 `Dictionary<PartyKey, Invitation> pending`，键为队伍，成员保存会话代次；`:18` 是 `Dictionary<CharacterId, DateTimeOffset> cooldowns`，键为角色。
- 失效：`IsInvalid`（:84-92）在以下情况为真：满 10 秒；队伍 Key 或 Revision 变化；成员 `StandingOf` 不在原区域。清理第 7 步 `parties.CleanupCharacter` 会改变 Revision，从而**间接**导致失效。移除点是 `RemoveInvalid` 和 `End`。
- 扫描：`src/Dfo.Server.Protocol/Game/GuildContents/GuildContentsSlice.cs:89-91`，任务 `aura-party-teleport.expiry`，间隔 1 秒。
- 通知：扫描任务 `AuraPartyTeleportExpiryTask` 向全体成员发 Cancelled。

### 5.4 摆摊（PrivateStore）
- 状态：`src/Dfo.Server.Application/PrivateStore/PrivateStoreDomainService.cs` 中有三个字典：`stalls`（:64）、`visitors`（:66）、`reservations`（:68）。键为 `CharacterId`，值里保存会话代次。托管表为 `private_store_custody`（`src/Dfo.Server.Persistence/Schema/CharacterDatabaseSchema.cs:1120`），以 owner_id 为键。
- 失效：
  - 不显式删除，查询时用 `IsInWorld(stall.Owner)` 过滤（:252、:258），所以断线后摊位立即不可见。
  - 访客记录在下一次 `Enter` 时清理（:268-269、:296-298）。
  - 摊位条目由退货扫描移除（:224-225）。
  - 主动关店走 `CloseAsync`（:144-165），商品放回背包或改为邮寄。
- 扫描：`src/Dfo.Server.Application/PrivateStore/PrivateStoreRegistration.cs:49-51`，任务 `private-store.return`，间隔 1 分钟，`MissedRun=RunOnce`，每批 32 个卖家。
- 通知：只有主动关店才给访客发 ForceClosed、给区域发 Closed（`src/Dfo.Server.Protocol/Game/PrivateStore/GamePrivateStoreCommand.cs:164-168`）。**断线和回选路径上没有给访客的 ForceClosed**；同类的专家商店则在清理第 9 步处理。
- 持久资产：有。退货扫描把托管商品邮寄退还，进程重启后同样能退还。

### 5.5 ConditionalWeakTable 代表切换
- 状态：`src/Dfo.Server.Application/Pvp/PvpTotalMatchRepresentativeSwitchDomainService.cs:15`，`ConditionalWeakTable<NetworkConnectionContext, Pending(Account, RosterIndex, RosterPublished)>`，键为**连接对象实例**。
- 写入：
  - `Expect`（:17-21），调用方 `PvpTotalMatchTeamCommands.cs:69`；
  - `PublishRoster`（:23-28），调用方是回选 GRS:155；
  - `Consume`（:33-39，读后移除），调用方是选角 GSC:191。
- 失效：被 `Consume` 消费，或连接对象被 GC 回收。没有扫描，也不通知对方。
- 写入入口表把它登记为写成员（`tests/Dfo.Server.Application.Tests/Execution/GameplayWriteEntryTableTests.cs:327-330`）。

### 5.6 补充：清理不处理、按会话或角色保存的其他内存状态（来自子任务）
- `DungeonEntryIntentDomainService.cs:11`：`ConcurrentDictionary<CharacterId, OwnedIntent>`，值里保存会话代次，读取时精确比对。断线后的旧条目一直留到被覆盖。
- 以 `SelectedSessionIdentity` 实例为键的 ConditionalWeakTable：`StoryBookDomainService.cs:21`、`MarriageTravelDomainService.cs:37`（1 分钟，使用时检查）、`GuildInvitationSessionDomainService.cs:17`（60 秒，使用时检查 InWorld）、`GuildNameOperationSessionDomainService.cs:14`。以上路径都在 `src/Dfo.Server.Application/` 下各子目录。
- 已由清理间接处理的：组队邀请（经 `CleanupCharacter`→`ForgetRequestsInvolving`）、攻坚审批（经 `raids.Disconnected`）。
- `PlayerTradeDomainService`、StreetAssault 的两个服务、`AuraPartyTeleportDomainService` 都**不在** `GameplayWriteEntryTableTests.Types` 中（`PrivateStoreDomainService` 在，:97）。普查测试为何没有报出它们，**未核实**。

---

## 6. 现有可复用设施

### 6.1 DomainTransactionScope（`src/Dfo.Server.Application/Transactions/DomainTransactionScope.cs`）
- `internal sealed`，实现 `IDomainTransactionAccessor`；状态存放在 `AsyncLocal<DomainTransaction?>`（21-24）。
- `Current`（37-38）：只返回未结算的事务，否则返回 null。
- `Begin(bool readOnly=false)`（40-52）：写模式下先调 `GameplayWriteAssertion.Writing`。当前已有未结算事务时抛「One use case opens one」。写模式会同时打开作业发件箱单元（`outboxes.CurrentOrNull?.BeginUnit()`）。返回 `DomainTransactionLease`（81-102，提供 `CommitAsync`；`DisposeAsync` 即回滚）。
- `BeginSnapshot()`（60-71）：只供只读快照使用。
- 接口定义在 `src/Dfo.Server.Abstractions/Transactions/DomainTransactions.cs`：`IDomainTransaction`（39-66）、`RegisterAfterCommit(object key, Func<CancellationToken, ValueTask>)`（52）、`Enlist`（64）、`IDomainTransactionAccessor.Current`（69-73）。
- `RegisterAfterCommit` 的实现在 `src/Dfo.Server.Application/Transactions/DomainTransaction.cs:40-46`：结算后或只读事务调用会抛异常；相同 key 覆盖。提交后在 254-266 依次执行回调，失败只记 Warning，不改变提交结果。生产代码中共有 7 处调用，清理第 12 步（LCS:357）是其中之一。
- `GameplayWriteEntryTableTests.TransactionSites`（:807-815）钉住了所有 `new DomainTransaction(` 的位置。

### 6.2 ICommandWorkUnits（`src/Dfo.Server.Application/Commands/ICommandWorkUnits.cs`）
- 声明 `CommandWorkUnitDeclaration(Name, Participants, Kind, Footprint, FootprintOwners, FailureAudit)`（9-12）。
- 接口（195-213）有以下方法：
  - `WriteSelfSettledResultAsync`；
  - `WriteResultAsync`：提交时若存储失败且已确认回滚，返回 `CommitRolledBack`，不抛异常；
  - `WriteAsync`；
  - `ReadOnlyAsync`：两个重载，带 unit 的重载默认不支持。
- `CommandWorkUnit`（14-146）提供 `RequireRollback(cause)`、`Footprint`、`InvokeSelfSettlingAsync`；`TrackCleanup` 和 `EndActionAsync` 会排空清理任务。
- 实现 `src/Dfo.Server.Application/Transactions/CommandWorkUnits.cs:233-419`：开单元前后都对每个参与者调用 `safety.DemandCurrent`（262、316、349）；同一请求内不能嵌套事务（因为 `transactions.Begin` 的唯一性）；提交后执行 `request.ConfirmCommit(participants)`（356）。

### 6.3 OnlineTicketRefillRegistration
- 记录类型 `src/Dfo.Server.Abstractions/Inventory/OnlineTicketRefillRegistration.cs:4-5`：`(TaskId, SelectionOrder, SelectionWorkUnitName, IOnlineTicketRefillDomainService Service)`。
- 只经 `AddOnlineTicketRefill<TRefill, TRule>`（`src/Dfo.Server.Application/Inventory/OnlineTicketRefill.cs:57-71`）注册。一次注册同时登记：注册对象（单例，65-66）、门票规则、日切计划任务（`OnlineTicketRefillJob`，15-49，每个角色一个 `WriteResultAsync` 单元，参与者为 `ScheduledSessionRecipient`）。
- 选角构造时按 `SelectionOrder` 排序，顺序值不唯一时抛异常（GSC:153-155）。
- 文档约束：`Document/ProtocolCommands.md:29`、`Document/DailyRefillSettings.md:32-38`。CMD 只能注入该注册集合，不得据此注入任意注册表或委托。

### 6.4 结构测试中与选角相关的部分
- `tests/Dfo.Server.Application.Tests/Commands/CommandHandlerArchitectureTests.cs` 中的 `Exempt` 表（35-71）：
  - `IEnumerable<OnlineTicketRefillRegistration>`（39-40）
  - `ICommandConnectionLifecycle`（47）
  - `ICommandSelectedSessionCleanup`（48：「只执行已批准选角与回选的固定精确会话清理」）
  - `ISelectedCharacterStateMessageFactory`（49）
  - `SelectCharacterDeliveryOptions`（50）
  - `LotteryCounterExperimentOptions`（51）
  - `ICommandWorkUnits`（53）
  - `IOutboundOrdering`（58）
  - `AntonRaidSquadProjection`（59-60）
  - `IPartyService`（67-68）

  正向用例见 171-195，反例（必须拒绝）见 147-169。`ProductionCommandsOwnTheirWorkflowAndRequireCompleteCollaborations`（220）与 `IncompleteCollaborations`（242 起）禁止继承、可空参数、缺省值和委托参数。**没有构造参数数量上限的检查。**
- `tests/Dfo.Server.Application.Tests/Execution/GameplayWriteEntryTableTests.cs`：
  - Types 列表（:74-139）
  - `OnlineStateRegistry` 的 Select、EnterWorld、Fence、ReleaseExact 等（:145-169）
  - `CreatureRuntimeDomainService.Enter`、`LeaveAsync`、`DiscardExact`（:269-282）
  - `PartyService.CleanupCharacter`（:289）
  - `PrivateStoreDomainService`（:300-313）
  - `ChatConversationDomainService.EndAllOf`（:316）
  - 代表切换（:327-330）
  - `OnlineCharacterRuntimeDomainService` 的 Begin、EndExact 等（:516-539）
  - `ClientSettingsDomainService.ActivateHotkeyProfile` 与 `ForgetConnection`（:542-545）
  - `CharacterContainerDomainService.Clear`、`Register`（:569、:573）
  - `HousingState`（:579-588）
  - `ExpertStoreDomainService.CloseOwned`（:591）
  - `PvpLobbyDomainService` 的 MarkReady 与 ClearReady（:604-606）
  - `PvpRoomDomainService.DepartAsync`（:631）
  - `DungeonEntryIntentDomainService`（:648 起）
  - `SelectedSessionSafety`（:660-665）
  - 事务创建点（:807-815）
  - 新增内存状态持有者都要登记到这里，并接受 `GameplayStateCensusTests` 的普查。
- `tests/Dfo.Server.Application.Tests/Execution/DetachmentSiteTests.cs`：没有会话生命周期相关条目。`RunDetached` 和 `SuppressFlow` 只允许出现在 3 处（14-27）。D12 提到的「执行器外消费循环」如需新增脱离点，必须同时改这张表和 `verification/entry-reconciliation.md`（注释 8-9）。

---

## 7. 覆盖这些流程的现有测试

| 文件 | 覆盖面（帧序与清理顺序相关的用例单独列出） |
|---|---|
| `tests/Dfo.Server.Application.Tests/Game/SelectCharacterLifecycleTests.cs`（1792 行） | 选角全流程。**阶段与帧序**：`Success_OrdersRequiredDeliveryBeforePublicationAndPostEntryStages`（103，断言 ledger 序列与 9 个阶段类型的顺序）、`CommittedRefill_SendsTheBagChangeBetweenTheRefillAndTheTail`（158）、`Selected_character_receives_stored_active_mood_after_the_scene_roster`（176）。**失败与补偿**：`RequiredOwnerFailure_CompensatesExactAttemptAndClosesOnlyItsConnection`（198）、`An_entry_message_that_cannot_be_registered_compensates_and_closes_the_requester`（224）、`..._fails_in_transport_is_closed_by_the_sender_without_compensation`（253）、`A_selection_compensated_after_publication_registers_the_peers_cleanup_notice_before_the_close`（279）、过期物品拒绝（335、353）、准入拒绝不产生副作用（473、491）、无法表示的 wire ID（512）、`FullPreparationFailure_...`（530）、`PvpDirectFailure_...`（547）。**顶替**：`SameConnectionSwitch_RefreshesGenerationAfterNormalCleanup`（680）、`CrossConnectionDisplacement_CleansCurrentOwnerBeforeRegisteringReplacement`（706）、`DisplacedCleanupFailure_RemovesNewAttemptAndClosesCurrentConnection`（727）、顶替时通知对话成员（649）。**发布**：进入有人的城镇（601）、重试（629）、PvP 计划（568）。**补票**：Tau 补票在发布后补检（46）。另有被拒的重复登录后由断线清理（410） |
| `.../Game/SelectCharacterLifecycleTests.Friends.cs` | 进入批带好友与黑名单（19）；上线通知（41、67）；**顶替时先发离场再发到达**（83） |
| `.../Game/SelectCharacterReturnTests.cs` | 回选释放生产态、保留登录、可以再次选角（27）；过期回选不能释放新会话（105） |
| `.../Game/SelectionStageBehaviorDriver.cs`、`SelectionInitializationTestDriver.cs`、`.../Support/LifecycleStageTestDriver.cs`（Application 与 Protocol 各一份） | 直接调用 GSC 的 internal 阶段方法的测试驱动 |
| `.../Sessions/SelectionWorkflowCurrencyTests.cs` | 阶段对尚未进入世界的选中会话放行（24），连接被撤销后拒绝（38） |
| `.../Sessions/SessionGenerationOwnershipTests.cs` | 精确清理不动替代者的状态（32）；某步抛异常后后续步骤仍执行（60）；**失败时保留已解析的通知**（77）；**owner 的商店关闭先于同区他人的商店关闭和城镇离场**（112）；位置持久化条件（165、219）；**位置与生物离场各自独立事务**（190）；频道无法解析（238）；过期会话不投影（262）；冷却（304、330） |
| `.../Sessions/SelectedSessionPartyCleanupTests.cs` | 队伍清理与队长更替（26、56）；迟到的清理不影响替代队伍（92）；后续失败保留队伍投影（118）；同监听器的城镇对等（139）；对话（158）；好友与公会离场采样（187-269） |
| `.../Sessions/TownPresencePublicationTests.cs` | 发布城镇存在、私有门房间、跨监听器、过期存在 |
| `.../Commands/CommandSelectedSessionCleanupTests.cs` | 包装层的权限、owner 冻结、塔成员、单元内调用与提交回调的边界、未等待清理的排空、关闭或错误作业时拒绝、重复调用 |
| `.../OnlineUsers/OnlineUserServiceTests.cs` | 断线后精确清理并推进代次（489）；清理失败仍尝试投递已解析的通知（524）；无选中会话时的断线（585） |
| `.../OnlineUsers/SerialDisconnectTests.cs` | 旧连接晚到的断线不影响替代会话（32、62） |
| `.../Pvp/PvpBattleDomainTests.cs` | 清理中的决斗离场：只在提交后交给 sink（约 650 起）、独立结算、结算失败交给调度器、结果不确定仍交给每个 sink（以上集中在 640-800 行） |
| `.../World/IllusionTowerRewardProjectionTests.cs`、`.../Sessions/ExplicitEffectExecutionTests.cs` | 塔离场后的清理；清理权限（267-269） |
| `tests/Dfo.Server.Protocol.Tests/Game/CleanupNotificationDeliveryTests.cs` | **9 段顺序**：`The_owner_is_told_before_the_people_around_them`（37）、`Cleanup_stages_register_owner_town_party_conversation_then_friends`（54）、对话和好友排在最后（243、269）、`A_slow_owner_is_delivered_before_the_peers_and_the_party`（323）、**`An_owner_whose_delivery_fails_skips_the_peers_and_the_party`**（341）、取消或映射失败时停止后续段（130、149）、空计划（116、304） |
| `.../Game/ReturnToSelection/ReturnToSelectionTests.cs` | **回选帧序**：`The_return_batch_uses_the_reference_order_and_cmd_envelope`（39）；回选时通知好友离场（87） |
| `.../Game/ReturnToSelection/ReturnToSelectionDeliveryFailureTests.cs` | 回复在传输层失败后关闭且不重复清理（31）；登记失败时关闭并抛出（49） |
| `.../Game/SelectCharacter/SelectCharacterAcceptedTranscriptTests.cs` | **进入批的录制比对**：确认帧排第一并保持身份顺序（172）、条件帧只跳过自身（191）、静态字节与基线一致（250）等 |
| `.../Game/SelectCharacter/SelectCharacterPvpRecordTests.cs` | 0x0030 紧跟在热键之后（16） |
| `.../Game/SelectCharacter/SelectCharacterProductionStateTests.cs`、`SupplementalSynchronizationTests.cs` | 生产态准备、当前视图；补充同步帧 |
| `.../Game/InitialConnectionDeliveryFailureTests.cs` | 连接初始帧失败时的观察者行为 |
| `tests/Dfo.Server.Application.Tests/Commands/CommandHandlerArchitectureTests.cs`、`.../Execution/GameplayWriteEntryTableTests.cs`、`.../Execution/DetachmentSiteTests.cs`、`.../Execution/GameplayStateCensusTests.cs` | 结构约束，见 §6.4 |
