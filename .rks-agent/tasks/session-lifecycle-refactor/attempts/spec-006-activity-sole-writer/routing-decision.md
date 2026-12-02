# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-006-activity-sole-writer/TaskContract.md`
- Contract revision: `1`（独立评审 approved，见 `task-contract-review.md`）

## SDD Readiness

子合同的意图来自已 approved 的父契约（revision 2）与根控制器指派的有界结果：方案阶段 5b（5b.1～5b.3）。目标结构（按会话代次作键的活动存储、owner 唯一写方、离开编排整代次失效、查询只读存储）、行为保持口径（准入结果与 11 处不对称的可观察结果不变、每种活动的可见时点与 owner 一致、按角色口径保留）与验收证据都已写定。现状由 spec-005 的 16 种活动与读取器、盘点 §2.1 的 O1～O17 逐项记录，准入表征测试已存在且全部经真实 owner 制造占用，可直接作为对照。

执行方向已知：先建存储并登记写入口，再按 owner 分组接入写入并以双读对照存储与组合查询，然后把查询改为只读存储、删除读取器与窄入口，最后论证平行索引并加守护。剩余不确定性属于 Spec 与 Plan 层：各 owner 的可见时点如何在存储中复现（事务内暂存可读、提交后发布、不随事务直接改三类，以 owner 状态是否随事务回滚为准）；派生口径（失效未关闭的交易、摆摊在世可见、攻坚留席、专家商店两种口径）放在读侧还是写侧；按角色口径如何从按代次存放的条目中回答；离开编排整代次失效在尾步中的位置。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界：活动存储取代组合查询成为唯一回答者，且准入结果不变。存储、写方接入、只读切换三步互为前提——存储没有全部 owner 写入就不能切换查询，切换前必须有双读对照，删除委托与守护只有在切换后才成立；拆成多个 Spec 时，中间状态既不能单独证明口径一致，也无法单独启用守护。不走 SDD 直接改时，最容易出的错是某个 owner 的写入时点与原查询的可见时点不一致（例如普通 run 在入场事务内提前可见、回滚后残留条目），或漏掉一个释放路径（扫描关闭、离开、业务结束）使存储与 owner 分叉；这类错误只在特定事务交错下暴露，先固定写入点／释放点表、以双读对照把关、再独立评审，足以防住，付出的时间与 11 个 owner 的改动面相称。
- Reroute conditions: 出现以下任一情况时重新路由：
  - 证明某种活动的可见时点或派生口径无法在按代次存储中复现而不改变准入结果，需要改变目标或新增有意行为变更；
  - 唯一写方要求在 owner 之外的调用方追加写入且无法收敛到 owner 内部；
  - 迁移需要改变分层规则、项目引用或执行器事务机制；
  - 迁移触及持久化数据。

## Controller Selection

- Controller: `sdd-standard`
- Profile source: `planned-delivery`，加 long-running 注意力控制（`compose_profile.py planned-delivery --controller sdd-standard --long-running`）
- Rationale: 失败路径要求严格的先后顺序：存储与写入口登记先于 owner 接入，全部 owner 接入并通过双读对照后才能切换查询，删除读取器、窄入口与平行索引只能在切换之后。若不先写出分组与把关点，早期对可见时点的错误抽象会传到全部 11 个 owner，到最终评审才发现时返工面覆盖整个迁移。Lite 没有 Plan，承载不了这条有序依赖链，故选 Standard 的显式 Plan。改动跨十余个领域与多次上下文压缩，加 long-running 的任务单元与目标检查以防丢失「准入零变化、唯一写方」的总目标。Governed 的独立挑战与工件审批针对安全、凭据、财务或不可逆外部变更等高后果路径；本子 Spec 只改进程内运行态、不触及持久化数据，由表征测试、双读对照、独立结果评审与新鲜验证把关即可，故不升级。

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `planned-delivery` with `sdd-standard`; long-running: `yes`（`attention_review: on-drift`）
- Spec baseline: `e0b8019bf1ccd44783a197c3a73d94e84fc7cea4`（根控制器激活时给定；根地图第 6 行已单独提交）
- Gates: `spec: none`, `plan: none`, `implementation: auto`, `review: auto`, `verification: auto`（用户已授权到合并；重大偏差回到用户）
- Bound methods: `spec: writing-specs`; `plan: writing-plans`; `implementation: executing-tasks, reviewing-work, test-driven-development`（存储语义测试先行，迁移步以表征测试与双读对照把关）; `review: reviewing-work`（代码准则，新起独立评审者）; `verification: verification-before-completion`
- Artifact path overrides: none（`spec.md`、`plan.md`、`tasks/`、`reviews/change-review.md`、`verification/completion-evidence.md`、`spec-result.md`，均在本 attempt 目录）
- Parent controller: `../../multi-spec-map.md`
