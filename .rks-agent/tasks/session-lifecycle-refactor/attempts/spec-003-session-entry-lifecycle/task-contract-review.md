---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-003-session-entry-lifecycle/TaskContract.md
contract_revision: 2
reviewer: Claude Opus 5.5（claude-opus-5-5），由根控制器新起的独立子代理；未参与本子合同或父契约的建模、意图对齐与路由选择
selection_basis: 用户、项目（AGENTS.md）与宿主策略都没有要求最强评审者。本子 Spec 重组 A21 入场主干，并带有 D9 有意行为变更；在自主合并授权下，合并前没有人工审核，因此选用一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：会话进入生命周期（子 Spec spec-003，revision 2）

本评审只适用于 revision 2，结论为 approved，取代此前对 revision 1 的 changes_required 结论。revision 1 的结论不转移到本修订。本修订之后再有实质修订，须重新评审。

## revision 2 复审结论

由同一名独立评审者复审。revision 2 只修改了 Scope In 第 1 项、Constraints（事务归编排方、可重复执行、失败语义、结构迁移与行为变更分开）、SC-1、SC-4(b) 与 SC-7。Goal、Root Intent Coverage、Scope Out、Authorization 与 Assumptions 没有改动，因此下文的意图处置核对与越界核对对 revision 2 依然成立。

- **M1，已解决。** Constraints 把既有测试分成三类：
  1. 经公开入口驱动的测试：测试体不改。
  2. 断言旧内部结构的测试：等价改指到新归属，断言须保持帧内容、相对位置、发帧条件与受众相同；只断言已删机制本身的部分可以删除，但要写明由哪个 SC-1 或 SC-5 测试接替。
  3. 因 D9 改变的失败路径断言：只限 D9 本身导致的差异。

  每一处测试改动都要在 spec-result 中逐条列出类别与理由。SC-7 改为引用这三类规则，不再要求全部既有测试保持原断言，原来的矛盾已消除。
- **M2，已解决。** SC-1 的表征证据只取经公开入口（网络层或整条选角命令）驱动的测试，迁移区间内测试体的 `git diff` 须为空，`using` 与类型名调整逐条列出。这与根控制器「测试体不改」的要求一致。Scope In 第 1 项已同步。
- **M3，已解决。** Constraints「可重复执行」与 SC-4(b) 现在覆盖全部进入参与者，也覆盖编排方固定步骤中的内存写：
  - 决斗大厅就绪集、热键档案、容器绑定、代表切换消费都按类别给出依据；
  - 纯投影参与者的依据为「只读并交帧」；
  - spec-result 要求按现状清单 §1.2 逐步列出新归属。
- **提醒 1～3，已吸收。**
  - 发布前一笔事务的范围已写清：功能写入不得拆成多笔；事务内拆出的功能写入排在快照读取之前，补货排在之后。
  - 某阶段失败后，编排方不再执行其后的参与者。
  - 无事务参与者的他人帧按参与者完成顺序登记。
- **提醒 4～5**：按修订说明留给 spec-result，仍按下文「不阻断提醒」执行。

### revision 2 的剩余不阻断提醒

- **SC-2 证据口径。** SC-2 的「测试证明发布前阶段只开一笔事务」应按 Constraints 的口径理解为「发布前各功能写入只占一笔事务」。选中新会话的步骤与进入批所需的只读读取是否单独成步，由 Spec 决定，不算违反 SC-2。Spec 写验收时请按这个口径落字，以免复审误判。
- **他人帧登记时点。** SC-2 与 Goal 只写了「他人帧在对应事务提交后登记」。无事务参与者的他人帧按完成顺序登记，这一点以 Constraints 的更具体规定为准。

---

## revision 1 评审记录（结论：changes_required，已被 revision 2 取代）

以下为 revision 1 的原评审内容。其中的 M1～M3 已在 revision 2 中解决。

## 权威来源集合

