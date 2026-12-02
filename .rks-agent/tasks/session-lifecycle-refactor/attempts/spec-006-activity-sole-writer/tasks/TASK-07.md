# TASK-07 — 平行索引论证、验收测试补齐、失效文档语句修正

## Task Unit Contract

- Revision: 1
- Outcome and references: （1）平行索引与只为占用查询存在的查询成员逐项论证，判为删除的删除；（2）补齐尚无直接证据的验收测试：AC-003 派生口径中「已失效未关闭的已接受交易仍被转职拒绝」，AC-004 经断线、回选、选角顶替三条入口离开后旧代次活动不再回答（按会话与按角色）、同角色另一代次条目不受影响；（3）因读取器删除而失效的现行文档语句最小修正；（4）在本任务文件 Result 中给出 spec-result 所需的论证表。Spec RQ-003、RQ-004、RQ-007、RQ-012；AC-003、AC-004、AC-007；Plan T-008。
- Owned boundary: 判为删除的索引或查询成员所在的 owner 文件与其契约（Abstractions）、它们的测试替身与测试；新增验收测试（Application.Tests 或 Protocol.Tests，`Category=Unit` 优先）；`Document/` 与 `protocol/` 中直接描述 Activities 读取器或「准入逐个询问 owner」的语句（只做使其不失真的最小修改，完整同步属阶段 7）；守护 `ActivitySoleWriterTests` 的注释补充已知缺口。不改准入表、准入表征用例、owner 写方的写入点。
- Required checks: Release 0 警告；全部测试工程 `Category=Unit` 全绿；带 PVF 运行 Application.Tests 与 Protocol.Tests 全量，失败身份都在 `../verification/baseline-failures.txt` 中（`MirrorDungeonEntryTests…quota` 在北京时间 00:00～06:00 运行时会因每日重置时点失败，基线代码上同样失败——若在该时段运行则单独在 06:00 后复跑或注明）；三项非 Unit 守护不超出基线；删除项 `git grep` 无引用；`check.py` 通过；文档链接不失效。
- Dependencies: TASK-06
- Result review: not-required — 论证表与删除由完整结果评审逐项核对；删除错误会直接导致构建或测试失败；新增测试只增加证据；文档修改面小且阶段 7 统一复核。

## Detailed Plan

1. **平行索引论证**（Spec RQ-007）：对下列每项读代码，列出 TASK-06 之后剩余的使用方，判定处置：
   - 副本占位表 `DungeonParticipationDomainService.members` 与 `IDungeonParticipationDomainService.Find`；
   - 两塔 `membership` 与 `IsInTower`；
   - run 的 `runsByParty` 与 `IDungeonRunQueryDomainService.Find(CharacterId)`；
   - 决斗房 `seated` 与 `IsSeated`／`FindSeated`；
   - 专家商店 `open` 与 `HasOpenStore(CharacterId)`／`HasOpenStore(session)`／`FindOwned`；
   - 攻坚 `memberships` 与 `IsRecruitingMember`；
   - 交易、街决斗两服务的 `active` 与 `Find(session)`；摆摊 `stalls` 与 `Find(CharacterId)`。
   判定规则：只为回答「是否占用」而存在（删除读取器后无领域流程使用）→ 删除；承载领域逻辑（列出使用它的领域流程，如路由、提交冲突检查、房间查找、关店通知）→ 保留为领域内部状态。不为删除而删除；公开查询成员若失去全部生产调用方（只剩测试），删除该成员并调整测试，或写明保留理由（例如其他契约实现需要）。
