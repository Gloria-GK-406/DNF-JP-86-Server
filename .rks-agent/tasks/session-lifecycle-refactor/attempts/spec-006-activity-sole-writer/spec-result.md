---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# Spec Result: 活动存储成为在线会话活动的唯一回答者

## Delivered

- **活动存储**（`Server/src/Dfo.Server.Application/Activities/CharacterActivityStore.cs`，Application 内部类型）：
  - 按角色键的种类：三种占位、两塔座位、普通 run、决斗席、练习房席、摆摊、按角色的专家商店。一个角色一条，并记录持有它的会话。
  - 按会话键的种类：两种交易、街决斗邀请、街决斗对局、按会话的专家商店、攻坚招募。条目以持有会话本身为键。
  - 两种写入方式。暂存（`Staged`）：在同一可写事务内可见，随事务提交生效，回滚即丢弃，读取不会因此登记事务。立即（`Immediate`）：写入即对所有读取可见。
  - 摆摊只在持有会话在世时算占用，这一判断放在读取侧。
  - 存储登记为玩法状态写入口：`Hold`、`Drop`、`EndSession` 为 W，`Read`、`ReadCharacter` 为 R。
- **唯一写方**：16 种活动都由各自的占用 owner 写入，写入点在 owner 自身状态变化的汇聚点，条件与 owner 原查询相同；写入方式按 owner 状态是否随事务回滚选择。见下表。
- **离开失效**：会话离开编排固定尾步的第一步是 `EndSession(会话)`，删除以该会话为持有者的全部条目。其余尾步或离开步骤失败都不影响这一步；另一代次持有的条目、无持有会话的条目都保留。
- **只读存储**：
  - `ICharacterActivityQuery`、`ICharacterActivityAdmission`、按角色入口 `ConflictOfCharacter`、`IPartyAdmissionDomainService` 只依赖活动存储与选中会话服务。会话限定（只回答账号当前选中的会话）和准入表行序不变。
  - 11 个读取器、组合委托与双读对照钩子都已删除。
  - 按会话的窄入口全部删除，各判定方改注入完整准入，因为存储不依赖 owner，依赖环与组合问题随之消失。按角色入口仍经 Application 内部的 `CharacterActivityReading`，不向 Protocol 暴露不做会话限定的入口。
- **队伍成员变化观察**：普通 run 的回答由队伍当前成员派生，为此新增 Application 内部观察接口（`Parties/PartyMembershipObservation.cs`）。队伍服务在成员变化后通知，由 run owner 在 `Moved` 中按原查询重算并写存储。
- **结构守护**（`Server/tests/Dfo.Server.Application.Tests/Activities/ActivitySoleWriterTests.cs`，Unit）：
  - (a) Activities 类型的构造参数与字段不得引用 O1～O17 的 owner。
  - (b) 存储写调用只允许出现在下表的 owner 文件中，且只能写该文件登记的种类；`EndSession` 只允许出现在离开编排，具名许可。

  两项都带违规反例与防空扫。已知缺口写在守护的注释中：partial 文件中以变量传入写入方式的写调用扫不到，行尾或块注释中的写调用会被当作代码。

### 写入点／释放点（AC-002）

路径相对 `Server/src/Dfo.Server.Application/`。各单元的核对细节见 `tasks/TASK-02.md`～`TASK-05.md` 的 Result。

