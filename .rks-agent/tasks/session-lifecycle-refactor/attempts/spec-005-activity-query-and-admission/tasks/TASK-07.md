# TASK-07 — 协议层判定下沉（Q1、Q3～Q8、Q11～Q15）

## Task Unit Contract

- Revision: 1
- Outcome and references: Protocol CMD 中的占用判定移入 Application：组队相关（Q1、Q3～Q8）集中到新的队伍侧准入领域服务（不放进 `PartyService`，且不得被任何占用 owner 依赖），Q11～Q15 移入同一时点已被调用的对应领域服务（`WeaknessDomainService`、公会志愿、仓库整理、账号助战、`ItemUseEffectDomainService` 等），Protocol 只把领域结果映射为原回包；删除 `PartyRunAdmission`。Spec RQ-005、RQ-006、RQ-010，AC-005（协议部分）、AC-008；Plan T-006。
- Owned boundary: 相关 Protocol 文件（`PartyProtocolCommands.cs`、`GamePartyTransitionCommandHandler(.Stages).cs`、`RecoverStaminaSlice.cs`、`GameGuildVolunteerCommandHandler.cs`、`GameSortItemCommand.cs`、`AccountStrikerSelectSlice.cs`、`GameUseStackableCommand.cs`）；承接的 Application 服务与 Abstractions 契约；新队伍侧准入服务及其登记；必要时调整 `ActivityAdmissionTable` 行；只补构造参数的测试构造代码；`DungeonOwnerRoutingSourceTests` 中随迁移失效的许可行（只删除已不存在的许可项，不放宽）。
- Required checks: 同 TASK-05，外加 TASK-03 表征测试不改测试体全过；`CommandHandlerArchitectureTests` 通过（CMD 只注入 `*DomainService`／`*DomainStore`）。
- Dependencies: TASK-06
- Result review: required — 跨层移动、改动组队写单元时序，且 Q 判定的拒绝码只在部分表征用例中可区分。

## Detailed Plan

依据：TASK-04 Result（Q 的成环结论、CMD 注入形状限制）；TASK-05、TASK-06 的 Result 与 Quick Review（窄入口取舍：只组合部分模块的测试夹具若解析不了完整准入，可改窄入口并说明；测试补参数做法、`Support/TestActivities.cs`）；recheck §2.2；TASK-03 Result（判定先后：入座先于站位与 run，招募先于 run）。

- 新服务（暂名 `IPartyAdmissionDomainService`，Abstractions `Parties/`）：提供组队请求、应答、设置、离队／踢人／转队长、踢人候选占位等判定，内部用完整 `ICharacterActivityAdmission`（行 `PartyDuelSeat`、`PartyRaidRecruitment`、`PartyRun`、`PartyMemberRemoval`）；返回领域原因，协议按原先后与原码映射（0x13、`RaidRecruiting`、`NotStandingInTown` 等）。Q3 的「双方都是成员 → 转招募小队邀请」与 `IsPreparing` 分派保持原样（分派属攻坚 owner 自身流程，可继续由协议调用攻坚服务的分派方法，但「是否招募成员」的拒绝判定经新服务）。组队 type 0 路径的判定位置可保持在写单元外；若移入写单元，在 Result 中记录 `Document/PvpDuel.md` 窗口的变化。
- Q11：判定移入 `WeaknessDomainService`（成环，窄入口占位读取器），返回码 4 的映射留协议。
- Q12～Q14：移入对应领域服务（完整准入），保持原拒绝码与「先判定、后写单元」的可观察结果；Q12 的「使用须在 run 中」前提不动。
- Q15：移入 `ItemUseEffectDomainService`（行 `StackableItemUse`）。
- 新服务注册放在 `Parties` 的注册方法或 `Activities` 注册中（跟领域走）；新类型若无可变状态无需登记守护表。
- 删除 `PartyRunAdmission` 与 CMD 中不再使用的 owner 注入；`DungeonOwnerRoutingSourceTests` 中 Q8、Q11～Q14 对应许可项随之删除。

## Result

