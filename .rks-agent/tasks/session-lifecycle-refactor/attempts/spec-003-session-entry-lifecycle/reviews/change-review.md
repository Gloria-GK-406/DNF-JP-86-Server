---
kind: rks-review
verdict: approved
route: complete-result
criteria: [code]
target:
  branch: task/session-lifecycle-refactor
  range: 38c1810e8..8e0a8859c
governing:
  contract: ./TaskContract.md (revision 2)
  spec: ./spec.md
  plan: ./plan.md
reviewer: 独立新上下文，未参与实现
---

# spec-003 完整交付评审（38c1810e8..8e0a8859c）

## 结论

**approved**：在本次范围内没有阻断问题。本结论只覆盖代码交付。Spec 封存前还缺两份产物：AC-009 要求的 `spec-result.md` 和 AC-010 要求的 `verification/completion-evidence.md`，目前都不存在（见「封存前须补」）。

适用准则：reviewing-work 的 Code 准则；架构部分对照 `Document/ArchitectureReview.md` 中的阻断形状逐项核对。

## 本评审自跑的检查（HEAD 8e0a8859c，工作区干净）

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误 |
| `--filter Category=Unit` | 全部通过：Application 1526、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1 |
| 带 PVF 的线级入场测试：`SessionEntryWireCharacterizationTests`（golden）、`SessionEntryRerunWireTests`、`SelectionLifecycleWholeCommandTests` | 4/4 通过 |
| 三项非 Unit 守护，以及未标 Unit 的 `SelectCharacterLifecycleTests`、`SelectionLifecycleProtocolCommandFlowTests` | 3 个失败，失败身份与基线相同，明细也逐项相同：census 14 个持有者、写入口 8 个成员、`CeraShopRuleService.cs:123`。其余 60 个通过 |
| 带 PVF 全量测试 | 78 个失败。与 `baseline-failures.txt` 相比只多出 `LauncherHttpHostStartupTests.HttpWithoutGame_…`：它在负载下 HTTP 超时（`TaskCanceledException`），单独复跑 21/21 通过，属于与本 Spec 无关的时序不稳定 |
| `python3 -B Tool/ProjectReferences/check.py` | 通过 |
| 受保护表征文件：TASK-01 的三个文件用 `git diff 501212f9c..HEAD`，TASK-02 的三个文件用 `git diff 41d00da07..HEAD` | 全部为空；`SelectionLifecycleWholeCommandTests` 与 `SelectCharacterSuccessCharacterizationTests` 在区间内没有提交 |

## 逐条成功条件（SC）