| 种类 | O | owner 写入点 | 释放点 | 方式 | 原释放方式的落点 |
|---|---|---|---|---|---|
| OrdinaryDungeon／IllusionTowerDungeon／BossTowerDungeon | O1 | `World/DungeonParticipationDomainService.cs` `Changes.Set`（经 `TryClaim`） | 同一 `Changes.Set`（经 `Release`）；`ReleaseCommitted` 实际移除时 | Set 暂存；ReleaseCommitted 立即 | 塔随事务释放；普通副本离场的 `ReleaseCommitted` |
| IllusionTowerSeat | O2 | `World/IllusionTower/IllusionTowerDomainService.cs` `Changes.Add`／`Put` → `Changes.Seat` | 同一 `Seat` | 暂存 | 塔离开、到期返回均经 `Put` |
| BossTowerSeat | O3 | `World/BossTower/BossTowerDomainService.cs` `Changes.Add`／`Put` → `Changes.Seat` | 同一 `Seat` | 暂存 | 同上（含 `ReleaseForSelectionAsync`） |
| OrdinaryRun | O4 | `World/DungeonRunStore.cs` `Publish`；`Moved`（换队） | `Remove`（目录仍指向本 run 时）；`Moved` | 立即 | run 结束、替换、中止经 `Remove`；离队、解散、租约换队经 `Moved`；个人离开副本不变（原查询不看 `Released`） |
| DuelSeat／PracticeDuelSeat | O5 | `Pvp/PvpRoomDomainService.cs` `Changes.Put` → `Changes.Seat` | 同一 `Seat` | 暂存 | 离座、删房均经 `Put` |
| TradeUnaccepted／TradeAccepted | O7 | `Trade/PlayerTradeDomainService.cs` `Invite`、`Accept` → `Track` | `Close` → `Track` | 立即 | 主动、每秒扫描、离开参与者三路都经 `Close`；`Invalidate` 不写 |
| StreetAssaultInvitation | O8 | `Pvp/StreetAssaultInvitationDomainService.cs` `InviteAsync` 提交应用 → `Track` | 私有 `Remove` → `Track` | 立即 | 应答 `Close`、离开 `Close`、扫描 `RemoveInvalid` 都经 `Remove` |
| StreetAssaultBattle | O9 | `Pvp/StreetAssaultBattleDomainService.cs` `Set`（只写新战斗者）→ `Track` | `Finish` 提交应用 → `Track` | 立即 | 离开、死亡、扫描到期、离开参与者都经 `Finish` |
| PrivateStall | O10 | `PrivateStore/PrivateStoreDomainService.cs` `OpenAsync` → `Track` | `Withdraw`；`StallChanges.CommitAsync` 实际移除时 → `Track` | 立即 | 主动关店、退还任务、离开撤摊 |
| ExpertStoreOfSession／ExpertStoreOfCharacter | O11 | `Sessions/ExpertStoreDomainService.cs` `TryOpen` → `Track` | 私有 `Remove` → `Track` | 立即 | `CloseOwned` 与暂存关闭的提交都经 `Remove` |
| RaidRecruitment | O12 | `Raids/AntonRaidDomainService.cs` `Create`、`Respond`；`AntonRaidDomainService.Rejoin.cs` `Rejoin` → `Track` | `RemoveMember`、`Disconnected`（转留席）、`AntonRaidDomainService.Combat.cs` `CleanTerminalRaids` → `Track` | 立即 | 留席到期、离开、终局清理 |

不进存储的 O 编号：
- O6（决斗大厅 ready）是前提，不是活动。
- O13（婚房）、O14（光环组队传送邀请）、O15（守护祭坛运行态）、O16（入场意图）、O17（比武大会状态）不是任何判定方询问的活动种类。
- 不对称第 10 条中，光环邀请与攻坚审批原样保留：前者每秒扫描，后者惰性清。

### 平行索引论证（AC-007）

结论是全部保留，没有删除项。各 owner 的目录与查询成员（副本占位表与 `Find`、两塔成员表与 `IsInTower`、run 的队伍索引与 `Find`、决斗席表与 `FindSeated`／`IsSeated`、专家商店开店表与 `HasOpenStore` 两种重载及 `FindOwned`、攻坚成员表与 `IsRecruitingMember`、交易／街决斗／摆摊的目录与 `Find`）在读取器删除后，都仍有路由、提交冲突检查、目录唯一性、离开参与者或协议分派这类领域流程使用。对外回答「是否占用」的只有活动存储。逐项的剩余使用方见 `tasks/TASK-07.md` Result 的论证表。

### 双读对照（AC-006）

- 机制：TASK-01 在 `CharacterActivityReading` 中加入对照钩子，每次经读取器回答后，与存储对同一键的回答比较，不一致立即抛出。TASK-02～05 每接入一类写方，就扩充一次对照集合。
- 对照提交：`b9abd4523`，对照集合等于全部 16 种。该提交在解决方案全部 9 个测试工程上跑了全量（含 PVF），失败都在基线内，对照不一致为 0。删除读取器的提交 `f7a8a6b6d` 晚于它。
- 对照中发现的不一致都来自测试替身不写存储，已改为在布置处写存储，或让 owner 与读取共用同一个存储。没有发现生产写方的遗漏。

### 测试改动（RQ-009）

- 准入表征用例与其夹具：`git diff e0b8019bf HEAD -- '*AdmissionCharacterization*'` 为空。
- 其余既有测试的改动都属于下列类别，逐文件记录在 `tasks/TASK-01.md`～`TASK-06.md` 的 Result 中：
  - 补构造参数；
  - owner 与读取共用同一存储；
  - 替身改为在布置处写存储，以表达同样的占用（包括删除 TASK-02 引入的「查询时写存储」镜像替身）；
  - 改用真实 owner；
  - 对已删除的读取器做的测试，改为对存储与读取做等价断言。
- 另有两处不在上述字面类别中，单独列出：
  - TASK-01 中 `CharacterActivityReadingTests.No_activity_type_holds_mutable_state` 排除了存储类型。存储的状态由写入口表与普查把关，对其他 Activities 类型的约束不变。
  - TASK-05 中 `PrivateStoreVisitTests.A_close_takes_the_stall_down_when_it_commits` 的事务提交挪进执行器（`TestGameplay.RunAsync`），因为关店提交现在要写存储，带写断言；断言不变。

### 行为差异

