# TASK-02 — 副本离场收尾表征（命令与驱动：L4、L5、L6、L8、L9）

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增表征测试，在 Spec baseline 代码上固定 Spec「现状收尾矩阵」中下列五行的全部格子（含「不执行」格）：L4 回城计时（普通分支）、L5 进新本离开旧 run、L6 入场中止、L8 安图恩成员离场、L9 守护祭坛截止回城。其中必须覆盖两处成员粒度：L4 的登记移除与卡牌取消针对全部冻结会话，Buff 只针对结束参与者；L5 的 Buff 只针对前一 run 冻结受众中的会话。覆盖 RQ-001／AC-001 中这五行；Plan T-001。
- Owned boundary: 只新增或修改 `Server/tests/` 下的测试与测试支撑文件，不改生产代码；既有用例的断言不改。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 零警告；
  - 新测试在当前代码上全部通过；
  - 被扩展的既有测试类仍全部通过；
  - `dotnet test Server/86JP.Server.slnx -c Release --filter 'Category=Unit'` 全绿。
- Dependencies: TASK-01（复用其卡牌记录装饰、Buff 帧常量与带 Buff run 的建立方式）。
- Result review: required — 理由同 TASK-01：这些测试是 L4～L9 迁移的唯一行为把关，覆盖缺格时测试本身暴露不了。

## Detailed Plan

优先使用生产容器（`ShopFixture` 加 TASK-01 的夹具），经已登记的内部命令（`ICommandBus.SendInternalAsync` 一类入口）驱动。生产容器难以构造某条路径时，可以退到该路径现有的 Protocol 驱动或处理器级夹具，但前提是观测点仍是 `DungeonRunDeliveryRegistry`、`IDungeonCardPresentationControl` 与出站帧，以保证迁移后测试体不必改动。每条路径采用的驱动方式与理由写进 Result。

- **L4**（`DungeonReturnTimerCommands` 普通分支；参考 `Execution/DungeonReturnFailureIsolationTests.cs` 的驱动方式）：
  - 构造三名冻结成员，其中一人在计时到期前已离开 run（仍在登记表中，或已被移除），使「冻结受众」与「结束参与者」两个集合不同。若无法构造这种差异，至少用两人都结束的情形断言三格，并说明原因。
  - 断言：结束时冻结受众的全部会话都被移出登记表、都有卡牌取消记录；Buff 帧只发给结束参与者（带 Buff 的 run）；`ended` 为空（run 已不在）时三格都不执行。
- **L5**（进新本；参考 `Protocol.Tests/Game/DungeonEntry/PartySelectDungeonHandlerTests.cs`、`SelectDungeonDriver`）：
  - 已在带 Buff 旧 run 中的成员进入新 run 时，收到 Buff 帧，且该帧位于新 run 入场帧之前；旧 run 登记被移除；没有卡牌取消。
  - 会话不在旧 run 冻结受众中的成员（例如旧 run 登记已被移除）不收 Buff 帧。
- **L6**（入场中止 `RollbackEntry`；参考 `PartySelectDungeonHandlerTests` 的 `RollbackRuns` 与入场失败用例）：中止成功时，全部参与者被移出新 run 登记；没有 Buff 帧；没有卡牌取消。中止未成功（`TryAbortEntry` 返回 false）时登记不变。
- **L8**（`DepartAntonRaidMemberCommand`，处理器在 `Protocol/Game/AntonRaid/AntonRaidDeadlines.cs`）：
  - run 仍为安图恩时：成员被移出登记表，没有 Buff 帧，没有卡牌取消。
  - run 已删除时：登记仍被移除。
  - 若生产容器构造安图恩 run 成本过高，可在处理器级用 `ProtocolAlgorithmFixture.Create` 加真实登记表构造；挂起离场状态由真实 `AntonRaidDomainService` 或其最小替身提供。
- **L9**（`ReturnGuardianAltarCommand`；参考 `World/GuardianAltarProtocolFlowTests.cs`）：单元成功时成员被移出登记表；没有 Buff 帧；没有卡牌取消。条件不满足、命令返回空时，登记不变。

新测试放在一个或多个新文件中，建议名为 `DungeonDepartureFinishCharacterizationTests.Timers.cs` 一类，并在类注释中列出所覆盖的矩阵格。

## Result

Outcome: done

### Changed

