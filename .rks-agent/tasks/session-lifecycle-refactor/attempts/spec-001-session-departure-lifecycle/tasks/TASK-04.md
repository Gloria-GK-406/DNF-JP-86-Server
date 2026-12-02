# TASK-04 — 18 步迁为参与者与通知投影

## Task Unit Contract

- Revision: 1
- Outcome and references: 把旧清理单体的 18 步（尾步三步归编排方，已在 TASK-02 实现）逐一实现为所属领域的离开参与者，把 9 段通知实现为领域离开通知类型加所属协议切片的通知投影，全部登记到 DI；以差分测试证明新编排在同一世界中产生与旧清理加旧交付相同的领域效果与帧。入口仍走旧路径（切换在 T-005）。覆盖 RQ-005、RQ-006、RQ-007 的参与者部分；Plan T-004。
- Owned boundary: 各领域目录下新增参与者文件与注册行；Abstractions 中新增领域离开通知类型；各协议切片新增通知投影与注册行；新增测试（参与者单元测试、差分测试、测试用组合方法）。不改旧清理单体、旧入口与表征测试。
- Required checks: Release 构建零警告；新测试通过；`SessionDepartureCharacterizationTests`、`ReplacedSessionDepartureTests` 通过；`Category=Unit` 全绿；三项非 Unit 守护失败身份不多于基线；`python -B Tool/ProjectReferences/check.py`。
- Dependencies: TASK-02、TASK-03
- Result review: required — 参与者与投影是切换后唯一的离开实现，顺序、受众或失败语义的偏差会直接成为 A21 可见回归；差分测试是切换前唯一的整体把关，其强度需要独立确认。

## Detailed Plan

### 参与者（槽位见 `SessionDepartureSlots`；行号指 `Application/Sessions/SelectCharacterLifecycleServices.cs` @ 49afb1f34）

| 参与者 | 槽位 | 采样（只读） | 离开动作 | 通知 |
|---|---|---|---|---|
| 城镇离场 | GeneralRuntime | `townAreas.Find(character)` 为本会话时，同区他人（`TownPeers`，318-325） | 无改动 | 受众非空时 `TownPeerDepartureNotice(audience, TownDeparture)` |
| 位置持久化 | PositionPersistence | `runtime.PositionOf(session)`；频道是否保留位置（`channels.ResolveAsync`，失败计为参与者失败） | 持久化实现缺失时失败；否则 `PersistAsync` | — |
| 生物离场 | CreatureDeparture | 仅 `StandingOf(session)` 非空 | `creatures.LeaveAsync` | — |
| 攻坚租约 | RaidLease | — | `raids.Disconnected(session)` | 非空时 `RaidDepartureNotice` |
| 幻影塔／Boss 塔 | IllusionTower／BossTower | `Find(session)`；成员 `Affects` | `LeaveAsync(..., disconnected: true, footprint)`；Changed 时 `Then` 一个 sink 步：逐个 sink，失败汇总后抛出 | — |
| 队伍 | Party | 仅 `StandingOf` 非空 | `CleanupCharacter`；成功时按 449-489 采样精确收件人 | `PartyDepartureNotice(plan, recipients)` |
| 副本 | DungeonRun | 仅 `StandingOf` 非空时 `dungeonRuns.Find(character)` | 攻坚模式先 `QueueMemberDeparture`；`EndAsync`；结束时 `Then`：各 sink `ParticipantDeparted`、攻坚 `CompleteMemberDeparture`（184-204） | — |
| 专家商店 | ExpertStore | 本会话的城镇成员与同区他人 | `CloseOwned(session)`，其余按 206-227 | `NotifiesOwner` 时 `SessionDepartureOwnerNotice(connection, ExpertStoreClosed)`；在店铺区域且同区他人非空时 `TownPeerDepartureNotice(audience, ExpertStoreClosed)`；其他访客 `ExpertStoreVisitorDepartureNotice` |
| 婚房 | MarriageHousing | — | `housing.CloseExact` | — |
| 决斗大厅 | PvpLobby | — | `ClearReadyExact` | — |
| 决斗房 | PvpRoom | `SeatedRoom(session)`；成员 `Affects` | `DepartAsync(Disconnected)`；Changed 时：有到期结算 `Then` 结算步，否则 `Then` sink 步(null)。结算步成功 `Then` sink 步(settled)；`Failed`：普通失败记日志、`Then` sink 步(null)、返回 false；结果不确定 `Then` sink 步(null)、返回 true。sink 步逐个、失败记日志并汇总抛出（360-407） | — |
| 对话 | Conversation | — | `EndAllOf` 并按 236-240 过滤 | 非空时 `ConversationDepartureNotice` |
| 好友 | GeneralRuntime | 仅 InWorld；读好友与最近队友（414-429），读失败记日志不计失败 | 无改动 | `FriendDepartureNotice`、`RecentPartnerDepartureNotice`（各自非空时） |
| 公会 | GeneralRuntime | 仅 InWorld；后继会话已在世界时不读；读失败记日志 | 无改动 | `GuildDepartureNotice` |

