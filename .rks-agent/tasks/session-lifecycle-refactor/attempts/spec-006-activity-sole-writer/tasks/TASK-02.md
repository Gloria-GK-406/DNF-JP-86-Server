# TASK-02 — 事务暂存族写方：副本占位、两塔座位、决斗席

## Task Unit Contract

- Revision: 1
- Outcome and references: `DungeonParticipationDomainService`（O1：`OrdinaryDungeon`／`IllusionTowerDungeon`／`BossTowerDungeon`）、`IllusionTowerDomainService`（O2：`IllusionTowerSeat`）、`BossTowerDomainService`（O3：`BossTowerSeat`）、`PvpRoomDomainService`（O5：`DuelSeat`／`PracticeDuelSeat`）在自身状态变化的汇聚点写入活动存储，这 7 种加入双读对照集合 `CharacterActivityReading.Compared`，对照在全部 Unit 与相关 PVF 测试中不报不一致。Spec RQ-002、RQ-003；Plan T-002。
- Owned boundary: 上述四个 owner 的生产文件（含其嵌套 `Changes`）；`CharacterActivityReading.Compared`；测试中为使 owner 与读取共用同一存储实例而做的夹具／构造调整（`TestRequired.ActivityReading` 等共享辅助、手工构造这些 owner 的测试），以及本单元新增的写方测试。不改准入表征用例文件（`*AdmissionCharacterization*.cs` 中的测试类；其夹具文件只允许构造与注册调整）。
- Required checks: Release 构建 0 警告；Application.Tests、Protocol.Tests `Category=Unit` 全绿；带 PVF（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）运行 Application.Tests 与 Protocol.Tests 中 `FullyQualifiedName~World|FullyQualifiedName~Pvp|FullyQualifiedName~Party|FullyQualifiedName~Dungeon|FullyQualifiedName~Tower|FullyQualifiedName~Admission`，失败只能是 `../verification/baseline-failures.txt` 中的；两项写入口守护失败身份不超出基线。
- Dependencies: TASK-01
- Result review: required — 写入点错漏会让存储与 owner 分叉，而切换后（TASK-07）只读存储；双读对照只在测试覆盖到的情形中把关，写入方式（暂存／立即）选错的后果可能只在未覆盖的事务交错中出现，需要独立核对写入点表。

## Detailed Plan

通用规则（Plan「写方接入原则」的落地）：
- **只在 owner 可见状态真正改变时写，条件与 owner 相同**。例如 `ReleaseCommitted` 只在 `members[id] == expected` 时 `Drop(..., Immediate)`；不要在调用方追加写入。
- **暂存的 owner 在暂存处写 `Staged`**（使同一事务内读取可见，提交随 owner 一起生效，回滚随 owner 丢弃）；在提交应用或直接改动处变化的写 `Immediate`。
- 按角色键：`store.Hold(kinds, character, holder, write)`／`store.Drop(kinds, character, write)`。owner 知道会话的传 owner 记录的会话（塔成员、决斗席座位的 `Session`）；副本占位不知道会话，传 null（存储取当前选中）。
- 每个 owner 写入／清除各汇聚在一个私有方法中（例如 `Changes.Set` 内、塔的暂存 `Add`／`Put` 内），便于 RQ-010(b) 的守护与 spec-result 写入点表。

