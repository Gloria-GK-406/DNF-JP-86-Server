# TASK-06 — GM 前端按类型键登记活动页面，前后端类型清单对照

## Task Unit Contract

- Revision: 1
- Outcome and references: GM 前端改为按活动类型键登记活动专属页面。未登记的活动使用通用页面，通用部分由共享组件提供；`EventsView.tsx` 等处不再按具体活动类型分支。后端以测试导出并校验一份签入仓库的托管活动类型清单，前端测试读取同一份清单，与页面登记表互相对照。覆盖 RQ-010（后端列表描述已由 TASK-02 完成，本单元补齐类型清单）、RQ-011、AC-008 余项、AC-009；对应 Plan T-006（SD-7、SD-8）。
- Owned boundary:
  - `Web/gm-admin/src/**`：活动列表、通用页面、页面登记表、爆率与幸运角色等专属页面、测试；
  - 类型清单文件（建议放在前端源码可导入的位置，例如 `Web/gm-admin/src/events/managed-event-types.json`）；
  - 导出并校验清单的服务端测试（Host.Tests 或 Application.Tests，按现有风格选择）；
  - 若列表项需要补充描述字段，对应的服务端 GM 列表契约也可调整。

  不做：服务端托管活动框架与协议改动；比武、签到既有设置页的业务逻辑。
- Required checks:
  - `cd Web/gm-admin && npm test -- --run` 与 `npm exec -- tsc --noEmit` 通过。
  - `dotnet build Server/86JP.Server.slnx -c Release` 通过。
  - 清单测试通过：清单与生产组合中登记的声明（类型键、是否有专属参数）完全一致；不一致时测试失败，并提示如何更新清单。
  - 前端对照测试通过：
    - 登记表中的每个类型键都在清单中；
    - 清单中有专属参数的类型键都已登记页面；
    - 未登记的类型键渲染通用页面。
  - 源码扫描测试：登记表之外不出现按具体活动类型键分支的代码，并附反例。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests|FullyQualifiedName~GmEventsHttpTests'` 通过，录制不变。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 全部通过。
- Dependencies: TASK-05
- Result review: required — 前后端软连接靠这两组对照测试兜底；如果测试写得不严，软连接会在以后悄悄断开，而这里给出的检查本身不一定能暴露问题。

## Detailed Plan

1. **服务端类型清单。** 测试以生产组合取得全部托管活动声明，生成清单：每项包含类型键、是否有专属参数，可附中文名；按类型键排序，保证内容稳定。测试与仓库中签入的清单比较，不一致时失败，并在失败信息中给出更新方法（例如设置某个环境变量后重跑测试生成清单）。不允许测试在常规运行中悄悄改写签入文件。
2. **前端页面登记表。** 扩展 `src/events/activityViews.ts`（可改名，但要保持单一出处），每项包含：
   - 标签；
   - 可选的专属参数编辑组件：爆率的倍率编辑、幸运角色的职业选择，从 `EventsView.tsx` 中抽出；
   - 可选的“设置活动”页：比武、签到现有的 `Settings`；
   - 列表中的状态说明：无限疲劳的“已暂停扣除疲劳”、爆率的“使用配置倍率”等。

   新建期次是否可用，以服务端列表项或清单给出的操作能力为准，不在前端按类型写死。
3. **通用页面与共享组件。** 通用字段（标题、简称、说明、开始／结束公告、有效期）、启停、新建期次、修订号冲突提示，做成共享组件。通用页面与专属页面都复用它们，专属页面只额外渲染自己的参数编辑。
4. **删除分支。** `EventsView.tsx` 中 16 处 `type ===`／`type !==` 全部改为查询登记表，或读取服务端给出的能力字段。
5. **测试。**
   - 前端：对照测试；已登记与未登记的渲染测试；爆率、幸运角色、比武、签到的现有行为测试保持通过。
   - 源码扫描：在 `src` 中查找登记表之外的类型键字面量分支，附反例。
6. 跑全部检查。

## Result

