# TASK-01 — 在改造前基线录制必须保持的行为

## Task Unit Contract

- Revision: 1
- Outcome and references: 在未改动的生产代码上，建立并通过三组基线测试及其录制文件：活动相关客户端帧、GM 活动操作回放、有效玩法参数。它们是 AC-004、AC-005、AC-007 的比对基准（Plan T-001，EV-001）。
- Owned boundary: 只新增或修改 `Server/tests/**` 下的测试代码、测试支撑代码与录制文件。不修改任何生产代码（`Server/src/**`、`Tool/**`、`Web/**`）、文档或项目配置。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - 新增测试全部通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过（基线为全部通过）。
  - 全量 `dotnet test Server/86JP.Server.slnx -c Release --no-build` 的失败集合不超出基线已知失败清单 `.rks-agent/tasks/self-registering-activities/.local-evidence/baseline-full-failures.txt`（32 项，改造前已存在，与本任务无关）。
  - 自检：故意改动一个录制值或一处活动帧，确认比对测试会失败（只在本地验证，不提交该改动）。
- Result review: required — 后续所有单元都靠这组录制证明行为不变；若录制遗漏了某个活动、状态或刷新触发，后面的改造会在“测试全绿”下悄悄改变行为，而本单元自己的检查无法暴露遗漏。

## Detailed Plan

### 要录什么

**A. 活动相关客户端帧（AC-005）**

范围：14 个托管活动与安图恩信息提供者（定义见 `spec.md`「Definitions」）。

1. *登录入场*：按 `SelectedCharacterStateMessageFactory` 产出的入场批次编码，录制完整字节序列；或至少录制全部活动相关帧及其在批次中的位置。活动相关帧包括：
   - 技能状态前的幸运职业列表；
   - 事件块中的 EVENT_INFO、签到状态、定时副本／玩法／任务状态、比武初始化帧；
   - 无活动快照时的基线帧；
   - 被幸运角色覆盖内容的疲劳加速状态帧。

   位置必须可比，后续改造会把这些帧改由接入点在锚点输出。
2. *刷新*：录制 `EventsChangedHandler` 在各触发源下产出的帧序列。触发源包括：
   - GM 配置变化：`ManagedEventConfigurationChanged`，覆盖每个活动；
   - 对账启停：`ManagedEventActivationChanged`，覆盖每个活动的开和关；
   - 通关：`GameSetPlayResultCommandHandler` 发出的无标志 `EventsChanged`；
   - 签到领奖：`GameWeeklyAttendanceCommand`。

   南部溪谷与幸运角色会带出额外帧（可接任务列表；幸运职业列表、技能状态、疲劳加速），必须覆盖。幸运角色另有"角色在副本中时不发额外帧"的分支。
3. *状态组合*：
   - 每个活动单独开、其余全关；
   - 全部关；
   - 全部开。

   各活动自身的分支也要覆盖：
   - 比武：有／无当前轮次；
   - 签到：可领／不可领／已领；
   - 幸运角色：全职业／指定职业含本职业／不含本职业／决斗频道；
   - 爆率：有倍率／无倍率时的展示文案。

   时间用固定时钟。

帧必须来自**真实生产组合**：
- 真实的活动服务；
- 真实的 `EventManagementDomainService`、`EventPlayerProjectionDomainService`、`EventPlayerSnapshotProjection`；
- 真实编码器。

不能直接手写 `EventPlayerSnapshot`，否则录不到写死在投影里的定时状态。

**B. GM 活动操作回放（AC-004）**

对 14 个活动逐一回放下列操作：
- 配置（合法）；
- 启用、停用；
- 新建期次（支持的活动）；
- 修订号冲突；
- 非法有效期（缺失、倒序、越界）；
- 非法文案（超长、含 `\0`、无效 UTF-8 代理对）；
- 携带不适用的专属参数（向非爆率活动传倍率、向非幸运角色活动传幸运职业）；
- 未知操作；
- 签到：已有进度后改时间范围；
- 比武：PVF 定义不可用时启用；
- 爆率：非法倍率键／值；
- 幸运角色：非法职业名单。

每步记录：成功或失败、失败文案、操作后的修订号／启用／状态／期次是否变化。经现有 GM HTTP 入口或 `IEventManagementDomainService.ChangeAsync` 执行均可，选与现有 `GmEventsHttpTests` 一致的层。

**C. 有效玩法参数（AC-007）**

覆盖两类有效值，各取活动开／关与几组倍率配置：
- 疲劳免扣：`IFatigueConsumptionQuery`；
- 地面掉落抽取倍率：`IDropDrawMultiplierDomainService`。

### 录制与比对的形态

- 录制文件签入测试目录（例如 `Server/tests/<合适的测试项目>/Game/ManagedEventBaseline/`），用可读、可 diff 的文本形态，例如每帧一行十六进制并标注帧类型与场景名。本任务之后，录制文件只能在有记录的决定下修改。
- 场景描述要用**语义输入**表达：哪个活动、什么配置、什么触发。与具体生产 API 之间隔一层薄适配。后续单元改造活动接口与 GM 请求形态时，只改适配层，不改录制文件。B 组尤其要把"携带专属参数"表达成语义操作，因为后续 `DrawMultipliers`／`LuckyCharacter` 会改为 `parameters`。
- B 组的比对以语义字段为准：成败、文案、修订号、启用、状态、期次。不比完整响应 JSON，因为列表项形态后续会变。

