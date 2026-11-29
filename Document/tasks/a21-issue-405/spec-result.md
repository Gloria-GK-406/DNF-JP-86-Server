---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# #405 本地候选

## 交付

普通卡确认使用后同事务扣一张并登记该角色的待更名权益。成功提交新名时同事务结清权益，普通卡此时已经支付。商城卡在成功提交时扣除。当前候选可通过既有回选流程提交新名。确认后的原生自动回选、库存刷新和更名卡界面等待 A21 实机验证。

## 验证

[独立审核及自动验证](verification/completion-evidence.md) · [A21 实机步骤](user-test.md)

## 工作树

功能分支 `task/a21-issue-405`，主干基线 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。首轮实现检查点 `28be13262`，审核修正 `03e8a94b5`。本分支 SQLite v52 将旧测试构建的未扣费激活记录清除，测试使用隔离库。
