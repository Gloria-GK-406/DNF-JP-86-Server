# TASK-08 — 整体复审修正：新增活动不被基线与框架卡住

## Task Unit Contract

- Revision: 1
- Outcome and references: 修正整体复审 `reviews/change-review.md` 的阻断项 F-1，并处理三项与“新增活动不改框架”目标直接相关的建议。修正后，按 `Document/ManagedEvents.md` 新增一个真实活动时：
  - 不会被基线夹具卡住；
  - 不需要改刷新原因等框架类型；
  - 框架守护自动覆盖新增的框架文件。

  覆盖 Goal、RQ-001、RQ-005、RQ-015、AC-001、AC-006、AC-013。
- Owned boundary:
  - `Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/**` 的夹具、场景与重生成机制。录制内容不得改动，见检查项。
  - 刷新原因相关的 Abstractions／Application／Protocol 代码，以及签到参与者和签到领奖触发点；
  - Application 中比武、签到文件的目录位置，以及 AC-006 守护的扫描范围；
  - 签到 GM 鉴权的位置、签到进度存储的拆分；
  - `Document/ManagedEvents.md`、`Document/tasks/self-registering-activities/gm-rejection-differences.md` 或用户测试差异说明；
  - 对应测试。
- Required checks:
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEvent'` 通过。五份录制相对 HEAD `f1a4b8b55` 逐字节不变，用 `git diff --exit-code f1a4b8b55 -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/*.txt` 确认。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
  - `cd Web/gm-admin && npm test -- --run` 通过。
  - 全量测试失败集合不超出 `.local-evidence/baseline-full-failures.txt`。
  - 新增演示，只在本地验证、不提交：在生产代码里临时加一个默认关闭的真实活动声明及登记，全部基线与守护测试仍通过；然后撤销这次临时改动。在 Result 中记录这次演示的结果。
- Dependencies: TASK-07
- Result review: required — 修正的是整体复审的阻断项，按要求须独立复审。

## Detailed Plan

### F-1：基线不再写死完整的活动列表

- `ManagedEventBaselineHost` 不再断言已登记的活动正好是 14 个；改为断言录制覆盖的 14 个类型键都已登记。
- 场景中的“全关”“全开”“单开”只操作这 14 个录制中的活动；不在录制里的其他活动，断言它们处于出厂的关闭状态，保证不影响帧。
- 如果新增活动出厂即启用，确实会改变帧：这时测试失败，并在失败信息中指出原因和处理办法。
- 增加显式的重生成途径，仿照类型清单的做法：
  - 只有设置环境变量（例如 `UPDATE_MANAGED_EVENT_BASELINE=1`）时才写录制文件；
  - 默认只比对；
  - 失败信息中给出重生成命令。
- `Document/ManagedEvents.md` 增加一节，写明以下内容：
  - 这组基线的作用：守护已存在活动的线上字节、GM 行为和有效参数；
  - 新增活动时默认不需要改录制；
  - 有意改变已有活动行为时，如何重生成录制，并逐行审阅 diff；
  - 何时应为新活动追加自己的录制场景。

### 刷新原因可扩展（复审建议）

刷新原因不能再要求新活动修改框架。具体要求：
- 签到专用的 `AttendanceClaim` 改为一种通用形式，由活动自己发出、带活动 ID 的刷新信号，例如“托管活动自定义刷新”：携带活动 ID，可附一个由活动自行解释的种类字符串。
- 参与者按活动 ID 与种类自行判断是否响应。
- 签到领奖改发这种信号。
- 通关作为全局触发保留。
- 帧必须逐字节不变。

### AC-006 守护自动覆盖（S-1）

- 把比武、签到等具体活动的 Application 文件移出框架目录：可放入各自子目录（如 `Application/Events/Joust/`、`Application/Events/WeeklyAttendance/`），或放到其所属领域。
- 守护改为按目录或命名空间自动收集框架文件，只排除各活动自己的目录。新增的框架文件因此自动纳入扫描。
- 复审指出已漏扫的 `IEventPeriodRuleService.cs`、`SqliteManagedEventActivationPersistence.cs` 必须被覆盖。
- 反例要证明：新增一个框架文件并引用具体活动时，守护会失败。

### S-2、S-3

