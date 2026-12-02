---
kind: rks-task-contract
revision: 1
state: ready
parent: ../../TaskContract.md
contributes_to: [SC-6, SC-9]
depends_on: []
---

# TaskContract: 活动存储成为在线会话活动的唯一回答者（子 Spec spec-006）

## Context

### Source Request

根契约（`../../TaskContract.md`，revision 2，独立评审 approved）引用的用户原话（2026-12-02）：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」

Multi Spec 根控制器（`../../multi-spec-map.md`）给本子 Spec 的有界结果：`refactoring-plan.md` 阶段 5b（5b.1～5b.3）。活动存储成为「在线会话在做什么」的唯一回答者，按会话代次作键，作为玩法状态写入口登记；有当前事务时暂存、提交后生效，无事务入口在执行器内同步写入；各占用 owner 在自己的事务内写入／清除；只为回答「是否占用」而存在的平行索引逐项论证后删除；释放方式随写方统一到占用 owner 的释放点，会话离开时由已建成的离开编排使条目失效；活动查询改为只读活动存储，删除组合查询中的委托。准入表与 11 处不对称的可观察结果不变。贡献根 SC-6 的写方部分（完成后根 SC-6 整体满足）与根 SC-9。

### Current Situation

- spec-005（seal `eb441365b`）建成 `Activities` 领域：16 种活动（`CharacterActivity`），由 11 个只读读取器从现有占用 owner 读出（`Server/src/Dfo.Server.Application/Activities/CharacterActivityReaders.cs`）；`CharacterActivityReading` 把按会话的查询限定为账号当前选中会话；准入表 `ActivityAdmissionTable` 31 行；另有按角色入口 `ConflictOfCharacter`（只接受按角色键的读取器、不做会话限定）与只组合部分读取器的窄入口（原因：完整读取器集合会与部分 owner 形成依赖环，或使模块组合无法解析）。`ICharacterActivityQuery` 无生产调用方；判定方经 `ICharacterActivityAdmission`、窄入口或 `IPartyAdmissionDomainService` 询问。
- 活动的事实仍分散在各 owner（盘点 O1～O17，`../../inventory-dungeon-admission-outbox.md` §2.1，行号以 e147abefe 为准）：副本占位、两座塔成员、普通 run、决斗席、交易、街决斗邀请与对局、摆摊、专家商店、攻坚招募。它们的键（角色或会话代次）、可见时点各不相同：有的在事务内暂存且同一事务可读到（占位、两塔、决斗房、专家商店），有的提交后才发布（普通 run 在入场提交时发布），有的不随事务直接改（普通副本占位的 `ReleaseCommitted`、摆摊开店、交易邀请在只读单元结束后创建）。
- 部分读取器的口径带派生语义：已失效但未被扫描关闭的交易仍算占用；摆摊只在开店会话在世时可见；攻坚留席不算招募；专家商店分按会话与按角色两种口径（不对称第 3 条，表征用例 `P20_an_expert_store_held_under_another_session_of_the_character_still_refuses_crafting` 以一个非当前选中的会话代次持店锁定按角色口径）。
- 不对称第 10 条（释放方式混用：交易、街决斗邀请、光环邀请每秒扫描，攻坚审批惰性清）是写方事项，spec-005 未动。spec-001 已把交易、街决斗、光环、摆摊的离开纳入会话离开编排 `SessionDepartureCoordinator`，其固定尾步结束运行态、释放选中、清容器；spec-002 建成副本离开单一触发点。
- 玩法状态的写入口名单唯一出处是 `GameplayWriteEntryTableTests.Types` 与 `GameplayStateCensusTests.Exemptions`（`Document/GameplayExecution.md`）；这两项与 `ItemLifetimeSourceTests` 在主干上已有失败，以 Spec baseline 上的失败身份为对照。

## Goal

一个按会话代次作键的活动存储回答「这个在线会话现在在做什么」，是活动查询、准入表（含按会话、按角色两种入口）的唯一数据来源；每种活动只由它的占用 owner 在该占用状态变化的同一时点写入或清除，有事务时随事务提交生效、回滚不生效，无事务时在执行器内同步生效；会话离开后该代次的条目不再回答任何查询。各判定方得到的准入结果与 Spec baseline 一致，11 处不对称的可观察结果不变；组合查询对各 owner 的委托删除，只为回答「是否占用」而存在的平行索引在逐项论证后删除。

## Scope

### In

