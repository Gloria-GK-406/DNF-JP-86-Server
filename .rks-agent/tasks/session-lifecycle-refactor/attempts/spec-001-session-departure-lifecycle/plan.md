---
kind: rks-plan
spec:
  path: ./spec.md
mode: task-units
state: ready
---

# Implementation Plan: 选中会话离开经单一编排

## Planning Choice

执行配置带 `attention_review: on-drift`，且后续单元的细节依赖前面单元的结果（编排机制的实际接口决定参与者迁移写法；表征测试的组合方式决定后续移植面），故用 task-units。本 Plan 只定路线、共享契约与拆分，细节在各 Task 文件中渐进编写。

## Approach and Shared Decisions

路线：先表征（经入口驱动、真实离开机制），再扩展（新机制空跑），再迁移顶替时点，再迁移 18 步并切换全部入口、删除旧单体，再做四类占用的行为变更，最后收缩与守护。每个单元以同一组表征测试把关。

### 共享契约（后续单元依赖，现在定下）

- **位置**：契约放 `Dfo.Server.Abstractions/Sessions/Lifecycle/`（命名空间 `Dfo.Server.Abstractions.Sessions.Lifecycle`）；编排方放 `Dfo.Server.Application/Sessions/Lifecycle/`；命令层能力放 `Dfo.Server.Application/Commands/`；通知交付与通知段顺序表放 `Dfo.Server.Protocol/Game/SessionDeparture/`；参与者放各自领域目录；通知投影放各自协议切片并在切片注册处登记。
- **参与者**：`ISessionDepartureParticipant { SessionDepartureSlot Slot; ValueTask<ISessionDepartureAction?> CaptureAsync(SessionDepartureCapture capture, CancellationToken) }`。采样只读；返回 null 表示无事可做。`SessionDepartureCapture` 提供 `Session`、`NotifiesOwner` 与 `Affects(SelectedSessionIdentity)`（登记离开会结算的其他精确会话，作为效果足迹的所有者，取代旧 `AffectedSessions`）。
- **离开动作**：`ISessionDepartureAction { ValueTask DepartAsync(ISessionDepartureContext, CancellationToken); bool Failed(Exception error, ISessionDepartureContext context) => true; }`。`ISessionDepartureContext` 只提供 `Session`、`NotifiesOwner`、`Footprint`（`IEffectFootprintRecorder`）、`Notify(ISessionDepartureNotice)`、`Then(ISessionDepartureAction next)`；不提供事务、工作单元或发件箱。`Then` 登记同一参与者的下一步，在本步结算后、按本槽位事务策略另起一步执行（用于塔与决斗「离座先提交、结算单独提交、再交给 sink」）。本步失败时编排方先回滚、丢弃本步交出的通知与后续步，再调用 `Failed`；`Failed` 中交出的后续步与通知保留，返回 false 表示参与者已处理（例如决斗普通结算失败交截止调度器，只记日志），true 计为离开失败。
- **槽位顺序表**：`SessionDepartureSlots`（Abstractions）是唯一定义处，按现行 18 步的相对顺序列出有依赖的槽位，每个槽位带事务策略（`Durable`：每步一笔编排方开启并提交的事务；`Runtime`：无事务）。另有 `GeneralRuntime`、`GeneralDurable` 两个通用槽排在有依赖槽位之后；同槽内顺序无语义。初始槽位：位置持久化(D)、生物离场(D)、攻坚租约(R)、幻影塔(D)、Boss 塔(D)、队伍(R)、副本(D)、专家商店(R)、婚房(R)、决斗大厅(R)、决斗房(D)、对话(R)、通用(R/D)。
- **编排方**：`SessionDepartureCoordinator`（Application，internal）。流程：拒绝在已有活动事务内调用 → 全部参与者按槽位顺序采样 → 冻结足迹所有者 → 按槽位顺序逐参与者执行动作（持久槽每步独立事务；全程禁止参与者开启事务）→ 固定尾步（`runtime.EndExact`、`sessions.ReleaseExact`、角色未被他处选中时清除容器）→ 把成功步交出的通知交给唯一交付入口 → 有失败时抛 `SessionDepartureFailure`（携带已交付的通知，供测试与调用方观察）。采样阶段的失败计为该参与者失败、不阻止其他参与者。
- **事务禁止**：`DomainTransactionScope` 增加编排方持有的「参与者执行中」标记，标记期间 `Begin` 抛错；`BeginSnapshot`（只读快照）不受影响，以保持今天采样阶段的无事务读。
- **命令层能力**：`ICommandSessionDeparture`（取代 `ICommandSelectedSessionCleanup`）：`DepartAsync(CommandExecutionContext, SelectedSessionIdentity, bool notifyOwner, CancellationToken)` 与 `RecordDisconnectedDeliveryFailure`。保留现有请求门禁（能力、同一请求一次、追踪操作、足迹归属），去掉 `CommandWorkUnit` 参数（不再能加入外层事务）。
- **通知**：`ISessionDepartureNotice`（Abstractions 标记接口），具体类型由各领域定义（不含协议类型）。Protocol 中 `ISessionDepartureNoticeProjection<TNotice>` 按通知类型登记一个投影并声明所属段；`SessionDepartureNoticeSegments` 是通知段顺序的唯一定义处：本人必达、专家商店访客、同区他人、队伍、攻坚、对话、好友、最近队友、公会，其后为 `General`（新增无依赖通知）。交付入口在一个「XO-5 session cleanup」顺序组内按段迭代：首段有内容时为 Required，之后 BestEffort；同区他人段的投影把同受众的通知合成一条 `SessionCleanupAnnounced`，商店关闭排在离场之前，以保持现有帧。`ISessionDepartureNoticeDelivery` 是唯一交付接口（Application 调用，Protocol 实现）。
- **重复执行**：参与者沿用现有精确条件（`StandingOf(session)` 非空才动队伍、生物与副本；精确会话的 `Find/CloseExact/ClearReadyExact/EndAllOf`；好友、公会只在 InWorld 时通知），离开后再次离开自然为空操作。

