---
kind: rks-verification
decision: pass
---

# 完成验证：副本离开经单一触发点（spec-002）

- 被验证的结论：在完成提交 `d0b573b125efc5662e98fb89a7a6802550dcd286`（Spec baseline `fb41285c0` 之后的全部检查点，含补救 d0b573b12）上，TaskContract revision 2 的 SC-1～SC-7 全部成立。
- 运行环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`，2026-12-02。原始输出只保存在本地 `.local-evidence/final/`，仅作诊断用，不作为本记录的依赖。
- 完整结果评审：`../reviews/change-review.md` 第 2 轮 approved，评审范围 fb41285c0..d0b573b12。

## 逐条结论

| SC | 结论 | 决定性证据 |
|---|---|---|
| SC-1 表征 | 通过 | 表征类 `DungeonDepartureFinishCharacterizationTests`（TASK-01，L1、L2、L3、L7、L10）与 `DungeonDepartureCommandFinishCharacterizationTests`（TASK-02，L4、L5、L6、L8、L9）在 Spec baseline 代码上通过（TASK-01、TASK-02 的 Result 与 Result Review），在完成提交上也通过（见下方 Unit 结果）。<br>`git diff --stat 23331c76c d0b573b12 -- <三个副本表征文件>` 与 `git diff --stat fb41285c0 d0b573b12 -- .../SessionDepartureCharacterizationTests.cs` 均为空，即迁移区间内表征测试零改动，连机械调整都没有。<br>覆盖到的矩阵格与成员粒度分支见 TASK-01、TASK-02 的 Result 表。 |
| SC-2 单一触发点 | 通过 | 在 `Server/src` 中搜索 `DepartAsync(` 的触发点调用方，恰为 10 处：<br>- L1：`GamePartyTransitionCommandHandler.cs:253`<br>- L2：同文件 `:413`<br>- L3：`GamePartyTransitionCommandHandler.Stages.cs:494`<br>- L4：`DungeonReturnTimerCommands.cs:68`<br>- L5：`DungeonEntryCommandPhases.cs:137`<br>- L6：同文件 `:525`<br>- L7：`DungeonSelectionCommandPhases.cs:107`<br>- L8：`AntonRaidDeadlines.cs:145`<br>- L9：`GuardianAltarDeadlines.cs:36`<br>- L10：`DungeonRunDepartureParticipant.cs:81`<br>三种共享收尾只能在参与者内执行，由源码扫描守护 `DungeonDepartureStructureTests.Only_the_participants_reach_the_shared_finishes` 强制（变异自检时该测试失败并指出违规文件）。<br>回滚时不触发：`DungeonDepartureTriggerRollbackTests`（L1、L4）。<br>L6 中止未成功时不触发、L8 在 run 已删时仍触发：TASK-02 的表征用例。 |
| SC-3 参与者登记与 D10 | 通过 | - 编排方测试 9 个（`DungeonDepartureCoordinatorTests`），覆盖槽位顺序、未知槽位被拒、快照为空、失败注入、重复触发；<br>- 参与者测试 46 个（`DungeonDepartureParticipantTests`），按原因与成员事实逐条覆盖，含巨龙卡分支与 L1 不可达边角的规则；<br>- 结构测试 `DungeonDepartureStructureTests`：禁止注入事务、工作单元与发件箱，配有反例并防止空扫描；槽位只在一处定义；编排方的构造依赖中没有任何具体收尾功能。<br>命令处理器守护新增两条豁免，都配了反例与许可用例（`CommandHandlerArchitectureTests`，补救 d0b573b12）。<br>改动闭包示例见 TASK-03 的 Result。 |
| SC-4 L10 | 通过 | `DungeonRunDepartureParticipant` 在 run 结束提交后的后继步骤中调用触发点，原因为 `SessionDeparture`，然后完成安图恩成员离场。<br>`SessionDepartureCharacterizationTests` 零改动并通过。<br>替身替换的逐条等价清单见 TASK-06 的 Result；TASK-06 的 Result Review 判定 approved。 |
| SC-5 删除冒名契约与 sink | 通过 | `git grep -n "IDungeonRunProjectionDomainService\|IDungeonRunParticipantDepartureSink\|ParticipantDeparted" -- Server` 无命中（exit=1）。<br>`DungeonRunDeliveryRegistry` 的声明为 `public sealed class DungeonRunDeliveryRegistry`，不实现任何接口，声明在 Protocol 程序集内。<br>写入口表中登记表的分类（`Find`=R、`Register`=W、`RemoveParticipant`=W）保留，见 TASK-07 的 Result。 |
| SC-6 无有意行为变更 | 通过 | 表征与既有测试的断言保持不变；Application、Protocol 全量测试的失败身份没有超出基线（见下方 SC-7）。只在失败边角出现的差异，逐项列在 `../spec-result.md`「行为变更」中。 |
| SC-7 构建与测试 | 通过（附带 1 个不稳定用例的说明） | 见下方「SC-7 明细」。 |

## SC-7 明细

- **Release 构建**：`dotnet build Server/86JP.Server.slnx -c Release --no-incremental`，0 个警告，0 个错误。
- **Unit 测试**：`dotnet test ... --filter 'Category=Unit'` 全部通过。Application 1427、Protocol 1144、Host 25、Networking 28、Infrastructure 23、Pvf 37、HttpApi 1。
- **三项非 Unit 守护**：21 个中 3 个失败，失败身份与 `baseline.md` 完全相同：
  - 未分类成员 8 个；
  - `CeraShopRuleService.cs:123` 未列入；
  - 普查违规 14 个，名单与基线逐行 diff 一致。
- **全量测试（含 PVF）**：共 78 个失败。与 `baseline-failures.txt` 比对：
  - 新出现 1 个：`Networking.Tests.Integration.PvpDuelWireTests.A_whole_battle_settles_once_and_the_lobby_matches_a_fresh_snapshot_after_every_step`。这是帧到达时序断言（期望 4 帧，只收到 2 帧）。在同一完成提交上单独复跑 `PvpDuelWireTests` 3 次，该用例 3 次都通过。同类的基线失败用例 `Ordinary_duel_can_cancel_its_queue_and_then_pair_two_waiting_players` 在这 3 次中也是有时通过、有时失败（2 次通过，1 次失败）。另外，本 Spec 的 39 个生产文件改动中没有任何决斗或 PvP 文件。据此判定这是既有的时序不稳定，不是回归。
  - 基线中有 1 个转为通过：`EquipmentUpgradeWireTests.Lucky_tickets_...`。
- **项目引用检查**：`python3 -B Tool/ProjectReferences/check.py` 通过（Checked 13 production projects and 32 direct project references，exit=0）。
