---
kind: rks-task-contract
revision: 3
state: ready
parent: ../../TaskContract.md
contributes_to: [SC-6, SC-9]
depends_on: []
---

# TaskContract: 角色活动只读查询与集中准入表（子 Spec spec-005）

## Context

### Source Request

根契约（`../../TaskContract.md`，revision 2，独立评审 approved）引用的用户原话（2026-12-02）：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」

Multi Spec 根控制器（`../../multi-spec-map.md`）给本子 Spec 的有界结果：`refactoring-plan.md` 阶段 5a（5a.1～5a.3），连同此前子 Spec 未承接的阶段 0.4（准入矩阵表征测试，spec-001 子合同已把它排除并交回根控制器）。贡献根 SC-6 的只读部分与根 SC-9。阶段 5b（活动的唯一写方、活动存储）不在本子 Spec。

根控制器对本子 Spec 的要求：活动查询只组合现有占用 owner、不存状态；按会话代次作键（D11），离线与频道不写入；准入规则集中为一张「动作 × 冲突活动 → 拒绝原因」数据表，按现状逐行填写并保留现有 11 处不对称；各判定方只问这张表，拒绝码映射留在各判定方；结构迁移，不做有意行为变更，必须改变行为才能统一之处列出并保持现状。

### Current Situation

偏离报告 D-06 与盘点 `inventory-dungeon-admission-outbox.md` 第 2 部分（基于 e147abefe）记录：

- 「角色当前在做什么」没有唯一回答者。17 种占用（O1～O17）分散在各领域，键各不相同：有的按角色（副本占位、塔成员、决斗席、专家商店按角色查询），有的按会话代次（交易、街决斗邀请与对局、专家商店按会话查询）。
- 准入判定点：Application 层 P1～P25，Protocol 层 Q1～Q17（其中 Q9、Q10、Q17 委托 Application 判定方，Q16 只查店主摊位与频道、不查占用）。各判定方各自组合要查的占用；同一占用在不同判定方的口径不同，盘点 2.4 逐条列出 11 处不对称。
- 「在副本中」有六种拼法（P1、P2、P4、P5、Q4 `PartyRunAdmission`、P25），与 `Document/DungeonRunKinds.md` 中「只问 `IDungeonParticipationDomainService.Find`」的规则不一致；P9、P19、P20、P22、Q8、Q11～Q14 已只问占位。
- 协议层直接注入占用 owner 做准入：组队（决斗席、攻坚招募、run 直查，`PartyRunAdmission` 注释称队伍服务不能依赖 run）、踢人、恢复疲劳、公会志愿、仓库整理、账号助战、堆叠物品使用。另有一批协议代码注入 `IDungeonParticipationDomainService` 或 run 查询用于按所在副本分派与投影内容（`DungeonLocator` 及其调用方、周常出勤、决斗总匹配候选投影），不是拒绝。
- 盘点之后的子 Spec 已改动相关代码：spec-001 把交易、街决斗、光环邀请、摆摊的离开纳入会话离开编排并删除了交易在位置运行态中的失效钩子；spec-004 把交易 `CanMeet` 等同频道比较改调 `ISameChannelDomainService`。P／Q 编号与行号须在 Spec baseline 上重新核对。
- 现有准入测试按功能分散，没有把多个判定方对同一占用的口径放在一起比较的测试。

## Goal

新增领域 `Activities` 提供只读活动查询：给定一个在线选中会话（含代次），回答它当前处于哪些活动。查询组合现有占用 owner 回答，不另存状态；查询的会话不是该角色当前的会话时不返回任何活动。准入规则集中在一张「动作 × 冲突活动 → 拒绝原因」数据表中，按 Spec baseline 现状逐行填写，保留现有不对称。Application 判定方 P1～P25 经活动查询与准入表回答「是否被活动占用」；Protocol 层判定 Q1～Q15 中做占用判定的部分移入对应领域服务后同样回答；「在副本中」统一由 `IDungeonParticipationDomainService` 经活动查询回答。各处自拼的占用查询删除，结构守护防止 Protocol CMD 重新直接注入占用 owner 做准入。可观察的准入结果（谁被拒绝、回什么码）与 Spec baseline 一致。

## Scope

### In