逐 owner：
1. **副本占位（O1）**：`Changes.Set(id, next)` 中同时 `store` 暂存：next 为空 → `Drop(Dungeon, id, Staged)`；否则先 Drop 三种模式位再 `Hold(位(next.Mode), id, null, Staged)`（或按需只 Hold 对应位并 Drop 其余两位）。`ReleaseCommitted` 在实际移除时 `Drop(Dungeon, id, Immediate)`。确认 O1 的暂存与立即两条路径在同一事务里对同一角色交错时，存储与 owner 结果一致（TASK-01 快速评审非阻塞第 1 条）：owner 在 Prepare 中会因 `members` 被直接改而拒绝提交，存储的暂存随之回滚；若发现一致性依赖提交顺序，在 Result 中写明论证或加一例测试。
2. **两塔座位（O2、O3）**：在各自 `Changes.Add`／`Put` 中，比较本事务中该 run 此前可见的成员（`changes` 中的 After，或已生效 `runs[runId]`）与 next 的成员：离开的角色 `Drop(xxxSeat, c, Staged)`，在 next 中的成员 `Hold(xxxSeat, c, member.Session, Staged)`。须与 `Changes.Find` 的读法一致（一个角色只属一个 run；run 空成员时删除）。魔塔另有 reservations／`ReleaseForSelectionAsync` 等路径，逐一确认它们最终都经 `Add`／`Put` 改成员，否则在对应汇聚点补写。
3. **决斗席（O5）**：找到 `PvpRoomDomainService.Changes` 中暂存房间变化的汇聚方法（`rooms[id] = (before, after)` 处），比较此前可见房间与 after 中各角色的座位（与 `Changes.FindSeated` 的判据相同：`Snapshot.SeatOf(c) is not null`），离开 → `Drop(DuelSeat|PracticeDuelSeat, c, Staged)`，在座 → `Hold(after.IsPractice ? 两位 : DuelSeat 并 Drop PracticeDuelSeat, c, seat.Session, Staged)`。房间删除（after 为空）清除全部原座位。确认不存在绕开 `Changes` 直接改 `seated`／`rooms` 的路径；若有，按 Immediate 在该处补写。
4. **对照集合**：`Compared` 加入这 7 种。
5. **测试夹具**：凡测试中手工构造上述 owner 与 `CharacterActivityReading`／读取器的，改为两者共用同一个 `CharacterActivityStore`（同一 `IDomainTransactionAccessor`、`ISelectedSessionDomainService`）；经 DI 组合的不用改。owner 构造新增的存储参数按「补构造参数」处理。
6. **新增测试**（`Category=Unit`，放在各 owner 既有测试旁或 `Activities/`）：每个 owner 至少一例「写入后存储可读、事务回滚后存储不可读、释放后不可读」；决斗练习房同时命中两位；`ReleaseCommitted` 立即生效。
7. 运行 Required checks；双读对照报出的每个不一致，先判断是写方漏写／写错（修正写方），还是测试夹具未共用存储（修夹具）；若是 owner 与读取器口径本身无法在存储中复现，停止并在 Result 的 Remaining 中报告，不要改准入表或表征用例。

记录：Result 中给出 7 种的写入点／释放点（文件:方法）与写入方式，供 spec-result 汇总；列出所有改动的既有测试及类别。

## Result

- Outcome: done
- Changed（生产 5 个文件；对照集合 `CharacterActivityReading.Compared` = `Dungeon | IllusionTowerSeat | BossTowerSeat | DuelSeat | PracticeDuelSeat`）：

