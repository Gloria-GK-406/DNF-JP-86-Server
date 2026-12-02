# TASK-01 — 副本离场收尾表征（生产容器：L1、L2、L3、L7、L10）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，在 Spec baseline 代码上固定 L1 EPLP 离开、L2 放弃、L3 副本中离队、L7 回村、L10 会话离开（断线）五条路径的共享收尾矩阵。矩阵各格含义见 Spec「现状收尾矩阵」：登记表移除、Buff 清除及其帧位置、卡牌取消，「不执行」格也要断言。覆盖 RQ-001／AC-001 中这五行；Plan T-001。
- Owned boundary: 只新增或修改 `Server/tests/` 下的测试与测试支撑文件，不改生产代码。允许给 `DungeonDepartureProtocolCharacterizationTests.TwoMemberRun` 加可选参数（例如进入时配置 layout、替换卡牌控制），但不得改动既有用例的断言。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 零警告；
  - 新测试类在当前代码（Spec baseline + 本 Task）上全部通过；
  - `DungeonDepartureProtocolCharacterizationTests` 原有用例仍全部通过；
  - `dotnet test Server/86JP.Server.slnx -c Release --filter 'Category=Unit'` 全绿。
- Result review: required — 后续每个迁移单元都只靠这些测试把关行为。覆盖缺格或断言过弱时，回归会一路漏到最终评审，而测试本身暴露不了自己的缺口。

## Detailed Plan

### 夹具与观测点

在 `Server/tests/Dfo.Server.Application.Tests/World/` 下新增 `DungeonDepartureFinishCharacterizationTests.cs`，标 `[Trait("Category", "Unit")]`。复用 `DungeonDepartureProtocolCharacterizationTests.TwoMemberRun`：它是生产容器，含真实的队伍、run、投递登记表、发件箱与编码器，并经 `WireAsync` 走真实分发。按需扩展以下能力：

- **进入时配置 layout**：沿用 `CharacterDeathProtocolLifecycleTests.Enter` 已有的 `configure` 参数，把 run 设为带公会 Buff 的公会副本，即 `Mode = new DungeonRunMode.GuildDungeon(...) { PartyBuffId = <某 id> }`。构造方式以代码为准；若公会副本模式要求的前置条件过多，可改用 `GiantDragonCardsAtEntry` 给离开者设一张生效巨龙卡，并在结果中说明采用了哪种方式。另需一个不带 Buff 的普通 run，作为「Buff 条件不满足时不发帧」的对照。
- **卡牌取消观测**：用 `ShopFixture` 的服务配置，以记录型装饰替换 `IDungeonCardPresentationControl`。装饰记录 `Cancel(character, run)`，其余调用转给原实现。迁移后卡牌参与者仍经该接口调用，所以这个观测点能跨迁移保留。
- **登记表观测**：`run.Deliveries.Find(runId)`，即 `DungeonRunDeliveryRegistry` 具体类型。
- **Buff 帧观测**：`run.Sequence()` 中的 Buff 帧类型。`CharacterBuffRemoved` 与 `CharacterDungeonBuffs` 的类型码以编码器为准，写成常量。

### 用例：每条路径各一组，断言矩阵中该行全部三格

- **L1 EPLP 离开**（队长 `Eplp [1,2]`，两人 run）：
  - 带 Buff 的 run：两名成员都收到 Buff 清除帧，且位于双方的 `Eplp` 应答帧之前，帧序以完整 `Sequence()` 断言；两人都被移出登记表；卡牌取消记录恰为两名成员各一次，run 对应正确。
  - 普通 run：没有 Buff 帧，登记移除与卡牌取消同上。
- **L2 放弃**（成员放弃、队长放弃两种）：
  - 带 Buff 时：放弃者收到 Buff 帧，位于组队投影与放弃应答之前；放弃者被移出登记表，留下者仍在；卡牌取消只记录放弃者。
  - 普通 run：无 Buff 帧。
- **L3 副本中离队**：离队者收到 Buff 帧（带 Buff 时），位于组队投影之前；离队者被移出登记表；没有卡牌取消。
- **L7 回村**：沿用现有用例「同时持有入场意图与 run」的可达构造。带 Buff 时，两名成员收到 Buff 帧，位于 `BackToVillage` 应答之前；两人都被移出登记表；没有卡牌取消。
- **L10 断线**（成员断线、队长断线）：即使是带 Buff 的 run，也没有任何 Buff 帧；离开者被移出登记表；没有卡牌取消。

