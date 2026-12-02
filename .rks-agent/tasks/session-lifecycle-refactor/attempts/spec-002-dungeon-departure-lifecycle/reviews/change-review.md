---
kind: rks-review
verdict: approved
target: fb41285c0..d0b573b125efc5662e98fb89a7a6802550dcd286
reviewed_head: d0b573b125efc5662e98fb89a7a6802550dcd286
rounds:
  - round: 1
    head: 17d51d55f61a3b6ff37d953e959f165971317bf5
    verdict: changes_required
  - round: 2
    head: d0b573b125efc5662e98fb89a7a6802550dcd286
    verdict: approved
scope: 子 Spec spec-002 完整结果评审（Spec baseline fb41285c0 之后全部 9 个提交：a02fffdfd 规划、4040185d6／23331c76c 表征、b4a70c7c5 Plan 修订、c2dd9ab6c～17d51d55f TASK-03～07）；评审时工作区仅有未跟踪的 verification/ 目录
criteria:
  - reviewing-work references/code.md（完整代码变更）
  - TaskContract.md revision 2（SC-1～SC-7、Constraints）
  - spec.md（RQ-001～RQ-009、AC-001～AC-008、现状收尾矩阵）
  - plan.md（task-units，共享决策与 b4a70c7c5 修订）
  - AGENTS.md「Code Review Rules」、Document/ArchitectureReview.md、Document/ArchitectureBaseline.md D9～D12
---

# 完整结果评审：副本离开经单一触发点（spec-002）

评审者为新起的独立评审者，未参与本子 Spec 的生产或任何 Task 评审。各 Task 的 Result 与快速评审只作证据指针，下列结论来自对实际 diff、当前代码（`git show fb41285c0:<path>` 对照）和复跑结果的核对。

## 复跑证据（HEAD 17d51d55f，macOS）

| 检查 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 0 个警告，0 个错误 |
| Application 过滤（`DungeonDeparture`、`SessionDeparture`、`SelectCharacterReturn`、`SessionGenerationOwnership`、`CommandHandlerArchitecture`、`DungeonReturnFailureIsolation`、`WorldMaintenanceFailureIsolation`） | 已通过! 221／221 |
| Protocol 过滤（`DungeonDeparture`、`DungeonRunDeliveryRegistry`、`LeaveDungeon`、`DungeonEntry`、`DungeonSelection`、`AltarProjectionFailure`） | 已通过! 254，跳过 1（`NorthGateStartMapTests`，与本变更无关） |
| `Category=Unit` 全量 | 全部已通过!：Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1420 |
| `python3 -B Tool/ProjectReferences/check.py` | Checked 13 production projects and 32 direct project references |
| 表征文件迁移区间 diff | `git diff 4040185d6 HEAD` 与 `git diff 23331c76c HEAD` 对三个表征文件均为空；`SessionDepartureCharacterizationTests` 在 fb41285c0..HEAD 内无改动 |
| AC-002／AC-006 `git grep` | 两个被删接口与 `ParticipantDeparted` 在 `Server/` 无命中；`RemoveParticipant(` 只在登记表定义与登记表参与者；`ClearFrames(` 只在 Buff 参与者与其定义；`DungeonDepartureReason.X,` 恰 10 处，对应 L1～L10 |

未独立复跑：带 PVF 的全量与三项非 Unit 守护（采信 TASK-04～07 的失败身份对照记录）；表征测试在「baseline＋表征」提交上的通过（采信 TASK-01／02 的独立快速评审复跑，评审者只确认了其后文件无 diff）。

## 结论

交付在功能与行为层面成立：十条路径经单一触发点、三种共享收尾以参与者登记并保持现状矩阵、参与者不触及事务／工作单元／发件箱、D10 失败语义、L10 改调触发点、sink 与冒名契约删除、零有意行为变更，均有代码与测试支撑。架构上分层合理、无新的重复事实或竞争主干。

唯一阻断项来自仓库审核规范对「放宽结构判据」的硬性要求：本 Spec 在 `CommandHandlerArchitectureTests` 的豁免表中新增两条，却没有配套会拒绝违规形状的反例（见 B1）。修复成本是几行 `InlineData`，但按 `Document/ArchitectureReview.md` 这在 PR 审核中按阻断处理，应在封存前补上。

## 阻断项

### B1：两条新豁免缺少反例

