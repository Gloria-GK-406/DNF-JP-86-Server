# TASK-03 — 普通 run（O4）写方与队伍成员派生

## Task Unit Contract

- Revision: 1
- Outcome and references: `OrdinaryRun` 由普通 run 的 owner（`DungeonRunStore`）写入活动存储，存储的回答在任何可询问时点与 `IDungeonRunQueryDomainService.Find(CharacterId)` 一致，加入双读对照集合。Spec RQ-002、RQ-003（普通 run 派生口径）；Plan T-003。
- Owned boundary: `Server/src/Dfo.Server.Application/World/DungeonRunStore*.cs`；若派生口径要求在队伍成员变化时由 run owner 得到通知，可在 Application 内新增或复用 run owner 对队伍变化的观察点（观察点由 run owner 实现并写存储，队伍服务只通知，不写存储）；`CharacterActivityReading.Compared`；测试夹具中为共用存储所做的调整与新增测试。不改准入表与准入表征用例。
- Required checks: 同 TASK-02 的 Required checks（Release 0 警告；两测试工程 Unit 全绿；带 PVF 的 `World|Pvp|Party|Dungeon|Tower|Admission|AntonRaid` 过滤无基线外失败；两项写入口守护不超出基线），另跑 Networking.Tests 中 `FullyQualifiedName~Dungeon|FullyQualifiedName~Party|FullyQualifiedName~Anton` 无基线外失败。
- Dependencies: TASK-02
- Result review: required — 普通 run 的回答由「run 绑定队伍的当前成员 ∩ 入场名单」派生，不随 run 自身释放变化；漏掉一条队伍变化路径会让存储与原回答分叉，而现有测试未必覆盖这些路径，需独立核对路径清单。

## Detailed Plan

现状（Spec baseline）：`DungeonRunStore.Find(c)` → `RunOf(c)`：`runsByParty[parties.KeyOf(c)]` 且 `aggregate.IsMember(c)`；`IsMember` = `Participants`（`parties.FindByKey(PartyKey)` 的当前成员中在入场名单 `entryRoster` 内者）含 c。注意它**不看** `Released`：个人离开副本但仍在队伍中的角色，原查询仍回答在 run 中（这是现状，必须保持）。`Publish`／`Remove` 是 run 目录的唯一增删点（`DungeonRunStore.cs`），在入场提交与结束时立即改动。

1. **先分析，再动手**（写进 Result 的「路径清单」）：
   - 列出使原回答变化的全部事件：run 发布、run 移除、队伍成员加入／离开／被踢、队伍解散或换键、队长变化（不影响）、`parties.KeyOf(c)` 的变化。对每条找到生产代码中的触发路径与它是否在事务内暂存（队伍服务的读取在可写事务中是否读暂存）。
   - 判断每条队伍变化路径上，原回答变化的时点与 run owner 能写存储的时点是否可以一致。
2. **实现**：
   - `Publish(aggregate)`：对当时 `Participants` 中的每个角色 `Hold(OrdinaryRun, c, null, Immediate)`；`Remove(aggregate)`：对此前写过的角色（以 run 记下的集合为准）`Drop(OrdinaryRun, c, Immediate)`（仅当该角色条目仍属本 run，即没有被另一个 run 覆盖——普通 run 一队一个，按 `runsByParty` 当前值判断）。
   - 队伍成员变化：若队伍服务已有供 run owner 使用的同步变化通知，就在 run owner 中实现它；若没有，选择最小机制（例如 run owner 实现一个 Application 内部的队伍成员变化观察接口，由队伍服务在成员变化生效的同一时点调用），由 run owner 计算受影响角色并写存储（写入方式与队伍状态的回滚语义一致）。观察接口不得让队伍服务依赖 run（`PartyBoundaryArchitectureTests` 等既有守护须通过）。
   - 若某条路径无法让存储与原回答在可询问时点一致，停止该路径的实现，在 Result 的 Remaining 中写明路径、差异与是否可被任何判定方观察到，交控制器处置；不得为了通过对照而绕开对照。
3. `Compared` 加入 `OrdinaryRun`；按 TASK-02 的方式处理测试夹具（共用存储、替身布置处写存储）。
4. 新增测试（`Category=Unit`）：发布后命中、移除后不命中；个人离开副本但仍在队伍中仍命中；离队后不命中；（若存在）重新入队后命中；队伍解散后不命中。

记录：Result 中给出写入点／释放点（文件:方法）、写入方式、路径清单与结论、改动的既有测试及类别。

