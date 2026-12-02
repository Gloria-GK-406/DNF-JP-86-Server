# 占用／准入判定重新核对（spec-005 基线）

- 基线：HEAD `846304195`（任务分支 `task/session-lifecycle-refactor`）。本文只读核对，未改代码、未提交。
- 索引：`../../inventory-dungeon-admission-outbox.md` 第 2 部分与 4.2（基于 `e147abefe`）。以当前代码为准。
- 路径约定：`App/` = `Server/src/Dfo.Server.Application/`，`Proto/` = `Server/src/Dfo.Server.Protocol/`，`Abs/` = `Server/src/Dfo.Server.Abstractions/`；测试路径相对 `Server/tests`。
- 「离开」指会话离开编排 `App/Sessions/Lifecycle/SessionDepartureCoordinator.cs` 及各 `ISessionDepartureParticipant`（槽位顺序见 `Abs/Sessions/Lifecycle/SessionDepartureSlots.cs:37-52`）。原盘点所说的 `SelectedSessionCleanupService.CleanupAsync` 已不存在（`App/Sessions/SelectCharacterLifecycleServices.cs` 只剩 181 行入场服务）。
- 「L」＝城镇站位（`towns.Find`／`StandingOf`），「K」＝真实队伍，「F」＝`IDungeonParticipationDomainService.Find(c) is not null`。L、K、同频道属非活动前提。
- 不确定处标「待查」。

---

## §1 占用 owner（O1～O17）

「代次校验」指对外查询是否把调用方给的会话与占用里存的会话逐字段比较（`SelectedSessionIdentity` 含 `ConnectionGeneration`，`Data/World/SelectedSessionModels.cs:8-16`）。

| # | 占用 | 当前存放 | 键 | 对外查询签名（位置） | 查询是否校验会话代次 | 离开参与者 | 与原盘点差异 |
|---|---|---|---|---|---|---|---|
| O1 | 副本占位 | `App/World/DungeonParticipationDomainService.cs:10` `Dictionary<CharacterId, DungeonParticipationOwner(Mode, RunId)>`；`:11` reservations；事务暂存 `Changes` `:38-78` | CharacterId；值不含会话 | `DungeonParticipationOwner? Find(CharacterId)`（`Abs/World/IDungeonParticipationDomainService.cs:9`；实现 `:14-18`：可写事务内读本事务暂存 `Pending.Find`，否则读已提交） | 否（占用本身无会话） | 普通：`App/World/DungeonRunDepartureParticipant.cs:31-38`（`StandingOf(session)` 非空才处理）→ `EndAsync` → `ReleaseCommitted`（`App/World/DungeonRunStore.cs:96`）；塔：经塔离开参与者 `LeaveAsync` → `Release`（`IllusionTowerDomainService.cs:326`、`BossTowerDomainService.cs:251,393`） | 行号不变；清理入口改为离开参与者 |
| O2 | 幻影塔成员 | `App/World/IllusionTower/IllusionTowerDomainService.cs:28` runs、`:29` `Dictionary<CharacterId, Guid>` membership；成员 `TowerMember` 含会话 | membership 按 CharacterId | `IllusionTowerSnapshot? Find(SelectedSessionIdentity)` `:39-43`；`bool IsInTower(CharacterId)` `:44`；`bool TryReserveOrdinaryEntry(IReadOnlyList<CharacterId>)` `:53-58`（`Abs/World/IllusionTower/IIllusionTowerDomainService.cs:77-79`）。`Lookup` `:34-38`：只要 `scope.Current` 非空（含只读事务）就读暂存 | `Find(session)` 是（`run.Members.Any(x => x.Session == session)`）；`IsInTower` 否 | `App/World/IllusionTower/IllusionTowerDepartureParticipant.cs:20-31`：按精确会话 `Find(session)`，旧代次的座位也在其自身离开时释放（注释 `:10-11`） | 无实质变化 |
| O3 | 魔塔成员 | `App/World/BossTower/BossTowerDomainService.cs:36` runs、`:37` membership、`:38` reservations | 同 O2 | `BossTowerSnapshot? Find(SelectedSessionIdentity)` `:48-54`；`bool IsInTower(CharacterId)` `:55`；`bool CanShop(SelectedSessionIdentity,int,int)`（`Abs/World/BossTower/IBossTowerDomainService.cs:43-44,60`）。`Lookup` `:42-47` 只在可写事务读暂存 | 同 O2 | `BossTowerDepartureParticipant`（`App/World/BossTower/BossTowerDepartureParticipant.cs`） | **新记录的事实**：`Find(session)` 在可写事务内有副作用，登记 `AuthenticatedSessions` 并 `Observe(run)`（`:50-52`），提交前据此校验 run 未变（`:427-449`）。只读组合查询若在写事务里调用它会改变提交冲突行为 |
| O4 | 普通副本 run 成员 | `App/World/DungeonRunStore.cs:27` `runsByParty`、`:28` `runsById` | CharacterId → 队伍键 → run；成员＝队伍当前成员∩入场名单（`DungeonRunStore.Model.cs:78-93`） | `DungeonRunState? Find(CharacterId)`（`Abs/World/IDungeonRunDomainService.cs:498`；实现 `DungeonRunStore.cs:34-40` → `RunOf` `:58-62`）；全部 `IDungeonRun*DomainService` 子接口都继承它（`IDungeonRunDomainService.cs:505,561,611,624,665,698,750,773`） | 否；且**不感知事务**：入场 run 在提交时才发布（`DungeonRunStore.Entry.cs:146-148,363-384`） | `DungeonRunDepartureParticipant` 同 O1 | 无变化；补记「离队先于离 run」造成的窗口（见 §5） |
| O5 | 决斗房入座 | `App/Pvp/PvpRoomDomainService.cs:59` `Dictionary<CharacterId, PvpRoomId>` seated；座位 `PvpSeat.Taken` 含会话 | CharacterId | `PvpRoomSnapshot? FindSeated(CharacterId)` `:96-100`（事务内读 `Staged`，`:1104-1111`）；`bool IsSeated(CharacterId)` `:102`（`Abs/Pvp/PvpRooms.cs:420,422`，属 `IPvpRoomQueryDomainService` `:412`） | 否 | `App/Pvp/PvpRoomDepartureParticipant.cs:46-49,52-55`：`SeatedRoom` 比对 `taken.Session == session` | 清理入口改为离开参与者 |
| O6 | 决斗大厅 ready | `App/Sessions/PvpLobbyDomainService.cs:12` `ConcurrentDictionary<CharacterId, PvpLobbyParticipant>` | CharacterId | `ReadyOn(int, CharacterId)` `:35`；`ClearReady(CharacterId)` `:21`；`ClearReadyExact(session)` `:27-33` | `ReadyOn` 否；`ClearReadyExact` 是 | `PvpLobbyDepartureParticipant`（`App/Sessions/PvpLobbyDepartureParticipant.cs:7-19`） | 只作为准入**前提**被查（P14 `TargetNotInLobby`），不是冲突 |
| O7 | 交易 | `App/Trade/PlayerTradeDomainService.cs:67` `Dictionary<SelectedSessionIdentity, PlayerTradeSession>`（双方各一键） | 会话 | `IPlayerTradeSession? Find(SelectedSessionIdentity)` `:69`（`Abs/Trade/IPlayerTradeDomainService.cs:26`）；`IsUsable` `:165-167`；`InvalidTrades` `:177-178` | 是（字典键即会话）；`Find` 不判失效，已失效未关闭的交易仍返回 | `App/Trade/PlayerTradeDepartureParticipant.cs:15-25` → `Close` | **变化**：`OnlineCharacterRuntimeDomainService` 中的失效钩子已删除；改为 `ITownAreaChangeObserver.Changed` `:175`（由 `App/World/TownTransitDomainService.cs:210` 调用）＋离开参与者。`CanMeet` 同频道改调 `ISameChannelDomainService.AreOnSameChannel` `:194` |
| O8 | 街决斗邀请 | `App/Pvp/StreetAssaultInvitationDomainService.cs:20` `Dictionary<SelectedSessionIdentity, PendingInvitation>` | 会话 | `Find(SelectedSessionIdentity)` `:51`（新增，`Abs/Pvp/IStreetAssaultInvitationDomainService.cs:16`）；`FindResponse` `:47-49`；`IsUsable` `:83-85` | 是 | `StreetAssaultInvitationDepartureParticipant`（`App/Pvp/StreetAssaultDepartureParticipants.cs:12-31`） | **变化**：新增 `Find` 与离开参与者；`Enabled` 改读 `StreetAssaultProbes` |
| O9 | 街决斗对局 | `App/Pvp/StreetAssaultBattleDomainService.cs:16` `Dictionary<SelectedSessionIdentity, State>` | 会话 | `Find(SelectedSessionIdentity)` `:21`（`Abs/Pvp/IStreetAssaultBattleDomainService.cs:43`）；`Playable` `:94` | 是 | `StreetAssaultBattleDepartureParticipant`（同文件 `:49` 起） | **变化**：新增离开参与者与 `Depart` `:81` |
| O10 | 摆摊 | `App/PrivateStore/PrivateStoreDomainService.cs:64` `Dictionary<CharacterId, Stall>`（含 Owner 会话）、`:66` visitors、`:68` reservations | CharacterId | `PrivateStoreView? Find(CharacterId)` `:262-265`（`Abs/PrivateStore/PrivateStoreContracts.cs:119`）；`Visiting(session)` `:301`；私有 `Current(session)` `:381-384` | `Find` 只在 `sessions.IsInWorld(stall.Owner)` 时返回——不比对调用方，但旧代次摊位因不在世界而不可见，效果等同「只返回当前会话的摊位」 | **新增** `App/PrivateStore/PrivateStoreDepartureParticipant.cs:20-34`（比对 `stall.Owner == session` → `Withdraw` `:238-248`，并以 `PrivateStoreDepartureNotice` 通知来访者） | **变化**：原盘点「无清理步骤、断线不通知来访者」已不成立 |
| O11 | 专家商店 | `App/Sessions/ExpertStoreDomainService.cs:14` open、`:15` visitors、`:16` reserved | CharacterId | `HasOpenStore(CharacterId)` `:39-42`；`HasOpenStore(SelectedSessionIdentity)` `:44-47`；`FindOwned(session)` `:62-68`；`TryOpen` `:49-60`（`open.ContainsKey`）（`Abs/Sessions/ISessionPresence.cs:133,135`） | 按角色版否；按会话版与 `FindOwned` 是（`store.Owner == owner`） | `App/Sessions/ExpertStoreDepartureParticipant.cs:24-41` → `CloseOwned(exact)`；跨区 `TownTransitDomainService.cs:217` | 行号不变；清理入口改为离开参与者 |
| O12 | 安图恩攻坚招募／留席 | `App/Raids/AntonRaidDomainService.cs:37` raids、`:38` `Dictionary<CharacterId, Recruitment>` memberships、`:41` approvals | memberships 按 CharacterId；成员含会话与 `RejoinUntil` | `bool IsRecruitingMember(SelectedSessionIdentity)` `:52`＝私有 `Of(session)` `:167-169`；`RecruitmentChannel(session)` `:43-50`；`RejoinOffer(session)`（`AntonRaidDomainService.Rejoin.cs:32-41`）（`Abs/Raids/IAntonRaidDomainService.cs:12-13`） | `IsRecruitingMember` 是，且排除留席（`RejoinUntil is null`）；私有 `CanJoin` `:171-177` 用 `memberships.ContainsKey(applicant.CharacterId)`，按角色、含留席 | `App/Raids/AntonRaidLeaseDepartureParticipant.cs:16-20` → `Disconnected` 转留席（`Rejoin.cs:13-30`） | 清理入口改为离开参与者 |
| O13 | 婚房编辑／返回点 | `App/Marriage/HousingState.cs:17` editors、`:18` returns | 关系 Guid／会话 | `Edit` `:51`、`CanEdit` `:70`、`IsInside` `:48`、`ReturnFor` `:24` | 是 | `MarriageHousingDepartureParticipant`（`App/Marriage/MarriageHousingDepartureParticipant.cs:7-19`） | 不被任何准入判定方查询 |
| O14 | 光环组队传送邀请 | `App/Parties/AuraPartyTeleportDomainService.cs:15` pending、`:16` cooldowns | 队伍键 | `Find(CharacterId, long townVisit)` `:83`；`RemoveInvalid` `:72`；`Cancel` `:87` | 按 townVisit 间接校验 | **新增** `AuraPartyTeleportDepartureParticipant`（`App/Parties/AuraPartyTeleportDepartureParticipant.cs:24-35`） | 新增 `Find`／`Cancel` 与离开参与者；不被其他判定方查询 |
| O15 | 守护祭坛运行态 | `App/World/GuardianAltarRuntimeStore.cs:16` `Dictionary<CharacterId, GuardianAltarRuntime>` | CharacterId | `Find(CharacterId)` `:18`；`IsSelecting(session)`（`App/World/GuardianAltarDomainService.cs:63-64`） | `IsSelecting` 是 | 无；`PruneStaleSessions` `:69-75` 惰性 | 无变化 |
| O16 | 入场意图（选本窗口） | `App/World/DungeonEntryIntentDomainService.cs:11` `ConcurrentDictionary<CharacterId, OwnedIntent>` | CharacterId＋精确会话 | `Find(session)` `:19`；`Authorize` `:22`；`ClearExact` `:64` | 是 | 无 | 补记：被 `LuckyCharacterPlayerDomainService.cs:30` 当作「选本窗口内也算在城镇」的放行条件；被 `Proto/Game/GamePartyTransitionCommandHandler.cs:226` 当作 EPLP 离开的忽略条件 |
| O17 | 比武大会状态 | `App/World/TournamentDungeonDomainService.cs:31` | CharacterId | `Find(CharacterId)` `:47-53`（同时比对 `dungeonRuns.Find(characterId)?.RunId == state.RunId`） | 否 | 无；订阅 `DungeonParticipantLeft` `:237` | 不被准入判定方查询（入场自查见 P27） |

