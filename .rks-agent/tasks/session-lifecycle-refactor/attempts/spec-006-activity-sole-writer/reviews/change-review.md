# spec-006 完整结果评审（代码）

```yaml
kind: rks-review
verdict: approved
```

## 对象与依据

- 目标：`git diff e0b8019bf abe7128e2 -- Server Document`（规划提交 `2bdf71c9d` 之后 7 个任务提交，HEAD `abe7128e2`，工作区干净）。生产与文档改动 48 个文件，测试改动 63 个文件。
- 依据：`TaskContract.md`（rev 1）、`spec.md`（RQ-001～RQ-012、AC-001～AC-011）、`plan.md`、`tasks/TASK-01～07.md`（Result 与 Quick Review 只作证据指引）、`verification/baseline.md` 与 `baseline-failures.txt`，父契约 SC-6、SC-9；项目规则 `AGENTS.md`、`Document/ArchitectureReview.md`、`Document/GameplayExecution.md`、`Document/EventsAndNotifications.md`。
- 适用准则：reviewing-work 的 Code 准则（完整变更范围）。评审者没有参与本 Spec 的规划与实现。
- 本评审不代替完成验证（AC-010 的 `completion-evidence.md`）和 spec-result（AC-002、AC-007、AC-011）。这两份文件目前还不存在，属于后续步骤。