参与者放在各自领域目录（城镇／位置在 Characters 或 World 中城镇存在的 owner 所在目录，生物在 Creatures，攻坚在 Raids，塔在各自 World 子目录，队伍在 Parties，副本在 World，专家商店与决斗大厅在 Sessions，婚房在 Marriage，决斗房在 Pvp，对话在 Chat，好友在 Relations，公会在 Guilds），在各自注册处以一个扩展方法（例如 `services.AddSessionDepartureParticipant<T>()`，放在 Application `Sessions/Lifecycle`）登记。参与者不持有可变状态。

同区他人段的商店关闭与城镇离场必须是同一具体通知类型 `TownPeerDepartureNotice`，投影按受众合成一条 `SessionCleanupAnnounced`，`ExpertStoreClosed` 排在 `TownDeparture` 之前（与今天的 `PeerNotices` 一致）。

### 投影（段见 `SessionDepartureNoticeSegments`）

本人必达（`RegisterExplicitAsync` 到本人连接，一次登记全部本人通知）、专家商店访客（`SessionCleanupAnnounced` 到精确会话）、同区他人（同上）、队伍（`PartyNotificationStages.DeliverPartyNotificationsAsync`）、攻坚（`raidSquads.DeliverAsync` 加 `AntonRaidRecruitmentProjection.DeliverAsync`）、对话（`ChatConversationLeft`）、好友（`FriendWentOffline`）、最近队友（`RecentPartnerPresenceChanged`）、公会（`GuildMemberPresenceChanged`，Channel 0）。投影放在对应协议切片（StateSynchronization、Party、AntonRaid、Chat、Friends、GuildPresence），用 `AddSessionDepartureNoticeProjection` 登记。

### 测试

1. 测试用组合方法：在 `Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/` 新增一个由领域服务组装全部生产参与者与编排方的方法（T-005 的 harness 与移植测试共用）。
2. 差分测试：用 TASK-01 harness 搭两个相同世界（`Surround` 布置），一个经旧 `CommandSelectedSessionCleanup`＋`CleanupNotificationDelivery`，一个经新 `ICommandSessionDeparture`；在 notifyOwner 为真、假两种情形下比较领域效果与按连接的帧序列、顺序组序号与 `OutboundDelivery`。另加一个「某持久参与者失败」的差分（例如位置持久化失败），说明差异仅为 D10 预期（失败参与者通知不登记，其余一致）。
3. 参与者单元测试：每个参与者的采样条件与重复执行为空操作（完整离开后再离开、角色已被他处重新选中时不动后继会话）；决斗房四种结算结局；塔 sink 失败汇总。
4. 投影单元测试：同区他人合并与排序；本人段按连接一次登记。

## Result

Outcome: done

### Changed

领域离开通知（Abstractions，均实现 `ISessionDepartureNotice`，不含协议类型）：