- **Outcome** `done`。在 TASK-05 提交 `3a1312796` 上完成实现和本单元验收，交由控制者独立复审与提交。
- **Changed** `Web/gm-admin/src/events/activityViews.ts` 按类型键登记标签、参数编辑、玩法设置和状态及操作文案。爆率和幸运角色的编辑组件分别维护倍率和职业，未登记活动直接使用通用配置。`EventEditor` 共用展示字段、有效期和新建期次确认，`EventActions` 共用启停及新建期次入口。所有通用写入经 `EventsView` 提交预期修订号，共用冲突锁定和重读流程。`EventsView.tsx` 中 16 处具体类型比较已移除。
- **Why** GM 列表直接返回声明中的 `supportsNewSeason`，菜单和服务端写入判定读取同一项能力。`ManagedEventTypeManifestTests` 从生产 DI 的托管活动登记生成按类型键排序的清单，共 14 项，其中 2 项声明了专属参数。常规测试只读校验，显式设置 `UPDATE_MANAGED_EVENT_TYPES=1` 才更新。前端使用同一份清单核对页面登记键与参数编辑器。
- **Checks**
  - `cd Web/gm-admin && npm test -- --run` 通过 18 个文件、202 项。包括登记表对照、爆率与幸运角色参数写入、比武与周签到设置、未登记类型的通用页面和请求、服务端能力控制菜单、冲突后重读，以及生产源码扫描。反例覆盖等值、不等、`switch` 和成员判断。临时将具体类型比较放入生产源目录后，扫描如期报出文件和行号，随后移除了探针。
  - `cd Web/gm-admin && npm exec -- tsc --noEmit` 通过。`dotnet build Server/86JP.Server.slnx -c Release` 通过，0 警告、0 错误。
  - `env -u PVF_ARCHIVE_PATH UPDATE_MANAGED_EVENT_TYPES=1 dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --filter FullyQualifiedName~ManagedEventTypeManifestTests` 导出清单并通过 1 项。`env -u PVF_ARCHIVE_PATH -u UPDATE_MANAGED_EVENT_TYPES dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter FullyQualifiedName~ManagedEventTypeManifestTests` 对过期参数标记按预期退出 1，提示更新命令并保留过期内容的原字节。恢复生成文件后，同一命令通过 1 项。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Host.Tests -c Release --no-build --filter 'FullyQualifiedName~ManagedEventBaselineTests|FullyQualifiedName~GmEventsHttpTests'` 通过 17 项，跳过 2 项依赖真实 PVF 的测试。GM HTTP 测试逐项核对返回能力与活动声明。`git diff --exit-code HEAD -- Server/tests/Dfo.Server.Host.Tests/Game/ManagedEventBaseline/` 通过，基线录制目录逐字节一致。
  - `env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` 通过 2,990 项，0 失败、0 跳过。`git diff --check` 通过。原始输出存于本地 `.local-evidence/task-06-*.log`。
- **Remaining** 控制者独立复审后提交。未重跑未筛选的服务端全量用例，真实 PVF 用例的证据边界见上述跳过项。

## Result Review

- 第 1 轮（独立 Claude 审查者）：`approved`，无必改项。核实：单一类型键登记表与共享组件；登记表外无类型键分支；新建期次由服务端 `SupportsNewSeason` 决定（与写入判定同源）；清单测试为 `Category=Unit`、取生产组合、过期即失败且只在显式环境变量下写文件；前端对照测试与源码扫描能拦住“后端新增带参数活动但前端无页面”“清单过期”“重新写入类型分支”；`OverviewView.tsx` 仅因类型搬到 `events/eventModels.ts` 改一行导入；基线录制未变。
- 可见变化：入口类活动不再显示“新建期次”菜单（服务端自基线起即拒绝该操作），转交 T-007 文档与 T-008 用户测试差异清单。
- 未采纳的可选建议：源码扫描可收紧到“登记表外出现任何清单类型键即报错”，误报成本较高，暂不收紧；参数编辑器的 `onChange` 写法不影响行为。
