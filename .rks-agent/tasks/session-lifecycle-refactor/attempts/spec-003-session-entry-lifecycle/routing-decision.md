# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-003-session-entry-lifecycle/TaskContract.md`
- Contract revision: `2`（独立评审见 `task-contract-review.md`）

## SDD Readiness

子合同的意图来自已 approved 的父契约（revision 2）和根控制器指派的有界结果：方案阶段 3（3.1～3.6，含外部评审修订），加上 0.2 中尚未覆盖的入场帧序。固定阶段、事务归属、D9 失败语义、补票并入，以及测试改动的三类处理规则都已写定。现状有逐步盘点：`inventory-session.md` §1 共 32 步，并列出准备服务与构造参数；spec-001、spec-002 已建成可对照的参与者、集中槽位表和结构守护。

执行方向已知：先补公开入口表征，再建编排方、阶段表与帧槽位表；然后按发布前写入、发布后写入、纯投影分组迁出；接着施行 D9；最后收缩构造依赖并删除补票豁免。

剩余不确定性都属于 Spec 与 Plan 层的选择，由表征测试把关：

- 首批帧里「入场本体帧」和「按功能组装的帧」怎样分界，才能让帧槽位表复现 A21 的约 60 帧顺序；
- Application 侧的功能写入怎样经 Protocol 投影交出本人帧，同时不让 Application 依赖 Protocol；
- 断线离开对两种半进入会话的处理是否完整；
- 准备服务各项写入的可重复性。目前清单标为「未逐项核实」。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界：选角进入经一个编排方按固定阶段执行，各功能以参与者登记，失败按 D9 处理。表征、编排方、三组迁移、D9 与依赖收缩服务于同一个选角命令，也共用同一组入场帧序表征。
  - 依赖关系：D9 要等补偿流程所在的命令过程拆完才能删除；构造依赖收缩要等全部步骤迁出。拆成多个 Spec 后，中间状态既无法单独验收，也无法单独回滚。
  - 不走 SDD 直接改的风险：约 60 帧的首批顺序、尾帧开关、发布前后依赖，以及几十个耦合旧结构的测试，会在迁移时一并被改动，帧序回归和测试断言漂移难以分辨。
  - 走一个 Spec 加 Plan 分组迁移，每组都由同一组公开入口表征把关。这样做的时间成本值得。
- Reroute conditions: 出现以下任一情况时重新路由：
  - 证明保持 A21 帧序必须改变成功路径的可观察行为；
  - 断线离开无法在不改变其对完整会话既有语义的前提下覆盖半进入会话；
  - 拆分准备服务需要改变持久化数据结构，或带来持久化数据风险；
  - 帧槽位表无法表达现有首批帧的条件与顺序，需要改变方案目标结构。

## Controller Selection

- Controller: `sdd-standard`
- Profile source: `single-spec-workflow` 共享 Profile `planned-delivery`，加 long-running 注意力控制（`compose_profile.py planned-delivery --controller sdd-standard --long-running`）
- Rationale: 记录的失败路径要求一条有序依赖链：先写公开入口表征并核实半进入会话的断线善后，再建编排方与槽位表，然后分组迁移，接着施行 D9，最后收缩依赖。还要求先定下首批帧分界与 Application 交帧方式。这两个选择若到最终评审才发现选错，会波及全部入场步骤与约 24 个测试文件。Lite 没有 Plan，承载不了这条链，所以选 Standard。迁移面跨越多次上下文，所以加 long-running 的任务单元与目标检查。D9 改变的是失败路径；持久化方面只把发布前多个写单元合为一笔事务，失败时整体回滚，不涉及数据丢失、安全或不可逆外部变更。由失败注入测试与独立结果评审把关即可，不升级到 Governed。

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `planned-delivery` with `sdd-standard`; long-running: `yes`（`attention_review: on-drift`）
- Spec baseline: `38c1810e836e64919dc074843999d53e6fe4507a`
- Gates: `spec: none`, `plan: none`, `implementation: auto`, `review: auto`, `verification: auto`（用户已授权到合并；重大偏差回到用户）
- Bound methods: `spec: writing-specs`; `plan: writing-plans`; `implementation: executing-tasks, reviewing-work, test-driven-development`（表征测试先行，迁移步以表征测试把关）; `review: reviewing-work`（代码准则，新起独立评审者）; `verification: verification-before-completion`
- Artifact path overrides: none
- Parent controller: `../../multi-spec-map.md`
