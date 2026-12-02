# Routing Decision

- TaskContract: `.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-004-same-channel-judgement/TaskContract.md`
- Contract revision: `4`（独立评审见 `task-contract-review.md`）

## SDD Readiness

子合同的意图来自已 approved 的父契约（revision 2）和根控制器指派的有界结果：方案阶段 4（4.1～4.3）。判定口径（当前在世界中的两个会话、进入世界时解析的频道号、离城期间也能回答；频道号 0 的连接进不了世界，以测试证明这一前提）、保留范围（决斗场按端口划分、地点匹配、会话与自身连接校验）与行为变更边界（只在两个监听端口配了相同频道号时）都已写定。revision 3～4 依据执行时核对的代码事实修正了频道号 0 的前提。建模时已初步盘点出约 10 处两个会话之间的直接比较和一批保留项。

执行方向已知：先在位置 owner 加具名判定与单元测试，再逐处改调，最后删除自比较并加结构守护。剩余不确定性属于 Spec 层的选择：离城期间的频道号由位置 owner 如何保存；`PartyService` 经目录快照比较时如何改调并保留「不同频道／不同区域」两种失败；哪些既有测试依赖旧口径。根控制器已裁定：`PvpLobbyDomainService` 不迁目录、作具名许可项；GuestList 按「两个会话改调、登记地点保留」规则裁定；离城频道号保存在位置 owner 内部。

## Structural Selection

- Selected workflow: `single-spec-workflow`
- Rationale: 本子 Spec 只有一个连贯的验收边界：「两个会话是否同频道」收敛到一个回答者。具名判定、各处改调与结构守护服务于同一个判定，守护只有在全部改调完成后才能通过，拆开后中间状态无法单独验收。不走 SDD 直接改时，容易漏掉分散在七八个领域与两层中的比较点，或在启动器部署下意外改变副本中会话的频道判定；一份带盘点表的 Spec 和一次独立结果评审足以防住这两类失误，时间成本小。
- Reroute conditions: 出现以下任一情况时重新路由：
  - 证明启动器部署下某处行为无法在统一口径下保持不变；
  - 盘点发现两个会话之间的比较还承担频道以外的语义（例如实例或区域），需要改变方案目标；
  - 判定需要改变持久化数据或频道解析规则。

## Controller Selection

- Controller: `sdd-lite`
- Profile source: `focused-delivery`（`compose_profile.py focused-delivery --controller sdd-lite`）
- Rationale: 判定口径、保留规则与改调范围已在合同中写定，根控制器也已就四个执行难点给出裁定（大厅许可项、GuestList 按同一规则裁定、离城频道号由位置 owner 内部保存、旧式口径测试差异逐条列出）。剩下的只是少量实现局部选择，可在实现中直接做出。Lite 的 Spec 固定盘点与验收，独立结果评审核对遗漏的比较点与启动器部署下的行为保持，已足以防住记录的失败路径。Standard 的 Plan 不会改变结果：改动是一个判定加十处左右的局部改调，没有需要先定的耦合决策或跨会话的依赖链。

## Execution Configuration

Single Spec only. The composer must reproduce the stage order from this record.

- Profile: `focused-delivery` with `sdd-lite`; long-running: `no`
- Spec baseline: `1980f975003f74f130143bf75c1450be0d06d68d`
- Gates: `spec: none`, `implementation: auto`, `review: auto`, `verification: auto`（用户已授权到合并；重大偏差回到用户）
- Bound methods: `spec: writing-specs`; `implementation: executing-tasks, test-driven-development`（判定测试先行）; `review: reviewing-work`（代码准则，新起独立评审者）; `verification: verification-before-completion`
- Artifact path overrides: none
- Parent controller: `../../multi-spec-map.md`
