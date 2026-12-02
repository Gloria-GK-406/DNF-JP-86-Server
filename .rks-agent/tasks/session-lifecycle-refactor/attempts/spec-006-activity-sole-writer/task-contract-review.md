---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-006-activity-sole-writer/TaskContract.md
contract_revision: 1
reviewer: Claude Opus 5.5（claude-opus-5-5），由根控制器新起的独立子代理；未参与本子合同、父契约的建模、意图对齐与路由选择
selection_basis: 用户、项目（AGENTS.md）与宿主策略都没有要求最强评审者。本子 Spec 改变 16 种活动的数据来源，要求准入结果零变化；在自主合并授权下，合并前没有人工审核。因此选用一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：活动存储成为在线会话活动的唯一回答者（子 Spec spec-006，revision 1）

本结论只适用于 revision 1。之后对 Goal、Scope、Root Intent Coverage、Constraints、Success Conditions、Authorization 或假设做实质修订，须重新评审。

## 权威来源

- 父契约 `../../TaskContract.md` revision 2（已 approved）：RI-3（D11）、RI-5、RI-8，SC-6、SC-8～SC-12，Constraints（D9、D10、结构迁移与行为变更分开）。
- 根控制器给本子 Spec 的有界结果（控制器转述的原文），以及 `../../multi-spec-map.md` 中 SC-6 的状态（in_progress，剩余「5b 唯一写方」）、SC-8 与 SC-10 的状态（not_started，分别对应阶段 6 与阶段 7）。
- `../../refactoring-plan.md`：总原则、阶段 5（5b.1～5b.3）、阶段 6 的末句（「只被引用不收消息的占用由阶段 5 的代次校验兜底」）。
- `../../inventory-dungeon-admission-outbox.md` §2.1（O1～O17 的键、写入点、释放点、扫描与惰性失效）与 §2.4 第 10 条。
- `../spec-005-activity-query-and-admission/spec-result.md`：16 种活动、11 个读取器、31 行准入表、窄入口与按角色入口、11 处不对称及其锁定用例。
- 只读核对的代码（任务分支 HEAD 91608eb04）：
  - `Abstractions/Activities/CharacterActivity.cs`：16 个标志位。
  - `Application/Activities/CharacterActivityReaders.cs`：交易读取器按 `Find(session)` 判定，未关闭的交易都算占用；摆摊读取器按角色读取，`Find` 内部判 `IsInWorld`；攻坚读取器使用 `IsRecruitingMember`。
  - `Application/World/DungeonParticipationDomainService.cs:27-37` 与 `DungeonRunStore.cs:96`：`Release` 要求有事务，`ReleaseCommitted` 在事务外直接改动。
  - `Application/PrivateStore/PrivateStoreDomainService.cs:78-99` 与 `Protocol/Game/PrivateStore/GamePrivateStoreCommand.cs:66-116`：开店不在工作单元内，直接改动。
  - `Application/Raids/AntonRaidDomainService.Rejoin.cs`：断线时转为留席，`Rejoin` 时换成新会话。
  - spec-005 的表征测试文件：全部经真实 owner 制造占用，没有替身；`P20_an_expert_store_held_under_another_session…` 以一个尚未离开、但非当前选中的代次持店。
- 格式参照：`../spec-005-activity-query-and-admission/task-contract-review.md`。

## 意图处置核对

| 意图 | 合同处置 | 核对结论 |
|---|---|---|
| 根 RI-3／SC-6 写方部分：只读存储、owner 在自己的事务内写入（无事务时在执行器内同步）、按会话代次作键、旧代次失效、删除组合委托 | RI-1 in_scope（Goal；Scope In 1～3；SC-1～SC-6） | 成立。根控制器有界结果中列出的六项可检查要求都有对应：表征测试不改测试体（SC-1）、逐种写入点与释放点并追溯到 O 编号（SC-2）、回滚不生效与同步生效（SC-3 a、b）、离开后旧代次不回答，并覆盖幽灵清理将来复用的离开 API（SC-3 c）、删除委托并加结构守护（SC-4）、平行索引逐项论证（SC-5） |
| 根 SC-6 只读部分与 spec-005 的结果：准入结果与 11 处不对称的可观察结果不变 | RI-2 in_scope（Constraints「行为保持」；SC-1） | 成立。合同把读取器的四种派生口径（未关闭的交易、摆摊在世、攻坚留席、专家商店两种键）写成须保持的约束。核对代码后确认这四条是迁移时最容易丢失的行为 |
| 方案 5b.2：平行索引逐项论证后删除 | RI-3 in_scope（SC-5） | 成立；判定为保留的条件是承载领域逻辑，与方案原文一致 |
| 不对称第 10 条：释放方式随写方统一 | RI-4 in_scope（SC-2） | 成立。扫描的业务到期职责保留（Scope Out 3），与根 SC-2 一致。光环邀请（O14）与攻坚审批不属于活动种类，合同通过 SC-2「未成为活动种类的 O 编号逐个写明理由」承接，见提醒 2 |
| 根 SC-9：有意行为变更仅限所列各项 | RI-5 in_scope（SC-8） | 成立。离开步骤失败时的差异被归为根 SC-6「旧活动失效」的直接后果，范围限定在这一种情形，并须在 SC-8 中逐项列出。见提醒 3 |
| 根 Constraints：结构迁移与行为变更分开，迁移后删除旧路径 | RI-6 in_scope（SC-4～SC-6） | 成立。SC-6 要求先做对照、再删委托，这正是这条约束在本子 Spec 中的落点 |
| 根 RI-5／SC-8（幽灵发现） | RI-7 preserved_upstream → 父契约 SC-8，阶段 6 | 有效：父契约仍在执行，地图中 SC-8 为 not_started。本子 Spec 自己的结果（离开 API 使条目失效）仍在 SC-3(c) 中，没有被推给上游 |
| 根 SC-10（文档与基线） | RI-8 preserved_upstream → 阶段 7 | 有效。Scope In 只保留失效语句的最小修正 |
| 根 SC-11、SC-12 | RI-9 preserved_upstream → 根控制器 | 有效。本子 Spec 通过 SC-8 提供待汇总的事项 |
| 根 RI-8：11 处不对称由用户裁定 | RI-10 authorized_change（Scope Out 1） | 有效：根契约 RI-8 与 Scope Out 1 已授权保持现状 |

