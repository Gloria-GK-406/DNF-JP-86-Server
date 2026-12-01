---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/session-lifecycle/.rks-agent/tasks/session-lifecycle-refactor/TaskContract.md
contract_revision: 2
reviewer: Claude Opus 5.5（claude-opus-5-5），由控制方新起的独立子代理，未参与契约建模、意图对齐与路由选择
selection_basis: 用户、项目与宿主策略均未要求最强评审者；按任务风险（多阶段结构重构、含少量行为变更、自主合并授权）选用一名新起的、具备规划能力的独立评审者
verdict: approved
---

# TaskContract 评审：选中会话与副本生命周期、角色活动状态重构（revision 2）

本评审只绑定 revision 2，revision 1 的 changes_required 结论已被本文件取代。

## 权威来源集合

- 用户原始请求（契约 Source Request 引文）：方案设计 → Astra 审核 → 起任务契约完成任务；契约中加入最后同步更新架构文档和设计；全部完成后自行走 PR 合并；除重大偏差外全权授权；事后告知注意事项。
- 已对齐决策：`Document/ArchitectureBaseline.md` 决策日志 D1～D12（工作区未跟踪文件，与主检出副本逐字节一致）。
- 用户关于 D6 的原话（RI-12 引用）：「3倒也可以，感觉你来确定就好。先看2问题。」评审者无法直接查看对话记录，这条按控制方引用的原话采信。
- 仓库约定：`AGENTS.md`、`Document/server-ci-release.md`（Codex 审核闭环、merge commit、不改版本号；新功能另需用户测试）、`Document/FeatureDevelopment.md`（适用于新功能，本任务为结构重构，用户测试前置不直接适用）。
- 授权证据：同一用户原话。
- 参考（非权威）：`refactoring-plan.md`、`deviation-report.md`、`inventory-session.md`、`inventory-dungeon-admission-outbox.md`。
- 外部状态核实：PR #498 已于 2026-12-01 合并，合并提交为 `7a9925f86`，已在 `origin/main` 上。

## 实质意图处置核对

| 来源意图 | 契约行 | 核对结论 |
|---|---|---|
| D5／D10 会话与副本进出新结构、回调不碰事务 | RI-1 in_scope | 通过：SC-1 已加入结构测试证据，拒绝参与者注入事务、工作单元和发件箱，并附违规反例 |
| D9 失败即回滚断开、只保障持久化、只为清理运行态的扫描移除 | RI-2 in_scope | 通过：SC-5 验收失败语义；SC-2 验收扫描职责移除，并要求持久资产保护机制保留 |
| D11 活动状态独立领域、按会话代次作键、唯一写方 | RI-3 in_scope | 通过：SC-6 已覆盖唯一写方、代次失效和删除组合委托 |
| D7 同频道具名判定 | RI-4 in_scope | 通过 |
| D12 幽灵发现与限流清理 | RI-5 in_scope | 通过 |
| 同步更新架构文档和设计 | RI-6 in_scope | 通过（SC-10；基线文件提交已写入 Scope In） |
| 自行走 PR 合并 | RI-7 in_scope | 通过 |
| 准入不对称先保持现状、事后列给用户 | RI-8 authorized_change | 通过：D11 要求以现有行为为基准，「事后告诉我」支持延后裁定；SC-12 承接 |
| D8 建表版本 1.0.0 后重设计 | RI-9 not_applicable | 通过 |
| D4 结构守护进 PR 门禁 | RI-10 not_applicable | 通过：PR #498 已合并，不属本契约结果 |
| D6 协议功能群共享层 | RI-12 authorized_change | 通过：用户把问题 3 的处理交给执行方决定，并要求先处理问题 2；推迟到本任务之后在 SC-12 中可见 |
| 事后告知注意事项 | RI-11 in_scope | 通过 |

## Scope Out 越界核对

- Out 1：由 RI-8 承接。
- Out 2（L6/L8/L9/L10 补 Buff 清除）：属行为变更，SC-3 要求矩阵不变，SC-12 承接后续。
- Out 3：由 RI-9 承接。
- Out 4：D-03～D-05 由 RI-12 承接。`DungeonRunDeliveryRegistry` 这一个实例已明确划入 Scope In，与参考方案 2.4 一致；D-09～D-16 只是偏离报告的建议，不是用户决定，可直接排除。
- Out 5：与版本规则一致。

## revision 1 阻断项处理结果

1. 缺少 D6 意图行：已加 RI-12，有用户原话作依据，并列入 SC-12。已解决。
2. Goal 与 SC-1 关于中心文件的说法矛盾：两处已统一，明确不改选角命令、编排方、清理服务和通知计划；三张集中顺序表只在新增有依赖的槽位时才改。已解决。
3. SC-6 缺少唯一写方和代次失效：已补。已解决。
4. D10 事务禁令、D9 扫描移除缺少验收：已分别写入 SC-1、SC-2。已解决。

## 建议（不阻断）

- Assumptions 以 `e147abefe` 上的失败集合作为对照，但 PR 要变基到最新主干。`origin/main` 已包含 `7a9925f86`，结构守护的失败集合会变。对照基线宜改为每个 PR 变基后的主干提交。
- RI-12 排在 RI-11 之前，只是排序问题。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | 逐条对照 D4～D12 与用户原话；revision 1 的 4 处缺口均已落到可观察的 SC 和证据上；SC 多数以重构前后的表征测试作对照 | 可以据此判定「完成」，不容易只做一半就宣告完成 |
| efficiency | proxy | 按参考方案分 8 个阶段、每阶段一个 PR，表征测试先行 | 顺序合理，但每个 PR 都要走 Codex 闭环，总时长较长 |
| cost | proxy | 迁移面宽（进入、离开、副本、活动状态、幽灵、7 份文档）；修订没有扩大实现范围 | 主要消耗在实现与多轮审核，契约本身没有额外成本 |
| cognitive burden | proxy | 契约正文精炼，Goal 与 SC 措辞已一致；细节放在参考方案中 | 执行者与复审者对「完成」的理解一致 |
| actual human participation | observed（用户已作出 D4～D12、D6 委托与自主合并授权）／proxy（后续） | 本次评审由 AI 完成，不算人工审核；合并前不再安排人工参与，实机确认推迟到事后 | 行为变更要到合并后才有人实机确认，SC-12 的注意事项清单是用户事后把关的唯一入口 |
