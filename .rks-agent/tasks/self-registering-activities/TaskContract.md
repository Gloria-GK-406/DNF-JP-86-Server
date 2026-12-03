---
kind: rks-task-contract
revision: 2
state: ready
---

# TaskContract: 托管活动自注册框架

## Context

### Source Request

用户准备补全大量活动功能，先要求分析活动部分是否存在结构性问题、是否稳定、以往加入活动时是否有反复被修改的热区。分析后用户提出：活动应做自组织登记——整体框架不变，可变区域和活动相关信息都由活动自己提供，启动时注册到管理器；客户端刷新沿用登录聚合（会话进入参与者）的思路，刷新逻辑留在活动、框架给接入点；GM 前端由活动声明不变的标识，前端按标识为活动写对应页面做软连接，不做后端下发表单结构的通用渲染；本轮完成后发布 1.0.0，不承诺兼容之前的数据库格式。对齐内容经用户确认后授权：“ok，这些就算对其了。你来写任务契约后实施吧。实际施工让sol 6.2 high去跑，其余的用什么子代理按你喜好。”用户测试数据库选定“迁移工具清空活动配置”，并确认“确认，按此开工”。

### Current Situation

主干 `f451ab65d` 有 14 个托管活动实现 `IManagedEventDomainService`（无限疲劳、爆率、幸运角色、比武、SAO 塔、南部溪谷、封印宝藏、金银角、Boss 塔、守护者祭坛、陶之王国、赫拉斯、公会红包、累计周签到），另有安图恩一个只提供 EVENT_INFO 条目的 `IEventInfoEntryDomainService`。活动的可变部分写死在框架位置：

- 活动专属参数（`DrawMultipliers`、`LuckyCharacter`、`RuleDefinition`）放在共用的 `EventConfiguration`／`EventChange`／`ManagedEventEntry` 上；入口基类的启停检查列举这些字段；`EventManagementDomainService` 按 `LuckyCharacterEventDomainService` 具体类型判断。
- `EventPlayerSnapshotProjection` 写死 6 个定时副本、1 个定时玩法、1 个定时任务；`EventsChanged` 为南部溪谷、幸运角色各设布尔刷新标志，两个订阅者复制同一 ID 判断；全活动刷新的 `EventsChangedHandler` 位于周签到切片；登录入场的活动帧在 `SelectedCharacterStateMessageFactory` 中另写一份。
- `WeeklyAttendanceDomainService` 与 `JoustDomainService` 各自复制配置变更与开放判断，未走 `IEventPeriodRuleService`，且与入口基类已在参数拒绝和文案校验上不一致。
- 活动 ID 常量散落在 `World/*RuleService`、`Events/*EventDomainService` 与 `GameplayParameterRuleService`；玩法侧以整数 ID 调 `IsOpenAsync`。
- GM 前端 `EventsView.tsx` 按 `type ===` 字符串分支，`events/activityViews.ts` 已有一张只覆盖比武与签到的类型视图表。
- `event_configuration(event_id, revision, input)` 以整段 JSON 保存配置；数据库结构版本由 `CharacterDatabaseSchema.Version` 声明，旧版本由 `Tool/DbMigrate` 升级。
- `Events` 领域内部大量使用 activity 命名，与 `Application/Activities`（角色活动占用，基线 C18）撞名；ArchitectureBaseline 未给托管活动单独的组件身份。

## Goal

托管活动的公共框架（身份、修订号、期次、启停、有效期、展示文案、对账、通知、GM 变更与存储）保持统一；每个活动的可变部分由活动自己声明，并在启动时登记到管理器。此后新增一个托管活动只需提供活动自身的声明、所属领域一处登记，以及按需提供的活动自己的协议参与者和前端页面，不修改框架文件。现有 14 个活动及安图恩条目对客户端、GM 与玩法侧的可观察行为保持不变。

## Scope

### In

- 活动自声明与启动登记：每个托管活动自己提供稳定的类型键、数字活动 ID、初始配置、支持的 GM 操作、专属参数及其校验、启用前检查、对全服共用帧（EVENT_INFO 条目，定时副本／玩法／任务开放状态）的贡献；启动时校验 ID 与类型键唯一，不合格拒绝启动。
- 通用配置变更与开放判断收归框架，累计周签到与比武的配置变更、新建期次和开放判断也改走框架；二者的玩法（签到进度与领奖、比武轮次与投注、维护计时）保持在原领域。
- 客户端刷新接入点：活动在自己的协议切片登记参与者，参与者同时负责登录入场与活动变化刷新两个时机，由参与者自行判断是否响应某次变化；全服共用帧由框架汇总组帧；移除 `EventsChanged` 的按活动布尔标志与订阅者中的具体活动 ID 判断；刷新处理移出周签到切片。通关、签到领奖等非活动触发的刷新经同一接入点。
- 玩法侧对“活动是否开放”的询问不再依赖散落的整数活动 ID。
- GM：后端保留统一的活动变更入口，活动专属参数交由该活动解释与校验；前端按活动的类型键登记专属页面，无专属参数的活动使用通用页面，前端不再按具体活动类型分支。
- 数据库：重新设计活动配置存储以承载通用字段与每个活动自己的参数，提升结构版本使旧库被拒绝启动；`Tool/DbMigrate` 提供从当前主干版本升级的一步，仅清空活动配置与活动已应用状态，其余数据保留。
- `Events` 领域内的命名与托管活动概念一致，并在文档中区分“托管活动（Events）”与“角色活动占用（Activities）”。
- 文档：ArchitectureBaseline 登记托管活动组件；相关专项文档（事件与通知、数据库迁移、架构）更新为新结构；新增托管活动开发指南并登记到 `AGENTS.md` 阅读表。
- 使用当前主干服务实际数据库（经上述迁移）准备用户实机测试，提供编号测试流程。

