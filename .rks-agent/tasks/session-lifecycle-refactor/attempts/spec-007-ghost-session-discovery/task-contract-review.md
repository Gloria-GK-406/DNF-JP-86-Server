---
kind: rks-task-contract-review
contract_path: .rks-agent/tasks/session-lifecycle-refactor/attempts/spec-007-ghost-session-discovery/TaskContract.md
contract_revision: 3
reviewer: /root/contract_rev3
selection_basis: 未参与合同建模、意图对齐或选路的独立评审者，同一评审者复核首轮必改点
verdict: approved
---

# 子合同 revision 3 独立评审

## 依据与范围

本次复审仅核对[根控制器裁定](controller-ruling.md)引起的改动。持久化安全、独立事务和幽灵清理由[根契约](../../TaskContract.md)及[架构基线](../../../../../Document/ArchitectureBaseline.md) D9～D12 约束。三种事务结果的含义见[玩法执行规则](../../../../../Document/GameplayExecution.md)。裁定授权的收窄由 RI-2 和 RI-4 承接，固定尾步继续执行。补偿、恢复及资产结算幂等设计仍在本次范围外。

## 复审结论

通过 revision 3。6.2 已将重跑条件放在共享离开编排边界，覆盖任何入口对同一会话的重跑。SC-4 保留确认回滚后经幽灵路径成功重跑。SC-4a 通过真实提交后收尾失败，核对 B 的持久奖励未重复、精确会话 Fence 和连接关闭、run 无法再次采样结算，以及 A 的活动和运行态均清除。结果报告须列出结果不明时同 run 在线成员断开的行为变更。[子合同](TaskContract.md) [根控制器裁定](controller-ruling.md)

## 五维评价

| 维度 | 证据状态 | 证据 | 实际影响 |
|---|---|---|---|
| 质量（quality） | observed | 6.2 覆盖共享入口，SC-4 和 SC-4a 分别验收确认回滚和结果不明。 | 可同时检查确认回滚的清理成功与结果不明的资产保护。 |
| 效率（efficiency） | proxy | 6.2 要求复用既有离开编排和结果不明处理。 | 可在共享路径约束重跑，性能仍待实施验证。 |
| 成本（cost） | proxy | 范围外明确排除恢复、补偿与资产结算幂等设计。 | 预期工作集中在重跑、精确隔离及故障验证。 |
| 认知负担（cognitive burden） | observed | 6.2 写明应用边界，SC-4a 明列验证对象和报告要求。 | 实施者可以定位共享规则，评审者可逐项核验结果。 |
| 实际人工参与（actual human participation） | observed | 根契约记录用户授权原文及重大范围、持久化风险停点。 | 子项沿用该授权执行已裁定的边界，超出范围的风险仍由根控制器处理。 |