补充事实：
- 新会话选中之前，被替换的旧会话先在同一 CMD 里离开：`Proto/Game/SelectCharacter/Entry/SessionEntryCoordinator.cs:270-297`（注释「no selection follows an unfinished departure」；跨连接替换时 `finally` 中 `ReleaseExact`）。因此按角色键的占用在正常流程中不会与同角色的新会话并存，例外见 §7。
- `OnlineStateRegistry.Select` 每账号至多一条选中记录（`App/Users/OnlineStateRegistry.cs:146-165`）。

---

## §2 判定点表

列说明：「对象」写被查询的是当前会话自己还是他人，他人时注明手里是 `CharacterId` 还是 `SelectedSessionIdentity`；「事务」写判定是否在写单元／事务内；「暂存」＝是否依赖本事务暂存预留；「豁免」＝基于 run 身份等的豁免；「自身互斥」＝owner 对自身占用的互斥检查。

### 2.1 Application 层

| # | 位置 | 占用查询（调用表达式） | 拒绝结果 | 对象 | 事务 | 暂存／豁免／自身互斥 | 与原盘点差异 |
|---|---|---|---|---|---|---|---|
| P1 | `App/World/DungeonAdmissionDomainService.cs` `PrepareAsync` `:52-56` | `participation.Find(member.CharacterId) is not null && !permittedRaidTransfer`；`tower.IsInTower(member.CharacterId)`（`tower` 为 `IIllusionTowerDomainService`，`:17`）；`options.MirrorCatalog is not null && runs.Find(member.CharacterId) is not null`；豁免条件 `:52-53` `context.IsRaidChannel && options.RaidTransferFrom is { } source && runs.Find(member.CharacterId) is { Layout.Mode: DungeonRunMode.AntonRaid } current && current.RunId == source` | `DungeonEntryFailure.AlreadyInDungeon`＋`member.Slot`（`:56`） | 自己与队友；手里只有 `DungeonRunParticipant.CharacterId`（情侣副本、镜像另用 `sessions.Find(member.AccountId)` 取会话，`:60,65`） | 由调用方的入场事务承载（`ExecuteAsync`；塔经 `Execute` 要求事务）；本方法不断言 | 暂存：`participation.Find` 与 `IsInTower` 在写事务内读暂存；豁免：安图恩换图按 run 身份比较 | 行号不变 |
| P2 | `App/World/IllusionTower/IllusionTowerDomainService.cs` `EnterAsync` `:79`；`TryClaim` 失败 `:114-115` | `participation.Find(member.CharacterId) is not null \|\| IsInTower(member.CharacterId) \|\| ordinary.Find(member.CharacterId) is not null \|\| Pending.OrdinaryEntries.Contains(member.CharacterId)` | `"AlreadyInDungeon"`（无槽位） | 自己与队友，`TowerEntryMember.Session`（先 `sessions.IsInWorld(member)` `:78`） | 是（`Execute` 要求 `scope.Current`，`:47-51`） | 暂存：`Pending.OrdinaryEntries`；自身互斥：`IsInTower`、`TryClaim` | 无变化 |
| P3 | 同上 `TryReserveOrdinaryEntry` `:53-58`，调用方 `App/World/DungeonVisitDomainService.cs:139-140` | `IsInTower(x) \|\| participation.Find(x) is { Mode: not DungeonParticipationMode.Ordinary }` | `DungeonEntryFailure.AlreadyInDungeon`（无槽位） | 入场名单 `CharacterId` | 是（普通入场事务；写入 `Pending.OrdinaryEntries`） | 写入暂存预留，供 P2 读取 | 无变化 |
| P4 | `App/World/BossTower/BossTowerDomainService.cs` `EnterAsync` `:85-86`，随后 `admission.PrepareAsync` `:92`（即 P1） | `IsInTower(candidate.Session.CharacterId) \|\| ordinary.Find(candidate.Session.CharacterId) is not null \|\| participation.Find(candidate.Session.CharacterId) is not null` | `"AlreadyInDungeon"`＋`candidate.Slot`；P1 拒绝时转 `decision.Refusal`（`:93-94`） | 自己与队友，会话（先 `ValidSession` `:84`） | 是（`Execute`） | 自身互斥：`IsInTower`、`TryClaim` `:111-112`（失败抛异常） | 无变化 |
| P5 | `App/World/GuardianAltarDomainService.cs` `OpenAsync` `:52-56` | `runs.Find(session.CharacterId) is not null`；`participation.Find(session.CharacterId) is not null`；`onlineCharacters.StandingOf(session) is null`；`stores.HasOpenStore(session.CharacterId)`；`!parties.FindParty(...).IsVirtual` | 返回 `null` | 自己，会话 | 执行器内（`Writing` `:51`）；`state.Put` 走运行态存储的事务参与者，是否必在写单元内「待查」 | 无 | 行号不变 |
| P6 | `App/PrivateStore/PrivateStoreDomainService.cs` `OpenAsync` `:76-79`、`:93-94` | `expertStores.HasOpenStore(owner)`（按会话）；`townAreas.Find(owner.CharacterId)` 区域匹配；`stalls.TryGetValue(owner.CharacterId, out var existing) && sessions.IsInWorld(existing.Owner)` | `PrivateStoreRefusal.AlreadyOpen`（专家商店 `:77`、已有摊位 `:94`）／`NotHere`（`:76,79`）。协议映射 `Proto/Game/PrivateStore/GamePrivateStoreCommand.cs:259` | 自己，会话 | 否：执行器内直接写 `stalls`（`:95-96`，不随事务） | 自身互斥：已开摊位 | 行号不变 |
| P7 | `App/Sessions/ExpertStoreGameplayDomainService.cs` `OpenAsync` `:22-25`、`:33` | `Standing(owner)`；`parties.KeyOf(owner.CharacterId).Kind == PartyKeyKind.Real`；`privateStores.Find(owner.CharacterId) is not null`；`stores.HasOpenStore(owner.CharacterId)`；`stores.TryOpen(...)`（内部 `open.ContainsKey`，`ExpertStoreDomainService.cs:54`） | `ExpertStoreRejection.InvalidState` | 自己，会话 | 否：`Proto/Game/ExpertJobs/ExpertStoreSlice.cs:139` 直接调用，未进写单元 | 自身互斥：`TryOpen` | 无变化 |
| P8 | 同上 `EnterAsync` `:43-52`、`CanVisit` `:87-88` | 只查 L（来访者与店主同区，`Standing`） | `InvalidState` | 自己与店主（店主取自 `stores.In(area)` 的快照会话） | 否 | `stores.Enter` 自身检查 `IsCurrent`／reserved | 行号变化（原 `:43-49,83-84`） |
| P9 | `App/Characters/CareerChangeDomainService.cs` `ChangeAsync` `:38-41` | `town.Find(session.CharacterId)?.Session != session`；`dungeons.Find(session.CharacterId) is not null`；`pvp.FindSeated(session.CharacterId) is not null`；`trade.Find(session) is { Accepted: true }` | `CareerChangeStatus.WrongPlace`（前三项）／`Trading` | 自己，会话 | 是（`:28-29` 要求 `transactions.Current`） | 无 | 无变化 |
| P10 | `App/Pvp/StreetAssaultInvitationDomainService.cs` `InviteAsync` `:28-36`；`EligibleTownMember` `:87-91`；`IsUsable` `:83-85`、`CanAcceptAsync` `:53-56` 复用同一判定 | `active.ContainsKey(inviter) \|\| active.ContainsKey(invitee)`；`towns.Find(...) is { SharesTownPresence: true, Area.Instance: 0, VisitId: > 0 }`；`parties.KeyOf(session.CharacterId).Kind != PartyKeyKind.Real`；`!rooms.IsSeated(session.CharacterId)`；`trades.Find(session) is null` | 返回 `false`；已发出的邀请在条件不再满足时由每秒扫描 `RemoveInvalid` 关闭 | 自己与对方，均为会话（`Proto/Game/Party/PeerStreetAssaultCommands.cs:16,18` 由 `TryGetInWorld` 取得） | 是（`PeerStreetAssaultCommands.cs:19-21` `units.WriteAsync`） | 自身互斥：`active.ContainsKey` | 行号微调；`Enabled` 来源变化 |
| P11 | `App/Pvp/StreetAssaultBattleDomainService.cs` `Open` `:25-29` | `Find(invitation.Inviter) is not null \|\| Find(invitation.Invitee) is not null`；双方 `towns.Find(...) is { SharesTownPresence: true }`、同区、站位会话等于邀请会话 | 返回 `null` | 双方，会话 | 是（`PeerStreetAssaultCommands.cs:52-59`；`Stage` 要求可写事务 `:127-133`） | 自身互斥 | 行号微调 |
| P12 | `App/Trade/PlayerTradeDomainService.cs` `CanInviteAsync` `:71-74`、`Invite` `:79`、`CanAcceptAsync` `:86-88`、`Accept` `:93`、`IsUsable` `:165-167`、`CanMeet` `:190-194` | `Find(actor) is null && Find(target) is null`；`CanMeet`：账号不同、双方 `IsInWorld`、`towns.Find(...).Session` 等于会话、`channels.AreOnSameChannel(left, right)` | 协议回 `TradePeerReply(0x000A,[0,19,…])`（`Proto/Game/Party/PeerTradeCommands.cs:28-31`）；接受失败关交易并发 `Refused`（`:50-56`） | 双方，会话（`TryGetInWorld`） | `CanInviteAsync`／`CanAcceptAsync` 在只读单元（`:25-27,50-51`）；`Invite`／`Accept` 在单元外、执行器内立即写 | 自身互斥：任一方已有交易 | **改动**：同频道改为 `ISameChannelDomainService`（spec-004） |
| P13 | `App/Pvp/PvpRoomDomainService.cs` `CreateAsync` `:110-121`；`Admit` `:408-410` | `channel.IsPvp`（`:112`）；`pending.FindSeated(owner.CharacterId) is not null`；`InParty(owner.CharacterId)`（`:1000`，`parties.KeyOf(...).Kind == PartyKeyKind.Real`） | `PvpRoomRefusal.NotDuelChannel`／`AlreadySeated`／`InParty`；`Admit` 另有 `RoomMissing`（练习房） | 自己，会话；查询按 `CharacterId` | 是（`Proto/Game/PvpRoom/PvpRoomCommands.cs:198` `units.WriteAsync`） | 读暂存 `pending`；自身互斥 | 无变化 |
| P14 | 同上 `InviteAsync` `:353-360` | `invitee` 须 `IsInWorld`、同监听端口（`:353-355`）；`pending.FindSeated(invitee.CharacterId)`；`InParty(invitee.CharacterId)`；`lobby.ReadyOn(...)` 须含被邀者（O6 作前提） | `TargetUnavailable`／`TargetSeated`／`TargetInParty`／`TargetNotInLobby` | 他人，会话（`Proto/Game/Party/PartyProtocolCommands.cs:293` `TryGetInWorld`）；查询按 `CharacterId` | 是 | 读暂存；自身互斥 | 行号微调 |
| P15 | `App/Pvp/PvpRoomDomainService.Matchmaking.cs` `CancelAsync` `:125`、`WaitingCountsAsync` `:141`、`CanQueue` `:201-203` | `pending.FindSeated(session.CharacterId)?.Snapshot.IsMatchmaking == true`；`!InParty(...) && !IsSeated(...)`；`online.StandingOf(session) is not null && !InParty(...) && pending.FindSeated(...) is null` | 取消返回 `false`；计数跳过；不入队 | 自己与队列中他人（`ticket.Session`） | 写入口是；计数只读 | 自身互斥 | 行号：`:141` 处为 `WaitingCountsAsync` |
| P16 | `App/Raids/AntonRaidDomainService.cs` `Create` `:71-76`；`Request` `:93-101`；`Respond` `:120-124`；`CanJoin` `:171-177`；`Rejoin`（`AntonRaidDomainService.Rejoin.cs:43-57`） | `RecruitmentChannel(leader.Session)`（L：站在攻坚城镇）；`Of(leader.Session) is { CanEdit: false }`；`CanJoin`：`raid.CanEdit`、双方 `RecruitmentChannel`、`!memberships.ContainsKey(applicant.CharacterId)`、容量、账号不重；K 不拒绝而是 `ExitOrdinaryParty` `:179-182` | `AntonRaidRecruitmentResult.Refused`；`Request` 返回 `null` | 自己与申请方／队长，会话；`CanJoin` 的成员检查按 `CharacterId` | 执行器内（`Writing`），协议直接调用（`Proto/Game/AntonRaid/AntonRaidCommand.cs:98`），未见写单元 | 自身互斥：`memberships`、`Of` | 无变化 |
| P17 | `App/Guilds/GuildPartyTeleportDomainService.cs` `PrepareAsync` `:30-45`；`App/Parties/AuraPartyTeleportDomainService.cs` `OpenAsync` `:24-27` | `party.IsVirtual \|\| party.IsLeased \|\| 非队长 \|\| 成员 < 2`；`online.StandingOf(leader) is not { SharesTownPresence: true }`；每个成员 `sessions.TryGetInWorld(member.CharacterId, …)`、`sameChannel.AreOnSameChannel(leader, session)`、同区；光环侧 `pending.ContainsKey(party.Key)`、冷却 | `GuildPartyTeleportRefusal.PartyLeaderRequired`／`PartyNotTogether` 等；光环返回 `null` | 自己与队员，队员用 `TryGetInWorld` 取得会话 | 待查 | 光环自身互斥：`pending` | **改动**：成员同频道由 `ListenerPort` 相等改为 `ISameChannelDomainService.AreOnSameChannel`（`:42`）；不查任何活动占用 |
| P18 | `App/World/TownTransitDomainService.cs` `RefuseCrossingAsync` `:35-73` | 无占用查询（家园、公会大厅事实） | `TownCrossingRefusal` | 自己 | — | — | 行号变化（原 `:56-65`）；仍不入表 |
| P19 | `App/ExpertJobs/ExpertJobDomainService.cs` 放弃专职 `:74` | `dungeons.Find(session.CharacterId) is not null` | `ExpertJobGiveUpRejection.InvalidState` | 自己 | 是（`:72` 要求事务） | 无 | 无变化 |
| P20 | `App/ExpertJobs/ExpertJobProductionOperations.cs` `:70`、`:115`、`Context` `:203` | `stores.HasOpenStore(owner)`（`owner` 为 `CharacterId`）；`dungeons.Find(owner) is not null` | `ExpertJobProductionRejection.InvalidState` | 自己（`owner == actor.CharacterId` `:203`） | 是（`:201-202`） | 无 | 无变化 |
| P21 | `App/ExpertJobs/EnchanterStoreOperations.cs:111`、`DisjointerOperations.cs:103` | `stores.HasOpenStore(session)`（按会话）＋L | `ExpertMachineMaintenanceRejection.InvalidState` | 自己 | 待查 | 无 | 无变化 |
| P22 | 只问 F：`App/Inventory/EquipmentEmancipateDomainService.cs:104`；`AvatarTreatmentDomainService.cs:20`；`InventoryExpansionDomainService.cs:152`；`CargoTransferDomainService.cs:23`；`AvatarConversionDomainService.cs:25`；`App/Events/LuckyCharacterPlayerDomainService.cs:28`；`App/Characters/CharacterItemUseDomainService.cs:62` | 均为 `participation.Find(session.CharacterId)`（`CharacterItemUse` 为 `participation.Find(character)`） | `EquipmentEmancipateRejection.NotInTown`；`AvatarTreatmentRejection.InvalidRequest`；扩容 `CurrentAsync` 返回 false；`ItemMoveRefusal.ItemCannotOccupySlot`；`AvatarConversionRejection.NoSession`；`LuckyCharacterBurningError.OutsideTown`；`ItemUsePlace.Dungeon`（不是拒绝，是场所判定） | 自己；`CharacterItemUse.PlaceAsync(CharacterId)` 手里只有角色（调用方 `CargoTransportStoneDomainService.cs:37` 传 `session.CharacterId`） | `AvatarConversion` 要求事务（`:24`）；其余待查 | 无 | 无变化；补记 `LuckyCharacter` `:30-32` 另用 O16 入场意图放行「选本窗口」 |
| P23 | `App/Inventory/NpcShopDomainService.cs` `:39-43` | `bossTower.Find(session) is not null` → `bossTower.CanShop(...)`；否则 `participation.Find(session.CharacterId) is not null \|\| onlineCharacters.StandingOf(session) is null` | `NpcShopRejection.ShopUnavailable` | 自己 | 待查 | `bossTower.Find` 在写事务内有登记副作用（O3） | 无变化 |
| P24 | `App/Inventory/ItemUseEffectDomainService.cs:96` | `rule.SummonsApc && participation.Find(session.CharacterId)?.Mode == DungeonParticipationMode.BossTower` | `ItemUsability.PlaceNotAllowed` | 自己 | 待查 | 无 | 无变化 |
| P25 | `App/Marriage/GrowthCapsules.cs:19` | `onlineCharacters.StandingOf(actor) is null \|\| runs.Find(actor.CharacterId) is not null` | `-6`／`-7`／`-8`（按动作） | 自己 | 待查 | 无 | 无变化 |
| **P26（新增）** | `App/Inventory/TeleportConsumableDomainService.cs:22` | `runs.Find(session.CharacterId) is not null`＋`StandingOf(session)`／`PositionOf(session)` 为空 | `ItemUsability.CharacterStateUnavailable` | 自己 | 待查 | 无 | 基线已存在（`e147abefe` 同行），原盘点未列；第七种「在副本中」拼法（只问 run） |
| **P27（新增）** | 各 run 种类入场引擎在 `admission.ExecuteAsync`（即 P1）之前的预检：`App/World/AltarDungeonEngine.cs:44`、`GoldSilverHornDomainService.cs:33`、`SealedTreasureDomainService.cs:26`、`SouthernDaleDomainService.cs:37`、`DarkElfRuinsDomainService.cs:63`、`HerasDungeonDomainService.cs:25`、`LostLandDungeonDomainService.cs:39`、`TournamentDungeonDomainService.cs:64`、`GuardianAltarDomainService.cs:94`、`GiantDragonDomainService.cs:29-31` | `runs.Find(x.CharacterId) is not null`（巨龙为 `runs.Find(member.CharacterId) is { } previous && !(Intent.Kind == OrdinaryRechallenge && previous.IsSettled)`） | `DungeonEntryFailure.AlreadyInDungeon`；只有巨龙带 `member.Slot`，其余不带槽位 | 入场名单 `CharacterId`（巨龙、暗精灵另用 `TryGetInWorld`／`sessions.Find` 取会话） | 入场事务内（待逐处确认） | 巨龙：按意图种类与 `IsSettled` 的豁免 | 基线已存在，原盘点未列 |
| **P28（新增）** | `App/World/GuardianAltarDomainService.cs` `ChangeAsync` `:317`（`BuyAsync`／`SetSlotAsync`／`ExchangeSlotsAsync` 经此）、`ResetStarsAsync` `:337`、`ClaimAchievementAsync` `:345` | `!IsSelecting(session) \|\| runs.Find(session.CharacterId) is not null` | 返回 `null` | 自己 | 执行器内（`Writing`），待查 | 祭坛自身（O15）选择窗口 | 基线已存在，原盘点未列 |