- 父契约 `../../TaskContract.md` revision 2（已 approved）：Scope In 第 3 项，Constraints，SC-4、SC-5、SC-9、SC-10、SC-12。
- 根控制器地图 `../../multi-spec-map.md`，以及根控制器给本子 Spec 的有界结果原文和验收要求：
  - 入场帧序表征前后一致，测试体不改；
  - 发布前、发布后各至少一处失败注入；
  - 守护覆盖进入参与者；
  - **每个**进入参与者重跑安全，并逐项说明依据；
  - 选角命令不再逐个注入功能依赖。
- 用户决策：`Document/ArchitectureBaseline.md:135-136` 中的 D9、D10。
- 授权证据：父契约 Authorization 引用的用户原话。
- 参考材料（非权威）：
  - `../../refactoring-plan.md` 的总原则、0.2 与 3.1～3.6；
  - `../../inventory-session.md` §1、§6.3、§6.4、§7；
  - spec-001、spec-002 的 spec-result；
  - spec-002 的 TaskContract 与评审，作为同类格式参照。
- 代码抽查（当前 HEAD `1197b84d4`）：
  - `GameSelectCharacterCommand.cs`：共 972 行；构造函数有 47 个参数（118-140）；构造期 `new` 出 4 个对象（158-161）；还有 `CompensateAsync` 与 `SelectCharacterPhaseFailure` 的使用点。
  - `CommandHandlerArchitectureTests.cs`：补票豁免在第 40 行，许可用例在第 184 行。
  - `SelectCharacterLifecycleTests.cs:106-147`：断言旧阶段的 ledger 与九个阶段类型的派发顺序。
  - 直接引用 `SelectedCharacterStateMessageFactory`、准备服务或选角处理器的测试文件，共 24 个（见必改点 M1）。
  - `Document/GameplayExecution.md:65`。

上述事实与合同 Current Situation 的描述一致。

## 实质意图处置核对

| 来源意图 | 子合同行 | 核对结论 |
|---|---|---|
| 根 RI-1（D10）与根 SC-4：固定阶段编排、参与者登记、参与者不碰事务、命令不逐个注入功能依赖、补票并入并保留去重 | RI-1 in_scope | 通过 |
| 根 RI-2（D9）与根 SC-5：失败回滚并断开，断线离开后状态一致、无残留，不再补偿 | RI-2 in_scope | 通过 |
| 方案 0.2 剩余部分：本人、他人、顶替帧序表征 | RI-3 in_scope | 方向通过；表征证据的选取见 M2 |
| 外部评审修订：准备服务拆分，工厂只留本体帧 | RI-4 in_scope | 通过 |
| 根 Constraints：参与者重复执行安全 | RI-5 in_scope | 处置正确；SC-4(b) 的验收收窄了范围，见 M3 |
| 根 Constraints 与根 SC-9：帧序、受众、必达性不变；有意变更只限 D9 | RI-6 in_scope | 处置正确；SC-7 与迁移的必然后果相冲突，见 M1 |
| 根 SC-10 的文档部分（「选角只许补票注册」规则与架构文档） | RI-7 preserved_upstream，归父 SC-10 与阶段 7 | 通过。父 SC-10 明确点名这条规则，父契约仍然有效，阶段 7 子 Spec 尚未开始；本子 Spec 只删代码守护豁免，符合根控制器的指示 |
| 根 SC-12：注意事项 | RI-8 preserved_upstream | 通过 |
| 根 RI-7（SC-11）：一个 PR | RI-9 preserved_upstream | 通过 |
| 根 RI-3～RI-5：活动状态、同频道、幽灵发现 | RI-10 preserved_upstream | 通过 |
| 根 Constraints：结构迁移与行为变更分开，迁移后删除旧路径 | RI-11 in_scope | 通过（保护持久资产的机制与进入路径无交集） |

没有 `unresolved` 行，也没有重复或遗漏的实质意图。根 RI-8（准入不对称）、RI-9（D8）、RI-12（D6）与进入路径无交集，不需要单列。

