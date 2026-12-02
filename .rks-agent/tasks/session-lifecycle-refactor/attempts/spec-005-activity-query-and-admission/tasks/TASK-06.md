# TASK-06 — 城镇与社交族判定方迁移（P6、P7、P9、P10、P21 等）

## Task Unit Contract

- Revision: 1
- Outcome and references: P6、P7、P9、P10、P21 对他人占用的判定改为经 Activities 准入回答并映射原码；P11～P16 的 owner 自身互斥按（c）类保留（或改经表，须与原结果一致）；P8、P17、P18 无活动判定，在 Result 中注明。Spec RQ-004、RQ-007、RQ-010，AC-005（城镇族部分）、AC-008；Plan T-005。
- Owned boundary: P6～P17、P21 所在 Application 生产文件；必要时调整 `ActivityAdmissionTable` 行（写进 Result）；`CharacterActivityReading` 覆盖校验中加入「传入读取器不得重叠」（TASK-05 快速评审 S5）及其单元测试；只补构造参数的测试构造代码。
- Required checks: 同 TASK-05（TASK-02 表征测试不改测试体全过；Unit 全绿；全量失败不超出基线；守护子集）。
- Dependencies: TASK-05
- Result review: required — 交易两口径、专家商店两种键、决斗席在事务暂存内可见等细节，写错只在少数表征用例中暴露。

## Detailed Plan

依据：TASK-04 Result；TASK-05 Result 与 Quick Review（窄入口与完整准入的取舍：只组合部分模块的测试夹具解析不了某些读取器时，可改用窄入口，须在 Result 说明）；recheck §2.1、§4。

- 先做：`CharacterActivityReading.Conflict` 的覆盖校验同时拒绝重叠的读取器（程序错误），补单元测试。

- P6 `PrivateStoreDomainService`（成环）：窄入口 `ExpertStoreActivityReader`，行 `PrivateStoreOpening`（专家商店本会话），映射 `AlreadyOpen`，保持与 `NotHere` 检查的原先后；自身已开摊位（c）保留。
- P7 `ExpertStoreGameplayDomainService`：完整准入，行 `ExpertStoreOpening`（摆摊、专家商店本角色）→ `InvalidState`；真实队伍（非活动前提）与 `TryOpen`（c）保留原位置。
- P9 `CareerChangeDomainService`：完整准入，行 `CareerChange`；占位与决斗席 → `WrongPlace`，已接受交易 → `Trading`；城镇站位前提保持在前。
- P10 `StreetAssaultInvitationDomainService`（成环）：窄入口决斗席＋交易读取器，双方各问一次；`active`（c）、站位、真实队伍保持原先后。`IsUsable`／`CanAcceptAsync` 复用同一判定，扫描 `RemoveInvalid` 的结果不得改变。
- P21 `EnchanterStoreOperations`、`DisjointerOperations`：完整准入，行 `ExpertMachineMaintenance` → 原拒绝。
- P11～P16：自身互斥保持（c），Result 中逐处列出。
- 删除不再使用的注入；补传参数的测试逐个列出。

## Result