- **位置**：`Server/tests/Dfo.Server.Application.Tests/Commands/CommandHandlerArchitectureTests.cs`，第 39 行（`IDungeonDepartureTrigger`）与第 68 行（`DungeonRunDeliveryRegistry`）。
- **依据**：`Document/ArchitectureReview.md`「判断实现错位的严重程度」末段原文为：PR 修改结构判据本身（如放宽允许名单、新增机制例外），按架构例外处理，「须有具名理由和会拒绝违规形状的反例，缺少时按阻断处理」。两条豁免的具名理由都已写明，但都缺反例。
- **先例**：spec-001 新增 `ICommandSessionDeparture` 豁免时，同时把 `SessionDepartureCoordinator`、`ISessionDepartureNoticeDelivery` 加进 `ATypeOutsideTheVocabularyIsRefused`，并把豁免本身加进 `ADomainShapeOrANamedExemptionIsPermitted`。本 Spec 两处都没有补。
- **后果**：放行窄端口 `IDungeonDepartureTrigger`，是为了让命令处理器只能经触发点执行副本离场收尾。目前「处理器不能直接注入编排方或某个参与者、绕过触发点直接执行单个收尾」只是白名单的默认结果，没有测试钉住。以后若有人以「同类窄端口」为由，把参与者或编排方加进豁免，不会有任何测试失败。PR 的 Codex 审核也会按同一条规范判定为阻断。
- **最小修正**（只改该测试文件，不动生产代码）：
  1. 在 `ATypeOutsideTheVocabularyIsRefused` 中加入以下三项：
     - `typeof(Dfo.Server.Protocol.Game.Dungeons.Departure.DungeonDepartureCoordinator)`
     - `typeof(Dfo.Server.Protocol.Game.Dungeons.Departure.IDungeonDepartureParticipant)`
     - `typeof(IEnumerable<Dfo.Server.Protocol.Game.Dungeons.Departure.IDungeonDepartureParticipant>)`

     测试程序集已有 `InternalsVisibleTo`，可以引用这些 internal 类型。可选再加一个具体参与者，如 `DungeonDeliveryDepartureParticipant`，表明处理器不能绕过触发点直接移除受众。
  2. 在 `ADomainShapeOrANamedExemptionIsPermitted` 中加入 `IDungeonDepartureTrigger` 与 `DungeonRunDeliveryRegistry`，与既有豁免的写法一致。
  3. 改动属于测试判据，按 Constraints 由控制器授权（性质同 TASK-04 的豁免条目）。修正后复跑 `CommandHandlerArchitectureTests` 与 `Category=Unit`。

## 逐项核对

### SC-1／RQ-001／AC-001 表征

- 两个新表征文件共 29 个用例，加上既有的 `DungeonDepartureProtocolCharacterizationTests`，逐行覆盖 Spec 矩阵 L1～L10 的 30 格，「不执行」格同样有断言。
- 成员粒度分支都有覆盖：
  - L4：冻结受众 {队长, 成员}，结束参与者 {队长}；
  - L5：成员为旧代会话；
  - L1：两种不可达边角在 `<remarks>` 中注明，迁移后的规则由 `DungeonDepartureParticipantTests` 的 `Ended=false` PartyReturn 用例覆盖。
- 帧位置用完整 `Sequence()` 断言；卡牌用完整调用列表断言。L7 Guild 用例在帧层面间接守住了「Buff 先于登记表移除」的槽位依赖。
- 迁移区间 diff 为空，见复跑证据。成立。

### SC-2／RQ-002／AC-002 单一触发点

- 触发点恰有 10 个调用点，原因与路径一一对应。三种收尾在路径代码中已无直接调用：卡牌 `Cancel` 只剩 `DungeonCardDepartureParticipant` 与 `GameCardCommandHandler` 三处非离场取消；`DungeonCardPresentationCoordinator` 与公会 `drafts.Cancel` 不属卡牌离场取消。
- 触发时机：
  - 在工作单元中完成域离场的路径（L1、L2、L4、L7、L8、L9、L10），都在单元 await 返回之后调用；
  - L3、L5 位于命令内既有单元之后的原收尾位置；
  - L6 在 `TryAbortEntry` 成功后调用；
  - L8 在未执行离场单元、或 run 已删除时仍调用（`ended=false`、快照为 null 或非安图恩 run）。