- `Sessions/SessionDepartureNotices.cs`：`SessionDepartureOwnerNotice(NetworkConnectionId Connection, SelectedSessionCleanupNotice Notice)`、`ExpertStoreVisitorDepartureNotice(Notice, Audience)`
- `World/TownPeerDepartureNotice.cs`：`TownPeerDepartureNotice(Audience, Notice)`（城镇离场与同区商店关闭共用这一具体类型，靠 `Kind` 区分）
- `Parties/PartyDepartureNotice.cs`、`Raids/AntonRaidDepartureNotice.cs`、`Chat/ConversationDepartureNotice.cs`、`Relations/RelationDepartureNotices.cs`（`FriendDepartureNotice`、`RecentPartnerDepartureNotice`）、`Guilds/GuildDepartureNotice.cs`

参与者（Application，均为无可变状态的单例，构造依赖不含事务、工作单元、发件箱、投影或顺序组）：

| 文件 | 槽位 | 登记处 |
|---|---|---|
| `Characters/SelectedSessionPositionDepartureParticipant.cs` | PositionPersistence | `CharactersRegistration` |
| `Creatures/CreatureDepartureParticipant.cs` | CreatureDeparture | `CreaturesRegistration` |
| `Raids/AntonRaidLeaseDepartureParticipant.cs` | RaidLease | `ApplicationModule`（攻坚服务的登记处） |
| `World/IllusionTower/IllusionTowerDepartureParticipant.cs` | IllusionTower | `IllusionTowerRegistration` |
| `World/BossTower/BossTowerDepartureParticipant.cs` | BossTower | `DungeonContentsRegistration` |
| `Parties/PartyDepartureParticipant.cs` | Party | `PartiesRegistration` |
| `World/DungeonRunDepartureParticipant.cs` | DungeonRun | `DungeonRunRegistration` |
| `Sessions/ExpertStoreDepartureParticipant.cs` | ExpertStore | `SessionsRegistration` |
| `Marriage/MarriageHousingDepartureParticipant.cs` | MarriageHousing | `MarriageRegistration` |
| `Sessions/PvpLobbyDepartureParticipant.cs` | PvpLobby | `SessionsRegistration` |
| `Pvp/PvpRoomDepartureParticipant.cs` | PvpRoom | `PvpRegistration` |
| `Chat/ConversationDepartureParticipant.cs` | Conversation | `ChatRegistration` |
| `World/TownPeerDeparture.cs`（`TownPeerDepartureParticipant` 与同区他人采样 `TownPeers.Of`） | GeneralRuntime | `TownsRegistration` |
| `Relations/FriendDepartureParticipant.cs` | GeneralRuntime | `RelationsRegistration` |
| `Guilds/GuildDepartureParticipant.cs` | GeneralRuntime | `GuildRegistration` |

辅助：`Sessions/Lifecycle/SessionDepartureParticipantRegistration.cs`（`AddSessionDepartureParticipant<T>()`，`TryAddEnumerable` 单例）；`Sessions/Lifecycle/SessionDepartureSinks.cs`（逐个交给 sink，失败收集后统一抛出）。

通知投影（Protocol，以 `AddSessionDepartureNoticeProjection` 在所属切片登记）：

- `StateSynchronization/SessionDepartureNoticeProjections.cs`：本人（`RegisterExplicitAsync`，每连接一批）、专家商店访客、同区他人（按受众合并为一条 `SessionCleanupAnnounced`，按种类排序，商店关闭在前）→ `StateSynchronizationRegistration`
- `Party/PartyDepartureNoticeProjection.cs` → `PartyRegistration`；`AntonRaid/AntonRaidDepartureNoticeProjection.cs` → `AntonRaidRegistration`；`OneToOneChat/ConversationDepartureNoticeProjection.cs` → `OneToOneChatRegistration`；`UnitedFriend/RelationDepartureNoticeProjections.cs`（好友、最近队友）→ `UnitedFriendRegistration`；`GuildPresence/GuildPresenceSlice.cs` 内新增 `GuildDepartureNoticeProjection` 与登记行

测试：