### Out

- 每日／每周固定时段等非单一连续区间的有效期模型。
- 活动配置读取缓存与快照性能优化。
- 任何活动玩法规则、奖励、准入或副本玩法种类的改动。
- 新增活动。
- 旧活动配置数据的保留或格式转换。
- 版本号修改、创建 PR、合并、发布（见 Requires Confirmation）。

## Root Intent Coverage

| Intent ID | Source anchor and material intent | Disposition | Contract location or distinct active owner / authority | Rationale and evidence |
|---|---|---|---|---|
| RI-1 | 用户：整体框架不变，可变区域和活动信息由活动自己提供，启动时注册到管理器 | in_scope | Goal；Scope In 第 1、2 项；SC-3、SC-4 | 用户提出的核心结构 |
| RI-2 | 用户：刷新逻辑留在活动，框架给接入点，活动注册进去（参照登录聚合） | in_scope | Scope In 第 3 项；SC-2、SC-3 | 对齐中扩展为同时覆盖登录入场与刷新，用户确认 |
| RI-3 | 用户：前端由活动声明不变标识，前端按标识写对应页面做软连接，不做通用表单渲染 | in_scope | Scope In 第 5 项；SC-5 | 对齐中补充“无专属参数走通用页、软连接有测试兜底”，用户确认 |
| RI-4 | 用户：本轮后出 1.0.0，不承诺对之前数据库格式兼容 | authorized_change | Scope In 第 6 项；Scope Out 第 5 项；SC-6 | 用户明确放弃旧活动配置兼容；用户选定迁移工具清空活动配置以便用当前主干库测试 |
| RI-5 | 分析结论：签到与比武复制配置变更与开放判断且已不一致 | in_scope | Scope In 第 2 项；SC-4 | 用户确认的对齐范围第 2 项 |
| RI-6 | 分析结论：活动 ID 散落、玩法侧以整数 ID 询问开放 | in_scope | Scope In 第 4 项；SC-4 | 用户确认的对齐范围第 4 项 |
| RI-7 | 分析结论：Events／Activities 命名混淆，基线缺托管活动组件 | in_scope | Scope In 第 7、8 项；SC-7 | 用户确认的对齐范围第 7 项 |
| RI-8 | 分析结论：单一连续有效期不适配周期时段活动 | authorized_change | Scope Out 第 1 项 | 对齐时列为不包括，用户确认 |
| RI-9 | 分析结论：逐活动读库、无缓存的性能隐患 | authorized_change | Scope Out 第 2 项 | 对齐时列为不包括，用户确认 |
| RI-10 | 现有 14 个活动及安图恩条目对客户端、GM 与玩法侧行为保持不变 | in_scope | Goal；Constraints；SC-1、SC-2 | 用户确认的“必须保持的行为” |
| RI-11 | 用户即将补全大量活动功能（本轮不新增活动） | authorized_change | Scope Out 第 4 项 | 本任务为其准备结构；新增活动为后续任务 |
| RI-12 | 仓库规则：新功能流程——独立工作区、用当前主干实际数据库做用户测试、用户通过后才建 PR | in_scope | Scope In 第 9 项；SC-8；Requires Confirmation | `AGENTS.md`、`Document/FeatureDevelopment.md` |
| RI-13 | 仓库规则：版本号只由用户授权后在主干修改 | in_scope | Scope Out 第 6 项；Requires Confirmation | `Document/server-ci-release.md#版本规则`；1.0.0 由用户另行在主干处理 |
| RI-14 | 用户：实施由 Codex `gpt-6.2-sol` high 执行，其余子代理自选 | in_scope | Authorization | 执行方式指示，不构成结果要求 |

## Constraints