- `DungeonDepartureTriggerRollbackTests` 用 L1、L4 证明单元抛错时不触发，并以对照用例证明替身确实接入了容器。其余路径不触发，靠的是调用位于单元 await 之后的代码结构，未逐条测试（见 N5）。成立。

### SC-3／RQ-003～RQ-005 参与者、槽位与失败语义

- 三个参与者分别在 `CharacterBuffMessages`、`CardRewardRegistration`、`DungeonsRegistration` 中登记，各自在代码中声明原因集合与成员筛选。顺序表 `DungeonDepartureSlots` 集中定义，槽位按引用比较，编排方构造时拒绝未知槽位，`The_slot_order_is_defined_in_one_place` 与 `A_second_table_is_refused` 守住「只有一张表」。
- 编排方构造参数恰为参与者集合、发件箱与日志，不依赖任何具体收尾，有结构测试断言。
- `DungeonDepartureStructureTests` 复用 spec-001 的 `Boundaries`／`Violations`：
  - 扫描参与者及其嵌套类型，非空扫描同时找到三个生产参与者和测试自己的合规参与者；
  - 8 个反例均被拒绝，包括嵌套步骤持有发件箱和 `Lazy<GameplayOutboxes>`。
- D10 失败语义：
  - 参与者失败时，记 Warning 并继续执行其余参与者，失败者交出的帧不登记；
  - 单个失败原样抛出，多个合并为 `AggregateException`；
  - 编排方不回滚已提交的状态；
  - 上下文关闭后，迟到的 `Send` 被拒绝。
- `DungeonDepartureCoordinatorTests` 的 9 个用例覆盖 AC-003 的五种情形。
- AC-003 要求的改动闭包示例已写在 TASK-03 Result 中，需并入 spec-result。成立。

### SC-4／RQ-006／AC-005 L10

- `DungeonRunDepartureParticipant.Departed` 仍在 `EndAsync` 返回 true 后经 `context.Then` 排入，先调用触发点（原因 `SessionDeparture`，快照为采样时的同一个 `DungeonRunState`，成员为 `(角色, 会话, Ended: true)`），再完成安图恩离场。触发点抛错被收集，安图恩完成照常执行，最后统一抛出，与原 sink 循环语义一致。
- `SessionDeparture` 下只有登记表参与者执行，不交出帧，不经发件箱。
- TASK-06 的替身替换逐条核对 diff（`SessionDepartureParticipantTests`、`SelectCharacterReturnTests`、`SessionGenerationOwnershipTests`、`DungeonRunDeliveryRegistryTests`）：
  - `"depart"` 处在原 `"sink"` 的同一日志位置；
  - (run, 角色) 序列与次数相同；
  - 不触发条件相同；
  - 新增断言只是加强，没有弱化。

  替换等价。`SessionDepartureCharacterizationTests` 未改动且通过。成立。

### SC-5／RQ-007／AC-006 契约删除

- 两个接口已删除，`git grep` 无命中。登记表类型声明不再实现任何接口；19 个 Protocol 消费方改为直接使用具体类型。
- `GameplayWriteEntryTableTests` 中登记表的分类：`Find` = R，`Register` 与 `RemoveParticipant` = W；`RemoveParticipant` 保留写入口断言。
- 登记表仍是 `public`，原因是三个公开消费方的构造函数以它为参数（会触发 CS0051）。这在合同「C# 可见性由 Spec 决定」的范围内，且不经 Abstractions 暴露。成立。

### SC-6／RQ-008 成功路径一致性（抽查 L1、L4、L5、L7）

- **L1**：
  - 原代码先在单元前对 `returning` 取消卡牌；单元后对 `ended` 移除登记；`RemoveAll` 并检查发起者后，再对 `returning` 调用 `ClearAsync`。
  - 新代码由 `PartyReturnMembers` 交出成员：`returning`（`Ended` = 在 ended 中），加上 ended 中不在 `returning` 里的角色（会话取冻结受众）。各收尾的结果：
    - 卡牌：对全部成员取消，成功路径上即全部 `returning`；
    - 登记表：对 `Ended` 成员移除，即 ended 全集；
    - Buff：对 `Ended`、有会话且在世的成员清除，成功路径上即 `RemoveAll` 后的 `returning`；PartyReturn 不检查冻结受众，与原 `ClearAsync` 一致。
  - 帧位置：Buff 帧仍早于 XO-2 同伴帧（`ordering.Begin` 之前）与发起者应答，之间没有其他帧登记。
  - 收尾对象与帧位置一致。
