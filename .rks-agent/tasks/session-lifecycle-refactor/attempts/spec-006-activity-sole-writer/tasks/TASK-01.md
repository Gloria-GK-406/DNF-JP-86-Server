# TASK-01 — 活动存储、写入口登记、离开失效与双读对照钩子

## Task Unit Contract

- Revision: 1
- Outcome and references: 新增活动存储（Plan「存储形状」）并登记为玩法状态写入口；会话离开编排固定尾步使该会话持有的条目失效；`CharacterActivityReading` 加双读对照钩子（已接入种类集合为空，故行为零变化）。Spec RQ-001、RQ-004、RQ-006（机制）；AC-001、AC-004（尾步部分）；Plan T-001。
- Owned boundary: `Server/src/Dfo.Server.Application/Activities/`（新增存储文件、`ActivitiesRegistration.cs`、`CharacterActivityReading.cs` 的对照钩子）、`Server/src/Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs`（尾步一处调用与构造参数）；测试：`Server/tests/Dfo.Server.Application.Tests/Activities/` 新增存储测试、`Execution/GameplayWriteEntryTableTests.cs` 登记、离开编排相关测试夹具的构造补参（如 `Sessions/Lifecycle/SessionDepartureComposition.cs`）与新增离开失效测试。不改任何占用 owner。
- Required checks: Release 构建 0 警告（`dotnet build Server/86JP.Server.slnx -c Release`）；Application.Tests 与 Protocol.Tests 的 `Category=Unit` 全绿；`GameplayWriteEntryTableTests`、`GameplayStateCensusTests` 的失败身份不超出 `../verification/baseline.md` 所列集合（存储类型不得出现在未分类或未登记清单中）；离开编排相关测试类（`FullyQualifiedName~Sessions.Lifecycle`）通过。
- Result review: required — 存储的键别、暂存可见性与离开失效是后续 7 个单元的共同落点，形状错了（例如暂存在回滚后残留、按会话键种类按角色匹配）会被每个写方单元继承，而本单元的检查只覆盖存储自身语义，到双读对照才可能暴露。

## Detailed Plan

1. **存储**（`CharacterActivityStore.cs`，`internal sealed class CharacterActivityStore(IDomainTransactionAccessor transactions, ISelectedSessionDomainService sessions)`）：
   - 键别：在 Activities 内部定义按角色键种类集合 `CharacterActivityKeys.ByCharacter`（三种占位、`IllusionTowerSeat`、`BossTowerSeat`、`OrdinaryRun`、`DuelSeat`、`PracticeDuelSeat`、`PrivateStall`、`ExpertStoreOfCharacter`），其余为按会话键。与 spec-005 读取器的 `ICharacterKeyedActivityReader` 划分一致（专家商店按角色那一位除外：它在读取器中属按会话读取器，但 owner 按角色键；存储里它是按角色键）。
   - 已生效状态：每个按角色键的单一位一张 `Dictionary<CharacterId, SelectedSessionIdentity?>`；每个按会话键的单一位一个 `HashSet<SelectedSessionIdentity>`。可用按位索引的数组。
   - 写成员（每个调用 `GameplayWriteAssertion.Writing(...)`）：`Hold(CharacterActivity kinds, CharacterId character, SelectedSessionIdentity? holder, ActivityWrite write)`、`Drop(CharacterActivity kinds, CharacterId character, ActivityWrite write)`、`Hold(CharacterActivity kinds, SelectedSessionIdentity holder, ActivityWrite write)`、`Drop(CharacterActivity kinds, SelectedSessionIdentity holder, ActivityWrite write)`、`EndSession(SelectedSessionIdentity holder)`。kinds 跨键别或为 None 时抛 `ArgumentException`。按角色 Hold 的 holder 为空时取 `sessions.FindByCharacter(character)`。`ActivityWrite { Staged, Immediate }`，`Staged` 要求 `transactions.Current is { IsReadOnly: false }`，否则抛 `InvalidOperationException`。
   - 暂存：`ConditionalWeakTable<IDomainTransaction, Changes>`；首个暂存写入 `tx.Enlist(this, () => new Changes(...))` 并记入表；`Changes : ITransactionParticipant`（`CommitCanFail => false`，`PrepareAsync` 无事，`CommitAsync` 把暂存按顺序应用到已生效状态，`RollbackAsync` 丢弃）。暂存记录每个（位, 键）的最终值（持有／不持有＋holder）。
   - 读成员（不调用写断言）：`Read(SelectedSessionIdentity session, CharacterActivity wanted)`——按会话键位匹配精确 holder，按角色键位匹配 `session.CharacterId`；`ReadCharacter(CharacterId character, CharacterActivity wanted)`——wanted 含按会话键位则抛。读取时若 `transactions.Current` 可写且表中有其 `Changes`，先看暂存；`PrivateStall` 命中还要求 holder 非空且 `sessions.IsInWorld(holder)`。
   - `EndSession(holder)`：立即从全部按会话键集合移除 holder，从全部按角色键表移除 value == holder 的条目；不触及暂存（离开尾步不在事务中）。
   - 并发：与其他 owner 一样用短 `lock`。