## Result

- Outcome: done
- Changed（生产 6 个文件，其中新增 1 个；对照集合 `CharacterActivityReading.Compared` 加入 `OrdinaryRun`，现为 `Dungeon | IllusionTowerSeat | BossTowerSeat | OrdinaryRun | DuelSeat | PracticeDuelSeat`）：

| 种类 | O | 写入点 | 释放点 | 方式 |
|---|---|---|---|---|
| OrdinaryRun | O4 | `World/DungeonRunStore.cs:Publish`（对发布时 `aggregate.Participants` 逐个 Hold，holder 传 null 取当前选中）；`World/DungeonRunStore.cs:Moved`（换队角色按 `RunOf` 重算，找到即 Hold） | `World/DungeonRunStore.cs:Remove`（仅当目录 `runsByParty[PartyKey]` 仍是本 run 时，对移除前的 `Participants` 逐个 Drop）；同一 `Moved`（换队后 `RunOf` 为空即 Drop） | 全部 Immediate |

  - 观察点：新增 `Parties/PartyMembershipObservation.cs`（Application 内部接口 `IPartyMembershipObserver.Moved(角色列表)`、`IPartyMembershipSource.Observe(observer)`）。`PartyService` 显式实现 `IPartyMembershipSource`，只负责通知：成员映射的增删集中到私有 `Join`／`Part`（`CreateOrUpdateSettings` 建队、`AcceptInvite`、`AcceptJoinLocked`、`RemoveMember`、`LeaveLocked`），`Replace` 只记录队伍实际变化的人（同队留任者不记录）。六个改变成员的入口（`CreateOrUpdateSettings`、`AcceptInvite`、`RemoveMember`、`LeaveParty`、`CleanupCharacter`、`Replace`）都以 `using var told = new MovesTold(this)` 结尾，在队伍锁释放后、调用返回前通知观察者。`PartiesRegistration` 把 `IPartyMembershipSource` 映射到 `PartyService`。`DungeonRunStore` 的主构造改为显式构造（字段名不变），新增 `IPartyMembershipSource`、`CharacterActivityStore` 两个参数，并在构造时 `Observe(this)`；`Moved` 在 run 锁内重算并写存储，属于 W 成员（有写断言）。
  - 新增测试（均为 `Category=Unit`）：`World/DungeonRunDomainServiceTests.Activities.cs` 共 5 例，每一步都同时断言 `Find` 与 `store.ReadCharacter` 一致。覆盖：发布后命中、`EndRunAsync`／solo `EndAsync` 后不命中；事务回滚时不命中，提交后命中，同队下一次入场替换时仍然命中；离队后不命中，`EndAsync` 释放后仍不命中，重新入队后命中（已释放但仍在队，所以命中）；队长离队后留下的人仍命中，最后一人离队、队伍解散后不命中；solo run 的角色加入实队后不命中，离开后重新命中；租约换队时，换到别的小队后不命中，换回后命中，清空后不命中。
  - 改动的既有测试（RQ-009 类别）：
    - 写入口登记：`Execution/GameplayWriteEntryTableTests` 加两行：`DungeonRunStore.Moved(...) = W`；`PartyService.…IPartyMembershipSource.Observe(...) = Exempt(StartupRow, …)`，理由是容器构建单例时挂接，早于任何队伍变化。
    - 以存储替代替身制造等价占用：`Activities/CharacterActivityReadingTests` 中 `BossTowerEntry` 一例的 `Reading(Current)` 改为 `Reading(Current, run)`，即把假读取器持有的 `OrdinaryRun` 写入存储。
    - 构造补参与共用存储：`tests/Support/DungeonRunTestComposition.Build` 新增 `activities`、可选的 `membership` 参数，并登记 `ActivitiesOf(runs)`；`TestParties.Runs` 新增可选的 `activities`、`membership`，缺省时给 run 一个自己的存储；`TestRequired.AddAbsentDungeonRunDependencies` 补注册 `IPartyMembershipSource`（真实 `PartyService` 时用它本身，替身时用 `NoPartyMoves`）和 `CharacterActivityStore`；`ProtocolAlgorithmFixture.PartyAdmission` 选存储的顺序改为：显式提供的存储 > 手工 run 的存储 > 派生占位的存储 > 新建。
    - 以下站点在 DI 中用手工 run 替换生产 run，现改为传入容器里的存储：`IllusionTowerDomainServiceTests`、`LostLandCompletionTests`、`LostLandConsumableTests`、`LostLandFeverTests`、`DungeonRevivalTests`、`DungeonSecretShopTests`。
    - 以下夹具用 Protocol 的 `PartyClientProjectionService` 包装真实 `PartyService`，现改为把内层传作 `membership`，并与读取共用存储：`SessionDepartureHarness`、`DungeonOwnerRoutingWorld`（`Activities` 改为先于 `Runs` 创建）、`PartyCommandHandlerTests` 两例、`PartyCommandHandlerTests.RunningParty`。
    - 未改任何 `*AdmissionCharacterization*` 文件；准入表未改。