- **L4**：
  - `frozen` 在单元前读取，成员为 `frozen` 全部会话，`Ended` = 角色属于 `ended.Participants`。
  - 登记表（ReturnTimer 下取全部成员）与卡牌对全部冻结会话执行；Buff 只对 `Released` 的会话执行，帧仍在返回值交给各成员回城命令之前，与原 `recipients` 一致。
  - Buff 参与者另外检查会话是否在冻结受众中，读的是移除前的登记表；同一作业内登记表不变，与直接用 `frozen` 等价。
- **L5**：
  - 原代码逐成员执行：若会话在 `Find(previous)` 中则清 Buff，再移除登记。
  - 新代码按前一 run 分组，每组触发一次（`Ended=true`）。Buff 参与者在 NewRun 下检查 `Find(previous.RunId).Contains(session)`；`ClearFrames` 只读 run 级事实，所以用组内首个成员的快照是等价的。
  - 位置仍在新 run 的 `Register` 之前，在 XO-1 入场批次之前。
- **L7**：
  - 原代码在单元前读取 `attached`（条件为公会 Buff 或有巨龙卡），对其中已结束者清 Buff，再对 ended 移除登记。
  - 新代码在单元前读取 `frozen`，对 ended 中的每个角色交出冻结会话（取不到为空）。原前置条件与 `ClearFrames` 返回非空等价。帧仍在回村应答之前。
- 四条路径的收尾对象与 Buff 帧位置均与原实现一致。

### 失败边角差异清单（完整性）

TASK-04／05／06 Result 与各快速评审合起来列出了以下各项，分类均正确，且只在失败或不可达分支上出现：

| 编号 | 差异 | 来源 |
|---|---|---|
| (a) | L1、L2 的卡牌取消从单元前移到单元后，单元抛错时不再取消 | TASK-04 |
| (b) | 一个收尾失败时，其余收尾仍执行；L5 改为分组后，一组失败不影响下一组 | TASK-04、TASK-05 |
| (c) | L1 中已结束但不在回城成员内的角色：多一次卡牌取消，会话在世时多一次 Buff 清除 | TASK-04 |
| — | L1 的 Buff 清除移到发起者检查之前（该分支不可达） | TASK-04 |
| — | L6 在 catch 中触发，触发点抛错会取代原异常（原来同样如此，不是新增差异） | TASK-05 |
| — | L10 有多个失败时，嵌套形态变为一个 `AggregateException` | TASK-06 评审 |
| — | `OperationCanceledException` 也被记 Warning，并继续执行其余收尾 | TASK-03 评审 S4，归入 (b) |

清单需要补充一类（不阻断，但 spec-result 必须列出，见 N2）：**成功路径上的跨连接登记顺序变化**。

- L5：成员来自交错的不同前一 run 时，不同连接之间的 Buff 帧登记顺序会变，例如从「甲、乙、丙」变为「甲、丙、乙」。
- L7：成员顺序从冻结受众顺序改为 `ended` 顺序。

已核实这两处都不在任何 `IOutboundOrdering` 组内：L5 的 XO-1 组在其后才开始，L7 没有顺序组。每个连接上的帧序也不变，所以单个客户端观察不到差异。但这两处属于成功路径，TASK-05 只在 Why 中提到，没有列进差异清单。合同要求「凡改变成功路径…逐项列出与理由」，spec-result 应按「成功路径、单客户端不可观察」单独列出，交根控制器按 SC-9 归类。

### 架构（按 ArchitectureReview.md）

结论：通过，附建议；但 B1 须先补齐。各项对应关系如下。

- **分层**：
  - 触发点契约与离开事实值放在 Abstractions；编排方、参与者契约、顺序表和三个参与者放在 Protocol，均为 internal。三种收尾都是协议投递或展示（冻结受众、Buff 帧、翻牌生产者），归属正确。
  - L10 在 Application 中经 Abstractions 契约调用 Protocol 实现，与 spec-001 的 `ISessionDepartureNoticeDelivery` 方向相同，没有新增项目引用（引用检查通过）。
  - 域内离场（释放、生命周期记录、`EndRun`／`Release` 的事务）没有变化。