- 新增 `tests/.../Sessions/Lifecycle/SessionDepartureComposition.cs`：`SessionDepartureDomain`（领域服务集合，未提供的服务以 Absent 代替）与 `SessionDepartureComposition`（`Participants`、`Projections`、`Delivery`、`Coordinator`、`Command`，以及 harness 扩展 `Domain()`、`ComposeDelivery()`、`ComposeSessionDeparture()`），供 T-005 的 harness 与移植测试共用。
- 新增 `SessionDepartureDifferentialTests`（4）、`SessionDepartureParticipantTests`（16）、`SessionDepartureCompositionTests`（3）、`SessionDepartureNoticeProjectionTests`（2），均标 `Category=Unit`。
- 修改 `SessionDepartureHarness.RecordingPositions`：新增 `Refusal`，设置后先登记写入、再抛出，用于差分失败场景；默认不变，表征测试未改。
- 修改 `SessionDepartureStructureTests` 一处过时的 remarks（「生产参与者尚不存在」），断言未改。

旧清理单体、旧入口、`CleanupNotificationStages` 与表征测试均未改动；入口仍走旧路径。

### Why

- **原样表达**：每个参与者沿用旧单体对应步骤的精确条件与调用。
  - 队伍、生物、副本：都按 `StandingOf` 非空判断。
  - 塔与决斗房：精确会话的 `Find`／`SeatedRoom`。采样时把成员登记到 `Affects`，执行时再按旧代码的时点重新查找。
  - 好友、公会：只在 InWorld 时读取。后继会话已在世界中时不读；读取失败只记日志。
  - 专家商店：采样本会话的城镇成员与同区他人，执行时 `CloseOwned`，其余受众按旧 206-227 计算。
- **跨步依赖靠 `Then`**：
  - 塔：离开步提交后，`Then` 一个 sink 步。
  - 副本：攻坚模式先入队，再 `Then` 结束步。入队失败时由 `Failed` 补登结束步并计为失败，保持旧行为「入队失败不阻止结束」。结束后 `Then` 一步，依次交给各 sink 和 `CompleteMemberDeparture`。
  - 决斗房：离座 → 结算 → sink，按计划表的四种结局实现。
