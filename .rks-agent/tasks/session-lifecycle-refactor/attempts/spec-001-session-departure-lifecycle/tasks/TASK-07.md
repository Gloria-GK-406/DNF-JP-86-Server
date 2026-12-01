# TASK-07 — 收缩与守护

## Task Unit Contract

- Revision: 1
- Outcome and references: 删除旧清理留下的、已无调用方的旁路（命令层工作单元参数、`TrackCleanup` 等）并把命名收敛到离开编排；确认 `CommandHandlerArchitectureTests` 豁免只剩 `ICommandSessionDeparture`；修正现行规则文档中把已删除类型或规则描述为当前规则的语句；复核结构守护与引用检查。覆盖 RQ-010、RQ-011 的收尾部分／AC-010、AC-011；Plan T-007。
- Owned boundary: `Server/src/Dfo.Server.Application/Commands/`（请求上下文与工作单元中只为旧清理存在的成员与命名）、相关注册与测试；现行规则文档中直接描述被删类型或规则的语句：`Document/EventsAndNotifications.md`（会话清理通知段落）、`protocol/game/client-to-server/0x01A5.md`、`protocol/game/server-to-client/NOTI-0x0112.md`、`NOTI-0x016E.md` 中的「当前实现」语句，以及 `Document/` 中其他把运行态服务负责交易失效、`SelectedSessionCleanupService`、`CleanupNotificationStages`、`ICleanupNotificationDelivery` 写成现行规则的语句。不修改 `Document/tasks/`、`Document/outputs/`、`Docs/` 下的历史设计与研究记录（它们是当时的记录，不是现行规则），不修改 `Document/ArchitectureBaseline.md`（根方案阶段 7）。
- Required checks: Release 构建零警告；`Category=Unit` 全绿；三项非 Unit 守护失败身份不多于基线；`python -B Tool/ProjectReferences/check.py`；`git grep` 证明 AC-010 所列旧类型、`TrackCleanup`、`BeginSelectedSessionCleanup(unit)` 形态在 `Server/src` 中无引用，现行规则文档中不再把它们写成当前规则。
- Dependencies: TASK-06
- Result review: required — 文档语句的正确性无法由测试暴露。

## Detailed Plan

1. `git grep` 找出只为旧清理存在的命令层成员（`CommandWorkUnit.TrackCleanup` 及其排空、`CommandRequestContext.BeginSelectedSessionCleanup` 的单元参数与单元分支、`DemandSelectedSessionCleanup` 的单元参数），删除已无调用方的部分；把 `CommandSelectedSessionCleanupCapability` 与请求上下文中的 `SelectedSessionCleanup*` 命名改为离开编排的名称（例如 `CommandSessionDepartureCapability`、`BeginSessionDeparture`），同步注册与测试。只改名与删死代码，不改门禁语义。
2. 确认 `CommandHandlerArchitectureTests` 的豁免表与正反用例只含 `ICommandSessionDeparture`，理由准确。
3. 文档：按文档维护规范（`Document/DocumentationGuidelines.md`）只改现行规则语句，指向新结构（离开编排、参与者登记、通知投影与段顺序表、交易由城镇过渡通知失效）；不写演化过程。阶段 7 才做完整同步，这里只消除错误陈述。
4. 运行全部检查并记录 `git grep` 输出。

## Result

Outcome: done

### Changed

代码（只删死代码与改名，门禁条件不变）：

