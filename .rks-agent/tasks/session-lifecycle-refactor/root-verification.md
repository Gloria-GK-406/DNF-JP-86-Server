---
kind: rks-verification
decision: fail
---

# 根验证

验证根契约 rev 2，候选 `c89e2883450d00103c6a865185595f7fa90cc741`，对照 `7a9925f86cfc52fefde40cda675b1310619cb170`。指定自动验证达到各项对照判据。根验收因独立审核的三项必改发现未通过。 [根审核](root-review.md)

## 命令和结果

macOS arm64，.NET SDK 10.0.302。两轮全量使用同一份 `~/Downloads/Script.pvf`，日志均确认实际加载该档案。以下测试命令都附加 `--logger trx --logger 'console;verbosity=detailed' --results-directory <该轮本地结果目录>`。测试按工程和含参数的用例全名匹配，计数来自每轮全部九个测试工程的 TRX。

| 检查 | HEAD 退出码及结果 | 根基线退出码及结果 |
|---|---|---|
| Release 构建 | `0`，0 警告、0 错误 | `0`，0 警告、0 错误 |
| 全部 Unit（含结构守护） | `0`，2,946 通过、0 失败、0 跳过 | — |
| 三类非 Unit 守护 | `1`，18 通过、3 失败、0 跳过 | `1`，18 通过、3 失败、0 跳过 |
| 带 PVF 全量 | `1`，13,765 项，13,674 通过、78 失败、13 跳过 | `1`，13,147 项，13,052 通过、82 失败、13 跳过 |
| 项目引用 | `0`，检查 13 个生产项目、32 条直接引用 | — |

```sh
dotnet build Server/86JP.Server.slnx -c Release
env -u PVF_ARCHIVE_PATH dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'
env -u PVF_ARCHIVE_PATH dotnet test Server/tests/Dfo.Server.Application.Tests/Dfo.Server.Application.Tests.csproj -c Release --no-build \
  --filter 'FullyQualifiedName~GameplayWriteEntryTableTests|FullyQualifiedName~GameplayStateCensusTests|FullyQualifiedName~ItemLifetimeSourceTests'
PVF_ARCHIVE_PATH="$HOME/Downloads/Script.pvf" dotnet test Server/86JP.Server.slnx -c Release --no-build
python3 -B Tool/ProjectReferences/check.py
```

HEAD 首次构建退出 `1`，日志为 `MSB4166` 多个子进程提前退出。限制 `DOTNET_PROCESSOR_COUNT=4` 的重跑成功，测试使用该次构建的产物。测试完成后用原命令再跑一次，退出 `0`，零警告、零错误。全量启动脚本的一次 PVF 路径展开错误已中止，以上表格仅计实际加载 PVF 的完整运行。

## 非 Unit 守护对照

三个失败用例的身份和完整诊断文本均相同，HEAD 失败集合等于基线。

| 测试类 | 两边相同的诊断 |
|---|---|
| `GameplayWriteEntryTableTests` | 8 个未分类成员，`EntryService` 2 个、`PartyService` 的两组利息接口各 3 个。 |
| `GameplayStateCensusTests` | 14 个持有可变状态而未登记的单例。 |
| `ItemLifetimeSourceTests` | `CeraShopRuleService.cs:123` 直接比较物品期限。 |

## PVF 全量失败对照

HEAD 在北京时间 03:12:01～03:18:14 运行，基线在 03:18:14～03:24:10 运行，两轮均为 2026-12-03。

| 测试工程 | 两边共同失败 | 仅基线失败 | 仅 HEAD 失败 |
|---|---:|---:|---:|
| Application | 26 | 2 | 0 |
| Protocol | 27 | 2 | 0 |
| Networking | 16 | 1 | 1 |
| Persistence | 4 | 0 | 0 |
| Host | 3 | 0 | 0 |
| Infrastructure | 1 | 0 | 0 |
| Pvf、HttpApi、DbMigrate | 0 | 0 | 0 |
| 合计 | 77 | 5 | 1 |

- 共同失败包含上述三项守护与镜像副本 `MirrorDungeonEntryTests.Refused_mirror_entry_does_not_create_a_run_or_reserve_daily_entry(boundary: "quota")`。quota 两边均期望 `DailyEntryLimitReached`、实际 `null`，复现于已知的北京时间 00:00～06:00 窗口。共同失败的诊断差异为 BossTower 的栈路径及行号变化，以及 TimerSource 判据和实际清单都新增已登记的 `GhostSessionSweep`，两边原有清单差异仍由 `EpicLootTimer`、`EquipmentUnlockTimer` 等既有项触发。
- 仅基线失败五项为 `TownPeerProtocolCommandFlowTests.Real_crossing_and_teleport_reconcile_old_area_publish_to_new_neighbors_and_refresh_party` 的 `teleport: False/True` 两项，`CommandRegistrationTests.Every_registered_command_handler_resolves_from_the_production_graph`、`CommandRegistrationTests.Peer_and_duel_room_messages_each_bind_one_buildable_command`，以及 `EquipmentUpgradeWireTests.Lucky_tickets_settle_on_the_native_methods_and_keep_rejected_assets`。
- 仅 HEAD 失败为 `PvpDuelWireTests.A_whole_battle_settles_once_and_the_lobby_matches_a_fresh_snapshot_after_every_step`。全量在 `PvpDuelWireTests.cs:1203` 期望帧 `[46, 49, 47, 48]`，实际捕获前两帧 `[46, 49]`。该用例属于已知帧到达时序不稳定项，同一 HEAD、同一 PVF 单独执行三次各命中一项，退出码依次为 `0/0/0`，均通过。所见症状与已知时序问题相符。此轮没有其余基线外失败。

```sh
PVF_ARCHIVE_PATH="$HOME/Downloads/Script.pvf" \
  dotnet test Server/tests/Dfo.Server.Networking.Tests/Dfo.Server.Networking.Tests.csproj \
  -c Release --no-build --filter \
  'FullyQualifiedName=Dfo.Server.Networking.Tests.Integration.PvpDuelWireTests.A_whole_battle_settles_once_and_the_lobby_matches_a_fresh_snapshot_after_every_step'
```

完整 stdout/stderr、TRX、运行时刻和复跑结果保留在本机 `/tmp/dnf-root-session-review.eRPtlYLl/`，仅作诊断。用于对照的 detached worktree 已通过 `git worktree remove` 删除，退出 `0`，并确认路径与 Git 登记均不存在。

## 根验收未通过的条件

SC-3、SC-6、SC-8、SC-9、SC-10 的组合场景仍有根审核指出的缺口。自动套件的基线对照未覆盖这些组合条件。SC-11 的发布和清理以及 SC-12 的用户报告由控制器在后续阶段处理。
