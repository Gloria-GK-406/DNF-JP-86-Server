# TASK-01 — 离开表征测试（经入口驱动）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，固定断线、回选、选角顶替（同连接、跨连接）三条入口的离开领域效果与 9 段离开通知帧的顺序、受众、必达性，以及顶替时旧会话离场帧先于新会话到达帧。覆盖 RQ-001／AC-001；Plan T-001。
- Owned boundary: 只新增或修改 `Server/tests/` 下的测试与测试支撑文件；不改生产代码。
- Required checks: `dotnet build Server/86JP.Server.slnx -c Release` 零警告；新测试类在当前（Spec 基线 + 本 Task）提交上全部通过；`dotnet test ... --filter 'Category=Unit'` 全绿。
- Result review: required — 后续每个迁移单元都以这些测试作唯一行为把关；若覆盖缺失或断言过弱，回归会一路漏到最终评审，而测试本身无法暴露自己的缺口。

## Detailed Plan

### 组合方式（迁移期间唯一会改的地方）

新增测试支撑类（建议 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.cs`），用真实领域服务组装一个「世界」：选中会话目录与在线状态（`TestSessions.Directory`）、城镇存在 `SessionPresenceDomainService`、在线运行态 `OnlineCharacterRuntimeDomainService`、专家商店 `ExpertStoreDomainService`、决斗大厅 `PvpLobbyDomainService`、容器 `CharacterContainerDomainService`、队伍（`PartyServiceTestAdapter` 或 `TestParties`）、对话 `ChatConversationDomainService`、好友 `TestCharacterRelations`、公会名册桩、副本 `TestParties.Runs()` 加记录型副本离场 sink。位置持久化、幻影塔／Boss 塔、决斗房与结算用记录型替身：位置持久化替身要登记进当前领域事务并记录提交／回滚（为 T-003 的 AC-003 复用）；塔与决斗房替身让 `Find`／`FindSeated` 返回一个由该会话占座的房间、`LeaveAsync`／`DepartAsync` 返回已变化结果，并记录 sink 收到的离场。

离开机制本身的组装集中在 harness 的**一个**方法里（例如 `ComposeDeparture()`），今天返回旧 `CommandSelectedSessionCleanup(new SelectedSessionCleanupService(...))` 与 `CleanupNotificationDelivery`；T-005 切换时只改这个方法与入口构造，测试体不变。帧经真实发件箱与顺序组记录（参考 `Dfo.Server.Protocol.Tests/Game/CleanupNotificationDeliveryTests.cs` 的 `Outbound(...)`／`RecordedOutbound` 用法），断言按连接的帧类型序列、顺序组、`OutboundDelivery`。

### 入口

- 断线：`OnlineUserConnectionObserver.DisconnectedAsync`，用断线生命周期请求上下文（参考 `OnlineUsers/OnlineUserServiceTests.cs` 约 489 行起的构造方式）。
- 回选：`GameReturnToSelectionCommandHandler.HandleAsync`（参考 `Dfo.Server.Protocol.Tests/Game/ReturnToSelection/ReturnToSelectionTests.cs` 的构造，换上真实离开组合）。
- 顶替：选角命令完整 `HandleAsync`（参考 `Game/SelectCharacterLifecycleTests.cs` 的 `Fixture`，其 `CrossConnectionDisplacement_*`、`SameConnectionSwitch_*` 用例与 `SelectCharacterLifecycleTests.Friends.cs` 约 83 行「顶替时先发离场再发到达」用例）。若完整 `HandleAsync` 无法换上真实离开组合，至少保证旧会话离开经选角命令触发且使用真实离开组合；记录采用的方式与理由。

### 用例（每条入口都要）

1. 领域效果：离开后位置已持久化（替身记录已提交）、塔离场已交给 sink、决斗离座已交给 sink、队伍中已移除且队友收到队伍通知、专家商店已关闭、选中已释放、容器已清除（角色未被他处选中时）。
2. 帧：本人必达段（专家商店关闭，仅 includeOwner 为真的路径——同连接换角色）在前且为 Required；专家商店访客段、同区他人段（商店关闭在离场之前）、队伍段（XO-6）、对话段、好友段、最近队友段、公会段的相对顺序与受众；攻坚段若构造成本过高，可只在通知交付层用例中覆盖并说明。
3. 必达性：本人必达帧送达失败时后续段被跳过（可复用通知交付层既有用例的做法，经入口触发一次即可）。
4. 顶替：跨连接与同连接各一例，断言旧会话离场帧（对同区他人、好友）先于新会话到达帧登记。

### 执行顺序

先读上述参考测试的构造方式，搭 harness 与断线入口一例跑通，再扩展到回选、顶替与全部用例。测试类标 `[Trait("Category", "Unit")]` 并经 `TestGameplay.RunAsync` 进入执行器。

## Result

- Outcome: done

### Changed

新增两个文件，均在 `Server/tests/Dfo.Server.Application.Tests/Sessions/`，未改生产代码与既有测试。

1. `SessionDepartureHarness.cs`（测试支撑）
   - 世界组装：一个 `DomainTransactionScope`（挂在 `XoDelivery` 容器的真实 `GameplayOutboxes` 上），以及 `OnlineStateRegistry`、`SelectedSessionDomainService`、`OnlineUserDomainService`、`OnlineCharacterLocationDomainService` 与运行态、`ExpertStoreDomainService`、`PvpLobbyDomainService`、`CharacterContainerDomainService`、`PartyClientProjectionService`（包在真实 `PartyService` 外）、`TestParties.Runs`、`ChatConversationDomainService`，工作单元为真实的 `CommandWorkUnits` 加 `SelectedSessionSafety`。帧经 `XoDelivery` 记录：真实登记适配器、发件箱、顺序组和发送端。投影由测试支撑自有的 `ResolvingProjections` 完成：它与 `XoProjections` 一样，为每个接收会话登记一条以通知命名的帧；不同之处是会把按角色的受众（`TheseCharacters`）经选中会话目录 `TryGetInWorld` 解析为在世会话后再登记，与生产 `NotificationAudienceResolver` 一致。共享的 `XoProjections` 未改动。
   - 记录型替身：`RecordingPositions` 登记为当前事务的参与者，记录提交和回滚，可供 T-003 复用；两种塔各一个 `TowerStandIn`，`Find` 返回由离开者占座的运行，`LeaveAsync` 返回 Changed 并记录是否处于事务中；`PvpRoomStandIn` 的 `FindSeated`/`DepartAsync` 同理；`DepartureSinks` 记录三类离场 sink；`DepartureRelations` 提供好友、最近队友和名字；公会名册与攻坚 `Disconnected` 由 `TestRequired.Absent` 按场景作答。
   - **`ComposeDeparture()` 是唯一组装离开机制的方法**，返回 `SessionDeparture(Cleanup, Delivery)`，内容为 `CommandSelectedSessionCleanup(SelectedSessionCleanupService(...))` 加 `CleanupNotificationDelivery`。三个入口构造（`DisconnectAsync`、`ReturnToSelectionAsync`、`SelectAsync`）都从它取离开机制。
   - `Surround(leaver)` 给离开者布置完整环境：同区他人、他区商店访客、队友、攻坚招募同伴、对话方、好友、最近队友、公会成员；另有决斗房座位与大厅就绪、两座塔、已注册容器、可持久化位置。
2. `SessionDepartureCharacterizationTests.cs`（`[Trait("Category","Unit")]`，11 个用例，全部经 `TestGameplay.RunAsync(Xo.Services, …)` 进入执行器）

| 入口 | 用例 | 覆盖的 AC-001 部分 |
|---|---|---|
| 断线 `OnlineUserConnectionObserver.DisconnectedAsync` | `A_disconnect_releases_everything_the_session_held` | 领域效果（见下方 `AssertReleased`），并断言在线连接已移除 |
| | `A_disconnect_announces_the_departure_in_the_shared_order_without_an_owner_notice` | 通知段的顺序与受众；全部 8 段（含按角色的好友、最近队友、公会段）都在同一顺序组、序号连续、各段 Required/BestEffort；没有本人段；全部 Delivered |
| 回选 `GameReturnToSelectionCommandHandler` | `Returning_to_selection_releases_everything_the_session_held` | 领域效果；连接保留，未登记关闭 |
| | `Returning_to_selection_announces_the_departure_before_the_return_reply` | 通知段与顺序组；没有本人段；回选应答三帧在离开组之后登记，且不在组内 |
| 同连接换角色（完整选角 `HandleAsync`） | `A_same_connection_switch_releases_everything_the_previous_session_held` | 领域效果；新会话已进入世界；不关闭连接 |
| | `A_same_connection_switch_tells_the_owner_first_and_as_required` | 本人段 `ExpertStoreClosedMessage` 排在组首，为 Required，`OwnerUserId` 正确；其余各段同上 |
| | `A_same_connection_switch_whose_owner_notice_fails_skips_the_rest_of_the_departure` | 必达性：本人段 Failed，组内后续 Skipped（发往失败本人连接的条目为 Discarded），访客从未收到；并逐一断言好友、最近队友、公会三段的条目为 Skipped |
| | `A_same_connection_switch_announces_the_departure_before_the_arrival` | 顶替时同区他人先收离场、再收 `TownParticipantPublished`；好友先收 `FriendWentOffline`、再收 `FriendCameOnline`；同区他人与好友两条连接上的登记顺序同样如此；到达开始后不再出现任何离开段（队伍段除外，到达本身会刷新队伍） |
| 跨连接顶替（完整选角 `HandleAsync`） | `A_cross_connection_displacement_releases_everything_the_displaced_session_held` | 领域效果；新会话在新连接上；旧连接已登记关闭，新连接未关闭 |
| | `A_cross_connection_displacement_announces_the_departure_without_an_owner_notice` | 通知段与顺序组；没有本人段 |
| | `A_cross_connection_displacement_announces_the_departure_before_the_arrival` | 同上的「先离场后到达」 |

- **`AssertReleased` 固定的领域效果**：
  - 选中已释放，运行态与城镇位置已结束；
  - 位置持久化恰好提交一次，坐标正确，无回滚；
  - 幻影塔和 Boss 塔各离场一次（`disconnected` 为真，处于事务中），sink 各收到一次 Changed；
  - 决斗房以 `PvpDepartureReason.Disconnected` 离座一次（处于事务中），sink 收到 Left；决斗大厅就绪已清除；
  - 离开者回到虚拟队伍，队友所在队伍只剩队友本人；
  - 专家商店已关闭，访客的访问已结束；对话已结束；容器已清除。
- **`AssertAnnounced` 固定的通知段顺序**：商店访客 → 同区他人 → 队伍 → 攻坚 → 对话 → 好友 → 最近队友 → 公会。各段受众如下：
  - 访客段：只发给访客，内容为 `[ExpertStoreClosed]`；
  - 同区他人段：只发给同区他人，内容依次为 `[ExpertStoreClosed, TownDeparture]`；
  - 队伍段：受众包含队友；
  - 攻坚段：发给攻坚同伴；
  - 对话段：发给对话方；
  - 好友段、最近队友段、公会段：按角色发送，并核对名字与渠道。
- **`AssertRegistered` 固定的顺序组**：所有段都在同一顺序组内，序号为 1..n 且连续。
  - 段序为（本人）→ 访客 → 同区他人 → 队伍 → 攻坚 → 对话 → 好友 → 最近队友 → 公会；后三段按角色受众，经 `ResolvingProjections` 解析后登记。
  - 必达性：本人段为 Required，队伍段**也是 Required**（队伍段自带 XO-6 交付方式，这是现状表征），其余段（含好友、最近队友、公会）为 BestEffort。
  - 只有同连接路径存在 `ExpertStoreClosedMessage`。

### 未覆盖项及理由

- **副本离场 sink（第 8 步）**：没有构造进行中的副本，`dungeonDepartures` 传入空集合。要覆盖它，需要另外搭建副本运行与队伍的绑定，成本高，且 AC 所列的领域效果中没有这一项。
- **攻坚段**：
  - 覆盖到的部分：经入口覆盖了 `AntonRaidRecruitmentChanged` 投影，覆盖了它在队伍段与对话段之间的位置，也覆盖了受众。
  - 未覆盖的部分：
    - `raid.Squads` 分队通知为空，没有覆盖；
    - 攻坚的 `QueueMemberDeparture`/`CompleteMemberDeparture` 依赖副本，同样没有覆盖。
- **事务方式**：没有区分「加入选角单元事务」与「每步独立提交」两种方式；替身只记录「处于某个事务中」以及该事务最终提交。AC-003 的位置替身已可观察提交与回滚，留给 T-003 细化。
- **清理失败**：没有覆盖清理失败时仍投递已解析计划的路径，也没有覆盖 `RecordDisconnectedDeliveryFailure`。这两项仍由既有的 `OnlineUserServiceTests`、`SessionGenerationOwnershipTests` 覆盖。
- **同区他人收到的队伍目录帧**：顶替用例中，同区他人在离场与到达之间还会收到一条队伍目录变更 `PartyRosterChanged`。用例把它作为现状固定下来，没有另外解释。

### Why

- **选角入口**：没有复用 `SelectCharacterLifecycleTests.Fixture`，因为它的清理走 `CleanupAdapter`，绕过了 `CommandSelectedSessionCleanup` 的权限与单元约束，帧也记录在另一个世界里。本次改为在测试支撑中用 `ProtocolAlgorithmFixture.Create<GameSelectCharacterCommandHandler>` 构造完整的选角命令，并运行完整的 `HandleAsync`：
  - 固定答案的部分：预备、库存、任务、宠物、入场批次；
  - 真实的部分：`SelectCharacterSessionEntryService`（真实城镇发布与到达）、关系查询与公会查询。
  - 采用真实 `CommandWorkUnits` 并给请求授予 `SelectedSessionLifecycle` 能力，使清理与生产一样加入选角单元事务；决斗 sink 也因此走提交后回调。
- **队伍服务**：使用 `PartyClientProjectionService` 而不是裸 `PartyService`。裸服务给出的队伍清除计划缺少 `ClearPartyId`，会被 `PartyNotificationStages` 拒绝；生产环境注册的是这层投影。
- **按角色受众的解析放在测试支撑内**：新增 `ResolvingProjections`，没有改共享的 `XoProjections`，避免影响其他测试。这样好友、最近队友、公会三段的顺序组归属和「本人失败后被跳过」都可以观察。这是评审第 1 轮 F1 的修正。
- **测试体只依赖**：入口、领域状态、`XoDelivery` 记录的帧和协议通知类型。测试体不引用 `SelectedSessionCleanupNotificationPlan`、`ISelectedSessionCleanupDomainService`、`CommandSelectedSessionCleanup` 或 `CleanupNotificationDelivery`，这些只出现在 `ComposeDeparture()` 中。测试体仍引用 `SelectedSessionCleanupNoticeKind`，它是 `SessionCleanupAnnounced` 携带的数据类型，位于 `Dfo.Server.Data`。若 T-005 删除或改名这个类型，需要同步调整。
- **T-005 切换方式**：切换到 `ICommandSessionDeparture.DepartAsync` 时，只需修改 `ComposeDeparture()` 及三个入口构造：断线观察者不再接收 `Delivery`，回选和选角改为注入新接口。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
- `dotnet test Server/tests/Dfo.Server.Application.Tests/Dfo.Server.Application.Tests.csproj -c Release --no-build --filter 'FullyQualifiedName~SessionDepartureCharacterizationTests'`：通过 11、失败 0。连续运行 3 次，结果一致（第 1 轮评审修正之后重跑）。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`：退出码 0（第 1 轮评审修正之后重跑）。
  - Application.Tests：通过 1275、失败 0；
  - Protocol.Tests：通过 1067；
  - Pvf：通过 37；
  - Infrastructure：通过 23；
  - Networking：通过 28；
  - Host：通过 25；
  - HttpApi：通过 1。