### 参照位置

- 托管活动：`Server/src/Dfo.Server.Application/Events/`、`Server/src/Dfo.Server.Abstractions/Events/`、`Server/src/Dfo.Server.Data/Events/`。
- 刷新与帧：`Server/src/Dfo.Server.Protocol/Game/WeeklyAttendance/WeeklyAttendanceSlice.cs`（`EventsChangedHandler`、各状态帧）。
- 入场批次：`Server/src/Dfo.Server.Protocol/Game/SelectCharacter/SelectedCharacterStateMessageFactory.cs`。
- 现有测试：`Server/tests/Dfo.Server.Protocol.Tests/Game/SelectCharacter/`（`EntryBatchComposition.cs`、`SelectCharacterProductionStateTests.cs`）、`Server/tests/Dfo.Server.Application.Tests/Events/`、`Server/tests/Dfo.Server.Host.Tests/GmEventsHttpTests.cs`。
- 执行器内运行：`Server/tests/Support/TestGameplay.cs`。

**注意：**
- `SelectCharacterAcceptedTranscriptTests` 与 `SelectCharacterProductionStateTests.ApplicationProducedResult_EncodesTheCompleteStaticStream` 在基线全量运行中已失败，不要依赖它们作为本任务的通过证据。
- 测试分类（`Category=Unit` 等）遵循仓库现有约定（见 `Server/tests/Directory.Build.props` 与同目录测试）。
- 自动测试只用隔离数据库。

### 顺序

1. 先搭场景适配层与 A 组入场录制，并确认能区分各活动的开关。
2. 再补 A 组刷新、B 组、C 组。
3. 最后做故意破坏的自检。

## Result

- **Outcome** `done`，第二轮修订。
- **Changed** `Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/` 保留四项回归测试。四份录制逐字节核对，首轮已有行全部一致。
  - `entry.frames.txt` 共 28 个场景。保留 14 个活动单开、全关、全开、出厂与无快照等场景，新增无 Raid 频道时安图恩条目消失的入场帧。
  - `refresh.frames.txt` 共 56 个场景。保留 GM 配置、活动对账、通关和签到的刷新矩阵。新增到达幸运角色开始时间后，玩家先通过实际命令开启燃烧，再由同一修订号的对账推送开启状态。
  - `management.replay.txt` 共 498 步。14 个活动均覆盖五种文案字段的超长拒绝和各自上限接受、标题与简称空白和缺失，以及首次配置前启用。补录爆率／幸运专属参数缺失、比武与签到启用中创建新期次及非法期次／文案、签到规则缺失。签到旧期次拒绝新版规则，新期次先关闭并成功按新版规则启用，验证了旧规则绑定已清除。
  - `gameplay.parameters.txt` 保留 12 个疲劳与地面掉落倍率场景。玩家种子、登录和会话操作移入 `Support/GmTestPlayers.cs`，GM 登录移入 `GmTestHost.SignInAsync`，原 GM 用例通过原入口复用。
- **Why** 新增 GM 验证使用独立宿主，保留旧回放真实修订号并从出厂配置测试首次启用。入场记录生产工厂批次中的字节及位置，刷新记录发件箱交付的编码帧。规则缺失与变化经签到内容源模拟，仍由真实活动服务判定。
- **Checks**
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 4 项。将同一命令的筛选值收窄到 `FullyQualifiedName~ManagedEventBaselineTests.Entry_frames_keep_their_bytes_and_batch_positions`，临时将无快照的 `0x006C` 帧末字节从 `00` 改为 `01`，比对以退出码 1 失败。恢复原文件并重新比对后 4 项通过。
  - 同一 Host 测试命令改用 `--filter 'FullyQualifiedName~GmPlayerDirectoryHttpTests|FullyQualifiedName~GmCeraHttpTests'`，22 项通过，1 项真实 PVF 用例按原条件跳过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,968 项。
  - `dotnet test Server/86JP.Server.slnx -c Release --no-build` 退出码 1，32 项失败及 1,367 项跳过的用例集合均与原基线一致。日志与逐项核对结果位于 `.local-evidence/task-01-round-2-*`。
- **Remaining** 由控制者执行第二轮独立审核与提交。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`changes_required`。GM 回放只校验标题文案；专属参数缺失、首次配置前启用、启用中新建期次未录。另确认不应标 `Category=Unit`（`Document/server-ci-release.md` 规定 SQLite／Host 测试留在全量测试）。
- 第 2 轮（同一审查者，新一轮）：`approved`。必须修改项均已落实；第 1 轮录制为新录制的严格前缀（只增不改）；辅助方法迁移后 GM／PlayerPortal／ItemCatalog HTTP 测试行为不变；全量失败集合与基线一致。
- 转交后续单元的非阻断事项：每个后续单元的 Required checks 写明基线筛选命令；T-005 单独确认回城幸运帧（`TownReturnProjection`）并让入场适配层调用生产入场组装入口；签到文案 `(Parameter 'text')` 后缀在统一文案时记入收紧差异清单。