- 遵守 `AGENTS.md` 与 `Document/Architecture.md` 的分层：Application 不认识协议字节布局，协议组帧留在 Protocol；注册随领域在各自 `*Registration.cs` 显式登记。（仓库规则）
- 登录入场与刷新时发给客户端的活动相关帧，其内容与先后顺序与改造前一致；A21 是否存在顺序约束未核实前，以改造前顺序为准。（用户确认的必须保持行为；未核实的客户端约束属实质风险）
- GM 现有的配置、启停、新建期次操作语义保持不变，专属参数在接口上的承载形式除外。签到、比武与入口基类之间不一致的公共校验统一到框架后：凡改造前该活动会拒绝的输入，改造后仍拒绝；统一允许收紧（例如改造前被静默忽略的无关参数改为拒绝），不允许放宽；公共拒绝文案可统一为框架文案；各活动特有的拒绝条件（签到的新建期次与“已有进度的期次不能改时间范围”、比武的 PVF 可用检查）由活动自己的声明保留。差异逐项记录在 `Document/tasks/self-registering-activities/`。如需放宽任何拒绝，先请用户决定。（用户确认的必须保持行为与“通用变更逻辑收归框架”）
- 自动测试使用隔离数据库；用户测试前对当前主干实际数据库做一致备份，不让两个 Host 同时写该库。（`Document/FeatureDevelopment.md`）

## Success Conditions

| ID | Observable condition | Required evidence |
|---|---|---|
| SC-1 | 解决方案构建通过，全部自动测试（服务端与 GM 前端）通过，无新增跳过。 | 构建与测试命令输出；与基线比较的跳过清单。 |
| SC-2 | 对 14 个托管活动及安图恩条目，在各自开与关两种状态下，改造后登录入场与活动变化刷新发给客户端的活动相关帧与改造前逐字节一致、顺序一致；GM 列表、配置、启停、新建期次的结果与改造前一致，拒绝行为符合 Constraints 中的统一规则（改造前拒绝的仍拒绝，收紧逐项记录，无放宽）；玩法侧判断活动开放的结果与改造前一致。 | 在改造前基线上记录并在改造后比对的帧对照测试；GM HTTP 回归测试（覆盖记录的每项校验差异）；开放判断回归测试。 |
| SC-3 | 在测试中加入一个仅由自身声明与一处登记构成的假活动（含一个刷新参与者），不修改任何框架文件，即出现在 GM 列表、可被配置与启停、开放时出现在 EVENT_INFO 与其声明的共用开放状态中、变化时其参与者在登录入场与刷新中被调用。 | 对应自动测试；该测试的变更不触及框架文件（diff 可查）。 |
| SC-4 | 框架代码不引用具体活动的类型、ID 或类型键；签到与比武的配置变更与开放判断走框架；活动 ID 或类型键重复时启动失败；玩法侧不再以散落整数 ID 询问开放。 | 扫描真实生产类型并附反例的架构测试；重复登记启动失败测试。 |
| SC-5 | 前端不再按具体活动类型分支；前端页面登记表的类型键均为后端已声明的类型键，后端声明了专属参数的活动在前端均有登记页面，其余活动使用通用页面。 | 前端测试及前后端类型键对照测试；源码扫描结果。 |
| SC-6 | 当前主干版本的数据库被新服务端拒绝启动；经 `Tool/DbMigrate` 升级后，活动配置与已应用状态被清空，账号、角色、资产与进度等其余数据保持不变，新服务端可正常启动并在 GM 重新配置活动。 | 迁移工具测试；对当前主干实际数据库备份副本执行迁移前后的数据比对。 |
| SC-7 | ArchitectureBaseline 登记托管活动组件；事件与通知、数据库迁移、架构文档反映新结构；新增托管活动开发指南并登记到 `AGENTS.md`；文档区分托管活动与角色活动占用。 | 文档 diff 与内容检查。 |
| SC-8 | 用户在当前主干实际数据库的一致备份副本经迁移后（迁移实际库本体需另行确认）按编号流程完成实机测试并明确反馈通过：重新配置并启停活动、登录与在线时的活动显示与刷新、定时副本开放、签到、比武、幸运角色、爆率与免疲劳生效。 | 用户反馈；`Document/tasks/self-registering-activities/` 中的测试流程与结果记录。 |

## Authorization

| Capability | Evidence | Authorized scope |
|---|---|---|
| task | 用户：“ok，这些就算对其了。你来写任务契约后实施吧。实际施工让sol 6.2 high去跑，其余的用什么子代理按你喜好。”随后在对齐确认中选择“确认，按此开工”，测试数据库选择“迁移工具清空活动配置（推荐）”。 | 本契约 Scope In 的全部内容：任务工作区与分支、契约与工作流产物、实现、自动验证、`Tool/DbMigrate` 迁移步骤、对当前主干实际数据库的备份副本做迁移与准备用户测试服务；实施交由 Codex `gpt-6.2-sol`（high），审查等其余工作可用自选子代理。 |

## Requires Confirmation

- 停止或替换当前正在运行的主干服务、对其实际数据库本体执行迁移。
- 推送分支、创建 PR、Codex 审核闭环后的合并、分支与工作区清理。
- 修改版本号（1.0.0）、打 tag 或发布。

## Assumptions

- A21 客户端对登录入场段内活动相关帧之间的先后顺序可能有约束；在核实之前按改造前顺序保持不变。
- 当前主干服务在本机运行，其实际数据库路径可从运行进程与配置核实。
