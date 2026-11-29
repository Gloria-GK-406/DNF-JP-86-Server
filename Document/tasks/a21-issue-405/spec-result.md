---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# #405 本地候选

## 交付

普通卡确认使用后同事务扣一张并登记该角色的待更名权益，随后复用服务端 `0x0007` 回选流程。成功提交新名时同事务结清权益。商城卡在成功提交时扣除。A21 实机通过普通卡自动回选、正确的说明文案、改名和再次进城后的单次扣卡。商城卡购买、客户端失败与取消提示、断线重登和双端身份显示待实机。

## 验证

[独立审核及自动验证](verification/completion-evidence.md) · [A21 实机步骤](user-test.md)

## 工作树

功能分支 `task/a21-issue-405`，主干基线 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。首轮实现检查点 `28be13262`，审核修正 `03e8a94b5`。本分支 SQLite v52 将旧测试构建的未扣费激活记录清除，测试使用隔离库。