2. **注册**：`AddActivities()` 中 `TryAddSingleton<CharacterActivityStore>()`。
3. **离开尾步**：`SessionDepartureCoordinator` 注入 `CharacterActivityStore`，`End` 的第一个 `Run(...)` 调用 `activities.EndSession(session)`，注释说明「先于选中释放：条目以持有会话为键，与释放无先后依赖，但放在首位使其他尾步失败不影响它」（措辞自定，不写编号）。补齐 `CommandHandlerArchitectureTests`／离开编排结构测试中对构造依赖的锁定（若有）。
4. **双读对照钩子**：`CharacterActivityReading` 注入 `CharacterActivityStore`；新增 `internal static readonly CharacterActivity Compared = CharacterActivity.None;`（后续单元扩充）。在 `Read`（按会话）与 `FirstConflict` 每次调用读取器之后，取 `reader.Kinds & Compared`，若非空，则用 `store.Read(session, mask)`（按角色入口用 `ReadCharacter`）比较两边在 mask 上的值，不等抛 `InvalidOperationException($"Activity store disagrees with {reader}: ...")`。注释写明它是迁移对照、切换时删除。
5. **写入口登记**：`GameplayWriteEntryTableTests.Types` 加入 `CharacterActivityStore`（以及其嵌套 `Changes` 若被判据列出），写成员 W、读成员 R。`GameplayStateCensusTests` 若要求登记持有可变状态的单例，存储走挂点（W 表）而非豁免。
6. **测试**（`Activities/CharacterActivityStoreTests.cs`，`Category=Unit`，经 `TestGameplay` 在执行器上运行，事务经测试中既有构造方式开启——参照 `DungeonParticipationDomainService` 的测试）：
   - 暂存：事务内可见、提交后可见、回滚后不可见；同一事务先 Hold 后 Drop 的最终值。
   - 立即：事务内外立即可见，事务回滚不撤销。
   - 无事务时 `Staged` 抛错；跨键别 kinds 抛错；`ReadCharacter` 问按会话键位抛错。
   - 键别：按会话键位只对精确 holder 可见（同角色另一代次读不到）；按角色键位对同角色任一会话的 `Read` 与 `ReadCharacter` 可见；holder 为空时取当前选中。
   - 摆摊：holder 不在世时不可见。
   - `EndSession`：清除以该会话为 holder 的全部条目，同角色另一代次 holder 的条目保留，holder 为空的条目保留。
   - 离开编排：在既有离开测试夹具上，会话持有若干条目（直接经存储写入），经离开编排离开后不再可读；某离开参与者注入失败时同样被清除（若既有夹具有失败注入方式就复用）。
   - 对照钩子：集合为空时行为不变由既有 Activities 测试证明；另写一个单元测试以测试专用方式验证不一致会抛（如把比较逻辑抽为内部静态方法单测，避免改动常量）。

## Result