- `Commands/CommandRequestContext.cs`：`BeginSelectedSessionCleanup(CommandWorkUnit?)` 改为无参的 `BeginSessionDeparture()`，删去单元分支（判定只剩「无进行中离开、无待自结算、`OperationsCompleted`」，与原 `unit is null` 分支一致）；`DemandSelectedSessionCleanup(invocation, unit)` 改为 `DemandSessionDeparture(invocation)`；`DemandSelectedSessionCleanupLifetime`／`EndSelectedSessionCleanup`／字段与属性 `SelectedSessionCleanup` 改为 `DemandSessionDepartureLifetime`／`EndSessionDeparture`／`sessionDeparture`／`SessionDeparture`。只为单元分支存在的 `activeUnit`、`AttachUnit` 删除，`EndUnit` 只复位 `unitOpen`。异常文本随名称改为 session departure。
- `Commands/ICommandWorkUnits.cs`：删除 `TrackCleanup`、清理任务列表与 `EndActionAsync` 的排空，以及只供清理门禁使用的 `IsInAction`／`BeginAction`；`Transactions/CommandWorkUnits.cs` 去掉两处 `BeginAction()` 与 `EndActionAsync()` 调用。
- 能力枚举 `CommandSelectedSessionCleanupCapability` 改名为 `CommandSessionDepartureCapability`（取值 `None`、`SelectedSessionLifecycle` 不变），注册记录与派发扩展的参数／属性 `SelectedSessionCleanup` 改为 `SessionDeparture`；同步 `CommandBus`、`CommandHandlerRegistry`、`CommandDispatchingExtensions`、`ICommandSessionDeparture`（调用新名）、三处协议注册（选角、回选、改名卡）与 4 个测试文件。
- `CommandHandlerArchitectureTests`：核对后无需改动。离开相关豁免与正例只有 `ICommandSessionDeparture`，理由为「只执行已批准入口的固定精确会话离开，不授正常工作、通用恢复或事务」；反例含 `SessionDepartureCoordinator`、`ISessionDepartureNoticeDelivery`。TASK-05 留下的 `AntonRaidSquadProjection`、`IOutboundOrdering` 两项仍由 `AntonRaidCommand`、`GamePartyTransitionCommandHandler`、`PartyProtocolCommands` 等命令处理器注入，与离开无关，保留。

文档（只改把已删除类型或规则写成现行规则的语句）：

- `Document/EventsAndNotifications.md`：会话清理通知段改写为新结构，包括 `SessionDepartureCoordinator` 编排、`ISessionDepartureParticipant` 登记与 `SessionDepartureSlots.Ordered` 槽位顺序、持久槽由编排器单独开启事务且不加入调用方事务、领域离开通知加 `SessionDepartureNoticeProjection<T>` 投影、`SessionDepartureNoticeSegments.Ordered` 段顺序（XO-5／DR-10、XO-6 保留）、三个入口经 `ICommandSessionDeparture.DepartAsync`、失败与取消语义。属主连接豁免的出处由已删除的清理计划改为 `SessionDepartureOwnerNotice`。
- `Document/PvpDuel.md`：决斗离场入口由已删除的 `SelectCharacterLifecycleServices.DepartRoomAsync` 改为 `PvpRoomDepartureParticipant`。
- `protocol/game/client-to-server/0x01A5.md`、`protocol/game/server-to-client/NOTI-0x016E.md`、`NOTI-0x0112.md`：「当前实现」中的 `SelectedSessionCleanupService`、`CleanupNotificationDelivery`、`ConversationDepartureNotices`、`FriendDepartureNotices`、清理计划 `FriendDeparture` 改为 `ConversationDepartureParticipant`／`FriendDepartureParticipant` 加对话段／好友段投影；三处已改名的测试链接 `CleanupNotificationDeliveryTests` 改为 `SessionDeparture/SessionDepartureStageDeliveryTests`。
- 交易失效：在 `Document/`（不含 tasks、outputs、ArchitectureBaseline）与 `protocol/` 中检索 `交易`／`PlayerTrade`／`OnlineCharacterRuntime` 与失效、跨区、离城、扫描的组合，未发现把运行态服务写成交易失效负责方的现行语句，因此无需修改。

### Why

TASK-05 之后，离开不再进入单元 action，`TrackCleanup` 与单元分支已无调用方；按 RQ-010 删除这条旁路，并把仍在使用的门禁命名收敛到离开编排。文档只修正把已删类型写成现行规则的错误陈述，完整同步（含 `ArchitectureBaseline.md` C12 行）留给根方案阶段 7。

