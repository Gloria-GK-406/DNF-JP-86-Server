---
kind: rks-verification
decision: pass
---

# 验证：托管活动自注册框架

## 验证结论

分支 `task/self-registering-activities` 的产品代码最后一次变动在 `c87a54daa`，之后的 `67c0553a1` 只改了任务契约、Spec 与测试流程文档。在这份产品代码上，TaskContract revision 4 的 SC-1～SC-7 都有本次重新取得的证据，判定成立。

SC-8 的协议级测试 12 步全部符合预期，并已经用户确认通过（2026-12-03，用户选择“确认通过”），整体结论为 `pass`。

## 逐条结果

| 条件 | 判定 | 起决定作用的结果与证据 |
|---|---|---|
| SC-1 构建与全部测试，无新增跳过 | 成立 | **macOS，`c87a54daa`：** Release 构建 0 警告 0 错误；`Category=Unit` 3,003 项全部通过；`Tool/DbMigrate.Tests` 87 项通过；GM 前端 202 项通过，`tsc --noEmit` 通过。不带 PVF 的全量测试失败 32 项、跳过 1,367 项，两者与 Spec 基线 `f451ab65d` 的集合逐项相同（TASK-09 Result；本地诊断见 `.local-evidence/task-09-full-trx-comparison.log`、`verify-full-*`）。<br>**Windows，`c87a54daa`，真实 PVF `0.3.3-dev.1`：** 全量 13,840 项中通过 13,753、失败 75、跳过 12。与同一 PVF 下的基线（13,798 项中失败 77、跳过 12）相比，新增失败 0、新增跳过 0；另有 2 项基线失败本轮通过；`ManagedEvent*` 共 37 项全部通过；前端 202 项通过（证据在家庭台式机 `E:/Project/DNF/DNF-JP-86-Server/.worktrees/self-registering-activities-verify/artifacts/verify/trx-comparison.md`）。<br>这 32 项（不带 PVF）与 77 项（带 PVF）失败在任务开始前就已存在，不在本任务范围内。 |
| SC-2 行为保持 | 成立 | `ManagedEventBaselineTests` 共 5 项通过。登录入场帧、刷新帧、有效玩法参数三份录制自 TASK-01（`ab755cb4b`）起逐字节不变，回城录制自 TASK-05（`3a1312796`）起不变。GM 回放共 77 行变化，全部登记在 `Document/tasks/self-registering-activities/gm-rejection-differences.md`，只涉及文案统一、对原来被悄悄忽略的输入改为拒绝、以及由此带来的修订号偏移，没有任何原来拒绝、现在接受的情况（整体复审 `reviews/change-review.md` 第 1 轮逐行核对）。 |
| SC-3 新增活动不改框架 | 成立 | `ManagedEventExtensionTests` 只用测试文件声明 `SampleEvent` 与参与者，覆盖 GM 列表、配置、拒绝、启停、EVENT_INFO、定时副本状态，以及入场与刷新时的参与者帧。TASK-08 在本地演示中临时加入第 15 个出厂关闭的真实活动，全部基线与守护测试仍通过。整体复审第 1 轮照 `Document/ManagedEvents.md` 逐步走查了新增活动的流程。 |
| SC-4 框架不引用具体活动，签到与比武走框架，重复登记启动失败 | 成立 | 以下测试在 Unit 中全部通过：`ManagedEventFrameworkArchitectureTests`（AC-006，自动收集框架目录，附反例）；AC-003 单一有效期与单一通用校验守护；`ManagedEventOpenQueryArchitectureTests`；`ManagedEventRegistrationTests`（ID、类型键、顺序值重复或声明不完整时，生产宿主构建失败）。 |
| SC-5 前端软连接 | 成立 | `ManagedEventTypeManifestTests`（Unit，用生产组合比对签入的清单）通过；前端 `activityViews.test.ts`（登记表与清单对照）、`activityTypeBranches.test.ts`（源码扫描，附反例）通过。 |
| SC-6 旧库拒绝启动，迁移只清空活动配置 | 成立 | `ManagedEventConfigurationMigrationTests` 与 Persistence 结构测试通过：v62 拒绝打开，迁移后为 v63，活动两表为空，其余表逐行不变。在 #36 验收库 `players-36.db` 的一致备份副本上实际迁移，`user_version` 从 62 变为 63，`quick_check` 为 ok，`event_configuration` 从 3 行变为 0 行，`event_activation_state` 从 14 行变为 0 行，其余 172 张表的行数与全字段哈希一致，测试服务启动正常（`Document/tasks/self-registering-activities/user-test.md`「测试环境」）。 |
| SC-7 文档 | 成立 | `Document/ManagedEvents.md`；`AGENTS.md` 阅读表；`Document/ArchitectureBaseline.md` 中的 C20、信息权威与决策 D13；`Document/Architecture.md`；`EventsAndNotifications.md`；`DatabaseSchemaMigration.md`；`gm-web-admin.md` 等专项文档；`protocol/` 中的实现映射。均由 TASK-07 与 TASK-08 的审查以及整体复审核对。 |
| SC-8 GM Web 与服务端正常（用户确认） | 成立（用户已确认） | 家庭台式机上的独立 Release Host（构建 `2449731b7`，与 `c87a54daa` 只差一个测试提交），使用迁移后数据库的副本与真实 PVF，经 GM HTTP 与真实 TCP 协议执行 `user-test.md` 的 12 步，全部符合预期。第 1 步首轮的不符，是测试流程把预期写成“全部未启用”，而 7 个常驻入口按基线代码本就出厂启用，已改正预期。GM 页面与前端资源返回 HTTP 200。结果表见 `user-test.md`「测试结果」。 |

## 限制与说明

- 本次验证不构成 A21 实机验收。按用户决定，客户端表现转后续回归 issue。
- 比武下注与派奖、GM 页面在浏览器中的交互操作，未在 SC-8 中覆盖。
- `protocol/patterns/data/check-server-documentation-sync.py` 在任务开始前就已失效（基线报 833 条错误），本任务没有新增错误；该脚本需另行修复。
- `origin/main` 自 Spec 基线以来新增了 3 个提交。创建 PR 前，须按仓库规则变基到最新主干，并对受影响的部分重新验证。
