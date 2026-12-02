# TASK-03 — 副本离开机制（契约、编排方、顺序表、三个参与者），空跑

## Task Unit Contract

- Revision: 1
- Outcome and references: 按 Plan「层次与位置」建成副本离开触发点契约、编排方、槽位顺序表、参与者契约，以及 Buff、卡牌、登记表三个参与者及其登记。本单元不让任何离场路径调用新机制，现有路径保持原样，只验证机制本身。覆盖 RQ-003、RQ-004、RQ-005，以及 AC-003、AC-004；Plan T-002。
- Owned boundary:
  - 生产代码：新增 `Server/src/Dfo.Server.Abstractions/World/DungeonDeparture.cs`；新增 `Server/src/Dfo.Server.Protocol/Game/Dungeons/Departure/` 下的文件；在 `Game/CharacterBuffs`、`Game/CardReward`、`Game/Dungeons` 中新增参与者，并在各自的注册处登记；在 `DungeonBuffProjection` 中新增纯函数 `ClearFrames`，`ClearAsync` 改为在它之上实现，外部行为不变。
  - 测试：新增编排方测试与结构测试。
  - 不改任何离场路径，不改表征测试。
- Required checks:
  - Release 构建 0 警告；
  - 新测试通过；
  - TASK-01、TASK-02 的表征测试类通过；
  - `Category=Unit` 全绿；
  - `python -B Tool/ProjectReferences/check.py` 通过；
  - 三项非 Unit 守护的失败身份不超出 `verification/baseline.md`。新编排方不持有可变状态，因此不应出现在普查违规中。
- Dependencies: TASK-01、TASK-02
- Result review: required — 这里的接口与参与者规则会被 TASK-04 到 TASK-06 的十条路径直接使用。适用规则写错（原因集合或成员筛选）时，要等路径迁移后才会被表征测试发现，返工面最大。

## Detailed Plan

### 契约（Abstractions）

签名照 Plan「层次与位置」：`DungeonDepartureReason`（十个值）、`DungeonDepartingMember`、`DungeonDeparture`、`IDungeonDepartureTrigger`。注释写明以下三点：

- 触发点只在域离场已提交（或无事务中止已成功）之后调用；
- 成员的 `Ended` 表示本次域离场确实释放了该角色；
- 失败语义：全部参与者执行后才抛出。

### Protocol 机制（`Game/Dungeons/Departure/`，均为 internal）

- `DungeonDepartureSlot`（名称，按引用比较）。
- `DungeonDepartureSlots`：`Presentation`、`General`、`DeliveryAudience`，以及 `Ordered`。注释说明为什么 Buff 必须先于登记表移除：Buff 读取的是冻结受众。
- `IDungeonDepartureParticipant`、`IDungeonDepartureContext`。
- `DungeonDepartureCoordinator`：
  - 构造时拒绝未知槽位；
  - 按槽位稳定排序；
  - 执行流程见 Plan；
  - 帧在参与者成功后才登记；
  - 失败记 Warning 日志（参与者类型、原因、run），全部执行后再抛出。
- 登记扩展：`AddDungeonDepartureParticipant<T>()`，用 `TryAddEnumerable` 以单例登记；`IDungeonDepartureTrigger` 在 `DungeonsRegistration` 中以单例登记为编排方。

### 三个参与者（适用规则以 Plan 为准，在类注释中列出原因集合与成员筛选，并引用 Spec 收尾矩阵）

- `Game/CharacterBuffs/DungeonBuffDepartureParticipant`：
  - 依赖 `DungeonRunDeliveryRegistry`、`ISelectedSessionDomainService`；
  - 先读 `registry.Find(run)`，再对符合条件的成员调用 `context.Send(session, ClearFrames(snapshot, character))`，帧为空时不发送。
- `Game/CardReward/DungeonCardDepartureParticipant`：依赖 `IDungeonCardPresentationControl`。
- `Game/Dungeons/DungeonDeliveryDepartureParticipant`：依赖 `DungeonRunDeliveryRegistry`，调用 `RemoveParticipant`。

### 测试

1. 编排方测试，放在 `Server/tests/Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonDepartureCoordinatorTests.cs`，用替身参与者和记录型发件箱，覆盖 AC-003 的五种情形：
   - 槽位顺序；
   - 未知槽位被拒；
   - 快照为空；
   - 失败注入：其余参与者照常执行，失败者的帧不登记，单个失败原样抛出，多个失败合并抛出；
   - 重复触发。
