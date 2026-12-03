---
kind: rks-review
verdict: approved
rounds:
  - round: 1
    target: git diff f451ab65d..f1a4b8b55（TASK-01..TASK-07 全部提交）
    verdict: changes_required
  - round: 2
    target: f1a4b8b55 之上未提交的 TASK-08 修正（工作树）
    verdict: approved
scope: 完整结果审查（sdd-standard，long-running）；AC-014／RQ-016 只核对准备情况
reviewer: 全新独立审查者（Claude Opus 5.5），未参与契约、规格、计划或任何单元的实施与审查
---

# 完整结果审查：托管活动自注册框架

最终结论（第 2 轮，对应 f1a4b8b55 加上 TASK-08 未提交改动的集成结果）为 `approved`。第 1 轮全文保留在下方，第 2 轮记录在文末。

# 第 1 轮（`changes_required`）

## 审查依据

- 治理来源：`TaskContract.md`（rev 2）及其审查、`spec.md`（RQ-001..RQ-016、AC-001..AC-015）、`plan.md`、`tasks/TASK-01..07.md`（含 Result、Result Review 与控制者裁定）、`Document/tasks/self-registering-activities/gm-rejection-differences.md`。
- 仓库规则：`AGENTS.md`、`Document/ArchitectureReview.md`（按其分级裁定架构漂移）、`Architecture.md`、`ArchitectureBaseline.md`、`EventsAndNotifications.md`、`DatabaseSchemaMigration.md`、`gm-web-admin.md`、新增 `ManagedEvents.md`。
- 适用的审查参考：reviewing-work 的 Code 与 Deliverable 两项（代码与文档混合交付）。

## 本次独立运行的检查（HEAD `f1a4b8b55`）

| 命令 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 通过，0 警告 0 错误 |
| `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 9 个测试程序集共 3,002 项通过，0 失败，0 跳过 |
| `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEvent'` | 33 项通过 |
| `cd Web/gm-admin && npm test -- --run`；`npm exec -- tsc --noEmit` | 18 个文件 202 项通过；类型检查退出 0 |

未运行全量测试与 PVF 用例，这两项属于验证阶段。

## 行为保持（git 核对）

- `entry.frames.txt`、`refresh.frames.txt`、`gameplay.parameters.txt`：`git diff ab755cb4b HEAD` 为空，自 TASK-01 起逐字节未变。
- `town-return.frames.txt`：自 TASK-05 提交 `3a1312796` 起未变，只在该提交中出现过一次。它与生产改动在同一提交中加入，所以“先在旧代码上录制”只能依据 TASK-05 的 Result 与两轮审查中的本地 `cmp` 证据，本次没有独立重放。这是证据边界，不是发现的缺陷。
- `management.replay.txt`：相对 `ab755cb4b` 共 77 行变化。用脚本逐行比对后确认：77 行与差异清单中登记的 77 个行号一一对应，没有漏登，也没有多登；每行步骤名不变，启用、状态、期次三个字段不变；不存在由拒绝变为接受的行。变化只有三类：文案统一、比武与周签到各 2 处收紧、由收紧引起的修订号偏移。

## 需求覆盖