## Work and Dependencies

| T | 产出 | 覆盖 | 依赖 | 拆分理由 |
|---|---|---|---|---|
| T-001 | 表征测试：经入口（断线观察者、回选命令、选角准备阶段）驱动、使用真实离开机制的领域效果与 9 段帧序；顶替旧会话离场先于新会话到达；离开机制的组合集中在一个测试支撑方法中，迁移时只改它 | RQ-001 | — | 先固定行为，后续每步才有可失败的检查 |
| T-002 | 离开机制（契约、槽位表、编排方、命令层能力、事务禁止、通知段表与交付入口、投影登记），空跑；结构测试（禁止注入、必须登记槽位、反例）与运行期测试（单参与者失败、开事务失败、活动事务内调用失败、失败参与者通知丢弃） | RQ-004、RQ-005、RQ-006 的机制部分 | T-001 | 新机制独立可测，不触碰现有入口 |
| T-003 | 顶替改为独立离开：选角准备拆为预检单元 → 旧会话离开（单元外）并交付通知 → 复核连接代次 → 选中单元；Select 失败后的新会话清理移到单元回滚之后 | RQ-003、RQ-009(c) | T-001 | 必须先于参与者独立提交（之后再无加入外层事务的调用方） |
| T-004 | 18 步迁为参与者与通知投影（运行态、持久、通知三类），单元测试覆盖每个参与者与投影 | RQ-005、RQ-006、RQ-007 | T-002、T-003 | 新参与者可独立测试后再切换入口，降低切换风险 |
| T-005 | 全部入口改调离开编排；删除旧单体、旧计划字段、旧交付入口与包装层；移植或删除旧测试 | RQ-002、RQ-005、RQ-010 | T-004 | 切换与删除同一提交，避免双路径并存 |
| T-006 | 四类占用纳入（行为变更）：交易参与者与跨区／离城当次失效（订阅城镇区域变化），街决斗邀请与对局、光环传送邀请、摆摊参与者与投影；扫描只留业务到期 | RQ-008、RQ-009(a)(b) | T-005 | 行为变更单独提交与验证 |
| T-007 | 收缩与守护：删除已无调用方的旁路接口、收紧 `CommandHandlerArchitectureTests` 豁免、写入口／普查／事务开启点登记、修正被删规则的现行文档陈述、引用检查 | RQ-010、RQ-011 | T-006 | 最后统一收紧，保证守护针对最终结构 |

T-004、T-005 若体量过大，可各拆为多个 Task Unit（例如按运行态／持久／通知分组），但不改变上表的依赖与提交边界。

## Verification

- 每个 Task：构建零警告（Release）与相关测试类；表征测试（T-001 产物）每个 Task 都跑。
- T-003、T-005、T-006 结束时跑完整 `Category=Unit`。
- 完成时：Release 构建零警告；`Category=Unit` 全绿；三项非 Unit 守护失败身份与 `verification/baseline.md` 对照；`python -B Tool/ProjectReferences/check.py`；`git grep` 证明 RQ-002、RQ-010；结果写入 `verification/completion-evidence.md`。

## Next Planning Boundary

下一个单元是 TASK-01（T-001）。T-002 的细节依赖 T-001 的测试支撑方法形态；T-004 的分组依赖 T-002 实际接口。