- 路径清单与结论（第 1 步分析）：
  - 推导：`Find(c)` = `runsByParty[KeyOf(c)]` 存在，且 `IsMember(c)`。`IsMember` = `FindByKey(PartyKey).Members ∩ entryRoster` 含 c。当 PartyKey == KeyOf(c) 时：实队的成员必含 c；虚队 `Virtual(c)` 只在 c 不在任何实队时成立，成员为 [c]。所以 **`Find(c)` ⇔ 目录中 `KeyOf(c)` 绑定的 run 存在，且 c 在其入场名单中**。回答只随两件事变化：run 目录的增删，以及 c 自己的 `KeyOf`。`Released` 与队长不参与判断。
  - 队伍状态没有事务暂存：`PartyService` 在 `sync` 锁内直接改字典，不登记参与者，可写事务中读到的也是已生效状态；run 目录也只在锁内直接改（无事务时立即改，有事务时在 `EntryCommit` 的提交应用中改）。两边都是立即生效，所以 OrdinaryRun 一律用 Immediate 写，不暂存，事务内读取也不会被暂存遮盖。

| 事件 | 生产触发路径 | 回答是否变化 | 存储写点 | 一致性 |
|---|---|---|---|---|
| run 发布 | `EntryService.PreparePartyEntry`（无事务：锁内 `Publish`；有事务：`EntryCommit.CommitAsync` 中 `Publish`） | 当时的参与者由无变有 | `Publish` Hold | 同锁同时点；事务未提交时两边都不命中，回滚后两边都不命中 |
| run 移除 | `EndRun`→`Remove`：`DepartureService.EndAsync／EndRunAsync／End`（经 `Depart`）、`EntryCommit` 及无事务入场替换旧 run、`TryAbortEntry`、`TimerService.TryEndClearReturn`／全灭结束 | 目录仍指向本 run 时，移除前的参与者由有变无 | `Remove` Drop | 同锁同时点；已被替换的 run 不回答任何人，不写 |
| 个人离开副本（`Release`） | `Depart` 对已离队者 Release、`EndRun` | 不变（`Find` 不看 `Released`） | 不写 | 一致（新增用例覆盖「释放后重新入队仍命中」） |
| 入队／建队 | `AcceptInvite`（受邀者；建队时含邀请者）、`AcceptJoinLocked`（申请者）、`CreateOrUpdateSettings` 建队（创建者），来源为协议 `GameRequestPeer`／`AcceptPeer`／`SetPartyInfo` 命令，经 `PartyClientProjectionService` | 换队者的 `KeyOf` 变化：虚队 run 不再可见；新队的 run 若含其入场记录则可见 | `Moved` 重算 | 队伍锁释放后、调用返回前，在 run 锁内重算 |
| 离队／被踢／解散 | `LeaveParty`（协议离队、`DungeonExitDomainService`、`AntonRaidDomainService`）、`RemoveMember`（协议踢人、`DungeonExitDomainService`）、`CleanupCharacter`（`PartyDepartureParticipant`）；最后一人离开即解散 | 离开者变为 `Virtual(c)`；留下的人 `KeyOf` 不变，回答也不变 | `Moved` 重算（只涉及离开者） | 同上 |
| 租约换队 | `AntonRaidDomainService.Preparation` → `Replace` | 换出、换入或在小队间调动的人 `KeyOf` 变化；同队留任者不变 | `Moved` 重算（只涉及实际换队的人） | 同上 |
| 队长变化 | `TransferLeadership`、`PromoteBeforeDeparture`、租约换队长 | 不变 | 不写 | 一致 |
| 租约 `Rent`／`Return` | 攻坚 | 不变（不改成员映射） | 不写 | 一致 |

  - 结论：所有队伍变化路径都能让存储与原回答在可询问的时点保持一致，没有需要停下的路径。时序上有一个窗口：队伍锁释放后到 `Moved` 写入前。改成员的入口都带执行器写断言，`Moved` 在同一个作业、同一个调用里完成，判定方也在执行器上询问，所以这个窗口对判定方不可观察。若两次队伍调用交错，哪一方清空 `moved` 就由哪一方通知，`Moved` 在 run 锁内按当时的状态重算，最终结果收敛。
  - holder：写入时由存储取该角色当前选中的会话。`Moved` 在换队时会按新的当前会话重写 holder，这是 owner 回答真正变化的时点。
