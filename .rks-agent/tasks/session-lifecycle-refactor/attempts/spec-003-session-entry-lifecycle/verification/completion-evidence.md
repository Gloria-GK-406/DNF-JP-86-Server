---
kind: rks-verification
decision: pass
---

# 完成验证：会话进入生命周期（spec-003）

- **被验证的结论**：在完成提交 `326c5af20`（Spec baseline `38c1810e8` 之后的全部检查点，含补救提交）上，TaskContract revision 2 的 SC-1～SC-8 全部成立。
- **运行环境**：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。原始输出只保存在本地 `.local-evidence/spec003-seal/`，仅作诊断用，本记录不依赖它。
- **完整结果评审**：`../reviews/change-review.md`，approved，范围 `38c1810e8..8e0a8859c`。其后的补救提交只改了两处注释，见该文件「补救记录」。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 表征 | 通过 | 下列表征在 Spec baseline 代码上通过（TASK-01、TASK-02 的 Result 与快速评审），在完成提交上也通过（见下方 Unit 与全量结果）：<br>- `SessionEntryCharacterizationTests`（11 例：全部可选项开启的本人帧序与写入顺序、条件关闭对照、他人帧时间线、决斗频道、名册不刷新、安图恩频道、尾帧开关关闭、出勤无变化、同连接与跨连接顶替）；<br>- 线级 golden `SessionEntryWireCharacterizationTests`；<br>- `SelectionLifecycleWholeCommandTests`。<br>受保护文件在迁移区间的测试体 `git diff` 为空（经 `501212f9c..HEAD`、`41d00da07..HEAD` 核对，完整评审复核）。 |
| SC-2 固定阶段 | 通过 | 编排方 `SessionEntryCoordinator.EnterAsync` 按固定步骤执行。<br>`SessionEntryCoordinatorTests` 断言：发布前恰好一笔写事务；发布后写槽位各一笔、步骤槽位每步一笔、无事务槽位零笔；帧在提交后按槽位重放，无事务参与者完成即登记；未知槽位与本体槽位登记被拒。<br>`SessionEntryStructureTests` 证明槽位只定义一处，第二张表被拒（静态成员与 IL 两种扫描）。 |
| SC-3 参与者登记 | 通过 | - 40 个参与者各在所属切片登记，结构测试断言扫描集合、`ProtocolModule` 登记集合与预期清单三者相等；<br>- 归属清单一、二与改动闭包示例见 `../tasks/TASK-07.md`；<br>- 补票：`SelectCharacterTicketRefillTests` 与 `Tau_current_period_is_rechecked_after_publication…` 通过；<br>- 编排方 15 项构造依赖以封闭表锁定，配 9 个功能类型反例。 |
| SC-4 守护与重跑 | 通过 | (a) 结构测试拒绝进入参与者、步骤与本体实现持有边界类型，配反例与非空扫描。<br>(b) 依据表覆盖现状 §1.2 每一步、§1.4 每项写入与固定步骤内存写（`../tasks/TASK-07.md`「依据表」，评审抽查属实），只凭代码阅读的条目已注明。`SessionEntryRerunWireTests` 证明两次完整进入后整库一致，两次运行均通过（全量与 TASK-02 记录）。 |
| SC-5 D9 | 通过 | - 发布前失败：`PrePublicationStageTests.A_failed_refill_*`、`SessionEntryFailureTests` 发布前用例、`SessionEntryDepartureEndStateTests` 人偶／婚房／补货用例；<br>- 发布后失败：`SessionEntryFailureTests` 发布后用例、`SessionEntryDepartureEndStateTests` 任务同步用例。<br>以上用例都断言回滚、关闭、断线离开后持久状态一致且无运行态残留。<br>拒绝路径：`PrePublicationStageTests` 拒绝三例、`AdmissionRefusal_*`。<br>`git grep -n "CompensateAsync\|SelectCharacterPhaseFailure" -- Server` 无命中（exit=1）。 |
| SC-6 依赖收缩 | 通过 | 选角命令构造函数只有 `SessionEntryCoordinator` 一个参数，不 `new` 任何对象。`CommandHandlerArchitectureTests` 的豁免表中没有 `IEnumerable<OnlineTicketRefillRegistration>`，它已列入拒绝用例；编排方有具名豁免与许可用例。 |
| SC-7 行为变更 | 通过 | `../spec-result.md`「行为变更」逐项列出 D9 差异 1～6、连带差异 7 与非 D9 执行边界变化，每项给出测试；「测试改动」按三类列出位置。<br>失败场景线级录制与基线逐字节一致（`../tasks/TASK-06.md`）。<br>其余表征与既有测试保持原断言，见下方全量结果。 |
| SC-8 构建与测试 | 通过（附 1 个不稳定用例的说明） | 见下方「SC-8 明细」。 |

## SC-8 明细

- **Release 构建**：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 警告，0 错误。
- **Unit**：`--filter 'Category=Unit'` 全部通过。Application 1526、Protocol 1149、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- **三项非 Unit 守护**：21 个中 3 个失败。错误消息段与 `baseline.md` 的基线输出逐行 diff 为空：未分类成员 8 个；`CeraShopRuleService.cs:123`；普查 14 个持有者。
- **全量测试（含 PVF）**：77 个失败。与 `baseline-failures.txt` 比对：
  - **新出现 1 个**：`PvpDuelWireTests.A_whole_battle_settles_once_and_the_lobby_matches_a_fresh_snapshot_after_every_step`。在同一提交上单独复跑 `PvpDuelWireTests` 3 次，该用例 2 次通过、1 次失败。同组的基线失败用例 `Ordinary_duel_can_cancel…` 同样时过时败。spec-002 完成验证记录过同一现象，本 Spec 也未改任何决斗战斗代码。据此判定为既有时序不稳定，不是回归。
  - **转为通过 2 个**：`Ordinary_duel_can_cancel…`、`OutboundRealSocketTests.A_slow_reader…`，均为时序类用例。
  - **入场相关的带 PVF 测试**全部通过：`SessionEntryWireCharacterizationTests`、`SessionEntryRerunWireTests`、`SelectionLifecycleWholeCommandTests`。
- **项目引用检查**：`python3 -B Tool/ProjectReferences/check.py` 通过（13 个生产项目，32 条直接引用，exit=0）。