- Outcome: done
- Changed:
  - 生产：新增 `Activities/CharacterActivityStore.cs`（`CharacterActivityKeys`、`ActivityWrite`、`CharacterActivityStore` 及私有暂存参与者 `Changes`）；`ActivitiesRegistration.cs` 登记单例；`CharacterActivityReading.cs` 注入存储，加 `Compared`（= None）、`Checked`／`Agree` 对照钩子（`Read`、`FirstConflict` 每次读取器调用后）；`SessionDepartureCoordinator.cs` 注入存储，`End` 第一个 `Run` 调用 `EndSession`。
  - 测试新增：`Activities/CharacterActivityStoreTests.cs`（12 例）；`SessionDepartureCoordinatorTests` 新增离开失效 Theory（正常／步骤与尾步其他部分失败两例）。
  - 测试登记与构造补参：`GameplayWriteEntryTableTests`（Types + 7 行：Hold／Drop×2、EndSession 为 W，Read／ReadCharacter 为 R）；`SessionDepartureStructureTests` 构造依赖清单；`SessionDepartureComposition`（`SessionDepartureDomain.Activities`，缺省按 Scope／Sessions 惰性建一个）、`SessionDepartureHarness.Activities`、`Departures` 夹具、`OnlineUserServiceTests`；`CharacterActivityReading` 的全部手工构造点改为新增的 `TestRequired.ActivityReading(sessions)`（`tests/Support/TestRequired.cs`，共 16 处，含 `ProtocolAlgorithmFixture`），`OccupancyDepartureTests` 用 `world.Activities`，`PrivateStoreVisitTests` 用其 accessor 建存储。
  - `CharacterActivityReadingTests.No_activity_type_holds_mutable_state`：扫描排除存储及其嵌套类型与枚举，允许字段持有存储（见 Remaining）。
- Why：
  - 按位索引数组（每位一张表／一个集合），暂存记每个（位，键）的最终值；`EndSession` 只比较已生效状态的 holder，不碰暂存。
  - 摆摊的「在世」判断在锁外调用 `IsInWorld`，避免存储锁与会话登记锁嵌套。
  - 对照比较抽为 `internal static Agree`，测试直接验证不一致抛错，不改常量。
- Checks（原始输出在 scratchpad `spec006/`）：
  - `dotnet build Server/86JP.Server.slnx -c Release`：0 警告 0 错误（`build.txt`）。
  - Application.Tests `Category=Unit`：1611 通过 0 失败；Protocol.Tests `Category=Unit`：1155 通过 0 失败。
  - `GameplayWriteEntryTableTests|GameplayStateCensusTests`：17 例中 2 例失败，内容与基线相同（未分类 8 个＝`EntryService` 2、`PartyService` 两利息接口各 3；普查 14 个未登记持有者）；存储在普查中为 write entry，不在任何失败清单（`guards.txt`）。
  - `Sessions.Lifecycle|Activities`：170 通过 0 失败。
  - 补充：受改动夹具的测试类（OnlineUser／会话世代／入场／私摊访问等）427 通过 3 跳过；构造补参涉及的 10 个测试类（含 PVF）失败只有 `DimensionDungeonTests` 2 例，均在 `baseline-failures.txt`；`check.py` 通过。
- Remaining：
  - 计划未预见 `CharacterActivityReadingTests.No_activity_type_holds_mutable_state`（spec-005「Activities 无状态」守护）会因存储落在 Activities 命名空间而失败。最小处理：在该测试中排除存储及其嵌套类型（状态由写入口表／普查把关）、排除枚举（`ActivityWrite.value__`），并允许字段持有存储；守护对其余 Activities 类型的约束不变。
  - 手工构造 `CharacterActivityReading` 的测试站点比 Owned boundary 列出的多（16 处，散在 Characters／World／Game／Support），只做构造补参，经共享 `TestRequired.ActivityReading` 给每个读取一个无人写入的独立存储；后续单元扩充 `Compared` 时，这些手工世界若需对照，须让 owner 与读取共用同一存储实例。

## Quick Review

独立快速评审，第 1 轮。对象：TASK-01 合同 Revision 1、执行第 1 轮 Result；改动为基于 `2bdf71c9d` 的未提交工作区（生产 3 个修改文件 + 新增 `CharacterActivityStore.cs`，测试 23 个修改文件 + 新增 `CharacterActivityStoreTests.cs`）。依据：spec.md RQ-001／RQ-004／RQ-006、AC-001／AC-004，plan.md「Approach and Shared Decisions」；评审准则 Task Unit + Code（局部范围）。

```yaml
kind: rks-review
verdict: changes_required
```