- 签到的 GM 鉴权与比武保持一致，放进 GM 领域服务（`Gm*DomainService`），CMD 处理器只做编排。
- `SqliteEventPersistence` 拆分：通用配置存储与签到进度存储各自一个实现类。只改结构，行为不变。

### 其他

- `ManagedEvents.md` 补一句：活动若需要自己的 GM HTTP 接口（如比武轮次），按现有 GM 路由方式在 GmWeb 中登记自己的端点。这属于活动自己的玩法接口，不是托管活动框架的扩展点。
- 用户测试差异说明中补上一条可见变化：入口类活动不再显示“新建期次”菜单。
- `activities` 参数名残留处改为 `managedEvents`。

## Result

- **Outcome** `done`。基于 `f1a4b8b55` 完成 F-1 及相关修正。临时接入第 15 个出厂关闭的生产活动后，托管活动录制与守护均通过。
- **Changed** 基线夹具验证原有 14 个录制键仍已登记，其余登记须保持出厂关闭且修订号为零。场景只操作录制中的活动。默认只比对，`UPDATE_MANAGED_EVENT_BASELINE=1` 显式重录，失败提示给出更新命令。签到领奖发出 `EventSignal(EventId, Kind)`，签到参与者按 ID 和种类判断是否出帧，通关仍使用全局触发。
- **Changed** 比武和签到的专属实现归入各层的玩法目录。AC-006 递归扫描公共目录，覆盖有效期契约和启停协调存储，并保留选角和回城入口检查。搬迁后同步了比武信号量守护登记及当前实现链接。签到 GM 鉴权归入 `GmWeeklyAttendanceDomainService`，通用活动配置和签到进度由两个 SQLite 类实现。开发指南补齐重录和专项 GM 路由，用户测试差异补记入口活动菜单的变化。
- **Why** 录制保留真实生产组帧路径。新增活动如果在关闭时也发送定时状态行，线上字节确实会变化，指南说明何时重录及如何审阅差异。自定义刷新原因携带活动自己的 ID 和种类，后续活动可以沿用同一契约。
- **Checks** 原始日志在任务目录的 `.local-evidence`，下文以 `$task_evidence` 指代该目录的绝对路径。
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEvent'` 通过 34 项。`git diff --exit-code f1a4b8b55 -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/*.txt` 退出 0，五份录制逐字节一致。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 3,003 项。`cd Web/gm-admin && npm test -- --run` 通过 202 项。
  - `python3 -B "$task_evidence/task-08-verify-mechanisms.py"` 验证录制偏差默认报错且不写文件，显式重录通过 5 项并恢复相同字节。在真实框架目录临时新增引用签到声明的源码，守护按文件和行号拒绝，随后移除反例。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --logger 'trx;LogFilePrefix=task-08-final-full' --logger 'console;verbosity=detailed' --results-directory "$task_evidence/task-08-final-trx"` 退出 1。`python3 -B "$task_evidence/task-02-compare-full.py" task-08-final-full.log` 对照既有失败清单，`python3 -B "$task_evidence/task-08-compare-trx.py"` 核对测试记录。32 项失败、1,367 项跳过均与基线逐项一致。
  - `python3 -B "$task_evidence/task-08-demo-final.py"` 临时在角色领域声明并登记默认关闭的 `CharacterWelcomeEvent`，重生成类型清单后，34 项托管活动测试、2 项协议参与者守护、3,003 项 Unit 和 202 项前端测试通过，五份录制无差异。随后恢复声明、登记和清单，重新执行 Release 构建和托管活动测试，均通过。
- **Remaining** 由控制者独立复审并提交。协议文档同步脚本的既有故障仍按整体复审裁定处理。

## Result Review

- 由整体复审者（`reviews/change-review.md` 第 2 轮）复审：`approved`。F-1 已解决：夹具只断言录制的 14 个活动已登记、其余须出厂关闭，录制仅在 `UPDATE_MANAGED_EVENT_BASELINE=1` 时写入；刷新原因改为通用 `EventSignal(EventId, Kind)`；AC-006 守护递归扫描框架目录、只排除 `Features/`，并显式覆盖先前漏扫的两个文件；S-2、S-3 完成且行为不变；五份录制与 `f1a4b8b55` 逐字节一致。
- 非阻断观察：移动后的几个 `Gm*Commands.cs` 命名空间仍为 `Administration`；入场缓存位置的可选建议维持不处理。
