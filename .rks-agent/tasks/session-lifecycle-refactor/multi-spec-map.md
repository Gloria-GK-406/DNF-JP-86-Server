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

- 七个阶段（会话离开、副本离开、会话进入、同频道、活动状态、幽灵发现、文档同步）各有独立验收边界，可分别封存、回滚，并各自以 PR 合入主干。

## Overall Direction

按 `refactoring-plan.md` 的 Order：阶段 0 表征测试并入首个子 Spec；随后 1 会话离开 → 2 副本离开 → 3 会话进入 → 4 同频道 → 5 活动状态（5a/5b 可分两个子 Spec）→ 6 幽灵发现 → 7 文档与基线同步、偏离复查。共享约定：D9 失败语义、事务归编排方、参与者可重复执行、结构迁移与行为变更分开。每个子 Spec 封存后：变基到最新主干、推送、PR、Codex 审核闭环、CI 通过后合并，任务分支继续承载下一个子 Spec。

## Controller Progress

- Derive the root phase from this map, the attempt rows, child artifacts, and Git with `references/controller-transitions.md`.
- Commit this map alone after adding or sealing a row and after appending root review, verification, or block evidence.
- On interruption, finish a fully proven transition, restart work that left no mutation, or block when partial mutation cannot be classified.

## Success Condition Progress

| SC | Requirement | Progress | Evidence | Remaining gap | Constraint |
|---|---|---|---|---|---|
| SC-1 | 会话离开统一编排、参与者登记、参与者不得碰事务 | not_started | none | 阶段 0、1 | aligned |
| SC-2 | 四类绕开清理的离开纳入编排；扫描职责收敛 | not_started | none | 阶段 1.6 | aligned |
| SC-3 | 副本离开单一触发点 | not_started | none | 阶段 2 | aligned |
| SC-4 | 会话进入参与者登记、补票并入 | not_started | none | 阶段 3 | aligned |
| SC-5 | 进入失败回滚并断开，无补偿流程 | not_started | none | 阶段 3.5 | aligned |
| SC-6 | 活动状态唯一回答者与准入表 | not_started | none | 阶段 5 | aligned |
| SC-7 | 同频道具名判定 | not_started | none | 阶段 4 | aligned |
| SC-8 | 幽灵发现与限流清理 | not_started | none | 阶段 6 | aligned |
| SC-9 | 行为变更仅限所列各项 | not_started | none | 各阶段 PR 列明 | aligned |
| SC-10 | 架构文档与基线同步、偏离复查 | not_started | none | 阶段 7 | aligned |
| SC-11 | 全部经 PR 合入并清理 | not_started | none | 各阶段 | aligned |
| SC-12 | 向用户报告注意事项 | not_started | none | 收尾 | aligned |

## Spec Attempts

Only the final row may have an empty `Git result`; that row is the active child. Seal a row by writing its result path and its seal or rollback commit, and never reopen it.

| # | Attempt | TaskContract | Outcome | Affects | Result | Git result |
|---:|---|---|---|---|---|---|
| 1 | `spec-001` | `attempts/spec-001-session-departure-lifecycle/TaskContract.md` | 会话离开表征测试与会话离开生命周期（方案阶段 0.1／0.2 顶替部分、1.1～1.7） | SC-1, SC-2, SC-9 | | |