### 2.2 Protocol 层

| # | 位置 | 占用查询（调用表达式） | 拒绝结果 | 对象 | 事务 | 暂存／豁免／自身互斥 | 与原盘点差异 |
|---|---|---|---|---|---|---|---|
| Q1 | `Proto/Game/Party/PartyProtocolCommands.cs` `GameRequestPeerCommandHandler.HandleAsync` `:212` | `rooms.IsSeated(inviter.CharacterId) \|\| rooms.IsSeated(target.CharacterId)`（在 `IsInWorld` 检查 `:220` 之前） | `PartyRefusalCode.Refused`（0x13，`RefuseWithAsync` `:216`） | 自己与他人；他人 `target` 由 `sessions.TryGetInWorld(message.TargetWireUserId, …)` `:203` 取得会话；查询按 `CharacterId` | 否：type 0 路径无 `units.WriteAsync`，组队写入 `parties.RequestInvite` 也在单元外（`Document/PvpDuel.md:77-79` 记载此窗口） | 无 | 无变化 |
| Q2 | 同上 `:220-226` | `PartyCharacterProjection.TryCapture(inviter/target, townAreas, …)`（L） | `PartyFailureReason.NotStandingInTown` | 双方会话 | 否 | 无 | 无变化 |
| Q3 | 同上 `InviteAsync` `:243-255` | `raids.IsRecruitingMember(inviter) \|\| raids.IsRecruitingMember(target)`；双方都是成员则转招募小队邀请 `:250-254`；`raids.IsPreparing(inviter)` 转 `PrepareSquad` | `PartyFailureReason.RaidRecruiting` | 双方会话 | 否 | 无 | 无变化 |
| Q4 | 同上 `:261` `PartyRunAdmission.Refusal`（定义 `:506-513`，注释 `:498-505`） | `runs.Find(first.CharacterId) is not null \|\| runs.Find(second.CharacterId) is not null` | `PartyFailureReason.NotStandingInTown` | 双方，`PartyCharacterSnapshot.CharacterId` | 否 | 无 | 行号微调；注释仍称今天不可达 |
| Q5 | 组队应答 `GameResponsePeerCommandHandler` `:388`、`:396-404`、`:416-433` | 同 Q1（`rooms.IsSeated`）、Q3（`raids.IsRecruitingMember`）、Q2（`TryCapture`）、Q4（`PartyRunAdmission.Refusal(runs, inviteeCharacter, inviterCharacter)`） | 同上（`PartyRefusalCode.ForAcceptance`） | 双方；`inviter` 由 `TryGetInWorld` `:378` 取得会话 | 否 | 无 | 行号微调 |
| Q6 | 队伍设置 `GameSetPartyInfoCommandHandler` `:540-543`、`PrepareRaidSquad` `:566-570` | `raids.IsRecruitingMember(session)`；`IsPreparing`／`IsLeased` | `RaidRecruiting`／`CallerNotCurrent` | 自己 | 否 | 无 | 行号微调 |
| Q7 | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs` 离队／踢人／转队长 `:383-403` | `raids.IsRecruitingMember(caller)`（另 `:370` `IsPreparing`） | `RaidRecruiting`（`RefuseAsync` `:389`） | 自己 | 否（判定在单元外） | 无 | 行号微调 |
| Q8 | 同上 `:406-416`；`PartyStandsInADungeon` `:457-458` | `candidates.Any(candidate => participation.Find(candidate.CharacterId) is not null)`，候选由 `LocatePartyOf` `:335-355` 收集（调用者、目标、`TryGetInWorld` 取得的在线队员） | `PartyFailureReason.NotStandingInTown`（踢人） | 自己与他人，均为当前会话；查询按 `CharacterId` | 否 | 无 | 行号微调 |
| Q9 | `Proto/Game/Party/PeerTradeCommands.cs:17-36,45-61` | 委托 P12；应答侧 `trades.Find(actor) is not { Accepted: false } trade` `:46` 为 owner 自身流程 | 见 P12 | 双方会话 | 见 P12 | — | 无变化 |
| Q10 | `Proto/Game/Party/PeerStreetAssaultCommands.cs:14-34,44-59` | 委托 P10／P11 | 邀请失败发中文通知 `:23-25`；应答失败关窗 | 双方会话 | 是 | — | 原盘点写「只记日志／关窗」，邀请失败实际会发通知 |
| Q11 | `Proto/Game/RecoverStamina/RecoverStaminaSlice.cs` `RecoverAsync` `:149-153` | `participation.Find(session.CharacterId) is not null` | 返回码 4 | 自己 | 是（`:110` `units.WriteResultAsync`） | 无 | 无变化 |
| Q12 | `Proto/Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs:40`、`:42-45` | 使用须 `runs.Find(actor.CharacterId) is { } run`（前提，要求在 run）；登记／移除／租用／取消须 `participation.Find(actor.CharacterId) is null` | 0x22（`:51-52`） | 自己 | 判定在 `switch` 守卫，先于 `units.WriteAsync` | 无 | 补记 `:40` 是「要求在副本」的前提，不是冲突 |
| Q13 | `Proto/Game/InventorySort/GameSortItemCommand.cs:45-47` | 仓库空间时 `participation.Find(session.CharacterId) is not null` | 无结果（`new Outcome(null)`） | 自己 | 是（`:39` `units.WriteAsync`） | 无 | 无变化 |
| Q14 | `Proto/Game/AccountStriker/AccountStrikerSelectSlice.cs:62-64` | `dungeons.Find(session.CharacterId) is not null` | `AccountStrikerSelectRefusal` | 自己 | 否（先于 `:70` 的写单元） | 无 | 无变化 |
| Q15 | `Proto/Game/UseStackable/GameUseStackableCommand.cs:127` | `rooms.FindSeated(session.CharacterId) is { IsPractice: true }` | `ItemUseStatus.PlaceNotAllowed` | 自己 | 是（`UseAsync` 持 `CommandWorkUnit`） | 无 | 无变化 |
| Q16 | `Proto/Game/PrivateStore/GamePrivateStoreCommand.cs` `EnterAsync` `:172-175` | 店主 `sessions.TryGetInWorld(ownerWireId, …)`、`storeQuery.Find(owner.CharacterId) is not { Displayed: true }`；来访者 `townAreas.Find(visitor.CharacterId)` 与摊位同频道同区；不查来访者自身占用 | `PrivateStoreRefusal.NoSuchStore` | 店主（他人）会话 | 读取在只读单元 `:176-177` | 无 | 行号变化（原 `:176-179`） |
| Q17 | `Proto/Game/ExpertJobs/ExpertStoreSlice.cs:118-145` | 开店／进店委托 P7／P8；关店分支 `:130` `!stores.HasOpenStore(actor) && stores.Leave(actor)`（按会话，owner 内部分派） | `ExpertStoreRejection` | 自己 | 否 | — | 无变化 |
| **Q18（新增）** | `Proto/Game/TutorialLevelUp/TutorialLevelUpSlice.cs:138` | `runs.Find(session.CharacterId) is null`（要求在 run） | 记日志并拒绝 | 自己 | 待查 | 无 | 原盘点未列；是「要求处于活动」的前提，不是冲突 |
| **Q19（新增）** | `Proto/Game/GamePartyTransitionCommandHandler.cs:223-227`（EPLP 离开） | `returning.Any(x => entryIntents.Find(x.Session) is not null)`（O16，非祭坛／守护祭坛时） | 静默返回 | 自己与回城队员，会话 | 否 | 无 | 原盘点未列；属副本离场流程内部 |

---

## §3 补漏检索与归类

检索范围：`Server/src/Dfo.Server.Application`、`Server/src/Dfo.Server.Protocol`。方法：`grep` 加按构造参数类型解析变量名的脚本（`IDungeonRun*DomainService` 全部子接口的 `.Find(<角色>)`）。

### 3.1 按角色／会话的占用查询方法

| 方法 | 调用点 | 归类 |
|---|---|---|
| `IsInTower(` | `App/World/DungeonAdmissionDomainService.cs:54` | 准入 P1 |
| | `App/World/IllusionTower/IllusionTowerDomainService.cs:56,79`；`BossTowerDomainService.cs:85` | 准入 P3、P2、P4（自身） |
| | `Proto/Game/Party/TowerRunKind.cs:63,98` | 塔适配器，owner 内部 |
| | `Proto/Game/Party/TowerPartyDeparture.cs:83` | 清理／离开（投影回城前确认塔已不再持有） |
| `HasOpenStore(CharacterId)` | `App/World/GuardianAltarDomainService.cs:54` | 准入 P5 |
| | `App/Sessions/ExpertStoreGameplayDomainService.cs:24` | 准入 P7 |
| | `App/ExpertJobs/ExpertJobProductionOperations.cs:70,115` | 准入 P20 |
| | `App/Sessions/SessionAdjacentEntryDomainService.cs:51` | 投影内容（入场状态） |
| `HasOpenStore(SelectedSessionIdentity)` | `App/PrivateStore/PrivateStoreDomainService.cs:77` | 准入 P6 |
| | `App/ExpertJobs/EnchanterStoreOperations.cs:111`、`DisjointerOperations.cs:103` | 准入 P21 |
| | `Proto/Game/ExpertJobs/ExpertStoreSlice.cs:130` | owner 内部（关店分派） |
| `IsSeated(` | `App/Pvp/StreetAssaultInvitationDomainService.cs:91` | 准入 P10 |
| | `App/Pvp/PvpRoomDomainService.Matchmaking.cs:141`（内部 `IsSeated`） | 准入 P15 |
| | `Proto/Game/Party/PartyProtocolCommands.cs:212,388` | 准入 Q1、Q5 |
| `FindSeated(` | `App/Characters/CareerChangeDomainService.cs:39` | 准入 P9 |
| | `App/Pvp/PvpRoomDomainService.cs:120,356,409`；`Matchmaking.cs:125,203` | 准入 P13、P14、P15（自身） |
| | `App/Pvp/PvpRoomDomainService.cs:558,830,980` | owner 内部（离座、房内动作） |
| | `App/Pvp/PvpRoomDepartureParticipant.cs:53` | 清理／离开 |
| | `App/Pvp/PvpTotalMatchTeamDomainService.cs:74`、`App/Pvp/PvpSkillEditPolicy.cs:27` | 分派：按是否在房选择规则（在房用房间规则，否则要求在城镇）；编号 **P29**（新增，按活动分支而非拒绝） |
| | `Proto/Game/UseStackable/GameUseStackableCommand.cs:127` | 准入 Q15 |
| | `Proto/Game/PvpBattle/PvpBattleCommands.cs:123,139,184`、`Proto/Game/PvpRoom/PvpRoomCommands.cs:163` | owner 内部（决斗流程） |
| | `Proto/Game/PvpDailyMission/PvpDailyHealthReport.cs:95` | 投影内容／记录 |
| | `Proto/Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs:39,62` | 投影内容 |
| `IsRecruitingMember(` | `Proto/Game/Party/PartyProtocolCommands.cs:243,250,398,427,540` | 准入 Q3、Q5、Q6 |
| | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs:383` | 准入 Q7 |
| | `Proto/Game/AntonRaid/AntonRaidCommand.cs:104,145` | owner 内部（攻坚自身命令：离开目标解析、领券前提） |
| `participation.Find(` 等 `IDungeonParticipationDomainService.Find` | P1、P2、P3、P4、P5、P9、P19、P20、P22（7 处）、P23、P24；Q8、Q11、Q12、Q13、Q14 | 准入 |
| | `App/World/DungeonParticipationDomainService.cs`、`DungeonRunStore.Entry.cs:134`、塔 `TryClaim`／`Release` | owner 内部 |
| | `Proto/Game/Dungeons/DungeonLocator.cs:55`（及 `LocateParty`） | 分派／路由；调用方 `GamePartyTransitionCommandHandler.cs:133`、`GameMapLoadingCommandHandler.cs:106,171`、`GameMonsterDeathCommandHandler.cs:106`、`GroundPickup/GameGetItemCommandHandler.cs:103`、`CharacterDeath/GameCharacterDeathCommandHandler.cs:85`、`CharacterDeath/GameUseRevivalCoinCommandHandler.cs:32`、`QuestCompletion/GameFinishQuestCommand.cs:252`、`DungeonSelection/DungeonSelectionCommandPhases.cs:34,202`、`Creatures/CreatureRuntimeDelivery.cs:178`（`Resolve` 也被 `Creatures/RenameCreatureHandler.cs:81` 调用，**新增**） |
| | `Proto/Game/WeeklyAttendance/WeeklyAttendanceSlice.cs:146`；`App/Characters/CharacterCurrentStateQueryDomainService.cs:67`；`App/Effects/ReplayStateDomainService.cs:173` | 投影内容（后两处为原盘点未列） |
| run `.Find(CharacterId)` 用于拒绝 | P1 `:53,55`；P2 `:79`；P4 `:85`；P5 `:52`；P25；P26；P27（10 处）；P28（3 处）；Q4 `:510`；Q12 `:40`（前提）；Q18 `:138`（前提） | 准入 |
| run `.Find(CharacterId)` 其他 | `App/World/DungeonRunDepartureParticipant.cs:34` | 清理／离开 |
| | `Proto/Game/DungeonTownReturnProjection.cs:21`、`LevelUpTicket/LevelUpTicketSlice.cs:143`、`App/Characters/CharacterVisibleSessionDomainService.cs:30` 等 | 投影内容／路由 |
| | `App/Inventory/EquipmentRepairDomainService.cs:72`、`MaterialConsumptionDomainService.cs:45`、`App/World/DungeonEntranceDomainService.cs:29` 等约 60 处 | run 内部流程（在 run 内按 run 状态判定，不是活动冲突） |
| `trades.Find(` | `App/Characters/CareerChangeDomainService.cs:41` | 准入 P9 |
| | `App/Pvp/StreetAssaultInvitationDomainService.cs:91` | 准入 P10 |
| | `App/Trade/PlayerTradeDomainService.cs:73,79` | 准入 P12（自身） |
| | `App/Trade/PlayerTradeDepartureParticipant.cs:16` | 清理／离开 |
| | `Proto/Game/Party/PeerTradeCommands.cs:46`、`Proto/Game/Trade/GameSetTradeStateCommandHandler.cs:26`、`Proto/Game/MoveItemSpace/GameMoveTradeItem.cs:21` | owner 内部（交易流程） |
| `privateStores.Find(`／`storeQuery.Find(` | `App/Sessions/ExpertStoreGameplayDomainService.cs:24` | 准入 P7 |
| | `Proto/Game/PrivateStore/GamePrivateStoreCommand.cs:172` | 准入 Q16（查店主） |
| | `App/PrivateStore/PrivateStoreDepartureParticipant.cs:21` | 清理／离开 |
| 街决斗 `invitations.Find(`／`battles.Find(` | `App/Pvp/StreetAssaultDepartureParticipants.cs:19,28,49` | 清理／离开 |
| | `Proto/Game/StreetAssault/StreetAssaultBattleCommands.cs:66` | owner 内部 |
| 安图恩 `Of(` | 私有，只在 `AntonRaidDomainService` 内（`:52,64,72,75,93-94,180` 附近、`Rejoin.cs:17`） | owner 内部（P16） |
| 入场意图 `entryIntents.Find(` | `App/Events/LuckyCharacterPlayerDomainService.cs:30` | 准入 P22 的放行条件 |
| | `Proto/Game/GamePartyTransitionCommandHandler.cs:226` | Q19（副本离场流程内部） |
| | `Proto/Game/AntonRaid/AntonRaidCommand.cs:112`、`AntonRaidRewardCommands.cs:155`、`DungeonEntry/SelectDungeonCommandPhases.cs:57,65`、`App/World/CycleDungeonEntryDomainService.cs:24,51,59`、`App/Guilds/GuildDungeonDomainService.cs:89` | owner 内部（入场流程） |
| 大厅 `lobby.ReadyOn(` | `App/Pvp/PvpRoomDomainService.cs:358` | 准入 P14 的前提 |
| | `App/Sessions/SessionAdjacentEntryDomainService.cs:69`、`App/Sessions/SelectCharacterLifecycleServices.cs:87,116`、`Proto/Game/PvpRoom/PvpRoomProjection.cs:470` | 投影内容 |
| `tournaments.Find(` | `Proto/Game/Tournament/TournamentRewardSweepService.cs:31`、`GameTournamentRewardCommand.cs:31` | owner 内部 |

### 3.2 Protocol 层注入占用 owner 的类型（结构守护许可清单用）

脚本按构造参数类型列出 76 个文件（`IDungeonParticipationDomainService`、两塔、`IDungeonRun*`、`IPvpRoom*`、`IPvpLobby*`、`IPlayerTrade*`、`IStreetAssault*`、`IPrivateStore*`、`IExpertStore*`、`IAntonRaid*`、`IAuraPartyTeleport*`、`IGuardianAltar*`、`IDungeonEntryIntent*`、`ITournamentDungeon*`）。按用途分组：

**A. 用于准入拒绝（迁移对象）**

| 类型 | 注入的 owner | 用途 |
|---|---|---|
| `Game/Party/PartyProtocolCommands.cs`（`GameRequestPeerCommandHandler` `:163-169`、`GameResponsePeerCommandHandler` `:334-`、`GameSetPartyInfoCommandHandler` `:515-`） | `IDungeonRunQueryDomainService`、`IPvpRoomDomainService`、`IAntonRaidDomainService`、`IPlayerTradeDomainService`、`IStreetAssaultInvitationDomainService`、`IStreetAssaultBattleDomainService`、`IPvpLobbyDomainService` | 拒绝：Q1～Q6（`rooms`、`raids`、`runs`）；交易、街决斗、决斗房邀请经 Application 判定方（Q9、Q10、P14） |
| `Game/GamePartyTransitionCommandHandler(.Stages).cs` | `IDungeonParticipationDomainService`、两塔、`IDungeonRunDepartureDomainService`、`IAntonRaidDomainService`、`IGuardianAltarDomainService`、`IDungeonEntryIntentDomainService` | 拒绝：Q7、Q8；同时用于分派（`DungeonLocator`）与离场流程（Q19） |
| `Game/RecoverStamina/RecoverStaminaSlice.cs` | `IDungeonParticipationDomainService` | 拒绝 Q11 |
| `Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs` | `IDungeonParticipationDomainService`、`IDungeonRunQueryDomainService` | 拒绝 Q12（`runs` 为前提并作为参数传入） |
| `Game/InventorySort/GameSortItemCommand.cs` | `IDungeonParticipationDomainService` | 拒绝 Q13 |
| `Game/AccountStriker/AccountStrikerSelectSlice.cs` | `IDungeonParticipationDomainService` | 拒绝 Q14 |
| `Game/UseStackable/GameUseStackableCommand.cs` | `IPvpRoomQueryDomainService` | 拒绝 Q15 |
| `Game/PrivateStore/GamePrivateStoreCommand.cs` | `IPrivateStoreDomainService`、`IPrivateStoreQueryDomainService` | 拒绝 Q16（查店主摊位）；其余为 owner 自身命令 |
| `Game/TutorialLevelUp/TutorialLevelUpSlice.cs` | `IDungeonRunQueryDomainService` | 前提拒绝 Q18 |

**B. 分派／路由（按所在副本或塔选择处理方）**：`Game/Dungeons/DungeonLocator.cs`、`Game/Party/TowerRunKind.cs`、`Game/GameMapLoadingCommandHandler.cs`、`Game/GameMonsterDeathCommandHandler.cs`、`Game/GroundPickup/GameGetItemCommandHandler.cs`、`Game/CharacterDeath/GameCharacterDeathCommandHandler.cs`、`Game/CharacterDeath/GameUseRevivalCoinCommandHandler.cs`、`Game/DungeonSelection/GameDungeonSelectionCommands.cs`（及 `DungeonSelectionCommandPhases.cs`）、`Game/QuestCompletion/GameFinishQuestCommand.cs`、`Game/DungeonEntry/GameSelectDungeonCommand.cs`、`Game/TowerReturnCommands.cs`、`Game/DungeonReturnTimerCommands.cs`。

**C. 投影内容**：`Game/WeeklyAttendance/WeeklyAttendanceSlice.cs`、`Game/Creatures/CreatureRuntimeDelivery.cs`、`Game/Creatures/RenameCreatureHandler.cs`、`Game/PvpTotalMatchTeam/PvpTotalMatchCandidateProjection.cs`、`Game/PvpChannelInfo/PvpLobbyEntryParticipant.cs`、`Game/PvpDailyMission/PvpDailyHealthReport.cs`、`Game/PvpDailyMission/PvpDailyWinPoseReport.cs`、`Game/PvpRoom/PvpRoomProjection.cs`、`Game/DungeonTownReturnProjection.cs`、`Game/LevelUpTicket/LevelUpTicketSlice.cs`、`Game/Dungeons/DungeonPartyRecipients.cs`、`Game/DungeonClearCommandProjection.cs`、`Game/CardReward/DungeonCardSelectionProjection.cs`、`Game/RoomMechanisms/RoomMechanismProjection.cs`、`Game/SaoTowerProjection.cs`、`Game/AltarTransitionProjection.cs`、`Game/Altar/AltarProjection.cs`、`Game/GuardianAltar/GuardianAltarProjection.cs`、`Game/QuestProgress/MirrorQuestNotifications.cs`、`Game/AntonRaid/AntonRaidProjection.cs`、`AntonRaidCombatProjection.cs`、`AntonRaidRewardProjection.cs`、`Game/ExpertJobs/ExpertStoreProjection.cs`、`Game/PrivateStoreArrival.cs`。

**D. owner 自身命令／run 内部流程（不涉及其他活动的准入）**：`Game/Trade/*`（`GameSetTradeStateCommandHandler.cs`、`TradeRegistration.cs`）、`Game/MoveItemSpace/GameMoveItemSpaceCommand.cs`（`GameMoveTradeItem.cs`）、`Game/StreetAssault/StreetAssaultBattleCommands.cs`、`Game/Party/StreetAssaultInvitationSlice.cs`、`Game/PvpRoom/PvpRoomCommands.cs`、`Game/PvpBattle/PvpBattleCommands.cs`、`PvpBattleDeadlines.cs`、`Game/PvpMatchmaking/PvpMatchmakingCommands.cs`、`Game/PvpTotalMatchTeam/PvpTotalMatchTeamCommands.cs`、`Game/ExpertJobs/ExpertStoreSlice.cs`（委托 P7／P8）、`DisjointMachineSlice.cs`、`EnchanterStoreSlice.cs`、`Game/AntonRaid/AntonRaidCommand.cs`、`AntonRaidDeadlines.cs`、`AntonRaidPhaseRewardSubscriber.cs`、`AntonRaidRewardCommands.cs`、`Game/GuardianAltar/GameGuardianAltarCommand.cs`、`GuardianAltarDeadlines.cs`、`Game/GuildContents/AuraPartyTeleportSlice.cs`、`GameGuildPartyTeleportCommand.cs`、`Game/Tournament/*`、`Game/Altar/AltarDeadlines.cs`、`GameAltarCommands.cs`、`Game/CardReward/GameCardCommandHandler.cs`、`Game/DungeonClear/GameBossDieCheckCommandHandler.cs`、`GameSetPlayResultCommandHandler.cs`、`Game/StateSynchronization/GamePremiumServiceUsageReportCommand.cs`、`LostLandCompletionCommands.cs`、`LostLandFeverCommands.cs`。

已存在的相关结构守护：`Server/tests/Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonOwnerRoutingSourceTests.cs:281` 扫描 Protocol 源码，`ParticipationLookup` 规则只许可 7 处（`AccountStrikerSelectSlice.HandleAsync` `:84`、`WeeklyAttendanceSlice.ComposeAsync` `:126`、`GameGuildVolunteerCommandHandler.HandleAsync` `:166`、`DungeonLocator.Locate` `:232`、`PartyStandsInADungeon` `:272`、`GameSortItemCommand.HandleAsync` `:274`、`RecoverStaminaSlice.RecoverAsync` `:276`），另有 `TowerLookup`、`Locate` 许可项。迁移 Q8、Q11～Q14 时这张清单要同步改；新守护与它的范围重叠。

---

## §4 11 处不对称核对

| # | 原结论 | 当前是否成立 | 证据 |
|---|---|---|---|
| 1 | 真实队伍口径不一 | 成立 | 专家商店拒绝真实队伍 `App/Sessions/ExpertStoreGameplayDomainService.cs:23`；摆摊不查 `App/PrivateStore/PrivateStoreDomainService.cs:76-79`；街决斗拒绝 `App/Pvp/StreetAssaultInvitationDomainService.cs:90`；决斗房拒绝 `App/Pvp/PvpRoomDomainService.cs:121,410`（`InParty` `:1000`）；守护祭坛要求虚拟队伍 `App/World/GuardianAltarDomainService.cs:55`；组队传送要求真实队伍 `App/Guilds/GuildPartyTeleportDomainService.cs:31` |
| 2 | 交易两种口径 | 成立 | 转职只拒绝已接受 `App/Characters/CareerChangeDomainService.cs:41`；街决斗拒绝任意 `StreetAssaultInvitationDomainService.cs:91`；交易自身任意互斥 `App/Trade/PlayerTradeDomainService.cs:73,79`。其他判定方不查交易（`trades.Find` 全仓只这几处，见 §3.1）。补充：`Find` 返回已失效但未被扫描关闭的交易，P9、P10 也把它算作在交易 |
| 3 | 专家商店两种键 | 成立 | 按角色：P5 `GuardianAltarDomainService.cs:54`、P7 `ExpertStoreGameplayDomainService.cs:24`、P20 `ExpertJobProductionOperations.cs:70,115`；按会话：P6 `PrivateStoreDomainService.cs:77`、P21 `EnchanterStoreOperations.cs:111`、`DisjointerOperations.cs:103` |
| 4 | 摆摊几乎不被查询、无清理 | **部分成立** | 仍只有专家商店开店查摆摊（`ExpertStoreGameplayDomainService.cs:24`）；P1、P5、P9、P10、P12、P17、组队都不查。**不再成立**的部分：摆摊已有离开参与者 `App/PrivateStore/PrivateStoreDepartureParticipant.cs:20-34`，断线／回选时撤摊并通知来访者；`Find` 仍按 `IsInWorld(stall.Owner)` 惰性判定（`:264`） |
| 5 | 「在副本中」六种拼法 | 成立，且实际更多 | 原六种行号：P1 `DungeonAdmissionDomainService.cs:52-56`、P2 `IllusionTowerDomainService.cs:79`、P4 `BossTowerDomainService.cs:85-86`、P5 `GuardianAltarDomainService.cs:52-53`、Q4 `PartyProtocolCommands.cs:510`、P25 `GrowthCapsules.cs:19`。新发现（基线已存在）：P26 `TeleportConsumableDomainService.cs:22`、P27（10 处入场引擎预检）、P28（`GuardianAltarDomainService.cs:317,337,345`）。只问 F 的：P9 `:38`、P19 `:74`、P20 `:203`、P22（7 处）、Q8 `Stages.cs:458`、Q11 `:152`、Q12 `:45`、Q13 `:46`、Q14 `:64` |
| 6 | 决斗席只被部分判定方查询；组队侧在写单元外 | 成立 | 查询方：P9 `CareerChangeDomainService.cs:39`、Q1 `PartyProtocolCommands.cs:212`、Q5 `:388`、P10 `:91`、P13／P14 自身、Q15。不查：P1、P5、P6、P7、P12、P16、P17。决斗房只能在决斗频道建立 `PvpRoomDomainService.cs:112`。组队侧 type 0 路径无写单元（`PartyProtocolCommands.cs:212-226` 之后直接 `parties.RequestInvite`）；`Document/PvpDuel.md:77-79` 仍记载此窗口 |
| 7 | 攻坚招募成员只在组队协议中判定 | 成立 | Q3 `PartyProtocolCommands.cs:243`、Q5 `:398`、Q6 `:540`、Q7 `Stages.cs:383`；招募自身 `AntonRaidDomainService.cs:171-177` 只查招募成员、攻坚城镇站位、名额、账号 |
| 8 | 街决斗邀请查交易／决斗席／真实队伍，反向不查 | 成立 | `StreetAssaultInvitationDomainService.cs:87-91`；不查摆摊、专家商店、攻坚、街决斗对局（对局由 `StreetAssaultBattleDomainService.cs:25` 另查）。交易与组队邀请仍不直接查街决斗邀请或对局。补充：街决斗对局开局即 `transit.LeaveTown`（`StreetAssaultBattleDomainService.cs:40`），交易的 `CanMeet` 要求双方在城镇，因此对局期间交易被城镇站位间接挡住 |
| 9 | 判定所在层不一致 | 成立 | Application：P19～P24；Protocol：Q8 `Stages.cs:406-416`、Q11 `RecoverStaminaSlice.cs:152`、Q12 `:45`、Q13 `:46`、Q14 `:64`；`PartyRunAdmission` 仍在协议层，理由注释 `PartyProtocolCommands.cs:498-505`；组队的决斗席与攻坚招募判定在协议层（Q1、Q3） |
| 10 | 惰性与主动释放混用；交易在位置运行态有失效钩子 | **部分成立** | 每秒扫描仍在：交易 `Proto/Game/Trade/TradeRegistration.cs:54,75`、街决斗邀请 `Proto/Game/Party/StreetAssaultInvitationSlice.cs:84`＋`PartyRegistration.cs:75`、光环传送 `Proto/Game/GuildContents/AuraPartyTeleportSlice.cs:99`＋`GuildContentsSlice.cs:93`；攻坚审批仍在 `Request` 惰性清（`AntonRaidDomainService.cs:104-106`）与 `Disconnected` 时 `InvalidateApprovals`（`Rejoin.cs:16`）。**不再成立**：`OnlineCharacterRuntimeDomainService` 中交易的失效钩子已删除，改为 `ITownAreaChangeObserver`（`TownTransitDomainService.cs:210` → `PlayerTradeDomainService.cs:175`）；交易、街决斗邀请／对局、光环传送、摆摊都已有离开参与者 |
| 11 | 拒绝码由判定方各自映射 | 成立 | 副本入场 `AlreadyInDungeon`；踢人 `NotStandingInTown` `Stages.cs:413`；恢复疲劳 4 `RecoverStaminaSlice.cs:153`；公会志愿 0x22 `GameGuildVolunteerCommandHandler.cs:51-52`；装备解放 `NotInTown` `EquipmentEmancipateDomainService.cs:104`。新增例：传送道具 `CharacterStateUnavailable`（P26）、入场引擎预检不带槽位而 P1 带槽位（P27） |

---

## §5 「在副本中」拼法与只问 `IDungeonParticipationDomainService.Find` 的等价性

记 F(c)＝`participation.Find(c) is not null`；R(c)＝`runs.Find(c) is not null`（普通 run，经队伍键）；Ti(c)／Tb(c)＝幻影塔／魔塔 `IsInTower(c)`；L(s)＝站在城镇。

### 5.1 精确条件

| 拼法 | 精确条件（拒绝当且仅当） |
|---|---|
| P1 | 对任一入场成员：`(F(c) ∧ ¬Exempt(c)) ∨ Ti(c) ∨ (Mirror ∧ R(c))`；`Exempt(c)`＝`IsRaidChannel ∧ RaidTransferFrom = source ∧ R(c) 的 run 为 AntonRaid 且 RunId = source` |
| P2 | 对任一成员：`F(c) ∨ Ti(c) ∨ R(c) ∨ c ∈ Pending.OrdinaryEntries`；随后 `TryClaim` 失败也回同码 |
| P4 | 对任一成员：`Tb(c) ∨ R(c) ∨ F(c)`；通过后再走 P1（`Ti`、`F`，魔塔入场不带 `RaidTransferFrom`，豁免不触发） |
| P5 | `R(c) ∨ F(c) ∨ ¬L(s) ∨ 专家商店 ∨ 真实队伍 ∨ …` |
| Q4 | `R(first) ∨ R(second)`；在它之前 Q2 已要求双方 L |
| P25 | `¬L(s) ∨ R(c)` |
| （补）P26 | `R(c) ∨ ¬L(s) ∨ 无位置` |
| （补）P27 | `R(c)`（巨龙另加 `¬(重挑意图 ∧ IsSettled)`），之后仍走 P1 |
| （补）P28 | `¬IsSelecting(s) ∨ R(c)` |

### 5.2 与只问 F 的不等价情形

1. **安图恩换图豁免（P1）**：F 为真但被豁免。只问 F 会把攻坚换图拒绝掉。这是基于 run 身份的比较，按契约属（b）类，不能只用活动种类表达。
2. **镜像副本（P1）**：镜像时额外问 R。稳定态下普通 run 都经 `DungeonRunStore.Entry.cs:134` 认领 F，`R ⇒ F` 成立，镜像项是冗余；只有 F 被豁免时（镜像与攻坚频道同时成立）才会有差别，现实中是否可达「待查」。
3. **塔成员（P1 的 Ti、P2 的 Ti、P4 的 Tb）**：两塔入场在同一事务内 `TryClaim` F 并暂存成员（`IllusionTowerDomainService.cs:114`、`BossTowerDomainService.cs:111`），离开时 `Release` F（`:326`；`:251,393`）。稳定态 `T ⇒ F`。差别只在：
   - 旧代次塔座位残留（`DungeonLocator.cs:30-46` 注释与测试 `DungeonOwnerRoutingCharacterizationTests.Party.cs:213` 承认此状态）：此时 F 仍按角色存在，只问 F 结果相同；
   - 幻影塔 `Lookup` 在只读事务内也读暂存，而 F 只在可写事务内读暂存（`DungeonParticipationDomainService.cs:16`）。只读事务里不会有暂存，影响「待查」，预计无。
4. **run 已建但 F 与 R 不同步的窗口**：
   - 入场事务内：F 在 `TryClaim` 时即进入本事务暂存（可见），R 要到提交 `EntryCommit` 才发布（`DungeonRunStore.Entry.cs:146-148,363-384`）。同一事务内 `F ∧ ¬R`。
   - 队伍替换 run：新 run 认领 F 时允许 Ordinary 覆盖 Ordinary（`DungeonParticipationDomainService.cs:22-23`），提交前 R 指向旧 run。两者都为真，拒绝结果相同。
   - 离队先于离 run：`DungeonExitDomainService.cs:44-50`、`DungeonRunStore.Departure.cs:52-56` 注释说明「离开队伍后不再经队伍到达 run」。在同一 CMD 里，`LeaveParty` 之后、`EndAsync` 之前 `¬R ∧ F`。这一窗口只在离场 CMD 内部，外部判定方看不到（单执行器串行）。
5. **P2 的本事务普通入场预留**：`Pending.OrdinaryEntries` 在 P3 预留之后、普通入场 `TryClaim` F 之前就生效。同事务内先普通入场再进塔，此时 F 可能尚未暂存，只问 F 不等价。属（a）类。
6. **Q4 漏两座塔**：塔不是 run，R 不含塔成员。今天被 Q2（双方须 L）挡住：进塔会 `LeaveTown(DungeonEntry)`（`Proto/Game/DungeonEntry/BossEntryCommandPhases.cs:153`、`IllusionEntryCommandPhases.cs:156`）。拒绝码相同（`NotStandingInTown`），所以可观察结果等价；但 Q4 本身与 F 不等价。
7. **P25、P26 只问 R＋L**：塔成员不在 R 中，靠 ¬L 挡住，码相同；可观察结果预计等价。L 与「在副本中」通常互斥但不是同一事实，进出副本与离开／回到城镇之间是否有可观察窗口「待查」。
8. **P27 入场引擎预检**：只问 R，而且发生在 P1 之前。对普通 run 占用者，引擎先拒绝且不带槽位（巨龙除外）；对塔占用者，R 为假，交由 P1 用 F 拒绝并带槽位。改成只问 F 后，塔占用者会在预检阶段被拒，槽位从「有」变「无」。槽位是否上线回包「待查」。巨龙的重挑豁免是否可达也「待查」：豁免放行后仍要过 P1 的 F。
9. **P5、P28 的 R**：守护祭坛 run 经普通入场认领 F，`R ⇒ F`；P5 同时问两者，等价于只问 F。P28 只问 R，与 F 的差别同第 4 条，预计不可观察。
10. **F 不带会话**：F 无法区分「当前会话」与「旧代次」。活动查询若以会话作键，F 只能归给该角色的当前在世界会话（`TryGetInWorld(CharacterId)`）；查询的会话不是当前会话时一律不返回。见 §7。

---

## §6 测试覆盖

测试检索由一个只读子代理按拒绝枚举、类名、断言字面量完成，下表引用它的结论，未逐条复跑。行号是测试方法声明行。

| # | 覆盖测试 | 说明 |
|---|---|---|
| P1 | `Dfo.Server.Application.Tests/World/IllusionTowerDomainServiceTests.cs:571 Ordinary_and_tower_entry_are_exclusive_even_inside_one_transaction`（`ordinaryFirst=false` 分支） | F 与 Ti 同时为真，分不出触发项；镜像分支与安图恩换图豁免无测试 |
| P2 | 同文件 `:284 Duplicate_and_stale_sessions_do_not_charge_again`、`:571`（`ordinaryFirst=true`）、`:634 Rolled_back_ordinary_reservation_does_not_block_later_tower_entry`、`:669 Concurrent_entry_charges_only_the_winner`（落在 `:79` 还是 `:114` 待查） | |
| P3 | 无 | |
| P4 | 无 | |
| P5 | 无 | |
| P6 | 无 | |
| P7 | 无 | |
| P8 | 无 | |
| P9 | 无 | |
| P10 | 无 | |
| P11 | 无 | |
| P12 | 无 | |
| P13 | `Dfo.Server.Application.Tests/Pvp/PvpRoomDomainServiceTests.cs:109 Entry_is_refused_without_changing_anything_when_full_not_waiting_already_seated_or_in_a_party`、`:153 Creating_is_refused_for_a_bad_map_or_password_a_party_member_or_a_seated_character`、`:431 An_accepted_invitation_enters_the_room` | |
| P14 | 同文件 `:514 Inviting_is_refused_for_a_target_in_a_party_seated_outside_the_lobby_or_blacklisted` | |
| P15 | 无 | |
| P16 | `Dfo.Server.Application.Tests/Raids/AntonRaidRecruitmentTests.cs:85 Cross_channel_and_expired_applications_do_not_add_members`、`:62 Recruitment_rechecks_the_pvf_maximum_at_approval_and_can_start_at_capacity`、`:138 A_replacement_session_must_match_the_reserved_raid_and_lives_past_the_old_expiry` | 只覆盖频道、容量、留席重入分支；「已是攻坚成员」与 `Create` 拒绝无测试 |
| P17 | 无 | |
| P18 | 不涉及占用 | |
| P19 | 无 | |
| P20 | 无 | |
| P21 | 无 | |
| P22 | 装备解放：`Dfo.Server.Application.Tests/Inventory/EquipmentEmancipateDomainTests.cs:68 Dungeon_occupancy_refuses_conversion_without_spending_and_departure_allows_it`；扩容：`Inventory/WarehouseStorageTests.cs:23 Tower_members_cannot_move_sort_or_change_cargo_but_can_sort_carried_items`、`Inventory/WarehouseProtocolCommandFlowTests.cs:170 Current_domain_restrictions_stay_inside_Main`；仓库移动：`WarehouseStorageTests.cs:23`；幸运角色：`Events/LuckyCharacterEventTests.cs:19 Burning_cannot_change_while_a_character_occupies_a_dungeon`；道具场所：`Characters/CharacterItemUseTests.cs:159 A_tower_member_uses_the_existing_dungeon_item_rules`；装扮治疗、装扮转换：无 | |
| P23 | `Dfo.Server.Application.Tests/World/BossTowerDomainServiceTests.cs:237 Npc_exchange_requires_the_current_maps_real_npc_and_cannot_open_other_shops` | 只覆盖魔塔商店分支 |
| P24 | 同文件 `:263 Apc_doll_is_refused_without_consumption_but_ordinary_consumable_still_works` | |
| P25 | 无 | |
| P26 | `Dfo.Server.Application.Tests/Inventory/TeleportConsumableTests.cs:205 Destination_level_requirement_and_dungeon_state_refuse_without_consuming` | 未断言 `CharacterStateUnavailable` |
| P27 | 封印宝藏 `World/SealedTreasureTests.cs:86`；金银角 `World/GoldSilverHornTests.cs:64`；南部溪谷 `World/SouthernDaleTests.cs:108`；巨龙 `World/GiantDragonDungeonTests.cs:25,82`；祭坛、暗精灵、赫拉斯、失落之地、比武大会、守护祭坛 `:94`：无 | |
| P28 | 无 | |
| Q1 | `Dfo.Server.Protocol.Tests/Game/PvpRoom/PvpRoomInviteTests.cs:83 A_party_invitation_from_or_to_a_seated_character_is_refused`；`Dfo.Server.Networking.Tests/Integration/PvpDuelWireTests.cs:1438 Rooms_refuse_a_wrong_password_and_a_full_room_and_a_seated_character_refuses_parties` | |
| Q2 | 无 | |
| Q3 | `Dfo.Server.Protocol.Tests/Game/Party/PartyCommandHandlerTests.RunningParty.cs:129 Recruitment_blocks_ordinary_party_settings_and_both_sides_of_peer_commands` | |
| Q4 | 同文件 `:35 Inviting_a_character_into_a_party_is_refused_while_the_party_has_a_run`、`:64 Applying_to_a_party_is_refused_while_the_party_has_a_run`、`:93 A_character_alone_in_a_run_cannot_join_a_party` | 夹具 `FixedPresence` 让全员算在城镇，才走到「今天不可达」的分支 |
| Q5 | 入座：`PvpRoomInviteTests.cs:138 Accepting_a_party_invitation_while_either_side_is_seated_is_refused`；run：`RunningParty.cs:35,64,93`；招募：`RunningParty.cs:129`；不在城镇：无 | |
| Q6 | `RunningParty.cs:129` | |
| Q7 | 无 | |
| Q8 | `Dfo.Server.Protocol.Tests/Game/Party/PartyCommandHandlerTests.cs:74 Removing_a_member_in_a_run_is_refused_and_leaves_party_and_run_whole`；`Game/Dungeons/DungeonOwnerRoutingCharacterizationTests.Party.cs:79 Removing_a_member_seated_in_a_tower_is_refused_before_any_tower_work`、`:213 A_party_whose_only_tower_seat_is_held_by_an_older_generation_takes_the_ordinary_flow`；`:107` 是否为 Q8 拒绝待查 | |
| Q9 | 无 | |
| Q10 | 无 | |
| Q11 | `Dfo.Server.Application.Tests/Inventory/WeaknessGoldRecoveryTests.cs:25 Tower_member_cannot_buy_weakness_recovery` | 只有塔占位 |
| Q12 | `Dfo.Server.Protocol.Tests/Game/AccountStriker/AccountStrikerSkillInfoFlowTests.cs:34 Guild_volunteer_rental_debits_once_survives_a_session_and_is_invalidated_on_withdrawal`、`:123 Tower_occupancy_blocks_guild_volunteer_mutations` | |
| Q13 | `Dfo.Server.Application.Tests/Inventory/WarehouseStorageTests.cs:23` | 只有塔占位 |
| Q14 | 无 | |
| Q15 | `Dfo.Server.Networking.Tests/Integration/PvpDuelWireTests.cs:1527 Practice_room_is_private_and_can_be_left_without_recording_a_match` | |
| Q16 | 无 | |
| Q17 | 无 | |
| Q18 | 无 | |
| Q19 | 待查（未检索） | |

跨判定方对称性：没有把多个判定方对同一占用的口径放在一起比较的测试。最接近的是 `IllusionTowerDomainServiceTests.cs:571`（P1 与 P2 双向互斥）和 `WarehouseStorageTests.cs:23`（同一塔占位下三个判定方各自断言）。另有源码扫描守护 `DungeonOwnerRoutingSourceTests.cs:281`（见 §3.2），它限制查询出现的位置，不比较判定结果。

---

## §7 只按角色键查询的占用：改为「仅当查询会话是该角色当前会话才返回」的影响

前提事实：
- 新会话选中前，旧会话已在同一 CMD 里离开（`SessionEntryCoordinator.cs:270-297`）。离开参与者按精确会话释放 O2、O3、O5、O7～O11、O13、O14；O1／O4 由 `DungeonRunDepartureParticipant` 在 `StandingOf(session)` 非空时结束（`:34`）。
- 因此按角色键的占用与同角色的另一会话并存，只有三类来源：（i）离开步骤失败后的残留（被替换连接在 `finally` 中仍 `ReleaseExact`，`:287-288`）；（ii）刻意保留跨会话的占用：安图恩留席（O12）；（iii）惰性清理的占用（O15，且其查询已比会话）。

逐个判定方：

| 占用（按角色查询） | 判定方 | 查询对象及手里的键 | 改为「仅当前会话」后结果是否变化 |
|---|---|---|---|
| O1 F | P1 | 队友只有 `CharacterId`；须先 `TryGetInWorld(CharacterId)` 才能取会话 | F 本身不带会话，只能归给角色的当前在世界会话。队友离线时取不到会话：现状 F 若残留（来源 i）会拒绝，改后不拒绝。属（d）类候选 |
| O1 F | P2、P4 | 队友会话（已 `IsInWorld`） | 不变 |
| O1 F | P5、P9、P19、P20、P22、P23、P24、Q11～Q14 | 自己（多数先 `IsInWorld`；P22 的 `LuckyCharacter`、`ItemUseEffect`、`CharacterItemUse.PlaceAsync(CharacterId)` 不先查） | 自己是当前会话，不变。`PlaceAsync` 手里只有 `CharacterId`，须由调用方补会话 |
| O1 F | Q8 | 候选都由 `TryGetInWorld` 取得 | 不变 |
| O2／O3 `IsInTower` | P1、P2、P3、P4 | 角色 | 旧代次塔座位残留（来源 i；`DungeonOwnerRoutingCharacterizationTests.Party.cs:213` 构造过该状态）：按会话查不到塔，但 F 仍在，拒绝结果不变，前提是准入表把 F 与塔归入同一冲突集合 |
| O4 R | P1（镜像、豁免）、P5、P25～P28、Q4 | 角色（P27 为入场名单） | R 经队伍键，不带会话。离线队员在队伍中、run 仍在时 R 为真；按会话限定会取不到。正常流程中离开会先离队再结束 run，残留只来自来源 i |
| O5 `IsSeated`／`FindSeated` | P9、P15、Q15（自己）；P10、P14、Q1、Q5（他人） | 他人均由 `TryGetInWorld` 取得当前会话 | 正常不变。座位存有会话（`PvpSeat.Taken.Session`），来源 i 的残留座位按角色会拒绝、按会话不会 |
| O11 `HasOpenStore(CharacterId)` | P5、P7、P20 | 自己 | 正常不变；来源 i 的残留店铺按角色拒绝、按会话不拒绝。`TryOpen` 的 `open.ContainsKey` 属 owner 自身互斥（c） |
| O10 `privateStores.Find(CharacterId)` | P7 | 自己 | 已按 `IsInWorld(stall.Owner)` 过滤，等同按当前会话；不变 |
| O12 `memberships.ContainsKey(CharacterId)`（`CanJoin`） | P16 | 申请人会话 | **会变**：留席成员的 `member.Session` 是旧代次，按会话限定后新会话查不到留席，现行「留席角色不能加入其他攻坚」会丢失。这是 owner 自身互斥，按（c）类保留直接调用。`IsRecruitingMember`（Q3、Q5～Q7）已排除留席，不受影响 |
| O12 `Create` | P16 | 队长会话 | `Of(session)` 按会话；有留席时 `memberships.Add(leader.Session.CharacterId, …)`（`:86`）会遇到重复键，是否可达「待查」 |
| O17 | 无判定方 | — | 不涉及 |

难以经会话键表达的情形（供（d）类判断）：P1 与 P27 的入场名单只有 `CharacterId`；O4 run 成员按队伍键；O1 占位本身无会话；O12 留席刻意跨会话。

---

## §8 与原盘点（`e147abefe`）的差异汇总

**消失或失效的结论**
- `SelectedSessionCleanupService.CleanupAsync` 已不存在，清理改由会话离开编排与 20 个离开参与者完成（`App/Sessions/Lifecycle/SessionDepartureCoordinator.cs`；参与者注册见 §1）。原盘点「清理覆盖 O1～O6、O7、O11、O12、O13，未覆盖 O8、O9、O10、O14、O15、O16」改为：O8、O9、O10、O14 也已覆盖，只剩 O15、O16（以及经离场事件的 O17）不在离开编排中。
- 交易在 `OnlineCharacterRuntimeDomainService` 中的失效钩子（原 `:28,53,89,108`）已删除，改为 `ITownAreaChangeObserver`（不对称 10 的这一半不再成立）。
- 摆摊「无清理步骤、断线不通知来访者」不再成立（不对称 4 的后半）。

**改动**
- P12 交易与 P17 公会／光环传送的同频道判定改为 `ISameChannelDomainService.AreOnSameChannel`（`PlayerTradeDomainService.cs:194`、`GuildPartyTeleportDomainService.cs:42`）；P17 原为 `ListenerPort` 相等。
- O8 街决斗邀请新增对外 `Find(session)`；O9 新增 `Depart`；O10 新增 `Withdraw`；O14 新增 `Find`／`Cancel`。
- 行号变化：P8、P10、P14、P15、P18，Q4～Q8、Q16（见 §2）。
- Q10 邀请失败会给邀请方发中文通知（`PeerStreetAssaultCommands.cs:23-25`），不只是记日志。

**新增（基线已存在、原盘点漏列）**
- P26 传送道具（只问 R）。
- P27 十处 run 种类入场引擎的 R 预检，先于 P1，多数不带槽位；巨龙有重挑豁免。
- P28 守护祭坛选择窗口内的商店／星级／成就操作（只问 R）。
- P29 决斗房按是否入座选择规则（总匹配队伍配置、技能编辑），属分派。
- Q18 新手教程升级要求在 run（前提）。
- Q19 EPLP 离开时按入场意图忽略（副本离场流程内部）。
- O16 入场意图被 P22 的幸运角色当作放行条件。
- 魔塔 `Find(session)` 在写事务内有登记副作用（O3），影响「只读组合」的实现方式。
- 既有源码扫描守护 `DungeonOwnerRoutingSourceTests` 已限制 Protocol 中占位与塔查询的位置，迁移时需同步。

**测试覆盖与原 4.2 的差异**
- 原 4.2 列出的文件仍在；本次逐点核对后，P3～P12、P15、P17、P19～P21、P25、P28，Q2、Q7、Q9、Q10、Q14、Q16～Q18 没有测试走到拒绝分支（§6）。
- 原 4.2 未列的覆盖：`WarehouseStorageTests.cs:23`、`WarehouseProtocolCommandFlowTests.cs:170`、`WeaknessGoldRecoveryTests.cs:25`、`LuckyCharacterEventTests.cs:19`、`AccountStrikerSkillInfoFlowTests.cs:34,123`、`PartyCommandHandlerTests.RunningParty.cs:35,64,93,129`、`BossTowerDomainServiceTests.cs:237,263`、各入场引擎测试（P27）。