复核证据：
- `dotnet test Dfo.Server.Application.Tests -c Release --filter "Activities|Sessions.Lifecycle|GameplayWriteEntryTableTests|GameplayStateCensusTests"`：187 例，185 通过，2 例失败为写入口表（未分类 8 个＝`EntryService` 2、`PartyService` 两利息接口各 3）与普查（14 个未登记持有者），与 `verification/baseline.md` 一致；存储不在任何失败清单中。`dotnet build Server/86JP.Server.slnx -c Release` 0 警告 0 错误（增量构建）。
- 存储语义逐项核对：键别划分与 Plan 一致（专家商店按角色一位在存储中为按角色键）；按会话键只对精确 holder 命中，按角色键按 `session.CharacterId` 命中；Hold 的 holder 为空时取 `FindByCharacter`；暂存经 `Enlist(this, …)` 同一事务只登记一次，`ConditionalWeakTable` 找回，读取只在 `Current` 可写时叠加且从不登记；`DomainTransaction` 在提交开始即 settled，提交与回滚后 `Current` 为空，无残留暂存可见；回滚清空暂存；立即写入不受回滚影响；无可写事务的 Staged 抛错；跨键别／None 抛错；`ReadCharacter` 问按会话键抛错；`EndSession` 只删已生效状态中 holder 精确相等的条目，同角色其他代次与无 holder 条目保留；摆摊命中要求 holder 非空且 `IsInWorld`，在锁外询问；读成员不调写断言，写成员全部调用。
- 离开尾步：`End` 首个 `Run` 调用 `EndSession`，每个 `Run` 独立捕获；`DepartAsync` 在全部步骤（含失败步骤）之后必经 `End`；新增 Theory 覆盖步骤失败与尾步其余部分失败两种情况。
- 对照钩子：`Compared = None` 时 `reader.Kinds & Compared` 恒为 None，不读存储、不改变返回值；`Agree` 只比较 `compared` 掩码内的两边值，三处读取路径（`Read`、`Conflict`、`ConflictOfCharacter`）各自用对应存储读法；按角色入口只接受 `ICharacterKeyedActivityReader`，其种类全在按角色键内，扩充集合后 `ReadCharacter` 不会因按会话键位抛错。
- 写入口登记：`Types` 加入存储，5 个写成员为 W，2 个读成员为 R（ReadNote）；嵌套 `Changes` 不被列出且测试通过。

发现：

1. **【阻塞】`PrivateStoreVisitTests.cs` 整文件换行符被改写。** 该文件在仓库中为 CRLF（`git ls-files --eol` 显示 `i/crlf w/lf`），本单元写回时转成了 LF，`git diff` 因此显示 522 行改动，而 `git diff -w --ignore-cr-at-eol` 只有 1 行构造补参。后果：违反「既有测试只允许补构造参数」的可审计性（RQ-009／AC-009 依赖 `git diff` 对照测试改动），并污染整文件 blame。最小修正：把该文件恢复为 CRLF，只保留那一行构造补参；提交前用 `git diff --stat` 确认为 1 行改动。其余修改文件换行符均未变。

2. 【非阻塞，后续写方单元继承的形状风险】同一（种类，键）在同一事务中混用暂存与立即写入时，结果依赖顺序：事务体内的立即写入会被本事务暂存值在读取时遮盖、并在提交时被覆盖；在提交应用阶段（此时 `Current` 已为空）做的立即写入与本存储 `Changes` 的提交先后取决于登记顺序。Plan 中 O1（`TryClaim`／`Release` 暂存、`ReleaseCommitted` 立即）正是混用的种类。建议在 O1 单元确认这两条路径不会在同一事务对同一角色交错，或在存储注释中写明「一个（种类，键）在一个事务中只用一种写入方式」的不变量；本单元无需改动。

3. 【非阻塞，已在 Result 中记录】测试中 16 处经 `TestRequired.ActivityReading` 构造的读取各自持有一个无人写入的存储；后续单元扩充 `Compared` 后，凡这些手工世界里 owner 产生了已对照种类的占用，对照钩子会抛错，需改为 owner 与读取共用同一存储实例。属于后续单元的工作量提示，不是本单元缺陷。

4. 【非阻塞】`CharacterActivityReadingTests.No_activity_type_holds_mutable_state` 的调整（排除存储、其嵌套类型与枚举，允许字段持有存储）范围最小、理由在 Result 中说明，存储的状态由写入口表与普查把关，接受。

### 第 2 轮

```yaml
kind: rks-review
verdict: approved
```

- 发现 1（阻塞）已解决：`PrivateStoreVisitTests.cs` 恢复为 CRLF（`git ls-files --eol` 为 `i/crlf w/crlf`），`git diff --stat` 只有 1 行构造补参；其余改动文件换行符不变，总改动由 26 文件 165+／44− 组成，不再含整文件改写。
- 复核：`PrivateStoreVisitTests|CharacterActivityStoreTests|SessionDepartureCoordinatorTests` 43 例全部通过；修复未引入其他改动。
- 非阻塞发现 2 由 TASK-02（O1）承接，发现 3、4 维持第 1 轮结论。
