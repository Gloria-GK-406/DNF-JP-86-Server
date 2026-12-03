# TASK-03 — 活动声明契约、登记与启动校验、通用变更收归框架

## Task Unit Contract

- Revision: 1
- Outcome and references: 14 个托管活动全部改为“活动自身声明 + 所属领域一处登记”，由框架统一执行通用配置变更与开放判断；签到与比武只把外壳交给框架，玩法保持原位；活动对 EVENT_INFO 与定时副本／玩法／任务开放状态的贡献由活动声明，`EventPlayerSnapshotProjection` 中的写死列表消失；启动时校验 ID 与类型键唯一。覆盖 RQ-001、RQ-002、RQ-003、RQ-004（签到／比武部分）；Plan T-002（SD-1、SD-2）与 T-003。
- Owned boundary:
  - Application／Abstractions／Data 中的托管活动框架与 14 个活动；
  - 各活动所属领域的 `*Registration.cs`；
  - GameplayParameters 对倍率解析的引用；
  - 对应测试；
  - 基线适配层（不改录制，GM 回放规则见下）；
  - `Document/tasks/self-registering-activities/gm-rejection-differences.md`。

  不做：协议侧入场／刷新接入点、`EventsChanged` 标志、Protocol 中按活动列举帧（T-005）；玩法侧开放判断入口与 World 下 ID 收口（T-004）；GM 前端页面登记表（T-006）；`Events` 命名清理（T-007）。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过：
    - 帧录制与参数录制不得改动；
    - GM 回放沿用 TASK-02 修订 2 的三类允许改动，逐行登记，拒绝变接受即停；
    - 签到文案中 `(Parameter 'text')` 后缀若随统一消失，属于文案统一。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`；若构建输出中残留旧版本测试库，按 TASK-02 的处理方式移走。
  - 新增测试：
    - 重复数字 ID、重复类型键时，以生产组合构建宿主会失败，并指明冲突（AC-002）；
    - 签到与比武特有拒绝条件仍生效。
- Dependencies: TASK-02
- Result review: required — 这是后续协议接入点、前端与守护所依赖的共享契约；契约形状选错会在后面每个单元重复返工，而基线测试只证明行为不变，证明不了契约好用。

## Detailed Plan

### 契约形状（SD-1）

在 Abstractions 中定义托管活动声明，类型名、成员名由你决定，要求如下。

- **必选声明**：
  - 类型键：稳定字符串，沿用现有 GM `type`，如 `drop-rate`、`lucky-character`、`joust`、`weekly-attendance` 及各入口键；
  - 数字活动 ID；
  - 初始配置；
  - 支持的操作：至少表达是否支持新建期次。
- **可选能力**（分开定义，活动只实现需要的部分）：
  - 专属参数：解析 `parameters`、校验、给 GM 列表的描述或当前值；
  - 内部状态：周签到的规则快照；
  - 启用前检查：比武的 PVF 定义可用、签到的规则定义可用与冻结；
  - 配置期附加约束：签到“已有进度的期次不能改时间范围”；
  - EVENT_INFO 贡献：开放时投出哪些条目（现有各 `Project`）；
  - 开放状态贡献：开放时影响哪些定时副本、定时玩法、定时任务。现有写死在 `EventPlayerSnapshotProjection.WithScheduledDungeons` 中，由南部溪谷、陶之王国、赫拉斯、封印宝藏、金银角、Boss 塔、守护者祭坛贡献。
- **一致性**：投出的数字 ID 必须引用声明里的那一个，不能再从 World 常量取第二份。若某贡献需要 World 中的副本号或任务号，由该活动声明引用其规则服务，不让框架引用。

### 框架（SD-2、RQ-003）

- **登记**：提供一个登记扩展，每个活动在其所属领域的 `*Registration.cs` 中调用一次。框架在构建时收集全部声明并校验：数字 ID 唯一、类型键唯一、必选声明完整。失败即宿主启动失败，错误指明冲突。安图恩信息提供者保持现有接法。
- **通用变更**：修订号与冲突、期次（新建期次时强制停用并清除活动内部状态，与基线一致）、启停、有效期合法性、五个展示字段校验、更新人与时间，全部在框架执行一次。专属参数、启用前检查、附加约束交给声明。
- **开放判断**：唯一实现是 `IEventPeriodRuleService`，`WeeklyAttendanceDomainService` 与 `JoustDomainService` 中的私有 `Active` 删除。
- **玩家活动投影与状态贡献**：`EventManagementDomainService`、`EventPlayerProjectionDomainService` 从声明汇总 EVENT_INFO 与开放状态，删除 `EventPlayerSnapshotProjection` 的写死列表。`EventPlayerSnapshot` 对 Protocol 的形状尽量不变，Protocol 改造留给 T-005。
- **类型键对外**：GM 列表的 `type` 来自声明。
- **外壳与玩法拆分**：签到与比武的玩法服务（进度、领奖、轮次、投注、维护）保留在原类或原领域，只把外壳部分迁出。不得改变其玩法行为。
- **倍率解析归位**：TASK-02 审查的可选建议。`DropDrawMultiplierParameters` 移到 Events 与 GameplayParameters 都可依赖的中立位置，例如 `Abstractions/World` 中 `DropDrawEntries` 旁，消除两者互相依赖。GM 文案归爆率活动的声明。
- **领域事件**：现有 `ManagedEventConfigurationChanged`、`ManagedEventActivationChanged` 及其订阅保持行为不变。改名留给 T-007。

### 测试

- **AC-002**：
  - 用生产模块组合，额外登记一个与现有活动重复 ID 的假声明，断言构建失败；
  - 重复类型键同样断言失败。
- **签到／比武特有拒绝**：基线 GM 回放已覆盖，若有新的单元测试需求再补。
- 现有 `Server/tests/Dfo.Server.Application.Tests/Events/*` 随新契约调整，测试意图不得弱化。

### 顺序

1. 契约与登记、启动校验。
2. 12 个入口类活动、爆率与幸运角色迁移。
3. 开放状态贡献迁移，删除写死列表。
4. 签到与比武外壳。
5. 倍率解析归位。
6. 全部检查。

## Result

- **Outcome** `done`。第 2 轮在 `26ef657d5` 上完成，交由控制者独立复审与提交。
- **Changed** `ManagedEventDefinition` 通过 `IManagedEventDeclaration` 提供必选声明。可选能力包括 `IManagedEventParameters`、`IManagedEventActivationCheck`、`IManagedEventConfigurationConstraint`、`IManagedEventInfoContribution` 和 `ManagedEventScheduledTargets`。各活动在所属领域调用 `AddManagedEvent<T>` 一次。
  - `CharactersRegistration` 登记无限疲劳与幸运角色，`DungeonDropsRegistration` 登记爆率。
  - `DungeonContentsRegistration` 登记南部溪谷、陶之王国、赫拉斯、封印宝藏、金银角、Boss 塔和 SAO 塔。前六者的定时副本序号依次为 10–60，南部溪谷的定时任务序号为 10。
  - `AltarDungeonsRegistration` 登记守护者祭坛，定时玩法序号为 10。`GuildRegistration` 登记公会红包。`WeeklyAttendanceRegistration` 和 `JoustRegistration` 分别登记周签到与比武。
- **Why** 定时目标与序号随静态声明登记，`AddManagedEvent<T>` 在宿主构建时校验同类帧的序号冲突，并校验声明完整性、数字 ID 和类型键。`EventManagementDomainService` 按帧种类分别排序，同组多条目标沿用组内顺序。登记目录命名为 `All`，保留不可变集合。框架统一处理配置变更，签到的进度约束、PVF 可用性与规则快照以及比武的 PVF 检查由各自声明提供。签到准备启用时直接提供 `JsonElement?` 快照，框架随配置保存。进度、领奖、轮次、投注和维护仍由各自玩法服务处理，共用 `IEventPeriodRuleService` 的起止判定。安图恩沿用原信息提供者。倍率解析位于 `Abstractions/World/DropDrawMultiplierParameters.cs`，爆率声明与有效玩法参数共用，GM 文案归爆率声明。
- **Checks**
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 4 项。入场帧、刷新帧和有效玩法参数录制逐字节一致，GM 回放沿用第 1 轮的 [27 处拒绝文案差异](../../../../Document/tasks/self-registering-activities/gm-rejection-differences.md)，没有拒绝变为接受。回放验证了签到已有进度改期、规则快照不匹配及比武 PVF 不可用仍被拒绝。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,977 项。新增测试覆盖三类重复序号分别导致生产宿主构建失败，以及正序和反序登记均按各帧声明的顺序输出。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventRegistrationTests|FullyQualifiedName~GmEventsHttpTests'` 通过 18 项，跳过 2 项。`env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Application.Tests -c Release --no-build --filter 'FullyQualifiedName~Dfo.Server.Application.Tests.Events.'` 通过 86 项，跳过 28 项。
  - `dotnet test Server/86JP.Server.slnx -c Release --no-build --logger 'trx;LogFilePrefix=task-03-round-2-full' --logger 'console;verbosity=detailed' --results-directory "$evidence/task-03-round-2-trx"` 退出码 1，32 项失败与原基线逐项相同。`$evidence` 为任务目录下的 `.local-evidence`。
- **Remaining** 控制者执行独立复审与提交。原始日志及失败集合比较存于本地忽略目录 `.local-evidence/task-03-round-2-*`。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`changes_required`。定时开放状态行顺序依赖 DI 登记顺序，违反 RQ-007。可选：`IManagedEventState` 近乎空壳；`RegistrationOrder` 命名诱导依赖登记顺序。
- 第 2 轮（同一审查者，新一轮）：`approved`。三类定时行按声明的 `Order` 排序、同类重复在生产宿主构建时失败；框架不引用具体活动；帧与参数录制未变；GM 回放 27 行仅文案统一并逐行登记。重复顺序测试走生产组合，反转登记测试为单元级但数据设计能拦住回退。
- 转交 T-007：幸运角色相关文件与登记统一到同一领域；在 `Document/Architecture.md` 登记托管活动声明能力的接口后缀。
