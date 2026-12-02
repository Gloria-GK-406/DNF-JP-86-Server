# 会话生命周期差异偏离复查

- 范围为根基线 `7a9925f86` 到本报告所在的实施候选。前序子项最后的激活基线为 `08a7368b3`。以已接受的 [架构基线决策](../../../../../Document/ArchitectureBaseline.md#decision-log) 和 [原报告](../../deviation-report.md) 为比对依据。
- 检查根差异及相邻入口、同类写方和读方。测试用于识别实际依赖和路径。未重审基线外的客户端、协议知识库或数据库迁移设计。

## 结论

D-02、D-06、D-07 的结构成因均已消除。根差异中的新增协调、活动索引及幽灵收口各有具名落点。本次范围未发现新增的阻断偏离。协议功能群直引、投影型领域契约、共享 peer 命令等既有偏离仍按原归属处理。

## 三项偏离

| 原发现 | 现行路径与改动闭包 | 反证及保留边界 |
|---|---|---|
| D-02 会话进入 | `GameSelectCharacterCommandHandler` 只交给 `SessionEntryCoordinator`，槽位表统一顺序，`SelectedCharacterEntryBody` 保有固定段。新增入场功能在自己的切片注册 `AddSessionEntryParticipant<T>()`，必要时声明带依赖的槽位。在线补票也作为参与者，后继步骤共享统一工作单元入口。 | 查过旧的 `SelectedCharacterStages`、补票和城镇／决斗大厅投影入口。旧阶段类型退出，两个即时通道限定具名槽位，其他参与者走 `Frames`。`SessionEntryStructureTests` 遍历全部实现及装配，拒绝事务、工作单元、发件箱、投影和栅栏直接依赖。 |
| D-02 会话离开 | 断线 `OnlineUserConnectionObserver`、`GameReturnToSelectionCommand`、进入协调者的 `DepartPreviousAsync`、`CommandGhostCleanup` 同经 `ICommandSessionDeparture`。领域注册 `ISessionDepartureParticipant`，通知由协议按类型投影。新增摆摊、交易、街决斗、光环参与者都在 owner 或同一注册机制落位。 | 旧清理计划和阶段投影已移除。结果不明由同一离开路径隔离，独立资产保护及定时截止保持。没有待发帧的残留可能依赖扫描。 `SessionDepartureCompositionTests` 和 `SessionDepartureStructureTests` 核对装配与边界。 |
| D-02 副本离场 | 共享入口 `IDungeonDepartureTrigger` 落在 `DungeonDepartureCoordinator`。根差异逐一核对 `PartyReturn`、`GiveUp`、`PartyLeave`、`ReturnToSelection`、`ReturnTimer`、`NewRun`、`EntryAbort`、`SessionDeparture`、`AntonRaidMember`、`GuardianAltarReturn`。投递清理、卡牌与 Buff 各在自己的登记处。 | 查找旧 `DungeonBuffProjection.ClearAsync` 与卡牌取消点，区分离场和领取／到期。安图恩、守护祭坛没有补发 Buff 清除，部分原因没有卡牌取消，属既定适用范围。 `DungeonDepartureStructureTests` 和各原路径表征覆盖触发数、次序和回滚。 |
| D-06 活动准入 | 协议 CMD 经领域准入或 `IPartyAdmissionDomainService`，动作表统一回答冲突顺序。`CharacterActivityReading` 查询活动存储与在线身份。 `ActivitySoleWriterTests` 锁定 16 种的写方表，离开固定尾步只删除本会话拥有的活动。 | 查了普通副本／两塔、决斗席、交易、街决斗、摆摊、专家店、攻坚的查询和写入。保留 owner 内部房间／座位／run 等详情索引，以及读取本聚合的自身占用判断。它们仍有路由、事务冲突校验和离场需求。 `PartyService` 通知成员变化，run owner 重算索引，无反向依赖。按角色准入留在 Application，11 处业务差异仍由其动作边界保持。 |
| D-07 同频道 | `OnlineCharacterLocationDomainService.AreOnSameChannel` 比较精确位置记录的频道号，同一组调用覆盖喊话、详情、称号簿、婚姻、公会传送与交易。实际分歧条件是两个监听端口配置相同频道号。 | `OnlineUserConnectionObserver` 拒绝 1～255 外的频道值，`TownAreaKey` 拒绝非正值。基线推测的频道 0 合并不会进入玩法路径。决斗大厅、房间和匹配使用监听端口组；`PartyService.ValidateTownPair` 仍比较 `PartyDirectoryScope` 并核对同区域；频道目录的端口比较负责解析配置。`SameChannelSourceTests` 和 `SameChannelJudgementTests` 覆盖 Application，Protocol 详情和称号以调用源码及行为测试核对。 |

新增功能的协议跨切片引用按用途核对。入场参与者使用原有编码与投影，决斗大厅选择候选、日常任务和斗兽场的原调用从旧选角命令归到大厅；留在该共享边界的依赖属于原 D-03 的范围。事务栅栏和发件箱收口均按能力或精确身份判断。共享执行器没有增加按玩法、槽名或通知类型分支，领域存储也没有增加第二个业务决策者。

## 十二处基线修正

编号对应[原报告的基线问题](../../deviation-report.md#baseline-issues)顺序。下表的 C 编号及主线对应 [基线](../../../../../Document/ArchitectureBaseline.md)。

| 序号 | 修订与当前证据 | 归属 |
|---|---|---|
| 1 | C1 和协议规则注明按线级方向及类别登记。同一数值可存在不同方向；`NetworkMessages.cs` 的 `ClientMessageType`、`ServerMessageType` 与 `OpcodeArchitectureTests` 的注册键可复核。 | 旧表述修订 |
| 2 | 「新协议接入」主线写明多处集中声明、陈旧登记、协议页和 catalog。五处中位数来自原报告的协议接入样本。 [对账入口](../../../../../protocol/README.md#与当前服务端对账) 给出脚本，PR workflow 没有该步骤。 | 旧表述修订 |
| 3 | C11 写明两类组合模块都有直接登记。`ApplicationModule` 的攻坚奖励和每日日界服务为例；`ProtocolModule` 直接登记塔返回内部命令并调用 `AddIsolatedWorldMaintenanceCommands`。`PlayerTradeRegistration` 已有入口，Raids 仍含直接登记。 | D-11 残留归原事项 |
| 4 | 范围边界与 C7 写明 `DbMigrate` 是直接建表契约调用者。`Dfo.Server.Persistence.csproj` 的 `InternalsVisibleTo` 和 `Tool/DbMigrate/Migrator.cs` 的 `Declare*` 为证。 | 补齐对外接缝，D-08 保留 |
| 5 | C10 写明 Game 根及切片双向引用，以及带领域后缀的协议态实现。搜索根的 `GamePartyTransitionCommandHandler` 和切片 `PvpRoomProjection` 可见双向路径。`DungeonRunDeliveryRegistry`、离场投影队列和组队投影状态是原 D-04 的例子。 | D-03／D-04 归 D6 |
| 6 | C12 列实际协议入口、固定组帧，C16 承接进出编排。对照旧 `SelectCharacterPreparationService`、`SelectedSessionCleanupNotificationPlan`、`GameReturnToSelectionCommand`、`CleanupNotificationDelivery` 及旧 49 参：准备职责拆成具名服务，回选仍在；清理计划和旧交付换为领域通知及 C16 接缝。现选角 CMD handler 只注入协调者。 | 旧接口清单已失效 |
| 7 | D3 现与[协议规则](../../../../../Document/ProtocolCommands.md#selectcharacter接受与状态同步)及[补票规则](../../../../../Document/DailyRefillSettings.md#在线补票的注册与触发)一致。`CommandHandlerArchitectureTests` 允许选角协调者且拒绝 CMD 直接持有参与者集合；`SessionEntryStructureTests` 核对实际注册。 | 原冲突已解除 |
| 8 | 信息权威表具名 `IDungeonParticipationDomainService` 的副本占位。实际 `TryClaim`、`Release`、`ReleaseCommitted` 途径由该 owner 写三种活动，占领事实与准入的查询层边界见[副本文档](../../../../../Document/DungeonRunKinds.md#是否在副本中)。 | 补齐现有 owner |
| 9 | 移除 `EntryAllowanceItemDomainService.cs` 的误报。命中的常量位于同文件 `EntryAllowanceItemRuleService`，条目及规则输入归其责任。保留祭坛、婚房等原有待查点。 | 旧误报修订 |
| 10 | [架构与分层](../../../../../Document/Architecture.md#项目与依赖) 用 `PersistenceModule` 的实际解析替换旧理由：`SqliteDatabase` 取 `IDomainTransactionAccessor`，物品与生物存储取 `IInventoryContentsEventDomainService`。两者均为 Application 实现的 Abstractions 契约。 | 旧表述修订 |
| 11 | [离开通知](../../../../../Document/EventsAndNotifications.md#离开通知) 按 `SessionDepartureNoticeSegments.Ordered` 列现行十段，`SessionDepartureNoticeDelivery` 通过具名段和有序组登记。旧清理的六／九段描述已不适用。 | 旧规则替换 |
| 12 | Layers 引用 `check.py` 和实际 PR Unit 守护，D4 更新依据。`.github/workflows/ci.yml` 先检查项目引用再跑 `Category=Unit`；`DependencyGraphArchitectureTests`、`CommandHandlerArchitectureTests`、`PartyBoundaryArchitectureTests`、`ItemIdentityArchitectureTests` 都标记 Unit。写入口、状态普查、物品生命周期另跑。 | PR 架构门禁已落地，非 Unit 既有差异单独核对 |

## 代码收尾及剩余边界

- 会话事务栅栏产出 `ParticipantTransactionFenceException`，会话参与者使用越权或过期上下文时产出 `ParticipantContextException`。进入容忍路径识别包装异常、拒绝原因及健康回滚结果中的结构违规，走既有入场失败和断线离开。`SessionEntryFailures` 同时约束参与者内的局部回退，包括公会出勤面板。会话离开的失败回调也无法免除该违规，固定尾步继续。
- 即时发件箱只给决斗大厅槽，投影通道只给城镇槽。通道沿用已有包装和生命期检查。大厅投影复用于房间、队伍、截止、对局和斗兽场命令，城镇投影依赖精确目标登记结果及重试。接口类型进一步收窄涉及共享投影改造，作为遗留。目前有槽位结构守护、非法形状反例和实际上下文授权测试。
- `TownTransitDomainService` 同步调用 `ITownAreaChangeObserver`，交易在跨区或离城的同一调用失效。场景含同步移动及事务提交回调。`IEventService.DirectAsync` 解析订阅 scope、等待订阅者并传播失败，替换会波及提交边界。保留具名观察者，归并作为独立议题。
- 生产注释去掉子项、任务和活动盘点行号，保留可解释的规则。活动表的 `Row.Source` 仍供自动表征校对现有数据。
- 决斗大厅按监听端口组织就绪，`PvpLobbyDomainService` 保留在 Sessions。剩余 D-03～D-05、D-08 等既有偏离分别按 D6、D8 和原报告处置。
