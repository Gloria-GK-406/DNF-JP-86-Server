---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/attempts/spec-001-session-departure-lifecycle/TaskContract.md
contract_revision: 2
reviewer: Claude Opus 5.5（claude-opus-5-5），由根控制器新起的独立子代理；未参与本子合同与父契约的建模、意图对齐或路由选择
selection_basis: 用户、项目（AGENTS.md）与宿主策略均未要求最强评审者；按子 Spec 风险（会话离开结构迁移，含三项行为变更，自主合并授权下无人工中间审核）选用一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：会话离开生命周期（子 Spec spec-001，revision 2）

本评审只绑定 revision 2，取代对 revision 1 作出的 changes_required 结论。revision 1 的批准不转移到本修订，本修订之后的任何实质修订都需要重新评审。

## 权威来源集合

- 父契约 `../../TaskContract.md` revision 2（同目录 `task-contract-review.md` 绑定 revision 2，verdict approved）。
- 根控制器地图 `../../multi-spec-map.md`（绑定父契约 revision 2）与控制器给本子 Spec 的有界结果：方案阶段 0 的 0.1 与 0.2 顶替部分、阶段 1 的 1.1～1.7；贡献根 SC-1、SC-2 与根 SC-9 中两项；depends_on 为空。
- 用户决策：`Document/ArchitectureBaseline.md` 决策日志 D9～D12（重点 D9、D10）。
- 授权证据：父契约 Authorization 引用的用户原话。
- 参考（非权威）：`../../refactoring-plan.md`、`../../inventory-session.md` §1.2、§3、§4、§5、§6.4、§7。
- 代码抽查（revision 1 评审时完成，revision 2 未改变相关事实）：`GameSelectCharacterCommand.cs` 第 692、727、752、856 行四处清理调用；`PvpBattleDomainTests` 等测试直接构造 `SelectedSessionCleanupService`，第 653、826 行专测加入外层事务的分支。

## 实质意图处置核对

| 来源意图 | 子合同行 | 核对结论 |
|---|---|---|
| 根 RI-1／D10：会话离开新结构、回调不碰事务 | RI-1 in_scope | 通过 |
| 根 RI-1：副本离开、会话进入生命周期 | RI-1b preserved_upstream → 父 SC-3、SC-4 | 通过 |
| 根 RI-2／D9：逐参与者独立提交、失败不补偿、只为清理运行态的扫描移除、持久资产保护保留 | RI-2 in_scope | 通过 |
| 根 RI-2／D9：进入失败回滚并断开 | RI-2b preserved_upstream → 父 SC-5 | 通过：Rationale 已改正，把方案 1.2 顶替带出的「旧会话离开独立提交」明确为对根 SC-9「进入失败语义（D9）」的部分贡献，其余部分仍归阶段 3.5；与 SC-7、Source Request 的有界结果说明一致 |
| 根 SC-2：四类绕开清理的离场、交易跨区当次失效 | RI-3 in_scope | 通过 |
| 根 SC-9 指派的两项行为变更 | RI-4 in_scope | 通过 |
| 根 Constraints：A21 通知不变、结构与行为变更分开、可重复执行 | RI-5 in_scope | 通过 |
| 根 RI-3、RI-4、RI-5（活动状态含 0.4、同频道、幽灵发现） | RI-5b preserved_upstream → 父 SC-6、SC-7、SC-8 | 通过：父契约仍有效，由后续子 Spec 承接 |
| 方案 0.2 顶替以外的入场帧序、0.3 副本离场矩阵 | RI-5c preserved_upstream → 父 SC-4、SC-3 | 通过：父契约 SC-3、SC-4 的证据本身就要求这两组表征测试 |
| 根 RI-6 文档同步 | RI-6 preserved_upstream → 父 SC-10 | 通过 |
| 根 RI-7 PR 合并 | RI-7 preserved_upstream → 父 SC-11 | 通过 |
| 根 RI-11 事后告知 | RI-8 preserved_upstream → 父 SC-12 | 通过 |

没有 `unresolved` 行，也没有重复或缺失的实质意图。根 RI-8、RI-9、RI-10、RI-12 与本子 Spec 范围无交集，且不在 Scope Out 中，不需要单列。

## Scope Out 越界核对