- 在 Spec baseline 上重新核对盘点 2.1～2.4：占用 owner、P1～P25、Q1～Q17 的现状与 11 处不对称，记录与盘点的差异（已消失、已改动或新发现的判定点）。
- 准入矩阵表征测试（方案 0.4）：在迁移前按现状断言各判定方「哪些活动会被拒绝、回什么码」，覆盖 11 处不对称。
- 新领域 `Activities`：活动种类（至少覆盖任一判定方现在查询的占用：副本占位、幻影塔、魔塔、普通副本 run、决斗席、交易〔已接受／未接受〕、街决斗邀请、街决斗对局、摆摊、专家商店、攻坚招募；其余种类以重新核对的盘点为准）、只读组合查询 `ICharacterActivityQuery`、集中准入表（方案 5a.1）。
- 判定方迁移（方案 5a.2）：P1～P25 改查活动查询与准入表；Q1～Q15 中做占用判定的部分（含 `PartyRunAdmission`）移入对应领域服务后查准入表；副本占位六种拼法统一。
- 收尾（方案 5a.3）：删除各处自拼的占用查询；新增结构守护，禁止 Protocol CMD 直接注入占用 owner 做准入。
- 因改名、移动或删除而失效的现行文档语句，按需最小修正。

### Out

- 方案 5b：活动存储、占用 owner 在事务内写入活动、删除平行索引、查询改为只读活动存储。
- 11 处不对称的业务裁定（保持现状，由根控制器汇总给用户）。
- 城镇站位、真实队伍、同频道、在线身份这类非活动前提的回答者：它们仍由位置、队伍、同频道与在线身份 owner 回答；本子 Spec 只在准入表需要时引用，不迁移它们。
- 只用于按所在副本分派或决定投影内容、不做拒绝的占用查询（`DungeonLocator` 及其调用方等）。
- 各判定方拒绝码与协议回包的映射（留在各判定方）。
- 架构文档与基线的完整同步（阶段 7）；幽灵发现（阶段 6）。
- 推送、PR、Codex 审核闭环与合并；版本号；根地图。

## Root Intent Coverage

| Intent ID | Source anchor and material intent | Disposition | Contract location or distinct active owner / authority | Rationale and evidence |
|---|---|---|---|---|
| RI-1 | 根 RI-3（D11）与根 SC-6 只读部分：各准入判定方经活动状态与集中准入表回答占用，口径与重构前一致；协议命令不再直接组合占用来源做准入；活动按会话代次作键 | in_scope | Goal；Scope In 1～5；SC-1～SC-7 | 根控制器把方案 5a 指派给本子 Spec |
| RI-2 | 根 SC-6 写方部分：活动查询只读活动存储，占用由 owner 在自己的事务内写入，组合委托删除 | preserved_upstream | 父契约 SC-6，由根控制器在后续 5b 子 Spec 承接 | 方案 5b；根控制器明示唯一写方不在本子 Spec |
| RI-3 | 根 Scope In「活动状态」与方案阶段 0.4：准入矩阵表征测试 | in_scope | Scope In 2；SC-1 | spec-001 子合同把 0.4 交回根控制器，根控制器在本子 Spec 承接 |
| RI-4 | 根 RI-8 与根 Scope Out 1：11 处不对称保持现状，完成后列给用户裁定 | in_scope | Scope Out 2；SC-5、SC-8 | 本子 Spec 须保留并锁定现状，并列出清单供根 SC-12 汇总 |
| RI-5 | 根 SC-9：有意行为变更仅限所列各项 | in_scope | Constraints；SC-8 | 本子 Spec 不引入新的有意行为变更；无法在不变行为下统一之处保持现状并列出 |
| RI-6 | 根 Constraints：结构迁移与行为变更分开；迁移完成后删除旧路径 | in_scope | Constraints；SC-6 | 根契约约束 |
| RI-7 | 根 SC-10：架构文档与基线同步 | preserved_upstream | 父契约 SC-10，由根控制器在阶段 7 子 Spec 承接 | 根控制器指示文档在阶段 7 统一更新 |
| RI-8 | 根 SC-11、SC-12：一个 PR 合入；向用户报告注意事项 | preserved_upstream | 父契约 SC-11、SC-12，由根控制器在全部子 Spec 封存后执行与汇总 | 子 Spec 不推送、不提 PR；本子 Spec 在 spec-result 中列出供汇总的事项（SC-8） |
| RI-9 | 根 RI-5（幽灵发现）：只被引用不收消息的占用由 D11 的代次校验兜底 | preserved_upstream | 父契约 SC-8，由后续阶段 6 子 Spec 承接 | 本子 Spec 只提供按代次作键的只读查询（SC-3），幽灵清理不在本子 Spec |