| 需求 | 证据 | 结论 |
|---|---|---|
| RQ-001 | `Abstractions/Events/ManagedEventDeclaration.cs` 提供必选声明和 4 个可选能力；14 份声明 `*Event.cs` 分别放在 Characters、World、Guilds、Events 各自的领域；`ManagedEventExtensionTests` | 满足 |
| RQ-002 | `ManagedEventRegistration.AddManagedEvent<T>` 在组合阶段校验 ID、类型键、初始配置及定时行顺序；`ManagedEventRegistrationTests` | 满足 |
| RQ-003 | `ManagedEventConfigurationDomainService` 是唯一的通用变更实现；`JoustEvent` 与 `WeeklyAttendanceEvent` 通过声明接入；`ManagedEventFrameworkArchitectureTests.Production_has_one_period_rule_and_one_common_change_validator` 及其反例 | 满足 |
| RQ-004 | 回放与差异清单逐行对应（见上） | 满足；TASK-06 记录的可见变化（入口类活动不再显示“新建期次”菜单）尚未写入差异清单，交由 T-008 补齐（见“准备情况”） |
| RQ-005、RQ-007 | Protocol `ManagedEvents` 切片：`ManagedEventClientProjection` 按锚点和显式顺序组帧，`EventsChangedHandler` 处理刷新；4 个参与者登记在各自切片；入场、刷新、回城录制未变；`ManagedEventClientParticipantTests` | 满足 |
| RQ-006 | `EventsChanged(EventRefreshReason)` 不再有其他成员（守护 `ExtraNotificationProperties`）；刷新处理已移出签到切片；入场工厂和回城投影只引用锚点 | 满足 |
| RQ-008 | `IsOpenAsync<TDeclaration>`；`ManagedEventOpenQueryArchitectureTests`；对生产源码扫描各活动数字 ID，除声明外无散落字面量 | 满足 |
| RQ-009 | `GameplayParameterRuleService` 引用声明常量，并通过 `DropDrawMultiplierParameters.Read` 读取倍率；参数录制未变；`GameplayParameterBoundaryTests` 通过 | 满足 |
| RQ-010 | `ManagedEventEntry.Parameters` 与 `SupportsNewSeason`；`GmEventsHttpTests` | 满足 |
| RQ-011 | `activityViews.ts` 登记表、`EventEditor`／`EventActions` 共享组件；`activityViews.test.ts`、`activityTypeBranches.test.ts`、`ManagedEventTypeManifestTests` | 满足 |
| RQ-012、RQ-013 | 结构版本 v63；`ManagedEventConfigurationUpgrade` 只删除旧事件的投递记录和事件行，重建配置表并清空协调表；`ManagedEventConfigurationMigrationTests` 覆盖 v62 拒绝启动、迁移后版本号、其他数据保留，以及迁移后可打开 | 满足 |
| RQ-014 | Events 各目录中除 “scheduled activity”（协议帧名）外已无 activity 命名；持久化事件名改为 `managed-event.*`，迁移同步处理；`JoustLifecycleChanged` 已拆成独立文件 | 满足 |
| RQ-015 | 新增 `ManagedEvents.md`，`AGENTS.md` 加入口；Architecture、Baseline（C20、D13）、EventsAndNotifications、DatabaseSchemaMigration、CurrentCharacterFacts、gm-web-admin 均已更新 | 部分满足，见 F-1 |
| AC-001 | `ManagedEventExtensionTests`（仅测试文件） | 满足 |
| AC-002 | `ManagedEventRegistrationTests` | 满足 |
| AC-003、AC-006 | `ManagedEventFrameworkArchitectureTests`、`ManagedEventOpenQueryArchitectureTests`、`ManagedEventClientParticipantStructureTests`，均附反例 | 满足；AC-006 的扫描范围靠手写清单，见建议 S-1 |
| AC-004、AC-005、AC-007 | 五份录制（见上） | 满足 |
| AC-008、AC-009 | 见 RQ-010、RQ-011 | 满足 |
| AC-010、AC-011 | 见 RQ-012、RQ-013 | 满足 |
| AC-012 | 源码检查（见 RQ-014） | 满足 |
| AC-013 | 开发指南 | 未满足，见 F-1 |
| AC-015 | 本次 Release 构建、Unit 测试和前端测试通过；全量测试与“跳过集合无新增”沿用各单元的 `.local-evidence` 比对，由验证阶段复核 | 本审查范围内满足 |

## 目标走查：按 `ManagedEvents.md` 新增一个带参数、定时副本和刷新参与者的生产活动