- Why：
  - 只写回答真正改变的人：发布时是参与者，移除时是移除前仍经目录找到本 run 的参与者，换队时是 `KeyOf` 变化的人。重算直接用 owner 自己的 `RunOf`，条件与原查询一字不差，不需要另记「写过的集合」。
  - 观察方向是队伍服务只依赖观察接口，run owner 订阅。如果反过来让 `PartyService` 构造注入观察者，就会形成 `DungeonRunStore → IPartyService → PartyService → 观察者 → DungeonRunStore` 的循环；而且 `PartyService` 是 public，其构造函数不能接收 internal 类型。订阅放在 `DungeonRunStore` 构造中，是因为 run 只能经它创建，订阅之前不存在任何 run，也就不需要任何条目。
  - 通知放在队伍锁外，是因为既有的锁顺序是 run 锁 → 队伍锁（`RunOf` 在 run 锁内调用 `KeyOf`）；如果在队伍锁内回调去取 run 锁，会反转锁顺序。
  - `PartyBoundaryArchitectureTests` 通过：`PartyService` 新增的字段不含会话或连接类型，公开契约也未变。
- Checks（原始输出 `/private/tmp/claude-501/-Users-puxianguo-project-DNF-JP-86-Server/bd77a8c2-fd2b-4029-95f7-b19912636fc1/scratchpad/spec006/task03/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告 0 错误（`build.txt`）。
  - `Category=Unit`：Application 1623 通过 0 失败（含新增 5 例），Protocol 1155 通过 0 失败（`*-unit-final.txt`）。
  - 带 PVF 的 `World|Pvp|Party|Dungeon|Tower|Admission|AntonRaid`：Application 11 失败、Protocol 22 失败，全部在 `baseline-failures.txt` 中，对照不一致为 0（`*-pvf-final.txt`）。
  - Networking 的 `Dungeon|Party|Anton`（带 PVF）：9 失败，全部在基线中，对照不一致为 0（`Networking-filtered-final.txt`）。
  - 守护：`GameplayWriteEntryTableTests` 未分类 8 个（EntryService 2 个，PartyService 两个利息接口各 3 个）；`GameplayStateCensusTests` 未登记 14 个；`ItemLifetimeSourceTests` 为 `CeraShopRuleService.cs:123`。三项与基线相同，`PartyBoundary` 通过（`guards-final.txt`）。
  - 补充：在最终构建上全量运行 Application／Protocol／Host／Networking（带 PVF），失败分别为 25／27／3／16，全部在基线中，对照不一致为 0（`full-*.txt`）。中途有一次构建打断了后台全量运行，已停止并在最终构建上重跑。`Tool/ProjectReferences/check.py` 通过（`check.txt`）。`git ls-files --eol` 显示所有改动文件都是 LF，没有整文件改写。
  - 过程中对照报出的不一致，以及其他基线外失败，均已归因并修正夹具：`CharacterActivityReadingTests` 一例未把假读取器的 `OrdinaryRun` 写入存储；`IllusionTowerDomainServiceTests` 的 DI 手工 run 用了自己的存储；`PartyCommandHandlerTests` 三例的手工 run 存储与 `PartyAdmission` 的存储不是同一个（这三例本就在基线失败中，失败原因被提前改变）；`DungeonPickupTransactionTests` 按类型组合时缺少 `IPartyMembershipSource`。生产写方未发现需要修正之处。
- Remaining：
  - 交控制器处置（不属本单元的写方缺陷，但会影响 spec-result 的「行为变更」）：会话代次与 run 的关系。场景是同一角色由后继会话接替：顶替时旧会话已不是当前选中，`DungeonRunDepartureParticipant`／`PartyDepartureParticipant` 的 Capture 返回 null，于是角色留在队伍和 run 中，`Find` 仍然回答在 run；而离开尾步 `EndSession(旧会话)` 会删除 holder 为旧会话的 OrdinaryRun 条目。存储随后不再回答，直到 owner 的下一次变化（换队、run 移除或新 run 发布）。这正是 RQ-004 的离开失效，判定方可以观察到：后继会话的准入不再因 OrdinaryRun 被拒。双读对照若遇到这个场景会抛错；本次全量运行没有用例触及。TASK-02 的 O1 也有同样情形。建议写入 spec-result 的行为变更，或由控制器决定是否需要 owner 在选中会话变化时重写 holder。
  - 计划之外的结构改动：为了订阅，`DungeonRunStore` 由主构造改为显式构造；观察点需要改 `PartyService`（只通知）和 `PartiesRegistration`，都在 Owned boundary「队伍服务只通知」的许可范围内。另外，`PartyService` 实现了 Application 内部接口，属于显式接口成员，写入口表新增了一条 Exempt 行。
  - 以投影包装或 `PartyMutationProbe` 为队伍服务、但不发布 run 的 `TestParties.Runs(...)` 没有改（例如 `BossTowerProjectionConcurrencyTests:619`），这些 run 服务里没有 run，不需要观察。`MonsterDeathTransactionTests`、`LuckyStarRentalTests` 用 `AddDungeonRunsAs(TestParties.Runs())`，存储与容器不共用，本次运行未触发对照，留给 TASK-07 切换时统一检查。

## Quick Review

### Independent Quick Review R1

- 评审对象：TASK-03 执行第 1 轮 Result；合同 Revision 1，无修订。基线 `d73d693df`，评审范围是其上的未提交改动（生产 5 个修改文件，新增 `Parties/PartyMembershipObservation.cs`；测试 16 个修改文件，新增 `World/DungeonRunDomainServiceTests.Activities.cs`）。
- 依据：reviewing-work 的 Task Unit 与 Code 准则；Spec RQ-002、RQ-003、RQ-009；Plan T-003；AGENTS.md。

```yaml
kind: rks-review
verdict: approved
```

#### 核对与证据

- **派生口径与路径一致性**：`RunOf(c)` 的条件是 `runsByParty[KeyOf(c)]` 存在且 `IsMember(c)`，`IsMember` 由 `FindByKey(PartyKey).Members ∩ entryRoster` 得出。`FindByKey(Virtual(c))` 只在 c 不属于任何实队时返回 `[c]`；实队的成员都映射到同一个 `KeyOf`。因此回答只在 run 目录增删和 c 自己的 `KeyOf` 变化时改变，Result 的推导成立。逐条核对如下：
  - `Publish`：对 `Participants` 逐个 Hold，与发布后的 `RunOf` 相同。
  - `Remove`：只在 `runsByParty` 仍指向本 run 时 Drop。
  - 替换：无事务时先 `EndRun(replaced)` 再 `Publish`；有事务时由 `EntryCommit.CommitAsync` 在同一把锁内完成。两种情况都是先 Drop 后 Hold，同队重复的人结果仍为命中。
  - 成员映射只有 `Join`、`Part` 两个写口，以及 `Replace` 内的两处增删；`grep membership.` 已确认没有遗漏。`AcceptJoinLocked` 由 `AcceptInvite` 调用，`LeaveLocked` 由 `LeaveParty` 和 `CleanupCharacter` 调用，六个公开入口都带 `MovesTold`。
  - `Rent` 和 `Return` 不改成员映射；`Return` 要求所有小队为空。
  - `Replace` 只把小队真正变化的人记入 `moved`，同小队留任者不记入，与 `KeyOf` 是否变化相符。
  - `Moved` 直接用 owner 自己的 `RunOf` 重算，所以即使 key 被复用、小队清空后又补人，也能自动保持一致。
- **攻坚断线**：这是我额外核对的风险路径。离开槽位顺序是 RaidLease → Party → DungeonRun。`AntonRaidDomainService.Disconnected` 先设置 `RejoinUntil`，再由 `ReplaceSquads` 把成员移出租约小队，触发 `Moved` → Drop；`CleanupCharacter` 跳过租约队，并不留下缺口。重返时 `Rejoin` 会再次 `ReplaceSquads`，`Moved` 按新会话 Hold。这条路径上存储与原回答一致。
- **观察机制与依赖方向**：`IPartyMembershipObserver` 和 `IPartyMembershipSource` 都是 Application internal 接口。`PartyService` 只维护 `moved` 和 `observers`，不引用 run 或活动存储；`DungeonRunStore` 在构造时订阅，并自己写存储。依赖方向正确，也没有形成循环。通知放在队伍锁外，保持既有的「run 锁 → 队伍锁」顺序。
- **通知时点**：队伍改动入口都带执行器写断言，`Moved` 在同一作业、同一调用返回前完成，判定方也在执行器上询问，所以这个窗口对判定方不可观察。调用方没有在 run 锁内调用队伍改动入口：`DungeonExitDomainService` 和 `AntonRaidDomainService` 都是独立服务，`PartyDepartureParticipant` 位于 Party 槽。
- **写入口表与普查**：`DungeonRunStore.Moved = W`，内部有写断言。`IPartyMembershipSource.Observe` 登记为 Exempt(StartupRow)，理由成立：只在单例构建时调用，早于任何 run。我复跑了守护测试：`GameplayWriteEntryTableTests` 未分类 8 项（EntryService 2 项，两个利息接口各 3 项），`GameplayStateCensusTests` 未登记 14 项，名单中都没有本单元新增的成员或类型，与基线相同。`PartyBoundary` 通过。
- **测试改动范围**：都属于 RQ-009 许可的类别，包括构造补参、共用存储、两行写入口登记，以及 `CharacterActivityReadingTests` 一例「用存储代替替身制造等价占用」（断言不变）。`git diff --stat -- '*AdmissionCharacterization*'` 为空，准入表也没有改。新增 5 例都标记了 `Category=Unit`。
- **换行符**：`git ls-files --eol` 显示 21 个改动文件都是 `w/lf`，两个新文件是 ASCII/LF，numstat 中没有整文件改写。
- **复跑**：Release 构建后运行 `DungeonRunDomainServiceTests|PartyBoundary|GameplayWriteEntryTable|GameplayStateCensus|CharacterActivityReadingTests|PartyService`，共 205 例，203 例通过。失败的 2 例是上述两项守护，失败内容与基线相同。

#### 发现

1. **非阻塞：Remaining 对「同角色后继会话」的触发条件判断有误，需要控制器据实改写处置。** 生产中有三个离开入口，开始离开时都要求会话仍是精确的当前选中：
   - 断线：`OnlineUserConnectionObserver.DepartSelectedAsync` 在 `StandingOf(selected) is null` 时直接跳过，不执行 `EndSession`。
   - 返回选角：`GameReturnToSelectionCommand.CompleteAsync` 先检查 `StandingOf(held)`。
   - 选角进入：`SessionEntryCoordinator.SelectAsync` 用 `sessions.Find(account)` 找到前任，先完成 `DepartPreviousAsync`，再 `ReleaseExact`，最后才在新单元中 `Select(made)`；`OnlineStateRegistry.Select` 拒绝其他账号持有同一角色。

   `SessionDepartureCoordinator.CaptureAsync` 在任何步骤运行之前采样所有参与者，执行器又串行执行，所以 Capture 时旧会话一定仍是当前选中。结论是：生产中不存在「后继会话已成为当前选中、陈旧会话的离开跳过退队退 run，但尾步仍然 EndSession」的路径。这个场景只能在测试夹具中直接驱动离开时出现。

   同样的分叉在生产中确实可达，但触发条件是**离开步骤失败**：例如 Party 槽的 `CleanupCharacter` 抛错，或 RaidLease 槽的 `Replace` 失败。此时角色仍在队伍和 run 中，而 `End` 会照常执行 `EndSession`；协调器注释明确说明这是有意设计（RQ-004 离开失效）。结果是存储不再回答，`Find` 仍然回答；双读对照会在该角色下一次被对照读取时抛错，直到 owner 下一次变化。这一条属于 Spec 层的行为变更，不是本单元写方的缺陷，建议控制器按这个触发条件写入 spec-result，或另行裁定。
2. **非阻塞：观察者抛错会丢失移动。** `TellMoved` 先清空 `moved` 再回调观察者；如果 `Moved` 抛错（目前只有写断言可能失败），队伍改动已经生效，而存储未同步，异常会从队伍调用中抛出。正常路径不可达，记为残余风险，不需要本单元处理。

#### 结论

在本单元范围内，没有发现阻塞缺陷。`OrdinaryRun` 的写入与清除在发布、移除、替换、入队、建队、离队、踢出、解散、租约换队和攻坚断线／重返等路径上，都与 `Find(CharacterId)` 一致。观察机制只让队伍服务通知、由 run owner 写存储，依赖方向和守护都符合要求。approved 只覆盖本次局部检查，不代表整体完成。