## Scope Out 越界核对

- **Out 1（两份文档的规则改写、架构文档与基线同步）**：由 RI-7 承接，转交阶段 7。Scope In 末项只允许因删除或改名而失效的语句做最小修正，二者不冲突。
- **Out 2（回选、断线的离开流程与离开编排语义）**：spec-001 已交付。Assumptions 第 1 条写明，若离开编排处理不了半进入会话，补齐属于本子 Spec 的工作，且不改离开编排对完整会话的语义。没有越界。
- **Out 3（副本离开、阶段 4～6）**：由 RI-10 与 spec-002 承接。
- **Out 4（帧内容、编码、帧序与业务规则不变）**：与 RI-6 一致。
- **Out 5（推送、PR、合并、版本号）**：由 RI-9 承接。

没有未处置的越界。

## 阻断发现（必改）

### M1　SC-7 要求「既有测试保持原断言」，但本合同自己的迁移会让大批既有测试的断言不可能保持

- **位置**：SC-7「除此之外的表征与既有测试保持原断言通过」；Constraints「结构迁移与行为变更分开」。
- **问题**：Scope In 要求删除 `CompensateAsync`、`SelectCharacterPhaseFailure`，把发布前五个写单元合为一笔事务，收缩准备服务与 `SelectedCharacterStateMessageFactory`，并收缩选角命令的构造函数。当前有大量测试直接断言或驱动这些将被删除、改写的内部结构：
  - `SelectCharacterLifecycleTests.cs:106-147` 断言旧阶段 ledger（`"prepare","position","static",…`），以及九个阶段类型的派发顺序；
  - `SelectionStageBehaviorDriver.cs`、`SelectionInitializationTestDriver.cs`、两份 `LifecycleStageTestDriver.cs` 在测试侧复刻了旧阶段，其中包括 `CompensateSelectedCharacterSessionStage`；
  - `SelectionWorkflowCurrencyTests`、`SelectionLifecycleProtocolCommandFlowTests`、`SelectCharacterTicketRefillTests`、`OnlineTicketRefillRegistrationTests` 直接引用选角处理器或补票注册；
  - `WeeklyAttendanceProtocolTests`、`EpicBookProjectionTests`、`JoustProtocolTests`、`FriendEntrySequenceTests` 等十余个 Protocol 测试，通过 `SelectedCharacterStateMessageFactory.Create` 断言按功能组装的首批帧，而 SC-3(b) 要求把这些帧移出工厂；
  - 名为「…Compensates…」的若干用例，断言的正是 D9 要删除的补偿。

  因此 SC-7 照字面无法达成。执行方只有两条路：一是违反 SC-7，二是借「机械引用调整」改写断言。这与 spec-002 revision 1 的阻断项（SC-4 与 SC-5 互斥）属于同一类。
- **建议改法**：参照 spec-002 SC-4，在 SC-7 或 Constraints 中把既有测试分成三类，各自给出规则：
  1. **不依赖旧内部结构的测试**：保持原断言。
  2. **断言旧内部结构的测试**（阶段类型序列、旧 ledger、测试侧阶段驱动、工厂产出功能帧）：可以改指新归属，即对应的参与者或帧槽位，但断言须等价：帧内容相同、相对位置相同、发帧条件相同、受众相同。只断言已删除机制本身的部分（阶段类型派发顺序、补偿阶段）可以删除，但须指明由哪个 SC-1 或 SC-5 测试接替其保护的可观察行为。
  3. **因 D9 而改变的失败路径断言**：按 Constraints 已有的规则，逐条列为 D9 差异。

  三类测试的每一处改动都在 spec-result 中逐条列出。

### M2　SC-1 没有要求表征证据「测试体不改」，也没有约束可作为证据的测试种类