1. 在所属领域写声明、实现 `IManagedEventParameters`／`IManagedEventInfoContribution`、设置 `ScheduledTargets`。这些都不需要修改框架代码。
2. 在所属领域的 `*Registration.cs` 中调用一次 `AddManagedEvent<T>()`。重复的 ID、类型键或顺序值会在组合阶段报错。
3. 在 Protocol 自己的切片中登记编码器和 `AddManagedEventClientParticipant<T>(...)`，按触发原因自行判断是否出帧。
4. 用 `UPDATE_MANAGED_EVENT_TYPES=1` 重新生成类型清单，在 `activityViews.ts` 登记参数编辑器，前端对照测试兜底。
5. 运行测试时会在指南没有说明的地方失败，详见 F-1。

至此，框架文件（Application 公共管理、Protocol 入场／刷新／回城组帧、GM 公共端点和通用页面）确实不需要修改，契约目标在生产代码层面已经达成。

## 发现

### F-1（阻断）按开发指南新增生产活动后，单元测试会失败，而指南和仓库文档都没有给出处理方法

- **事实**
  - `ManagedEventBaselineHost.StartAsync` 断言已登记的类型键集合与测试中写死的 `ManagedEvents.All`（`ManagedEventScenario.cs`，14 个键）相等。
  - 两个 `Category=Unit` 测试 `ManagedEventExtensionTests`、`ManagedEventClientParticipantTests` 以及全量测试 `ManagedEventBaselineTests` 都经过这个宿主。只要新增一个生产活动并登记，这三个测试都会在启动断言处失败。
  - 把新键加入 `ManagedEvents.All` 后，`entry.frames.txt`、`refresh.frames.txt` 和 `management.replay.txt` 会出现新场景。如果新活动有定时行或日历条目，已有场景中的帧也会变化。
  - 这些录制只用 `Assert.Equal` 比对，没有重新生成的途径，规模约为 800 行十六进制加 555 行回放。
  - `ManagedEvents.md` 第 6 步只提到 `ManagedEventExtensionTests` 是最小示例。在 `Document/` 中搜索 `ManagedEventBaseline`，除了这个链接外没有任何结果。录制在本任务结束后是永久回归资产还是冻结的改造基线，在哪种条件下允许修改，都没有文档记载。TASK-01 的“只能在有记录的决定下修改”只写在任务工件中。
- **影响的验收**
  - AC-013 要求“开发指南按其步骤足以新增一个活动”。
  - RQ-015 要求指南涵盖“测试”。
  - 契约目标是让用户接下来“补全大量活动”，而目前每新增一个活动都会触发上述失败。
- **后果** 接下来的每个新活动都会遇到没有说明的测试失败。开发者只能手工改写数百行十六进制录制，或者削弱、删除这组基线守护。前者容易出错，后者会让本任务建立的行为保护在第一次扩展时就失效。
- **最小修正**
  1. 在 `Document/ManagedEvents.md` 的测试步骤中写明：新增活动时如何处理 `ManagedEventScenario.cs` 中的 `ManagedEvents.All`；哪些录制会变化；如何确认变化只来自新活动（例如旧活动的行保持不变）。同时说明这组录制在本任务后的角色和修改规则。
  2. 为录制提供受支持的重新生成途径，例如仿照 `ManagedEventTypeManifestTests`：设置环境变量时写文件，默认只读比对，失败信息提示更新命令。另一种做法是让夹具不再依赖写死的完整列表，并在文档中写明新活动的录制如何追加。
  3. 修正后，独立复核文档描述与实际操作一致。

## 架构漂移判定（按 `ArchitectureReview.md`）

**结论：通过，附建议与例外说明。** 除 F-1 外，没有阻断级错位。

- **职责对应**
  - 声明与专项能力在各玩法领域中，Events 框架只依赖 Abstractions 契约。反向依赖只有各领域 `*Registration.cs` 调用 `AddManagedEvent` 这一处登记扩展，Events 不引用 World、Characters 或 Guilds。
  - 协议组帧都在 Protocol；Application 只给出 `EventPlayerSnapshot` 与开放判定，不认识协议字节。
  - 有效期判定和通用校验各有唯一实现，并由守护测试拦截复制。
  - 存储仍由 Persistence 负责，迁移只在 `Tool/DbMigrate` 中。