### 不可达格

L1 的两种边角（结束单元未释放发起者、释放集合为空）无法经入口构造。在测试类注释中注明，留给 TASK-04 的参与者／驱动层测试覆盖迁移后的规则。

### 执行顺序

1. 先读 `DungeonDepartureProtocolCharacterizationTests`、`CharacterDeathFailureBoundaryTests.Enter`、`ShopFixture`，确认服务替换方式与帧类型码。
2. 写 L1 带 Buff 一例并跑通（验证 Buff 帧确实出现）。
3. 扩展到其余用例。
4. 最后跑 Required checks。

## Result

Outcome: done

### Changed

- 新增 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureFinishCharacterizationTests.cs`（`[Trait("Category", "Unit")]`，14 个用例）。
- 修改 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureProtocolCharacterizationTests.cs`：`TwoMemberRun.EnterAsync` 增加两个可选参数 `layout`（按队长、成员角色 ID 塑形入场 layout，经 `CharacterDeathProtocolLifecycleTests.Enter` 的 `configure` 传入）与 `services`（生产注册之后追加的容器替换）。既有用例与断言未改。

用例与覆盖的矩阵格（每例都断言该行全部三格，帧位置以完整 `Sequence()` 断言）：

| 用例 | 参数 | 登记表 | Buff（帧位置） | 卡牌 |
|---|---|---|---|---|
| `L1_eplp_leave_removes_both_clears_ended_members_before_the_peer_decision_and_cancels_both_cards` | Buff ∈ {None, Guild} | 两人均移除（`Find` 为空） | Guild：双方各 `BuffRemoved`+`DungeonBuffs`，位于同伴 `Eplp`（XO-2）与队长 `Eplp` 之前；None：无 Buff 帧 | 恰为 `Cancel(队长, run)`、`Cancel(成员, run)` 各一次 |
| `L2_give_up_removes_and_clears_only_the_giver_before_the_party_update_and_cancels_only_its_card` | Buff ∈ {None, Guild} × 成员/队长放弃 | 只剩留下者 | Guild：仅放弃者两帧，位于组队投影与 `GiveUp` 应答之前；None：无 | 恰为放弃者一次 |
| `L3_leaving_the_party_in_a_run_removes_and_clears_the_leaver_before_the_party_update_without_a_card_cancel` | Buff ∈ {None, Guild} × 成员/队长离队 | 只剩留下者 | Guild：仅离队者两帧，位于组队投影之前；None：无 | 不执行（无任何调用） |
| `L7_back_to_village_removes_both_and_clears_ended_members_before_the_ack_without_a_card_cancel` | Buff ∈ {None, Guild} | 两人均移除 | Guild：双方各两帧，位于 `BackToVillage` 应答之前；None：无 | 不执行 |
| `L10_disconnecting_removes_only_the_leaver_and_neither_clears_a_buff_nor_cancels_a_card` | Buff = Guild × 成员/队长断线 | 只剩留下者 | 不执行（带 Buff 的 run 也无 Buff 帧；序列仅为留下者的组队更新） | 不执行 |

观测点：`run.Deliveries.Find(runId)`（`DungeonRunDeliveryRegistry` 具体类型）；`CardRecorder` 以记录型装饰替换 `IDungeonCardPresentationControl` 的最后一条注册，记录 `Cancel`／`ScheduleAfterSettlement`／`ScheduleAutoFlip` 并转发给原注册（工厂、实例或类型三种都能解析）；`Sequence()` 中 Buff 帧类型常量 `BuffRemoved = 0x01E9`、`DungeonBuffs = 0x01EA`（`ServerMessageType.GameCharacterBuffRemoved`／`GameCharacterDungeonBuffs`）。未引用 `IDungeonRunProjectionDomainService`、`IDungeonRunParticipantDepartureSink`、`DungeonBuffProjection`。

### Why