- Outcome: done
- Changed（`App/` = `Server/src/Dfo.Server.Application/`；行号为当前工作区；「完整」= 注入 `ICharacterActivityAdmission`，「窄」= 注入 `CharacterActivityReading`＋所列读取器；准入表 `ActivityAdmissionTable` 未改任何行）：
  - **先做（TASK-05 快速评审 S5）**：`App/Activities/CharacterActivityReading.cs` `Conflict` 的覆盖校验同时拒绝重叠的读取器（两个读取器答同一种类即抛 `InvalidOperationException`，不论该种类是否在行内），校验在当前会话判断与任何读取之前。新增单元测试 `CharacterActivityReadingTests.A_narrow_caller_handing_in_overlapping_readers_is_a_program_error`（行内重叠、行外重叠都抛，且一个读取器都不读；不重叠时正常回答）。生产调用方都不传重叠读取器，答案不变。
  - 逐判定点：

    | 点 | 位置（迁移后） | 行 | 入口 | 码映射与先后 |
    |---|---|---|---|---|
    | P6 摆摊开店 | `PrivateStore/PrivateStoreDomainService.cs:82` | PrivateStoreOpening［本会话专家商店］ | 窄（`ExpertStoreActivityReader`），成环 | 冲突 → `AlreadyOpen`。仍在 `IsInWorld`（`NotHere`）之后、站位检查（`NotHere`）之前，与原式先后相同。删除注入 `IExpertStoreDomainService expertStores` |
    | P7 专家商店开店 | `Sessions/ExpertStoreGameplayDomainService.cs:33` | ExpertStoreOpening［摆摊, 本角色专家商店］ | 窄（`PrivateStallActivityReader`、`ExpertStoreActivityReader`），偏离计划，见 Why | 冲突 → `InvalidState`。站位、城镇、真实队伍仍在同一个 `\|\|` 中，位于其前，码相同。删除注入 `IPrivateStoreQueryDomainService privateStores` |
    | P9 转职 | `Characters/CareerChangeDomainService.cs:37-42` | CareerChange［三种占位, 决斗席, 已接受交易］ | 完整 | 城镇站位（`WrongPlace`）保持在前，单独一行；之后问行：`TradeAccepted` → `Trading`，其余冲突 → `WrongPlace`。行内顺序与原式一致，且命中即停，所以「占位或决斗席命中时不读交易」与原式相同。删除注入 `dungeons`、`pvp`、`trade` |
    | P10 街决斗邀请 | `Pvp/StreetAssaultInvitationDomainService.cs:94-99` `EligibleTownMember` | StreetAssaultInvitation［决斗席, 未接受交易, 已接受交易］ | 窄（`DuelSeatActivityReader`、`TradeActivityReader`），成环 | 冲突 → 不合格（返回 `null`）。`IsInWorld`、站位、真实队伍仍在其前。`InviteAsync`、`CanAcceptAsync`、`IsUsable`（每秒扫描 `RemoveInvalid`）都经同一个 `EligibleTownMember`，双方各问一次，所以扫描的结果不变。删除注入 `rooms`、`trades` |
    | P21 附魔店修理 | `ExpertJobs/EnchanterStoreOperations.cs:121` | ExpertMachineMaintenance［本会话专家商店］ | 窄（`ExpertStoreActivityReader`），偏离计划，见 Why | 冲突 → `InvalidState`；仍在 `owner == session.CharacterId`、`IsInWorld` 之后，站位之前。`stores` 仍用于 `StageClose`，保留 |
    | P21 分解机维护 | `ExpertJobs/DisjointerOperations.cs:113` | ExpertMachineMaintenance | 同上 | 同上 |

  - 当前会话：六处在问行之前都已通过 `sessions.IsInWorld(session)`（`OnlineStateRegistry.FindExact`：账号当前选中且记录逐字段相等），所以 Activities 的当前会话这道关必然放行；判定对象都是本会话（P10 的双方也都是会话，由协议入口经 `TryGetInWorld` 取得）。没有归入（d）的地方。
  - 读取器与原调用的对应：P6、P21 的 `HasOpenStore(session)` 对应 `ExpertStoreOfSession`；P7 的 `HasOpenStore(characterId)` 对应 `ExpertStoreOfCharacter`，`privateStores.Find(c)` 对应 `PrivateStall`（同一接口，自带 `IsInWorld(stall.Owner)` 过滤）；P9 的 `dungeons.Find(c)` 对应三种占位，`FindSeated(c)` 对应 `DuelSeat`（练习房同置），`trade.Find(s) is { Accepted: true }` 对应 `TradeAccepted`；P10 的 `IsSeated(c)` 就是 `FindSeated(c) is not null`（`PvpRoomDomainService.cs:102`），事务暂存的可见性相同，`trades.Find(s) is null` 对应两交易位都不持有。
  - P8、P17、P18：没有活动判定。P8 `ExpertStoreGameplayDomainService.EnterAsync`（`:50`）／`CanVisit`（`:93`）只查来访者与店主的城镇站位；`stores.Enter` 内的 `IsCurrent`／reserved 属专家商店自身。P17 `GuildPartyTeleportDomainService.PrepareAsync` 只查队伍、站位、同频道、同区；`AuraPartyTeleportDomainService.OpenAsync:23` 的 `pending.ContainsKey(party.Key)` 是光环邀请自身的互斥（c）。P18 `TownTransitDomainService.RefuseCrossingAsync` 只看家园和公会大厅事实。都不入表。