- Outcome: done
- Changed（`App/` = `Server/src/Dfo.Server.Application/`，`Abs/` = `Server/src/Dfo.Server.Abstractions/`，`Proto/` = `Server/src/Dfo.Server.Protocol/`；行号为当前工作区；准入表 `ActivityAdmissionTable` 未改任何行，所用各行在 TASK-04 已就位）：

  | Q | 判定移到 | 承接服务里的行 | 协议调用点（迁移后） | 协议映射（与原码、原先后相同） |
  |---|---|---|---|---|
  | Q1 组队邀请·决斗席 | 新服务 `PartyAdmissionDomainService.SeatConflict(first, second)`（`App/Activities/PartyAdmissionDomainService.cs`） | PartyDuelSeat | `Proto/Game/Party/PartyProtocolCommands.cs:213`，仍在 `IsInWorld` 之前、写单元之外 | 冲突 → `RequestPeerRefusal(0x13)`，提前返回，日志不变 |
  | Q3 组队邀请·攻坚招募 | 同上 `RaidRecruitmentConflict(session)`，按一侧问 | PartyRaidRecruitment | `:244`（任一方）、`:252`（双方）；局部函数 `Recruiting` 在 `:268` | 任一方是成员 → 先看 `raids.IsPreparing(inviter)` 分派到 `PrepareSquad`；双方都是成员 → `RequestSquadInvite`；否则 `RaidRecruiting`。原 `IsRecruitingMember` 的三次调用位置与短路顺序不变 |
  | Q4 组队邀请·run | 同上 `RunConflict(first, second)` | PartyRun | `:263`，仍在 `InvitationOfAsync` 与 `DemandCurrent` 之后 | 冲突 → `Reject(NotStandingInTown)`，否则 `RequestInvite` |
  | Q5 组队应答 | 同上三法 | 同上三行 | `:393`（席）、`:403`／`:434`（招募，`Recruiting` 在 `:448`）、`:407`（run） | 席 → `ResponsePeerRefusal(0x13)`；招募 → `PrepareRaidSquadAsync`（`IsPreparing` 分派不变）；run → `Reject(NotStandingInTown)` |
  | Q6 队伍设置 | 同上 `RaidRecruitmentConflict` | PartyRaidRecruitment | `:531` | 成员 → `PrepareRaidSquad`（`IsPreparing`／`IsLeased` 放行判定原样），否则 `RaidRecruiting` |
  | Q7 离队／踢人／转队长 | 同上 `RaidRecruitmentConflict` | PartyRaidRecruitment | `Proto/Game/GamePartyTransitionCommandHandler.Stages.cs:384`，仍在离队取消准备（`IsPreparing`）之后 | 成员 → 攻坚小队操作，失败回 `RaidRecruiting` |
  | Q8 踢人候选占位 | 同上 `RemovalConflict(candidates)`，按候选顺序问、命中即停 | PartyMemberRemoval | `.Stages.cs:408`，仍在 `LocatePartyOf` 之后、塔通道之前 | 冲突 → `RemovePartyMemberRefusal`（`NotStandingInTown`）。原 `PartyStandsInADungeon` 删除 |
  | Q11 恢复疲劳 | `WeaknessDomainService.RecoveryConflict(session)`（`App/Characters/WeaknessDomainService.cs:72`） | StaminaRecovery，窄入口（`CharacterActivityReading`＋`DungeonParticipationActivityReader`） | `Proto/Game/RecoverStamina/RecoverStaminaSlice.cs:152`，仍是写单元内同一个 `\|\|` 的最后一项 | 冲突 → 返回码 4 |
  | Q12 公会志愿变更 | `GuildVolunteerDomainService.ChangeConflict(actor)`（`App/Guilds/GuildVolunteerDomainService.cs:18`） | GuildVolunteerChange，完整准入 | `Proto/Game/GuildVolunteers/GameGuildVolunteerCommandHandler.cs:46`，仍是 `switch` 守卫、先于写单元 | 冲突 → 落到 `_ => Unavailable` → `[0, 0x22]` |
  | Q13 仓库整理 | `InventorySortDomainService.CargoSortConflict(session)`（`App/Inventory/InventorySortDomainService.cs:15`） | CargoSort，完整准入 | `Proto/Game/InventorySort/GameSortItemCommand.cs:45`，仍在写单元内、只在两种仓库空间时问 | 冲突 → `Outcome(null)` → `SortItemResponse(list, false, 1)` |
  | Q14 账号助战选择 | `AccountStrikerDomainService.SelectionConflict(session)`（`App/Characters/AccountStrikerDomainService.cs:18`） | AccountStrikerSelection，完整准入 | `Proto/Game/AccountStriker/AccountStrikerSelectSlice.cs:63`，仍是写单元前同一个 `\|\|` 的最后一项 | 冲突 → `AccountStrikerSelectRefusal` |
  | Q15 堆叠物品使用 | `ItemUseEffectDomainService.StackableUseConflict(session)`（`App/Inventory/ItemUseEffectDomainService.cs:28`） | StackableItemUse，完整准入（该服务在 TASK-05 已注入） | `Proto/Game/UseStackable/GameUseStackableCommand.cs:127`，仍在 `IsInWorld` 之后、读槽位之前 | 冲突 → `PlaceNotAllowed` |

  - `PartyRunAdmission` 已删除；它的说明（run 的成员即进入时的队员、今天不可达、与「不在城镇」同拒）移到 `IPartyAdmissionDomainService.RunConflict` 的注释。
  - 当前会话：Q1／Q3～Q8 的会话都由协议入口经 `FindByConnection`（调用者）或 `TryGetInWorld`（对方、队员）取得，两者都从 `selections` 读出，`Find(AccountId) == session` 必然成立；Q11～Q15 在问准入之前都已通过 `IsInWorld` 或 `TryGetInWorld(connection)`。没有归入（d）的地方。读取器读的 owner 和键与原式相同（决斗席按角色 `FindSeated`，生产中 `IsSeated` 就是 `FindSeated is not null`；招募按会话 `IsRecruitingMember`；run 与占位按角色 `Find`），事务暂存的可见性也相同（Q11、Q13、Q15 仍在写单元内读）。
