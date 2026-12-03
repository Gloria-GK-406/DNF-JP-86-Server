# TASK-04 — 玩法侧按声明类型询问开放，活动 ID 收归声明

## Task Unit Contract

- Revision: 1
- Outcome and references: 玩法侧询问“某活动是否开放”时，按该活动的声明类型询问，不再传裸整数活动 ID。每个托管活动的数字 ID 只在其声明中出现一次；其他需要该数字的地方引用声明。覆盖 RQ-008 与 AC-006 中“玩法侧不以裸整数 ID 询问开放”一条；Plan T-004（SD-6）。
- Owned boundary:
  - `Server/src/**` 中询问活动开放的玩法服务（World 下 南部溪谷、陶之王国、赫拉斯、封印宝藏、金银角、Boss 塔、SAO 塔、守护者祭坛及南部溪谷任务等）；
  - 这些活动规则服务里重复的 `ActivityId`／`EventId` 成员；
  - 框架的开放判断入口；
  - GameplayParameters 对活动 ID 的引用；
  - Protocol 中直接引用活动 ID 常量的地方，只改为引用声明，不改协议逻辑；
  - 对应测试与一条守护测试。

  不做：Protocol 刷新／入场接入点、`EventsChanged`（T-005）；前端；命名清理（T-007）。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过，四份录制均不改动。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。
  - 新增守护测试：扫描生产源码，禁止以整数活动 ID 调用开放判断，并附一个反例，证明违规写法会被拒绝。
- Dependencies: TASK-03
- Result review: required — 执行中为收拢南部溪谷和赫拉斯的活动 ID，调整了计划外的两个共享 PVF 内容源接口及 Infrastructure 实现，交控制者独立复审。

## Detailed Plan

1. 在框架提供按声明类型询问开放的入口。形式由你定，例如 `IsOpenAsync<TDeclaration>()`，或由声明类型解析的强类型句柄。它复用 TASK-03 的登记目录与唯一有效期规则。未登记的声明类型在启动校验或首次调用时明确失败，不能悄悄返回“未开放”。
2. 把上述各玩法服务的 `activities.IsOpenAsync(rules.EventId, …)` 改为按声明类型询问。各规则服务里只为活动管理存在的 `ActivityId`／`EventId` 成员删除。数字 ID 若同时被协议或副本数据使用，由声明保留唯一常量，其他地方引用它。
3. 原有整数入口 `IEventManagementDomainService.IsOpenAsync(int, …)`：生产代码已无调用者时删除，或只保留给框架内部使用。
4. GameplayParameters 引用声明的常量，保持“有效玩法参数”边界（`GameplayParameterBoundaryTests`）。
5. 加守护测试，然后跑全部检查。

## Result

- **Outcome** `done`。第 1 轮基于 `a8500f1ba` 完成，交控制者复审和提交。
- **Changed** 玩法侧 10 处开放查询已切换到 `IEventManagementDomainService.IsOpenAsync<TDeclaration>(now, ct)`。框架沿用登记目录、配置读取和有效期规则，校验登记类型后执行查询。声明未登记时抛出包含该类型的异常。八个入口的数字 ID 移至各自声明，移除了对应规则接口和实现里的活动 ID 成员。SAO 仍需用 ID 读取期次，现取自声明。南部溪谷的通知订阅者同样改用声明中的 ID，保留现有刷新条件。有效玩法参数继续引用爆率和无限疲劳声明中的常量，协议编码继续使用投影中的 ID。
- **Why** 守护者祭坛直接查询自己的声明，保留有效账号前置条件，省去读取整份玩家活动列表。南部溪谷与赫拉斯的 PVF 校验原先各有一份 ID 字面量。为保留原有 `[schedule]` 校验，规则服务把声明中的 ID 传给内容源。计划外改动涉及 `ISouthernDaleContentSource`、`IHerasContentSource` 及各自的 Infrastructure 实现，生产项目依赖关系维持原状。
- **Checks**
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。`python3 -B Tool/ProjectReferences/check.py` 通过，检查了 13 个生产项目和 32 条直接引用。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests'` 通过 4 项。`git diff --exit-code a8500f1ba -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline` 退出码为 0，四份录制与基线相同。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,980 项，无失败、无跳过。新增源码守护的反例覆盖整数常量和成员 ID，生产宿主组合另验证未登记类型无法借同号记录打开活动。在旧代码上运行 `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter 'FullyQualifiedName~ManagedEventOpenQueryArchitectureTests'` 得到 1 失败、1 通过，失败由检测到旧调用及整数入口触发。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --logger 'trx;LogFilePrefix=task-04-full' --logger 'console;verbosity=detailed' --results-directory "$task_evidence/task-04-trx"` 退出码为 1。以 `python3 "$task_evidence/task-02-compare-full.py" task-04-full.log` 比对，32 项失败与原基线逐项相同。五项 `GameplayParameterBoundaryTests` 均通过。此处 `$task_evidence` 为任务目录下的 `.local-evidence`，原始输出与 TRX 留在本地。
- **Remaining** 控制者独立复审并提交。当前环境缺少 `Script.pvf`，两项相关真实档案读取测试按原条件跳过，PVF 接线已通过编译和项目依赖检查。

## Result Review

- 结果审查由执行者因计划外改动 `ISouthernDaleContentSource`／`IHerasContentSource` 升为 required。
- 第 1 轮（独立 Claude 审查者）：`changes_required`，仅两处本次 diff 留下的过时 doc 注释（`EventServices.cs` 的 `IsOpenAsync<TDeclaration>` 注释与“未登记即抛出”相反；`SaoTower.cs` 删除 `EventId` 后残留注释）。其余六项成立：10 处玩法查询改为按声明类型；ID 只在声明出现；内容源接口改为接收期望 ID 不越层、可接受；守护测试附反例；基线录制未变。
- 控制者按“小问题自行修复”直接修正两处注释，Release 重新构建 0 警告 0 错误。控制者另以当前 PVF（`PVF_ARCHIVE_PATH=/Users/puxianguo/Downloads/Script.pvf`）运行南部溪谷与赫拉斯相关测试 51 项全部通过。
- 转交 T-007 的可选建议：声明内 ID 写法统一（`internal const ActivityId` 与 `Definition.EventId` 两种）；内容源改为返回 `[schedule]` 值由规则服务比对的写法可视需要采用。