未纳入本单元的残留（属于阶段 7 或不在边界内）：`Document/ArchitectureBaseline.md:52` 仍列 `SelectedSessionCleanupService`、`CleanupNotificationStages`，合同已排除。`Document/AntonRaidDesign.md` 的设计文字带有 `SelectCharacterLifecycleServices.cs#L175/L178` 行号链接，属于设计记录而非已删类型。`protocol/game/server-to-client/NOTI-0x0009.md:216` 只提到旧测试名 `CleanupNotificationDeliveryTests`。请求属性 `DisconnectedLifecycleCleanup` 表示断线生命周期身份，不属于 `SelectedSessionCleanup*` 命名，保留。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`：0 个警告，0 个错误。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`：全部通过（Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）。
- 三项非 Unit 守护：21 个中 3 个失败，失败身份与 `verification/baseline.md` 逐条一致。未分类成员为同样 8 个（`EntryService` 2 个、`PartyService` 远古／地狱兴趣各 3 个）；原始期限只有 `CeraShopRuleService.cs:123`；违规持有者为同样 14 个。
- `python -B Tool/ProjectReferences/check.py`：Checked 13 production projects and 32 direct project references（exit 0）。
- `git grep -n "SelectedSessionCleanupService\|ISelectedSessionCleanupDomainService\|ICommandSelectedSessionCleanup\|SelectedSessionCleanupNotificationPlan\|SelectedSessionCleanupFailure\|ICleanupNotificationDelivery\|CleanupNotificationStages\|TrackCleanup" -- Server/src Document/*.md protocol`：

  ```
  Document/ArchitectureBaseline.md:52:| C12 | ... | `GameSelectCharacterCommand`、`SelectedSessionCleanupService`、`CleanupNotificationStages` | confirmed | ... |
  ```

  只剩合同排除的 `ArchitectureBaseline.md`（阶段 7）。
- `git grep -n "BeginSelectedSessionCleanup\|DemandSelectedSessionCleanup\|EndSelectedSessionCleanup\|CommandSelectedSessionCleanupCapability\|CleanupNotificationDelivery\|SettleStepAsync" -- Server`：无输出。
- `git grep -n RegisterAfterCommit -- Server/src/Dfo.Server.Application/Sessions Server/src/Dfo.Server.Application/Pvp Server/src/Dfo.Server.Protocol/Game/SessionDeparture`：无输出。

## Review Round 1

Independent Quick Review（Task Unit 结果快速评审，局部范围）。

```yaml
kind: rks-review
verdict: changes_required
```

- 评审对象：TASK-07 合同 Revision 1、Result（execution round 1），以及主代理在 Result 之后补改的 `Document/AntonRaidDesign.md` 两处链接与 `NOTI-0x0009.md` 测试名；所有改动为基准 HEAD `9d5a67317` 之上的未提交改动（`git diff HEAD`，21 个文件）。
- 适用准则：reviewing-work Task Unit + Code + Deliverable；治理来源为 spec RQ-010／RQ-011、AGENTS.md「简单约定」、`Document/DocumentationGuidelines.md`。

### 发现

1. **（阻塞）`protocol/game/server-to-client/NOTI-0x016E.md:77` 的「本仓实现」仍写着断线、回选人、选角顶替「经 `ConversationDepartureNotices` 发出」。** 这个类型已从 `Server/` 删除（`git grep ConversationDepartureNotices -- Server` 无输出），而该文件在本单元的负责范围内。同一文件第 85–86 行已经改成新结构，所以第 77 行和下文自相矛盾，也不满足合同「现行规则文档不再把已删类型写成当前规则」的要求。Result 的 `git grep` 清单漏了这个名字，所以没有发现。**最小修正：** 把这一句改成「断线、回选人、选角顶替经离开交付的对话段 `ConversationDepartureNoticeProjection` 发出」或等价表述，并把 `ConversationDepartureNotices`、`FriendDepartureNotices` 加入 grep 复核清单。
2. （非阻塞，建议）`Document/PvpDuel.md` 写的是 `PvpRoomDepartureParticipant` 调 `Depart`，实际调用是 `IPvpRoomDomainService.DepartAsync`（`PvpRoomDepartureParticipant.cs:43`）。这个方法名沿用了旧文，可以顺手改正。

