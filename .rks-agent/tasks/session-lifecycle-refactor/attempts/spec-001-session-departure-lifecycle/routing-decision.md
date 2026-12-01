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

- Controller: `sdd-standard`
- Profile source: `single-spec-workflow` 共享 Profile `planned-delivery`，加 long-running 注意力控制（`compose_profile.py planned-delivery --controller sdd-standard --long-running`）
- Rationale: 记录的失败路径是「1.2 顶替改为独立离开」必须先于参与者独立提交，「1.7 删除」依赖 1.3～1.6 全部完成；若不先写出迁移顺序与每步的表征把关点，早期错误（例如把离开仍嵌在外层事务里就迁移持久参与者，或通知段落位错乱）会传播到后续全部参与者，最终评审才发现时返工面覆盖 18 步与 9 段通知。Lite 无 Plan，无法承载这条有序依赖链，故选 Standard 的显式 Plan。改动规模（约 13 个测试文件移植、数十个生产文件）会跨越多次上下文压缩，加 long-running 的任务单元与目标检查以防丢失总目标。Governed 的独立挑战与工件审批针对的是安全、凭据、财务或不可逆外部变更等高后果路径；本子 Spec 的持久化影响仅是提交时点重排（位置持久化、决斗离座），由表征测试与独立结果评审即可把关，不触及数据丢失路径，故不升级。

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `planned-delivery`; controller: `sdd-standard`; long-running: `true`（`attention_review: on-drift`）
- Spec baseline: `5b9820af8dfdb426adebcb8e9b95fce4b8814eff`
- Gates: `spec: none`, `plan: none`, `implementation: auto`, `review: auto`, `verification: auto`（用户已授权到合并；重大偏差回到用户）
- Bound methods: `spec: writing-specs`; `plan: writing-plans`; `implementation: executing-tasks, reviewing-work, test-driven-development`（表征测试先行，迁移步以表征测试把关）; `review: reviewing-work`（代码准则，新起独立评审者）; `verification: verification-before-completion`
- Artifact path overrides: none（`spec.md`、`plan.md`、`tasks/`、`reviews/change-review.md`、`verification/completion-evidence.md`、`spec-result.md`，均在本 attempt 目录）
- Parent controller: `../../multi-spec-map.md`