## 独立复核

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental`：0 警告，0 错误。
- 带 PVF 全量运行（北京时间 01:00～01:10，HEAD `abe7128e2`）：
  - Application 26 失败、Protocol 27 失败、Host 3 失败，都在 `baseline-failures.txt` 中，或者属于下面说明的时间窗口失败。
  - Application 中基线外只有 `MirrorDungeonEntryTests…(boundary: "quota")` 一例。原因是 00:00～06:00 的每日重置窗口，与 TASK-06 在基线代码上复现的症状相同。
  - Networking 17 失败，基线外只有 `CeraShopRecipientWireTests.The_native_gift_query…` 一例。失败形态是在 fence 窗口内多收到一个 NOTI 21，属于全量负载下的时序抖动；单独复跑 5 次都通过。
  - 全部输出中都没有出现对照报错文本 `Activity store disagrees`。
- `python3 -B Tool/ProjectReferences/check.py` 通过。
- `git diff e0b8019bf abe7128e2 -- '*AdmissionCharacterization*'` 为空，表征用例和它们的共享夹具都没有改动。
- 提交顺序：`git merge-base --is-ancestor b9abd4523 f7a8a6b6d` 成立。在 `b9abd4523` 上，`Compared` 覆盖全部 16 种，并有 `Every_kind_is_compared_with_the_activity_store` 断言 `Compared == All`。TASK-05 scratchpad 中有全部 9 个测试工程的全量输出（`full-*.txt`、`full-status.txt`），对照报错计数为 0。

## 按评审重点的结论

1. **唯一回答者**：成立。
   - `CharacterActivityReading` 只依赖 `ISelectedSessionDomainService` 和 `CharacterActivityStore`。`Read` 和 `Conflict` 保留了「当前选中」限定。`ConflictOfCharacter` 遇到含按会话键种类的行会抛错。
   - `CharacterActivityQuery`、`CharacterActivityAdmission`、`PartyAdmissionDomainService` 都只经过 reading。
   - `CharacterActivityReaders.cs`、`Complete`、`RowFor`、对照钩子、读取器注册都已删除，`git grep` 无残留。按会话的窄入口全部删除；按角色入口留在 Application internal。
   - 守护 (a) 通过反射约束构造参数和字段，覆盖 35 个 owner 类型，带违规反例和防空扫。
2. **唯一写方**：16 种的写入点和释放点逐一对照基线读取器的口径核对过，都在 owner 内部的汇聚点（交易、街决斗邀请、对局、摆摊、专家商店、攻坚都是私有 `Track`；塔和决斗是 `Changes.Seat`；占位是 `Changes.Set` 加 `ReleaseCommitted`；run 是 `Publish`、`Remove`、`Moved`）。
   - 重算条件与 owner 自己的查询逐字一致：`Find`、`IsInTower`→`Lookup`、`FindSeated`、`HasOpenStore`、`Of(session)`、`RunOf`。
   - 写入方式与回滚语义一致：会随事务回滚的占位、两塔、决斗房用 Staged；直接改动或在提交应用中改动的用 Immediate。
   - 增删点普查（`members`、`runs`／`membership`、`rooms`／`seated`、`runsByParty`、`active`×3、`stalls`、`open`、`memberships`／`Members`）没有发现绕开汇聚点的路径。
   - 守护 (b) 的期望表与上述写入点一致。已知缺口是 partial 文件里以变量传入写入方式的写法扫不到，这一点已写进注释。
3. **代次与离开**：`EndSession` 是 `End` 的第一个独立 `Run`，即使前面的步骤或尾步其他部分失败也会执行；它只比较已生效状态中的 holder。
   - 正常离开路径上，各 owner 自己的离开步骤会先释放占用。摆摊在离开后不在世，两边都不回答。攻坚断线经过 `ReplaceSquads`→`Moved`→Drop，重回时以新会话 Hold。
   - 因此行为差异只会在离开步骤失败时出现。这一点与 TASK-03 和 TASK-05 的分析一致（另见发现 2）。
4. **行为保持**：表征文件零改动。抽查的测试改动都属于 RQ-009 许可的类别：补构造参数、共用存储、替身改为在布置时写存储、读取器测试改为对存储与读取做等价断言。另有一项「提交挪到执行器上」（TASK-05 发现 1），需要在 spec-result 中单独列一条。
   - TASK-02 的镜像替身（查询时写存储）已在 TASK-06 删除，切换后没有发现以错误理由通过的用例。
   - `PvpRoomInviteTests` 等 4 例在基线中就因夹具的 `MissingMethodException` 失败，改动后的布置没有运行证据（TASK-06 F2）。
5. **双读对照**：对照提交早于删除提交，覆盖 16 种，在全部 9 个工程上运行，记录完整。
6. **架构**：存储是 Application `internal sealed` 单例，写成员也是 internal，Protocol 和 Host 无法写入。写入口表登记了 5 个 W 和 2 个 R，普查失败身份没有超出基线。
   - 队伍成员观察由 `PartyService` 只负责通知，run owner 订阅并自己写存储，依赖方向正确。它没有沿用 `IEnumerable<ITownAreaChangeObserver>` 构造注入的既有写法，原因是会形成依赖环，而且公开类不能接收 internal 类型，这个理由成立。见发现 4。
7. **平行索引论证**（TASK-07）：每一项都列出了切换后仍在生产中使用它的领域流程，包括路由、提交冲突检查、目录唯一性、离开参与者、协议分派。「全部保留，不删除」站得住。`IsSeated` 从来不是读取器口径，判断也正确。

## 发现

1. **（不阻塞，注释与行为不符，建议封存前修正）** `Server/src/Dfo.Server.Application/Activities/CharacterActivityReading.cs:53` 的 remarks 仍写着「a character whose session is gone while its occupancy stays is still refused」。
   - 本 Spec 的 `EndSession` 恰好改变了这一点：holder 为已离开会话的条目会被删除，后继会话不再因此被拒。`SessionDepartureCoordinator.End` 的注释也明确写着「a later session of the character must not be refused for it」。
   - 这句话只对无 holder 的条目仍然成立。`DungeonAdmissionDomainService.cs:270` 同样以这种情形作为理由。
   - 后果：生产注释与 SC-8 列出的行为变更正好相反，会误导以后维护准入的人。
   - 修法：改为「无持有会话的占用仍被拒；持有会话离开后，其条目已由离开尾步清除」或等价表述。只改注释。

2. **（不阻塞，需写入 spec-result 行为变更一节）** 离开步骤失败后，按角色键的塔座位和决斗席条目会被 owner 的下一次写入重新写回，而且 holder 仍是已离开的会话。
   - 位置：`IllusionTowerDomainService`／`BossTowerDomainService` 的 `Changes.Seat`，`PvpRoomDomainService.Changes.Seat`。每次 `Put` 都会对被触及的全部成员按 `Find`／`FindSeated` 重算，并用成员记录的会话 Hold。
   - 因此，若塔或决斗离开步骤失败、owner 仍保留该成员，在同一 run 或房间下一次 `Put` 之后，存储会重新回答占用，结果回到基线口径。重新写回的条目要等 owner 自己 Drop 才会消失，`EndSession` 不会再处理它。
   - 交易、邀请、对局、攻坚（TASK-04 的「只在新变为占用时 Hold」）、专家商店、摆摊没有这个效应。占位和 run 的 holder 取当前选中会话，也不会写回已离开的会话。
   - 这不违反 RQ-002 或 RQ-004（写回后与 owner 一致），但 TaskContract 要求「只在离开步骤失败时可见的差异须逐项列出，不得扩大到其他情形」。
   - 修法：spec-result 按种类写明差异的持续范围。塔座位和决斗席写为「持续到该 run／房间下一次变化」；O1、OrdinaryRun、`ExpertStoreOfCharacter` 写为「持续到 owner 释放」。如果希望各种类一致，也可以在 `Seat` 中只对回答发生变化的角色写入，但这不是必需的。

3. **（不阻塞，时序差异，需写入 spec-result）** 基线读取器在可写事务内读 owner 时，会让占位、两塔、决斗房登记空参与者（基线 `CharacterActivityReading` 的 remarks 明确提到这一点）。现在准入读存储不再登记它们。
   - 可观察影响：参与者的登记顺序不同；准入读取不再顺带触发 `PvpRoomDomainService.Changes.CommitAsync` 对过期决斗邀请的清理。邀请过期在接受时惰性判断（`PvpRoomDomainService.cs:391`），所以判定方看不到差异。
   - 修法：在 spec-result 的「时序差异」中记一条。

4. **（不阻塞，交给阶段 7）** 活动存储在形态上是 owner 事实的同步副本。各 owner 索引全部保留，存储由 owner 在变化点同步。`ArchitectureReview.md` 在一般情况下把「镜像集合／需同步的副本」判为阻断。
   - 这里是根契约 D11 与 SC-6 批准的设计，有唯一写方守护和双读对照证据，本评审不据此阻断。
   - 新增的队伍成员观察接口（构造时订阅）也是一种新机制。
   - 修法：阶段 7 在 `Architecture.md`／`GameplayExecution.md` 中把它们写成具名的架构机制，说明理由、守护和反例。否则 PR 阶段的架构漂移审核很可能把它们判为第二真源或新机制例外。

5. **（不阻塞，测试残留）** `Server/tests/Dfo.Server.Protocol.Tests/Game/PvpRoom/PvpRoomStandIns.cs` 和 `Server/tests/Support/DerivedDungeonParticipation.cs` 在 TASK-02 中加入的 `Dfo.Server.Abstractions.Activities`、`Dfo.Server.Application.Activities` using，在 TASK-06 删除镜像后已经不再使用。可以顺手删掉。

## 残余风险与交接

- 对照报错是按输出文本搜索的，被吞掉并转成预期结果的异常无法发现（TASK-05 评审发现 2）。没有证据表明发生过。
- `MirrorDungeonEntryTests…quota` 需要在北京时间 06:00 之后复跑一次，或在 `completion-evidence.md` 中注明时间窗口。`CeraShopRecipientWireTests` 全量运行中出现过一次时序失败，单独复跑通过。建议在完成验证时再观察一次。
- spec-result 待写的内容：
  - 写入点／释放点表（各 TASK 的表加上未入存储的 O6、O13～O17）。
  - 平行索引论证表（TASK-07）。
  - 双读对照记录（TASK-05）。
  - 行为变更：发现 1 改正后的表述，加上发现 2。
  - 时序差异：发现 3，加上 OrdinaryRun 队伍锁释放后的窗口。
  - 测试改动记录，含「提交挪到执行器」和 `PartyCommandHandlerTests` 基线失败例的失败原因变化。
  - 按角色入口接受条件的变化（按 RQ-005，ExpertJobCraft／ExpertStoreOpening 等行现在可以按角色询问，没有生产调用方）。

## 控制器处置（封存前）

- 发现 1：已修正。`CharacterActivityReading.ConflictOfCharacter` 注释改为「条目随持有会话结束；该会话离开后只有无持有会话的条目仍拒绝该角色」；`DungeonAdmissionDomainService.AlreadyInDungeon` 注释删去「会话已不在而占用仍在」的理由。只改注释。
- 发现 5：已修正。删除 `PvpRoomStandIns.cs`、`DerivedDungeonParticipation.cs` 中不再使用的两条 `using`。Release `--no-incremental` 构建 0 警告 0 错误。
- 发现 2、3：写入 spec-result「行为差异」与「时序差异」。
- 发现 4：写入 spec-result「交给根控制器的事项」（阶段 7）。
- 两处修正都不改变行为，不需要复审；新鲜验证在修正后的提交上进行。