- **带 Buff 的 run 用公会副本**：`layout with { Mode = new DungeonRunMode.GuildDungeon(new(new GuildId(1), 1, GuildDungeonPeriod.At(UnixEpoch))) { PartyBuffId = 2400017 } }`。先跑通后确认 Buff 帧确实出现在各路径。曾试 `GiantDragonCardsAtEntry` 给成员设生效巨龙卡，但入场提交（`EntryCommit.PrepareAsync`）会核对 store 内待消耗的巨龙卡，直接塑形 layout 抛出 "Dungeon entry changed before commit."；要合法得到需先通关一次巨龙副本，故放弃该变体，在测试类注释说明。
- 普通 run（`Buff.None`）作为「Buff 条件不满足不发帧」的对照，覆盖 L1、L2、L3、L7；L10 的普通 run 已由 `DungeonDepartureProtocolCharacterizationTests.Disconnecting_*` 固定，这里只测带 Buff 的 run 以钉住「不执行」。
- 卡牌断言用完整调用列表（含其他操作）而不是只数 `Cancel`，这样迁移若多出或少掉调用都会失败。

### 不可达格

L1 的两种边角（结束单元释放了他人但未释放发起者、释放集合为空）无法经入口构造，已在测试类 `<remarks>` 中注明，留给 TASK-04 的参与者／驱动层测试覆盖迁移后的规则。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`：已成功生成，0 个警告，0 个错误。
- `dotnet test Server/tests/Dfo.Server.Application.Tests/... --filter 'FullyQualifiedName~DungeonDepartureFinishCharacterizationTests|FullyQualifiedName~DungeonDepartureProtocolCharacterizationTests'`：已通过，25/25（新 14 + 原 11）。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`：全部「已通过!」—— Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1089、Application 1388，失败 0。

### Remaining

- 巨龙卡这一 Buff 来源（以及成员粒度上「只有部分成员有 Buff」的差异）未在本表征中覆盖；它属于 `ClearAsync` 内部条件，不是离场矩阵格。若评审要求，可在 TASK-02 的 Buff 参与者测试中补。

## Result Review

Independent Quick Review — 第 1 轮（评审对象：Contract Revision 1 的第 1 次执行结果，未提交工作区，基于 HEAD `a02fffdfd`）

```yaml
kind: rks-review
verdict: approved
```

