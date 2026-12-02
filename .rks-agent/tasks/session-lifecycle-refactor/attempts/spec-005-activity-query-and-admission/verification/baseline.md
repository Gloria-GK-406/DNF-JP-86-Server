# Spec 基线记录（846304195）

- Spec baseline `846304195` 与 spec-004 完成提交 `cd81c0c92` 的 `Server/`、`Tool/`、`Web/` 内容相同（`git diff --stat cd81c0c92 846304195 -- Server Tool Web` 为空，其后只有任务产物与根地图提交）。因此直接沿用 spec-004 在同一代码上的完成运行作基线，不再重跑：
  - `../../spec-004-same-channel-judgement/verification/completion-evidence.md`：Release 构建 0 警告 0 错误；`Category=Unit` 全绿；三项非 Unit 守护 21 个中 3 个失败；全量（含 PVF）76 个失败，全部在 spec-004 的 `baseline-failures.txt` 中。
- 环境：macOS，.NET SDK 10，`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。

## 判定口径

- **三项非 Unit 守护**（`GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`）：失败身份必须是基线集合的子集，即未分类成员 8 个、`CeraShopRuleService.cs:123`、普查 14 个持有者。本 Spec 新增的单例或读写成员须登记，不得出现在未分类清单中。
- **全量（含 PVF）**：失败身份必须是 [baseline-failures.txt](baseline-failures.txt)（79 个，沿用 spec-004）的子集。已知时序不稳定：`PvpDuelWireTests` 两例（含 `A_whole_battle…`）、`OutboundRealSocketTests.A_slow_reader…`、`ExplicitEffectCommandTests.A_real_pending_rollback_cleanup…`。
- **项目引用**：`python3 -B Tool/ProjectReferences/check.py` 通过。
