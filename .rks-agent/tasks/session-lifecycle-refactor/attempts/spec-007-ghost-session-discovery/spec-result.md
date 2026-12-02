---
kind: rks-spec-result
outcome: blocked
terminal_stage: plan
---

# 幽灵发现与限流清理阻塞报告

本报告尚未封存，由根控制器裁定后续。基线为 `92f6ba0ea3de39e97f39ca5e557482257331bb05`，工作区处于 `task/session-lifecycle-refactor`。第一份规划提交尚未创建，生产与测试源码无差异。子目录保留已评审契约、路由与规划草稿。父控制器无需回滚产品提交。

## 阻塞原因

阶段 6.2 依赖对精确旧身份自动重跑原离开编排。源码显示，幻影塔离开在 SQLite 已提交但资源收尾失败后，可留下含同一旧身份的塔快照。重新执行这一离开步骤可能再次给仍在线的队员发放金币、物品或经验。该路径触及根契约的持久化数据风险停点和 D9。

1. 幻影塔 11001 可多人进入，且没有死亡塔专用快捷栏替换。两人对局中，B 已死亡但仍在线，A 是最后存活者。A 离开后剩余成员全死亡，塔进入 `Defeated`，对仍在世界的 B 执行奖励结算。奖励写入资产，结算状态和移除 A 都暂存在塔的内存参与者中。 [塔种类](../../../../../Server/src/Dfo.Server.Infrastructure/Content/PvfIllusionTowerContentSource.cs#L15) [多人入口](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L77) [离开规则](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDgn.cs#L131) [结算与暂存](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L319) [奖励写入](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerRewardDomainService.cs#L74)
2. SQLite 先于内存参与者提交。数据库提交后若资源释放报错，SQLite 抛 `PostDurableCleanupFailure`。事务跳过内存提交并回滚暂存，幻影塔旧快照仍含 A，已经落库的奖励仍在。离开编排记录该参与者的失败，尾步仍结束 A 的活动、运行态和精确选中身份。 [SQLite 边界](../../../../../Server/src/Dfo.Server.Persistence/Database/SqliteDatabaseParticipant.cs#L182) [事务顺序](../../../../../Server/src/Dfo.Server.Application/Transactions/DomainTransaction.cs#L192) [塔状态提交](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L411) [离开尾步](../../../../../Server/src/Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs#L230)
3. 若后续出站发现 A，重跑会再次采样仍含 A 的塔快照。幻影塔 `Find` 只比对精确成员身份，`Match(leaving: true)` 允许该已离开身份，并以仍在线的 B 作为奖励对象。奖励流程直接加资产，未查验同一 run 已持久结算的凭据。安全的持久结果判定不能仅依赖旧身份或当前快照。 [重新采样](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDepartureParticipant.cs#L20) [精确会员查找](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L43) [离开资格](../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L152)

## 证据与边界

- 基线 Release 构建成功，0 警告、0 错误。`python3 -B Tool/ProjectReferences/check.py` 通过，覆盖 13 个生产项目、32 条直接引用。
- 现有 SQLite 故障注入测试 `TransactionUncertaintyTests.RealFacetCleanupFailureAfterDurableCommitIsTyped` 单跑通过，实测在抛上述错误后新连接仍能读到已提交行。幻影塔二次发奖是组合源码推演，尚未执行完整的两人塔故障注入。 [故障注入与读回](../../../../../Server/tests/Dfo.Server.Persistence.Tests/Database/TransactionUncertaintyTests.cs#L42)
- PVF 全量基线已完成，测试退出码 1。9 个工程共 13,737 例，13,647 通过、77 失败、13 未执行。三项非 Unit 守护各有一个失败，分别为写入口分类、可变状态普查和原始物品期限来源。完整日志及具名结果在 `/tmp/dnf-spec007.TsWstn/baseline-tests.log` 和同目录 `baseline-trx/`。候选版本未产生，Unit、守护与 PVF 回归对照及 A21 实机仍未完成交付验收。

## 恢复前需裁定

根控制器需确认持久结果不明的参与者如何交给恢复流程。可评估先以已确认回滚或纯运行态为自动重跑边界，记录结果不明的参与者并留给原 owner 核对，或先交付塔结算的持久幂等凭据再启用完整离开重跑。前一方案改变阶段 6.2 无条件重跑及残留清理的验收范围，后一方案涉及本子项范围外的资产结算设计。
