---
kind: rks-plan
spec:
  path: ./spec.md
mode: task-units
state: ready
---

# Implementation Plan: 副本离开经单一触发点

## Planning Choice

执行配置带 `attention_review: on-drift`，所以采用 task-units 模式。后续单元的细节取决于前面单元的产出，具体是两处：

- 表征测试用哪个夹具，决定迁移单元要守住的观测点；
- 编排机制的实际接口，决定十条路径的改法。

本 Plan 只定路线、共享契约与拆分方式。各单元的细节等到快要执行时，再写进对应的 Task 文件。

## Approach and Shared Decisions

路线：表征 → 扩展（新机制空跑）→ 迁移 L1～L4 → 迁移 L5～L9 → 迁移 L10 并删除 sink → 收缩登记表契约。每个单元都以同一组表征测试把关。

### 层次与位置（后续单元依赖，现在定下）

三种共享收尾都属于协议层的投递或展示：

- 登记表是协议的冻结受众；
- Buff 清除帧是协议消息；
- 卡牌展示由协议的卡牌生产者负责。

域内离场（释放、生命周期记录）仍留在 Application。因此只有触发点契约放在 Abstractions，编排方、参与者契约与顺序表都放在 Protocol。L10 在 Application 中经 Abstractions 契约调用触发点，与 spec-001 的 `ISessionDepartureNoticeDelivery` 是同一方向：Application 调用 Protocol 实现的契约，无需新增项目引用。

- **触发点契约**：放在 `Dfo.Server.Abstractions/World/DungeonDeparture.cs`，命名空间 `Dfo.Server.Abstractions.World`。
  - `DungeonDepartureReason` 枚举：值即 Spec Definitions 所列的十个原因。
  - `DungeonDepartingMember(CharacterId Character, SelectedSessionIdentity? Session, bool Ended)`。
  - `DungeonDeparture(DungeonRunId Run, DungeonDepartureReason Reason, DungeonRunState? Snapshot, IReadOnlyList<DungeonDepartingMember> Members)`。
  - `IDungeonDepartureTrigger { ValueTask DepartAsync(DungeonDeparture departure, CancellationToken cancellationToken); }`。
  - 名称不带 DomainService，表明它不是领域服务。
- **编排方与参与者契约**：放在 `Dfo.Server.Protocol/Game/Dungeons/Departure/`，命名空间 `Dfo.Server.Protocol.Game.Dungeons.Departure`，全部为 internal。
  - `IDungeonDepartureParticipant { DungeonDepartureSlot Slot { get; } ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken ct); }`。适用范围（原因集合、成员筛选）由参与者自己声明在代码里。
  - `IDungeonDepartureContext { void Send(SelectedSessionIdentity session, IReadOnlyList<IGameServerMessage> frames); }`。上下文不提供事务、工作单元或发件箱。
  - `DungeonDepartureSlots`：唯一的顺序表，依次为 `Presentation`（读取冻结受众）、`General`（无依赖）、`DeliveryAudience`（登记表移除，必须最后执行）。槽位按引用比较；未知槽位在编排方构造时被拒绝。
  - `DungeonDepartureCoordinator : IDungeonDepartureTrigger`，以单例登记。按槽位顺序执行每个参与者；某参与者成功后，才把它交出的帧按交出顺序经 `IGameCommandOutbox.RegisterExplicitAsync(session.ConnectionId, new(frames, []))` 登记，这与 `ClearAsync` 现行的登记方式一致。参与者失败时，丢弃其帧、记 Warning 日志并继续。全部执行完后，单个失败原样抛出，多个失败合并为 `AggregateException` 抛出。编排方不持可变状态，构造依赖只有参与者集合、发件箱与日志。
  - 登记扩展方法 `AddDungeonDepartureParticipant<T>()`，供各切片在自己的注册处调用。
- **三个参与者**：
  - Buff：放在 `Game/CharacterBuffs`，槽位 `Presentation`。原因限于 `PartyReturn`、`GiveUp`、`PartyLeave`、`ReturnTimer`、`NewRun`、`ReturnToSelection`。快照非空时，对满足「已结束、有会话、会话在世」的成员交出清除帧；其中 `ReturnTimer`、`NewRun`、`ReturnToSelection` 三个原因的现状对象取自冻结受众，所以另要求会话在 `registry.Find(run)` 中；`PartyReturn`、`GiveUp`、`PartyLeave` 的现状对象是路径给出的当前会话，不做此检查。
    - 帧由 `DungeonBuffProjection.ClearFrames(run, character)` 这个纯函数给出。迁移期间 `ClearAsync` 改为在它之上实现，T-006 删除。
  - 卡牌：放在 `Game/CardReward`，槽位 `General`。原因限于 `PartyReturn`、`GiveUp`、`ReturnTimer`。对全部成员调用 `IDungeonCardPresentationControl.Cancel`，不论是否已结束。
  - 登记表：放在 `Game/Dungeons`，槽位 `DeliveryAudience`，对全部原因执行。成员筛选：原因为 `ReturnTimer` 或 `AntonRaidMember` 时取全部成员，其余原因只取已结束成员。对筛出的成员调用 `RemoveParticipant`。