- 方案 5b.1：活动存储（按会话代次作键；作为玩法状态写入口登记；有事务时暂存提交生效，无事务入口同步写入）。
- 方案 5b.2：16 种活动逐种由其占用 owner 在自己的事务内（无事务入口在执行器内同步）写入与清除；不对称第 10 条的释放方式随写方统一到占用 owner 的释放点；会话离开时由已建成的离开编排使该会话代次的条目失效；平行索引逐项论证，只为回答「是否占用」而存在的删除，承载领域逻辑的保留为领域内部状态。
- 方案 5b.3：活动查询、准入（按会话、按角色、窄入口）改为只读活动存储；删除组合查询中对各 owner 的委托；结构守护。
- 因上述改动而失效的现行文档语句按需最小修正（完整文档同步属阶段 7）。

### Out

- 新增或合并活动种类、改动准入表的冲突集合与行序；11 处不对称的业务裁定（保持现状，由根控制器汇总给用户）。
- 非活动前提（城镇站位、真实队伍、同频道、在线身份、决斗大厅 ready）的回答者；盘点中未成为活动种类的占用（O6、O13～O17）。
- 业务到期扫描与保护持久化资产的机制（摆摊托管退还、决斗补结算、街决斗与邀请的期限、光环邀请的失效扫描）的存废；它们的业务职责保持。
- 幽灵发现与清理（阶段 6）；架构文档与基线完整同步（阶段 7）。
- 推送、PR、Codex 审核闭环与合并；版本号；根地图。

## Root Intent Coverage

| Intent ID | Source anchor and material intent | Disposition | Contract location or distinct active owner / authority | Rationale and evidence |
|---|---|---|---|---|
| RI-1 | 根 RI-3（D11）与根 SC-6 写方部分：活动查询只读活动存储；各占用由 owner 在自己的事务内（无事务入口在执行器内同步）写入；活动按会话代次作键，会话结束或代次变化后旧活动失效；组合委托删除 | in_scope | Goal；Scope In 1～3；SC-1～SC-6 | 根控制器把方案 5b 指派给本子 Spec；spec-005 只交付只读部分 |
| RI-2 | 根 SC-6 只读部分与 spec-005 的结果：准入表征测试口径不变，11 处不对称保留可观察结果 | in_scope | Constraints「行为保持」；SC-1 | 迁移数据来源不得改变准入结果 |
| RI-3 | 方案 5b.2：平行索引逐项论证后删除，承载领域逻辑的保留为领域内部状态 | in_scope | Scope In 2；SC-5 | 根控制器明示 |
| RI-4 | 不对称第 10 条（释放方式混用）随写方统一到 owner 的释放点 | in_scope | Scope In 2；SC-2 | 根控制器明示；可观察结果不变，扫描的业务职责保留 |
| RI-5 | 根 SC-9：有意行为变更仅限所列各项 | in_scope | Constraints「行为保持」；SC-8 | 本子 Spec 不引入新的有意行为变更；只在离开步骤失败等边角出现的差异须逐项列出 |
| RI-6 | 根 Constraints：结构迁移与行为变更分开；迁移完成后删除旧路径 | in_scope | Constraints；SC-4、SC-5 | 根契约约束 |
| RI-7 | 根 RI-5（幽灵发现）：只被引用不收消息的占用由 D11 的代次校验兜底；幽灵清理复用离开编排 | preserved_upstream | 父契约 SC-8，由根控制器在后续阶段 6 子 Spec 承接 | 本子 Spec 只保证离开编排使条目失效（SC-3），幽灵发现不在本子 Spec |
| RI-8 | 根 SC-10：架构文档与基线同步 | preserved_upstream | 父契约 SC-10，由根控制器在阶段 7 子 Spec 承接 | 根控制器指示文档在阶段 7 统一更新 |
| RI-9 | 根 SC-11、SC-12：一个 PR 合入；向用户报告注意事项 | preserved_upstream | 父契约 SC-11、SC-12，由根控制器在全部子 Spec 封存后执行与汇总 | 子 Spec 不推送、不提 PR；本子 Spec 在 spec-result 中列出供汇总的事项（SC-8） |
| RI-10 | 根 RI-8：11 处不对称的业务裁定由用户决定 | authorized_change | Scope Out 1 | 根契约 Scope Out 1；本子 Spec 只保留其可观察结果 |

## Constraints

