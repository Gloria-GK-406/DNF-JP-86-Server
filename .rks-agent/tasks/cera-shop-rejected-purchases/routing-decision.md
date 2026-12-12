# Routing Decision

- TaskContract: `.rks-agent/tasks/cera-shop-rejected-purchases/TaskContract.md`
- Contract revision: `3`（`task-contract-review.md`：`approved`，`contract_revision: 3`）

## SDD Readiness

意图、范围与验收已稳定：四类商品各有可观察的交付语义（SC-1..SC-4），全目录对比（SC-5）给出客观的整体判定，停止点明确。执行方向已知：复用既有契约续期、物品期限规则、技能页解锁与角色信息刷新；剩余不确定性是两个未经实机验证的推定，契约已要求证据冲突时停下询问。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 用户明确要求以任务契约完成，表明重视精确交付；直接做的现实风险是四类改动集中在同一条报价／交易路径上，容易漏掉附带约束（例如契约组件转为账号续期后赠送检查失效、技能页扩展券每角色一次、全目录不回归），而这些只有对照契约的完整结果审查和全目录重跑才能稳定发现。四类共用同一商城购买入口、同一事务与同一验收（SC-5 全目录对比），没有可独立验收或回滚的边界，故为单一 Spec。
- Reroute conditions: 证据显示某类商品的交付语义与假设冲突且用户决定拆出或推迟该类；或发现某类需要独立于商城购买路径的新子系统（例如账号级新存储与新协议），使其验收可以独立成立。

## Controller Selection

- Controller: `sdd-standard`
- Profile source: `planned-delivery`
- Rationale: 相比 Lite，Standard 多出的 Plan 在这里有实际价值：仓库流程要求先收集客户端／70／上游证据并确定方案，再改产品代码；报价模型需要同时容纳“礼包组件转契约”“技能页解锁”两种非物品交付，并与赠送检查、交易内续期、购买后通知顺序耦合，先写清这些决定能避免错误的早期结构一路传到最终审查才返工。不选 Governed：改动不触及凭据、隐私、外部不可逆操作，自动测试只用隔离库，停止点之前不部署不推送，普通完整结果审查与全量重跑足以兜底。

## Execution Configuration

- Profile: `planned-delivery` with `sdd-standard`; long-running: `no`
- Spec baseline: `64860bb2c735ea2c3921997981442411d9a0987e`
- Gates: `spec: none`, `plan: none`, `implementation: auto`, `review: auto`, `verification: auto`
- Bound methods: `implementation: test-driven-development`
- Artifact path overrides: `none`