- 保留的直接 owner 调用（都属（c）或非判定，不经表；本单元没有改动 P11～P16 的代码）：

  | 位置 | 调用 | 类别 | 理由 |
  |---|---|---|---|
  | `PrivateStoreDomainService.cs:100` | `stalls.TryGetValue(owner.CharacterId, …) && sessions.IsInWorld(existing.Owner)` → `AlreadyOpen` | c | 摆摊自身已开（在 `gate` 锁内、写入前），已加注释 |
  | `ExpertStoreGameplayDomainService.cs:44` | `stores.TryOpen(...)`（内部 `open.ContainsKey`，`ExpertStoreDomainService.cs:54`） | c | 专家商店自身已开，与写入同一步，已加注释。P7 行内的「本角色专家商店」在前面已经问过，二者都回 `InvalidState` |
  | `StreetAssaultInvitationDomainService.cs:34` | `active.ContainsKey(inviter) \|\| active.ContainsKey(invitee)` | c | 街决斗邀请自身互斥，已加注释 |
  | P11 `Pvp/StreetAssaultBattleDomainService.cs:25` | `Find(invitation.Inviter)`／`Find(invitation.Invitee)` | c | 街决斗对局自身互斥 |
  | P12 `Trade/PlayerTradeDomainService.cs:73`、`:79` | `Find(actor) is null && Find(target) is null`；`CanAcceptAsync:86-88`／`Accept:93`／`IsUsable:165-167` 的 `!trade.Accepted`、`ReferenceEquals(Find(trade.Inviter), trade)` | c | 交易自身互斥与自身有效性 |
  | P13 `Pvp/PvpRoomDomainService.cs:120`（`CreateAsync`）、`:409`（`Admit`） | `pending.FindSeated(c) is not null` → `AlreadySeated` | c | 决斗房自身入座，读本事务暂存 `pending` |
  | P14 `PvpRoomDomainService.cs:356` | `pending.FindSeated(invitee.CharacterId)` → `TargetSeated` | c | 同上，被邀者在决斗房中的座位 |
  | P15 `Pvp/PvpRoomDomainService.Matchmaking.cs:125`、`:141`、`:203` | `pending.FindSeated(...)`／`IsSeated(...)` | c | 匹配队列与决斗房自身入座 |
  | P16 `Raids/AntonRaidDomainService.cs:72`、`:76`（`Of(leader.Session)`）、`:175`（`CanJoin` 的 `memberships.ContainsKey`）；`Request:93-101`、`Respond:120-124`、`AntonRaidDomainService.Rejoin.cs:43-57` | 攻坚成员、留席 | c | 攻坚招募自身互斥（`CanJoin` 按角色，含留席，与读取器的 `IsRecruitingMember` 口径不同，所以本来就不能经表） |
  | `PvpRoomDomainService.cs:558`、`:830`、`:980` | `pending.FindSeated(...) is not { } room` | 非准入判定 | 房内操作取自己所在的房间，不是拒绝冲突 |

  非活动前提照旧留在判定方：P7 真实队伍（`:32`）、P10 真实队伍（`:97`）、P13／P14 `InParty`、P14 大厅 ready、P16 攻坚城镇站位与 `ExitOrdinaryParty`。
