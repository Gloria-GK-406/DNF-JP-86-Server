---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-002-dungeon-departure-lifecycle/TaskContract.md
contract_revision: 2
reviewer: Claude Opus 5.5（claude-opus-5-5），根控制器新起的独立子代理；未参与本子合同或父契约的建模、意图对齐与路由选择
selection_basis: 用户、项目（AGENTS.md）与宿主策略均未要求最强评审者。本子 Spec 迁移副本离场的 10 条路径，预期零行为变更，在自主合并授权下合并前没有人工审核，故选一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：副本离开生命周期（子 Spec spec-002，revision 2）

本评审只适用于 revision 2，取代此前对 revision 1 的 changes_required 结论。revision 1 的结论不转移到本修订；本修订之后再有实质修订，须重新评审。

## 权威来源集合

- 父契约 `../../TaskContract.md` revision 2，已经 approved。
- 根控制器地图 `../../multi-spec-map.md`。根控制器给本子 Spec 划定的结果是：方案阶段 0.3 与阶段 2.1～2.4；贡献根 SC-3，并保持根 SC-1 中的副本部分；预期零行为变更。
- 用户决策：`Document/ArchitectureBaseline.md` 决策日志 D9～D12。D10 原文把「副本离开」列入生命周期登记，并规定「逐参与者独立……失败记录不补偿；发给他人的帧只在提交后登记；参与者必须可重复执行」。
- 授权证据：父契约 Authorization 中引用的用户原话。
- 参考材料（非权威）：`../../refactoring-plan.md`、`../../inventory-dungeon-admission-outbox.md` §1，以及 spec-001 的合同、评审与结果。
- 代码抽查（revision 1 评审时在 b821cca0a 上完成，revision 2 没有改变这些事实）：
  - L1 的成员粒度：`GamePartyTransitionCommandHandler.cs:245-271`；
  - L10 参与者：`DungeonRunDepartureParticipant.cs`；
  - Buff 投影需要 run 快照：`DungeonBuffProjection.ClearAsync`；
  - 实现被删接口的测试替身：`SessionDepartureParticipantTests.cs:340,352,419`、`SessionGenerationOwnershipTests.cs:299,540`、`SelectCharacterReturnTests.cs:187`。

## 实质意图处置核对

| 来源意图 | 子合同行 | 核对结论 |
|---|---|---|
| 根 RI-1（D10）／根 SC-3：单一触发点，共享收尾作为参与者，收尾矩阵不变 | RI-1 in_scope | 通过 |
| 根 Scope In 第 2 项：`DungeonRunDeliveryRegistry` 移回协议内部 | RI-2 in_scope | 通过。Scope In 已说明「协议内部」指不经 Abstractions 暴露，C# 可见性由 Spec 决定 |
| 方案 0.3：表征测试 | RI-3 in_scope | 通过 |
| 根 SC-1 中的副本部分保持成立 | RI-4 in_scope | 通过。SC-4 与 SC-5 的矛盾已消除 |
| 根 Constraints 与根 RI-2（D9／D10）：不碰事务、可重复执行、逐参与者独立、失败记录不补偿 | RI-5 in_scope | 通过。Constraints 第 3 条补全了失败语义，SC-3 补了失败注入证据 |
| 根 Constraints：A21 帧序不变、结构迁移与行为变更分开、删除旧路径 | RI-6 in_scope | 通过 |
| 根 Scope Out：L6／L8／L9／L10 不补 Buff 清除 | RI-7 in_scope | 通过 |
| 根 SC-12：事后注意事项 | RI-8 preserved_upstream，归父 SC-12 | 通过 |
| 根 RI-12（D6）：D-04 的其他实例、D-03～D-05 | RI-9 authorized_change | 通过 |
| 根阶段 3～6 | RI-10 preserved_upstream，归父 SC-4～SC-8 | 通过 |
| 根 RI-6：文档同步 | RI-11 preserved_upstream，归父 SC-10 | 通过 |
| 根 RI-7：经 PR 合并 | RI-12 preserved_upstream，归父 SC-11 | 通过 |