2. 参与者测试，放在同目录或各自切片的测试目录中，覆盖：
   - 每个参与者对每个原因的适用与不适用；
   - Buff 对「会话不在冻结受众」「会话不在世」「快照为空」不发帧；
   - **巨龙卡分支**：入场生效卡清除，且 run 的 `ModeState` 已抽到通关卡时追加 `CharacterBuffAdded`。TASK-01 评审建议 S1：这个分支目前没有任何测试；
   - 登记表在 `ReturnTimer`、`AntonRaidMember` 下移除全部成员，其余原因只移除已结束成员；
   - 卡牌只在三个原因下执行，且不论成员是否已结束；
   - L1 两种不可达边角迁移后的规则：在参与者层直接断言「`Ended=false` 的成员不清 Buff、不移除登记，但会取消卡牌」。
3. 结构测试，放在 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureStructureTests.cs`，复用 `SessionDepartureStructureTests.Boundaries` 与 `Violations`：
   - 扫描 Protocol 程序集中实现 `IDungeonDepartureParticipant` 的类型，断言无违规；
   - 用测试自己的合规参与者与反例，证明扫描不是空扫且能拒绝违规；
   - 断言槽位只在 `DungeonDepartureSlots` 中定义；
   - 断言编排方构造参数恰为 `IEnumerable<IDungeonDepartureParticipant>`、`IGameCommandOutbox`、`ILogger<DungeonDepartureCoordinator>`。
4. 在结果中写出「新增一种副本 Buff 清除」的改动闭包示例（AC-003）。

### 注意

- 写入口表（`GameplayWriteEntryTableTests`）与普查的规则：编排方与参与者不持有自己的可变状态；登记表的写入口分类不变。若普查或写入口表要求登记新类型，按其规则补登记，并在结果中说明。
- 本单元结束时，新机制没有调用方；表征测试应与之前完全一致地通过。

## Result

- Outcome: done

### Changed

- 契约（Abstractions）：新增 `Server/src/Dfo.Server.Abstractions/World/DungeonDeparture.cs`，含 `DungeonDepartureReason`（十个值，与 L1～L10 一一对应）、`DungeonDepartingMember`、`DungeonDeparture`、`IDungeonDepartureTrigger`。注释写明：只在域离场已提交或无事务中止成功后调用；`Ended` 表示本次域离场确实释放了该角色；全部参与者执行后才抛出失败。
- 机制（`Server/src/Dfo.Server.Protocol/Game/Dungeons/Departure/`，均为 internal）：
  - `DungeonDepartureSlots.cs`：`DungeonDepartureSlot`（按引用比较）与唯一顺序表 `Presentation → General → DeliveryAudience`；注释说明 Buff 读冻结受众，所以必须先于登记表移除。
  - `IDungeonDepartureParticipant.cs`：参与者契约与 `IDungeonDepartureContext.Send`（不提供事务、工作单元、发件箱）。
  - `DungeonDepartureCoordinator.cs`：构造时拒绝未知或空槽位，按槽位稳定排序；参与者完成后才把它交出的帧按交出顺序经 `RegisterExplicitAsync(session.ConnectionId, new(frames, []))` 登记；参与者或其登记失败时记 Warning（参与者类型、原因、run），继续执行其余参与者；结束后单个失败原样抛出（`ExceptionDispatchInfo`），多个合并为 `AggregateException`。参与者结束后，上下文关闭，迟到的 `Send` 被拒绝；空帧列表不登记。不持有可变状态。
  - `DungeonDepartureParticipantRegistration.cs`：`AddDungeonDepartureParticipant<T>()`，用 `TryAddEnumerable` 以单例登记。
- 参与者及登记：
  - `Game/CharacterBuffs/DungeonBuffDepartureParticipant.cs`（`Presentation`）：适用原因为 PartyReturn、GiveUp、PartyLeave、ReturnTimer、NewRun、ReturnToSelection。快照非空时，对「已结束、有会话、会话在世」的成员 `Send(session, ClearFrames(snapshot, character))`，帧为空时不发。另外，ReturnTimer、NewRun、ReturnToSelection 三个原因还要求会话在 `registry.Find(run)` 中，因为这三条路径的现状对象取自冻结受众；PartyReturn、GiveUp、PartyLeave 不检查冻结受众，因为现状对象是路径给出的当前会话。在 `CharacterBuffRegistration` 中登记。
    - 按 Plan 修订 b4a70c7c5 调整：最初对六个原因一律检查冻结受众。但现行 L2、L3 的 `ClearAsync` 不检查冻结受众，而且先移除登记再清 Buff；一律检查会让「会话代次不在冻结受众中」时少发清除帧。控制器采纳这个风险后修订了 Plan，本单元已按修订后的规则实现。
  - `Game/CardReward/DungeonCardDepartureParticipant.cs`（`General`）：适用原因为 PartyReturn、GiveUp、ReturnTimer；对全部成员调用 `Cancel`，不论是否已结束。在 `CardRewardRegistration` 中登记。
  - `Game/Dungeons/DungeonDeliveryDepartureParticipant.cs`（`DeliveryAudience`）：适用全部原因；原因为 ReturnTimer 或 AntonRaidMember 时移除全部成员，其余原因只移除已结束成员，调用 `RemoveParticipant`。在 `DungeonsRegistration` 中登记；同处以单例登记 `IDungeonDepartureTrigger → DungeonDepartureCoordinator`。
- `DungeonBuffProjection`：新增纯函数 `ClearFrames(run, characterId)`；`ClearAsync` 保留 null run 与 `IsInWorld` 检查，改为在它之上实现，帧与登记方式不变。
- 测试：
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonDepartureCoordinatorTests.cs`（9 个）覆盖 AC-003 的五种情形：①槽位顺序（替身逆序登记），以及真实 Buff 与登记表参与者下「Buff 读到移除前的冻结受众」；②未知槽位和空槽位被拒；③快照为空时 Buff 不发帧，登记照常移除，卡牌照常取消；④失败注入：单个失败原样抛出，其余参与者照常执行，失败者的帧不登记，Warning 日志含参与者、原因与 run，已执行的登记表移除不回滚；多个失败合并抛出；发件箱拒收计为该参与者失败；迟到帧被拒；⑤重复触发（ReturnTimer，三个参与者都执行）不再发帧、不再移除、不再取消，也不记日志。
  - `Server/tests/Dfo.Server.Protocol.Tests/Game/Dungeons/DungeonDepartureParticipantTests.cs`（46 个，含共享夹具 `DungeonDepartureWorld`；使用真实 `SelectedSessionDomainService` 与登记表）：三个参与者对十个原因各自的适用与不适用；Buff 在「不在世／快照为空／未结束／无会话」时不发帧；Buff 的冻结受众检查只用于三个原因：ReturnTimer、NewRun、ReturnToSelection 下，会话不在冻结受众中时不发帧；PartyReturn、GiveUp、PartyLeave 下，会话不在冻结受众中时仍发帧；巨龙卡分支（TASK-01 评审 S1）：清卡；`ModeState` 抽到同一张通关卡时追加 `CharacterBuffAdded(card, 0)`，抽到别的卡或无 ModeState 时不追加；非生效卡与普通 run 无帧；登记表在 ReturnTimer、AntonRaidMember 下移除全部成员，其余原因只移除已结束成员；卡牌只在三个原因下取消，且已结束和未结束成员都取消；L1 边角：`Ended=false` 的 PartyReturn 成员不清 Buff、不移除登记，但卡牌被取消；`ProtocolModule` 登记了单例触发点，且恰好登记了三个单例参与者。
  - `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureStructureTests.cs`（13 个）：复用 `SessionDepartureStructureTests.Boundaries/Violations` 扫描生产程序集中的参与者及其嵌套类型，结果无违规；扫描能找到三个生产参与者和测试自己的合规参与者及嵌套步骤；8 个反例被拒（含嵌套步骤持有发件箱、`Lazy<GameplayOutboxes>`）；槽位只在 `DungeonDepartureSlots` 中定义，第二张表被拒；编排方构造参数恰为 `IEnumerable<IDungeonDepartureParticipant>`、`IGameCommandOutbox`、`ILogger<DungeonDepartureCoordinator>`。