## Review Round 1

Independent Quick Review（Task Unit + Code 参考，局部范围）。评审对象：Contract Revision 1 的第 1 轮执行结果；实际改动为未提交的 `Server/tests/Dfo.Server.Application.Tests/Sessions/SessionDepartureHarness.cs` 与 `SessionDepartureCharacterizationTests.cs`（基于 HEAD `7dfe85716`）。对照来源：spec.md RQ-001／AC-001、plan.md T-001 与共享契约、inventory-session.md §3、§4。复核：`dotnet test ... -c Release --filter 'FullyQualifiedName~SessionDepartureCharacterizationTests'` 通过 11、失败 0。

```yaml
kind: rks-review
verdict: changes_required
```

### 阻断发现

**F1 好友、最近队友、公会三段的必达性（是否在 XO-5 顺序组内、首段失败时是否被跳过）不可观察，Result 却按已覆盖陈述。**

- 证据：`XoProjections.ProjectAsync`（`Server/tests/Support/XoDelivery.cs`）只为 `TheseSessions` 受众登记帧，`TheseCharacters` 受众只记入 `Published`，不产生任何出站条目。断线用例 `Assert.Equal(world.Xo.Recorder.Entries, group)` 能成立，正说明这三段没有帧。生产中 `NotificationBus` 经 `NotificationAudienceResolver` 把 `TheseCharacters` 同步解析为在世会话，并在当前作用域内登记到发件箱，所以今天这三段帧在 XO-5 组内，为 BestEffort，本人段失败时被跳过（CNS:54-62 位于 ordering scope 内）。
- 后果：AC-001 要求 9 段的「必达性（首段失败跳过后续段）」，迁移中「通知改为按段投影」最自然的回归之一就是：把按角色投递的段（或新增的 `General` 段）放到顺序组作用域之外，或者分组交付。出现这种回归时，本人必达帧失败后好友、最近队友、公会仍收到离线通知，这是 RQ-009 之外的行为变化，而当前全部 11 个用例都会继续通过。另外，Result 中「好友……按连接的登记顺序同样如此」只对同区他人连接成立，对好友不成立。
- 最小修正（二选一）：
  - (a) 在测试支撑里让投影把 `TheseCharacters` 解析为在世会话后登记帧，与生产一致。可以给 `XoProjections` 增加可选解析器，也可以由 harness 提供一个委托包装。然后把 `friends`、`recent-partners`、`guild` 纳入 `Registered`、`DeliveryOf`（BestEffort），本人失败用例自然会断言它们为 Skipped。
  - (b) 在每次投影发布时记录当时的环境顺序组与 Delivery，并断言这三段与前段同组。
  - 如果决定不覆盖，则须在「未覆盖项」中明示，交控制方处置，因为这直接削弱 AC-001。

