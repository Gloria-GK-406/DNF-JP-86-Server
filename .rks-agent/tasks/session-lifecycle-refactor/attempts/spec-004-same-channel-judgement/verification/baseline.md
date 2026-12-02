# Spec 基线记录（1980f9750）

- Spec baseline `1980f9750` 与 spec-003 完成候选 `326c5af20`／封存 `3c7b14135` 的 `Server/`、`Tool/` 内容相同（`git diff --stat 3c7b14135 1980f9750 -- Server Tool` 为空，其后只有任务产物与根地图提交）。因此直接沿用 spec-003 在同一代码上的两次运行作基线，不再重跑：
  - spec-003 基线运行（`../../spec-003-session-entry-lifecycle/verification/baseline.md`）：构建 0 警告；Unit 全绿；三项非 Unit 守护 3 个失败；
  - spec-003 完成验证（`../../spec-003-session-entry-lifecycle/verification/completion-evidence.md`）：同一代码的全量失败身份。
- 环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。

## 判定口径

- **三项非 Unit 守护**（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`）：失败身份必须是 spec-003 基线记录的集合（未分类成员 8 个；`CeraShopRuleService.cs:123`；普查 14 个持有者）的子集。
- **全量（含 PVF）**：失败身份必须是 [baseline-failures.txt](baseline-failures.txt) 的子集。该清单是 spec-003 基线运行与完成运行两次失败身份的并集（79 个），两次之间的差异都是已知时序不稳定用例（`PvpDuelWireTests` 两例、`OutboundRealSocketTests.A_slow_reader…`）。
- **与本 Spec 相关的基线失败**：`GameplayWriteAssertionTests.OnlineCharacterLocationDomainService_refuses_a_write_off_the_executor_and_reads_anywhere` 在基线已失败；本 Spec 修改位置 owner，完成时单独说明其失败原因是否不变。
