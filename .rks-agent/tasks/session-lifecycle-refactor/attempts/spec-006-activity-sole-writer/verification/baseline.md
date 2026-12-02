# Spec 基线记录（e0b8019bf）

- Spec baseline `e0b8019bf` 与 spec-005 完成候选 `e2094cd20` 的 `Server/`、`Tool/`、`Web/` 内容相同（`git diff --stat e2094cd20 e0b8019bf -- Server Tool Web` 为空，其后只有任务产物与根地图提交）。因此直接沿用 spec-005 在同一代码上的完成运行作基线，不再重跑：
  - `../../spec-005-activity-query-and-admission/verification/completion-evidence.md`：Release 构建 0 警告 0 错误；`Category=Unit` 全绿；三项非 Unit 守护 21 例中 3 例失败；全量（含 PVF）失败全部在 [baseline-failures.txt](baseline-failures.txt)（79 个，沿用 spec-004／005）中。
- 环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。

## 判定口径

- **三项非 Unit 守护**（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`）：失败身份必须是基线集合的子集，即未分类成员 8 个（`EntryService` 2 个、`PartyService` 两个利息接口各 3 个）、`CeraShopRuleService.cs:123`、普查 14 个未登记持有者。本 Spec 新增的活动存储须登记，不得出现在未分类或未登记清单中。
- **全量（含 PVF）**：失败身份必须是 [baseline-failures.txt](baseline-failures.txt) 的子集。已知时序不稳定：`PvpDuelWireTests.A_whole_battle…`、`PvpDuelWireTests.Ordinary_duel_relay_pairs…`、`EquipmentUpgradeWireTests`、`BossTowerFrameIntegrationTests.Raw_move_loading_kill…`、`OutboundRealSocketTests.A_slow_reader…`、`ExplicitEffectCommandTests.A_real_pending_rollback_cleanup…`；出现时单独复跑区分。
- **项目引用**：`python3 -B Tool/ProjectReferences/check.py` 通过。