- **状态所有权**：没有新增状态。冻结受众仍只由 `DungeonRunDeliveryRegistry` 持有；编排方与参与者都是无状态单例。
- **冒名契约**：`IDungeonRunProjectionDomainService` 删除后，登记表以具体 Protocol 类型直接注入，并在处理器守护中显式豁免。这把一个靠 `DomainService` 后缀混过白名单的类型，改成了具名例外，结构上更诚实；处理器可用的能力（Find／Register／移除）与 baseline 相同，没有放宽。先例为同表中的 `DungeonTownReturnProjection`、`AntonRaidSquadProjection` 等 Protocol 自有投影类型。
- **两条豁免是否恰当**：
  - `IDungeonDepartureTrigger`：只交出离开事实，不提供事务、发件箱或任意调度，与 `IDungeonCardPresentationControl`、`ICommandSessionDeparture` 同类，理由成立。
  - `DungeonRunDeliveryRegistry`：理由成立。但豁免说明中「离场移除由离场参与者执行」一句目前没有测试强制（见 N1）。
  - 两条都缺反例，见 B1。
- **漂移扫描**：
  - 无重复事实或竞争主干：十条路径只经一个触发点，收尾只在参与者中。
  - 无空心抽象：编排方承载槽位顺序、帧登记与失败聚合，三个参与者各有实际收尾。
  - 共享机制（执行器、发件箱）没有为本功能增加分支。

### 测试质量

- **表征**：强度足够。断言使用完整帧序列与完整卡牌调用列表；L4、L5 的成员粒度构造确实把两种错法分开；前置断言防止空过（采纳了 TASK-01 评审 S2）。已知弱点是 L8、L9 的 Buff「不执行」格只能弱校验，已在类注释说明，参与者测试按原因直接覆盖。
- **编排方与参与者**：
  - `DungeonDepartureCoordinatorTests` 用替身逆序登记，验证槽位排序；用真实 Buff 与登记表参与者，验证 Buff 先读冻结受众。
  - `DungeonDepartureParticipantTests` 对三个参与者逐一覆盖十个原因的适用与不适用、冻结受众检查只用于三个原因、巨龙卡分支，以及 L1 的 `Ended=false` 边角。
  - TASK-03 的变异自检（把 Buff 槽位改为 `DeliveryAudience`）能被测试抓住。
- **结构**：有非空扫描与 8 个反例，有效。
- **替身等价性（TASK-06）**：见 SC-4，等价。

## 非阻断建议

- **N1**（建议优先处理）：AC-002 目前只靠一次 `git grep` 证明。登记表现在以具体类型注入约 20 个处理器，`RemoveParticipant` 对它们可见；`DungeonBuffProjection.ClearFrames` 也是同程序集的 internal 静态方法。以后的处理器可以绕过触发点直接收尾，不会有测试失败。建议照 `ItemLifetimeSourceTests` 或 `LockRemovalSourceTests` 的源码扫描写法加一条守护，并附一个违规反例：
  - `RemoveParticipant(` 只允许出现在 `DungeonDeliveryDepartureParticipant`；
  - `ClearFrames(` 只允许出现在 `DungeonBuffDepartureParticipant`；
  - 卡牌 `Cancel(` 只允许出现在卡牌参与者与 `GameCardCommandHandler`。

  这样 B1 中登记表豁免的说明才有强制力。
- **N2**：spec-result 的「行为变更」小节除 (a)(b)(c) 外，还应列出：
  - 上表中的其余四项；
  - L5、L7 的跨连接登记顺序变化（成功路径、单客户端不可观察）；
  - `TowerReturnCommands.cs` 越界修改与 4 处测试容器注册的授权记录（TASK-04 复审残留）；
  - L6、L10 使用 `CancellationToken.None` 的实现选择。

  「注意事项」小节交根 SC-12，应包含：
  - L6、L8、L9、L10 是否补 Buff 清除；
  - L3、L5～L10 是否补卡牌取消；
  - 巨龙卡离场清除只有参与者层测试，没有入口层表征；
  - 以后若有参与者对 `SessionDeparture` 交出帧，需要确认会话离开步骤内登记发件箱的兼容性（TASK-06 评审建议）。