| 种类 | O | 写入点 | 释放点 | 方式 |
|---|---|---|---|---|
| OrdinaryDungeon／IllusionTowerDungeon／BossTowerDungeon | O1 | `World/DungeonParticipationDomainService.cs:Changes.Set`（next 非空：Drop 另两种模式位、Hold 本模式位，holder 传 null 取当前选中；经 `TryClaim`） | 同一 `Changes.Set`（next 为空 → Drop 三位；经 `Release`）；`ReleaseCommitted`（仅当 `members[id] == expected` 实际移除时 Drop 三位） | Set：Staged；ReleaseCommitted：Immediate |
| IllusionTowerSeat | O2 | `World/IllusionTower/IllusionTowerDomainService.cs:Changes.Add`／`Changes.Put` → 私有 `Changes.Seat` | 同一 `Changes.Seat` | Staged |
| BossTowerSeat | O3 | `World/BossTower/BossTowerDomainService.cs:Changes.Add`／`Changes.Put` → 私有 `Changes.Seat` | 同一 `Changes.Seat` | Staged |
| DuelSeat／PracticeDuelSeat | O5 | `Pvp/PvpRoomDomainService.cs:Changes.Put` → 私有 `Changes.Seat`（练习房 Hold 两位，否则 Hold DuelSeat 并 Drop PracticeDuelSeat） | 同一 `Changes.Seat`（不再在座或房间删除 → Drop 两位） | Staged |

  - 两塔与决斗席的 `Seat`：对本次变化触及的角色（此前可见成员 ∪ 传入的 previous ∪ next）逐个按 owner 自己的 `Changes.Find`／`Changes.FindSeated` 重算：找到则以该成员（席位）记录的会话 Hold，找不到则 Drop。核对：两塔的 `runs`／`membership` 与决斗的 `rooms`／`seated` 只在各自 `Changes.CommitAsync` 中改，魔塔 reservations／`Observe`／`ReleaseForSelectionAsync` 不改成员或最终经 `Put`；无绕开汇聚点的路径。
  - 新增测试（均 `Category=Unit`）：`World/DungeonParticipationDomainServiceTests`（2 个方法 3 例：暂存可见、回滚不可见、换模式只留新位、`ReleaseCommitted` 立即且只删所名 owner；再入场交错 Theory 两种提交顺序）、`World/IllusionTowerDomainServiceTests.Activities.cs`、`World/BossTowerDomainServiceTests.Activities.cs`（事务内可见、回滚不可见、离开释放、魔塔留下的成员仍以自身会话持有）、`Pvp/PvpRoomActivityStoreTests.cs`（提交失败回滚不可见、事务内可见、离席与删房释放、练习房两位）。
  - 改动的既有测试（RQ-009 类别）：
    - 构造补参／共用存储：`Execution/GameplayWriteAssertionTests`（3 处补 `activityStore`，占位用独立存储）、`World/DungeonParticipationDomainServiceTests`（2 处）、`Pvp/PvpRoomFixture`（建 `Activities` 并传给房间）、`Characters/CharacterItemUseTests`（`ItemUse` 加可选 `activities`，无选中会话例改为占位与读取共用存储）、`Activities/CharacterActivityAdmissionByCharacterTests`（同上一例；会话替身补答 `FindByCharacter`）。
    - 以存储替代 owner 替身制造等价占用：`Activities/CharacterActivityReadingTests`、`CharacterActivityAdmissionByCharacterTests`（`Reading(...)` 把假读取器持有的种类写入读取用的存储）、`Events/LuckyCharacterEventTests`（替身占位改为真实占位 owner + 共用存储，`Support/TestActivities.Admission` 加可选 `activities`）、`Support/TowerPresenceProxy`（`Members` 入座时写存储）、`CharacterItemUseTests.TowerSeat.Store()`、`Protocol.Tests/.../AccountStrikerSkillInfoFlowTests`（`TowerOccupancy`／`CurrentRun` 变化时按替身回答写存储）、`DungeonOwnerRoutingWorld`（共用存储；两塔替身 Enter／ReleaseForSelection 写座位）。
    - 读取时同步的替身（见 Remaining）：`tests/Support/DerivedDungeonParticipation`（新增 `IActivityStoreMirror`）、`Protocol.Tests/.../PvpRoomStandIns.ScriptedPvpRooms`；`ProtocolAlgorithmFixture.PartyAdmission` 的读取改用提供的存储（或派生替身的），并把它挂到所有 `IActivityStoreMirror` 上。
    - 未改任何 `*AdmissionCharacterization*` 文件。
- Why：
  - 写入集中在 owner 暂存参与者的 Set／Put，与 owner 状态同事务提交、同事务回滚；按 Find 重算而非比较前后成员，使存储的事务内视图与 owner 读法逐字一致（一个角色只属一个 run／房间、空 run 删除、房间删除都由 Find 自然得出）。
  - O1 暂存与立即混用（TASK-01 快速评审第 2 条）：事务体内对已暂存角色调 `ReleaseCommitted` 会使 owner 的 Prepare 拒绝（`members != Before`），存储暂存随回滚丢弃；提交应用阶段的立即释放只删它所名的 owner，生产中唯一来源是再入场 `EntryCommit` 结束旧 run（名旧 owner），结果都是新占位在两边。这依赖登记顺序：提交按登记顺序进行，`TryClaim` 先登记占位参与者（存储参与者随其暂存写入紧接登记），之后才登记 `EntryCommit`，所以占位与存储总在 `EntryCommit` 之前提交，旧 owner 的立即释放成为空操作；Theory 验证了生产可出现的两种顺序（快速评审第 1 条修正了原先「不论先后」的过宽表述）。仅当同一事务既认领又在提交时以同一 owner 立即释放才会依赖顺序，生产无此路径。
