---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-009-root-review-remediation/TaskContract.md
contract_revision: 1
reviewer: Codex 独立子契约审核代理 contract_review
selection_basis: 根控制器要求全新独立环境审核核心问题，审核者未参与此子契约建模、对齐或路由
verdict: approved
---

# 子契约审核

核对了控制器派单原文、仓库约束、基线 D9～D12、结果不明的离开裁定、根契约第 2 版和根地图第 9 行，以及根审核与根验证。 [根契约](../../TaskContract.md) · [根地图](../../multi-spec-map.md) · [根审核](../../root-review.md) · [根验证](../../root-verification.md) · [离开裁定](../spec-007-ghost-session-discovery/controller-ruling.md)

RI-1～RI-4 与 RI-6 覆盖三项整改、验证与文档、既有行为边界。AC-1 要求确认回滚后重登并经他人更新再验证真实准入，两塔可用证据证明共用边界。AC-2 要求用真实受众解析和无传输连接的精确直投分别驱动相同清理命令，并保留事务筛选、去重与限流。AC-3 保留 L1／L2 原受众与写前取消，并以失败后未提交奖励为通过条件。AC-4 以指定构建、测试和失败身份对照验证。RI-5 交由仍在执行的根控制器，根 SC-11、SC-12 继续承担集成与对外报告。子项授权照录根契约原文，范围落在根授予的本地整改、验证与文档更新之内。

| 维度 | 证据类型 | 证据 | 后果 |
|---|---|---|---|
| quality | observed | 根审核的三种组合故障都对应一个可观察的端到端判据 | 可用组合回归发现单路径表征遗漏的故障 |
| efficiency | proxy | 两塔允许用共用读写拦截的证据，验证可复用已有根基线 | 预计减少重复取证 |
| cost | proxy | 根验证记录已有全量用例和时长，此次仍要求构建与带 PVF 全量验证 | 主要成本是验证运行时间 |
| cognitive burden | proxy | 三项整改各自对应一条验收，兼容边界附有直接依据 | 复查可按场景定位证据 |
| actual human participation | observed | 根契约记录用户的范围决定、文档同步要求及执行授权原话 | 可继续同范围整改，出现重大偏差或持久化风险时交控制器裁定 |