- **N3**：Buff 参与者的 `FromFrozenAudience` 让参与者知道「哪些路径的会话取自冻结受众」，这是路径事实。L4、L7 交出的会话本来就取自冻结受众，参与者再查一次只是重复判定，真正需要检查的只有 L5。另一种做法是让路径把「会话不在冻结受众中」表达为成员事实（例如 `Session=null`），参与者就不必按原因区分受众检查。现方案经 Plan 修订明确选定，行为正确，只作简化建议。
- **N4**：`ProtocolAlgorithmFixture.Departures` 手工列出三个参与者，与生产登记重复；以后新增参与者时，直接构造处理器的协议测试会静默缺少该收尾。另外，没有登记表实参时它会静默新建一个登记表。建议从生产登记解析参与者集合，或在缺登记表时直接抛错（TASK-04 评审的可选建议仍未处理）。
- **N5**：
  - 回滚不触发的测试只覆盖 L1、L4；
  - L10 没有「触发点抛错 → 安图恩离场仍完成，失败交还会话离开编排」的用例（原 sink 循环同样没有）。

  可以各补一个替身用例，把 D10 在 L10 上的失败语义钉住。
- **N6**：`DungeonDepartureStructureTests` 的反例中缺少 `IOutboundOrdering`（TASK-03 评审 S3）。`Boundaries` 已经包含该类型，补一个 `TakesOrdering` 反例与 spec-001 对齐即可。

## 封存前置（不属本评审裁定，但 AC-007／AC-008 要求）

- `spec-result.md` 尚不存在：AC-007 的「行为变更」与「注意事项」小节、AC-005 的替换清单、AC-003 的改动闭包示例需要从 TASK-03～07 的 Result 汇总进去。
- `verification/completion-evidence.md` 尚不存在：AC-008 的完成提交对照需要在 B1 修正后的提交上重新产出。
- B1 修正后，需要对新提交复审 B1 本身及其直接影响，其余结论沿用本轮。即使复审通过，也不能替代完成验证。

## 复审（第 2 轮，HEAD d0b573b12）

```yaml
kind: rks-review
verdict: approved
target: fb41285c0..d0b573b125efc5662e98fb89a7a6802550dcd286
```

- **评审对象**：补救提交 d0b573b12，相对 17d51d55f 只改了两个测试文件（+61 行），生产代码没有变化。第 1 轮的其余结论不受影响，沿用。
- **B1 已解决**：
  - `ATypeOutsideTheVocabularyIsRefused` 新增四项：`DungeonDepartureCoordinator`、`IDungeonDepartureParticipant`、`IEnumerable<IDungeonDepartureParticipant>`、`DungeonDeliveryDepartureParticipant`。
  - `ADomainShapeOrANamedExemptionIsPermitted` 新增两条豁免：`IDungeonDepartureTrigger`、`DungeonRunDeliveryRegistry`。
  - 写法与 spec-001 先例一致，两条豁免现在都有具名理由，也都有会被拒绝的违规形状。
- **N1 已采纳**：`DungeonDepartureStructureTests.Only_the_participants_reach_the_shared_finishes` 扫描 `Server/src`，三类收尾只允许出现在以下文件：
  - `.RemoveParticipant(`：只允许登记表参与者。正则要求前面有点号，所以登记表自身的方法定义不会命中。全仓也没有其他同名方法（已用 `git grep` 核对）。
  - `ClearFrames(`：只允许 Buff 参与者与投影定义。
  - `IDungeonCardPresentationControl`：只允许 6 个文件，即接口、注册、生产者、卡牌参与者、`GameCardCommandHandler`、`GameSetPlayResultCommandHandler`。后两者是非离场场景，与第 1 轮的 grep 结果一致。

  测试另外断言三类都至少被扫描到一次，防止空扫描。执行方报告了变异自检（在 `GuardianAltarDeadlines.cs` 中加入违规调用，测试失败）；评审者为遵守只读约束，没有复做。
- **复跑**（Release）：构建 0 个警告、0 个错误；`Category=Unit` 全部已通过!：Pvf 37、HttpApi 1、Infrastructure 23、Networking 28、Host 25、Protocol 1144、Application 1427（比第 1 轮多 7 个，即新增的 InlineData 与扫描用例）。
- **残留（非阻断）**：
  - N1 的源码扫描没有常驻反例用例，只做过一次性的变异自检。可以照 `ItemLifetimeSourceTests` 的写法，把扫描逻辑抽成纯函数，再加一个内存文件反例。
  - N2 待写入 spec-result；N3～N6 维持为非阻断建议。
  - 封存前置不变：`spec-result.md` 与 `verification/completion-evidence.md` 需要在 d0b573b12 或其后的提交上产出。本复审不能替代完成验证。
