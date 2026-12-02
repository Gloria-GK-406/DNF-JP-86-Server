# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-005-activity-query-and-admission/TaskContract.md`
- Contract revision: `3`（独立评审见 `task-contract-review.md`）

## SDD Readiness

子合同的意图来自已 approved 的父契约（revision 2）与根控制器指派的有界结果：方案阶段 0.4 与 5a（5a.1～5a.3）。目标结构（只读组合的活动查询、集中准入表、判定方迁移、协议层判定下沉、结构守护）、行为保持口径（11 处不对称保留可观察后果，差别写成准入表的不同冲突集合）、保留直接调用的四类许可理由与验收证据都已写定。现状由盘点第 2 部分逐项记录（17 种占用、P1～P25、Q1～Q17、判定方 × 占用矩阵、11 处不对称）。

执行方向已知：先在 Spec baseline 上重新核对盘点并写准入矩阵表征测试，再建活动查询与准入表，然后按判定方分组迁移，最后删除自拼查询并加守护。剩余不确定性属于 Spec 与 Plan 层的选择：活动种类的切分粒度（交易已接受／未接受、专家商店按角色／按会话、副本占位与 run 直查是否拆开）；只有角色标识的他人查询与「已断线占用仍在」情形如何经会话键查询表达；Q 类判定各自移入哪个领域服务（`PartyRunAdmission` 所在的队伍服务不能依赖 run）；结构守护如何区分「做准入」与「按所在副本分派、投影」的注入。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界：「是否被活动占用」由活动查询与准入表统一回答，且口径与迁移前一致。表征测试是迁移的对照，活动查询与准入表是迁移的落点，结构守护只有在所有协议层判定下沉后才能通过；拆成多个 Spec 时，中间状态既无法单独证明口径一致，也无法单独启用守护。不走 SDD 直接改时，四十余个判定点分散在两层、十余个领域，最容易出的错是在「统一拼法」时悄悄抹平某处不对称，或漏掉某个协议层判定；先锁定表征、再按分组迁移、最后独立评审，足以防住这两类失误，付出的时间与 D-06 的范围相称。
- Reroute conditions: 出现以下任一情况时重新路由：
  - 证明某处不对称无法在不改变可观察结果的前提下经准入表表达，且不属于四类许可的保留理由，需要改变目标；
  - 协议层判定下沉要求改变分层规则或项目引用（如 Application 依赖 Protocol）；
  - 只读组合必须新增状态才能满足按会话代次作键，实质落入 5b 范围；
  - 迁移触及持久化数据。

## Controller Selection

- Controller: `sdd-standard`
- Profile source: `planned-delivery`，加 long-running 注意力控制（`compose_profile.py planned-delivery --controller sdd-standard --long-running`）
- Rationale: 记录的失败路径要求严格的先后顺序：表征测试必须先于任何迁移提交，活动查询与准入表要先于判定方迁移，结构守护只能在全部协议层判定下沉后启用；若不先写出分组与把关点，早期的种类切分错误（例如交易或专家商店的两种口径合成一种）会传到四十余个判定点，到最终评审才发现时返工面覆盖全部迁移。Lite 没有 Plan，承载不了这条有序依赖链，故选 Standard 的显式 Plan。判定点分散在十余个领域、跨越多次上下文压缩，加 long-running 的任务单元与目标检查以防丢失「零行为变更、保留不对称」的总目标。Governed 的独立挑战与工件审批针对安全、凭据、财务或不可逆外部变更等高后果路径；本子 Spec 只读组合、不触及持久化数据，由表征测试、独立结果评审与新鲜验证把关即可，故不升级。

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `planned-delivery` with `sdd-standard`; long-running: `yes`（`attention_review: on-drift`）
- Spec baseline: `846304195d65ae5a7ee6d41c8085fd3987c0264b`
- Gates: `spec: none`, `plan: none`, `implementation: auto`, `review: auto`, `verification: auto`（用户已授权到合并；重大偏差回到用户）
- Bound methods: `spec: writing-specs`; `plan: writing-plans`; `implementation: executing-tasks, reviewing-work, test-driven-development`（表征测试先行，迁移步以表征测试把关）; `review: reviewing-work`（代码准则，新起独立评审者）; `verification: verification-before-completion`
- Artifact path overrides: none（`spec.md`、`plan.md`、`tasks/`、`reviews/change-review.md`、`verification/completion-evidence.md`、`spec-result.md`，均在本 attempt 目录）
- Parent controller: `../../multi-spec-map.md`
