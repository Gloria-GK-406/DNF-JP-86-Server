---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# #405 本地候选

## 交付

普通卡确认使用后同事务扣一张并登记该角色的待更名权益，随后复用服务端 `0x0007` 回选流程。成功提交新名时同事务结清权益。商城卡在成功提交时扣除。A21 实机通过普通卡自动回选与更名、商城购买及更名、再次购卡间隔提示。商城购买后的自动回选、到期再购、客户端失败与取消提示、断线重登和双端身份显示待实机。

## 验证

[独立审核及自动验证](verification/completion-evidence.md) · [A21 实机步骤](user-test.md)

## 工作树

功能分支 `task/a21-issue-405`，初始基线 `86259f8a9`，PR 变基至 `20673b082`。实机使用变基前的隔离构建 `30d03a0bc` 和 SQLite v52。合并候选从主干 SQLite v53 升到 v54，直接新增更名表。测试构建的 v52 迁移不进入主干升级链。