2. **AC-003**：已失效（跨区 `Invalidate`）但未被扫描关闭的已接受交易，仍被转职拒绝；可在 Application 层经转职判定方入口断言（参照 `TownAdmissionCharacterizationTests` 夹具的构造方式，但写在新文件中，不改表征用例文件）。若已有用例覆盖，引用之并在 Result 写明。
3. **AC-004**：在既有离开测试夹具（`OccupancyDepartureTests` 或 `SessionDepartureCharacterizationTests` 的入口驱动方式）上，会话持有按会话键与按角色键的若干活动（经真实 owner 或直接写存储），分别经断线、回选、顶替入口离开后：按会话询问与按角色询问都不再回答该会话持有的条目；预先由同角色另一代次持有的条目（直接写存储布置）仍在。离开步骤失败注入的情形已由 TASK-01 覆盖，引用之。
4. **文档**：`git grep -n "读取器\|reader\|CharacterActivityReaders\|ICharacterActivityReader\|窄入口" -- Document protocol` 等，修正已失效的描述（例如「活动查询组合各 owner」改为「各 owner 写入活动存储，查询只读存储」）；生产代码中残留的 `spec-005`／`RQ-` 编号注释（`git grep -n "spec-00\|RQ-0" -- Server/src`）改为可独立读懂的表述。
5. **守护注释**：在 `ActivitySoleWriterTests` 注明已知缺口（TASK-06 快速评审 F1：partial 文件中以变量传入写入方式或调用 `EndSession` 的写法扫不到；行尾注释中的写调用会被当成代码）。

记录：Result 中给出论证表（项、剩余使用方、处置、理由）、删除清单、新增测试清单、文档改动清单与检查结论。

## Result

- Outcome: done
- Changed（对照基点 `f7a8a6b6d`；生产 13 个文件只改注释，文档 1 个，测试修改 1 个、新增 2 个）：
  - **平行索引论证表**（Spec RQ-007；剩余使用方为切换后 `Server/src` 中的生产调用，不计测试；结论：全部保留，没有删除项）：

