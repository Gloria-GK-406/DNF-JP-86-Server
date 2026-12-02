---
kind: rks-verification
decision: pass
---

# 三项整改完成验证

子契约第 1 版，候选 `f4960ec40ae4cb832cdc05df959285c6b0b2a5b8`。在独立复审后从指定工作区用 macOS arm64 和 .NET SDK 10.0.302 重新验证。 [独立审核](../reviews/change-review.md) [根验证](../../../root-verification.md)

## 回归与适用边界

| 条件 | 结果 |
|---|---|
| AC-1 活动代次 | `Party_invite_after_relogin_ignores_the_rolled_back_duel_seat` 经真实离场确认回滚、同角色重登、另一成员更新房间后发起并接受组队邀请。旧席仍可被原领域看见，准入已排除旧占用。存储测试同时覆盖无会话条目、另一当前代次及暂存条目失效。 |
| AC-2 幽灵发现 | `Removed_duel_connection_is_discovered_through_normal_outbound` 四项通过。分别以真实决斗准备请求、精确单帧、必达和尽力直投发现已移除物理连接的身份，内部 CMD 清除旧席。`A_missing_exact_target_survives_only_committed_registration_and_is_collected_once` 验证回滚、结果不明过滤和去重。 |
| AC-3 卡牌计时 | `Failed_dungeon_departure_does_not_commit_the_pending_automatic_card_reward` 覆盖 L1、L2。两条离场写单元注入失败后，原受众的金币与免费牌领取状态未变。原有线级用例确认两条路径的正常受众与帧序。 |
| AC-4 文档与基线 | 架构、角色活动、副本离场和玩法执行文档已按生产路径更新。独立审核核实既有实际线级测试体保持原样。 |

两塔的席位更新都经各自 `Pending.Seat` 将 run 成员的精确会话传给活动存储的 `Hold`，与决斗房共用写入和暂存提交校验。按角色的冲突行也读取同一存储。 [幻影塔写入](../../../../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L400) [魔塔写入](../../../../../../Server/src/Dfo.Server.Application/World/BossTower/BossTowerDomainService.cs#L466) [活动存储](../../../../../../Server/src/Dfo.Server.Application/Activities/CharacterActivityStore.cs)

## 构建与对照

| 命令或范围 | 观察结果 |
|---|---|
| `DOTNET_PROCESSOR_COUNT=4 dotnet build Server/86JP.Server.slnx -c Release` | 退出 0，0 警告、0 错误。 |
| `dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'` | 退出 0，2,954 项通过，含结构守护。 |
| 单跑 `GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests` | 退出 1，18 通过、3 失败。三个失败身份及诊断与根候选、根基线一致。 |
| `python3 -B Tool/ProjectReferences/check.py` | 退出 0，检查 13 个生产项目和 32 条直接引用。 |

## 带 PVF 全量

两轮均在北京时间 2026-12-03 执行，日志确认加载 `~/Downloads/Script.pvf`，SHA-256 前缀 `d45cf58b`。每轮收集九个工程的 TRX，按工程、测试全名与参数对照失败身份。命令为 `PVF_ARCHIVE_PATH="$HOME/Downloads/Script.pvf" dotnet test Server/86JP.Server.slnx -c Release --no-build`，附带 TRX 和详细控制台日志。第二轮另设 `DOTNET_PROCESSOR_COUNT=4`。

| 运行 | 通过 | 失败 | 跳过 |
|---|---:|---:|---:|
| 根验证候选 `c89e28834` | 13,674 | 78 | 13 |
| 默认并行，03:47:06～03:53:03 | 13,681 | 79 | 13 |
| 限并行，03:53:51～03:59:04 | 13,683 | 77 | 13 |

- 默认并行退出 1。与根候选相比，原始差集为 `PvpDuelWireTests.Ordinary_duel_can_cancel_its_queue_and_then_pair_two_waiting_players`。这次和前序基线均在退房回城断言 `AssertMatchedRoomRetiredBeforeTown` 报 `match-b:` 且无帧。当前候选同一用例隔离复跑 3 次均通过。 [前序基线记录](../../spec-008-docs-and-baseline-sync/verification/completion-evidence.md#pvf-同组回归)
- 限并行仍完整执行 13,773 项，退出 1。77 个失败身份分别是根候选与根基线的子集，两边对照的新增失败身份均为 0。普通决斗和整场决斗两个缺帧用例均通过。镜像 quota 在 00:00～06:00 窗口与根验证的失败相同。
- 验证回修将受众失配收窄到精确身份已非当前选择。卡牌重连用例在修前隔离复现，在修后隔离复跑及两轮全量均通过，线级测试体保持原样。同步修正了四处活动与准入组件夹具的当前会话设置或失效代次预期。带 PVF 的聚焦复跑共 14 项通过。 [独立复核](../reviews/change-review.md)
- 三组首轮回归共 7 项在修改前按预期失败。旧席被组队准入计入，四条出站入口未发现幽灵，L1 和 L2 写单元失败后分别自动写入 7 金币。
- 完整日志和 TRX 保留于本子项的 `.local-evidence/`，仅作本机诊断。A21 客户端实机仍未验证。