- 新增 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureCommandFinishCharacterizationTests.cs`（`[Trait("Category", "Unit")]`，15 个用例）。类注释列出覆盖的五行与各处构造说明。
- 未改动任何既有测试文件与生产代码。复用了 TASK-01 的 `CardRecorder`／`CardCall`（`using static DungeonDepartureFinishCharacterizationTests`）、`TwoMemberRun`（含 `layout`／`services` 参数）、Buff 帧常量 `0x01E9`／`0x01EA` 和公会 Buff layout 写法。

用例与覆盖的矩阵格（每例都断言该行全部三格；帧位置以完整 `Sequence()` 断言）：

| 用例 | 参数 | 登记表 | Buff（帧位置） | 卡牌 |
|---|---|---|---|---|
| `L4_return_removes_and_cancels_every_frozen_session_but_clears_only_the_ended_participant_before_its_return` | 公会 Buff，队长单人 run 全灭；成员会话仍冻结在登记表中但不是 run 参与者 | 冻结受众全部移除（含非参与者成员） | **成员粒度**：只发给结束参与者（队长），位于其回城帧之前；成员无帧 | **成员粒度**：队长、成员各一次 `Cancel` |
| `L4_return_of_a_party_clears_every_ended_member_before_any_return_and_removes_and_cancels_both` | cleared ∈ {全灭, 通关回城} | 两人均移除 | 两人各两帧，位于任何回城帧之前 | 两人各一次 |
| `L4_return_that_ends_no_run_neither_removes_nor_clears_nor_cancels` | cleared ∈ {false, true}，计时未到期（`ended` 为空） | 不执行（仍为两人） | 不执行 | 不执行 |
| `L5_entering_a_new_run_clears_the_old_runs_frozen_sessions_before_the_entry_and_removes_every_entrant_without_a_card_cancel` | memberFrozen ∈ {true, false}，旧 run 带公会 Buff | 旧 run 对每个入场成员按角色移除（为空）；新 run 登记为两人 | **成员粒度**：只发给会话在旧 run 冻结受众中者；位于新 run 入场帧之前。false 时旧登记里是成员的旧代会话，成员不收 Buff | 不执行 |
| `L6_an_aborted_entry_removes_every_participant_from_the_new_run_and_neither_clears_nor_cancels` | aborted ∈ {true, false}，新 run 带公会 Buff | true：先断言中止前新 run 登记为两人，中止后为空、run 已删；false（`TryAbortEntry` 返回 false）：登记不变、run 仍在 | 不执行（无任何帧） | 不执行 |
| `L8_departing_an_anton_raid_run_removes_the_member_and_neither_clears_nor_cancels` | 安图恩 run，离场单元执行 | 移除 | 不执行（只有回城帧） | 不执行 |
| `L8_departing_a_deleted_run_still_removes_the_member` | run 已删除，登记仍在 | 仍移除 | 不执行 | 不执行 |
| `L8_departing_a_run_that_is_no_anton_raid_skips_the_unit_but_still_removes_the_member_without_clearing_its_buff` | run 仍在但不是安图恩（带公会 Buff），离场单元未执行 | 仍移除 | 不执行（无任何帧） | 不执行 |
| `L9_a_due_return_removes_the_member_after_its_unit_and_neither_clears_nor_cancels` | 公会 Buff run，截止已到，单元成功 | 移除 | 不执行（只有背包恢复帧 `0x0D`） | 不执行 |
| `L9_a_return_that_does_not_happen_keeps_the_registry` | 未到期（命令在单元前返回空）／单元被拒（队长仍与队员同在 run，`EndAsync` 返回 false） | 不变 | 不执行 | 不执行 |

### Why

- **驱动方式**：五条路径全部在生产容器（`ShopFixture`，经 `TwoMemberRun`）中，经生产入口驱动，测试从不构造处理器，所以后续迁移改处理器构造参数（注入 `IDungeonDepartureTrigger`、移除卡牌控制与 `IDungeonRunProjectionDomainService`）时，测试体无需改动。
  - L4：容器中的 `DungeonPartyWipeService.ReturnAsync(runId, token, cleared)`，即计时源自身的「run 命令 + 每个成员回城投影」，与 `DungeonReturnFailureIsolationTests` 的驱动相同。
  - L5、L6：真实线路帧 `0x10`（`WireAsync`），经解码、分发、执行器与发件箱。
  - L8、L9：`ICommandBus.SendInternalAsync` 发送已登记的内部命令 `DepartAntonRaidMemberCommand`、`ReturnGuardianAltarCommand`。
- **容器内替换（均不是将删除或改动的类型）**：
  - `IDungeonEntryRoutingDomainService`：无档案时没有可入场的普通副本内容，改为把所请求的副本做成固定单房间 layout，经真实 `IDungeonRunEntryDomainService.PreparePartyEntry` 在入场工作单元内准备，其余流程（L5 循环、登记、投递、回滚）都是生产代码。
  - `ICharacterSkillPointDomainService`：换成生产实现（`ShopFixture` 的替身拒绝入场与背包恢复用到的状态刷新），与档案测试的注册方式相同。
  - L6 的失败注入：装饰 `ICharacterStateProjectionDomainService`，在新 run 已登记之后的投递准备中抛错一次；「中止未成功」由失败前让成员在真实 store 中 `TryMarkParticipantReady`（入场版本前进）自然得到，没有替身化 run 服务。
  - L9：装饰生产守护祭坛服务，只拦截 `Find` 返回一份已结束的祭坛状态（祭坛关卡本身需要档案），其余调用转发生产实现。
- **L4 成员粒度的构造**：自然路径中所有离场都会同步移除登记，构造不出「冻结但已不在 run」的会话。故让队长单人 run 全灭，并用具体登记表把成员会话一起登记为冻结受众，使冻结受众 {队长, 成员} 与结束参与者 {队长} 不同。
- **L5 成员粒度的构造**：旧 run 登记里放成员的旧代会话（同角色、`ConnectionGeneration` 不同），使「按角色移除登记」与「按确切会话判断 Buff」分开。
- **L8／L9 的 Buff「不执行」格**：安图恩与守护祭坛 run 都不能带公会 Buff，巨龙卡又无法经入场构造（TASK-01 已说明）。所以 Buff 不执行在 L8「run 仍在但非安图恩」与 L9 成功分支上用带公会 Buff 的 run 强校验；L8 安图恩分支与 run 已删分支上，这一格只能弱校验（`ClearAsync` 本身不会对这些 run 发帧），已在类注释说明。
- **L6 的七个调用点**：共用同一个 `RollbackEntry` 函数体，只取一个可达调用点（投递准备失败的 `catch`）代表；中止前先断言新 run 登记确为两人，避免空过。
- 采纳 TASK-01 评审建议 S2：各用例在驱动前断言登记表的前置内容。

### Checks

- `dotnet build Server/86JP.Server.slnx -c Release`（另做一次 `--no-incremental`）：已成功生成，0 个警告，0 个错误。
- 新测试与被复用的既有类：`dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'FullyQualifiedName~DungeonDepartureCommandFinish|FullyQualifiedName~DungeonDepartureFinishCharacterizationTests|FullyQualifiedName~DungeonDepartureProtocolCharacterizationTests'`：已通过 40/40（新 15 + TASK-01 14 + 原 11）。新类连跑 3 次均通过。
- `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`：全部「已通过!」—— Pvf 37、Infrastructure 23、HttpApi 1、Networking 28、Protocol 1089、Host 25、Application 1403，失败 0。

### Remaining

- L8 安图恩分支与 run 已删分支的 Buff「不执行」只是弱校验（原因见 Why）；迁移后的规则（`AntonRaidMember` 原因不进 Buff 参与者）建议在 TASK-03 的参与者测试中按原因直接断言。
- L6 只经一个调用点表征；其余六个调用点由 TASK-05 改为异步 `RollbackEntry` 时一并保持（函数体共用）。

## Result Review

### Independent Quick Review R1

- 评审对象：TASK-02 Contract Revision 1；执行轮次 = 上方 Result（Outcome: done）；本单元改动 = 工作区未提交的新文件 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureCommandFinishCharacterizationTests.cs`（451 行，15 个用例），基于 HEAD `4040185d6`。
- 依据：spec.md「现状收尾矩阵」L4、L5、L6、L8、L9 行与可达性说明、RQ-001／AC-001；plan.md「各路径的调用方式」「观测点」；reviewing-work 的 Task Unit + Code 准则（局部范围）。
- 复核：`dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~DungeonDepartureCommandFinish'` 已通过 15/15；该测试项目 `--no-incremental` 构建 0 警告 0 错误。全量 `Category=Unit` 未重跑，沿用 Result 的记录。