- 未改任何离场路径（`GamePartyTransitionCommandHandler`、`DungeonReturnTimerCommands`、`DungeonEntryCommandPhases`、`DungeonSelectionCommandPhases`、`AntonRaidDeadlines`、`GuardianAltarDeadlines`、`DungeonRunDepartureParticipant`），也未改 TASK-01/02 表征测试；新机制目前没有调用方。

### Why

按 Plan「层次与位置」建成触发点与参与者机制，供 TASK-04～06 的十条路径直接调用。原因集合与成员筛选写在各参与者的代码和类注释中，并引用 Spec 收尾矩阵，所以路径迁移时只需交出成员事实，不必再写路径分支。

### Checks

1. `dotnet build Server/86JP.Server.slnx -c Release`：0 警告，0 错误。
2. 新测试：Protocol 55 个（编排方 9、参与者 46）、Application 结构测试 13 个，全部通过。表征测试过滤 `DungeonDepartureFinishCharacterizationTests|DungeonDepartureCommandFinish|DungeonDepartureProtocolCharacterizationTests`（与新测试、`SessionDepartureStructureTests`、`GiantDragonBuffProjection` 一起运行）全部通过（Application 40 个），与本单元前一致。以上为按 Plan 修订调整后重跑的结果。
   - 变异自检：把 Buff 参与者的槽位改为 `DeliveryAudience` 后，槽位顺序测试与重复触发测试失败（2 个），已还原。