- **行为保持**：各判定方的准入结果（哪些情形被拒绝、拒绝码或失败原因、回包与日志外的副作用）与 Spec baseline 一致。每种活动在活动存储中变为可见与不可见的时点，与 Spec baseline 上对应 owner 的查询变为可见与不可见的时点一致：owner 在事务内暂存且同一事务可读到的，存储条目也在同一事务内可读到；owner 提交后才发布的，存储条目也在提交后才可读到；owner 直接改的，存储条目同步生效。读取器现有的派生口径（已失效未关闭的交易仍算占用、摆摊只在开店会话在世时可见、攻坚留席不算招募、专家商店按会话与按角色两种口径）保持。
- **代次与按角色口径**：条目按会话代次存放；按会话询问时只回答账号当前选中会话的条目（spec-005 的限定保持）。按角色键的种类（副本占位、两塔座位、普通 run、决斗席、摆摊、按角色的专家商店）按 Spec baseline 现状从该角色尚未失效的条目中回答，因此表征用例中「同一角色另一代次持有」的情形结果不变。会话离开后该代次条目全部失效；只在离开步骤失败、owner 仍持有占用时可见的差异属于根 SC-6「会话结束后旧活动失效」的直接结果，须在 spec-result 中逐项列出，不得扩大到其他情形。
- **唯一写方**：每种活动只有一个写入方（它的占用 owner），活动存储不被判定方、协议层、离开编排以外的调用方写入；离开编排只做整代次失效，不写入单种活动。
- **事务归属**：owner 的存储写入使用它所在的当前事务或执行器内同步路径，不新开事务；生命周期参与者不得开启或参与事务管理的既有约束（D10）保持。
- **测试改动边界**：spec-005 的准入表征测试（`*AdmissionCharacterization*` 测试用例文件）不改测试体；它们的共享夹具（如 `TownAdmissionCharacterizationWorld.cs`、`ProtocolAdmissionCharacterizationServer.cs`）只允许构造与注册调整。其他既有测试中以替身脚本化 owner 来制造占用、或直接测试将被删除的读取器的，改为经真实 owner 或活动存储制造等价占用、断言等价内容，逐条记录。
- **分层与仓库操作**：遵守现有分层与项目引用规则（`Tool/ProjectReferences/check.py`）；生产代码注释不写 spec 或任务编号；只在任务分支上提交，不切换分支、推送、建 PR、rebase／amend／reset；不改版本号；不修改根地图。
- 不触及持久化数据；如必须触及，停止并报告。

## Success Conditions

