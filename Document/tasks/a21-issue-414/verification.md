---
kind: rks-verification
decision: manual_required
---

# #414 自动验证与待实机项

使用 `content:0.3.3-dev.1`，普通分解达到服务端自动验证边界。A21 玩家界面及真实客户端发包仍需按 [实机步骤](user-test.md) 验收。

| 契约条目 | 自动验证结果 |
| --- | --- |
| SC-1 普通路径 | 以真实 PVF 普通、上级、稀有模板经生产解码器和分发结算，验证应答条目、实际徽章栏位置及 2、3、3 枚的数量。三档奖池的全部候选均能通过生产物品分类落在徽章栏。 |
| SC-2 资产安全 | 验证模板错配、短包、穿戴、锁定、限时、禁止分解、已镶嵌、满包无邮件、奖励写入失败后的原件恢复及重试。两个请求竞争只结算一次。同模板新实例补进原槽后，旧包重放只下发当前快照。重建角色容器绑定后从 SQLite 读回实付结果。 |
| SC-3 活动路径 | 两个 CMD 的静态请求与结果消费者分别闭合。当前 PVF 的活动配置来自历史表，普通服务端入口未启用活动结算。 |
| SC-4 登记和隔离 | 登记生产解码器和编码器，用独立数据库和经系统分配的本机空闲端口运行 Host 拒绝测试。协议人工区、catalog 及任务文档已更新。 |

- 应用测试筛选 `AvatarDisjointTests`、`AvatarCompoundTests`、`EquipmentDisjointTests`、`DependencyGraphArchitectureTests`，85 项通过。[资产与协议分发测试](../../../Server/tests/Dfo.Server.Application.Tests/Inventory/AvatarDisjointTests.cs)
- Host 测试筛选 `AvatarDisjointTcpTests`、`AvatarCompoundTcpTests`、`OpcodeArchitectureTests`，6 项通过。真实 TCP 核对未选角色及短请求同号拒绝。[TCP 测试](../../../Server/tests/Dfo.Server.Host.Tests/AvatarDisjointTcpTests.cs)
- 协议全量 2,630 项通过，1 项失败。选角 `AcceptedEntryTranscript_StaticBytesExceptReferenceOnlyTitleExtensionMatchAcceptedBaseline` 第 32 帧哈希在 `86259f8a9` 基线复现，实际哈希前缀均为 `390445D4`。[快照用例](../../../Server/tests/Dfo.Server.Protocol.Tests/Game/SelectCharacter/SelectCharacterAcceptedTranscriptTests.cs#L305)
- 项目引用检查、协议对账器自测、两页机器区一致性和文档相对链接检查通过。全量旧对账器在基线报 726 项，在本分支报 729 项。新增的 3 项来自其无法解析消息枚举，导致同一入站注册两条诊断及同号出站一条诊断。新增注册已经过生产组合、真实发包和架构测试。

## 待实机

确认达芙妮菜单和资格提示、成功窗口、同模板徽章的显示数量、满包及其他拒绝文案、重登结果。现阶段无本分支的 `WireCaptured` 或 `ClientVerified`。
