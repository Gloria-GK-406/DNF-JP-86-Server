---
kind: rks-review
verdict: changes_required
---

# 根审核

审核对象为根 `TaskContract.md` rev 2 与 `7a9925f86cfc52fefde40cda675b1310619cb170..c89e2883450d00103c6a865185595f7fa90cc741` 的累积结果。独立审核者依据 reviewing-work 的代码、交付物与累积偏离准则，核对方案、八个封存结果、spec-007 控制器裁定、生产路径及相关测试。SC-11 发布与 SC-12 用户报告由根控制器在后续阶段完成。

## 必改项

### 1. 已结束的会话活动会被写回，后继会话仍可能被拒绝（SC-6、SC-10）

旧会话 A1 的决斗离场确认回滚后，原房间仍保留 A1 的席位，离开固定尾步已从活动存储删除 A1 的条目。同角色 A2 重登后，房内 B 发起有效的准备状态修改，房间更新会按整房成员重新登记活动，连同 A1 一起写回。提交校验跳过未变更的席位。准入只确认请求使用的 A2 是当前会话，读取决斗席时按角色取条目，因而会把 A1 的旧席计给 A2。例如组队邀请会据此拒绝。

- 尾步清理见 `Server/src/Dfo.Server.Application/Sessions/Lifecycle/SessionDepartureCoordinator.cs:318`。房间变更、全量席位写回及旧席校验豁免分别见 `Server/src/Dfo.Server.Application/Pvp/PvpRoomDomainService.cs:259`、`:1183`、`:1250`。
- 读取与拒绝见 `Server/src/Dfo.Server.Application/Activities/CharacterActivityReading.cs:31`、`Server/src/Dfo.Server.Application/Activities/CharacterActivityStore.cs:138`、`Server/src/Dfo.Server.Protocol/Game/Party/PartyProtocolCommands.cs:213`。两塔也有按 run 成员更新活动条目的同形路径。spec-006 封存结果「行为差异」已记录重写可能，`Document/ArchitectureBaseline.md:149` 则承诺条目随精确会话失效。
- 最小修正是在活动状态边界确保已结束代次的条目无法写回生效或回答准入，保留根契约授权的按角色口径与无会话条目。用「离场确认回滚 → 同角色重登 → 他人更新房间或 run → 再次准入」覆盖可观察结果。

### 2. 正常出站入口提前丢弃幽灵身份（SC-8、SC-10）

决斗离场失败若留下 A1 的席位，B 的准备状态投影仍把 A1 放入精确会话受众。受众解析在登记前滤掉 A1，发送收口收不到该身份。即使已经调用精确身份直投，物理连接从传输目录移除后，直投适配器也会提前丢弃并返回。对于这两条实际出站路径，后续发帧不能触发幽灵收件和清理。现有回归直接给批次入口传入连接上下文，绕过两个早退点。

- 决斗投影见 `Server/src/Dfo.Server.Protocol/Game/PvpRoom/PvpRoomProjection.cs:334`、`:479`，受众过滤见 `Server/src/Dfo.Server.Application/Notifications/NotificationAudienceResolver.cs:64`、`Server/src/Dfo.Server.Application/Notifications/NotificationBus.cs:73`。
- 精确身份的单帧、必达与尽力直投见 `Server/src/Dfo.Server.Application/Execution/Outbox/OutboxAdapters.cs:65`、`:136`，断开移除传输连接见 `Server/src/Dfo.Server.Networking/Runtime/NetworkPlugins.cs:42`。测试入口见 `Server/tests/Dfo.Server.Application.Tests/Sessions/Lifecycle/GhostSessionTestFlow.cs:22`。当前规则见 `Document/GameplayExecution.md:159`。
- 最小修正是让已知的失配角色身份通过相同的事务筛选与发送收口进入信箱，即使该身份已无可编码的连接。补上经真实受众解析和精确直投、在物理连接已移除时发现并清理旧会话的回归。

### 3. 卡牌取消时点改变了副本离场失败后的持久奖励（SC-3、SC-9）

基线的 L1 组队回城和 L2 放弃在离场写单元前取消卡牌计时。当前代码在写单元成功返回后才经参与者取消。现有 L1 故障注入证明整 run 结束调用抛错时，收尾未触发且两名成员的 run 投递登记仍在。若发起者被关闭后队友仍在原 run，且已有开启但未领取的免费牌，其计时器可继续自动翻牌并提交奖励。基线在同一故障点已经取消该计时。这是正常帧序表征无法覆盖的资产与客户端行为差异，超出 SC-9。

- 基线 `7a9925f86` 的 `Server/src/Dfo.Server.Protocol/Game/GamePartyTransitionCommandHandler.cs:248`、`:390` 在写单元前取消。当前同文件 `:248`、`:406` 在写单元后触发，实际取消见 `Server/src/Dfo.Server.Protocol/Game/CardReward/DungeonCardDepartureParticipant.cs:19`。
- 故障形状见 `Server/tests/Dfo.Server.Application.Tests/World/DungeonDepartureTriggerRollbackTests.cs:22`，自动翻牌与奖励写单元见 `Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.cs:39`、`Server/src/Dfo.Server.Protocol/Game/CardReward/GameCardCommandHandler.Award.cs:12`。spec-002 和 spec-008 的封存结果记录了时点差异。
- 最小修正是通过统一触发机制恢复 L1、L2 原有取消阶段和受众，补上已排自动翻牌的离场失败回归。若选择保留资产行为变化，由控制器取得根范围授权后重新验证。

## 根条件结论

| 条件 | 审核结论 |
|---|---|
| SC-1、SC-2、SC-4、SC-5、SC-7 | 在约定的根审核范围内无新增阻断发现。 |
| SC-3、SC-6、SC-8、SC-9 | 有上述必改缺口。 |
| SC-10 | 文档与基线更新已交付；活动按代次失效及常规出站发现幽灵的承诺仍与生产路径有差距。 |
| SC-11、SC-12 | 后续发布及报告条件，由根控制器处理。 |

三条组合场景基于当前源码、基线差异与现有测试边界推导。本审核的结论交还根控制器处置。
