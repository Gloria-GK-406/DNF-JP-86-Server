---
kind: rks-task-contract-review
contract_path: 'C:/Users/Gloria/.t3/worktrees/DNF/task-a21-issue-417-6617461928646954/DNF-JP-86-Server/Document/tasks/a21-issue-417/TaskContract.md'
contract_revision: 2
reviewer: /root/contract_review
selection_basis: 独立技术审查会话，未拟定契约或选择交付流程。派发和适用仓库规则未指定审查模型。
verdict: approved
---

# #417 任务契约审查

## 权威来源

- [GitHub #417](https://github.com/Gloria-GK-406/DNF-JP-86-Server/issues/417) 正文及评论读取结果。验收要求用现行 PVF 两种以上合法组合核定输入、消耗、候选和产出，检查拒绝、满包、重试和失败，实机核对通知和重登资产。读取时无评论。
- 独立任务派发。授权先取证和写契约，再实施证据支持的范围，自动验证并提交本地，停在待实机。派发要求比较 A21、现行 PVF、本仓、70、S4A21 及反编译参考，并限制共享服务、玩家库、默认端口、现有客户端和远程操作。
- `E:/Project/DNF/AGENTS.md`、仓内 [AGENTS.md](../../../AGENTS.md)、[新功能开发流程](../../FeatureDevelopment.md) 和 [玩法执行与事务](../../GameplayExecution.md)。据此核查证据分级、任务工作区、用户测试和回滚／重放边界。独立核对任务分支 `task/a21-issue-417`、HEAD、`origin/main` 与 `git ls-remote --heads origin main` 一致，提交为 `86259f8a9f072a0dd5988aae63b3fec7bc415e55`。核对内层 `Document/tasks` 与外层共享目录链接。
- [仓内 0x019E 协议页](../../../protocol/game/client-to-server/0x019E.md) 与议题所引提交 `2d4d5b179c49f3de6204b537ddfd2dd709b94d10` 的同页确认收发身份。复核现行 dev PVF SHA-256 `A97132DDA0970B3E0CE7C3DE8052ACF0BE2664F52E26C819B1D8CB6D427CFCD2` 及 `enchanter.exj`、`chn_composecard.evt`，对照 `df_game_r` 的 `Dispatcher_MonstercardBind`、[议题所引 S4A21 源码](https://gitgud.io/rewio/ServerS4A21/-/blob/1870c85860375f7232a022b6b1b98e78cf840e4f/Server/DfoServer/Network/Handlers/InventoryHandler.MonsterCardBind.cs#L10)（从同提交的本地镜像读取），以及本地第三方 S4A21 v3.3 反编译件。上述参考只约束候选依据及证据差异。

## 意图覆盖与范围边界

| 覆盖项 | 审查结果 |
|---|---|
| RI-1 | `in_scope`。工作树、分支、远端及链接得到核对。SC-5 要求索引覆盖指定证据路径并记录适用结论和缺口。 |
| RI-2 | `in_scope`。现行 PVF 两组以上合法组合与客户端可读结果符合议题。普通同稀有度组合已明确为本地待实机候选，假设列明与 S4A21 的差异。 |
| RI-3 | `in_scope`。SC-2 核查剩余容量、堆叠、无副作用拒绝及确认回滚，并保留不确定提交的既有处理。SC-3 将同帧限定在原物理连接账本窗口，并检查并发和重登入库资产。 |
| RI-4 | `in_scope`。SC-4 将人测步骤纳入当前阶段交付，实机结果留待测试。SC-5 检查协议人工区、catalog 和自动验证证据。 |
| RI-5 | `not_applicable` 有依据。`0x025C`、#415、#372 与 `0x0448` 保持各自路径，议题及派发只要求 `0x019E` 合成器。 |
| RI-6 | `in_scope`。SC-5 要求可复跑的验证结果及本地提交号。真实环境准备须等用户确定测试时间，远程写入和发布预留后续授权。 |

普通同稀有度两卡候选可沿现行 PVF 专表和 70 的专用合成器实现取证。现行专表基础行是 `0 100 0`、`1 200 0`、`2 300 0`，70 的候选消耗和万分制与这类专表相符。S4A21 与第三方 v3.3 反编译路径使用事件表和十万分制，且支持混稀有度。契约明确首轮对活动合成器和跨稀有度投入保守拒绝，保留活动专属奖励、特殊池及 A21 原服概率和规则的证据缺口。响应字段仍以原生 A21 读取路径为约束，`ClientVerified` 仍须实测。

## 五项评估

| 维度 | 证据级别 | 依据 | 影响 |
|---|---|---|---|
| quality | observed | 议题要求、SC-1 至 SC-5、专表和 S4A21 行为、仓库事务约束均已复核。 | 结果、失败保护及证据交付均有可检查的条件。 |
| efficiency | proxy | 契约限制为普通合成器并计划复用仓内物品、事务和重放能力。 | 预计缩小实现和复核范围，工期取决于协议和故障路径证据。 |
| cost | proxy | 约定自动验证使用隔离库和必要时的独立端口。 | 预计避免提前准备真实环境的操作成本，尚无实际执行数据。 |
| cognitive burden | observed | SC-4 说明当前只交付人测步骤，SC-5 单列本地交付。 | 可直接判定哪些证据支撑本地提交，哪些要由用户实测。 |
| actual human participation | observed | 议题作者写明需要实机验收，派发明确待用户确认测试时间。本次审查尚无实际人测。 | 用户决定测试时机并提供实机验收反馈，技术审查不代替实机验收。 |
