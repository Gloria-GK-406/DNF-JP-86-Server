---
kind: rks-multi-spec-map
contract:
  path: ./TaskContract.md
  revision: 2
workspace:
  repository_root: /Users/puxianguo/project/DNF-JP-86-Server
  task_root: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor
  code_root: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle
  branch: task/session-lifecycle-refactor
  baseline: 7a9925f86cfc52fefde40cda675b1310619cb170
  baseline_evidence: "git worktree add -b task/session-lifecycle-refactor from origin/main; git merge --ff-only origin/main -> 7a9925f86 (Merge PR #498); working tree clean except task artifacts"
---

# Multi-Spec Map

## Multi-Spec Boundary

- 七个阶段（会话离开、副本离开、会话进入、同频道、活动状态、幽灵发现、文档同步）各有独立验收边界，可分别封存、回滚；最终以一个 PR 合入主干。

## Overall Direction

按 `refactoring-plan.md` 的 Order：阶段 0 表征测试并入首个子 Spec；随后 1 会话离开 → 2 副本离开 → 3 会话进入 → 4 同频道 → 5 活动状态（5a/5b 可分两个子 Spec）→ 6 幽灵发现 → 7 文档与基线同步、偏离复查。共享约定：D9 失败语义、事务归编排方、参与者可重复执行、结构迁移与行为变更分开。全部子 Spec 在同一任务分支上依次封存，中途不推送、不建 PR；根审核与根验证通过后，变基到最新主干、推送，**只建一个 PR** 承载全部改动，完成 Codex 审核闭环与 CI 后合并（用户 2026-12-02 要求：一个 PR 完成全部任务）。

## Controller Progress

- Derive the root phase from this map, the attempt rows, child artifacts, and Git with `references/controller-transitions.md`.
- Commit this map alone after adding or sealing a row and after appending root review, verification, or block evidence.
- On interruption, finish a fully proven transition, restart work that left no mutation, or block when partial mutation cannot be classified.

## Success Condition Progress

| SC | Requirement | Progress | Evidence | Remaining gap | Constraint |
|---|---|---|---|---|---|
| SC-1 | 会话离开统一编排、参与者登记、参与者不得碰事务 | satisfied | spec-001 seal 399f4f9b0；spec-result.md | 无 | aligned |
| SC-2 | 四类绕开清理的离开纳入编排；扫描职责收敛 | satisfied | spec-001 seal 399f4f9b0（五个扫描均保留为业务到期／托管退还职责） | 无 | aligned |
| SC-3 | 副本离开单一触发点 | satisfied | spec-002 seal c4a25b09d；spec-result.md | 无 | aligned |
| SC-4 | 会话进入参与者登记、补票并入 | satisfied | spec-003 seal 3c7b14135；spec-result.md（48 槽位、40 个参与者在切片登记，补票豁免已删） | 无 | aligned |
| SC-5 | 进入失败回滚并断开，无补偿流程 | satisfied | spec-003 seal 3c7b14135（补偿流程删除；断线离开单独清理半进入会话有测试证明） | 无 | aligned |
| SC-6 | 活动状态唯一回答者与准入表 | satisfied | spec-005 seal eb441365b（只读查询与 31 行准入表）；spec-006 seal 7842a6c4b（活动存储为唯一回答者，16 种活动由各自 owner 写入／清除，离开编排尾步清该会话全部条目，读取器与组合委托删除） | 无 | aligned |
| SC-7 | 同频道具名判定 | satisfied | spec-004 seal 08b9f1dec；spec-result.md（8 处会话间比较改调 `ISameChannelDomainService`，守护禁止 Pvp 外比较监听端口） | 无 | aligned |
| SC-8 | 幽灵发现与限流清理 | satisfied | spec-007 seal 91efbac77；spec-result.md（出站收口按绑定代次丢弃幽灵角色帧并投信箱，首批立即、之后约 3 分钟一批清理；控制器裁定：结果不明的离开结算隔离并断开、不重跑；在线用户代次改为进程级单调分配以消除连接 ID 复用导致的身份碰撞） | 无 | aligned |
| SC-9 | 行为变更仅限所列各项 | satisfied | spec-001：摆摊离场关店、对方即时通知、顶替独立离开；spec-002：无有意变更，失败边角差异 7 项见其 spec-result；spec-003：选中后失败只断开、由断线离开善后，发布前写入合为一笔事务（补货失败连同回滚），批帧登记失败时补货不撤回；spec-004：仅两个监听端口配置相同频道号时，喊话／详情／称号簿／婚姻／公会传送改判为同频道（频道号 0 的会话在连接时即被拒绝，D-07 所述「频道号 0」分歧在现行代码中不发生）；spec-005：无有意变更，11 处不对称保持可观察结果；spec-006：无有意变更，D11 连带差异——离开步骤失败时同角色后继会话不再被残留占用拒绝；spec-007：发往幽灵的角色帧被丢弃并触发离开清理，离开结算结果不明时同事务在线会话被隔离并断开，在线用户代次进程级单调分配（对外不可见） | 无（spec-008 spec-result 汇总全部有意行为变更） | aligned |
| SC-10 | 架构文档与基线同步、偏离复查 | satisfied | spec-008 seal 083360608；spec-result.md（11 份文档同步、12 处基线修正、diff 模式偏离复查 D-02/D-06/D-07 结构成因消除且无新增阻断偏离） | 无 | aligned |
| SC-11 | 全部经一个 PR 合入并清理 | in_progress | 根审核 approved、根验证通过 | 推送、PR、Codex 闭环、CI、合并、清理 | aligned |
| SC-12 | 向用户报告注意事项 | not_started | none | 收尾 | aligned |

