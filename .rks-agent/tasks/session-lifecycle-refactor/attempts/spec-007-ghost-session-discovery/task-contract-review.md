---
kind: rks-task-contract-review
contract_path: .rks-agent/tasks/session-lifecycle-refactor/attempts/spec-007-ghost-session-discovery/TaskContract.md
contract_revision: 4
reviewer: /root/contract_rev4
selection_basis: 未参与合同建模、意图对齐或选路的独立评审者，按委派仅评审两处修订
verdict: approved
---

# 子合同第 4 版独立评审

## 评审范围

以已通过的第 3 版为对照，核对裁定 2 的代次修正及其对裁定 1 取证的放宽。根契约 SC-8、SC-9 约束幽灵清理与正常出站，D9～D12 约束持久化安全、离开事务、活动和幽灵发现。事务结果按玩法执行规则区分。 [子合同](TaskContract.md) [控制器裁定](controller-ruling.md) [根契约](../../TaskContract.md) [架构基线](../../../../../Document/ArchitectureBaseline.md) [玩法执行规则](../../../../../Document/GameplayExecution.md) [仓库规范](../../../../../AGENTS.md)

## 裁定

- RI-6、SC-1a 完整承接裁定 2。单一进程级计数器覆盖建连、认证、推进，明确线程安全及溢出检查，并保留身份字段和构造签名。验收区分复用同一连接 ID 的两个物理实例，直接离开与幽灵清理均需验证持久位置、新选中身份、活动及运行态。原具体数值断言按身份匹配和区分的语义调整，并逐项报告。 [子合同](TaskContract.md) [控制器裁定](controller-ruling.md)
- SC-4a 接受控制器批准的两种取证路径。选用受控参与者时，仍需验证结果不明时不重跑、精确会话隔离与连接关闭、受影响 run 不再结算及固定尾步执行，并以源码连接幻影塔实际路径。SC-4 的确认回滚重跑证据仍单独要求。补偿、恢复、资产幂等与根交付边界均沿用第 3 版。 [子合同](TaskContract.md) [控制器裁定](controller-ruling.md)

## 五维评价

| 维度 | 证据状态 | 证据 | 实际影响 |
|---|---|---|---|
| 质量（quality） | observed | SC-1a 列出持久位置及三类运行态观察项，SC-4a 保留隔离、关闭、run 与尾步验收。 | 实施验证能够分别识别旧身份误作用及结果不明后的重复结算风险。 |
| 效率（efficiency） | proxy | 裁定 2 允许受控参与者与生产幻影塔源码合取证据。 | 预期可减少为制造提交后清理异常而投入的试验时间。 |
| 成本（cost） | proxy | 代次由同一计数器分配，身份字段与签名沿用现有结构。 | 预计无需扩大身份数据结构与调用方签名迁移。 |
| 认知负担（cognitive burden） | observed | SC-1a 单列身份复用回归，SC-4a 单列事务结果不明及备选证据。 | 审查者可以按两条边界核对完成结果。 |
| 实际人工参与（actual human participation） | observed | 根契约记有用户对 D9～D12 的决策与授权，裁定和本次复审由代理执行。 | 用户已决定适用业务边界，这次技术裁定沿用已有授权。 |