| ID | Observable condition | Required evidence |
|---|---|---|
| SC-1 | spec-005 的准入表征测试在完成提交上通过，Spec baseline 到完成提交之间测试体零改动；对夹具的改动只限构造与注册。完整的准入相关既有测试（含 `CharacterActivityReadingTests` 以外的 Activities 用例与各判定方原有准入测试）通过；改动的既有测试逐条记录类别与理由 | 完成提交上的测试运行结果；`git diff <baseline> HEAD` 限定于表征测试用例文件为空，夹具差异与 spec-result 记录一致 |
| SC-2 | 每种活动（16 种）有唯一写入点与唯一释放点，均在其占用 owner 内部、位于该 owner 状态变化的同一时点；表格逐种列出：种类、追溯的 O 编号、owner、写入点、释放点、可见时点（事务内暂存可读／提交后／同步）、原释放方式（离开、扫描关闭、惰性失效、业务结束）如何落到释放点。不对称第 10 条涉及的种类（交易、街决斗邀请）在扫描关闭、主动关闭与离开时都经同一释放点清除条目，扫描的业务到期职责保留。盘点中未成为活动种类的 O 编号逐个写明不进存储的理由 | spec-result 中的写入点／释放点表；结构守护按种类钉住存储写入调用所在类型（任何其他类型写入存储即失败，含违规反例） |
| SC-3 | （a）在当前事务内写入的条目，事务回滚后不生效；提交后生效；按 Constraints 要求「同一事务可读到」的种类，同一事务内后续读取可见。（b）无事务的入口（至少交易邀请）写入的条目同步生效，与 owner 占用同一时刻可见。（c）会话经离开编排离开后（断线、回选、选角顶替三条入口，以及幽灵清理将来复用的离开编排 API 本身），该会话代次的条目不再回答按会话与按角色的查询，同角色新会话不受旧条目影响；离开步骤失败时尾步仍使条目失效 | 各情形的自动测试：回滚不生效、提交生效、同步生效、三条离开入口与直接调用离开编排后旧代次不回答、离开步骤失败注入后旧代次不回答 |
| SC-4 | 活动查询 `ICharacterActivityQuery`、准入 `ICharacterActivityAdmission`、按角色入口与 `IPartyAdmissionDomainService` 只读活动存储（与会话限定所需的选中会话查询），不再依赖任何占用 owner；组合查询中对 owner 的委托（读取器及只为它们存在的窄入口参数）已删除；判定方仍只问准入表，拒绝码映射不变。活动存储作为玩法状态写入口登记（写成员登记为 W、读成员为 R），普查不新增违规 | 结构守护：`Activities` 生产类型的构造依赖与引用只含活动存储与会话查询（含违规反例与防空扫）；`git grep` 证明已删除类型无引用；`GameplayWriteEntryTableTests`、`GameplayStateCensusTests` 对存储类型的登记 |
| SC-5 | 平行索引逐项论证：至少覆盖每个活动种类所在 owner 中被活动读取器使用过的索引或查询成员（如副本占位表、两塔成员表、决斗席表、专家商店按角色表、攻坚成员表），每项写明「仅回答是否占用 → 删除」或「承载领域逻辑（列出使用它的领域流程）→ 保留为领域内部状态」；判为删除的已删除，只为占用查询存在而失去调用方的公开查询成员同样删除或说明保留理由 | spec-result 中的逐项论证表；删除项的 `git grep` 无引用 |
| SC-6 | 在活动查询改为只读存储之前，存储的回答与原组合查询的回答在表征与既有准入测试覆盖的情形中一致（对照证据），之后才删除委托 | 对照方式与结果记录在 spec-result（例如迁移期以双读比较运行全部相关测试）；对照所在提交早于删除委托的提交 |
| SC-7 | 完成提交上：（a）Release 构建 0 警告 0 错误；（b）`Category=Unit`（含结构守护）全部通过；（c）`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 的失败身份是 Spec baseline 上记录集合的子集；（d）带 PVF 的测试（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）不出现 baseline 同组以外的失败（已知时序不稳定：`PvpDuelWireTests.A_whole_battle…`、`PvpDuelWireTests.Ordinary_duel_relay_pairs…`、`EquipmentUpgradeWireTests`、`BossTowerFrameIntegrationTests.Raw_move_loading_kill…`，以单独复跑区分）；（e）`Tool/ProjectReferences/check.py` 通过 | Spec baseline 与完成提交上的构建、测试与检查输出及失败身份对照 |
| SC-8 | spec-result 列出：有意行为变更（预期为无）；只在离开步骤失败等边角可见的差异（如旧代次条目失效后同角色新会话不再被 owner 残留占用拒绝）；可见时点或读取顺序的时序差异；11 处不对称的可观察结果保持的证据；需实机确认事项；交给阶段 6／7 的事项 | spec-result 对应小节 |

## Authorization

| Capability | Evidence | Authorized scope |
|---|---|---|
| task | 根契约授权原文：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」 | 根契约 Scope In 的全部实现、验证、文档更新、推送、创建 PR、Codex 审核闭环、合并与清理；本子合同的创建与执行在该范围内。重大偏差（目标或范围改变、持久化数据风险）需回到用户 |

## Assumptions

- 各 owner 的占用状态变化都汇聚在少数内部应用点（提交应用、直接改动处），使「唯一写入点与释放点」可以落在 owner 内部而不必在各调用方追加写入；若某 owner 不成立，须在 Spec 中逐处说明落点。
- 删除读取器后，spec-005 为避开依赖环或模块组合问题而设的窄入口失去存在理由（存储不依赖 owner）；若仍有判定方无法注入完整准入，须写明原因。
- macOS 上存在与环境或 PVF 版本相关的既有测试失败；以 Spec baseline 上同组失败身份作对照判定无回归。

## External References

- [refactoring-plan.md](../../refactoring-plan.md) — 总原则与阶段 5（本子 Spec 只做 5b）
- [inventory-dungeon-admission-outbox.md](../../inventory-dungeon-admission-outbox.md) — §2.1 占用 owner O1～O17 的写入点、释放点、扫描与惰性失效；§2.4 不对称第 10 条
- [spec-005 spec-result.md](../spec-005-activity-query-and-admission/spec-result.md) — 16 种活动、读取器、准入表、窄入口与按角色入口、11 处不对称及锁定用例
- [spec-001 spec-result.md](../spec-001-session-departure-lifecycle/spec-result.md) — 会话离开编排与固定尾步
- [TaskContract.md](../../TaskContract.md) — 父契约（revision 2）