## Constraints

- **行为保持**：准入的可观察结果（哪些情形被拒绝、拒绝码或失败原因、回包与日志外的副作用）与 Spec baseline 一致。判定移入写单元带来的并发时序差异不算可观察结果变化，但须在 spec-result 中注明。
- **不对称的含义**：「保留 11 处不对称」指保留它们的可观察后果，而不是保留原来的查询代码。各判定方冲突集合的差别（第 2～8 条，含第 5 条副本占位的各种拼法：安图恩换图豁免、镜像时查 run、只查 run 等）按现状写成准入表中不同的冲突集合（必要时拆分活动种类）；第 1 条（真实队伍）属非活动前提，由判定方按现状保留；第 11 条（拒绝码）由各判定方的拒绝码映射承接；第 9 条（判定所在层）按方案 5a.2 把协议层判定移入领域服务，属于本子 Spec 的结构目标，可观察后果保持不变；第 10 条（释放方式）属写方，本子 Spec 不动。
- **保留直接调用的条件**：判定方只有在活动查询加准入表表达不了现行结果时，才保留对占用 owner 的直接调用。允许的理由类别只有：（a）依赖本事务内的暂存预留（如塔入场时的普通入场预留）；（b）依赖运行身份比较的豁免（如安图恩换图豁免所比较的 run）；（c）owner 对自身占用的互斥检查（如交易自身互斥、摆摊自身已开、决斗房已入座、攻坚已是成员）；（d）判定对象只有角色标识、现行结果依赖按角色命中而会话键查询表达不了（见 Assumptions 第 1 条，须逐处说明）。其他情形一律改为经活动查询与准入表回答。
- **只读组合**：活动查询不新增状态、不写任何 owner；占用的写入与释放时点不变（5b 的事）。
- **分层**：遵守现有分层与项目引用规则（Application 不依赖 Protocol；`Tool/ProjectReferences/check.py`）。
- **仓库操作**：只在任务分支上提交，不切换分支、推送、建 PR、rebase／amend／reset；不改版本号；不修改根地图。

## Success Conditions