没有 `unresolved` 行，也没有重复或遗漏的实质意图。根 RI-8、RI-9、RI-10 与本子 Spec 范围无交集，不需要单列。

## Scope Out 越界核对

与 revision 1 的结论相同，没有未处置的越界：

- Out 1 由 RI-7 承接；
- Out 2、Out 3 与方案阶段 2 以及零行为变更一致；
- Out 4、Out 5 不属于根 SC-3 的 10 条路径；
- Out 6 由 RI-9 承接；
- Out 7 由 RI-10、RI-11 承接；
- Out 8 由 RI-12 和根 Scope Out 承接。

## revision 1 必改点的处理

1. **SC-4 与 SC-5 互斥**：已解决。SC-4 改为只要求 `SessionDepartureCharacterizationTests` 的测试体不变。直接替身被删接口的测试，可以把 sink 替身换成触发点替身，但断言要等价：先后位置、run 与角色、不触发条件都保持不变，每处替换都逐条列出。
2. **D10 失败语义遗漏**：已解决。RI-5 现在引用了 D9／D10。Constraints 第 3 条写明：
   - 一个参与者失败，不阻止其余参与者执行；
   - 失败被记录，不补偿、不重做；
   - 全部执行完后，把失败抛还调用路径，调用路径沿用现有的失败处理。

   SC-3 已补上失败注入证据。L1～L9 原来是立即抛出，现在改为执行完全部参与者后再抛出。这一差异落在 Constraints 第 4 条的失败边角规则内，须在结果中列出，并由 SC-6 交根控制器按根 SC-9 归类。

此外，revision 1 的五条建议均已吸收：

- 明确「协议内部」的含义；
- 表征测试只允许机械的引用调整；
- SC-1 显式覆盖 L1、L4、L5 的成员粒度分支，并允许触发点携带成员级事实，而不是虚设离开原因；
- SC-2 补上 L8 在未执行离场单元时也触发的情形；
- SC-6 把失败边角差异交给根 SC-9 归类。

## 不阻断建议

- **SC-6 的措辞。** SC-6 写的是「除 SC-1 表征外……会话离开相关测试保持原断言」，字面上与 SC-4 允许的 sink 替身等价替换有张力。SC-4 更具体，应以 SC-4 为准。执行或结果报告中可注明「SC-4 所列的等价替换除外」，免得复审时误判。
- **L1 卡牌取消的非失败分支。** L1 中如果 `EndWholeRunAsync` 返回空集，现状是卡牌已经对全部回城成员取消。SC-1 已要求表征这一分支。如果迁移后这个分支无法保持，按 Constraints 第 4 条的停止规则回报根控制器，不要把它当作失败边角放行。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | 逐条对照了父契约 SC-1、SC-3、SC-12，D9／D10，以及方案 0.3、2.1～2.4。revision 1 的两处阻断都已落到 Constraints 和可检查的 SC 证据上 | 根控制器可以按 SC 直接核对完成情况。失败语义与 D10 一致，失败边角差异有明确去向 |
| efficiency | proxy | 有界结果是一个连贯的阶段，前置 spec-001 已封存。本次修订只改了文字 | 可以直接路由进入子 Spec |
| cost | proxy | 迁移面包括 10 条路径、约 20 个 Protocol 消费方、约 10 个测试引用，还要补齐表征矩阵。合同没有超出方案的额外机制，失败注入只增加一条测试 | 成本主要在表征测试与接口替换上，合同已写明其边界 |
| cognitive burden | proxy | 成员粒度分支和失败语义已经写进合同正文，执行方不必再对照现状清单；篇幅略有增加 | 执行方和复审方对矩阵边角与失败处理的理解一致 |
| actual human participation | observed（根层面）／proxy（本子合同） | 用户已作出 D9～D12 决定，并授权执行到合并。本子合同由 AI 建模和修订，本评审也由 AI 执行，都不算人工审核；子 Spec 合并前不安排人工参与 | 预期零行为变更，客户端可见风险低。失败边角差异与 Buff 补齐问题经根 SC-9／SC-12 在事后交用户确认 |
