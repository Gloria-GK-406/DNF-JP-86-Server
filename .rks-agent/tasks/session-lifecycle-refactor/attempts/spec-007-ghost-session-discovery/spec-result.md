---
kind: rks-spec-result
outcome: completed
terminal_stage: verification
---

# 幽灵发现与限流清理交付结果

## 交付

- 世界会话入场分配活性槽与绑定代次，离开固定尾步使旧绑定失效。角色帧登记冻结精确身份。仅有连接时就地解析当前世界会话，未解析到时沿连接级交付。连接关闭和明确的连接级回选回包也沿物理连接交付。
- 观察阶段保留既有交付。启用后，事务筛选通过的角色帧在收口按数组代次判活。失配丢弃帧并去重提交旧身份，首批立即清理，后续批距上轮结束约三分钟。清理使用无来源 Lifecycle CMD 和断线离开编排，批内一项失败仍处理其余项。
- 交易、街决斗邀请与对局、光环、守护祭坛、两塔、摆摊托管和决斗补结算都保留独立扫描。每项仍有到期、移动、缺少可发现帧或资产保护的职责。 [逐项盘点](tasks/TASK-05.md)

## 有意行为变更

1. 新建在线用户、认证和推进共用进程级单调代次。首次取值取决于进程内已分配次数。身份结构和客户端协议维持原样。
2. 丢弃失效角色帧。同一个有序组遇到必达缺口，后继帧按既有前序失败规则跳过。尽力缺口允许后继继续，关闭仍执行。
3. 再次发现旧身份时，限流清理会重跑可安全执行的离开步骤。幻影塔确认回滚后重跑时，已释放身份持有的旧临时容器跳过替换，避免写入当前角色容器。
4. 离开事务结果不明时，精确会话被隔离，仍在线的同次结算对象也会断开。两塔撤出对应 run 的可结算运行态，固定尾步继续。决斗即时离开结算停止重跑，原有按对局 ID 去重的到期补结算继续可用。

## 既有测试调整

| 位置 | 调整 |
|---|---|
| `OnlineUserServiceTests` | 初始代次由固定 1 改为正数，认证由固定加 1 改为代次已变化。归属、状态、按连接读回断言继续执行。 |
| `OnlineIdentityTests` | 入场与释放各由固定加 1 改为代次已变化。角色归属、在线状态和释放断言继续执行。 |
| `OtherCharacterDetailQueryDomainServiceTests` | 投影目标由代次等于 2 改为精确等于本次入场身份，并与旧身份区分。 |
| `TestSessions`、`TownPresencePublicationTests`、`TownAreaProjectionDeliveryTests`、`TownProjectionHandlerTests` | 夹具改用真正认证与入场产生的身份；投影受众与顺序断言保留。 |
| `BuyItemCodecTests`、`NpcShopGainProjectionTests`、`DarkElfRuinsCodecTests`、`DeleteItemCodecTests`、`DisjointItemCodecTests`、`MonsterDeathHandlerTests`、`SharedEffectProjectionTests` | 设置改用已认证的精确身份或据此构造请求。编码、顺序及投影断言保留。 |
| `XoDelivery`、`NotificationWorld` | 为已有测试接通真实发件箱所需的会话槽与精确连接。既有测试体和断言保留。 |
| `BossTowerFrameIntegrationTests`、`OutboundSenderTests` | 前者只补私有 stub 接口。后者增加有序组必达、尽力缺口测试。既有 Networking 线级测试体保持。 |

## 验证

子合同第 4 版与最终候选均通过独立评审。新鲜验证涵盖结果不明的受控故障、真实幻影塔确认回滚、两条复用连接 ID 隔离路径、正常出站及同组 PVF 基线。 [合同复审](task-contract-review.md) [结果评审](reviews/change-review.md) [完成验证](verification/completion-evidence.md)

## A21 实机待确认与剩余风险

- A21 待确认同一连接回选换角、顶替重登和两塔故障后队员断开及可重新登录。服务端测试已覆盖相应的身份、发送与关闭边界。
- 幽灵发现依赖可进入出站收口的角色帧。无后续帧的残留仍依现有独立来源处理。结果不明标记保留至进程退出，批处理和隔离状态不做跨进程恢复。
- 幻影塔提交后收尾故障按裁定使用受控参与者证明共同路径，真塔运行时的奖励证据来自确认回滚一例。 [控制器取证口径](controller-ruling.md)

## 仓库结果

- 分支 `task/session-lifecycle-refactor`。子项基线 `92f6ba0ea3de39e97f39ca5e557482257331bb05`。
- 检查点 `99ccc9660` 初始规划、`cad28d4d9` 修订规划、`ed3acf8ca` 代次、`72e550acd` 事务隔离、`c053ea2ad` 观察、`bd969ab25` 丢弃和清理、`fd3403ce0` 扫描盘点、`188e54086` 与 `193d3c3fd` 两处测试夹具修正。
- 修改覆盖在线身份、离开生命周期、两塔及决斗、Application 出站和通知、Networking 有序交付、Protocol 角色投影与对应测试。
- 本结果留在共享任务分支，根控制器继续阶段 7。裁定 2 的原文由控制器保留在共享工作区，签审后的第 4 版合同记录了其实施与取证要求。无需子项或父项回滚。
