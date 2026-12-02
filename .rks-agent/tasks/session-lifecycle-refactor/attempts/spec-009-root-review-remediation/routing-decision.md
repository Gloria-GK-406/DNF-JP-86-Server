# 路由决策

- TaskContract: `./TaskContract.md`
- Contract revision: `1`

## 就绪

契约第 1 版经独立审核批准。根控制器给出三项最小修正及逐项验收，根验证提供完整失败身份对照。

## 结构选择

- Selected workflow: `single-spec-workflow`
- 理由：三项修正一起解除此次根审核阻断。会话结束后重登、出站早退及写单元失败涉及多步组合，独立复核和回归可避免只验证正常流程。
- 重选条件：发现变化超出根 SC-9，或出现需要控制器裁定的持久化风险。

## 控制器选择

- Controller: `sdd-standard`
- Profile source: `planned-delivery`
- 理由：简短计划固定活动暂存提交、早退判活入箱和卡牌计时阶段的顺序，避免把原有回滚筛选和帧序迁走。

## Execution Configuration

- Profile: `planned-delivery` with `sdd-standard`; long-running: `no`
- Spec baseline: `a6e69f4ad4bd6f110d0e7e740b43ed3d21359016`
- Gates: `implementation: auto, review: auto, verification: auto`
- Bound methods: `implementation: test-driven-development`
- Artifact path overrides: `none`
- Parent controller: `../../multi-spec-map.md`
