---
kind: rks-task-contract-review
contract_path: /Users/puxianguo/project/DNF-JP-86-Server/.claude/worktrees/self-registering-activities/.rks-agent/tasks/self-registering-activities/TaskContract.md
contract_revision: 4
reviewer: Claude Opus 5.5（claude-opus-5-5），全新独立子代理，未参与契约建模、意图对齐、路由选择或实施；revision 3 的审查也由本审查者完成
selection_basis: 无用户或项目策略要求最强审查者；按任务风险选用独立的胜任审查者
verdict: approved
---

# TaskContract 审查：托管活动自注册框架（revision 4）

## 权威来源

1. revision 2 已审查的用户原话：分析请求；自组织登记提议；对齐确认“确认，按此开工”；测试库选择“迁移工具清空活动配置（推荐）”。
2. 实施完成后的三条用户原话：
   - “随便找一个吧，都行”；
   - 选择“推送分支到 Windows 构建（推荐）”；
   - “不需要测试实际client的情况，只需要测web和服务是否正常即可。客户端的活动问题，后续靠回归issue来解决。”
3. 仓库规则：
   - `AGENTS.md`；
   - `Document/FeatureDevelopment.md` 第 4、5 节：第 42–44 行要求测试使用当前主干实际数据库；第 59 行规定用户通过前不建 PR、不声称实机验收通过；第 67 行规定 PR 要写明未覆盖项。
4. 现场事实：
   - Windows 上没有运行中的主干服务；
   - 测试库是 #36 验收库 `players-36.db`，经 SQLite backup 取得一致副本后，从 v62 迁移到 v63；
   - 任务分支已推送到 `origin/task/self-registering-activities`（`c87a54daa`）。
5. 本次审查读取的材料：
   - 差异：`git diff HEAD -- TaskContract.md spec.md`，对比对象为已批准的 revision 2；
   - 测试流程：改写后的 `Document/tasks/self-registering-activities/user-test.md`；
   - 上一轮审查：revision 3 的审查结论（changes_required，B-1 至 B-3）。

## revision 3 阻断项的处理

| 项 | 处理 | 结论 |
|---|---|---|
| B-1 测试库旧表述 | Constraints 第 4 条、SC-6 的条件与证据、Spec EV-003 与 Spec Constraints，都改为“用户指定的玩家数据库（#36 验收库 `players-36.db`，迁移前为 v62）的一致备份副本”；已证伪的 Assumption 已删除 | 已解决 |
| B-2 推送授权 | Authorization 新增“push 与测试部署”一行，引用两条用户原话。范围明确为：推送任务分支、在新工作树构建、在副本上迁移并以新端口启动；不含停止既有实例、写原库、创建 PR、合并、清理。Requires Confirmation 已注明推送已获确认，PR、变基、合并、清理仍需确认 | 已解决，授权范围有边界，没有超出用户原话 |
| B-3 SC-8 判定锚点 | SC-8 改为以 `user-test.md` 中逐步写明的、可由 GM HTTP 响应或协议帧观察到的预期为准，并加入“`/gm/events` 及其前端资源可正常打开”。`user-test.md` 已增加验收范围一节，12 步的预期都改写为 HTTP 状态、接口字段、拒绝文案、帧号和活动 ID、准入结果或疲劳值 | 已解决，SC-8 可以客观检查 |

非阻断建议也都已采纳：N-1 写入了 RI-12 的理由栏；N-2 成为 Constraints 中新增的一条，规定测试结果与 PR 不得声称 A21 实机验收通过。

## 实质意图处置核对

| 意图 | 处置 | 结论 |
|---|---|---|
| RI-1 至 RI-11、RI-13、RI-14 | 与 revision 2 相同 | 未变，结论沿用 |
| RI-12 新功能流程 | authorized_change | 成立：被放宽的只有测试库来源与 A21 验收，依据是用户原话；独立工作区与“用户通过后才建 PR”仍然有效，后者由 SC-8 的用户确认承接 |
| RI-15 客户端表现转回归 issue | authorized_change | 成立，对应 Scope Out 第 7 项和新增的 Constraint |

没有遗漏、重复、`unresolved` 或 `preserved_upstream` 行。

## Scope Out 交叉核对

Scope Out 第 7 项（A21 实机验收）有用户的明确决定支撑。RI-10 要求客户端可观察行为保持不变，这一点仍由 SC-2 的逐字节帧对照证明；本轮只是不再要求 A21 实机确认，并且禁止对外声称做过 A21 实机确认，没有借范围收窄放弃行为保持的要求。Requires Confirmation 第 1 项仍提到“主干服务”，作为对既有实例和实际库的保护仍然成立，与“push 与测试部署”授权行所排除的内容一致。

## Spec revision 4 一致性

以下各项与契约 revision 4 一致：
- RQ-016 与 AC-014：协议级和 GM HTTP 验证，客户端界面除外，最后由用户确认；
- EV-003 与 EV-004：数据库来源和证据；
- Spec Constraints：只使用副本，停止既有实例或写原库需要用户确认。

Spec 的 `contract.revision` 已指向 4。

## 非阻断建议

- `user-test.md` 测试环境一节记录的提交为 `2449731b7`，而分支 HEAD 是 `c87a54daa`（只改测试的修复提交）。填写测试结果时，应写明实际被测的提交与运行实例。如果测试服务还没有按 HEAD 重建，应说明两者的差异只涉及测试代码。
- 编号流程中保留的客户端启动命令只是辅助信息。用户确认时请以“验收范围”一节为准。

## 五维评估

| 维度 | 证据类型 | 证据 | 影响 |
|---|---|---|---|
| quality | proxy | SC-8 的 12 步预期都能通过 HTTP 状态、接口字段、拒绝文案、帧号与活动 ID、准入结果观察；SC-2 继续用逐字节帧对照兜住客户端可观察行为；测试库表述在契约与 Spec 中统一 | 验收可以由代理客观执行和复核，契约内部没有矛盾 |
| efficiency | proxy | 验收不依赖用户在 A21 中手工操作；预期由代理在测试主机上按协议和 HTTP 直接核对 | 验证周期缩短，用户只需确认结果 |
| cost | proxy | 只改写了契约、Spec 与测试流程的文字，没有新增开发；协议级测试由已在运行的代理承担 | 增量成本很小 |
| cognitive burden | proxy | 测试库来源、授权边界和验收范围在契约、Spec 与 `user-test.md` 三处表述一致；`user-test.md` 有独立的验收范围一节 | 读者不会再遇到相互矛盾的库来源或验收口径 |
| actual human participation | observed（决策）／proxy（确认） | 用户亲自做出测试库、部署方式与验收范围三项决定（observed）；SC-8 的用户确认，以及 PR、变基、合并、清理与 1.0.0 发布，仍是计划中的人工关口（proxy） | 人工决策权边界完整；本技术审查不替代用户对测试结果的确认 |

## 结论

`approved`。revision 4 如实记录了用户的三项决定；仓库规则的偏离以 `authorized_change` 处置，有用户授权支撑；SC-8 可以客观检查；Spec revision 4 与契约一致。本批准只绑定本路径的 revision 4，之后任何实质修订都需要重新审查。
