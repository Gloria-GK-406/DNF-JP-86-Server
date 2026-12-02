---
kind: rks-verification
decision: pass
---

# 幽灵发现与限流清理完成验证

- 子合同第 4 版。子项基线 `92f6ba0ea3de39e97f39ca5e557482257331bb05`。最终候选 `193d3c3fdb720187d626551059f1930f9c6650df`。 [合同](../TaskContract.md) [独立结果评审](../reviews/change-review.md)
- macOS、.NET SDK 10.0.302、`PVF_ARCHIVE_PATH=~/Downloads/Script.pvf`。候选构建及全量运行于北京时间 2026-12-03 02:26～02:33。基线使用同一 PVF。原始日志仅留本地临时目录。

## 验收条件

| 条件 | 结论与决定性证据 |
|---|---|
| SC-1 活性与精确登记 | 通过。`GhostSessionOutboxTests.Completion_drops_the_old_role_and_preserves_new_role_reply_and_close` 覆盖精确旧目标、同连接解析的新目标、连接级帧、关闭与重清理。两次绑定复用槽位并获得不同代次。 |
| SC-1a 跨连接实例隔离 | 通过。`GhostIdentityIsolationTests.Departure_with_an_old_identity_preserves_the_replacement_session_when_connection_id_repeats` 通过直接离开与真实幽灵 CMD 两条路径，读回 SQLite 持久位置、当前选中会话、活动及运行态。数值断言变化见 [结果](../spec-result.md)。 |
| SC-2 收口与有序交付 | 通过。`GhostSessionOutboxTests` 覆盖事务回滚条目不触发发现、身份失配、分配测量为零和 IL 调用约束。新增判活只读冻结槽与代次数组，信箱预留后去重，唤醒发生在收口外。`OutboundSenderTests.A_removed_group_member_preserves_predecessors_and_close` 验证跨连接必达、尽力两种缺口和关闭。 |
| SC-3 去重、限流和宿主排空 | 通过。`GhostSessionSweepTests` 用可控时钟验证首批即时、约三分钟边界、同代次去重及不同代次保留，单项失败后继续。写入口表登记活槽和信箱。生产者 census 登记 `GhostSessionSweep`，其宿主停机复用 `IGameplayProducerDrain` 等待已提交批次。 |
| SC-4 确认回滚后清除真实残留 | 通过。`IllusionTowerDomainServiceTests.A_rolled_back_tower_departure_is_cleaned_by_the_next_ghost_delivery_attempt` 在真实塔事务中注入确认回滚，读回旧成员仍在 run、旧活动已消失。再经出站登记、收口和内部 CMD，旧成员被清除，留队成员完成结算。 |
| SC-4a 结果不明隔离 | 通过。`DepartureUncertaintyTests.Unknown_settlement_quarantines_exact_participants_and_cannot_be_repeated` 使用受控事务租约，在真实幽灵清理路径里验证旧身份等值副本不重跑，受影响会话被 Fence 并关闭精确物理连接，运行态退出结算，活动、运行态及选中身份尾步继续。幻影塔参与者在捕获阶段列出 run 的精确成员，在协调者开立的 Durable 租约中执行 `LeaveAsync`，`Uncertain` 使协调者调用 `QuarantineDeparture` 并沿 `SelectedSessionSafety.BlockAsync` 隔离关闭。决斗 `Another_departure_leaves_a_match_of_unknown_outcome_to_the_deadline` 继续走既有独立到期入口。 |
| SC-5 阶段顺序与正常出站 | 通过。观察提交 `c053ea2ad` 保留原交付并隔离观察日志，后继 `bd969ab25` 启用失配丢弃。原 Networking 线级测试体完整。出站缺口、角色切换、断开、正常投递与失败隔离证据见下文。 |
| SC-6 扫描范围 | 通过。逐项核对 6.3 的触发与职责。现有摆摊托管退还、决斗到期补结算及其它扫描继续可达。 [扫描盘点](../tasks/TASK-05.md) |

## 构建与回归

- `dotnet build Server/86JP.Server.slnx -c Release --no-incremental --no-restore`，0 警告、0 错误。`dotnet test Server/86JP.Server.slnx -c Release --no-build --filter 'Category=Unit'`，2933 项全绿，含新增结构守护。Persistence、DbMigrate 无该标记用例。
- 另跑 `GameplayWriteEntryTableTests`、`GameplayStateCensusTests`、`ItemLifetimeSourceTests`，18 通过、3 基线失败。具名缺口分别仍为 8 个未分类成员、14 个未登记持有者、`CeraShopRuleService.cs:123`。新增活性、信箱及生产者已登记。
- 全量 `dotnet test Server/86JP.Server.slnx -c Release --no-build --logger trx`，9 个测试工程。按 TRX 的工程与测试完整名（含参数）比较失败身份。基线 13,647 通过、77 失败、13 跳过。候选 13,661 通过、78 失败、13 跳过。候选的 77 个失败身份与基线一致（Application 26、Protocol 27、Networking 16、Host 3、Persistence 4、Infrastructure 1）。额外一例是控制器已列明的 `PvpDuelWireTests.A_whole_battle_settles_once_and_the_lobby_matches_a_fresh_snapshot_after_every_step`。全量该例期望 `[46, 49, 47, 48]`，实收 `[46, 49]`。带同一 PVF 的 5 项时序用例在基线及候选各 5 项通过，含该例、普通决斗配对、装备升级与领主之塔。当前基线单独加跑该例 6 次均通过，历史同组基线和阶段 2 验证记录有同名、同样缺后两帧的失败。 [历史基线](../../spec-006-activity-sole-writer/verification/baseline-failures.txt) [同帧差异](../../spec-002-dungeon-departure-lifecycle/verification/completion-evidence.md)
- 第一次全量发现 26 个 Protocol、3 个 Application 已入场测试缺少同一发件箱使用的精确会话绑定。两处共享夹具以相同实际连接实例接通绑定后，6 组原 Protocol 88 项、原 Application 22 项均通过。未改原有线级测试体。全量比较使用上述最终候选。
- `python3 -B Tool/ProjectReferences/check.py` 通过，覆盖 13 个生产项目、32 条直接引用。

## 证据边界

- 时窗回归 `MirrorDungeonEntryTests` 的 quota 参数在本次与子项基线上处于北京时间 00:00～06:00，均按原测试报每日次数相关失败。
- `CeraShopRecipientWireTests` 在前一候选全量和最终候选一轮定向运行各出现一次额外 `NOTI 0x0015`。最终全量通过，最终候选原用例定向 3 次中 2 次通过，基线 11 次通过。两边另做带登记追踪的原用例均通过，查询连接的登记序列完全相同。入场补票领域事件的任务列表投影与礼物查询异步交接，该窗口已有同样表征记录。 [同一时序现象](../../spec-005-activity-query-and-admission/tasks/TASK-08.md)
- A21 实机验收留待根控制器安排。幻影塔提交后收尾故障使用裁定允许的受控取证，真实塔事务的测试覆盖确认回滚场景。原始结果可在当前机器 `/tmp/dnf-spec007-resume/seal-v4/` 和 `/tmp/dnf-spec007.TsWstn/baseline-trx/` 诊断使用。