## Spec Attempts

Only the final row may have an empty `Git result`; that row is the active child. Seal a row by writing its result path and its seal or rollback commit, and never reopen it.

| # | Attempt | TaskContract | Outcome | Affects | Result | Git result |
|---:|---|---|---|---|---|---|
| 1 | `spec-001` | `attempts/spec-001-session-departure-lifecycle/TaskContract.md` | 会话离开表征测试与会话离开生命周期（方案阶段 0.1／0.2 顶替部分、1.1～1.7） | SC-1, SC-2, SC-9 | `attempts/spec-001-session-departure-lifecycle/spec-result.md`（completed） | seal `399f4f9b0` |
| 2 | `spec-002` | `attempts/spec-002-dungeon-departure-lifecycle/TaskContract.md` | 副本离开表征测试与副本离开生命周期（方案 0.3、2.1～2.4） | SC-3 | `attempts/spec-002-dungeon-departure-lifecycle/spec-result.md`（completed） | seal `c4a25b09d` |
| 3 | `spec-003` | `attempts/spec-003-session-entry-lifecycle/TaskContract.md` | 会话进入生命周期（方案 0.2 余项、3.1～3.6） | SC-4, SC-5, SC-9 | `attempts/spec-003-session-entry-lifecycle/spec-result.md`（completed） | seal `3c7b14135` |
| 4 | `spec-004` | `attempts/spec-004-same-channel-judgement/TaskContract.md` | 同频道具名判定（方案阶段 4，4.1～4.3） | SC-7, SC-9 | `attempts/spec-004-same-channel-judgement/spec-result.md`（completed） | seal `08b9f1dec` |
| 5 | `spec-005` | `attempts/spec-005-activity-query-and-admission/TaskContract.md` | 活动只读查询与准入表（方案 0.4、5a.1～5a.3） | SC-6, SC-9 | `attempts/spec-005-activity-query-and-admission/spec-result.md`（completed） | seal `eb441365b` |
| 6 | `spec-006` | `attempts/spec-006-activity-sole-writer/TaskContract.md` | 活动状态唯一写方（方案 5b.1～5b.3） | SC-6, SC-9 | `attempts/spec-006-activity-sole-writer/spec-result.md`（completed） | seal `7842a6c4b` |
| 7 | `spec-007` | `attempts/spec-007-ghost-session-discovery/TaskContract.md` | 幽灵发现与限流清理（方案阶段 6，6.1～6.3） | SC-8, SC-9 | `attempts/spec-007-ghost-session-discovery/spec-result.md`（completed） | seal `91efbac77` |
| 8 | `spec-008` | `attempts/spec-008-docs-and-baseline-sync/TaskContract.md` | 文档与基线同步、偏离复查及阶段 7 收尾项（方案阶段 7） | SC-10 | `attempts/spec-008-docs-and-baseline-sync/spec-result.md`（completed） | seal `083360608` |
| 9 | `spec-009` | `attempts/spec-009-root-review-remediation/TaskContract.md` | 根审核三项必改：结束代次活动不得写回、常规出站路径的幽灵投递、副本离场卡牌计时取消时点 | SC-3, SC-6, SC-8, SC-9, SC-10 | `attempts/spec-009-root-review-remediation/spec-result.md`（completed） | seal `36d4ed301` |

## Root Review and Verification

- 根审核第 1 轮：`root-review.md`（changes_required，三项必改）→ 整改 spec-009（seal `36d4ed301`）→ 复查 `root-review-recheck.md`：**approved**，无新必改项。
- 根验证：`root-verification.md`（c89e28834 上全量新鲜验证：Release 零警告、Unit 2,946 全绿、三项守护与基线一致、PVF 全量 78 失败 ⊂ 基线 82 + 已知时序用例、check.py 通过）；整改后的最终代码由 spec-009 在其候选上重新新鲜验证（Release 零警告、Unit 2,954 全绿、三项守护与基线一致、PVF 无新增失败、check.py 通过），seal 之后仅有任务记录变更。
- 主干同步：`git fetch origin` 后 origin/main 仍为 7a9925f86，是本分支祖先，无需变基。