- 新服务契约：
  - `Abs/Activities/IPartyAdmissionDomainService.cs`（命名空间 `Dfo.Server.Abstractions.Activities`）：`CharacterActivity? SeatConflict(first, second)`、`RaidRecruitmentConflict(session)`、`RunConflict(first, second)`、`RemovalConflict(IReadOnlyList<SelectedSessionIdentity>)`。按给定顺序逐个问，命中即停，返回首个冲突或 null；拒绝码映射与提问位置留在组队 CMD。
  - 实现 `App/Activities/PartyAdmissionDomainService.cs`，只注入完整 `ICharacterActivityAdmission`；在 `ActivitiesRegistration.AddActivities()` 登记（注释写明没有 owner 可以依赖它）。无可变状态，状态普查与写入口表不需要加行。
  - 承接方新增成员：`IWeaknessDomainService.RecoveryConflict`、`IGuildVolunteerDomainService.ChangeConflict`、`IInventorySortDomainService.CargoSortConflict`、`IAccountStrikerSelectionDomainService.SelectionConflict`、`IItemUseEffectDomainService.StackableUseConflict`，均为 `CharacterActivity? X(SelectedSessionIdentity)` 的非默认接口成员，没有默认实现。
- 保留的直接 owner 调用（本单元所涉协议文件内全部）：

  | 位置 | 调用 | 类别 | 理由 |
  |---|---|---|---|
  | `PartyProtocolCommands.cs:247-256`、`:427-436` | `raids.IsPreparing`、`PrepareSquad`、`RequestSquadInvite`、`RespondSquadInvite` | 分派／owner 自身流程 | 是否转入攻坚小队流程、走哪一步由攻坚 owner 决定；「是否招募成员」已经经新服务回答 |
  | `PartyProtocolCommands.cs:559-561` | `raids.IsPreparing(session)`、`parties.FindParty(...).IsLeased`、`PrepareSquad` | 分派／非活动前提 | Q6 成员的放行条件，攻坚自身流程 |
  | `PartyProtocolCommands.cs:303`、`:483` | `rooms.InviteAsync`、`rooms.AcceptInviteAsync` | owner 自身命令 | type 2 决斗房邀请，决斗房 owner 在写单元内自判（recheck §3.2 D 组） |
  | `GamePartyTransitionCommandHandler.Stages.cs:370-376`、`:386`、`:402-403` | `raids.IsPreparing`、`CancelPreparationFor`、`TicketsAsync`、`LeaveSquad`、`Assign`、`SetSquadLeader` | 分派／owner 自身流程 | 离队取消准备与攻坚小队操作 |
  | `GamePartyTransitionCommandHandler.Stages.cs:358`（`LocatePartyOf`）、`:313`（`TowerExactSessions`） | `DungeonLocator.LocateParty(candidates, participation, …)`、`kind.Find(member.Session)` | 分派／路由 | 按所在塔选通道，`DungeonOwnerRoutingSourceTests` 已有许可项 |
  | `GamePartyTransitionCommandHandler.Stages.cs:470`、`:485` | `runs.Find(departing.CharacterId)`（`IDungeonRunDepartureDomainService`） | 离场流程 | 离队者是否在 run、是否需要离场写单元与离场投影，不是拒绝其他活动 |
  | `GameGuildVolunteerCommandHandler.cs:41` | `runs.Find(actor.CharacterId) is { } run` | 非冲突前提 | Q12 的「使用须在 run 中」，按 RQ-005 不入表；`run` 还作为参数传给 `UseAsync`，已加注释 |

