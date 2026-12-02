---
kind: rks-review
verdict: approved
---

# 根审核整改复查

独立复查 [上一轮根审核](root-review.md) 的三项必改及整改直接影响。审核范围为 `a6e69f4ad..36d4ed301`，工作区 `cc2bd404d` 与整改末端的服务端代码、测试及架构文档一致。依据根契约第 2 版的 SC-9、整改子契约、架构基线 D9～D12，以及 `reviewing-work` 的代码和偏离准则。

1. **已修正旧活动阻塞重登准入。** 决斗房状态提交和两塔成员更新仍由各自 owner 以席位的精确会话登记。活动存储在写入、暂存提交及按角色读取时核对该代次是否仍为当前选择，按会话读取也校验持有者。角色键继续回答当前代次及无会话持有者的条目。决斗离场确认回滚、同角色重登、另一成员准备后，新会话可收到并接受组队邀请。 [决斗写入](../../../Server/src/Dfo.Server.Application/Pvp/PvpRoomDomainService.cs#L1201) · [幻影塔写入](../../../Server/src/Dfo.Server.Application/World/IllusionTower/IllusionTowerDomainService.cs#L398) · [领主之塔写入](../../../Server/src/Dfo.Server.Application/World/BossTower/BossTowerDomainService.cs#L464) · [活动存储](../../../Server/src/Dfo.Server.Application/Activities/CharacterActivityStore.cs#L72) · [组队准入](../../../Server/src/Dfo.Server.Protocol/Game/Party/PartyProtocolCommands.cs#L213) · [重登回归](../../../Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/DuelDepartureRecoveryTests.cs#L25)

2. **已修正常规出站漏报幽灵。** 精确受众解析及通知发送保留失配身份。单帧、必达直投和尽力直投查不到连接时也会登记精确身份。发件箱收口先滤除回滚及结果不明单元，再归入原信箱去重，经原限流机制触发精确离场。仍处于当前选择、尚未进入或正在离开世界的会话，仅因不在世界中而被过滤时仍走正常生命周期。回归覆盖实际决斗准备请求及三条直投入口，清理后只移除旧席。 [受众解析](../../../Server/src/Dfo.Server.Application/Notifications/NotificationAudienceResolver.cs#L79) · [通知投递](../../../Server/src/Dfo.Server.Application/Notifications/NotificationBus.cs#L148) · [直投](../../../Server/src/Dfo.Server.Application/Execution/Outbox/OutboxAdapters.cs#L65) · [发件箱收口](../../../Server/src/Dfo.Server.Application/Execution/Outbox/GameplayOutbox.cs#L327) · [清理命令](../../../Server/src/Dfo.Server.Application/Sessions/Lifecycle/GhostSessionSweep.cs#L22) · [出站回归](../../../Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/DuelDepartureRecoveryTests.cs#L46)

3. **已恢复两条离场路径的卡牌取消语义。** 与 `7a9925f86` 的同名处理器对照，L1 在结束整 run 的写单元前取消拟回城成员的计时，L2 在放弃写单元前只取消放弃者的计时；取消仍在祭坛专项结算之后。协议参与者负责取消运行态计时，写单元仍由 CMD 编排。定时回城继续在写后取消。两条故障注入均确认金币与免费牌领取状态未变化。 [L1](../../../Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs#L248) · [L2](../../../Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs#L402) · [卡牌参与者](../../../Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardDepartureParticipant.cs#L15) · [自动翻牌](../../../Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs#L39) · [资产回归](../../../Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureCardTimerTests.cs#L15)

整改增量未发现新的必改项。幽灵清理继续复用离场编排，结算结果不明的参与者依旧被隔离且跳过重跑（D9）。事务与投影边界、活动写入归属、精确身份和信箱限流符合 D10～D12。准入表未改，活跃代次仍由原规则判定；失效代次的结果变化落实 SC-6。核对相关生产路径，未发现超出 SC-9 的正常会话行为变化。 [根契约](TaskContract.md) · [架构基线](../../../Document/ArchitectureBaseline.md#L147) · [结算保护](../../../Server/src/Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs#L121)

本次独立运行 `Dfo.Server.Application.Tests` 的 Release 测试，筛选 `DuelDepartureRecoveryTests`、`DungeonDepartureCardTimerTests`、`GhostSessionOutboxTests` 和 `CharacterActivityStoreTests`，24 例通过，0 失败，0 跳过。A21 实机与全量测试未在本次复查中复跑。