- **守护判据的修改（架构例外，均有具名理由）**
  - `NotificationHandlerArchitectureTests`：按处理器与依赖成对豁免 `(EventsChangedHandler, ManagedEventClientProjection)`，并加入 `TimeProvider` 反例；参与者的结构另由 `ManagedEventClientParticipantStructureTests` 扫描生产登记。
  - `CommandHandlerArchitectureTests`：豁免 `TownReturnProjection`，理由是只组帧、不开启事务。
  - `GameplayStateCensusTests`：登记 `SelectedCharacterEntryBody` 的弱缓存。

  三处豁免范围窄、理由写明，与既有豁免写法一致，可以接受。
- **入场批次缓存（`ConditionalWeakTable`）** 缓存的是同一次入场、同一快照实例派生出的协议帧。它保证参与者每次入场只调用一次，在 `BatchClosing` 清除，快照更换时重组，不保存玩法事实，不构成第二个真源。可接受，见 S-4。
- **单元审查转交整体评估的三项**：判为非阻断，分别见 S-1、S-2、S-3。

## 非阻断建议

- **S-1** AC-006 的扫描范围中，Application、Abstractions、GmWeb 的文件是手写清单，只有 Protocol 的 `ManagedEvents` 目录用目录枚举。新增的框架文件不会自动纳入扫描。现有清单也漏掉了 `IEventPeriodRuleService.cs`、`SqliteManagedEventActivationPersistence.cs`。
  - 根源是 `Application/Events`、`Abstractions/Events`、`Data/Events/EventModels.cs` 中框架文件和比武、签到文件混放，其中 `EventModels.cs` 同时含 `WeeklyAttendance*`／`Attendance*` 记录。
  - 建议把签到的数据记录移到独立文件（如 `WeeklyAttendanceModels.cs`，与 `JoustModels.cs` 对称），再改为“目录枚举加排除具体活动文件”，或用命名约定（如 `ManagedEvent*`、`Event*`）自动纳入。
- **S-2** `GmWeeklyAttendanceCommandHandler` 在 CMD 内直接调用 `GmManagedEventAccess.AuthorizeAsync`，比武则由 `GmJoustDomainService` 负责鉴权。鉴权规则只有一处实现，不构成阻断，但同级的两个活动写法不一致。建议仿照比武增加 `GmWeeklyAttendanceDomainService`，CMD 只负责编排。
- **S-3** `SqliteEventPersistence` 同时实现 `IEventPersistence` 与 `IWeeklyAttendancePersistence`。契约已经拆开，实现类同时持有框架配置表和签到进度表。建议拆出 `SqliteWeeklyAttendancePersistence`，让存储类的归属与领域一致。
- **S-4** 入场缓存放在单例主体的弱表中，正确性依赖快照引用比较和 `BatchClosing` 清除。如果 C16 以后为每次入场提供暂存位置，可以改为挂在 `SessionEntryState` 上。
- **S-5** `EventRefreshReason` 是封闭层级，其中 `AttendanceClaim` 是某个具体活动的触发原因。规格允许这样做，但新活动如果需要自己的非配置类触发，就必须修改框架文件 `GmEvents.cs`。可以考虑改为带活动 ID 的玩家动作原因，或在指南中写明这一限制。
- **S-6** 新活动如果需要自己的 GM HTTP 接口，就要修改 `GmWebModule.cs` 和 `HttpRouteOperation`。`Architecture.md` 写了“专项 HTTP 由玩法登记”，指南却没有说明具体做法。
- **S-7** Protocol 中 `SelectedCharacterEntryBody`、`TownReturnProjection` 的构造参数名仍是 `activities`，可改为 `managedEvents`。