- Checks（原始输出 `/private/tmp/claude-501/-Users-puxianguo-project-DNF-JP-86-Server/bd77a8c2-fd2b-4029-95f7-b19912636fc1/scratchpad/spec006/task02/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release`：0 警告 0 错误（`build.txt`）。
  - `Category=Unit`：Application 1618 通过 0 失败（含新增 7 例）；Protocol 1155 通过 0 失败（`*-unit-final.txt`）。
  - 带 PVF 的 `World|Pvp|Party|Dungeon|Tower|Admission`：Application 11 失败、Protocol 22 失败，全部在 `baseline-failures.txt`；对照不一致 0（`Application-pvf-final.txt`、`Protocol-pvf-final.txt`）。
  - 守护：`GameplayWriteEntryTableTests` 未分类 8 个（EntryService 2、PartyService 两利息接口各 3）、`GameplayStateCensusTests` 14 个、`ItemLifetimeSourceTests` `CeraShopRuleService.cs:123`，与基线相同（`guards-final.txt`）。
  - 补充：全量 Application／Protocol／Networking／Host／Persistence／Infrastructure（含 PVF，`full-*-1.txt`，在新增测试与 AccountStriker `CurrentRun` 修正之前的构建上）：失败除下两项外全在基线，对照不一致只有 `AccountStrikerSkillInfoFlowTests.Guild_volunteer_rental…`（替身 `CurrentRun` 未写存储，已修，该类 12 例复跑通过）；`ExplicitEffectCommandTests.A_real_pending_rollback_cleanup…`（已知时序不稳定）单独复跑通过。Networking 的 wire 测试（真实塔、决斗、副本 owner）无不一致。`check.py` 通过；`git diff --stat` 无整文件改写（全部 LF 不变）。
- Remaining：
  - 计划未预见的替身问题（与 TASK-01 Remaining 第 2 条同源）：大量测试以 owner 替身／派生替身给读取器回答，替身不写存储，对照必然报错。按「修夹具」处理：能在布置处写的在布置处写（上列「以存储替代」）；`DerivedDungeonParticipation` 与 `ScriptedPvpRooms` 的回答由其他替身或测试直接设的属性派生、没有可写的变化点，改为在 `Find`／`FindSeated` 时把回答同步写入挂上的存储。这两个替身上的对照因此对 Dungeon／决斗席没有检验力（检验力只在真实 owner 上），且切换（TASK-07）后读取不再调用它们，凡依赖它们表达占用的协议测试须在 TASK-07 改为布置时写存储。
  - 本单元写方均未触及离开失效的语义差异；全量运行中未见离开后 owner 仍持有而存储已失效的对照报错。

## Quick Review

### Independent Quick Review — 第 1 轮

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：TASK-02 合同 Revision 1、Result 第 1 次执行；所有权改动为 HEAD `276e81371` 之上的未提交改动（生产 5 个文件、测试 14 个已改文件 + 3 个新增文件）。
- 适用规范：reviewing-work 的 Task Unit 与 Code（Task 范围）；上游 spec.md RQ-002／RQ-003／RQ-009，plan.md「Approach and Shared Decisions」。
- 独立复核：
  - `dotnet test` Application `Category=Unit` 1618 通过 0 失败、Protocol `Category=Unit` 1155 通过 0 失败（Release，含构建）；新增 7 个写方用例逐一单独运行全部通过。
  - 带 PVF 的 `Application-pvf-final.txt`（11 失败）、`Protocol-pvf-final.txt`（22 失败）逐个比对 `verification/baseline-failures.txt`，全部在基线内；两份输出中无存储对照不一致的报错。
  - `git diff --stat -- '*AdmissionCharacterization*'` 为空；所有改动与新增文件改动前后均为 LF，无整文件改写（`--ignore-cr-at-eol` 统计与普通统计相同）。

#### 写入点核对

