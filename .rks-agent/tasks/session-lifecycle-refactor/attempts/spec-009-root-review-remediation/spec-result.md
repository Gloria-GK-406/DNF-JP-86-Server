---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# 封存结果

## 交付

- 角色活动存储拒绝写回非当前代次的占用，并在读取及暂存提交时复核。角色键可继续回答无会话持有者的占用。决斗房重登回归通过，两塔复用同一存储校验。
- 精确受众被过滤或精确直投找不到物理连接时，失配身份通过发件箱工作单元筛选，进入同一幽灵信箱去重与限流。仍为当前选择的精确身份由正常离场流程处理。
- L1 组队回城恢复在结束整 run 写单元前取消拟回城成员的卡牌计时，L2 放弃在放弃单元前只取消该角色的计时。离场失败时自动翻牌不会提交奖励。
- 已更新现行架构基线及活动、出站和副本离场说明。三项修正落实根审核裁定及既有 SC-9 边界。

## 验证

- [独立审核与两轮复核](reviews/change-review.md)
- [完成验证与回归用例](verification/completion-evidence.md)

## 仓库结果

- 基线 `a6e69f4ad4bd6f110d0e7e740b43ed3d21359016`，工作区位于任务分支 `task/session-lifecycle-refactor`。
- 变更位于 Application 的活动、通知、会话和发件箱，Protocol 的副本离场与卡牌，相关 Abstractions、测试、五份权威文档及本子项证据。无需回退，根控制器继续处理根地图和集成。

## 剩余风险

- 出站仍是幽灵发现的触发条件，无后续角色出站的残留依靠现有清理路径。
- 决斗线级帧到达存在已知时序波动，A21 实机尚未验证。 [验证记录](verification/completion-evidence.md)