### 非阻断观察

- 断言没有把「加入外层事务还是独立提交」固定死：`Leave.InTransaction == true`，位置「恰好提交一次且无回滚」，决斗 sink 收到一次。这些在 RQ-009(c) 合规迁移后（持久槽各自独立事务）仍然成立，单元名和顺序组名都没有被断言。离开机制的组装确实集中在 `ComposeDeparture()`；入口构造中给回选、选角传入的 `Xo.Projections`、`ProjectionState`、`Parties`、`Ordering` 服务于静态 CNS，属于计划允许的「入口构造」改动面。
- 队伍段被固定为 Required（XO-6 自带），这是正确的现状表征：迁移若改成 BestEffort 会被发现，属于应当拦截的行为变化。
- `AssertAnnounced` 只检查 `Published` 的前缀（`TakeWhile`）。选角路径中，到达之后重复发布的离开段（例如第二条 `FriendWentOffline`）不会被发现。风险低，可在 `AssertDepartureBeforeArrival` 中补一句「到达后不再出现离开段」。
- 副本离场 sink（第 8 步）和攻坚分队通知未表征，AC-001 的效果清单也没有列出这两项，作为剩余风险由 T-004 的参与者单测承担。
- 没有断言离开本身「未报告失败」（例如断线路径没有调用 `RecordDisconnectedDeliveryFailure`）。效果断言基本可以间接发现失败步骤，属于剩余风险。