3. `Category=Unit`：全部通过，Application 1416、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
4. `python3 -B Tool/ProjectReferences/check.py`：通过（13 个生产项目，32 个直接引用）。
5. 三项非 Unit 守护：21 个中 3 个失败，失败身份与 `verification/baseline.md` 完全一致。调整后已重跑。
   - not classified 8 条：`EntryService` 2 条，`PartyService` 6 条。
   - NOT LISTED 1 条：`CeraShopRuleService.cs:123`。
   - 普查违规 14 个：名单相同。编排方与参与者没有进入违规名单；写入口表和普查都没有要求登记新类型。

### 「新增一种副本 Buff 清除」的改动闭包（AC-003）

假设要新增一种「某活动副本的专属 Buff」，在离开副本时清除。改动只有两处，都在所属切片内：

1. 新增参与者 `Game/<切片>/EventDungeonBuffDepartureParticipant.cs`：

   ```csharp
   internal sealed class EventDungeonBuffDepartureParticipant(DungeonRunDeliveryRegistry registry, ISelectedSessionDomainService sessions)
       : IDungeonDepartureParticipant
   {
       public DungeonDepartureSlot Slot => DungeonDepartureSlots.Presentation; // reads the frozen audience
       public ValueTask DepartAsync(DungeonDeparture departure, IDungeonDepartureContext context, CancellationToken ct)
       {
           // declare reasons + member filter here; hand frames to context.Send(session, frames)
       }
   }
   ```

2. 在该切片的注册处加一行：`services.AddDungeonDepartureParticipant<EventDungeonBuffDepartureParticipant>();`

以下部分都不改：编排方、触发点契约、槽位顺序表（`Presentation` 已有）、十条离场路径、其他参与者。结构测试会自动扫描到新参与者，并检查它没有注入边界类型。

### Remaining

- 重复触发的边界：PartyReturn、GiveUp、PartyLeave 不检查冻结受众，所以同一离开重复触发时，在世会话会再次收到 Buff 清除帧。这只多发帧，不改变状态；现有路径都不会重复触发。重复触发测试改用 ReturnTimer，测试注释写明了这一点。
- 新机制目前没有调用方；`ClearAsync` 留到 T-006 删除。

## Result Review

### Independent Quick Review R1

```yaml
kind: rks-review
verdict: approved
```

- 评审对象：TASK-03 Result（执行轮 1，Contract Revision 1），基于 HEAD `b4a70c7c5`（含 Plan 对 Buff 规则的修订）的未提交改动：`DungeonDeparture.cs`、`Game/Dungeons/Departure/` 四个文件、三个参与者、`DungeonBuffProjection.cs`、三个注册文件、三个新测试文件。
- 依据：plan.md「层次与位置」；spec.md 现状收尾矩阵、RQ-003～RQ-005、AC-003、AC-004；TaskContract Constraints（D10）。评审方法为 reviewing-work 的 Task Unit 与 Code 准则，只做本单元范围内的局部检查。
- 复核：`dotnet test Server/tests/Dfo.Server.Protocol.Tests -c Release --filter 'FullyQualifiedName~DungeonDeparture'` 通过 55 个；`dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --filter 'FullyQualifiedName~DungeonDeparture|FullyQualifiedName~SessionDepartureStructure'` 通过 67 个（含 TASK-01/02 的表征测试）。全量 Unit、三项守护与引用检查未重跑，沿用 Result 的记录。

#### 结论依据