| SC | 结论 | 依据位置 |
|---|---|---|
| SC-1 表征 | 满足 | 有三类表征：harness 整条命令表征 `Sessions/SessionEntryCharacterizationTests.cs`（11 例，覆盖 (a)～(d)）、线级 golden `j-session-entry.player.hex`、既有 `SelectionLifecycleWholeCommandTests`。迁移区间内测试体没有改动（已自核）。harness 只改了构造与替身接口适配（`SessionDepartureHarness.cs` 在 TASK-05 中改动 51 行），符合 RQ-001「支架只改构造方式」。harness 通过 `ProtocolAlgorithmFixture.Entries` 使用真实编排方和全部生产参与者，所以表征确实在守生产槽位表。`b-select-*` 线级重录与基线逐字节一致（TASK-06），D9 差异由 harness 级测试固定 |
| SC-2 编排方与固定阶段 | 满足 | `Entry/SessionEntryCoordinator.cs` 的 `EnterAsync`、`SelectAsync`、`RunPrePublicationAsync`（一笔 `PrepareSelectedCharacterEntry`）、`PublishAsync`、`RunPostPublicationAsync`；唯一槽位表在 `Entry/SessionEntrySlots.cs`。事务计数与登记时机由 `SessionEntryCoordinatorTests` 验证；结构测试 `SessionEntryStructureTests` 验证槽位顺序只定义一处、第二张表被拒绝 |
| SC-3 参与者登记 | 满足 | 共 40 个生产参与者，各在本切片注册。扫描与 `ProtocolModule` 登记双向一致（`The_sweep_finds_every_production_participant…`）。准备服务只剩 `PreflightAsync` 和只读的 `ReadSnapshotAsync`；工厂只产出本体五段（`SelectedCharacterStateMessageFactory.cs`），功能帧由 6 个批内槽位参与者交出，等价性由 `EntryBatchSegmentationTests` 和 golden 证明。补票已并入 `OnlineTicketRefillEntryParticipant`（Steps 槽位，每个注册一个单元，沿用原单元名）。编排方不依赖具体功能，由封闭表测试 `The_coordinator_takes_no_feature_type` 加 9 个反例保证。改动闭包示例见 TASK-07 |
| SC-4 守护与重跑 | 满足 | (a) `Participants_and_their_steps_hold_no_transaction_work_unit_outbox_or_fence` 带 12 个反例，并有非空扫描。(b) TASK-07 的依据表覆盖 §1.2 每一步与 §1.4 每项写入，只凭代码阅读的条目已逐项标注；`SessionEntryRerunWireTests` 做了整库两次进入对比 |
| SC-5 D9 | 满足 | 发布前失败：`PrePublicationStageTests`（真实工作单元，整笔回滚）。发布后失败：`SessionEntryFailureTests`，加上受保护的 `SessionEntryDepartureEndStateTests` 终态用例。拒绝路径用例已按 D9 改名。`git grep CompensateAsync\|SelectCharacterPhaseFailure -- Server` 无命中 |
| SC-6 命令依赖 | 满足 | `GameSelectCharacterCommandHandler(SessionEntryCoordinator)` 是一行转交。`CommandHandlerArchitectureTests` 删除了补票集合的豁免并把它列入拒绝用例；编排方豁免带具名理由，同时有许可用例和参与者／本体／栅栏等反例 |
| SC-7 行为变更 | 代码满足；文档待汇总 | D9 差异（TASK-06 表 1～5）与连带差异「批帧登记失败时补货已提交」（TASK-05）都有测试固定。逐条的测试改动分散在 TASK-04～07 的 Result 中，尚未汇总到 spec-result |
| SC-8 验证门槛 | 满足（以本评审自跑结果为准） | 见上表 |

## 重点问题的判断

**架构**

- 编排方、槽位表、参与者契约、上下文按阶段与模式收窄（`Context.Demand`）、参与者返回即关闭上下文，再加「只交步骤」边界（`SessionEntryBoundary.Steps`），这几部分是一致的，没有形成第二套编排路径。旧会话离开复用了 spec-001 的 `ICommandSessionDeparture`。
- `IParticipantTransactionFence` 是 `DomainTransactionScope` 对外暴露的最小一面，只能加栅栏，不能开启事务，归在 Application/Transactions 合理；命令处理器守护和参与者守护都拒绝持有它。
- 新增的 Application 服务 `SelectCharacterEntryWriteServices.cs` 是从准备服务原样迁出的写入。分层未变（Application 不引用 Protocol），check.py 也通过。
- 对照阻断形状：未发现第二真源、同一判定的第二套算法、规则绕行、协议知识落错层，或专项业务进入共享机制。槽位表按功能命名槽位，这是 Spec 明定的「唯一集中表」，不算专项业务塞进共享机制。

**行为证据链**：可信。golden 在基线代码上录制；harness 表征使用真实编排方和生产参与者；`EntryBatchSegmentationTests` 证明拼接与旧外壳等价，它自己的证明边界已在 TASK-05 写明。D9 的实施点只有两处（`SessionEntryCoordinator.cs` 的 `catch (Exception)` 和 `catch when (made is not null)`），TASK-06 用变异检查证明测试能抓到这两处。

**测试**：三类处理合规。第 3 类改动只改关于补偿或离开的断言，原因链、金币、关闭、顺序等断言保留。没有发现自证测试或明显的弱断言。

## 阻断问题

无。

## 不阻断建议