| 项 | 剩余使用方（生产） | 处置 | 理由 |
|---|---|---|---|
| 副本占位表 `DungeonParticipationDomainService.members` | `Find`、`TryClaim` 冲突判断、`Changes.PrepareAsync` 提交前冲突检查、`ReleaseCommitted` | 保留为领域内部状态 | 它就是占位登记本身，唯一来源（`Document/DungeonRunKinds.md`「是否在副本中」） |
| `IDungeonParticipationDomainService.Find(CharacterId)` | `CharacterCurrentStateQueryDomainService.cs:67`（当前状态的「在副本中」）、`ReplayStateDomainService.cs:173`、`Protocol/Game/Dungeons/DungeonLocator.cs:55`（塔／普通副本路由）、`WeeklyAttendanceSlice.cs:146`；另有十余个 handler 注入该契约做 Release／路由 | 保留 | 路由与状态投影都依赖它，不是只为占用查询存在 |
| 两塔 `membership` | `Lookup` → `Find(session)`（全部塔路由与投影）、提交时成员冲突检查（幻影塔 :401、魔塔 :471） | 保留 | 塔 run 的成员索引 |
| `IIllusionTowerDomainService.IsInTower`／`IBossTowerDomainService.IsInTower` | 幻影塔 `TryReserveOrdinaryEntry`（:60）与 `EnterAsync` 自身座位检查（:91）；魔塔 `EnterAsync`（:91）；`Protocol/Game/Party/TowerRunKind.cs` → `TowerPartyDeparture.cs:83`（仍在塔中则不回城） | 保留 | 塔自身座位检查与离队回城判断属领域流程（准入表注明「塔自身座位」留在 owner） |
| run 的 `runsByParty` | `RunOf`（角色经队伍找到的 run）、`Publish`／`Remove`、入场替换检查（`DungeonRunStore.Entry.cs:146/151/364`）、`Moved` | 保留 | run 绑定队伍的目录 |
| `IDungeonRunQueryDomainService.Find(CharacterId)` | 约 40 个注入点：任务、祭坛、公会志愿者、修理、材料消耗、幸运星、遗忘之地、各副本 handler 与投影等 | 保留 | 找角色所在 run 是普遍的领域读取 |
| 决斗房 `seated` | `FindSeated`、提交时座位冲突（:1240）与座位登记（:1268/1276） | 保留 | 座位目录 |
| `IPvpRoomQueryDomainService.FindSeated` | 房间建／进／邀请的拒绝（`PvpRoomDomainService.cs:125/361/414/563/835/985`）、匹配（`Matchmaking.cs:125/203`）、`PvpRoomDepartureParticipant.cs:53`、`PvpSkillEditPolicy.cs:27`、`PvpTotalMatchTeamDomainService.cs:74`、Protocol `PvpBattleCommands`、`PvpDailyHealthReport`、`PvpRoomCommands`、`PvpTotalMatchCandidateProjection` | 保留 | 房间查找 |
| `IPvpRoomQueryDomainService.IsSeated` | 匹配配对过滤 `Matchmaking.cs:141` | 保留 | 有领域调用方；且读取器从未用它（基线 `e0b8019bf` 的调用方相同），不属于「只为占用查询存在」 |
| 专家商店 `open` | `TryOpen` 唯一性、访问、关店、`Track` | 保留 | 商店目录 |
| `HasOpenStore(CharacterId)` | `SessionAdjacentEntryDomainService.cs:51`（入场状态 `ExpertStoreEntryState`） | 保留 | 入场投影 |
| `HasOpenStore(SelectedSessionIdentity)` | `Protocol/Game/ExpertJobs/ExpertStoreSlice.cs:130`（无店时才离开访问） | 保留 | 关店／离开通知流程 |
| `FindOwned` | `ExpertStoreGameplayDomainService.cs:63`（访问校验） | 保留 | 访问流程 |
| 攻坚 `memberships` | `Of(session)`、建队与审批唯一性（:94/143/185）、`Rejoin.cs:35`、离开与战斗移除（:206/219、`Combat.cs:304`） | 保留 | 招募成员目录 |
| `IAntonRaidDomainService.IsRecruitingMember` | `Protocol/Game/AntonRaid/AntonRaidCommand.cs:104`（踢出目标判断）、`:145`（门票请求分派） | 保留 | 协议分派 |
| 交易 `active` | `Invite` 唯一性、`Invalidate`、`InvalidTrades` 扫描、`Close`、`Track` | 保留 | 交易目录 |
| `IPlayerTradeDomainService.Find(session)` | `PlayerTradeDepartureParticipant.cs:16`（离开关闭）、`Protocol/Game/Trade/GameSetTradeStateCommandHandler.cs:26`、owner 内 `IsUsable`／`Close`／`Track` | 保留 | 交易操作与离开流程 |
| 街决斗邀请 `active` | `InviteAsync` 唯一性（:37）、应答（:58）、关闭、到期扫描 | 保留 | 邀请目录 |
| `IStreetAssaultInvitationDomainService.Find(session)` | `StreetAssaultDepartureParticipants.cs:19/28`（离开撤回） | 保留 | 离开流程 |
| 街决斗对局 `active` | `Open`、加载／离开／断线／到期（:62/77/85/89/91/96） | 保留 | 对局目录 |
| `IStreetAssaultBattleDomainService.Find(session)` | `StreetAssaultDepartureParticipants.cs:49`、`Protocol/Game/StreetAssault/StreetAssaultBattleCommands.cs:66` | 保留 | 对局命令与离开流程 |
| 摆摊 `stalls` | 开摊唯一性（:98）、访问（:181）、列表（:277）、收摊（:249）、提交应用 | 保留 | 摊位目录 |
| `IPrivateStoreQueryDomainService.Find(CharacterId)` | `PrivateStoreDepartureParticipant.cs:21`、`Protocol/Game/PrivateStore/GamePrivateStoreCommand.cs:172`（访问） | 保留 | 访问与离开流程 |

  - **删除清单**：无。上表每项在切换后都仍有领域流程使用，没有只剩测试调用的公开查询成员；因此 `git grep` 删除核对不适用。
  - **新增测试**（均 `Category=Unit`，Application.Tests）：
    - `Sessions/EndedTradeCareerChangeTests.An_accepted_trade_a_move_has_ended_refuses_a_career_change_until_it_is_closed`（AC-003）：经完整组合（`TownAdmissionCharacterizationWorld`，只用不改）建立已接受交易，`Invalidate` 一侧（城镇区域变化对移动方所做的事），断言 `IsUsable` 为 false、owner 仍找到该交易、两侧真实 `CareerChangeDomainService.ChangeAsync` 都返回 `Trading`；`Close` 后两侧回到 `Unadvanced`。
    - `Sessions/Lifecycle/ActivityDepartureTests.Leaving_ends_what_the_session_held_and_nothing_another_generation_or_anyone_else_holds`（AC-004，Theory 4 例：断线、回选、同连接选角顶替、跨连接选角顶替）：离开会话直接在存储中持有按会话键（`TradeAccepted`、`RaidRecruitment`、`ExpertStoreOfSession`）与按角色键（`OrdinaryDungeon`、`DuelSeat`、`PracticeDuelSeat`）条目；同角色另一代次持有 `IllusionTowerSeat`（按角色）与 `StreetAssaultBattle`（按会话）；他人持有 `TradeAccepted` 与 `BossTowerSeat`。经入口离开后：按会话 `Read(leaver)` 与按角色 `ReadCharacter` 都只剩另一代次的 `IllusionTowerSeat`；另一代次与他人的条目原样；顶替两例另断言新选中会话不持有任何条目。变异检查：注释掉 `SessionDepartureCoordinator` 的 `EndSession` 尾步，4 例全部失败；已还原（`git diff` 为空）。
    - 已有覆盖引用：离开步骤注入失败后存储仍清除该会话条目、不动其他代次——`SessionDepartureCoordinatorTests.The_end_removes_the_leavers_activities_alone_even_when_steps_and_the_rest_of_the_end_fail`（TASK-01，含直接调用离开编排 API）；已失效未关闭交易仍被街决斗邀请拒绝——`OccupancyDepartureTests.An_ended_trade_not_yet_closed_still_refuses_a_street_assault_invitation`（TASK-04）。
  - **守护注释**：`Activities/ActivitySoleWriterTests.Scan` 的 remarks 补写已知缺口（TASK-06 快速评审 F1）：存储名在另一文件声明（owner 主文件声明字段、partial 文件使用）时，只有参数中出现 `ActivityWrite.` 字面的写调用能被识别，以变量传入写入方式的写调用与其上的 `EndSession` 扫不到；与代码同行的行尾注释或块注释中的写调用会被当作代码。
  - **文档与注释改动**：
    - `Document/DungeonRunKinds.md`「是否在副本中」：「活动读取器只从这项占用登记读出」改为「由这项占用登记在占用变化时写入活动存储，准入只读活动存储」。`protocol/` 中没有描述活动读取器或「准入逐个询问 owner」的语句。
    - 因读取器删除而失真的生产注释：`Abstractions/Activities/CharacterActivity.cs` 中 `ICharacterActivityQuery` 的 summary 与 remarks（原「从各 owner 的查询读出」，改为从各 owner 写入的活动存储读出、事务内同样看到暂存）；`Abstractions/Activities/IPartyAdmissionDomainService.cs` remarks（原「它不能询问这些 owner」，改为 owner 写入这些行的种类且都依赖队伍服务、队伍契约不带会话）；`Sessions/ExpertStoreDomainService.cs` `Track` remarks（「the reader asks」→「the store answers」）。
    - `spec-005` 编号注释改为可独立读懂的表述（10 处）：`IAccountStrikerSelectionDomainService`、`IWeaknessDomainService`、`IGuildVolunteerDomainService`、`IInventorySortDomainService`、`IItemUseEffects` 的「(spec-005 Qn)」改为「(admission row Qn)」（准入表 `Row.Source` 的行名）；`PartyAdmissionDomainService` 改为「(rows Q1, Q3 to Q8)」；`PrivateStoreDomainService`（CRLF 保持）、`StreetAssaultInvitationDomainService`、`ExpertStoreGameplayDomainService` 的「class c」改为说明这是 owner 自身占用、不在准入表；`GiantDragonDomainService` 的「category b」改为「是 run 自身状态、不是活动」。