```yaml
kind: rks-review
verdict: approved
```

#### 逐项判断

1. **矩阵格与成员粒度的断言强度**：足够。
   - L4：
     - 冻结受众为 {队长, 成员}、结束参与者为 {队长}。成员不在 run 中但在世（`TwoMemberRun` 的 `party:false`），`ClearAsync` 对公会 Buff run 只检查是否在世。所以迁移若把 Buff 发给全部冻结会话，会多出 `Cleared(Member)`，被完整 `Sequence()` 断言抓住。
     - 登记移除与卡牌取消都按冻结受众的两个会话逐一断言（`Find` 为空、`Cancel` 两次）。
     - `ended` 为空时三格都不执行，有正向的前后对照。
     - Buff 帧在回城帧之前，由完整帧序固定。
   - L5：
     - 成员的旧代会话（同角色、不同 generation）把「按角色移除登记」和「按确切会话发 Buff」分开。若改成按角色匹配，会多出 `Cleared(Member)`；若改成按会话移除，`Find(previous)` 会非空。两种错法都会被抓住。
     - Buff 帧在 `Entered` 帧之前；没有卡牌取消。
   - L6：
     - 中止前先断言新 run 登记为两人，防止断言空过。
     - 中止成功时登记清空、run 被删除；`TryAbortEntry` 返回 false 时登记与 run 都不变。
     - 没有帧，没有卡牌取消。
   - L8：覆盖三个分支，即安图恩分支执行、run 已删除、非安图恩分支跳过。三个分支中登记都被移除，也都没有卡牌取消。
   - L9：
     - 单元成功时登记被移除，只有背包恢复帧。
     - 「未到期」与「单元被拒」两种情况下，登记与 run 都不变。