## Review Round 2

Independent Quick Review 复审：只看第 1 轮 F1 及其修正带来的直接回归。对象是同一 Contract Revision 1 的修正后结果；改动仍为未提交的 `SessionDepartureHarness.cs` 与 `SessionDepartureCharacterizationTests.cs`，共享的 `XoProjections` 未改。复核：`dotnet test ... -c Release --filter 'FullyQualifiedName~SessionDepartureCharacterizationTests'` 通过 11、失败 0。

```yaml
kind: rks-review
verdict: approved
```

### F1 处置：已解决

- `ResolvingProjections` 把 `TheseCharacters` 经 `TryGetInWorld` 解析成在世会话后登记帧，与生产 `NotificationAudienceResolver` 的解析语义一致。三条入口共用这一个投影实例：断线经 `ComposeDeparture`，回选与选角经入口构造。
- `Registered = Announced`，`DeliveryOf` 把好友、最近队友、公会三段定为 BestEffort。`AssertRegistered` 要求全部段在同一顺序组内、序号连续，并按段序排列。因此，只要任何一段被移到顺序组之外或分组交付，段序比对就会失败，F1 描述的回归可以被发现。
- 本人帧失败用例逐一断言这三段的条目为 Skipped；`AssertDepartureBeforeArrival` 补了好友连接上的登记顺序，以及「到达开始后不再出现离开段」。

### 直接回归：未发现

- 改用 `ResolvingProjections` 后，选角到达时的按角色通知（例如 `FriendCameOnline`）也会登记成帧，但它们不在离开顺序组内，不影响 `AssertRegistered`。断线用例的「全部条目 == 组」仍成立。
- 剩余风险（不阻断）：`ResolvingProjections` 和原替身一样，不解析 `Scoped` 受众；当前离开各段不使用这种受众。若迁移后某段改用 `Scoped`，该段将没有帧，段序比对会失败，而不是静默通过。
