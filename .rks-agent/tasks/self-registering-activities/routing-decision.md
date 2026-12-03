# Routing Decision

- TaskContract: `.rks-agent/tasks/self-registering-activities/TaskContract.md`
- Contract revision: `2`

## SDD Readiness

意图、范围与验收已经两轮对齐并由用户确认，契约 revision 2 经独立审查 `approved`（`task-contract-review.md`）。结果可观察：逐字节帧对照、假活动零框架改动测试、架构扫描、前后端类型键对照、旧库拒绝与迁移比对、用户实机测试。中心方向已定（活动自声明 + 启动登记、协议侧刷新接入点、前端按类型键登记页面、重设活动配置存储），实现细节在用户授予的自由度内。剩余不确定只有 A21 入场段活动帧顺序约束，契约已以“保持改造前顺序”处理。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 用户要求先写契约再实施，并把施工交给另一模型执行，说明看重对已对齐要求的忠实落地。Direct 下最可能的失败是：跨 Application、Protocol、Persistence、DbMigrate、GM 前端与文档的长链重构中遗漏某个写死点（登录入场帧、刷新标志、前端分支、ID 常量），或在统一签到与比武时悄悄改变 GM 拒绝行为，且这些遗漏在局部测试下不显眼。Spec 固化验收、Plan 固化改动顺序与“先录基线帧再改造”的依赖、逐单元审查与整体复审能在出错扩散前拦截，值得增加的时间。所有部分共同服务一个验收边界（同一框架、同一行为保持要求、同一次用户测试），不能独立验收或回滚，因此是单 Spec。
- Reroute conditions: 发现 A21 对入场帧顺序或内容的约束与“保持改造前顺序”冲突且需要用户决定；某部分（如前端或迁移工具）需要独立验收或独立回滚；帧对照证明现有行为本身不一致而无法字节保持。

## Controller Selection

- Controller: `sdd-standard`
- Profile source: `long-running`
- Rationale: Lite 没有 Plan，无法表达“先在改造前基线录制帧与 GM 行为、再分层迁移 14 个活动”的有序依赖；早期接口选错会扩散到全部活动。施工跨多个单元并由外部执行者分次完成，存在跨会话丢失总体目标的风险，因此选 long-running 的 task-units 与漂移时的回溯审查。未触及安全、凭据、资金或不可恢复数据（迁移只作用于备份副本，实际库迁移需另行确认），Governed 的独立挑战没有对应的高后果失败路径。

## Execution Configuration

- Profile: `long-running` with `sdd-standard`; long-running: `yes`
- Spec baseline: `f451ab65d9ed131c68ac5534884572aaea3a4d68`
- Gates: `implementation: auto`; `review: auto`; `verification: auto`
- Bound methods: `implementation: test-driven-development`; `verification: none`
- Artifact path overrides: `none`
