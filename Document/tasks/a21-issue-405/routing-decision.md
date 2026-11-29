# 路由裁定

- TaskContract `./TaskContract.md` revision 2。
- 独立审核见 [task-contract-review.md](task-contract-review.md)。

## SDD 就绪与结构

选角更名是普通卡和商城卡共同的结算边界。采用 `single-spec-workflow`，用持久规格和独立结果检查保护失败、取消、重放与新名一致性，以免只覆盖成功包。客户端自动回选证据是候选交付后的实机项。

## 执行配置

- `focused-delivery`，`sdd-lite`，无长周期附加控制。
- 工作树 `task/a21-issue-405`，基线 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。
- 实施、结果审核、完成验证采用自动门，规格阶段无审批门。
- 实施方法使用 `test-driven-development`，以命令与持久化的可观察结果断言资产边界。
- 使用 Profile 的默认产物路径。