1. **上下文直通发件箱与投影**（`ISessionEntryParticipant.cs:78-85`，`SessionEntryCoordinator.cs` 中的 `Context.Outbox`／`Projections`，使用方为 `PvpLobbyEntryParticipant`、`TownPresenceEntryParticipant`）。
   - Spec Definitions 写的是参与者「看不到也拿不到……发件箱、投影」，Plan 放宽为在无事务槽位提供受守护的直通。
   - 实际影响：这些参与者可以向任意连接登记帧，绕开 `ISessionEntryFrames`「只发本连接」的形状，而结构守护（只查构造参数和字段）看不到这条通道。
   - 现在范围封闭：只在无事务槽位可用，参与者返回后即关闭。所以不阻断。
   - 建议在 spec-result 中把它记为对 Spec 定义的已知偏离；阶段 7 再考虑让那两类投影助手改为接收窄化的登记接口。
2. 容忍槽位会吞掉栅栏违规与越界异常，只记 Warning，这削弱了守护在容忍槽位上的效果。TASK-07 已列入阶段 7，建议改用专用异常类型，让这类错误穿透容忍处理。
3. 生产注释引用了任务内编号「spec RQ-003, RQ-005」（`SessionEntryCoordinator.cs:28-29`）。任务结束后这个编号就没有意义了，阶段 7 应改为指向 `Document/` 的条目。
4. `SessionEntryStage.Admission` 和 `RunAdmissionAsync` 的注释说「nothing is written」，但代表切换的 `Consume` 是一次内存写。建议改成「不写持久状态、不发帧」。
5. `SelectedCharacterEntryBody.BatchFrames` 每个批次段都调用一次 `SelectedCharacterStateMessageFactory.Create`，一次进入共组装和编码 5 次整批。可以在一次进入内缓存一次结果。
6. `PvpSkillInitializer.LoadOrInitializeAsync` 在生产代码中只剩持久层测试使用，可以移到测试辅助中，或由测试组合 `InitializeAsync` 与 `ReadAsync` 来代替。
7. 文件组织（不改变职责）：
   - `ExpiredItemsEntryParticipant`、`DailyChallengeEntryParticipant` 放在 `StateSynchronization`；
   - `SaoTowerEntryParticipant` 放在 `Game/` 根目录；
   - 四个新领域接口挤在 `ISelectCharacterPreparationDomainService.cs` 一个文件里。

## 封存前须补（不属于代码缺陷）

- `spec-result.md`（AC-009），需要设「测试改动」「行为变更」「注意事项」三节：
  - 汇总 TASK-04～07 中逐条的第 1／2／3 类改动。
  - D9 差异，以及「批帧登记失败时补货已提交」。
  - 非 D9 的执行边界变化：
    - 只读单元改为事务外读取；
    - 出勤面板读取移入出勤写事务；
    - 决斗队伍在发布后重读；
    - 当前性检查改由编排方统一执行；
    - 日志类别改变，容忍失败日志降为 Debug。
  - 不阻断建议第 1 条中对 Spec 定义的偏离。
  - 现有两份归属清单和依据表可以直接引用 TASK-07。
- `verification/completion-evidence.md`（AC-010）：对照 `verification/baseline.md` 记录结果，并注明上面那项 Host 时序不稳定用例的单独复跑结果。
- 交给根 SC-12 的注意事项，除 TASK-06 已列的可见窗口、同连接排队请求、日志类别外，建议补两项：
  - 在窗口期内，发布后失败的会话对他人在世，同伴可以对它发起组队、交易等交互；
  - 定时作业（例如 06:00 补票快照、各类计时器）可能作用于这个半进入会话；补票靠持久领取去重，其余需要实机留意。

## 补救记录（主控，评审后）

本节记录不阻断建议第 3 条中注释类问题的处理，不改动 verdict：

- `SessionEntryCoordinator.cs` 类注释删去对任务内编号「spec RQ-003, RQ-005」的引用。
- `SessionEntrySlots.cs` 中 Admission 阶段的注释由「不写任何东西」改为「不写持久状态」，并补充说明：准入参与者仍可结算只属于自己的内存状态，例如消费待定的代表切换。

以下建议不在本 Spec 内处理，转入 spec-result 的「注意事项」：

- 上下文直通发件箱与投影（相对 Spec 定义的已知偏离）；
- 容忍槽位吞掉栅栏违规；
- 本体每个批次段重复组装整批；
- `LoadOrInitializeAsync` 只剩测试在用；
- 个别参与者的切片位置。