## 遗留事项去向

- 前序单元转交的事项均已处理：TASK-01 的回城录制与签到文案后缀；TASK-02/03 的倍率解析归位、幸运角色同域、接口后缀登记；TASK-04 的 ID 写法统一；TASK-05 的端到端栅栏、刷新与回城栅栏的决定、Client 命名。
- 尚待处理：
  - TASK-06 的“入口类活动不再显示新建期次菜单”需要并入 T-008 交给用户的差异清单。
  - TASK-07 的协议文档同步脚本 `check-server-documentation-sync.py` 在任务开始前就已失效（833 条错误）。控制者已裁定不属于本任务，但须在最终报告中告知用户。

## AC-014／RQ-016 准备情况

迁移工具及其测试、v62 拒绝启动、收紧差异清单都已具备。T-008 需要在差异清单之外补充 GM 页面的可见变化（入口类活动没有“新建期次”菜单，以及若干拒绝文案统一），并按契约只在实际库的一致备份副本上迁移。

## 结论

`changes_required`。除 F-1 外，契约目标、需求覆盖、行为保持与架构归属都成立。F-1 修正后需要独立复审，复审范围限于 F-1 的文档和测试夹具改动及其直接回归。

# 第 2 轮（`approved`）

```yaml
kind: rks-review
verdict: approved
```

- **目标**：`f1a4b8b55` 之上未提交的 TASK-08 修正，共 45 处已跟踪文件改动，新增目录有 `Events/Features/{Joust,WeeklyAttendance}`、`GmWeb/ManagedEvents` 等。
- **范围**：F-1，以及被采纳的建议 S-1、S-2、S-3、S-5（可扩展刷新原因）、S-6（GM 端点说明）、S-7，外加差异清单中的菜单变化，并检查这些修正的直接影响。依据为 `tasks/TASK-08.md` 的契约、计划与 Result；所有判断都以实际代码为准。

## 本轮独立运行的检查

| 命令 | 结果 |
|---|---|
| `dotnet build Server/86JP.Server.slnx -c Release` | 0 警告，0 错误 |
| `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 3,003 项通过，0 失败，0 跳过 |
| `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEvent'` | 34 项通过（包括五份录制比对） |
| `git diff --exit-code f1a4b8b55 -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/*.txt` | 退出 0。测试运行后 `git status` 显示录制文件与 `managed-event-types.json` 均未被改写 |
| `cd Web/gm-admin && npm test -- --run`；`npm exec -- tsc --noEmit` | 202 项通过；类型检查退出 0 |

未运行全量测试，执行者报告失败与跳过集合与基线逐项一致，由验证阶段复核。第 15 个活动的演示只在本地做过，本轮按下文从代码推断其成立，没有重放。

## 逐项核对

1. **F-1 已解决**
   - `ManagedEventBaselineHost.StartAsync` 不再要求登记集合与写死列表完全相等，改为两条断言：
     - 录制覆盖的 14 个键必须都已登记；
     - 录制之外的登记必须保持出厂状态（未启用且修订号为 0）。

     两条断言的失败信息都给出原因和重录命令。
   - 全关、全开、单开场景，以及 GM 回放、刷新循环，都只遍历 `ManagedEvents.RecordedTypes`。
   - `Match` 只在 `UPDATE_MANAGED_EVENT_BASELINE=1` 时写文件，默认只比对，失败信息附重录命令。本轮运行后录制没有被改写，与此一致。
   - **从代码判断第 15 个出厂关闭活动的演示成立**：
     - EVENT_INFO 只投影开放的活动，所以入场与刷新帧不受影响；
     - GM 回放和参数场景只操作录制中的活动；
     - 类型清单按指南第 5 步重新生成即可。

     例外情况是：新活动声明了 `ScheduledTargets`（关闭时也发送关闭行），或其参与者在关闭时也出帧。这时原场景的字节确实会变化，测试会失败并提示重录。`ManagedEvents.md` 新增的“回归录制”一节说明了这种情况、默认只比对、重录后逐行审阅，以及何时为新活动补充专属场景。
