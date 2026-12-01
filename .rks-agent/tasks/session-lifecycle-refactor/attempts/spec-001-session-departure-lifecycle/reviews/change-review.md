```yaml
kind: rks-review
verdict: approved
target: 5b9820af8..befe9392a
scope: 子 Spec spec-001 完整变更评审（Server、Document、protocol 全部增量，8 个提交：7dfe85716、08f4bc65e、3858b51dc、49afb1f34、b06469430、a3d3bed0e、9d5a67317、4e9ce7f5f）；工作区干净，无未提交改动
criteria:
  - reviewing-work references/code.md（完整代码变更）
  - reviewing-work references/deliverable.md（Document/ 与 protocol/ 的现行规则语句）
  - TaskContract.md revision 2（SC-1～SC-9、Constraints）
  - spec.md（RQ-001～RQ-011、AC-001～AC-011）
  - plan.md 共享契约
  - AGENTS.md、Document/ArchitectureReview.md、Architecture.md、GameplayExecution.md、EventsAndNotifications.md
```

# 完整变更评审：选中会话离开经单一编排（spec-001）

评审者为新起的独立评审者，未参与本子 Spec 的生产或任何 Task 评审。各 Task 的 Result 与快速评审只用作证据指针；下列结论都来自对实际 diff、当前代码和复跑结果的核对。