- **各路径的调用方式**（成员事实按 Spec 收尾矩阵给出，不另造原因）：
  - L1：成员为回城成员（`Ended` = 在结束集合中），加上结束集合中不在回城成员内的角色（会话取冻结受众中的会话或空，`Ended=true`）。在结束单元返回后、`!runEnded` 提前返回之前调用；快照取 `currentRun`。删除单元前的卡牌循环与之后的 Buff 循环。
  - L2：成员为放弃者（`Ended=gaveUp.Ended`），在单元返回后调用。删除单元前的卡牌取消。
  - L3：在原条件成立时调用，成员为离队者，`Ended=true`。
  - L4：在 `ended` 非空时调用，成员为冻结受众全部会话（`Ended` = 属于结束参与者），快照取 `ended`。
  - L5：按前一 run 分组，各调用一次，`Ended=true`，快照取 `previous`。
  - L6：`RollbackEntry` 改为异步，在中止成功后调用，成员取参与者角色，会话为空，`Ended=true`，快照为空。七个调用点相应 `await`。
  - L7：成员为已结束角色（会话取冻结受众中的会话或空，`Ended=true`），快照取 `currentRun`。
  - L8：成员为离场者（`Ended` = 离场单元执行并返回 true），快照取离场前的 `runDeparture.Find(departure.Run)`。
  - L9：单元成功后调用，成员为离场者，`Ended=true`。
  - L10：会话离开参与者的后继步骤中调用，原因 `SessionDeparture`，快照取采样到的 run；随后照旧完成安图恩成员离场。
- **观测点**：表征测试（T-001）用以下三个观测点，迁移单元不得移除：
  - `DungeonRunDeliveryRegistry` 这个具体类型，名称、命名空间与 DI 登记都保持不变；
  - `IDungeonCardPresentationControl`，可用记录型装饰替换；
  - 出站帧。

## Work and Dependencies

| T | 产出 | 覆盖 | 依赖 | 拆分理由 |
|---|---|---|---|---|
| T-001 | 表征测试：Spec 收尾矩阵 30 格，加 L1、L4、L5 的成员粒度与 Buff 帧位置；在 Spec baseline 代码上通过 | RQ-001 | — | 先固定行为，后续每步才有可失败的检查 |
| T-002 | 触发点契约、编排方、顺序表、三个参与者及其登记（新机制空跑，无路径调用）；结构测试（禁止注入，含反例与非空扫描；未知槽位被拒；编排方不依赖具体功能）与编排方测试（槽位顺序与冻结受众先读、快照为空、失败注入、重复触发） | RQ-003、RQ-004、RQ-005 | T-001 | 机制可独立测试，不触碰现有路径 |
| T-003 | L1～L4 改调触发点，删除其中的直接收尾调用 | RQ-002、RQ-008 | T-002 | 同一命令处理器（EPLP、放弃、离队）与回城计时，共用驱动与表征 |
| T-004 | L5～L9 改调触发点，删除其中的直接收尾调用；`RollbackEntry` 改为异步 | RQ-002、RQ-008 | T-002 | 入场、选本、安图恩、守护祭坛各自独立，与 T-003 互不依赖 |
| T-005 | L10 改调触发点；删除 `IDungeonRunParticipantDepartureSink`；把 sink 替身改为触发点替身并保持等价断言 | RQ-006、RQ-007（sink 部分） | T-002 | 跨到 Application 与会话离开测试组合，单独把关 |
| T-006 | 收缩：删除 `IDungeonRunProjectionDomainService` 与登记表的 `ParticipantDeparted`、`ClearAsync`；Protocol 消费方与测试改用登记表类型；写入口表分类更新；`git grep` 证据 | RQ-002、RQ-007 | T-003、T-004、T-005 | 最后统一删除，保证没有残留调用方 |

依赖与执行顺序：T-001 拆成两个单元，即 TASK-01（经生产容器驱动的 L1、L2、L3、L5、L7、L10）与 TASK-02（L4、L6、L8、L9，需各自的驱动或命令）；随后依次执行 TASK-03（T-002）、TASK-04（T-003）、TASK-05（T-004）、TASK-06（T-005）、TASK-07（T-006）。T-003 与 T-004 互相独立，但顺序执行，以免同一批测试辅助类发生冲突。

## Verification

- 每个 Task 都要满足：Release 构建 0 警告；相关测试类通过；表征测试类（T-001 产物）通过。
- TASK-04 到 TASK-07 每个单元结束时，都跑完整的 `Category=Unit`。
- 完成时：
  - 按 Spec AC-008 与 `verification/baseline.md` 对照构建、Unit、三项守护、PVF 组与引用检查的结果；
  - 用 `git grep` 证明 AC-002、AC-006；
  - 结果写入 `verification/completion-evidence.md`。

## Next Planning Boundary

下一个单元是 TASK-01。TASK-02 的驱动方式要等 TASK-01 确定夹具与 Buff 帧的建立方式（公会 Buff 副本或巨龙卡）之后再细化。TASK-03 之后的单元以本 Plan 的共享契约为准。