2. **观测点与驱动入口**：符合 plan。
   - 观测点只有三类：`DungeonRunDeliveryRegistry` 具体类型（`Register`／`Find` 为 public，T-006 只删 `ParticipantDeparted`／`ClearAsync` 与接口）、`IDungeonCardPresentationControl` 记录装饰、出站帧。
   - 驱动入口分别为：
     - L4：`DungeonPartyWipeService.ReturnAsync`；
     - L5、L6：线路帧 `0x10`；
     - L8、L9：`ICommandBus.SendInternalAsync`。
   - 测试不构造任何处理器，所以迁移改处理器构造参数时，测试体无需改动。
3. **容器内四处替换**：没有发现会掩盖被保护行为的地方。
   - 入场路由替身：收尾逻辑都在 Protocol 处理器中，`previousRuns` 也由处理器在路由之前自行读取；替身最终仍调用真实的 `PreparePartyEntry`，所以不碰被保护的代码。
   - 技能点服务：换成生产实现，与迁移无关。
   - L6 失败注入：在 `currentState.RefreshAsync` 上注入失败。`registered` 断言证明失败发生在 `Register` 之后，并落到 `catch → RollbackEntry → throw` 这条路径。T-004 把 `RollbackEntry` 改为异步后，这条路径仍在。
   - L9 守护祭坛装饰：只拦截 `Find`，而 L9 处理器对祭坛服务的依赖也只有 `Find`。迁移不改祭坛契约，所以拦截不会失效。
4. **三处偏离**：均可接受。
   - L4 用「单人 run 加额外冻结会话」构造成员粒度：自然路径构造不出这种差异，而这一构造已经真正把冻结受众与结束参与者分开（见第 1 点）。
   - L8 的 Buff 格只能弱校验：`ClearAsync` 只对公会 Buff 和巨龙卡发帧。安图恩 run 没有公会 Buff；巨龙卡的 `ActiveId` 只在 `GiantDragon` 模式下有效。所以安图恩 run 上清除帧不可达，迁移也造不出可观察的差异。
   - L6 只经一个调用点表征：七个调用点共用同一个函数体。T-004 改为异步后，任何一个调用点漏写 `await` 都会触发 CS4014 警告，被零警告构建挡住。

#### 必改点

无。

#### 建议（可选）

- S1：Result「Why」把 L8「run 仍在但非安图恩」分支称为 Buff 格的强校验，说法偏强。按 plan，该分支的 `Ended=false`，即使迁移误把 `AntonRaidMember` 加进 Buff 的原因集合，也不会发帧；它只能抓住「无条件清除」这类错法。建议把措辞改为「对非条件化清除的校验」。原因集合本身按 Remaining 的建议，在 TASK-03 的参与者测试中按原因逐一断言。
- S2：L8 在两项前置检查失败时提前返回（`PendingMemberDepartures` 不含该离场，或 `EnableClear` 遇到挂起的整 run 回城），此时既不移除登记也不回城。这一行为不在矩阵格内，但如果迁移把触发点放到前置检查之前，会造成未被抓住的行为变化。可以补一个「不在挂起列表中 → 登记不变」的用例，或在 TASK-05 评审中专门核对触发点的位置。
- S3：TASK-05 评审时用 `git grep` 确认 `RollbackEntry` 的七个调用点都有 `await`，作为对 L6 单调用点表征的补充。