- **位置**：SC-1 的 Required evidence；Scope In 第 1 项「已有测试已覆盖的部分不重复写」。
- **问题**：根控制器的验收原文是「入场帧序表征前后一致（测试体不改）」。合同允许「机械引用调整」，同时允许复用已有测试作为表征。可是 §7 所列的已有覆盖中，有相当一部分正是 M1 所述耦合旧内部结构的测试，例如 `SelectCharacterLifecycleTests` 的 ledger 断言和 `CommittedRefill_…`。这些测试在迁移中必然改写。如果它们被选作 SC-1 的证据，「前后一致」就无从证明。
- **建议改法**：在 SC-1 中写明两点：
  - 作为表征证据的测试，只经公开入口驱动，即网络层或整条命令，不引用将被删除或改写的内部类型。例如 `SelectCharacterSuccessCharacterizationTests`、`SelectionLifecycleWholeCommandTests`，或按同样方式新增的测试。
  - 这些测试文件在迁移区间内的测试体 `git diff` 为空；若不得不做引用调整，只限 `using` 与类型名，并逐条列出。

  耦合旧结构的既有测试按 M1 处理，不计入 SC-1 证据。

### M3　SC-4(b) 把「每个进入参与者重跑安全」收窄为「每个有写入的进入参与者」，且没有界定内存写

- **位置**：SC-4(b)，以及 Constraints「可重复执行」（Constraints 的措辞是「每个进入参与者」，与 SC-4 不一致）。
- **问题**：
  - 根控制器验收要求「每个进入参与者重跑安全（逐项说明依据）」，D10 也规定参与者必须可重复执行。SC-4(b) 只覆盖「有写入的」参与者，而且它举的依据都是持久写。
  - Scope In 第 5 项把决斗大厅（含就绪集，见 inventory §1.2 第 22 步的内存写）归为「纯投影参与者」。还有几处内存写没有说明归属，也没有说明是否算「有写入」：热键档案激活（第 17 步）、代表切换消费（第 0b 步）、容器绑定（第 6 步）。
  - 这些正是重登重跑时最可能出问题的地方，按现在的写法会落在重跑依据表之外。
- **建议改法**：SC-4(b) 改为覆盖全部进入参与者。纯投影参与者的依据可写「只读并交帧」；带内存写的参与者，无论归入哪个阶段，都按「覆盖写」「幂等」或「重跑得到同一结果」给出依据。依据只来自代码阅读、没有测试的条目，照原合同注明。

## 不阻断提醒

