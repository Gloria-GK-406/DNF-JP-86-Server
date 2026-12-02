# 路由决策

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-007-ghost-session-discovery/TaskContract.md`
- Contract revision: `4`（[独立复审通过](task-contract-review.md)）

## SDD Readiness

根控制器已限定 D12 与方案阶段 6.1～6.3，根授权覆盖此结果。子合同写定角色目标冻结、数组判活、去重限流和复用离开生命周期的验收，并用同连接换角、混合有序组和两种离开事务失败核验。合同 revision 4 纳入进程级代次隔离和结果不明的可替代取证。前序生命周期与活动存储已封存。精确目标如何传过仅携带连接的登记入口、如何给清理 CMD 配置既有离开权限、哪些扫描分支已有等价触发，由后续 Spec 与 Plan 根据当前代码确定。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 目标是通过同一条出站链路发现并清理旧会话。观察、启用、清理旧路径各有验证点，共享选中会话身份与同一个验收边界。直接切换容易在连接级适配器丢失旧角色身份，或在丢帧时截断有序组的失败传播。依次用观察阶段、换角与失败注入用例、原线级回归及完整结果评审控制这些风险，投入与根控制器要求的兼容精度相称。
- Reroute conditions: 若证据表明当前目标需要扩大清理范围、改变正常出站或离开权限边界、引入持久化风险，或出现可独立验收与回滚的结果，由根控制器重新确认边界。

## Controller Selection

选择 `sdd-standard` 与 `planned-delivery`。出站兼容取决于先建立精确绑定与观察，再启用丢弃。计划固定这一顺序，并在独立交付评审前保留可查的中间提交。现有离开编排、持久资产回收和事务边界继续承担原职责。

## Execution Configuration

- Parent controller: `../../multi-spec-map.md`
- Controller: `sdd-standard`
- Profile: `planned-delivery`
- Long-running: `false`
- Spec baseline: `92f6ba0ea3de39e97f39ca5e557482257331bb05`
- 闸门：Spec、Plan 为 `none`；实施、独立结果评审、新鲜验证为 `auto`。
- 方法：实施绑定 `test-driven-development`；结果评审由独立子代理按核心结构与契约差异判定；采用 Profile 默认产物路径。
- 工作区：共享 linked worktree `task/session-lifecycle-refactor`。准备时 HEAD 等于基线，未跟踪路径仅本子项，暂存区空。
