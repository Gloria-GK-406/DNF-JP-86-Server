# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-002-dungeon-departure-lifecycle/TaskContract.md`
- Contract revision: `2`（独立评审 `task-contract-review.md`：approved，绑定 revision 2；revision 1 为 changes_required，已被取代）
- 评审的不阻断提醒（执行时遵守）：SC-6「保持原断言」与 SC-4 允许的 sink 替身等价替换以 SC-4 为准，例外逐条注明；L1 中 `EndWholeRunAsync` 返回空集时卡牌已对全部回城成员取消，这是非失败分支，若迁移后无法保持，按 Constraints 停止规则回报，不当作失败边角放行。

## SDD Readiness

子合同的意图来自已 approved 的父契约（revision 2）与根控制器指派的有界结果：方案阶段 0.3 加阶段 2.1～2.4。范围、7 条验收、零行为变更边界与 D10 失败语义都已固定。现状已有逐行盘点：`inventory-dungeon-admission-outbox.md` §1 列出 10 条路径、收尾矩阵与不一致之处；spec-001 已建成会话离开编排，可作为参与者约定的对照。执行方向已知：先补 L1～L10 收尾矩阵表征，再新增触发点与参与者，逐条迁移路径，最后删除 sink 接口和冒名契约。剩余不确定性有三项，都属 Spec 与 Plan 层的实现选择，由表征测试把关：

- 编排方与参与者契约放在哪一层，才能让 Application 中的 L10 调用触发点而不反向依赖 Protocol；
- Buff 帧怎样经编排方登记，才能保持各路径帧序；
- L1 的卡牌取消从单元前移到提交后，是否影响成功路径的可观察结果。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界，即「副本离开经单一触发点，共享收尾以参与者登记」。表征、扩展、迁移与删除服务于同一个可观察结果，并共用同一套 L1～L10 矩阵表征作对照。删除 sink 和冒名契约依赖全部 10 条路径迁移完成；L10 迁移又依赖触发点已建成。拆成多个 Spec 后，任何一份都无法单独验收或回滚。如果不走 SDD 直接改，10 条路径各自不同的成员粒度与帧位置（L1、L4、L5）容易在迁移时被抹平，引入难以发现的帧序或 Buff 回归。用一个 Spec 加 Plan 分步迁移，可以让每一步都由同一组矩阵表征把关，付出的时间值得。
- Reroute conditions: 出现以下任一情况时重新路由：
  - 证明某些路径必须改变成功路径的可观察行为才能接入触发点，需要回到用户裁定；
  - `DungeonRunDeliveryRegistry` 回到协议内部必须连带处理 D-04 的其他冒名契约实例，超出根 Scope；
  - 触发点无法在不让 Application 反向依赖 Protocol 的前提下建成，需要改变分层基线。

## Controller Selection

（待根控制器激活后，由 single-spec-workflow 补充）

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

（待根控制器激活后补充 Profile、Spec baseline、Gates、Bound methods 与 Artifact path overrides）

- Parent controller: `../../multi-spec-map.md`