- 范围：Task Unit 快速评审（reviewing-work：task-unit + code 局部准则）。只判断本单元是否按合同固定 L1、L2、L3、L7、L10 五行，以及有无明显缺陷；不对整个 Spec 做完成性判定。
- 评审对象：新增 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureFinishCharacterizationTests.cs`；`DungeonDepartureProtocolCharacterizationTests.cs` 的 `git diff`（+12／−3）。
- 依据：TASK-01 合同；spec.md「现状收尾矩阵」L1／L2／L3／L7／L10、RQ-001／AC-001、Constraints 末条；plan.md「观测点」。对照的生产代码：`GamePartyTransitionCommandHandler.cs`（L1 第 235～266 行，L2 第 386～403 行）、`.Stages.cs`（L3 第 490～497 行）、`DungeonSelectionCommandPhases.cs`（L7 第 98～113 行）、`DungeonRunDepartureParticipant.cs`（L10）、`DungeonBuffProjection.ClearAsync`、`DungeonRunDeliveryRegistry`、`CardRewardRegistration`。
- 复核：评审者重跑 `dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter '…Finish…|…Protocol…'`，结果为「已通过 25／25」；`dotnet build Server/86JP.Server.slnx -c Release` 结果为 0 个警告、0 个错误。全量 `Category=Unit` 沿用执行者的记录，评审者未重跑。

### 逐项结论

1. **矩阵格与断言强度**：五行共 15 格全部有断言，「不执行」格（L3／L7／L10 卡牌，L10 Buff）用 `Assert.Empty(cards.Calls)`、完整帧序列断言。
   - **登记表**：L2／L3／L10 断言留下者恰为 `[Session(remaining)]`，L1／L7 断言为空，能抓住漏删和删错对象。登记表除各路径显式移除外没有其他清理途径（已 grep 确认），所以 L1／L7 的「为空」不会因为别处兜底而空过。
   - **Buff**：帧位置用完整 `Sequence()` 断言，能抓住错对象、错顺序和漏发。L7 的 Guild 用例还间接守住了 Spec 的槽位依赖：Buff 必须先读冻结受众，再移除登记。迁移后如果顺序颠倒，L7 不会再发 Buff 帧，测试会失败。
   - **卡牌**：断言完整调用列表，并核对 runId，能抓住漏取消、多取消和错 run。
2. **观测点**：新文件只依赖 `DungeonRunDeliveryRegistry.Find`、`IDungeonCardPresentationControl` 装饰、出站帧，以及帧类型常量 `0x01E9`／`0x01EA`（已与 `ServerMessageType` 核对）。没有引用 `IDungeonRunProjectionDomainService`、`IDungeonRunParticipantDepartureSink`、`DungeonBuffProjection`。`using Dfo.Server.Abstractions.Networking` 是为 `INetworkConnectionLifecycleDispatcher` 引入的，迁移后仍然有效。生产环境以工厂把 `IDungeonCardPresentationControl` 转发到 `DungeonCardPresentationCoordinator` 单例；`CardRecorder` 走 `ImplementationFactory` 分支，所以装饰后仍转发到同一个实例。
3. **既有测试改动**：diff 只是给 `TwoMemberRun.EnterAsync` 加了两个可选参数，并在 ShopFixture 配置里追加 `services?.Invoke`。既有调用（`EnterAsync()`、`EnterAsync(party: false)`）和既有断言都没有变化。
4. **偏离**：
   - 只用公会 Buff：合同明确允许二选一，可以接受。Buff 的来源条件属于 `ClearAsync` 内部，不是矩阵格。
   - L10 只测带 Buff 的 run：卡牌和登记表两格与 Buff 无关，带 Buff 的 run 是对「Buff 不执行」更强的检验；普通 run 已由既有 `Disconnecting_*` 用例固定。可以接受。
   - 关于 L5：Plan 的拆分说明把 L5 归入 TASK-01，但合同 Revision 1 与 TASK-02 合同都把 L5 归入 TASK-02，所以本单元没有漏格。

### 必改点

无。

### 建议（非阻断，交控制器处置）

- **S1（覆盖缺口，建议放在 TASK-03 处理）**：巨龙卡 Buff 分支目前没有离场层面的测试。Plan 会把 `DungeonBuffProjection.ClearAsync` 搬进 Buff 参与者，被搬动的代码包括巨龙卡分支、`drawn.ClearCardId == card` 时追加 `CharacterBuffAdded` 的子分支，以及 L7 的「公会 Buff 或有巨龙卡」前置条件。既有 `GiantDragonBuffProjectionTests` 只测 `GiantDragonEntry`／`GiantDragonClear`，不测离场时的清除。建议在 TASK-03（T-002）的 Buff 参与者测试中，用直接构造的 run 快照（`GiantDragonCardsAtEntry` 只给一名成员）补两个用例：一是只有持卡成员收到帧，二是帧的内容。这样可以绕开入场核对。执行者在 Remaining 里提议放进 TASK-02，但参与者层的测试更便宜，也更贴近被搬动的代码。
- **S2**：L1／L7 断言登记表为空之前，没有先断言登记表原本含两人。如果以后夹具改动导致没有登记，测试会空过。建议在 `EnterAsync(Buff, …)` 返回前加一句 `Assert.Equal([Leader, Member], run.Deliveries.Find(run.RunId))`，只加在新文件里。
- **S3**：L2 中 `gaveUp.Ended == false` 这一支在单一执行器线程上不可达：`runs.Find` 之后紧接着就调用 `EndAsync`。但矩阵正是靠它区分「卡牌不论是否结束」与「登记／Buff 仅在已结束时」。按 AC-001，这一支应像 L1 的两种边角一样，在 `<remarks>` 中注明，并由 TASK-04 的驱动／参与者测试覆盖迁移后的规则，即卡牌取消不按 `Ended` 过滤。
- **S4（剩余风险，仅作记录）**：L10 的「Buff 不执行」在帧层面受 `ClearAsync` 的 `IsInWorld` 守卫保护。即使迁移后误把 Buff 参与者用于 `SessionDeparture`，也可能观察不到差异。行为本身仍然等价，所以不构成缺陷。