- 删除的注入：`GameRequestPeerCommandHandler`、`GameResponsePeerCommandHandler` 的 `IDungeonRunQueryDomainService runs`（原位改为 `IPartyAdmissionDomainService admission`；`rooms`、`raids` 仍用于上表的分派与自身命令，保留）；`GameRecoverStaminaCommandHandler`、`GameGuildVolunteerCommandHandler`、`GameSortItemCommandHandler` 的 `IDungeonParticipationDomainService participation`；`GameAccountStrikerSelectCommandHandler` 的 `IDungeonParticipationDomainService dungeons`；`GameUseStackableCommandHandler` 的 `IPvpRoomQueryDomainService rooms`。`GameSetPartyInfoCommandHandler`、`GamePartyTransitionCommandHandler` 末尾新增 `IPartyAdmissionDomainService admission`（后者的 `participation` 仍供 `DungeonLocator` 路由，保留）。
- 测试改动（未改任何断言或测试体逻辑；表征测试 `*AdmissionCharacterization*` 无改动）：
  - 补构造参数：
    - `Application.Tests/Characters/WeaknessTests.cs`（4 处）、`Execution/GameplayWriteAssertionTests.cs`（1 处）：`WeaknessDomainService` 构造补 `activities: null!, participation: null!`，这些测试不调用 `RecoveryConflict`，写法与该文件对其他未用依赖一致。
    - `Protocol.Tests/Game/DungeonClear/LeaveDungeonTests.cs:528`：`GamePartyTransitionCommandHandler` 补 `admission: ProtocolAlgorithmFixture.Default<IPartyAdmissionDomainService>()`；该测试只走放弃副本，不问组队准入。
    - `Protocol.Tests/Game/Party/PartyCommandHandlerTests.cs`（请求、应答、设置三处）、`PartyCommandHandlerTests.RunningParty.cs`（同三处）、`Game/PvpRoom/PvpRoomInviteTests.cs`（请求、应答两处）：原来传 run 查询的位置改传 `ProtocolAlgorithmFixture.PartyAdmission(<同一会话替身>, <同一 run 替身>, <同一攻坚替身>, <决斗房替身>)`；设置 handler 在末尾补同样的参数。替身与原来传给 handler 的相同，或是同样为空的新实例（`TestParties.Runs()`、`new ScriptedPvpRooms()`、`PeerRoomStandIns.Rooms`、`DefaultAnswers.Create<IAntonRaidDomainService>()` 都是无状态或空的）。
  - 夹具：
    - `tests/Support/ProtocolAlgorithmFixture.cs`：新增 `PartyAdmission(params object?[] values)`，用测试已提供的会话、决斗房、攻坚、run、占位 owner 构造真实的 `PartyAdmissionDomainService`＋`CharacterActivityAdmission`；未提供的 owner 用夹具默认值，行不涉及时不会被读。`Create<T>` 的参数解析在遇到 `IPartyAdmissionDomainService` 时用它构造，与该夹具已有的「占位、城镇迁移由提供的依赖推导」做法相同。这样经 `Create<GamePartyTransitionCommandHandler>` 构造的测试（`PartyMutationTestDriver`、`TowerAlgorithmDrivers` 等）不用改，Q7／Q8 仍读测试提供的攻坚与占位。
    - `Protocol.Tests/Game/PvpRoom/PvpRoomStandIns.cs`：`ScriptedPvpRooms.FindSeated` 对 `AlsoSeated` 中的角色返回一个占位的普通房间，`IsSeated` 随之简化为 `FindSeated(...) is not null`（去掉已多余的 `|| AlsoSeated.Contains`）。原替身只让 `IsSeated` 看到 `AlsoSeated`，与生产不变式 `IsSeated ⇔ FindSeated is not null`（`PvpRoomDomainService.cs:102`）不符；准入的决斗席读取器读 `FindSeated`。只有 `PvpRoomInviteTests` 的两个「入座者组队被拒」用例使用 `AlsoSeated`，它们不调用房间命令。
  - 替身对齐生产契约（`IWeaknessDomainService.RecoveryConflict`、`IInventorySortDomainService.CargoSortConflict` 是非默认成员，直接实现接口的替身各补一个成员，不改测试方法与断言）：
    - 装饰器转发到 `actual`：`Application.Tests/Inventory/RecoveryAndReviveProtocolCommandFlowTests.cs` `ObserveWeakness.RecoveryConflict`；`Application.Tests/Inventory/InventorySortProtocolCommandFlowTests.cs` `ObserveSorting.CargoSortConflict`。这两组流程测试因此仍经真实服务在写单元内问 Q11／Q13 的准入。
    - 纯替身补 `RecoveryConflict(...) => null`（这些替身不表示任何占位）：`Application.Tests/Execution/DungeonReturnFailureIsolationTests.cs` `ReturnWeakness`；`Application.Tests/World/DungeonRunDomainServiceTests.Departures.cs` `RecordingWeakness`；`Application.Tests/World/DungeonRunDomainServiceTests.PartyOwnedRuns.cs` `ViewReadingWeakness`；`Protocol.Tests/Game/DungeonClear/LeaveDungeonTests.cs` `FixedWeakness`；`Protocol.Tests/Game/Dungeons/DungeonLoadingProjectionDeliveryTests.cs` `WeaknessState`；`Protocol.Tests/Game/QuestCompletion/FinishQuestHandlerTests.cs` `WeaknessState`；`Protocol.Tests/Game/Weakness/WeaknessProjectionTests.cs` `State`；`tests/Support/ProtocolAlgorithmFixture.cs` `NoWeakness`。
  - 守护登记：`Application.Tests/Execution/GameplayWriteEntryTableTests.cs` 新增 `["WeaknessDomainService.RecoveryConflict(SelectedSessionIdentity)"] = R`（新增的只读成员；不加会在该守护中多出一个未分类成员）。
  - `Protocol.Tests/Game/Dungeons/DungeonOwnerRoutingSourceTests.cs`：删除已不存在的 5 个 `ParticipationLookup` 许可项（`AccountStrikerSelectSlice.HandleAsync`、`GameGuildVolunteerCommandHandler.HandleAsync`、`.Stages.cs PartyStandsInADungeon`、`GameSortItemCommand.HandleAsync`、`RecoverStaminaSlice.RecoverAsync`）及其上方一行分组注释；没有新增或放宽任何许可项。