- Out 1、Out 2：由 RI-1b、RI-2b 承接。
- Out 3（0.2 顶替以外、0.3、0.4）：由 RI-5c（0.2、0.3）与 RI-5b（0.4）承接。
- Out 4（同频道、活动状态、幽灵发现）：由 RI-5b 承接。
- Out 5：由 RI-6 承接。
- Out 6：由 RI-7 承接。
- Out 7（不改探针开关、业务到期、摆摊退还、决斗补结算）：与 RI-2 及根 SC-2 一致。

没有未处置的越界。

## revision 1 必改点处理结果

1. Scope Out 第 3、4 项缺少处置行：已新增 RI-5b、RI-5c，指向仍有效的父契约 SC-3、SC-4、SC-6、SC-7、SC-8。已解决。
2. SC-7 第三项与 RI-2b、根 SC-9 的追溯不一致：RI-2b 的 Rationale、SC-7 与 Source Request 的有界结果说明已统一标注为对根 SC-9「进入失败语义（D9）」的部分贡献，范围仅限方案 1.2 顶替部分，并说明供根控制器记入地图。该项在根 SC-9 清单内，`contributes_to` 已含 SC-9，不越权。已解决。
3. SC-3 的证据与 SC-8 互斥：已改为相关测试（补入 `CommandSelectedSessionCleanupTests`）移植后原断言保持不变，只覆盖已删分支或旧包装层的用例可删除，并逐条列出理由。已解决。

另外吸收的两条建议核对如下。
- Constraints 补入 D10「发给他人的帧只在提交后登记」：与用户决定原文一致，没有引入新机制。
- SC-5 补入「已交付过的离场通知不重复发送」：可以客观检查。它限定在「已交付过」的通知，参与者失败后重试时补发未交付的通知不受影响，与 SC-3 不冲突。

## 不阻断建议（遗留，供执行时注意）

- **SC-3「已产生的通知照常交付」。** 有了新 Constraint，失败参与者的他人通知按 D10 不应登记。执行时宜以表征测试固定这一点，并对照现有用例「失败时保留已解析的通知」（`SessionGenerationOwnershipTests` 约第 77 行），说明二者的口径一致。
- **选角 Select 失败后清理新会话（GSC:752）。** 这处调用需要移到单元回滚之后执行，建议在结果中说明它是否造成 SC-7 以外的可观察差异。
- **SC-6「仅剩该职责的扫描任务删除」。** 预计四类扫描任务都因承担业务到期职责而保留，建议在结果中逐个说明保留理由。
- **写入口登记。** 交易、街决斗两个服务、光环传送服务目前不在 `GameplayWriteEntryTableTests.Types` 中，接入离开编排后建议说明它们的登记情况（与 SC-9 相关）。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | 逐条对照了父契约 SC-1、SC-2、SC-9、D9／D10 与方案 0.1、0.2 顶替部分、1.1～1.7；revision 1 的三处缺口都已落到可观察的处置行和验收证据上 | 根控制器可以按 SC 直接核对本子 Spec 是否完成，SC-9 的行为变更都能追溯到具体条目 |
| efficiency | proxy | 有界结果是一个连贯的阶段（表征 → 扩展 → 迁移 → 收缩），depends_on 为空；本次修订只改文字 | 可以直接进入子 Spec 路由，不影响执行顺序 |
| cost | proxy | 迁移面包括 18 步清理、9 段通知、4 类绕开离场，约 13 个测试文件要移植；合同没有超出方案的额外机制 | 主要成本在测试移植与表征补齐，SC-3 已把这部分成本和删除边界写明 |
| cognitive burden | proxy | 新增两行处置与一处贡献标注，篇幅增加很少；Scope In 与方案步骤一一对应 | 执行方和复审方对「哪些不归本子 Spec」「哪些行为可以改」的理解一致 |
| actual human participation | observed（根层面）／proxy（本子合同） | 用户已作出 D9～D12 决定，并授权到合并；本子合同由 AI 建模和修订，本评审由 AI 执行，不算人工审核；子 Spec 合并前不安排人工参与 | 摆摊关店通知等客户端可见变化要到事后 A21 实机才有人确认；SC-7 交给根 SC-12 的注意事项清单是唯一的人工把关入口 |