- 补传参数的测试（只补参数或改为传入包装同一替身的读取器，没有改任何断言或测试体逻辑）：
  - `Server/tests/Dfo.Server.Application.Tests/PrivateStore/PrivateStoreVisitTests.cs`：`PrivateStoreDomainService` 末参数由 `new ExpertStoreDomainService(transactions)` 改为 `new CharacterActivityReading(sessions), new ExpertStoreActivityReader(new ExpertStoreDomainService(transactions))`，并加一行 `using Dfo.Server.Application.Activities;`。该替身的 `Find(accountId)` 返回 null，所以准入在当前会话这道关就返回「无冲突」。原替身是新建的空专家商店，`HasOpenStore` 本来就总是 false，结果相同，测试也不走专家商店拒绝。
  - `Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/OccupancyDepartureTests.cs`：
    - `Stalls(...)` 末参数由 `world.Stores` 改为 `new CharacterActivityReading(world.Sessions), new ExpertStoreActivityReader(world.Stores)`。
    - 街决斗邀请构造中的 `TestRequired.Absent<IPvpRoomQueryDomainService>(), TestRequired.Absent<IPlayerTradeDomainService>()` 改为 `new CharacterActivityReading(world.Sessions), new DuelSeatActivityReader(<同一 Absent>), new TradeActivityReader(<同一 Absent>)`。Absent 的 `FindSeated`／`Find` 返回 null，与原来 `IsSeated` 返回 false、`Find` 返回 null 同义。
    - 加一行 using。
  - 本单元边界内的单元测试：`CharacterActivityReadingTests` 新增一例（见上），其余未动。
  - 表征测试（`TownAdmissionCharacterizationTests*`、`*AdmissionCharacterization*`）没有任何改动；它们从容器取服务，构造变化不影响它们。
  - `PrivateStoreVisitTests.cs` 与 `PrivateStoreDomainService.cs` 是 CRLF 文件，编辑后已恢复 CRLF，diff 只含改动行。
- Why：
  - **P7、P21 偏离计划（计划写完整准入，实际用窄入口）**：先按计划给两处注入完整 `ICharacterActivityAdmission`，带 PVF 跑 `AchievementTitleBookTests` 时 3 例失败：`Unable to resolve service for type 'DropMaterializationLimits' while attempting to activate 'DropMaterializationRuleService'`，与 TASK-05 中 P19、P20 遇到的情况相同。解析链是这样的：只组合 Application、Infrastructure、Persistence 的夹具，任务结算会解析 `IExpertJobDomainService`；它依赖 `DisjointerOperations`（P21）和 `ExpertJobProductionOperations`，后者再依赖 `EnchanterStoreOperations`（P21）；这两个操作类又都依赖 `IExpertStoreGameplayDomainService`（P7）。完整准入要构造全部 11 个读取器，其中塔、决斗房、攻坚的 owner 需要只在 Protocol 中登记的 `DropMaterializationLimits`。
    - 只把 P7 改成窄入口后仍是 3 例失败（P21 仍在链上）；P21 也改成窄入口后，66 例全部通过。
    - P7 在这条链上，有构造依赖为证（`DisjointerOperations`／`EnchanterStoreOperations` 注入 `IExpertStoreGameplayDomainService gameplay`），所以没有单独再做「只把 P21 改窄」的实验。
    - 两处窄入口只包装判定方原本就注入的 owner（P7 的 `privateStores`、`stores`；P21 的 `stores`），没有新增依赖边。生产组合中两处都不成环，与 TASK-04 清单一致。这与 TASK-05 快速评审 S1 是同一类理由：RQ-008 之外的窄入口理由（部分模块夹具），交给控制器在 spec-result 的 AC-006 中一并处理。
  - P9 按计划用完整准入；带 PVF 的全量运行没有因此出现新失败（`CareerChangeDomainService` 不在上述夹具的解析链上）。
  - P6、P10 按 TASK-04 的依赖环清单用窄入口：P6 经摆摊、决斗席、街决斗邀请三条读取器成环；P10 经街决斗邀请读取器成环。
  - 交易两种口径（recheck §4 第 2 条）：P9 只问 `TradeAccepted`，P10 问两位，各自写在表行里。已失效但未关闭的交易照旧算持有（读取器用 `Find(s)`，不判失效）。专家商店两种键（第 3 条）：P6、P21 用本会话，P7 用本角色。决斗席在事务暂存内的可见性：P9（`FindSeated`）与 P10（`IsSeated` = `FindSeated is not null`）都由 `DuelSeatActivityReader.FindSeated` 回答，读的是同一份暂存。
  - 行内命中即停（TASK-05 第 0 步）让 P9 只在占位、决斗席都不命中时才读交易，P10 只在不在座时才读交易，与原 `||`／`&&` 的短路一致；被读的 owner 和读取次数都与原式相同。