- Why：
  - 论证只看「删除读取器后还有没有领域流程用它」。各项都至少有路由、提交冲突检查、目录唯一性、离开参与者或协议分派之一在用，按「不为删除而删除」全部保留。
  - AC-003 选在完整组合上经真实转职判定方断言，因为派生口径「失效但未关闭仍占用」只有在交易 owner、存储与转职判定方三者真实组合时才能被证伪；夹具复用表征世界但写在新文件，表征文件零改动。
  - AC-004 直接写存储布置条目，使「被清除」只能来自离开尾步而不是 owner 释放；四个入口共用一个 Theory，按会话与按角色两种读法都断言，并用另一代次与他人条目钉住「不越界」。
- Checks（原始输出在 `/private/tmp/claude-501/-Users-puxianguo-project-DNF-JP-86-Server/bd77a8c2-fd2b-4029-95f7-b19912636fc1/scratchpad/spec006/task07/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告 0 错误（`build.txt`）。
  - 全部测试工程 `Category=Unit`（`unit.txt`）：Application 1655（较 TASK-06 多新增 5 例）、Protocol 1155、Networking 28、Host 25、Infrastructure 23、HttpApi 1、Pvf 37，全部通过。
  - 三项非 Unit 守护（`guards.txt` 详细输出、`guards-plain.txt` 与 TASK-06 同格式）：`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 失败内容与 TASK-06 `guards.txt` 逐行相同（扫描文件数同为 2833），不超出基线。
  - 带 PVF 全量（`PVF_ARCHIVE_PATH=$HOME/Downloads/Script.pvf`，`full-*.txt`、`full-status.txt`），用 TASK-06 的 `compare.py` 比对 `baseline-failures.txt`：
    - Application.Tests：运行于北京时间 2026-12-03 00:51:16～00:54:51，失败 26／通过 8211／跳过 11。基线外只有 `MirrorDungeonEntryTests.Refused_mirror_entry_does_not_create_a_run_or_reserve_daily_entry(boundary: "quota")`（期望 `DailyEntryLimitReached`，实际 null），与 TASK-06 记录的同一症状一致：运行时刻落在 00:00～06:00 的每日重置窗口内，TASK-06 已在基线代码上复现同样失败（`task06/head-mirror-quota.txt`）。本单元对镜像副本相关代码无任何改动（生产改动只有注释）。06:00 后复跑留给完成验证（见 Remaining）。
    - Protocol.Tests：运行于 00:54:51～00:54:57，失败 27／通过 2833，全部在基线中，与 TASK-06 的 27 相同。
    - 已知时序不稳定的用例没有出现在基线外。
  - `git diff e0b8019bf -- '*AdmissionCharacterization*'` 为空；`ActivityAdmissionTable.cs` 未改。`python3 -B Tool/ProjectReferences/check.py` 通过（`check.txt`）。文档只改一句正文，未增删链接。
  - 换行符：`git diff --stat` 与 `--ignore-cr-at-eol` 统计相同（15 个文件，+27／−18）；`PrivateStoreDomainService.cs` 仍为 `i/crlf w/crlf`；两个新文件为 ASCII／LF。
- Remaining：
  - 偏离计划：
    - `ActivityAdmissionTable.cs` 类注释中的「spec-005 admission recheck」编号未改：合同禁止改准入表，为免触碰该文件留给阶段 7 文档同步一并处理。
    - 计划第 4 步的 `git grep "spec-00\|RQ-0" -- Server/src` 命中 84 个文件，绝大多数是其他 spec 的 RQ 编号（执行器、出站、决斗、副本 run 等，例如 `PvpRoomDomainService.cs` 的 RQ-040／042、`DungeonRunStore.cs` 的 RQ-008）。本单元只改与活动准入相关的 `spec-005` 编号，其余不在本 Spec 范围内，未改。
    - 修正了 Owned boundary 未列出的 3 处生产注释（`CharacterActivity.cs`、`IPartyAdmissionDomainService.cs`、`ExpertStoreDomainService.cs`），因为读取器删除后这些句子失真；只改注释。
  - 交给完成验证：quota 用例须在北京时间 06:00 之后复跑一次，或在 completion-evidence 中注明时间窗口。
  - `Document/tasks/pvp-duel/design-r1.md` 仍写「组队入口检查 `IsSeated`」；这是任务过程稿，不是现行说明，留给阶段 7 判断是否清理。