### 已核实（无问题）

- 代码只删了死代码并改名，门禁语义没有变。`BeginSessionDeparture()` 的判定等同于原来 `unit is null` 分支：无进行中离开、无待自结算、`OperationsCompleted`。唯一调用方 `CommandSessionDeparture` 原本就传 `null`。删去的 `activeUnit`、`AttachUnit`、`IsInAction`、`BeginAction`、`TrackCleanup`、`EndActionAsync` 在 `Server/` 中已无残留引用。`EndActionAsync` 只在存在清理任务时报错和等待，删去后对 action 路径没有影响。`DemandSessionDepartureLifetime` 的条件和注册校验 `CommandHandlerRegistry` 只改了名称与异常文本。
- `CommandHandlerArchitectureTests` 中与离开相关的豁免只有 `ICommandSessionDeparture`，反例包含 `SessionDepartureCoordinator` 和 `ISessionDepartureNoticeDelivery`。
- `EventsAndNotifications.md` 新段落逐句对照了 `SessionDepartureCoordinator.cs`、`SessionDepartureSlots.cs`、`SessionDepartureNoticeSegments.cs` 和 `SessionDepartureNoticeDelivery.cs`。段顺序、属主段 Required 而其后 BestEffort、持久槽由编排器单独开启事务、拒绝在调用方事务内运行、取消 token 只作用于交付、`SessionDepartureFailure` 在交付后汇总，这些都与代码一致。队伍投影的注释保留了 XO-6。`SessionDepartureOwnerNotice` 带着属主自己的 `ConnectionId`（`ExpertStoreDepartureParticipant.cs:39`）。三个入口都注入了 `ICommandSessionDeparture`。
- `NOTI-0x0112.md`（`FriendDepartureParticipant` 读取失败时记 Warning、`OnlineUserConnectionObserver` 断线入口）、`0x01A5.md`、`AntonRaidDesign.md`（`RaidLease` 槽位在 `Party` 之前）和 `NOTI-0x0009.md` 的陈述，以及引用的类型、文件和测试名都存在。脚本检查了 `Document/` 与 `protocol/` 中的链接，没有因本 Spec 删除文件而失效的。
- 没有越界改动：`Docs/`、`Document/tasks/`、`Document/outputs/` 和 `Document/ArchitectureBaseline.md` 都未改。文档没有写入演化过程。
- 复跑结果：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental` 为 0 个警告、0 个错误；`Category=Unit` 全部通过（Application 1374、Protocol 1089、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1）。三项非 Unit 守护和 `check.py` 没有复跑，以 Result 记录为准。

## Review Round 2

Independent Quick Review，复审 Round 1 的发现以及修正可能带来的直接回归。

```yaml
kind: rks-review
verdict: approved
```

- 发现 1 已解决。`NOTI-0x016E.md:77` 现在写的是「经会话离开对话段的 `ConversationDepartureNoticeProjection` 发出」，与第 85–86 行和 `SessionDepartureNoticeSegments.Conversation` 一致。新增链接指向 `Server/src/Dfo.Server.Protocol/Game/OneToOneChat/ConversationDepartureNoticeProjection.cs`，文件存在。
- 发现 2 已解决。`PvpDuel.md` 改为 `DepartAsync`，与 `PvpRoomDepartureParticipant.cs:43` 一致。
- 没有直接回归。`git grep "ConversationDepartureNotices\b\|FriendDepartureNotices\b" -- 'Document/*.md' protocol Server/src` 无输出。改动文件仍是 21 个，没有触及排除目录，代码部分没有变化，所以沿用 Round 1 的构建和 Unit 测试结果。