- **同区合并**：商店关闭与城镇离场都是 `TownPeerDepartureNotice`，投影按受众合并成一条、按种类排序。因此商店的 ExpertStore 槽位早于城镇的通用槽位，但排序不依赖这一点。
- **嵌套动作的依赖**：嵌套动作类不能访问外层主构造参数，所以动作类显式接收它要用的服务。动作字段同样经过结构测试扫描。
- **已接受的评审提示**：塔、副本、决斗的后续步在持久槽中各开一笔空事务，语义上无害。参与者内没有启动脱离任务：唤醒只写入通道。新增参与者都不调用 `RequireRollback`。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`（含 `--no-incremental` 一次）：0 个警告，0 个错误。
- 新测试 25 例全部通过。`SessionDepartureCharacterizationTests` 11/11、`ReplacedSessionDepartureTests` 2/2 通过。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）：全部通过。
  - Application 1339（1314 + 25）、Protocol 1074、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
  - 结构测试 `Participants_and_their_actions_hold_no_transaction_work_unit_or_outbox` 已覆盖全部生产参与者与动作。
- 三项非 Unit 守护：21 个中 3 个失败，与 `verification/baseline.md` 逐名一致，无新增。
  - 未分类成员：同样 8 个。
  - 原始期限：仅 `CeraShopRuleService.cs:123`。
  - 普查违规持有者：同样 14 个，新参与者未列入。
- `python -B Tool/ProjectReferences/check.py`：Checked 13 production projects and 32 direct project references，通过。
- 组合与登记：`SessionDepartureCompositionTests` 用 `ApplicationModule` 与 `ProtocolModule` 构建 `ServiceCollection`，确认以下三份集合两两相同：
  - 测试组合里的参与者和投影；
  - 生产登记的参与者和投影；
  - 程序集中声明的全部实现。
  - 另外确认每个生产通知类型恰有一个投影，每个槽位和段都在两张表内。

**差分测试结论**（`SessionDepartureDifferentialTests`，两个相同的 `Surround` 世界）：

- 旧路径为 `CommandSelectedSessionCleanup.CleanupAsync` 加 `CleanupNotificationDelivery`（失败时交付 `SelectedSessionCleanupFailure.NotificationPlan`，与断线观察者相同）。新路径为 `ICommandSessionDeparture.DepartAsync`，交付在编排方内部完成。
- 比较三项：
  - 领域效果：选中、运行态、城镇、位置提交与回滚、两座塔的离开与 sink、决斗离座与 sink、大厅、队伍、商店与访客、对话、容器、连接。
  - 按连接的全部登记帧：帧名、顺序组（按出现顺序归一）与组内序号、`OutboundDelivery`、发送结果。
  - 投影的受众与通知（含 `SessionCleanupAnnounced` 内的通知种类与 UserId）。
- notifyOwner 真、假两种情形均完全一致。另有断言确认世界非空：位置已提交、有同区帧；notifyOwner 为真时有本人帧。
- 持久参与者失败的差分（位置持久化先写入再拒绝，真／假各一）：
  - 两边都只回滚这一笔写入（`RolledBack` 为离开者、`Committed` 为空），都报告同一个异常。
  - 其余领域效果、帧、投影完全一致。位置参与者不交出通知，所以 D10 在此情形下没有可见差异，属于符合预期的「无差异」。
- 变异检查（检查后已还原）：
  - 把好友投影的段改为 Guild：4 例全部失败；
  - 把本人投影的段改为 ExpertStoreVisitors：两例 notifyOwner=真 失败；
  - 让决斗大厅参与者不清除就绪：4 例全部失败。
  - 说明差分对段顺序、必达性和领域效果都敏感。

**差分未覆盖、按 D10 预期存在的差异**（只在步骤失败的边角情形出现；正常路径已由差分证明一致）：

1. **塔与副本（IllusionTower、BossTower、DungeonRun 参与者）**：旧代码在步骤内先给 `towerDeparture`／`ended` 赋值再提交，提交失败时仍会把离开交给 sink。新实现中失败步的 `Then` 随回滚丢弃，sink 不会收到未提交的离开。
2. **专家商店、队伍参与者（运行态步中途抛错）**：旧代码保留抛错前已加入计划的通知（商店关闭的部分通知；队伍通知配空收件人）。新实现丢弃失败步交出的全部通知。
3. **决斗房与各 sink 的失败计数**：
   - 旧代码在结算结果不确定时只抛不确定异常，sink 失败只记日志。新实现两者都计入 `SessionDepartureFailure`。
   - 多个 sink 失败时，新实现合成一个异常。
   - 对三条入口而言，「有失败」的判定和处理与旧实现相同，只是聚合内的异常数量可能不同。
4. **位置持久化存在多个实现时**：旧代码中 `SingleOrDefault` 抛错会中断整个清理；新实现只计为该参与者的采样失败。生产用 `TryAdd` 登记，不会出现多个实现。

## Review Round 1

Independent Quick Review（Task Unit 结果快速评审，局部范围）。

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：Task 合同 Revision 1 的 Result（`Outcome: done`）；改动为基准 HEAD `49afb1f34` 之上的未提交工作区改动（22 个修改文件、35 个新文件，见 `git status`）。
- 采用标准：reviewing-work 的 Task Unit 与 Code 参考；治理来源为 plan.md「共享契约」、spec.md RQ-005～RQ-007 与 RQ-009、TaskContract Constraints（D9/D10、9 段顺序／受众／必达性、可重复执行）、SC-3、SC-5。旧语义对照 `SelectCharacterLifecycleServices.cs`（`SelectedSessionCleanupService`）与 `CleanupNotificationStages.cs`。
- 复核运行：`dotnet build Server/86JP.Server.slnx -c Release` 0 警告 0 错误；Lifecycle 全部测试加 `SessionDepartureCharacterizationTests`、`ReplacedSessionDepartureTests` 共 75 例通过；Application `Category=Unit` 1339 例通过；`Tool/ProjectReferences/check.py` 通过。其他测试项目的 Unit 和三项非 Unit 守护没有重跑，以 Result 记录为准。为保持只读，没有重做变异检查。

### 逐项对照结论

- **采样时点**：城镇受众、专家商店的 `standing` 和同区他人都在采样阶段取得，与旧代码在清理开头取值等价。队伍收件人在 `CleanupCharacter` 成功后立即采样，与旧 449-489 相同；Party 槽位于尾步之前，城镇成员尚未撤出。副本 run 在采样阶段读取，早于 Party 槽的队伍清理，满足旧代码「先取 run 再清队伍」的依赖。好友和公会的读取从旧代码的末尾提前到采样阶段；其间其他参与者不改变观察者的在世状态、本会话阶段和关系数据，结果等价。读取失败只记日志，并有单元测试覆盖。
- **专家商店**：本人通知仅在 `NotifiesOwner` 时登记；同区通知要求 `inStoreArea && peers.Count > 0`；访客受众按 `Except(peers)`／`Union(TownPeers(store.Area, owner))` 计算，再过滤店主和不在世的会话，与旧 206-227 逐项一致。投影按受众序列合并，并按种类把商店关闭排在离场之前，与旧 `peerNotices.Insert(0, …)` 的结果相同。
- **决斗房**：离座提交后才 `Then`。有到期结算时，结算成功把 settled 交给 sink；普通失败记日志、交 null、不计失败；取消或结果不确定时交 null 并计失败。sink 逐个执行，失败汇总抛出。四种结局都有单元测试。
- **塔和副本的 `Then` 链**：sink 和 `CompleteMemberDeparture` 只在离开步提交后执行。攻坚入队失败时，由 `Failed` 补登结束步，保持旧行为「入队失败不阻止结束」。已核对所有 sink 实现（塔／决斗投影队列、`DungeonRunDeliveryRegistry`、攻坚 `CompleteMemberDeparture`）：它们只写内存，不依赖当前事务，放进持久槽的空事务内执行没有副作用。`DomainTransactionScope.Begin` 原本就拒绝嵌套，参与者内的服务不会因新增的禁令出现新的失败。
- **参与者结构**：均为主构造参数的单例，动作只携带采样值；构造依赖不含事务、工作单元、发件箱或投影；放在所属领域目录并在各自注册处登记。目前没有生产调用方使用 `ICommandSessionDeparture`，入口仍走旧路径，与合同一致。
- **投影**：9 段与旧 `CleanupNotificationStages` 的段序一一对应。首段有内容时以 Required 开组，之后改为 BestEffort。队伍段沿用 `PartyNotificationStages`；旧代码对 Empty 计划调用它时不产生帧，新实现不调用，结果一致。
- **差分测试强度**：比较按连接的帧名、归一化后的顺序组和组内序号、`OutboundDelivery`、发送结果，以及投影受众和 `SessionCleanupAnnounced` 中的种类与 UserId，能发现顺序、受众和必达性的差异；notifyOwner 真、假两种情形都覆盖。
- **预期差异 1～4**：都只出现在步骤失败的边角情形，且都可归入 plan 共享契约与 RQ-005 已授权的规则「失败步回滚、丢弃本步通知与后续步、失败只计入自身」。正常路径上未发现未授权的可观察行为变更。
- **重复执行**：完整离开后再离开，不产生帧、投影或重复效果；对已被顶替的旧会话离开，后继会话的选中、运行态、城镇、容器和队伍都保持不变，好友、公会和城镇离场也不通知。

### 非阻断的剩余风险（交给 T-005 和最终评审）

1. 差分世界（`Surround`）没有布置以下情形：副本 run 或攻坚 run、婚房、到期结算、店铺不在店主所在区域、多个队伍目录范围。这些情形只有参与者单元测试，或只靠与旧代码的逐行对照。建议在 T-005 移植旧测试时补上至少「店铺不在店主区域」和「攻坚 run 离开」两个经编排方运行的用例。
2. 失败差分选用的位置持久化参与者不交出通知，因此「失败参与者的他人通知不登记」在差分层面没有可见差异，目前依赖 TASK-02 的编排方运行期测试。RQ-007 的「某参与者失败后再离开」情形本单元没有覆盖，需要在 T-005 或最终验证中补齐。
