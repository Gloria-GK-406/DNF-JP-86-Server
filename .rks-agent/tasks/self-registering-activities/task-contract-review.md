---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/self-registering-activities/.rks-agent/tasks/self-registering-activities/TaskContract.md
contract_revision: 2
reviewer: Claude Opus 5.5（claude-opus-5-5），全新独立子代理，未参与契约建模、意图对齐或路由选择
selection_basis: 无用户或项目策略要求最强审查者；按任务风险选用独立的胜任审查者即可
verdict: approved
---

# TaskContract 审查：托管活动自注册框架（revision 2）

## 权威来源

1. 用户消息 1–5（中文原文，按顺序），包括：分析请求；自组织登记提议；刷新接入点沿用登录聚合、前端按不变标识软连接、不做通用表单渲染、1.0.0 不承诺旧库兼容；“ok，这些就算对其了。你来写任务契约后实施吧……”；对齐确认“确认，按此开工”，以及测试库选择“迁移工具清空活动配置（推荐）”。
2. 仓库规则：`AGENTS.md`、`Document/FeatureDevelopment.md`（第 1、3、4、5 节）、`Document/server-ci-release.md#版本规则`、`Document/ArchitectureBaseline.md`（决策日志 D2、D8、D10，组件 C18）。
3. 代码核对基准：工作区 HEAD `f451ab65d`。

## 本修订核对的变更

全文重新读取了 revision 2。与 revision 1 相比，只有以下几处变动：

- Constraints 第 3 条与 SC-2 加入了统一校验规则：改造前拒绝的输入仍然拒绝；允许收紧，不允许放宽；公共文案可以统一；各活动特有的拒绝条件由活动自己的声明保留；差异逐项记录并由 GM 回归测试覆盖；如需放宽，先请用户决定。
- RI-13 的处置改为 `in_scope`。
- SC-8 明确用户测试在“当前主干实际数据库的一致备份副本经迁移后”进行；迁移实际库本体需另行确认，与 Authorization 和 Requires Confirmation 一致。

Goal、Scope、Authorization 与 Assumptions 未变，上一轮的事实核对仍然有效。

## “允许收紧”是否在用户意图与授权之内

结论：在授权之内。依据如下：

1. **统一是用户确认过的范围。** 用户确认的对齐第 2 项是“通用变更逻辑收归框架（含签到、比武）”，而分析阶段已向用户指出签到、比武与入口基类之间存在漂移。对一个已知有漂移的逻辑做统一，必然要选定一个方向；用户确认统一，就包含确认消除这种漂移。
2. **收紧不改变操作语义。** 用户要求保持的是 GM 操作的语义。收紧的对象是同一份请求在入口基类会被拒绝、在签到或比武却被静默忽略的输入，例如携带不适用的倍率或幸运角色字段，或文案含无效 UTF-8。这类输入原本就不产生效果，改为拒绝不会改变任何一项合法操作的结果。
3. **契约限定了收紧的范围。** 收紧只适用于“签到、比武与入口基类之间不一致的公共校验”，实际效果是三者现有公共规则取并集，不授权新增规则。放宽须由用户决定，安全方向的人工决策权边界得以保留。
4. **有可观察的兜底。** 每一项差异都要记录，并由 GM 回归测试覆盖（SC-2）；SC-8 的实机测试包含重新配置与启停活动，能暴露收紧误伤正常 GM 操作的情况。

## 实质意图处置核对

| 意图 | 处置 | 结论 |
|---|---|---|
| RI-1 自声明与启动登记 | in_scope | 成立 |
| RI-2 刷新接入点，同时覆盖登录入场与刷新 | in_scope | 成立 |
| RI-3 前端按类型键软连接、通用页兜底 | in_scope | 成立 |
| RI-4 不兼容旧库、迁移工具清空活动配置 | authorized_change | 成立，用户明确授权 |
| RI-5 签到与比武的重复逻辑与漂移 | in_scope | 成立。统一原则已写入 Constraints 与 SC-2，原阻断项 B-1 已解决 |
| RI-6 散落 ID、按整数询问是否开放 | in_scope | 成立 |
| RI-7 命名与基线组件 | in_scope | 成立。在基线登记组件属于用户确认的对齐第 7 项 |
| RI-8 周期时段有效期 | authorized_change（排除） | 成立 |
| RI-9 配置缓存 | authorized_change（排除） | 成立 |
| RI-10 保持现有行为 | in_scope | 成立，统一校验的例外已明确写出 |
| RI-11 后续新增活动 | authorized_change（排除） | 成立 |
| RI-12 新功能流程 | in_scope | 成立。SC-8 在新取的一致备份副本上测试，满足 `FeatureDevelopment.md` 第 4 节保留用户现有数据的要求；替换实际库仍需另行确认 |
| RI-13 版本号规则 | in_scope | 成立，原建议 N-1 已采纳 |
| RI-14 执行方式 | in_scope | 成立 |

没有遗漏、重复、`unresolved` 或 `preserved_upstream` 行。

## Scope Out 交叉核对

6 项排除均有用户确认或仓库规则支撑。“允许收紧”只涉及 GM 配置校验，不触及 Scope Out 第 3 项（活动玩法规则、奖励、准入、副本玩法种类），没有借此越界。

## 阻断项

无。原 B-1 已在 Constraints 第 3 条与 SC-2 中解决。

## 非阻断建议

- 实施时，记录的收紧差异清单可以随 SC-8 的测试流程一并告知用户，让用户在实机测试时知道哪些 GM 输入现在会被拒绝。这不影响本轮通过。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | SC-2 要求逐字节帧对照，并给出明确的拒绝统一规则和差异回归；SC-3 用假活动验证“无需改框架”；SC-4、SC-5 有架构测试和键表测试 | 验收能区分“行为保持”与“有意统一”，没有内部矛盾 |
| efficiency | proxy | 范围紧扣对齐的 7 项；缓存、周期模型、新增活动均已排除；收紧规则让实施方无须为保持旧漂移另写分支 | 避免为字面一致而残留按活动分支，降低返工 |
| cost | proxy | 实施交给 Codex `gpt-6.2-sol` high，审查用子代理；需要先记录 14+1 个活动开与关两种状态的帧基线，并为每项校验差异写回归测试 | 一次性成本，和客户端行为风险相称 |
| cognitive burden | proxy | 契约结构清楚，统一方向写明为“只收紧、放宽回到用户” | 实施方不必自行裁定行为方向 |
| actual human participation | observed（对齐阶段）／proxy（测试阶段） | 用户亲自提出结构方向、确认对齐、选择测试库（observed）；SC-8 实机测试、放宽决定、迁移实际库、PR 合并与 1.0.0 发布是计划中的人工关口（proxy） | 人工决策权边界完整，技术审查不替代这些关口 |

## 结论

`approved`。批准仅绑定本路径的 revision 2；之后任何实质修订都需要重新审查。