- Checks：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告、0 错误（最终改动后复跑）。
  - `Category=Unit`：Application.Tests 1590 通过、0 失败（TASK-05 时为 1589，多出的 1 例是新增的重叠校验测试）；Host.Tests 25 通过；Protocol.Tests 1149 通过。
  - `PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，`FullyQualifiedName~AdmissionCharacterization`：Application.Tests 75 通过（其中 `TownAdmissionCharacterization` 29 例）；Protocol.Tests 45 通过。测试体未改。
  - 补参数的测试与 Activities 单元测试（`OccupancyDepartureTests`、`PrivateStoreVisitTests`、`Dfo.Server.Application.Tests.Activities`）：91 通过。`AchievementTitleBookTests`：66 通过。
  - 带 PVF 的 Application.Tests 全量：8182 例，25 失败、11 跳过。逐条比对 trx，25 个失败身份全部在 `verification/baseline-failures.txt` 中，无新增。
  - 三项非 Unit 守护：未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个持有者（`StreetAssaultInvitationDomainService` 在基线中已有），与基线相同。
  - `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目、32 条直接引用）。
- Remaining：
  - spec-result 的 AC-006 窄入口清单需加上 P7、P21，理由同 P19、P20（部分模块夹具，不是生产依赖环）。窄入口使用方的完整清单是：P1～P4、P6、P7、P10、P19、P20、P21、P22（`CharacterItemUse`）、P25、P27（祭坛、金银角、比武大会）。
  - Protocol、Networking 的非 Unit 全量本单元没有跑（合同未要求）。P10 的扫描 `RemoveInvalid` 由 Protocol 的每秒任务驱动，建议在 TASK-08 的完成验证中一并跑。
  - P10 准入在 `IsUsable` 扫描路径上被反复调用：每个未决邀请每秒问两次。每次多一次 `sessions.Find(accountId)`（一次加锁字典读），读取次数与原来相同，没有可观察影响。

## Quick Review

- 评审对象：TASK-06 合同 Revision 1 的第 1 轮执行结果（上方 Result）。改动在 HEAD `f87b37432` 之上，尚未提交：7 个生产文件、3 个测试文件。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；TaskContract Constraints（行为保持、（a）～（d））；spec RQ-004／007／008／010、AC-005／006／008；admission-recheck §2.1（P6～P17、P21）、§4 第 2、3、6 条；TASK-05 Quick Review；AGENTS.md。评审者独立于实现者，只追加本节。
- 复跑：带 PVF 跑 `AdmissionCharacterization`、`Activities`、`OccupancyDepartureTests`、`PrivateStoreVisitTests`、`AchievementTitleBookTests`，Application.Tests 232 项全部通过（75＋91＋66）。其余检查（Release 构建、Unit 全量、PVF 全量基线对照、守护、check.py）没有复跑，以 Result 为准。

```yaml
kind: rks-review
verdict: approved
```

### 核对结论

1. **逐点等价**
   - **当前会话这道关**：六处问表之前，同一短路链里都已经要求 `IsInWorld`。`IsInWorld` 走 `FindExact`（`OnlineStateRegistry.cs:258-262`），成立时 `Find(AccountId) == session` 也必然成立，所以这道关不会让结果改变。
   - **P6**：仍是 `IsInWorld`（`NotHere`）→ 专家商店按会话（`AlreadyOpen`）→ 站位（`NotHere`），顺序和码都没变。读取器另外读了一次 `HasOpenStore(CharacterId)`，它只是加锁读字典（`ExpertStoreDomainService.cs:39-47`），没有副作用。
   - **P7**：行［PrivateStall, ExpertStoreOfCharacter］，顺序与原来的 `privateStores.Find(c) || HasOpenStore(c)` 相同，按角色的口径也相同。它仍在站位、城镇、真实队伍之后，回 `InvalidState`；`TryOpen` 留在原位置。
   - **P9**：把原来的一个 `||` 拆成「站位」和「问表」两步，先后不变。行的顺序是三种占位、决斗席、已接受交易，前四项回 `WrongPlace`，`TradeAccepted` 回 `Trading`。未接受的交易：读取器返回 `TradeUnaccepted`，但这一种不在行里，所以不拒绝，与原来的 `{ Accepted: true }` 一致。练习房的座位会同时答出 `DuelSeat`，所以照样命中。这一行命中即停，因此「在座就不读交易」的短路也保住了。
   - **P10**：`IsSeated` 等于 `FindSeated is not null`（`PvpRoomDomainService.cs:102`）。行［DuelSeat, 两种交易］，与原来的 `!IsSeated && Find is null` 等价，读到的事务暂存也相同（`Staged` 分支）。`InviteAsync`、`CanAcceptAsync`、`IsUsable` 都经过同一个 `EligibleTownMember`，所以 `RemoveInvalid` 扫描的结果不变。
   - **P21**：只是把 `HasOpenStore(session)` 换成 `ExpertStoreOfSession`，在 `owner==` 和 `IsInWorld` 之后、站位之前，码不变。
   - **依赖**：P9 改用完整准入后，新加的依赖都来自 11 个读取器。`ICareerChangeDomainService` 只在登记处出现，没有任何 owner 依赖它，所以不会成环。