- O1（副本占位）：`Changes.Set` 是 `TryClaim`／`Release` 的唯一暂存入口，在此 Staged 写入（next 为空 → Drop 三位；否则 Drop 另两位后 Hold 本位，holder 传 null 取当前选中），与 owner 暂存同进同退；`ReleaseCommitted` 只在 `members[id] == expected` 实际移除时 Immediate Drop，条件与 owner 完全相同。`members` 另外只在 `Changes.CommitAsync` 中改，没有绕开的路径。
- O2／O3（两塔座位）：`runs`／`membership` 只在 `Changes.CommitAsync` 中改，所有改变成员的路径（进入、离开、`ReleaseForSelectionAsync`、各类 Mutate）都经过 `Changes.Add`／`Put`；`Observe` 与 reservations 不改成员。`Seat` 涉及的角色为「此前可见成员 ∪ previous ∪ next」，能覆盖本次 Put 可能改变 `Changes.Find` 回答的全部角色；按 `Find` 重算后，存储在事务内的视图与 owner 的读法一致（一个角色只属一个 run、空 run 删除）。
- O5（决斗席）：`rooms`／`seated` 只在 `Changes.CommitAsync` 中改，所有房间变化（含 Matchmaking 分部的两处）都经过 `Changes.Put`；`Seat` 的判据与 `FindSeated`（`SeatOf`／`Members` 同源于 `Seats` 中的 `Taken`）一致；练习房 Hold 两位，否则 Hold `DuelSeat` 并 Drop `PracticeDuelSeat`；删房时 Drop 两位。
- `Seat` 的副作用：只调用 `Changes` 自身的 `Find`／`FindSeated`，不会额外登记 owner 事务，也不改 owner 的 Prepare；新增的只有存储参与者，它的 Prepare 为空、`CommitCanFail = false`，不占唯一可失败提交的位置。只读事务原本就不能登记塔与决斗的 `Changes`，所以存储的「暂存须可写事务」没有带来新的限制。
- 对照集合 `Compared` = `Dungeon | IllusionTowerSeat | BossTowerSeat | DuelSeat | PracticeDuelSeat`，正好是本单元的 7 种。
- 测试改动都属于 RQ-009 许可的类别：补构造参数（`GameplayWriteAssertionTests`、`PvpRoomFixture`、`DungeonParticipationDomainServiceTests`）；owner 与读取共用存储（`CharacterItemUseTests`、`CharacterActivityAdmissionByCharacterTests` 无选中会话一例、`TestActivities`、`ProtocolAlgorithmFixture`）；替身在布置处按 owner 语义写存储（`CharacterActivityReadingTests`、`CharacterActivityAdmissionByCharacterTests.Reading`、`TowerPresenceProxy`、`TowerSeat.Store`、AccountStriker `Occupancy`／`CurrentRun`、`DungeonOwnerRoutingWorld` 两塔替身）；改用真实 owner（`LuckyCharacterEventTests`）。断言内容与调用次数断言均未改动。

#### 发现（均不阻塞）

1. 不阻塞：Result 对 O1「暂存 + 立即」交错的论证写得过宽。Result 说「不论它与占位、存储参与者的提交先后」结果都一致，这不成立：如果提交顺序是「存储 → EntryCommit → 占位」，存储先 Hold 新占位，`ReleaseCommitted(旧)` 看到 `members` 仍为旧 owner 并立即 Drop，占位随后写入新 owner，两边就会分叉。生产中不会出现这个顺序，原因有两点：一是提交按登记顺序进行（`DomainTransaction.order`）；二是在 `DungeonRunStore.Entry.cs` 中，`TryClaim` 会先登记占位参与者，然后才登记 `EntryCommit`。所以占位总在 `EntryCommit` 之前提交，旧 owner 的立即释放成为空操作。Theory 只覆盖了两种可能出现的顺序，结论成立。建议在 Result／spec-result 中把论证改为「依赖登记顺序：占位先于 EntryCommit 登记」，代码不需要改。
2. 不阻塞：偏离第 2 条（`DerivedDungeonParticipation`、`ScriptedPvpRooms` 在 `Find`／`FindSeated` 时把回答同步写入存储）在本单元可以接受。它只存在于测试替身中，不影响生产写入点；这两个替身也没有可以在布置处写入的变化点。代价是：凡经这两个替身回答的协议测试，Dungeon／决斗席的双读对照是同义反复，没有检验力。这 7 种的检验力来自真实 owner 的用例（Application 写方用例、PVF 用例、Networking wire 测试）。对后续切换单元（TASK-07）的影响：切换后读取不再调用这些替身，依赖它们表达占用的测试会因为存储为空而明确失败，这一点是好的。但如果某个 handler 在准入之前因为别的原因调用了替身的 `Find`／`FindSeated`，镜像写入会作为副作用替测试补上存储，从而掩盖漏写。建议控制器把「删除 `IActivityStoreMirror` 及 Find 时写入，改为布置处写存储」写进 TASK-07 的合同或计划，不要只依赖测试失败来暴露。
3. 不阻塞，仅备注：两塔与决斗在每次 Put 时都会为所有被触及的成员重新暂存一份不变的条目，例如 Load／Start／Kill 不改成员时也会这样做，存储参与者因此登记进几乎所有塔与决斗的动作事务。由于值相同、参与者无失败面，并且执行器是单队列、`EndSession` 不会与打开的事务交错，这不产生行为差异，不需要处理。