- 有意的行为变更：无。
- **离开步骤失败后的差异**（根 SC-6「会话结束后旧活动失效」的直接结果，控制器已接受，并入根 SC-9）：
  - 某个离开步骤失败、owner 仍记着占用时，尾步照样删掉该会话持有的条目，于是同角色的后继会话不再因这条旧占用被拒。
  - 各种类的持续时间不同：
    - 副本占位、普通 run、按角色的专家商店，差异一直持续到 owner 下一次释放或换队。
    - 塔座位、决斗席，在 owner 下一次改动该 run 或房间时，会以已离开的会话为持有者把条目写回。
    - 按会话键的种类，判定方观察不到差异，因为读取只问当前选中的会话。
  - 正常离开路径上，各离开参与者已先释放占用，没有差异。旧会话被顶替时，离开总在它仍是当前选中时完成；陈旧会话的离开在断线入口就被跳过。
- **按角色入口接受条件的语义变化**：按 RQ-005，按角色入口的接受条件改为「行内全是按角色键种类」。按角色的专家商店在存储中属于按角色键，所以 `ExpertJobCraft` 这类行现在可以按角色询问，spec-005 时会判为程序错误。生产中没有这样的调用方。
- **时序差异**（判定方观察不到）：
  - 原读取器在可写事务中读 owner 时，会让 owner 登记空的事务参与者，现在不会，因此登记顺序不同。决斗房也少了一次读取时顺带的过期邀请清理。
  - 两塔与决斗每次 `Put` 都会把成员重新暂存一遍，所以存储参与者会登记进大多数相关事务；值不变。
  - 队伍成员变化到 `Moved` 写入之间有一个窗口，落在同一作业、同一调用内。

### 交给根控制器的事项

- 根 SC-9：上述「离开步骤失败后的差异」。
- 阶段 6（幽灵发现）：幽灵清理复用离开编排 API，尾步失效已覆盖，有直接调用 API 的测试。
- 阶段 7（文档）需要做的：
  - 把活动存储写成具名机制：它是 owner 事实的同步副本，由 owner 唯一写入、离开时整代次失效、带守护。队伍成员变化观察接口也是新机制。架构审核规范通常把「需同步的副本」判为阻断，不写成具名机制，PR 审核可能拦下。
  - 写明按角色入口只留在 Application 的理由。
  - 清理 `ActivityAdmissionTable.cs` 类注释中残留的 `spec-005` 编号，以及 `Document/tasks/pvp-duel/design-r1.md` 中「组队入口检查 `IsSeated`」的过程稿表述。
- 证据缺口：「组队有 run 时申请或邀请」「run 中单人入队」「接受邀请时有人在决斗席」这几个协议级用例在基线就失败，夹具无法构造 `StreetAssaultBattleProjection`。这些路径由 Application 层的组队准入表征用例覆盖。
- 守护缺口：见 Delivered 中守护 (b) 的已知缺口。
- 与本 Spec 无关的测试时窗问题：`MirrorDungeonEntryTests.Refused_mirror_entry_does_not_create_a_run_or_reserve_daily_entry(boundary: "quota")` 在北京时间 00:00～06:00 运行时必然失败，基线代码同样失败，原因是用例按当天日期写入次数，而每日重置在 06:00。根验证若在这个时段运行，需要按同样方式区分。
- 需实机确认：无（没有有意的可观察行为变更）。

## Verification

- 完整结果评审：[reviews/change-review.md](reviews/change-review.md)（approved；发现 1、5 已在封存前修正，其余写入本文件）。
- 新鲜验证：[verification/completion-evidence.md](verification/completion-evidence.md)（判定口径见 [verification/baseline.md](verification/baseline.md)）。

## Repository Result

- Changed paths：
  - `Server/src/Dfo.Server.Application/Activities/`：新增存储，删除读取器文件；
  - 11 个 owner 的生产文件；
  - `Parties/`：观察接口与通知；
  - `Sessions/Lifecycle/SessionDepartureCoordinator.cs`；
  - 改注入的判定方；
  - 只改注释的 Abstractions 契约；
  - `Document/DungeonRunKinds.md` 中的一句；
  - Application、Protocol 测试；
  - 本 attempt 目录。
- Spec baseline：`e0b8019bf1ccd44783a197c3a73d94e84fc7cea4`
- 检查点提交：
  - `2bdf71c9d`：规划；
  - `276e81371`：TASK-01，存储与离开失效；
  - `d73d693df`：TASK-02，暂存族写方；
  - `f7cf80197`：TASK-03，普通 run；
  - `0e8e6b25a`：TASK-04，会话键族；
  - `b9abd4523`：TASK-05，商店族与全种类对照；
  - `f7a8a6b6d`：TASK-06，切换与守护；
  - `abe7128e2`：TASK-07，论证、补测、文档；
  - `898ec98a8`：评审修正。
- Rollback：not applicable
- Parent rollback required：no
