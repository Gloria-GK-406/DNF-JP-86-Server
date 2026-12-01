# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/TaskContract.md`
- Contract revision: `2`（独立评审 `task-contract-review.md`：approved，绑定 revision 2）

## SDD Readiness

目标、范围与 12 条验收均来自用户逐条拍板的决策 D4～D12；现状经两份逐行盘点确认，分阶段方案经一轮外部核心问题评审修订。执行方向已知：在现有执行器、工作单元与发件箱机制上新增生命周期编排与活动状态，并迁出旧路径。剩余不确定性仅在实现细节（各进入步骤的可重复性逐项核实、A21 帧序保持），由各阶段表征测试把关。

## Structural Selection

- Selected workflow: `multi-spec-workflow`
- Rationale: 用户要求起任务契约并全权授权到 PR 合并，偏好可审计的精度。直接改动的具体失败路径是：会话进入／离开、副本离开、活动状态、幽灵发现彼此依赖，一次性迁移会同时改动 A21 入场帧序、离开通知顺序与准入口径，回归难以定位，且产出一个无法审核的超大 PR。按阶段的 Spec 让每段先补表征测试、迁移、删旧路径并独立验证与合并，时间成本换取可回滚、可审核的增量。各阶段有独立的验收边界（会话离开、副本离开、会话进入、同频道、活动状态、幽灵发现、文档同步），可分别封存或回滚，符合多 Spec 边界。
- Reroute conditions: 某阶段证明无法在不破坏 A21 帧序或持久化数据的前提下独立交付；用户改变 D9～D12 任一决策；阶段间出现必须同时提交的耦合。