2. **刷新原因可扩展**
   - `AttendanceClaim` 改为通用的 `EventSignal(int EventId, string Kind)`。签到领奖发出 `EventSignal(WeeklyAttendanceEvent.Definition.EventId, "claim")`。
   - 签到参与者对其他活动的信号返回空，对配置、启停、通关和自身信号的处理与之前相同。比武、幸运角色、南部溪谷的参与者没有改动。
   - 刷新录制（包括签到领奖场景）逐字节不变。
   - 新活动要加自己的触发时，只需用自己的 ID 和种类发出信号，不必修改框架类型。`EventsAndNotifications.md` 与 `ManagedEvents.md` 已同步。
3. **AC-006 守护自动覆盖**
   - 框架文件改为递归扫描 6 个框架目录，只排除各目录下的 `Features/`。选角和回城四个入口文件仍单独列出。
   - 测试显式断言 `IEventPeriodRuleService.cs` 与 `SqliteManagedEventActivationPersistence.cs` 在扫描范围内。
   - “具体活动类型”集合改为自动收集 `Features/` 下所有文件的顶层类型，不再手写名单。
   - 新反例 `A_new_framework_file_cannot_reference_a_concrete_event` 证明：框架目录下新增的文件引用具体活动会被拒绝，同样的内容放在 `Features/` 下则放行。
   - 比武、签到在 Abstractions、Application、Data、Persistence、GmWeb 各层的文件都已移入 `Features/<玩法>`。抽查 5 个移动的文件，内容与 `f1a4b8b55` 时逐字节相同；命名空间保持不变，因此没有引起调用方改动。`LockRemovalSourceTests` 的登记路径和协议文档里的链接已同步更新。
4. **S-2、S-3 没有改变行为**
   - 新增 `IGmWeeklyAttendanceDomainService`／`GmWeeklyAttendanceDomainService` 负责鉴权，CMD 只负责编排，写法与比武一致。
   - `SqliteEventPersistence` 只实现 `IEventPersistence`。签到进度由新的 `SqliteWeeklyAttendancePersistence` 实现，SQL 原样搬移；在 `PersistenceModule` 中分别登记。
   - GM HTTP 测试与 Unit 测试都通过。
5. **其他项**
   - `ManagedEvents.md` 第 5 步写明了玩法专属 GM 端点的登记方式。
   - 差异清单新增“GM 页面变化”一节，记录入口类活动不再显示“新建期次”菜单。
   - 构造参数 `activities` 已改为 `managedEvents`。

## 第 1 轮建议的处置

- 已处理：S-1、S-2、S-3、S-5、S-6、S-7。
- 未处理：S-4（入场缓存位置），属于可选建议，维持原判断。

## 本轮非阻断观察

- `Events/Features/*/Gm*Commands.cs` 与 `Application/Events/GmEventsCommands.cs` 的目录已经移动，但命名空间仍是 `Dfo.Server.Application.Administration`，其余搬迁文件也沿用原命名空间。守护按目录扫描，不受影响；若想让命名空间与目录一致，可另行整理。
- 签到参与者仍然响应其他刷新原因（配置、启停、通关），这是为了保持字节不变的原有行为。新活动的 `EventSignal` 会让共用帧和比武帧随之重发，与“刷新即重发共用块”的现有语义一致。

## 集成结果结论

对 `f1a4b8b55` 加 TASK-08 修正后的整体结果，结论为 `approved`：

- 第 1 轮的阻断项 F-1 已解决，未发现新的阻断问题；
- RQ-015 与 AC-013 改为满足；
- 架构漂移判定维持“通过，附建议”；
- 五份录制逐字节不变。

此批准不替代验证阶段的全量测试与跳过集合复核，也不替代 AC-014 的用户实机测试。TASK-08 改动目前尚未提交。