没有遗漏或重复的实质意图，也没有 `unresolved` 行。D10（生命周期参与者不碰事务）由 Constraints「事务归属」承接，D9 的保护持久化资产机制由 Scope Out 3 承接。

## Scope Out 越界核对

- 新增或合并活动种类、改动准入表的冲突集合与行序：本子 Spec 只换数据来源，与有界结果一致。
- 非活动前提与 O6、O13～O17：这些不是活动种类，spec-005 已把它们排除在准入表之外。SC-2 要求逐个写明不进存储的理由，属于有支撑的排除，不是静默排除。
- 业务到期扫描与保护持久化资产机制的存废：根 SC-2 与 D9 要求保留，本子 Spec 只统一这些机制释放活动条目时经过的释放点，没有越界。
- 幽灵发现（阶段 6）、文档与基线完整同步（阶段 7）、PR／版本号／根地图：都有仍在执行的上游 owner 承接。

## 必改项

无。

## 提醒（不阻塞）

1. **「有事务暂存」与「owner 直接改的同步生效」的优先次序。** Goal 与 SC-3(a) 写的是「有事务时提交生效、回滚不生效」；Constraints「行为保持」写的是「owner 直接改的，存储条目同步生效」。如果某个 owner 在当前事务存在时做了不随事务的直接改动，这两条会给出不同答案。核对代码后，已知的直接改动点都在事务之外：`ReleaseCommitted`（接口注释注明在事务外使用）、摆摊开店（不在工作单元内）、交易邀请（只读单元结束后）。所以目前不构成矛盾。建议在 Spec 中写明：以 owner 的状态在 baseline 上是否随事务回滚为准，回滚即不生效；直接改动、不回滚的就同步生效。
2. **不对称第 10 条中不属于活动种类的部分。** 有界结果说第 10 条整体「随写方统一」。其中光环邀请（O14）与攻坚审批（O12 中的审批表，不是招募成员）不进活动存储，因此没有活动条目要释放。建议 spec-result 写明：第 10 条中只有交易与街决斗邀请受本子 Spec 影响，另外两项原样保留，交给根 SC-12。
3. **离开步骤失败时的差异要进入根 SC-9 清单。** 这类差异由根 SC-6 授权，但根 SC-9 写的是「有意行为变更仅限」所列各项。SC-8 已要求列出这类差异；根控制器汇总时应把它们并入 PR 描述中的行为差异，避免它们只留在子 Spec 的结果里。
4. **两处守护的措辞别按最严格的字面执行。**
   - SC-2 的「任何其他类型写入存储即失败」：离开编排做整代次失效，这本身也是一次存储写入。守护应只钉住按种类的写入，并具名许可离开编排的失效调用；测试代码直接经存储制造占用，按「测试改动边界」也是允许的。
   - SC-4 的「构造依赖与引用只含活动存储与会话查询」：本意是不依赖任何占用 owner。摆摊「开店会话在世才可见」这类派生口径如果放在读侧，需要用到在世判定（属于选中会话查询，可以接受）；如果放在写侧，就要由 owner 在状态变化点清除条目。两种做法都满足合同，Spec 中选定一种并说明即可。

## 五维评估

| 维度 | 证据 | 依据 | 后果 |
|---|---|---|---|
| quality | observed | 合同逐项覆盖了有界结果的六项可检查要求；核对代码确认合同点名的四种派生口径、三种可见时点、按角色口径及 P20 的跨代次用例都真实存在；表征测试全部经真实 owner 制造占用，所以「不改测试体」可以作为强约束 | 验收能检查数据来源迁移后行为是否不变；剩余的歧义只在措辞层面（提醒 1、4） |
| efficiency | proxy | 一个子 Spec 承接 5b.1～5b.3，沿用 spec-005 的表征测试与基线对照方式，没有引入新流程；SC-6 先对照、后删委托，只增加一个检查点 | 合理；对照证据只需一次运行记录 |
| cost | proxy | 16 种活动要逐种改写入点并加守护，还要逐项论证平行索引、运行全量测试（含 PVF）；SC-7 沿用前序子 Spec 的门槛 | 成本高，但与「唯一写方」的范围相称，没有不必要的约束 |
| cognitive burden | proxy | 执行者最容易卡住的是三件事：可见时点与事务路径的对应关系、按角色口径与代次失效的关系、离开编排算不算写方。合同在 Constraints 中给出了判断规则，只有提醒 1 的优先次序还没写明 | 按提醒 1 在 Spec 中补一句，即可消除剩余的判断负担 |
| actual human participation | missing | 用户已全权授权执行，只在重大偏差时回到用户；本评审是技术评审，不是人工审核 | 合并前没有人工把关；离开失败时的差异与 11 处不对称须完整写进 SC-8，交给根 SC-12 告知用户 |