1. **参与者规则与 Plan 一致，能复现收尾矩阵。** 逐条对照了现状代码：
   - L1：`GamePartyTransitionCommandHandler.cs:245-268`；L2：同文件 `:388-404`；L3：`.Stages.cs:492-497`；L4：`DungeonReturnTimerCommands.cs:57-73`；L5：`DungeonEntryCommandPhases.cs:130-139`；L6：同文件 `:516-526`；L7：`DungeonSelectionCommandPhases.cs:98-113`；L8：`AntonRaidDeadlines.cs:136-141`；L9：`GuardianAltarDeadlines.cs:34-36`；L10：`DungeonRunDepartureParticipant.cs`。
   - Buff 的六个原因，以及「已结束、有会话、在世」的筛选都与矩阵一致。只有 ReturnTimer、NewRun、ReturnToSelection 检查冻结受众，分别对应 L4 的 `frozen`、L5 的 `Find(previous).Contains`、L7 的 `attached`。L7 只在有公会 Buff 或入场巨龙卡时才读受众，这个前置条件与 `ClearFrames` 是否为空等价。L1～L3 现状不检查冻结受众，而且先移除登记再清 Buff，参与者对这三个原因也不检查，因此槽位顺序对它们不产生差异。
   - 卡牌只在三个原因下执行，对全部成员取消；登记表在 ReturnTimer、AntonRaidMember 下移除全部成员，其余原因只移除已结束成员。L6、L8、L9、L10 都只有登记表收尾，与矩阵一致。
   - L5 现状在每个成员上交替执行「清 Buff → 移除」。改为先对全部成员清 Buff、再统一移除后，不影响冻结受众判断，各成员的帧顺序也不变。
2. **`ClearFrames` 等价。** 公会 Buff 分支、巨龙卡分支（包括 `ModeState` 抽到同一张卡时追加 `CharacterBuffAdded`），以及两者都不满足时返回空，都与原分支一一对应。`ClearAsync` 保留 null run 与 `IsInWorld` 检查；帧为空时不登记，与原来的 `CompletedTask` 一致；登记方式仍为 `RegisterExplicitAsync(connection, new(frames, []))`。外部行为不变。
3. **编排方符合 Plan。**
   - 槽位按引用比较，未知或为空的槽位在构造时被拒绝；排序稳定。
   - 帧在参与者完成后才登记，按交出顺序登记；上下文关闭后，迟到的 `Send` 被拒绝。
   - 参与者失败时记 Warning，其余参与者继续执行；失败者的帧丢弃；单个失败用 `ExceptionDispatchInfo` 原样抛出，多个失败合并为 `AggregateException`。
   - 唯一字段是只读的参与者数组，编排方不持有可变状态。构造参数恰为参与者集合、发件箱与日志。
4. **结构测试有效。** 复用 `SessionDepartureStructureTests.Boundaries/Violations`，扫描范围包括参与者及其嵌套类型。非空扫描既找到三个生产参与者，也找到测试自己的合规参与者及其嵌套步骤。8 个反例被拒，其中包括嵌套步骤持有发件箱和 `Lazy<GameplayOutboxes>`。另有测试断言槽位只在 `DungeonDepartureSlots` 中定义，并用第二张表的反例证明会被拒绝。
5. **未越界。** `git status` 显示改动只在 Owned boundary 内，没有改动任何离场路径或表征测试。新机制目前没有调用方。

#### 必改点

无。

#### 建议（可选，不阻塞）

- S1（提交 TASK-04 控制器）：按 Plan，L1 的成员为「回城成员」加上「结束集合中不在回城成员内的角色」，而卡牌参与者对全部成员取消。这样卡牌取消会扩展到后一类角色。现状只对回城成员取消（`GamePartyTransitionCommandHandler.cs:247-248`）。这类角色在成功路径上可以出现：run 成员不在世，或当前视图加载失败时，不会被收入 `returning`，但 `EndWholeRunAsync` 仍会释放他们。实际影响多半为空：会话不在世时，卡牌展示本来就无处投递。但 RQ-008 只列了这种情况下的 Buff 补发（候选 c），没有列卡牌取消。TASK-04 迁移 L1 时，应在结果中列出这一差异并说明理由，或者论证它不可观察。
- S2：如果一个参与者为多个会话交出帧，而发件箱在登记第 2 个会话时失败，第 1 个会话的帧已经登记，所以「失败者的帧不登记」只对参与者自身抛错时严格成立。现有三个参与者中只有 Buff 会交出帧，而且原有路径的逐个 `ClearAsync` 也是同样的部分结果，因此不改变行为。建议在编排方注释中写明这一边界。
- S3：反例中缺少 `IOutboundOrdering`。`Boundaries` 已包含该类型，RQ-004 也点名了「出站排序」，可以照 spec-001 的 `TakesOrdering` 补一个反例。
- S4：`OperationCanceledException` 现在也按普通失败处理：记 Warning、继续执行其余参与者，多个时被合并为 `AggregateException`。目前只有 Buff 的登记会用到 token，所以实际只会原样抛出单个 OCE。以后如果加入更多会使用 token 的参与者，可以考虑在取消时直接抛出 OCE。