2. **保留清单**：在 Application 里检索 `HasOpenStore(`、`IsSeated(`、`FindSeated(`、`trades.Find(`、`IsInTower(`、`IsRecruitingMember(`。P11～P16 剩下的命中都是 owner 查询自己的状态，属于（c），与保留表一致。表外的命中都不在 TASK-06 的范围内，而且都不是准入判定：`SessionAdjacentEntryDomainService:51`（入场状态投影）、`PvpTotalMatchTeamDomainService:74`、`PvpSkillEditPolicy:27`、两个离开参与者，以及塔、参与相关的点（TASK-05 已处理）。`AntonRaidDomainService.Combat` 里的 `dungeonRuns.Find` 属于攻坚 run 内部流程，不是拒绝其他活动。P8、P17、P18 确实没有活动判定（GuildPartyTeleport 的构造参数里没有任何占用 owner）。没有发现漏迁的「owner 查别人的占用」。
3. **窄入口理由与重叠校验**
   - P7 在 P21 的解析链上，这一点有构造依赖可以证明：`DisjointerOperations` 和 `EnchanterStoreOperations` 都注入了 `IExpertStoreGameplayDomainService`。改窄之前 3 例失败、改窄之后 66 例全过，本次复跑也是 66 例全过。窄入口只包装原本就注入的 owner，没有新增依赖边。这个理由与 TASK-05 的 P19、P20 属于同一类（不是生产依赖环），见建议 S1。
   - 重叠校验放在当前会话检查和所有读取之前，用的是 `answered & reader.Kinds`；完整集合由 `Complete` 保证不重叠，所以不受影响。新增的单元测试覆盖了三种情形：行内重叠、行外重叠，以及不重叠时正常回答。
4. **测试改动**：只改了 3 个文件。两个构造处只补参数，或者改成用读取器包装同一个替身：Absent 的 `FindSeated`／`Find` 返回 null，与原来 `IsSeated == false`、`Find == null` 同义。另外新增了一例单元测试。表征测试文件都不在 diff 中，测试体没有改动。

### 必改项

无。

### 建议项（不阻塞）

- S1 **交控制器处置（与 TASK-05 S1 同类）**：P7、P21 用窄入口的原因，是只组合部分模块的夹具解析不了 `DropMaterializationLimits`，不是 RQ-008 所说的依赖环。可是两处新加的 `<remarks>` 仍写着「spec-005 RQ-008」。建议控制器在 AC-006 记录这一类理由，或修订 RQ-008 时一并改掉注释里的引用，免得注释说的理由和实际不符。
- S2 Result 保留表里 P12 的行号 `:73`、`:79`，实际是 `:72`（`CanInviteAsync`）和 `:78`（`Invite`），写 spec-result 时顺手改正。
- S3 `PrivateStoreVisitTests` 的会话替身 `Find(accountId)` 返回 null，所以 P6 的准入在当前会话这道关就直接放行了。这个测试本来就不走专家商店拒绝（recheck §6 已记为基线缺口），本单元没有让它变差，不需要处理。
