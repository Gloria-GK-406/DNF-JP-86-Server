# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-001-session-departure-lifecycle/TaskContract.md`
- Contract revision: `2`（独立评审 `task-contract-review.md`：approved，绑定 revision 2；revision 1 为 changes_required，已被取代）

## SDD Readiness

子合同的意图来自父契约（revision 2，已 approved）与根控制器指派的有界结果：方案阶段 0.1、0.2 顶替部分与阶段 1.1～1.7。范围、9 条验收与有意行为变更清单都已固定。现状由 `inventory-session.md` 逐行盘点，覆盖 18 步离开清理、6 处调用方、9 段通知与四类绕开清理的离场；目标结构与步骤已在 `refactoring-plan.md` 中写明。执行方向已知：在现有执行器、工作单元与发件箱之上新增离开编排，先补表征测试，再迁移，最后删除旧路径。剩余不确定性有三项：参与者两阶段采样与通知段落位、顶替改为独立离开后选角步骤 1 的重排、交易跨区当次失效的承接方式。这些都属于 Spec 与 Plan 层的实现选择，由表征测试把关。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界，即「选中会话离开经单一编排」。表征测试、编排机制、顶替改为独立离开、参与者迁移、四类占用纳入与删除旧单体，都服务于同一个可观察结果，并共用同一组 9 段通知与离开效果表征测试作对照。1.2 必须先于参与者独立提交，1.7 的删除依赖 1.3～1.6 全部完成，拆成多个 Spec 都无法单独验收或回滚。如果不走 SDD 直接改，这条耦合链会在 A21 通知顺序与持久化提交时点上埋下难以定位的回归。用一个 Spec 加 Plan 分步迁移，可以让每步都以同一表征测试把关，付出的时间是值得的。
- Reroute conditions: 证明阶段 1.6 的四类占用纳入必须与 1.3～1.5 分开验收、封存或回滚（例如摆摊新增通知需先实机确认才能合并）；或顶替改为独立离开后无法在不改变进入失败语义的前提下完成，必须与阶段 3 合并交付。

## Controller Selection

- Controller: `<由 single-spec-workflow 填写>`
- Profile source: `<由 single-spec-workflow 填写>`
- Rationale: `<由 single-spec-workflow 填写>`

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `<由 single-spec-workflow 填写>`; long-running: `<由 single-spec-workflow 填写>`
- Spec baseline: `<由 single-spec-workflow 填写>`
- Gates: `<由 single-spec-workflow 填写>`
- Bound methods: `<由 single-spec-workflow 填写>`
- Artifact path overrides: `<由 single-spec-workflow 填写>`
- Parent controller: `../../multi-spec-map.md`