## 复跑证据（HEAD 4e9ce7f5f，macOS，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 0 个警告，0 个错误 |
| `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 全部通过：Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| 三项非 Unit 守护（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`） | 21 个中 3 个失败。与 `verification/baseline.md` 逐名对照完全相同：未分类成员同为 8 个；原始期限仍只有 `CeraShopRuleService.cs:123`；违规持有者同为 14 个。没有新增 |
| `python3 -B Tool/ProjectReferences/check.py` | Checked 13 production projects and 32 direct project references，退出码 0 |
| 定向复跑：表征、顶替、入口失败、`Sessions.Lifecycle`、`PvpBattleDomainTests`、`SessionGenerationOwnershipTests`、`SelectedSessionPartyCleanupTests`、`OnlineUserServiceTests`、`SerialDisconnectTests`、`PrivateStoreVisitTests`、选角生命周期／回选 | Application 213/213 通过 |
| 定向复跑（Protocol）：`SessionDeparture*`、`ReturnToSelection*`、`InitialConnectionDeliveryFailureTests`、`CommandRegistrationTests`、`SelectCharacterAcceptedTranscriptTests` | 82 个中 81 个通过。唯一失败是 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline`，已作为既有失败记入 baseline.md。基线里失败的 2 例 `CommandRegistrationTests` 现在通过 |

## 1. 结构

**AC-002：离开编排是唯一的离开路径。成立。**

- `git grep "departure\.DepartAsync(\|coordinator\.DepartAsync(\|coordinator\.CaptureAsync("` 的调用方恰好是以下五类：
  - 断线：`OnlineUserConnectionObserver.cs:112`
  - 回选与改名卡回选，两者共用：`GameReturnToSelectionCommand.cs:176`
  - 顶替旧会话：`GameSelectCharacterCommand.cs:689`
  - Select 失败后离开新会话：`GameSelectCharacterCommand.cs:751`
  - `CompensateAsync`：`GameSelectCharacterCommand.cs:848`
  - 另外只有命令层内部的 `ICommandSessionDeparture.cs:54/58`。
- `runtime.EndExact` 只剩编排方尾步这一个调用方。
- 选角中的 `ReleaseExact` 只有两种用途：失败时保证精确释放，以及跨连接时在 finally 中释放。这两处都不是自行执行的离开步骤。

**AC-004：参与者没有事务入口，且由结构测试强制。成立。**

- `ISessionDepartureContext` 只提供 `Session`、`NotifiesOwner`、`Footprint`、`Notify`、`Then`。
- `SessionDepartureStructureTests` 用同一谓词 `Violations` 做两件事：
  - 扫描生产中的全部参与者和动作类型，包括嵌套动作类；
  - 拒绝 9 个反例，覆盖工作单元、`DomainTransactionScope`、访问器、各类发件箱与投影、顺序组、`Lazy`、基类字段。
- 运行期有两道约束：
  - `DomainTransactionScope.Begin` 在 `ForbidParticipantTransactions` 标记期间抛错。由 `A_participant_that_opens_a_transaction_fails_and_counts` 覆盖。
  - 编排方的 `DemandNoOpenTransaction` 让活动事务内的调用在采样之前就失败。由 `Inside_an_open_transaction_a_departure_is_refused_before_anything_is_sampled_or_changed` 覆盖。

**AC-006：两张顺序表各只在一处定义，编排方与交付不依赖具体功能。成立。**

- 槽位顺序只在 `Abstractions/Sessions/Lifecycle/SessionDepartureSlots.cs` 定义，段顺序只在 `Protocol/Game/SessionDeparture/SessionDepartureNoticeSegments.cs` 定义。
- 二者按引用比较。表外实例在构造编排方或交付入口时被拒绝；在表外声明的静态成员由反射测试加反例拒绝。
- 构造依赖被 `The_coordinator_and_the_delivery_depend_on_no_feature` 逐项固定：
  - 编排方只依赖参与者集合、事务作用域、选中目录、运行态、容器、交付入口和日志；
  - 交付入口只依赖投影集合和 `IOutboundOrdering`；
  - 选角命令已删除 `IOutboundOrdering` 和 `AntonRaidSquadProjection`。
- **「最近队友离线通知」的改动闭包**（逐文件核对）：
  - `Abstractions/Relations/RelationDepartureNotices.cs`（`RecentPartnerDepartureNotice`）
  - `Application/Relations/FriendDepartureParticipant.cs` 与 `RelationsRegistration.cs`（一行 `AddSessionDepartureParticipant`）
  - `Protocol/Game/UnitedFriend/RelationDepartureNoticeProjections.cs`（`RecentPartnerDepartureNoticeProjection`，声明 `RecentPartner` 段）与 `UnitedFriendRegistration.cs`（一行登记）
  - 结论：生产侧闭包只落在好友领域与 UnitedFriend 协议切片，不改两张表、编排方、交付入口或选角命令。测试侧的影响见剩余风险 R3。

**AC-010：旧单体与旁路已删除。成立。**

- 对 `Server Document/*.md protocol` 做整词 grep，检查 `SelectedSessionCleanupService|ISelectedSessionCleanupDomainService|ICommandSelectedSessionCleanup|SelectedSessionCleanupNotificationPlan|ICleanupNotificationDelivery|CleanupNotificationStages|SettleStepAsync|TrackCleanup|CleanupNotificationDelivery`。唯一命中是合同排除的 `Document/ArchitectureBaseline.md:52`，属于阶段 7。
- 决斗离开的 `RegisterAfterCommit` 分支随 `DepartRoomAsync` 一并删除。
- 能力名已收敛为 `CommandSessionDepartureCapability`／`BeginSessionDeparture`，`CommandWorkUnit` 参数、`IsInAction`／`BeginAction`／`EndActionAsync` 排空也已删除。
- `CommandHandlerArchitectureTests` 中与离开相关的豁免只剩 `ICommandSessionDeparture`；反例新增 `SessionDepartureCoordinator` 与 `ISessionDepartureNoticeDelivery`。

**职责归属与架构漂移**（按 ArchitectureReview.md 判定）：

- **职责归属正确。** 每个参与者都在所属领域目录，并在该领域的注册处登记：
  - Characters、Creatures、Raids、IllusionTower、BossTower、Parties、World/DungeonRun；
  - Sessions（专家商店、决斗大厅）、Marriage、Pvp、Chat、World/TownPeer、Relations、Guilds、Trade、PrivateStore。
- **投影在所属协议切片登记。** 本人、访客、同区三段放在 StateSynchronization，与原 `CleanupNotificationStages` 的位置一致；其余投影分别在 Party、AntonRaid、OneToOneChat、UnitedFriend、GuildPresence、Trade、Party/StreetAssaultInvitation、StreetAssault、GuildContents/AuraPartyTeleport、PrivateStore。
- **领域通知不含协议类型。** 只有本人通知携带离开者自己的 `ConnectionId`，这符合 EventsAndNotifications.md 中「操作主体自己的连接」豁免。
- **既有能力复用到位。** 摆摊关店与主动关店共用 `PrivateStoreClosureNotices`；街决斗邀请关闭与扫描共用 `StreetAssaultInvitationClosure`；交易关闭与扫描共用 `SendClosureAsync(settled:false)`。没有另写一套同义判定。
- **没有发现第二个真源。**
- **没有发现阻断级错位。** 两项非阻断观察见剩余风险 R1 和 R2。

## 2. 行为

**表征测试未改。**

- `git diff 08f4bc65e..HEAD -- …/SessionDepartureCharacterizationTests.cs` 为空。
- `ReplacedSessionDepartureTests.cs` 自 49afb1f34 起为空 diff。
- harness `SessionDepartureHarness.cs` 的 diff 只涉及以下几处，`ResolvingProjections`、`AssertReleased`／`AssertAnnounced`／`AssertRegistered` 所依赖的部分没有改动：
  - `ComposeDeparture()` 改为生产组合；
  - 三个入口的构造参数；
  - 默认关闭的 `failSelection`；
  - 默认不设的 `RecordingPositions.Refusal`；
  - 默认 Absent 的 `Occupancies`；
  - 去掉运行态的交易参数。
- 表征在完成提交上 11/11 通过。

**9 段通知的顺序、受众与必达性。**

- `SessionDepartureNoticeDelivery` 在单一的「XO-5 session cleanup」顺序组内按段迭代，而不是按参与者迭代。
- 本人段有内容时以 Required 开组，后续各段改为 BestEffort；队伍投影沿用 `PartyNotificationStages`，保留 XO-6。
- 同区投影把商店关闭与离场合成一条 `SessionCleanupAnnounced`，并按种类排序。
- 新增的投影全部在 `General` 段，排在公会段之后，不会排到本人段之前。

**有意的行为变更只有 RQ-009 三项，都有对应测试。**

- (a) 摆摊来访者收到 ForceClosed、区域收到 Closed，托管保持不动。测试：`OccupancyDepartureTests.A_stall_comes_down…`、`PrivateStoreVisitTests.A_stall_withdrawn…`。需 A21 实机确认。
- (b) 交易、街决斗、光环的对方通知在离开作业中即时登记：`OccupancyDepartureTests` 共 14 例，都不推进扫描。
- (c) 顶替时旧会话的离开独立提交：`ReplacedSessionDepartureTests`。TASK-03 与 TASK-03 评审都做了反证：在旧实现上这两例失败。

**Task Result 中记录的失败边角差异，归类如下：**

- **TASK-03 的 5 项。** 包括：
  - 跨连接复核失败时关闭旧连接；
  - 同连接复核失败时离开通知已交付；
  - 投递失败的路径改变而关闭集合不变；
  - 跨连接离开失败时不再清理从未选中的会话；
  - 提交失败时改为清理新会话并关闭。

  前两项是 RQ-003 规定「先离开、再复核与选中」的直接结果，归入 RQ-009(c)。后三项的关闭集合不变，或与 SC-3「顶替拒绝新会话并关闭连接」一致。新会话清理步骤改为独立提交这一项，由于新会话尚未入世界，没有持久效果。
- **TASK-04 的 4 项。** 分别是：
  - 塔／副本提交失败后不再交给 sink；
  - 运行态步中途失败时丢弃已交出的通知；
  - 失败聚合中的异常数量变化；
  - 位置持久化有多个实现时，只计为该参与者失败。

  全部归入 D10「失败步回滚、丢弃本步通知与后续步、只计自身」。
- **TASK-06。** 包括：
  - 对已冻结的街决斗结果只重排对方回城，并有 `Restored` 门控；
  - `Closed` 帧载荷改取 `store.Owner.WireUserId`，与原 `session.WireUserId` 是同一身份；
  - 好友与公会的读取从清理末尾提前到采样阶段，期间没有任何步骤改变在世状态或关系数据。

  前两项没有可观察差异，第三项结果等价。
- **结论：没有发现未授权的可观察行为变化。**

## 3. D9／D10

- **逐参与者独立提交，失败只回滚自身。**
  - 持久槽的每一步都是 `Begin → DepartAsync（标记内）→ CommitAsync（标记外）`。提交后若 `Completion != Committed`，同样计为失败。
  - 失败步先随 lease 释放回滚，然后关闭上下文、丢弃其通知与后续步，再在新上下文中调用 `Failed`。没有补偿。
  - 尾步（`EndExact`／`ReleaseExact`／容器清除）每部分都单独尝试执行。
  - 证据：`A_failed_durable_participant_rolls_back_alone_and_only_its_notices_are_dropped`、`A_failed_runtime_participant_drops_its_notices_and_the_others_still_run`。
- **发给他人的帧只在提交后登记。** 通知在全部步骤结算并完成尾步之后统一交付，失败步的通知不进入交付。
- **决斗。** `PvpRoomDepartureParticipant` 的执行顺序如下：
  1. 离座步在 PvpRoom 持久槽中提交；
  2. 用 `Then(Settle)` 在另一笔事务中结算；
  3. 普通失败记 Warning，返回 false，不计失败，交给截止调度器；
  4. 取消或结果不确定时返回 true，计为失败；
  5. 无论哪种结局，都用 `Then(Departed)` 把离座逐个交给 sink，sink 失败汇总处理。

  与原 `DepartRoomAsync` 的独立事务分支逐项对应。四种结局由 `PvpBattleDomainTests` 经生产编排方覆盖。
- **摆摊托管退还保留。** `PrivateStoreDomainService.Withdraw` 只在内存中撤摊并 `ForgetVisitsTo`，不碰托管。`private-store.return` 扫描保留，`PrivateStoreVisitTests.A_stall_withdrawn_for_a_leaving_seller_keeps_its_goods_for_the_return_task` 证明扫描仍能邮寄退还。
- **AC-007 重复离开安全。** 三种情形都有测试：
  - `A_second_departure_of_the_same_session_changes_and_announces_nothing`
  - `A_departure_run_again_after_a_participant_failed_repeats_nothing`（`SessionDepartureEntryFailureTests`）
  - `A_departure_of_a_replaced_session_leaves_the_successor_alone`

  参与者都在执行时按精确会话复核（`StandingOf`、`Find(session) == captured`、`SeatedRoom`、`Withdraw` 的 owner 比较）。尾步按精确会话执行，并在角色仍被选中时保留容器。

## 4. 测试移植没有弱化断言（SC-3 所列测试类）

逐个比对了被删除或改动的断言行（`git diff 5b9820af8..HEAD`）。

- **`SessionGenerationOwnershipTests`、`SelectedSessionPartyCleanupTests`、`OnlineUserServiceTests`。** 只把计划字段改为按领域通知类型读取，例如 `RequiredOwnerNotices`→`SessionDepartureOwnerNotice`，`PeerAudience/PeerNotices`→`TownPeerDepartureNotice`。断言含义不变。
  - `Assert.All(peers, …)` 后面仍有种类序列与受众断言，不会因为集合为空而空过。
  - 同区用例另加了一条种类断言，是加强。
- **`PvpBattleDomainTests`。** 删除的只有 `RegisterAfterCommit` 加入外层事务分支的用例（true／false 两种情形）。新用例 `…refused_inside_a_callers_transaction` 保留了原 false 情形的断言：sink 未收到，房间仍为 Fighting。独立事务的四种结局用例原位保留，只把异常类型改为 `SessionDepartureFailure`。
- **`CommandSelectedSessionCleanupTests`。** 7 个方法移植到 `CommandSessionDepartureTests`，断言逐条对应。删除的 2 个方法只覆盖已删分支：单元 action 内清理、`TrackCleanup` 排空。替代用例为 `A_departure_inside_a_units_action_is_refused`。
- **`CleanupNotificationDeliveryTests`。** 改名为 `SessionDepartureStageDeliveryTests`，9 段顺序、组内序号、Required/BestEffort、首段失败跳过的断言都保留，并打乱了输入顺序，更严格。
- **结论：没有发现弱化。**

## 5. 守护

见上方复跑证据。三项非 Unit 守护的失败身份与基线相同，没有新增。

- 新的事务开启点 `SessionDepartureCoordinator.SettleAsync` 已登记到 `ScopeBeginSites`，旧的 `SettleStepAsync` 登记已删除。
- `PrivateStoreDomainService.Withdraw` 已分类为 W。
- `DomainTransactionScope` 新增的 AsyncLocal 落在既有 R061 豁免内，理由已同步更新。
- 新参与者都没有可变字段，所以没有进入普查的违规名单。
- 普查中的交易、街决斗、光环三个服务是基线就有的违规持有者。

## 发现

### F1（阻断）`Document/PvpDuel.md:132-133` 仍把已删除的「加入外层事务」分支写成现行规则

- **事实。** `## 离场` 一节第 122 行已由 TASK-07 改为经 `PvpRoomDepartureParticipant`，但同一节第 131–133 行仍写着：
  > 自开事务（断线）：离场一步先提交；若因此该结算，再单开一步结算……
  > 加入外层事务（选角替换）：只做离场，结算由提交后被唤醒的调度器完成；外层回滚则什么也不发生。

  RQ-010／AC-010 明确删除了「决斗离座的提交后登记分支」，`DepartRoomAsync` 已不存在。按 RQ-009(c)，选角替换现在与断线一样由编排方逐步独立提交，外层回滚不会撤回离开。
- **后果。**
  - PvpDuel.md 是 AGENTS.md 指定的决斗场专项约束文档。现在同一节前后矛盾，而且陈述的行为正好与 RQ-009(c) 相反，即「外层回滚则什么也不发生」。
  - 后续修改决斗离场的人会按这条规则理解选角替换，可能重新引入加入外层事务的路径。
  - 这违反 TASK-07 合同「修正现行规则文档中把已删除类型或规则描述为当前规则的语句」，也违反 AGENTS.md「修改结论时直接更新正文」。TASK-07 的 Review Round 1 把同类问题（`NOTI-0x016E.md:77`）判为阻断，这一处被漏掉，是因为它不是类型名，按类型名 grep 查不出来。
- **最小修正。** 把第 131–133 行改成单一规则，不写演化过程。示例：「离场一步在编排器开启的事务中先提交；若因此该结算，再单开一步结算，普通失败只记 Warning 交给调度器重试，结果不确定时离场仍交出并报告失败。」只改这两行，不需要改代码或测试。

### 剩余风险（非阻断）

- **R1（架构例外，附说明）：共享事务机制带有专项命名。**
  - `DomainTransactionScope` 是共享的事务机制，本次增加了专为会话离开参与者设置的标记 `ForbidParticipantTransactions`，以及 `Begin` 中对应的分支。
  - 这在形式上接近「专项业务塞进共享机制」。但 Spec RQ-004 和 plan 共享契约明确要求这一点。它的实际语义是通用的「本执行流禁止开启事务」，范围封闭，只有编排方一个调用方，并有运行期测试与结构反例把关。按小范围例外接受。
  - 建议在根方案阶段 7 同步架构文档时改为中性命名（例如 `ForbidTransactions`），并在 GameplayExecution.md 写明「离开参与者不得开启事务、由编排方持有边界」。目前这条规则只出现在 EventsAndNotifications.md 的离开段落。
- **R2（非阻断建议）：新增了一条与领域事件并列的同步订阅通道。**
  - 新增的 `ITownAreaChangeObserver` 是城镇过渡同步通知订阅者的接口，和 `IEventService.DirectAsync`（直接依序等待运行时订阅者）并列。
  - 职责与依赖方向是正确的：失效事实归交易，时点归城镇过渡；运行态服务也不再依赖交易。此外仓内已有同形先例，如 `IDungeonRunParticipantDepartureSink`、塔／决斗 sink。
  - 建议阶段 7 评估是否统一到 `DirectAsync` 事件，避免这类观察者接口继续增多。
- **R3：AC-006 的生产侧闭包是干净的，但测试侧有额外改动面。**
  - 测试组合 `SessionDepartureComposition.Participants` 与 `Support/SessionDepartureDeliveries.cs` 显式列出全部参与者和投影，`SessionDepartureCompositionTests` 要求它们与生产登记相同。
  - 因此新增一个参与者或投影时，还要改这两个测试文件。这是刻意设置的守护，但不属于「只在所属领域与协议切片」的生产闭包，汇总时应如实说明。
- **R4：文档中的残留与遗漏。**
  - `EventsAndNotifications.md` 的离开段落写的是「三个入口」，没有提到选角新会话失败清理与 `CompensateAsync` 两类调用方。
  - `ArchitectureBaseline.md` C12 行仍列出旧类型。
  - 两者都属于根方案阶段 7 的完整同步。
- **R5：同连接顶替的失败分支缺少入口级失败测试。** TASK-05 已记录为剩余风险。跨连接失败分支有入口级测试；同连接分支与跨连接相比只差 `closedOnFailure` 和 `ReleaseExact` 的位置。
- **R6：需 A21 实机确认摆摊新增的两条通知。** 店主断线或回选时，来访者收到 ForceClosed（0x50），区域收到 Closed（0x4F）。这两条排在同区离场帧之后，交给根 SC-12 汇总。
- **R7：`verification/completion-evidence.md` 尚未生成。** 这是控制器完成验证阶段的产物，本评审不代替它。

## Round 2

复审对象：整改提交 befe9392a（基于 4e9ce7f5f），只复审 Round 1 的 F1 及其直接回归。Round 1 中其余结论与证据保持不变，按引用沿用。

```yaml
kind: rks-review
verdict: approved
target: 4e9ce7f5f..befe9392a（完整范围 5b9820af8..befe9392a）
```

- **F1：已解决。**
  - `git diff --stat 4e9ce7f5f..HEAD` 只改动 `Document/PvpDuel.md`（2 行增、2 行删），没有涉及 `Server/`，所以 Round 1 的构建、Unit、守护与引用检查结果仍然有效。
  - 第 132–133 行已改为「三条入口相同，离场步骤由离开编排各自开事务提交，不加入调用方事务：离场一步先提交；若因此该结算，再单开一步结算，普通失败只记 Warning 交给调度器重试；结算结果不确定时仍把离场交出，最后报告失败」。
  - 这段描述与 `PvpRoomDepartureParticipant` 的代码逐项相符：
    - 离座在 PvpRoom 持久槽中提交；
    - `Then(Settle)` 另起一笔事务结算；
    - 普通失败时，`Failed` 返回 false，并记录 Warning；
    - 结果不确定或被取消时，`Failed` 返回 true，并仍然 `Then(Departed)` 交给 sink。
  - 改动后的段落与同节第 122 行一致，不再自相矛盾；也没有写演化过程。
- **直接回归：未发现。**
  - 在 `Document/*.md` 与 `protocol` 中 grep `加入外层|外层回滚|RegisterAfterCommit|DepartRoomAsync`（排除 ArchitectureBaseline）。唯一命中是 `CharacterExperience.md:72`，那里说的是经验写入的外层回滚，与本次无关。
- **剩余风险 R1～R7 不变。** 第 132 行写的「三条入口」没有提到选角新会话失败清理与补偿，但这两类调用经同一编排方，所述规则同样适用，不构成错误陈述；文档的完整同步仍归 R4／阶段 7。