1. **发布前一笔事务内部的先后**：现行顺序是：快照读取 → 进入批（反映补货前的状态）→ 每日补货 → 补货增量。合并为一笔事务后，补货必须仍排在快照读取之后；准备服务中拆出的功能写入则排在快照读取之前。也就是说，发布前阶段内部既有快照前的写入，也有快照后的写入。Constraints 中「例如补货结果先于发布前补充帧」的例子没有点到这层依赖，建议在 Spec 中写明。另外，SC-2 要测「发布前阶段只开一笔事务」，建议同时说明以下步骤是否计入这一笔：目录选中（现 `PrepareSelectedCharacterSession` 单元），以及进入批所需的两个只读单元（关系读取、决斗记录读取），以免验收时口径不一。
2. **发布后失败时，后续参与者是否执行**：会话离开中，一个参与者失败后其余照常执行；进入不同，「断开」意味着停止。建议在 Constraints 或 SC-5 中明说：发布后某参与者失败后，其后的参与者不再执行。SC-5(a) 中「此前已提交的参与者写入保留」才有完整的对照。
3. **纯投影参与者的读取与他人帧时点**：好友观察者、公会上线、物品使用、公会地下城目前都经只读单元读库。「无事务」意味着它们改为在事务外读取，与 spec-001 离开编排的 Capture 做法一致，可以接受，但建议在 spec-result 中注明。无事务参与者交出的他人帧没有「对应事务提交后」这一时点，建议写明它们按参与者完成的顺序登记。
4. **现行文档措辞**：`Document/GameplayExecution.md:65` 写着「不能把选角、补偿或逐成员结算合成一笔事务」。这句话可能被读成禁止「发布前一笔事务」。D10 是用户决定，优先于这句话；父契约 Scope In 也把 `GameplayExecution.md` 列入阶段 7 的同步范围。建议在 spec-result 的注意事项中记下这一处，供阶段 7 改写；如果按 Scope In 末项做最小修正，也应列出。
5. **完整的步骤归属表**：SC-3 只要求列出准备服务与工厂的新归属，但 SC-6 要求命令只剩编排与机制依赖，因此 inventory §1.2 中的每一步最终都须有归属。这包括 0b 代表切换、7 与 8 两个只读单元、17 热键档案、31 志愿者等。建议在 spec-result 中给出「现行步骤 → 编排方固定步骤或某参与者」的完整对照，便于核对 SC-6 与 M3。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | 逐条对照了父契约 SC-4、SC-5、SC-9，D9／D10，方案 0.2 与 3.1～3.6，以及根控制器的验收要求；抽查了当前代码与测试。目标、阶段、失败语义与守护都有可检查的 SC。三处阻断都在验收层：SC-7 不可满足；SC-1 证据可能被迁移污染；重跑依据的范围被收窄 | 不修正的话，执行方要么违反 SC-7，要么在「机械调整」名义下改写断言；根控制器无法据此确认「帧序前后一致」与「每个参与者重跑安全」 |
| efficiency | proxy | 有界结果是一个连贯阶段；前置 spec-001、spec-002 已封存，可复用的机制与守护已经建成。三处必改都只需改 SC 与 Constraints 的文字 | 修订成本低，修订后可直接路由 |
| cost | proxy | 迁移面大：47 个构造依赖、约 30 个步骤，准备服务与工厂都要拆分，约 24 个测试文件直接耦合旧结构。合同没有在方案之外增加机制；M1 的等价改指要求会增加一些逐条列举的工作量 | 主要成本在测试改指与表征补缺，这是任务本身的必要成本 |
| cognitive burden | proxy | 合同结构清晰，与 spec-002 同构；Current Situation 准确。缺少测试分类规则与快照前后的写入先后，执行方只能自行判断 | 补上 M1 至 M3 与提醒 1 之后，执行方与复审方的口径一致 |
| actual human participation | observed（根层面）／proxy（本子合同） | 用户已作出 D9、D10 决定，并授权执行到合并。本子合同由 AI 建模，本评审也由 AI 执行，都不算人工审核；子 Spec 合并前不安排人工参与 | 本子 Spec 含 D9 有意行为变更，客户端在失败路径上可见。这些变更须经根 SC-9／SC-12 事后交用户确认，并列入实机确认事项 |

## 五维评估（revision 2）

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | revision 1 的三处阻断都已落到 Constraints 与 SC 的可检查证据上：测试按三类处理并逐条列出；表征证据只取公开入口测试，测试体 diff 为空；全部参与者与固定步骤都有重跑依据表 | 根控制器可以按 SC 直接核对「帧序前后一致」「每个参与者重跑安全」「失败注入」与「命令不逐个注入功能依赖」 |
| efficiency | proxy | 本次修订只改了文字，前置 spec-001、spec-002 已封存 | 可以直接路由进入子 Spec |
| cost | proxy | 迁移面没有变化。新增的成本是逐条列出测试改动与步骤归属，属于必要的核对成本 | 主要成本仍在测试改指与表征补缺 |
| cognitive burden | proxy | 测试分类、事务口径、失败后停止与他人帧时点都写进了正文，执行方不必自行推断；篇幅略有增加 | 执行方与复审方的口径一致 |
| actual human participation | observed（根层面）／proxy（本子合同） | 与 revision 1 相同。本次修订与复审都由 AI 完成，不算人工审核 | D9 有意行为变更须经根 SC-9／SC-12 事后交用户确认 |
