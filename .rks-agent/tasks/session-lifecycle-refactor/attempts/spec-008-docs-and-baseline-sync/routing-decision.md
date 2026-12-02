# Routing Decision

- TaskContract: `TaskContract.md`
- Contract revision: `2`

## SDD Readiness

根 SC-10、方案阶段 7 及七项封存结果已明确更新范围、代码依据和验收。第 2 版已获独立评审通过，外部前置为空。收尾能否局部实施取决于现有事务、投影及源代码守护的证据。

## Structural Selection

- 选择：`single-spec-workflow`。
- 理由：根控制器要求逐项回查文档、基线和代码。只逐篇修文档容易漏掉旧规则与守护相冲突的地方，也容易把前序的连带差异写成现行保证。同一份 Spec 约束文档落点、12 项修正、根 diff 复查及局部收尾，用一次交付验收核对这些证据。
- 重定条件：若局部收尾必须改变既定帧序、受众、事务或资产边界，或者根 diff 查出需另行处理的新偏离，交根控制器裁定范围后再决定处理方式。

## Controller Selection

采用 `sdd-standard` 的 `planned-delivery`。文档事实归属、三项偏离的根差异以及收尾兼容证据需要同一份执行计划。独立结果评审覆盖这些交叉项，现行事务、交付及资产边界给出了局部变更的停止条件。

## Execution Configuration

- Profile: `planned-delivery`
- Controller: `sdd-standard`
- Long-running: false
- Gates: spec、plan 为 none，implementation、review、verification 为 auto。
- Bound methods: 实施用 `executing-tasks`、代码回归用 `test-driven-development`、偏离复查用 `detecting-architecture-deviations`，现行基线修订用 `mapping-architecture-baseline`。
- Spec baseline: `08a7368b32f0243690ee3d75a46d7d9d9fe75207`
- Workspace: 共享链接工作区 `task/session-lifecycle-refactor`，仓库顶层及文件归属以 Git 与解析后的路径核对。
- Parent controller: `../../multi-spec-map.md`