- `Document/PvpDuel.md` 的组队查入座窗口：**未变化**。Q1／Q5 的入座判定仍在 type 0 路径、写单元之外、`IsInWorld` 之前，只是由 `rooms.IsSeated` 改为经 `IPartyAdmissionDomainService.SeatConflict`（读取器读 `FindSeated`）。文档原文「读 `IsSeated`」的措辞已不准确，交 TASK-08 做最小修正。
- Why：
  - **新服务放在 `Activities` 而不是 `Parties`**：先按计划放在 Abstractions `Parties/`，`PartyBoundaryArchitectureTests.PublicPartyContractsContainNoTransportOrSessionIdentity` 失败——队伍命名空间的公开契约不得含 `SelectedSessionIdentity`，而活动准入以会话为键。改放 `Abstractions.Activities`／`Application.Activities`，在 `AddActivities()` 登记（计划允许「或 Activities 注册中」）。它只注入完整准入，没有任何类型依赖它，生产组合与部分模块组合都能解析。
  - **按一侧问招募、按顺序问两侧**：Q3／Q5 既要「任一方」又要「双方」，并在两者之间夹着 `IsPreparing` 分派；按一侧回答，协议保留原有 `||`、`&&` 与分派位置，招募成员判定本身经表回答。席与 run 按 `(first, second)` 顺序问、命中即停，与原 `||` 短路一致，读到的 owner 与次数相同。
  - **Q11 用窄入口**：`WeaknessDomainService` 被 run 等 owner 依赖，注入完整准入会成环（TASK-04 依赖环清单）。窄入口只包装占位 owner，这正是原协议判定所用的 owner。
  - **Q12～Q15 用完整准入**：不成环；带 PVF 的 Application 全量没有出现部分模块夹具解析失败（TASK-05／06 遇到的 `DropMaterializationLimits` 情形未出现）。
  - **每处判定单独成员、在原位置调用**：Q13 若放进 `SortAsync`、Q15 若放进 `UseAsync`，会改变判定先后（Q15 会先读槽位、先学配方）；Q11、Q14 夹在同码的其他前提之间，Q12 在 `switch` 守卫里。所以每个承接服务只多一个只读成员，由 CMD 在原位置调用。
  - **新增成员不给默认实现**：准入的默认值等于放行，没有实现就静默放行会让装饰器或替换实现漏掉判定。所以 `RecoveryConflict`、`CargoSortConflict` 与其余三个承接成员一样是非默认成员，直接实现接口的测试替身按生产契约补上（装饰器转发，纯替身答 null），见测试改动。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误。
  - `Category=Unit`：Protocol.Tests 1149 通过；Application.Tests 1590 通过（含 `CommandHandlerArchitectureTests`、`DependencyGraphArchitectureTests`、`PartyBoundaryArchitectureTests`）；Host.Tests 25 通过（含 `RegistrationArchitectureTests`、`RequiredDependencyArchitectureTests`）。`DungeonOwnerRoutingSourceTests` 属 Unit，在 Protocol 的 1149 中通过。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，`FullyQualifiedName~AdmissionCharacterization`：Protocol.Tests 45 通过；Application.Tests 75 通过。测试体未改。
  - 带 PVF 的全量：Protocol.Tests 2854 例，27 失败；Application.Tests 8182 例，25 失败、11 跳过。逐条比对 trx，失败身份全部在 `verification/baseline-failures.txt` 中，无新增（`PvpRoomInviteTests.A_party_invitation_from_or_to_a_seated_character_is_refused` 两例通过）。
  - 三项非 Unit 守护（补登记后复跑）：未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个持有者，与基线相同；新类型与新成员不在任何违规清单中。
  - `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目、32 条直接引用）。
- Remaining：
  - TASK-08：`Document/PvpDuel.md` 中「组队一侧读 `IsSeated`」改为经组队准入；新结构守护的许可清单可直接用上表「保留的直接 owner 调用」（攻坚分派、决斗房 type 2 自身命令、`DungeonLocator` 路由、离场 `runs.Find`、Q12「须在 run 中」前提），以及 recheck §3.2 中其余 A 组之外的 B～D 组。
  - Q4 在 `InvitationOfAsync` 的 `await` 之后判定。若该期间某一方会话不再是当前选中，原式仍按角色查 run 并回 0x08，现在准入答「无冲突」并进入 `RequestInvite`。单执行器串行下不可达，原注释也写明 Q4 今天不可达；spec-result 的并发时序差异可一并记录。
  - Q3／Q5 双方成员转小队邀请、`IsPreparing` 分支仍无表征用例（TASK-03 Remaining 已记），本单元未改变这些分派。
  - spec-result 的 AC-006 窄入口清单加上 Q11 `WeaknessDomainService`（依赖环）；新增 `IPartyAdmissionDomainService` 需写入设计说明；`Document/AntonRaidDesign.md:64` 仍链接已删除的 `PartyRunAdmission`，并入 TASK-08 文档最小修正。

## Quick Review

- 评审对象：TASK-07 合同 Revision 1 第 1 轮执行结果（上方 Result）。改动在 HEAD `9c18f65cb` 之上未提交：19 个生产文件（含 2 个新文件）、10 个测试文件。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；TaskContract Constraints；spec RQ-005／006／007／008／010、AC-005／008；admission-recheck §2.2、§3.2；AGENTS.md、Architecture.md、ProtocolCommands.md。评审者独立于实现者，只追加本节。
- 复跑：带 PVF 跑 `AdmissionCharacterization|PvpRoomInviteTests|PartyCommandHandlerTests|DungeonOwnerRoutingSourceTests`（Protocol.Tests，104 例）：82 过、22 失败，22 个失败身份全部在 `verification/baseline-failures.txt` 中（夹具无法构造 `StreetAssaultBattleProjection`，与本单元无关）。其余检查没有复跑，以 Result 为准。

```yaml
kind: rks-review
verdict: changes_required
```

### 核对结论

1. **逐点等价**：Q1、Q3～Q8、Q11～Q15 的调用位置、短路顺序、回包码都与原式相同。`EitherSide` 用 `??` 保持原来 `||` 的先后与命中即停；`RemovalConflict` 按候选顺序遍历、命中即停，等价于原来的 `Any`。各行读到的 owner 与键都没变：`DuelSeat` 读 `FindSeated`，生产中 `IsSeated` 就是 `FindSeated is not null`；招募按会话读 `IsRecruitingMember`；run 与占位按角色读 `Find`；Q15 的 `PracticeDuelSeat` 等价于 `{ IsPractice: true }`。当前会话这道关不改变结果：调用者经 `FindByConnection`，其余会话经 `TryGetInWorld`，都取自 selections；Q11、Q13～Q15 在问表之前已经过 `IsInWorld`／`TryGetInWorld`。只有 Q4 位于 `await` 之后，这一点 Result Remaining 已记录，单执行器下不可达。写单元内外的位置不变：Q11、Q13、Q15 仍在写单元内，Q1、Q12、Q14 仍在写单元外。分派原样保留：`IsPreparing` 先于「双方都是成员 → 小队邀请」，Q6 的 `IsLeased` 放行判定、Q7 离队时的取消准备也都留在攻坚 owner。
2. **新服务的位置与职责**：理由成立。`PartyBoundaryArchitectureTests` 禁止队伍命名空间的公开契约含 `SelectedSessionIdentity`，而准入以会话为键；CMD 又只能注入 `*DomainService`，所以需要一个薄包装。它只注入 `ICharacterActivityAdmission`，没有可变状态，职责就是「组队各行怎么问」，拒绝码映射留在 CMD，划分合理。在本单元涉及的协议文件内检索 `IsSeated`、`IsRecruitingMember`、`participation.Find`、`runs.Find`、`FindSeated`：剩下的命中都在 Result 的「保留的直接 owner 调用」表里，分别属于离场流程、路由、Q12 的「须在 run 中」前提；没有发现仍为准入调用 owner 的地方。`rooms`、`raids` 的注入还在，只用于 type 2 自身命令和攻坚分派。
3. **两个默认接口成员**：不可接受，见必改项 M1。
4. **测试改动**：表征测试不在 diff 中。其余改动属于补参数、新夹具 `PartyAdmission`、守护登记、许可项删除。`PartyAdmission` 拿到的替身与 handler 用的相同，或是同样为空的新实例：`PeerRoomStandIns.Rooms` 每次都 new 一个空的 `ScriptedPvpRooms`，已核对。`ScriptedPvpRooms.FindSeated` 的修改合理：它让替身符合生产不变式 `IsSeated ⇔ FindSeated is not null`；`AlsoSeated` 只在 `PvpRoomInviteTests` 的两处出现，返回的 `Elsewhere` 是普通房间，不会误答练习席。`DungeonOwnerRoutingSourceTests` 只删除了 5 个已不存在的 `ParticipationLookup` 许可项，没有新增或放宽。

### 必改项

- **M1 `IWeaknessDomainService.RecoveryConflict`、`IInventorySortDomainService.CargoSortConflict` 改为非默认成员，并给测试替身补上实现。**
  - 缺陷：在准入语义下，`=> null` 等于「没实现就放行」。Result 举的先例 `RetryPendingWeakness` 是可以不做的钩子，默认空操作是安全的；准入的默认值却是放行，两者不能类比。
  - 已经发生的后果：`RecoveryAndReviveProtocolCommandFlowTests.ObserveWeakness`、`InventorySortProtocolCommandFlowTests.ObserveSorting` 是包装真实服务（`actual`）的装饰器。默认成员让它们静默地不转发，这两组协议流程测试经过真实 handler 时已经不再问 Q11／Q13 的准入，Result 自己也承认它们「不再在写单元内读占位」。以后在生产中加装饰器或换实现，也会同样静默放行，编译器不会提示。为了少改测试替身而让生产契约带上放行默认值，属于测试便利反过来塑造生产契约。
  - 这算不算 AC-008 允许的改动：算。AC-008 约束的是测试体，也就是测试方法与断言。替身类按生产契约补一个成员，与补构造参数同类；本单元对 `ScriptedPvpRooms.FindSeated` 的修改已经是同一类做法，不改补参数的理由前后不一致。
  - 最小修正：删去两个默认体。2 个装饰器转发 `actual.RecoveryConflict(session)`／`actual.CargoSortConflict(session)`。其余纯替身补 `=> null`，共 8 个：`NoWeakness`、`RecordingWeakness`、`ViewReadingWeakness`、`ReturnWeakness`、`State`、`FixedWeakness`、2 个 `WeaknessState`。在 Result 测试改动中逐条记录，归为「替身对齐生产契约」，并复跑这两组流程测试与 Unit 全量。

### 建议项（不阻塞）

- S1 `Document/AntonRaidDesign.md:64` 仍链接已删除的 `PartyRunAdmission`。请并入 TASK-08 的文档最小修正清单；Result Remaining 目前只列了 `PvpDuel.md`。
- S2 Q11 的窄入口给 `WeaknessDomainService` 新增了对占位 owner 的依赖。按 RQ-008 的字面，窄查询应只包装「判定方原本就依赖的 owner」。占位服务只依赖事务访问器，不会成环，实际没有问题；但 spec-result 的 AC-006 清单应说明：这一项包装的是原协议判定用的 owner，不是判定方原有的依赖。
- S3 剩余风险：Q4／Q5 的 run 拒绝、Q5 的入座拒绝，对应的协议用例都属于基线失败（夹具问题），本单元无法用它们验证。这几项的等价性只靠代码比对与 TASK-03 表征测试；TASK-03 中对应的表征用例覆盖不到时，请在 spec-result 中记明。
- S4 `ScriptedPvpRooms.IsSeated` 里的 `|| AlsoSeated.Contains` 已经多余，可以删去，也可以保留。

M1 已处理：两个默认实现已删除，2 个装饰器转发 `actual`，8 个纯替身补 `=> null`（逐条见 Result 测试改动），顺带处理 S4；复跑 Release `--no-incremental` 0 警告 0 错误；`Category=Unit` Protocol 1149、Application 1590、Host 25 全过；`RecoveryAndReviveProtocolCommandFlowTests`＋`InventorySortProtocolCommandFlowTests` 42 例全过；带 PVF 的 `AdmissionCharacterization` Protocol 45、Application 75 全过；三项非 Unit 守护失败内容与基线相同（未分类成员 8 个、`CeraShopRuleService.cs:123`、普查 14 个持有者）。

### 第 2 轮

- 评审对象：同一合同 Revision 1，按 M1 返工后的工作区（仍未提交）。只复审 M1，以及返工是否引入新的核心问题。
- 核对：
  - 两个接口里的默认实现已经删除，`RecoveryConflict`、`CargoSortConflict` 现在是非默认成员，注释里也去掉了「替身答无」的说法。生产实现仍只有 `WeaknessDomainService`、`InventorySortDomainService`。
  - 检索 tests 下所有实现这两个接口的类，共 10 个：
    - 两个装饰器 `ObserveWeakness`、`ObserveSorting` 已改为转发 `actual.*Conflict(session)`；
    - 其余 8 个纯替身（`NoWeakness`、`RecordingWeakness`、`ViewReadingWeakness`、`ReturnWeakness`、`State`、`FixedWeakness`、两个 `WeaknessState`）只新增了一行 `=> null`。
  - 测试 diff 里除了这些成员，没有其他新增改动。顺带做的 S4（`IsSeated` 改为只看 `FindSeated`）与生产不变式一致，`AlsoSeated` 的两个用例仍然通过。
- 复跑：Release 下 `RecoveryAndReviveProtocolCommandFlowTests`＋`InventorySortProtocolCommandFlowTests` 42 例全过；`PvpRoomInviteTests.A_party_invitation_from_or_to_a_seated_character_is_refused` 2 例全过。其余检查以 M1 处理说明为准。
- 结论：M1 已解决，没有引入新的核心问题。第 1 轮的 S1～S3 仍是建议项，由后续单元或 spec-result 处理。

```yaml
kind: rks-review
verdict: approved
```
