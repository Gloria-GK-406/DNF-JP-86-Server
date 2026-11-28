---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# #405 本地候选

## 交付

普通卡、商城卡与原生选角提交共用一次更名结算。成功时同事务保存新名字和扣卡，失败保持角色名和资产。当前候选使用既有的回选流程。客户端自动回选及界面显示等待 A21 实机样本。

## 验证

[独立审核及自动验证](verification/completion-evidence.md) · [A21 实机步骤](user-test.md)

## 工作树

功能分支 `task/a21-issue-405`，主干基线 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。实现检查点 `28be13262`，审核修正 `03e8a94b5`。SQLite 结构迁移为 v50 → v51，测试使用隔离库。