| ID | Observable condition | Required evidence |
|---|---|---|
| SC-1 | 准入矩阵表征测试在迁移开始前提交，并在该提交上通过。它们按 Spec baseline 现状、经判定方对外的入口（领域服务接口或协议命令，不直接调用将被删除的内部类型）断言 P1～P25 与 Q1～Q15 中做占用判定的各判定方：哪些活动会被拒绝、回什么码或失败原因、哪些活动不被拒绝。11 处不对称的每一处至少有一个用例锁定其可观察后果（第 10 条可引用现有扫描与失效测试；无法锁定的写明理由）。这些表征测试在完成提交上同样通过，两个提交之间对它们的改动只限 SC-5 允许的类别（改指向且断言等价、补传构造参数），并逐条记录 | 表征测试所在提交早于第一个迁移提交，且在该提交与完成提交上都运行通过；这批测试文件在两个提交之间的 `git diff` 与 spec-result 中的逐条记录一致；测试名与 P／Q 编号、不对称编号的对照表在 spec-result 中 |
| SC-2 | 准入表逐行对应重新核对的盘点：每一行可追溯到一个或多个 P／Q 编号；每个做占用判定的 P／Q 判定点要么有对应行，要么在 spec-result 中写明不入表的理由（例如只委托其他判定方、只查非活动前提）。与 e147abefe 盘点的差异逐条记录 | spec-result 中的「准入表 ↔ P／Q」对照表与盘点差异清单；准入表源码 |
| SC-3 | `ICharacterActivityQuery` 以会话身份（含代次）为键回答活动种类；查询组合现有 owner，不另存状态；离线与频道不作为活动返回。用旧代次查询、而该角色已有新会话处于某活动时，不返回该活动 | 单元测试：每种活动的命中与未命中；旧代次查询不返回新会话的活动；活动查询类型没有可变的活动状态字段 |
| SC-4 | P1～P25 经活动查询与准入表回答「是否被活动占用」，不再直接调用占用 owner 判断占用；Q1～Q15 中做占用判定的部分（含 `PartyRunAdmission`）已移入对应 Application 领域服务并经准入表回答，Protocol 侧只做拒绝码到回包的映射；「在副本中」的六种拼法统一由 `IDungeonParticipationDomainService` 经活动查询回答。各拼法之间的差别按 Constraints「不对称的含义」写成准入表中不同的冲突集合。仍保留的直接调用只属于 Constraints「保留直接调用的条件」所列的（a）～（d）类 | 完成提交上对占用 owner 判定方法（如 `IsInTower`、`HasOpenStore`、`IsSeated`、`IsRecruitingMember`、`Find` 用于拒绝的调用）的检索结果，与 spec-result 中「迁移／保留」清单一致，清单中每个保留项注明所属类别；`PartyRunAdmission` 已删除 |
| SC-5 | 现有准入相关测试不改测试体即通过。断言旧内部结构的测试（例如断言某判定方调用某 owner）改为指向新结构、断言等价内容，每条逐一记录；只因构造依赖变化而补传参数的调整也逐条记录 | 测试运行结果；Spec baseline 到完成提交之间这些测试文件的 `git diff`，与 spec-result 中的逐条记录一致 |
| SC-6 | 结构守护拒绝 Protocol CMD 为做准入而直接注入占用 owner；许可按所在副本分派与投影内容的用法（具名许可项，写明理由）。各处被替代的自拼查询已删除 | 结构测试，含一个被拒绝的违规反例与通过的许可用例；扫描能找到被检文件（防空扫断言）；在 `Category=Unit` 中通过 |
| SC-7 | 完成提交上：（a）Release 构建 0 警告 0 错误；（b）`Category=Unit`（含结构守护）全部通过；（c）`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` 的失败身份是 Spec baseline 上记录集合的子集；（d）带 PVF 的测试（`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`）不出现 baseline 同组以外的失败（`PvpDuelWireTests.A_whole_battle…` 为已知时序不稳定）；（e）`Tool/ProjectReferences/check.py` 通过 | Spec baseline 与完成提交上的构建、测试与检查输出及失败身份对照 |
| SC-8 | spec-result 列出：11 处不对称的现状清单（每处的判定方、口径与锁定测试）供根 SC-12 汇总给用户；有意行为变更（预期为无）；按 Constraints 保留直接调用之处及其类别；判定移入写单元带来的并发时序差异（如 `Document/PvpDuel.md` 记载的组队查决斗席窗口是否消失）；需实机确认事项 | spec-result 对应小节 |

## Authorization

| Capability | Evidence | Authorized scope |
|---|---|---|
| task | 根契约授权原文：「ok，没问题可以进行方案设计了。让astra审核一下……完成后直接起任务契约完成任务吧。记得在任务契约里加最后同步更新架构文档和设计。全部完成后自己走pr合并。后续行为除非发生重大偏差，我都全权授权你执行。事后告诉我需要注意的事项就行。」 | 根契约 Scope In 的全部实现、验证、文档更新、推送、创建 PR、Codex 审核闭环、合并与清理；本子合同的创建与执行在该范围内。重大偏差（目标或范围改变、持久化数据风险）需回到用户 |

## Assumptions

- 现有判定方用到的占用来源中，凡现在只按角色键查询的（副本占位、塔成员、决斗席、专家商店按角色查询等），判定方查询的都是当前会话；因此以「查询的会话是否为该角色当前会话」限定活动查询，不改变这些判定方的结果。部分判定方查询的是他人且手里只有角色标识（组队邀请与应答的双方、踢人候选、街决斗与决斗房的被邀请者），还存在「角色已断线但占用仍在」的情形（如攻坚留席）。重新核对时须逐一检查这类情形；若现行结果依赖按角色命中而会话键查询表达不了，该处按 Constraints 的（d）类保留直接调用，并在 spec-result 中说明。
- macOS 上存在与环境或 PVF 版本相关的既有测试失败；以 Spec baseline 上同组失败身份作对照判定无回归。

## External References

- [refactoring-plan.md](../../refactoring-plan.md) — 总原则、阶段 0.4 与阶段 5（本子 Spec 只做 5a）
- [inventory-dungeon-admission-outbox.md](../../inventory-dungeon-admission-outbox.md) — 第 2 部分：占用 owner O1～O17、判定点 P1～P25 与 Q1～Q17、判定方 × 占用矩阵、11 处不对称；第 4.2 节现有准入测试
- [deviation-report.md](../../deviation-report.md) — D-06 的证据与反证
- [TaskContract.md](../../TaskContract.md) — 父契约（revision 2）
